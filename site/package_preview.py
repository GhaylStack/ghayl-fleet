"""Produce a deterministic private ZIP. Never include checkout extras or captures."""
from argparse import ArgumentParser
from pathlib import Path
from tempfile import TemporaryDirectory
from zipfile import ZipFile, ZipInfo
from hashlib import sha256

from stage import BASE, stage


def package(output):
    with TemporaryDirectory() as tmp:
        root = Path(tmp)
        stage(root, 8787)
        (root / "PREVIEW.txt").write_bytes((
            "Private review only. Extract this ZIP into an empty folder. From that folder run "
            "python -m http.server 8787 --bind 127.0.0.1 and open "
            f"http://127.0.0.1:8787{BASE}\n"
        ).encode())
        with ZipFile(output, "x") as archive:
            for path in sorted(p for p in root.rglob("*") if p.is_file()):
                info = ZipInfo(path.relative_to(root).as_posix(), (1980, 1, 1, 0, 0, 0))
                info.create_system = 3
                info.external_attr = 0o100644 << 16
                archive.writestr(info, path.read_bytes())
    print(sha256(output.read_bytes()).hexdigest(), output)


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    package(parser.parse_args().output)
