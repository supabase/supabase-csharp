R_ID=(); R_NAME=(); R_KIND=(); R_PKG=(); R_STATUS=(); R_DETAIL=(); R_LOG=()
_LAST_PHASE=""

_badge() { case "$1" in
  PASS) printf '%s' "${GRN}PASS${OFF}" ;; FAIL) printf '%s' "${RED}FAIL${OFF}" ;;
  *)    printf '%s' "${YEL}SKIP${OFF}" ;; esac; }
_label() { [[ "$2" == non-blocking ]] && printf '%s (non-blocking)' "$1" || printf '%s' "$1"; }

emit_row() {
  local b; b="$(_badge "$4")"
  if [[ $MULTI -eq 1 ]]; then
    if [[ "$1" != "$_LAST_PHASE" ]]; then
      _LAST_PHASE="$1"; printf '  %s\n' "$(_label "$1" "$2")"
    fi
    if [[ -n "$3" ]]; then printf '        %s %-11s %s\n' "$b" "$3" "${DIM}$5${OFF}"
    else                   printf '        %s %s\n'       "$b"       "${DIM}$5${OFF}"; fi
  else
    printf '  %s %-28s %s\n' "$b" "$(_label "$1" "$2")" "${DIM}$5${OFF}"
  fi
}

add() {
  R_ID+=("$1"); R_NAME+=("$2"); R_KIND+=("$3"); R_PKG+=("$4")
  R_STATUS+=("$5"); R_DETAIL+=("$6"); R_LOG+=("${7:-}")
  emit_row "$2" "$3" "$4" "$5" "$6"
}

statuses_of() { local i; for i in "${!R_ID[@]}"; do
  [[ "${R_ID[$i]}" == "$1" ]] && echo "${R_STATUS[$i]}"; done; }

esc() { sed -e 's/\\/\\\\/g' -e 's/"/\\"/g' <<<"$1" | tr -d '\n'; }

write_report() {
  { echo '{'
    if [[ $MULTI -eq 1 ]]; then echo "  \"solution\": \"$(basename "$SLN")\", \"mode\": \"$MODE\","
    else                        echo "  \"package\": \"${PKG_NAME[0]}\", \"mode\": \"$MODE\","; fi
    echo "  \"logsRelativeTo\": \"<scope>\","
    echo "  \"timestamp\": \"$(date -u +%Y-%m-%dT%H:%M:%SZ)\","
    echo "  \"verdict\": \"$1\", \"exitCode\": $2,"
    echo '  "stages": ['
    local i last=$(( ${#R_ID[@]} - 1 ))
    for i in "${!R_ID[@]}"; do
      printf '    { "id": "%s", "name": "%s", "package": "%s", "kind": "%s", "status": "%s", "detail": "%s", "log": "%s" }%s\n' \
        "${R_ID[$i]}" "$(esc "${R_NAME[$i]}")" "$(esc "${R_PKG[$i]}")" "${R_KIND[$i]}" "${R_STATUS[$i]}" \
        "$(esc "${R_DETAIL[$i]}")" "$(esc "${R_LOG[$i]#$SCOPE_DIR/}")" \
        "$([[ $i -lt $last ]] && echo ,)"
    done
    echo '  ]'; echo '}'
  } > "$SCOPE_OUT/report.json"
}

print_verdict() {
  echo
  case "$1" in
    PASS)       echo "${GRN}${BLD}GATE: PASS${OFF} (exit 0) — blocking stages passed; non-blocking stages are for review." ;;
    PARTIAL)    echo "${YEL}${BLD}GATE: PARTIAL${OFF} (exit 0) — mode=$MODE, a subset of the gate. Re-run without --fast or --part before a PR." ;;
    INCOMPLETE) echo "${YEL}${BLD}GATE: INCOMPLETE${OFF} (exit 2) — a blocking stage could not run. Unverified ≠ verified." ;;
    FAIL)       echo "${RED}${BLD}GATE: FAIL${OFF} (exit 1) — fix the cause, not the check: no #pragma disable, no"
                echo "severity downgrade, no re-categorising to dodge the filter, no deleting a red test." ;;
  esac
  echo "${DIM}report: $SCOPE_OUT/report.json${OFF}"
}
