import argparse
import json
import os
import re
import subprocess
import xml.etree.ElementTree as ET
from collections import defaultdict
from dataclasses import dataclass
from pathlib import Path

NEEDLE = "com.needle.inference"
TOOLKIT = "com.iafahim.studio.editor"
AUTHORING = "Studio.Authoring.Editor"
GUID = re.compile(r"^guid:\s*([0-9a-f]+)\s*$", re.MULTILINE | re.IGNORECASE)
NON_CODE = re.compile(r'//[^\n]*|/\*.*?\*/|@"(?:""|[^"])*"|"(?:\\.|[^"\\])*"', re.DOTALL)
CLASS = re.compile(r"\bclass\s+(\w+)(?:\s*<[^{}:]*?>)?\s*:\s*([^{};]+)")
MANAGED = {"SystemBase", "ComponentSystem", "JobComponentSystem", "IComponentData", "ICleanupComponentData", "ISharedComponentData"}


@dataclass
class Package:
    path: Path
    library: str
    requires: set


@dataclass
class Assembly:
    path: Path
    package: str
    data: dict

    @property
    def runtime(self):
        return (
            self.data.get("includePlatforms") != ["Editor"]
            and "UNITY_INCLUDE_TESTS" not in self.data.get("defineConstraints", [])
            and "TestAssemblies" not in self.data.get("optionalUnityReferences", [])
        )


def read_json(path):
    try:
        return json.loads(path.read_text(encoding="utf-8-sig"))
    except (OSError, ValueError) as error:
        raise ValueError(f"{path}: {error}") from error


def check_optional_needle(project, dependencies):
    name = NEEDLE
    path = project / "Packages" / name
    if not path.is_dir():
        if name not in dependencies:
            return
        reference = dependencies[name]
        if not reference.startswith("file:"):
            raise ValueError(f"{name}: use a local source package so the offline audit can verify it")
        path = project / "Packages" / reference[5:]
    metadata = read_json(path / "package.json")
    if metadata.get("name") != name:
        raise ValueError(f"{path}: expected {name}")
    version = metadata.get("version", "")
    match = re.fullmatch(r"(\d+\.\d+\.\d+)(-[\w.-]+)?(?:\+[\w.-]+)?", str(version))
    release = tuple(map(int, match[1].split("."))) if match else ()
    if release < (0, 2, 1) or (release == (0, 2, 1) and match[2]):
        raise ValueError(f"{name}: Bond requires 0.2.1 or later, found {version}")
    runtime = path / "Runtime"
    required = {"Needle.Inference", "Needle.Unity"}
    found = set()
    for file in package_files(runtime):
        if file.suffix.lower() != ".asmdef":
            continue
        data = read_json(file)
        assembly = data["name"]
        if assembly in required:
            if not Assembly(file, name, data).runtime:
                raise ValueError(f"{name}: {assembly} must be available to the player at {file}")
            found.add(assembly)
    for assembly in sorted(required - found):
        raise ValueError(f"{name}: missing {assembly} source assembly under {runtime}")
    return Path(os.path.abspath(path))


def project_packages(project, dependencies):
    packages = {}
    missing = []
    for name, reference in dependencies.items():
        if not reference.startswith("file:"):
            continue
        path = Path(os.path.abspath(project / "Packages" / reference[5:]))
        if project / "libs" not in path.parents:
            continue
        if not (path / "package.json").is_file():
            missing.append(f"{name}: package.json is missing at {path.relative_to(project)}")
            continue
        metadata = read_json(path / "package.json")
        if metadata.get("name") != name:
            missing.append(f"{name}: found {metadata.get('name')} at {path.relative_to(project)}")
            continue
        packages[name] = Package(path, path.relative_to(project / "libs").parts[0], set(metadata.get("dependencies", {})))
    for file in sorted((project / "Packages").glob("*/package.json")):
        metadata = read_json(file)
        name = metadata["name"]
        if name in packages and packages[name].path != file.parent:
            raise ValueError(f"{file}: embedded package shadows {packages[name].path}")
        packages[name] = Package(file.parent, "studio", set(metadata.get("dependencies", {})))
    return packages, missing


