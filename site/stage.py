"""Build only the private loopback review tree. Standard library only."""
from argparse import ArgumentParser
from hashlib import sha256
from html.parser import HTMLParser
from pathlib import Path
import re
from urllib.parse import urljoin, urlsplit

ROOT = Path(__file__).resolve().parent
BASE = "/ghayl-fleet-site/"
PAGES = ["index.html", "index.en.html", "docs.html", "docs.en.html"]
AUXILIARY = ["404.html", "notices.html"]
FILES = PAGES + AUXILIARY + ["assets/MIT.txt", "robots.txt", "styles.css", "app.js",
                 "assets/favicon.svg", "assets/ghayl-mark.svg", "assets/fonts/OFL.txt"]
FILES += [f"assets/fonts/tajawal-{lang}-{weight}.woff2"
          for lang in ("arabic", "latin") for weight in (400, 500, 700)]


IDENTITY = (
    "contours.svg", "Devicon.txt", "aspire.svg", "docker.png", "net.svg", "pg-small.png",
    "react.svg", "tailwindcss.svg", "typescript.svg", "vitejs.svg",
    "wadi-480.webp", "wadi-800.webp", "wadi-1200.webp",
)
FILES += ["assets/identity/" + name for name in IDENTITY]


class Page(HTMLParser):
    def __init__(self, html, *, private=True):
        super().__init__()
        self.ids, self.links, self.locales = set(), [], set()
        self.private = False
        self.feed(html)
        if self.private != private:
            raise ValueError("Unexpected indexing policy")

    def handle_starttag(self, tag, attrs):
        a = dict(attrs)
        if "id" in a:
            if a["id"] in self.ids:
                raise ValueError(a["id"])
            self.ids.add(a["id"])
        if a.get("name") == "robots" and "noindex" in a["content"]:
            self.private = True
        if a.get("rel") == "alternate":
            self.locales.add(a["hreflang"])
        self.links.extend(a[k] for k in ("href", "src", "poster") if k in a)
        if "srcset" in a:
            self.links.extend(item.strip().split()[0] for item in a["srcset"].split(","))
        self.links.extend("#" + a[k] for k in ("aria-controls", "data-copy", "for") if k in a)


def validated_assets(base):
    prefix = urlsplit(base).path
    data = {name: (ROOT / name).read_bytes() for name in FILES}
    for name, content in data.items():
        if name.endswith((".html", ".txt", ".js", ".css")):
            data[name] = content.replace(b"\r\r\n", b"\n").replace(b"\r\n", b"\n")
    data["404.html"] = data["404.html"].replace(BASE.encode(), prefix.encode())
    pages = {name: Page(data[name].decode()) for name in PAGES + AUXILIARY}
    for name, page in pages.items():
        if name in PAGES:
            if page.locales != {"ar", "en"} or page.ids != pages[name.replace(".en.", ".")].ids:
                raise ValueError("Locale mismatch " + name)
            canonical = f'<link rel="canonical" href="{base}{name}">'
            data[name] = data[name].replace(b"</head>", canonical.encode() + b"</head>")
        for link in page.links:
            target = urlsplit(urljoin(base + name, link))
            path = target.path.removeprefix(prefix)
            if (not target.geturl().startswith(base) or path not in data or
                    (target.fragment and target.fragment not in pages[path].ids)):
                raise ValueError((name, link))
    for path in re.findall(r"""url\(['"]?([^'")]+)""", data["styles.css"].decode()):
        if path not in data:
            raise ValueError(path)
    urls = "".join(f"<url><loc>{base}{name}</loc></url>" for name in PAGES)
    data["sitemap.xml"] = ('<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">'
                           + urls + "</urlset>").encode()
    for bundled, original in (("assets/MIT.txt", "LICENSE"),
                              ("assets/fonts/OFL.txt", "licenses/Tajawal-OFL.txt")):
        if (ROOT / bundled).read_text(encoding="utf-8") != (ROOT.parent / original).read_text(encoding="utf-8"):
            raise ValueError("Review changed license text " + original)
    return data


def stage(parent, port):
    if not 1 <= port <= 65535:
        raise ValueError("Invalid port")
    base = f"http://127.0.0.1:{port}" + BASE
    data = validated_assets(base)
    destination = parent / BASE.strip("/")
    destination.mkdir(parents=True, exist_ok=False)
    for name, content in sorted(data.items()):
        path = destination / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(content)
        print(sha256(content).hexdigest(), name)
    print("Private review only", base)


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("parent", type=Path)
    parser.add_argument("--port", type=int, default=8787)
    args = parser.parse_args()
    stage(args.parent, args.port)
