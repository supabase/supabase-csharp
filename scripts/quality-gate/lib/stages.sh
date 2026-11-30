# lib/stages.sh — the gauntlet, one definition per stage (QUALITY_RUBRIC §4).
#
# Every stage is written ONCE and runs for both scopes. The scope is carried in a
# handful of globals set by discovery in gate.sh:
#
#   PKG_DIR/PKG_NAME/PKG_PROJ/PKG_TEST[]  the package(s) — one entry, or many
#   BUILD_TARGET   what `dotnet build` compiles: a package's test project
#                  (fast, single scope) or the .sln (solution scope)
#   SCAN_TARGET    what security + api-declared inspect: the production project or
#                  the .sln
#   SCOPE_DIR      the git / PublicAPI / stack root (package dir, or repo root)
#
# Per-package stages (build attribution, tests, e2e) loop over the arrays; the
# genuinely scope-wide stages (security, api-declared, api-diff) run once.

# Bind the per-package context ($PROJECT, $TEST_PROJECT, $BASELINE, $OUT, …) that
# warn_verdict / save_baseline / the loggers read.
_use_pkg() {  # _use_pkg <index>
  local i="$1"
  PACKAGE_DIR="${PKG_DIR[$i]}"; PACKAGE_NAME="${PKG_NAME[$i]}"
  PROJECT="${PKG_PROJ[$i]}"; TEST_PROJECT="${PKG_TEST[$i]}"
  BASELINE="$PACKAGE_DIR/.gate-baseline.json"
  OUT="$PACKAGE_DIR/.gate"; LOGS="$OUT/logs"; mkdir -p "$LOGS"
  PRIMARY_FRAMEWORK="$(test_frameworks | tail -n1)"
}

# The bound package's test frameworks, as its test project lists them. The last one is
# the primary framework: the coverage baseline, E2E and --fast run there only. The full
# gate and --part hermetic also run the hermetic tests on each of the others, so a
# behavior that differs on an older runtime the packages support is caught.
test_frameworks() {
  grep -oE '<TargetFrameworks?>[^<]+' "$TEST_PROJECT" 2>/dev/null | head -n1 | sed -E 's/<[^>]+>//' | tr ';' '\n' | sed '/^$/d' || true
}

no_tests_matched() { grep -qi 'no test matches the given testcase filter' "$1" 2>/dev/null; }

first_failure() {  # first failed test name, for an actionable summary line
  grep -oE '^\s*(Failed|X) [A-Za-z0-9_.]+' "$1" 2>/dev/null \
    | head -n1 | sed -E 's/^\s*(Failed|X) //' || true
}

# ============================================================ 1a  build + baseline
# --no-incremental is load-bearing: on an incremental build, up-to-date projects
# emit no warnings, so the count reads zero and the baseline check passes on a
# change that added ten.
BUILD_OK=0
stage_build() {
  local log="$SCOPE_LOGS/1a-build.log"
  touch "$SCOPE_LOGS/.build-started"   # stage_package_consumer takes only packages newer than this
  run "$log" dotnet build "$BUILD_TARGET" -c Release --no-incremental -v n -nologo
  if [[ $RC -ne 0 ]]; then
    add 1a "Build (analyzers)" block "" FAIL "build failed (exit $RC)" "$log"; BUILD_OK=0; return
  fi
  BUILD_OK=1
  # Attribute the build's warnings to each package by its OWN two csprojs: building
  # pulls in dependency packages whose warnings are emitted under their own csproj;
  # counting those would make a package carry its dependencies' debt.
  local i v
  for i in "${!PKG_DIR[@]}"; do
    _use_pkg "$i"
    parse_warnings "$log" "$OUT/warnings.txt" "$OUT/warnings-by-code.txt" "$PROJECT" "$TEST_PROJECT"
    v="$(warn_verdict "$OUT/warnings-by-code.txt")"
    add 1a "Build (analyzers)" block "${PKG_NAME[$i]}" "${v%%|||*}" "${v#*|||}" "$log"
    # Read-only unless --overwrite-baseline: a PR/local run reads the baseline for
    # its verdict but never writes it (updating it is a post-merge maintainer step).
    if [[ "${OVERWRITE_BASELINE:-0}" -eq 1 ]]; then save_baseline; fi
  done
  # Restore scope for the scope-wide helpers below; a per-package baseline must not
  # leak into cget for the solution-wide format/api stages.
  BASELINE=""
}

# ============================================================ 1b  format + naming
# dotnet build does not enforce naming (IDE1006) even with EnforceCodeStyleInBuild;
# dotnet format is the naming gate, which is why it is a separate required stage.
# Scoped to CHANGED files (QUALITY_RUBRIC §4): running it project-wide would fail a
# debt-carrying package on legacy code the change never touched.

default_base_ref() {
  # Override for callers that already know the exact commit to diff against —
  # e.g. format-master.yml, which runs ON master post-merge, where every one of
  # origin/HEAD/main/master below IS the current commit (a no-op diff). Not read
  # from .gate-config.json: this is a per-invocation override, not repo config.
  [[ -n "${GATE_FORMAT_BASE_REF:-}" ]] && { echo "$GATE_FORMAT_BASE_REF"; return; }
  local r; r="$(cget .formatBaseRef)"
  [[ -n "$r" ]] && { echo "$r"; return; }
  for c in origin/HEAD origin/main origin/master main master; do
    git -C "$SCOPE_DIR" rev-parse --verify -q "$c" >/dev/null 2>&1 && { echo "$c"; return; }
  done
  echo ""
}