def check_layout(project, packages, libraries):
    def git(*args):
        return subprocess.check_output(["git", *args], cwd=project, text=True).splitlines()

    roots = {f"libs/{name}" for name in libraries}
    modules = set(git("config", "-f", ".gitmodules", "--get-regexp", r"^submodule\..*\.path$"))
    expected = {f"submodule.{path}.path {path}" for path in roots}
    if modules != expected:
        raise ValueError(f".gitmodules differs from Studio's library list: {sorted(modules ^ expected)}")
    pins = {entry.split("\t", 1)[1] for entry in git("ls-tree", "-r", "HEAD", "--", "libs")
            if entry.startswith("160000 ")}
    if pins != roots:
        raise ValueError(f"Gitlinks differ from Studio's library list: {sorted(pins ^ roots)}")
    for root in sorted(roots):
        if not (project / root / ".git").exists():
            raise ValueError(f"Missing checkout at {root}. Run ./s i.")

    versions = read_json(project / "Packages/packages-lock.json")["dependencies"]
    locked = {name: item["version"] for name, item in versions.items() if item.get("source") == "local"}
    manifest = read_json(project / "Packages/manifest.json")["dependencies"]
    local = {name: value for name, value in manifest.items() if value.startswith("file:")}
    if local != locked:
        raise ValueError(f"Local paths differ in manifest and lock: {sorted(local.items() ^ locked.items())}")
    for name, package in packages.items():
        if package.library == "studio":
            entry = versions.get(name, {})
            metadata = read_json(package.path / "package.json")
            if entry.get("source") != "embedded" or entry.get("dependencies", {}) != metadata.get("dependencies", {}):
                raise ValueError(f"{name}: embedded package differs from lock")
    for name, reference in local.items():
        package = packages.get(name)
        if not package or f"libs/{package.library}" not in roots:
            raise ValueError(f"{name}: expected a package inside a pinned library, got {reference}")
        if reference != "file:../" + package.path.relative_to(project).as_posix():
            raise ValueError(f"{name}: use a direct path to {package.path.relative_to(project)}")
        if versions[name].get("dependencies", {}) != read_json(package.path / "package.json").get("dependencies", {}):
            raise ValueError(f"{name}: locked dependencies differ from package.json")


def package_closure(packages, name):
    needed = {name}
    pending = [name]
    while pending:
        package = packages.get(pending.pop())
        new = package.requires - needed if package else set()
        pending.extend(new)
        needed.update(new)
    return needed


def guarded_packages(assembly, packages):
    definitions = defaultdict(list)
    for rule in assembly.data.get("versionDefines", []):
        definitions[rule["define"]].append(package_closure(packages, rule["name"]))
    guarded = set()
    for clause in assembly.data.get("defineConstraints", []):
        alternatives = [
            providers
            for symbol in clause.split("||")
            for providers in definitions.get(symbol.strip(), [set()])
        ]
        guarded.update(set.intersection(*alternatives))
    return guarded


def package_files(path):
    for current, directories, files in os.walk(path):
        directories[:] = sorted(name for name in directories if not name.startswith(".") and not name.endswith("~"))
        yield from (Path(current) / name for name in sorted(files) if not name.startswith("."))


def compiler_only(path):
    meta = path.with_suffix(path.suffix + ".meta")
    if not meta.is_file():
        return False
    text = meta.read_text(encoding="utf-8-sig") + "\n"
    labels = re.search(r"^labels:[ \t]*\n((?: *- .*\n)+)", text, re.MULTILINE)
    if not labels or "- RoslynAnalyzer" not in {line.strip() for line in labels[1].splitlines()}:
        return False
    importer = re.search(r"^PluginImporter:\n((?: .*\n)+)", text, re.MULTILINE)
    if not importer:
        return False
    platforms = re.search(r"^  platformData:\n((?:(?:    |  - ).*\n)+)", importer[1], re.MULTILINE)
    if not platforms:
        return False
    enabled = re.findall(r"^ +enabled: *(.*)$", platforms[1], re.MULTILINE)
    return bool(enabled) and all(value.strip() == "0" for value in enabled)


def index_assemblies(packages):
    assemblies, references, owners = {}, {}, {}
    sources, redirects, plugins = [], [], []
    for package, metadata in packages.items():
        for path in package_files(metadata.path):
            suffix = path.suffix.lower()
            if suffix == ".dll":
                plugins.append(path)
            elif suffix == ".cs":
                sources.append(path)
            elif suffix == ".asmref":
                redirects.append(path)
            elif suffix == ".asmdef":
                data = read_json(path)
                name = data["name"]
                if name in assemblies:
                    raise ValueError(f"{path}: assembly {name} is also declared at {assemblies[name].path}")
                assembly = Assembly(path, package, data)
                assemblies[name] = assembly
                references[name] = assembly
                owners[path.parent] = assembly
                meta = path.with_suffix(".asmdef.meta")
                if meta.is_file():
                    match = GUID.search(meta.read_text(encoding="utf-8-sig"))
                    if match:
                        references[f"guid:{match[1].lower()}"] = assembly
    for path in redirects:
        owner = lookup(references, read_json(path)["reference"])
        if owner and owner.package == TOOLKIT and packages[owner.package].path not in path.parents:
            raise ValueError(f"{path}: cannot add library sources to {AUTHORING}")
        owners[path.parent] = owner
    return assemblies, references, owners, sources, plugins


