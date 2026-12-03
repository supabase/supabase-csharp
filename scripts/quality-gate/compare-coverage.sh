#!/usr/bin/env bash
set -euo pipefail

usage() {
  cat <<'EOF_USAGE'
Usage: compare-coverage.sh <master.json> <change.json>

Compares the .gate/coverage.json of a change with master's. Fails when a package's
unit-test line coverage is more than 0.5 point below master's, or wasn't measured.
A package master doesn't have passes.
EOF_USAGE
}

[[ $# -eq 2 ]] || { usage; exit 3; }
MASTER="$1"; CHANGE="$2"

command -v jq >/dev/null 2>&1 || { echo "jq not found" >&2; exit 3; }
[[ -f "$MASTER" ]] || { echo "no coverage from master at $MASTER" >&2; exit 3; }
[[ -f "$CHANGE" ]] || { echo "no coverage from this change at $CHANGE" >&2; exit 3; }

result="$(jq -rn --slurpfile master "$MASTER" --slurpfile change "$CHANGE" '
  ($master[0]) as $m | ($change[0]) as $c
  | ($m | keys[]) as $package
  | if $c[$package] == null then "LOWER: \($package) not measured (master: \($m[$package].line)%)"
    elif $c[$package].line < $m[$package].line - 0.5 then "LOWER: \($package) \($m[$package].line)% -> \($c[$package].line)%"
    else "ok: \($package) \($m[$package].line)% -> \($c[$package].line)%"
    end')"
echo "$result"

if grep -q '^LOWER: ' <<<"$result"; then
  echo "Coverage fell more than 0.5 point below master: restore the tests, or test what the change left uncovered."
  exit 1
fi
