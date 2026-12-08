import json
import re
import subprocess
import sys
import xml.etree.ElementTree as ET
from pathlib import Path


def require(ok, why):
    if not ok:
        raise SystemExit(why)


def git(*args):
    return subprocess.check_output(["git", *args], text=True).strip()


def pins():
    libs = {}
    for line in git("ls-tree", "HEAD:libs").splitlines():
        meta, name = line.split("\t", 1)
        mode, _, sha = meta.split()
        if mode == "160000":
            repo = Path("libs", name)
            require((repo / ".git").exists() and git("-C", str(repo), "rev-parse", "HEAD") == sha,
                    f"{repo}: expected {sha}")
            require(not git("-C", str(repo), "status", "--porcelain", "--ignore-submodules=all"),
                    f"{repo}: dirty checkout")
            libs[name] = sha
            print(f"{repo} {sha}")
    require(libs, "No Studio gitlinks")
    locked = {}
    for line in Path("libs/bond/eng/siblings.lock").read_text().splitlines():
        if line.strip() and not line.lstrip().startswith("#"):
            name, _, sha = line.split()
            require(name not in locked and libs.get(name) == sha, f"Bond pin mismatch: {name} {sha}")
            locked[name] = sha
    require(locked, "Empty Bond sibling lock")
    pkgs = Path("Packages")
    manifest = json.loads((pkgs / "manifest.json").read_bytes())
    lock = json.loads((pkgs / "packages-lock.json").read_bytes())["dependencies"]
    local = {k: v for k, v in manifest["dependencies"].items() if v.startswith("file:")}
    require(local and set(local) <= set(manifest["testables"]), "Missing testable local package")
    for name, spec in local.items():
        path = Path(spec[5:])
        require(path.parts[:2] == ("..", "libs") and len(path.parts) > 3 and path.parts[2] in libs
                and ".." not in path.parts[2:], f"{name}: path outside pinned libraries")
        require(lock[name]["source"] == "local" and lock[name]["version"] == spec
                and json.loads((pkgs / path / "package.json").read_bytes())["name"] == name,
                f"{name}: package or lock mismatch")
    require(not list(Path("Logs/s").glob("tests.*")) and not Path("Logs/s/compile.log").exists(),
            "Unexpected existing test or compile output")


def warning_gate(logs):
    deps = json.loads(Path("Packages/manifest.json").read_bytes())["dependencies"]
    packages = "|".join(re.escape(k) for k, v in deps.items() if v.startswith("file:"))
    owned = re.compile(r"(?:^|[/\s\"'(])(?:Assets/|libs/|(?:Packages/|Library/PackageCache/)(?:" +
                       packages + r")(?:@[^/\s]+)?/)", re.I)
    warning = re.compile(r"\bwarning(?:\s+[A-Za-z][\w-]*\d\b|\s*:|\s+[^:0-9\s])", re.I)
    for log in logs:
        require(log.stat().st_size > 0, f"Empty log: {log}")
        with log.open(encoding="utf-8-sig", errors="replace") as lines:
            for n, line in enumerate(lines, 1):
                if warning.search(line) and owned.search(line.replace("\\", "/")):
                    raise SystemExit(f"{log}:{n}: owned-source compiler warning; inspect runner-local log")


def results():
    out = Path("Logs/s")
    dirs = list(out.glob("tests.*"))
    require(len(dirs) == 1 and dirs[0].is_dir(), "Expected exactly one new Unity results directory")
    warning_gate([out / "compile.log", dirs[0] / "EditMode.log", dirs[0] / "PlayMode.log"])
    for mode in ("EditMode", "PlayMode"):
        root = ET.parse(dirs[0] / f"{mode}.xml").getroot()
        cases = list(root.iter("test-case"))
        passed = sum(c.get("result") == "Passed" for c in cases)
        require(root.tag == "test-run" and root.get("result") in ("Passed", "Inconclusive")
                and int(root.get("failed", "-1")) == 0 and int(root.get("passed", "-1")) == passed
                and int(root.get("total", "-1")) == len(cases) and passed > 0
                and all(c.get("result") in ("Passed", "Skipped", "Inconclusive") for c in cases),
                f"{mode}: missing, failed or inconsistent tests")
        print(f"{mode}: {passed}/{len(cases)} passed, zero failed")


{"pins": pins, "results": results}[sys.argv[1]]()
