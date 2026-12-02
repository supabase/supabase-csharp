_use_pkg() {
  local i="$1"
  PACKAGE_DIR="${PKG_DIR[$i]}"; PACKAGE_NAME="${PKG_NAME[$i]}"
  PROJECT="${PKG_PROJ[$i]}"; TEST_PROJECT="${PKG_TEST[$i]}"
  BASELINE="$PACKAGE_DIR/.gate-baseline.json"
  OUT="$PACKAGE_DIR/.gate"; LOGS="$OUT/logs"; mkdir -p "$LOGS"
  PRIMARY_FRAMEWORK="$(test_frameworks | tail -n1)"
}

test_frameworks() {
  grep -oE '<TargetFrameworks?>[^<]+' "$TEST_PROJECT" 2>/dev/null | head -n1 | sed -E 's/<[^>]+>//' | tr ';' '\n' | sed '/^$/d' || true
}

no_tests_matched() { grep -qi 'no test matches the given testcase filter' "$1" 2>/dev/null; }

first_failure() {
  grep -oE '^\s*(Failed|X) [A-Za-z0-9_.]+' "$1" 2>/dev/null \
    | head -n1 | sed -E 's/^\s*(Failed|X) //' || true
}

BUILD_OK=0
stage_build() {
  local log="$SCOPE_LOGS/1a-build.log"
  touch "$SCOPE_LOGS/.build-started"
  run "$log" dotnet build "$BUILD_TARGET" -c Release --no-incremental -v n -nologo
  if [[ $RC -ne 0 ]]; then
    add_build_failure "$log"; BUILD_OK=0; return
  fi
  BUILD_OK=1
  local i v
  for i in "${!PKG_DIR[@]}"; do
    _use_pkg "$i"
    parse_warnings "$log" "$OUT/warnings.txt" "$OUT/warnings-by-code.txt" "$PROJECT" "$TEST_PROJECT"
    v="$(warn_verdict "$OUT/warnings-by-code.txt")"
    add 1a "Build" blocking "${PKG_NAME[$i]}" "${v%%|||*}" "${v#*|||}" "$log"
    if [[ "${OVERWRITE_BASELINE:-0}" -eq 1 ]]; then save_baseline; fi
  done
  BASELINE=""
}

default_base_ref() {
  [[ -n "${GATE_FORMAT_BASE_REF:-}" ]] && { echo "$GATE_FORMAT_BASE_REF"; return; }
  local r; r="$(cget .formatBaseRef)"
  [[ -n "$r" ]] && { echo "$r"; return; }
  for c in origin/HEAD origin/main origin/master main master; do
    git -C "$SCOPE_DIR" rev-parse --verify -q "$c" >/dev/null 2>&1 && { echo "$c"; return; }
  done
  echo ""
}

changed_cs_files() {
  local root base scope_rel
  root="$(git -C "$SCOPE_DIR" rev-parse --show-toplevel 2>/dev/null)" || return 1
  base="$(default_base_ref)"
  scope_rel="${SCOPE_DIR#"$root"}"; scope_rel="${scope_rel#/}"
  {
    [[ -n "$base" ]] && git -C "$root" diff --name-only --diff-filter=ACMR "$base"...HEAD -- '*.cs' 2>/dev/null
    git -C "$root" diff --name-only --diff-filter=ACMR HEAD -- '*.cs' 2>/dev/null
    git -C "$root" ls-files --others --exclude-standard -- '*.cs' 2>/dev/null
  } | sed '/^$/d' \
    | grep -v '^scripts/quality-gate/fixtures/' \
    | awk -v s="$scope_rel" '{ if (s == "" || index($0, s "/") == 1) print }' \
    | sort -u
}

