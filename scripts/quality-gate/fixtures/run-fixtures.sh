#!/usr/bin/env bash
set -uo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
GATE="$HERE/../gate.sh"
BASE="$HERE/_base"
RUNROOT="${FIXTURE_RUNROOT:-${TMPDIR:-/tmp}/gate-fixtures.$$}"

command -v jq >/dev/null || { echo "jq required" >&2; exit 3; }
[[ -f "$GATE" ]] || { echo "gate.sh not found at $GATE" >&2; exit 3; }

if [[ -t 1 && -z "${NO_COLOR:-}" ]]; then
  RED=$'\033[31m'; GRN=$'\033[32m'; DIM=$'\033[2m'; BLD=$'\033[1m'; OFF=$'\033[0m'
else RED=""; GRN=""; DIM=""; BLD=""; OFF=""; fi

fixtures=()
if [[ $# -gt 0 ]]; then
  for n in "$@"; do fixtures+=("$HERE/$n"); done
else
  for d in "$HERE"/*/; do
    [[ -f "$d/expect.json" ]] && fixtures+=("${d%/}")
  done
fi

mkdir -p "$RUNROOT"
trap 'stop_supabase_stand_ins; [[ -n "${FIXTURE_KEEP:-}" ]] || rm -rf "$RUNROOT"' EXIT

PASS=0; FAIL=0

miss=""
assert() {
  local label="$1" exp="$2" act="$3"
  if [[ "$exp" != "$act" ]]; then
    miss+="      ${RED}✗${OFF} $label: expected ${BLD}$exp${OFF}, got ${BLD}$act${OFF}\n"
    return 1
  fi
  return 0
}

run_fixture() {
  local fx="$1"
  name="$(basename "$fx")"
  exp="$fx/expect.json"
  [[ -f "$exp" ]] || { echo "${RED}no expect.json for $name${OFF}"; return 1; }

  work="$RUNROOT/$name"
  rm -rf "$work"
  cp -R "$BASE" "$work"

  [[ -d "$fx/base" ]] && cp -R "$fx/base/." "$work/"
  git -C "$work" init -q -b main
  git -C "$work" -c user.email=fixture@gate -c user.name=fixture add -A
  git -C "$work" -c user.email=fixture@gate -c user.name=fixture commit -q -m "clean base"
  [[ -d "$fx/overlay" ]] && cp -R "$fx/overlay/." "$work/"

  mode="$(jq -r '.mode // ""' "$exp")"
  target="$work$(jq -r '.target // "" | if . == "" then "" else "/" + . end' "$exp")"
  run_log="$work/.run.log"

  point_at_stand_in "$fx" "$target"
  bl="$target/.gate-baseline.json"
  bl_before="$(cat "$bl" 2>/dev/null || echo __ABSENT__)"

  NO_COLOR=1 bash "$GATE" "$target" $mode >"$run_log" 2>&1
  rc=$?

  report="$target/.gate/report.json"
  miss=""

  if [[ ! -f "$report" ]]; then
    miss+="      ${RED}✗${OFF} gate wrote no report.json (crashed?) — see $run_log\n"
  else
    assert "process exit" "$(jq -r '.exit' "$exp")" "$rc"
    assert "report.exitCode" "$(jq -r '.exit' "$exp")" "$(jq -r '.exitCode' "$report")"
    local_verdict="$(jq -r '.verdict // empty' "$exp")"
    [[ -n "$local_verdict" ]] && assert "verdict" "$local_verdict" "$(jq -r '.verdict' "$report")"

    n="$(jq '.stages | length' "$exp")"
    for ((i=0; i<n; i++)); do
      id="$(jq -r ".stages[$i].id" "$exp")"
      stage_name="$(jq -r ".stages[$i].name // empty" "$exp")"
      stage_package="$(jq -c ".stages[$i].package // null" "$exp")"
      want="$(jq -r ".stages[$i].status" "$exp")"
      got="$(jq -r --arg id "$id" --arg name "$stage_name" --argjson package "$stage_package" '(.stages[] | select(.id==$id and ($name == "" or .name==$name) and ($package == null or .package==$package)) | .status) // "MISSING"' "$report")"
      assert "stage $id${stage_name:+ ($stage_name)}" "$want" "$got"

      needle="$(jq -r ".stages[$i].detailContains // empty" "$exp")"
      if [[ -n "$needle" ]]; then
        detail="$(jq -r --arg id "$id" --arg name "$stage_name" --argjson package "$stage_package" '(.stages[] | select(.id==$id and ($name == "" or .name==$name) and ($package == null or .package==$package)) | .detail) // ""' "$report")"
        case "$detail" in
          *"$needle"*) ;;
          *) miss+="      ${RED}✗${OFF} stage $id detail: expected to contain ${BLD}$needle${OFF}, got ${DIM}$detail${OFF}\n" ;;
        esac
      fi
    done
  fi

  while IFS=$'\t' read -r package want; do
    [[ -n "$package" ]] || continue
    assert "coverage.json $package" "$want" "$(jq -r --arg p "$package" '.[$p].line | if . == null then "MISSING" else . + 0 end' "$target/.gate/coverage.json" 2>/dev/null || echo MISSING)"
  done < <(jq -r '.coverageFile // {} | to_entries[] | "\(.key)\t\(.value + 0)"' "$exp")

  want_write="$(jq -r '.baselineWrite // "unset"' "$exp")"
  if [[ "$want_write" != "unset" ]]; then
    bl_after="$(cat "$bl" 2>/dev/null || echo __ABSENT__)"
    if [[ "$want_write" == "true" && "$bl_before" == "$bl_after" ]]; then
      miss+="      ${RED}✗${OFF} baseline: expected --overwrite-baseline to WRITE it, but it is unchanged\n"
    elif [[ "$want_write" == "false" && "$bl_before" != "$bl_after" ]]; then
      miss+="      ${RED}✗${OFF} baseline: expected a read-only run (no write), but the file CHANGED\n"
    fi
  fi

  if [[ -z "$miss" ]]; then
    printf "  ${GRN}PASS${OFF}  %-18s ${DIM}%s${OFF}\n" "$name" "$(jq -r '.description // ""' "$exp")"
    return 0
  else
    printf "  ${RED}FAIL${OFF}  %-18s ${DIM}%s${OFF}\n" "$name" "$(jq -r '.description // ""' "$exp")"
    printf '%b' "$miss"
    printf "      ${DIM}gate output: %s${OFF}\n" "$run_log"
    return 1
  fi
}

RESULTS="$RUNROOT/.results"; mkdir -p "$RESULTS"
run_into_results() {
  local results="$RESULTS/$(basename "$1")"
  ( run_fixture "$1" ) > "$results.out" 2>&1
  echo $? > "$results.rc"
}

dotnet nuget locals global-packages --list >/dev/null 2>&1 || true

STAND_INS="$RUNROOT/.stand-ins"
STAND_IN_PIDS=()
start_supabase_stand_ins() {
  local fx name waited port
  mkdir -p "$STAND_INS"
  for fx in "${fixtures[@]}"; do
    [[ "$(jq -r '.needsSupabase // false' "$fx/expect.json" 2>/dev/null)" == "true" ]] || continue
    command -v python3 >/dev/null || { echo "python3 is required by $(basename "$fx")" >&2; exit 3; }
    name="$(basename "$fx")"
    python3 -c '
import http.server, os, sys
server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), http.server.SimpleHTTPRequestHandler)
with open(sys.argv[1] + ".tmp", "w") as f:
    f.write(str(server.server_address[1]))
os.rename(sys.argv[1] + ".tmp", sys.argv[1])
server.serve_forever()
' "$STAND_INS/$name.port" >"$STAND_INS/$name.log" 2>&1 &
    STAND_IN_PIDS+=($!)
    disown
    waited=0
    until [[ -s "$STAND_INS/$name.port" ]] && port="$(cat "$STAND_INS/$name.port")" && (exec 3<>"/dev/tcp/127.0.0.1/$port") 2>/dev/null; do
      sleep 0.1; waited=$((waited + 1))
      if [[ $waited -ge 300 ]]; then
        echo "the Supabase stand-in for $name didn't start; its output:" >&2
        sed 's/^/  /' "$STAND_INS/$name.log" >&2
        exit 3
      fi
    done
  done
}

point_at_stand_in() {
  local port_file="$STAND_INS/$(basename "$1").port" baseline="$2/.gate-baseline.json"
  [[ -f "$port_file" ]] || return 0
  jq --arg url "http://127.0.0.1:$(cat "$port_file")/" '.e2eHealthUrl = $url' "$baseline" > "$baseline.tmp" && mv "$baseline.tmp" "$baseline"
}

stop_supabase_stand_ins() { local pid; for pid in ${STAND_IN_PIDS[@]+"${STAND_IN_PIDS[@]}"}; do kill "$pid" 2>/dev/null; done; }

start_supabase_stand_ins

slots="$(getconf _NPROCESSORS_ONLN 2>/dev/null || echo 2)"
later=()
for fx in "${fixtures[@]}"; do
  if [[ -n "$(jq -r '.runsAfter // empty' "$fx/expect.json" 2>/dev/null)" ]]; then later+=("$fx"); continue; fi
  while [[ "$(jobs -pr | wc -l)" -ge "$slots" ]]; do sleep 0.2; done
  run_into_results "$fx" &
done
wait
for fx in ${later[@]+"${later[@]}"}; do ( run_into_results "$fx" ); done

for fx in "${fixtures[@]}"; do
  fixture="$(basename "$fx")"
  cat "$RESULTS/$fixture.out"
  if [[ "$(cat "$RESULTS/$fixture.rc" 2>/dev/null)" == "0" ]]; then PASS=$((PASS+1)); else FAIL=$((FAIL+1)); fi
done

echo
if [[ $FAIL -eq 0 ]]; then
  echo "${GRN}${BLD}fixtures: $PASS/$((PASS+FAIL)) passed${OFF}"
  exit 0
else
  echo "${RED}${BLD}fixtures: $FAIL/$((PASS+FAIL)) failed${OFF}  ${DIM}(re-run with FIXTURE_KEEP=1 to inspect work dirs)${OFF}"
  exit 1
fi
