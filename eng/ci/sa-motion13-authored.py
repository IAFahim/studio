import hashlib
import json
import os
import re
import shutil
import sys
import tarfile
from collections import deque
from pathlib import Path
from xml.etree import ElementTree as ET

UAL = "com.humanoid.clips"
UAL_TREE = "6f5312ac8aaf5e09caed958267806dc5e6b1aa91"
UAL_BLOBS = {
    "Models/UAL1_Standard.fbx": "b78dad85fbd84361e2e9980d54b628cb7e7648ff",
    "Models/UAL1_Standard.fbx.meta": "2241530e92ac28eff363cc618e9e7cb26adb64a6",
    "Models/UAL2_Standard.fbx": "4848c23dc7183a21ad9c05912f9385c50a07486e",
    "Models/UAL2_Standard.fbx.meta": "9170bc2fe3f6f75a19d16b2aa91118e2672b0ae9",
}
UAL_GUIDS = ("db7f275984ff6676ba74ed7adec9570e", "14058b2e1ef6472bb9582c7eafffc1ba")
SAMPLE = {
    "Editor/ReactionsDemoBuilder.asmdef": "e1b9c52e5303e2f4a12bb0aea9707779572e0c74",
    "Editor/ReactionsDemoBuilder.cs": "ff4fbe15e98ab6e9c20e0823133860d581f1448a",
    "ReactionsDemo.asmdef": "39c8dcf3d06e15e1de9c54ffaf4c71319ea815e0",
    "ReactionsDemo.cs": "b73c81a1dd057d5b267ceac1eb995dfffd960808",
    "Tests/Editor/ReactionsDemo.Tests.Editor.asmdef": "06f0e7d530363bc76b0108c2e6095f55fa387cde",
    "Tests/Editor/ReactionsDemoUalTestSetup.cs": "d178c5ad06353c5cfa1d9243e29c3a17ff6ea25a",
    "Tests/ReactionsDemo.Tests.asmdef": "6b5a928909f3ac0a39c5b2b8da42d928431e5d8a",
    "Tests/ReactionsDemoGetUpPlayModeTests.cs": "5cd7671c8b4bf17eafdaafd0d7f870f934114cea",
    "Tests/ReactionsDemoScopePlayModeTests.cs": "41f740fa53c2e54b112c1bc1067de2d323fca6c5",
}
BASE = "SA.Reactions.Samples.Tests."
ADOPTED = "StandaloneRetainsHostAdoptedStepAndRestoresOnlyItsOwnFields"
PHASES = {
    "builder": ("EditMode", "ReactionsDemo.Tests.Editor", BASE + "Editor.ReactionsDemoBuilderEditModeTests.", (
        "BuildUalWiresLayToIdleAndIdleLoopOnNewAndExistingPrefabs",
        "ScratchBuildAndPrebuildPreserveDirtyOpenScenesAndLiveActiveHandle",
    )),
    "getup": ("PlayMode", "ReactionsDemo.Tests", BASE + "ReactionsDemoGetUpPlayModeTests.", (
        "BackDownKnockdownCompletesGetUpWithContinuousWorldHandoffAndNoIdleInterruption",
        "FaceDownKnockdownIsRejectedWithoutEnteringGetUpOrMutatingRoot",
    )),
    "isolation": ("PlayMode", "ReactionsDemo.Tests", BASE + "ReactionsDemoRigIsolationPlayModeTests.", (
        "AuthoredAdditiveDemoPreservesForeignRigAndDynamicBody",
    )),
    "standalone": ("PlayMode", "ReactionsDemo.Tests", BASE + "ReactionsDemoStandalonePlayModeTests.", (
        "StandaloneAddsFloorThenYieldsToAdditiveHostChanges",
        "StandaloneRemovesItsUnchangedOwnedStepDuringAdditiveLoad",
        ADOPTED,
        "StandaloneReleasesSupportWhenItsSubSceneIsDisabled",
        "StandaloneReleasesSupportWhenItsSubSceneStopsAutoLoading",
    )),
}
PHASES["planted-adopted"] = (*PHASES["standalone"][:3], (ADOPTED,))
FAIL_ASSERTION = "Only the demo tuning should revert; the host's Gravity must survive."


