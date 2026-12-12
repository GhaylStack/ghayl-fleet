"""Portable CLI checks. No network calls, browser windows or Docker changes."""

import contextlib
import io
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import g


def model():
    services = {}
    for name, target, port in (("api", 8080, 8080), ("admin", 80, 8081),
                               ("dashboard", 80, 8082), ("rustfs", 9000, 9000)):
        services[name] = {"ports": [{"target": target, "published": str(port),
                                      "host_ip": "127.0.0.1"}]}
    services["api"]["environment"] = {
        "CorsOptions__AllowedOrigins__0": "http://localhost:8081",
        "CorsOptions__AllowedOrigins__1": "http://localhost:8082",
        "Storage__S3__PresignServiceUrl": "http://localhost:9000",
    }
    services["admin"]["environment"] = {
        "GHAYL_API_URL": "http://localhost:8080",
        "GHAYL_DASHBOARD_URL": "http://localhost:8082",
    }
    services["dashboard"]["environment"] = {"GHAYL_API_URL": "http://localhost:8080"}
    return {"name": "sample", "services": services}


class FleetCli(unittest.TestCase):
    def call(self, *args):
        out = io.StringIO()
        with contextlib.redirect_stdout(out), contextlib.redirect_stderr(out):
            rc = g.main(args)
        return rc, out.getvalue()

    def test_help_does_not_require_docker(self):
        with patch.object(g, "tool_env", side_effect=AssertionError):
            self.assertIn("افحص", self.call("--help")[1])
            self.assertIn("Check", self.call("--lang", "en", "--help")[1])

    def test_demo_opens_requested_language_without_docker(self):
        with patch.object(g, "tool_env", side_effect=AssertionError), patch.object(
                g.webbrowser, "open", return_value=True) as browser:
            for lang in ("ar", "en"):
                self.assertEqual(0, self.call("demo", "--lang", lang)[0])
                browser.assert_called_with("https://ghaylstack.github.io/fleet-demo/?lang=" + lang)

    def test_browser_unavailable_still_shows_url(self):
        with patch.object(g.webbrowser, "open", return_value=False):
            status, output = self.call("demo")
        self.assertEqual(status, 1)
        self.assertIn(g.DEMO + "ar", output)

    def test_doctor_reads_only_three_docker_probes(self):
        with patch.object(g, "tool_env", return_value={}), patch.object(
                g.shutil, "which", return_value="tool"), patch.object(
                g, "WINDOWS", False), patch.object(g, "probe",
                side_effect=["unix:///var/run/docker.sock", "2.31.1", "linux"]) as probe:
            self.assertEqual(0, self.call("doctor", "--lang", "en")[0])
            self.assertEqual([c.args[0][1] for c in probe.call_args_list],
                             ["context", "compose", "info"])

    def test_remote_context_rejected_before_launch_and_no_secrets(self):
        with patch.object(g, "tool_env", return_value={}), patch.object(
                g.shutil, "which", return_value="tool"), patch.object(
                g, "probe", return_value="ssh://private-value@host"), patch.object(g, "launch") as launch:
            status, output = self.call("run")
            self.assertEqual(1, status)
            self.assertNotIn("private-value", output)
            launch.assert_not_called()

    def test_windows_setup_prefers_builtin_acl_module_without_changing_parent(self):
        with patch.object(g, "WINDOWS", True), patch.dict(g.os.environ, {
            "SYSTEMROOT": "Windows", "PSMODULEPATH": "parent-pwsh-modules", "PATH": "tools"
        }, clear=True), patch.object(g.shutil, "which", return_value="docker.exe"):
            env = g.tool_env()
            entries = env["PSMODULEPATH"].split(g.os.pathsep)
            self.assertEqual(Path(entries[0]), Path("Windows/System32/WindowsPowerShell/v1.0/Modules"))
            self.assertEqual(entries[1], "parent-pwsh-modules")
            self.assertEqual(g.os.environ["PSMODULEPATH"], "parent-pwsh-modules")

    def test_failed_probes_do_not_print_diagnostics(self):
        error = subprocess.CalledProcessError(1, ["docker"], stderr=b"secret")
        with patch.object(g.subprocess, "run", side_effect=error):
            with self.assertRaisesRegex(g.Problem, "^safe$"):
                g.probe(["docker"], {}, "safe")

    def test_unexpected_bindings_are_rejected(self):
        for bad in ({"host_ip": "0.0.0.0"}, {"published": "8099"}, {"protocol": "udp"}):
            cfg = model()
            cfg["services"]["api"]["ports"][0].update(bad)
            with self.assertRaises(ValueError):
                g.endpoints(cfg)

    def test_browser_urls_cannot_include_credentials_or_paths(self):
        for value in ("http://private@localhost:8081", "http://localhost:8081/path",
                      "http://remote.example:8081", "http://127.0.0.1:8081?private"):
            cfg = model()
            cfg["services"]["api"]["environment"]["CorsOptions__AllowedOrigins__0"] = value
            with self.assertRaises(ValueError):
                g.endpoints(cfg)

    def test_existing_volume_blocks_migration(self):
        with tempfile.TemporaryDirectory() as tmp, patch.object(g, "DEPLOY", Path(tmp)), patch.object(
                g, "doctor"), patch.object(g, "tool_env", return_value={}), patch.object(
                g, "probe", side_effect=[json.dumps(model()), "volume"]), patch.object(g, "launch") as launch:
            saved = Path(tmp) / ".env"
            saved.write_text("sample")
            status, _ = self.call("run")
            self.assertEqual(status, 1)
            launch.assert_not_called()
            self.assertEqual("sample", saved.read_text())

    def test_fresh_install_delegates_to_shipped_launchers(self):
        for windows in (True, False):
            with tempfile.TemporaryDirectory() as tmp, patch.object(g, "DEPLOY", Path(tmp)), patch.object(
                    g, "WINDOWS", windows), patch.object(g, "doctor"), patch.object(
                    g, "tool_env", return_value={}), patch.object(g, "probe", return_value=json.dumps(model())), patch.object(
                    g, "launch") as launch, patch.object(g, "ready", return_value=True):
                status, output = self.call("run", "--lang", "en")
                self.assertEqual(status, 0)
                self.assertIn("http://localhost:8081", output)
                expected = [["cmd.exe", "/d", "/c", "run-local.cmd"]] if windows else [
                    ["sh", "setup.sh", "--non-interactive"],
                    g.COMPOSE + ["up", "-d", "--build"], g.COMPOSE + ["ps", "-a"]]
                self.assertEqual(expected, [c.args[0] for c in launch.call_args_list])


if __name__ == "__main__":
    unittest.main()
