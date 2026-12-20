import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

AUDIT = Path(__file__).resolve().parents[1] / "audit-unity-packages.py"


class UnityPackageAuditTests(unittest.TestCase):
    def setUp(self):
        workspace = tempfile.TemporaryDirectory()
        self.addCleanup(workspace.cleanup)
        self.root = Path(workspace.name)
        (self.root / "Packages").mkdir()
        self.manifest = self.root / "Packages/manifest.json"
        self.local_packages = {}

    def package(self, package, library, **dependencies):
        path = self.root / "libs" / library
        path.mkdir(parents=True)
        (path / "package.json").write_text(json.dumps({"name": package, "dependencies": dependencies}))
        self.local_packages[package] = f"file:../libs/{library}"
        return path

    def assembly(self, directory, name, **settings):
        directory.mkdir(parents=True, exist_ok=True)
        path = directory / f"{name}.asmdef"
        path.write_text(json.dumps({"name": name, **settings}))
        return path

    def audit(self, *options, testables=None):
        self.manifest.write_text(json.dumps({"dependencies": self.local_packages,
                                             "testables": list(self.local_packages) if testables is None else testables}))
        return subprocess.run(
            [sys.executable, str(AUDIT), str(self.root), *options], check=False,
            capture_output=True, text=True, timeout=10,
        )

    def test_package_dependency_and_optional_transitive_guid_reference(self):
        core = self.package("core", "core")
        assembly = self.assembly(core, "Engine")
        guid = "0123456789abcdef0123456789abcdef"
        assembly.with_suffix(".asmdef.meta").write_text(f"guid: {guid}\n")
        unity = self.package("host", "host", core="1.0.0")
        self.assembly(unity, "Host", references=["Engine"])
        bridge = self.package("bridge", "bridge")
        self.assembly(
            bridge, "Bridge", references=[f"GUID:{guid}"],
            versionDefines=[{"name": "host", "define": "HAS_HOST"}],
            defineConstraints=["HAS_HOST"],
        )
        result = self.audit()
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertIn("1 declared and 1 guarded", result.stdout)

    def test_unguarded_references_include_local_optional_assembly_consumers(self):
        host = self.package("host", "host", utility="1.0.0")
        self.assembly(host, "Host")
        bridge = self.package("bridge", "bridge")
        self.assembly(
            bridge / "Bridge", "Bridge", references=["Host"],
            versionDefines=[{"name": "host", "define": "HAS_HOST"}],
            defineConstraints=["HAS_HOST"],
        )
        self.assembly(bridge / "Consumer", "Consumer", references=["Bridge"])
        self.assembly(
            bridge / "Other", "Other", references=["Host"],
            versionDefines=[{"name": "host", "define": "HAS_HOST"}],
            defineConstraints=["HAS_HOST || NO_HOST"],
        )
        result = self.audit()
        self.assertEqual(result.returncode, 1)
        self.assertIn("Consumer needs host through Bridge", result.stdout)
        self.assertIn("Other needs host through Host", result.stdout)
        self.assertNotIn("needs utility", result.stdout)
        self.assertIn("2 dependency and 0 managed ECS findings", result.stdout)

    def test_package_symbol_requires_source_review_and_comments_do_not_count(self):
        host = self.package("host", "host")
        self.assembly(host, "Host")
        bridge = self.package("bridge", "bridge")
        self.assembly(bridge, "Optional", references=["Host"], includePlatforms=["Editor"],
                      versionDefines=[{"name": "host", "define": "HAS_HOST"}])
        source = bridge / "Bridge.cs"
        source.write_text("// #if HAS_HOST\n#if HAS_HOST_OTHER\n#endif\n")
        self.assertIn("Optional needs host", self.audit().stdout)
        source.write_text("#if HAS_HOST && DEBUG\nusing Host;\n#endif\n")
        result = self.audit()
        self.assertEqual(result.returncode, 1)
        self.assertIn("review Optional with and without host", result.stdout)
        self.assertIn("1 conditional source reviews, 0 dependency", result.stdout)

    def test_managed_runtime_declarations_exclude_editor_and_generic_constraints(self):
        library = self.package("library", "library")
        self.assembly(library, "Runtime")
        (library / "Runtime.cs").write_text(
            'class RuntimeSystem : global::Unity.Entities.SystemBase {}\n'
            'class Managed : IComponentData {}\n'
            'class View<T> : MonoBehaviour where T : unmanaged, IComponentData {}\n'
            '/* class Example : SystemBase {} */\n'
        )
        editor = library / "Editor"
        self.assembly(editor, "Editor", includePlatforms=["Editor"])
        (editor / "Editor.cs").write_text("class BakingSystem : SystemBase {}")
        result = self.audit()
        self.assertEqual(result.returncode, 1)
        self.assertIn("RuntimeSystem declares managed ECS base SystemBase", result.stdout)
        self.assertIn("Managed declares managed ECS base IComponentData", result.stdout)
        self.assertNotIn("View declares", result.stdout)
        self.assertNotIn("Example declares", result.stdout)
        self.assertNotIn("BakingSystem declares", result.stdout)
        self.assertIn("0 dependency and 2 managed ECS findings", result.stdout)

    def test_review_gate_checks_conditional_targets_managed_types_and_integrations(self):
        host = self.package("host", "host")
        self.assembly(host, "Host")
        graphics = self.package("graphics", "graphics", host="1")
        self.assembly(graphics, "Display", references=["Host"])
        (graphics / "Gpu.cs").write_text("class Upload : SystemBase {}")
        bridge = self.package("bridge", "bridge")
        self.assembly(bridge, "Optional", references=["Host"],
                      versionDefines=[{"name": "host", "define": "HAS_HOST"}])
        source = bridge / "Bridge.cs"
        source.write_text("#if HAS_HOST\nusing Host;\n#endif\n")
        review = self.root / "review.txt"
        review.write_text("# Reviewed by the host\n")
        result = self.audit("--check-reviewed", review)
        self.assertEqual(result.returncode, 1)
        self.assertEqual(result.stdout.count("New package or ECS boundary:"), 3)
        review.write_text("graphics -> host\nDisplay / Upload : SystemBase\nOptional -> host (HAS_HOST) through Host\n")
        result = self.audit("--check-reviewed", review)
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertIn("1 conditional source reviews", result.stdout)
        self.assertEqual(self.audit().returncode, 1)
        source.write_text("using Host;")
        result = self.audit("--check-reviewed", review)
        self.assertEqual(result.returncode, 1)
        self.assertIn("Optional needs host", result.stdout)
        self.assertIn("No longer observed", result.stdout)

    def test_review_gate_requires_local_testables_and_a_valid_package_name(self):
        package = self.package("library", "lib")
        review = self.root / "review.txt"
        review.write_text("")
        result = self.audit("--check-reviewed", review, testables=[])
        self.assertEqual(result.returncode, 1)
        self.assertIn("testables: library", result.stdout)
        (package / "package.json").write_text('{"name":"other"}')
        result = self.audit("--check-reviewed", review)
        self.assertEqual(result.returncode, 2)
        self.assertIn("library: found other", result.stdout)
