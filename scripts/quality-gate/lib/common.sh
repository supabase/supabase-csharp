export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"
export PATH="$DOTNET_ROOT:$DOTNET_ROOT/tools:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

if [[ -t 1 && -z "${NO_COLOR:-}" ]]; then
  RED=$'\033[31m'; GRN=$'\033[32m'; YEL=$'\033[33m'
  DIM=$'\033[2m'; BLD=$'\033[1m'; OFF=$'\033[0m'
else RED=""; GRN=""; YEL=""; DIM=""; BLD=""; OFF=""; fi

have() { command -v "$1" >/dev/null 2>&1; }

GATE_EXITED_ON_PURPOSE=""

die() { echo "$1" >&2; GATE_EXITED_ON_PURPOSE=1; exit 3; }

report_unexpected_exit() {
  local rc="$1" command="$2" last=""
  [[ $rc -eq 0 || -n "$GATE_EXITED_ON_PURPOSE" ]] && return 0
  if [[ -n "${R_ID+set}" && ${#R_ID[@]} -gt 0 ]]; then
    local i=$(( ${#R_ID[@]} - 1 )); last="${R_NAME[$i]}${R_PKG[$i]:+ (${R_PKG[$i]})}"
  fi
  echo "gate.sh stopped unexpectedly (exit $rc) on: $command" >&2
  echo "${last:+The last stage it reported: $last. }No report was written: this is a bug in the gate." >&2
}

bget() {
  [[ -f "$BASELINE" ]] || { echo ""; return; }
  jq -r "$1 // empty" "$BASELINE"
}

cget() {
  local v; v="$(bget "$1")"
  if [[ -z "$v" && -n "$CONFIG" ]]; then v="$(jq -r "$1 // empty" "$CONFIG")"; fi
  echo "$v"
}

RC=0
run() { local log="$1"; shift; set +e; "$@" >"$log" 2>&1; RC=$?; set -e; }

GATE_FIXTURES="scripts/quality-gate/fixtures"

count_lines() { [[ -z "$1" ]] && echo 0 || printf '%s\n' "$1" | wc -l | tr -d ' '; }

without_gate_fixtures() { grep -v "^$GATE_FIXTURES/" || true; }

is_test_project() { [[ "$(basename "$1")" == *Tests*.csproj ]]; }

solution_projects() {
  local dir; dir="$(dirname "$SLN")"
  dotnet sln "$SLN" list 2>/dev/null | tail -n +3 | tr '\\' '/' | sed '/^$/d' | while IFS= read -r p; do
    echo "$dir/$p"
  done | sort
}

first_production_project() {
  local pkg="$1" p; shift
  for p in "$@"; do
    if [[ "$p" == "$pkg/"* ]] && ! is_test_project "$p"; then echo "$p"; return 0; fi
  done
}

in_scope() { [[ "$1" == "$PACKAGE_DIR" || "$1" == "$PACKAGE_DIR/"* || "$PACKAGE_DIR" == "$1/"* ]]; }

discover_scope() {
  PKG_DIR=(); PKG_NAME=(); PKG_PROJ=(); PKG_TEST=()
  local root slns projects=() p pkg
  root="$(git -C "$PACKAGE_DIR" rev-parse --show-toplevel 2>/dev/null || echo "$PACKAGE_DIR")"; root="$(cd "$root" && pwd -P)"
  slns="$(find "$root" -maxdepth 1 -name '*.sln' 2>/dev/null | sort)"
  [[ -n "$slns" ]] || die "no .sln at $root: the gate builds the solution"
  [[ "$(count_lines "$slns")" -eq 1 ]] || die "more than one .sln at $root: $(echo $slns)"
  SLN="$slns"

  while IFS= read -r p; do [[ -n "$p" ]] && projects+=("$p"); done < <(solution_projects)
  [[ ${#projects[@]} -gt 0 ]] || die "$(basename "$SLN") lists no project"

  for p in "${projects[@]}"; do
    is_test_project "$p" || continue
    pkg="$(dirname "$(dirname "$p")")"
    in_scope "$pkg" || continue
    printf '%s\n' ${PKG_DIR[@]+"${PKG_DIR[@]}"} | grep -qxF "$pkg" && continue
    PKG_DIR+=("$pkg"); PKG_NAME+=("$(basename "$pkg")"); PKG_TEST+=("$p")
    PKG_PROJ+=("$(first_production_project "$pkg" "${projects[@]}")")
  done
  [[ ${#PKG_DIR[@]} -gt 0 ]] || die "no package with a test project under $PACKAGE_DIR in $(basename "$SLN")"
  local i
  for i in "${!PKG_DIR[@]}"; do
    [[ -n "${PKG_PROJ[$i]}" ]] || die "${PKG_NAME[$i]} has a test project but no other project in $(basename "$SLN")"
  done

  if [[ ${#PKG_DIR[@]} -eq 1 && "$PACKAGE_DIR" == "${PKG_DIR[0]}/"* ]]; then PACKAGE_DIR="${PKG_DIR[0]}"; fi
  SCOPE_DIR="$PACKAGE_DIR"
  BASELINE="${PKG_DIR[0]}/.gate-baseline.json"
}
