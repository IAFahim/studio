import fcntl
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import time
import unittest

ROOT = Path(__file__).resolve().parents[2]

FAKE_UNITY = """#!/usr/bin/env python3
from pathlib import Path
import os
import signal
import sys
import time

args = sys.argv[1:]

def arg(name):
    return Path(args[args.index(name) + 1])

phase = "tests" if "-runTests" in args else "compile"
if "-executeMethod" in args:
    phase = {
        "ConfirmCompilation": "compile",
        "ImportAllThenQuit": "import",
        "BuildAllThenQuit": "build",
        "OpenForPeople": "open",
    }[args[args.index("-executeMethod") + 1].rsplit(".", 1)[-1]]
with open(os.environ["UNITY_CALLS"], "a") as calls:
    calls.write(phase + "\\n")
log = arg("-logFile")
project = arg("-projectPath")
studio_assembly = project / "Library/ScriptAssemblies/Studio.Editor.dll"
timeline_menu_assembly = studio_assembly.with_name("Tl.Generated.Menus.Editor.dll")
timeline_menu = project / "Assets/Tl Generated/Editor/TlMenus/Example_TlMenu.cs"
timeline_definition = timeline_menu.with_name("Tl.Generated.Menus.Editor.asmdef")
if phase in {"import", "build", "open"}:
    if phase == os.environ.get("DEMO_EARLY"):
        log.write_text("Unity started")
        sys.exit(0)
    log.write_text("STUDIO_DEMO Completed " + phase + " with 0 failures.\\n")
    if phase == "open":
        time.sleep(0.5)
    sys.exit(1 if phase == os.environ.get("DEMO_FAIL") else 0)
if phase == "compile":
    scenario = os.environ.get("COMPILE_SCENARIO", "pass")
    if scenario == "early":
        log.write_text("Unity started\\n")
        sys.exit(0)
    if scenario == "no-method":
        log.write_text("Exiting batchmode successfully now!\\n")
        sys.exit(0)
    if scenario == "hang":
        def stop(*_):
            time.sleep(0.3)
            Path(os.environ["UNITY_CALLS"] + ".stopped").touch()
            sys.exit(143)
        signal.signal(signal.SIGTERM, stop)
        Path(os.environ["UNITY_CALLS"] + ".ready").touch()
        while True:
            signal.pause()
    if scenario == "warn":
        source = os.environ.get("WARNING_SOURCE", "Assets/Studio/Demo.cs")
        log.write_text(f"{source}(1,2): warning CS1000: warning\\n")
    generated = scenario == "menus-loop" or (scenario == "menus" and not log.name.endswith("-menus.log"))
    with log.open("a") as file:
        if generated:
            file.write("STUDIO_COMPILE Generated Timeline menu scripts.\\n")
        file.write("STUDIO_COMPILE Loaded the Studio Editor assembly in Unity 7000.0.0a22\\n")
    if scenario in {"menus", "pass"}:
        timeline_menu.parent.mkdir(parents=True, exist_ok=True)
        timeline_definition.write_text("generated menu assembly definition")
        timeline_menu.write_text("generated track menu")
        if not generated:
            studio_assembly.parent.mkdir(parents=True, exist_ok=True)
            studio_assembly.write_text("compiled Studio Editor")
            timeline_menu_assembly.write_text("compiled track menu")
    sys.exit(1 if scenario == "fail" else 0)

if "-nographics" in args:
    platform = os.environ.get("S_TEST_PLATFORM")
    assert not platform or arg("-testPlatform").name == platform
    selector = os.environ.get("S_TEST_FILTER")
    filters = [args[i + 1] for i, name in enumerate(args) if name == "-testFilter"]
    assert filters == ([selector] if selector else [])
if os.environ.get("REQUIRE_SETTLED_MENUS") and not (timeline_menu_assembly.is_file() and timeline_menu.is_file() and timeline_definition.is_file()):
    log.write_text("Reloading scripts after generating Timeline menus")
    sys.exit(0)
scenario = os.environ.get("TEST_SCENARIO", "pass")
if scenario != "no-log":
    log.write_text("Assets/Studio/Demo.cs(1,2): error CS1000: compile error\\n" if scenario == "error-log" else "Unity test output\\n")
if scenario == "no-results":
    sys.exit(0)
counts = 'result="Skipped:Ignored" total="2" passed="1" failed="0" skipped="1" inconclusive="0"'
cases = '<test-case result="Passed" /><test-case result="Skipped" />'
if scenario == "inconclusive":
    counts = counts.replace('skipped="1"', 'skipped="0"').replace('inconclusive="0"', 'inconclusive="1"')
    cases = cases.replace('result="Skipped"', 'result="Inconclusive" fullname="Example.Graphics"')
if scenario == "all-skipped":
    counts = counts.replace('passed="1"', 'passed="0"').replace('skipped="1"', 'skipped="2"')
    cases = cases.replace('Passed', 'Skipped')
if scenario == "inconsistent":
    cases = cases.replace('Passed', 'Failed')
if arg("-testPlatform").name == "EditMode" and scenario in ("pass", "showcase-skipped", "retreat-missing", "low-health-missing", "input-missing"):
    namespace = "Studio.MotionMatching.Tests.StudioWalkProgramTests"
    cases += '<test-case fullname="Inp.UnityHost.Tests.StarterTests.StarterCreatesLinkedAssetsAndKeepsDesignerEdits" result="Passed" />'
    cases += f'<test-case fullname="{namespace}.SeveralWholeCyclesPreserveTheCurrentStepsElapsedTime" result="Passed" />'
    cases += f'<test-case fullname="{namespace}.ACorruptClockRecoversOnTheNextUpdate" result="Passed" />'
    cases += '<test-case fullname="Studio.Editor.Tests.StudioPyDemoListTests.PyGrabAndPySurfacesAreListedUnderPyWithTheirCards" result="Passed" />'
    cases += '<test-case fullname="Studio.Editor.Tests.StudioBondElementsListTests.SetUpAllDemosBuildsTheElementsPlaygroundAndTheWindowShowsItsCard" result="Passed" />'
    counts = counts.replace('total="2"', 'total="7"').replace('passed="1"', 'passed="6"')
if arg("-testPlatform").name == "PlayMode" and scenario in ("pass", "showcase-skipped", "walk-missing", "retreat-missing", "low-health-missing", "input-missing"):
    namespace = "Studio.Showcase.Tests.StudioShowcaseTests"
    live_numbers = "Skipped" if scenario == "showcase-skipped" else "Passed"
    cases += '<test-case fullname="Studio.Showcase.Tests.MotionMatchingPlaybackTests.TheMotionMatchingDemoPlaysEveryRequestedGait" result="Passed" />'
    cases += f'<test-case fullname="{namespace}.EveryLibraryRunsTogether" result="Passed" />'
    cases += f'<test-case fullname="{namespace}.ThePanelDrawsTheLiveNumbers" result="{live_numbers}" />'
    cases += '<test-case fullname="Studio.Showcase.Tests.StudioPyGrabTests.TheBuiltSceneGrabsWithItsSettingsAsset" result="Passed" />'
    cases += '<test-case fullname="Studio.Showcase.Tests.StudioPySurfacesTests.TheBuiltSceneRunsWithItsSettingsAsset" result="Passed" />'
    cases += '<test-case fullname="Studio.Showcase.Tests.StudioBondElementsTests.TheBuiltPlaygroundSpreadsFireAndKeepsTheSoakedCrateWet" result="Passed" />'
    if scenario != "input-missing":
        for method in ("AGamepadDrivesTheGeneratedActionsAndCombo", "BlockClearHoldAndMashReachTheLiveSession", "ShowComboDeliversToEverySquadMember"):
            cases += f'<test-case fullname="Studio.Showcase.Tests.InputLabTests.{method}" result="Passed" />'
    if scenario != "retreat-missing":
        cases += '<test-case fullname="Bond.Unity.Sv.Tl.Tests.PlayMode.BondTimelineUnitPlayModeTests.ARulePlaysTheDesignersTimelineInTheRealSceneAndRewindPutsItBack" result="Passed" />'
    if scenario != "low-health-missing":
        cases += '<test-case fullname="Bond.Unity.Sv.Tl.Tests.PlayMode.BondTimelineUnitPlayModeTests.DefaultLowHealthRuleStartsRetreatFromSvAndReentersOnce" result="Passed" />'
    passed = cases.count('result="Passed"')
    skipped = cases.count('result="Skipped"')
    counts = f'result="Skipped:Ignored" total="{passed + skipped}" passed="{passed}" failed="0" skipped="{skipped}" inconclusive="0"'
if os.environ.get("GRAPHICS"):
    if "-nographics" in args:
        cases = cases.replace('<test-case result="Skipped" />', '<test-case result="Skipped" fullname="Studio.Gpu.Frame(7)" classname="Studio.Gpu" methodname="Frame"><reason><message>no graphics device (-nographics)</message></reason></test-case>')
    else:
        assert "-force-vulkan" in args or "-force-d3d11" in args or sys.platform == "darwin"
        assert args[args.index("-testFilter")+1] == "Studio.Gpu.Frame"
        name = "Studio.Gpu.Frame(7)" if os.environ["GRAPHICS"] == "pass" else "Studio.Gpu.Frame(8)"
        counts = 'result="Passed" total="1" passed="1" skipped="0" failed="0" inconclusive="0"'
        cases = f'<test-case fullname="{name}" result="Passed" />'
if scenario == "malformed":
    cases = "<test-case"
arg("-testResults").write_text(f"<test-run {counts}>{cases}</test-run>\\n")
sys.exit(2 if scenario == "exit-two" else 0)
"""

