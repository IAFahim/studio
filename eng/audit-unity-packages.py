import argparse
import json
import os
import re
from collections import defaultdict
from dataclasses import dataclass
from pathlib import Path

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


def project_packages(project):
    manifest = read_json(project / "Packages/manifest.json")
    packages = {}
    missing = []
    for name, reference in manifest["dependencies"].items():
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
    return packages, missing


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
        yield from (Path(current) / name for name in sorted(files))


def index_assemblies(packages):
    assemblies, references, owners = {}, {}, {}
    sources, redirects = [], []
    for package, metadata in packages.items():
        for path in package_files(metadata.path):
            suffix = path.suffix.lower()
            if suffix == ".cs":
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
        owners[path.parent] = lookup(references, read_json(path)["reference"])
    return assemblies, references, owners, sources


def lookup(references, name):
    return references.get(name.lower() if name.lower().startswith("guid:") else name)


def audit_edges(project, packages, assemblies, references, conditions):
    guarded = {name: guarded_packages(assembly, packages) for name, assembly in assemblies.items()}
    required = {name: package_closure(packages, name) for name in packages}
    issues, counts, declared, reviews = [], defaultdict(int), set(), set()
    for name, assembly in assemblies.items():
        provided = required[assembly.package] | guarded[name]
        unavailable = defaultdict(list)
        for reference in assembly.data.get("references", []):
            target = lookup(references, reference)
            if not target:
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


def audit_sources(project, owners, sources):
    issues, reviews = [], set()
    conditions = defaultdict(set)
    for path in sources:
        owner = next((owners[parent] for parent in path.parents if parent in owners), None)
        if not owner:
            continue
        text = path.read_text(encoding="utf-8-sig")
        code = NON_CODE.sub(lambda match: "".join("\n" if char == "\n" else " " for char in match[0]), text)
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


def check_review(project, path, packages, declared, conditional, managed):
    checked = {line.strip() for line in path.read_text(encoding="utf-8").splitlines()
               if line.strip() and not line.lstrip().startswith("#")}
    observed = {f"{source} -> {target}" for source, target in declared} | conditional | managed
    unreviewed = sorted(observed - checked)
    for finding in unreviewed:
        print(f"New package or ECS boundary: {finding}")
    for entry in sorted(checked - observed):
        print(f"No longer observed: {entry}")
    manifest = read_json(project / "Packages/manifest.json")
    excluded = sorted(set(packages) - set(manifest.get("testables", [])))
    for name in excluded:
        print(f"Add the local package to testables: {name}")
    return bool(unreviewed or excluded)


def main():
    parser = argparse.ArgumentParser(
        description="Audit local Unity package references and managed runtime ECS declarations offline.",
        epilog="The audit resolves manifest packages under libs, checks version defines for package presence, and inspects direct class bases in runtime assemblies.",
    )
    parser.add_argument("project", type=Path, nargs="?", default=Path(__file__).resolve().parents[1])
    parser.add_argument("--check-reviewed", type=Path, metavar="FILE",
                        help="Fail on missing testables, unguarded dependencies or new boundaries beyond FILE.")
    args = parser.parse_args()
    project = args.project.resolve()
    try:
        packages, missing = project_packages(project)
        assemblies, references, owners, sources = index_assemblies(packages)
        managed, conditions, managed_keys = audit_sources(project, owners, sources)
        dependencies, counts, declared, conditional = audit_edges(project, packages, assemblies, references, conditions)
        if args.check_reviewed:
            changed = check_review(project, args.check_reviewed, packages, declared, conditional, managed_keys)
    except (KeyError, OSError, ValueError) as error:
        print(f"Audit incomplete: {error}")
        return 2
    for detail in missing:
        print(f"Audit incomplete: {detail}")
    for source, target in sorted(declared):
        print(f"Declared integration: {source} -> {target}")
    for finding in sorted(dependencies + managed):
        print(finding)
    print(f"{len(packages)} local packages, {len(assemblies)} assemblies, "
          f"{counts['declared']} declared and {counts['guarded']} guarded cross-package references, "
          f"{counts['conditional']} conditional source reviews, "
          f"{len(dependencies) - counts['conditional']} dependency and {len(managed)} managed ECS findings")
    if missing:
        return 2
    if args.check_reviewed:
        return int(changed or len(dependencies) != counts["conditional"])
    return int(bool(dependencies or managed))


if __name__ == "__main__":
    raise SystemExit(main())
