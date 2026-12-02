#!/usr/bin/env bash
set -uo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
COMPARE="$HERE/../compare-coverage.sh"
RUNROOT="${FIXTURE_RUNROOT:-${TMPDIR:-/tmp}/compare-coverage-tests.$$}"

command -v jq >/dev/null || { echo "jq required" >&2; exit 3; }

if [[ -t 1 && -z "${NO_COLOR:-}" ]]; then
  RED=$'\033[31m'; GRN=$'\033[32m'; DIM=$'\033[2m'; BLD=$'\033[1m'; OFF=$'\033[0m'
else RED=""; GRN=""; DIM=""; BLD=""; OFF=""; fi

mkdir -p "$RUNROOT"
trap '[[ -n "${FIXTURE_KEEP:-}" ]] || rm -rf "$RUNROOT"' EXIT

PASS=0; FAIL=0

coverage_case() {
  local name="$1" expected="$2" master="$3" change="$4"
  local dir="$RUNROOT/${name// /-}"
  mkdir -p "$dir"
  printf '%s' "$master" >"$dir/master.json"
  printf '%s' "$change" >"$dir/change.json"

  bash "$COMPARE" "$dir/master.json" "$dir/change.json" >"$dir/out.log" 2>&1
  local rc=$?
  local verdict="error (exit $rc): $(tr '\n' ' ' <"$dir/out.log")"
  [[ $rc -eq 0 ]] && verdict=kept
  [[ $rc -eq 1 ]] && grep -q '^LOWER: ' "$dir/out.log" && verdict=lower

  if [[ "$expected" == "$verdict" ]]; then
    printf "  ${GRN}PASS${OFF}  %s\n" "$name"; PASS=$((PASS+1))
  else
    printf "  ${RED}FAIL${OFF}  %s\n      ${DIM}expected: %s${OFF}\n      ${DIM}actual:   %s${OFF}\n" \
      "$name" "$expected" "$verdict"
    FAIL=$((FAIL+1))
  fi
}

MASTER='{"Gotrue":{"line":80.04,"covered":2249,"valid":2810},"Core":{"line":100,"covered":364,"valid":364}}'
with() { jq -c "$1" <<<"$MASTER"; }

coverage_case "unchanged"                 kept  "$MASTER" "$MASTER"
coverage_case "raised"                    kept  "$MASTER" "$(with '.Gotrue.line = 81.2')"
coverage_case "fell by half a point"      kept  "$MASTER" "$(with '.Gotrue.line = 79.54')"
coverage_case "fell by more than half"    lower "$MASTER" "$(with '.Gotrue.line = 79.53')"
coverage_case "fully covered package fell" lower "$MASTER" "$(with '.Core.line = 99.4')"
coverage_case "package not measured"      lower "$MASTER" "$(with 'del(.Core)')"
coverage_case "new package"               kept  "$MASTER" "$(with '.Storage = {"line":10,"covered":1,"valid":10}')"

echo
if [[ $FAIL -eq 0 ]]; then
  echo "${GRN}${BLD}cases: $PASS/$((PASS+FAIL)) passed${OFF}"; exit 0
else
  echo "${RED}${BLD}cases: $FAIL/$((PASS+FAIL)) failed${OFF}"; exit 1
fi
