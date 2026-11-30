#!/usr/bin/env bash
set -euo pipefail

usage() {
  cat <<'EOF'
Usage: mark-api-shipped.sh [dir] [--dry-run]

Moves each package's PublicAPI.Unshipped.txt entries into PublicAPI.Shipped.txt after a
release: a *REMOVED* entry deletes its Shipped line, Shipped is sorted, Unshipped is emptied.
EOF
}

HEADER="#nullable enable"

ROOT="$PWD"; DRY_RUN=0
while [[ $# -gt 0 ]]; do
  case "$1" in
    --dry-run) DRY_RUN=1; shift ;;
    -h|--help) usage; exit 0 ;;
    -*) echo "unknown option: $1  (try --help)" >&2; exit 3 ;;
    *)  ROOT="$1"; shift ;;
  esac
done
[[ -d "$ROOT" ]] || { echo "no such directory: $ROOT" >&2; exit 3; }

if [[ -t 1 && -z "${NO_COLOR:-}" ]]; then
  GRN=$'\033[32m'; YEL=$'\033[33m'; DIM=$'\033[2m'; BLD=$'\033[1m'; OFF=$'\033[0m'
else GRN=""; YEL=""; DIM=""; BLD=""; OFF=""; fi

meaningful() { grep -vx "$HEADER" -- "$1" 2>/dev/null | grep -v '^[[:space:]]*$' || true; }

MOVED=0; NOOP=0

process_package() {
  local dir="$1"
  local shipped="$dir/PublicAPI.Shipped.txt"
  local unshipped="$dir/PublicAPI.Unshipped.txt"
  local label="${dir#"$ROOT"/}"; [[ "$label" == "$dir" ]] && label="$(basename "$dir")"

  local un_body; un_body="$(meaningful "$unshipped")"
  if [[ -z "$un_body" ]]; then
    printf "  ${DIM}—    %-40s nothing to ship${OFF}\n" "$label"
    NOOP=$((NOOP+1)); return 0
  fi

  local removals additions
  removals="$(printf '%s\n' "$un_body" | grep '^\*REMOVED\*' | sed 's/^\*REMOVED\*//' || true)"
  additions="$(printf '%s\n' "$un_body" | grep -v '^\*REMOVED\*' || true)"

  local combined new_body
  combined="$(printf '%s\n%s\n' "$(meaningful "$shipped")" "$additions" | grep -v '^[[:space:]]*$' || true)"
  if [[ -n "$removals" ]]; then
    new_body="$(printf '%s\n' "$combined" | grep -vxF -f <(printf '%s\n' "$removals") || true)"
  else
    new_body="$combined"
  fi
  new_body="$(printf '%s\n' "$new_body" | LC_ALL=C sort -u | grep -v '^[[:space:]]*$' || true)"

  local n_add n_rm
  n_add="$(printf '%s\n' "$additions" | grep -c . || true)"
  n_rm="$(printf '%s\n' "$removals" | grep -c . || true)"

  if [[ "$DRY_RUN" -eq 1 ]]; then
    printf "  ${YEL}would${OFF} %-40s +%s added, -%s removed\n" "$label" "$n_add" "$n_rm"
    MOVED=$((MOVED+1)); return 0
  fi

  { printf '%s\n' "$HEADER"; printf '%s\n' "$new_body"; } > "$shipped"
  printf '%s\n' "$HEADER" > "$unshipped"
  printf "  ${GRN}ship ${OFF} %-40s +%s added, -%s removed\n" "$label" "$n_add" "$n_rm"
  MOVED=$((MOVED+1))
}

found=0
while IFS= read -r un; do
  found=1
  dir="$(dirname "$un")"
  [[ -f "$dir/PublicAPI.Shipped.txt" ]] || {
    echo "  skip $dir — Unshipped present but no Shipped file" >&2; continue; }
  process_package "$dir"
done < <(find "$ROOT" -name 'PublicAPI.Unshipped.txt' \
  -not -path '*/obj/*' -not -path '*/bin/*' 2>/dev/null | LC_ALL=C sort)

if [[ "$found" -eq 0 ]]; then
  echo "no PublicAPI.Unshipped.txt found under $ROOT" >&2; exit 3
fi

echo
verb=$([[ "$DRY_RUN" -eq 1 ]] && echo "would ship" || echo "shipped")
echo "${BLD}mark-api-shipped: $verb $MOVED package(s), $NOOP with nothing to ship${OFF}"
