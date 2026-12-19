#!/usr/bin/env python3
import argparse
from contextlib import contextmanager
import json
import os
from pathlib import Path
import shutil
import signal
import struct
import subprocess
import sys
import tempfile
import zlib


ROOT = Path(__file__).resolve().parents[1]
RESOLUTION = (1920, 1080)
CAPTURE_NAMES = {
    "studio": {"walk-program", "motion-scale", "ui-progress", "gi-profile", "showcase",
               "bond-rules", "py-bodies", "humanoid-clip-switcher"},
    "needle": {"needle-controller"},
}


def copy_project(source, scratch, target):
    needle = target == "needle"

    def reject_links(directory, names):
        ignored = {".git"}
        if needle:
            ignored.update(name for name in names if name.lower() in {"streamingassets", "streamingassets.meta"}
                           or name.lower().endswith((".cact", ".cact.meta")))
        for name in set(names) - ignored:
            path = Path(directory, name)
            if path.is_symlink():
                raise ValueError(f"Cannot copy a symbolic link into the capture project: {path}")
        return ignored

    def copy(location, destination):
        if not location.is_dir() or location.resolve() != location:
            raise ValueError(f"Expected a local directory at {location}")
        shutil.copytree(location, destination, ignore=reject_links)

    for directory in ("Assets", "Packages", "ProjectSettings"):
        copy(source / directory, scratch / directory)
    manifest = json.loads((source / "Packages/manifest.json").read_text())
    local_packages = {name: address for name, address in manifest["dependencies"].items()
                      if address.startswith("file:")}
    if needle:
        if local_packages != {"com.needle.inference": "file:../../com.needle.inference"}:
            raise ValueError("NeedleDemo capture expects only its checked-in com.needle.inference file package.")
        copy(source.parent / "com.needle.inference", scratch.parent / "com.needle.inference")
    else:
        for address in dict.fromkeys(local_packages.values()):
            package = Path(os.path.abspath(source / "Packages" / address.removeprefix("file:")))
            if not package.is_relative_to(source / "libs") or not (package / "package.json").is_file():
                raise ValueError(f"Initialize the Studio library package at {package}")
            copy(package, scratch / package.relative_to(source))
    helpers = scratch / "Assets/Editor"
    helpers.mkdir(exist_ok=True)
    with (helpers / "StudioDesignerCapture.cs").open("xb") as destination:
        if not needle:
            destination.write(b"#define STUDIO_CAPTURE_TIMELINE\n")
        destination.write((ROOT / "eng/StudioDesignerCapture.cs").read_bytes())


@contextmanager
def unity_lock(source):
    lock = Path(os.environ.get("STUDIO_UNITY_LOCK", source / "Logs/s/unity.lock")).resolve()
    lock.parent.mkdir(parents=True, exist_ok=True)
    try:
        lock.mkdir()
    except FileExistsError:
        raise RuntimeError(f"The Unity lock is already held at {lock}") from None
    try:
        yield
    finally:
        lock.rmdir()


def run_editor(editor, scratch, output, seconds):
    size = f"{RESOLUTION[0]}x{RESOLUTION[1]}"
    display = f"-screen 0 {size}x24 -nolisten tcp"
    authority = scratch.parent / "Xauthority"
    authority.touch(mode=0o600, exist_ok=False)
    command = [
        "xvfb-run", "--auto-servernum", "--auth-file", str(authority), "--server-args", display, str(editor),
        "-force-vulkan", "-projectPath", str(scratch),
        "-executeMethod", "StudioDesignerCapture.Run",
        "-logFile", str(output / "editor.log"),
    ]
    env = dict(os.environ, STUDIO_CAPTURE_OUTPUT=str(output), TMPDIR=str(scratch.parent),
               STUDIO_CAPTURE_XAUTHORITY=str(authority), STUDIO_CAPTURE_SIZE=size,
               GDK_BACKEND="x11", QT_QPA_PLATFORM="xcb",
               WAYLAND_DISPLAY=str(scratch.parent / "no-wayland-display"))
    env.pop("DISPLAY", None)
    env.pop("WAYLAND_SOCKET", None)
    env.pop("XAUTHORITY", None)
    with (output / "launcher.log").open("wb") as launcher_log:
        process = subprocess.Popen(command, env=env, stdout=launcher_log, stderr=subprocess.STDOUT,
                                   start_new_session=True)
        try:
            return process.wait(timeout=seconds)
        except (subprocess.TimeoutExpired, KeyboardInterrupt):
            try:
                os.killpg(process.pid, signal.SIGKILL)
            except ProcessLookupError:
                pass
            process.wait()
            raise


def read_manifest(output):
    path = output / "manifest.json"
    if not path.is_file():
        return {"status": "failed", "captures": []}
    return json.loads(path.read_text())


