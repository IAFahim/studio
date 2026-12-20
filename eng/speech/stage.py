import argparse
import hashlib
import json
from pathlib import Path
import shutil
import subprocess

PIN = "6fcb193a9bcffb734d4c2d0a4907dc0e3244f572"
HERE = Path(__file__).resolve().parent


def stage_voice_files(lock, ref, destination):
    rows = [line.split() for line in lock.read_text().splitlines() if line.startswith("file ")]
    assets = [(digest, int(size), relative) for _, digest, size, family, _, relative in rows
              if family in ("chotu", "misaki")]
    if len(assets) != 15:
        raise ValueError(f"Expected 15 pinned Chotu/Misaki assets, found {len(assets)}.")
    for digest, size, relative in assets:
        path = ref / relative
        if not path.is_file() or path.stat().st_size != size or hashlib.sha256(path.read_bytes()).hexdigest() != digest:
            raise ValueError(f"Missing or mismatched asset: {path}")
    for _, _, relative in assets:
        target = destination / relative
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(ref / relative, target)


def stage(checkout, scratch, ref):
    if (checkout / ".git").exists():
        head = subprocess.check_output(["git", "-C", str(checkout), "rev-parse", "HEAD"], text=True).strip()
        if head != PIN:
            raise ValueError(f"Expected Needle {PIN}, found {head}.")
    source = checkout / "unity"
    package = source / "com.needle.inference"
    manifest = json.loads((package / "package.json").read_text())
    speak = next(sample for sample in manifest["samples"] if sample["displayName"] == "Speak")
    sample_path = package / speak["path"]
    for path in (sample_path / "SpeakPanel.cs", sample_path / "Editor/SpeakSetup.cs", package / "Runtime/Speech/NeedleSpeaker.cs"):
        if not path.is_file():
            raise ValueError(f"The merged Speak file is missing: {path}")
    scratch.mkdir(parents=True, exist_ok=False)
    project = scratch / "unity/NeedleDemo"
    for folder in ("Assets", "Packages", "ProjectSettings"):
        shutil.copytree(source / "NeedleDemo" / folder, project / folder,
                        ignore=shutil.ignore_patterns("StreamingAssets", "StreamingAssets.meta", "*.cact", "*.cact.meta"))
    shutil.copytree(package, project.parent / package.name)
    destination = project / "Assets/Samples" / manifest["displayName"] / manifest["version"] / "Speak"
    shutil.copytree(sample_path, destination)
    stage_voice_files(checkout / "tools/ref.lock", ref, project / "Assets/StreamingAssets")
    helpers = project / "Assets/Editor"
    helpers.mkdir(parents=True, exist_ok=True)
    shutil.copy2(HERE / "NeedleSpeakCapture.cs", helpers / "NeedleSpeakCapture.cs")
    print(project)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("checkout", type=Path)
    parser.add_argument("scratch", type=Path)
    parser.add_argument("--ref", type=Path)
    args = parser.parse_args()
    checkout = args.checkout.resolve()
    stage(checkout, args.scratch.resolve(), (args.ref or checkout / "ref").resolve())


if __name__ == "__main__":
    main()
