"""Generate reviewed public static files locally. No network, provisioning or deployment."""
from argparse import ArgumentParser
from hashlib import sha256
from html import escape
import json
from pathlib import Path
import re
import subprocess
from urllib.parse import urljoin, urlsplit
from tempfile import TemporaryDirectory
from zipfile import is_zipfile

import handbook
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


def git_archive_digest(revision, *, release_prefix=""):
    # Reproduce the published LF archive on Windows without changing the checkout
    # or normalizing any supplied bytes. Private QA retains its native Git settings.
    settings = ["-c", "core.autocrlf=false", "-c", "core.eol=lf"] if release_prefix else []
    # Run at the repository root so the reference includes the whole tree.
    with TemporaryDirectory() as tmp:
        path = Path(tmp) / "reference.zip"
        subprocess.run(["git", "-C", str(ROOT.parent), *settings, "archive", "--format=zip",
                        "--prefix=" + release_prefix, "-o", str(path), revision], check=True)
        return digest(path)


def validate_links(meta, folder):
    notes = meta["notes"]
    if notes is not None:
        exact(notes, "approved ar en")
        require(notes["approved"] is True, "Release notes require independent approval")
        for lang in ("ar", "en"):
            url = https(notes[lang])
            require(re.fullmatch(r"/[A-Za-z0-9_+/-]+(?:\.html?)?", urlsplit(url).path),
                    "Use a reviewed HTML page for release notes")
    item = meta["installer"]
    if item is None:
        return
    exact(item, "approved source_sha url sha256")
    require(item["approved"] is True and item["source_sha"] == meta["source_sha"] and notes is not None,
            "Installer requires approval, matching source and reviewed installation notes")
    name = urlsplit(https(item["url"])).path.split("/")[-1]
    signatures = {".exe": b"MZ", ".msi": bytes.fromhex("d0cf11e0a1b11ae1"),
                  ".deb": b"!<arch>\n", ".rpm": bytes.fromhex("edabeedb"), ".pkg": b"xar!"}
    suffix = Path(name).suffix.lower()
    require(suffix in signatures and re.fullmatch(r"[A-Za-z0-9_+-]+(?:\.[A-Za-z0-9_+-]+)+", name),
            "Only reviewed binary installer formats are supported")
    path = (folder / "installer" / name).resolve(strict=True)
    require(path.is_relative_to(folder) and path.is_file() and not is_zipfile(path),
            "Installer must be a separate local binary")
    with path.open("rb") as stream:
        require(stream.read(8).startswith(signatures[suffix]), "Unexpected installer format")
    require(item["sha256"] != meta["private_archive_sha256"] and digest(path) == item["sha256"],
            "Installer requires its own verified digest")


