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
from urllib.request import urlopen


HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
REPOSITORY = 'https://github.com/IAFahim/studio/blob/main/'
RELEASE = re.compile(r'https://github\.com/IAFahim/([\w.-]+)/releases/download/media/([\w.-]+\.png)')
VOID = {'area', 'base', 'br', 'col', 'embed', 'hr', 'img', 'input', 'link', 'meta', 'param', 'source', 'track', 'wbr'}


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
    converted = subprocess.run(['md2html', '--github'], input=text, text=True,
                               encoding='utf-8', capture_output=True, check=True)
    parser = Fragment()
    parser.feed(converted.stdout)
    parser.close()
    if len(parser.stack) != 1:
        raise ValueError('The Markdown converter left an unclosed tag')
    return parser.root


def slug(text):
    return re.sub(r'[^\w\- ]', '', text.strip().lower()).replace(' ', '-')


def path_under(base, path):
    result = (base / unquote(path)).resolve()
    if not result.is_relative_to(base.resolve()):
        raise ValueError(f'Path {path} is outside {base}')
    return result


def picture(source, root, media):
    if release := RELEASE.fullmatch(source):
        path = media / '-'.join(release.groups())
        if not path.exists():
            with urlopen(source, timeout=60) as response:
                data = response.read()
            media.mkdir(parents=True, exist_ok=True)
            path.write_bytes(data)
        return path
    url = urlsplit(source)
    if url.scheme or url.netloc or url.query or url.fragment:
        raise ValueError(f'Use a PNG from docs/images or a media release: {source}')
    return path_under(root, url.path)


def png_data(path):
    image = path.read_bytes()
    if (image[:16] != b'\x89PNG\r\n\x1a\n\x00\x00\x00\rIHDR' or
            image[-12:] != b'\x00\x00\x00\x00IEND\xaeB`\x82' or len(image) < 45):
        raise ValueError(f'Expected a complete PNG at {path}')
    if 0 in struct.unpack('>II', image[16:24]):
        raise ValueError(f'Invalid image dimensions in {path}')
    return 'data:image/png;base64,' + base64.b64encode(image).decode('ascii')


def embed_pictures(root, folder, media):
    for image in root.find('img'):
        if not image.attrs.get('alt', '').strip():
            raise ValueError(f'Describe this picture in its alt text: {image.attrs["src"]}')
        image.attrs['src'] = png_data(picture(image.attrs['src'], folder, media))


def name_headings(root):
    headings = {}
    for heading in root.find():
        if heading.tag not in {'h1', 'h2', 'h3', 'h4'}:
            continue
        name = slug(heading.text())
        anchor = name
        count = 1
        while anchor in headings:
            anchor = f'{name}-{count}'
            count += 1
        heading.attrs['id'] = anchor
        headings[anchor] = heading
    return headings


def link_references(root, folder, ids):
    for link in root.find('a'):
        href = link.attrs.get('href', '')
        url = urlsplit(href)
        if not url.scheme and not url.netloc and url.path:
            target = path_under(folder, url.path).relative_to(folder)
            href = REPOSITORY + quote(target.as_posix()) + ('#' + url.fragment if url.fragment else '')
        if href.startswith('#') and unquote(href[1:]) not in ids:
            raise ValueError(f'Broken in-page link: {href}')
        if href.startswith(('http://', 'https://')):
            link.attrs.update(target='_blank', rel='noopener noreferrer')
        elif url.scheme and url.scheme != 'mailto':
            raise ValueError(f'Unsupported link in the offline guide: {href}')
        link.attrs['href'] = href


OPEN_TARGET = '''<script>
const reveal = () => {
  const target = document.getElementById(decodeURIComponent(location.hash.slice(1)));
  for (let box = target?.closest('details'); box; box = box.parentElement.closest('details')) box.open = true;
  target?.scrollIntoView();
};
addEventListener('hashchange', reveal);
addEventListener('beforeprint', () => { for (const box of document.querySelectorAll('main details')) box.open = true; });
reveal();
</script>'''


def build(source, media):
    folder = source.parent
    root = markdown(source.read_text(encoding='utf-8'))
    headings = name_headings(root)
    title = next(root.find('h1'))
    root.children.remove(title)
    embed_pictures(root, folder, media)
    ids = set(headings)
    for link in root.find('a'):
        anchor = link.attrs.get('id')
        if anchor:
            if anchor in ids:
                raise ValueError(f'Duplicate in-page link: #{anchor}')
            ids.add(anchor)
    link_references(root, folder, ids)
    for table in root.find('table'):
        table.attrs['class'] = 'guide-table'
    nav = ''.join(Node('li', [Node('a', [heading.text()], {'href': '#' + anchor})], {'class': heading.tag}).html()
                  for anchor, heading in headings.items() if heading.tag in {'h2', 'h3'})
    css = (HERE / 'guide.css').read_text(encoding='utf-8')
    return f'''<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src data:; style-src 'unsafe-inline'; script-src 'unsafe-inline'">
<meta name="color-scheme" content="light"><title>{escape(title.text())}</title><style>{css}</style></head>
<body><a class="skip" href="#guide">Skip to the guide</a>
<header class="masthead"><div class="masthead-inner">{title.html()}</div></header>
<div class="layout"><aside><nav aria-label="Guide contents"><details open><summary>On this page</summary><ul>{nav}</ul></details></nav></aside>
<main id="guide" tabindex="-1">{render(root.children)}<p class="back"><a href="#{title.attrs['id']}">Back to top</a></p></main></div>
{OPEN_TARGET}</body></html>
'''


def main():
    parser = argparse.ArgumentParser(description='Save README.md as one HTML file that works offline.')
    parser.add_argument('--source', default=ROOT / 'README.md', type=Path)
    parser.add_argument('--media', default=ROOT / 'Logs/guide-media', type=Path, help='Folder that keeps the downloaded demo pictures')
    parser.add_argument('--output', default=ROOT / 'Logs/studio-readme.html', type=Path)
    args = parser.parse_args()
    try:
        result = build(args.source.resolve(), args.media.resolve())
        if args.output.suffix.lower() != '.html':
            raise ValueError('Choose an .html destination')
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(result, encoding='utf-8', newline='\n')
    except (OSError, ValueError, KeyError, StopIteration, subprocess.CalledProcessError) as error:
        parser.exit(1, f'Could not build the offline guide: {error}\n')
    print(args.output.resolve())


if __name__ == '__main__':
    main()
