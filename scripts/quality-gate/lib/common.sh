export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"
export PATH="$DOTNET_ROOT:$DOTNET_ROOT/tools:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

if [[ -t 1 && -z "${NO_COLOR:-}" ]]; then
  RED=$'\033[31m'; GRN=$'\033[32m'; YEL=$'\033[33m'
  DIM=$'\033[2m'; BLD=$'\033[1m'; OFF=$'\033[0m'
else RED=""; GRN=""; YEL=""; DIM=""; BLD=""; OFF=""; fi

have() { command -v "$1" >/dev/null 2>&1; }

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

find_production_project() {
  find "$1" -name '*.csproj' -not -name '*Tests*' \
    -not -path '*/bin/*' -not -path '*/obj/*' \
    -not -path '*/scripts/quality-gate/fixtures/*' 2>/dev/null | sort | head -n1
}
find_test_project() {
  find "$1" \( -name '*Tests*.csproj' -o -name '*.Tests.csproj' \) \
    -not -path '*/bin/*' -not -path '*/obj/*' \
    -not -path '*/scripts/quality-gate/fixtures/*' 2>/dev/null | sort -u | head -n1
}
all_test_projects() {
  find "$1" -name '*Tests*.csproj' -o -name '*.Tests.csproj' 2>/dev/null \
    | grep -v '/bin/\|/obj/\|/scripts/quality-gate/fixtures/' | sort -u
}

discover_scope() {
  BASELINE="$PACKAGE_DIR/.gate-baseline.json"
  PKG_DIR=(); PKG_NAME=(); PKG_PROJ=(); PKG_TEST=()
  MULTI=0; SLN=""

  local _bpkg_test; _bpkg_test="$(bget .testProject)"
  [[ -n "$_bpkg_test" ]] && _bpkg_test="$PACKAGE_DIR/$_bpkg_test"

  if [[ -n "$_bpkg_test" && -f "$_bpkg_test" ]]; then
    MULTI=0
  else
    local _dirs=() _seen="" t p
    while IFS= read -r t; do
      [[ -n "$t" ]] || continue
      p="$(cd "$(dirname "$(dirname "$t")")" && pwd -P)"
      case "$_seen" in *"|$p|"*) ;; *) _seen="$_seen|$p|"; _dirs+=("$p") ;; esac
    done < <(all_test_projects "$PACKAGE_DIR")
    if [[ ${#_dirs[@]} -gt 1 || ( $ALL -eq 1 && ${#_dirs[@]} -ge 1 ) ]]; then
      MULTI=1; PKG_DIR=("${_dirs[@]}")
    fi
  fi

  if [[ $MULTI -eq 1 ]]; then
    SCOPE_DIR="$PACKAGE_DIR"
    local _sroot; _sroot="$(git -C "$SCOPE_DIR" rev-parse --show-toplevel 2>/dev/null || echo "$SCOPE_DIR")"
    SLN="$(find "$_sroot" -maxdepth 1 -name '*.sln' 2>/dev/null | sort | head -n1)"
    [[ -f "$SLN" ]] || { echo "solution mode needs a .sln at $_sroot, none found" >&2; exit 3; }
    local p
    for p in "${PKG_DIR[@]}"; do
      PKG_NAME+=("$(basename "$p")")
      PKG_PROJ+=("$(find_production_project "$p")")
      PKG_TEST+=("$(find_test_project "$p")")
    done
    BUILD_TARGET="$SLN"; SCAN_TARGET="$SLN"
  else
    SCOPE_DIR="$PACKAGE_DIR"
    local _proj _test
    _proj="$(bget .project)"; [[ -n "$_proj" ]] && _proj="$PACKAGE_DIR/$_proj"
    [[ -f "${_proj:-}"      ]] || _proj="$(find_production_project "$PACKAGE_DIR")"
    [[ -n "$CLI_PROJECT"    ]] && _proj="$CLI_PROJECT"
    _test="${_bpkg_test:-}"
    [[ -f "${_test:-}"      ]] || _test="$(find_test_project "$PACKAGE_DIR")"
    [[ -f "${_test:-}"      ]] || { echo "no test project found under $PACKAGE_DIR — set testProject in $BASELINE" >&2; exit 3; }
    [[ -f "${_proj:-}"      ]] || { echo "no production project found under $PACKAGE_DIR — set production project in $BASELINE" >&2; exit 3; }
    PKG_DIR=("$PACKAGE_DIR"); PKG_NAME=("$PACKAGE_NAME"); PKG_PROJ=("$_proj"); PKG_TEST=("$_test")
    BUILD_TARGET="$_test"; SCAN_TARGET="$_proj"
  fi
}
