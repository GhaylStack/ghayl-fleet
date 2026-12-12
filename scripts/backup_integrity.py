"""Record and verify an offline Fleet backup set without opening any archive."""
from __future__ import annotations

import argparse
import hashlib
import json
import os
from pathlib import Path
import stat
import sys


class BackupError(ValueError):
    """Safe diagnostics that do not include private paths or file contents."""


def fingerprint(path: Path) -> dict:
    before = path.lstat()
    if not stat.S_ISREG(before.st_mode) or not before.st_size:
        raise BackupError("Expected nonempty regular files without symbolic links.")
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        while block := stream.read(1024 * 1024):
            digest.update(block)
        size = stream.tell()
    after = path.lstat()
    if (not os.path.samestat(before, after) or before.st_mtime_ns != after.st_mtime_ns
            or size != before.st_size or size != after.st_size):
        raise BackupError("A backup changed while reading. Stop writers and retry.")
    return {"bytes": size, "sha256": digest.hexdigest()}


def inventory(files: dict[str, Path]) -> bytes:
    records = {name: fingerprint(path) for name, path in sorted(files.items())}
    return (json.dumps({"format": "fleet-backup-v1", "files": records},
                       sort_keys=True, indent=2) + "\n").encode("utf-8")


def check_set(folder: Path, manifest: Path, *, create: bool) -> int:
    if manifest.resolve().is_relative_to(folder.resolve()):
        raise BackupError("Store the trusted manifest outside the backup directory.")
    files = {path.name: path for path in folder.iterdir()}
    for required in ("pg18_alpine_data.tar.enc", "redis_data.tar.enc", "rustfs_data.tar.enc", "configuration.enc"):
        if required not in files:
            raise BackupError("Missing required backup component " + required)
    data = inventory(files)
    if create:
        # Exclusive creation prevents replacing a trusted baseline after corruption.
        descriptor = os.open(manifest, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
        with os.fdopen(descriptor, "wb") as stream:
            stream.write(data)
    else:
        if not stat.S_ISREG(manifest.lstat().st_mode):
            raise BackupError("Use a regular file for the trusted manifest.")
        with manifest.open("rb") as stream:
            if stream.read(len(data) + 1) != data:
                raise BackupError("Backup inventory or SHA-256 mismatch. Stop before restoring.")
    return len(files)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("action", choices=("record", "verify"))
    parser.add_argument("folder", type=Path, help="Flat directory of completed offline backup files")
    parser.add_argument("manifest", type=Path, help="Separate trusted manifest")
    args = parser.parse_args()
    try:
        count = check_set(args.folder, args.manifest, create=args.action == "record")
    except BackupError as error:
        print(f"FAIL {error}", file=sys.stderr)
        return 1
    except FileExistsError:
        print("FAIL Manifest already exists. Keep the original and select a fresh path.", file=sys.stderr)
        return 1
    except OSError:
        print("FAIL Check directory, manifest and file access. Do not restore.", file=sys.stderr)
        return 1
    print(f"PASS {args.action} SHA-256 for {count} files. An isolated restore drill is still required.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
