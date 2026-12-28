#!/usr/bin/env python3
import argparse
import base64
from dataclasses import dataclass, field
from html import escape
from html.parser import HTMLParser
from pathlib import Path
import re
import struct
import subprocess
from urllib.parse import quote, unquote, urlsplit


HERE = Path(__file__).resolve().parent
VOID = {'area', 'base', 'br', 'col', 'embed', 'hr', 'img', 'input', 'link', 'meta', 'param', 'source', 'track', 'wbr'}
ARCHIVE = {
    'tl/unity/docs/design/phase4/force-demo-start.png': ('change-how-far-the-force-demo-cube-moves', 'Start frame'),
    'tl/unity/docs/design/phase4/force-demo-end.png': ('change-how-far-the-force-demo-cube-moves', 'Final frame'),
    'tl.unity.ui/docs/images/unity-clip-and-scrub.png': ('tlunityui--animate-a-progress-bar', ''),
    'sv/docs/consult/weave-params-ui-builder-picker.png': ('show-live-stats-or-bag-values-on-a-hud', ''),
    'grid-influence/docs/images/gi-heatmap.png': ('grid-influence--make-a-scent-field', ''),
    'sa/docs/demo/reactions-demo.png': ('try-ik-and-reactions', ''),
    'sa/packages/com.sa.unity/Documentation~/body-shape-walk.png': ('comsaunity--play-an-animation-on-an-ecs-character', ''),
    'humanoid-clips/docs/clip-switcher-gpu.png': ('humanoid-clips--swap-a-retargeted-animation', ''),
}


@dataclass
class Node:
    tag: str
    children: list = field(default_factory=list)
    attrs: dict = field(default_factory=dict)

    def find(self, tag=None):
        if tag is None or self.tag == tag:
            yield self
        for child in self.children:
            if isinstance(child, Node):
                yield from child.find(tag)

    def text(self):
        return ''.join(child.text() if isinstance(child, Node) else child for child in self.children)

    def html(self):
        attrs = ''.join(f' {key}="{escape(value, quote=True)}"' if value is not None else f' {key}'
                        for key, value in self.attrs.items())
        start = f'<{self.tag}{attrs}>'
        return start if self.tag in VOID else start + render(self.children) + f'</{self.tag}>'


def render(children):
    return ''.join(child.html() if isinstance(child, Node) else escape(child) for child in children)


class Fragment(HTMLParser):
    def __init__(self):
        super().__init__()
        self.root = Node('main')
        self.stack = [self.root]

    def handle_starttag(self, tag, attrs):
        child = Node(tag, attrs=dict(attrs))
        self.stack[-1].children.append(child)
        if tag not in VOID:
            self.stack.append(child)

    def handle_startendtag(self, tag, attrs):
        self.handle_starttag(tag, attrs)
        if tag not in VOID:
            self.handle_endtag(tag)

    def handle_endtag(self, tag):
        if len(self.stack) == 1 or self.stack[-1].tag != tag:
            raise ValueError(f'Unexpected closing HTML tag </{tag}>')
        self.stack.pop()

    def handle_data(self, text):
        self.stack[-1].children.append(text)


def markdown(text):
    converted = subprocess.run(['md2html', '--gfm', '--fno-html'], input=text, text=True,
                               encoding='utf-8', capture_output=True, check=True)
    parser = Fragment()
    parser.feed(converted.stdout)
    parser.close()
    if len(parser.stack) != 1:
        raise ValueError('The Markdown converter left an unclosed tag')
    return parser.root


def slug(text):
    return re.sub(r'[^\w\- ]', '', text.lower()).replace(' ', '-')


def path_under(base, path):
    result = (base / unquote(path)).resolve()
    if not result.is_relative_to(base.resolve()):
        raise ValueError(f'Path {path} is outside {base}')
    return result


def png_image(path, alt):
    image = path.read_bytes()
    if (image[:16] != b'\x89PNG\r\n\x1a\n\x00\x00\x00\rIHDR' or
            image[-12:] != b'\x00\x00\x00\x00IEND\xaeB`\x82' or len(image) < 45):
        raise ValueError(f'Expected a complete PNG at {path}')
    width, height = struct.unpack('>II', image[16:24])
    if not width or not height:
        raise ValueError(f'Invalid image dimensions in {path}')
    return Node('img', attrs={'src': 'data:image/png;base64,' + base64.b64encode(image).decode('ascii'),
                              'alt': alt, 'width': str(width), 'height': str(height)})


def figure(image, label, caption, anchor, source=None):
    controls = [Node('button', ['View full size'], {'type': 'button', 'class': 'image-open', 'hidden': None})]
    if source:
        controls.append(Node('a', ['Original on GitHub'], {'href': source}))
    details = [Node('p', [Node('strong', [label])], {'class': 'image-source'}), Node('p', caption),
               Node('div', controls, {'class': 'image-actions'})]
    return Node('figure', [image, Node('figcaption', details)], {'id': anchor, 'class': 'image-example'})


