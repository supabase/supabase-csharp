WARN_TOTAL=""

parse_warnings() {
  local log="$1" list="$2" codes="$3"; shift 3
  local grepf=(cat)
  if [[ $# -gt 0 ]]; then grepf=(grep -F); for p in "$@"; do grepf+=(-e "[$p]" -e "[$p::"); done; fi
  grep -E ': warning [A-Za-z]+[0-9]+:' "$log" 2>/dev/null | grep -vE ': warning NU190[1-4]:' | "${grepf[@]}" \
    | sed -E 's/ \[[^]]*\]$//; s/^[[:space:]]+//; s/^[0-9]+>//' | sort -u > "$list" || true
  WARN_TOTAL=$(wc -l < "$list" | tr -d ' ')
  grep -oE ': warning [A-Za-z]+[0-9]+:' "$list" 2>/dev/null \
    | sed -E 's/: warning ([A-Za-z]+[0-9]+):/\1/' | sort | uniq -c | sort -rn \
    | awk '{print $2" "$1}' > "$codes" || true
}

warn_verdict() {
  local codes="$1" base risen="" was code n
  base="$(bget .warnings.total)"
  if [[ -z "$base" ]]; then
    echo "PASS|||$WARN_TOTAL warning(s) — baseline established by this run"; return
  fi
  if [[ -s "$codes" ]]; then
    while read -r code n; do
      [[ -n "$code" ]] || continue
      was="$(bget ".warnings.byCode.\"$code\"")"; was="${was:-0}"
      (( n > was )) && risen+="$code ${was}→${n}; "
    done < "$codes"
  fi
  if (( WARN_TOTAL > base )) || [[ -n "$risen" ]]; then
    echo "FAIL|||warnings ${base}→${WARN_TOTAL}${risen:+ (${risen%; })}"
  elif (( WARN_TOTAL < base )); then
    echo "PASS|||$WARN_TOTAL < baseline $base — lowering baseline"
  else
    echo "PASS|||$WARN_TOTAL, at baseline"
  fi
}

merge_warnings_into_baseline() {
  jq --argjson total "$1" --argjson codes "$2" --arg now "$(date -u +%Y-%m-%dT%H:%M:%SZ)" \
    '.warnings = {total: $total, byCode: $codes} | .updated = $now' \
    "$BASELINE" > "$BASELINE.tmp" && mv "$BASELINE.tmp" "$BASELINE"
}

write_new_baseline() {
  cat > "$BASELINE" <<EOF
{
  "schema": 1,
  "package": "$PACKAGE_NAME",
  "project": "${PROJECT#$PACKAGE_DIR/}",
  "testProject": "${TEST_PROJECT#$PACKAGE_DIR/}",
  "warnings": { "total": $1, "byCode": $2 },
  "updated": "$(date -u +%Y-%m-%dT%H:%M:%SZ)"
}
EOF
}

save_baseline() {
  local base_w; base_w="$(bget .warnings.total)"
  local w="${base_w:-$WARN_TOTAL}" why=""

  [[ -n "$WARN_TOTAL" && ( -z "$base_w" || WARN_TOTAL -lt base_w ) ]] && { w="$WARN_TOTAL"; why="warnings ${base_w:-–}→$WARN_TOTAL"; }
  [[ -f "$BASELINE" && -z "$why" ]] && return

  local codes="{}"
  [[ -s "$OUT/warnings-by-code.txt" ]] && codes=$(awk \
    '{printf "%s\"%s\":%s", (NR>1?",":""), $1, $2} END{print ""}' \
    "$OUT/warnings-by-code.txt" | sed 's/^/{/; s/$/}/')

  if [[ -f "$BASELINE" ]]; then
    merge_warnings_into_baseline "$w" "$codes"
  else
    write_new_baseline "$w" "$codes"
  fi
  if [[ -z "$base_w" ]]; then
    echo "${GRN}baseline created${OFF} $BASELINE ${DIM}— commit it${OFF}"
  else
    echo "${GRN}baseline lowered${OFF} ($why) ${DIM}— commit $BASELINE${OFF}"
  fi
}
