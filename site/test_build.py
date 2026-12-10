"""Offline structural tests. Fictional fixtures are never published or retained."""
from contextlib import redirect_stdout
from hashlib import sha256
from io import StringIO
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch
from zipfile import ZipFile

import build_public as public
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
                         download="https://example.org/files/source.zip", sha256=public.digest(self.zip),
                         notes={"ar": "https://example.org/ar", "en": "https://example.org/en"}, captures=[])

    def build(self):
        manifest = self.root / "metadata.json"
        manifest.write_text(json.dumps(self.meta))
        with patch.object(public, "git", side_effect=["b" * 40, "", self.meta["source_sha"]]):
            public.build(manifest, self.zip, self.out)

    def test_preview_bytes_are_identical_and_private(self):
        a, b = self.root / "a.zip", self.root / "b.zip"
        with redirect_stdout(StringIO()):
            package(a)
            package(b)
        self.assertEqual(a.read_bytes(), b.read_bytes())
        with ZipFile(a) as z:
            self.assertEqual(len(z.namelist()), 21)
            self.assertTrue(all(not n.endswith((".py", ".mp4", ".vtt")) for n in z.namelist()))
            for name in public.PAGES:
                page = z.read("ghayl-fleet-site/" + name)
                self.assertIn(b"noindex", page)
                self.assertIn(b"http://127.0.0.1:8787/ghayl-fleet-site/", page)
                self.assertNotIn(b"049d47e", page)

    def test_nested_site_has_exact_links_and_no_source_or_media(self):
        self.build()
        root = self.out / "public"
        self.assertFalse((root / "fixture.zip").exists())
        self.assertFalse((root / "media").exists())
        self.assertIn('/nested/fleet/index.en.html', (root / "404.html").read_text(encoding="utf8"))
        self.assertIn('noindex', (root / "404.html").read_text(encoding="utf8"))
        for name in public.PAGES:
            text = (root / name).read_text(encoding="utf8")
            self.assertNotIn("noindex", text)
            self.assertNotIn("127.0.0.1", text)
            self.assertIn(self.meta["base"] + name, text)
            self.assertIn(self.meta["version"], text)
            if name.startswith("docs"):
                self.assertIn(self.meta["sha256"], text)
                self.assertIn(self.meta["download"], text)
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
                           ("source_sha", "d" * 40), ("sha256", "f" * 64),
                           ("site_sha", "e" * 40), ("captures", [{}])):
            self.meta = {**original, key: value}
            with self.subTest(key=key), self.assertRaises(ValueError):
                self.build()
            self.assertFalse(self.out.exists())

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