def need(ok, reason):
    if not ok:
        raise ValueError(reason)


def git_digest(kind, data):
    return hashlib.sha1(f"{kind} {len(data)}\0".encode() + data).hexdigest()


def get_tree(files):
    by_name = {}
    for parts, blob in files.items():
        node = by_name
        for part in parts[:-1]:
            node = node.setdefault(part, {})
        node[parts[-1]] = blob

    def body(node):
        entries = []
        for name, value in node.items():
            entry = name.encode("ascii")
            is_dir = isinstance(value, dict)
            digest = body(value) if is_dir else value
            mode = b"40000 " if is_dir else b"100644 "
            entries.append((entry + (b"/" if is_dir else b""), mode + entry + b"\0" + bytes.fromhex(digest)))
        return git_digest("tree", b"".join(data for _, data in sorted(entries)))

    return body(by_name)


def unpack(archive, destination):
    files, dirs = {}, set()
    with tarfile.open(archive, "r:") as stream:
        for member in stream:
            parts = tuple(member.name.rstrip("/").split("/"))
            need(parts[0] == UAL and all(re.fullmatch(r"[A-Za-z0-9_.-]{1,90}", p) and p not in (".", "..") for p in parts), "unexpected-archive-path")
            need(len(parts) <= 8 and (member.isdir() or member.type in (tarfile.REGTYPE, tarfile.AREGTYPE)), "unexpected-archive-entry")
            if member.isdir():
                need(parts not in dirs and len(dirs) < 40, "unexpected-archive-directory")
                dirs.add(parts)
                continue
            need(len(parts) >= 2 and parts not in files and len(files) < 40
                 and member.mode & 0o7111 == 0 and 0 <= member.size <= 25_000_000, "unexpected-archive-file")
            fd = stream.extractfile(member)
            need(fd is not None, "missing-archive-file")
            target = destination.joinpath(*parts)
            target.parent.mkdir(parents=True, exist_ok=True)
            digest = hashlib.sha1(f"blob {member.size}\0".encode())
            with fd, target.open("xb") as output:
                for block in iter(lambda: fd.read(1024 * 1024), b""):
                    digest.update(block)
                    output.write(block)
            files[parts] = digest.hexdigest()
    need(dirs == {parts[:i] for parts in files for i in range(1, len(parts))}, "unexpected-archive-dirs")
    need(all(files.get((UAL, *path.split("/"))) == sha for path, sha in UAL_BLOBS.items()), "wrong-authored-fbx-or-meta")
    need(get_tree({parts[1:]: sha for parts, sha in files.items()}) == UAL_TREE, "wrong-authored-package-tree")


