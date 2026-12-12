import json
from pathlib import Path
import runpy
import tempfile
import unittest

CHECKER = runpy.run_path(str(Path(__file__).resolve().parents[1] / "needle-demo.py"))


def receipt(pairs, empty=()):
    def fmt(x):
        return round(x, 3)

    def stats(values):
        samples = sorted(values)
        n = len(samples)
        return dict(n=n, p50=fmt(samples[(n - 1) // 2]), p99=fmt(samples[n - 1 - n // 100]), max=fmt(samples[-1]))

    n = len(pairs)
    submit, completion = zip(*pairs)
    totals = [a + b for a, b in pairs]
    timeline = [dict(index_zero_based=i, submit_at_ms=10 * i, submit_us=fmt(a), successful_poll_us=fmt(b))
                for i, (a, b) in enumerate(pairs)]
    worst = max(range(n), key=totals.__getitem__)
    return dict(
        schema="needle.unity-gamepath/1", asks=n, rounds=5, threads=4, failed=0, main_thread_alloc_bytes=0,
        submit_us=stats(submit), poll_us=stats((*completion, *empty)), main_thread_us_per_ask=stats(totals),
        frames_per_ask=stats([1] * (n - 1) + [1 + len(empty)]), engine_ms=stats([1] * n),
        frame_work_idle_ms=stats([.5] * 240), frame_work_busy_ms=stats([.515] * (n + len(empty))),
        worst_main_thread_ask={k: v for k, v in timeline[worst].items() if k != "submit_at_ms"},
        ask_timeline=timeline,
        targets=dict(main_thread_us_per_ask_p99=dict(target=20, measured=fmt(totals[worst]), met=totals[worst] <= 20),
                     zero_main_thread_alloc=dict(met=True),
                     frame_work_p99_busy_over_idle=dict(target=1.1, measured=1.03, met=True)))


class ReceiptTimeline(unittest.TestCase):
    def verify(self, result):
        body = json.dumps(result)
        line = CHECKER["MARKER"] + body
        version = f'Initialize engine version: {CHECKER["EDITOR"]} ({CHECKER["REV"]})'
        with tempfile.TemporaryDirectory() as temp:
            p = Path(temp)
            (p / "gamepath.json").write_text(body)
            (p / "editor.log").write_text(version + "\n" + line + "\n")
            (p / "playmode.xml").write_text(
                f'<test-run result="Passed"><test-case fullname="{CHECKER["CASE"]}" result="Passed">'
                f'<output><![CDATA[{line}]]></output></test-case></test-run>')
            return CHECKER["receipts"](p)

    def test_rejects_mispaired_median_or_max_without_touching_worst_witness(self):
        max_pairs = [(10, 10)] + [(2, 2)] * 37 + [(14, 2), (2, 14)]
        median_pairs = [(2, 2)] * 18 + [(2, 8), (8, 2)] + [(8, 8)] * 19 + [(9, 10)]
        for pairs, a, b, summary in ((max_pairs, 38, 39, "4/20"), (median_pairs, 18, 19, "10/19")):
            with self.subTest(summary=summary):
                d = receipt(pairs)
                self.assertIn(f"p50/p99 {summary} us (20 us met)", self.verify(d))
                x, y = (d["ask_timeline"][i] for i in (a, b))
                k = "successful_poll_us"
                x[k], y[k] = y[k], x[k]
                with self.assertRaisesRegex(ValueError, "inconsistent paired ask rank"):
                    self.verify(d)

    def test_formats_and_rounded_target_tie(self):
        for a, b, verdict in ((19.99949, .00049, "met"), (19.99951, .00051, "missed")):
            d = receipt([(2, 2)] * 39 + [(a, b)], empty=(25,))
            for field in (None, "ask_timeline", "worst_main_thread_ask"):
                with self.subTest(verdict=verdict, without=field):
                    if field:
                        del d[field]
                    self.assertIn(f"p50/p99 4/20.0 us (20 us {verdict})", self.verify(d))

    def test_rejects_poll_ranks_that_need_more_empty_polls(self):
        hundred = receipt([(2, 2)] * 39 + [(2, 1200)], empty=(2,) * 60)
        forty_one = receipt([(2, 1)] * 20 + [(2, 3)] * 20, empty=(2,))
        for d, changes, expected in ((hundred, dict(max=1300), "4/1202 us (20 us missed)"),
                                     (forty_one, dict(p99=4, max=4), "3/5 us (20 us met)")):
            with self.subTest(polls=d["poll_us"]["n"]):
                self.assertIn("p50/p99 " + expected, self.verify(d))
                d["poll_us"].update(changes)
                with self.assertRaisesRegex(ValueError, "inconsistent successful polls"):
                    self.verify(d)

    def test_rejects_nonmonotonic_timeline_and_wrong_witness(self):
        d = receipt([(10, 10)] + [(2, 2)] * 39)
        d["ask_timeline"][1]["submit_at_ms"] = 30
        with self.assertRaisesRegex(ValueError, "out-of-order ask timeline"):
            self.verify(d)
        d["ask_timeline"][1]["submit_at_ms"] = 10
        d["worst_main_thread_ask"]["index_zero_based"] = 1
        with self.assertRaisesRegex(ValueError, "wrong worst ask witness"):
            self.verify(d)


if __name__ == "__main__":
    unittest.main()
