#!/usr/bin/env bash
# Measured time tracking for docs/development-log.md.
#   scripts/turn-time.sh start   -> records the turn start (first command of a working turn)
#   scripts/turn-time.sh end     -> prints start, end and minutes (rounded up, minimum 1)
# The start marker is local state (git-ignored).
set -euo pipefail
marker="$(cd "$(dirname "$0")/.." && pwd)/.claude/.turn-start"
case "${1:-}" in
  start)
    date +%s > "$marker"
    echo "start $(date '+%H:%M:%S')"
    ;;
  end)
    [ -f "$marker" ] || { echo "no start marker: run 'scripts/turn-time.sh start' first" >&2; exit 1; }
    s=$(cat "$marker"); e=$(date +%s)
    m=$(( (e - s + 59) / 60 )); [ "$m" -lt 1 ] && m=1
    echo "start $(date -r "$s" '+%H:%M:%S')  end $(date -r "$e" '+%H:%M:%S')  minutes $m"
    ;;
  *) echo "usage: $0 start|end" >&2; exit 2 ;;
esac