def lookup(references, name):
    return references.get(name.lower() if name.lower().startswith("guid:") else name)


def assembly_name(target, reference):
    return target.data["name"] if target else reference


def audit_precompiled_references(project, assemblies):
    source_names = set(assemblies) | {
        "Gi", "Needle.Inference", "SA.Animation", "SA.Animation.Content", "SA.Humanoid", "SA.Motion", "SA.Shape"
    }
    consumers = {assembly.path: assembly.data for assembly in assemblies.values()}
    for root in (project / "Assets", project / "Packages"):
        for path in package_files(root):
            if path.suffix.lower() == ".asmdef":
                data = read_json(path)
                source_names.add(data["name"])
                consumers[path] = data
    replacements = {f"{name}.dll".lower(): name for name in source_names}
    issues = []
    for path, data in consumers.items():
        for dll in data.get("precompiledReferences", []):
            name = replacements.get(dll.lower())
            if name:
                issues.append(f"{path.relative_to(project).as_posix()}: reference {name} in references "
                              f"instead of {dll} in precompiledReferences")
    return issues


def valid_adapter(assembly, packages, references):
    data = assembly.data
    guards = [rule for rule in data.get("versionDefines", []) if rule["define"] == "STUDIO_AUTHORING"]
    expected = {"name": TOOLKIT, "expression": "0.1.0", "define": "STUDIO_AUTHORING"}
    peers = [lookup(references, ref) for ref in data["references"]]
    local_editor = next((peer for peer in peers if peer and peer != assembly and peer.package == assembly.package
                         and peer.data.get("includePlatforms") == ["Editor"]), None)
    if local_editor is None:
        return False
    editor_name = local_editor.data["name"]
    name = data["name"]
    flat_name = name.endswith(".Studio.Editor") or (editor_name.endswith(".Editor") and name == editor_name + ".Studio")
    isolated = (packages[assembly.package].path / "Editor/Studio" in assembly.path.parents
                or (assembly.path.parent == packages[assembly.package].path / name and flat_name))
    return (len(peers) == 2 and isolated
            and data.get("includePlatforms") == ["Editor"] and data.get("autoReferenced") is False
            and guards == [expected] and "STUDIO_AUTHORING" in data.get("defineConstraints", []))


def audit_edges(project, packages, assemblies, references, conditions):
    guarded = {name: guarded_packages(assembly, packages) for name, assembly in assemblies.items()}
    required = {name: package_closure(packages, name) for name in packages}
    issues, counts, declared, reviews = [], defaultdict(int), set(), set()
    for source, package in packages.items():
        if source == TOOLKIT and package.requires:
            issues.append(f"{source}: the Studio toolkit must have no package dependencies")
        if TOOLKIT in package.requires:
            issues.append(f"{source}: keep {TOOLKIT} optional, remove it from dependencies")
        for target in package.requires.intersection(packages):
            if package.library != packages[target].library:
                declared.add((source, target))
    for name, assembly in assemblies.items():
        library = packages[assembly.package].library
        if name == AUTHORING and assembly.package != TOOLKIT:
            issues.append(f"{name}: only {TOOLKIT} can supply this assembly")
        if assembly.package == TOOLKIT:
            if assembly.data.get("includePlatforms") != ["Editor"] or assembly.data.get("autoReferenced") is not False:
                issues.append(f"{name}: the Studio toolkit must be Editor-only with autoReferenced false")
        provided = required[assembly.package] | guarded[name]
        unavailable = defaultdict(list)
        for reference in assembly.data.get("references", []):
            target = lookup(references, reference)
            target_name = assembly_name(target, reference)
            if assembly.package == TOOLKIT:
                if not (target and target.package == TOOLKIT) and target_name not in {"UnityEditor.TestRunner", "UnityEngine.TestRunner"}:
                    issues.append(f"{name}: the Studio toolkit must stay independent of {reference}")
            elif target_name == AUTHORING:
                if not valid_adapter(assembly, packages, references):
                    issues.append(f"{assembly.path.relative_to(project)}: {AUTHORING} requires an isolated *.Studio.Editor, "
                                  f"matching local *.Editor.Studio or legacy Editor/Studio adapter, "
                                  f"local Editor reference, autoReferenced false and STUDIO_AUTHORING "
                                  f"constrained by {TOOLKIT} 0.1.0")
            elif target_name.startswith("Studio.") or (target and target.package == TOOLKIT):
                issues.append(f"{name}: unexpected Studio host reference to {target_name}")
            if not target:
                if reference in {"Needle.Inference", "Needle.Unity"}:
                    if NEEDLE in provided:
                        reviews.add(f"optional {assembly.package} -> {NEEDLE}")
                    else:
                        unavailable[NEEDLE].append(reference)
                continue
            needed = {target.package} | guarded[target.data["name"]]
            gaps = needed - provided
            roots = {package for package in gaps if not any(package in required.get(other, ()) for other in gaps - {package})}
            for package in roots or gaps:
                unavailable[package].append(target.data["name"])
            if needed <= provided and target.package != assembly.package:
                if needed <= required[assembly.package]:
                    counts["declared"] += 1
                    if packages[assembly.package].library != packages[target.package].library:
                        declared.add((assembly.package, target.package))
                else:
                    counts["guarded"] += 1
                    if library != packages[target.package].library and target.package != TOOLKIT:
                        reviews.add(f"optional {assembly.package} -> {target.package}")
        for package, targets in sorted(unavailable.items()):
            path = assembly.path.relative_to(project)
            via = ", ".join(sorted(set(targets)))
            candidates = {rule["define"] for rule in assembly.data.get("versionDefines", [])
                          if rule["name"] == package}
            symbols = sorted(candidates.intersection(conditions[name]))
            if symbols:
                counts["conditional"] += 1
                reviews.add(f"{name} -> {package} ({', '.join(symbols)}) through {via}")
                issues.append(f"{path}: review {name} with and without {package}. "
                              f"Source uses {', '.join(symbols)} for conditional compilation. Check all uses of {via}.")
            else:
                issues.append(f"{path}: {name} needs {package} through {via} without a declared dependency or assembly constraint")
    return issues, counts, declared, reviews


