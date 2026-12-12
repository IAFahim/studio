import hashlib
import json
import math
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tarfile
import tempfile
from xml.parsers import expat

CASE = "Needle.Unity.PlayMode.Tests.GamePathBench.GamePathStaysOffTheMainThread"
EDITOR = "7000.0.0a22"
REV = "dbac4d68c4de"
FRAME_BUDGET_MS = 1
RECEIPT_LIMIT = 64 * 1024
MARKER = "[needle-gamepath] "


def need(ok, why):
    if not ok:
        raise ValueError(why)


def git(root, *args):
    return subprocess.check_output(["git", "-C", root, *args], text=True).strip()


def canonical_json(obj):
    return json.dumps(obj, sort_keys=True, separators=(",", ":"), allow_nan=False)


def editor_receipt(path):
    version = f"Initialize engine version: {EDITOR} ({REV})"
    seen_version, line_start, collecting = False, True, False
    tail, chunks, size = "", [], 0
    with path.open(errors="replace") as stream:
        while chunk := stream.readline(RECEIPT_LIMIT):
            if line_start and chunk.startswith(version):
                seen_version = True
            line_start = chunk.endswith("\n")
            if collecting:
                data = chunk
            else:
                _, found, suffix = (tail + chunk).partition(MARKER)
                if found:
                    need(not chunks, "game-path log and JSON do not match")
                data = suffix if found else None
            if data is not None:
                size += len(data)
                need(size <= RECEIPT_LIMIT, "game-path log receipt exceeds 64 Ki characters")
                chunks.append(data)
            collecting = data is not None and not line_start
            tail = "" if line_start else chunk[1 - len(MARKER):]
    need(seen_version, "wrong or absent Unity editor revision")
    return "".join(chunks) if chunks else None


class PlayModeCase:
    def __init__(self):
        self.passed = None
        self.cases = 0
        self.depth = self.case_depth = self.output_depth = 0
        self.line = ""
        self.embedded = None
        self.parser = expat.ParserCreate(namespace_separator="}")
        self.parser.buffer_text = True
        self.parser.buffer_size = RECEIPT_LIMIT
        self.parser.StartElementHandler = self.start
        self.parser.EndElementHandler = self.end

    def start(self, tag, attrs):
        self.depth += 1
        if self.passed is None:
            self.passed = tag == "test-run" and attrs.get("result") == "Passed"
        if tag == "test-case":
            self.case_depth = self.depth
            self.cases += 1
            self.passed = self.passed and attrs.get("fullname") == CASE and attrs.get("result") == "Passed"
        elif tag == "output" and self.case_depth and self.depth == self.case_depth + 1:
            self.output_depth = self.depth
            self.parser.CharacterDataHandler = self.data
            self.line = ""

    def finish_line(self):
        if self.line is not None and self.line.startswith(MARKER):
            row = json.loads(self.line[len(MARKER):])
            canonical = canonical_json(row)
            need(isinstance(row, dict) and (self.embedded is None or self.embedded == canonical),
                 "conflicting PlayMode case receipt")
            self.embedded = canonical
        self.line = ""

    def data(self, text):
        if self.output_depth != self.depth or not self.output_depth:
            return
        if self.line in ("", None) and "[" not in text:
            self.line = "" if text.endswith("\n") else None
            return
        for idx, part in enumerate(text.split("\n")):
            if idx:
                self.finish_line()
            if self.line is not None:
                self.line += part
                if not self.line.startswith(MARKER) and not MARKER.startswith(self.line):
                    self.line = None
                else:
                    need(len(self.line) <= RECEIPT_LIMIT + len(MARKER), "PlayMode case receipt exceeds 64 Ki characters")

    def end(self, tag):
        if self.depth == self.output_depth:
            self.finish_line()
            self.output_depth = 0
            self.parser.CharacterDataHandler = None
        if self.depth == self.case_depth:
            self.case_depth = 0
        self.depth -= 1

    def read(self, path):
        with path.open("rb") as stream:
            self.parser.ParseFile(stream)
        need(self.passed and self.cases == 1, "missing exact passing PlayMode case")


