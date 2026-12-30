import ctypes
import hashlib
import importlib.util
import json
import os
from pathlib import Path
import signal
import struct
import subprocess
import tempfile
import unittest
from unittest.mock import Mock, patch
import zlib


script = Path(__file__).resolve().parents[1] / "capture-designer.py"
spec = importlib.util.spec_from_file_location("capture_designer", script)
capture = importlib.util.module_from_spec(spec)
spec.loader.exec_module(capture)


def write_project(project, packages):
    for name in ("Assets", "Packages", "ProjectSettings"):
        (project / name).mkdir(parents=True)
    (project / "Packages/manifest.json").write_text(json.dumps({"dependencies": packages}))


class CaptureTargetsTests(unittest.TestCase):
    def test_relative_lock_is_below_the_selected_checkout(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            caller, source = root / "caller", root / "selected"
            caller.mkdir()
            source.mkdir()
            relative = Path("shared locks/capture.lock")
            expected = source / relative
            expected.mkdir(parents=True)
            previous = Path.cwd()
            try:
                os.chdir(caller)
                with patch.dict(os.environ, {"STUDIO_UNITY_LOCK": str(relative)}):
                    with self.assertRaisesRegex(RuntimeError, "already held"):
                        with capture.unity_lock(source):
                            self.fail("capture entered with the selected checkout locked")
                    self.assertTrue(expected.is_dir())
                    self.assertFalse((caller / relative).exists())
                    expected.rmdir()
                    with capture.unity_lock(source):
                        self.assertTrue(expected.is_dir())
                        self.assertFalse((caller / relative).exists())
                    self.assertFalse(expected.exists())
            finally:
                os.chdir(previous)

    def test_default_and_absolute_lock_paths_are_unchanged(self):
        with tempfile.TemporaryDirectory() as directory:
            source = Path(directory) / "selected"
            source.mkdir()
            default = source / "Logs/s/unity.lock"
            with patch.dict(os.environ):
                os.environ.pop("STUDIO_UNITY_LOCK", None)
                with capture.unity_lock(source):
                    self.assertTrue(default.is_dir())
                self.assertFalse(default.exists())
            with patch.dict(os.environ, {"STUDIO_UNITY_LOCK": ""}):
                with capture.unity_lock(source):
                    self.assertTrue(default.is_dir())
                self.assertFalse(default.exists())
            absolute = Path(directory) / "shared.lock"
            with patch.dict(os.environ, {"STUDIO_UNITY_LOCK": str(absolute)}):
                with capture.unity_lock(source):
                    self.assertTrue(absolute.is_dir())
                    self.assertFalse(default.exists())
                self.assertFalse(absolute.exists())

    def test_needle_stages_only_its_project_and_package_without_models(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            source = root / "checkout/libs/needle-cs/unity"
            project = source / "NeedleDemo"
            package = source / "com.needle.inference"
            write_project(project, {"com.needle.inference": "file:../../com.needle.inference"})
            (project / "Assets/NeedlePlayground.unity").write_text("stage existing scene")
            (project / "Assets/StreamingAssets").mkdir()
            (project / "Assets/StreamingAssets/needle3.cact").write_bytes(b"excluded")
            (package / "Runtime").mkdir(parents=True)
            (package / "package.json").write_text('{"name":"com.needle.inference"}')
            (package / "Runtime/Needle.dll").write_bytes(b"plugin fixture")
            (package / "Runtime/whistle.cact").write_bytes(b"excluded")
            (source / "unrelated-project").mkdir()

            scratch = root / "scratch/NeedleDemo"
            capture.copy_project(project, scratch, "needle")

            self.assertTrue((scratch / "Assets/NeedlePlayground.unity").is_file())
            helper = (scratch / "Assets/Editor/StudioDesignerCapture.cs").read_text()
            self.assertFalse(helper.startswith("#define STUDIO_CAPTURE_TIMELINE"))
            self.assertTrue((scratch.parent / "com.needle.inference/Runtime/Needle.dll").is_file())
            self.assertFalse((scratch.parent / "unrelated-project").exists())
            self.assertFalse(list(scratch.parent.rglob("*.cact")))

    def test_typed_order_only_stages_the_verified_squad_model(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            library = root / "libs/needle-cs"
            project = library / "unity/NeedleDemo"
            write_project(project, {"com.needle.inference": "file:../../com.needle.inference"})
            (project.parent / "com.needle.inference").mkdir()
            (library / "tools").mkdir()
            (library / "ref/hf").mkdir(parents=True)
            model = library / "ref/hf/needle3.cact"
            model.write_bytes(b"model")
            (library / "ref/hf/voice.cact").write_bytes(b"exclude")
            digest = hashlib.sha256(model.read_bytes()).hexdigest()
            (library / "tools/ref.lock").write_text(f"file {digest} 5 needle3 needle3.cact hf/needle3.cact")
            scratch = root / "capture/NeedleDemo"
            capture.copy_project(project, scratch, "needle-order")
            staged = scratch / "Assets/StreamingAssets/needle3.cact"
            self.assertEqual(staged.read_bytes(), b"model")
            self.assertEqual(list(scratch.parent.rglob("*.cact")), [staged])
            self.assertTrue((scratch / "Assets/Editor/StudioNeedleCapture.cs").exists())
            model.write_bytes(b"wrong")
            other = root / "invalid/NeedleDemo"
            with self.assertRaisesRegex(ValueError, "does not match"):
                capture.copy_project(project, other, "needle-order")
            self.assertEqual(list(other.parent.rglob("*.cact")), [])

    def test_studio_stages_its_timeline_helper_and_rejects_short_reports(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            project = root / "checkout"
            write_project(project, {})
            scratch = root / "scratch"
            capture.copy_project(project, scratch, "studio")
            helper = (scratch / "Assets/Editor/StudioDesignerCapture.cs").read_text()
            self.assertTrue(helper.startswith("#define STUDIO_CAPTURE_TIMELINE\n"))
            report = {"status": "complete", "target": "studio", "captures": [
                {"name": name, "status": "captured"} for name in (
                    "walk-program", "motion-scale", "ui-progress", "gi-profile", "showcase",
                    "bond-rules", "py-bodies", "humanoid-clip-switcher")
            ]}
            with patch.object(capture, "check_png") as check_png:
                capture.check_captures(scratch, report, "studio")
                self.assertEqual(8, check_png.call_count)
                check_png.assert_any_call(scratch / "gi-profile.png")
                report["captures"][-1]["name"] = "different-view"
                with self.assertRaisesRegex(ValueError, "planned views"):
                    capture.check_captures(scratch, report, "studio")
                report["captures"].pop()
                with self.assertRaisesRegex(ValueError, "8 views"):
                    capture.check_captures(scratch, report, "studio")

    def test_needle_report_is_separate_from_studio(self):
        report = {"status": "complete", "target": "needle", "captures": [
            {"name": "needle-controller", "status": "captured"}
        ]}
        with patch.object(capture, "check_png") as check_png:
            capture.check_captures(Path("/capture"), report, "needle")
            check_png.assert_called_once_with(Path("/capture/needle-controller.png"))
            with self.assertRaisesRegex(ValueError, "studio capture plan"):
                capture.check_captures(Path("/capture"), report, "studio")


class XvfbLaunchTests(unittest.TestCase):
    def test_launch_discards_the_inherited_graphics_session(self):
        inherited = {"DISPLAY": ":0", "XAUTHORITY": "/desktop/Xauthority", "WAYLAND_DISPLAY": "wayland-0",
                     "WAYLAND_SOCKET": "10", "XDG_SESSION_TYPE": "wayland", "XDG_RUNTIME_DIR": "/run/user/1000"}
        with patch.dict(os.environ, inherited):
            env = capture.capture_environment(Path("/capture"), Path("/private/Xauthority"))
        self.assertEqual("x11", env["XDG_SESSION_TYPE"])
        self.assertEqual("x11", env["GDK_BACKEND"])
        self.assertEqual("/run/user/1000", env["XDG_RUNTIME_DIR"])
        self.assertEqual("/private/Xauthority", env["STUDIO_CAPTURE_XAUTHORITY"])
        self.assertTrue(set(env).isdisjoint({"DISPLAY", "XAUTHORITY", "WAYLAND_DISPLAY", "WAYLAND_SOCKET"}))

    def test_batch_camera_capture_requests_graphics_and_a_separate_helper(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            project = root / "project"
            scratch = root / "scratch/clone"
            output = root / "out"
            output.mkdir()
            write_project(project, {})
            capture.copy_project(project, scratch, "scenes")
            self.assertTrue((scratch / "Assets/Editor/StudioSceneCapture.cs").is_file())
            self.assertFalse((scratch / "Assets/Editor/StudioDesignerCapture.cs").exists())
            with patch.object(capture.subprocess, "Popen") as launch:
                launch.return_value.wait.return_value = 0
                capture.run_editor(Path("/Unity"), scratch, output, 10, "scenes")
                command = launch.call_args.args[0]
                self.assertIn("-batchmode", command)
                self.assertIn("-force-glcore", command)
                self.assertNotIn("-force-vulkan", command)
                self.assertEqual(command[command.index("-job-worker-count") + 1], "1")
                self.assertNotIn("-nographics", command)
                self.assertNotIn("-quit", command)
                self.assertIn("StudioSceneCapture.Run", command)

    def test_only_the_linux_ui_panel_capture_restricts_workers(self):
        for target in ("studio", "needle", "needle-order"):
            with self.subTest(target=target), tempfile.TemporaryDirectory() as folder:
                root = Path(folder)
                with patch.object(capture.sys, "platform", "linux"), patch.object(capture.subprocess, "Popen") as launch:
                    launch.return_value.wait.return_value = 0
                    capture.run_editor(Path("/Unity"), root / "clone", root, 10, target)
                    command = launch.call_args.args[0]
                    self.assertIn("-force-vulkan", command)
                    self.assertNotIn("-job-worker-count", command)

    def test_windows_scene_capture_runs_only_the_batch_editor(self):
        with tempfile.TemporaryDirectory() as folder:
            output = Path(folder)
            editor = Path("C:/Program Files/Unity/Editor/Unity.exe")
            scratch = output / "temporary project"
            with patch.object(capture.sys, "platform", "win32"), patch.object(capture.subprocess, "run") as launch:
                launch.return_value.returncode = 7
                self.assertEqual(capture.run_editor(editor, scratch, output, 900, "scenes"), 7)
                with self.assertRaisesRegex(ValueError, "batch camera"):
                    capture.run_editor(editor, scratch, output, 900, "needle")
                launch.assert_called_once()
                command = launch.call_args.args[0]
                self.assertEqual(command[0], str(editor))
                self.assertIn("-batchmode", command)
                self.assertIn("-force-d3d11", command)
                self.assertNotIn("-job-worker-count", command)
                self.assertIn("StudioSceneCapture.Run", command)
                self.assertEqual(command[command.index("-projectPath") + 1], str(scratch))
                self.assertNotIn("-nographics", command)
                self.assertEqual(launch.call_args.kwargs["timeout"], 900)
                self.assertEqual(launch.call_args.kwargs["env"]["STUDIO_CAPTURE_OUTPUT"], str(output))

    def test_timeout_collects_diagnostics_before_killing_the_display(self):
        with tempfile.TemporaryDirectory() as folder:
            private = Path(folder, "private")
            private.mkdir()
            output = Path(folder, "capture")
            output.mkdir()
            process = Mock(pid=42)
            process.wait.side_effect = [subprocess.TimeoutExpired("unity", 1), -9]
            events = []

            def diagnose(*args):
                self.assertEqual(args[:3], (output, private / "capture-display", private / "Xauthority"))
                events.append("inspect")

            with patch.object(capture.subprocess, "Popen", return_value=process) as launch, \
                 patch.object(capture, "diagnose_failure", side_effect=diagnose), \
                 patch.object(capture.os, "killpg", side_effect=lambda *args: events.append(args)):
                with self.assertRaisesRegex(TimeoutError, "after 1 seconds on Xvfb"):
                    capture.run_editor(Path("/Unity"), private / "project", output, 1)

            self.assertEqual(["inspect", (42, signal.SIGKILL)], events)
            command = launch.call_args.args[0]
            self.assertIn("launch_on_xvfb", command)
            self.assertIn(str(output / "xvfb.log"), command)
            self.assertTrue(launch.call_args.kwargs["start_new_session"])

    def test_diagnostics_uses_only_the_recorded_private_display(self):
        with tempfile.TemporaryDirectory() as folder:
            output = Path(folder)
            display = output / "capture-display"
            authority = output / "Xauthority"
            authority.touch()
            display.write_text("example.org:90")
            with patch.object(capture.subprocess, "run") as inspect:
                capture.diagnose_failure(output, display, authority, "Unity failed")
                inspect.assert_not_called()
                (output / "xvfb-diagnostics.log").unlink()
                display.write_text(":90")
                inspect.return_value = Mock(returncode=0)
                capture.diagnose_failure(output, display, authority, "Unity failed")
                self.assertEqual(":90", inspect.call_args.kwargs["env"]["DISPLAY"])
                self.assertEqual(str(authority), inspect.call_args.kwargs["env"]["XAUTHORITY"])
                self.assertEqual(8, inspect.call_args.kwargs["timeout"])

    def test_x11_diagnostic_png_preserves_channel_order_and_stride(self):
        raw = ctypes.create_string_buffer(bytes.fromhex("0000ffff 00ff00ff 00000000 ff0000ff ffffffff 00000000"))
        image = capture.XImage(width=2, height=2, format=2, data=ctypes.addressof(raw), depth=24,
                               bytes_per_line=12, bits_per_pixel=32, red=0xff0000, green=0xff00, blue=0xff)
        with tempfile.TemporaryDirectory() as folder, patch.object(capture, "RESOLUTION", (2, 2)):
            output = Path(folder, "xvfb-failure.png")
            capture.write_x11_png(image, output)
            capture.check_png(output)
            png = output.read_bytes()
            size = struct.unpack_from(">I", png, 33)[0]
            self.assertEqual(bytes.fromhex("00 ff0000 00ff00 00 0000ff ffffff"), zlib.decompress(png[41:41 + size]))