def audit_sources(project, owners, sources, references):
    issues, reviews = [], set()
    conditions = defaultdict(set)
    for path in sources:
        owner = next((owners[parent] for parent in path.parents if parent in owners), None)
        text = path.read_text(encoding="utf-8-sig")
        code = NON_CODE.sub(lambda match: "".join("\n" if char == "\n" else " " for char in match[0]), text)
        if re.search(r"\bStudio\s*\.\s*Authoring\b", code) and (not owner or owner.package != TOOLKIT):
            refs = owner.data.get("references", []) if owner else []
            if not any(assembly_name(lookup(references, ref), ref) == AUTHORING for ref in refs):
                issues.append(f"{path.relative_to(project)}: Studio.Authoring requires an explicit {AUTHORING} adapter reference")
        if not owner:
            continue
        for expression in re.findall(r"^\s*#\s*(?:if|elif)\s+([^\n]+)", code, re.MULTILINE):
            conditions[owner.data["name"]].update(re.findall(r"\b[A-Za-z_]\w*\b", expression))
        if not owner.runtime:
            continue
        for match in CLASS.finditer(code):
            bases = re.split(r"\bwhere\b", match[2], maxsplit=1)[0]
            matched = MANAGED.intersection(base.strip().rsplit(".", 1)[-1] for base in bases.split(","))
            if matched:
                reviews.add(f"{owner.data['name']} / {match[1]} : {', '.join(sorted(matched))}")
                line = code.count("\n", 0, match.start()) + 1
                issues.append(f"{path.relative_to(project)}:{line}: {match[1]} declares managed ECS base {', '.join(sorted(matched))} in {owner.data['name']}")
    return issues, conditions, reviews


def source_targets(path, libs, root):
    tree = ET.parse(path)
    cores = tree.findall("./{*}PropertyGroup/{*}UnityCore")
    for item in tree.iter():
        if item.tag.rsplit("}", 1)[-1] not in {"ProjectReference", "Compile"}:
            continue
        for entry in item.get("Include", "").split(";"):
            include = entry.strip().replace("\\", "/")
            if not include:
                continue
            value = include
            if len(cores) == 1 and cores[0].text:
                value = value.replace("$(UnityCore)", cores[0].text.strip().replace("\\", "/"))
            value = value.replace("$(MSBuildThisFileDirectory)", str(path.parent) + "/")
            value = value.replace("$(MSBuildProjectDirectory)", str(path.parent))
            value = value.replace("$(Libraries)", str(libs))
            match = re.match(r"^\$\(([\w.-]+?)_?Root\)(?=/|$)", value, flags=re.I)
            if match:
                library = libs / match[1].lower()
                if library.is_dir():
                    value = str(library) + value[match.end():]
            if re.search(r"[$@%]\(", value) or (os.name != "nt" and re.match(r"^[A-Za-z]:", value)):
                yield include
                continue
            target = Path(os.path.abspath(path.parent / value))
            if root not in target.parents:
                yield target.relative_to(libs).parts[0] if libs in target.parents else include


