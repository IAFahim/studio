import ast
import re
from contextlib import redirect_stderr, redirect_stdout
from io import StringIO
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
import xml.etree.ElementTree as ET
from unittest.mock import patch
from xml.sax.saxutils import quoteattr

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import upm


SA_BEFORE_FOOT = "3071d90ad46192193c96a6271b61a2d7b473acf5"
SA_WITH_FOOT = "1a3d8bcdeae920ea0afc1bf3bff73ffc18dcfd5a"
INPUT_WITH_ACTOR = "6ace6c07eb5470a729affad62ff9f550ac23c55c"
PY_WITH_DRIVING = "8266ac0e57ce213727627cc0f27335219315fa5f"
TARGET_CLIPS = ["Tl.Targeting.Clips.MoveToClip", "Tl.Targeting.Clips.SetTargetClip"]
INFLUENCE = [
    ["Tl.Pack.Influence.AuraClip", "Influence/Aura", "Gain"],
    ["Tl.Pack.Influence.MarkClip", "Influence/Mark", "Ticks"],
]
FOOT = ["SA.Tl.TimelineFootIKClip", "SA/Foot IK Weight", "Weight"]


def nunit_report(rows, result="Passed", **overrides):
    cases = list(ET.fromstring("<cases>" + rows + "</cases>").iter("test-case"))
    counts = {key: sum(case.get("result") == key.capitalize() for case in cases)
              for key in ("passed", "failed", "skipped", "inconclusive")}
    counts["total"] = len(cases)
    counts.update(overrides)
    attrs = " ".join(f"{key}={quoteattr(str(value))}" for key, value in counts.items())
    return f"<test-run result={quoteattr(result)} {attrs}>{rows}</test-run>"


class ResultMetadataTests(unittest.TestCase):
    def test_results_refuse_inconsistent_or_incomplete_nunit_reports(self):
        row = '<test-case name="Py" fullname="BodyTests.Py" result="Passed"/>'
        good = nunit_report(row)
        failed_suite = '<test-suite fullname="BodyTests" result="Failed" site="TearDown">' + row + '</test-suite>'
        missing_identity = '<test-case name="Py" result="Passed"/>'
        for name, report, message in (
                ("wrong-root", good.replace("test-run", "other-run"), "Expected an NUnit test-run"),
                ("wrong-total", nunit_report(row, total=2), "summary and test cases disagree"),
                ("wrong-passed", nunit_report(row, passed=2), "summary and test cases disagree"),
                ("missing-summary", '<test-run result="Passed">' + row + '</test-run>', "summary counts"),
                ("failed-suite", nunit_report(failed_suite), "Failed NUnit test suites"),
                ("unnamed-case", nunit_report(missing_identity), "missing name or fullname")):
            with self.subTest(name=name), redirect_stdout(StringIO()):
                with self.assertRaisesRegex(ValueError, message):
                    upm.results(StringIO(report), upm.exact(["Py"]))

    def test_results_reject_false_passes_even_when_root_counts_match(self):
        row = '<test-case name="Py" fullname="Py" result="Passed"/>'
        failure = '<failure><message>teardown failed</message></failure>'
        for name, report in (
                ("blank-name", nunit_report(row.replace(' name="Py"', ' name="  "'))),
                ("blank-fullname", nunit_report(row.replace('fullname="Py"', 'fullname="  "'))),
                ("invalid-count", nunit_report(row, total="0_1")),
                ("skipped-parent", nunit_report(f'<test-suite result="Skipped">{row}</test-suite>')),
                ("inconclusive-parent", nunit_report(f'<test-suite result="Inconclusive">{row}</test-suite>')),
                ("suite-failed", nunit_report(f'<test-suite result="Passed" failed="1">{row}</test-suite>')),
                ("suite-total", nunit_report(f'<test-suite result="Passed" total="2">{row}</test-suite>')),
                ("suite-failure", nunit_report(f'<test-suite result="Passed">{failure}{row}</test-suite>')),
                ("case-failure", nunit_report(row.replace("/>", f">{failure}</test-case>"))),
                ("case-in-output", nunit_report(f"<output>{row}</output>"))):
            with self.subTest(name=name), redirect_stdout(StringIO()) as output:
                with self.assertRaises(ValueError):
                    upm.results(StringIO(report), upm.exact(["Py"]))
                self.assertEqual("", output.getvalue())

    def test_results_keep_passing_contracts_and_filtered_discovery_counts(self):
        row = '<test-case name="Py" fullname="BodyTests.Py" classname="BodyTests" methodname="Py" result="Passed"/>'
        extra = '<test-case name="Other" fullname="BodyTests.Other" classname="BodyTests" methodname="Other" result="Passed"/>'
        with redirect_stdout(StringIO()):
            upm.results(StringIO(nunit_report(row)), upm.exact(["Py"]))
            upm.results(StringIO(nunit_report(row + extra, testcasecount=18)), upm.required(["BodyTests.Py"]))
            upm.results(StringIO(nunit_report(row + extra)), upm.required_methods({"BodyTests.Py": 1}))
            upm.results(StringIO(nunit_report('<test-suite result="Passed">' + row + '</test-suite>')), upm.exact(["Py"]))
            nested = ('<test-suite result="Passed" total="2" passed="2" testcasecount="18">'
                      f'<test-suite result="Passed" total="1" passed="1" testcasecount="9">{row}</test-suite>'
                      f'<test-suite result="Skipped" total="0" skipped="0"/>{extra}</test-suite>')
            upm.results(StringIO(nunit_report(nested, testcasecount=24)), upm.exact(["Py", "Other"]))
        for field in ("classname", "methodname"):
            blank = re.sub(f'{field}="[^"]+"', f'{field}=" "', extra)
            with self.subTest(field=field), self.assertRaises(ValueError), redirect_stdout(StringIO()):
                upm.results(StringIO(nunit_report(row + blank)), upm.required_methods({"BodyTests.Py": 1}))
        for outcome in ("Failed", "Skipped", "Inconclusive"):
            failed = row.replace('result="Passed"', f'result="{outcome}"')
            with self.subTest(outcome=outcome), self.assertRaises(ValueError):
                upm.results(StringIO(nunit_report(failed, result=outcome)), upm.exact(["Py"]))


class PinArgumentTests(unittest.TestCase):
    def test_conflicting_pin_revisions_are_rejected_before_the_lock(self):
        for repo, first, second in (
                ("sa", upm.SA_BEFORE_MENU, upm.SA_WITH_MENU),
                ("tl", upm.TL_BEFORE_LIFT, upm.TL_WITH_LIFT),
                ("sa", upm.SA_WITH_MENU, upm.SA_BEFORE_MENU)):
            with self.subTest(repo=repo, first=first, second=second):
                argv = ["upm.py", "sa-tl", "--editor", "editor",
                        "--pin", f"{repo}={first}", "--pin", f"{repo}={second}"]
                with (patch.object(sys, "argv", argv),
                      patch.object(upm, "unity_lock", side_effect=RuntimeError("Reached Unity lock")) as lock,
                      redirect_stderr(StringIO()) as errors,
                      self.assertRaises(SystemExit) as failure):
                    upm.main()
                self.assertEqual(2, failure.exception.code)
                self.assertIn(f"Conflicting pin revisions for {repo}: {first} and {second}", errors.getvalue())
                lock.assert_not_called()

    def test_identical_pin_duplicates_and_negative_control_are_unchanged(self):
        first = upm.SA_WITH_MENU
        tl = upm.TL_WITH_LIFT
        for options, expected_sa in (
                (["--pin", f"sa={first}"], first),
                (["--pin", f"sa={first}", "--pin", f"sa={first}"], first),
                (["--pin", f"sa={first}", "--pin", f"tl={tl}"], first),
                (["--pin", f"sa={first}", "--negative-sa"], upm.SA_BEFORE_MENU)):
            with self.subTest(options=options):
                argv = ["upm.py", "sa-tl", "--editor", "editor", *options]
                real = upm.consumer_pins
                selected = []

                def record(*args):
                    revisions = real(*args)
                    selected.append(revisions)
                    return revisions

                with (patch.object(sys, "argv", argv),
                      patch.object(upm, "consumer_pins", side_effect=record),
                      patch.object(upm, "unity_lock", side_effect=RuntimeError("Reached Unity lock")),
                      self.assertRaisesRegex(RuntimeError, "Reached Unity lock")):
                    upm.main()
                self.assertEqual(1, len(selected))
                self.assertEqual(expected_sa, selected[0]["sa"])
                if f"tl={tl}" in options:
                    self.assertEqual(tl, selected[0]["tl"])