def check_png(image):
    png = image.read_bytes()
    if png[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError(f"{image.name} has no PNG signature")
    offset = 8
    compressed = bytearray()
    stride = 0
    ended = False
    while offset + 12 <= len(png):
        size, kind = struct.unpack_from(">I4s", png, offset)
        end = offset + 8 + size
        if end + 4 > len(png):
            raise ValueError(f"{image.name} has a truncated {kind!r} chunk")
        payload = png[offset + 8:end]
        if zlib.crc32(png[offset + 4:end]) != struct.unpack_from(">I", png, end)[0]:
            raise ValueError(f"{image.name} has a bad {kind!r} CRC")
        if offset == 8:
            if kind != b"IHDR" or size != 13:
                raise ValueError(f"{image.name} has no valid PNG header")
            width, height, depth, colour, compression, filters, interlace = struct.unpack(">IIBBBBB", payload)
            if (width, height) != RESOLUTION:
                raise ValueError(f"{image.name} is {width}x{height}, expected {RESOLUTION[0]}x{RESOLUTION[1]}")
            if depth != 8 or colour not in (2, 6) or any((compression, filters, interlace)):
                raise ValueError(f"{image.name} must be a non-interlaced 8-bit RGB or RGBA PNG")
            stride = 1 + width * (3 if colour == 2 else 4)
        elif kind == b"IDAT":
            compressed.extend(payload)
        elif kind == b"IEND":
            ended = size == 0 and end + 4 == len(png)
            break
        offset = end + 4
    if not ended or not compressed:
        raise ValueError(f"{image.name} is missing complete PNG image data")
    inflater = zlib.decompressobj()
    try:
        rows = inflater.decompress(compressed, stride * RESOLUTION[1] + 1)
    except zlib.error as exc:
        raise ValueError(f"{image.name} has invalid compressed PNG image data: {exc}") from exc
    if (len(rows) != stride * RESOLUTION[1] or not inflater.eof or inflater.unused_data or
            any(row_filter > 4 for row_filter in rows[::stride])):
        raise ValueError(f"{image.name} has invalid PNG pixel rows")


def check_captures(output, report, target):
    captures = report["captures"]
    expected = CAPTURE_NAMES[target]
    if report["status"] != "complete" or report.get("target") != target or len(captures) != len(expected):
        raise ValueError(f"The Editor did not complete the {target} capture plan with {len(expected)} views")
    names = set()
    for row in captures:
        name = row["name"]
        if row["status"] != "captured" or not name or Path(name).name != name or name in names:
            raise ValueError(f"Incomplete or invalid capture row: {row}")
        names.add(name)
        check_png(output / (name + ".png"))
    if names != expected:
        raise ValueError(f"Capture manifest differs from the planned views: {sorted(names ^ expected)}")


def main():
    parser = argparse.ArgumentParser(description="Capture Studio or NeedleDemo on a dedicated Linux Xvfb display.")
    parser.add_argument("output", type=Path, help="new directory outside the source checkout")
    parser.add_argument("--project", type=Path, default=ROOT, help="Studio checkout with initialized libraries")
    parser.add_argument("--target", choices=CAPTURE_NAMES, default="studio",
                        help="Studio demos after ./s d, or the separate model-free NeedleDemo Inspector")
    parser.add_argument("--unity", type=Path, help="absolute path to a licensed Unity executable")
    parser.add_argument("--timeout", type=int, default=900, help="maximum Unity runtime in seconds")
    args = parser.parse_args()
    source = args.project.resolve()
    output = args.output.resolve()
    if sys.platform != "linux" or output.is_relative_to(source) or args.timeout < 1:
        parser.error("Use Linux, a new output directory outside the checkout, and a positive timeout.")
    try:
        output.mkdir(parents=True)
    except OSError as exc:
        parser.error(str(exc))
    error = None
    report = {"status": "failed", "captures": []}
    try:
        for program in ("xvfb-run", "Xvfb", "xauth"):
            if not shutil.which(program):
                raise RuntimeError(f"Missing executable: {program}")
        project = source / "libs/needle-cs/unity/NeedleDemo" if args.target == "needle" else source
        version_file = project / "ProjectSettings/ProjectVersion.txt"
        version = version_file.read_text().splitlines()[0].split(": ", 1)[1]
        editor = args.unity or os.environ.get("UNITY")
        editor = Path(editor or Path.home() / f"Unity/Hub/Editor/{version}/Editor/Unity").resolve()
        if not editor.is_file() or not os.access(editor, os.X_OK):
            raise RuntimeError(f"Pass --unity with the path to Unity {version}. Tried {editor}")
        with unity_lock(source), tempfile.TemporaryDirectory(prefix="studio-capture-") as temp:
            scratch = Path(temp, project.name)
            copy_project(project, scratch, args.target)
            print(f"Capturing {args.target} on Xvfb. Logs and images are in {output}", flush=True)
            exited = run_editor(editor, scratch, output, args.timeout)
        report = read_manifest(output)
        if exited:
            failed = next((row for row in report["captures"] if row["status"] == "failed"), None)
            detail = f". {failed['name']}: {failed['detail']}" if failed else ""
            raise RuntimeError(f"Unity or Xvfb exited with status {exited}{detail}")
        if "editorVersion" not in report:
            raise ValueError("Unity exited without writing the capture manifest")
        if report.get("editorVersion") != version:
            raise ValueError(f"Expected Unity {version} in the capture manifest")
        check_captures(output, report, args.target)
    except (OSError, RuntimeError, ValueError, KeyError, IndexError, subprocess.SubprocessError, KeyboardInterrupt) as exc:
        error = f"{type(exc).__name__}: {exc}"
        try:
            report = read_manifest(output)
        except (OSError, ValueError):
            pass
        report.update(status="failed", reason=error)
    (output / "manifest.json").write_text(json.dumps(report, indent=2) + "\n")
    if error:
        print(f"{error}. See {output / 'manifest.json'}, launcher.log and editor.log when present.", file=sys.stderr)
        return 1
    print(f"Captured {len(report['captures'])} images. See {output / 'manifest.json'}.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
