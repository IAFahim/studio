from html.parser import HTMLParser
from pathlib import Path
import runpy
import shutil
import tempfile
import unittest


ROOT = Path(__file__).resolve().parents[2]
GUIDE = runpy.run_path(str(ROOT / 'eng/guide/build-guide.py'))


class Reader(HTMLParser):
    def __init__(self):
        super().__init__()
        self.ids = []
        self.targets = set()
        self.images = []

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if 'id' in attrs:
            self.ids.append(attrs['id'])
        if tag == 'a' and attrs['href'].startswith('#'):
            self.targets.add(attrs['href'][1:])
        if tag == 'img':
            self.images.append(attrs['src'])


class GuideTests(unittest.TestCase):
    def build(self, source):
        with tempfile.TemporaryDirectory() as directory:
            media = Path(directory)
            for name in GUIDE['RELEASE'].findall(source.read_text(encoding='utf-8')):
                shutil.copyfile(ROOT / 'docs/images/tl-strike.png', media / '-'.join(name))
            return GUIDE['build'](source, media)

    def test_pictures_come_from_the_repository_or_a_media_release(self):
        for source in ('../outside.png', '%2e%2e/outside.png', 'https://example.com/picture.png'):
            with self.subTest(source=source), self.assertRaises(ValueError):
                GUIDE['picture'](source, ROOT, ROOT / 'Logs/guide-media')

    @unittest.skipUnless(shutil.which('md2html'), 'MD4C is required to save the README offline')
    def test_the_readme_becomes_one_page_with_its_pictures_and_sections(self):
        html = self.build(ROOT / 'README.md')
        reader = Reader()
        reader.feed(html)
        reader.close()
        self.assertEqual(len(reader.ids), len(set(reader.ids)))
        self.assertFalse(reader.targets.difference(reader.ids))
        self.assertGreater(len(reader.images), len(list((ROOT / 'docs/images').glob('*.png'))))
        self.assertTrue(all(url.startswith('data:image/png;base64,') for url in reader.images))
        self.assertNotIn(str(ROOT), html)

    @unittest.skipUnless(shutil.which('md2html'), 'MD4C is required to save the README offline')
    def test_a_link_to_a_missing_section_stops_the_build(self):
        with tempfile.TemporaryDirectory() as directory:
            source = Path(directory) / 'README.md'
            source.write_text('# Studio\n\n[Gone](#a-section-that-is-gone)\n', encoding='utf-8')
            with self.assertRaisesRegex(ValueError, 'a-section-that-is-gone'):
                self.build(source)


if __name__ == '__main__':
    unittest.main()