def prepare(studio, project, assets, phase):
    reactions = project / "libs/sa-motion/packages/com.sa.unity.reactions"
    package_dst = project / "libs/humanoid-clips" / UAL
    shutil.copytree(assets / UAL, package_dst)
    read = lambda path: json.loads(path.read_text(encoding="utf-8"))
    manifest = read(studio / "Packages/manifest.json")
    locked = read(studio / "Packages/packages-lock.json")["dependencies"]
    local = {
        "com.sa.unity": "file:../libs/com.sa.unity",
        "com.sa.motion.unity": "file:../libs/sa-motion/packages/com.sa.motion.unity",
        "com.sa.unity.ik": "file:../libs/sa-motion/packages/com.sa.unity.ik",
        "com.sa.unity.reactions": "file:../libs/sa-motion/packages/com.sa.unity.reactions",
        UAL: "file:../libs/humanoid-clips/" + UAL,
    }
    need(not manifest.get("scopedRegistries") and all(manifest["dependencies"].get(name) == path for name, path in local.items())
         and manifest["dependencies"]["com.unity.inputsystem"] == "7.0.0"
         and manifest["dependencies"]["com.unity.render-pipelines.universal"] == "17.7.0"
         and locked["com.unity.test-framework"]["version"] == "1.9.0"
         and locked["com.unity.test-framework"]["source"] == "builtin", "wrong-studio-manifest-pin")
    roots = dict(local, **{"com.unity.inputsystem": "7.0.0", "com.unity.test-framework": "1.9.0",
                         "com.unity.render-pipelines.universal": "17.7.0"})
    packages = {name: read(project / path.removeprefix("file:../") / "package.json") for name, path in local.items()}
    need(all(pkg["name"] == name for name, pkg in packages.items()) and packages[UAL]["dependencies"] == {}, "wrong-local-package")
    pinned, pending = {}, deque((name, 0) for name in sorted(roots))
    while pending:
        name, depth = pending.popleft()
        if name in pinned:
            continue
        if name in packages:
            entry = {"version": roots[name], "source": "local", "dependencies": packages[name].get("dependencies", {})}
            for dependency, version in entry["dependencies"].items():
                if dependency in packages:
                    resolved = packages[dependency]["version"]
                    need(resolved == version or (name, dependency, version, resolved) in {
                        ("com.sa.unity.ik", "com.sa.unity", "0.4.0", "0.4.1"),
                        ("com.sa.unity.reactions", "com.sa.unity", "0.4.0", "0.4.1"),
                    }, "wrong-local-dependency")
        else:
            need(re.fullmatch(r"com[.]unity[.][a-z0-9_.-]+", name), "unexpected-non-unity-dependency")
            entry = dict(locked[name])
            need(entry["source"] in ("builtin", "registry") and
                 (entry["source"] == "builtin" or entry["url"] == "https://packages.unity.com"), "wrong-registry")
        entry["depth"] = depth
        pinned[name] = entry
        pending.extend((child, depth + 1) for child in entry["dependencies"])
    need(len(pinned) == 37 and {n for n, p in pinned.items() if p["source"] == "local"} == local.keys(), "wrong-package-closure")
    packages_dir = project / "Packages"
    (packages_dir / "manifest.json").write_text(json.dumps({"dependencies": roots}, indent=2) + "\n")
    (packages_dir / "packages-lock.json").write_text(json.dumps({"dependencies": pinned}, indent=2) + "\n")
    source = reactions / "Samples~/ReactionsDemo"
    sample = project / "Assets/AuthoredReactions"
    for path, sha in SAMPLE.items():
        data = (source / path).read_bytes()
        need(git_digest("blob", data) == sha, "wrong-sample-source")
        target = sample / path
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(data)
    if phase == "planted-adopted":
        target = sample / "ReactionsDemo.cs"
        data = target.read_bytes()
        line = b"                RestorePhysicsStep();\n"
        need(data.count(line) == 1, "wrong-plant-site")
        target.write_bytes(data.replace(line, b"", 1))


def seal(project, before):
    required = json.loads(before.read_text(encoding="utf-8"))["dependencies"]
    resolved = json.loads((project / "Packages/packages-lock.json").read_text(encoding="utf-8"))["dependencies"]
    for name, expected in required.items():
        need(name in resolved and all(resolved[name].get(key) == expected.get(key)
                                     for key in ("version", "source", "url", "dependencies")), "unity-resolved-an-unpinned-package")
    assets = project / "libs/humanoid-clips" / UAL
    for path, digest in UAL_BLOBS.items():
        need(git_digest("blob", (assets / path).read_bytes()) == digest, "unity-changed-authored-fbx-or-meta")


