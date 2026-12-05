#!/usr/bin/env python3
"""Run a command against a disposable, password-protected native PostgreSQL cluster.

Use for development/acceptance when Docker is unavailable. The command inherits
FLEET_TEST_CONNECTION and DatabaseOptions__ConnectionString; no secret is printed.
Set FLEET_POSTGRES_BIN to the directory containing initdb, pg_ctl and createdb.
"""

from __future__ import annotations

import os
from pathlib import Path
import secrets
import shutil
import socket
import subprocess
import sys
import tempfile


def main() -> int:
    command = sys.argv[1:]
    if command[:1] == ["--"]:
        command = command[1:]
    if not command:
        print("Usage: python3 scripts/with-postgres.py -- <command> [arguments]", file=sys.stderr)
        return 2
    bin_dir = os.environ.get("FLEET_POSTGRES_BIN", "")

    def executable(name: str) -> str:
        path = str(Path(bin_dir) / name) if bin_dir else shutil.which(name)
        if not path or not Path(path).is_file():
            raise RuntimeError(f"PostgreSQL executable {name} unavailable; set FLEET_POSTGRES_BIN")
        return path

    pg_ctl = executable("pg_ctl")
    initdb = executable("initdb")
    createdb = executable("createdb")
    with socket.socket() as probe:
        probe.bind(("127.0.0.1", 0))
        port = probe.getsockname()[1]
    with tempfile.TemporaryDirectory(prefix="ghayl-fleet-pg-") as temporary:
        root = Path(temporary)
        password = secrets.token_hex(24)
        pwfile = root / "password"
        pwfile.write_text(password, encoding="utf-8")
        pwfile.chmod(0o600)
        data = root / "data"
        env = {**os.environ, "PGPASSWORD": password}
        subprocess.run(
            [initdb, "-D", str(data), "-U", "fleet", "--auth=scram-sha-256",
             "--pwfile=" + str(pwfile), "--encoding=UTF8", "--locale=C"],
            check=True, env=env, stdout=subprocess.DEVNULL,
        )
        started = False
        try:
            subprocess.run(
                [pg_ctl, "-D", str(data), "-l", str(root / "postgres.log"),
                 "-o", f"-h 127.0.0.1 -p {port} -c unix_socket_directories=''", "-w", "start"],
                check=True, env=env, stdout=subprocess.DEVNULL,
            )
            started = True
            subprocess.run(
                [createdb, "-h", "127.0.0.1", "-p", str(port), "-U", "fleet", "ghaylfleet_acceptance"],
                check=True, env=env,
            )
            connection = (
                f"Host=127.0.0.1;Port={port};Database=ghaylfleet_acceptance;"
                f"Username=fleet;Password={password};GSS Encryption Mode=Disable"
            )
            env["FLEET_TEST_CONNECTION"] = connection
            env["DatabaseOptions__ConnectionString"] = connection
            env["DatabaseOptions__Provider"] = "POSTGRESQL"
            print(f"Disposable PostgreSQL is ready on localhost:{port}.", flush=True)
            return subprocess.run(command, env=env, check=False).returncode
        finally:
            if started:
                subprocess.run([pg_ctl, "-D", str(data), "-m", "fast", "-w", "stop"],
                               env=env, check=False, stdout=subprocess.DEVNULL)


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except (RuntimeError, subprocess.CalledProcessError) as error:
        print(str(error), file=sys.stderr)
        raise SystemExit(1)
