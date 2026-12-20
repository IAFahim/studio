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
        if tag == 'img' and 'src' in attrs:
            self.images.append(attrs['src'])


class GuideTests(unittest.TestCase):
    def test_embedded_image_must_be_inside_its_source_tree(self):
        with self.assertRaises(ValueError):
            GUIDE['path_under'](ROOT / 'docs', '%2e%2e/outside.png')

    @unittest.skipUnless(shutil.which('md2html'), 'MD4C is required to build the offline guide')
    def test_real_recipes_link_to_included_images_and_sections(self):
        source = ROOT / 'docs/designer-guide.md'
        with tempfile.TemporaryDirectory() as directory:
            libs = Path(directory)
            frame = ROOT / 'docs/images/tl-strike.png'
            for relative in GUIDE['ARCHIVE']:
                image = libs / relative
                image.parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(frame, image)
            html = GUIDE['build'](source, libs, None)
        reader = Reader()
        reader.feed(html)
        reader.close()
        self.assertEqual(len(reader.ids), len(set(reader.ids)))
        self.assertFalse(reader.targets.difference(reader.ids))
        self.assertGreater(len(reader.images), len(GUIDE['ARCHIVE']))
        self.assertTrue(all(url.startswith('data:image/png;base64,') for url in reader.images))
        self.assertNotIn(str(ROOT), html)
