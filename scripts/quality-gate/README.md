# Quality gate

`gate.sh` is the project's "is this change done" check, as a single program. It runs
the same gauntlet locally and in CI — build, tests, coverage, dependency scan, public
API checks, E2E — collects a row per stage, and prints one verdict with a matching exit
code. Nothing about the verdict is subjective: every stage is a command whose output is
parsed into PASS / FAIL / SKIP.

The guiding rule: **a check that could not run is never reported as passed.** A failed
build, a down stack, a missing tool — these produce SKIP, not PASS, and SKIP makes the
run INCOMPLETE rather than green.

## Running it

```sh
./scripts/quality-gate/gate.sh packages          # full gate over the solution
./scripts/quality-gate/gate.sh packages/Gotrue   # one package
./scripts/quality-gate/gate.sh . --fast          # inner loop + public-API declaration (fast red/green cycle)
./scripts/quality-gate/gate.sh --help
```

The argument is a package directory, a `.csproj`, or a directory holding several
packages. A directory with more than one test project runs as a solution: one build,
one scan, one API check, per-package test and coverage rows, one verdict. A single
package keeps the fast per-package path. `--all` forces the solution run.

Requirements: `dotnet`, `jq`, and `git`, plus a runtime for each test framework: the library tests target `net8.0` and `net10.0`, so both runtimes (a missing one makes its rows SKIP, and the run INCOMPLETE). For the E2E stage, a running Supabase stack
(`supabase start`); without it, E2E and coverage SKIP and the run is INCOMPLETE.

## Stages

