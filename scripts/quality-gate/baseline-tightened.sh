#!/usr/bin/env bash
set -euo pipefail

usage() {
  cat <<'EOF'
Usage: baseline-tightened.sh <before.json> <after.json>

Fails when a package's .gate-baseline.json allows more warnings or less coverage than
before, changes the package or project it names, or was deleted. A new baseline passes.
EOF
}

[[ $# -eq 2 ]] || { usage; exit 3; }
BEFORE="$1"; AFTER="$2"

command -v jq >/dev/null 2>&1 || { echo "jq not found" >&2; exit 3; }

[[ -f "$BEFORE" ]] || { echo "new baseline: nothing to compare"; exit 0; }
[[ -f "$AFTER" ]] || { echo "LOOSENED: baseline deleted"; exit 1; }

loosenings="$(jq -rn --slurpfile before "$BEFORE" --slurpfile after "$AFTER" '
  ($before[0]) as $b | ($after[0]) as $a
  | [
      ( ["schema", "package", "project", "testProject"][]
        | select($b[.] != null and $a[.] != $b[.])
        | "\(.) changed: \($b[.]) -> \($a[.])" ),
      ( select($b.warnings.total != null
               and (($a.warnings.total // infinite) > $b.warnings.total))
        | "warnings.total rose: \($b.warnings.total) -> \($a.warnings.total)" ),
      ( ($a.warnings.byCode // {}) | to_entries[]
        | select(.value > ($b.warnings.byCode[.key] // 0))
        | "warnings.byCode.\(.key) rose: \($b.warnings.byCode[.key] // 0) -> \(.value)" ),
      ( select($b.coverage.hermeticLine != null
               and (($a.coverage.hermeticLine // -1) < $b.coverage.hermeticLine))
        | "coverage.hermeticLine fell: \($b.coverage.hermeticLine) -> \($a.coverage.hermeticLine)" )
    ]
  | .[]
')"

if [[ -n "$loosenings" ]]; then
  while IFS= read -r line; do echo "LOOSENED: $line"; done <<<"$loosenings"
  exit 1
fi
echo "tightened or unchanged"
