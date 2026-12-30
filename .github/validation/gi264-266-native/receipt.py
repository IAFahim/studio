import hashlib
import json
from pathlib import Path
import re
import sys
import subprocess
import xml.etree.ElementTree as ET

BRANCH = "refs/heads/dot/gi264-266-native-check"
REPO = "IAFahim/studio"
OWNER = "IAFahim"
REPO_ID = "1482216960"
OWNER_ID = "63500913"
STUDIO = "3b904167cfdf27772618b5004822056108d5586c"
STUDIO_TREE = "501ae0a9e02c6b172ac795eb4bf7978bcd9a79db"
WORKFLOW = ".github/workflows/gi264-266-native-check.yml"
VALIDATION = ".github/validation/gi264-266-native/"
PROFILE = "Gi.Entities.Editor.Tests.GiProfileEditorTests.AValidSaturatedNegativeSumLayerShowsItsSignedThumbnail"
STAMP = "Gi.Entities.Editor.Tests.GiStampStudioTests.AValidQuantizedBoundaryScaleKeepsTheRealStudioPreview"
PROCESS = "Gi.Entities.Tests.GiBurstProcessLawTests.ProcessReportsTheSameChangedTilesInBurstAsInManagedCode"
REWIND = "Gi.Entities.Tests.GiBurstProcessLawTests.RepeatedRewindPublishesTheAppliedBaselineUnderBurst"
VECTOR = "Gi.Entities.Tests.GiBurstVectorOpTests.EveryVectorOpGiUsesGivesTheSameBitsUnderBurstAsUnderTheJit"
REQUIRED_COVERAGE = {
    "EditMode": ("Gi.Entities.Editor.Tests.GiWorldEditorSmokeTests.NewWorldReportsRevisionAndFrees",),
    "PlayMode": (
        "Gi.Entities.Tests.GiWorldSmokeTests.NewWorldReportsRevisionAndFrees",
        "Gi.Entities.Performance.GiFrameParityTests.FrameReceiptsAreGreenOnThisVariant",
        "Gi.Entities.Performance.GiFrameParityTests.FrameChecksumsMatchGoldensOnThisVariant",
        "Gi.Entities.Tests.Corpus.GiCorpusTests.TheCommittedCorpusHasAllItsStreams",
        "Gi.Entities.Tests.Corpus.GiCorpusTests.EveryGoldenStreamHashesLikeTheCommittedCorpus",
    ),
}
OPTIONAL_SAMPLES = {"Gi.Entities.Editor.Tests.GiProfileExportTests."+name:sample for name,sample in (
    ("BannersUseAuthoredSettingsAndPublishOnlyAfterValidation","Territory"),
    ("CrowdUsesTheSelectedProfileAndRejectsUnregisteredStamps","Crowd"),
    ("SampleAndActorWithTheSamePathMustShareTheTransform","Read"),
    ("ReadExportsSpeedAndRejectsDuplicatePaths","Read"),
    ("GuardKeepsTheSignedSweepRate","Stealth"),
    ("PlayerResolvesBothStampsAndMatchesThePortableFixture","Stealth"),
)}

def require(condition, reason):
    if not condition:
        raise SystemExit(reason)