| id | Stage                      | Kind   | What it checks                                                                                                                                        |
|----|----------------------------|--------|-------------------------------------------------------------------------------------------------------------------------------------------------------|
| 1a | Build (analyzers)          | block  | `dotnet build -c Release --no-incremental`. Warning count per package must not exceed its baseline. Packing validates each package against its last NuGet release (see below). |
| 1b | Format + naming            | block¹ | `dotnet format --verify-no-changes` on **changed** files only (whitespace + IDE1006 naming).                                                          |
| 2  | Inner loop / Tests         | block  | `--fast`: unit + contract (`TestCategory!=E2E`). Full: a hermetic run (`!=E2E`) then an E2E run (`=E2E`), each test once. Hermetic runs go in parallel across packages (one per CPU); E2E runs one package at a time. A test project with several frameworks runs coverage, E2E and `--fast` on the last (primary) one, and the hermetic tests on each of the others too, as rows of their own. A run that executed **zero** tests FAILs, and so does a **skipped** test (`[Ignore]`, `Assert.Inconclusive`). |
| 2b | Coverage (line)            | block  | Line coverage of the hermetic (unit+contract) run must not drop below baseline. Full-suite coverage is shown for info, not gated.                     |
| 2c | Changed-line coverage      | block  | Every new or changed production line coverlet instruments is hit by the hermetic tests (same report as 2b, no extra run). 2b's 1-point tolerance can hide a whole untested method; this can't. |
| 3  | Mutation (new survivors)   | block² | Reads a Stryker report and FAILs on a surviving mutant **on a changed line**. See [Mutation](#mutation-testing).                                      |
| 4  | Dependency vulnerabilities | signal, block when caused | `dotnet list package --vulnerable`, minus advisories accepted with `NuGetAuditSuppress`. Blocks only an advisory on a shipped package when the change touches dependency files; otherwise reported (see below). |
| 6  | Package consumer           | block  | Builds and runs `consumerProject` (config) against the packages this run built, from a local feed and its own packages folder. Not run in `--fast` or `--part e2e`. |
| 6b | Trim analysis              | signal | A trimmed publish of the same app (`TrimmerSingleWarn=false`): the trim warnings in the packages under test, by code. Shows how far the packages are from trimming and native AOT. |
| 5a | Public API declared        | block  | Committed `PublicAPI.*.txt` must match the compiled public surface. Runs in `--fast` too: it costs seconds.                                           |
| 5  | Public API diff            | block  | A shipped member removed (a `*REMOVED*` line added to Unshipped, or a line deleted from Shipped) FAILs unless the same change touches `docs/migrations/`. A member whose entry is replaced (const value, parameters, nullability, return type) is reported as changed; package validation judges binary compatibility. Unshipped churn is not a break. |
| 7  | E2E / acceptance           | block  | Runs as part of stage 2 in full mode (no separate row).                                                                                               |

¹ Blocking by default; `--bypass-format` demotes it to a signal (PR-time CI — see below).
² Only runs in `--mutation` mode, which is off the default path.

## Modes and flags

| Flag                   | Effect                                                                                                                                                    |
|------------------------|-----------------------------------------------------------------------------------------------------------------------------------------------------------|
| *(none)*               | Full gate.                                                                                                                                                |
| `--fast`               | Inner loop (build + format + unit/contract) and the Public API declared check. No coverage, E2E, scan or API diff. PARTIAL on success — not the full bar. |
| `--mutation`           | Evaluate a Stryker report only. Does not build or run Stryker.                                                                                            |
| `--part hermetic`      | Everything but E2E, without probing a stack: build, format, hermetic tests, coverage, public API, security. PARTIAL on success.                           |
| `--part e2e`           | E2E only: an incremental build (warnings are judged by the hermetic part), then the E2E tests against the stack. PARTIAL on success.                      |
| `--bypass-format`      | Format reports as a signal, not a blocker, for this run.                                                                                                  |
| `--overwrite-baseline` | Persist improvements (warnings down, coverage up) to `.gate-baseline.json`. Without it the gate is **read-only** and never edits the file.                |
| `--all`                | Force the solution run for a directory that would resolve to one package.                                                                                 |

## Verdicts and exit codes

| Exit | Verdict    | Meaning                                                        |
|------|------------|----------------------------------------------------------------|
| 0    | PASS       | All blocking stages passed.                                    |
| 0    | PARTIAL    | `--fast` succeeded (a subset of the gate).                     |
| 1    | FAIL       | A blocking stage failed.                                       |
| 2    | INCOMPLETE | A blocking stage could not run (SKIP) — couldn't check ≠ done. |
| 3    | —          | Usage or environment error (missing `dotnet`/`jq`, bad path).  |

The signal stage (4) never changes the exit code; they surface information for the human
merge decision. The full report is written to `<scope>/.gate/report.json`, with per-stage
logs under `<scope>/.gate/logs/`.

## Config

Two files, both committed:

- **`.gate-config.json`** (repo root) — repo-wide settings, found by walking up from the
  package. Keys: `formatBaseRef` (what to diff against for changed-file scoping),
  `e2eHealthUrl` (the stack probe target), `migrationsDir` (where stage 5 looks for a
  breaking change's migration guide entry, default `docs/migrations`), `consumerProject`
  (the app stage 6 builds against this run's packages; no key, no stage).
- **`.gate-baseline.json`** (per package) — the package's measured baselines:
  `warnings.byCode`, `coverage.hermeticLine`, and `testProject`. A baseline key
  overrides the repo config. Created / updated only with `--overwrite-baseline`, which is
  a post-merge maintainer step — PR and local runs read it but never write it.

Baselines are ratchets, not targets: a change may not make a package worse (more
warnings, less coverage) than `master` already is. They are allowed to be imperfect;
they are not allowed to regress.

## How CI uses it

`build-and-test.yml` runs the gate as its two parts, in parallel jobs. `build-and-test`
is their verdict: it passes when both parts passed, or when the diff can't affect the
gate and both were skipped. It is the check `release.yml` waits on.

| Job                     | Invocation                               | Notes                                                                                                                       |
|-------------------------|------------------------------------------|-----------------------------------------------------------------------------------------------------------------------------|
| `Gate (hermetic)`       | `gate.sh packages --part hermetic [flag]` | No Docker. Push to master adds `--overwrite-baseline`, opens the baseline-refresh PR, and keeps the built packages as the `packages` artifact, which `release.yml` publishes for that commit; a PR from a fork adds `--bypass-format`. |
| `Gate (E2E)`            | `gate.sh packages --part e2e`            | Starts the stack in the background and builds meanwhile, then runs E2E on the incremental build.                           |
| `mutation.yml` (PR)     | `gate.sh packages --mutation`            | Separate workflow — see below.                                                                                              |

With the merge queue, the workflow also runs on each queued merge (`merge_group`): the PR
combined with everything queued ahead of it, which is what lands on master. Format is a signal
there, since the PR's own run already judged it. `build-and-test` is the check to require.

The workflow also runs every night on master (03:17 UTC), against the CLI's latest stack, which
CI uses on purpose. A failure opens an issue titled "Nightly gate failing on master", or comments
on the one still open, so a regression a new stack release brings doesn't first surface on an
unrelated PR. The E2E job prints the CLI version and every container image it ran against.

A PR run never passes `--overwrite-baseline`, so it never rewrites a baseline. A PR from a
branch of this repository gets no flag: format blocks, so a violation is fixed before
merge. A fork contributor can't always fix it from their branch, and `format-master.yml`
formats master after the merge anyway. CI doesn't show the informational "full incl. E2E"
coverage figure, since the two reports end up in different jobs; a local full run does.

## Mutation testing

Mutation runs in its own workflow (`mutation.yml`), kept off `build-and-test` on purpose:
`release.yml` waits only on `build-and-test`, so mutation never delays a release. Make it
block merges via branch protection (mark the `mutation` check required) rather than by
coupling it to the build.

The split in responsibility:

- The **workflow** runs `dotnet stryker --since:origin/master` on changed packages, with
  `STRYKER_MUTATION=true`. That variable relaxes warnings-as-errors for the instrumented
  build (`Directory.Build.targets`): Stryker's instrumentation trips nullable analysis,
  and under warnings-as-errors those mutants are discarded as compile errors instead of
  tested. Stryker's granularity is the **file** — a file with any change gets *all* its
  mutants, not just the ones on changed lines.
- Each package's `stryker-config.json` filters out `TestCategory=E2E` (needs the local
  stack) and `TestCategory=Stress` (slow, probabilistic concurrency tests that would rerun
  for every mutant without killing any). Both still run in the regular test stage.
- `gate.sh --mutation` then **narrows** that to survivors whose line falls inside a
  changed hunk, and FAILs on any new one. A pre-existing survivor on an untouched line of
  a file you edited is that file's existing debt, not your change's regression, so it does
  not block.

A missing report is SKIP (couldn't check ≠ no survivors), which makes `--mutation` exit 2.
So is a report whose mutants on changed lines all failed to compile: none of them was
tested.

Locally, from a regular checkout:

```sh
(cd packages/<Name>/<Name>.Tests && STRYKER_MUTATION=true dotnet stryker --since:origin/master)
./scripts/quality-gate/gate.sh packages/<Name> --mutation
```

Inside a `git worktree`, `--since` finds no changed files (Stryker's git library does not
resolve the worktree's `.git` file), so name the changed files instead:
`dotnet stryker -m '**/<File>.cs' -m '**/<Other>.cs'`.

## Vulnerable dependencies

Stage 4 blocks only when the change is the cause: an advisory on a package that ships
(a packable production project) while the change touches a dependency file (`*.csproj`,
`Directory.Packages.props`, `Directory.Build.*`, `global.json`, `nuget.config`). Everything
else is a signal: an advisory published since the last change, which isn't this change's
to fix, or one in a test or tooling project, which never reaches users.

Restore's own audit warnings (`NU1901`–`NU1904`) aren't counted by the build stage's
warnings baseline: they change when an advisory is published, not when the code does.

When an advisory has no fix yet, accept it explicitly, with the reason and a date to look
again, so the decision is reviewed like any other change:

```xml
<!-- Directory.Build.props — accepted 2026-11-30: no fixed version; only reached through X. Review 2027-01. -->
<ItemGroup>
  <NuGetAuditSuppress Include="https://github.com/advisories/GHSA-xxxx-xxxx-xxxx" />
</ItemGroup>
```

Restore stops warning about it, and stage 4 leaves it out (`dotnet list` itself doesn't
apply suppressions), reporting how many were accepted.

## Package consumer

Stage 6 installs this run's packages into a small app, `scripts/package-consumer/`, the way a
user would, then builds and runs it (a `net8.0` app, rolled forward to the installed runtime).
A missing dependency declaration, a wrong target framework asset or a type left out of a
package fails here even though the solution compiles.

The app is copied out of the repository, so none of our `Directory.*.props` apply to it, and it
restores into its own packages folder. That matters: the NuGet cache can hold the *published*
package with the same version, and a normal restore would use it instead of this build's.
Fixture `consumer-package-empty` fails without that isolation.

Then 6b publishes the same app trimmed and counts the trim warnings attributed to the packages
(by the root namespace of their ids). It's a signal: today the packages carry 12, all in
System.Text.Json serialization of user types, which is the trimming/AOT work still ahead.

## Package validation

Every build packs (`GeneratePackageOnBuild`), and every pack compares the package with the
version in `PackageValidationBaselineVersion` (`Directory.Build.targets`), the last one on
NuGet. A removed or changed public member, a dropped target framework or a breaking
dependency change fails the build (`CP0001`, `CP0002`, …), so stage 1a FAILs.

`PublicAPI.*.txt` (stages 5a and 5) tracks the declared surface as text. Package validation
compares the compiled packages, so it also sees changes the text doesn't show.

An intended break is accepted by committing the suppression file it generates beside the
project, so the acceptance is reviewed like any other change:

```sh
dotnet build packages/<Name>/<Name> -c Release -p:ApiCompatGenerateSuppressionFile=true
```

After a release is published, `release.yml` (`mark-api-shipped`) moves the baseline to that
release and deletes the suppression files, which the new baseline makes unnecessary. It can't
happen earlier: the release commit already carries the new version, which isn't on NuGet yet.

## Testing the gate itself

`fixtures/` is the test suite for the gate. Each fixture is a tiny package with one
planted defect (or none) plus the exact verdict it must produce — asserting the *stage*,
not just the exit code, so a fixture can't pass for the wrong reason.

```sh
./scripts/quality-gate/fixtures/run-fixtures.sh              # all fixtures
./scripts/quality-gate/fixtures/run-fixtures.sh clean red-test   # named ones
FIXTURE_KEEP=1 ./scripts/quality-gate/fixtures/run-fixtures.sh   # keep work dirs to inspect
```

Fixtures run in parallel, one per CPU, each in its own work dir with its own stack port (a
fixture that needs a stack pins a unique `e2eHealthUrl`). One that must run after another names
it in `expect.json` as `runsAfter`, and runs once the parallel ones are done.

Change the gate's behavior → add or update the fixture that pins it. A behavior with no
fixture is untested. CI runs all four suites (this one, `fixtures-baseline-tightened`,
`fixtures-changed-areas`, `fixtures-mark-api`) on any change under `scripts/quality-gate/`.

## Baselines only tighten

The gate reads the baseline it is given, so a PR that loosens one would pass the gate it
just weakened. `baseline-tightened.sh` runs on every PR against each changed
`.gate-baseline.json` and fails when warnings rose, coverage fell, an identity field
changed or the file was deleted. The gate itself only ever writes a stricter baseline, so
a looser one can only come from a hand edit.

```sh
./scripts/quality-gate/fixtures-baseline-tightened/run.sh   # its cases
## Which CI jobs a change needs

`changed-areas.sh` classifies a diff, and each workflow skips the jobs it cannot affect:

| Output   | True when the diff touches                                                | Gates                                                |
|----------|---------------------------------------------------------------------------|------------------------------------------------------|
| `code`   | anything but `sdk-compliance.yaml`, `CHANGELOG.md`, `.gate-baseline.json` | the full gate                                        |
| `csharp` | a `.cs` file                                                              | mutation, annotation validation, format, matrix sync |
| `gate`   | a file under `scripts/quality-gate/`                                      | the gate's own test suites (`Gate self-tests`)       |

The decision comes from the files alone, never from the PR's author, title, branch or
commit message: those are chosen by whoever opens the PR, so skipping on them would let
any change skip the gate.

```sh
./scripts/quality-gate/fixtures-changed-areas/run.sh   # its cases
```

## Layout

```
gate.sh                 entry: argument parsing, scope discovery, orchestration
lib/common.sh           environment, jq/config readers, project discovery, run()
lib/report.sh           the row store, renderer, report.json
lib/warnings.sh         analyzer warnings + per-package baseline I/O
lib/coverage.sh         line coverage + per-package baseline I/O
lib/stages.sh           one definition of each stage, used for both scopes
format-suggest.sh       prints the format diff for a changed file (dev helper)
baseline-tightened.sh   fails when a baseline got looser
fixtures/               the gate's own test suite
fixtures-baseline-tightened/  cases for baseline-tightened.sh
fixtures-changed-areas/ cases for changed-areas.sh
changed-areas.sh        classifies a diff into the areas CI jobs care about
```