FAKE_DOCKER = """#!/usr/bin/env python3
from pathlib import Path
import os
import sys

args = sys.argv[1:]
Path(os.environ["DOCKER_CALLS"]).touch()
if os.environ.get("DOCKER_SCENARIO") == "lost-exec":
    sys.exit(0)
assert args.pop(0) == "exec"
for key in ("S_TEST_FILTER", "S_TEST_PLATFORM"):
    assert args.count(f"{key}={os.environ.get(key, '')}") == 1
root = Path(os.environ["STUDIO_LLM_HOME"])
while args[0] != "ci":
    option, value = args[:2]
    del args[:2]
    if option == "-e":
        key, value = value.split("=", 1)
        if key == "HOME":
            continue
        if value.startswith("/home/runner/"):
            value = str(root / value.removeprefix("/home/runner/"))
        os.environ[key] = value
    elif option == "-w":
        os.chdir(root / value.removeprefix("/home/runner/"))
    else:
        assert option == "-u"
args.pop(0)
os.execvp(args[0], args)
"""


class GateTests(unittest.TestCase):
    def setUp(self):
        self.workspace = tempfile.TemporaryDirectory(prefix="studio gate ")
        self.addCleanup(self.workspace.cleanup)
        self.root = Path(self.workspace.name)
        self.project = self.root / "project"
        self.project.mkdir()
        (self.project / "Packages").mkdir()
        (self.project / "Packages/manifest.json").write_text('{"dependencies": {}}\n')
        (self.project / "ProjectSettings").mkdir()
        (self.project / "ProjectSettings/ProjectVersion.txt").write_text("m_EditorVersion: 7000.0.0a22\n")
        for path in ("s", "eng/unity-test-results.py", "eng/library-edits.py"):
            destination = self.project / path
            destination.parent.mkdir(parents=True, exist_ok=True)
            if (ROOT / path).exists():
                shutil.copy2(ROOT / path, destination)
        self.logs = self.root / "test logs"
        self.calls = self.root / "unity calls"
        unity = self.executable("fake-unity", FAKE_UNITY)
        self.env = os.environ | {
            "STUDIO_LOG_DIR": str(self.logs),
            "UNITY": str(unity),
            "UNITY_CALLS": str(self.calls),
            "S_TEST_FILTER": "",
            "S_TEST_PLATFORM": "",
            "STUDIO_UNITY_TIMEOUT": "",
            "STUDIO_UNITY_LOCK": str(self.project / "Logs/s/unity.lock"),
        }

    def executable(self, name, source):
        path = self.root / name
        path.write_text(source)
        path.chmod(0o755)
        return path

    def run_command(self, args, cwd, **environment):
        return subprocess.run(
            args, cwd=cwd, env=self.env | environment, text=True,
            stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=15,
        )

    def studio(self, command, **environment):
        return self.run_command(["bash", "./s", command], self.project, **environment)

    def sample_folders(self):
        package = self.project / "libs/example/com.example"
        source = package / "Samples~/Demo"
        imported = self.project / "Assets/Samples/Example Package/1.0.0/Demo"
        source.mkdir(parents=True)
        imported.mkdir(parents=True)
        (self.project / "Packages/manifest.json").write_text(
            '{\n  "dependencies": {\n    "com.example": "file:../libs/example/com.example"\n  }\n}\n'
        )
        (package / "package.json").write_text(
            '{\n  "displayName": "Example Package",\n  "samples": [\n    {\n'
            '      "displayName": "Demo",\n      "path": "Samples~/Demo"\n    }\n  ]\n}\n'
        )
        return source, imported

    def test_standalone_binding_reports_counts_and_propagates_failure(self):
        script = """
source ./s q
check() { return 0; }
dotnet_ready() { return 0; }
net_together() { return 0; }
bond_lock() { return 0; }
sh() { return 0; }
bash() { return 0; }
env() { return 0; }
needle_reference() { return 0; }
dotnet() {
  echo "$PWD $*"
  echo "Passed! - Failed: 0, Passed: 9, Skipped: 0, Total: 9"
  return "$RESULT"
}
for lib in $LIBS; do mkdir -p "libs/$lib"; done
LIBS=""
net
"""
        for code in (0, 1):
            with self.subTest(code=code):
                result = self.run_command(["bash", "-c", script], self.project, RESULT=str(code))
                self.assertEqual(result.returncode, code, result.stdout)
                self.assertIn("binding: 9 passed" if code == 0 else "binding: failed", result.stdout)
                log = (self.logs / "net-binding.log").read_text()
                self.assertIn(f"{self.project} test eng/Binding.Tests -c Release -m:1", log)
                self.assertNotIn("Test run for", result.stdout)

    def test_standalone_counts_include_vstest_and_testing_platform(self):
        portable = self.root / "portable.log"
        portable.write_text("Passed!  - Failed:     0, Passed:   297, Skipped:  0, Total: 297, Duration: 9 s\n")
        inbetween = self.root / "inbetween.log"
        inbetween.write_text("Test run summary: Passed!\n  total: 201\n  failed: 0\n  succeeded: 185\n  skipped: 16\n")
        result = self.run_command(["bash", "-c", 'source ./s q && net_counts "$@"', "bash",
                                   str(portable), str(inbetween)], self.project)
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertEqual(result.stdout, "482 passed, 0 failed, 16 skipped")

    def test_sa_counts_only_current_projects_and_ignores_repeated_failure_output(self):
        receipts = self.project / "libs/sa/artifacts/verify"
        receipts.mkdir(parents=True)
        stale = receipts / "dotnet-Old.Tests.log"
        stale.write_text("Failed: 5, Passed: 99, Skipped: 7\n")
        failed = "Failed! - Failed: 1, Passed: 3, Skipped: 2, Total: 6\n"
        (receipts / "dotnet-Current.Tests.log").write_text(failed)
        (receipts / "dotnet-Other.Tests.log").write_text("Passed! - Failed: 0, Passed: 7, Skipped: 0, Total: 7\n")
        log = self.project / "sa.log"
        log.write_text("dotnet-Current.Tests    FAIL    4s\n" + failed
                       + "dotnet-Other.Tests    pass    1s\n"
                       + "Test run summary: Passed!\n  total: 8\n  failed: 0\n  succeeded: 7\n  skipped: 1\n"
                       + "Test run summary: Failed!\n  total: 3\n  failed: 1\n  succeeded: 2\n  skipped: 0\n")
        result = self.run_command(["bash", "-c", 'source ./s q && net_counts <(sa_results sa.log)'], self.project)
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertEqual(result.stdout, "19 passed, 2 failed, 3 skipped")
        self.assertTrue(stale.exists())

    def test_update_refreshes_a_stale_default_but_status_stays_offline(self):
        remote = self.root / "example origin"
        remote.mkdir()
        self.git(remote, "init", "-q", "-b", "master")
        (remote / "fixture").write_text("base")
        self.git(remote, "add", "fixture")
        self.git(remote, "commit", "-qm", "Base")
        self.git(remote, "branch", "unify/topic")
        library = self.project / "libs/example"
        self.git(self.project, "clone", "-q", str(remote), str(library))
        self.git(library, "remote", "set-head", "origin", "unify/topic")
        (remote / "fixture").write_text("updated")
        self.git(remote, "commit", "-qam", "New default tip")
        result = self.run_command(["bash", "-c", "source ./s q && LIBS=example && update"], self.project)
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertEqual(self.git(library, "rev-parse", "HEAD"), self.git(remote, "rev-parse", "HEAD"))
        self.assertEqual(self.git(library, "symbolic-ref", "refs/remotes/origin/HEAD").strip(),
                         "refs/remotes/origin/master")
        remote.rename(self.root / "offline")
        status = self.run_command(["bash", "-c", "source ./s q && LIBS=example && status"], self.project)
        self.assertEqual(status.returncode, 0, status.stdout)
        self.assertIn("0 behind master", status.stdout)

    def test_sample_check_preserves_authored_data_when_package_code_matches(self):
        source, imported = self.sample_folders()
        for folder in (source, imported):
            (folder / "Movement.cs").write_text("package code")
        authored = {
            "Walk.asset": "designer settings",
            "Demo.unity": "designer's scene",
            "Walk.asset.meta": "designer's metadata",
        }
        for file, text in authored.items():
            (source / file).write_text("package version")
            (imported / file).write_text(text)
        result = self.studio("c")
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertEqual({file: (imported / file).read_text() for file in authored}, authored)

    def test_sample_code_conflicts_stop_before_unity_and_leave_local_files(self):
        source, imported = self.sample_folders()
        (source / "Movement.cs").write_text("current package code")
        (source / "Added.asmref").write_text("new package assembly reference")
        local = {
            "Movement.cs": "previous package code or a local edit",
            "Custom.cs": "designer's code",
            "Custom.cs.meta": "designer's script metadata",
            "Removed.asmdef": "previous package assembly",
            "Removed.asmdef.meta": "previous package assembly metadata",
            "Demo.unity": "authored scene",
        }
        for file, text in local.items():
            (imported / file).write_text(text)
        result = self.studio("ci")
        self.assertNotEqual(result.returncode, 0, result.stdout)
        self.assertFalse(self.calls.exists(), result.stdout)
        for file in ("Movement.cs", "Added.asmref", "Custom.cs", "Removed.asmdef"):
            self.assertIn(file, result.stdout)
        self.assertIn("Reset Sample", result.stdout)
        self.assertEqual({p.name: p.read_text() for p in imported.iterdir()}, local)

    def test_an_extra_document_fails_the_check_first(self):
        (self.project / "eng/check-docs.py").write_text("raise SystemExit('docs/extra-guide.md')")
        result = self.studio("check")
        self.assertEqual(result.returncode, 1, result.stdout)
        self.assertIn("docs/extra-guide.md", result.stdout)
        self.assertNotIn("audit-unity-packages", result.stdout)

    def test_code_in_an_old_sample_folder_is_reported_and_preserved(self):
        _, imported = self.sample_folders()
        retired = imported.rename(imported.with_name("Retired Sample"))
        code = retired / "Retired.cs"
        code.write_text("old package code")
        result = self.studio("t")
        self.assertNotEqual(result.returncode, 0, result.stdout)
        self.assertIn("Retired Sample/Retired.cs", result.stdout)
        self.assertFalse(self.calls.exists(), result.stdout)
        self.assertEqual(code.read_text(), "old package code")

    def test_compile_requires_a_completed_log_with_zero_warnings(self):
        for scenario in ("early", "warn", "no-method"):
            with self.subTest(scenario=scenario):
                result = self.studio("c", COMPILE_SCENARIO=scenario)
                self.assertNotEqual(result.returncode, 0, result.stdout)
        result = self.studio("c")
        self.assertEqual(result.returncode, 0, result.stdout)

    def test_compile_counts_embedded_package_warnings(self):
        for source in ("Packages/com.iafahim.studio.editor/Studio.Authoring.Editor/JsonExportWindow.cs",
                       r"C:\.studio\Packages\com.iafahim.py.timeline\Py.Timeline\Demo.cs"):
            with self.subTest(source=source):
                result = self.studio("c", COMPILE_SCENARIO="warn", WARNING_SOURCE=source)
                self.assertNotEqual(result.returncode, 0, result.stdout)
                self.assertIn(source, result.stdout)

    def test_compile_ignores_external_package_warnings(self):
        for source in ("Library/PackageCache/com.iafahim.studio.editor@123/Editor/Demo.cs",
                       r"Editor\Data\Resources\PackageManager\BuiltInPackages\com.iafahim.py.timeline\Demo.cs",
                       "Packages/com.unity.timeline/Editor/Demo.cs"):
            with self.subTest(source=source):
                result = self.studio("c", COMPILE_SCENARIO="warn", WARNING_SOURCE=source)
                self.assertEqual(result.returncode, 0, result.stdout)

    def test_generated_timeline_menus_compile_before_unity_tests(self):
        result = self.studio("ci", COMPILE_SCENARIO="menus")
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertEqual(self.calls.read_text().splitlines(),
                         ["compile", "compile", "import", "build", "compile", "compile", "tests", "tests"])
        self.calls.unlink()
        result = self.studio("ci", COMPILE_SCENARIO="menus-loop")
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("changed on both compile passes", result.stdout)
        self.assertEqual(self.calls.read_text().splitlines(), ["compile", "compile"])

    def test_standalone_tests_prepare_timeline_menus_on_first_run_only(self):
        settings = {"COMPILE_SCENARIO": "menus", "REQUIRE_SETTLED_MENUS": "1", "S_TEST_PLATFORM": "PlayMode"}
        cache = self.project / "Library/Bee"
        cache.mkdir(parents=True)
        sentinel = cache / "existing-cache"
        sentinel.write_text("keep")
        result = self.studio("t", **settings)
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertEqual(self.calls.read_text().splitlines(), ["compile", "compile", "tests"])
        run, = self.logs.glob("tests.*")
        self.assertTrue((run / "prepare-menus.log").is_file())
        result = self.studio("t", **settings)
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertEqual(self.calls.read_text().splitlines(), ["compile", "compile", "tests", "tests"])
        self.assertEqual(sentinel.read_text(), "keep")

        assemblies = self.project / "Library/ScriptAssemblies"
        menus = self.project / "Assets/Tl Generated/Editor/TlMenus"
        (assemblies / "Assembly-CSharp-Editor.dll").write_text("unrelated Editor code")
        (menus.parent / "Legacy_TlMenu.cs").write_text("old track menu")
        (menus / "Other.cs").write_text("unrelated script")
        for output in (assemblies / "Tl.Generated.Menus.Editor.dll", assemblies / "Studio.Editor.dll",
                       menus / "Example_TlMenu.cs", menus / "Tl.Generated.Menus.Editor.asmdef"):
            with self.subTest(output=output.name):
                self.calls.unlink()
                output.unlink()
                result = self.studio("t", **settings)
                self.assertEqual(result.returncode, 0, result.stdout)
                self.assertEqual(self.calls.read_text().splitlines(), ["compile", "compile", "tests"])
                self.assertTrue(output.stat().st_size)
                self.assertEqual(sentinel.read_text(), "keep")

    def test_standalone_tests_fail_if_compilation_leaves_no_menu_output(self):
        result = self.studio("t", COMPILE_SCENARIO="missing-menus")
        self.assertNotEqual(result.returncode, 0, result.stdout)
        self.assertIn("Timeline menu outputs", result.stdout)
        self.assertEqual(self.calls.read_text().splitlines(), ["compile"])

    def test_standalone_tests_stop_when_timeline_menus_do_not_settle(self):
        result = self.studio("t", COMPILE_SCENARIO="menus-loop")
        self.assertNotEqual(result.returncode, 0, result.stdout)
        self.assertIn("changed on both compile passes", result.stdout)
        self.assertEqual(self.calls.read_text().splitlines(), ["compile", "compile"])

    def test_tests_require_successful_process_log_and_matching_nunit_cases(self):
        stale = self.logs / "tests.stale"
        stale.mkdir(parents=True)
        (stale / "EditMode.xml").write_text('<test-run result="Passed" total="1" passed="1" failed="0" skipped="0" inconclusive="0"><test-case result="Passed" /></test-run>')
        for scenario in ("exit-two", "all-skipped", "no-log", "no-results", "malformed", "inconsistent", "error-log"):
            with self.subTest(scenario=scenario):
                result = self.studio("t", TEST_SCENARIO=scenario)
                self.assertNotEqual(result.returncode, 0, result.stdout)
        result = self.studio("t")
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertIn("6 of 7 passed", result.stdout)

    def test_fixture_teardown_failure_is_reported_even_if_every_case_passed(self):
        xml = self.project / "result.xml"
        for outcome in ("Failed(Child)", "Passed"):
            with self.subTest(outcome=outcome):
                xml.write_text(
                    f'<test-run result="{outcome}" total="1" passed="1" failed="0" skipped="0" inconclusive="0">'
                    '<test-suite result="Failed" site="Child" fullname="Example">'
                    '<test-suite result="Failed" site="TearDown" fullname="Example.InputTests">'
                    '<failure><message>Settings were destroyed</message></failure>'
                    '<test-case result="Passed" fullname="Example.InputTests.Hotkey" />'
                    '</test-suite></test-suite></test-run>'
                )
                result = self.run_command(["python3", "eng/unity-test-results.py", str(xml)], self.project)
                self.assertNotEqual(result.returncode, 0, result.stdout)
                self.assertIn("Example.InputTests failed during TearDown", result.stdout)
                self.assertIn("Settings were destroyed", result.stdout)
                self.assertNotIn("Example failed", result.stdout)

    def test_inconclusive_case_is_reported_even_when_summary_says_skipped(self):
        result = self.studio("t", TEST_SCENARIO="inconclusive")
        self.assertNotEqual(result.returncode, 0, result.stdout)
        self.assertIn("Inconclusive test: Example.Graphics", result.stdout)

    def test_ci_stops_at_failed_compile_and_keeps_each_run(self):
        result = self.studio("ci", COMPILE_SCENARIO="fail")
        self.assertNotEqual(result.returncode, 0, result.stdout)
        self.assertEqual(self.calls.read_text().splitlines(), ["compile"])
        result = self.studio("ci")
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertEqual(self.calls.read_text().splitlines(), ["compile", "compile", "import", "build", "compile", "tests", "tests"])
        runs = list(self.logs.glob("ci.*"))
        self.assertEqual(len(runs), 2)
        self.assertEqual(sum((run / "compile.log").exists() for run in runs), 2)
        self.assertEqual(sum((run / "PlayMode.xml").exists() for run in runs), 1)

    def test_full_ci_stops_when_a_demo_fails(self):
        result = self.studio("ci", DEMO_FAIL="build")
        self.assertNotEqual(result.returncode, 0, result.stdout)
        self.assertEqual(self.calls.read_text().splitlines(), ["compile", "import", "build"])

    def test_ci_requires_both_demo_completion_markers(self):
        for phase in ("import", "build"):
            with self.subTest(phase=phase):
                result = self.studio("ci", DEMO_EARLY=phase)
                self.assertNotEqual(result.returncode, 0, result.stdout)
                self.assertIn(f"Demo {phase}: Unity did not record completion", result.stdout)
                self.assertNotIn("tests", self.calls.read_text().splitlines())

    def test_full_ci_requires_motion_matching_tests(self):
        result = self.studio("ci", TEST_SCENARIO="walk-missing")
        self.assertNotEqual(result.returncode, 0, result.stdout)
        self.assertIn("StudioWalkProgramTests.ACorruptClockRecoversOnTheNextUpdate", result.stdout)

    def test_full_ci_requires_the_input_lab(self):
        result = self.studio("ci", TEST_SCENARIO="input-missing")
        self.assertNotEqual(result.returncode, 0, result.stdout)
        self.assertIn("InputLabTests.ShowComboDeliversToEverySquadMember", result.stdout)

    def test_full_ci_requires_the_bond_retreat_scene(self):
        result = self.studio("ci", TEST_SCENARIO="retreat-missing")
        self.assertNotEqual(result.returncode, 0, result.stdout)
        self.assertIn("BondTimelineUnitPlayModeTests.ARulePlaysTheDesignersTimeline", result.stdout)

    def test_full_ci_requires_the_bond_low_health_default(self):
        result = self.studio("ci", TEST_SCENARIO="low-health-missing")
        self.assertNotEqual(result.returncode, 0, result.stdout)
        self.assertIn("BondTimelineUnitPlayModeTests.DefaultLowHealthRuleStartsRetreatFromSvAndReentersOnce", result.stdout)
        self.assertNotIn("BondTimelineUnitPlayModeTests.ARulePlaysTheDesignersTimeline", result.stdout)

    def test_full_ci_requires_showcase_tests(self):
        result = self.studio("ci", TEST_SCENARIO="showcase-skipped")
        self.assertNotEqual(result.returncode, 0, result.stdout)
        self.assertIn("Required tests did not pass:", result.stdout)
        self.assertIn("StudioShowcaseTests.ThePanelDrawsTheLiveNumbers", result.stdout)
        result = self.studio("t", TEST_SCENARIO="showcase-skipped")
        self.assertEqual(result.returncode, 0, result.stdout)

    def test_graphics_pass_requires_the_original_parameterized_cases(self):
        result = self.studio("graphics", GRAPHICS="pass")
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertIn("Graphics EditMode: 1 of 1 passed", result.stdout)
        self.assertIn("Graphics PlayMode: 1 of 1 passed", result.stdout)
        self.assertEqual(self.calls.read_text().splitlines().count("tests"), 4)
        result = self.studio("graphics", GRAPHICS="different")
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("Required tests did not pass: Studio.Gpu.Frame(7)", result.stdout)

    def test_graphics_gate_rejects_partial_or_unidentified_results(self):
        result = self.studio("graphics", S_TEST_PLATFORM="PlayMode")
        self.assertNotEqual(result.returncode, 0)
        self.assertFalse(self.calls.exists())
        result = self.studio("graphics")
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("no tests reported skipping for lack of graphics", result.stdout)

    def test_go_releases_batch_lock_before_opening_editor(self):
        self.prepare_llm()
        self.executable("unity", "#!/usr/bin/env bash\nexit 1\n")
        result = self.studio("g")
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertEqual(self.calls.read_text().splitlines(), ["import", "build", "open"])
        lock = Path(self.env["STUDIO_UNITY_LOCK"])
        deadline = time.monotonic() + 3
        while lock.exists() and time.monotonic() < deadline:
            time.sleep(0.025)
        self.assertFalse(lock.exists())

    def test_compile_preserves_outputs_through_a_linked_library(self):
        outside = self.root / "outside"
        outside.mkdir()
        (outside / "Bee").mkdir()
        (self.project / "Library").symlink_to(outside, target_is_directory=True)
        result = self.studio("c")
        self.assertTrue((outside / "Bee").is_dir())
        self.assertNotEqual(result.returncode, 0, result.stdout)

    def test_cancellation_keeps_lock_until_unity_stops(self):
        process = subprocess.Popen(
            ["bash", "./s", "c"], cwd=self.project,
            env=self.env | {"COMPILE_SCENARIO": "hang"},
            stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True,
        )
        lock = Path(self.env["STUDIO_UNITY_LOCK"])
        ready = Path(str(self.calls) + ".ready")
        try:
            deadline = time.monotonic() + 5
            while not ready.exists() and process.poll() is None and time.monotonic() < deadline:
                time.sleep(0.025)
            self.assertTrue(ready.exists())
            self.assertTrue(lock.is_dir())
            blocked = self.studio("c", STUDIO_LOG_DIR=str(self.root / "different logs"))
            self.assertNotEqual(blocked.returncode, 0, blocked.stdout)
            process.terminate()
            output, _ = process.communicate(timeout=5)
            self.assertEqual(process.returncode, 143, output)
            self.assertTrue(Path(str(self.calls) + ".stopped").exists())
            self.assertFalse(lock.exists())
        finally:
            if process.poll() is None:
                process.terminate()
                process.communicate(timeout=5)

    def prepare_llm(self):
        self.executable("docker", FAKE_DOCKER)
        self.executable("pgrep", "#!/usr/bin/env bash\nexit 1\n")
        self.llm = self.root / "llm"
        self.llm.mkdir()
        self.docker_calls = self.root / "docker calls"
        self.env.update({
            "PATH": str(self.root) + os.pathsep + self.env["PATH"],
            "STUDIO_LLM_HOME": str(self.llm),
            "STUDIO_LLM_ORIGIN": str(self.project),
            "DOCKER_CALLS": str(self.docker_calls),
            "GIT_ALLOW_PROTOCOL": "file",
        })
        library = self.root / "library"
        library.mkdir()
        self.git(library, "init", "-q")
        (library / "fixture").write_text("pin")
        assembly = library / "Packages/com.example/Runtime/UI Tools/com.example.asmdef"
        assembly.parent.mkdir(parents=True)
        assembly.write_text('{"name":"Example.Core"}\n')
        (assembly.parent / "Wrong.asmdef").write_text('{"name":"Assembly-CSharp"}')
        (assembly.parent / "Invalid.asmdef").write_text("{")
        (assembly.parent / "Tracked.asmdef").write_text('{"name":"Tracked"}')
        (assembly.parent / "Tracked.gen.csproj").write_text("checked in")
        (library / ".gitignore").write_text("Ignored.asmdef\n/Nested/ProjectSettings/ProjectVersion.txt\n")
        demo = library / "unity/BondPlayground"
        (demo / "Assets").mkdir(parents=True)
        (demo / "Assets/Game.cs").write_text("class Game {}")
        (demo / "ProjectSettings").mkdir()
        (demo / "ProjectSettings/ProjectVersion.txt").write_text("m_EditorVersion: 7000.0.0b2")
        self.git(library, "add", "fixture", ".gitignore", "Packages", "unity")
        self.git(library, "commit", "-qm", "Pin")
        self.pin = self.git(library, "rev-parse", "HEAD").strip()
        (library / "fixture").write_text("next")
        self.git(library, "commit", "-qam", "Override")
        self.override = self.git(library, "rev-parse", "HEAD").strip()
        script = self.project / "s"
        script.rename(self.project / "studio")
        script.write_text("""#!/usr/bin/env bash
if [ "$1" = check ]; then
  cat libs/example/fixture
else
  exec ./studio "$@"
fi
""")
        script.chmod(0o755)
        self.git(self.project, "init", "-q")
        self.git(self.project, "submodule", "add", "-q", str(library), "libs/example")
        self.git(self.project / "libs/example", "checkout", "-q", "--detach", self.pin)
        self.git(self.project, "add", ".")
        self.git(self.project, "commit", "-qm", "Studio fixture")
        self.commit = self.git(self.project, "rev-parse", "HEAD").strip()

    def git(self, cwd, *args):
        result = self.run_command(
            ["git", "-c", "user.name=Studio Test", "-c", "user.email=studio@example.invalid", *args], cwd,
        )
        self.assertEqual(result.returncode, 0, result.stdout)
        return result.stdout

    def gate(self, *args, **environment):
        return self.run_command(["bash", str(ROOT / "eng/llm/gate.sh"), *args], self.root, **environment)

    def library_report(self, action):
        return self.run_command(["bash", "-c", 'source ./studio q && LIBS=example && "$1"', "bash", action],
                                self.project)

    def test_pin_and_status_accept_only_adjacent_untracked_unity_ide_files(self):
        self.prepare_llm()
        library = self.project / "libs/example"
        folder = library / "Packages/com.example/Runtime/UI Tools"
        self.git(library, "config", "status.showUntrackedFiles", "no")
        for suffix in (".gen.csproj", ".Analyzers.gen.props"):
            project = folder / ("Example.Core" + suffix)
            project.write_text("Unity IDE output")
            result = self.studio("pins")
            self.assertEqual(result.returncode, 0, result.stdout)
            self.assertEqual(project.read_text(), "Unity IDE output")
        self.assertIn("0 edited", self.library_report("status").stdout)
        blocked = self.library_report("update")
        self.assertNotEqual(blocked.returncode, 0, blocked.stdout)
        self.assertIn("has edits", blocked.stdout)
        self.assertEqual(self.git(library, "rev-parse", "HEAD").strip(), self.pin)

    def test_default_ide_files_need_the_assets_root_of_a_tracked_unity_project(self):
        self.prepare_llm()
        library = self.project / "libs/example"
        demo = library / "unity/BondPlayground"
        assets = demo / "Assets"
        for assembly in ("Assembly-CSharp", "Assembly-CSharp-Editor"):
            for suffix in (".gen.csproj", ".Analyzers.gen.props"):
                (assets / (assembly + suffix)).touch()
        result = self.studio("pins")
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertIn("0 edited", self.library_report("status").stdout)
        self.assertNotEqual(self.library_report("update").returncode, 0)
        fake = library / "Nested/ProjectSettings/ProjectVersion.txt"
        fake.parent.mkdir(parents=True)
        fake.touch()
        self.git(library, "config", "status.showUntrackedFiles", "no")
        for path in (demo / "Assembly-CSharp.gen.csproj", assets / "Editor/Assembly-CSharp-Editor.gen.csproj",
                     assets / "Assembly-CSharp-Extra.gen.csproj", assets / "Assembly-CSharp.gen.props",
                     assets / "Assembly-CSharp.gen.csproj.meta", library / "Nested/Assets/Assembly-CSharp.gen.csproj"):
            with self.subTest(path=path):
                path.parent.mkdir(parents=True, exist_ok=True)
                path.touch()
                result = self.studio("pins")
                self.assertNotEqual(result.returncode, 0, result.stdout)
                self.assertIn("1 edited", self.library_report("status").stdout)
                path.unlink()

    def test_pin_and_status_keep_unrelated_untracked_files_and_folders_visible(self):
        self.prepare_llm()
        library = self.project / "libs/example"
        folder = library / "Packages/com.example/Runtime/UI Tools"
        (folder / "Example.Core.gen.csproj").touch()
        (folder / "Ignored.asmdef").write_text('{"name":"Ignored"}')
        self.git(library, "config", "status.showUntrackedFiles", "no")
        for name in ("com.example.gen.csproj", "Other.gen.csproj", "Ignored.gen.csproj", "Example.Core.gen.props",
                     "Invalid.gen.csproj", "Assembly-CSharp.gen.csproj",
                     "Example.Core.Analyzers.gen.props.meta", "Example.Core.gen.csproj.dll",
                     "nested/Example.Core.gen.csproj", ".cache/extra.cs", "Loose.gen.csproj/hidden.txt",
                     "line\n?? Example.Core.gen.csproj", "extra.txt"):
            with self.subTest(name=name):
                extra = folder / name
                extra.parent.mkdir(parents=True, exist_ok=True)
                extra.touch()
                result = self.studio("pins")
                self.assertNotEqual(result.returncode, 0, result.stdout)
                self.assertIn("local changes", result.stdout)
                self.assertIn("1 edited", self.library_report("status").stdout)
                extra.unlink()

    def test_pin_check_rejects_ide_links_staged_files_and_tracked_changes(self):
        self.prepare_llm()
        library = self.project / "libs/example"
        folder = library / "Packages/com.example/Runtime/UI Tools"
        generated = folder / "Example.Core.gen.csproj"
        generated.symlink_to(library / "fixture")
        self.assertNotEqual(self.studio("pins").returncode, 0)
        generated.unlink()
        generated.write_text("staged")
        self.git(library, "add", generated.relative_to(library).as_posix())
        self.assertNotEqual(self.studio("pins").returncode, 0)
        self.git(library, "restore", "--staged", generated.relative_to(library).as_posix())
        self.assertEqual(self.studio("pins").returncode, 0)
        (folder / "Tracked.gen.csproj").write_text("edited")
        self.assertNotEqual(self.studio("pins").returncode, 0)
        self.assertIn("1 edited", self.library_report("status").stdout)
        (library / "fixture").write_text("changed")
        self.assertIn("2 edited", self.library_report("status").stdout)

    def test_pin_check_rejects_a_staged_pin_even_at_the_expected_checkout(self):
        self.prepare_llm()
        library = self.project / "libs/example"
        self.git(library, "checkout", "-q", "--detach", self.override)
        self.git(self.project, "add", "libs/example")
        self.git(library, "checkout", "-q", "--detach", self.pin)
        result = self.studio("pins")
        self.assertNotEqual(result.returncode, 0, result.stdout)
        self.assertIn("staged library changes", result.stdout)

    def test_pin_check_rejects_an_uninitialized_library(self):
        self.prepare_llm()
        (self.project / "libs/example").rename(self.root / "uninitialized")
        result = self.studio("pins")
        self.assertNotEqual(result.returncode, 0, result.stdout)
        self.assertIn("libs/example is missing", result.stdout)

    def test_pin_check_rejects_checkout_drift(self):
        self.prepare_llm()
        result = self.studio("pins")
        self.assertEqual(result.returncode, 0, result.stdout)
        self.git(self.project / "libs/example", "checkout", "-q", "--detach", self.override)
        result = self.studio("pins")
        self.assertNotEqual(result.returncode, 0, result.stdout)
        self.assertIn(self.pin, result.stdout)

    def test_meta_artifact_saves_root_and_library_files_and_excludes_ignored_outputs(self):
        self.prepare_llm()
        target = self.project / "Assets"
        target.mkdir()
        studio_meta = target / "Scene with space.unity.meta"
        studio_meta.write_text("Studio GUID")
        library_meta = self.project / "libs/example/Fixture.asset.meta"
        library_meta.write_text("Library GUID")
        (self.project / ".gitignore").write_text("/Assets/Generated*\n")
        (target / "Generated.asset.meta").write_text("Ignored")
        self.logs.mkdir()
        result = self.run_command(
            ["bash", str(ROOT / "eng/unity-meta.sh"), str(self.logs)], self.project,
        )
        self.assertEqual(result.returncode, 0, result.stdout)
        reported = self.logs / "meta"
        self.assertEqual(
            sorted(path.relative_to(reported).as_posix() for path in reported.rglob("*.meta")),
            ["Assets/Scene with space.unity.meta", "libs/example/Fixture.asset.meta"],
        )
        self.assertEqual((reported / "Assets/Scene with space.unity.meta").read_text(), "Studio GUID")
        self.assertEqual((reported / "libs/example/Fixture.asset.meta").read_text(), "Library GUID")

    def test_llm_validates_names_overrides_and_lock_before_docker(self):
        self.prepare_llm()
        for args in (
            ("../../outside", self.commit),
            ("safe", "main"),
            ("safe", self.commit, "libs/example=main"),
            ("safe", self.commit, f"libs/unknown={self.override}"),
            ("safe", self.commit, f"libs/example={self.override}", f"libs/example={self.pin}"),
        ):
            with self.subTest(args=args):
                result = self.gate(*args)
                self.assertNotEqual(result.returncode, 0, result.stdout)
                self.assertFalse(self.docker_calls.exists())
        with (self.llm / "studio-gate.flock").open("w") as lock:
            fcntl.flock(lock, fcntl.LOCK_EX)
            result = self.gate("safe", self.commit)
            self.assertNotEqual(result.returncode, 0, result.stdout)
            self.assertIn("already holds", result.stdout)
            self.assertFalse(self.docker_calls.exists())

    def test_filtered_llm_gate_prepares_fresh_demo_prerequisites(self):
        self.prepare_llm()
        selector = "Studio.Showcase.Tests.StudioShowcaseTests.DestroyingTheShowcaseReleasesItsQueriesInTheSurvivingWorld"
        for platform, filter_, tests in (
            ("PlayMode", selector, 1),
            ("PlayMode", "", 1),
            ("EditMode", "Studio;;Studio;Other Case", 1),
            ("", "Studio", 2),
        ):
            with self.subTest(platform=platform, filter=filter_):
                self.calls.unlink(missing_ok=True)
                result = self.gate("filtered", self.commit, S_TEST_PLATFORM=platform,
                                   S_TEST_FILTER=filter_, TEST_SCENARIO="showcase-skipped")
                self.assertEqual(result.returncode, 0, result.stdout)
                self.assertEqual(self.calls.read_text().splitlines(),
                                 ["compile", "import", "build", "compile"] + ["tests"] * tests)

        self.calls.unlink()
        result = self.gate("filtered", self.commit, S_TEST_PLATFORM="PlayMode", DEMO_FAIL="build")
        self.assertNotEqual(result.returncode, 0, result.stdout)
        self.assertEqual(self.calls.read_text().splitlines(), ["compile", "import", "build"])

    def test_direct_filtered_ci_keeps_the_prepared_project_fast_path(self):
        result = self.studio("ci", S_TEST_PLATFORM="PlayMode", TEST_SCENARIO="showcase-skipped",
                             STUDIO_CI_PREPARE_DEMOS="")
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertEqual(self.calls.read_text().splitlines(), ["compile", "tests"])

    def test_llm_propagates_gate_failure_and_keeps_receipts_separate(self):
        self.prepare_llm()
        result = self.gate("repeat", self.commit, COMPILE_SCENARIO="fail")
        self.assertNotEqual(result.returncode, 0, result.stdout)
        result = self.gate("repeat", self.commit, f"libs/example={self.override}")
        self.assertEqual(result.returncode, 0, result.stdout)
        result = self.gate("repeat", self.commit, DOCKER_SCENARIO="lost-exec")
        self.assertNotEqual(result.returncode, 0, result.stdout)
        self.assertIn("did not record its exit status", result.stdout)
        runs = list(self.llm.glob("gate-repeat.*"))
        self.assertEqual(len(runs), 3)
        self.assertEqual(sum(run.joinpath("exit.txt").exists() for run in runs), 2)
        self.assertEqual(sum(bool(list(run.glob("logs/ci.*/PlayMode.xml"))) for run in runs), 1)
        self.assertEqual(sum((run / "project").exists() for run in runs), 1)
        self.assertEqual(sum(self.override in run.joinpath("pins.txt").read_text() for run in runs), 1)
        self.assertCountEqual([run.joinpath("packages.log").read_text() for run in runs], ["pin", "next", "pin"])
        self.assertEqual(self.calls.read_text().splitlines(), ["compile", "compile", "import", "build", "compile", "tests", "tests"])


if __name__ == "__main__":
    unittest.main()