def event_guard(event, env, where):
    expected = {
        "GITHUB_REPOSITORY": REPO, "GITHUB_REPOSITORY_OWNER": OWNER,
        "GITHUB_ACTOR": OWNER, "GITHUB_TRIGGERING_ACTOR": OWNER,
        "GITHUB_EVENT_NAME": "push", "GITHUB_REF": BRANCH, "GITHUB_RUN_ATTEMPT": "1",
        "GITHUB_REPOSITORY_ID": REPO_ID, "GITHUB_REPOSITORY_OWNER_ID": OWNER_ID,
        "GITHUB_WORKFLOW_REF": REPO+"/"+WORKFLOW+"@"+BRANCH,
    }
    if where == "native":
        expected.update(RUNNER_OS="Windows", RUNNER_ARCH="X64", RUNNER_NAME="studio-unity-win", RUNNER_ENVIRONMENT="self-hosted")
    elif where == "hosted":
        expected.update(RUNNER_OS="Linux", RUNNER_ARCH="X64", RUNNER_ENVIRONMENT="github-hosted")
    else:
        return False
    return (all(env.get(k) == v for k,v in expected.items()) and
            event.get("created") is True and event.get("deleted") is False and event.get("forced") is False and
            event.get("before") == "0"*40 and event.get("ref") == BRANCH and
            re.fullmatch(r"[0-9a-f]{40}",env.get("GITHUB_SHA","")) is not None and
            event.get("after") == env.get("GITHUB_SHA") == env.get("GITHUB_WORKFLOW_SHA") and
            event.get("repository", {}).get("full_name") == REPO and str(event.get("repository", {}).get("id")) == REPO_ID and
            event.get("repository", {}).get("owner",{}).get("login") == OWNER and str(event.get("repository",{}).get("owner",{}).get("id")) == OWNER_ID and
            event.get("sender",{}).get("login") == OWNER and str(event.get("sender",{}).get("id")) == OWNER_ID)

def checkout_guard(env):
    def git(*args):
        return subprocess.check_output(["git",*args],text=True,timeout=60).strip()
    head=env["GITHUB_SHA"]
    require(git("rev-parse","HEAD")==head and git("show","-s","--format=%P","HEAD")==STUDIO,"wrong validation parent")
    require(git("rev-parse",STUDIO+"^{tree}")==STUDIO_TREE,"wrong accepted Studio tree")
    require(set(git("diff","--name-only",STUDIO,"HEAD").splitlines())=={WORKFLOW,VALIDATION+"validate.sh",VALIDATION+"receipt.py"},"unexpected validation paths")
    require(not git("status","--porcelain","--untracked-files=all"),"dirty validation checkout")
    require(git("ls-remote","--exit-code","--heads","https://github.com/IAFahim/studio.git",BRANCH)==head+"\t"+BRANCH,"reviewed commit no longer exact live branch tip")

def report(path):
    root = ET.parse(path).getroot()
    cases = []
    if root.tag == "test-run":
        for c in root.iter("test-case"):
            status = c.get("result", "").lower()
            cases.append({"name":c.get("fullname", c.get("name", "")), "status":status,
                          "detail":" ".join("".join(e.itertext()) for e in c if e.tag in ("failure","reason"))})
        require(int(root.get("total", "-1")) == len(cases), "NUnit total/case mismatch")
    elif root.tag in ("testsuites", "testsuite"):
        for c in root.iter("testcase"):
            name, cls = c.get("name", ""), c.get("classname", "")
            full = name if not cls or name.startswith(cls+".") else cls+"."+name
            failure = c.find("failure")
            error = c.find("error")
            skipped = c.find("skipped")
            items = [e for e in (failure,error,skipped) if e is not None]
            require(len(items) <= 1, "ambiguous JUnit case")
            status = "failed" if failure is not None or error is not None else "skipped" if skipped is not None else "passed"
            detail = " ".join((e.get("message", "")+" "+"".join(e.itertext())) for e in items)
            cases.append({"name":full, "status":status, "detail":detail})
        if "tests" in root.attrib:
            require(int(root.get("tests")) == len(cases), "JUnit total/case mismatch")
    else:
        raise SystemExit("unrecognized test report")
    require(bool(cases) and all(c["name"] and c["status"] in ("passed","failed","skipped","inconclusive") for c in cases),
            "empty or ambiguous test report")
    require(len({c["name"] for c in cases})==len(cases), "duplicate test-case name")
    for attr,status in (("passed","passed"),("failed","failed"),("skipped","skipped"),("inconclusive","inconclusive")):
        if attr in root.attrib:
            require(int(root.get(attr))==sum(c["status"]==status for c in cases), "report aggregate mismatch "+attr)
    if root.tag != "test-run" and ("failures" in root.attrib or "errors" in root.attrib):
        require(int(root.get("failures","0"))+int(root.get("errors","0"))==sum(c["status"]=="failed" for c in cases), "JUnit failure aggregate mismatch")
    return cases