def embed_captures(parent, docs, images, used_ids):
    def embed(image):
        source = urlsplit(image.attrs['src'])
        if source.scheme or source.netloc or source.fragment or source.query:
            raise ValueError(f'Use a local PNG for the offline guide: {image.attrs["src"]}')
        alt = image.attrs.get('alt', '').strip() or Path(unquote(source.path)).stem.replace('-', ' ')
        path = (path_under(images, source.path.removeprefix('images/')) if images and source.path.startswith('images/')
                else path_under(docs, source.path))
        name = 'capture-' + slug(path.stem)
        anchor = name
        number = 1
        while anchor in used_ids:
            anchor = f'{name}-{number}'
            number += 1
        used_ids.add(anchor)
        return png_image(path, alt), alt, anchor

    for i, child in enumerate(parent.children):
        if not isinstance(child, Node):
            continue
        contents = [part for part in child.children if isinstance(part, Node) or part.strip()]
        if child.tag == 'p' and len(contents) == 1 and isinstance(contents[0], Node) and contents[0].tag == 'img':
            image, alt, anchor = embed(contents[0])
            parent.children[i] = figure(image, 'Studio capture', [alt], anchor)
        elif child.tag == 'img':
            image, alt, anchor = embed(child)
            parent.children[i] = Node('span', [image, Node('span', ['Studio capture · ' + alt])],
                                      {'id': anchor, 'class': 'inline-image'})
        else:
            embed_captures(child, docs, images, used_ids)


def place_archive(root, sections, libs):
    figures = {}
    used = set()
    for row in root.find('tr'):
        cells = list(row.find('td'))
        if len(cells) < 3:
            continue
        links = list(cells[2].find('a'))
        for link in links:
            raw = link.attrs.get('href', '')
            path = raw.removeprefix('../libs/')
            if path not in ARCHIVE or not raw.startswith('../libs/'):
                continue
            if path in used:
                raise ValueError(f'Archive image appears more than once: {path}')
            used.add(path)
            section_id, phase = ARCHIVE[path]
            image_path = path_under(libs, path)
            title = cells[0].text().strip()
            label = title + (' · ' + phase if phase else '')
            anchor = 'archive-' + slug(image_path.stem)
            pinned = next((a.attrs['href'] for a in links if a.attrs.get('href', '').startswith('https://github.com/')
                           and unquote(urlsplit(a.attrs['href']).path).endswith('/' + image_path.name)), None)
            if pinned is None:
                raise ValueError(f'No GitHub source link beside the archive image {path}')
            alt = label + '. ' + cells[1].text().strip()
            caption = [Node('strong', [label]), '. ', *cells[1].children]
            example = figure(png_image(image_path, alt), 'Library archive', caption, anchor, pinned)
            figures.setdefault(section_id, []).append(example)
            link.attrs['href'] = '#' + anchor
            link.children = [phase or 'In the recipe']
    if missing := set(ARCHIVE) - used:
        raise ValueError('Missing archive entries in the guide: ' + ', '.join(sorted(missing)))
    for section_id, examples in figures.items():
        index = root.children.index(sections[section_id])
        for after in range(index + 1, len(root.children)):
            next_node = root.children[after]
            if isinstance(next_node, Node) and next_node.tag == 'ol':
                root.children.insert(after + 1, Node('div', examples, {'class': 'examples'}))
                break
            if isinstance(next_node, Node) and next_node.tag in {'h1', 'h2', 'h3'}:
                raise ValueError(f'Archive placement has no recipe steps: #{section_id}')
        else:
            raise ValueError(f'Archive placement has no recipe steps: #{section_id}')
    start = root.children.index(sections['existing-library-images'])
    intro = next(child for child in root.children[start + 1:] if isinstance(child, Node))
    if intro.tag != 'p':
        raise ValueError('Expected the archive introduction below Existing library images')
    intro.children = ['These images come from the library checkouts. The links jump to the embedded figures in the recipes. '
                      'The GitHub links open the pinned originals when you have internet access.']


def add_setup(root, source):
    readme = source.parent.parent / 'README.md'
    text = readme.read_text(encoding='utf-8')
    setup = re.search(r'^## Designers: start here \(no code\)\s*\n(.*?)(?=^#{2,3} |\Z)', text, re.MULTILINE | re.DOTALL)
    if setup is None:
        raise ValueError(f'No Designer setup section in {readme}')
    blocks = markdown('## Studio setup\n\n' + setup[1]).children
    first_recipe = next(i for i, child in enumerate(root.children) if isinstance(child, Node) and child.tag == 'h2')
    root.children[first_recipe:first_recipe] = blocks


