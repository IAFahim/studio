import argparse
import os
from pathlib import Path
import re
import shutil
import struct
import subprocess
import time


PACKAGE = "com.iafahim.studiophone"
ACTIVITY = PACKAGE + "/com.unity3d.player.UnityPlayerGameActivity"
SDK = Path(os.getenv("ANDROID_HOME", Path.home() / ".android-sdk"))
ADB = shutil.which("adb") or str(SDK / "platform-tools/adb")
ERROR = re.compile(r" E (?:Unity|AndroidRuntime|libc) |Fatal signal |FATAL EXCEPTION|PHONE rotation timed out|compute shaders are unsupported")


def adb(*args):
    return subprocess.check_output([ADB, *args], timeout=40)


class StartupPaused(RuntimeError):
    pass


def play(index, log, reverse):
    last = "LandscapeRight" if reverse else "LandscapeLeft"
    adb("shell", "am", "force-stop", PACKAGE)
    time.sleep(2)
    reply = adb("shell", "am", "start", "-W", "-n", ACTIVITY,
                "--ei", "scene", str(index), "--ez", "capture", "true", "--ez", "reverse", str(reverse).lower())
    if b"Error" in reply:
        raise RuntimeError(reply.decode(errors="replace"))
    for attempt in range(4):
        try:
            pid = int(adb("shell", "pidof", PACKAGE))
            break
        except subprocess.CalledProcessError:
            if attempt == 3:
                raise
            time.sleep(.5)
    started = time.monotonic()
    deadline = started + 60
    with log.open("wb") as output:
        with subprocess.Popen([ADB, "logcat", f"--pid={pid}", "-s", "Unity", "AndroidRuntime", "libc"],
                              stdout=output) as reader:
            try:
                while time.monotonic() < deadline:
                    time.sleep(0.5)
                    lines = log.read_text(errors="replace")
                    if f"PHONE saved demo-{index}-{last}.png" in lines or ERROR.search(lines):
                        return
                    if reader.poll() is not None:
                        raise RuntimeError("Lost the app log")
                    if time.monotonic() - started > 10 and startup_paused(lines):
                        raise StartupPaused("Studio stopped before loading the first scene")
                raise RuntimeError("Timed out waiting for the landscape capture")
            finally:
                if reader.poll() is None:
                    reader.terminate()


def startup_paused(lines):
    return ("PHONE scenes " not in lines and "APP_CMD_LOW_MEMORY(" in lines
            and lines.rfind("APP_CMD_STOP(") > lines.rfind("APP_CMD_RESUME("))


def check_frame(path, portrait):
    with path.open("rb") as image:
        header = image.read(24)
    if len(header) != 24 or not header.startswith(b"\x89PNG\r\n\x1a\n"):
        raise ValueError(f"Invalid PNG at {path}")
    width, height = struct.unpack(">II", header[16:])
    if (width < height) != portrait or width == height:
        raise ValueError(f"Wrong orientation at {path}")
    side = f"{width // 4}x{height // 2}+{width * 2 // 3}+{height // 4}"
    alpha = subprocess.check_output(["magick", str(path), "-crop", side, "+repage",
                                     "-alpha", "extract", "-format", "%[fx:mean]", "info:"], text=True)
    if float(alpha) < 0.95:
        raise ValueError(f"Right side of {path} has mean alpha {alpha}")
    middle = width // 2
    margin = height // 10
    right = f"{width - middle}x{height - 2 * margin}+{middle}+{margin}"
    deviation = subprocess.check_output([
        "magick", str(path), "-crop", right, "+repage", "-alpha", "off",
        "-colorspace", "Gray", "-format", "%[fx:standard_deviation]", "info:"
    ], text=True)
    if not 1 / 255 <= float(deviation) <= 1:
        raise ValueError(f"Right half of {path} is blank (grayscale deviation {deviation})")
    return f"{width}x{height}"


def check_timeline_panel(path, size):
    width, height = map(int, size.split("x"))
    bounds = subprocess.check_output([
        "magick", str(path), "-gravity", "NorthWest", "-crop", "100%x95%+0+0", "+repage",
        "-alpha", "off", "-colorspace", "Gray", "-threshold", "24%", "-bordercolor", "black",
        "-border", "1", "-format", "%@", "info:"
    ], text=True)
    match = re.fullmatch(r"(\d+)x(\d+)\+(\d+)\+(\d+)", bounds)
    if not match:
        raise ValueError(f"No panel bounds in {path}")
    w, h, x, y = map(int, match.groups())
    if min(w, h) < min(width, height) * .3:
        raise ValueError(f"Panel too small in {path}: {bounds}")
    if abs(x - 1 + w / 2 - width / 2) > width * .12 or abs(y - 1 + h / 2 - height / 2) > height * .12:
        raise ValueError(f"Off-centre panel in {path}: {bounds}")