def stock(path, target, code):
    rows = report(path)
    require(target in (PROFILE, STAMP) and code == 8 and len(rows)==1 and rows[0]["name"]==target and rows[0]["status"]=="failed",
            "not exact expected genuine stock red")
    detail = rows[0]["detail"]
    if target == PROFILE:
        require("OverflowException" in detail and "GiProfileThumbnails" in detail, "wrong stock profile failure")
    else:
        require(re.search(r"Expected:\s*True",detail,re.I) and re.search(r"But was:\s*False",detail,re.I) and
                "AValidQuantizedBoundaryScaleKeepsTheRealStudioPreview" in detail and
                re.search(r"GiStampStudioTests\.cs(?::\s*81\b|\s+line\s+81\b|\(81(?:,\d+)?\))",detail,re.I),
                "wrong stock preview failure or missing exact quantized-pose assertion line 81")
    return {"mode":"stock", "case":target, "failure":detail, "sha256":hashlib.sha256(Path(path).read_bytes()).hexdigest()}

def green(paths, target):
    require(target in (PROFILE, STAMP), "unexpected target")
    all_rows = []
    summary = {}
    for mode,path in paths.items():
        cases = report(path)
        require(any(c["status"]=="passed" for c in cases), mode+" has no passes")
        require(not any(c["status"] in ("failed","inconclusive") for c in cases), mode+" has nonpassing required cases")
        skips = [c for c in cases if c["status"]=="skipped"]
        require(all(c["name"] in OPTIONAL_SAMPLES and
                    "Import Gi's "+OPTIONAL_SAMPLES[c["name"]]+" sample to exercise this component." in c["detail"] for c in skips),
                mode+" has non-optional skipped cases; no GPU/Burst/guard waiver")
        summary[mode] = {"passed":sum(c["status"]=="passed" for c in cases), "skipped_not_credited":skips,
                         "sha256":hashlib.sha256(Path(path).read_bytes()).hexdigest()}
        for name in REQUIRED_COVERAGE[mode]:
            matches = [c for c in cases if c["name"]==name]
            require(len(matches)==1 and matches[0]["status"]=="passed", "missing required assembly representative "+name)
        summary[mode]["required_coverage"] = list(REQUIRED_COVERAGE[mode])
        if mode=="EditMode":
            matches = [c for c in cases if c["name"]==target]
            require(len(matches)==1 and matches[0]["status"]=="passed", "missing exact candidate editor fixture")
        all_rows += cases
    for name in (PROCESS,VECTOR):
        matches = [c for c in all_rows if c["name"]==name]
        require(bool(matches) and all(c["status"]=="passed" for c in matches), "missing actual Burst sentinel "+name)
    for boolean in ("false","true"):
        matches = [c for c in all_rows if c["name"].lower()==REWIND.lower()+"("+boolean+")"]
        require(bool(matches) and all(c["status"]=="passed" for c in matches),"missing actual Burst rewind control "+boolean)
    return {"mode":"candidate", "case":target, "suites":summary, "burst_required":[PROCESS,VECTOR,REWIND+"(False)",REWIND+"(True)"]}

if __name__ == "__main__":
    import os
    command = sys.argv[1]
    if command=="guard":
        require(event_guard(json.loads(Path(os.environ["GITHUB_EVENT_PATH"]).read_text(encoding="utf-8")),os.environ,sys.argv[2]),
                "not exact first-owner validation event/route")
        checkout_guard(os.environ)
    elif command=="stock":
        path,target,code=sys.argv[2:]
        print(json.dumps(stock(path,target,int(code)),indent=2))
    elif command=="candidate":
        edit,play,target=sys.argv[2:]
        print(json.dumps(green({"EditMode":edit,"PlayMode":play},target),indent=2))
    else:
        raise SystemExit("unexpected validation command")
