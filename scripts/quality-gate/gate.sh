#!/usr/bin/env bash
set -euo pipefail

SELF_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
source "$SELF_DIR/lib/common.sh"
source "$SELF_DIR/lib/report.sh"
source "$SELF_DIR/lib/warnings.sh"
source "$SELF_DIR/lib/coverage.sh"
source "$SELF_DIR/lib/stages.sh"

usage() {
  cat <<'EOF'
Usage: gate.sh [dir | project.csproj] [options]

Runs the quality gate on a package, or on every package under dir.

  (no option)            full gate
  --fast                 build, format, unit tests and public API declarations
  --part hermetic|e2e    one half of the full gate, as CI runs it
  --mutation             fail on surviving mutants on changed lines (reads a Stryker report)
  --bypass-format        report format violations without failing
  --overwrite-baseline   save lower warning counts and higher coverage to .gate-baseline.json
  --all                  run as a solution even when dir holds one package

Exit: 0 pass, 1 fail, 2 a blocking stage could not run, 3 usage or environment error.
EOF
}

PACKAGE_DIR="$PWD"; MODE="standard"; ALL=0; CLI_PROJECT=""; BYPASS_FORMAT=0; OVERWRITE_BASELINE=0
while [[ $# -gt 0 ]]; do
  case "$1" in
    --fast) MODE="fast"; shift ;;
    --mutation) MODE="mutation"; shift ;;
    --full) shift ;;
    --all)  ALL=1; shift ;;
    --bypass-format) BYPASS_FORMAT=1; shift ;;
    --overwrite-baseline) OVERWRITE_BASELINE=1; shift ;;
    --part)
      case "${2:-}" in
        hermetic|e2e) MODE="$2"; shift 2 ;;
        *) echo "--part takes hermetic or e2e, got: ${2:-nothing}" >&2; exit 3 ;;
      esac ;;
    -h|--help) usage; exit 0 ;;
    -*) echo "unknown option: $1  (try --help)" >&2; exit 3 ;;
    *)  PACKAGE_DIR="$1"; shift ;;
  esac
done

if [[ -f "$PACKAGE_DIR" ]]; then
  case "$PACKAGE_DIR" in
    *.csproj)
      CLI_PROJECT="$(cd "$(dirname "$PACKAGE_DIR")" && pwd -P)/$(basename "$PACKAGE_DIR")"
      PACKAGE_DIR="$(dirname "$PACKAGE_DIR")" ;;
    *) echo "expected a package directory or a .csproj, got a file: $PACKAGE_DIR" >&2; exit 3 ;;
  esac
elif [[ ! -d "$PACKAGE_DIR" ]]; then
  echo "no such directory: $PACKAGE_DIR" >&2; exit 3
fi
PACKAGE_DIR="$(cd "$PACKAGE_DIR" && pwd -P)"
PACKAGE_NAME="$(basename "$PACKAGE_DIR")"

have dotnet || { echo "dotnet not on PATH (DOTNET_ROOT=$DOTNET_ROOT)" >&2; exit 3; }
have jq || { echo "jq not found — required to read baselines. brew install jq" >&2; exit 3; }

CONFIG=""; _d="$PACKAGE_DIR"
while [[ "$_d" != "/" && -n "$_d" ]]; do
  [[ -f "$_d/.gate-config.json" ]] && { CONFIG="$_d/.gate-config.json"; break; }
  _d="$(dirname "$_d")"
done

discover_scope

SCOPE_OUT="$SCOPE_DIR/.gate"; SCOPE_LOGS="$SCOPE_OUT/logs"; mkdir -p "$SCOPE_LOGS"

if [[ $MULTI -eq 1 ]]; then
  echo "${DIM}$(basename "$SLN")  ·  ${#PKG_DIR[@]} packages  ·  mode=$MODE${OFF}"
else
  echo "${DIM}$SCOPE_DIR  ·  $(basename "$BUILD_TARGET")  ·  mode=$MODE${OFF}"
fi
echo

STACK_OK=0
probe_stack() {
  BASELINE="${PKG_DIR[0]}/.gate-baseline.json"
  if stack_up; then STACK_OK=1; fi
  BASELINE=""
}

if [[ "$MODE" == "mutation" ]]; then
  stage_mutation
elif [[ "$MODE" == "e2e" ]]; then
  stage_build_for_e2e
  if [[ $BUILD_OK -eq 0 ]]; then
    add 7 "E2E / acceptance" block "" SKIP "not run — build failed" ""
  else
    probe_stack
    if [[ $STACK_OK -eq 1 ]]; then stage_e2e
    else add 7 "E2E / acceptance" block "" SKIP "stack down per $STACK_CHECK — run: supabase start" "$SCOPE_LOGS/7-stack.log"; fi
  fi
else

  stage_build
  if [[ $BUILD_OK -eq 1 && "$MODE" == "standard" ]]; then probe_stack; fi

  if [[ $BUILD_OK -eq 1 ]]; then
    stage_format
    if [[ "$MODE" == "fast" ]]; then
      stage_inner_loop
    elif [[ "$MODE" == "hermetic" ]]; then
      stage_hermetic_tests
      stage_coverage
      stage_changed_line_coverage
    elif [[ $STACK_OK -eq 1 ]]; then
      stage_tests_full
      stage_coverage
      stage_changed_line_coverage
    else
      stage_inner_loop
    fi
  else
    add 1b "Format + naming"              block "" SKIP "not run — build failed" ""
    add 2  "Inner loop (Unit + Contract)" block "" SKIP "not run — build failed" ""
  fi

  if [[ $BUILD_OK -eq 1 ]]; then stage_api_sync
  else add 5a "Public API declared" block "" SKIP "not run — build failed" ""; fi
  if [[ "$MODE" != "fast" ]]; then stage_package_consumer; fi

  if [[ "$MODE" != "fast" ]]; then
    stage_security
    stage_api_diff

    if [[ $BUILD_OK -eq 0 ]]; then
      if [[ "$MODE" == "standard" ]]; then add 7 "E2E / acceptance" block "" SKIP "not run — build failed" ""; fi
      add 2b "Coverage (line, unit+contract)"  block "" SKIP "not run — build failed" ""
      add 2c "Changed-line coverage" block "" SKIP "not run — build failed" ""
    elif [[ "$MODE" == "standard" && $STACK_OK -eq 0 ]]; then
      add 7  "E2E / acceptance" block "" SKIP "stack down per $STACK_CHECK — run: supabase start" "$SCOPE_LOGS/7-stack.log"
      add 2b "Coverage (line, unit+contract)"  block "" SKIP "not measured — stack down, full run did not execute" ""
      add 2c "Changed-line coverage" block "" SKIP "not measured — stack down, full run did not execute" ""
    fi
  fi
fi

EXIT=0
for i in "${!R_ID[@]}"; do
  [[ "${R_KIND[$i]}" == "block" ]] || continue
  case "${R_STATUS[$i]}" in
    FAIL) EXIT=1 ;;
    SKIP) [[ $EXIT -eq 0 ]] && EXIT=2 ;;
  esac
done
case $EXIT in 0) V="PASS" ;; 1) V="FAIL" ;; 2) V="INCOMPLETE" ;; esac
[[ "$MODE" != "standard" && "$MODE" != "mutation" && $EXIT -eq 0 ]] && V="PARTIAL"

write_report "$V" "$EXIT"
print_verdict "$V" "$EXIT"
exit $EXIT
