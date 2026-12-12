import hashlib
import json
import os
from pathlib import Path
import subprocess
import tempfile
import unittest

LLM = Path(__file__).resolve().parents[1]
CASE = "Needle.Unity.PlayMode.Tests.GamePathBench.GamePathStaysOffTheMainThread"
EDIT = "7000.0.0a22"
DATA = dict(schema="needle.unity-gamepath/1", asks=40, threads=4, rounds=5, failed=0, main_thread_alloc_bytes=0,
            submit_us=dict(n=40, p50=3, p99=12, max=12), engine_ms=dict(n=40, p50=80, p99=190, max=190), frames_per_ask=dict(n=40, p50=30, p99=40, max=40), poll_us=dict(n=1200, p50=.1, p99=3, max=25),
            frame_work_idle_ms=dict(p50=.45, p99=.500, max=9, n=240), frame_work_busy_ms=dict(p50=.45, p99=.515, max=9, n=1200),
            main_thread_us_per_ask=dict(p50=6, p99=22, max=22, n=40), targets=dict(
            main_thread_us_per_ask_p99=dict(target=20, measured=22, met=False), zero_main_thread_alloc=dict(met=True),
            frame_work_p99_busy_over_idle=dict(target=1.1, measured=1.03, met=True)))


def write(path, content, executable=False):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(content)
    if executable:
        path.chmod(0o755)


def git(path, *args):
    return subprocess.check_output(["git", "-C", path, "-c", "user.name=Test", "-c", "user.email=test@example.invalid", *args],
                                   text=True, stderr=subprocess.DEVNULL).strip()


