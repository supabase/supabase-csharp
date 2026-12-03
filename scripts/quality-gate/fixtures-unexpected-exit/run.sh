#!/usr/bin/env bash
set -uo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
LIB="$HERE/../lib"
GATE="$HERE/../gate.sh"
RUNROOT="${FIXTURE_RUNROOT:-${TMPDIR:-/tmp}/unexpected-exit-tests.$$}"

if [[ -t 1 && -z "${NO_COLOR:-}" ]]; then
  RED=$'\033[31m'; GRN=$'\033[32m'; DIM=$'\033[2m'; BLD=$'\033[1m'; OFF=$'\033[0m'
else RED=""; GRN=""; DIM=""; BLD=""; OFF=""; fi

mkdir -p "$RUNROOT"
trap '[[ -n "${FIXTURE_KEEP:-}" ]] || rm -rf "$RUNROOT"' EXIT

PASS=0; FAIL=0

script() {
  cat <<SCRIPT
set -euo pipefail
source "$LIB/common.sh"; source "$LIB/report.sh"
trap 'report_unexpected_exit \$? "\$BASH_COMMAND"' EXIT
NO_COLOR=1
$1
SCRIPT
}

check() {
  local name="$1" want_rc="$2" want_text="$3" refuse_text="$4" rc="$5" out="$6"
  local miss=""
  [[ "$rc" == "$want_rc" ]] || miss+="exit $rc, expected $want_rc; "
  [[ -z "$want_text" ]] || grep -qF -- "$want_text" "$out" || miss+="no '$want_text'; "
  [[ -z "$refuse_text" ]] || ! grep -qF -- "$refuse_text" "$out" || miss+="unexpected '$refuse_text'; "
  if [[ -z "$miss" ]]; then
    printf "  ${GRN}PASS${OFF}  %s\n" "$name"; PASS=$((PASS+1))
  else
    printf "  ${RED}FAIL${OFF}  %s\n      ${DIM}%s output: %s${OFF}\n" "$name" "$miss" "$(tr '\n' ' ' <"$out")"
    FAIL=$((FAIL+1))
  fi
}

library_case() {
  local name="$1" body="$2" want_rc="$3" want_text="$4" refuse_text="$5"
  local out="$RUNROOT/${name// /-}.log"
  bash <(script "$body") >"$out" 2>&1
  check "$name" "$want_rc" "$want_text" "$refuse_text" "$?" "$out"
}

gate_case() {
  local name="$1" want_rc="$2" want_text="$3" refuse_text="$4"; shift 4
  local out="$RUNROOT/${name// /-}.log"
  bash "$GATE" "$@" >"$out" 2>&1
  check "$name" "$want_rc" "$want_text" "$refuse_text" "$?" "$out"
}

library_case "crash in a function names the command and the last stage" \
  'add 1a "Build" blocking "Core" PASS "ok" ""
   broken() { local v; v="$(jq -r .a <<<"{bad")"; }
   broken' \
  5 'stopped unexpectedly (exit 5) on: v="$(jq -r .a <<<"{bad")"' ''
library_case "crash names the last stage reported" \
  'add 1a "Build" blocking "Core" PASS "ok" ""
   false' \
  1 'The last stage it reported: Build (Core).' ''
library_case "crash before any stage" \
  'false' \
  1 'No report was written: this is a bug in the gate.' 'The last stage'
library_case "tolerated failure stays quiet" \
  'code=$(false) || code=""
   GATE_EXITED_ON_PURPOSE=1; exit 1' \
  1 '' 'stopped unexpectedly'
library_case "die prints only its message" \
  'die "no .sln at /repo"' \
  3 'no .sln at /repo' 'stopped unexpectedly'
gate_case "gate: unknown option prints only the usage error" \
  3 'unknown option: --nope' 'stopped unexpectedly' --nope
gate_case "gate: --help stays quiet" \
  0 'Usage: gate.sh' 'stopped unexpectedly' --help

echo
if [[ $FAIL -eq 0 ]]; then
  echo "${GRN}${BLD}cases: $PASS/$((PASS+FAIL)) passed${OFF}"; exit 0
else
  echo "${RED}${BLD}cases: $FAIL/$((PASS+FAIL)) failed${OFF}"; exit 1
fi
