#!/usr/bin/env bash
# Signs the console's saved Xbox user(s) back in through Windows Device Portal. A Developer Mode console signs out on a
# restart and after its periodic dev-mode update; launching an app then fails with HTTP 400 ("Sign in to start this app",
# 0x8004090a). Dev Mode sign-in needs no password: this only turns on users that are already on the console with
# AutoSignIn set. It never adds accounts and never prints gamertags or e-mail addresses.
#
#   XBOX_HOST=192.168.1.50 scripts/xbox-signin.sh
#
# Set XBOX_USER and XBOX_PASS too if Device Portal authentication is turned on in Dev Home. deploy-xbox.sh runs this
# before every launch.
set -euo pipefail

. "$(dirname "${BASH_SOURCE[0]}")/xbox-host.sh"
xbox_host_resolve || { xbox_host_help; exit 2; }
xbox_lock_check || exit 3
BASE="https://$XBOX_HOST:11443"
JAR="$(mktemp)"
trap 'rm -f "$JAR"' EXIT
CURL=(curl -sSk -m 20 --cookie-jar "$JAR" --cookie "$JAR")
[[ -n "${XBOX_USER:-}" ]] && CURL+=(--user "$XBOX_USER:${XBOX_PASS:-}")

USERS="$("${CURL[@]}" -f "$BASE/ext/user")"
PENDING="$(jq -c '[.Users[]? | select(.AutoSignIn == true and .SignedIn != true) | {UserId, SignedIn: true}]' <<<"$USERS")"
if [[ "$(jq length <<<"$PENDING")" == 0 ]]; then
  if [[ "$(jq '[.Users[]? | select(.SignedIn == true)] | length' <<<"$USERS")" == 0 ]]; then
    echo "No console user is signed in, and none has AutoSignIn; sign in on the console itself." >&2
    exit 1
  fi
  echo "Console user already signed in."
  exit 0
fi

# Device Portal wants its CSRF cookie echoed back as a header on every write.
"${CURL[@]}" -f -o /dev/null "$BASE/api/os/info"
# After a console restart the jar can hold two CSRF-Token cookies; send only the newest (two lines break the header).
CSRF="$(awk '$6 == "CSRF-Token" { token = $7 } END { print token }' "$JAR")"
"${CURL[@]}" -f -o /dev/null -X PUT -H "X-CSRF-Token: $CSRF" -H 'Content-Type: application/json' \
  --data "{\"Users\":$PENDING}" "$BASE/ext/user"

# Sign-in completes asynchronously; give it up to 30 s.
for _ in $(seq 1 15); do
  if "${CURL[@]}" -f "$BASE/ext/user" | jq -e '[.Users[]? | select(.AutoSignIn == true and .SignedIn != true)] | length == 0' >/dev/null; then
    echo "Signed the console user back in."
    exit 0
  fi
  sleep 2
done
echo "Sign-in requested but the console still reports a signed-out user." >&2
exit 1
