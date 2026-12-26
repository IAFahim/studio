#!/usr/bin/env python3
from pathlib import Path, PurePosixPath
import subprocess
import sys


ROOT = Path(__file__).resolve().parents[1]
DOCUMENTS = {'.adoc', '.asciidoc', '.doc', '.docx', '.htm', '.html', '.ipynb', '.markdown', '.md', '.mdown', '.mdx',
             '.odt', '.org', '.pdf', '.rst', '.rtf', '.textile', '.txt', '.wiki'}
NAMES = {'CHANGELOG', 'CONTRIBUTING', 'FAQ', 'GUIDE', 'HOWTO', 'INSTALL', 'MANUAL', 'NOTES', 'PLAN', 'README', 'TODO', 'TUTORIAL'}
ALLOWED = {
    'README.md': 'the documentation',
    'AGENTS.md': 'the rules for agents',
    'ProjectSettings/ProjectVersion.txt': 'Unity writes it to record its version',
    'eng/unity-package-review.txt': 'the package check reads it',
}


def extra_documents(paths):
    extra = []
    for path in paths:
        file = PurePosixPath(path)
        document = file.suffix.lower() in DOCUMENTS or not file.suffix and file.name.upper() in NAMES
        if document and path not in ALLOWED and 'Samples~' not in file.parts[:-1]:
            extra.append(path)
    return sorted(extra)


def studio_files(root):
    listed = subprocess.run(['git', '-C', str(root), 'ls-files', '-z', '--cached', '--others', '--exclude-standard'],
                            capture_output=True, check=True).stdout.decode('utf-8')
    return sorted({path for path in listed.split('\0') if path and (root / path).exists()})


def main():
    root = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else ROOT
    if extra := extra_documents(studio_files(root)):
        print('!   Studio keeps all its documentation in README.md. These files are extra:')
        for path in extra:
            print(f'      {path}')
        print('    Move what they say into README.md, fold the long parts with <details>, then delete them.')
        return 1
    print('ok  README.md is the only documentation')
    return 0


if __name__ == '__main__':
    sys.exit(main())