class Gate(unittest.TestCase):
    def test_gate(self):
        with tempfile.TemporaryDirectory() as temp:
            host = Path(temp)
            ci = host / "ci-home"
            studio = ci / "studio"
            needle = studio / "libs/needle-cs"
            needle.mkdir(parents=True)
            git(needle, "init", "-q")
            write(needle / "unity/NeedleDemo/Assets/demo", "pinned")
            write(needle / "unity/com.needle.inference/package.json", "{}")
            write(needle / "tools/game_tools.json", "[]")
            write(needle / "unity/NeedleDemo/ProjectSettings/ProjectVersion.txt", "m_EditorVersion: 7000.0.0a16")
            for path in ("manifest.json", "packages-lock.json"):
                write(needle / "unity/NeedleDemo/Packages" / path, '{"dependencies":{}}')
            sha = hashlib.sha256(b"model").hexdigest()
            write(needle / "tools/ref.lock", f"file {sha} 5 needle3 needle3.cact hf/needle3.cact\n")
            git(needle, "add", ".")
            git(needle, "commit", "-qm", "pinned inputs")
            pin = git(needle, "rev-parse", "HEAD")
            write(needle / "unity/NeedleDemo/Assets/demo", "uncommitted")
            git(studio, "init", "-q")
            write(studio / "eng/llm/needle-demo.py", (LLM / "needle-demo.py").read_text())
            git(studio, "add", "eng", "libs/needle-cs")
            git(studio, "commit", "-qm", "selected project")
            git(studio, "update-ref", "refs/remotes/origin/main", "HEAD")
            write(studio / "eng/llm/needle-demo.py", "raise SystemExit(77)")
            write(ci / "needle-ref/hf/needle3.cact", "model")
            write(host / "bin/pgrep", "#!/bin/sh\nexit 1\n", True)
            write(host / "bin/docker", """#!/bin/bash
set -eu
[[ "$1 $2 $3 $4" == 'exec -i -u runner' ]]
while [[ $1 != ci ]]; do shift; done
shift
cd "$HOME/ci-home/studio"
export HOME="$HOME/ci-home"
if [[ ${TEST_MODE:-} == large-* && "$(uname -s)" == Linux ]]; then ulimit -v 98304; fi
unset NEEDLE_FORCE_BURST NEEDLE_SPIN_US
case "${TEST_MODE:-}" in
  env-burst-empty) export NEEDLE_FORCE_BURST= ;;
  env-burst-zero) export NEEDLE_FORCE_BURST=0 ;;
  env-spin) export NEEDLE_SPIN_US=500 ;;
  env-both) export NEEDLE_FORCE_BURST=private_test_value NEEDLE_SPIN_US=500 ;;
esac
exec "$@"
""", True)
            write(ci / f"Unity/Hub/Editor/{EDIT}/Editor/Unity", """#!/usr/bin/env python3
import json, os, sys
from pathlib import Path
a=sys.argv[1:]
def arg(k): return a[a.index(k)+1]
mode=os.getenv("TEST_MODE")
p=Path(arg("-projectPath"))
assert (p / "Assets/demo").read_text()=="pinned" and p.name=="NeedleDemo"
assert arg("-testPlatform")=="PlayMode" and arg("-testFilter")==os.environ["TEST_CASE"]
assert os.environ["NEEDLE_THREADS"]=="4" and os.environ["NEEDLE_REPS"]=="5"
assert Path(os.environ["NEEDLE_MODEL"]).read_bytes()==b"model" and Path(os.environ["NEEDLE_GAME_TOOLS"]).read_text()=="[]"
out = Path(arg("-testResults")).parent
source = json.loads((out / "import.json").read_text())
assert source["after"] is None and source["source_version"] == "m_EditorVersion: 7000.0.0a16"
packages = p / "Packages"
lock = packages / "packages-lock.json"
if mode in ("lock-drift","manifest-drift","drift-exit"):
    changed = lock if mode=="lock-drift" else packages / "manifest.json"
    changed.write_text('{"dependencies":{"test":"changed"}}')
if mode in ("missing-lock","unreadable-lock"):
    lock.unlink()
    if mode=="unreadable-lock":
        lock.mkdir()
if mode=="version-only":
    (p / "ProjectSettings/ProjectVersion.txt").write_text("m_EditorVersion: 7000.0.0a22")
if mode=="finalize-exit":
    (out / "import.tmp").mkdir()
if mode in ("exit","drift-exit","finalize-exit"): sys.exit(17)
if mode=="stale": sys.exit(0)
case=os.environ["TEST_CASE"] if mode!="wrong-case" else "AnotherTest"
Path(arg("-testResults")).write_text('<test-run result="Passed"><test-case result="Passed" fullname="'+case+'"/></test-run>')
if mode in ("large-xml-output", "xml-extra-case", "xml-trailing-error"):
    with Path(arg("-testResults")).open("w") as xml:
        xml.write('<test-run result="Passed"><test-suite><test-case result="Passed" fullname="'+case+'"><output><![CDATA[')
        for _ in range(96 if mode=="large-xml-output" else 1): xml.write("x"*1048576)
        xml.write("]]></output></test-case></test-suite>")
        if mode=="xml-extra-case": xml.write('<test-case result="Passed" fullname="'+case+'"/>')
        xml.write('</test-run>')
        if mode=="xml-trailing-error": xml.write('<')
d=json.loads(os.environ["TEST_DATA"])
if mode=="short": d["main_thread_us_per_ask"]["n"]=39
if mode=="receipt-no-engine": d["engine_ms"] = {"n":40}
if mode=="receipt-engine-negative": d["engine_ms"]["p50"] = -1
if mode=="receipt-engine-boolean": d["engine_ms"]["p50"] = True
if mode=="receipt-engine-overflow": d["engine_ms"].update(p99=10**400, max=10**400)
if mode=="receipt-engine-unrepresentable": d["engine_ms"].update(p99=10**30, max=10**30)
if mode=="receipt-engine-extra-precision": d["engine_ms"]["p50"] = .0001
if mode=="receipt-engine-split": d["engine_ms"]["p99"] = 189
if mode=="receipt-zero-engine": d["engine_ms"].update(p50=0, p99=0, max=0)
if mode=="short-engine": d["engine_ms"]["n"] = 39
if mode=="mismatched-polls": d["poll_us"]["n"] += 1
frame_totals = {"frames-below-floor": 658, "frames-at-floor": 659, "frames-at-ceiling": 1400, "frames-above-ceiling": 1401}
if mode in frame_totals:
    d["poll_us"]["n"] = d["frame_work_busy_ms"]["n"] = frame_totals[mode]
if mode=="fractional-frame-median": d["frames_per_ask"]["p50"] = 30.5
if mode=="frames-rank-mismatch": d["frames_per_ask"]["p99"] = 39
if mode=="submit-median-over-total": d["submit_us"]["p50"]=7
if mode=="submit-over-passing-total":
    d["submit_us"].update(p99=21,max=21)
    d["main_thread_us_per_ask"].update(p99=19,max=19)
    d["targets"]["main_thread_us_per_ask_p99"].update(measured=19,met=True)
if mode=="submit-equals-total": d["submit_us"].update(p50=6,p99=22,max=22)
if mode=="zero-submit":
    d["submit_us"].update(p50=0,p99=0,max=0)
    d["poll_us"]["p99"] = 6
if mode=="poll-missing-quantiles": d["poll_us"].pop("p99")
if mode in ("small-poll-split", "small-poll-tied", "small-poll-over-budget", "hundred-poll-split"):
    polls = 100 if mode=="hundred-poll-split" else 99
    d["frames_per_ask"].update(p50=2,p99=3,max=3)
    d["frame_work_busy_ms"]["n"] = polls
    if polls < 100: d["frame_work_busy_ms"]["max"] = d["frame_work_busy_ms"]["p99"]
    d["poll_us"].update(n=polls,max={"small-poll-tied":3,"small-poll-split":25}.get(mode,1000.001))
    d["main_thread_us_per_ask"].update(p99=14,max=14)
    d["targets"]["main_thread_us_per_ask_p99"].update(measured=14,met=True)
if mode=="poll-over-budget": d["poll_us"].update(p99=1000.001,max=1000.001)
if mode=="submit-over-budget":
    d["submit_us"].update(p99=1000.001,max=1000.001)
    d["main_thread_us_per_ask"].update(p99=1001,max=1001)
    d["targets"]["main_thread_us_per_ask_p99"].update(measured=1001,met=False)
if mode=="rounded-budget": d["poll_us"].update(p50=0,p99=1000,max=1100)
if mode=="total-over-parts":
    d["main_thread_us_per_ask"].update(p99=19,max=19)
    d["targets"]["main_thread_us_per_ask_p99"].update(measured=19,met=True)
    d["poll_us"]["max"]=6
if mode=="median-over-parts":
    d["submit_us"].update(p50=1,p99=22,max=22)
    d["poll_us"]["max"]=4
if mode in ("rounded-parts","over-rounded-parts"):
    total = 18.001 if mode=="rounded-parts" else 18.002
    d["main_thread_us_per_ask"].update(p99=total,max=total)
    d["targets"]["main_thread_us_per_ask_p99"].update(measured=total,met=True)
    d["poll_us"]["max"]=6
if mode=="bad-ratio": d["frame_work_busy_ms"]["p99"]=.590
if mode=="receipt-rank-busy-median": d["frame_work_busy_ms"]["p50"] = .75
if mode=="receipt-rank-idle-max": d["frame_work_idle_ms"]["max"] = .4
if mode=="receipt-rank-tied": d["frame_work_busy_ms"].update(p50=.515, max=.515)
if mode=="receipt-rank-short-max":
    d["frame_work_busy_ms"]["n"] = d["poll_us"]["n"] = 99
    d["frames_per_ask"].update(p50=2, p99=3, max=3)
    d["poll_us"]["p99"] = d["poll_us"]["max"]
if mode.startswith("receipt-frame-"):
    busy, met = {"receipt-frame-false-met": (8.803, True), "receipt-frame-false-miss": (8.797, False),
                 "receipt-frame-real-met": (8.797, True), "receipt-frame-real-miss": (8.803, False),
                 "receipt-frame-tie-met": (8.8, True), "receipt-frame-tie-miss": (8.8, False)}[mode]
    d["frame_work_idle_ms"]["p99"], d["frame_work_busy_ms"]["p99"] = 8, busy
    d["targets"]["frame_work_p99_busy_over_idle"].update(measured=1.1, met=met)
if mode.startswith("receipt-paired-"):
    polls, poll50, ask50, peak = {
        "42-impossible": (42, 11, 15, 16),
        "43-valid": (43, 11, 15, 16),
        "42-valid": (42, 5, 15, 16),
        "round-valid": (42, 11.001, 15, 21),
        "round-impossible": (42, 11.002, 15, 21),
    }[mode.removeprefix("receipt-paired-")]
    d["submit_us"].update(p50=10,p99=10,max=10)
    d["poll_us"].update(n=polls,p50=poll50,p99=max(11,poll50),max=max(11,poll50))
    d["frames_per_ask"].update(p50=1,p99=2,max=2)
    d["frame_work_busy_ms"].update(n=polls,max=d["frame_work_busy_ms"]["p99"])
    d["main_thread_us_per_ask"].update(p50=ask50,p99=peak,max=peak)
    d["targets"]["main_thread_us_per_ask_p99"].update(measured=peak,met=peak<=20)
if mode.startswith("receipt-completion-"):
    polls, median, peak, ask = {
        "single-median": (40, 13, 15, 3),
        "single-max": (40, 15, 90, 17),
        "eighty-median": (80, 90, 90, 17),
        "eighty-one-valid": (81, 90, 90, 17),
        "one-empty-valid": (41, 15, 90, 17),
        "single-valid": (40, 15, 15, 17),
        "40-upper": (40, 1, 15, 17),
        "41-upper": (41, 1, 15, 17),
        "42-upper-valid": (42, 1, 15, 17),
        "40-low-valid": (40, 1, 15, 3),
        "41-low-valid": (41, 1, 15, 3),
        "41-rounded-valid": (41, 1, 15, 3.001),
        "40-rounded-impossible": (40, 1, 15, 3.002),
    }[mode.removeprefix("receipt-completion-")]
    frames = (polls + 39) // 40
    d["frames_per_ask"].update(p50=polls//40, p99=frames, max=frames)
    d["frame_work_busy_ms"].update(n=polls, max=d["frame_work_busy_ms"]["p99"])
    d["submit_us"].update(p50=2, p99=2, max=2)
    d["poll_us"].update(n=polls, p50=median, p99=peak, max=peak)
    d["main_thread_us_per_ask"].update(p50=ask, p99=17, max=17)
    d["targets"]["main_thread_us_per_ask_p99"].update(measured=17,met=True)
if mode.startswith("receipt-joint-"):
    polls = {"receipt-joint-before-rank-boundary": 2099, "receipt-joint-at-rank-boundary": 2100}.get(mode, 1200)
    if polls != 1200:
        d["frames_per_ask"].update(p50=45, p99=60, max=60)
    d["frame_work_busy_ms"]["n"] = polls
    d["poll_us"].update(n=polls, p99=999.999, max=1010)
    d["submit_us"].update(p50=900, p99=900, max=900)
    ask_median = {"receipt-joint-at-rounded-tolerance": 1900, "receipt-joint-one-outlier": 905}.get(mode, 1901)
    d["main_thread_us_per_ask"].update(p50=ask_median, p99=1910, max=1910)
    d["targets"]["main_thread_us_per_ask_p99"].update(measured=1910, met=False)
if mode.startswith("receipt-"):
    from xml.sax.saxutils import escape
    embedded = dict(reversed(list(d.items())))
    if mode=="receipt-xml-miss":
        embedded["targets"] = dict(d["targets"], main_thread_us_per_ask_p99=dict(target=20, measured=19, met=True))
    if mode=="receipt-xml-type": embedded["failed"] = False
    xml_row = escape("[needle-gamepath] "+json.dumps(embedded))
    Path(arg("-testResults")).write_text('<test-run result="Passed"><test-case result="Passed" fullname="'+case+'"><output>'+xml_row+'</output></test-case></test-run>')
logged = dict(d, failed=False) if mode=="receipt-log-type" else d
entry="[needle-gamepath] "+json.dumps(logged)
Path(arg("-logFile")).write_text("Initialize engine version: 7000.0.0a22 (dbac4d68c4de)"+chr(10)+(entry if mode!="no-telemetry" else ""))
version="Initialize engine version: 7000.0.0a22 (dbac4d68c4de)"
if mode in ("large-line","late-duplicate","false-version"):
    with Path(arg("-logFile")).open("wb") as log:
        noise, crlf=b"x"*65536, bytes((13,10))
        if mode=="false-version":
            log.write(noise+version.encode()+bytes((10,))+entry.encode())
        else:
            log.write(b"invalid "+bytes((255,))+crlf+version.encode()+crlf)
            log.seek(48*1024*1024, os.SEEK_CUR)
            log.write(crlf+noise[:-7]+entry.encode())
            if mode=="late-duplicate": log.write(crlf+noise[:-7]+entry.encode())
if mode=="oversized-log-receipt":
    with Path(arg("-logFile")).open("a") as log:
        log.write(" "*65536)
if mode in ("large-log","duplicate-log"):
    with Path(arg("-logFile")).open("a") as log:
        log.write(chr(10))
        if mode=="large-log":
            chunk=("x"*1023+chr(10))*1024
            for _ in range(48): log.write(chunk)
        else:
            log.write(entry+chr(10))
if mode=="mismatch": d["targets"]["frame_work_p99_busy_over_idle"].update(measured=1.18, met=False)
Path(os.environ["NEEDLE_GAMEPATH_OUT"]).write_text(json.dumps(d)+(" "*65536 if mode=="oversized-json-receipt" else ""))
""", True)
            env = dict(os.environ, HOME=temp, PATH=str(host / "bin") + ":" + os.environ["PATH"],
                       TEST_CASE=CASE, TEST_DATA=json.dumps(DATA), S_TEST_FILTER="", UNITY="", STUDIO_REF="")
            def run(*args, mode="good"):
                return subprocess.run(["bash", LLM / "gate.sh", *args], env=dict(env, TEST_MODE=mode),
                                      capture_output=True, text=True, timeout=8)
            for args in (("--project", "NeedleDemo"), ("probe", "--project", "Other"), ("probe", "--project", "NeedleDemo", "libs/tl=main")):
                self.assertEqual(run(*args).returncode, 2)
            for mode, keys in (("env-burst-empty", "NEEDLE_FORCE_BURST"), ("env-burst-zero", "NEEDLE_FORCE_BURST"),
                               ("env-spin", "NEEDLE_SPIN_US"), ("env-both", "NEEDLE_FORCE_BURST, NEEDLE_SPIN_US")):
                r = run(mode, "--project", "NeedleDemo", mode=mode)
                self.assertNotEqual(r.returncode, 0)
                self.assertIn("unset diagnostic overrides in the ci container for the baseline: " + keys, r.stderr)
                self.assertNotIn("private_test_value", r.stderr + r.stdout)
                self.assertFalse((ci / "gate.lock").exists())
                self.assertFalse(list(ci.glob(f"gate-{mode}-*")))
            for mode, code, expected in (("good", 0, "engine p50/p99 80/190 ms"),
                                         ("receipt-paired-42-impossible", 1, "submit and completion medians"),
                                         ("receipt-paired-43-valid", 0, "20 us met"),
                                         ("receipt-paired-42-valid", 0, "20 us met"),
                                         ("receipt-paired-round-valid", 0, "20 us missed"),
                                         ("receipt-paired-round-impossible", 1, "submit and completion medians"),
                                         ("receipt-completion-single-median", 1, "completion poll"),
                                         ("receipt-completion-single-max", 1, "completion poll"),
                                         ("receipt-completion-eighty-median", 1, "poll median exceeds"),
                                         ("receipt-completion-eighty-one-valid", 0, "20 us met"),
                                         ("receipt-completion-one-empty-valid", 0, "20 us met"),
                                         ("receipt-completion-single-valid", 0, "20 us met"),
                                         ("receipt-completion-40-upper", 1, "maximum submit plus poll median"),
                                         ("receipt-completion-41-upper", 1, "maximum submit plus poll median"),
                                         ("receipt-completion-42-upper-valid", 0, "20 us met"),
                                         ("receipt-completion-40-low-valid", 0, "20 us met"),
                                         ("receipt-completion-41-low-valid", 0, "20 us met"),
                                         ("receipt-completion-41-rounded-valid", 0, "20 us met"),
                                         ("receipt-completion-40-rounded-impossible", 1, "maximum submit plus poll median"),
                                         ("receipt-rank-busy-median", 1, "frame-work ranks"),
                                         ("receipt-rank-idle-max", 1, "frame-work ranks"),
                                         ("receipt-rank-short-max", 1, "frame-work ranks"),
                                         ("receipt-rank-tied", 0, "1.10x met"),
                                         ("receipt-frame-false-met", 1, "frame-work target verdict"),
                                         ("receipt-frame-false-miss", 1, "frame-work target verdict"),
                                         ("receipt-frame-real-met", 0, "1.10x met"),
                                         ("receipt-frame-real-miss", 0, "1.10x missed"),
                                         ("receipt-frame-tie-met", 0, "1.10x met"),
                                         ("receipt-frame-tie-miss", 0, "1.10x missed"),
                                         ("receipt-no-engine", 1, "invalid engine timings"),
                                         ("receipt-engine-negative", 1, "invalid engine timings"),
                                         ("receipt-engine-split", 1, "invalid engine timings"),
                                         ("receipt-engine-boolean", 1, "invalid engine timings"),
                                         ("receipt-engine-overflow", 1, "invalid engine timings"),
                                         ("receipt-engine-unrepresentable", 1, "invalid engine timings"),
                                         ("receipt-engine-extra-precision", 1, "invalid engine timings"),
                                         ("receipt-zero-engine", 0, "engine p50/p99 0/0 ms"), ("receipt-agree", 0, "20 us missed"),
                                         ("receipt-xml-miss", 1, "PlayMode case and JSON do not match"),
                                         ("receipt-xml-type", 1, "PlayMode case and JSON do not match"),
                                         ("receipt-joint-over-budget", 1, "ask median and poll p99"),
                                         ("receipt-joint-at-rounded-tolerance", 0, "20 us missed"),
                                         ("receipt-joint-before-rank-boundary", 1, "ask median and poll p99"),
                                         ("receipt-joint-at-rank-boundary", 0, "20 us missed"),
                                         ("receipt-joint-one-outlier", 0, "20 us missed"),
                                         ("receipt-log-type", 1, "log and JSON do not match"), ("large-log", 0, "20 us missed"), ("large-line", 0, "20 us missed"),
                                         ("large-xml-output", 0, "20 us missed"), ("xml-extra-case", 1, "exact passing"), ("xml-trailing-error", 1, "line 1"),
                                         ("late-duplicate", 1, "log and JSON"), ("false-version", 1, "wrong or absent Unity editor revision"),
                                         ("oversized-log-receipt", 1, "log receipt exceeds"), ("oversized-json-receipt", 1, "JSON receipt exceeds"), ("duplicate-log", 1, "log and JSON"), ("version-only", 0, "20 us missed"), ("exit", 17, "subprocess failed"),
                                         ("drift-exit", 17, "subprocess failed"), ("finalize-exit", 17, "could not finalize import.json"),
                                         ("missing-lock", 1, "not a comparable baseline"), ("unreadable-lock", 1, "not a comparable baseline"),
                                         ("lock-drift", 1, "import changed project dependencies"), ("manifest-drift", 1, "import changed project dependencies"),
                                         ("wrong-case", 1, "exact passing"), ("stale", 1, "editor.log"), ("short", 1, "sample counts"), ("short-engine", 1, "sample counts"), ("mismatched-polls", 1, "sample counts"),
                                         ("frames-below-floor", 1, "inconsistent total busy frames"), ("frames-at-floor", 0, "20 us missed"),
                                         ("frames-at-ceiling", 0, "20 us missed"), ("frames-above-ceiling", 1, "inconsistent total busy frames"),
                                         ("fractional-frame-median", 1, "invalid frames-per-ask ranks"), ("frames-rank-mismatch", 1, "invalid frames-per-ask ranks"),
                                         ("submit-median-over-total", 1, "submit and main-thread timings"), ("submit-over-passing-total", 1, "submit and main-thread timings"),
                                         ("submit-equals-total", 0, "20 us missed"), ("zero-submit", 0, "20 us missed"),
                                         ("poll-missing-quantiles", 1, "invalid poll timings"),
                                         ("small-poll-over-budget", 1, "inconsistent poll p99"),
                                         ("small-poll-split", 1, "inconsistent poll p99"), ("small-poll-tied", 0, "20 us met"),
                                         ("hundred-poll-split", 0, "20 us met"), ("poll-over-budget", 1, "exceeds the frame budget"),
                                         ("submit-over-budget", 1, "exceeds the frame budget"), ("rounded-budget", 0, "20 us missed"),
                                         ("total-over-parts", 1, "exceeds submit plus poll"), ("median-over-parts", 1, "exceeds submit plus poll"),
                                         ("rounded-parts", 0, "20 us met"), ("over-rounded-parts", 1, "exceeds submit plus poll"),
                                         ("mismatch", 1, "log and JSON"), ("no-telemetry", 1, "log and JSON"), ("bad-ratio", 1, "frame-work ratio")):
                r = run(mode, "--project", "NeedleDemo", mode=mode)
                self.assertEqual(r.returncode, code, r.stdout + r.stderr)
                self.assertIn(expected, r.stdout + r.stderr)
                self.assertFalse((ci / "gate.lock").exists())
                folder, = ci.glob(f"gate-{mode}-*")
                row = json.loads((folder / "import.json").read_text())
                self.assertEqual(row["source_version"], "m_EditorVersion: 7000.0.0a16")
                paths = ("manifest.json", "packages-lock.json")
                expected_hash = hashlib.sha256(b'{"dependencies":{}}').hexdigest()
                self.assertEqual(row["before"], dict.fromkeys(paths, expected_hash))
                after = row["after"]
                if mode == "finalize-exit":
                    self.assertIsNone(after)
                    self.assertIn("subprocess failed (17)", r.stderr)
                elif mode == "missing-lock":
                    self.assertEqual(after["packages-lock.json"], {"status": "missing"})
                elif mode == "unreadable-lock":
                    self.assertEqual(after["packages-lock.json"]["status"], "unreadable")
                elif mode in ("lock-drift", "manifest-drift", "drift-exit"):
                    changed = paths[1] if mode == "lock-drift" else paths[0]
                    digest = hashlib.sha256(b'{"dependencies":{"test":"changed"}}').hexdigest()
                    self.assertEqual(after, row["before"] | {changed: digest})
                else:
                    self.assertEqual(after, row["before"])
                if code:
                    self.assertNotIn("40 asks", r.stdout)
            self.assertEqual(len(list(ci.glob("gate-*/pins.txt"))), 94)
            self.assertTrue(all(pin in p.read_text() for p in ci.glob("gate-*/pins.txt")))
            self.assertTrue(all("NEEDLE_FORCE_BURST=unset\nNEEDLE_SPIN_US=unset\n" in p.read_text()
                                for p in ci.glob("gate-*/pins.txt")))
            self.assertEqual((needle / "unity/NeedleDemo/Assets/demo").read_text(), "uncommitted")
            write(ci / "needle-ref/hf/needle3.cact", "wrong")
            r = run("probe", "--project", "NeedleDemo")
            self.assertNotEqual(r.returncode, 0)
            self.assertIn("wrong cached Needle model", r.stderr)


if __name__ == "__main__":
    unittest.main()