def poll_ranks_possible(poll, values):
    success = iter(sorted(values))
    value = next(success, None)
    n, start, lo = poll["n"], 0, 0
    for rank, hi in (((n - 1) // 2, poll["p50"]), (n - 1 - n // 100, poll["p99"]), (n - 1, poll["max"])):
        if rank < start:
            if hi != lo:
                return False
            continue
        for lower, slots in ((lo, rank - start), (hi, 1)):
            while slots and value is not None and lower <= value <= hi:
                value = next(success, None)
                slots -= 1
        start, lo = rank + 1, hi
    return value is None


def check_pairs(r):
    if "worst_main_thread_ask" not in r and "ask_timeline" not in r:
        return
    n, poll, submit, total = r["asks"], r["poll_us"], r["submit_us"], r["main_thread_us_per_ask"]

    def number(x):
        need(type(x) in (float, int) and 0 <= x <= 10**22 and round(x, 3) == x, "invalid ask time")
        return x

    def pair(row):
        need(type(row) is dict and type(row.get("index_zero_based")) is int
             and 0 <= row["index_zero_based"] < n, "invalid ask index")
        a, b = number(row.get("submit_us")), number(row.get("successful_poll_us"))
        need(a <= submit["max"] and b <= poll["max"], "ask outside timing range")
        return a, b

    worst = r.get("worst_main_thread_ask")
    parts = pair(worst)
    need(abs(sum(parts) - total["max"]) <= .0015, "inconsistent worst ask")
    if "ask_timeline" not in r:
        return
    rows = r["ask_timeline"]
    need(type(rows) is list and len(rows) == n, "incomplete ask timeline")
    values = [pair(row) for row in rows]
    times = [number(row.get("submit_at_ms")) for row in rows]
    need(all(row["index_zero_based"] == i for i, row in enumerate(rows)) and times == sorted(times),
         "out-of-order ask timeline")
    need(values[worst["index_zero_based"]] == parts, "wrong worst ask witness")
    submits = sorted(a for a, b in values)
    sums = sorted(a + b for a, b in values)
    for k, i in (("p50", (n - 1) // 2), ("p99", n - 1 - n // 100), ("max", n - 1)):
        need(submit[k] == submits[i], "inconsistent submit rank")
        need(abs(total[k] - sums[i]) <= .0015, "inconsistent paired ask rank")
    need(poll_ranks_possible(poll, (b for a, b in values)), "inconsistent successful polls")


def receipts(folder):
    logged = editor_receipt(folder / "editor.log")
    case = PlayModeCase()
    case.read(folder / "playmode.xml")
    with (folder / "gamepath.json").open() as stream:
        payload = stream.read(RECEIPT_LIMIT + 1)
    need(len(payload) <= RECEIPT_LIMIT, "game-path JSON receipt exceeds 64 Ki characters")
    r = json.loads(payload)
    canonical = canonical_json(r)
    need(logged is not None and canonical_json(json.loads(logged)) == canonical, "game-path log and JSON do not match")
    need(case.embedded is None or case.embedded == canonical, "PlayMode case and JSON do not match")
    need(r["schema"] == "needle.unity-gamepath/1" and all(type(r[k]) is int and r[k] == v for k, v in
         (("threads", 4), ("rounds", 5), ("asks", 40), ("failed", 0), ("main_thread_alloc_bytes", 0))),
         "expected 40 successful asks, four threads and zero managed bytes")
    def count(key):
        n = r[key]["n"]
        need(type(n) is int, f"invalid {key} sample count")
        return n
    need(all(count(k) == r["asks"] for k in ("submit_us", "main_thread_us_per_ask", "frames_per_ask", "engine_ms"))
         and count("frame_work_idle_ms") == 240
         and count("poll_us") == count("frame_work_busy_ms") >= r["asks"], "inconsistent game-path sample counts")
    median, p99, maximum = (r["frames_per_ask"][key] for key in ("p50", "p99", "max"))
    need(all(type(n) is int for n in (median, p99, maximum)) and 1 <= median <= p99 == maximum,
         "invalid frames-per-ask ranks")
    half = r["asks"] // 2
    need(half - 1 + half * median + maximum <= count("poll_us") <= half * (median + maximum),
         "inconsistent total busy frames")
    engine = r["engine_ms"]
    # The producer formats signed 64-bit elapsed ticks as ms (0.###); 10**22 leaves room for rounding.
    need(all(type(engine.get(k)) in (int, float) for k in ("p50", "p99", "max"))
         and 0 <= engine["p50"] <= engine["p99"] == engine["max"] <= 10**22
         and all(round(engine[k], 3) == engine[k] for k in ("p50", "p99", "max")), "invalid engine timings")
    t = r["main_thread_us_per_ask"]
    need(all(type(t[k]) in (int, float) and math.isfinite(t[k]) for k in ("p50", "p99", "max"))
         and 0 < t["p50"] <= t["p99"] == t["max"], "invalid 40-ask timing")
    submit = r["submit_us"]
    need(all(type(submit[k]) in (int, float) and 0 <= submit[k] <= t[k] for k in ("p50", "p99", "max"))
         and submit["p50"] <= submit["p99"] == submit["max"], "inconsistent submit and main-thread timings")
    poll = r["poll_us"]
    need(all(type(poll.get(k)) in (int, float) for k in ("p50", "p99", "max"))
         and 0 <= poll["p50"] <= poll["p99"] <= poll["max"] < math.inf, "invalid poll timings")
    need(count("poll_us") >= 100 or poll["p99"] == poll["max"], "inconsistent poll p99 and maximum")
    polls, asks = count("poll_us"), r["asks"]
    need(polls != asks or poll["p50"] <= t["p50"] and poll["max"] <= t["max"],
         "completion poll exceeds its ask rank")
    # Through two empty polls, the upper halves of submits and completions must overlap.
    need(polls > asks + 2 or submit["p50"] + poll["p50"] <= t["max"] + .0015,
         "ask maximum below paired submit and completion medians")
    need(polls > asks + 1 or t["p50"] <= submit["max"] + poll["p50"] + .0015,
         "ask median exceeds maximum submit plus poll median")
    need(polls > 2 * asks or poll["p50"] <= t["max"], "poll median exceeds every ask")
    need(all(t[k] <= submit[k] + poll["max"] + .0015 for k in ("p50", "max")),
         "main-thread timing exceeds submit plus poll")
    need(max(submit["p99"], poll["p99"]) <= FRAME_BUDGET_MS * 1000, "submit or poll p99 exceeds the frame budget")
    # At least half + 1 asks are at or above the lower median. If each of
    # those exceeds max submit plus poll p99, that many polls exceed p99.
    need(count("poll_us") // 100 >= half + 1 or t["p50"] <= submit["max"] + poll["p99"] + .0015,
         "inconsistent ask median and poll p99")
    check_pairs(r)
    targets = r["targets"]
    def target(key, goal):
        v = targets[key]
        n = v["measured"]
        need(v["target"] == goal and type(v["met"]) is bool and type(n) in (float, int) and math.isfinite(n)
             and n > 0 and (n == goal or v["met"] == (n < goal)), f"invalid {key} target")
        return n, "met" if v["met"] else "missed"
    ask, outcome = target("main_thread_us_per_ask_p99", 20)
    ratio, frame = target("frame_work_p99_busy_over_idle", 1.1)
    idle, busy = r["frame_work_idle_ms"], r["frame_work_busy_ms"]
    for sample in (idle, busy):
        mid, high, peak = (sample.get(k) for k in ("p50", "p99", "max"))
        need(all(type(v) in (float, int) for v in (mid, high, peak))
             and 0 <= mid <= high <= peak < math.inf and (sample["n"] >= 100 or high == peak),
             "invalid frame-work ranks")
    i, b = idle["p99"], busy["p99"]
    need(all(type(v) in (float, int) and math.isfinite(v) and v > 0 for v in (i, b))
         and abs(b - ratio*i) <= .0005 * (1 + ratio + i) + .00000026, "inconsistent rounded frame-work ratio")
    # At a displayed 1.1x, either verdict is possible only while the rounded p99 intervals overlap.
    if ratio == 1.1 and (frame == "met") != (b <= ratio * i):
        need(abs(b - ratio * i) <= .0005 * (1 + ratio) + 1e-14 * max(i, b), "inconsistent frame-work target verdict")
    need(ask == t["p99"] and targets["zero_main_thread_alloc"]["met"] is True, "inconsistent game-path receipt")
    return (f"40 asks, 4 threads; main-thread p50/p99 {t['p50']}/{ask} us (20 us {outcome}); 0 B; "
            f"frame p99 {ratio}x (1.10x {frame}); engine p50/p99 {engine['p50']}/{engine['p99']} ms")


def measure(name, studio):
    need(re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9._-]{0,63}", name) and re.fullmatch(r"[0-9a-f]{40}", studio),
         "invalid run name or Studio pin")
    overrides = [key for key in ("NEEDLE_FORCE_BURST", "NEEDLE_SPIN_US") if key in os.environ]
    need(not overrides, "unset diagnostic overrides in the ci container for the baseline: " + ", ".join(overrides))
    os.environ.update(GIT_NO_LAZY_FETCH="1", GIT_NO_REPLACE_OBJECTS="1", GIT_ALLOW_PROTOCOL="")
    root, home = Path.cwd(), Path.home()
    row = git(root, "ls-tree", studio, "libs/needle-cs")
    match = re.fullmatch(r"160000 commit ([0-9a-f]{40})\tlibs/needle-cs", row)
    need(match, "missing Needle gitlink")
    needle, src = match[1], root / "libs/needle-cs"
    need(Path(git(src, "rev-parse", "--show-toplevel")).resolve() == src.resolve() and
         git(src, "rev-parse", "--verify", needle + "^{commit}") == needle, "pinned Needle checkout unavailable")
    editor = home / "Unity/Hub/Editor" / EDITOR / "Editor/Unity"
    need(editor.is_file() and os.access(editor, os.X_OK), f"missing licensed Studio editor: {editor}")
    out = Path(tempfile.mkdtemp(prefix=f"gate-{name}-", dir=home))
    print(f"NeedleDemo: studio {studio} needle {needle}; receipts: {out}", flush=True)
    with tempfile.TemporaryDirectory(prefix="project-", dir=out) as scratch:
        work = Path(scratch)
        archive = work / "project.tar"
        git(src, "archive", "-o", str(archive), needle, "unity/NeedleDemo", "unity/com.needle.inference",
            "tools/ref.lock", "tools/game_tools.json")
        with tarfile.open(archive) as ar:
            ar.extractall(work, filter="data")
        rows = [line.split() for line in (work / "tools/ref.lock").read_text().splitlines()
                if line.split()[-3:] == ["needle3", "needle3.cact", "hf/needle3.cact"]]
        need(len(rows) == 1 and rows[0][0] == "file" and len(rows[0]) == 6, "bad Needle model lock")
        model = work / "needle3.cact"
        cached = home / "needle-ref/hf/needle3.cact"
        shutil.copyfile(cached if cached.is_file() else src / "ref/hf/needle3.cact", model)
        with model.open("rb") as stream:
            digest = hashlib.file_digest(stream, "sha256").hexdigest()
        need(digest == rows[0][1] and model.stat().st_size == int(rows[0][2]), "wrong cached Needle model")
        (out / "pins.txt").write_text(f"studio={studio}\nneedle={needle}\nmodel_sha256={digest}\neditor={EDITOR} ({REV})\nNEEDLE_FORCE_BURST=unset\nNEEDLE_SPIN_US=unset\n")
        env = dict(os.environ, NEEDLE_REQUIRE_MODEL="1", NEEDLE_MODEL=str(model), NEEDLE_GAME_TOOLS=str(work / "tools/game_tools.json"),
                   NEEDLE_GAMEPATH_OUT=str(out / "gamepath.json"), NEEDLE_THREADS="4", NEEDLE_REPS="5", NEEDLE_FRAME_BUDGET_MS=str(FRAME_BUDGET_MS))
        project = work / "unity/NeedleDemo"
        def dependencies():
            hashes = {}
            for path in ("manifest.json", "packages-lock.json"):
                try:
                    hashes[path] = hashlib.sha256((project / "Packages" / path).read_bytes()).hexdigest()
                except FileNotFoundError:
                    hashes[path] = {"status": "missing"}
                except OSError as exc:
                    hashes[path] = {"status": "unreadable", "errno": exc.errno}
            return hashes
        receipt = out / "import.json"
        before = dependencies()
        provenance = dict(source_version=(project / "ProjectSettings/ProjectVersion.txt").read_text().strip(),
                          before=before, after=None)
        receipt.write_text(json.dumps(provenance, indent=2))
        need(all(isinstance(value, str) for value in before.values()), "missing or unreadable project dependencies; see import.json")
        succeeded = False
        try:
            subprocess.run([editor, "-batchmode", "-nographics", "-projectPath", project, "-runTests",
                            "-testPlatform", "PlayMode", "-testFilter", CASE, "-testResults", out / "playmode.xml",
                            "-logFile", out / "editor.log"], env=env, check=True, timeout=3600)
            succeeded = True
        finally:
            try:
                provenance["after"] = dependencies()
                pending = receipt.with_suffix(".tmp")
                pending.write_text(json.dumps(provenance, indent=2))
                pending.replace(receipt)
            except OSError as exc:
                if succeeded:
                    raise
                print(f"NeedleDemo: could not finalize import.json: {exc}", file=sys.stderr)
        need(before == provenance["after"], "import changed project dependencies; see import.json (not a comparable baseline)")
        print(receipts(out))


if __name__ == "__main__":
    try:
        measure(*sys.argv[1:])
    except subprocess.CalledProcessError as exc:
        print(f"NeedleDemo: subprocess failed ({exc.returncode})", file=sys.stderr)
        sys.exit(exc.returncode if exc.returncode > 0 else 128 - exc.returncode)
    except (OSError, ValueError, TypeError, KeyError, expat.ExpatError, tarfile.TarError, subprocess.TimeoutExpired) as exc:
        sys.exit(f"NeedleDemo: {exc}")
