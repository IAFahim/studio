from pathlib import Path
import runpy
import subprocess
import sys
import tempfile
import unittest


ROOT = Path(__file__).resolve().parents[2]
SCRIPT = ROOT / 'eng/check-docs.py'
DOCS = runpy.run_path(str(SCRIPT))


class DocsTests(unittest.TestCase):
    def check(self, root):
        return subprocess.run([sys.executable, str(SCRIPT), str(root)], capture_output=True, text=True)

    def repository(self, *paths):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        root = Path(folder.name)
        subprocess.run(['git', 'init', '-q', str(root)], check=True)
        for path in ('README.md', *paths):
            file = root / path
            file.parent.mkdir(parents=True, exist_ok=True)
            file.write_text('text\n', encoding='utf-8')
        return root

    def test_studio_has_one_readme(self):
        result = self.check(ROOT)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)

    def test_a_new_document_fails_and_is_named(self):
        for path in ('docs/export-guide.md', 'Packages/com.example/README.md', 'eng/tool/README', 'notes.TXT',
                     'Assets/Studio/Designer Guide.md', 'docs/manual.pdf', '.github/CONTRIBUTING.md'):
            with self.subTest(path=path):
                result = self.check(self.repository(path))
                self.assertEqual(result.returncode, 1)
                self.assertIn(path, result.stdout)

    def test_a_deleted_document_no_longer_fails(self):
        root = self.repository('docs/old.md')
        subprocess.run(['git', '-C', str(root), 'add', '.'], check=True)
        (root / 'docs/old.md').unlink()
        self.assertEqual(self.check(root).returncode, 0)

    def test_code_pictures_samples_and_ignored_files_pass(self):
        root = self.repository('Assets/Studio/Lab.cs', 'docs/images/lab.png', 'eng/pack.json', 'LICENSE',
                               'Packages/com.example/Samples~/Lab/README.md', 'Library/notes.md')
        (root / '.gitignore').write_text('Library/\n', encoding='utf-8')
        result = self.check(root)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)

    def test_every_exception_is_still_needed(self):
        for path in DOCS['ALLOWED']:
            self.assertTrue((ROOT / path).is_file(), path)


if __name__ == '__main__':
    unittest.main()
