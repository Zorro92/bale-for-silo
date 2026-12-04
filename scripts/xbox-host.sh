# shellcheck shell=bash
# Finds the Xbox for the console scripts. Source it, then call xbox_host_resolve.
#
# Order: an explicit XBOX_HOST always wins (no probing). Otherwise the usual local names are tried, in order,
# and the first one whose Device Portal (port 11443) answers is used: XBOX_HOST_CANDIDATES if set, else
# "XBOX.lan XBOX.local XBOX xbox.home.arpa". A console's IPv4 address is often a dynamic DHCP lease, so a name
# that the router's DNS (or mDNS) keeps up to date is more reliable than a fixed IP. If nothing answers,
# xbox_host_resolve returns 1 and the caller prints xbox_host_help.

XBOX_HOST_DEFAULT_CANDIDATES="XBOX.lan XBOX.local XBOX xbox.home.arpa"

xbox_host_resolve() {
  if [[ -n "${XBOX_HOST:-}" ]]; then
    export XBOX_HOST
    return 0
  fi
  local candidate
  for candidate in ${XBOX_HOST_CANDIDATES:-$XBOX_HOST_DEFAULT_CANDIDATES}; do
    # Device Portal answers on HTTPS 11443 in Developer Mode, whatever app is running.
    if curl -sk --max-time 3 -o /dev/null "https://$candidate:11443/api/os/info" 2>/dev/null; then
      export XBOX_HOST="$candidate"
      return 0
    fi
  done
  return 1
}

xbox_host_help() {
  echo "Couldn't find the Xbox at ${XBOX_HOST_CANDIDATES:-$XBOX_HOST_DEFAULT_CANDIDATES}." >&2
  echo "Set XBOX_HOST to the console's name or IP (Dev Home shows it; also Settings > General > Network settings >" >&2
  echo "Advanced settings), or XBOX_HOST_CANDIDATES to the names to try. Developer Mode must be on." >&2
}

# The shared console lock (the machine-wide `xbox-lock` tool; threads take it instead of sending claim messages).
# xbox_lock_check refuses (returns 1, with who holds it) when another holder has the console; a free console or a
# missing tool passes, so the owner's own runs and other machines are unaffected. The holder name defaults to Bale.
xbox_lock_check() {
  command -v xbox-lock >/dev/null 2>&1 || return 0
  xbox-lock check "${XBOX_LOCK_HOLDER:-Bale}" || {
    echo "Console held by another thread; wait for it to release (xbox-lock status), or set XBOX_LOCK_HOLDER." >&2
    return 1
  }
}