def authored_receipt(editor):
    def row(marker):
        rows = re.findall(r"(?m)^SA_GETUP_RECEIPT[|] " + marker + r" ([^\r\n]+)\r?$", editor)
        need(len(rows) == 1, "missing-or-duplicate-" + marker.lower().replace("_", "-"))
        return rows[0]

    pins = row("PINS")
    guids = "ual1=" + UAL_GUIDS[0] + " ual2=" + UAL_GUIDS[1] + " "
    need(pins.startswith(guids) and "layToIdle=" + UAL_GUIDS[1] + ":" in pins
         and "idleLoop=" + UAL_GUIDS[0] + ":" in pins and pins.endswith(" layLoop=False"), "wrong-authored-clip-pins")
    dimensions = re.search(r"\blayDuration=(\d{1,3}\.\d{4})s layFps=(\d{1,3}\.\d) layLoop=False$", pins)
    need(dimensions and all(float(x) > 0 for x in dimensions.groups()), "wrong-authored-clip-dimensions")
    row("BAKED_CLIP")
    row("HANDOFF")
    row("HANDOFF_TICK")
    row("STAND_HANDOFF_TICK")
    need(re.search(r"(?m)^SA_GETUP_RECEIPT[|] STAND_BLEND_FRAME ", editor), "missing-stand-blend-frame")
    complete = re.match(r"getUpFrames=(\d{1,4}) getUpSeconds=(\d{1,3}\.\d{3})s maxPhase=(\d\.\d{4})"
                        r" maxStepDuringGetUp=(\d{1,3}\.\d{4})m idleInterruptions=0 standRoot=", row("COMPLETED"))
    face = re.fullmatch(r"decision=FaceDown upAgreement=(-\d\.\d{4}) tiltDeg=(\d{1,3}\.\d)"
                        r" warned=1 rootMutated=false framesObserved=(\d{1,4})", row("FACEDOWN_CONTROL"))
    need(complete and int(complete[1]) > 0 and float(complete[2]) > 0 and .95 <= float(complete[3]) <= 1, "wrong-completed-witness")
    need(face and -1 <= float(face[1]) < 0 and 90 < float(face[2]) <= 180 and int(face[3]) > 0, "wrong-face-down-witness")
    return {"clip": "LayToIdle", "stand": "Idle_Loop", "ual_guids": UAL_GUIDS, "lay_duration_sec": float(dimensions[1]),
            "lay_fps": float(dimensions[2]), "get_up_frames": int(complete[1]), "max_phase": float(complete[3]),
            "max_step_m": float(complete[4]), "idle_interruptions": 0, "face_down_deg": float(face[2]), "face_down_root_mutated": False}


def verify(phase, status, xml, log):
    _, _, prefix, names = PHASES[phase]
    planted = phase == "planted-adopted"
    need(status in ((1, 2) if planted else (0,)), "wrong-editor-status")
    need(xml.is_file() and log.is_file() and 0 < xml.stat().st_size <= 1024 * 1024
         and 0 < log.stat().st_size <= 32 * 1024 * 1024, "missing-or-oversized-fresh-evidence")
    raw = xml.read_bytes()
    editor = log.read_text(encoding="utf-8", errors="replace")
    need(re.search(r"(?mi)\b7000[.]0[.]0a22\s*[(]dbac4d68c4de[)]", editor), "wrong-editor-version")
    need(not re.search(r"(?mi)\berror +CS\d{4,5}\b|scripts have compiler errors|an error occurred while resolving packages|package resolution failed", editor),
         "compile-or-import-error")
    need(not re.search(r"(?mi)^.*(?:Assets[/\\]AuthoredReactions|libs[/\\](?:sa-motion|com[.]sa[.]unity|humanoid-clips)|Packages[/\\](?:com[.]sa[.]|com[.]humanoid[.]clips)).*\bwarning +[A-Z]{2,}\d{3,5}\b", editor),
         "owned-source-compiler-warning")
    need(not re.search(rb"(?i)<!DOCTYPE|<!ENTITY", raw), "unsafe-nunit-xml")
    report = ET.fromstring(raw)
    goal = "Failed" if planted else "Passed"
    need(report.tag == "test-run" and report.get("result") in ({"Failed", "Failed(Child)"} if planted else {goal}), "wrong-nunit-root")
    counts = {"total": len(names), "passed": len(names) - int(planted), "failed": int(planted), "skipped": 0, "inconclusive": 0}
    need(all(report.get(key) == str(value) for key, value in counts.items()), "wrong-nunit-totals")
    tests = report.findall(".//test-case")
    need(sorted(test.get("fullname", "") for test in tests) == sorted(prefix + name for name in names)
         and all(test.get("result") == goal for test in tests), "wrong-named-case-or-verdict")
    if planted:
        need(FAIL_ASSERTION in tests[0].findtext("failure/message", ""), "planted-failed-at-unrelated-assertion")
    receipt = {"scope": "authored-reactions-only-not-full-studio", "outcome": "VERIFIED", "phase": phase,
               "cases": {name: goal for name in names}, "counts": counts, "unity": "7000.0.0a22 (dbac4d68c4de)",
               "nunit_sha256": hashlib.sha256(raw).hexdigest(), "editor_log_sha256": hashlib.sha256(log.read_bytes()).hexdigest(),
               "pins": {key.lower(): os.environ[key] for key in ("STUDIO_BASE", "SA_HEAD", "MOTION_HEAD", "MOTION_TREE", "UAL_HEAD", "GITHUB_SHA")}}
    if phase == "getup":
        receipt["measurements"] = authored_receipt(editor)
    return receipt


