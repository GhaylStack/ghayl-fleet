"""Offline tests use synthetic bytes. The installation workflow exercises real restores."""
import contextlib
import io
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch

import backup_integrity as backup


class BackupTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        root = Path(tmp.name)
        self.folder = root / "copy"
        self.folder.mkdir()
        self.manifest = root / "trusted.json"
        for name in ("pg18_alpine_data.tar.enc", "redis_data.tar.enc", "rustfs_data.tar.enc",
                     "configuration.enc", "tenant-extra.enc"):
            (self.folder / name).write_bytes(b"synthetic-private-data")
        self.extra = self.folder / "tenant-extra.enc"

    def record(self):
        return backup.check_set(self.folder, self.manifest, create=True)

    def verify(self):
        return backup.check_set(self.folder, self.manifest, create=False)

    def test_large_copy_and_external_archive(self):
        self.extra.write_bytes(b"x" * (1024 * 1024 + 11))
        self.assertEqual(self.record(), 5)
        self.assertEqual(self.verify(), 5)
        self.assertNotIn(b"synthetic-private-data", self.manifest.read_bytes())

    def test_every_core_component_required(self):
        for path in list(self.folder.iterdir()):
            if path != self.extra:
                with self.subTest(path=path.name):
                    path.unlink()
                    with self.assertRaises(backup.BackupError):
                        self.record()
                    path.write_bytes(b"restored")

    def test_no_overwrite(self):
        self.record()
        original = self.manifest.read_bytes()
        self.extra.write_bytes(b"different")
        with self.assertRaises(FileExistsError):
            self.record()
        self.assertEqual(original, self.manifest.read_bytes())

    def test_reject_same_size_corruption(self):
        self.record()
        self.extra.write_bytes(b"x" * self.extra.stat().st_size)
        with self.assertRaises(backup.BackupError):
            self.verify()

    def test_missing_extra(self):
        self.record()
        self.extra.unlink()
        with self.assertRaises(backup.BackupError):
            self.verify()

    def test_unexpected_archive(self):
        self.record()
        (self.folder / "mixed.enc").write_bytes(b"unrelated")
        with self.assertRaises(backup.BackupError):
            self.verify()

    def test_empty_and_nested_entries(self):
        self.extra.write_bytes(b"")
        with self.assertRaises(backup.BackupError):
            self.record()
        self.extra.unlink()
        self.extra.mkdir()
        with self.assertRaises(backup.BackupError):
            self.record()

    def test_manifest_outside_set(self):
        with self.assertRaises(backup.BackupError):
            backup.check_set(self.folder, self.folder / "manifest.json", create=True)

    def test_manifest_trailing_bytes(self):
        self.record()
        with self.manifest.open("ab") as stream:
            stream.write(b"extra")
        with self.assertRaises(backup.BackupError):
            self.verify()

    def test_cli_failure_is_nonzero_and_private(self):
        errors = io.StringIO()
        with patch.object(sys, "argv", ["tool", "verify", str(self.folder), str(self.manifest)]), \
                contextlib.redirect_stderr(errors):
            self.assertEqual(backup.main(), 1)
        self.assertNotIn(str(self.folder), errors.getvalue())
        self.assertNotIn("synthetic-private-data", errors.getvalue())


if __name__ == "__main__":
    unittest.main()
