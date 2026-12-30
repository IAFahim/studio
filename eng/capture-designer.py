#!/usr/bin/env python3
import argparse
from contextlib import contextmanager
import ctypes
import hashlib
import json
import os
from pathlib import Path
import re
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
    "needle-order": {"needle-hold", "needle-move"},
    "scenes": {"showcase", "motion-matching", "bond-rules", "py-bodies", "humanoid-clip-switcher"},
}


BATCH_HELPERS = {"scenes": "StudioSceneCapture", "needle-order": "StudioNeedleCapture"}


def stage_needle_model(library, scratch):
    model = library / "ref/hf/needle3.cact"
    rows = (library / "tools/ref.lock").read_text(encoding="utf-8").splitlines()
    matches = [row.split() for row in rows if row.startswith("file ") and row.split()[-1] == "hf/needle3.cact"]
    if len(matches) != 1 or len(matches[0]) != 6 or not model.is_file() or model.resolve() != model:
        raise ValueError("Expected the pinned Needle model. Run bash tools/fetch.sh in libs/needle-cs.")
    _, digest, size, _, _, _ = matches[0]
    destination = scratch / "Assets/StreamingAssets"
    destination.mkdir()
    copied = destination / model.name
    sha = hashlib.sha256()
    with model.open("rb") as source, copied.open("xb") as output:
        for block in iter(lambda: source.read(1024 * 1024), b""):
            sha.update(block)
            output.write(block)
    if copied.stat().st_size != int(size) or sha.hexdigest() != digest:
        copied.unlink()
        raise ValueError("Needle model does not match tools/ref.lock")


def copy_project(source, scratch, target):
    needle = target in {"needle", "needle-order"}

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
    if target == "needle-order":
        stage_needle_model(source.parent.parent, scratch)
    helpers = scratch / "Assets/Editor"
    helpers.mkdir(parents=True, exist_ok=True)
    name = BATCH_HELPERS.get(target, "StudioDesignerCapture") + ".cs"
    with (helpers / name).open("xb") as destination:
        if target == "studio":
            destination.write(b"#define STUDIO_CAPTURE_TIMELINE\n")
        destination.write((ROOT / "eng" / name).read_bytes())


@contextmanager
def unity_lock(source):
    lock = (source / Path(os.environ.get("STUDIO_UNITY_LOCK", "Logs/s/unity.lock"))).resolve()
    lock.parent.mkdir(parents=True, exist_ok=True)
    try:
        lock.mkdir()
    except FileExistsError:
        raise RuntimeError(f"The Unity lock is already held at {lock}") from None
    try:
        yield
    finally:
        lock.rmdir()


def capture_environment(output, authority):
    size = f"{RESOLUTION[0]}x{RESOLUTION[1]}"
    env = dict(os.environ, STUDIO_CAPTURE_OUTPUT=str(output), TMPDIR=str(authority.parent),
               STUDIO_CAPTURE_XAUTHORITY=str(authority), STUDIO_CAPTURE_SIZE=size,
               XDG_SESSION_TYPE="x11", GDK_BACKEND="x11", QT_QPA_PLATFORM="xcb")
    for name in ("DISPLAY", "XAUTHORITY", "WAYLAND_DISPLAY", "WAYLAND_SOCKET"):
        env.pop(name, None)
    return env


def internal_command(entry, *args):
    return [sys.executable, "-c", "import runpy, sys; sys.exit(runpy.run_path(sys.argv[1])[sys.argv[2]](*sys.argv[3:]))",
            str(Path(__file__).resolve()), entry, *map(str, args)]


def launch_on_xvfb(display_file, authority, output, *editor_command):
    name = os.environ.get("DISPLAY", "")
    if not re.fullmatch(r":[0-9]+", name) or os.environ.get("XAUTHORITY") != authority:
        raise RuntimeError("xvfb-run did not provide the expected local display and private Xauthority file.")
    with Path(display_file).open("x") as display:
        display.write(name)
    print(f"Unity launch on dedicated Xvfb {name} with XDG_SESSION_TYPE={os.environ['XDG_SESSION_TYPE']}", flush=True)
    result = subprocess.run(editor_command).returncode
    try:
        status = read_manifest(Path(output)).get("status")
    except (OSError, ValueError):
        status = "unreadable"
    if result or status != "complete":
        diagnose_failure(Path(output), Path(display_file), Path(authority),
                         f"Unity exited with status {result}, capture manifest status {status}")
    return result