stage_format() {
  local log="$SCOPE_LOGS/1b-format.log" root
  local kind="blocking"; [[ "${BYPASS_FORMAT:-0}" -eq 1 ]] && kind="non-blocking"
  if ! root="$(git -C "$SCOPE_DIR" rev-parse --show-toplevel 2>/dev/null)"; then
    add 1b "Format" "$kind" "" SKIP "not a git repository — cannot scope to changed files" ""
    return
  fi
  local files=() rel
  while IFS= read -r rel; do [[ -n "$rel" && -f "$root/$rel" ]] && files+=("$rel"); done < <(changed_cs_files)
  if [[ ${#files[@]} -eq 0 ]]; then
    add 1b "Format" "$kind" "" PASS "no changed .cs files in the gated scope" ""; return
  fi

  : > "$log"
  local i p pdir inc rf rc pkg_matched pkg_fail any=0 inspected=()
  for i in "${!PKG_DIR[@]}"; do
    pkg_matched=0; pkg_fail=0
    for p in "${PKG_PROJ[$i]}" "${PKG_TEST[$i]}"; do
      pdir="$(dirname "$p")"; pdir="${pdir#$root/}"
      inc=()
      for rf in "${files[@]}"; do [[ "$rf" == "$pdir/"* ]] && inc+=("$rf"); done
      [[ ${#inc[@]} -eq 0 ]] && continue
      pkg_matched=$(( pkg_matched + ${#inc[@]} )); any=1; inspected+=("${inc[@]}")
      echo "== $p (${#inc[@]} file(s)) ==" >> "$log"
      set +e
      ( cd "$root" && dotnet format "$p" --verify-no-changes --severity warn --include "${inc[@]}" ) >>"$log" 2>&1
      rc=$?
      set -e
      [[ $rc -ne 0 ]] && pkg_fail=1
    done
    [[ $pkg_matched -eq 0 ]] && continue
    if [[ $pkg_fail -eq 0 ]]; then
      add 1b "Format" "$kind" "${PKG_NAME[$i]}" PASS "$pkg_matched changed file(s) clean" "$log"
    else
      add 1b "Format" "$kind" "${PKG_NAME[$i]}" FAIL \
        "$pkg_matched changed file(s) with violations — fix: (cd $root && dotnet format <proj> --include <files>)" "$log"
    fi
  done

  local others=() unowned=() owner proj
  for rf in "${files[@]}"; do
    printf '%s\n' ${inspected[@]+"${inspected[@]}"} | grep -qxF "$rf" || others+=("$rf")
  done
  local owned=""
  for rf in ${others[@]+"${others[@]}"}; do
    owner="$(owning_project "$root" "$rf")"
    if [[ -n "$owner" ]]; then owned+="$owner"$'\t'"$rf"$'\n'; else unowned+=("$rf"); fi
  done
  while IFS= read -r proj; do
    [[ -n "$proj" ]] || continue
    inc=()
    while IFS=$'\t' read -r owner rf; do [[ "$owner" == "$proj" ]] && inc+=("$rf"); done <<<"$owned"
    any=1
    format_shared_project "$root" "$proj" "$kind" "$log" "${inc[@]}"
  done < <(printf '%s' "$owned" | cut -f1 | sort -u)

  if [[ $any -eq 0 ]]; then
    add 1b "Format" "$kind" "" FAIL \
      "matched 0 of ${#files[@]} changed .cs file(s) — none fall under a gated project; nothing was inspected" "$log"
  elif [[ ${#unowned[@]} -gt 0 ]]; then
    add 1b "Format" "$kind" "" FAIL \
      "${#unowned[@]} changed .cs file(s) belong to no project, so nothing inspected them; first: ${unowned[0]}" "$log"
  fi
  return 0
}

owning_project() {
  local root="$1" dir rel proj
  dir="$(dirname "$root/$2")"
  while [[ "$dir" == "$root" || "$dir" == "$root/"* ]]; do
    rel="${dir#"$root"}/"
    if ! is_outside_owning_projects "$rel"; then
      proj="$(find "$dir" -maxdepth 1 -name '*.csproj' 2>/dev/null | sort | head -n1)"
      [[ -n "$proj" ]] && { echo "${proj#"$root"/}"; return; }
    fi
    [[ "$dir" == "$root" ]] && return
    dir="$(dirname "$dir")"
  done
}

is_outside_owning_projects() {
  case "$1" in
    */bin/*|*/obj/*|/scripts/quality-gate/fixtures/*) return 0 ;;
    *) return 1 ;;
  esac
}

format_shared_project() {
  local root="$1" proj="$2" kind="$3" log="$4" name rc scope="" fix; shift 4
  name="$(basename "$proj" .csproj)"
  fix="(cd $root && dotnet format $proj --include <files>)"
  echo "== $proj ($# file(s)) ==" >> "$log"
  set +e
  ( cd "$root" && dotnet format "$proj" --verify-no-changes --severity warn --include "$@" ) >>"$log" 2>&1
  rc=$?
  if [[ $rc -ne 0 && $rc -ne 2 ]]; then
    scope=" (whitespace only: $proj doesn't restore in place)"
    fix="(cd $root && dotnet format whitespace . --folder --include <files>)"
    echo "== $proj doesn't restore in place; checking whitespace only ==" >> "$log"
    ( cd "$root" && dotnet format whitespace . --folder --verify-no-changes --include "$@" ) >>"$log" 2>&1
    rc=$?
  fi
  set -e
  case $rc in
    0) add 1b "Format" "$kind" "$name" PASS "$# changed file(s) clean$scope" "$log" ;;
    2) add 1b "Format" "$kind" "$name" FAIL "$# changed file(s) with violations$scope — fix: $fix" "$log" ;;
    *) add 1b "Format" "$kind" "$name" FAIL "$# changed file(s) could not be inspected (exit $rc) — see log" "$log" ;;
  esac
}

stage_fast_tests() {
  local i
  for_each_package_in_parallel run_fast_tests
  for i in "${!PKG_DIR[@]}"; do
    _use_pkg "$i"
    add_unit_test_row "Unit tests" "$LOGS/2-fast-tests.log"
  done
}

stage_unit_tests() {
  local i
  for_each_package_in_parallel run_unit_tests
  for i in "${!PKG_DIR[@]}"; do
    _use_pkg "$i"
    rm -rf "$LOGS/coverage-e2e"
    add_unit_test_row "Unit tests" "$LOGS/2-unit-tests.log"
  done
  add_other_framework_rows
}

add_other_framework_rows() {
  local i result framework
  for i in "${!PKG_DIR[@]}"; do
    _use_pkg "$i"
    for result in "$LOGS"/2-unit-tests-*.log "$LOGS"/2-unit-tests-*.skipped; do
      [[ -e "$result" ]] || continue
      framework="${result##*/2-unit-tests-}"; framework="${framework%.*}"
      if [[ "$result" == *.skipped ]]; then
        add 2 "Unit tests on $framework" blocking "$PACKAGE_NAME" SKIP "$(cat "$result") — not run" ""
      else
        add_unit_test_row "Unit tests on $framework" "$result"
      fi
    done
  done
}

add_unit_test_row() {
  local name="$1" log="$2" rc sum
  rc="$(cat "${log%.log}.rc")"
  sum="$(grep -E '^(Passed|Failed|Skipped)!' "$log" 2>/dev/null | tail -n1 || true)"
  if no_tests_matched "$log"; then
    add 2 "$name" blocking "$PACKAGE_NAME" FAIL "no tests matched TestCategory!=E2E — the package has no unit tests" "$log"
  elif [[ $rc -eq 0 && -n "$(skipped_tests_detail "$log")" ]]; then
    add 2 "$name" blocking "$PACKAGE_NAME" FAIL "$(skipped_tests_detail "$log")" "$log"
  elif [[ $rc -eq 0 ]]; then
    add 2 "$name" blocking "$PACKAGE_NAME" PASS "${sum:-green}" "$log"
  else
    add 2 "$name" blocking "$PACKAGE_NAME" FAIL "$(failed_run_detail "$log")" "$log"
  fi
}

run_fast_tests() {
  run "$LOGS/2-fast-tests.log" dotnet test "$TEST_PROJECT" -c Release --no-build ${PRIMARY_FRAMEWORK:+-f "$PRIMARY_FRAMEWORK"} \
    --filter "TestCategory!=E2E" -v minimal
  echo "$RC" > "$LOGS/2-fast-tests.rc"
}

for_each_package_in_parallel() {
  local i slots; slots="$(cpu_count)"
  for i in "${!PKG_DIR[@]}"; do
    while [[ "$(jobs -pr | wc -l)" -ge "$slots" ]]; do sleep 0.2; done
    _use_pkg "$i"
    "$1" &
  done
  wait
}

cpu_count() { getconf _NPROCESSORS_ONLN 2>/dev/null || echo 2; }

add_build_failure() {
  local errors main
  errors="$(build_errors "$1")"
  main="$(printf '%s\n' "$errors" | grep -vE ': [A-Z]+[0-9]+  ' | sed '/^$/d' || true)"
  if [[ -z "$main" ]]; then
    add 1a "Build" blocking "" FAIL "build failed (exit $RC), no error in the log" "$1"; return
  fi
  add 1a "Build" blocking "" FAIL "$(count_lines "$main") error(s); first: $(printf '%s\n' "$main" | head -n1)" "$1"
  printf '%s\n' "$errors" | head -n 20 | sed 's/^/          /'
}

build_errors() {
  local root; root="$(git -C "$SCOPE_DIR" rev-parse --show-toplevel 2>/dev/null || echo "$SCOPE_DIR")"
  { grep -E ': error [A-Z]+[0-9]+:' "$1" || true; } \
    | sed -E 's/^[[:space:]]+//; s/^[0-9]+>//; s/ \[[^]]*\][[:space:]]*$//; s#'"$root"'/##; s/[[:space:]]?: error ([A-Z]+[0-9]+): (Warning As Error: )?/: \1 /' \
    | awk '!seen[$0]++'
}

stage_build_for_e2e() {
  local log="$SCOPE_LOGS/1a-build.log"
  run "$log" dotnet build "$BUILD_TARGET" -c Release -nologo
  if [[ $RC -ne 0 ]]; then
    add_build_failure "$log"; BUILD_OK=0
  else
    add 1a "Build" blocking "" PASS "built — warnings are judged by --unit" "$log"; BUILD_OK=1
  fi
}

stage_e2e() {
  local i log
  for i in "${!PKG_DIR[@]}"; do
    _use_pkg "$i"
    log="$LOGS/7-e2e.log"
    run "$log" dotnet test "$TEST_PROJECT" -c Release --no-build ${PRIMARY_FRAMEWORK:+-f "$PRIMARY_FRAMEWORK"} \
      --filter "TestCategory=E2E" -v minimal
    if no_tests_matched "$log"; then
      add 7 "E2E tests" blocking "$PACKAGE_NAME" PASS "no E2E tests in this package" "$log"
    elif [[ $RC -eq 0 && -n "$(skipped_tests_detail "$log")" ]]; then
      add 7 "E2E tests" blocking "$PACKAGE_NAME" FAIL "$(skipped_tests_detail "$log")" "$log"
    elif [[ $RC -eq 0 ]]; then
      add 7 "E2E tests" blocking "$PACKAGE_NAME" PASS "$(passed_count "$log") passed" "$log"
    else
      add 7 "E2E tests" blocking "$PACKAGE_NAME" FAIL "$(failed_run_detail "$log")" "$log"
    fi
  done
}

stage_package_smoke_test() {
  local app; app="$(cget .smokeTestProject)"; [[ -n "$app" ]] || return 0
  if [[ $BUILD_OK -eq 0 ]]; then add 6 "Package smoke test" blocking "" SKIP "not run — build failed" ""; return; fi
  local root log="$SCOPE_LOGS/6-smoke-test.log" work packages
  root="$(git -C "$SCOPE_DIR" rev-parse --show-toplevel 2>/dev/null || echo "$SCOPE_DIR")"
  work="$(mktemp -d "${TMPDIR:-/tmp}/gate-smoke-test.XXXXXX")"
  mkdir -p "$work/feed" && cp -R "$root/$app/." "$work/app"
  copy_packages_this_build_produced "$root" "$work/feed"
  packages="$(find "$work/feed" -name '*.nupkg' | wc -l | tr -d ' ')"
  if [[ "$packages" -eq 0 ]]; then
    add 6 "Package smoke test" blocking "" FAIL "the build produced no package to consume" ""; rm -rf "$work"; return
  fi
  smoke_test_nuget_config "$work" > "$work/app/nuget.config"
  DOTNET_ROLL_FORWARD=Major run "$log" dotnet run --project "$work/app" -c Release
  if [[ $RC -eq 0 ]]; then
    add 6 "Package smoke test" blocking "" PASS "$packages package(s) installed from this build; the app builds and runs" "$log"
    trim_analysis "$work"
  else
    add 6 "Package smoke test" blocking "" FAIL "the app doesn't build or run against this build's packages — see log" "$log"
    add 6b "Trim analysis" non-blocking "" SKIP "not run — the smoke test app doesn't build" ""
  fi
  rm -rf "$work"
}

copy_packages_this_build_produced() {
  find "$1" -path '*/bin/Release/*' -name '*.nupkg' -newer "$SCOPE_LOGS/.build-started" \
    -not -path '*/scripts/quality-gate/fixtures/*' -exec cp {} "$2" \;
}

trim_analysis() {
  local work="$1" log="$SCOPE_LOGS/6b-trim.log" roots warnings
  run "$log" dotnet publish "$work/app" -c Release --use-current-runtime -p:PublishTrimmed=true -p:TrimmerSingleWarn=false -o "$work/trimmed"
  if [[ $RC -ne 0 ]]; then
    add 6b "Trim analysis" non-blocking "" SKIP "the trimmed publish failed (exit $RC) — see log" "$log"; return
  fi
  roots="$(package_ids "$work" | cut -d. -f1 | sort -u | paste -sd'|' -)"
  warnings="$(grep -oE "warning IL[0-9]+: ($roots)\.[^:]+" "$log" | sed 's/^warning //' | sort -u || true)"
  if [[ -z "$warnings" ]]; then
    add 6b "Trim analysis" non-blocking "" PASS "no trim warning in the packages" "$log"
  else
    add 6b "Trim analysis" non-blocking "" FAIL \
      "$(count_lines "$warnings") trim warning(s) in the packages ($(warning_codes "$warnings")); first: $(printf '%s' "$warnings" | head -n1)" "$log"
  fi
}

warning_codes() {
  printf '%s\n' "$1" | grep -oE '^IL[0-9]+' | sort | uniq -c | sort -rn | awk '{ printf "%s%s ×%s", separator, $2, $1; separator = ", " }'
}

package_ids() {
  local f
  for f in "$1"/feed/*.nupkg; do basename "$f" | sed -E 's/\.[0-9]+\.[0-9]+\.[0-9]+([-.][^/]*)?\.nupkg$//'; done | sort -u
}

smoke_test_nuget_config() {
  local ids; ids="$(package_ids "$1")"
  cat <<EOF
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <config><add key="globalPackagesFolder" value="$1/packages" /></config>
  <packageSources>
    <clear />
    <add key="this-build" value="$1/feed" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="this-build">
$(printf '%s\n' "$ids" | sed 's#.*#      <package pattern="&" />#')
    </packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
EOF
}

stage_security() {
  local log="$SCOPE_LOGS/4-security.log" targets target worst=0
  if [[ $MULTI -eq 1 ]]; then targets=("$SLN"); else targets=("${PKG_PROJ[0]}" "${PKG_TEST[0]}"); fi
  : > "$log"
  for target in "${targets[@]}"; do
    run "$log.part" dotnet list "$target" package --vulnerable --include-transitive
    cat "$log.part" >> "$log"; rm -f "$log.part"
    [[ $RC -ne 0 ]] && worst=$RC
  done
  if grep -qiE 'unable to load the service index|could not resolve|failed to retrieve' "$log"; then
    add 4 "Dependency vulnerabilities" non-blocking "" SKIP "no network — scan not performed" "$log"; return
  elif [[ $worst -ne 0 ]]; then
    add 4 "Dependency vulnerabilities" non-blocking "" SKIP "command failed (exit $worst)" "$log"; return
  elif ! grep -qiE 'has the following vulnerable packages|no vulnerable packages' "$log"; then
    add 4 "Dependency vulnerabilities" non-blocking "" SKIP \
      "scan produced no recognizable result — neither confirmation nor findings (see log)" "$log"; return
  fi

  local findings accepted shipped open suppressed
  findings="$(vulnerable_packages "$log")"
  accepted="$(suppressed_advisories)"
  open="$(printf '%s\n' "$findings" | grep -Fv -f <(printf '%s\n' "${accepted:-#none#}") | sed '/^$/d' || true)"
  suppressed="$(count_lines "$(printf '%s\n' "$findings" | grep -F -f <(printf '%s\n' "${accepted:-#none#}") | cut -f4 | sort -u || true)")"
  shipped="$(printf '%s\n' "$open" | grep -E "^($(shipped_project_names | paste -sd'|' -))"$'\t' || true)"

  local accepted_note=""
  if [[ $suppressed -gt 0 ]]; then accepted_note=", $suppressed accepted with NuGetAuditSuppress"; fi
  if [[ -z "$open" ]]; then
    add 4 "Dependency vulnerabilities" non-blocking "" PASS "none known$accepted_note" "$log"
  elif [[ -n "$shipped" ]] && dependencies_changed; then
    add 4 "Dependency vulnerabilities" blocking "" FAIL \
      "$(count_lines "$shipped") advisory(ies) on shipped packages, and this change touches dependencies — fix the version, or accept it with NuGetAuditSuppress; first: $(advisory_summary "$shipped")" "$log"
  elif [[ -n "$shipped" ]]; then
    add 4 "Dependency vulnerabilities" non-blocking "" FAIL \
      "$(count_lines "$shipped") advisory(ies) on shipped packages, not introduced by this change; first: $(advisory_summary "$shipped")" "$log"
  else
    add 4 "Dependency vulnerabilities" non-blocking "" FAIL \
      "$(count_lines "$open") advisory(ies) in test or tooling projects only; first: $(advisory_summary "$open")" "$log"
  fi
}

vulnerable_packages() {
  awk '
    /has the following vulnerable packages/ { match($0, /`[^`]+`/); project = substr($0, RSTART + 1, RLENGTH - 2); next }
    /^[[:space:]]*> / && project != "" { print project "\t" $2 "\t" $(NF - 2) "\t" $NF }' "$1" | sort -u
}

advisory_summary() { printf '%s\n' "$1" | head -n1 | awk -F'\t' '{ print $2 " " $3 " in " $1 " (" $4 ")" }'; }

suppressed_advisories() {
  local root; root="$(git -C "$SCOPE_DIR" rev-parse --show-toplevel 2>/dev/null || echo "$SCOPE_DIR")"
  grep -rhoE 'NuGetAuditSuppress[[:space:]]+Include="[^"]+"' "$root" \
    --include='*.props' --include='*.targets' --include='*.csproj' 2>/dev/null \
    | grep -v '/scripts/quality-gate/fixtures/' | sed -E 's/.*Include="([^"]+)"/\1/' | sort -u || true
}

shipped_project_names() {
  local p
  for p in "${PKG_PROJ[@]}"; do
    grep -qiE '<IsPackable>[[:space:]]*false' "$p" 2>/dev/null || basename "$p" .csproj
  done
}

dependencies_changed() {
  local root base; root="$(git -C "$SCOPE_DIR" rev-parse --show-toplevel 2>/dev/null)" || return 1
  base="$(default_base_ref)"
  { [[ -n "$base" ]] && git -C "$root" diff --name-only "$base"...HEAD
    git -C "$root" diff --name-only HEAD
    git -C "$root" ls-files --others --exclude-standard; } 2>/dev/null \
    | grep -v '^scripts/quality-gate/fixtures/' \
    | grep -qiE '(^|/)([^/]+\.csproj|Directory\.Packages\.props|Directory\.Build\.(props|targets)|global\.json|nuget\.config)$'
}

stage_api_sync() {
  local log="$SCOPE_LOGS/5a-api-sync.log"
  if [[ "$SCAN_TARGET" == *.csproj ]] && ! grep -qi 'PublicApiAnalyzers' "$SCAN_TARGET" 2>/dev/null; then
    add 5a "Public API declared" blocking "" SKIP \
      "PublicApiAnalyzers not referenced by $(basename "$SCAN_TARGET") — surface is untracked" ""; return
  fi
  if ! find "$SCOPE_DIR" -name 'PublicAPI.*.txt' -not -path '*/obj/*' 2>/dev/null | grep -q .; then
    add 5a "Public API declared" blocking "" SKIP \
      "no PublicAPI.*.txt under scope — nothing to verify against" ""; return
  fi
  run "$log" dotnet format analyzers "$SCAN_TARGET" --verify-no-changes --severity info --diagnostics RS0016 RS0017
  case $RC in
    0) add 5a "Public API declared" blocking "" PASS "PublicAPI.*.txt matches the compiled surface" "$log" ;;
    2) add 5a "Public API declared" blocking "" FAIL \
         "undeclared or stale public surface — sync + commit: dotnet format analyzers <proj> --severity info --diagnostics RS0016 RS0017" "$log" ;;
    *) add 5a "Public API declared" blocking "" SKIP "dotnet format could not run (exit $RC) — see log" "$log" ;;
  esac
}

stage_api_diff() {
  local log="$SCOPE_LOGS/5-api-diff.log" root
  root="$(git -C "$SCOPE_DIR" rev-parse --show-toplevel 2>/dev/null)" || {
    add 5 "Public API diff" blocking "" SKIP "not a git repository" ""; return; }
  find "$SCOPE_DIR" -name 'PublicAPI.*.txt' -not -path '*/obj/*' 2>/dev/null | grep -q . || {
    add 5 "Public API diff" blocking "" SKIP "PublicApiAnalyzers not wired — surface changes unreviewed" ""; return; }

  local base shipped unshipped; base="$(default_base_ref)"
  shipped="$(api_file_diff "$base" '*PublicAPI.Shipped.txt')"
  unshipped="$(api_file_diff "$base" '*PublicAPI.Unshipped.txt')"
  printf '%s\n%s\n' "$shipped" "$unshipped" > "$log"

  local marked folded removed_by_hand retired declared entered breaking changed added
  marked="$(api_entries '+' "$unshipped" | sed -n 's/^\*REMOVED\*//p')"
  folded="$(api_entries '-' "$unshipped" | sed -n 's/^\*REMOVED\*//p')"
  removed_by_hand="$(grep -Fxv -f <(printf '%s\n' "$folded" | sed '/^$/d') <(api_entries '-' "$shipped") || true)"
  retired="$(printf '%s\n%s\n' "$marked" "$removed_by_hand" | sed '/^$/d' | sort -u)"
  declared="$(api_entries '+' "$unshipped" | grep -v '^\*REMOVED\*' || true)"
  entered="$(printf '%s\n%s\n' "$declared" "$(api_entries '+' "$shipped")")"
  breaking="$(entries_by_member unshared "$retired" "$entered")"
  changed="$(entries_by_member shared "$retired" "$entered")"
  added="$(entries_by_member unshared "$declared" "$retired")"

  local nb nc na; nb="$(count_lines "$breaking")"; nc="$(count_lines "$changed")"; na="$(count_lines "$added")"
  [[ "$nc" -gt 0 ]] && { echo; echo "CHANGED (same member, new entry):"; printf '%s\n' "$changed" | sed 's/^/  /'; } >> "$log"
  if [[ "$nb" -eq 0 ]]; then
    if [[ "$na" -gt 0 || "$nc" -gt 0 ]]; then add 5 "Public API diff" blocking "" PASS "$na member(s) added, $nc changed — no shipped member removed" "$log"
    else add 5 "Public API diff" blocking "" PASS "no shipped member removed" "$log"; fi
    return
  fi

  { echo; echo "BREAKING (removed from the shipped surface):"; printf '%s\n' "$breaking" | sed 's/^/  /'; } >> "$log"
  local guides; guides="$(cget .migrationsDir)"; guides="${guides:-docs/migrations}"
  if changed_under "$root" "$base" "$guides"; then
    add 5 "Public API diff" blocking "" PASS "$nb shipped member(s) removed — breaking, with a $guides/ entry" "$log"
  else
    add 5 "Public API diff" blocking "" FAIL \
      "$nb shipped member(s) removed — breaking: describe it under $guides/ in this change; first: $(printf '%s' "$breaking" | head -n1)" "$log"
  fi
}

api_file_diff() {
  local fixtures=':(top,exclude)scripts/quality-gate/fixtures'
  { [[ -n "$1" ]] && git -C "$SCOPE_DIR" diff --unified=0 "$1"...HEAD -- "$2" "$fixtures"
    git -C "$SCOPE_DIR" diff --unified=0 HEAD -- "$2" "$fixtures"; } 2>/dev/null || true
}

api_entries() {
  printf '%s\n' "$2" | grep -E "^\\$1[^$1]" | sed 's/^.//' | grep -v '^#nullable' || true
}

entries_by_member() {
  awk -v want="$1" '
    function member(entry) {
      sub(/^\*REMOVED\*/, "", entry); sub(/\(.*/, "", entry); sub(/ = .*/, "", entry); sub(/ -> .*/, "", entry)
      return entry
    }
    FNR == NR { if ($0 != "") others[member($0)] = 1; next }
    $0 != "" && ((member($0) in others) == (want == "shared"))' \
    <(printf '%s\n' "$3") <(printf '%s\n' "$2")
}

count_lines() { [[ -z "$1" ]] && echo 0 || printf '%s\n' "$1" | wc -l | tr -d ' '; }

changed_under() {
  { [[ -n "$2" ]] && git -C "$1" diff --name-only "$2"...HEAD -- "$3"
    git -C "$1" diff --name-only HEAD -- "$3"
    git -C "$1" ls-files --others --exclude-standard -- "$3"; } 2>/dev/null | grep -q .
}

supabase_root() {
  local d="$SCOPE_DIR"
  while [[ "$d" != "/" && -n "$d" ]]; do
    [[ -f "$d/supabase/config.toml" ]] && { echo "$d"; return 0; }
    d="$(dirname "$d")"
  done
  return 1
}

e2e_url() { local u; u="$(cget .e2eHealthUrl)"; echo "${u:-http://127.0.0.1:54321/auth/v1/health}"; }

SUPABASE_CHECK=""
supabase_up() {
  local root
  if have supabase && root="$(supabase_root)"; then
    SUPABASE_CHECK="supabase status in $root"
    ( cd "$root" && supabase status ) >"$SCOPE_LOGS/7-supabase.log" 2>&1 && return 0 || return 1
  fi
  local url; url="$(e2e_url)"
  SUPABASE_CHECK="probe of $url"
  if have curl; then
    local code
    code=$(curl -sS -m 3 -o /dev/null -w '%{http_code}' "$url" 2>/dev/null) || code=""
    [[ "$code" =~ ^[1-5][0-9][0-9]$ ]] && return 0 || return 1
  fi
  local hp="${url#*://}"; hp="${hp%%/*}"
  local host="${hp%%:*}" port="${hp##*:}"
  [[ "$port" == "$host" ]] && port=80
  (exec 3<>"/dev/tcp/$host/$port") >/dev/null 2>&1 && return 0 || return 1
}

pkg_assembly_name() {
  local n; n="$(grep -oE '<AssemblyName>[^<]+</AssemblyName>' "$1" 2>/dev/null | head -n1 | sed -E 's/<[^>]+>//g')"
  [[ -n "$n" ]] && echo "$n" || basename "$1" .csproj
}

stage_tests_full() {
  local i unit_log e2e_log unit_rc e2e_rc
  for_each_package_in_parallel run_unit_tests
  for i in "${!PKG_DIR[@]}"; do
    _use_pkg "$i"
    run_tests_with_coverage "$LOGS/2-tests-e2e.log" "$LOGS/coverage-e2e" "TestCategory=E2E"
  done
  for i in "${!PKG_DIR[@]}"; do
    _use_pkg "$i"
    unit_log="$LOGS/2-unit-tests.log"; e2e_log="$LOGS/2-tests-e2e.log"
    unit_rc="$(cat "$LOGS/2-unit-tests.rc")"; e2e_rc="$(cat "$LOGS/2-tests-e2e.rc")"

    if no_tests_matched "$unit_log" && no_tests_matched "$e2e_log"; then
      add 2 "Tests" blocking "${PKG_NAME[$i]}" FAIL \
        "no tests matched — the package has no tests at all" "$unit_log"
    elif ! no_tests_matched "$unit_log" && [[ $unit_rc -ne 0 ]]; then
      add 2 "Tests" blocking "${PKG_NAME[$i]}" FAIL "$(failed_run_detail "$unit_log")" "$unit_log"
    elif ! no_tests_matched "$e2e_log" && [[ $e2e_rc -ne 0 ]]; then
      add 2 "Tests" blocking "${PKG_NAME[$i]}" FAIL "$(failed_run_detail "$e2e_log")" "$e2e_log"
    elif [[ -n "$(skipped_tests_detail "$unit_log")" ]]; then
      add 2 "Tests" blocking "${PKG_NAME[$i]}" FAIL "$(skipped_tests_detail "$unit_log")" "$unit_log"
    elif [[ -n "$(skipped_tests_detail "$e2e_log")" ]]; then
      add 2 "Tests" blocking "${PKG_NAME[$i]}" FAIL "$(skipped_tests_detail "$e2e_log")" "$e2e_log"
    else
      add 2 "Tests" blocking "${PKG_NAME[$i]}" PASS \
        "$(( $(passed_count "$unit_log") + $(passed_count "$e2e_log") )) passed (unit $(passed_count "$unit_log") + E2E $(passed_count "$e2e_log"))" \
        "$unit_log"
    fi
  done
  add_other_framework_rows
}

run_unit_tests() {
  run_tests_with_coverage "$LOGS/2-unit-tests.log" "$LOGS/coverage-unit" "TestCategory!=E2E"
  run_unit_tests_on_other_frameworks
}

run_unit_tests_on_other_frameworks() {
  local framework log
  rm -f "$LOGS"/2-unit-tests-*.log "$LOGS"/2-unit-tests-*.rc "$LOGS"/2-unit-tests-*.skipped
  for framework in $(test_frameworks | sed '$d'); do
    log="$LOGS/2-unit-tests-$framework.log"
    if ! runtime_installed "$framework"; then
      echo "the $framework runtime isn't installed" > "${log%.log}.skipped"; continue
    fi
    run "$log" dotnet test "$TEST_PROJECT" -c Release --no-build -f "$framework" --filter "TestCategory!=E2E" -v minimal
    echo "$RC" > "${log%.log}.rc"
  done
}

runtime_installed() {
  local major="${1#net}"; major="${major%%.*}"
  dotnet --list-runtimes 2>/dev/null | grep -q "^Microsoft.NETCore.App $major\."
}

run_tests_with_coverage() {
  rm -rf "$2"
  run "$1" dotnet test "$TEST_PROJECT" -c Release --no-build ${PRIMARY_FRAMEWORK:+-f "$PRIMARY_FRAMEWORK"} --filter "$3" \
    --collect:"XPlat Code Coverage;Include=[$(pkg_assembly_name "$PROJECT")]*" --results-directory "$2" -v minimal
  echo "$RC" > "${1%.log}.rc"
}

passed_count() {
  local n; n="$(grep -E '^(Passed|Failed|Skipped)!' "$1" 2>/dev/null | tail -n1 | grep -oE 'Passed: +[0-9]+' | grep -oE '[0-9]+' || true)"
  echo "${n:-0}"
}

skipped_tests_detail() {
  local skipped first
  skipped="$( { grep -E '^(Passed|Failed|Skipped)!' "$1" 2>/dev/null || true; } | { grep -oE 'Skipped: +[0-9]+' || true; } | awk '{ n += $2 } END { print n + 0 }')"
  [[ "$skipped" -gt 0 ]] || return 0
  first="$(grep -oE '^[[:space:]]+Skipped [A-Za-z0-9_.]+' "$1" 2>/dev/null | head -n1 | sed -E 's/^[[:space:]]+Skipped //' || true)"
  echo "$skipped test(s) skipped — a skipped test proves nothing: fix or delete it${first:+; first: $first}"
}

failed_run_detail() {
  local sum ff
  sum="$(grep -E '^(Passed|Failed|Skipped)!' "$1" 2>/dev/null | tail -n1 || true)"
  ff="$(first_failure "$1")"
  echo "${sum:-tests failed}${ff:+ — first: $ff}"
}

stage_coverage() {
  local i cov cov_e2e log detail measured="{}"
  for i in "${!PKG_DIR[@]}"; do
    _use_pkg "$i"
    log="$LOGS/2-unit-tests.log"
    cov="$(find "$LOGS/coverage-unit" -name 'coverage.cobertura.xml' 2>/dev/null | head -n1 || true)"
    if [[ -z "$cov" || ! -s "$cov" ]]; then
      add 2b "Coverage" non-blocking "${PKG_NAME[$i]}" SKIP "no coverage report produced — see log" "$log"
      continue
    fi
    if ! parse_coverage "$cov"; then
      add 2b "Coverage" non-blocking "${PKG_NAME[$i]}" SKIP "0 instrumentable lines — nothing to measure" "$log"
      continue
    fi
    detail="${COV_PCT}% of lines covered by unit tests (${COV_COVERED}/${COV_VALID})"
    measured="$(jq -c --arg package "${PKG_NAME[$i]}" --argjson line "$COV_PCT" --argjson covered "$COV_COVERED" --argjson valid "$COV_VALID" \
      '.[$package] = {line: $line, covered: $covered, valid: $valid}' <<<"$measured")"
    cov_e2e="$(find "$LOGS/coverage-e2e" -name 'coverage.cobertura.xml' 2>/dev/null | head -n1 || true)"
    if [[ -s "$cov_e2e" ]] && parse_merged_coverage "$cov" "$cov_e2e"; then
      detail="$detail · with E2E: ${COV_PCT}% (${COV_COVERED}/${COV_VALID})"
    fi
    add 2b "Coverage" non-blocking "${PKG_NAME[$i]}" PASS "$detail" "$log"
  done
  jq . <<<"$measured" > "$SCOPE_OUT/coverage.json"
}

stage_diff_coverage() {
  local i root ranges cov result total uncovered first
  root="$(git -C "$SCOPE_DIR" rev-parse --show-toplevel 2>/dev/null)" || {
    add 2c "Diff coverage" blocking "" SKIP "not a git repository — cannot find the changed lines" ""; return; }
  _build_changed_line_ranges
  for i in "${!PKG_DIR[@]}"; do
    _use_pkg "$i"
    ranges="$LOGS/2c-changed-lines.tsv"
    { printf '%s\n' ${_MUT_CHANGED_LINES[@]+"${_MUT_CHANGED_LINES[@]}"} | changed_production_lines "$(package_path_in "$root")"; } > "$ranges"
    if [[ ! -s "$ranges" ]]; then
      add 2c "Diff coverage" blocking "$PACKAGE_NAME" PASS "no changed production line" ""; continue
    fi
    cov="$(find "$LOGS/coverage-unit" -name 'coverage.cobertura.xml' 2>/dev/null | head -n1 || true)"
    if [[ ! -s "$cov" ]]; then
      add 2c "Diff coverage" blocking "$PACKAGE_NAME" SKIP "no unit coverage report to read" ""; continue
    fi
    result="$LOGS/2c-diff-coverage.log"
    diff_line_hits "$ranges" "$cov" > "$result"
    total="$(count_lines "$(cat "$result")")"; uncovered="$(grep -c '^uncovered' "$result" || true)"
    if [[ "$total" -eq 0 ]]; then
      add 2c "Diff coverage" blocking "$PACKAGE_NAME" PASS "no instrumentable line among the changed ones" "$result"
    elif [[ "$uncovered" -eq 0 ]]; then
      add 2c "Diff coverage" blocking "$PACKAGE_NAME" PASS "$total changed line(s), all covered by unit tests" "$result"
    else
      first="$(grep -m1 '^uncovered' "$result" | cut -f2)"
      add 2c "Diff coverage" blocking "$PACKAGE_NAME" FAIL \
        "$uncovered of $total changed line(s) not covered by unit tests; first: $first: $(source_line "$root" "$first")" "$result"
    fi
  done
}

package_path_in() {
  local rel="${PACKAGE_DIR#"$1"}"; echo "${rel#/}"
}

changed_production_lines() {
  awk -F'\t' -v pkg="$1" '
    (pkg == "" || index($1, pkg "/") == 1) && $1 ~ /\.cs$/ && $1 !~ /\.Tests\// && $1 !~ /\/(bin|obj)\//'
}

diff_line_hits() {
  awk -F'\t' '
    FNR == NR { range_path[NR] = $1; range_start[NR] = $2; range_end[NR] = $3; ranges = NR; next }
    /<source>/ { source = $0; sub(/.*<source>/, "", source); sub(/<\/source>.*/, "", source) }
    /<class / { match($0, /filename="[^"]+"/); file = substr($0, RSTART + 10, RLENGTH - 11); if (file !~ /^\//) file = source file }
    /<line / {
      match($0, /number="[0-9]+"/); n = substr($0, RSTART + 8, RLENGTH - 9) + 0
      match($0, /hits="[0-9]+"/); h = substr($0, RSTART + 6, RLENGTH - 7) + 0
      for (r = 1; r <= ranges; r++) {
        path = range_path[r]
        if (n < range_start[r] || n > range_end[r]) continue
        if (length(file) < length(path) || substr(file, length(file) - length(path) + 1) != path) continue
        if (length(file) > length(path) && substr(file, length(file) - length(path), 1) != "/") continue
        key = path ":" n; seen[key] = 1; if (h > 0) hit[key] = 1
      }
    }
    END { for (key in seen) print (key in hit ? "covered" : "uncovered") "\t" key }' "$1" "$2" | sort -t: -k1,1 -k2,2n
}

source_line() {
  local path="${2%:*}" line="${2##*:}"
  sed -n "${line}p" "$1/$path" 2>/dev/null | sed -E 's/^[[:space:]]+//; s/[[:space:]]+$//' | cut -c1-80
}

MUTATION_ON_CHANGED_LINES='.status=="Survived" or .status=="NoCoverage" or .status=="Killed" or .status=="Timeout" or .status=="CompileError"'
_MUT_CHANGED=()
_MUT_CHANGED_LINES=()

_mutation_report() {
  if [[ -n "${GATE_MUTATION_REPORT:-}" ]]; then
    [[ "$GATE_MUTATION_REPORT" == /* ]] && echo "$GATE_MUTATION_REPORT" || echo "$PACKAGE_DIR/$GATE_MUTATION_REPORT"
    return
  fi
  local c; c="$(cget .mutationReport)"
  [[ -n "$c" ]] && { echo "$PACKAGE_DIR/$c"; return; }
  find "$PACKAGE_DIR" -name 'mutation-report.json' -not -path '*/bin/*' -not -path '*/obj/*' 2>/dev/null | sort | tail -n1
}

_mutation_file_changed() {
  local p="$1" c
  for c in "${_MUT_CHANGED[@]}"; do
    [[ "$c" == "$p" || "$c" == */"$p" || "$p" == */"$c" ]] && return 0
  done
  return 1
}

_build_changed_line_ranges() {
  _MUT_CHANGED_LINES=()
  local root base entry
  root="$(git -C "$SCOPE_DIR" rev-parse --show-toplevel 2>/dev/null)" || return 0
  base="$(default_base_ref)"
  local parse='
    /^\+\+\+ /{ f=$2; sub(/^b\//,"",f); next }
    /^@@ /{
      m=$3; sub(/^\+/,"",m); n=split(m,p,",");
      start=p[1]+0; len=(n>1)?p[2]+0:1;
      if (len>0 && f!="/dev/null") print f"\t"start"\t"(start+len-1);
    }'
  while IFS= read -r entry; do [[ -n "$entry" ]] && _MUT_CHANGED_LINES+=("$entry"); done < <(
    { [[ -n "$base" ]] && git -C "$root" diff --unified=0 --diff-filter=ACMR "$base"...HEAD -- '*.cs' 2>/dev/null
      git -C "$root" diff --unified=0 --diff-filter=ACMR HEAD -- '*.cs' 2>/dev/null
    } | awk "$parse"
    git -C "$root" ls-files --others --exclude-standard -- '*.cs' 2>/dev/null \
      | while IFS= read -r entry; do [[ -n "$entry" ]] && printf '%s\t1\t2147483647\n' "$entry"; done
  )
}

_mutation_line_changed() {
  local p="$1" ln="$2" entry ef rest es ee
  [[ "$ln" =~ ^[0-9]+$ ]] || return 1
  for entry in "${_MUT_CHANGED_LINES[@]}"; do
    ef="${entry%%$'\t'*}"; rest="${entry#*$'\t'}"; es="${rest%%$'\t'*}"; ee="${rest##*$'\t'}"
    [[ "$ef" == "$p" || "$ef" == */"$p" || "$p" == */"$ef" ]] || continue
    (( ln >= es && ln <= ee )) && return 0
  done
  return 1
}

_pkg_has_changes() {
  local rel="" c
  [[ -n "$root" && "$PACKAGE_DIR" != "$root" ]] && rel="${PACKAGE_DIR#"$root"/}"
  for c in "${_MUT_CHANGED[@]}"; do
    [[ -z "$rel" || "$c" == "$rel/"* ]] && return 0
  done
  return 1
}

_pkg_is_tracked() {
  find "$PACKAGE_DIR" -name 'stryker-config.json' -not -path '*/bin/*' -not -path '*/obj/*' 2>/dev/null | grep -q .
}

stage_mutation() {
  local i report log root rel first count tested uncompiled f status line normf
  root="$(git -C "$SCOPE_DIR" rev-parse --show-toplevel 2>/dev/null || true)"
  _MUT_CHANGED=()
  [[ -n "$root" ]] && while IFS= read -r rel; do [[ -n "$rel" ]] && _MUT_CHANGED+=("$rel"); done < <(changed_cs_files)
  _build_changed_line_ranges

  for i in "${!PKG_DIR[@]}"; do
    _use_pkg "$i"
    log="$LOGS/3-mutation.log"

    if [[ ${#_MUT_CHANGED[@]} -eq 0 ]] || ! _pkg_has_changes; then
      add 3 "Mutation" blocking "${PKG_NAME[$i]}" PASS "no changed .cs files here"; continue
    fi
    if ! _pkg_is_tracked; then
      add 3 "Mutation" blocking "${PKG_NAME[$i]}" PASS "not mutation-tracked (no stryker-config.json)"; continue
    fi

    report="$(_mutation_report)"
    if [[ -z "$report" || ! -f "$report" ]] || ! jq -e . "$report" >/dev/null 2>&1; then
      add 3 "Mutation" blocking "${PKG_NAME[$i]}" SKIP "no usable mutation report — run dotnet stryker" "${report:-}"; continue
    fi

    : > "$log"; first=""; count=0; tested=0; uncompiled=0
    while IFS=$'\t' read -r f status line; do
      [[ -n "$f" ]] || continue
      normf="$f"; [[ "$normf" == /* && -n "$root" ]] && normf="${normf#"$root"/}"
      _mutation_file_changed "$normf" || continue
      _mutation_line_changed "$normf" "$line" || continue
      if [[ "$status" == "CompileError" ]]; then uncompiled=$((uncompiled + 1)); continue; fi
      tested=$((tested + 1))
      [[ "$status" == "Survived" || "$status" == "NoCoverage" ]] || continue
      count=$((count + 1)); echo "$status  $normf:$line" >> "$log"
      [[ -z "$first" ]] && first="$normf:$line ($status)"
    done < <(jq -r ".files | to_entries[] | .key as \$f | .value.mutants[] | select($MUTATION_ON_CHANGED_LINES) | \"\(\$f)\t\(.status)\t\(.location.start.line // 0)\"" "$report")

    if [[ $count -gt 0 ]]; then
      add 3 "Mutation" blocking "${PKG_NAME[$i]}" FAIL "$count new survivor(s) — first: $first" "$log"
    elif [[ $tested -eq 0 && $uncompiled -gt 0 ]]; then
      add 3 "Mutation" blocking "${PKG_NAME[$i]}" SKIP "$uncompiled mutant(s) on changed lines failed to compile, none tested" "$report"
    else
      add 3 "Mutation" blocking "${PKG_NAME[$i]}" PASS "no survivors on changed lines ($tested tested)" "$report"
    fi
  done
}