def field_scenes(build):
    report = re.search(r"^PHONE_FIELDS ([0-9 ]+)$", build, re.MULTILINE)
    return {int(key) for key in report.group(1).split()} if report else set()


def check_field(scene, lines):
    name = Path(scene).stem
    if name not in {"Crowd", "Read", "Stealth", "Territory"}:
        return
    markers = "" if name == "Crowd" else r" markers=[1-9]\d*"
    if not re.search(rf"PHONE field {name}{markers} cells=True$", lines, re.MULTILINE):
        raise ValueError(f"No active per-cell display or required markers for {name}")


def check_demo(index, scene, args):
    log = args.logs / f"android-{index}.log"
    if not args.offline:
        try:
            play(index, log, args.reverse)
        except StartupPaused as error:
            saved = log.with_suffix(f".paused-{time.time_ns()}.log")
            log.rename(saved)
            print(f"RETRY {index} {error}. Saved {saved.name}", flush=True)
            play(index, log, args.reverse)
    lines = log.read_text(errors="replace")
    error = next((line for line in lines.splitlines() if ERROR.search(line)), None)
    if error:
        raise RuntimeError(error)
    if not re.search(rf"PHONE scenes \d+ opening {index} {re.escape(scene)}$", lines, re.MULTILINE):
        raise ValueError(f"Could not verify the scene in {log}")
    if index in getattr(args, "fields", ()):
        check_field(scene, lines)
    captures = re.findall(rf"PHONE saved demo-{index}-(\w+)\.png (\d+x\d+)\b", lines)
    turns = ["Portrait", "LandscapeLeft"]
    if args.reverse:
        turns.extend(["Portrait", "LandscapeRight"])
    if [name for name, _ in captures[:len(turns)]] != turns:
        raise ValueError(f"Unexpected rotation sequence for demo {index}: {captures}")
    expected = dict(captures)
    suffixes = {"Portrait": "-portrait", "LandscapeLeft": "", "LandscapeRight": "-right"}
    sizes = []
    for orientation in dict.fromkeys(turns):
        suffix = suffixes[orientation]
        name = f"demo-{index}-{orientation}.png"
        photo = args.shots / f"phone-{Path(scene).stem}{suffix}.png"
        if not args.offline:
            photo.write_bytes(adb("exec-out", "cat", f"/sdcard/Android/data/{PACKAGE}/files/{name}"))
        size = check_frame(photo, orientation == "Portrait")
        if size != expected[orientation]:
            raise ValueError(f"Size of {name} was {size}, expected {expected[orientation]} from the capture log")
        if Path(scene).stem in {"Basics", "Hud"}:
            check_timeline_panel(photo, size)
        sizes.append(size)
    print("PASS", index, Path(scene).stem, *sizes, flush=True)


def main():
    parser = argparse.ArgumentParser(description="Check Studio's Android portrait and landscape frames.")
    parser.add_argument("build_log", type=Path)
    parser.add_argument("shots", type=Path)
    parser.add_argument("logs", type=Path)
    parser.add_argument("scenes", type=int, nargs="*")
    parser.add_argument("--reverse", action="store_true", help="Also return to portrait and rotate the other way")
    parser.add_argument("--offline", action="store_true", help="Check existing app logs and images only")
    args = parser.parse_args()
    build = args.build_log.read_text(errors="replace")
    args.fields = field_scenes(build)
    scenes = {int(i): path for i, path in re.findall(r"^PHONE_SCENE (\d+) (.+?\.unity)$", build, re.MULTILINE)
              if int(i) != 0}
    if not scenes or "PHONE_BUILD Succeeded 0 errors" not in build:
        parser.error("Use the log of a successful PhoneBuild.Android build")
    if set(args.scenes) - scenes.keys():
        parser.error("Requested a scene missing from the build log")
    if not shutil.which("magick"):
        parser.error("Install ImageMagick before running the check")
    if not args.offline:
        args.shots.mkdir(parents=True, exist_ok=True)
        args.logs.mkdir(parents=True, exist_ok=True)
    failures = []
    for index in args.scenes or scenes:
        try:
            check_demo(index, scenes[index], args)
        except (OSError, subprocess.SubprocessError, RuntimeError, ValueError) as error:
            print("FAIL", index, error, flush=True)
            failures.append(index)
    if failures:
        raise SystemExit(f"Failed scenes {failures}")


if __name__ == "__main__":
    main()
