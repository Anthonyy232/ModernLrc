import re
import struct
import sys
from html.parser import HTMLParser
from pathlib import Path
from urllib.parse import unquote, urlsplit


class Page(HTMLParser):
    def __init__(self, text):
        super().__init__()
        self.links = []
        self.ids = set()
        self.metadata = {}
        self.feed(text)
        self.close()

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if "id" in attrs:
            self.ids.add(attrs["id"])
        for key in ("src", "href"):
            if key in attrs:
                self.links.append(attrs[key])
        if "srcset" in attrs:
            self.links.extend(item.strip().split(" ")[0] for item in attrs["srcset"].split(","))
        if tag == "meta":
            self.metadata[attrs.get("property") or attrs.get("name")] = attrs.get("content", "").strip()
        if tag == "link":
            self.metadata[attrs.get("rel")] = attrs.get("href")


site = Path("docs/_site").resolve()
base = "https://anthonyy232.github.io/ModernLrc/"
pages = {path: Page(path.read_text(encoding="utf-8")) for path in site.rglob("*.html")}
errors = []


def check_link(source, link, root):
    if link.startswith(base):
        source = site / "index.html"
        link = link.removeprefix(base)
        root = site
    url = urlsplit(link)
    if url.scheme or url.netloc:
        return
    target = (source.parent / unquote(url.path)).resolve() if url.path else source
    if root == site and target.is_dir():
        target /= "index.html"
    if not target.is_relative_to(root) or not target.exists():
        errors.append(f"{source.name}: missing local file for {link}")
    elif url.fragment and target in pages and unquote(url.fragment) not in pages[target].ids:
        errors.append(f"{source.name}: missing anchor for {link}")


for path, page in pages.items():
    for link in page.links:
        check_link(path, link, site)

home = pages.get(site / "index.html")
if home is None:
    sys.exit("Missing docs/_site/index.html")

expected = {
    "canonical": base,
    "icon": "logo-small.svg",
    "og:type": "website",
    "og:url": base,
    "og:image": base + "img/social.png",
    "og:image:width": "1280",
    "og:image:height": "640",
    "twitter:card": "summary_large_image",
}
for key in ("description", "og:title", "og:description"):
    if not home.metadata.get(key):
        errors.append(f"index.html: missing {key}")
for key, value in expected.items():
    if home.metadata.get(key) != value:
        errors.append(f"index.html: expected {key} = {value}")

for path in (site / "style.css", site / "public/main.css"):
    if not path.is_file():
        errors.append(f"Missing {path}")
        continue
    for link in re.findall(r"""url\(\s*['"]?([^'")]+)['"]?\s*\)""", path.read_text(encoding="utf-8")):
        check_link(path, link.strip(), site)

for readme in (Path("README.md"), Path("src/ModernLrc/README.md")):
    text = readme.read_text(encoding="utf-8")
    for link in Page(text).links + re.findall(r"\]\(([^)\s]+)\)", text):
        check_link(readme.resolve(), link, Path.cwd())

image = site / "img/social.png"
header = b""
if image.is_file():
    with image.open("rb") as stream:
        header = stream.read(24)
if not header.startswith(b"\x89PNG\r\n\x1a\n") or header[16:24] != struct.pack(">II", 1280, 640):
    errors.append("Expected a 1280x640 PNG at docs/_site/img/social.png")

if errors:
    sys.exit("\n".join(errors))
