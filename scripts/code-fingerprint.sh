#!/usr/bin/env bash
# Prints one hash of the content of every code file (tracked or untracked, not ignored): src, tests, scripts, build files.
# Used by the final-state rule (.claude/skills/verify-phase/final-state-rule.md): equal hash before and after = no code change in between.
set -euo pipefail
cd "$(dirname "$0")/.."
git ls-files --cached --others --exclude-standard -- src tests scripts global.json 'Directory.*.props' '*.slnx' Dockerfile docker-compose.yml \
  | LC_ALL=C sort | while read -r f; do [ -f "$f" ] && shasum "$f"; done | shasum | cut -d' ' -f1
