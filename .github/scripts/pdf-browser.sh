#!/usr/bin/env bash
# Ubuntu restricts user namespaces. Chromium needs them to start its own sandbox.
# Scope the profile to the installed browser on this disposable hosted runner.
# https://chromium.googlesource.com/chromium/src/+/main/docs/security/apparmor-userns-restrictions.md
set -euo pipefail
if [[ ! -r /proc/sys/kernel/apparmor_restrict_unprivileged_userns ]] ||
   [[ $(cat /proc/sys/kernel/apparmor_restrict_unprivileged_userns) != 1 ]]; then
  exit 0
fi

source_dir="${PLAYWRIGHT_BROWSERS_PATH:-$HOME/.cache/ms-playwright}"
target=/opt/ghayl-fleet-playwright
sudo install -d -m 0755 "$target"
sudo cp -a "$source_dir/." "$target/"
sudo chown -R root:root "$target"
sudo chmod -R go-w "$target"

count=0
while IFS= read -r -d '' browser; do
  [[ "$browser" =~ ^/opt/ghayl-fleet-playwright/[A-Za-z0-9._/-]+$ ]] || exit 1
  count=$((count + 1))
  profile="ghayl-fleet-chromium-$count"
  sudo apparmor_parser -r <<PROFILE
abi <abi/4.0>,
include <tunables/global>
profile $profile "$browser" flags=(unconfined) {
  userns,
}
PROFILE
done < <(find "$target" -type f \( -name chrome -o -name chrome-headless-shell -o -name headless_shell \) -print0)
test "$count" -gt 0
echo "PLAYWRIGHT_BROWSERS_PATH=$target" >> "$GITHUB_ENV"