class ConsumerTests(unittest.TestCase):
    def setUp(self):
        scratch = tempfile.TemporaryDirectory()
        self.addCleanup(scratch.cleanup)
        self.root = Path(scratch.name)
        self.pins = upm.pins()

    def locked_run(self, action, options=(), environment=None):
        argv = ["upm.py", "tl-pure", "--editor", "editor", "--output", str(self.root), *options]
        with (
            patch.object(upm, "ROOT", self.root),
            patch.object(upm, "pins", return_value=self.pins),
            patch.object(upm, "run", side_effect=action) as launch,
            patch.object(sys, "argv", argv),
            patch.dict("os.environ", environment or {}, clear=True),
            redirect_stdout(StringIO()),
        ):
            upm.main()
            launch.assert_called_once()

    def test_consumer_releases_the_lock_after_a_successful_run(self):
        lock = self.root / "Logs/s/unity.lock"
        for _ in range(2):
            self.locked_run(lambda *args: self.assertTrue(lock.is_dir()))
            self.assertFalse(lock.exists())

    def test_consumer_uses_the_studio_lock_and_releases_it_after_errors(self):
        for options, environment, relative in [
                ([], {}, "Logs/s/unity.lock"),
                ([], {"STUDIO_UNITY_LOCK": ""}, "Logs/s/unity.lock"),
                ([], {"STUDIO_UNITY_LOCK": "shared/lock"}, "shared/lock"),
                (["--lock", "other/lock"], {"STUDIO_UNITY_LOCK": "shared/lock"}, "other/lock")]:
            with self.subTest(relative=relative):
                lock = self.root / relative

                def check(*args):
                    self.assertTrue(lock.is_dir())
                    raise ValueError("import failed")

                with self.assertRaisesRegex(ValueError, "import failed"):
                    self.locked_run(check, options, environment)
                self.assertFalse(lock.exists())

    def test_consumer_refuses_a_directory_or_file_lock_without_taking_it(self):
        for directory in [False, True]:
            lock = self.root / ("directory" if directory else "file")
            if directory:
                lock.mkdir()
            else:
                lock.write_text("occupied", encoding="utf-8")
            with self.assertRaisesRegex(SystemExit, "Unity lock") as message:
                self.locked_run(lambda *args: self.fail("occupied"), ["--lock", str(lock)])
            self.assertIn(str(lock), str(message.exception))
            if directory:
                self.assertTrue(lock.is_dir())
                self.assertEqual([], list(lock.iterdir()))
            else:
                self.assertEqual("occupied", lock.read_text(encoding="utf-8"))

    def test_consumer_only_releases_the_directory_it_created(self):
        lock = self.root / "other" / "unity.lock"

        def replace(*args):
            self.assertTrue(lock.is_dir())
            lock.rename(lock.with_name("previous"))
            lock.mkdir()

        with self.assertRaisesRegex(SystemExit, "Unity lock"):
            self.locked_run(replace, environment={"STUDIO_UNITY_LOCK": str(lock)})
        self.assertTrue(lock.is_dir())
        self.assertEqual([], list(lock.iterdir()))

    def test_no_temporary_directory_delete_keyword_in_eng(self):
        offenders = []
        for path in sorted((upm.ROOT / "eng").rglob("*.py")):
            tree = ast.parse(path.read_text(encoding="utf-8"), filename=str(path))
            for node in ast.walk(tree):
                if isinstance(node, ast.Call):
                    func = node.func
                    name = func.id if isinstance(func, ast.Name) else func.attr if isinstance(func, ast.Attribute) else ""
                    if name == "TemporaryDirectory" and any(kw.arg == "delete" for kw in node.keywords):
                        offenders.append(f"{path}:{node.lineno}")
        self.assertEqual([], offenders)

    def test_default_pins_match_gitlinks_even_before_upgrades(self):
        self.assertEqual(self.pins, upm.consumer_pins(self.pins, {}, False))
        old = dict(self.pins, sa=upm.SA_BEFORE_MENU, tl=upm.TL_BEFORE_LIFT, inp=upm.INP_BEFORE_CURRENT)
        bumped = dict(old, sa="a" * 40, tl="b" * 40, inp="c" * 40)
        self.assertEqual(old, upm.consumer_pins(old, {}, False))
        self.assertEqual(bumped, upm.consumer_pins(bumped, {}, False))
        bundled = old.copy()
        bundled.pop(upm.UI_REPO, None)
        self.assertEqual(bundled, upm.consumer_pins(bundled, {}, False))
        split = upm.consumer_pins(bundled, {"tl": bumped["tl"]}, False)
        self.assertEqual(upm.UI_CURRENT, split[upm.UI_REPO])
        self.assertEqual(upm.SA_BEFORE_MENU, upm.consumer_pins(bumped, {}, True)["sa"])
        self.assertEqual(upm.TL_BEFORE_LIFT, upm.consumer_pins(old, {"tl": upm.TL_BEFORE_LIFT}, False)["tl"])
        self.assertEqual(upm.TL_WITH_LIFT, upm.consumer_pins(old, {"tl": upm.TL_WITH_LIFT}, False)["tl"])
        self.assertEqual(bumped["sa"], upm.consumer_pins(old, {"sa": bumped["sa"]}, False)["sa"])

    def project(self, case, tl=None, sa=None, reaction_gameobject=False):
        overrides = {repo: sha for repo, sha in (("tl", tl), ("sa", sa)) if sha}
        pins = upm.consumer_pins(self.pins, overrides, False)
        project = self.root / f"{pins['tl'][:8]}-{pins['sa'][:8]}" / case
        (project / "Assets").mkdir(parents=True)
        (project / "Packages").mkdir()
        manifest = project / "Packages/manifest.json"
        upm.write(manifest, {"dependencies": {upm.URP: "17.7.0"}})
        packages = upm.case_packages(case, pins, reaction_gameobject=reaction_gameobject)
        urls = upm.addresses(packages, pins)
        references = [] if case == upm.SA_REACTION_CASE else upm.CASES[case][1]
        suites = upm.prepare(project, case, urls, references)
        self.assertTrue(suites)
        return project, upm.read(manifest), suites

    def test_reaction_opt_in_preserves_default_cases_and_rejects_unsupported_choices(self):
        accepted = dict(self.pins, sa="5c1507d21f0870c09a043c6c8f2928c517405522",
                        tl="fe0d4ab39226c10af20fc7c74e05b584195abafd")
        isolated = upm.SA_REACTION_CASE
        reaction = upm.SA_TL_REACTION
        old = dict(accepted, sa="f91e7eccdf7a1baab00c16817937b5c1f5d15b9a")
        self.assertNotIn(isolated, upm.CASES)
        for revisions in (old, accepted):
            cases = upm.consumer_cases("matrix", revisions)
            self.assertNotIn(isolated, cases)
            for case in ("sa-tl", "together"):
                self.assertNotIn(reaction, upm.case_packages(case, revisions))
        default = upm.consumer_cases("matrix", accepted)
        self.assertEqual(default + [isolated], upm.consumer_cases("matrix", accepted, True))
        for case in ("sa-tl", "together"):
            self.assertEqual(upm.case_packages(case, accepted) + [reaction],
                             upm.case_packages(case, accepted, reaction_gameobject=True))
        for case in set(upm.CASES) - {"sa-tl", "together"}:
            with self.subTest(case=case):
                with self.assertRaisesRegex(ValueError, "requires matrix"):
                    upm.consumer_cases(case, accepted, True)
                with self.assertRaisesRegex(ValueError, "requires matrix"):
                    upm.case_packages(case, accepted, reaction_gameobject=True)
        for revisions in (old, dict(accepted, sa="f" * 40), dict(accepted, tl=upm.TL_BEFORE_LIFT)):
            for case in ("matrix", "sa-tl", "together", isolated):
                with self.assertRaisesRegex(ValueError, "verified SA and Tl revision"):
                    upm.consumer_cases(case, revisions, True)
        with self.assertRaisesRegex(ValueError, "requires --sa-reaction-gameobject"):
            upm.consumer_cases(isolated, accepted)
        with self.assertRaisesRegex(ValueError, "requires --sa-reaction-gameobject"):
            upm.case_packages(isolated, accepted)

    def test_reaction_opt_in_prepares_exact_isolated_and_integrated_projects(self):
        sa = "5c1507d21f0870c09a043c6c8f2928c517405522"
        tl = "fe0d4ab39226c10af20fc7c74e05b584195abafd"
        reaction = upm.SA_TL_REACTION
        names = ["SA.Tl.Reactions.Tests.ReactionDriveTests." + name for name in (
            "ARealReactionOnlyHitsOnLiveTicksAndRebindsToTheSelectedRig",
            "TheLatestSampleIsConsumedOnceAndTheWarmReceiverDoesNotAllocate",
            "AnotherActorsBodyIsRejectedBeforeChangingEitherRig",
            "NestedReceiverTakesTheRigBeforeTheOuterReceiverTicks",
            "NestedReceiverTakesTheRigAfterTheOuterReceiverTicks",
            "RestoringBeforeAnUnrelatedMovePreservesTheAuthoredDriveBaseline",
            "AnOverflowingTorqueDoesNotDeliverEvenTheFinitePartOfTheImpulse",
            "SavedReactionTrackRetainsItsPhysicsTargetAndExportsTheExistingPayload",
        )]
        for case in ("sa-tl", "together", upm.SA_REACTION_CASE):
            project, data, suites = self.project(case, tl=tl, sa=sa, reaction_gameobject=True)
            deps = data["dependencies"]
            self.assertEqual(f"https://github.com/IAFahim/sa.git?path=/packages/{reaction}#{sa}", deps[reaction])
            self.assertEqual(f"https://github.com/IAFahim/sa.git?path=/packages/com.sa.unity.tl#{sa}", deps[upm.SA + ".tl"])
            self.assertEqual(f"https://github.com/IAFahim/tl.git?path=/unity/com.tl.unity#{tl}", deps[upm.TL])
            self.assertEqual(1, data["testables"].count(reaction))
            suite = ("EditMode", ["SA.Tl.Reactions.GameObject.Tests"], [], upm.required(names))
            self.assertEqual([suite], [item for item in suites if item[1] == suite[1]])
            if case == upm.SA_REACTION_CASE:
                self.assertEqual({upm.TL, upm.SA + ".tl", reaction},
                                 {name for name in deps if not name.startswith("com.unity.")})
                self.assertEqual(["com.sa.unity.tl.reactions.gameobject"], data["testables"])
                self.assertEqual([suite], suites)
                self.assertEqual("1.4.0", deps["com.unity.mathematics"])
                self.assertEqual("1.0.0", deps["com.unity.modules.physics"])
                for forbidden in (*upm.NO_ENTITIES, "com.unity.physics"):
                    self.assertNotIn(forbidden, deps)
                self.assertFalse((project / "Assets/Menus").exists())
                self.assertFalse((project / "Assets/Consumer").exists())

    def test_reaction_cli_refuses_noop_and_routes_only_related_matrix_cases(self):
        args = ["upm.py", "py", "--editor", "editor", "--output", str(self.root),
                "--pin", "sa=5c1507d21f0870c09a043c6c8f2928c517405522",
                "--pin", "tl=fe0d4ab39226c10af20fc7c74e05b584195abafd", "--sa-reaction-gameobject"]
        with (
            patch.object(upm, "ROOT", self.root),
            patch.object(upm, "pins", return_value=self.pins),
            patch.object(upm, "run") as launch,
            patch.object(sys, "argv", args),
            redirect_stdout(StringIO()),
        ):
            with self.assertRaisesRegex(ValueError, "requires matrix"):
                upm.main()
            launch.assert_not_called()
            self.assertFalse((self.root / "Logs/s/unity.lock").exists())
            args[1] = "matrix"
            upm.main()
            self.assertEqual({"sa-tl", "together", upm.SA_REACTION_CASE},
                             {call.args[2] for call in launch.call_args_list if call.kwargs.get("reaction_gameobject")})
            self.assertIn("py", {call.args[2] for call in launch.call_args_list if not call.kwargs})
            self.assertFalse((self.root / "Logs/s/unity.lock").exists())

    def test_matrix_never_plans_a_case_its_pins_cannot_install(self):
        base = upm.pins()
        tls = sorted(upm.TL_LEGACY_PINS)
        sas = [upm.SA_BEFORE_MENU, upm.SA_WITH_MENU, upm.SA_FIRST_ANIMATOR, upm.SA_CURRENT]
        for tl in tls:
            for sa in sas:
                revisions = dict(base, tl=tl, sa=sa)
                with self.subTest(tl=tl[:8], sa=sa[:8]):
                    cases = upm.consumer_cases("matrix", revisions)
                    for case in cases:
                        upm.case_packages(case, revisions)
                    self.assertEqual("tl-pure" in cases, tl != upm.TL_BEFORE_LIFT)
                    self.assertEqual("sa-animator" in cases, sa not in upm.SA_WITHOUT_ANIMATOR)

    def test_clean_projects_and_complete_matrix(self):
        combined = set()
        self.pins.update(tl="a" * 40, sa="b" * 40)
        for case in upm.CASES:
            _, data, suites = self.project(case)
            deps = data["dependencies"]
            for name, url in deps.items():
                self.assertFalse(url.startswith("file:"))
                if not name.startswith("com.unity."):
                    combined.add(name)
                    self.assertRegex(url, r"^https://github.com/IAFahim/[^/]+\.git(?:\?path=/[^#]+)?#[0-9a-f]{40}$")
            for required_unity, version in upm.UNITY_DEPS.get(case, {}).items():
                self.assertEqual(version, deps.get(required_unity))
            for forbidden in upm.FORBIDDEN_UNITY.get(case, ()):
                self.assertNotIn(forbidden, deps)
            self.assertEqual(case in {"kinds", "tl-pure", "tl-authoring"}, upm.TL in data["testables"])
            self.assertEqual(case in {"sa-animator", "together"}, upm.SA_ANIMATOR in data["testables"])
            self.assertEqual(case in {"tl", "together"}, upm.TL_MOTION in data["testables"])
            for _, _, _, expected in suites:
                self.assertIsInstance(expected, dict)
                self.assertIn(expected["mode"], {"exact", "required", "required_methods"})
        dependencies = upm.read(upm.ROOT / "Packages/manifest.json")["dependencies"]
        production = {key for key, path in dependencies.items() if path.startswith("file:../libs/")}
        self.assertEqual(production | {upm.BODY + ".timeline", upm.EXPORTER, upm.SA_ANIMATOR, upm.SA_TL_ANIMATOR}, combined)
        self.assertEqual(combined, set(upm.CASES["together"][0]))
        legacy_together = upm.case_packages("together", dict(self.pins, sa=upm.SA_WITH_MENU))
        self.assertNotIn(upm.SA_ANIMATOR, legacy_together)

    def test_pinned_actor_cases_run_required_play_mode_methods(self):
        bond = "Bond.Unity.Timeline.GameObject.Tests"
        inp = "Inp.Timeline.Director.Tests"
        py = "Py.Timeline.Tests"
        selections = {
            bond: (upm.BOND, upm.BOND_ACTOR_TESTS, 7),
            inp: (upm.INPUT + ".tl", upm.INPUT_ACTOR_TESTS, 3),
            py: (upm.BODY + ".timeline", upm.PY_DRIVING_TESTS, 2),
        }
        self.pins.update(inp=INPUT_WITH_ACTOR, py=PY_WITH_DRIVING)
        current_bond = "b4a9dd62b17033c4fa28d0a27d6330ff81863bdd"
        for tl, bond_revision in (
            ("d38a7bf170469fc9664d1b6f19fac93226e1b02c", current_bond),
            ("76927e9a29c455a557d89943f6f627fb148220cc", current_bond),
            ("ff26e6f89f879415d17ca84bdc33b991b2818621", "89ae84946e07f2c2829bf99e71f04dcc4ec5bfef"),
        ):
            self.pins["bond"] = bond_revision
            for case, expected in (("together", {bond, inp, py}), ("inp-tl", {inp}),
                                   ("py-tl", {py}), ("bond-tl", {bond}), ("py-tl-pure", set())):
                with self.subTest(case=case, tl=tl):
                    _, data, suites = self.project(case, tl=tl)
                    actor_suites = {assemblies[0]: (platform, filters, required)
                                    for platform, assemblies, filters, required in suites
                                    if len(assemblies) == 1 and assemblies[0] in selections}
                    self.assertEqual(expected, set(actor_suites))
                    for assembly, (package, names, count) in selections.items():
                        if assembly not in expected:
                            continue
                        self.assertIn(package, data["testables"])
                        platform, filters, required = actor_suites[assembly]
                        self.assertEqual("PlayMode", platform)
                        self.assertEqual(count, len(names))
                        self.assertEqual(upm.exact(names), required)
                        self.assertEqual(len(names), len(filters))
                        for selector, name in zip(filters, names):
                            self.assertRegex(name, selector)
                            self.assertNotRegex(name + ".Other", selector)

        old_tl = "52f4c7ee8820c4b4d62399695e9f2ef667f95ec6"
        for case in ("together", "bond-tl", "inp-tl", "py-tl"):
            with self.subTest(legacy=case):
                _, data, suites = self.project(case, tl=old_tl)
                self.assertIn(["Menus"], [assemblies for _, assemblies, _, _ in suites])
                self.assertFalse(set(selections).intersection(assembly for _, group, _, _ in suites for assembly in group))
                self.assertFalse({package for package, _, _ in selections.values()}.intersection(data["testables"]))

    def test_py_driving_requires_verifiable_studio_bridge(self):
        self.pins.update(py=PY_WITH_DRIVING, studio="2140dccd3d4c678d3d32c4e6605cdc78789118ae")
        _, _, suites = self.project("py-tl")
        self.assertNotIn(["Py.Timeline.Tests"], [assemblies for _, assemblies, _, _ in suites])

        self.pins["studio"] = "0" * 40
        with patch.object(self, "root", self.root / "missing"):
            with self.assertRaisesRegex(ValueError, "Could not verify Py Driving tests at Studio"):
                self.project("py-tl")

    def test_actor_suites_stay_required_when_library_pins_advance(self):
        self.pins.update(bond="c8cd4515b2561117a6e5d73bc0729b16fb981687", inp="a" * 40, py="b" * 40)
        contracts = {
            "bond-tl": ("Bond.Unity.Timeline.GameObject.Tests", upm.BOND, upm.BOND_ACTOR_TESTS),
            "inp-tl": ("Inp.Timeline.Director.Tests", upm.INPUT + ".tl", upm.INPUT_ACTOR_TESTS),
            "py-tl": ("Py.Timeline.Tests", upm.BODY + ".timeline", upm.PY_DRIVING_TESTS),
        }
        for case in (*contracts, "together"):
            with self.subTest(case=case):
                _, data, suites = self.project(case)
                for assembly, package, methods in (contracts.values() if case == "together" else (contracts[case],)):
                    self.assertIn(package, data["testables"])
                    suite = next(item for item in suites if item[1] == [assembly])
                    self.assertEqual(upm.targeted_play_mode(assembly, methods), suite)
                    xml = self.root / "missing-actor.xml"
                    cases = "".join(
                        f"<test-case name={quoteattr(name)} fullname={quoteattr(name)} result='Passed'/>"
                        for name in methods[1:]
                    )
                    xml.write_text(nunit_report(cases), encoding="utf-8")
                    with self.assertRaises(ValueError):
                        upm.results(xml, suite[3])

    def test_known_legacy_libraries_keep_their_non_actor_checks(self):
        self.pins.update(bond=upm.BOND_CURRENT, inp=upm.INP_CURRENT, py=upm.PY_CURRENT)
        for case, package in (("bond-tl", upm.BOND), ("inp-tl", upm.INPUT + ".tl"),
                              ("py-tl", upm.BODY + ".timeline")):
            with self.subTest(case=case):
                _, data, suites = self.project(case)
                self.assertTrue(any(assemblies == ["Menus"] for _, assemblies, _, _ in suites))
                self.assertNotIn(package, data["testables"])

    def py_bridge_repo(self):
        repo = self.root / "studio"
        manifest = repo / "Packages/manifest.json"
        manifest.parent.mkdir(parents=True)
        manifest.write_bytes((upm.ROOT / "Packages/manifest.json").read_bytes())
        subprocess.check_call(["git", "init", "-q", str(repo)])
        fixture = repo / "Packages/com.iafahim.py.timeline/Tests/PlayMode/PyDrivingTests.cs"
        fixture.parent.mkdir(parents=True)
        return repo, fixture

    def commit_py_bridge(self, repo, fixture, methods):
        body = "\n".join(f"[Test] public void {method.rpartition('.')[2]}() {{ }}" for method in methods)
        fixture.write_text("namespace Py.Timeline { public sealed class PyDrivingTests {\n" + body + "\n}}\n",
                           encoding="utf-8")
        subprocess.check_call(["git", "add", "."], cwd=repo)
        subprocess.check_call(["git", "-c", "user.name=Studio Tests", "-c", "user.email=tests@example.invalid",
                               "commit", "-qm", "Py bridge fixture"], cwd=repo)
        return subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=repo, text=True).strip()

    def test_py_driving_reads_the_selected_tree_across_a_shallow_boundary(self):
        repo, fixture = self.py_bridge_repo()
        prior = self.commit_py_bridge(repo, fixture, upm.PY_DRIVING_TESTS[:1])
        selected = self.commit_py_bridge(repo, fixture, upm.PY_DRIVING_TESTS)
        shallow_file = self.root / "shallow"
        shallow_file.write_text(selected + "\n", encoding="utf-8")
        fixture.unlink()
        self.pins.update(py=PY_WITH_DRIVING, studio=selected)
        with (patch.object(upm, "ROOT", repo),
              patch.dict("os.environ", {"GIT_SHALLOW_FILE": str(shallow_file)})):
            for revision in (prior, selected):
                subprocess.check_call(["git", "cat-file", "-e", revision + "^{commit}"], cwd=repo)
            ancestry = subprocess.run(["git", "merge-base", "--is-ancestor", prior, selected], cwd=repo)
            self.assertEqual(1, ancestry.returncode)
            _, data, suites = self.project("py-tl")
            self.assertIn(upm.BODY + ".timeline", data["testables"])
            self.assertIn(upm.targeted_play_mode("Py.Timeline.Tests", upm.PY_DRIVING_TESTS), suites)

    def test_py_driving_rejects_a_selected_bridge_missing_a_method(self):
        repo, fixture = self.py_bridge_repo()
        selected = self.commit_py_bridge(repo, fixture, upm.PY_DRIVING_TESTS[1:])
        self.pins.update(py=PY_WITH_DRIVING, studio=selected)
        with (patch.object(upm, "ROOT", repo),
              self.assertRaisesRegex(ValueError, "Could not verify Py Driving tests.*CharacterShapeUsesOnlyLiveReceivers")):
            self.project("py-tl")

    def test_py_driving_reads_both_layouts_from_the_selected_commit_and_rejects_duplicates(self):
        repo, legacy = self.py_bridge_repo()
        before = self.commit_py_bridge(repo, legacy, upm.PY_DRIVING_TESTS)
        flat = repo / "Packages/com.iafahim.py.timeline/Py.Timeline.Tests/PyDrivingTests.cs"
        flat.parent.mkdir()
        legacy.unlink()
        after = self.commit_py_bridge(repo, flat, upm.PY_DRIVING_TESTS)
        duplicate = self.commit_py_bridge(repo, legacy, upm.PY_DRIVING_TESTS)
        flat.unlink()
        legacy.unlink()

        self.pins.update(py=PY_WITH_DRIVING)
        with patch.object(upm, "ROOT", repo):
            for revision in (before, after):
                with self.subTest(revision=revision), patch.object(self, "root", self.root / revision):
                    self.pins["studio"] = revision
                    _, data, suites = self.project("py-tl")
                    self.assertIn(upm.BODY + ".timeline", data["testables"])
                    self.assertIn(upm.targeted_play_mode("Py.Timeline.Tests", upm.PY_DRIVING_TESTS), suites)
            self.pins["studio"] = duplicate
            with (patch.object(self, "root", self.root / duplicate),
                  self.assertRaisesRegex(ValueError, "Could not verify Py Driving tests.*exactly one")):
                self.project("py-tl")

    def test_gameobject_matrix_uses_the_reader_in_each_selected_layout(self):
        repo, fixture = self.py_bridge_repo()
        absent = self.commit_py_bridge(repo, fixture, upm.PY_DRIVING_TESTS)
        legacy = repo / "Packages/com.iafahim.py.timeline/Runtime/GameObject/CharacterTimeline.cs"
        legacy.parent.mkdir(parents=True)
        legacy.write_text("class CharacterTimeline {}\n")
        before = self.commit_py_bridge(repo, fixture, upm.PY_DRIVING_TESTS)
        flat = repo / "Packages/com.iafahim.py.timeline/Py.Timeline.GameObject/CharacterTimeline.cs"
        flat.parent.mkdir()
        legacy.rename(flat)
        after = self.commit_py_bridge(repo, fixture, upm.PY_DRIVING_TESTS)
        flat.unlink()

        revisions = dict(self.pins, tl="c" * 40)
        with patch.object(upm, "ROOT", repo):
            for revision in (before, after):
                with self.subTest(revision=revision), patch.object(upm, "pins", return_value=dict(revisions, studio=revision)):
                    self.assertIn("py-tl-pure", upm.consumer_cases("matrix", dict(revisions, studio=revision)))
            flat.write_text("class CharacterTimeline {}\n")
            with patch.object(upm, "pins", return_value=dict(revisions, studio=after)):
                self.assertNotIn("py-tl-pure", upm.consumer_cases("matrix", dict(revisions, studio=absent)))

    def test_gameobject_matrix_rejects_duplicate_reader_paths_even_with_identical_content(self):
        repo, fixture = self.py_bridge_repo()
        package = repo / "Packages/com.iafahim.py.timeline"
        for folder in ("Runtime/GameObject", "Py.Timeline.GameObject"):
            source = package / folder / "CharacterTimeline.cs"
            source.parent.mkdir(parents=True)
            source.write_text("class CharacterTimeline {}")
        selected = self.commit_py_bridge(repo, fixture, upm.PY_DRIVING_TESTS)
        with (patch.object(upm, "ROOT", repo),
              self.assertRaisesRegex(ValueError, "Expected exactly one CharacterTimeline reader")):
            upm.consumer_cases("matrix", dict(self.pins, tl="c" * 40, studio=selected))

    def test_pinned_reader_and_fixture_paths_reject_git_symlink_entries(self):
        repo, fixture = self.py_bridge_repo()
        self.commit_py_bridge(repo, fixture, upm.PY_DRIVING_TESTS)
        link = subprocess.check_output(["git", "hash-object", "-w", "--stdin"], cwd=repo,
                                       input="arbitrary.cs", text=True).strip()
        package = "Packages/com.iafahim.py.timeline"
        for filename in (f"{package}/Py.Timeline.GameObject/CharacterTimeline.cs",
                         f"{package}/Py.Timeline.Tests/PyDrivingTests.cs"):
            subprocess.check_call(["git", "update-index", "--add", "--cacheinfo", f"120000,{link},{filename}"], cwd=repo)
        subprocess.check_call(["git", "-c", "user.name=Studio Tests", "-c", "user.email=tests@example.invalid",
                               "commit", "-qm", "Unsupported Unity aliases"], cwd=repo)
        selected = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=repo, text=True).strip()
        revisions = dict(self.pins, tl="c" * 40, studio=selected)
        with patch.object(upm, "ROOT", repo), patch.object(upm, "pins", return_value=revisions):
            with self.subTest(file="CharacterTimeline"), self.assertRaisesRegex(ValueError, "no regular source file at .*CharacterTimeline"):
                upm.consumer_cases("matrix", revisions)
            with self.subTest(file="PyDrivingTests"), self.assertRaisesRegex(ValueError, "no regular source file at .*PyDrivingTests"):
                upm.verify_py_driving_fixture(selected)

    def test_remote_only_studio_pin_keeps_the_gameobject_gate_and_cannot_waive_driving(self):
        repo, fixture = self.py_bridge_repo()
        local = self.commit_py_bridge(repo, fixture, upm.PY_DRIVING_TESTS)
        revisions = dict(self.pins, tl="c" * 40, studio="f" * 40)
        with (patch.object(upm, "ROOT", repo),
              patch.object(upm, "pins", return_value=dict(revisions, studio=local))):
            self.assertIn("py-tl-pure", upm.consumer_cases("matrix", revisions))
            with self.assertRaisesRegex(ValueError, "Could not verify Py Driving tests"):
                upm.verify_py_driving_fixture(revisions["studio"])

    def test_fresh_gitlinks_require_the_full_catalog_without_switches(self):
        recorded = self.pins
        for tl, sa in (("e144c68f", "3071d90a"), ("ff12abcd", "ad3489ef")):
            self.pins = dict(recorded, tl=tl.ljust(40, "0"), sa=sa.ljust(40, "0"))
            project, data, suites = self.project("together")
            deps = data["dependencies"]
            self.assertIn(upm.SA_TL_ANIMATOR, data["testables"])
            self.assertTrue(deps[upm.SA_TL_ANIMATOR].endswith("#" + self.pins["sa"]))
            self.assertTrue(deps[upm.TL].endswith("#" + self.pins["tl"]))
            self.assertTrue(deps[upm.UI].endswith("#" + recorded[upm.UI_REPO]))
            for package, path in upm.read(upm.ROOT / "Packages/manifest.json")["dependencies"].items():
                if path.startswith("file:../libs/"):
                    repo, _, folder = path.removeprefix("file:../libs/").partition("/")
                    locator = "?path=/" + folder if folder else ""
                    self.assertTrue(deps[package].endswith(f"/{repo}.git{locator}#{self.pins[repo]}"), package)
            self.assertEqual(upm.read(upm.PROBES / "menus.json"), upm.read(project / "menus.json"))
            bridge = next(item for _, assemblies, _, item in suites if assemblies == ["SA.Tl.Animator.Tests"])
            self.assertEqual(upm.SA_TL_ANIMATOR_METHODS, bridge["counts"])
            with self.assertRaisesRegex(ValueError, upm.SA_TL_ANIMATOR):
                upm.check_lock({}, {upm.SA_TL_ANIMATOR: deps[upm.SA_TL_ANIMATOR]})
            self.assertIn(upm.SA_TL_ANIMATOR, self.project("sa-tl")[1]["testables"])
            pure = self.project("tl-pure")[2]
            self.assertIn(upm.VISIBLE, pure[0][3]["names"])
            self.assertTrue(any("Visible" in name for name in pure[1][3]["counts"]))
            self.assertTrue(any("Visible" in name for name in pure[2][3]["fullnames"]))
            self.assertEqual(128, len(self.project("kinds")[2][0][3]["fullnames"]))

    def test_foot_ik_requires_both_packages_and_a_current_adapter(self):
        for sa in (SA_WITH_FOOT, SA_BEFORE_FOOT, upm.SA_TL_BINDINGS, upm.SA_CURRENT,
                   upm.SA_FIRST_ANIMATOR, upm.SA_WITH_MENU, upm.SA_BEFORE_MENU):
            project, _, suites = self.project("together", tl=upm.TL_VISIBLE, sa=sa)
            rows = upm.read(project / "menus.json")
            expected = next(item for _, assemblies, _, item in suites if assemblies == ["Menus"])
            count = 1 if sa == SA_WITH_FOOT else 0
            self.assertEqual(count, rows.count(FOOT), sa)
            self.assertEqual(count, expected["names"].count(FOOT[0]), sa)
            self.assertEqual(68 + count, len(rows), sa)
        project, data, suites = self.project("sa-tl", tl=upm.TL_VISIBLE, sa=SA_WITH_FOOT)
        self.assertNotIn("com.sa.unity.reactions", data["dependencies"])
        self.assertEqual(8, sum(row[0].startswith("SA.") for row in upm.read(project / "menus.json")))
        self.assertNotIn(FOOT[0], suites[0][3]["names"])
        animator, data, _ = self.project("sa-animator", sa=SA_WITH_FOOT)
        self.assertNotIn("com.sa.unity.reactions", data["dependencies"])
        self.assertFalse((animator / "menus.json").exists())
        pins = dict(self.pins, sa=SA_WITH_FOOT)
        self.assertFalse(upm.has_foot_ik(upm.addresses(["com.sa.unity.tl", "com.sa.unity.reactions"], pins)))
        urls = upm.addresses([upm.TL, "com.sa.unity.reactions"], pins)
        self.assertNotIn(FOOT, upm.menu_entries(urls))
        urls.update(upm.addresses(["com.sa.unity.tl"], dict(pins, sa=SA_BEFORE_FOOT)))
        with self.assertRaisesRegex(ValueError, "same SA revision"):
            upm.menu_entries(urls)

    def test_bond_influence_requires_both_packages_and_matches_legacy_pins(self):
        for case in ("bond-tl", "together"):
            project, data, suites = self.project(case)
            rows = upm.read(project / "menus.json")
            expected = next(item for _, assemblies, _, item in suites if assemblies == ["Menus"])
            self.assertEqual(INFLUENCE, [row for row in rows if row[0].startswith("Tl.Pack.Influence.")])
            for name, _, _ in INFLUENCE:
                self.assertEqual(1, expected["names"].count(name))
            packages = data["dependencies"]
            for pin in ("71da4a81693a3576330e322c471b46494de009bc", "8a86848ba10b1658c7253d8a6d92252ac8d682ae"):
                previous = dict(packages)
                previous.update(upm.addresses([upm.BOND], dict(self.pins, bond=pin)))
                self.assertEqual([row for row in rows if row not in INFLUENCE], upm.menu_entries(previous))
        self.assertFalse(upm.menu_entries(upm.addresses([upm.BOND], self.pins)))
        self.assertFalse(any(row in INFLUENCE for row in upm.menu_entries(upm.addresses([upm.TL], self.pins))))

    def test_missing_current_menu_fails_each_timeline_project(self):
        self.pins.update(tl="a" * 40, sa="b" * 40)
        path = self.root / "missing.xml"
        for case, (packages, _) in upm.CASES.items():
            if upm.TL not in packages or case == "kinds":
                continue
            with self.subTest(case=case):
                _, _, suites = self.project(case)
                expected = next(item for _, assemblies, _, item in suites if assemblies[0] in {"Menus", "PureMenus"})
                required = [upm.VISIBLE, FOOT[0]] if case == "together" else [upm.VISIBLE]
                if case in {"bond-tl", "together"}:
                    required.extend(row[0] for row in INFLUENCE)
                for missing in required:
                    rows = "".join(f'<test-case name={quoteattr(name)} fullname={quoteattr(name)} result="Passed"/>'
                                   for name in expected["names"] if name != missing)
                    path.write_text(nunit_report(rows), encoding="utf-8")
                    with self.assertRaisesRegex(ValueError, missing):
                        upm.results(path, expected)

    def test_lift_exports_require_authoring_and_the_rest_run_in_pure(self):
        current = "a" * 40
        bridge = ["DirectorExample.TlDirectorTests.TimelineMenuAndStudioWritePortableClipsAndMarkers",
                  "DirectorExample.TlDirectorTests.StudioWritesSelectedHierarchyTimelines"]
        _, data, suites = self.project("tl-pure", tl=current)
        self.assertNotIn(upm.EXPORTER, data["dependencies"])
        self.assertEqual([upm.TL], data["testables"])
        platform, groups, filters, required = suites[1]
        self.assertEqual(("EditMode", ["Tl.Unity.Director.Editor.Tests"]), (platform, groups))
        self.assertEqual([f"!^{re.escape(name)}$" for name in bridge], filters)
        self.assertEqual(38, sum(required["counts"].values()))
        self.assertTrue(all(not re.search(selector[1:], name) for selector in filters
                            for name in [*required["counts"], bridge[0] + "Again", "More." + bridge[1]]))
        self.assertEqual([("PlayMode", ["Tl.Unity.Director.Tests"], []),
                          ("PlayMode", ["Tl.Unity.Plain.Tests"], [])], [suite[:3] for suite in suites[2:]])
        self.assertEqual([5, 10], [len(suite[3]["fullnames"]) for suite in suites[2:]])
        _, combo, joined = self.project("tl-authoring", tl=current)
        self.assertEqual({upm.TL, upm.EXPORTER}, set(combo["testables"]))
        self.assertEqual({upm.TL, upm.EXPORTER}, {name for name in combo["dependencies"] if not name.startswith("com.unity.")})
        self.assertEqual(suites[0], joined[0])
        self.assertEqual(("EditMode", groups), joined[1][:2])
        self.assertEqual([f"^{re.escape(name)}$" for name in bridge], joined[1][2])
        self.assertEqual(upm.exact(bridge), joined[1][3])
        self.assertIn(["Studio.Authoring.Editor.Tests"], [row[1] for row in joined])
        self.assertEqual(upm.NO_ENTITIES, upm.FORBIDDEN_UNITY["tl-authoring"])
        for forbidden in upm.NO_ENTITIES:
            self.assertNotIn(forbidden, combo["dependencies"])
        path = self.root / "director.xml"
        rows = [f'<test-case name={quoteattr(name.split(".")[-1])} fullname={quoteattr(name)} result="Passed"/>' for name in bridge]
        path.write_text(nunit_report("".join(rows)))
        with redirect_stdout(StringIO()):
            upm.results(path, joined[1][3])
        for broken in [rows[:1], rows[1:], rows + rows, [rows[0], rows[1].replace("Passed", "Skipped")],
                       [rows[0].replace("Passed", "Failed"), rows[1]], [rows[0], rows[1].replace("Passed", "Inconclusive")]]:
            path.write_text(nunit_report("".join(broken)))
            with self.assertRaises(ValueError):
                upm.results(path, joined[1][3])

    def test_only_projects_that_have_the_json_adapter_enter_the_authoring_matrix(self):
        for revision in upm.TL_LEGACY_PINS:
            old = dict(self.pins, tl=revision)
            self.assertNotIn("tl-authoring", upm.consumer_cases("matrix", old))
            with self.assertRaisesRegex(ValueError, "requires the Studio JSON tests"):
                upm.case_packages("tl-authoring", old)
        upgraded = dict(self.pins, tl="c" * 40, studio="d" * 40)
        self.assertEqual(list(upm.CASES), upm.consumer_cases("matrix", upgraded))
        self.assertEqual(["tl-pure"], upm.consumer_cases("tl-pure", self.pins))

    def test_gameobject_physics_enters_the_matrix_only_with_a_supported_bridge_and_tl(self):
        with patch.object(upm, "ROOT", self.root), patch.object(upm, "pins", return_value=self.pins):
            current = dict(self.pins, tl="c" * 40)
            self.assertEqual([case for case in upm.CASES if case != "py-tl-pure"],
                             upm.consumer_cases("matrix", current))
            selected = dict(current, studio="d" * 40)
            self.assertEqual(list(upm.CASES), upm.consumer_cases("matrix", selected))
            for pin in upm.TL_LEGACY_PINS:
                old = dict(selected, tl=pin)
                self.assertNotIn("py-tl-pure", upm.consumer_cases("matrix", old))
                with self.assertRaisesRegex(ValueError, "py-tl-pure requires"):
                    upm.case_packages("py-tl-pure", old)
            self.assertEqual(["py-tl-pure"], upm.consumer_cases("py-tl-pure", selected))

    def test_py_character_only_revisions_keep_their_original_fixtures(self):
        self.pins.update(tl="a" * 40)
        for revision in upm.PY_CHARACTER_ONLY:
            with self.subTest(studio=revision), patch.object(self, "root", self.root / revision):
                self.pins.update(studio=revision)
                _, _, suites = self.project("py-tl-pure")
                self.assertEqual(upm.exact(upm.PY_CHARACTER_TESTS), suites[1][3])
                self.assertEqual(15, len(suites[1][3]["names"]))

    def test_py_body_revisions_before_presets_keep_twenty_cases(self):
        self.pins.update(tl="a" * 40)
        for revision in upm.PY_BEFORE_PRESETS - upm.PY_CHARACTER_ONLY:
            with self.subTest(studio=revision), patch.object(self, "root", self.root / revision):
                self.pins.update(studio=revision)
                _, _, suites = self.project("py-tl-pure")
                self.assertEqual(upm.exact(upm.PY_CHARACTER_TESTS + upm.PY_BODY_TESTS), suites[1][3])
                self.assertEqual(20, len(suites[1][3]["names"]))

    def test_scene_world_pins_require_their_exact_play_cases(self):
        self.pins.update(tl="ff26e6f89f879415d17ca84bdc33b991b2818621")
        for revision, count in [
            ("b6948568c318272d7694d15e7f3e363b07b64e20", 23),
            ("4749121deacc7ad7e72e269960751f85c2f0c8e3", 25),
            ("135879158988a1afe12a804f5d2ba3fdf22687ff", 27),
            ("791ce81cb9f232fa0a511d5a1fc60d327e28201d", 29),
            ("c8504d4cd3d3f18e1be84020a1fa66dc0d2212b6", 31),
            ("3b904167cfdf27772618b5004822056108d5586c", 44),
        ]:
            with self.subTest(studio=revision), patch.object(self, "root", self.root / revision):
                self.pins.update(studio=revision)
                project, _, suites = self.project("py-tl-pure")
                contract = suites[1][3]
                self.assertEqual("exact", contract["mode"])
                self.assertEqual(count, len(contract["names"]))
                xml = project / "extra.xml"
                rows = "".join(f'<test-case name={quoteattr(name)} fullname={quoteattr(name)} result="Passed"/>'
                               for name in [*contract["names"], "Unexpected"])
                xml.write_text(nunit_report(rows), encoding="utf-8")
                with self.assertRaisesRegex(ValueError, "Unexpected"):
                    upm.results(xml, contract)

    def test_body_role_cases_follow_the_selected_studio_tree(self):
        repo, fixture = self.py_bridge_repo()
        before = self.commit_py_bridge(repo, fixture, upm.PY_DRIVING_TESTS)
        after = self.commit_py_bridge(repo, fixture, [*upm.PY_DRIVING_TESTS, upm.PY_ROLE_TEST])
        roles = set(upm.PY_SCENE_TESTS[-1])
        self.assertEqual(13, len(roles))
        for revision, expected in ((before, set()), (after, roles), ("f" * 40, roles)):
            with (self.subTest(studio=revision), patch.object(self, "root", self.root / revision),
                  patch.object(upm, "ROOT", repo)):
                self.pins.update(tl="a" * 40, studio=revision)
                _, _, suites = self.project("py-tl-pure")
                self.assertEqual(expected, roles & set(suites[1][3]["names"]))
                self.assertEqual(31 + len(expected), len(suites[1][3]["names"]))

    def test_pure_py_has_the_full_menu_and_play_contract_without_entities(self):
        self.pins.update(tl="a" * 40, studio="e" * 40)
        project, data, suites = self.project("py-tl-pure")
        bridge = upm.BODY + ".timeline"
        expected = {upm.BODY, bridge, upm.TL}
        self.assertEqual(expected, {key for key in data["dependencies"] if not key.startswith("com.unity.")})
        self.assertEqual([bridge], data["testables"])
        self.assertTrue(data["dependencies"][bridge].endswith("#" + self.pins["studio"]))
        self.assertEqual(upm.NO_ENTITIES, upm.FORBIDDEN_UNITY["py-tl-pure"])
        self.assertEqual([("EditMode", ["PureMenus"], []), ("PlayMode", ["Py.Timeline.GameObject.Tests"], [])],
                         [suite[:3] for suite in suites])
        assembly = upm.read(next(project.rglob("PureMenus.asmdef")))
        self.assertEqual([*upm.PURE_TRACKS, "UnityEngine.TestRunner", "UnityEditor.TestRunner"], assembly["references"])
        self.assertFalse(any("Entities" in item for item in assembly["references"]))
        self.assertEqual(32, sum(name.startswith("Py.Timeline.") for name in suites[0][3]["names"]))
        self.assertIn("EntitiesIsNotLoaded", suites[0][3]["names"])
        self.assertIn("Py.Timeline.MovementClip", suites[0][3]["names"])
        self.assertIn("Py.Timeline.JumpClip", suites[0][3]["names"])
        self.assertEqual(44, len(suites[1][3]["names"]))
        self.assertIn("SharingTracksUsesEachSceneBodysOwnShapeSlotsAndRetriesBlockedStanding", suites[1][3]["names"])
        self.assertIn("BoxChannelsSelectLocalSlotsAndRestoreOnEmptyTicks", suites[1][3]["names"])
        self.assertIn("SceneBodyRowsRoundTripSizeResponseAndBothLayerMasks", suites[1][3]["names"])
        for hz in (37, 50, 60, 120):
            self.assertIn(f"AuthoredBodiesMatchManualLoadsPulsesOptionsAndPlatformChannels({hz})", suites[1][3]["names"])
        self.assertIn("WrongRolesAndMissingPresetTablesFailBeforeTheFirstStep", suites[1][3]["names"])
        self.assertIn("AuthoredTracksDriveTwoBoundCharactersAcrossSilenceAndBackwardSeeks(37)", suites[1][3]["names"])
        self.assertIn("ManualStepsBlockAtTheWallAndReplayBothCharactersWithoutAllocating(120)", suites[1][3]["names"])
        self.assertIn("MutingOrLosingAnActorEndsTheReadBeforeAReusedBindingCanMove", suites[1][3]["names"])
        urls = {key: data["dependencies"][key] for key in expected}
        locked = {k: dict(source="git", version=v, hash=v.split("#")[1]) for k, v in urls.items()}
        for forbidden in upm.NO_ENTITIES:
            with self.assertRaisesRegex(ValueError, "Forbidden Unity package"):
                upm.check_lock({**locked, forbidden: dict(source="registry", depth=2)}, urls,
                               forbidden_unity=upm.FORBIDDEN_UNITY["py-tl-pure"])
        xml = project / "short.xml"
        for _, _, _, contract in suites:
            for missing in contract["names"]:
                rows = "".join(f'<test-case name={quoteattr(name)} fullname={quoteattr(name)} result="Passed"/>'
                               for name in contract["names"] if name != missing)
                xml.write_text(nunit_report(rows), encoding="utf-8")
                with self.assertRaises(ValueError):
                    upm.results(xml, contract)

    def test_no_entities_cases_reject_legacy_pins_and_entities_lock(self):
        with self.assertRaisesRegex(ValueError, "tl-pure requires"):
            upm.case_packages("tl-pure", dict(self.pins, tl=upm.TL_BEFORE_LIFT))
        for old_sa in (upm.SA_BEFORE_MENU, upm.SA_WITH_MENU):
            with self.assertRaisesRegex(ValueError, "sa-animator requires"):
                upm.case_packages("sa-animator", dict(self.pins, sa=old_sa))
        tl_urls = upm.addresses([upm.TL], self.pins)
        tl_item = dict(source="git", version=tl_urls[upm.TL], hash=self.pins["tl"])
        upm.check_lock({upm.TL: tl_item}, tl_urls, forbidden_unity=upm.FORBIDDEN_UNITY["tl-pure"])
        for forbidden in upm.NO_ENTITIES:
            with self.assertRaisesRegex(ValueError, f"Forbidden Unity package {forbidden}"):
                upm.check_lock({upm.TL: tl_item, forbidden: dict(source="builtin", version="7.0.0")},
                               tl_urls, forbidden_unity=upm.FORBIDDEN_UNITY["tl-pure"])
        for required_unity in upm.UNITY_DEPS["kinds"]:
            complete = {upm.TL: tl_item, **{name: dict(source="builtin", version="7.0.0") for name in upm.UNITY_DEPS["kinds"]}}
            del complete[required_unity]
            with self.assertRaisesRegex(ValueError, f"Missing required Unity package {required_unity}"):
                upm.check_lock(complete, tl_urls, required_unity=upm.UNITY_DEPS["kinds"])

    def test_candidate_installs_and_legacy_layouts(self):
        candidate = dict(self.pins, tl=upm.TL_VISIBLE, sa=upm.SA_TL_BINDINGS,
                         bond="71da4a81693a3576330e322c471b46494de009bc",
                         py="97c15d9f00ec8cd96f3e0c54b0a10f3b50af4634",
                         **{"tl.unity.ui": "46c72a43558309ccb96a0a2e415e3ef846d85f2e"})
        urls = upm.addresses(upm.case_packages("together", candidate), candidate)
        for package in ("com.tl.ui", "com.tl.unity.ui"):
            self.assertTrue(urls[package].endswith("/tl.unity.ui.git?path=/" + package + "#" + candidate["tl.unity.ui"]))
        for package in ("com.sa.unity.animator", "com.sa.unity.tl.animator"):
            self.assertTrue(urls[package].endswith("/sa.git?path=/packages/" + package + "#" + candidate["sa"]))
        self.assertTrue(urls[upm.BOND].endswith("/bond.git?path=/packages/com.bond.unity#" + candidate["bond"]))
        self.assertEqual(28, len(urls))
        bundled = upm.consumer_pins(self.pins, {"tl": upm.TL_VISIBLE}, False)
        self.assertIn("/tl.git?path=/unity/com.tl.ui#", upm.addresses([upm.UI], bundled)[upm.UI])
        split = upm.consumer_pins(self.pins, {"tl": "5dcc905c83f3bcf49ffb5923a3b088fbef741b29"}, False)
        self.assertIn("/tl.unity.ui.git?path=/com.tl.ui#", upm.addresses([upm.UI], split)[upm.UI])
        self.assertNotIn(upm.UI_REPO, upm.consumer_pins(split, {"tl": upm.TL_CURRENT}, False))
        self.assertEqual(66, len(upm.menu_entries(urls)))
        self.assertEqual(12, sum(upm.SA_TL_ANIMATOR_METHODS.values()))
        self.assertNotIn(upm.SA_TL_ANIMATOR, upm.case_packages("sa-animator", candidate))
        self.assertTrue(urls[upm.BODY].endswith("/py.git?path=/unity/com.iafahim.py#" + candidate["py"]))
        for case in ("tl", "tl-pure", "sa-tl", "bond-tl", "together"):
            project, data, suites = self.project(case, tl=candidate["tl"], sa=candidate["sa"])
            self.assertIn(["Tl.Unity.Visible", "Object/Visible", "TargetOnly"], upm.read(project / "menus.json"))
            folder = "PureMenus" if case == "tl-pure" else "Menus"
            self.assertTrue((project / "Assets" / folder / "MenuInventory.cs").is_file())
            self.assertIn("Tl.Unity.Visible", suites[0][3]["names"] if case == "tl-pure" else
                          next(expected["names"] for _, assemblies, _, expected in suites if assemblies == ["Menus"]))
            if case == "together":
                self.assertIn("com.sa.unity.tl.animator", data["testables"])
                self.assertIn(["SA.Tl.Animator.Tests"], [suite[1] for suite in suites])
        self.assertEqual(86, len(self.project("kinds", tl=candidate["tl"])[2][0][3]["fullnames"]))
        self.assertEqual(85, len(self.project("kinds", tl=upm.TL_VISIBLE_PLAYBACK)[2][0][3]["fullnames"]))
        self.assertEqual(84, len(self.project("kinds", tl=upm.TL_VISIBLE_PREVIEW)[2][0][3]["fullnames"]))
        for tl in (upm.TL_BEFORE_LIFT, upm.TL_WITH_LIFT, upm.TL_SIDECAR, upm.TL_CURRENT):
            old = upm.consumer_pins(self.pins, {"tl": tl, "sa": upm.SA_FIRST_ANIMATOR}, False)
            legacy = upm.addresses(upm.case_packages("together", old), old)
            self.assertIn("/tl.git?path=/unity/com.tl.ui#", legacy["com.tl.ui"])
            self.assertNotIn("com.sa.unity.tl.animator", legacy)
            self.assertNotIn("Tl.Unity.Visible", [row[0] for row in upm.menu_entries(legacy)])

    def test_manager_overrides_and_negative_sa_keep_full_expectations(self):
        overrides = {"tl": "a" * 40, "sa": "b" * 40, upm.UI_REPO: "c" * 40}
        revisions = upm.consumer_pins(self.pins, overrides, False)
        urls = upm.addresses(upm.case_packages("together", revisions, animator_bridge=True), revisions)
        self.assertIn(upm.SA_TL_ANIMATOR, urls)
        self.assertTrue(urls[upm.UI].endswith("#" + overrides[upm.UI_REPO]))
        self.assertEqual(71, len(upm.menu_entries(urls, visible=True)))
        self.assertEqual(128, len(upm.kinds_expected(urls, visible=True)["fullnames"]))
        negative = upm.consumer_pins(self.pins, overrides, True)
        negative_urls = upm.addresses(upm.case_packages("sa-tl", negative), negative)
        self.assertNotIn(upm.SA_TL_ANIMATOR, negative_urls)
        self.assertEqual(8, sum(row[0].startswith("SA.") for row in upm.menu_entries(negative_urls)))
        self.assertIn("SA/Play Clip", [row[1] for row in upm.menu_entries(negative_urls)])
        self.assertEqual(upm.SA_BEFORE_MENU, negative["sa"])
        with self.assertRaisesRegex(ValueError, "predates"):
            upm.case_packages("sa-tl", negative, animator_bridge=True)
        legacy = {"bond": upm.BOND_CURRENT, "py": upm.PY_CURRENT, "inp": upm.INP_CURRENT}
        selected = upm.consumer_pins(self.pins, legacy, False)
        self.assertEqual(upm.BOND_CURRENT, selected["bond"])
        self.assertEqual(upm.PY_CURRENT, selected["py"])
        self.assertEqual(upm.INP_CURRENT, selected["inp"])

    def test_switches_force_checks_on_explicit_older_pins(self):
        revisions = upm.consumer_pins(self.pins, {"tl": upm.TL_CURRENT, "sa": upm.SA_CURRENT}, False)
        names = upm.case_packages("sa-tl", revisions, animator_bridge=True)
        self.assertEqual(1, names.count(upm.SA_TL_ANIMATOR))
        urls = upm.addresses(names, revisions)
        self.assertIn(upm.VISIBLE, [row[0] for row in upm.menu_entries(urls, visible=True)])
        self.assertEqual(86, len(upm.kinds_expected(urls, visible=True)["fullnames"]))

    def test_pack_inventory_uses_the_owning_package(self):
        for package, count in [(upm.TL_MOTION, 5), ("com.tl.pack.stats", 4),
                               ("com.tl.pack.inventory", 2), ("com.tl.ui", 11)]:
            urls = upm.addresses([upm.TL, package], dict(self.pins, tl=upm.TL_CURRENT))
            self.assertEqual(1 + count, len(upm.menu_entries(urls)), package)

    def test_motion_comes_from_the_repository_root_and_plays_its_real_tracks(self):
        names = upm.case_packages("tl", self.pins)
        urls = upm.addresses(names, self.pins)
        self.assertEqual(f"https://github.com/IAFahim/tl.motion.git#{self.pins['tl.motion']}", urls[upm.TL_MOTION])
        for folder in ("Inventory", "Stats"):
            self.assertEqual(f"https://github.com/IAFahim/tl.git?path=/demos/shared/{folder}#{self.pins['tl']}",
                             urls["com.tl.pack." + folder.lower()])
        self.assertEqual({"inventory", "stats", "motion"}, {p.split(".")[-1] for p in urls if p.startswith("com.tl.pack.")})
        for case in ("tl", "together"):
            _, data, suites = self.project(case, tl="d" * 40, sa="a" * 40)
            self.assertIn(upm.TL_MOTION, data["testables"])
            motion = next(s for s in suites if s[1] == ["Tl.Unity.Pack.Motion.GameObject.Tests"])
            self.assertEqual(("PlayMode", []), (motion[0], motion[2]))
            self.assertEqual(20, sum(motion[3]["counts"].values()))
            self.assertEqual(4, motion[3]["counts"]["TlPacks.Motion.Tests.MotionGameObjectTests.RewindReturnsToTheStartOfThePassInEitherTrackOrder"])
            self.assertEqual(upm.MOTION_PLAY_METHODS, motion[3]["counts"])
        for name in ("com.tl.pack.inventory", "com.tl.pack.stats", upm.TL_MOTION):
            broken = {key: dict(source="git", version=url, hash=url.split("#")[1]) for key, url in urls.items()}
            broken[name]["hash"] = "0" * 40
            with self.assertRaisesRegex(ValueError, name):
                upm.check_lock(broken, urls)

    def test_packs_play_their_own_clips_where_the_selected_revisions_have_the_tests(self):
        packs = [upm.TARGET, "com.tl.pack.stats", "com.tl.pack.inventory", upm.UI]
        assemblies = [upm.PACK_PLAY_TESTS[name][0] for name in packs]
        self.pins[upm.UI_REPO] = "c" * 40
        for case in ("tl", "together"):
            _, data, suites = self.project(case, tl="d" * 40, sa="a" * 40)
            self.assertEqual([1] * 4, [data["testables"].count(name) for name in packs])
            played = next(s for s in suites if s[1] == assemblies)
            self.assertEqual(("PlayMode", [], "required_methods"), (played[0], played[2], played[3]["mode"]))
            self.assertEqual((27, 30), (len(played[3]["counts"]), sum(played[3]["counts"].values())))
            self.assertEqual(4, played[3]["counts"]["Tl.Targeting.Clips.Tests.GoesBackTests.MoveToGoesBackTheWayItCame"])
        urls = upm.addresses([upm.TL, *packs], dict(self.pins, tl="d" * 40, **{upm.UI_REPO: "c" * 40}))
        self.assertEqual(packs, list(upm.pack_play_tests(urls)))
        for ui in upm.UI_BEFORE_PLAY_TESTS:
            self.assertEqual(packs[:3], list(upm.pack_play_tests(dict(urls, **{upm.UI: "#" + ui}))))
        for tl in upm.TL_BEFORE_PACK_PLAY_TESTS:
            self.assertFalse(upm.pack_play_tests(dict(urls, **{upm.TL: "#" + tl})))
        self.assertFalse(upm.pack_play_tests({name: url for name, url in urls.items() if name != upm.TL}))
        self.assertFalse(upm.pack_play_tests(upm.addresses([upm.TL], dict(self.pins, tl="d" * 40))))

    def test_tl_revisions_select_matching_director_and_edit_mode_inventories(self):
        for revision, count, directors in [
            ("54d7ee78735850370d950c4c64de76fd33a38867", 121, 36),
            ("93e787ed227a0a72b4da00b0088580a73281074b", 121, 36),
            (upm.TL_CLIP_SOURCE, 126, 37),
            ("8c09a5df3692f72d15bc619edb454aa52922b31a", 128, 38),
        ]:
            suite = self.project("kinds", tl=revision)[2][0]
            self.assertEqual(count, len(set(suite[3]["fullnames"])))
            self.assertEqual(count >= 126, upm.TL_CLIP_FIXTURE in suite[2])
            pure = self.project("tl-pure", tl=revision)[2]
            self.assertEqual(directors, sum(pure[1][3]["counts"].values()))
            self.assertEqual(directors == 38, "DirectorExample.TlDirectorTests.ATrackThatPicksItsObjectReachesTheReceiverOnIt" in pure[1][3]["counts"])

    def test_menu_inventory_scans_unity_loaded_assemblies(self):
        for case, folder in [("tl", "Menus"), ("tl-pure", "PureMenus")]:
            with self.subTest(case=case):
                project, _, _ = self.project(case, tl=upm.TL_CURRENT)
                source = (project / "Assets" / folder / "MenuInventory.cs").read_text(encoding="utf-8")
                self.assertNotIn("AppDomain.CurrentDomain.GetAssemblies", source)
                self.assertIn("CurrentAssemblies.GetLoadedAssemblies()", source)
                self.assertIn("assembly.GetTypes()", source)

    def test_menu_probes_match_studio_editor_compilation_api_boundary(self):
        studio = upm.read(upm.ROOT / "Assets/Studio/Editor/Tests/Studio.Editor.Tests.asmdef")
        for case, folder in [("tl", "Menus"), ("tl-pure", "PureMenus")]:
            with self.subTest(case=case):
                project, _, _ = self.project(case, tl=upm.TL_CURRENT)
                probes = project / "Assets" / folder
                assembly = upm.read(probes / (folder + ".asmdef"))
                defines = assembly["versionDefines"]
                self.assertEqual(studio["versionDefines"], [item for item in defines if item["name"] == "Unity"])
                packs = ["HAS_MOTION", "HAS_INVENTORY"] if folder == "Menus" else []
                self.assertEqual(packs, [item["define"] for item in defines if item["name"] != "Unity"])
                source = (probes / "MenuInventory.cs").read_text(encoding="utf-8")
                guarded = source.split("#if STUDIO_COMPILATION_PROJECTS")[1]
                modern, legacy = guarded.split("#else")
                legacy, shared = legacy.split("#endif")
                self.assertIn("CompilationPipeline.GetProjects(ProjectTarget.Editor)", modern)
                self.assertIn("project.sourceFileRelativePaths", modern)
                self.assertIn("CompilationPipeline.GetAssemblies(AssembliesType.Editor)", legacy)
                self.assertIn("assembly.sourceFiles", legacy)
                self.assertIn('Contains("/Tests/")', shared)
                self.assertIn('defineConstraints.Contains("UNITY_INCLUDE_TESTS")', shared)

    def test_menu_inventory_and_negative_control(self):
        for case, count in [("sa-tl", 8), ("inp-tl", 1), ("bond-tl", 3), ("py-tl", 32),
                            ("tl", 22), ("together", 66)]:
            for revision, clips in [(upm.TL_BEFORE_LIFT, []), (upm.TL_WITH_LIFT, [upm.LIFT]),
                                    ("5" * 40, [upm.VISIBLE, upm.LIFT])]:
                project, _, suites = self.project(case, tl=revision, sa=SA_BEFORE_FOOT)
                rows = upm.read(project / "menus.json")
                operations = [row[0] for row in rows]
                targets = [name for name in operations if name.startswith("Tl.Targeting.")]
                self.assertEqual(TARGET_CLIPS if revision == "5" * 40 and case in {"tl", "together"} else [], targets)
                self.assertEqual(count + len(clips) + len(targets), len(set(operations)))
                self.assertEqual(clips, [name for name in operations if name in {upm.LIFT, upm.VISIBLE}])
                expected = next(item["names"] for _, assemblies, _, item in suites if assemblies == ["Menus"])
                self.assertEqual(sorted(operations), sorted(set(expected) & set(operations)))
        pure_project, _, pure_suites = self.project("tl-pure", tl=upm.TL_SIDECAR)
        self.assertEqual([upm.LIFT], [row[0] for row in upm.read(pure_project / "menus.json")])
        self.assertTrue(all(not filters for _, _, filters, _ in pure_suites))
        self.assertEqual(["PureMenus", "Tl.Unity.Director.Editor.Tests", "Tl.Unity.Director.Tests", "Tl.Unity.Plain.Tests"],
                         [assemblies[0] for _, assemblies, _, _ in pure_suites])
        for revision, count in [(upm.TL_BEFORE_LIFT, 76), (upm.TL_WITH_LIFT, 79), (upm.TL_SIDECAR, 82), (upm.TL_VISIBLE, 86), ("5" * 40, 128)]:
            expected = self.project("kinds", tl=revision)[2][0][3]
            self.assertEqual("required", expected["mode"])
            self.assertEqual(count, len(expected["fullnames"]))
            self.assertIn(upm.RECORDER, expected["fullnames"])
        names = upm.CASES["sa-tl"][0]
        old = upm.addresses(names, dict(self.pins, sa=upm.SA_BEFORE_MENU))
        new = upm.addresses(names, dict(self.pins, sa=upm.SA_CURRENT))
        self.assertEqual(old[upm.TL], new[upm.TL])
        self.assertNotEqual(old[upm.SA + ".tl"], new[upm.SA + ".tl"])

    def test_kinds_results_reject_missing_failed_or_skipped_and_accept_extra_passing(self):
        inventory = upm.read(upm.PROBES / "kinds.json")
        all_82 = sorted(inventory["legacy"] + inventory["fixed_length"] + inventory["export_sidecar"])
        expected = upm.kinds_expected(upm.addresses([upm.TL], dict(self.pins, tl=upm.TL_CURRENT)))
        current = upm.kinds_expected(upm.addresses([upm.TL], dict(self.pins, tl="f" * 40)))
        path = self.root / "kinds.xml"

        def write_xml(cases, result="Passed", **summary):
            body = "".join(
                f'<test-case name={quoteattr(n.rsplit(".", 1)[-1])} fullname={quoteattr(n)} result={quoteattr(r)}/>'
                for n, r in cases
            )
            path.write_text(nunit_report(body, result=result, **summary), encoding="utf-8")

        write_xml([(name, "Passed") for name in all_82])
        with redirect_stdout(StringIO()):
            upm.results(path, expected)
        with self.assertRaisesRegex(ValueError, "Missing required tests .*Visible"):
            upm.results(path, current)

        write_xml([(name, "Passed") for name in current["fullnames"] if name != upm.RATE_SCRATCH])
        with self.assertRaisesRegex(ValueError, "Missing required tests .*ProjectRateScratch"):
            upm.results(path, current)
        write_xml([(name, "Skipped" if name == upm.RATE_SCRATCH else "Passed") for name in current["fullnames"]])
        with self.assertRaisesRegex(ValueError, "failed or skipped"):
            upm.results(path, current)
        write_xml([(name, "Passed") for name in all_82] + [("Tl.Unity.Tracks.Tests.TlTimelineTests.FutureCase", "Passed")])
        with redirect_stdout(StringIO()):
            upm.results(path, expected)

        write_xml([(name, "Failed" if name == upm.RECORDER else "Passed") for name in all_82], result="Failed(Child)", failed=1)
        with self.assertRaises(ValueError):
            upm.results(path, expected)

        write_xml([(name, "Passed") for name in all_82 if name != upm.RECORDER])
        with self.assertRaisesRegex(ValueError, "Missing required tests"):
            upm.results(path, expected)

        write_xml([(name, "Skipped" if name == upm.RECORDER else "Passed") for name in all_82], skipped=1)
        with self.assertRaises(ValueError):
            upm.results(path, expected)

    def test_required_methods_results_validation(self):
        expected = upm.required_methods(upm.EXPORT_METHODS)
        path = self.root / "export.xml"

        def make_cases(counts):
            rows = []
            for method, count in counts.items():
                classname, methodname = method.rsplit(".", 1)
                for index in range(count):
                    rows.append(
                        f'<test-case name={quoteattr(f"{methodname}({index})")} '
                        f'fullname={quoteattr(f"{method}({index})")} '
                        f'classname={quoteattr(classname)} methodname={quoteattr(methodname)} result="Passed"/>'
                    )
            return "".join(rows)

        path.write_text(nunit_report(make_cases(upm.EXPORT_METHODS)), encoding="utf-8")
        with redirect_stdout(StringIO()):
            upm.results(path, expected)

        extra = dict(upm.EXPORT_METHODS, **{"Studio.Authoring.Tests.ExtraTests.NewCheck": 1})
        path.write_text(nunit_report(make_cases(extra)), encoding="utf-8")
        with redirect_stdout(StringIO()):
            upm.results(path, expected)

        short = dict(upm.EXPORT_METHODS)
        short["Studio.Authoring.Tests.JsonExportCatalogTests.InvalidIdentitiesAreExcluded"] = 11
        path.write_text(nunit_report(make_cases(short)), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "Missing or short required test methods"):
            upm.results(path, expected)

        missing = dict(upm.EXPORT_METHODS)
        del missing["Studio.Authoring.Tests.UnityDiscoveryTests.TypeCacheFindsTheTestWriterAndSharedCatalogRegistersOnlyPublicAdapters"]
        path.write_text(nunit_report(make_cases(missing)), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "Missing or short required test methods"):
            upm.results(path, expected)

    def launch(self, case, receipt="Editor settled after 2 code loads\nConsumer imports verified",
               import_code=0, test_log_extra="", existing=None, scratch_result="Passed"):
        root = Path(tempfile.mkdtemp(dir=self.root))
        project = root / case
        templates = root / "Editor/Data/Resources/PackageManager/ProjectTemplates"
        templates.mkdir(parents=True)
        (templates / "com.unity.template.urp-blank.tgz").touch()
        urls = upm.addresses(upm.case_packages(case, self.pins), self.pins)
        unity_deps = upm.UNITY_DEPS.get(case, {})
        generated = project / "generated-after-an-editor-update"
        launches = []

        def unity(command, **_):
            options = [str(part) for part in command]
            launches.append(options)
            log = Path(options[options.index("-logFile") + 1])
            log.touch()
            if "-createProject" in options:
                (project / "Assets").mkdir()
                (project / "Packages").mkdir()
                upm.write(project / "Packages/manifest.json", {"dependencies": {upm.URP: "17.7.0"}})
                return subprocess.CompletedProcess(command, 0)
            if "-executeMethod" in options:
                if "-quit" not in options:
                    generated.touch()
                if existing:
                    path = project / existing
                    path.parent.mkdir(exist_ok=True)
                    path.touch()
                log.write_text(receipt, encoding="utf-8")
                locked = {name: dict(source="git", version=url, hash=url.split("#")[1]) for name, url in urls.items()}
                locked.update({name: dict(source="builtin", version=version) for name, version in unity_deps.items()})
                upm.write(project / "Packages/packages-lock.json", {"dependencies": locked})
                return subprocess.CompletedProcess(command, import_code)
            log.write_text(test_log_extra, encoding="utf-8")
            result = "Passed" if generated.exists() else "Failed"
            if case == "kinds":
                names = upm.kinds_expected(urls)["fullnames"]
                filters = options[options.index("-testFilter") + 1].split(";")
                if "-tlRateScratch" in options:
                    names = [upm.RATE_SCRATCH]
                    result = scratch_result
                elif "!^" + re.escape(upm.RATE_SCRATCH) + "$" in filters:
                    names.remove(upm.RATE_SCRATCH)
            elif options[options.index("-assemblyNames") + 1] == "Bond.Unity.Timeline.GameObject.Tests":
                names = upm.BOND_ACTOR_TESTS
            else:
                names = ["EveryInstalledTimelineOperationHasAnAuthoringCase",
                         *(row[0] for row in upm.read(project / "menus.json"))]
            cases = "".join(f"<test-case name={quoteattr(n)} fullname={quoteattr(n)} result='{result}'/>" for n in names)
            Path(options[options.index("-testResults") + 1]).write_text(nunit_report(cases, result=result))
            return subprocess.CompletedProcess(command, 0 if generated.exists() else 2)

        with patch.object(upm.subprocess, "run", unity), redirect_stdout(StringIO()):
            try:
                upm.run(root / "Editor/Unity", root, case, self.pins)
            except ValueError as error:
                return launches, error
        return launches, None

    def test_kinds_checks_the_real_clock_and_only_opts_in_on_a_clean_scratch_project(self):
        self.pins.update(tl="a" * 40)
        _, _, expected_filters, expected = self.project("kinds")[2][0]
        self.assertEqual(128, len(set(expected["fullnames"])))
        self.assertIn(upm.RATE_SCRATCH, expected["fullnames"])
        self.assertEqual(5, sum(name.startswith(upm.TL_CLIP_FIXTURE + ".") for name in expected["fullnames"]))
        self.assertIn("Tl.Unity.Tracks.Tests.TlTimelineTests.PreviewPlaysAPickedTrackOnWhoeverIsFoundNow", expected["fullnames"])
        self.assertIn("Tl.Unity.Tracks.Tests.TlTimelineTests.UnityAuthoringDefaultsToSixtyTicksPerSecond", expected["fullnames"])
        self.assertNotIn("Tl.Unity.Tracks.Tests.TlTimelineTests.UnityAuthoringStaysAtSixtyTicksPerSecond", expected["fullnames"])
        launches, error = self.launch("kinds")
        self.assertIsNone(error)
        self.assertEqual([False, False, True, False], ["-tlRateScratch" in args for args in launches])
        scratch, ordinary = launches[2:]
        selector = "^" + re.escape(upm.RATE_SCRATCH) + "$"
        self.assertEqual(selector, scratch[scratch.index("-testFilter") + 1])
        self.assertEqual([*expected_filters, "!" + selector],
                         ordinary[ordinary.index("-testFilter") + 1].split(";"))
        self.assertNotEqual(scratch[scratch.index("-testResults") + 1], ordinary[ordinary.index("-testResults") + 1])
        for result in ("Skipped", "Failed", "Inconclusive"):
            launches, error = self.launch("kinds", scratch_result=result)
            self.assertEqual(3, len(launches))
            self.assertRegex(str(error), "Unsuccessful suite")
        for existing in ("ProjectSettings/TlSettings.asset", "Assets/Keep.Playable"):
            launches, error = self.launch("kinds", existing=existing)
            self.assertRegex(str(error), "Refusing -tlRateScratch")
            self.assertFalse(any("-tlRateScratch" in args for args in launches))
        self.pins.update(tl=upm.TL_CURRENT)
        for case in ("kinds", "bond-tl"):
            launches, error = self.launch(case)
            self.assertIsNone(error)
            self.assertFalse(any("-tlRateScratch" in args for args in launches))

    def test_import_lets_the_editor_update_before_the_menu_and_bond_actor_runs(self):
        launches, error = self.launch("bond-tl")
        self.assertIsNone(error)
        create, imported, menus, actors = launches
        self.assertIn("-createProject", create)
        self.assertIn("ImportCheck.Run", imported)
        self.assertNotIn("-quit", imported)
        self.assertIn("-runTests", menus)
        self.assertEqual("Menus", menus[menus.index("-assemblyNames") + 1])
        self.assertIn("-runTests", actors)
        self.assertEqual("PlayMode", actors[actors.index("-testPlatform") + 1])
        self.assertEqual("Bond.Unity.Timeline.GameObject.Tests", actors[actors.index("-assemblyNames") + 1])

    def test_unsettled_import_never_reaches_a_test(self):
        for changes in [
            dict(import_code=1),
            dict(receipt="Packages still reload code after 6 loads"),
            dict(receipt="Consumer imports verified"),
        ]:
            launches, error = self.launch("bond-tl", **changes)
            self.assertIsNotNone(error)
            self.assertEqual(2, len(launches))
            self.assertFalse(any("-runTests" in options for options in launches))

    def test_late_generated_menu_compile_in_test_stage_fails(self):
        _, error = self.launch("bond-tl", test_log_extra="Csc Tl.Generated.Menus.Editor.dll\n")
        self.assertIsNotNone(error)
        self.assertRegex(str(error), "Generated Timeline menus compiled during Menus instead of import")

    def test_template_warnings_stay_visible_and_library_diagnostics_fail(self):
        log = self.root / "editor.log"
        rider = r"Library\PackageCache\com.unity.ide.rider@abc\AssemblyNameProvider.cs(1,1): warning CS0618: obsolete"
        bridge = "Packages/com.sa.unity/Runtime/Rig.cs(1,1): warning CS0618: obsolete"
        error = rider.replace("warning CS0618", "error CS1234")
        probe = "Assets/Consumer/Py.cs(1,1): warning UAL0013: static field"
        log.write_text("\n".join([rider, bridge, error, probe]))
        self.assertEqual(sorted([bridge, error, probe]), upm.diagnostics(log, {}))

    def test_a_unity_warning_split_in_the_log_is_still_external(self):
        log = self.root / "editor.log"
        head = "Library/PackageCache"
        tail = "/com.unity.scriptablebuildpipeline@abc/Editor/Tasks.cs(1,1): warning CS0618: obsolete"
        ours = ["/com.sa.unity@abc/SA.Runtime/Rig.cs(1,1): warning CS0618: obsolete",
                "/Assets/com.unity.fake@abc/Py.cs(1,1): warning CS0618: obsolete",
                "pipeline@abc/Editor/Tasks.cs(1,1): warning CS0618: obsolete"]
        log.write_text("\n".join([head, tail, tail[1:], *ours]))
        self.assertEqual(sorted(ours), upm.diagnostics(log, {}))
        error = tail.replace("warning CS0618", "error CS1234")
        log.write_text("\n".join([head, error]))
        self.assertEqual([error], upm.diagnostics(log, {}))

    def test_missing_effect_contract(self):
        (self.root / "Assets").mkdir()
        (self.root / "Packages").mkdir()
        upm.write(self.root / "Packages/manifest.json", {"dependencies": {upm.URP: "17.7.0"}})
        urls = upm.addresses([upm.BODY], self.pins)
        with self.assertRaisesRegex(ValueError, "No effect contract"):
            upm.prepare(self.root, "py", urls, ["Unity.Collections"])

    def test_wrong_or_missing_install(self):
        urls = upm.addresses([upm.BODY], self.pins)
        url = urls[upm.BODY]
        item = dict(source="git", version=url, hash=self.pins["py"])
        upm.check_lock({upm.BODY: item}, urls)
        for packages in [{}, {upm.BODY: dict(item, hash="unknown")},
                         {upm.BODY: dict(item, source="local")},
                         {upm.BODY: item, "com.unity.fake": dict(source="local")}]:
            with self.assertRaises(ValueError):
                upm.check_lock(packages, urls)

    def test_discovery_failures_and_skips_are_not_success(self):
        path = self.root / "results.xml"
        case = '<test-case name="Py" fullname="BodyTests.Py" result="Passed"/>'
        path.write_text(nunit_report(case))
        with redirect_stdout(StringIO()):
            upm.results(path, upm.exact(["Py"]))
        path.write_text(nunit_report(case, skipped=1))
        with self.assertRaises(ValueError):
            upm.results(path, upm.exact(["Py"]))
        for records in ["", case + case, case.replace("Passed", "Skipped"),
                        case.replace("Passed", "Failed"), case.replace("Py", "Unexpected")]:
            path.write_text(nunit_report(records))
            with self.assertRaises(ValueError):
                upm.results(path, upm.exact(["Py"]))


if __name__ == "__main__":
    unittest.main()
