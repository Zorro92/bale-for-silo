#!/usr/bin/env bash
# Waits while the Xbox installs a system update. During an update Device Portal lists XUpdMgr.exe / XUpdRun.exe and app
# launches fail with HTTP 400 (0x80040904, "Failed to launch the application"); the console may also restart and stop
# answering for a while. This polls Device Portal's process list and returns once it answers and neither updater runs.
#
#   XBOX_HOST=192.168.1.50 scripts/xbox-wait-update.sh            # wait up to 90 minutes
#   XBOX_HOST=192.168.1.50 scripts/xbox-wait-update.sh --check    # one look: exit 0 idle, 3 updating, 4 unreachable
#   UPDATE_WAIT_MINUTES=120 XBOX_HOST=... scripts/xbox-wait-update.sh
#
# Exit codes: 0 no update running, 2 still updating at the time limit, 3/4 for --check as above.
set -uo pipefail

: "${XBOX_HOST:?Set XBOX_HOST to the Xbox IP (shown in Dev Home)}"
BASE="https://$XBOX_HOST:11443"
CURL=(curl -sSk -m 15)
[[ -n "${XBOX_USER:-}" ]] && CURL+=(--user "$XBOX_USER:${XBOX_PASS:-}")

# Prints "idle", "updating" or "unreachable".
state() {
  local processes
  processes="$("${CURL[@]}" -f "$BASE/api/resourcemanager/processes" 2>/dev/null)" || { echo unreachable; return; }
  if jq -e '[.Processes[]?.ImageName | ascii_downcase | select(. == "xupdmgr.exe" or . == "xupdrun.exe")] | length > 0' \
       <<<"$processes" >/dev/null 2>&1; then
    echo updating
  else
    echo idle
  fi
}

if [[ "${1:-}" == "--check" ]]; then
  case "$(state)" in idle) echo "No system update running."; exit 0 ;;
    updating) echo "A system update is installing."; exit 3 ;;
    *) echo "Device Portal is not answering."; exit 4 ;; esac
fi

deadline=$(( $(date +%s) + ${UPDATE_WAIT_MINUTES:-90} * 60 ))
last=""
while :; do
  now="$(state)"
  [[ "$now" != "$last" ]] && echo "$(date +%H:%M:%S) $now"
  last="$now"
  if [[ "$now" == idle ]]; then
    echo "No system update running."
    exit 0
  fi
  if (( $(date +%s) >= deadline )); then
    echo "Still $now after ${UPDATE_WAIT_MINUTES:-90} minutes; check the console (it may want a restart confirmed)." >&2
    exit 2
  fi
  sleep 30
done
