"""Run against a disposable installed Android build attached to adb.

Set ANDROID_SERIAL, MOBILE_TEST_PACKAGE, MOBILE_FIXTURE_TENANT, MOBILE_FIXTURE_EMAIL
and MOBILE_FIXTURE_PASSWORD. Launch the app at its signed-out screen in English.
"""
import os
import re
import shlex
import subprocess
import time
import xml.etree.ElementTree as ET

serial = os.environ["ANDROID_SERIAL"]
package = os.environ["MOBILE_TEST_PACKAGE"]
if not re.fullmatch(r"[A-Za-z][\w.]+", package):
    raise ValueError("Invalid application ID")


def shell(*args):
    result = subprocess.run(
        ["adb", "-s", serial, "shell", " ".join(shlex.quote(arg) for arg in args)],
        stdout=subprocess.PIPE, stderr=subprocess.PIPE, check=False, timeout=30,
    )
    if result.returncode:
        raise RuntimeError("Android shell operation failed")
    return result.stdout.decode("utf-8", "replace")


def nodes():
    shell("uiautomator", "dump", "/sdcard/mobile-acceptance.xml")
    return list(ET.fromstring(shell("cat", "/sdcard/mobile-acceptance.xml")).iter("node"))


def control(label, kind=None, scroll=False):
    for _ in range(12):
        for item in nodes():
            if label in (item.get("text"), item.get("content-desc")) and (
                not kind or item.get("class", "").endswith(kind)
            ):
                return item
        if scroll:
            shell("input", "swipe", "500", "1550", "500", "600", "450")
        time.sleep(0.35)
    raise AssertionError("Missing control " + label)


def tap(label, kind="Button", scroll=False):
    bounds = control(label, kind, scroll).get("bounds")
    x, y, right, bottom = map(int, re.findall(r"\d+", bounds))
    shell("input", "tap", str((x + right) // 2), str((y + bottom) // 2))


def field(label, value):
    tap(label, "EditText")
    shell("input", "text", value.replace(" ", "%s"))
    shell("input", "keyevent", "4")


field("Organization", os.environ["MOBILE_FIXTURE_TENANT"])
field("Email", os.environ["MOBILE_FIXTURE_EMAIL"])
field("Password", os.environ["MOBILE_FIXTURE_PASSWORD"])
tap("Sign in")
control("Workspace")
tap("Account")
tap("Dark")
tap("العربية")
control("المظهر")
tap("Português")
control("Aparência")
tap("English")
tap("Light")
shell("input", "keyevent", "3")
shell("monkey", "-p", package, "1")
control("Appearance")
tap("Switch organization", scroll=True)
control("Organization", "EditText")
shell("rm", "-f", "/sdcard/mobile-acceptance.xml")
print("PASS Android sign-in, preferences, foreground restore and tenant switch")
