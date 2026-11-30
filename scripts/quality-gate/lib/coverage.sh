COVERAGE_EPSILON="1.0"

COV_PCT=""; COV_COVERED=""; COV_VALID=""

parse_coverage() {
  local xml="$1" covered valid
  covered="$(grep -m1 -oE 'lines-covered="[0-9]+"' "$xml" 2>/dev/null | grep -oE '[0-9]+')"
  valid="$(grep -m1 -oE 'lines-valid="[0-9]+"' "$xml" 2>/dev/null | grep -oE '[0-9]+')"
  if [[ -z "$covered" || -z "$valid" || "$valid" -eq 0 ]]; then
    COV_PCT=""; COV_COVERED=""; COV_VALID=""; return 1
  fi
  COV_COVERED="$covered"; COV_VALID="$valid"
  COV_PCT="$(awk -v c="$covered" -v v="$valid" 'BEGIN{printf "%.2f", (c/v)*100}')"
}

parse_merged_coverage() {
  local counts
  counts="$(awk '
    /<class / { match($0, /filename="[^"]+"/); file = substr($0, RSTART + 10, RLENGTH - 11) }
    /<line /  {
      match($0, /number="[0-9]+"/); n = substr($0, RSTART + 8, RLENGTH - 9)
      match($0, /hits="[0-9]+"/);   h = substr($0, RSTART + 6, RLENGTH - 7) + 0
      valid[file ":" n] = 1; if (h > 0) covered[file ":" n] = 1
    }
    END { for (k in valid) v++; for (k in covered) c++; print c + 0, v + 0 }' "$@" 2>/dev/null)"
  local covered="${counts% *}" valid="${counts#* }"
  if [[ -z "$counts" || "$valid" -eq 0 ]]; then
    COV_PCT=""; COV_COVERED=""; COV_VALID=""; return 1
  fi
  COV_COVERED="$covered"; COV_VALID="$valid"
  COV_PCT="$(awk -v c="$covered" -v v="$valid" 'BEGIN{printf "%.2f", (c/v)*100}')"
}

coverage_verdict() {
  local base; base="$(bget .coverage.hermeticLine)"
  if [[ -z "$base" ]]; then
    echo "PASS|||${COV_PCT}% line coverage (${COV_COVERED}/${COV_VALID}) — baseline established by this run"
    return
  fi
  local cmp; cmp="$(awk -v c="$COV_PCT" -v b="$base" -v e="$COVERAGE_EPSILON" \
    'BEGIN{d=c-b; if(d<0)d=-d; print (d<=e)?"eq":(c>b?"up":"down")}')"
  case "$cmp" in
    down) echo "FAIL|||line coverage ${base}%→${COV_PCT}% — regression (${COV_COVERED}/${COV_VALID} lines)" ;;
    up)   echo "PASS|||line coverage ${base}%→${COV_PCT}% — raising baseline" ;;
    *)    echo "PASS|||${COV_PCT}%, at baseline" ;;
  esac
}

save_coverage_baseline() {
  local base; base="$(bget .coverage.hermeticLine)"
  [[ -n "$COV_PCT" ]] || return 0
  if [[ -z "$base" ]] || awk -v c="$COV_PCT" -v b="$base" -v e="$COVERAGE_EPSILON" 'BEGIN{exit !(c>b+e)}'; then
    jq --argjson line "$COV_PCT" --arg now "$(date -u +%Y-%m-%dT%H:%M:%SZ)" \
      '.coverage.hermeticLine = $line | .updated = $now' "$BASELINE" > "$BASELINE.tmp" && mv "$BASELINE.tmp" "$BASELINE"
    echo "${GRN}baseline raised${OFF} (coverage ${base:-–}%→$COV_PCT%) ${DIM}— commit $BASELINE${OFF}"
  fi
}