def diagnose_failure(output, display_file, authority, reason):
    try:
        log = (output / "xvfb-diagnostics.log").open("x", encoding="utf-8")
    except OSError:
        return
    with log:
        print(reason, file=log, flush=True)
        try:
            if not display_file.is_file():
                print("xvfb-run did not start the Editor wrapper. See xvfb.log and launcher.log.", file=log)
                return
            name = display_file.read_text()
            if not re.fullmatch(r":[0-9]+", name) or not authority.is_file():
                print("The dedicated Xvfb display or its authority file is unavailable.", file=log)
                return
            env = dict(capture_environment(output, authority), DISPLAY=name, XAUTHORITY=str(authority))
            command = internal_command("inspect_xvfb", name, authority, output / "xvfb-failure.png")
            result = subprocess.run(command, env=env, stdout=log, stderr=subprocess.STDOUT, timeout=8)
            if result.returncode:
                print(f"Xvfb diagnostics exited with status {result.returncode}.", file=log)
        except (OSError, subprocess.SubprocessError) as error:
            print(f"Xvfb diagnostics could not finish: {error}", file=log)


class XImage(ctypes.Structure):
    _fields_ = [(name, ctypes.c_int) for name in ("width", "height", "x_offset", "format")] + [
        ("data", ctypes.c_void_p),
    ] + [(name, ctypes.c_int) for name in ("byte_order", "bitmap_unit", "bitmap_bit_order", "bitmap_pad",
                                          "depth", "bytes_per_line", "bits_per_pixel")] + [
        (name, ctypes.c_ulong) for name in ("red", "green", "blue")
    ]


def load_x11():
    library = ctypes.CDLL("libX11.so.6")
    pointer, window, integer = ctypes.c_void_p, ctypes.c_ulong, ctypes.c_int
    image = ctypes.POINTER(XImage)
    for name, result, *arguments in (
        ("XOpenDisplay", pointer, ctypes.c_char_p),
        ("XCloseDisplay", integer, pointer),
        ("XDefaultScreen", integer, pointer),
        ("XRootWindow", window, pointer, integer),
        ("XDisplayWidth", integer, pointer, integer),
        ("XDisplayHeight", integer, pointer, integer),
        ("XGetImage", image, pointer, window, integer, integer, ctypes.c_uint, ctypes.c_uint, window, integer),
        ("XDestroyImage", integer, image),
        ("XQueryTree", integer, pointer, window, ctypes.POINTER(window), ctypes.POINTER(window),
         ctypes.POINTER(ctypes.POINTER(window)), ctypes.POINTER(ctypes.c_uint)),
        ("XFetchName", integer, pointer, window, ctypes.POINTER(pointer)),
        ("XFree", integer, pointer),
    ):
        function = getattr(library, name)
        function.restype = result
        function.argtypes = arguments
    return library


def write_x11_png(image, output):
    width, height = RESOLUTION
    if ((image.width, image.height) != RESOLUTION or image.x_offset != 0 or image.format != 2 or
            image.depth != 24 or image.bits_per_pixel != 32 or image.byte_order != 0 or not image.data or
            image.bytes_per_line < width * 4 or (image.red, image.green, image.blue) != (0xff0000, 0xff00, 0xff)):
        raise ValueError("Xvfb diagnostics expected a 24-bit, little-endian BGRX screen image.")
    raw = ctypes.string_at(image.data, image.bytes_per_line * height)
    pixels = bytearray(width * 3)
    rows = bytearray()
    for y in range(height):
        start = y * image.bytes_per_line
        row = raw[start:start + width * 4]
        pixels[0::3], pixels[1::3], pixels[2::3] = row[2::4], row[1::4], row[0::4]
        rows.extend(b"\0")
        rows.extend(pixels)

    def chunk(kind, payload):
        return struct.pack(">I", len(payload)) + kind + payload + struct.pack(">I", zlib.crc32(kind + payload))

    header = struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0)
    with Path(output).open("xb") as png:
        png.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) + chunk(b"IDAT", zlib.compress(rows)) + chunk(b"IEND", b""))


