import importlib.util
from pathlib import Path
from types import SimpleNamespace
import struct
import tempfile
import unittest
from unittest.mock import patch

file = Path(__file__).resolve().parents[1] / "phone" / "playtest.py"
spec = importlib.util.spec_from_file_location("playtest", file)
runner = importlib.util.module_from_spec(spec)
spec.loader.exec_module(runner)


class PhoneRunnerTests(unittest.TestCase):
    def test_only_a_low_memory_stop_before_the_first_scene_allows_retry(self):
        stop = "APP_CMD_RESUME(12)\nAPP_CMD_LOW_MEMORY(10)\nAPP_CMD_STOP(15)"
        self.assertTrue(runner.startup_paused(stop))
        self.assertFalse(runner.startup_paused("APP_CMD_STOP(15)"))
        self.assertFalse(runner.startup_paused(stop + "\nAPP_CMD_RESUME(12)"))
        self.assertFalse(runner.startup_paused("PHONE scenes 32 opening 19\n" + stop))

    def test_second_stop_fails_with_both_logs_intact(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            args = SimpleNamespace(offline=False, logs=root, reverse=True)
            attempts = []

            def paused(index, log, reverse):
                attempts.append((index, reverse))
                log.write_text(str(len(attempts)))
                raise runner.StartupPaused("paused")

            with patch.object(runner, "play", paused), self.assertRaises(runner.StartupPaused):
                runner.check_demo(19, "Stage.unity", args)
            self.assertEqual(attempts, [(19, True), (19, True)])
            self.assertEqual((root / "android-19.log").read_text(), "2")
            self.assertEqual(next(root.glob("android-19.paused-*.log")).read_text(), "1")

    def replay(self, turns, sizes=None, reverse=True):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            args = SimpleNamespace(offline=True, logs=root, reverse=reverse, shots=root)
            lines = ["PHONE scenes 32 opening 19 Stage.unity"]
            for name in turns:
                size = "720x1570" if name == "Portrait" else "1570x720"
                lines.append(f"PHONE saved demo-19-{name}.png {size}")
            (root / "android-19.log").write_text("\n".join(lines))
            with patch.object(runner, "check_frame", side_effect=sizes or ["720x1570", "1570x720", "1570x720"]), \
                    patch.object(runner, "adb", side_effect=AssertionError("Offline replay must stay local")):
                runner.check_demo(19, "Stage.unity", args)

    def test_field_build_indices_come_from_the_launcher(self):
        self.assertEqual(runner.field_scenes("PHONE_FIELDS 11 12 17 18\n"), {11, 12, 17, 18})
        self.assertEqual(runner.field_scenes("PHONE_SCENE 15 Crowd.unity"), set())

    def test_field_requires_cells_and_live_entities(self):
        runner.check_field("Scenes/Crowd.unity", "PHONE field Crowd cells=True")
        runner.check_field("Scenes/Read.unity", "PHONE field Read markers=600 cells=True")
        for report in ("", "PHONE field Read markers=0 cells=True", "PHONE field Read markers=600 cells=False",
                       "PHONE field Stealth markers=5 cells=True"):
            with self.subTest(report=report), self.assertRaisesRegex(ValueError, "markers for Read"):
                runner.check_field("Scenes/Read.unity", report)

    def test_reverse_requires_portrait_between_landscapes(self):
        self.replay(["Portrait", "LandscapeLeft", "Portrait", "LandscapeRight"])
        self.replay(["Portrait", "LandscapeLeft", "Portrait", "LandscapeRight"], reverse=False)
        with self.assertRaisesRegex(ValueError, "rotation sequence"):
            self.replay(["Portrait", "Portrait", "LandscapeLeft", "LandscapeRight"])

    def test_landscape_size_must_match_the_current_capture_log(self):
        with self.assertRaisesRegex(ValueError, "1570x720"):
            self.replay(["Portrait", "LandscapeLeft"], ["720x1570", "1280x720"], reverse=False)

    def test_panel_bounds_ignore_the_bottom_watermark_and_account_for_the_border(self):
        with patch.object(runner.subprocess, "check_output", return_value="450x440+561+141") as magick:
            runner.check_timeline_panel("phone-Basics.png", "1570x720")
            self.assertIn("100%x95%+0+0", magick.call_args.args[0])
        with patch.object(runner.subprocess, "check_output", return_value="540x600+91+486"):
            runner.check_timeline_panel("phone-Hud-portrait.png", "720x1570")

    def test_panel_must_be_visible_and_centred_after_a_flip(self):
        for size, bounds in [("1570x720", "449x440+41+46"), ("720x1570", "541x601+53+53"),
                             ("720x1570", "12x30+354+768"), ("1570x720", "0x0+0+0")]:
            with self.subTest(bounds=bounds), patch.object(runner.subprocess, "check_output", return_value=bounds):
                with self.assertRaises(ValueError):
                    runner.check_timeline_panel("phone-Hud.png", size)

    def test_transparent_right_side_rejects_a_full_width_png(self):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "phone-Stage.png"
            path.write_bytes(b"\x89PNG\r\n\x1a\n\x00\x00\x00\rIHDR" + struct.pack(">II", 1570, 720))
            with patch.object(runner.subprocess, "check_output", return_value="0") as magick:
                with self.assertRaisesRegex(ValueError, "Right side"):
                    runner.check_frame(path, False)
                args = magick.call_args.args[0]
                self.assertEqual(args[args.index("-crop") + 1], "392x360+1046+180")
            with patch.object(runner.subprocess, "check_output", return_value="1"):
                self.assertEqual(runner.check_frame(path, False), "1570x720")

    def test_opaque_blank_right_half_rejects_a_full_width_png(self):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "phone-Stage.png"
            for width, height, expected in [(1570, 720, "785x576+785+72"), (720, 1570, "360x1256+360+157")]:
                with self.subTest(width=width):
                    path.write_bytes(b"\x89PNG\r\n\x1a\n\x00\x00\x00\rIHDR" + struct.pack(">II", width, height))
                    with patch.object(runner.subprocess, "check_output", side_effect=["1", "0"]) as magick:
                        with self.assertRaisesRegex(ValueError, "blank"):
                            runner.check_frame(path, width < height)
                        args = magick.call_args.args[0]
                        self.assertEqual(args[args.index("-crop") + 1], expected)
                        self.assertIn("%[fx:standard_deviation]", args)
                    with patch.object(runner.subprocess, "check_output", side_effect=["1", "0.066938"]):
                        self.assertEqual(runner.check_frame(path, width < height), f"{width}x{height}")

    def test_rendering_errors_never_restart_the_app(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            args = SimpleNamespace(offline=False, logs=root, reverse=True)
            (root / "android-19.log").write_text(" E Unity : PHONE rotation timed out")
            with patch.object(runner, "play") as play, self.assertRaisesRegex(RuntimeError, "rotation"):
                runner.check_demo(19, "Stage.unity", args)
            play.assert_called_once()
