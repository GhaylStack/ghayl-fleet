"""Offline structural tests. Fictional fixtures are never published or retained."""
from contextlib import redirect_stdout
from hashlib import sha256
from html import escape
from io import StringIO
import json
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch
from urllib.parse import urlsplit
from xml.etree import ElementTree
from zipfile import ZipFile

import build_public as public
import handbook
from package_preview import package


class BuildTests(unittest.TestCase):
    def setUp(self):
        tmp = TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.out = self.root / "stage"
        self.zip = self.root / "fixture.zip"
        with ZipFile(self.zip, "w") as z:
            z.writestr("sample", b"test only")
            z.comment = b"a" * 40
        self.meta = dict(approved=True, base="https://example.org/nested/fleet/",
                         site_sha="b" * 40, source_sha="a" * 40, version="0.0.0-test",
                         installer=None, private_archive_sha256=public.digest(self.zip),
                         notes=None, captures=[])

        self.reference = self.meta["private_archive_sha256"]

    def build(self):
        manifest = self.root / "metadata.json"
        manifest.write_text(json.dumps(self.meta))
        with patch.object(public, "git", side_effect=["b" * 40, "", self.meta["source_sha"]]):
            with patch.object(public, "git_archive_digest", return_value=self.reference):
                public.build(manifest, self.zip, self.out)

    def test_preview_bytes_are_identical_and_private(self):
        a, b = self.root / "a.zip", self.root / "b.zip"
        with redirect_stdout(StringIO()):
            package(a)
            package(b)
        self.assertEqual(a.read_bytes(), b.read_bytes())
        with ZipFile(a) as z:
            self.assertIn("ghayl-fleet-site/assets/identity/contours.svg", z.namelist())
            self.assertEqual(len(z.namelist()), 34)
            self.assertTrue(all(not n.endswith((".py", ".mp4", ".vtt")) for n in z.namelist()))
            for name in public.PAGES:
                page = z.read("ghayl-fleet-site/" + name)
                self.assertIn(b"noindex", page)
                self.assertIn(b"http://127.0.0.1:8787/ghayl-fleet-site/", page)
                self.assertNotIn(b"049d47e", page)

    def test_release_rejects_tampering_even_when_reference_matches(self):
        archive = self.root / public.ZIP_NAME
        archive.write_bytes(self.zip.read_bytes() + b"unreviewed")
        with patch.object(public, "git", side_effect=["b" * 40, "", "a" * 40]), \
                patch.object(public, "RELEASE_SHA256", self.reference), \
                patch.object(public, "git_archive_digest", return_value=public.digest(archive)):
            with self.assertRaisesRegex(ValueError, "published SHA-256"):
                public.build_source(archive, self.out)
        self.assertFalse(self.out.exists())

    def test_release_reference_forces_lf_without_changing_private_qa(self):
        repo = self.root / "source"
        repo.mkdir()

        def run(*args):
            subprocess.run(["git", "-C", str(repo), *args], check=True, capture_output=True)

        run("init", "-q")
        run("config", "--local", "core.autocrlf", "true")
        (repo / ".gitattributes").write_bytes(b"* text=auto\n*.dat -text\n")
        (repo / "readme").write_bytes(b"one\ntwo\n")
        (repo / "sample.dat").write_bytes(b"\x00\r\n")
        run("add", ".")
        run("-c", "user.name=Test", "-c", "user.email=test@example.invalid",
            "-c", "commit.gpgsign=false", "commit", "-qm", "fixture")
        prefix = "release/"
        published = self.root / "published.zip"
        native = self.root / "native.zip"
        run("-c", "core.autocrlf=false", "-c", "core.eol=lf", "archive",
            "--format=zip", "--prefix=" + prefix, "-o", str(published), "HEAD")
        run("archive", "--format=zip", "-o", str(native), "HEAD")
        with ZipFile(published) as z, ZipFile(native) as qa:
            self.assertEqual(z.read("release/readme"), b"one\ntwo\n")
            self.assertEqual(z.read("release/sample.dat"), b"\x00\r\n")
            self.assertEqual(qa.read("readme"), b"one\r\ntwo\r\n")
        with patch.object(public, "ROOT", repo / "site"):
            self.assertEqual(public.git_archive_digest("HEAD", release_prefix=prefix), public.digest(published))
            self.assertEqual(public.git_archive_digest("HEAD"), public.digest(native))

    def test_fleet_release_keeps_setup_and_binds_only_the_official_zip(self):
        archive = self.root / public.ZIP_NAME
        archive.write_bytes(self.zip.read_bytes())
        with patch.object(public, "git", side_effect=["b" * 40, "", "a" * 40] * 2), \
                patch.object(public, "RELEASE_SHA256", self.reference), \
                patch.object(public, "git_archive_digest", side_effect=["f" * 64, self.reference]):
            with self.assertRaises(ValueError):
                public.build_source(archive, self.out)
            self.assertFalse(self.out.exists())
            public.build_source(archive, self.out)
        root = self.out / "public"
        receipt = json.loads((self.out / "receipt.json").read_text())
        self.assertEqual(receipt["site_sha"], "b" * 40)
        self.assertEqual(receipt["source_sha"], "a" * 40)
        self.assertTrue((root / ".nojekyll").is_file())
        self.assertFalse((root / "media").exists())
        for name in public.PAGES:
            text = (root / name).read_text(encoding="utf8")
            self.assertIn(public.PAGES_BASE + name, text)
            self.assertIn(public.DOWNLOAD, text)
            self.assertIn(public.VERSION, text)
            self.assertIn('property="og:url" content="' + public.PAGES_BASE + name + '"', text)
            self.assertNotIn("v1.0.0", text)
            self.assertNotIn("Validation in progress", text)
            if name.startswith("index"):
                self.assertIn('href="#tour"', text)
                self.assertEqual(text.count('class="wadi"'), 1)
                self.assertLess(text.index('/quickstart/'), text.index(public.DOWNLOAD))
                locale = "ar" if name == "index.html" else "en"
                self.assertIn(f'class="button button-primary" href="{public.DEMO[locale]}"', text)
                self.assertIn(f'class="button button-quiet" href="docs/{locale}/quickstart/"', text)
                self.assertEqual(text.count(public.DOWNLOAD), 1)
                for size in (480, 800, 1200):
                    asset = "assets/identity/wadi-%d.webp" % size
                    self.assertEqual((root / asset).read_bytes(), (public.ROOT / asset).read_bytes())
                self.assertIn('id="theme"', text)
                for screen in ("vehicle", "overview", "route"):
                    self.assertIn(f'assets/tour/{screen}-{locale}-light.png', text)
                    for theme in ("light", "dark"):
                        self.assertIn(f"{screen}-{locale}-{theme}.png", public.TOUR)
                other = "en" if locale == "ar" else "ar"
                self.assertNotIn(f"assets/tour/route-{other}-", text)
                first_panel = "tour-vehicles" if name == "index.html" else "tour-driving"
                self.assertIn('aria-pressed="true" aria-controls="' + first_panel + '"', text)
                social_image = "vehicle.png" if name == "index.html" else "route-en.png"
                self.assertIn('property="og:image" content="' + public.PAGES_BASE + 'assets/tour/' + social_image + '"', text)
                for asset, (_, digest) in public.TOUR.items():
                    self.assertEqual(public.digest(root / "assets/tour" / asset), digest)
            else:
                for address in (*public.SOURCE_LINKS, public.CHECKSUMS):
                    self.assertIn(address, text)
                self.assertIn("OSRM", text)
                self.assertNotIn("import route is disabled", text)
            self.assertNotIn("noindex", text)
            if name.startswith("docs"):
                for value in (self.reference, public.NOTES, "sh setup.sh --non-interactive",
                              "docker compose up -d --build", "run-local.cmd", "health/ready"):
                    self.assertIn(value, text)

    def test_handbook_links_and_sitemap_follow_the_project_path(self):
        for base in (public.PAGES_BASE, self.meta["base"]):
            with self.subTest(base=base):
                meta = dict(self.meta, version=public.VERSION, base=base)
                data = public.render(meta, self.root, source_digest=self.reference)
                expected = [base + name for name in public.PAGES]
                for lang, suffix in (("ar", ""), ("en", ".en")):
                    docs = f"docs/{lang}/"
                    home = data[f"index{suffix}.html"].decode()
                    links = public.Page(home, private=False).links
                    for target in ("", "?search", "quickstart/", "trips/", "maintenance/", "charging/"):
                        self.assertIn(docs + target, links)
                    self.assertIn(f'action="{docs}"', home)
                    self.assertIn(f'href="{docs}"', data[f"docs{suffix}.html"].decode())
                    expected.append(base + docs)
                    expected.extend(base + docs + path.stem + "/" for path in (handbook.ROOT / lang).glob("*.md"))
                    release = data[docs + "releases/index.html"].decode()
                    for value in (public.DOWNLOAD, public.CHECKSUMS, public.NOTES, self.reference):
                        self.assertIn(value, release)
                sitemap = ElementTree.fromstring(data["sitemap.xml"])
                self.assertCountEqual([node.text for node in sitemap.findall(".//{*}loc")], expected)
                self.assertIn(f'rel="canonical" href="{base}docs/ar/"', data["docs/index.html"].decode())
                self.assertFalse(any(path.endswith((".md", ".py", ".zip", ".cjs")) for path in data))

    def test_search_indexes_match_article_sources_and_translations(self):
        data = public.render(dict(self.meta, version=public.VERSION), self.root, source_digest=self.reference)
        prefix = urlsplit(self.meta["base"]).path
        articles = handbook.load_articles({})
        for lang, other in (("ar", "en"), ("en", "ar")):
            rows = json.loads(data[f"docs/search-{lang}.json"])
            paths = [f"docs/{lang}/{slug}/" for slug in articles[lang]]
            self.assertEqual([row["url"] for row in rows], [prefix + path for path in paths])
            for slug, path, row in zip(articles[lang], paths, rows):
                with self.subTest(lang=lang, slug=slug):
                    html = data[path + "index.html"].decode()
                    page = public.Page(html, private=False)
                    peer = f"docs/{other}/{slug}/"
                    self.assertEqual(page.ids, public.Page(data[peer + "index.html"].decode(), private=False).ids)
                    self.assertEqual(page.locales, {"ar", "en"})
                    self.assertIn(prefix + peer, page.links)
                    self.assertIn(f'rel="canonical" href="{self.meta["base"]}{path}"', html)
                    self.assertIn(f'{public.PROJECT}/blob/main/site/handbook/{lang}/{slug}.md', page.links)
                    source = handbook.SOURCES.get(slug, handbook.OPERATOR)
                    self.assertIn(f"{public.PROJECT}/blob/{public.VERSION}/{source}", page.links)
                    self.assertTrue((public.ROOT.parent / source).is_file())
                    self.assertEqual(row["title"], articles[lang][slug]["title"])
                    self.assertIn("<h1>" + escape(row["title"]) + "</h1>", html)
                    self.assertIn(articles[other][slug]["title"], row["aliases"])
                    self.assertTrue(row["text"].strip())
                    self.assertNotIn("@digest", row["text"])

    def test_handbook_rejects_unknown_topics_and_unapproved_destinations(self):
        read = handbook.load_articles
        for href in ("unknown.md", "https://example.com/other", "/outside/"):
            def changed_articles(tokens):
                articles = read(tokens)
                articles["en"]["trips"]["body"] = f"## Review\n\n[Example]({href})"
                return articles

            with self.subTest(href=href), patch.object(handbook, "load_articles", changed_articles):
                with self.assertRaisesRegex(ValueError, "Unknown Fleet topic|Invalid output link in docs/en/trips/"):
                    public.render(self.meta, self.root, source_digest=self.reference)

    def test_handbook_escapes_raw_markup_and_code_examples(self):
        page = {"body": "## Review\n\n<script>x()</script>\n\n```html\n<img src=x>\n```"}
        body, _, _ = handbook.render_article(page, "en", {}, "/docs/en/")
        for literal in ("<script>x()</script>", "<img src=x>"):
            self.assertNotIn(literal, body)
            self.assertIn(escape(literal), body)

    def test_gallery_rejects_unreviewed_screenshots(self):
        replacement = self.root / "replacement.png"
        replacement.write_bytes(b"unreviewed")
        with patch.dict(public.TOUR, {"vehicle.png": (replacement, public.TOUR["vehicle.png"][1])}):
            with self.assertRaises(ValueError):
                public.tour_images({})

    def test_nested_site_has_exact_links_and_no_source_or_media(self):
        self.build()
        root = self.out / "public"
        self.assertFalse((root / "fixture.zip").exists())
        self.assertFalse((root / "media").exists())
        self.assertFalse((root / "docs").exists())
        self.assertIn('/nested/fleet/index.en.html', (root / "404.html").read_text(encoding="utf8"))
        self.assertIn('noindex', (root / "404.html").read_text(encoding="utf8"))
        for name in public.PAGES:
            text = (root / name).read_text(encoding="utf8")
            self.assertNotIn("noindex", text)
            self.assertNotIn("127.0.0.1", text)
            self.assertIn(self.meta["base"] + name, text)
            self.assertIn(self.meta["version"], text)
            if name.startswith("docs"):
                self.assertNotIn(self.reference, text)
                self.assertNotIn("ZIP", text)
                self.assertNotIn("تنزيل أرشيف المصدر", text)
                self.assertNotIn("Download installer", text)
                self.assertNotIn("<video", text)

    def test_unapproved_or_mismatched_metadata_fails_before_output(self):
        original = self.meta.copy()
        for key, value in (("approved", False), ("base", "http://127.0.0.1/"),
                           ("base", "https://example.org/missing-slash"),
                           ("download", "https://example.org/../private.zip"),
                           ("download", "https://example.org/pull/1"),
                           ("download", "https://github.com/GhaylStack/ghayl-fleet/archive/main.zip"),
                           ("download", "https://example.org/archive?secret=test"),
                           ("notes", {"en": "https://example.org/en"}),
                           ("private_archive_sha256", "f" * 64),
                           ("site_sha", "e" * 40), ("captures", [{}])):
            self.meta = {**original, key: value}
            with self.subTest(key=key), self.assertRaises(ValueError):
                self.build()
            self.assertFalse(self.out.exists())

    def test_same_commit_comment_does_not_authorize_changed_bytes(self):
        with ZipFile(self.zip, "a") as z:
            z.writestr("extra", b"unreviewed")
        self.meta["private_archive_sha256"] = public.digest(self.zip)
        with self.assertRaisesRegex(ValueError, "byte for byte"):
            self.build()
        self.assertFalse(self.out.exists())

    def test_only_distinct_reviewed_installer_can_be_linked(self):
        notes = dict(approved=True, ar="https://example.org/ar", en="https://example.org/en.html")
        self.meta["notes"] = notes
        folder = self.root / "installer"
        folder.mkdir()
        binary = folder / "setup.exe"
        binary.write_bytes(self.zip.read_bytes())
        item = dict(approved=True, source_sha=self.meta["source_sha"],
                    url="https://example.org/setup.exe", sha256=self.reference)
        self.meta["installer"] = item
        with self.assertRaises(ValueError):
            self.build()
        binary.write_bytes(b"MZstructural fixture only")
        with self.assertRaises(ValueError):
            self.build()
        item["sha256"] = public.digest(binary)
        for obj, key, value in ((notes, "approved", False), (notes, "ar", "https://example.org/source.zip"),
                                (item, "approved", False), (item, "source_sha", "c" * 40),
                                (item, "url", "https://example.org/source.zip"),
                                (item, "url", "https://github.com/GhaylStack/ghayl-fleet/setup.exe"),
                                (self.meta, "notes", None)):
            previous, obj[key] = obj[key], value
            with self.subTest(key=key), self.assertRaises(ValueError):
                self.build()
            obj[key] = previous
        self.build()
        root = self.out / "public"
        for path in root.rglob("*"):
            if path.is_file():
                self.assertNotIn(path.suffix, (".zip", ".exe"))
                self.assertNotIn(self.reference.encode(), path.read_bytes())
        for name in ("docs.html", "docs.en.html"):
            text = (root / name).read_text(encoding="utf8")
            self.assertIn(item["url"], text)
            self.assertIn(item["sha256"], text)
            self.assertNotIn("ZIP", text)

    def test_explicit_reviewed_media_only(self):
        folder = self.root / "media/1"
        folder.mkdir(parents=True)
        # Container signatures only. No playable recording or product evidence.
        files = {"clip.mp4": b"0000ftyp", "poster.webp": b"RIFF0000WEBP"}
        for lang in ("ar", "en"):
            files[lang + ".vtt"] = b"WEBVTT\n\n00:00:00.000 --> 00:00:01.000\nfixture"
            files[lang + ".txt"] = b"fixture <b>plain text</b>"
        for name, data in files.items():
            (folder / name).write_bytes(data)
        (folder / "unlisted.txt").write_text("not approved")
        capture = dict(approved=True, source_sha=self.meta["source_sha"], title={"ar": "مثال", "en": "Example"},
                       hashes={name: sha256(data).hexdigest() for name, data in files.items()})
        self.meta["captures"] = [capture]
        capture["approved"] = False
        with self.assertRaises(ValueError):
            self.build()
        capture["approved"] = True
        (folder / "en.txt").write_bytes(b"changed")
        with self.assertRaises(ValueError):
            self.build()
        (folder / "en.txt").write_bytes(files["en.txt"])
        self.build()
        root = self.out / "public"
        self.assertFalse((root / "media/1/unlisted.txt").exists())
        for lang, name in (("ar", "docs.html"), ("en", "docs.en.html")):
            text = (root / name).read_text(encoding="utf8")
            self.assertIn("<video controls", text)
            self.assertNotIn("autoplay", text)
            self.assertEqual(text.count('kind="captions"'), 2)
            self.assertIn(f'srclang="{lang}"', text)
            self.assertIn("&lt;b&gt;plain text&lt;/b&gt;", text)


if __name__ == "__main__":
    unittest.main()
