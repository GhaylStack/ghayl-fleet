"""Generate reviewed public static files locally. No network, provisioning or deployment."""
from argparse import ArgumentParser
from hashlib import sha256
from html import escape
import json
from pathlib import Path
import re
import subprocess
from urllib.parse import urljoin, urlsplit
from zipfile import ZipFile

from stage import AUXILIARY, PAGES, ROOT, Page, validated_assets


def require(condition, reason):
    if not condition:
        raise ValueError(reason)


def exact(obj, keys):
    require(isinstance(obj, dict) and set(obj) == set(keys.split()), "Missing or unexpected metadata fields")


def unique(pairs):
    result = dict(pairs)
    require(len(result) == len(pairs), "Duplicate metadata key")
    return result


def https(value, *, base=False):
    # No credentials, ports, redirects encoded in query strings, or ambiguous URL paths.
    require(isinstance(value, str) and re.fullmatch(
        r"https://(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}/[A-Za-z0-9._+/-]*", value),
        "Expected a plain absolute HTTPS URL")
    u = urlsplit(value)
    require(not u.hostname.endswith((".localhost", ".local", ".internal", ".invalid", ".test")),
            "Private host is not a public destination")
    require(not ((u.hostname == "github.com" or u.hostname.endswith((".github.com", ".githubusercontent.com")))
                 and "/ghaylstack/ghayl-fleet/" in (u.path + "/").lower()), "Private repository link")
    require("//" not in u.path and not {".", ".."}.intersection(u.path.split("/")), "Unsafe path")
    require(not re.search(r"/(?:pull|pulls|clone|\.git)(?:/|$)|\.git/?$", u.path, re.I),
            "Do not link pull requests or clones")
    require(value.endswith("/") if base else u.path != "/", "Include the exact project or artifact path")
    return value


def digest(path):
    h = sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            h.update(block)
    return h.hexdigest()


def git(*args):
    return subprocess.check_output(["git", "-C", str(ROOT), *args], text=True).strip()


