#!/usr/bin/env python3
import argparse
from contextlib import contextmanager
import json
import os
from pathlib import Path
import shutil
import signal
import subprocess
import sys
import tempfile


ROOT = Path(__file__).resolve().parents[1]
RESOLUTION = (1920, 1080)


def copy_project(source, scratch):
    def reject_links(directory, names):
        for name in names:
            path = Path(directory, name)
            if path.is_symlink():
                raise ValueError(f"Cannot copy a symbolic link into the capture project: {path}")
        return [".git"]

    def copy(relative):
        location = source / relative
        if not location.is_dir() or location.resolve() != location:
            raise ValueError(f"Expected a local directory at {location}")
        shutil.copytree(location, scratch / relative, ignore=reject_links)

    for directory in ("Assets", "Packages", "ProjectSettings"):
        copy(Path(directory))
    manifest = json.loads((source / "Packages/manifest.json").read_text())
    for address in dict.fromkeys(manifest["dependencies"].values()):
        if not address.startswith("file:"):
            continue
        package = Path(os.path.abspath(source / "Packages" / address.removeprefix("file:")))
        if not package.is_relative_to(source / "libs") or not (package / "package.json").is_file():
            raise ValueError(f"Initialize the Studio library package at {package}")
        copy(package.relative_to(source))
    helpers = scratch / "Assets/Editor"
    helpers.mkdir(exist_ok=True)
    with (helpers / "StudioDesignerCapture.cs").open("xb") as destination:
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
    display = f"-screen 0 {RESOLUTION[0]}x{RESOLUTION[1]}x24 -nolisten tcp"
    command = [
        "xvfb-run", "--auto-servernum", "--server-args", display, str(editor),
        "-force-vulkan", "-projectPath", str(scratch),
        "-executeMethod", "StudioDesignerCapture.Run",
        "-logFile", str(output / "editor.log"),
    ]
    env = dict(os.environ, STUDIO_CAPTURE_OUTPUT=str(output), TMPDIR=str(scratch.parent),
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


def check_captures(output, report):
    captures = report["captures"]
    if report["status"] != "complete" or not captures:
        raise ValueError("The Editor did not complete the capture plan")
    names = set()
    for row in captures:
        name = row["name"]
        if row["status"] != "captured" or not name or Path(name).name != name or name in names:
            raise ValueError(f"Incomplete or invalid capture row: {row}")
        names.add(name)
        image = output / (name + ".png")
        inspect = subprocess.run(
            ["identify", "-format", "%m %w %h %k", str(image)],
            capture_output=True, text=True, check=True, timeout=15,
        ).stdout.split()
        if inspect[:3] != ["PNG", *map(str, RESOLUTION)] or len(inspect) != 4 or int(inspect[3]) < 16:
            raise ValueError(f"{image.name} is not a populated {RESOLUTION[0]}x{RESOLUTION[1]} PNG")


def main():
    parser = argparse.ArgumentParser(description="Capture Studio's built demos on a dedicated Linux Xvfb display.")
    parser.add_argument("output", type=Path, help="new directory outside the source checkout")
    parser.add_argument("--project", type=Path, default=ROOT, help="Studio checkout after ./s d")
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
        for program in ("xvfb-run", "Xvfb", "xauth", "import", "identify"):
            if not shutil.which(program):
                raise RuntimeError(f"Missing executable: {program}")
        version_file = source / "ProjectSettings/ProjectVersion.txt"
        version = version_file.read_text().splitlines()[0].split(": ", 1)[1]
        editor = args.unity or os.environ.get("UNITY")
        editor = Path(editor or Path.home() / f"Unity/Hub/Editor/{version}/Editor/Unity").resolve()
        if not editor.is_file() or not os.access(editor, os.X_OK):
            raise RuntimeError(f"Pass --unity with the path to Unity {version}. Tried {editor}")
        with unity_lock(source), tempfile.TemporaryDirectory(prefix="studio-capture-") as temp:
            scratch = Path(temp, "Studio")
            copy_project(source, scratch)
            print(f"Capturing on Xvfb. Logs and images are in {output}", flush=True)
            exited = run_editor(editor, scratch, output, args.timeout)
        report = read_manifest(output)
        if exited:
            raise RuntimeError(f"Unity or Xvfb exited with status {exited}")
        if "editorVersion" not in report:
            raise ValueError("Unity exited without writing the capture manifest")
        if report.get("editorVersion") != version:
            raise ValueError(f"Expected Unity {version} in the capture manifest")
        check_captures(output, report)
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
