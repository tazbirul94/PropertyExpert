#!/usr/bin/env bash
# Lists business rules (BL-xx in docs/business-logic.md) that are not yet referenced in tests/.
# A rule that only asks for README content (BL-97) counts when README.md cites it. Tests cite rules with [Property("Rule", "BL-45")] or in a comment/test name. Informational; exit 0.
cd "$(dirname "$0")/.."
all=$(grep -oE '^- (BL-[0-9]+[a-z]?)' docs/business-logic.md | sed 's/- //' | sort -u)
total=0; missing=""
for id in $all; do
  total=$((total+1))
  { grep -rqE --include='*.cs' "${id}([^0-9a-z]|$)" tests 2>/dev/null || grep -qE "${id}([^0-9a-z]|$)" README.md 2>/dev/null; } || missing="$missing $id"
done
n=$(echo $missing | wc -w | tr -d ' ')
echo "rules: $total, referenced by tests or README: $((total-n)), not yet referenced: $n"
[ "$n" -gt 0 ] && echo "not referenced:$missing"
exit 0
