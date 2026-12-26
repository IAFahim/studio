import json
import os
import stat
import subprocess
import sys
from pathlib import Path

DEFAULT_ASSEMBLIES = ("Assembly-CSharp", "Assembly-CSharp-Editor")
IDE_SUFFIXES = (".gen.csproj", ".Analyzers.gen.props")


def regular_file(path):
    try:
        info = path.lstat()
    except FileNotFoundError:
        return False
    attributes = getattr(info, "st_file_attributes", 0)
    return stat.S_ISREG(info.st_mode) and not (attributes & stat.FILE_ATTRIBUTE_REPARSE_POINT)


def generated_paths():
    tracked = subprocess.check_output([
        "git", "ls-files", "--stage", "-z", "--", "*.asmdef",
        "ProjectSettings/ProjectVersion.txt", "*/ProjectSettings/ProjectVersion.txt",
    ])
    expected = set()
    for entry in tracked.split(b"\0"):
        if not entry:
            continue
        metadata, filename = entry.split(b"\t", 1)
        mode, _, stage = metadata.split()
        path = Path(os.fsdecode(filename))
        if mode not in (b"100644", b"100755") or stage != b"0" or not regular_file(path):
            continue
        if path.name == "ProjectVersion.txt" and path.parent.name == "ProjectSettings":
            folder = path.parent.parent / "Assets"
            names = DEFAULT_ASSEMBLIES
        elif path.suffix == ".asmdef":
            try:
                definition = json.loads(path.read_text(encoding="utf-8-sig"))
            except ValueError:
                continue
            name = definition.get("name") if isinstance(definition, dict) else None
            if not isinstance(name, str) or not name or name in DEFAULT_ASSEMBLIES:
                continue
            if any(char in name for char in "/\\\0\r\n"):
                continue
            folder = path.parent
            names = (name,)
        else:
            continue
        for name in names:
            for suffix in IDE_SUFFIXES:
                expected.add((folder / (name + suffix)).as_posix())
    return expected


def edit_count():
    changes = subprocess.check_output([
        "git", "status", "--porcelain=v1", "-z", "--untracked-files=all", "--ignore-submodules=none",
    ])
    entries = iter(changes.split(b"\0"))
    expected = None
    count = 0
    for entry in entries:
        if not entry:
            continue
        if b"R" in entry[:2] or b"C" in entry[:2]:
            next(entries)
        if entry.startswith(b"?? "):
            path = Path(os.fsdecode(entry[3:]))
            if path.name.endswith(IDE_SUFFIXES) and regular_file(path):
                if expected is None:
                    expected = generated_paths()
                if path.as_posix() in expected:
                    continue
        count += 1
    return count


if __name__ == "__main__":
    os.chdir(sys.argv[1])
    print(edit_count())