def inspect_xvfb(name, authority, output):
    if (not re.fullmatch(r":[0-9]+", name) or os.environ.get("DISPLAY") != name or
            os.environ.get("XAUTHORITY") != authority or os.environ.get("STUDIO_CAPTURE_XAUTHORITY") != authority or
            not Path(authority).is_file()):
        raise RuntimeError("Xvfb diagnostics require the display and authority from the capture launcher.")
    library = load_x11()
    display = library.XOpenDisplay(name.encode())
    if not display:
        raise RuntimeError(f"Could not open the dedicated Xvfb display {name}.")
    try:
        screen = library.XDefaultScreen(display)
        root = library.XRootWindow(display, screen)
        size = library.XDisplayWidth(display, screen), library.XDisplayHeight(display, screen)
        if size != RESOLUTION:
            raise ValueError(f"Unexpected dedicated Xvfb screen size: {size}.")
        print(f"Dedicated Xvfb display {name}, {size[0]}x{size[1]}", flush=True)
        image = library.XGetImage(display, root, 0, 0, *size, 0xffffff, 2)
        if not image:
            raise RuntimeError("Could not read the dedicated Xvfb root image.")
        try:
            write_x11_png(image.contents, output)
        finally:
            library.XDestroyImage(image)
        print(f"Diagnostic image: {output}", flush=True)
        returned_root, parent, count = ctypes.c_ulong(), ctypes.c_ulong(), ctypes.c_uint()
        windows = ctypes.POINTER(ctypes.c_ulong)()
        if library.XQueryTree(display, root, ctypes.byref(returned_root), ctypes.byref(parent),
                              ctypes.byref(windows), ctypes.byref(count)):
            try:
                print(f"Top-level X11 windows: {count.value}", flush=True)
                for index in range(min(count.value, 64)):
                    title = ctypes.c_void_p()
                    if library.XFetchName(display, windows[index], ctypes.byref(title)) and title.value:
                        try:
                            value = ctypes.string_at(title).decode("utf-8", "replace")
                            print(f"  0x{windows[index]:x} {value[:500]!r}", flush=True)
                        finally:
                            library.XFree(title)
            finally:
                if windows:
                    library.XFree(windows)
    finally:
        library.XCloseDisplay(display)