def validate(meta, archive, folder):
    exact(meta, "approved base site_sha source_sha version installer private_archive_sha256 notes captures")
    require(meta["approved"] is True, "Destination, release and content approval required")
    https(meta["base"], base=True)
    validate_links(meta, folder)
    require(re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+(?:-[A-Za-z0-9.-]+)?", meta["version"]), "Invalid version")
    for key in ("site_sha", "source_sha"):
        require(re.fullmatch("[a-f0-9]{40}", meta[key]), "Full Git revision required")
    require(git("rev-parse", "HEAD") == meta["site_sha"] and
            not git("status", "--porcelain", "--", ".", "../LICENSE", "../licenses/Tajawal-OFL.txt"),
            "Use the exact clean reviewed site revision")
    require(git("rev-parse", "--verify", meta["source_sha"] + "^{commit}") == meta["source_sha"],
            "Unknown source commit")
    require(digest(archive) == meta["private_archive_sha256"] == git_archive_digest(meta["source_sha"]),
            "Private QA archive must match a fresh git archive byte for byte")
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
    ar = lang == "ar"
    parts = []
    if meta["notes"]:
        title = "ملاحظات الإصدار" if ar else "Release notes"
        parts.append(f'<p><a href="{meta["notes"][lang]}">{title}</a></p>')
    item = meta["installer"]
    if item:
        title = "تنزيل برنامج التثبيت" if ar else "Download installer"
        parts.append(f'<p><a href="{item["url"]}">{title}</a></p>'
                     f'<p style="overflow-wrap:anywhere">SHA-256 <bdi dir="ltr">{item["sha256"]}</bdi></p>')
    else:
        parts.append("<p>لا يتوفر تنزيل عام لبرنامج التثبيت هنا.</p>" if ar else
                     "<p>No public installer is available here.</p>")
    return "".join(parts)


def public_intro(text, lang):
    # Private source setup instructions do not apply to binary installations.
    if lang == "ar":
        title, start = "دليل غيل للأسطول", "التشغيل الأول"
        body = ("راجع <a href=\"#release\">الإصدار</a> لمعرفة الخيارات المتاحة. عند توفر برنامج تثبيت، "
                "اتبع تعليمات الإصدار وتحقق من بصمة الملف قبل تشغيله. إذا كانت مساحة العمل جاهزة، "
                "اطلب من المسؤول عنوان الدخول ومعرّف المساحة وحسابك.")
    else:
        title, start = "Ghayl Fleet guide", "First run"
        body = ('Check the <a href="#release">release section</a> for availability. When an installer is '
                'offered, follow the release notes and verify the file digest before running it. For an existing '
                'workspace, ask your administrator for the sign-in address, workspace identifier and account.')
    begin = text.index('<div class="docs-intro">')
    end = text.index('<section class="doc-section" id="configuration">', begin)
    return (text[:begin] + f'<div class="docs-intro"><h1>{title}</h1></div>'
            f'<section class="doc-section" id="quickstart"><h2>{start}</h2><p>{body}</p></section>' + text[end:])


VERSION = "v1.1.0"
# Update only after independent verification of the release asset and its tag.
RELEASE_SHA256 = "e070aa8d06a56f0cd3d2b9f833a78028b0ef4fe204aa4b68ffa7ebe3b78b33cc"
PROJECT = "https://github.com/GhaylStack/ghayl-fleet"
PAGES_BASE = "https://ghaylstack.github.io/ghayl-fleet/"
DEMO = {lang: "https://ghaylstack.github.io/fleet-demo/?lang=" + lang for lang in ("ar", "en")}
ZIP_NAME = f"ghayl-fleet-{VERSION}.zip"
DOWNLOAD = f"{PROJECT}/releases/download/{VERSION}/{ZIP_NAME}"
NOTES = f"{PROJECT}/releases/tag/{VERSION}"


CHECKSUMS = f"{PROJECT}/releases/download/{VERSION}/SHA256SUMS"
GUIDES = {
    "docs/OPERATOR-GUIDE.md": ("Operator guide", "دليل المشغّل"),
    "docs/integrations/README.md": ("Integrations", "التكاملات"),
    "docs/integrations/routing.md": ("Route setup and map rights", "إعداد التوجيه وحقوق الخرائط"),
    "src/Modules/Fleet/API-CONTRACT.md": ("API contract", "عقد API"),
    "docs/OPERATIONS.md": ("Operations and backups", "التشغيل والنسخ الاحتياطي"),
    "KNOWN-LIMITATIONS.md": ("Support limits", "حدود الدعم"),
}
SOURCE_LINKS = {f"{PROJECT}/blob/{VERSION}/{path}": names for path, names in GUIDES.items()}
# Only reviewed product screenshots. No directory glob or runtime capture bundle.
TOUR = {
    "route-en.png": (ROOT / "assets/tour/route-en.png", "85e95c1048c077ba9e5aa634e61bdbcec9f5efcd326662c8d831d9e184f288e0"),
    "route-ar.png": (ROOT / "assets/tour/route-ar.png", "7d038e3dcf75dff3c4f3df2565c5d5c0610cfbf74164af7d42945a4af428a5bf"),
    "vehicle.png": (ROOT.parent / "docs/marketing/previews/real-vehicle-ar-desktop.png", "9523180da790a0b7dcefb2937759f74e1adef8d954a4da34d61081b665229066"),
    "overview.png": (ROOT.parent / "docs/marketing/previews/real-overview-ar-mobile.png", "543879da7457563eaf20665aa5cb625291551c527c7bc806258f345ce59ef171"),
    "overview-ar-light.png": (ROOT / "assets/tour/overview-ar-light.png", "2ba62dd388003f6baaf9f803b54c27106f92ba0594024109c3db9cc28ec99383"),
    "overview-ar-dark.png": (ROOT / "assets/tour/overview-ar-dark.png", "4808bfd97df0094585c5f631fa6835688fc41962e9002007b9b821abb949ae46"),
    "overview-en-light.png": (ROOT / "assets/tour/overview-en-light.png", "29065070d2d9d6a2ef0d8234c1ec5fb309b18bef14918029ee8dfa79599f9f78"),
    "overview-en-dark.png": (ROOT / "assets/tour/overview-en-dark.png", "3aa70e075d89347f2733d2213c4c25df2bda9d73a5ab2d0c1a5b9aa4a67dd780"),
    "vehicle-ar-light.png": (ROOT / "assets/tour/vehicle-ar-light.png", "307f1fa214e217ba14f9dcb28d3e7f8d605a95679c0a489f30f75bd75edc16ed"),
    "vehicle-ar-dark.png": (ROOT / "assets/tour/vehicle-ar-dark.png", "4489fdb72788b70f03239c6e7e4aeed987d950aa4c1d926cf36335b6402eaec3"),
    "vehicle-en-light.png": (ROOT / "assets/tour/vehicle-en-light.png", "ec2d5566d99680aeb02e8e935158f3399f9c74d171e2dc241883f9f74c64e46e"),
    "vehicle-en-dark.png": (ROOT / "assets/tour/vehicle-en-dark.png", "6b757a6c689c0c46abbea7ed916e4f6f3d472e60baa2bca0d6d158c0d8a37386"),
    "route-ar-light.png": (ROOT / "assets/tour/route-ar-light.png", "099ad895a32233d0e62dff30d1871defdc11371efc80efbeb13d1bf2ff3cdd8f"),
    "route-ar-dark.png": (ROOT / "assets/tour/route-ar-dark.png", "d48b9fe5e71ec6f9f3d6329f4806fec73903310dc31ad8fed03d461cc808c422"),
    "route-en-light.png": (ROOT / "assets/tour/route-en-light.png", "239e5317a1b3ada07a9102b29481774948e846466037e55c58c1ef6a3a78392c"),
    "route-en-dark.png": (ROOT / "assets/tour/route-en-dark.png", "dd10e8e2a6114601b6d59d7bd525302e88c8c72db85ff28a7c223b428d884a27"),
}


def tour_images(data):
    for name, (path, checksum) in TOUR.items():
        require(path.resolve().is_relative_to(ROOT.parent) and not path.is_symlink(), "Unsafe tour image")
        content = path.read_bytes()
        require(sha256(content).hexdigest() == checksum, "Unreviewed tour image")
        data["assets/tour/" + name] = content


def product_tour(lang):
    def t(en, ar):
        return ar if lang == "ar" else en

    def figure(name, width, height, title):
        url = "assets/tour/" + name
        label = t("Enlarge", "تكبير")
        return (f'<figure><a href="{url}" data-enlarge aria-label="{label} · {title}">'
                f'<img loading="lazy" decoding="async" width="{width}" height="{height}" src="{url}" alt="{title}"/>'
                f'</a><figcaption>{title}</figcaption></figure>')

    heading = t("Inside the web app", "جولة داخل التطبيق")
    description = t("Explore the web dashboard with sample records. The driving estimate uses an illustrative result, not a live route.",
                    "استكشف لوحة الويب بسجلات تجريبية. تعرض شاشة تقدير القيادة نتيجة توضيحية لمسار افتراضي.")
    routes = t("Driving estimate", "تقدير القيادة")
    vehicle = t("Vehicle and overview", "المركبة والنظرة العامة")
    driving = figure(f"route-{lang}-light.png", 390 if lang == "ar" else 1366, 960,
                     t("Driving time and distance · Sample trip", "مدة القيادة والمسافة · رحلة تجريبية"))
    history = figure(f"vehicle-{lang}-light.png", 1440, 1100,
                     t("Vehicle record · Details and odometer", "سجل المركبة · التفاصيل وقراءة العدّاد"))
    overview = figure(f"overview-{lang}-light.png", 360, 800,
                      t("Fleet overview on mobile web", "نظرة عامة على الأسطول في متصفح الهاتف"))
    phone_class = " tour-phone" if lang == "ar" else ""
    panels = [
        ("tour-driving", routes, f'<div class="tour-pair tour-single{phone_class}" id="tour-driving">{driving}</div>'),
        ("tour-vehicles", vehicle, f'<div class="tour-pair" id="tour-vehicles">{history}{overview}</div>'),
    ]
    if lang == "ar":
        panels.reverse()
    controls = "".join(f'<button type="button" aria-pressed="{str(i == 0).lower()}" aria-controls="{key}">{title}</button>'
                       for i, (key, title, _) in enumerate(panels))
    content = "".join(html for _, _, html in panels)
    close = t("Close image", "إغلاق الصورة")
    return f"""<section id="tour" class="section container tour" aria-labelledby="tour-title">
<div class="section-heading"><div><span class="eyebrow">Ghayl Fleet</span><h2 id="tour-title">{heading}</h2></div><p>{description}</p></div>
<div class="audience-switch" data-tour-controls hidden>
{controls}
</div>
{content}
<dialog id="zoom" aria-labelledby="zoom-label"><form method="dialog"><button class="button button-quiet" type="submit" autofocus>{close} ×</button></form><div id="zoom-label"></div></dialog>
</section>"""


def hero_actions(lang):
    """Match the GhaylStack demo, local setup and source actions on public builds."""
    i = int(lang == "ar")
    docs = ("docs.en.html", "docs.html")[i]
    demo = ("Try the demo", "جرّب فليت الآن")[i]
    setup = ("Run locally", "شغّل محليًا")[i]
    source = ("Source ZIP", "تنزيل المصدر")[i]
    arrow = '<svg class="route-next" aria-hidden="true" viewBox="0 0 24 24"><path d="M3 12h18m-8-8 8 8-8 8"/></svg>'
    download = '<svg aria-hidden="true" viewBox="0 0 24 24"><path d="M12 3v13m-5-5 5 5 5-5M4 16v4h16v-4"/></svg>'
    return (f'<a class="button button-primary" href="{DEMO[lang]}">{demo}{arrow}</a>\n'
            f'<a class="button button-quiet" href="{docs}#quickstart">{setup}{arrow}</a>\n'
            f'<a class="source-link" href="{DOWNLOAD}">{download}{source} <bdi>{VERSION}</bdi></a>')


def source_page(text, name, lang, base, data):
    i = int(lang == "ar")
    title = re.search(r"<title>([^<]+)</title>", text)[1]
    description = re.search(r'<meta content="([^"]+)" name="description"', text)[1]
    image_path = "assets/tour/" + ("vehicle.png" if lang == "ar" else "route-en.png")
    image = base + image_path
    require(image_path in data, "Missing localized product image")
    social = {"og:type": "website", "og:title": title, "og:description": description, "og:url": base + name,
              "og:site_name": "Ghayl Fleet", "og:locale": ("en_US", "ar_OM")[i], "og:image": image,
              "og:image:alt": ("Driving estimate using synthetic trip data", "سجل مركبة بالعربية من نسخة سابقة ببيانات اصطناعية")[i]}
    tags = "".join(f'<meta property="{key}" content="{escape(value, quote=True)}">' for key, value in social.items())
    text = text.replace("</head>", tags + '<meta name="twitter:card" content="summary_large_image"></head>')
    if name.startswith("docs"):
        links = "".join(f'<li><a href="{url}">{label[i]}</a></li>' for url, label in SOURCE_LINKS.items())
        return text.replace("<!--operator-links-->", '<ul class="guide-links">' + links + '</ul>')
    tour = ("Tour", "جولة")[i]
    repo = ("View on GitHub", "المستودع على GitHub")[i]
    verify = ("Verify ZIP", "تحقّق من الحزمة")[i]
    return (text.replace("<!--product-tour-->", product_tour(lang))
            .replace("<!--tour-link-->", f'<a href="#tour">{tour}</a>')
            .replace('<!--verify-zip-->', f'<a class="verify-zip" href="docs/{lang}/releases/">{verify}</a>')
            .replace("<!--source-actions-->", f'<a href="{PROJECT}">{repo}</a><a dir="ltr" href="{NOTES}">{VERSION}</a>'))


def source_links(lang, checksum):
    download, notes, repo = (("تنزيل الحزمة", "ملاحظات الإصدار", "المستودع") if lang == "ar" else
                             ("Download package", "Release notes", "Repository"))
    return (f'<p><a href="{DOWNLOAD}">{download} <bdi dir="ltr">({ZIP_NAME})</bdi></a></p>'
            f'<p style="overflow-wrap:anywhere">SHA-256 <bdi dir="ltr">{checksum}</bdi></p>'
            f'<p><a href="{CHECKSUMS}">SHA256SUMS</a> · <a href="{NOTES}">{notes}</a> · <a href="{PROJECT}">{repo}</a></p>')


def render(meta, folder, *, source_digest=None):
    base = meta["base"]
    data = validated_assets(base)
    if source_digest:
        tour_images(data)
        references = handbook.build(data, base, PROJECT, VERSION, {
            "@zip": DOWNLOAD, "@sums": CHECKSUMS, "@notes": NOTES, "@digest": source_digest,
        })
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
            if source_digest and name.startswith("index"):
                label = "مفتوح المصدر · استضافة ذاتية" if lang == "ar" else "Open source · Self-hosted"
            text = replace_block(text, "build-label", label)
            if source_digest:
                text = source_page(text, name, lang, base, data)
            if name.startswith("docs"):
                if source_digest:
                    links = source_links(lang, source_digest)
                else:
                    text = public_intro(text, lang)
                    links = release(meta, lang) + captures[lang]
                text = replace_block(text, "release-assets", "<p>" + label + "</p>" + links)
            elif source_digest:
                text = replace_block(text, "hero-actions", hero_actions(lang))
            for target in PAGES:
                relative = f'href="{target}" hreflang='
                text = text.replace(relative, f'href="{base}{target}" hreflang=')
            require(text.count('rel="canonical"') == 1 and f'rel="canonical" href="{base}{name}"' in text,
                    "Canonical mismatch")
            stem = name.split(".")[0]
            for locale, suffix in (("ar", ""), ("en", ".en")):
                alternate = f'href="{base}{stem}{suffix}.html" hreflang="{locale}" rel="alternate"'
                require(text.count(alternate) == 1, "Language alternate mismatch")
        if source_digest:
            text = handbook.connect(text, name, lang, PROJECT)
        require("127.0.0.1" not in text and "<!--release-assets-->" not in text, "Private preview residue")
        data[name] = text.encode()
        pages[name] = Page(text, private=name == "404.html")
    external = {meta["notes"][lang] for lang in ("ar", "en")} if meta["notes"] else set()
    if meta["installer"]:
        external.add(meta["installer"]["url"])
    if source_digest:
        external.update((PROJECT, NOTES, DOWNLOAD, CHECKSUMS, *SOURCE_LINKS, *references, *DEMO.values()))
        for path, payload in data.items():
            if path.startswith("docs/") and path.endswith(".html"):
                pages[path] = Page(payload.decode(), private=False)
    else:
        require(all(meta["private_archive_sha256"].encode() not in payload for payload in data.values()),
                "Private archive digest must stay outside public files")
    for name, page in pages.items():
        for link in page.links:
            if link in external:
                continue
            target = urljoin(base + name, link)
            u = urlsplit(target)
            key = u.path.removeprefix(urlsplit(base).path)
            if key.endswith("/"):
                key += "index.html"
            require(target.startswith(base) and key in data and
                    (not u.fragment or (key in pages and u.fragment in pages[key].ids)), f"Invalid output link in {name}: {link}")
    return data


def build(manifest, archive, destination):
    manifest = manifest.resolve(strict=True)
    meta = json.loads(manifest.read_text(encoding="utf-8-sig"), object_pairs_hook=unique)
    validate(meta, archive, manifest.parent)
    data = render(meta, manifest.parent)
    receipt = {key: meta[key] for key in ("site_sha", "source_sha", "version", "base", "private_archive_sha256")}
    receipt.update(manifest_sha256=digest(manifest), captures=len(meta["captures"]))
    write_stage(data, destination, receipt)


def build_source(archive, destination):
    sha = git("rev-parse", "HEAD")
    require(not git("status", "--porcelain", "--", ".", "../LICENSE", "../licenses/Tajawal-OFL.txt"),
            "Use a clean site revision")
    require(archive.name == ZIP_NAME, "Unexpected release asset name")
    checksum = digest(archive)
    source = git("rev-parse", "--verify", "refs/tags/" + VERSION + "^{commit}")
    require(checksum == RELEASE_SHA256, "Release ZIP does not match the published SHA-256")
    require(checksum == git_archive_digest(source, release_prefix=archive.stem + "/"),
            "Release ZIP does not match the tagged source " + VERSION)
    meta = dict(base=PAGES_BASE, version=VERSION, notes=None, installer=None, captures=[])
    data = render(meta, archive.parent, source_digest=checksum)
    receipt = dict(site_sha=sha, source_sha=source, version=VERSION, base=PAGES_BASE, captures=0,
                   release_sha256=checksum, screenshots=len(TOUR))
    write_stage(data, destination, receipt)


def write_stage(data, destination, receipt):
    require(not destination.resolve().is_relative_to(ROOT.parent), "Stage outside the checkout")
    destination.mkdir(parents=True, exist_ok=False)
    for name, content in sorted(data.items()):
        path = destination / "public" / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(content)
    hashes = "".join(f"{sha256(value).hexdigest()}  {name}\n" for name, value in sorted(data.items()))
    (destination / "SHA256.txt").write_bytes(hashes.encode())
    receipt.update(files=len(data), deployed=False)
    (destination / "receipt.json").write_text(json.dumps(receipt, indent=2), encoding="utf-8")
    print("Local output only. Verify approved links, content, rights and hosting before publication.")


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    source = parser.add_mutually_exclusive_group(required=True)
    source.add_argument("--source-release", action="store_true", help="Use the official Fleet source ZIP")
    source.add_argument("manifest", nargs="?", type=Path, help="Binary distribution metadata")
    parser.add_argument("archive", type=Path)
    parser.add_argument("destination", type=Path)
    args = parser.parse_args()
    if args.source_release:
        build_source(args.archive, args.destination)
    else:
        build(args.manifest, args.archive, args.destination)