changed_cs_files() {  # repo-RELATIVE paths, committed + staged + unstaged + untracked
  local root base scope_rel
  root="$(git -C "$SCOPE_DIR" rev-parse --show-toplevel 2>/dev/null)" || return 1
  base="$(default_base_ref)"
  # Only files inside the gated scope are this run's concern. The diff is taken from
  # the repo root (so paths are repo-relative and route to their project), but a run
  # over `packages` must not be failed by a changed .cs that lives in the gate's own
  # fixtures, in scripts/, or in any tree the invocation does not gate. scope_rel is
  # the scope as a repo-relative prefix ("" when the scope IS the repo root, i.e. no
  # filtering — every discovered project is under root anyway).
  #
  # The fixtures exclusion below is unconditional, not folded into that scope_rel
  # filter: a bare `gate.sh` run (scope_rel="") covers the whole repo, and a changed
  # .cs planted under scripts/quality-gate/fixtures/*/overlay never belongs to any
  # discovered package (those overlay fragments aren't complete, buildable projects)
  # — left unfiltered, such a file can never be attributed to a package's format
  # check, and if it's the only changed .cs file, that reads as "matched 0 changed
  # files — nothing was inspected", a false FAIL on code that isn't gated at all.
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

# `dotnet format --include` resolves paths against the *process* cwd and silently
# matches nothing when given an absolute path — which exits 0 and reads as clean.
# So: run from the git root and pass repo-relative paths. Includes are routed to
# the project that owns them, and the stage fails if nothing was inspected, because
# "inspected nothing" must never report as "clean".
stage_format() {
  local log="$SCOPE_LOGS/1b-format.log" root
  # --bypass-format (PR-time CI only, see gate.sh): report as a signal, not a
  # blocking stage. A human contributor can't always fix a violation themselves
  # the way an agent can; master gets auto-formatted post-merge regardless (see
  # .github/workflows/format-master.yml), so this run's verdict shouldn't block
  # on it. Local/agent runs never set this — format stays blocking for them.
  local kind="block"; [[ "${BYPASS_FORMAT:-0}" -eq 1 ]] && kind="signal"
  if ! root="$(git -C "$SCOPE_DIR" rev-parse --show-toplevel 2>/dev/null)"; then
    add 1b "Format + naming" "$kind" "" SKIP "not a git repository — cannot scope to changed files" ""
    return
  fi
  local files=() rel
  while IFS= read -r rel; do [[ -n "$rel" && -f "$root/$rel" ]] && files+=("$rel"); done < <(changed_cs_files)
  if [[ ${#files[@]} -eq 0 ]]; then
    add 1b "Format + naming" "$kind" "" PASS "no changed .cs files in the gated scope" ""; return
  fi

  : > "$log"
  local i p pdir inc rf rc pkg_matched pkg_fail any=0
  for i in "${!PKG_DIR[@]}"; do
    pkg_matched=0; pkg_fail=0
    for p in "${PKG_PROJ[$i]}" "${PKG_TEST[$i]}"; do
      pdir="$(dirname "$p")"; pdir="${pdir#$root/}"
      inc=()
      for rf in "${files[@]}"; do [[ "$rf" == "$pdir/"* ]] && inc+=("$rf"); done
      [[ ${#inc[@]} -eq 0 ]] && continue
      pkg_matched=$(( pkg_matched + ${#inc[@]} )); any=1
      echo "== $p (${#inc[@]} file(s)) ==" >> "$log"
      set +e
      ( cd "$root" && dotnet format "$p" --verify-no-changes --severity warn --include "${inc[@]}" ) >>"$log" 2>&1
      rc=$?
      set -e
      [[ $rc -ne 0 ]] && pkg_fail=1
    done
    [[ $pkg_matched -eq 0 ]] && continue     # this package holds none of the changed files
    if [[ $pkg_fail -eq 0 ]]; then
      add 1b "Format + naming" "$kind" "${PKG_NAME[$i]}" PASS "$pkg_matched changed file(s) clean" "$log"
    else
      add 1b "Format + naming" "$kind" "${PKG_NAME[$i]}" FAIL \
        "$pkg_matched changed file(s) with violations — fix: (cd $root && dotnet format <proj> --include <files>)" "$log"
    fi
  done

  # Includes that matched no gated project mean nothing was inspected — never clean.
  # An explicit `if`, not `[[ ]] && …`: as a function's last command that idiom
  # returns non-zero when the test is false, and under `set -e` a stage returning
  # non-zero would abort the run before the report prints.
  if [[ $any -eq 0 ]]; then
    add 1b "Format + naming" "$kind" "" FAIL \
      "matched 0 of ${#files[@]} changed .cs file(s) — none fall under a gated project; nothing was inspected" "$log"
  fi
  return 0
}

# ============================================================= 2  inner loop
# TestCategory!=E2E also admits uncategorised tests deliberately: the
# TestConventions guardrails fail on anything uncategorised, so it surfaces as a
# red test rather than being silently filtered away.
#
# Packages run in parallel (for_each_package_in_parallel); rows are still added in
# package order, so the report doesn't depend on which run finishes first.
stage_inner_loop() {
  local i
  for_each_package_in_parallel run_inner_loop
  for i in "${!PKG_DIR[@]}"; do
    _use_pkg "$i"
    add_hermetic_row "Inner loop (Unit + Contract)" "$LOGS/2-inner-loop.log"
  done
}

# --part hermetic: the hermetic runs alone, with the coverage the baseline gates. E2E
# runs in its own CI job (--part e2e), so it never waits for a stack here.
stage_hermetic_tests() {
  local i
  for_each_package_in_parallel run_hermetic_tests
  for i in "${!PKG_DIR[@]}"; do
    _use_pkg "$i"
    rm -rf "$LOGS/coverage-e2e"   # an earlier full run's E2E report would add a stale "full" figure
    add_hermetic_row "Tests (Unit + Contract)" "$LOGS/2-tests-hermetic.log"
  done
  add_other_framework_rows
}

# One row per package and framework besides the primary one, in a phase of their own
# after the main rows. A runtime that isn't installed is SKIP: those tests didn't run.
add_other_framework_rows() {
  local i result framework
  for i in "${!PKG_DIR[@]}"; do
    _use_pkg "$i"
    for result in "$LOGS"/2-tests-hermetic-*.log "$LOGS"/2-tests-hermetic-*.skipped; do
      [[ -e "$result" ]] || continue
      framework="${result##*/2-tests-hermetic-}"; framework="${framework%.*}"
      if [[ "$result" == *.skipped ]]; then
        add 2 "Unit + Contract on $framework" block "$PACKAGE_NAME" SKIP "$(cat "$result") — not run" ""
      else
        add_hermetic_row "Unit + Contract on $framework" "$result"
      fi
    done
  done
}

# add_hermetic_row <name> <log> — the bound package's row for a TestCategory!=E2E run,
# whose exit code is beside the log. An empty run is checked BEFORE the exit code:
# `dotnet test` exits 0 when the filter matches no tests on current SDKs, so a zero
# exit with zero tests would otherwise record PASS "green" — a stage that executed
# nothing reading as passed.
add_hermetic_row() {
  local name="$1" log="$2" rc sum
  rc="$(cat "${log%.log}.rc")"
  sum="$(grep -E '^(Passed|Failed|Skipped)!' "$log" 2>/dev/null | tail -n1 || true)"
  if no_tests_matched "$log"; then
    add 2 "$name" block "$PACKAGE_NAME" FAIL "no tests matched TestCategory!=E2E — the package has no inner loop" "$log"
  elif [[ $rc -eq 0 && -n "$(skipped_tests_detail "$log")" ]]; then
    add 2 "$name" block "$PACKAGE_NAME" FAIL "$(skipped_tests_detail "$log")" "$log"
  elif [[ $rc -eq 0 ]]; then
    add 2 "$name" block "$PACKAGE_NAME" PASS "${sum:-green}" "$log"
  else
    add 2 "$name" block "$PACKAGE_NAME" FAIL "$(failed_run_detail "$log")" "$log"
  fi
}

run_inner_loop() {
  run "$LOGS/2-inner-loop.log" dotnet test "$TEST_PROJECT" -c Release --no-build ${PRIMARY_FRAMEWORK:+-f "$PRIMARY_FRAMEWORK"} \
    --filter "TestCategory!=E2E" -v minimal
  echo "$RC" > "$LOGS/2-inner-loop.rc"
}

# for_each_package_in_parallel <function> — runs <function> once per package, bound to
# that package (_use_pkg), as background processes: at most one per CPU, so timing-
# sensitive tests don't compete for more than the machine has. Each call records its
# own outcome in files under $LOGS. Polls `jobs` instead of `wait -n`, which the
# bash 3.2 shipped with macOS lacks.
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

# ===================================================================== 7  E2E part
# --part e2e: the build is a prerequisite only. Its warnings are judged by --part
# hermetic, so an incremental build is enough, and fast when CI built ahead while the
# stack started.
stage_build_for_e2e() {
  local log="$SCOPE_LOGS/1a-build.log"
  run "$log" dotnet build "$BUILD_TARGET" -c Release -nologo
  if [[ $RC -ne 0 ]]; then
    add 1a "Build" block "" FAIL "build failed (exit $RC)" "$log"; BUILD_OK=0
  else
    add 1a "Build" block "" PASS "built — warnings are judged by --part hermetic" "$log"; BUILD_OK=1
  fi
}

# One package at a time: E2E runs share one stack (see stage_tests_full). No coverage:
# the gated coverage is hermetic, and instrumentation would only slow the run.
stage_e2e() {
  local i log
  for i in "${!PKG_DIR[@]}"; do
    _use_pkg "$i"
    log="$LOGS/7-e2e.log"
    run "$log" dotnet test "$TEST_PROJECT" -c Release --no-build ${PRIMARY_FRAMEWORK:+-f "$PRIMARY_FRAMEWORK"} \
      --filter "TestCategory=E2E" -v minimal
    if no_tests_matched "$log"; then
      add 7 "E2E / acceptance" block "$PACKAGE_NAME" PASS "no E2E tests in this package" "$log"
    elif [[ $RC -eq 0 && -n "$(skipped_tests_detail "$log")" ]]; then
      add 7 "E2E / acceptance" block "$PACKAGE_NAME" FAIL "$(skipped_tests_detail "$log")" "$log"
    elif [[ $RC -eq 0 ]]; then
      add 7 "E2E / acceptance" block "$PACKAGE_NAME" PASS "$(passed_count "$log") passed" "$log"
    else
      add 7 "E2E / acceptance" block "$PACKAGE_NAME" FAIL "$(failed_run_detail "$log")" "$log"
    fi
  done
}

# ================================================================ 6  package consumer
# Builds and runs a small app (.consumerProject in config) against the packages this
# run's build produced, the way a user installs them: a missing dependency declaration,
# a wrong target framework asset or a type left out of a package fails here, though the
# solution itself compiles. Not configured → no row.
#
# TRAP: the NuGet cache may already hold the PUBLISHED package of the same version, and
# restore would silently use it. So the app restores into its own packages folder, with
# the packages under test mapped to a local feed of this build's output only. It is
# copied out of the repository first, so no Directory.*.props of ours applies to it.
stage_package_consumer() {
  local app; app="$(cget .consumerProject)"; [[ -n "$app" ]] || return 0
  if [[ $BUILD_OK -eq 0 ]]; then add 6 "Package consumer" block "" SKIP "not run — build failed" ""; return; fi
  local root log="$SCOPE_LOGS/6-consumer.log" work packages
  root="$(git -C "$SCOPE_DIR" rev-parse --show-toplevel 2>/dev/null || echo "$SCOPE_DIR")"
  work="$(mktemp -d "${TMPDIR:-/tmp}/gate-consumer.XXXXXX")"
  mkdir -p "$work/feed" && cp -R "$root/$app/." "$work/app"
  find "$SCOPE_DIR" -path '*/bin/Release/*' -name '*.nupkg' -newer "$SCOPE_LOGS/.build-started" -exec cp {} "$work/feed" \;
  packages="$(find "$work/feed" -name '*.nupkg' | wc -l | tr -d ' ')"
  if [[ "$packages" -eq 0 ]]; then
    add 6 "Package consumer" block "" FAIL "the build produced no package to consume" ""; rm -rf "$work"; return
  fi
  consumer_nuget_config "$work" > "$work/app/nuget.config"
  # A net8.0 app on whichever runtime is installed: loading the packages' assemblies is the point.
  DOTNET_ROLL_FORWARD=Major run "$log" dotnet run --project "$work/app" -c Release
  if [[ $RC -eq 0 ]]; then
    add 6 "Package consumer" block "" PASS "$packages package(s) installed from this build; the app builds and runs" "$log"
    trim_analysis "$work"
  else
    add 6 "Package consumer" block "" FAIL "the app doesn't build or run against this build's packages — see log" "$log"
    add 6b "Trim analysis" signal "" SKIP "not run — the consumer app doesn't build" ""
  fi
  rm -rf "$work"
}

# 6b, a signal: a trimmed publish of the same app, counting the trim warnings in the
# packages under test, which are attributed by the root namespace of their package ids.
# Trimming and native AOT need code that doesn't depend on members the trimmer can't
# see; the count shows how far the packages are from that. TrimmerSingleWarn=false,
# since by default a publish collapses each package's warnings into one IL2104.
trim_analysis() {
  local work="$1" log="$SCOPE_LOGS/6b-trim.log" roots warnings
  run "$log" dotnet publish "$work/app" -c Release --use-current-runtime -p:PublishTrimmed=true -p:TrimmerSingleWarn=false -o "$work/trimmed"
  if [[ $RC -ne 0 ]]; then
    add 6b "Trim analysis" signal "" SKIP "the trimmed publish failed (exit $RC) — see log" "$log"; return
  fi
  roots="$(package_ids "$work" | cut -d. -f1 | sort -u | paste -sd'|' -)"
  warnings="$(grep -oE "warning IL[0-9]+: ($roots)\.[^:]+" "$log" | sed 's/^warning //' | sort -u || true)"
  if [[ -z "$warnings" ]]; then
    add 6b "Trim analysis" signal "" PASS "no trim warning in the packages" "$log"
  else
    add 6b "Trim analysis" signal "" FAIL \
      "$(count_lines "$warnings") trim warning(s) in the packages ($(warning_codes "$warnings")); first: $(printf '%s' "$warnings" | head -n1)" "$log"
  fi
}

warning_codes() {  # warning_codes <warnings> — "IL2026 ×11, IL2067 ×1"
  printf '%s\n' "$1" | grep -oE '^IL[0-9]+' | sort | uniq -c | sort -rn | awk '{ printf "%s%s ×%s", separator, $2, $1; separator = ", " }'
}

package_ids() {  # package_ids <work> — the ids of the packages in the consumer's feed
  local f
  for f in "$1"/feed/*.nupkg; do basename "$f" | sed -E 's/\.[0-9]+\.[0-9]+\.[0-9]+([-.][^/]*)?\.nupkg$//'; done | sort -u
}

consumer_nuget_config() {  # consumer_nuget_config <work> — this build's packages from the feed, the rest from nuget.org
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

# ================================================================= 4  security
# Trap: `dotnet list package --vulnerable` exits 0 even when it finds
# vulnerabilities — the exit code is worthless, the text has to be parsed. Clean
# requires POSITIVE confirmation ("no vulnerable packages"), never merely the
# absence of the findings line: if the tool's output drifts, absence would read as
# clean. It needs network — offline is SKIP, never PASS.
#
# An advisory accepted with <NuGetAuditSuppress Include="<advisory url>" /> (the
# restore audit's own mechanism) is left out: `dotnet list` doesn't apply it.
#
# Blocking only when the change is the cause: an advisory on a SHIPPED package (a
# packable production project) when the change touches dependency files. The same
# advisory with dependencies untouched was published since the last change, which is
# not this change's to fix; one in a test or tooling project never reaches users.
# Both are signals.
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
    add 4 "Dependency vulnerabilities" signal "" SKIP "no network — scan not performed" "$log"; return
  elif [[ $worst -ne 0 ]]; then
    add 4 "Dependency vulnerabilities" signal "" SKIP "command failed (exit $worst)" "$log"; return
  elif ! grep -qiE 'has the following vulnerable packages|no vulnerable packages' "$log"; then
    add 4 "Dependency vulnerabilities" signal "" SKIP \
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
    add 4 "Dependency vulnerabilities" signal "" PASS "none known$accepted_note" "$log"
  elif [[ -n "$shipped" ]] && dependencies_changed; then
    add 4 "Dependency vulnerabilities" block "" FAIL \
      "$(count_lines "$shipped") advisory(ies) on shipped packages, and this change touches dependencies — fix the version, or accept it with NuGetAuditSuppress; first: $(advisory_summary "$shipped")" "$log"
  elif [[ -n "$shipped" ]]; then
    add 4 "Dependency vulnerabilities" signal "" FAIL \
      "$(count_lines "$shipped") advisory(ies) on shipped packages, not introduced by this change; first: $(advisory_summary "$shipped")" "$log"
  else
    add 4 "Dependency vulnerabilities" signal "" FAIL \
      "$(count_lines "$open") advisory(ies) in test or tooling projects only; first: $(advisory_summary "$open")" "$log"
  fi
}

# vulnerable_packages <log> — one line per finding: project, package, resolved version,
# advisory url. Top-level rows have a Requested column that transitive rows lack, so the
# resolved version is counted from the end: it precedes the severity and the url.
vulnerable_packages() {
  awk '
    /has the following vulnerable packages/ { match($0, /`[^`]+`/); project = substr($0, RSTART + 1, RLENGTH - 2); next }
    /^[[:space:]]*> / && project != "" { print project "\t" $2 "\t" $(NF - 2) "\t" $NF }' "$1" | sort -u
}

advisory_summary() { printf '%s\n' "$1" | head -n1 | awk -F'\t' '{ print $2 " " $3 " in " $1 " (" $4 ")" }'; }

# The advisory urls accepted anywhere in the repository's MSBuild files.
suppressed_advisories() {
  local root; root="$(git -C "$SCOPE_DIR" rev-parse --show-toplevel 2>/dev/null || echo "$SCOPE_DIR")"
  grep -rhoE 'NuGetAuditSuppress[[:space:]]+Include="[^"]+"' "$root" \
    --include='*.props' --include='*.targets' --include='*.csproj' 2>/dev/null \
    | grep -v '/scripts/quality-gate/fixtures/' | sed -E 's/.*Include="([^"]+)"/\1/' | sort -u || true
}

# The production projects that ship as packages, by project name as `dotnet list` prints it.
shipped_project_names() {
  local p
  for p in "${PKG_PROJ[@]}"; do
    grep -qiE '<IsPackable>[[:space:]]*false' "$p" 2>/dev/null || basename "$p" .csproj
  done
}

# True when the change touches a file that decides which package versions are used.
dependencies_changed() {
  local root base; root="$(git -C "$SCOPE_DIR" rev-parse --show-toplevel 2>/dev/null)" || return 1
  base="$(default_base_ref)"
  { [[ -n "$base" ]] && git -C "$root" diff --name-only "$base"...HEAD
    git -C "$root" diff --name-only HEAD
    git -C "$root" ls-files --others --exclude-standard; } 2>/dev/null \
    | grep -v '^scripts/quality-gate/fixtures/' \
    | grep -qiE '(^|/)([^/]+\.csproj|Directory\.Packages\.props|Directory\.Build\.(props|targets)|global\.json|nuget\.config)$'
}

# ========================================================= 5a  public API declared
# Blocking. The compile pins PublicApiAnalyzers diagnostics to "suggestion" so
# adding a public member never breaks the inner loop; enforcement lives here
# instead: `dotnet format` re-derives the surface and its exit code says whether
# the committed PublicAPI.*.txt still match.
#
# TRAP: `--diagnostics` takes SPACE-separated ids. Comma-separated ("RS0016,RS0017")
# is read as one unknown id — matches nothing, fixes nothing, exits 0 (false "in
# sync"). Do not "tidy" the spaces into commas. Exit 0 (in sync), 2 (out of sync),
# anything else (could not run) -> SKIP, because "couldn't check" is never "declared".
stage_api_sync() {
  local log="$SCOPE_LOGS/5a-api-sync.log"
  if [[ "$SCAN_TARGET" == *.csproj ]] && ! grep -qi 'PublicApiAnalyzers' "$SCAN_TARGET" 2>/dev/null; then
    add 5a "Public API declared" block "" SKIP \
      "PublicApiAnalyzers not referenced by $(basename "$SCAN_TARGET") — surface is untracked" ""; return
  fi
  if ! find "$SCOPE_DIR" -name 'PublicAPI.*.txt' -not -path '*/obj/*' 2>/dev/null | grep -q .; then
    add 5a "Public API declared" block "" SKIP \
      "no PublicAPI.*.txt under scope — nothing to verify against" ""; return
  fi
  run "$log" dotnet format analyzers "$SCAN_TARGET" --verify-no-changes --severity info --diagnostics RS0016 RS0017
  case $RC in
    0) add 5a "Public API declared" block "" PASS "PublicAPI.*.txt matches the compiled surface" "$log" ;;
    2) add 5a "Public API declared" block "" FAIL \
         "undeclared or stale public surface — sync + commit: dotnet format analyzers <proj> --severity info --diagnostics RS0016 RS0017" "$log" ;;
    *) add 5a "Public API declared" block "" SKIP "dotnet format could not run (exit $RC) — see log" "$log" ;;
  esac
}

# ============================================================== 5  public API diff
# Blocking on a break, which must come with its migration guide entry in the same
# change: the maintainer still decides whether to break, the gate makes sure the
# decision is written down for users (docs/migrations, or .migrationsDir in config).
#
# A break is a member leaving the SHIPPED surface. The analyzer's fix records it as a
# `*REMOVED*<member>` line added to PublicAPI.Unshipped.txt; a hand edit removes the
# line from PublicAPI.Shipped.txt. Three changes are not breaks: entries coming and
# going within Unshipped (never released); the post-release fold (mark-api-shipped.sh),
# which removes a marker from Unshipped together with the Shipped line it names; and
# a member whose entry is replaced in the same change — the analyzer writes a const's
# value, parameters, nullability and return type into the entry, so changing any of
# them retires the old line and adds a new one for the same member. Those are
# reported as changed; a binary-breaking change among them fails package validation
# (Directory.Build.targets) instead.
stage_api_diff() {
  local log="$SCOPE_LOGS/5-api-diff.log" root
  root="$(git -C "$SCOPE_DIR" rev-parse --show-toplevel 2>/dev/null)" || {
    add 5 "Public API diff" block "" SKIP "not a git repository" ""; return; }
  find "$SCOPE_DIR" -name 'PublicAPI.*.txt' -not -path '*/obj/*' 2>/dev/null | grep -q . || {
    add 5 "Public API diff" block "" SKIP "PublicApiAnalyzers not wired — surface changes unreviewed" ""; return; }

  local base shipped unshipped; base="$(default_base_ref)"
  shipped="$(api_file_diff "$base" '*PublicAPI.Shipped.txt')"
  unshipped="$(api_file_diff "$base" '*PublicAPI.Unshipped.txt')"
  printf '%s\n%s\n' "$shipped" "$unshipped" > "$log"

  # A line added to Shipped is either folded in from Unshipped after a release, or a
  # hand edit replacing a shipped entry: it can make a retired member "changed", but it
  # is never an addition of its own.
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
    if [[ "$na" -gt 0 || "$nc" -gt 0 ]]; then add 5 "Public API diff" block "" PASS "$na member(s) added, $nc changed — no shipped member removed" "$log"
    else add 5 "Public API diff" block "" PASS "no shipped member removed" "$log"; fi
    return
  fi

  { echo; echo "BREAKING (removed from the shipped surface):"; printf '%s\n' "$breaking" | sed 's/^/  /'; } >> "$log"
  local guides; guides="$(cget .migrationsDir)"; guides="${guides:-docs/migrations}"
  if changed_under "$root" "$base" "$guides"; then
    add 5 "Public API diff" block "" PASS "$nb shipped member(s) removed — breaking, with a $guides/ entry" "$log"
  else
    add 5 "Public API diff" block "" FAIL \
      "$nb shipped member(s) removed — breaking: describe it under $guides/ in this change; first: $(printf '%s' "$breaking" | head -n1)" "$log"
  fi
}

# api_file_diff <base> <pathspec> — committed and working-tree changes to the matching
# files under the gated scope (a pathspec is relative to -C's directory). The gate's
# own fixtures are never gated content: their PublicAPI files plant removals on purpose.
api_file_diff() {
  local fixtures=':(top,exclude)scripts/quality-gate/fixtures'
  { [[ -n "$1" ]] && git -C "$SCOPE_DIR" diff --unified=0 "$1"...HEAD -- "$2" "$fixtures"
    git -C "$SCOPE_DIR" diff --unified=0 HEAD -- "$2" "$fixtures"; } 2>/dev/null || true
}

api_entries() {  # api_entries <+|-> <diff> — the API lines added or removed, without headers or #nullable
  printf '%s\n' "$2" | grep -E "^\\$1[^$1]" | sed 's/^.//' | grep -v '^#nullable' || true
}

# entries_by_member <shared|unshared> <entries> <others> — the entries whose member does
# (shared) or doesn't (unshared) also appear among <others>. The member is the entry up
# to its parameters, value or return type: `static A.B.Add(int a) -> int` is A.B.Add.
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

changed_under() {  # changed_under <root> <base> <dir> — committed, working-tree or untracked change in dir
  { [[ -n "$2" ]] && git -C "$1" diff --name-only "$2"...HEAD -- "$3"
    git -C "$1" diff --name-only HEAD -- "$3"
    git -C "$1" ls-files --others --exclude-standard -- "$3"; } 2>/dev/null | grep -q .
}

# ================================================================ stack probe
# Two ways to answer "is the stack up", in order of authority: `supabase status`
# from the dir holding supabase/config.toml (searched upward from the scope), then
# a probe of the endpoint the tests use — any HTTP status proves something is
# listening; only a failed connection means down. Called once from gate.sh
# (cached in $STACK_OK) to decide both which test path to run and which SKIP
# markers to emit, rather than probing twice.
supabase_root() {
  local d="$SCOPE_DIR"
  while [[ "$d" != "/" && -n "$d" ]]; do
    [[ -f "$d/supabase/config.toml" ]] && { echo "$d"; return 0; }
    d="$(dirname "$d")"
  done
  return 1
}

e2e_url() { local u; u="$(cget .e2eHealthUrl)"; echo "${u:-http://127.0.0.1:54321/auth/v1/health}"; }

STACK_CHECK=""   # how the call was made, so a false negative is diagnosable
stack_up() {
  local root
  if have supabase && root="$(supabase_root)"; then
    STACK_CHECK="supabase status in $root"
    ( cd "$root" && supabase status ) >"$SCOPE_LOGS/7-stack.log" 2>&1 && return 0 || return 1
  fi
  local url; url="$(e2e_url)"
  STACK_CHECK="probe of $url"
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

# Coverlet's VSTest collector instruments every assembly it can find in the test
# output dir by default — every ProjectReference along with the package under
# test, not just the package itself. Left unscoped, a package's "own" coverage
# report silently includes its dependencies' code too: a shared dependency (e.g.
# Core) gaining new, legitimately-uncovered-from-here lines then drags down every
# consumer's number, for a reason that has nothing to do with that consumer's own
# code or tests. That dependency's coverage is already tracked on its own row —
# counting it a second time, inside an unrelated package's number, is simply
# wrong, not just noisy. `;Include=[<AssemblyName>]*` scopes the collector to
# exactly the module under test. Confirmed necessary and sufficient directly: on
# a branch that only changes Core, every *downstream* package's row FAILed with
# multi-point regressions before this filter, and the newly-added Core classes
# (0% covered, as expected — they're exercised by Core's own tests) were exactly
# the extra lines showing up inside e.g. Functions' report. With the filter, that
# report contains only Functions' own classes.
pkg_assembly_name() {  # pkg_assembly_name <production-csproj>
  local n; n="$(grep -oE '<AssemblyName>[^<]+</AssemblyName>' "$1" 2>/dev/null | head -n1 | sed -E 's/<[^>]+>//g')"
  [[ -n "$n" ]] && echo "$n" || basename "$1" .csproj
}

# ============================================================ 2  tests (full)
# Full mode, stack reachable: two DISJOINT runs per package, each with coverage —
# hermetic (TestCategory!=E2E) then E2E (TestCategory=E2E). Together they execute
# every test exactly once. The hermetic runs go in parallel across packages; the E2E
# runs follow one package at a time, because they share one stack and the slowest
# of them (Realtime) measures real time windows that CPU contention could stretch. The hermetic report is the coverage baseline's source
# (lib/coverage.sh); stage_coverage merges both reports, line by line, for the
# informational "full incl. E2E" figure. One row per package carries both
# outcomes: it FAILs if either run does, so a red E2E test blocks like a red unit
# test. Both runs always execute: a red unit test does not hide E2E results.
#
# A package with no E2E tests is fine (its E2E run matches nothing); a package
# with no tests at all is not.
stage_tests_full() {
  local i hermetic_log e2e_log hermetic_rc e2e_rc
  for_each_package_in_parallel run_hermetic_tests
  for i in "${!PKG_DIR[@]}"; do
    _use_pkg "$i"
    run_tests_with_coverage "$LOGS/2-tests-e2e.log" "$LOGS/coverage-e2e" "TestCategory=E2E"
  done
  for i in "${!PKG_DIR[@]}"; do
    _use_pkg "$i"
    hermetic_log="$LOGS/2-tests-hermetic.log"; e2e_log="$LOGS/2-tests-e2e.log"
    hermetic_rc="$(cat "$LOGS/2-tests-hermetic.rc")"; e2e_rc="$(cat "$LOGS/2-tests-e2e.rc")"

    if no_tests_matched "$hermetic_log" && no_tests_matched "$e2e_log"; then
      add 2 "Tests (Unit + Contract + E2E)" block "${PKG_NAME[$i]}" FAIL \
        "no tests matched — the package has no tests at all" "$hermetic_log"
    elif ! no_tests_matched "$hermetic_log" && [[ $hermetic_rc -ne 0 ]]; then
      add 2 "Tests (Unit + Contract + E2E)" block "${PKG_NAME[$i]}" FAIL "$(failed_run_detail "$hermetic_log")" "$hermetic_log"
    elif ! no_tests_matched "$e2e_log" && [[ $e2e_rc -ne 0 ]]; then
      add 2 "Tests (Unit + Contract + E2E)" block "${PKG_NAME[$i]}" FAIL "$(failed_run_detail "$e2e_log")" "$e2e_log"
    elif [[ -n "$(skipped_tests_detail "$hermetic_log")" ]]; then
      add 2 "Tests (Unit + Contract + E2E)" block "${PKG_NAME[$i]}" FAIL "$(skipped_tests_detail "$hermetic_log")" "$hermetic_log"
    elif [[ -n "$(skipped_tests_detail "$e2e_log")" ]]; then
      add 2 "Tests (Unit + Contract + E2E)" block "${PKG_NAME[$i]}" FAIL "$(skipped_tests_detail "$e2e_log")" "$e2e_log"
    else
      add 2 "Tests (Unit + Contract + E2E)" block "${PKG_NAME[$i]}" PASS \
        "$(( $(passed_count "$hermetic_log") + $(passed_count "$e2e_log") )) passed (hermetic $(passed_count "$hermetic_log") + E2E $(passed_count "$e2e_log"))" \
        "$hermetic_log"
    fi
  done
  add_other_framework_rows
}

run_hermetic_tests() {
  run_tests_with_coverage "$LOGS/2-tests-hermetic.log" "$LOGS/coverage-hermetic" "TestCategory!=E2E"
  run_hermetic_tests_on_other_frameworks
}

# The hermetic tests on each framework but the primary one, without coverage: a log per
# framework (2-tests-hermetic-<framework>.log) with its exit code beside it, or a
# .skipped file saying why it couldn't run.
run_hermetic_tests_on_other_frameworks() {
  local framework log
  rm -f "$LOGS"/2-tests-hermetic-*.log "$LOGS"/2-tests-hermetic-*.rc "$LOGS"/2-tests-hermetic-*.skipped
  for framework in $(test_frameworks | sed '$d'); do
    log="$LOGS/2-tests-hermetic-$framework.log"
    if ! runtime_installed "$framework"; then
      echo "the $framework runtime isn't installed" > "${log%.log}.skipped"; continue
    fi
    run "$log" dotnet test "$TEST_PROJECT" -c Release --no-build -f "$framework" --filter "TestCategory!=E2E" -v minimal
    echo "$RC" > "${log%.log}.rc"
  done
}

runtime_installed() {  # runtime_installed <framework> — e.g. net8.0 needs Microsoft.NETCore.App 8.x
  local major="${1#net}"; major="${major%%.*}"
  dotnet --list-runtimes 2>/dev/null | grep -q "^Microsoft.NETCore.App $major\."
}

# run_tests_with_coverage <log> <results-dir> <filter> — for the bound package. The exit
# code is written beside the log (x.log → x.rc), so a background run reports it too.
run_tests_with_coverage() {
  rm -rf "$2"
  run "$1" dotnet test "$TEST_PROJECT" -c Release --no-build ${PRIMARY_FRAMEWORK:+-f "$PRIMARY_FRAMEWORK"} --filter "$3" \
    --collect:"XPlat Code Coverage;Include=[$(pkg_assembly_name "$PROJECT")]*" --results-directory "$2" -v minimal
  echo "$RC" > "${1%.log}.rc"
}

passed_count() {  # passed_count <log> — tests passed per the summary line, 0 when none ran
  local n; n="$(grep -E '^(Passed|Failed|Skipped)!' "$1" 2>/dev/null | tail -n1 | grep -oE 'Passed: +[0-9]+' | grep -oE '[0-9]+' || true)"
  echo "${n:-0}"
}

# skipped_tests_detail <log> — empty when nothing was skipped. A skipped test proves
# nothing, and [Ignore] on a red test would otherwise turn the gate green; MSTest
# reports Assert.Inconclusive as skipped too.
skipped_tests_detail() {
  local skipped first
  skipped="$( { grep -E '^(Passed|Failed|Skipped)!' "$1" 2>/dev/null || true; } | { grep -oE 'Skipped: +[0-9]+' || true; } | awk '{ n += $2 } END { print n + 0 }')"
  [[ "$skipped" -gt 0 ]] || return 0
  first="$(grep -oE '^[[:space:]]+Skipped [A-Za-z0-9_.]+' "$1" 2>/dev/null | head -n1 | sed -E 's/^[[:space:]]+Skipped //' || true)"
  echo "$skipped test(s) skipped — a skipped test proves nothing: fix or delete it${first:+; first: $first}"
}

failed_run_detail() {  # failed_run_detail <log> — summary line plus the first failing test
  local sum ff
  sum="$(grep -E '^(Passed|Failed|Skipped)!' "$1" 2>/dev/null | tail -n1 || true)"
  ff="$(first_failure "$1")"
  echo "${sum:-tests failed}${ff:+ — first: $ff}"
}

# =========================================================== 2b  coverage
# Blocking, but scoped to the HERMETIC (unit+contract) report the hermetic run
# above just produced — never dotnet test itself. That report only exists when
# stage_tests_full ran, so this must only ever be called when it did; gate.sh
# emits SKIP markers directly (never calling this function) for the build-failed
# and stack-down cases, same causal-skip pattern as every other stage: a check
# that could not run must never report as passed.
#
# The hermetic and E2E reports are also merged here, but only to append an
# informational "full" figure to the detail string — never to gate the verdict or
# move the baseline. See lib/coverage.sh's header for why: E2E is non-hermetic by
# design, so its coverage contribution is real and worth showing, just not a
# reproducible enough signal to block a merge on.
stage_coverage() {
  local i cov cov_e2e log detail v
  for i in "${!PKG_DIR[@]}"; do
    _use_pkg "$i"
    log="$LOGS/2-tests-hermetic.log"
    cov="$(find "$LOGS/coverage-hermetic" -name 'coverage.cobertura.xml' 2>/dev/null | head -n1 || true)"
    if [[ -z "$cov" || ! -s "$cov" ]]; then
      add 2b "Coverage (line, unit+contract)" block "${PKG_NAME[$i]}" SKIP "no coverage report produced — see log" "$log"
      continue
    fi
    if ! parse_coverage "$cov"; then
      add 2b "Coverage (line, unit+contract)" block "${PKG_NAME[$i]}" SKIP "0 instrumentable lines — nothing to measure" "$log"
      continue
    fi
    v="$(coverage_verdict)"
    # Read-only unless --overwrite-baseline (see stage_build). Guarded here too so a
    # PR/local run's verdict never has the side effect of raising the coverage baseline.
    # while COV_* still reflects the hermetic report parsed above:
    if [[ "${OVERWRITE_BASELINE:-0}" -eq 1 ]]; then save_coverage_baseline; fi

    detail="${v#*|||}"
    cov_e2e="$(find "$LOGS/coverage-e2e" -name 'coverage.cobertura.xml' 2>/dev/null | head -n1 || true)"
    if [[ -s "$cov_e2e" ]] && parse_merged_coverage "$cov" "$cov_e2e"; then
      detail="$detail · full incl. E2E: ${COV_PCT}% (${COV_COVERED}/${COV_VALID})"
    fi
    add 2b "Coverage (line, unit+contract)" block "${PKG_NAME[$i]}" "${v%%|||*}" "$detail" "$log"
  done
}

# ===================================================== 2c  changed-line coverage
# Blocking: every new or changed production line the hermetic tests could reach must be
# hit by them (QUALITY_RUBRIC: "covered by the inner loop"). The package-wide baseline
# (2b) only bounds the total, with a 1-point tolerance: a change can add untested
# lines and still pass it. Reads the hermetic report 2b already gates on, so it costs
# no test run; a line coverlet doesn't instrument (a brace, a comment) isn't counted.
stage_changed_line_coverage() {
  local i root ranges cov result total uncovered first
  root="$(git -C "$SCOPE_DIR" rev-parse --show-toplevel 2>/dev/null)" || {
    add 2c "Changed-line coverage" block "" SKIP "not a git repository — cannot find the changed lines" ""; return; }
  _build_changed_line_ranges
  for i in "${!PKG_DIR[@]}"; do
    _use_pkg "$i"
    ranges="$LOGS/2c-changed-lines.tsv"
    { printf '%s\n' ${_MUT_CHANGED_LINES[@]+"${_MUT_CHANGED_LINES[@]}"} | changed_production_lines "$(package_path_in "$root")"; } > "$ranges"
    if [[ ! -s "$ranges" ]]; then
      add 2c "Changed-line coverage" block "$PACKAGE_NAME" PASS "no changed production line" ""; continue
    fi
    cov="$(find "$LOGS/coverage-hermetic" -name 'coverage.cobertura.xml' 2>/dev/null | head -n1 || true)"
    if [[ ! -s "$cov" ]]; then
      add 2c "Changed-line coverage" block "$PACKAGE_NAME" SKIP "no hermetic coverage report to read" ""; continue
    fi
    result="$LOGS/2c-changed-line-coverage.log"
    changed_line_hits "$ranges" "$cov" > "$result"
    total="$(count_lines "$(cat "$result")")"; uncovered="$(grep -c '^uncovered' "$result" || true)"
    if [[ "$total" -eq 0 ]]; then
      add 2c "Changed-line coverage" block "$PACKAGE_NAME" PASS "no instrumentable line among the changed ones" "$result"
    elif [[ "$uncovered" -eq 0 ]]; then
      add 2c "Changed-line coverage" block "$PACKAGE_NAME" PASS "$total changed line(s), all covered by the hermetic tests" "$result"
    else
      first="$(grep -m1 '^uncovered' "$result" | cut -f2)"
      add 2c "Changed-line coverage" block "$PACKAGE_NAME" FAIL \
        "$uncovered of $total changed line(s) not covered by the hermetic tests; first: $first: $(source_line "$root" "$first")" "$result"
    fi
  done
}

package_path_in() {  # package_path_in <root> — the bound package's path from the repository root, "" for the root itself
  local rel="${PACKAGE_DIR#"$1"}"; echo "${rel#/}"
}

# changed_production_lines <package-path> — keeps the changed-line ranges ("path<TAB>start<TAB>end")
# of the package's production .cs files: under the package, outside its test project.
changed_production_lines() {
  awk -F'\t' -v pkg="$1" '
    (pkg == "" || index($1, pkg "/") == 1) && $1 ~ /\.cs$/ && $1 !~ /\.Tests\// && $1 !~ /\/(bin|obj)\//'
}

# changed_line_hits <ranges> <cobertura> — one line per changed line coverlet instruments:
# "covered|uncovered<TAB>path:line". A report path is matched to a changed path by suffix,
# since coverlet writes absolute paths (on macOS, /private/var and /var name one directory).
changed_line_hits() {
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

source_line() {  # source_line <root> <path:line> — that line of the source, trimmed
  local path="${2%:*}" line="${2##*:}"
  sed -n "${line}p" "$1/$path" 2>/dev/null | sed -E 's/^[[:space:]]+//; s/[[:space:]]+$//' | cut -c1-80
}

# ============================================================= 3  mutation
# Opt-in (--mutation). Reads the report a separate CI job's `dotnet stryker` produced
# and FAILs on a mutant left alive (Survived/NoCoverage) on a line this diff changed —
# "no new survivors". Never runs Stryker; run-fixtures.sh drives it with canned reports.
# A missing report is SKIP (couldn't check ≠ passed), which makes --mutation exit 2.
# So is a report whose mutants on changed lines all failed to compile: none was tested.
MUTATION_ON_CHANGED_LINES='.status=="Survived" or .status=="NoCoverage" or .status=="Killed" or .status=="Timeout" or .status=="CompileError"'
_MUT_CHANGED=()
_MUT_CHANGED_LINES=()

_mutation_report() {  # GATE_MUTATION_REPORT override, then .mutationReport, then newest on disk
  if [[ -n "${GATE_MUTATION_REPORT:-}" ]]; then
    [[ "$GATE_MUTATION_REPORT" == /* ]] && echo "$GATE_MUTATION_REPORT" || echo "$PACKAGE_DIR/$GATE_MUTATION_REPORT"
    return
  fi
  local c; c="$(cget .mutationReport)"
  [[ -n "$c" ]] && { echo "$PACKAGE_DIR/$c"; return; }
  find "$PACKAGE_DIR" -name 'mutation-report.json' -not -path '*/bin/*' -not -path '*/obj/*' 2>/dev/null | sort | tail -n1
}

# Report keys may be absolute, repo-, or project-relative depending on Stryker version;
# match by suffix in either direction. Caller guarantees $_MUT_CHANGED is non-empty.
_mutation_file_changed() {  # <path>
  local p="$1" c
  for c in "${_MUT_CHANGED[@]}"; do
    [[ "$c" == "$p" || "$c" == */"$p" || "$p" == */"$c" ]] && return 0
  done
  return 1
}

# Changed-line ranges per file, each entry "relpath\tstart\tend", mirroring the diff
# sources of changed_cs_files: committed (base...HEAD), working tree (HEAD), and
# untracked (whole file is new). --unified=0 so each hunk header's +c,d maps straight
# to the new-file line range c..c+d-1; a pure deletion (d=0) contributes no new lines.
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

# True if <report-path> has a changed-line range covering <line>. Same bidirectional
# suffix match as _mutation_file_changed, since report paths and diff paths are rooted
# differently across Stryker versions. Caller has already confirmed the file changed.
_mutation_line_changed() {  # <report-path> <line>
  local p="$1" ln="$2" entry ef rest es ee
  [[ "$ln" =~ ^[0-9]+$ ]] || return 1
  for entry in "${_MUT_CHANGED_LINES[@]}"; do
    ef="${entry%%$'\t'*}"; rest="${entry#*$'\t'}"; es="${rest%%$'\t'*}"; ee="${rest##*$'\t'}"
    [[ "$ef" == "$p" || "$ef" == */"$p" || "$p" == */"$ef" ]] || continue
    (( ln >= es && ln <= ee )) && return 0
  done
  return 1
}

_pkg_has_changes() {  # true if any changed file lives under the current package
  local rel="" c
  [[ -n "$root" && "$PACKAGE_DIR" != "$root" ]] && rel="${PACKAGE_DIR#"$root"/}"
  for c in "${_MUT_CHANGED[@]}"; do
    [[ -z "$rel" || "$c" == "$rel/"* ]] && return 0
  done
  return 1
}

_pkg_is_tracked() {  # true if the package ships a stryker-config.json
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
      add 3 "Mutation (new survivors)" block "${PKG_NAME[$i]}" PASS "no changed .cs files here"; continue
    fi
    if ! _pkg_is_tracked; then
      add 3 "Mutation (new survivors)" block "${PKG_NAME[$i]}" PASS "not mutation-tracked (no stryker-config.json)"; continue
    fi

    report="$(_mutation_report)"
    if [[ -z "$report" || ! -f "$report" ]] || ! jq -e . "$report" >/dev/null 2>&1; then
      add 3 "Mutation (new survivors)" block "${PKG_NAME[$i]}" SKIP "no usable mutation report — run dotnet stryker" "${report:-}"; continue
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
      add 3 "Mutation (new survivors)" block "${PKG_NAME[$i]}" FAIL "$count new survivor(s) — first: $first" "$log"
    elif [[ $tested -eq 0 && $uncompiled -gt 0 ]]; then
      add 3 "Mutation (new survivors)" block "${PKG_NAME[$i]}" SKIP "$uncompiled mutant(s) on changed lines failed to compile, none tested" "$report"
    else
      add 3 "Mutation (new survivors)" block "${PKG_NAME[$i]}" PASS "no survivors on changed lines ($tested tested)" "$report"
    fi
  done
}
