#!/usr/bin/env bash
set -euo pipefail

usage() {
  cat <<'EOF'
Usage: master-coverage.sh <commit> <out.json>

Downloads the coverage that master's build-and-test run saved for <commit>, waiting for
that run to finish. A commit without one (its unit gate was skipped or failed) falls back
to its first parent. Writes nothing and passes when the commits predate saving coverage.
EOF
}

[[ $# -eq 2 ]] || { usage; exit 3; }
COMMIT="$1"; OUT="$2"
WORKFLOW=".github/workflows/build-and-test.yml"
MAX_COMMITS=50
WAIT_SECONDS=1200

command -v gh >/dev/null 2>&1 || { echo "gh not found" >&2; exit 3; }

saves_coverage() { git show "$1:$WORKFLOW" 2>/dev/null | grep -qE '^ +name: coverage$'; }

wait_for_run() {
  local sha="$1" waited=0 run status
  while :; do
    run="$(gh run list --workflow build-and-test.yml --commit "$sha" --event push --json databaseId,status --jq '.[0] // empty')"
    [[ -n "$run" ]] || return 1
    status="$(jq -r .status <<<"$run")"
    [[ "$status" == "completed" ]] && { jq -r .databaseId <<<"$run"; return 0; }
    (( waited < WAIT_SECONDS )) || { echo "master's run for $sha still hasn't finished after ${WAIT_SECONDS}s" >&2; return 2; }
    sleep 20; waited=$((waited + 20))
  done
}

download_dir="$(mktemp -d)"
trap 'rm -rf "$download_dir"' EXIT

for sha in $(git rev-list --first-parent --max-count="$MAX_COMMITS" "$COMMIT"); do
  if ! saves_coverage "$sha"; then
    echo "master doesn't save coverage as far back as $sha: nothing to compare with"
    exit 0
  fi
  set +e; run_id="$(wait_for_run "$sha")"; found=$?; set -e
  case $found in
    0) ;;
    1) echo "$sha: no run on master, trying its parent"; continue ;;
    *) exit 1 ;;
  esac
  if gh run download "$run_id" --name coverage --dir "$download_dir/$sha" >/dev/null 2>&1; then
    cp "$download_dir/$sha/coverage.json" "$OUT"
    echo "comparing with master at $sha (run $run_id)"
    exit 0
  fi
  echo "$sha: run $run_id saved no coverage, trying its parent"
done

echo "no coverage saved in the last $MAX_COMMITS commits of master before $COMMIT" >&2
exit 1