def link_references(root, source, ids):
    for link in root.find('a'):
        href = link.attrs.get('href', '')
        url = urlsplit(href)
        if href == '../README.md#designers-start-here-no-code':
            href = '#studio-setup'
        elif href == 'docs/designer-guide.md':
            href = '#top'
        elif not url.scheme and not url.netloc and url.path:
            target = (source.parent / unquote(url.path)).resolve().relative_to(source.parent.parent)
            href = 'https://github.com/IAFahim/studio/blob/main/' + quote(target.as_posix())
            if url.fragment:
                href += '#' + url.fragment
        if href.startswith('#') and unquote(href[1:]) not in ids:
            raise ValueError(f'Broken in-page link: {href}')
        if href.startswith(('http://', 'https://')):
            link.attrs.update(target='_blank', rel='noopener noreferrer')
        elif url.scheme and url.scheme != 'mailto':
            raise ValueError(f'Unsupported link in the offline guide: {href}')
        link.attrs['href'] = href


VIEWER = '''<dialog id="image-viewer" aria-labelledby="viewer-title">
<form method="dialog"><strong id="viewer-title">Full-size image</strong><button>Close</button></form>
<div class="viewer-scroll"><img alt="" id="viewer-image"></div></dialog>
<script>
const viewer = document.getElementById('image-viewer');
if (typeof viewer.showModal === 'function') {
  const image = document.getElementById('viewer-image');
  for (const button of document.querySelectorAll('.image-open')) {
    button.hidden = false;
    button.addEventListener('click', () => {
      const source = button.closest('figure').querySelector('img');
      image.src = source.src;
      image.alt = source.alt;
      viewer.showModal();
    });
  }
  viewer.addEventListener('close', () => image.removeAttribute('src'));
}
</script>'''


def build(source, libs, images):
    root = markdown(source.read_text(encoding='utf-8'))
    add_setup(root, source)
    title = next(root.find('h1'))
    title.attrs['id'] = 'top'
    root.children.remove(title)
    sections = {}
    for heading in root.find():
        if heading.tag not in {'h2', 'h3', 'h4'}:
            continue
        name = slug(heading.text())
        anchor = name
        count = 1
        while anchor in sections:
            anchor = f'{name}-{count}'
            count += 1
        heading.attrs['id'] = anchor
        sections[anchor] = heading
    embed_captures(root, source.parent, images, {*sections, 'top'})
    place_archive(root, sections, libs)
    ids = {node.attrs['id'] for node in root.find() if 'id' in node.attrs} | {'top'}
    link_references(root, source, ids)
    nav = ''.join(Node('li', [Node('a', [heading.text()], {'href': '#' + anchor})],
                       {'class': heading.tag}).html() for anchor, heading in sections.items())
    for table in list(root.find('table')):
        table.attrs['class'] = 'guide-table'
    css = (HERE / 'guide.css').read_text(encoding='utf-8')
    return f'''<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src data:; style-src 'unsafe-inline'; script-src 'unsafe-inline'">
<meta name="color-scheme" content="light"><title>{escape(title.text())}</title><style>{css}</style></head>
<body><a class="skip" href="#guide">Skip to the guide</a>
<header class="masthead"><div class="masthead-inner"><p class="subtitle">Studio designer guide</p>{title.html()}</div></header>
<div class="layout"><aside><nav aria-label="Guide contents"><details open><summary>On this page</summary><ul>{nav}</ul></details></nav></aside>
<main id="guide" tabindex="-1">{render(root.children)}<p class="back"><a href="#top">Back to top</a></p></main></div>
{VIEWER}</body></html>
'''


def main():
    parser = argparse.ArgumentParser(description='Build the Studio designer guide as one offline HTML file.')
    parser.add_argument('--source', default=HERE.parents[1] / 'docs/designer-guide.md', type=Path, help='Studio docs/designer-guide.md')
    parser.add_argument('--libs', default=HERE.parents[1] / 'libs', type=Path, help='Initialized Studio libs directory')
    parser.add_argument('--images', type=Path, help='Override the directory for the guide’s images/ PNG files')
    parser.add_argument('--output', default=HERE.parents[1] / 'Logs/studio-designer-guide.html', type=Path)
    args = parser.parse_args()
    try:
        result = build(args.source.resolve(), args.libs.resolve(), args.images and args.images.resolve())
        if args.output.suffix.lower() != '.html':
            raise ValueError('Choose an .html destination')
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(result, encoding='utf-8', newline='\n')
    except (OSError, ValueError, KeyError, StopIteration, subprocess.CalledProcessError) as error:
        parser.exit(1, f'Could not build the offline guide: {error}\n')
    print(args.output.resolve())


if __name__ == '__main__':
    main()
