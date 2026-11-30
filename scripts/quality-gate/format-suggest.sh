#!/usr/bin/env bash
set -euo pipefail

usage() {
  cat <<'EOF'
Usage: format-suggest.sh [dir] [--base-ref <ref>]

Runs dotnet format on the .cs files changed since <ref> (default: the gate's base) and
leaves the fixes uncommitted. format-master.yml commits them after a push to master.
EOF
}

SELF_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
source "$SELF_DIR/lib/common.sh"
source "$SELF_DIR/lib/stages.sh"

PACKAGE_DIR="$PWD"; ALL=0; CLI_PROJECT=""
while [[ $# -gt 0 ]]; do
  case "$1" in
    --all) ALL=1; shift ;;
    --base-ref) export GATE_FORMAT_BASE_REF="$2"; shift 2 ;;
    -h|--help) usage; exit 0 ;;
    -*) echo "unknown option: $1  (try --help)" >&2; exit 3 ;;
    *)  PACKAGE_DIR="$1"; shift ;;
  esac
done

[[ -d "$PACKAGE_DIR" ]] || { echo "no such directory: $PACKAGE_DIR" >&2; exit 3; }
PACKAGE_DIR="$(cd "$PACKAGE_DIR" && pwd -P)"
PACKAGE_NAME="$(basename "$PACKAGE_DIR")"

have dotnet || { echo "dotnet not on PATH (DOTNET_ROOT=$DOTNET_ROOT)" >&2; exit 3; }
have jq || { echo "jq not found — required by discover_scope's baseline reads. brew install jq" >&2; exit 3; }

CONFIG=""; _d="$PACKAGE_DIR"
while [[ "$_d" != "/" && -n "$_d" ]]; do
  [[ -f "$_d/.gate-config.json" ]] && { CONFIG="$_d/.gate-config.json"; break; }
  _d="$(dirname "$_d")"
done

discover_scope
SCOPE_DIR="$PACKAGE_DIR"

root="$(git -C "$SCOPE_DIR" rev-parse --show-toplevel)"
files=(); rel=""
while IFS= read -r rel; do [[ -n "$rel" && -f "$root/$rel" ]] && files+=("$rel"); done < <(changed_cs_files)

if [[ ${#files[@]} -eq 0 ]]; then
  echo "no changed .cs files in scope — nothing to format"
  exit 0
fi

for i in "${!PKG_DIR[@]}"; do
  for p in "${PKG_PROJ[$i]}" "${PKG_TEST[$i]}"; do
    pdir="$(dirname "$p")"; pdir="${pdir#$root/}"
    inc=()
    for rf in "${files[@]}"; do [[ "$rf" == "$pdir/"* ]] && inc+=("$rf"); done
    [[ ${#inc[@]} -eq 0 ]] && continue
    echo "== $p (${#inc[@]} file(s)) =="
    ( cd "$root" && dotnet format "$p" --severity warn --include "${inc[@]}" )
  done
done