def blocked(phase, status, xml, log, reason):
    _, _, prefix, names = PHASES[phase]
    cases = {name: "Missing" for name in names}
    compilers = []
    if xml.is_file() and 0 < xml.stat().st_size <= 1024 * 1024:
        raw = xml.read_bytes()
        if not re.search(rb"(?i)<!DOCTYPE|<!ENTITY", raw):
            try:
                report = ET.fromstring(raw)
                results = {}
                for item in report.findall(".//test-case"):
                    fullname = item.get("fullname", "")
                    if fullname.startswith(prefix) and fullname[len(prefix):] in cases:
                        name, result = fullname[len(prefix):], item.get("result")
                        results[name] = "Duplicate" if name in results else (result if result in {
                            "Passed", "Failed", "Skipped", "Inconclusive"
                        } else "Other")
                cases.update(results)
            except ET.ParseError:
                pass
    if log.is_file() and 0 < log.stat().st_size <= 32 * 1024 * 1024:
        compilers = sorted(set(re.findall(r"\berror +CS(\d{4,5})\b", log.read_text(encoding="utf-8", errors="replace"))))[:16]
    return {"scope": "authored-reactions-only-not-full-studio", "outcome": "BLOCKED", "phase": phase,
            "cases": cases, "editor_exit": status, "reason": reason, "compiler_errors": ["CS" + x for x in compilers]}


def safe_reason(exc):
    reason = str(exc)
    return reason if type(exc) is ValueError and re.fullmatch(r"[a-z0-9-]{1,100}", reason) else "invalid-or-missing-input"


def main(args):
    match args:
        case ["unpack", archive, destination]:
            unpack(Path(archive), Path(destination))
        case ["prepare", studio, project, assets, phase]:
            prepare(Path(studio), Path(project), Path(assets), phase)
        case ["seal", project, before]:
            seal(Path(project), Path(before))
        case ["options", phase]:
            platform, assembly, prefix, names = PHASES[phase]
            template = "^" + prefix.replace(".", "[.]") + "(" + "|".join(names) + ")$"
            print(platform, assembly, template, sep="\t")
        case ["verify", phase, status, xml, log, receipt_path]:
            try:
                receipt = verify(phase, int(status), Path(xml), Path(log))
            except (ValueError, OSError, ET.ParseError) as exc:
                receipt = blocked(phase, int(status), Path(xml), Path(log), safe_reason(exc))
            Path(receipt_path).write_text(json.dumps(receipt, indent=2, sort_keys=True) + "\n", encoding="utf-8")
            if receipt["outcome"] == "BLOCKED":
                print(f"BLOCKED {phase}: {receipt['reason']}")
                raise SystemExit(1)
            print(f"VERIFIED {phase}: {receipt['counts']}")
        case _:
            raise ValueError("unknown-operation")


if __name__ == "__main__":
    try:
        main(sys.argv[1:])
    except (ValueError, OSError, KeyError, tarfile.TarError, ET.ParseError, TypeError) as exc:
        marker = "BLOCKED-LOCAL" if sys.argv[1:2] == ["unpack"] else "BLOCKED"
        print(marker + ": authored native gate: " + safe_reason(exc), file=sys.stderr)
        raise SystemExit(1) from None
