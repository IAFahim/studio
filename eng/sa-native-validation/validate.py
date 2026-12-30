#!/usr/bin/env python3
import collections
import fcntl
import hashlib
import json
import os
import pathlib
import re
import shutil
import signal
import stat
import subprocess
import sys
import time
import xml.etree.ElementTree as ET

HERE = pathlib.Path(__file__).resolve().parent
CONFIG = json.loads((HERE / "pins.json").read_text(encoding="utf-8"))
BRANCH = "refs/heads/dot/sa-native-90-92-94"
WORKFLOW = ".github/workflows/sa-native-90-92-94.yml"
FAILED_CONTROLLER = "9d9da8eab52eed91d2edfea93668cae598d767fd"
FAILED_CONTROLLER_TREE = "6af0797d198bfa70d64fe0947ccfd4c78d593493"
FILES = {
    WORKFLOW, "eng/sa-native-validation/validate.py",
    "eng/sa-native-validation/pins.json", "eng/sa-native-validation/SaNativeQualificationProbe.cs",
}
SCOPE = ("No live owner project, no package/Editor installation fallback, no protected model data, "
         "no TL/Studio integration, no graphics/player or physical cost claim. All installed core "
         "test asmdefs are Editor-only; no PlayMode zero-test pass. External SA.Inspect.Tests and "
         "optional sample/TL/integration/graphics gates remain separate.")

class Hold(RuntimeError):
    pass

class SafetyStop(RuntimeError):
    pass

def need(condition, message):
    if not condition:
        raise Hold(message)

def safety(condition, message):
    if not condition:
        raise SafetyStop(message)

def dump(path, value):
    pathlib.Path(path).write_text(json.dumps(value, indent=2, sort_keys=True) + "\n", encoding="utf-8")

