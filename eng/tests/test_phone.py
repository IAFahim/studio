import importlib.util
from pathlib import Path
from types import SimpleNamespace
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

    def test_rendering_errors_never_restart_the_app(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            args = SimpleNamespace(offline=False, logs=root, reverse=True)
            (root / "android-19.log").write_text(" E Unity : PHONE rotation timed out")
            with patch.object(runner, "play") as play, self.assertRaisesRegex(RuntimeError, "rotation"):
                runner.check_demo(19, "Stage.unity", args)
            play.assert_called_once()
