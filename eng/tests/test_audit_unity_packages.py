import json
import runpy
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

AUDIT = Path(__file__).resolve().parents[1] / "audit-unity-packages.py"


TOOLKIT = "com.iafahim.studio.editor"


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

    def toolkit(self):
        root = self.root / "Packages" / TOOLKIT
        editor = self.assembly(root / "Editor", "Studio.Authoring.Editor", includePlatforms=["Editor"], autoReferenced=False)
        (root / "package.json").write_text(json.dumps({"name": TOOLKIT, "version": "0.1.0"}))
        return editor

    def test_optional_studio_adapter_is_isolated_with_or_without_toolkit(self):
        library = self.package("engine", "engine")
        self.assembly(library / "Editor", "Engine.Editor", includePlatforms=["Editor"])
        guard = {"name": TOOLKIT, "expression": "0.1.0", "define": "STUDIO_AUTHORING"}
        settings = dict(references=["Engine.Editor", "Studio.Authoring.Editor"], includePlatforms=["Editor"],
                        autoReferenced=False, versionDefines=[guard], defineConstraints=["STUDIO_AUTHORING"])
        folder = library / "Editor/Studio"
        self.assembly(folder, "Adapter", **settings)
        self.assertEqual(self.audit().returncode, 0)
        self.toolkit()
        review = self.root / "review.txt"
        review.write_text("")
        result = self.audit("--check-reviewed", review)
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertIn("1 guarded", result.stdout)
        for change in (dict(autoReferenced=True), dict(includePlatforms=[]), dict(versionDefines=[]),
                       dict(versionDefines=[dict(guard, expression="")]), dict(defineConstraints=["STUDIO_AUTHORING || DEBUG"]),
                       dict(references=["Studio.Authoring.Editor"])):
            with self.subTest(change=change):
                self.assembly(folder, "Adapter", **(settings | change))
                self.assertIn("isolated *.Studio.Editor", self.audit().stdout)
        (folder / "Adapter.asmdef").unlink()
        adapter = self.assembly(folder / "Elements", "Adapter", **settings)
        result = self.audit("--check-reviewed", review)
        self.assertEqual(result.returncode, 0, result.stdout)
        adapter.unlink()
        self.assembly(library / "Runtime", "Mixin", **settings)
        self.assertIn("isolated *.Studio.Editor", self.audit().stdout)

    def test_flat_studio_adapter_keeps_the_same_isolation_contract(self):
        library = self.package("engine", "engine")
        self.assembly(library / "Engine.Editor", "Engine.Editor", includePlatforms=["Editor"])
        guard = {"name": TOOLKIT, "expression": "0.1.0", "define": "STUDIO_AUTHORING"}
        settings = dict(references=["Engine.Editor", "Studio.Authoring.Editor"], includePlatforms=["Editor"],
                        autoReferenced=False, versionDefines=[guard], defineConstraints=["STUDIO_AUTHORING"])
        name = "Engine.Studio.Editor"
        adapter = self.assembly(library / name, name, **settings)
        result = self.audit()
        self.assertEqual(result.returncode, 0, result.stdout)
        self.toolkit()

        for folder, assembly, change in (
            (library / name, name, {"autoReferenced": True}),
            (library / name, name, {"defineConstraints": []}),
            (library / name, name, {"references": ["Studio.Authoring.Editor"]}),
            (library / "Runtime" / name, name, {}),
        ):
            with self.subTest(folder=folder, assembly=assembly, change=change):
                adapter.unlink()
                adapter = self.assembly(folder, assembly, **(settings | change))
                result = self.audit()
                self.assertEqual(result.returncode, 1, result.stdout)
                self.assertIn("isolated *.Studio.Editor", result.stdout)

    def test_flat_sv_studio_adapters_work_with_or_without_toolkit(self):
        guard = {"name": TOOLKIT, "expression": "0.1.0", "define": "STUDIO_AUTHORING"}
        for package, editor in (("com.sv.columns.entities", "Sv.Columns.Entities.Editor"),
                                ("com.sv.unity.v4", "Sv.Unity.V4.Editor")):
            library = self.package(package, package)
            self.assembly(library / editor, editor, includePlatforms=["Editor"])
            name = editor + ".Studio"
            self.assembly(library / name, name, references=["Studio.Authoring.Editor", editor],
                          includePlatforms=["Editor"], autoReferenced=False,
                          versionDefines=[guard], defineConstraints=["STUDIO_AUTHORING"])

        for installed in (False, True):
            with self.subTest(toolkit_installed=installed):
                if installed:
                    self.toolkit()
                result = self.audit()
                self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
                if installed:
                    self.assertIn("2 guarded", result.stdout)

    def test_flat_editor_studio_adapter_requires_its_own_editor_and_root_folder(self):
        library = self.package("engine", "engine")
        editor = "Engine.Editor"
        runtime = "Engine.Runtime.Editor"
        self.assembly(library / editor, editor, includePlatforms=["Editor"])
        self.assembly(library / runtime, runtime)
        self.toolkit()
        guard = {"name": TOOLKIT, "expression": "0.1.0", "define": "STUDIO_AUTHORING"}
        settings = dict(references=["Studio.Authoring.Editor", editor], includePlatforms=["Editor"],
                        autoReferenced=False, versionDefines=[guard], defineConstraints=["STUDIO_AUTHORING"])
        name = editor + ".Studio"
        unrelated = "Engine.Other.Editor.Studio"
        for folder, assembly, change in (
            (library / unrelated, unrelated, {}),
            (library / runtime / name, name, {}),
            (library / "Editor", name, {}),
            (library / (runtime + ".Studio"), runtime + ".Studio", {"references": ["Studio.Authoring.Editor", runtime]}),
            (library / name, name, {"includePlatforms": []}),
            (library / name, name, {"defineConstraints": []}),
        ):
            with self.subTest(folder=folder, assembly=assembly, change=change):
                adapter = self.assembly(folder, assembly, **(settings | change))
                try:
                    result = self.audit()
                    self.assertEqual(result.returncode, 1, result.stdout + result.stderr)
                    self.assertIn("isolated *.Studio.Editor", result.stdout)
                finally:
                    adapter.unlink()

    def test_flat_studio_adapter_suffixes_and_folder_names(self):
        library = self.package("engine", "engine")
        self.assembly(library / "Engine.Editor", "Engine.Editor", includePlatforms=["Editor"])
        self.toolkit()
        guard = {"name": TOOLKIT, "expression": "0.1.0", "define": "STUDIO_AUTHORING"}
        settings = dict(references=["Engine.Editor", "Studio.Authoring.Editor"], includePlatforms=["Editor"],
                        autoReferenced=False, versionDefines=[guard], defineConstraints=["STUDIO_AUTHORING"])
        review = self.root / "review.txt"
        review.write_text("")
        for folder_name, asm_name, ok in (
            ("Engine.Studio.Editor", "Engine.Studio.Editor", True),
            ("Engine.Editor.Studio", "Engine.Editor.Studio", True),
            ("OtherFolder", "Engine.Studio.Editor", False),
            ("Engine.Editor.Adapter", "Engine.Editor.Adapter", False),
        ):
            with self.subTest(folder=folder_name, asm=asm_name):
                asm = self.assembly(library / folder_name, asm_name, **settings)
                result = self.audit("--check-reviewed", review)
                self.assertEqual(result.returncode, 0 if ok else 1, result.stdout)
                if not ok:
                    self.assertIn("isolated *.Studio.Editor", result.stdout)
                asm.unlink()

    def test_studio_cannot_become_a_required_package_or_reverse_a_library_edge(self):
        library = self.package("engine", "engine", **{TOOLKIT: "0.1.0"})
        self.assembly(library, "Engine", references=["Studio.Showcase"])
        editor = self.toolkit()
        self.assembly(editor.parent, "Studio.Authoring.Editor", includePlatforms=["Editor"],
                      autoReferenced=False, references=["Engine"])
        result = self.audit()
        self.assertEqual(result.returncode, 1, result.stdout)
        self.assertIn("remove it from dependencies", result.stdout)
        self.assertIn("unexpected Studio host reference", result.stdout)
        self.assertIn("must stay independent of Engine", result.stdout)

    def test_library_sources_cannot_leak_into_the_toolkit_or_use_it_implicitly(self):
        editor = self.toolkit()
        core = self.package("engine", "engine")
        self.assembly(core, "Engine")
        source = core / "Engine.cs"
        source.write_text('string example = "Studio.Authoring";')
        self.assertEqual(self.audit().returncode, 0)
        source.write_text("using Studio.Authoring;")
        self.assertIn("explicit Studio.Authoring.Editor", self.audit().stdout)
        (core / "Engine.asmref").write_text('{"reference":"Studio.Authoring.Editor"}')
        self.assertIn("cannot add library sources", self.audit().stdout)
        self.assembly(editor.parent, "Studio.Authoring.Editor")
        (core / "Engine.asmref").unlink()
        self.assertIn("Editor-only", self.audit().stdout)

    def test_adapter_guid_does_not_bypass_the_constraint(self):
        editor = self.toolkit()
        guid = "a" * 32
        editor.with_suffix(".asmdef.meta").write_text(f"guid: {guid}\n")
        library = self.package("engine", "engine")
        self.assembly(library / "Editor", "Engine.Editor", references=["GUID:" + guid],
                      includePlatforms=["Editor"], defineConstraints=["STUDIO_AUTHORING"])
        self.assertIn("isolated *.Studio.Editor", self.audit().stdout)

    def test_embedded_bridge_and_unused_direct_dependencies_need_review(self):
        self.assembly(self.package("physics", "physics"), "Physics")
        self.package("core", "core", physics="1")
        bridge = self.root / "Packages/optional"
        self.assembly(bridge, "Bridge", references=["Physics"])
        metadata = bridge / "package.json"
        metadata.write_text('{"name":"optional"}')
        self.assertIn("Bridge needs physics", self.audit().stdout)
        metadata.write_text('{"name":"optional","dependencies":{"physics":"1"}}')
        review = self.root / "review.txt"
        review.write_text("optional -> physics\n")
        result = self.audit("--check-reviewed", review, testables=["physics", "core", "optional"])
        self.assertEqual(result.returncode, 1, result.stdout)
        self.assertIn("boundary: core -> physics", result.stdout)
        self.assertNotIn("boundary: optional -> physics", result.stdout)

    def test_guarded_cross_library_connections_still_need_review(self):
        self.assembly(self.package("host", "host"), "Host")
        core = self.package("core", "core")
        self.assembly(core / "Integration", "Core.Host", references=["Host"],
                      versionDefines=[{"name": "host", "define": "HOST"}], defineConstraints=["HOST"])
        review = self.root / "review.txt"
        review.write_text("")
        result = self.audit("--check-reviewed", review)
        self.assertEqual(result.returncode, 1, result.stdout)
        self.assertIn("optional core -> host", result.stdout)
        review.write_text("optional core -> host\n")
        self.assertEqual(self.audit("--check-reviewed", review).returncode, 0)

    def test_source_project_edges_are_reviewed_per_consumer(self):
        self.package("host", "host")
        core = self.package("core", "core")
        folder = core / "src/Core"
        folder.mkdir(parents=True)
        review = self.root / "review.txt"
        review.write_text("")
        for value in (r"..\..\..\host\src\Host.csproj", "$(HostRoot)/src/Host.csproj", "$(Libraries)/host/Core.csproj"):
            with self.subTest(value=value):
                (folder / "Core.csproj").write_text(
                    f'<Project><ItemGroup><ProjectReference Include="{value}" /></ItemGroup></Project>')
                result = self.audit("--check-reviewed", review)
                self.assertEqual(result.returncode, 1, result.stdout)
                self.assertIn("libs/core/src/Core/Core.csproj -> host", result.stdout)
        review.write_text("libs/core/src/Core/Core.csproj -> host\n")
        self.assertEqual(self.audit("--check-reviewed", review).returncode, 0)
        (folder / "Other.csproj").write_text('<Project><ProjectReference Include="../Core/Core.csproj"/></Project>')
        self.assertEqual(self.audit("--check-reviewed", review).returncode, 0)

    def test_source_includes_review_linked_code_and_unknown_properties(self):
        self.package("host", "host")
        folder = self.package("core", "core") / "src/Core"
        folder.mkdir(parents=True)
        review = self.root / "review.txt"
        review.write_text("")
        project = folder / "Core.csproj"
        for kind, value, expected in (
            ("Compile", r"Local.cs; ..\..\..\host\src\**\*.cs", "host"),
            ("Compile", r"$(Libraries)\host\Shared.cs", "host"),
            ("Compile", "$(HostRoot)/Shared.cs", "host"),
            ("Compile", "$(MSBuildThisFileDirectory)../../../host/F.cs", "host"),
            ("Compile", r"C:\Shared\External.cs", "C:/Shared/External.cs"),
            ("Compile", "$(UnityCore)/Unknown.cs", "$(UnityCore)/Unknown.cs"),
            ("ProjectReference", "../$(Unknown)/../Hidden.csproj", "../$(Unknown)/../Hidden.csproj"),
            ("ProjectReference", "$(UnknownRoot)/../core/Other.csproj", "$(UnknownRoot)/../core/Other.csproj"),
            ("ProjectReference", "@(Shared)", "@(Shared)"),
            ("Compile", "%(Metadata)", "%(Metadata)"),
            ("Compile", "$(Libraries)/core/$(Other)/File.cs", "$(Libraries)/core/$(Other)/File.cs"),
        ):
            with self.subTest(kind=kind, value=value):
                project.write_text(f'<Project xmlns="http://schemas.microsoft.com/developer/msbuild/2003">'
                                   f'<ItemGroup><{kind} Include="{value}" /></ItemGroup></Project>')
                result = self.audit("--check-reviewed", review)
                self.assertEqual(result.returncode, 1, result.stdout)
                self.assertIn(f"libs/core/src/Core/Core.csproj -> {expected}", result.stdout)

    def test_local_source_includes_follow_the_declared_unity_core(self):
        self.package("host", "host")
        folder = self.package("core", "core") / "src/Core"
        folder.mkdir(parents=True)
        review = self.root / "review.txt"
        review.write_text("")
        project = folder / "Core.csproj"
        local = r"""<Project>
            <PropertyGroup><UnityCore>..\..\Packages\Core</UnityCore></PropertyGroup>
            <ItemGroup>
                <Compile Include="$(UnityCore)/**/*.cs;$(Libraries)/core/Shared.cs;$(CoreRoot)/File.cs" />
                <ProjectReference Include="$(MSBuildThisFileDirectory)..\Sibling\Sibling.csproj" />
                <Compile Include="$(MSBuildProjectDirectory)/Local.cs" />
            </ItemGroup>
        </Project>"""
        project.write_text(local)
        result = self.audit("--check-reviewed", review)
        self.assertEqual(result.returncode, 0, result.stdout)
        project.write_text(local.replace(r"..\..\Packages\Core", "../../../host/src"))
        result = self.audit("--check-reviewed", review)
        self.assertEqual(result.returncode, 1, result.stdout)
        self.assertIn("libs/core/src/Core/Core.csproj -> host", result.stdout)

    def test_source_assemblies_cannot_return_as_precompiled_references(self):
        package = self.package("engine", "engine")
        self.assembly(package, "Engine.Core")
        self.assembly(package / "Tests", "Engine.Tests", defineConstraints=["UNITY_INCLUDE_TESTS"],
                      precompiledReferences=["Needle.Inference.dll", "nunit.framework.dll"])
        self.assembly(self.root / "Assets", "Game", precompiledReferences=["Engine.Core.dll"])
        self.assembly(self.root / "Packages/bridge", "Bridge", precompiledReferences=["Gi.dll"])
        review = self.root / "review.txt"
        review.write_text("")
        for options in [(), ("--check-reviewed", review)]:
            result = self.audit(*options)
            self.assertEqual(result.returncode, 1, result.stdout)
            self.assertIn("Assets/Game.asmdef: reference Engine.Core", result.stdout)
            self.assertIn("Packages/bridge/Bridge.asmdef: reference Gi", result.stdout)
            self.assertIn("libs/engine/Tests/Engine.Tests.asmdef: reference Needle.Inference", result.stdout)
            self.assertNotIn("nunit.framework", result.stdout)

    def test_named_references_and_external_plugins_are_allowed(self):
        self.assembly(self.package("engine", "engine"), "SA.Animation")
        self.assembly(self.root / "Assets", "Game", references=["SA.Animation"],
                      precompiledReferences=["Newtonsoft.Json.dll", "Mono.Cecil.dll"])
        result = self.audit()
        self.assertEqual(result.returncode, 0, result.stdout)

    def test_disabled_roslyn_tools_are_allowed_in_both_unity_importer_layouts(self):
        package = self.package("timeline", "tl/unity/host")
        for name, platforms in {
            "Plain": "    Any:\n      enabled: 0\n    Editor:\n      enabled: 0\n",
            "Unity": "  - first:\n      Any:\n    second:\n      enabled: 0\n      settings: {}\n",
        }.items():
            dll = package / f"{name}.dll"
            dll.touch()
            dll.with_suffix(".dll.meta").write_text(
                "labels:\n- RoslynAnalyzer\nPluginImporter:\n  platformData:\n" + platforms)
        result = self.audit()
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertIn("2 compiler DLLs", result.stdout)

    def test_runtime_plugin_fails_even_without_a_precompiled_reference(self):
        package = self.package("animation", "sa/packages/animation")
        self.assembly(package, "Animation")
        plugin = package / "Runtime/Plugins/AutoLoaded.DLL"
        plugin.parent.mkdir(parents=True)
        plugin.touch()
        meta = plugin.with_suffix(".DLL.meta")
        review = self.root / "review.txt"
        review.write_text("")
        for labels, settings in (("- RoslynAnalyzer", "    Any:\n      enabled: 0\n    Standalone:\n      enabled: 1"),
                                 ("- Runtime", "    Any:\n      enabled: 0"),
                                 ("- RoslynAnalyzer", "    Any: {}")):
            with self.subTest(labels=labels, settings=settings):
                meta.write_text(f"labels:\n{labels}\nPluginImporter:\n  platformData:\n{settings}\n")
                result = self.audit("--check-reviewed", review)
                self.assertEqual(result.returncode, 1, result.stdout)
                self.assertIn("libs/sa/packages/animation/Runtime/Plugins/AutoLoaded.DLL", result.stdout)

    def test_git_ignored_stale_dll_is_found_only_in_imported_package_directories(self):
        package = self.package("animation", "sa/packages/animation")
        (package / ".gitignore").write_text("*.dll\n")
        for location in (package / "Samples~/Plugins", package / ".cache", package.parent / "elsewhere",
                         self.root / "Assets/Plugins", self.root / "Packages/third-party"):
            location.mkdir(parents=True)
            (location / "Unrelated.dll").touch()
        (package / ".Backup.dll").touch()
        result = self.audit()
        self.assertEqual(result.returncode, 0, result.stdout)
        generated = package / "Runtime/obj/old/SA.Motion.dll"
        generated.parent.mkdir(parents=True)
        generated.touch()
        result = self.audit()
        self.assertEqual(result.returncode, 1, result.stdout)
        self.assertIn("Runtime/obj/old/SA.Motion.dll", result.stdout)
        self.assertNotIn("Unrelated.dll", result.stdout)
        self.assertIn("1 unexpected DLL", result.stdout)

    def test_optional_needle_requires_the_source_version_and_bridge_assemblies(self):
        self.assertEqual(self.audit().returncode, 0)
        name = "com.needle.inference"
        package = self.package(name, "needle-cs")
        manifest = package / "package.json"
        for version in ("0.2.0", "0.2.1-preview.1", "invalid"):
            with self.subTest(version=version):
                manifest.write_text(json.dumps({"name": name, "version": version}))
                result = self.audit()
                self.assertEqual(result.returncode, 2, result.stdout)
                self.assertIn("0.2.1", result.stdout)
        manifest.write_text(json.dumps({"name": name, "version": "0.2.1"}))
        (package / "Needle.Inference.dll").touch()
        result = self.audit()
        self.assertEqual(result.returncode, 2, result.stdout)
        self.assertIn("Needle.Inference", result.stdout)
        (package / "Needle.Inference.dll").unlink()
        self.assembly(package / "Runtime/Inference", "Needle.Inference")
        result = self.audit()
        self.assertEqual(result.returncode, 2, result.stdout)
        self.assertIn("Needle.Unity", result.stdout)
        self.assembly(package / "Runtime", "Needle.Unity", references=["Needle.Inference"])
        result = self.audit()
        self.assertEqual(result.returncode, 0, result.stdout)

    def test_needle_requires_both_player_assemblies(self):
        name = "com.needle.inference"
        local = self.package(name, "needle-cs")
        embedded = self.root / "Packages" / name
        for package in (local, embedded):
            if package == embedded:
                self.local_packages.clear()
            runtime = package / "Runtime"
            package.mkdir(exist_ok=True)
            (package / "package.json").write_text(json.dumps({"name": name, "version": "0.2.1"}))
            for restricted in ({"Needle.Inference"}, {"Needle.Unity"}, {"Needle.Inference", "Needle.Unity"}, set()):
                with self.subTest(package=package, restricted=restricted):
                    for assembly, folder, references in (("Needle.Inference", runtime / "Inference", []),
                                                         ("Needle.Unity", runtime, ["Needle.Inference"])):
                        platforms = ["Editor"] if assembly in restricted else []
                        self.assembly(folder, assembly, references=references, includePlatforms=platforms)
                    result = self.audit()
                    self.assertEqual(result.returncode, 2 if restricted else 0, result.stdout)
                    if restricted:
                        self.assertIn("player", result.stdout)
                        self.assertTrue(any(assembly in result.stdout for assembly in restricted), result.stdout)

    def test_embedded_needle_cannot_hide_an_extra_runtime_plugin_beside_source(self):
        name = "com.needle.inference"
        embedded = self.root / "Packages" / name
        self.assembly(embedded / "Runtime", "Needle.Unity")
        self.assembly(embedded / "Runtime/Core", "Needle.Inference")
        (embedded / "package.json").write_text(json.dumps({"name": name, "version": "0.2.1"}))
        self.assertEqual(self.audit().returncode, 0)
        (embedded / "Runtime/Leftover.dll").touch()
        result = self.audit()
        self.assertEqual(result.returncode, 1, result.stdout)
        self.assertIn("Runtime/Leftover.dll", result.stdout)

    def test_flat_needle_package_passes_and_rejects_editor_only_assemblies(self):
        name = "com.needle.inference"
        package = self.package(name, "needle-cs")
        (package / "package.json").write_text(json.dumps({"name": name, "version": "0.2.1"}))
        for restricted in (set(), {"Needle.Inference"}, {"Needle.Unity"}):
            with self.subTest(restricted=restricted):
                for asm, refs in (("Needle.Inference", []), ("Needle.Unity", ["Needle.Inference"])):
                    platforms = ["Editor"] if asm in restricted else []
                    self.assembly(package / asm, asm, references=refs, includePlatforms=platforms)
                result = self.audit()
                self.assertEqual(result.returncode, 2 if restricted else 0, result.stdout)
                if restricted:
                    self.assertIn("player", result.stdout)
                    self.assertTrue(any(asm in result.stdout for asm in restricted), result.stdout)

    def test_nested_package_needs_a_matching_lock_and_library_pin(self):
        self.package("com.example", "family/unity/com.example", core="1")
        (self.root / "libs/family/.git").touch()
        self.manifest.write_text(json.dumps({"dependencies": self.local_packages}))
        audit = runpy.run_path(str(AUDIT))
        packages, missing = audit["project_packages"](self.root, self.local_packages)
        self.assertFalse(missing)
        lock = self.root / "Packages/packages-lock.json"
        entry = {"source": "local", "version": self.local_packages["com.example"], "dependencies": {"core": "1"}}
        lock.write_text(json.dumps({"dependencies": {"com.example": entry}}))
        modules = "submodule.libs/family.path libs/family\n"
        tree = "160000 commit " + "1" * 40 + "\tlibs/family\n"

        def check(pins):
            with patch("subprocess.check_output", side_effect=[modules, pins]):
                audit["check_layout"](self.root, packages, ["family"])

        check(tree)
        with self.assertRaisesRegex(ValueError, "Gitlinks"):
            check(tree + tree.replace("libs/family", "libs/obsolete"))
        entry["version"] = "file:../libs/obsolete/com.example"
        lock.write_text(json.dumps({"dependencies": {"com.example": entry}}))
        with self.assertRaisesRegex(ValueError, "manifest and lock"):
            check(tree)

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