def source_integrations(project):
    libs = project / "libs"
    for path in sorted(libs.glob("*/src/**/*.csproj")):
        root = libs / path.relative_to(libs).parts[0]
        if {"obj", "bin"}.intersection(path.relative_to(root).parts):
            continue
        targets = sorted(set(source_targets(path, libs, root)))
        if targets:
            yield f"{path.relative_to(project).as_posix()} -> {', '.join(targets)}"


def check_review(project, path, packages, declared, conditional, managed):
    checked = {line.strip() for line in path.read_text(encoding="utf-8").splitlines()
               if line.strip() and not line.lstrip().startswith("#")}
    observed = {f"{source} -> {target}" for source, target in declared} | conditional | managed
    observed.update(source_integrations(project))
    unreviewed = sorted(observed - checked)
    for finding in unreviewed:
        print(f"New package or ECS boundary: {finding}")
    for entry in sorted(checked - observed):
        print(f"No longer observed: {entry}")
    manifest = read_json(project / "Packages/manifest.json")
    excluded = sorted(set(packages) - {TOOLKIT} - set(manifest.get("testables", [])))
    for name in excluded:
        print(f"Add the local package to testables: {name}")
    return bool(unreviewed or excluded)


def main():
    parser = argparse.ArgumentParser(
        description="Audit local Unity package references, DLL imports and managed runtime ECS declarations offline.",
        epilog="The audit resolves manifest packages under libs, checks version defines for package presence, and inspects direct class bases in runtime assemblies.",
    )
    parser.add_argument("project", type=Path, nargs="?", default=Path(__file__).resolve().parents[1])
    parser.add_argument("--check-reviewed", type=Path, metavar="FILE",
                        help="Fail on missing testables, unguarded dependencies or new boundaries beyond FILE.")
    parser.add_argument("--libraries", nargs="+", help="Check Git and the lock file against these library folders.")
    args = parser.parse_args()
    project = args.project.resolve()
    try:
        manifest = read_json(project / "Packages/manifest.json")
        needle = check_optional_needle(project, manifest["dependencies"])
        packages, missing = project_packages(project, manifest["dependencies"])
        if args.libraries:
            if missing:
                raise ValueError("\n".join(missing))
            check_layout(project, packages, args.libraries)
        assemblies, references, owners, sources, plugins = index_assemblies(packages)
        if needle and all(package.path != needle for package in packages.values()):
            plugins.extend(path for path in package_files(needle) if path.suffix.lower() == ".dll")
        unexpected = [path for path in plugins if not compiler_only(path)]
        obsolete = audit_precompiled_references(project, assemblies)
        managed, conditions, managed_keys = audit_sources(project, owners, sources, references)
        dependencies, counts, declared, conditional = audit_edges(project, packages, assemblies, references, conditions)
        if args.check_reviewed:
            changed = check_review(project, args.check_reviewed, packages, declared, conditional, managed_keys)
    except (KeyError, OSError, ValueError, ET.ParseError, subprocess.CalledProcessError) as error:
        print(f"Audit incomplete: {error}")
        return 2
    for detail in missing:
        print(f"Audit incomplete: {detail}")
    for source, target in sorted(declared):
        print(f"Declared integration: {source} -> {target}")
    for path in sorted(unexpected):
        print(f"{os.path.relpath(path, project)}: unexpected DLL in a local package. "
              "Check for stale build output. Compiler tools need the RoslynAnalyzer label and all platforms disabled.")
    for finding in sorted(dependencies + managed + obsolete):
        print(finding)
    print(f"{len(packages)} local packages, {len(assemblies)} assemblies, "
          f"{counts['declared']} declared and {counts['guarded']} guarded cross-package references, "
          f"{counts['conditional']} conditional source reviews, "
          f"{len(dependencies) - counts['conditional']} dependency and {len(managed)} managed ECS findings, "
          f"{len(obsolete)} obsolete DLL references, {len(unexpected)} unexpected DLLs, "
          f"{len(plugins) - len(unexpected)} compiler DLLs")
    if missing:
        return 2
    if obsolete or unexpected:
        return 1
    if args.check_reviewed:
        return int(changed or len(dependencies) != counts["conditional"])
    return int(bool(dependencies or managed))


if __name__ == "__main__":
    raise SystemExit(main())
