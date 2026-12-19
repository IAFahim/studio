import importlib.util
import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch


script = Path(__file__).resolve().parents[1] / "capture-designer.py"
spec = importlib.util.spec_from_file_location("capture_designer", script)
capture = importlib.util.module_from_spec(spec)
spec.loader.exec_module(capture)


def write_project(project, packages):
    for name in ("Assets", "Packages", "ProjectSettings"):
        (project / name).mkdir(parents=True)
    (project / "Packages/manifest.json").write_text(json.dumps({"dependencies": packages}))


class CaptureTargetsTests(unittest.TestCase):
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