def run_editor(editor, scratch, output, seconds, target="studio"):
    method = BATCH_HELPERS.get(target, "StudioDesignerCapture") + ".Run"
    if sys.platform == "win32":
        if target not in BATCH_HELPERS:
            raise ValueError("Windows supports batch camera renders only")
        command = [str(editor), "-batchmode", "-force-d3d11", "-projectPath", str(scratch),
                   "-executeMethod", method, "-logFile", str(output / "editor.log")]
        with (output / "launcher.log").open("wb") as log:
            return subprocess.run(command, timeout=seconds, env=dict(os.environ, STUDIO_CAPTURE_OUTPUT=str(output)),
                                  stdout=log, stderr=subprocess.STDOUT).returncode
    size = f"{RESOLUTION[0]}x{RESOLUTION[1]}"
    display = f"-screen 0 {size}x24 -nolisten tcp"
    authority = scratch.parent / "Xauthority"
    display_file = scratch.parent / "capture-display"
    authority.touch(mode=0o600, exist_ok=False)
    scenes = target in BATCH_HELPERS
    graphics = ["-force-glcore", "-job-worker-count", "1"] if target == "scenes" else ["-force-vulkan"]
    editor_command = [str(editor), *(["-batchmode"] if scenes else []),
        *graphics, "-projectPath", str(scratch),
        "-executeMethod", method,
        "-logFile", str(output / "editor.log"),
    ]
    command = ["xvfb-run", "--auto-servernum", "--auth-file", str(authority),
               "--server-args", display, "--error-file", str(output / "xvfb.log"),
               *internal_command("launch_on_xvfb", display_file, authority, output, *editor_command)]
    with (output / "launcher.log").open("wb") as launcher_log:
        process = subprocess.Popen(command, env=capture_environment(output, authority), stdout=launcher_log, stderr=subprocess.STDOUT,
                                   start_new_session=True)
        try:
            result = process.wait(timeout=seconds)
            if result:
                diagnose_failure(output, display_file, authority, f"Capture launcher exited with status {result}")
            return result
        except (subprocess.TimeoutExpired, KeyboardInterrupt) as exc:
            try:
                if isinstance(exc, subprocess.TimeoutExpired):
                    diagnose_failure(output, display_file, authority, f"Unity timed out after {seconds} seconds")
            finally:
                try:
                    os.killpg(process.pid, signal.SIGKILL)
                except ProcessLookupError:
                    pass
                process.wait()
            if isinstance(exc, subprocess.TimeoutExpired):
                raise TimeoutError(f"Unity did not exit after {seconds} seconds on Xvfb") from None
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
    parser = argparse.ArgumentParser(description="Capture Studio cameras on Windows or Linux, or Editor windows on a dedicated Linux Xvfb display.")
    parser.add_argument("output", type=Path, help="new directory outside the source checkout")
    parser.add_argument("--project", type=Path, default=ROOT, help="Studio checkout with initialized libraries")
    parser.add_argument("--target", choices=CAPTURE_NAMES, default="studio",
                        help="Studio Editor windows, batch cameras, NeedleDemo Inspector or a typed Needle order")
    parser.add_argument("--unity", type=Path, help="absolute path to a licensed Unity executable")
    parser.add_argument("--timeout", type=int, default=900, help="maximum Unity runtime in seconds")
    args = parser.parse_args()
    source = args.project.resolve()
    output = args.output.resolve()
    if sys.platform != "linux" and not (sys.platform == "win32" and args.target in BATCH_HELPERS):
        parser.error("Use Linux for Editor windows or Windows or Linux for --target scenes or needle-order.")
    if output.is_relative_to(source) or args.timeout < 1:
        parser.error("Use a new output directory outside the checkout and a positive timeout.")
    try:
        output.mkdir(parents=True)
    except OSError as exc:
        parser.error(str(exc))
    error = None
    report = {"status": "failed", "captures": []}
    try:
        for program in (("xvfb-run", "Xvfb", "xauth") if sys.platform == "linux" else ()):
            if not shutil.which(program):
                raise RuntimeError(f"Missing executable: {program}")
        project = source / "libs/needle-cs/unity/NeedleDemo" if args.target in {"needle", "needle-order"} else source
        version_file = project / "ProjectSettings/ProjectVersion.txt"
        version = version_file.read_text().splitlines()[0].split(": ", 1)[1]
        editor = args.unity or os.environ.get("UNITY")
        if not editor and sys.platform == "win32":
            editor = Path(os.environ["ProgramFiles"]) / f"Unity/Hub/Editor/{version}/Editor/Unity.exe"
        editor = Path(editor or Path.home() / f"Unity/Hub/Editor/{version}/Editor/Unity").resolve()
        if editor.is_dir():
            editor /= "Editor/Unity.exe" if sys.platform == "win32" else "Editor/Unity"
        if not editor.is_file() or not os.access(editor, os.X_OK):
            raise RuntimeError(f"Pass --unity with the path to Unity {version}. Tried {editor}")
        with unity_lock(source), tempfile.TemporaryDirectory(prefix="studio-capture-") as temp:
            scratch = Path(temp, project.name)
            copy_project(project, scratch, args.target)
            print(f"Capturing {args.target} on {sys.platform}. Logs and images are in {output}", flush=True)
            exited = run_editor(editor, scratch, output, args.timeout, args.target)
        report = read_manifest(output)
        if exited:
            failed = next((row for row in report["captures"] if row["status"] == "failed"), None)
            detail = f". {failed['name']}: {failed['detail']}" if failed else ""
            raise RuntimeError(f"Capture process exited with status {exited}{detail}")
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
        print(f"{error}. See {output / 'manifest.json'} and the capture logs in that directory.", file=sys.stderr)
        return 1
    print(f"Captured {len(report['captures'])} images. See {output / 'manifest.json'}.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
