#!/usr/bin/env bash
# Appends one real output to docs/ai/responses.md, linked to its prompt in docs/ai/prompts.md.
#   scripts/log-response.sh <prompt number> "<label>" [file]     (content from the file, or from stdin when omitted or "-")
# Labels: "Reply" (the final answer to the user), "Reviewer: bl-verifier", "Reviewer: arch-reviewer", "Verification: <what ran>".
# The content is stored verbatim and never edited; nothing is generated here. A prompt that is not in prompts.md is refused,
# so an entry cannot point at a prompt that does not exist.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
[ $# -ge 2 ] || { echo "usage: $0 <prompt number> \"<label>\" [file|-]" >&2; exit 2; }
n="$1"; label="$2"; src="${3:--}"
prompts="$root/docs/ai/prompts.md"; out="$root/docs/ai/responses.md"

heading=$(grep -E "^## Prompt $n: " "$prompts" | head -1 || true)
[ -n "$heading" ] || { echo "Prompt $n is not in docs/ai/prompts.md: log the prompt first" >&2; exit 1; }
# GitHub anchor: lower case, ':' removed, spaces to '-'
anchor=$(echo "${heading#\#\# }" | tr 'A-Z' 'a-z' | tr -d ':~' | tr ' ' '-')

content=$(if [ "$src" = "-" ]; then cat; else cat "$src"; fi)
[ -n "$content" ] || { echo "empty content: nothing to log" >&2; exit 1; }

# A fence longer than any backtick run inside the content, so the content cannot close it early.
longest=$(printf '%s' "$content" | grep -o '`*' | awk '{ if (length($0) > m) m = length($0) } END { print m + 0 }')
fence=$(printf '`%.0s' $(seq 1 $(( longest > 2 ? longest + 1 : 3 ))))

last=$(grep -E '^## Response to Prompt ' "$out" | tail -1 || true)
{
  if [[ "$last" != "## Response to Prompt $n "* ]]; then
    printf '\n---\n\n## Response to Prompt %s (%s)\n\n[Prompt %s](prompts.md#%s)\n' "$n" "${heading#*: }" "$n" "$anchor"
  fi
  printf '\n### %s (logged %s)\n\n%stext\n%s\n%s\n' "$label" "$(date '+%H:%M:%S')" "$fence" "$content" "$fence"
} >> "$out"
echo "logged: Prompt $n / $label"
