import argparse
import os
from pathlib import Path
import re
import shutil
import statistics
import subprocess

ROOT = Path(__file__).resolve().parents[2]
SDK = Path(os.getenv("ANDROID_HOME", Path.home() / ".android-sdk"))
ADB = shutil.which("adb") or str(SDK / "platform-tools/adb")


def shell(*command):
    return subprocess.check_output([ADB, "shell", *command], text=True).strip()


def push(source, destination):
    subprocess.run([ADB, "push", str(source), destination], stdout=subprocess.DEVNULL, check=True)


def measure(folder, binary, affinity, counters):
    command = [f"BOND_SV_ROOT={folder}/sv"]
    if counters:
        command.extend(["simpleperf", "stat", "-e", "instructions:u,cpu-cycles:u", "--"])
    if affinity:
        command.extend(["taskset", affinity])
    output = shell(*command, f"{folder}/bond/{binary}", "2>&1")
    print(binary, output, flush=True)
    if "PASS SynergyFrame" not in output or "warm alloc 0 B; fires 65536" not in output:
        raise RuntimeError("Replay or allocation check failed")
    digest = re.search(r"^sv=.+", output, re.MULTILINE)[0]
    elapsed = float(re.search(r"total=([0-9.]+) us/frame", output)[1])
    peak = int(re.search(r"VmHWM:\s+(\d+) kB", output)[1])
    metrics = [elapsed, peak]
    if counters:
        for name in ("instructions:u", "cpu-cycles:u"):
            value = re.search(r"^\s*([\d,]+)\s+" + name, output, re.MULTILINE)
            if not value:
                raise RuntimeError(f"simpleperf did not return {name}")
            metrics.append(int(value[1].replace(",", "")))
    return digest, metrics


def run(args):
    if args.runs < 1 or (args.mask and not re.fullmatch("[0-9a-fA-F]+", args.mask)):
        raise ValueError("Use a positive run count and a hexadecimal CPU mask")
    binaries = {"candidate": args.binary}
    if args.baseline:
        binaries["baseline"] = args.baseline
    results = {key: [] for key in binaries}
    expected = ("sv=0120FB3D98C87FE6 bond=D00FC9EAECB9F292 gi=1E44FCEE8BAFC7E4 "
                "tl=CB33E298CFBC0000 sa=40AFFFFF60000000 health=40 power=10")
    print(shell("getprop ro.product.model"), shell("getprop ro.product.cpu.abi"))
    folder = shell("mktemp -d /data/local/tmp/studio.XXXXXX")
    if not re.fullmatch(r"/data/local/tmp/studio\.[a-zA-Z0-9]+", folder):
        raise RuntimeError("Failed to create temporary directory")
    try:
        shell("mkdir -p", f"{folder}/sv/packs/lego", f"{folder}/bond/packs/lego")
        shell("touch", f"{folder}/bond/BOND-CORE.md")
        for source in (ROOT / "libs/sv/packs/lego").glob("*.sv.json"):
            push(source, f"{folder}/sv/packs/lego/")
        push(ROOT / "libs/bond/packs/lego/speak.bond.json", f"{folder}/bond/packs/lego/")
        for key, path in binaries.items():
            push(path, f"{folder}/bond/{key}")
            shell("chmod 700", f"{folder}/bond/{key}")
        for turn in range(args.runs):
            for key in reversed(binaries) if turn % 2 == 0 else binaries:
                digest, metrics = measure(folder, key, args.mask, args.counters)
                if digest != expected:
                    raise RuntimeError(f"State mismatch: {digest} != {expected}")
                results[key].append(metrics)
    finally:
        shell("rm -r", folder)

    for key, samples in results.items():
        elapsed, peak, *counters = map(statistics.median, zip(*samples))
        print(f"{key} median across {len(samples)} runs: {elapsed:.1f} us/frame, {peak / 1024:.2f} MiB peak RSS")
        if counters:
            print(f"{key} process medians: {counters[0]:,.0f} instructions, {counters[1]:,.0f} cycles")
    if args.baseline:
        pairs = list(zip(results["baseline"], results["candidate"]))
        names = ["frame time", "peak RSS", "instructions", "cycles"]
        for i, metric in enumerate(names[:len(pairs[0][0])]):
            ratio = statistics.median(before[i] / after[i] for before, after in pairs)
            print(f"{metric} median baseline/candidate: {ratio:.3f}x")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="Run Studio's 4,096-unit replay test on Android ARM64.")
    parser.add_argument("--binary", type=Path, default=ROOT / "eng/phone/bin/android/Studio.Phone")
    parser.add_argument("--baseline", type=Path)
    parser.add_argument("--runs", type=int, default=7)
    parser.add_argument("--counters", action="store_true", help="Also collect whole-process user counters with Android simpleperf")
    parser.add_argument("--mask", help="Hexadecimal CPU affinity mask for Android taskset")
    run(parser.parse_args())