def validate(meta, archive):
    exact(meta, "approved base site_sha source_sha version download sha256 notes captures")
    require(meta["approved"] is True, "Destination, release and content approval required")
    https(meta["base"], base=True)
    https(meta["download"])
    exact(meta["notes"], "ar en")
    for url in meta["notes"].values():
        https(url)
    require(re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+(?:-[A-Za-z0-9.-]+)?", meta["version"]), "Invalid version")
    for key in ("site_sha", "source_sha"):
        require(re.fullmatch("[a-f0-9]{40}", meta[key]), "Full Git revision required")
    require(git("rev-parse", "HEAD") == meta["site_sha"] and
            not git("status", "--porcelain", "--", ".", "../LICENSE", "../licenses/Tajawal-OFL.txt"),
            "Use the exact clean reviewed site revision")
    require(git("rev-parse", "--verify", meta["source_sha"] + "^{commit}") == meta["source_sha"],
            "Unknown source commit")
    require(digest(archive) == meta["sha256"], "Source archive SHA-256 mismatch")
    with ZipFile(archive) as z:
        require(z.comment == meta["source_sha"].encode() and z.testzip() is None,
                "Expected an intact git archive of the reviewed source")
    require(isinstance(meta["captures"], list), "Use an explicit capture list, empty when none are approved")


def replace_block(text, key, value):
    pattern = f"<!--{key}-->.*?<!--/{key}-->"
    require(len(re.findall(pattern, text, re.S)) == 1, "Missing or duplicated " + key)
    return re.sub(pattern, lambda _: value, text, flags=re.S)


def media(meta, folder, data):
    # Only these exact reviewed bytes may enter the export. Never traverse a recording folder.
    sections = {"ar": [], "en": []}
    for i, item in enumerate(meta["captures"], 1):
        exact(item, "approved source_sha title hashes")
        require(item["approved"] is True and item["source_sha"] == meta["source_sha"],
                "Capture approval must match the release")
        exact(item["title"], "ar en")
        exact(item["hashes"], "clip.mp4 poster.webp ar.vtt en.vtt ar.txt en.txt")
        prefix = f"media/{i}/"
        for name, expected in item["hashes"].items():
            path = (folder / prefix / name).resolve(strict=True)
            require(path.is_relative_to(folder) and path.is_file(), "Media outside manifest directory")
            payload = path.read_bytes()
            require(sha256(payload).hexdigest() == expected, "Unreviewed media bytes")
            if name.endswith(".mp4"):
                require(payload[4:8] == b"ftyp", "Expected MP4")
            elif name.endswith(".webp"):
                require(payload[:4] == b"RIFF" and payload[8:12] == b"WEBP", "Expected WebP")
            else:
                text = payload.decode("utf-8-sig").strip()
                require(text and not re.search(r"https?://|localhost|@|Bearer\s|<script", text, re.I),
                        "Review media text for external or private content")
                if name.endswith(".vtt"):
                    require(text.startswith("WEBVTT") and " --> " in text, "Timed captions required")
            data[prefix + name] = payload
        for lang in sections:
            title = item["title"][lang]
            require(isinstance(title, str) and title.strip() and not re.search(r"https?://|localhost|@", title, re.I),
                    "Reviewed localized title required")
            label = "تسجيل ببيانات تجريبية" if lang == "ar" else "Recording with demonstration data"
            transcript = "النص المكتوب" if lang == "ar" else "Transcript"
            tracks = "".join(
                f'<track kind="captions" src="{prefix}{code}.vtt" srclang="{code}" label="{name}"'
                + (" default" if code == lang else "") + ">"
                for code, name in (("ar", "العربية"), ("en", "English")))
            sections[lang].append(
                f'<h3>{escape(title)}</h3><p>{label}</p>'
                f'<video controls preload="none" style="max-width:100%" aria-label="{escape(title)}" '
                f'poster="{prefix}poster.webp" src="{prefix}clip.mp4">{tracks}</video>'
                f'<details><summary>{transcript}</summary><p style="white-space:pre-wrap">'
                + escape(data[prefix + lang + ".txt"].decode("utf-8-sig")) + "</p></details>")
    return {lang: "".join(parts) for lang, parts in sections.items()}


def release(meta, lang):
    download, notes, source = (("تنزيل أرشيف المصدر", "ملاحظات الإصدار", "مراجعة المصدر")
                                if lang == "ar" else ("Download source ZIP", "Release notes", "Source revision"))
    return (f'<p><a href="{meta["download"]}">{download}</a> · '
            f'<a href="{meta["notes"][lang]}">{notes}</a></p>'
            f'<p style="overflow-wrap:anywhere">{source} <bdi dir="ltr">{meta["source_sha"]}</bdi><br>'
            f'SHA-256 <bdi dir="ltr">{meta["sha256"]}</bdi></p>')


def render(meta, folder):
    base = meta["base"]
    data = validated_assets(base)
    captures = media(meta, folder, data)
    data["robots.txt"] = ("User-agent: *\nAllow: /\nSitemap: " + base + "sitemap.xml\n").encode()
    data[".nojekyll"] = b""
    pages = {}
    for name in PAGES + AUXILIARY:
        text = data[name].decode()
        if name != "404.html":
            text, count = re.subn(r"noindex,\s*nofollow", "index, follow", text)
            require(count == 1, "Unexpected robots directive")
        if name in PAGES:
            lang = "en" if ".en." in name else "ar"
            label = ("Release " if lang == "en" else "الإصدار ") + '<bdi dir="ltr">' + meta["version"] + "</bdi>"
            text = replace_block(text, "build-label", label)
            if name.startswith("docs"):
                text = replace_block(text, "release-assets", "<p>" + label + "</p>" + release(meta, lang) + captures[lang])
            for target in PAGES:
                relative = f'href="{target}" hreflang='
                text = text.replace(relative, f'href="{base}{target}" hreflang=')
            require(text.count('rel="canonical"') == 1 and f'rel="canonical" href="{base}{name}"' in text,
                    "Canonical mismatch")
            stem = name.split(".")[0]
            for locale, suffix in (("ar", ""), ("en", ".en")):
                alternate = f'href="{base}{stem}{suffix}.html" hreflang="{locale}" rel="alternate"'
                require(text.count(alternate) == 1, "Language alternate mismatch")
        require("127.0.0.1" not in text and "<!--release-assets-->" not in text, "Private preview residue")
        data[name] = text.encode()
        pages[name] = Page(text, private=name == "404.html")
    external = {meta["download"], *meta["notes"].values()}
    for name, page in pages.items():
        for link in page.links:
            if link in external:
                continue
            target = urljoin(base + name, link)
            u = urlsplit(target)
            key = u.path.removeprefix(urlsplit(base).path)
            require(target.startswith(base) and key in data and
                    (not u.fragment or (key in pages and u.fragment in pages[key].ids)), "Invalid output link")
    return data


def build(manifest, archive, destination):
    manifest = manifest.resolve(strict=True)
    meta = json.loads(manifest.read_text(encoding="utf-8-sig"), object_pairs_hook=unique)
    validate(meta, archive)
    data = render(meta, manifest.parent)
    require(not destination.resolve().is_relative_to(ROOT.parent), "Stage outside the checkout")
    destination.mkdir(parents=True, exist_ok=False)
    for name, content in sorted(data.items()):
        path = destination / "public" / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(content)
    hashes = "".join(f"{sha256(value).hexdigest()}  {name}\n" for name, value in sorted(data.items()))
    (destination / "SHA256.txt").write_bytes(hashes.encode())
    receipt = {key: meta[key] for key in ("site_sha", "source_sha", "version", "base", "sha256")}
    receipt.update(manifest_sha256=digest(manifest), files=len(data), captures=len(meta["captures"]), deployed=False)
    (destination / "receipt.json").write_text(json.dumps(receipt, indent=2), encoding="utf-8")
    print("Local output only. Verify approved links, content, rights and hosting before publication.")


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    for arg in ("manifest", "archive", "destination"):
        parser.add_argument(arg, type=Path)
    args = parser.parse_args()
    build(args.manifest, args.archive, args.destination)