def digest(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for block in iter(lambda: f.read(1024 * 1024), b""):
            h.update(block)
    return h.hexdigest()

def blob(path):
    data = pathlib.Path(path).read_bytes()
    return hashlib.sha1(b"blob " + str(len(data)).encode() + b"\0" + data).hexdigest()

def git(root, *args):
    return subprocess.check_output(["git", "-C", str(root), *args], text=True,
                                   stderr=subprocess.STDOUT, timeout=60).strip()

def guard_controller(controller):
    e = os.environ
    expected = {
        "GITHUB_REPOSITORY": "IAFahim/studio", "GITHUB_REPOSITORY_ID": CONFIG["studio"]["repo_id"],
        "GITHUB_REPOSITORY_OWNER": "IAFahim", "GITHUB_ACTOR": "IAFahim",
        "GITHUB_TRIGGERING_ACTOR": "IAFahim", "GITHUB_EVENT_NAME": "push",
        "GITHUB_REF": BRANCH, "GITHUB_RUN_ATTEMPT": "1",
    }
    need(all(e.get(k) == v for k, v in expected.items()), "not exact reviewed owner repair push")
    sha = e["GITHUB_SHA"]
    event = json.loads(pathlib.Path(e["GITHUB_EVENT_PATH"]).read_text(encoding="utf-8"))
    need(re.fullmatch(r"[0-9a-f]{40}", sha) and event["created"] is False and
         event["deleted"] is False and event["forced"] is False and event["before"] == FAILED_CONTROLLER and
         event["after"] == sha and event["ref"] == BRANCH and
         event["sender"]["login"] == "IAFahim" and event["repository"]["full_name"] == "IAFahim/studio" and
         str(event["repository"]["id"]) == CONFIG["studio"]["repo_id"], "wrong repair event")
    tip = subprocess.check_output(["git", "ls-remote", "--exit-code", "--refs",
                                  "https://github.com/IAFahim/studio.git", BRANCH],
                                 text=True, stderr=subprocess.STDOUT, timeout=60).strip()
    need(tip == sha + "\t" + BRANCH, "validation branch tip moved")
    need(git(controller, "rev-list", "--parents", "-n", "1", "HEAD") ==
         sha + " " + FAILED_CONTROLLER and
         git(controller, "rev-list", "--parents", "-n", "1", FAILED_CONTROLLER) ==
         FAILED_CONTROLLER + " " + CONFIG["studio"]["sha"], "wrong failed-controller ancestry")
    need(git(controller, "rev-parse", FAILED_CONTROLLER+"^{tree}") == FAILED_CONTROLLER_TREE and
         git(controller, "rev-parse", "HEAD^1^1^{tree}") == CONFIG["studio"]["tree"], "wrong controller base tree")
    repair = {WORKFLOW, "eng/sa-native-validation/validate.py"}
    need(set(git(controller,"diff","--name-status",FAILED_CONTROLLER,"HEAD").splitlines()) == {"M\t"+p for p in repair} and
         set(git(controller,"diff","--name-status",CONFIG["studio"]["sha"],"HEAD").splitlines()) == {"A\t"+p for p in FILES},
         "unexpected route-only controller changes")
    need(not git(controller, "status", "--porcelain", "--untracked-files=all"), "dirty controller")
    for name in FILES:
        p = controller / name
        need(p.is_file() and not p.is_symlink() and git(controller, "ls-tree", "HEAD", name).split()[0] == "100644",
             "unexpected controller file or mode: " + name)
    print("SAQ_CONTROLLER", sha, "reviewed Studio parent", CONFIG["studio"]["sha"], flush=True)

def source_map(root, key):
    pin = CONFIG["sa"][key]
    need(root.is_dir() and not root.is_symlink(), "missing exact source checkout")
    need(git(root, "rev-parse", "HEAD") == pin["sha"] and
         git(root, "rev-parse", "HEAD^{tree}") == pin["tree"] and
         not git(root, "status", "--porcelain", "--untracked-files=all"), "wrong clean SA source checkout " + key)
    for package, tree in pin["package_trees"].items():
        need(git(root, "rev-parse", "HEAD:packages/" + package) == tree, "wrong actual package tree")
    need({p.name for p in root.iterdir()} <= {".git", ".gitattributes", ".gitignore", "packages"} and
         {p.name for p in (root / "packages").iterdir()} == set(CONFIG["packages"]),
         "unexpected materialized source (including external model/project scope)")
    raw = subprocess.check_output(["git", "-C", str(root), "ls-tree", "-r", "-z", "HEAD", "--",
                                   *("packages/" + p for p in CONFIG["packages"])], timeout=60)
    entries = {}
    for line in raw.split(b"\0"):
        if not line:
            continue
        info, rel = line.decode("utf-8").split("\t", 1)
        mode, typ, oid = info.split()
        p = root / rel
        need(mode in ("100644", "100755") and typ == "blob" and p.is_file() and not p.is_symlink(),
             "nonordinary or missing source file " + rel)
        need(blob(p) == oid and not re.search(r"\.(fbx|blend|onnx|safetensors|wav|mp3|mp4|glb|gltf|unitypackage)$", rel, re.I),
             "wrong source bytes or unexpected asset kind " + rel)
        entries[rel] = oid
    need(entries and all(any(p.startswith("packages/" + k + "/") for p in entries) for k in CONFIG["packages"]),
         "incomplete selected package graph")
    for package in CONFIG["packages"]:
        actual = {p.relative_to(root).as_posix() for p in (root / "packages" / package).rglob("*")
                  if p.is_file() or p.is_symlink()}
        wanted = {p for p in entries if p.startswith("packages/" + package + "/")}
        need(actual == wanted, "extra materialized package input")
    print("SAQ_SOURCE", key, pin["sha"], pin["tree"], len(entries), flush=True)
    return entries

def verify_sources(src, out):
    roots = {key: src / key for key in ("base", "90", "92", "94")}
    maps = {key: source_map(root, key) for key, root in roots.items()}
    base = maps["base"]
    for key in ("90", "92", "94"):
        candidate = maps[key]
        delta = {p: candidate.get(p) for p in sorted(set(candidate) | set(base))
                 if candidate.get(p) != base.get(p)}
        need(delta == CONFIG["sa"][key]["delta"], "candidate package changes differ from reviewed diff " + key)
    dump(out / "source-maps.json", maps)
    return roots, maps

def idle():
    uid = os.geteuid()
    for entry in os.scandir("/proc"):
        if not entry.name.isdecimal():
            continue
        p = pathlib.Path(entry.path)
        try:
            name = (p / "comm").read_text(errors="replace").strip()
        except OSError:
            name = None
        try:
            image = os.readlink(p / "exe").removesuffix(" (deleted)")
            executable = os.path.basename(image)
        except OSError:
            executable = None
        if not p.exists():
            continue
        if executable in ("Unity", "Unity.exe") or name == "Unity" or (
            name is not None and name.startswith(("Unity Main", "Unity Editor"))
        ):
            raise SafetyStop("observable active Unity Editor at PID " + entry.name)
        if executable is None and name is not None and name.startswith("Unity"):
            raise SafetyStop("uninspectable relevant Unity process at PID " + entry.name)
        if executable is None and name is None:
            try:
                owner = p.stat().st_uid
            except FileNotFoundError:
                continue
            except OSError:
                raise SafetyStop("ambiguous process identity at PID " + entry.name)
            if owner == uid:
                raise SafetyStop("uninspectable runner-owned process at PID " + entry.name)

def safe_lock_path(value):
    p = pathlib.Path(value)
    safety(p.is_absolute() and p.parent.resolve(strict=True) == p.parent and not p.is_symlink() and
           p.name not in ("", ".", ".."), "unexpected or linked lock path")
    return p

class Machine:
    def __init__(self, out, scratch, work, route):
        self.out = out
        self.scratch = scratch
        self.work = work
        self.lock = safe_lock_path(os.environ.get("STUDIO_UNITY_LOCK") or str(pathlib.Path.home() / ".studio-unity.lock"))
        self.sa_lock = safe_lock_path(os.environ.get("SA_UNITY_LOCK") or "/tmp/sa-unity.lock")
        safety(self.lock == pathlib.Path(route["studio_lock"]) and
               self.sa_lock == pathlib.Path("/tmp/sa-unity.lock"), "unverified Studio or SA lock route")
        safety(self.sa_lock != self.lock and self.sa_lock.parent != self.lock, "overlapping real machine locks")
        self.token = "IAFahim/studio/" + os.environ["GITHUB_RUN_ID"] + "/1/" + os.environ["GITHUB_SHA"]
        self.marker = self.lock / "saq-owner"
        self.held = False
        self.fd = None
        self.uncertain = False
        self.active = False
        self.started = time.monotonic()
        self.editor = None
        self.version = None
        self.revision = None
        self.reserve_failed = False
        self.resource_log = out / "resource-observations.jsonl"
        with self.resource_log.open("x", encoding="utf-8"):
            pass

    def resources(self, phase, pid=None):
        floor = 8 * 1024**3
        mem = dict((line.split(":",1)[0], line.split(":",1)[1].split()[0])
                   for line in pathlib.Path("/proc/meminfo").read_text().splitlines())
        available = int(mem["MemAvailable"]) * 1024
        disks = {"scratch":shutil.disk_usage(self.scratch).free,
                 "reports":shutil.disk_usage(self.out).free,
                 "workspace":shutil.disk_usage(self.work).free}
        ok = available >= floor and all(x >= floor for x in disks.values())
        sample = {"phase":phase, "owned_editor_pid":pid, "elapsed_seconds":time.monotonic()-self.started,
                  "memory_available":available, "disk_free":disks, "minimum_available_bytes":floor, "qualified":ok}
        safety(self.resource_log.is_file() and not self.resource_log.is_symlink(), "resource receipt path changed")
        with self.resource_log.open("a", encoding="utf-8") as f:
            f.write(json.dumps(sample,sort_keys=True)+"\n")
            f.flush()
        if not ok and not self.reserve_failed:
            self.reserve_failed = True
            print("SAQ_RESOURCE_STOP",json.dumps(sample,sort_keys=True),flush=True)
        return ok

    def own(self):
        return (self.held and self.lock.is_dir() and not self.lock.is_symlink() and
                self.marker.is_file() and not self.marker.is_symlink() and
                self.marker.read_text() == self.token + "\n" and
                list(self.lock.iterdir()) == [self.marker])

    def acquire(self):
        idle()
        safety(not self.lock.exists() and not self.lock.is_symlink(), "real Studio lock held; never touch it")
        self.lock.mkdir(mode=0o700)
        self.held = True
        with self.marker.open("x", encoding="utf-8") as f:
            f.write(self.token + "\n")
        self.fd = os.open(self.sa_lock, os.O_RDWR | os.O_CREAT | os.O_NOFOLLOW | os.O_CLOEXEC, 0o600)
        safety(stat.S_ISREG(os.fstat(self.fd).st_mode), "SA flock is not a regular file")
        try:
            fcntl.flock(self.fd, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except BlockingIOError:
            raise SafetyStop("existing SA flock is busy; no acquisition bypass or Editor launch")
        self.guard()
        safety(self.resources("after-locks"), "initial 8 GiB resource reserve unavailable")
        print("SAQ_LOCKS_ACQUIRED", flush=True)

    def guard(self):
        try:
            safety(self.own() and self.fd is not None, "shared lock identity changed")
            safety(self.sa_lock.is_file() and not self.sa_lock.is_symlink(), "SA flock path replaced")
            s, f = self.sa_lock.stat(), os.fstat(self.fd)
            safety((s.st_dev, s.st_ino) == (f.st_dev, f.st_ino), "SA flock identity changed")
            idle()
        except BaseException:
            self.uncertain = True
            raise

    def mark_interruption(self, signum, _frame):
        self.uncertain = True
        raise SafetyStop("interrupted; preserve shared lock and scratch, no process signal: " + str(signum))

    def close(self):
        try:
            if self.held and not self.uncertain and not self.active and self.own():
                idle()
                self.marker.unlink()
                self.lock.rmdir()
                self.held = False
                print("SAQ_OWN_LOCK_RELEASED", flush=True)
            elif self.held:
                raise SafetyStop("preserving shared lock and scratch after ambiguous operation")
        finally:
            if self.fd is not None:
                os.close(self.fd)
                self.fd = None

    def choose_editor(self):
        found = {}
        hub = pathlib.Path(os.environ.get("TL_UNITY_EDITORS") or str(pathlib.Path.home() / "Unity/Hub/Editor"))
        pattern = re.compile(r"7000\.(\d+)\.(\d+)([abfpc])(\d+)")
        def add(version, path):
            if pattern.fullmatch(version):
                p = pathlib.Path(path)
                if p.is_file() and os.access(p, os.X_OK):
                    p = p.resolve(strict=True)
                    if version in found:
                        safety(found[version] == p, "ambiguous installed path for same Unity version")
                    found[version] = p
        if hub.is_dir():
            for p in hub.iterdir():
                add(p.name, p / "Editor/Unity")
        cli = shutil.which("unity")
        local = pathlib.Path.home() / ".local/bin/unity"
        if cli is None and local.is_file() and os.access(local, os.X_OK):
            cli = str(local)
        if cli:
            r = subprocess.run([cli, "--no-banner", "editors", "--installed", "--json"],
                               capture_output=True, text=True, timeout=60)
            need(r.returncode == 0, "installed Editor CLI inventory unavailable; no fallback")
            rows = json.loads(r.stdout)["data"]
            if isinstance(rows, dict):
                rows = rows["items"]
            for row in rows:
                if isinstance(row, dict) and "version" in row and "location" in row:
                    add(row["version"], row["location"])
        need(found, "no observed installed Unity 7; no installation or fallback")
        def version_key(v):
            return [(0,int(part)) if part.isdigit() else (1,part) for part in re.findall(r"\d+|[A-Za-z]+",v)]
        self.version = max(found, key=version_key)
        self.editor = found[self.version]
        need(self.editor.name == "Unity", "unexpected selected Linux executable")
        s = self.editor.stat()
        self.image = (s.st_dev, s.st_ino, s.st_size, s.st_mtime_ns)
        self.editor_sha = digest(self.editor)
        dump(self.out / "editor-inventory.json", {"observed": {k:str(v) for k,v in found.items()},
             "cli_query": bool(cli), "selected": self.version, "path": str(self.editor),
             "sha256": self.editor_sha, "stat": self.image, "no_install_or_fallback": True})
        code = self.run_editor(["-version"], self.out / "editor-version.txt", 120, raw=True)
        need(code == 0 and re.search(r"\b"+re.escape(self.version)+r"\b",
             (self.out / "editor-version.txt").read_text(errors="replace")), "selected Editor version not vouched by actual binary")
        print("SAQ_EDITOR_PIN", self.version, self.editor_sha, flush=True)

    def run_editor(self, args, log, sec, raw=False):
        self.guard()
        stage = log.relative_to(self.out).as_posix()
        safety(not self.reserve_failed and self.resources(stage+":pre"), "sticky 8 GiB reserve stop before Editor")
        s = self.editor.stat()
        safety((s.st_dev,s.st_ino,s.st_size,s.st_mtime_ns) == self.image, "selected Editor changed")
        need(not log.exists() and not log.is_symlink(), "nonfresh Editor log")
        cmd = [str(self.editor), *map(str, args)]
        launcher = log if raw else log.with_suffix(log.suffix + ".launcher")
        with launcher.open("xb") as stream:
            self.active = True
            proc = subprocess.Popen(cmd, stdout=stream, stderr=subprocess.STDOUT)
            limit = min(time.monotonic() + sec, self.started + 330*60)
            next_sample = time.monotonic()
            while proc.poll() is None:
                now = time.monotonic()
                if now >= limit:
                    self.uncertain = True
                    raise SafetyStop("Editor deadline; preserve current process, outer lock and scratch; no kill")
                if now >= next_sample:
                    self.resources(stage+":active",proc.pid)
                    next_sample = time.monotonic()+5
                time.sleep(1)
            self.active = False
            code = proc.returncode
        log.with_suffix(log.suffix + ".exit").write_text(str(code) + "\n")
        self.guard()
        after = self.resources(stage+":post")
        safety(after and not self.reserve_failed, "sticky 8 GiB resource stop; current Editor exited, no further stages")
        need(log.is_file() and log.stat().st_size > 0, "missing actual Unity log")
        if not raw:
            self.check_log(log)
            if launcher.stat().st_size:
                self.check_diagnostics(launcher.read_text(errors="replace"), str(launcher))
        return code

    def check_diagnostics(self, text, name):
        bad = re.search(r"\berror\s+(?:CS|BC)\d+|scripts have compiler errors|aborting batchmode due to failure|no valid unity editor license", text, re.I)
        warnings = [line for line in text.splitlines()
                    if re.search(r"\bwarning\s+[A-Z]+\d+\b", line, re.I) or
                    (re.search(r"\bwarning\b", line, re.I) and
                     re.search(r"[/\\]com\.sa\.|Assets[/\\]Editor[/\\]SaNativeQualificationProbe", line, re.I))]
        if warnings:
            print("\n".join(warnings), flush=True)
        need(not bad and not warnings, "actual compiler/license/own-source warning gate " + name)

    def check_log(self, log):
        s = log.read_text(encoding="utf-8", errors="replace")
        m = re.search(r"^Unity Editor version:\s+(\S+)\s+\(([0-9a-f]+)\)\s*$", s, re.M)
        need(m and m[1] == self.version, "actual Editor log version mismatch")
        if self.revision is None:
            self.revision = m[2]
        need(m[2] == self.revision, "Editor changeset changed between arms")
        self.check_diagnostics(s, str(log))

def copy_packages(arm, roots, maps, key, stock):
    chosen = "base" if stock else key
    target = arm / "packages"
    target.mkdir()
    expected = dict(maps[chosen])
    if stock:
        for p in CONFIG["sa"][key]["overlay"]:
            expected[p] = maps[key][p]
    for rel, oid in expected.items():
        source = roots[key] / rel if stock and rel in CONFIG["sa"][key]["overlay"] else roots[chosen] / rel
        dest = arm / rel
        dest.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(source, dest)
        need(blob(dest) == oid, "copied source mismatch " + rel)
    return expected

def verify_package_copy(arm, expected):
    for rel, oid in expected.items():
        p = arm / rel
        need(p.is_file() and not p.is_symlink() and blob(p) == oid, "installed source bytes changed " + rel)
    for p in (arm / "packages").rglob("*"):
        if p.is_symlink():
            raise Hold("linked package materialized in scratch")
        if p.is_file() and p.relative_to(arm).as_posix() not in expected:
            need(p.name.endswith((".gen.csproj", ".Analyzers.gen.props")),
                 "unexpected package file generated: " + p.relative_to(arm).as_posix())

def create_manifest(project, arm):
    deps = dict(CONFIG["registry"])
    for name in CONFIG["packages"]:
        deps[name] = "file:../../packages/" + name
    path = project / "Packages" / "manifest.json"
    need(path.is_file() and not path.is_symlink(), "Unity did not generate its project manifest")
    dump(path, {"dependencies": deps, "testables": CONFIG["packages"]})
    assets = project / "Assets" / "Editor"
    need((project / "Assets").is_dir() and not (project / "Assets").is_symlink(), "missing real project Assets")
    assets.mkdir(exist_ok=True)
    helper = assets / "SaNativeQualificationProbe.cs"
    need(not helper.exists() and not helper.is_symlink(), "existing probe in fresh project")
    shutil.copyfile(HERE / helper.name, helper)
    return path

def verify_package_identity(project, arm, out, version):
    s = (out / "import.log").read_text(encoding="utf-8", errors="replace").splitlines()
    editor = [x.split("\t")[1:] for x in s if x.startswith("SAQ_EDITOR\t")]
    need(editor == [[version, "Null", "BurstEnabled"]], "actual package Editor/Burst identity missing or changed")
    need(sum(x.strip()=="SAQ_IDENTITY_COMPLETE" for x in s) == 1, "missing actual package identity completion")
    regs = {}
    for line in s:
        if line.startswith("SAQ_PACKAGE\t"):
            fields = line.split("\t")
            need(len(fields) == 5, "bad package identity row")
            _, name, ver, source, root = fields
            need(name not in regs, "duplicate actual package identity")
            regs[name] = (ver, source.lower(), root)
    assemblies = {x.split("\t")[1] for x in s if x.startswith("SAQ_ASSEMBLY\t")}
    need({"SA.Motion","SA.Animation","SA.Animation.Content","SA.Shape","SA.Runtime","SA.Shape.Unity",
          "SA.Motion.Unity","SA.IK","SA.Reactions","SA.Layers","SA.AnimatorTimeline.Editor"} <= assemblies,
         "required actual Editor compilation assemblies missing")
    actual = json.loads((project / "Packages" / "packages-lock.json").read_text())["dependencies"]
    graph = {}
    for name in CONFIG["packages"]:
        need(name in regs and name in actual, "local package missing " + name)
        ver, source, root = regs[name]
        expected_root = (arm / "packages" / name).resolve(strict=True)
        package_version = json.loads((expected_root / "package.json").read_text())["version"]
        row = actual[name]
        need(pathlib.Path(root).resolve(strict=True) == expected_root and source == "local" and
             ver == package_version and row["source"] == "local" and row["depth"] == 0 and
             row["version"].startswith("file:"), "actual local package source/version mismatch " + name)
        lock_path = pathlib.Path(row["version"][5:])
        if not lock_path.is_absolute():
            lock_path = project / "Packages" / lock_path
        need(lock_path.resolve(strict=True) == expected_root, "local lock path mismatch " + name)
    for name, ver in CONFIG["registry"].items():
        need(name in regs and name in actual and regs[name][0] == ver and actual[name]["version"] == ver,
             "actual external package version differs from Studio-reviewed pin " + name)
    for name, row in sorted(actual.items()):
        normalized = dict(row)
        if name in CONFIG["packages"]:
            normalized["version"] = "local:" + name
        graph[name] = normalized
    dump(out / "resolved-packages.json", regs)
    dump(out / "normalized-lock.json", graph)
    dump(out / "actual-editor-assemblies.json", sorted(assemblies))
    return graph

def known_skip(case):
    cls = case.get("classname","")
    msg = case.findtext("./reason/message") or ""
    if case.get("runstate") == "Explicit" or case.get("label") == "Explicit":
        if cls.startswith("SA.Tests.") and case.get("methodname") in {
            "FullSaFramePerCharacterCount", "FullSaFrameForIndependentClocks", "CostOfCulledCharacters",
            "CostWithAndWithoutBoneEntities", "RecordTheShapeTraceFromTheCurrentSystem",
            "RecordTheShapePalettesFromTheCurrentSystem", "CostOfTheShapeSystemsPerRig",
            "RecordTheTraceFromTheCurrentSystem", "CostOfTheSharedFamilySystemPerRig",
            "RecordThePalettesFromTheCurrentSystem", "CostOfTheSharedFamilyPaletteSystemPerSkin",
        }:
            return "existing explicit opt-in benchmark or trace, not executed"
        return None
    if cls == "SA.Tests.FamilyClipsTests" and (
        "is not in this project (searched every model in Assets and Packages)" in msg or
        "has no take named" in msg or msg.startswith("asset missing: ") or
        msg in ("no Assets/zz_corpus_* folders", "Synty character missing")
    ):
        return "external corpus/model not provided"
    if cls == "SA.Tests.ShapeJobTests" and msg == "Install the CC0 com.humanoid.clips package to run Quaternius runtime shape checks.":
        return "optional Humanoid Clips not installed"
    if cls == "SA.Tests.ShaderGraphSkinningTests" and msg == "needs com.unity.ugui for its TextMesh Pro shader graph, and this project does not install it":
        return "optional UGUI/render integration"
    if cls.startswith("SA.Tests.") and msg in (
        "no graphics device (-nographics): cameras do not render",
        "no graphics device (-nographics): compute shaders do not run",
    ):
        return "headless graphics-only gate remains"
    if cls.startswith("SA.Tests.") and msg == "no render pipeline asset in this project":
        return "graphics render asset not installed"
    return None

def read_results(path):
    need(path.is_file() and path.stat().st_size > 0, "missing actual NUnit result")
    root = ET.parse(path).getroot()
    need(root.tag == "test-run", "wrong native result root")
    cases = list(root.iter("test-case"))
    need(cases and len({c.get("fullname") for c in cases}) == len(cases), "no actual cases or duplicate cases")
    counts = collections.Counter(c.get("result") for c in cases)
    need(set(counts) <= {"Passed","Failed","Skipped"} and
         int(root.get("total","-1")) == len(cases) and int(root.get("inconclusive","-1")) == 0 and
         all(int(root.get(k,"-1")) == counts[v] for k,v in (("passed","Passed"),("failed","Failed"),("skipped","Skipped"))),
         "actual NUnit totals, skip or result mismatch")
    suites = {s.get("fullname"):int(s.get("total","0")) for s in root.iter("test-suite")
              if s.get("type") == "Assembly" and int(s.get("total","0")) > 0}
    return root, cases, counts, suites

def methods(cases, config):
    selected = [c for c in cases if c.get("methodname") in config["cases"]]
    expected = collections.Counter(config["cases"])
    seen = collections.Counter(c.get("methodname") for c in selected)
    need(seen == expected, "named native test cases missing or duplicate")
    return selected

def stock_red(key, config, selected):
    red = []
    for c in selected:
        outcome = c.get("result")
        need(outcome in ("Passed","Failed"), "named stock regression skipped")
        method = c.get("methodname")
        if key == "92" and method in ("ExactOppositeWithRequestedRollRemainsAligned","OrdinaryPrimaryAndProjectedSecondaryRemainAligned"):
            need(outcome == "Passed", "ordinary calibration stock control failed")
        if outcome != "Failed":
            continue
        msg = c.findtext("./failure/message") or ""
        stack = c.findtext("./failure/stack-trace") or ""
        need(method in stack, "stock failure lacks exact named assertion trace")
        if key == "90":
            need("CorruptData" in msg or "CollectionAssert.AreEqual" in stack or
                 re.search(r"collections.*differ|expected.*actual.*array",msg,re.I|re.S),
                 "stock half-turn failure not the known encode or byte assertion")
        elif key == "92":
            need(method.startswith("NearOpposite") and ("Primary alignment error" in msg or "Secondary alignment error" in msg),
                 "stock calibration failure not authored-axis alignment")
        else:
            lines = {int(x) for x in re.findall(r"ShapeJobTests\.cs(?::\s*(?:line\s*)?|\s+line\s+)(\d+)",stack)}
            need(lines.intersection(config["red_lines"]) and "native code" not in msg,
                 "stock Shape failure not proven at post-request geometry/revision/scalar assertion")
        red.append({"case":c.get("fullname"),"message":msg,"stack":stack})
    need(red, "actual selected native stock cases did not reproduce the defect")
    return red

def full_candidate(cases, counts, suites, selected):
    need(not any(c.get("runstate") == "Explicit" and c.get("result") != "Skipped" for c in cases),
         "unexpected execution of an opt-in cost/trace case")
    need(counts["Failed"] == 0 and set(suites) == set(CONFIG["assemblies"]) and all(suites.values()),
         "full installed core Editor assembly suite failed or incomplete")
    need(all(c.get("result") == "Passed" for c in selected), "named fixed native case failed/skipped")
    required = {
        "ScheduledBurstJobExecutesThePortableAssemblyNatively",
        "CompiledFunctionPointerMatchesManagedEdgesAndProvesNativeExecution",
        "TheShapeJobRunsAsBurstCode", "TheRigJobRunsAsBurstCode",
    }
    need(required <= {c.get("methodname") for c in cases if c.get("result") == "Passed"},
         "actual native Burst sentinel case missing/skipped")
    skips = []
    for c in cases:
        if c.get("result") == "Skipped":
            kind = known_skip(c)
            need(kind, "unexpected core skipped case " + str(c.get("fullname")))
            skips.append({"case":c.get("fullname"),"reason":c.findtext("./reason/message"),"classification":kind})
    return skips

def ensure_editor_only(arm, expected):
    names = {}
    for rel in expected:
        if not rel.endswith(".asmdef") or "/Samples~/" in rel:
            continue
        d = json.loads((arm / rel).read_text())
        if d.get("name") in CONFIG["assemblies"]:
            need(d.get("includePlatforms") == ["Editor"], "listed core assembly no longer Editor-only")
            names[d["name"]] = d["includePlatforms"]
    need(set(names) == set(CONFIG["assemblies"]), "missing installed core asmdef")
    return names

def arm_run(machine, scratch, out, roots, maps, key, stock):
    mode = "stock" if stock else "candidate"
    config = CONFIG["sa"][key]
    root = scratch / (key + "-" + mode)
    report = out / root.name
    safety(not root.exists() and not root.is_symlink() and not report.exists(), "nonfresh arm")
    safety(shutil.disk_usage(scratch).free >= 15*1024**3, "insufficient disposable project space")
    root.mkdir()
    report.mkdir()
    expected = copy_packages(root,roots,maps,key,stock)
    dump(report / "package-source-blobs.json",expected)
    dump(report / "core-asmdef-platforms.json",ensure_editor_only(root,expected))
    project = root / "project"
    create = machine.run_editor(["-batchmode","-nographics","-quit","-createProject",project,
                                 "-logFile",report/"create.log"],report/"create.log",25*60)
    need(create == 0 and project.is_dir() and not project.is_symlink(), "fresh project creation failed")
    version_file = project/"ProjectSettings/ProjectVersion.txt"
    need(version_file.is_file() and machine.version in version_file.read_text(), "actual project version mismatch")
    shutil.copyfile(version_file,report/"ProjectVersion.txt")
    manifest = create_manifest(project,root)
    manifest_sha = digest(manifest)
    import_code = machine.run_editor(["-batchmode","-nographics","-quit","-projectPath",project,
        "-executeMethod","Studio.Diagnostics.SaNativeQualificationProbe.Run","-logFile",report/"import.log"],
        report/"import.log",45*60)
    need(import_code == 0, "fresh package compile/import failed")
    graph = verify_package_identity(project,root,report,machine.version)
    lock_path = project/"Packages/packages-lock.json"
    lock_sha = digest(lock_path)
    shutil.copyfile(manifest,report/"manifest.json")
    shutil.copyfile(lock_path,report/"packages-lock.json")
    verify_package_copy(root,expected)
    args = ["-batchmode","-nographics","-projectPath",project,"-runTests","-testPlatform","EditMode",
            "-assemblyNames",";".join(CONFIG["assemblies"]),"-testResults",report/"EditMode.xml",
            "-logFile",report/"EditMode.log"]
    if stock:
        args += ["-testFilter",config["selector"]]
    code = machine.run_editor(args,report/"EditMode.log",45*60)
    need(digest(manifest) == manifest_sha and digest(lock_path) == lock_sha, "package graph drift after native tests")
    verify_package_copy(root,expected)
    _, cases, counts, suites = read_results(report/"EditMode.xml")
    selected = methods(cases,config)
    summary = {"mode":mode,"version":machine.version,"revision":machine.revision,
               "editor_sha256":machine.editor_sha,"command_exit":code,"counts":dict(counts),"assemblies":suites,
               "named_native_cases":[{"name":c.get("fullname"),"result":c.get("result")} for c in selected],
               "scope":SCOPE}
    dump(report/"actual-result.json",summary)
    if stock:
        need(len(cases) == len(selected) and ((code == 0) == (counts["Failed"] == 0)), "stock selected fixture/exit mismatch")
        summary["actual_intended_red"] = stock_red(key,config,selected)
    else:
        need(code == 0,"candidate Editor tests command failed")
        summary["conditional_not_executed"] = full_candidate(cases,counts,suites,selected)
    dump(report/"actual-result.json",summary)
    machine.guard()
    safety(root.parent == scratch and root.resolve() == root and not root.is_symlink(),
           "disposable root identity changed")
    shutil.rmtree(root)
    print("SAQ_ARM",key,mode,dict(counts),flush=True)
    return graph, summary

def verified_route(env):
    name = env.get("RUNNER_NAME")
    safety(name == env.get("SAQ_RUNNER_NAME"), "runner context and environment disagree")
    if name == "studio-unity-llm":
        home = "/home/runner"
        hook_start, hook_end = "", ""
        evidence = [162087004870,163065997528]
    elif name == "studio-unity-local-linux":
        home = "/home/i"
        hook_start = "/home/i/actions-runners/hooks/job-started.sh"
        hook_end = "/home/i/actions-runners/hooks/job-completed.sh"
        evidence = [163644745267]
    else:
        raise SafetyStop("not an actually observed Studio Linux native runner")
    safety(pathlib.Path.home().resolve(strict=True) == pathlib.Path(home), "unverified Studio runner HOME")
    safety((env.get("ACTIONS_RUNNER_HOOK_JOB_STARTED") or "") == hook_start and
           (env.get("ACTIONS_RUNNER_HOOK_JOB_COMPLETED") or "") == hook_end,
           "unexpected inherited runner hook configuration")
    expected = home + "/.studio-unity.lock"
    observed = safe_lock_path(env.get("STUDIO_UNITY_LOCK") or expected)
    sa = safe_lock_path(env.get("SA_UNITY_LOCK") or "/tmp/sa-unity.lock")
    safety(observed == pathlib.Path(expected) and sa == pathlib.Path("/tmp/sa-unity.lock"),
           "effective Studio shared lock or SA flock differs; no Editor")
    return {"runner":name,"home":home,"studio_lock":str(observed),"sa_flock":str(sa),
            "hook_started":hook_start or None,"hook_completed":hook_end or None,
            "verified_studio_job_ids":evidence,
            "sa_flock_source":"SA accepted eng/unity.sh cb60f2117e35553b00b4e4e969d38c9b758d05f6",
            "lock_path_runtime_checked_before_any_editor":True}

def native(controller):
    safety(sys.version_info >= (3,9) and sys.platform == "linux" and os.environ["RUNNER_OS"] == "Linux" and os.environ["RUNNER_ARCH"] == "X64",
           "wrong native runner")
    route = verified_route(os.environ)
    work = pathlib.Path(os.environ["GITHUB_WORKSPACE"]).resolve(strict=True)
    scratch_base = pathlib.Path(os.environ["RUNNER_TEMP"]).resolve(strict=True)
    run = os.environ["GITHUB_RUN_ID"]
    safety(re.fullmatch(r"[0-9]+",run) and os.environ["GITHUB_RUN_ATTEMPT"]=="1","unexpected run identity")
    src = work / ("saq-src-" + run + "-1")
    out = scratch_base / ("saq-report-" + run + "-1")
    scratch = scratch_base / ("saq-scratch-" + run + "-1")
    safety(controller == work / ("saq-control-" + run + "-1") and
           not src.is_symlink() and src.is_dir() and not out.exists() and not out.is_symlink() and
           not scratch.exists() and not scratch.is_symlink(), "unexpected native scratch identity")
    out.mkdir()
    scratch.mkdir()
    (out/"scope.txt").write_text(SCOPE+"\n",encoding="utf-8")
    roots,maps=verify_sources(src,out)
    machine=Machine(out,scratch,work,route)
    dump(out/"runner-route.json",route)
    for sig in (signal.SIGHUP,signal.SIGINT,signal.SIGTERM):
        signal.signal(sig,machine.mark_interruption)
    summary={}
    try:
        machine.acquire()
        machine.choose_editor()
        for key in ("90","92","94"):
            pair={}
            graphs={}
            for stock in (True,False):
                mode="stock" if stock else "candidate"
                try:
                    graphs[mode],pair[mode]=arm_run(machine,scratch,out,roots,maps,key,stock)
                except Hold as error:
                    machine.guard()
                    pair[mode]={"hold":str(error)}
                    print("SAQ_ARM_HOLD",key,mode,str(error),flush=True)
            pair["same_actual_resolved_graph"] = len(graphs)==2 and graphs["stock"]==graphs["candidate"]
            pair["native_evidence_complete"] = bool(pair["same_actual_resolved_graph"] and
                              "actual_intended_red" in pair.get("stock",{}) and
                              "conditional_not_executed" in pair.get("candidate",{}))
            summary[key]=pair
            dump(out/"summary.json",{"native":summary,"scope":SCOPE,"no_merge_or_cost_claim":True})
    finally:
        machine.close()
    need(len(summary)==3 and all(p["native_evidence_complete"] for p in summary.values()),
         "one or more native correctness lanes HOLD; raw receipts retained")
    print("SAQ_NATIVE_EVIDENCE_COMPLETE; optional and cost gates remain",flush=True)

def main():
    controller=HERE.parent.parent
    guard_controller(controller)
    if sys.argv[1:] == ["verify"]:
        return
    need(sys.argv[1:]==["run"],"invalid validation mode")
    native(controller)

if __name__=="__main__":
    try:
        main()
    except (Hold,SafetyStop,subprocess.CalledProcessError,subprocess.TimeoutExpired,OSError,KeyError,ValueError,ET.ParseError) as error:
        print("SAQ_HOLD:",str(error),file=sys.stderr,flush=True)
        sys.exit(1)
