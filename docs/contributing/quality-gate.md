# Quality gate

`scripts/quality-gate/gate.sh` decides whether a change is ready to merge. Contributors, agents and CI
run the same script, so a PASS on your machine means the same as a PASS in CI.

The gate runs on every pull request. Running it locally is optional: it gives faster feedback while you
fix what it reports. If you ran it, paste its summary in the pull request description.

## Running it

```sh
./scripts/quality-gate/gate.sh packages/<Name>            # one package, everything but mutation
./scripts/quality-gate/gate.sh packages                   # every package
./scripts/quality-gate/gate.sh packages/<Name> --fast     # build, format, unit tests, public API
./scripts/quality-gate/gate.sh --help
```

The full run needs a local Supabase for E2E tests: see [setup.md](setup.md).

| Option | Runs |
|---|---|
| *(none)* | everything but mutation |
| `--fast` | build, format, unit tests on .NET 10, public API declared |
| `--unit` | everything but E2E, without a local Supabase |
| `--e2e` | an incremental build, then E2E |
| `--mutation` | stage 3 only, from a Stryker report ([testing.md](testing.md#mutation-testing)) |
| `--bypass-format` | stage 1b without failing |
| `--overwrite-baseline` | also saves lower warning counts to the baseline |

## Verdicts

| Verdict | Exit | Meaning |
|---|---|---|
| `PASS` | 0 | Every blocking stage passed. The change is ready. |
| `PARTIAL` | 0 | `--fast`, `--unit` or `--e2e` ran a subset. Not enough to call the change ready. |
| `INCOMPLETE` | 2 | A blocking stage couldn't run (no local Supabase, for example). Not ready. |
| `FAIL` | 1 | A blocking stage failed. |

A stage that couldn't run is never a pass. A non-blocking stage reports a warning (WARN) and doesn't stop
a PASS. The report is in `<dir>/.gate/report.json`, with logs in `<dir>/.gate/logs/`.

## Stages

| id | Stage | Blocks | Fails when | Why |
|----|---|---|---|---|
| 1a | Build | yes | a package has more warnings of any code than its baseline | Warnings only go down, until every package builds with `TreatWarningsAsErrors`. |
| 1b | Format | yes | a changed `.cs` file isn't `dotnet format`-clean under the project that owns it, or no project owns it | Style is checked by a tool, so reviews talk about the change. |
| 2 | Tests | yes | a unit test fails or is skipped, or a package runs no test, on .NET 8 or .NET 10 | The SDK works on both supported .NET versions. |
| 2b | Coverage | in CI | a package's unit-test line coverage falls more than 0.5 point below `master`'s | A deleted or weakened test shows up here. Locally, it's reported only. |
| 2c | Diff coverage | yes | a changed production line isn't covered by unit tests | New code arrives tested. |
| 3 | Mutation | yes (`--mutation`) | a mutant survives on a changed line | Coverage shows a line ran; mutation shows a test would fail if the line were wrong. |
| 4 | Vulnerabilities | when caused | a shipped package has a known advisory and the change touches dependencies | A change doesn't ship a known vulnerability to users. |
| 5a | Public API declared | yes | `PublicAPI.*.txt` doesn't match the compiled public surface | Every public API change is visible in review ([public-api.md](public-api.md)). |
| 5 | Public API diff | yes | a shipped member is removed without a change under `docs/migrations/` | A break comes with instructions for users. |
| 6 | Package smoke test | yes | `scripts/package-smoke-test` doesn't build or run against the packages this build produced | The packages work when installed from NuGet, not only inside the solution. |
| 6b | Trim analysis | no | reports the packages' trim warnings from a trimmed publish of the smoke test | Shows trimming problems before users hit them. |
| 7 | E2E | yes | an E2E test fails or is skipped | The SDK works against a real Supabase. |

Packing also checks each package against its last NuGet release.

## When a stage fails

Fix the cause. These are not fixes:

- `#pragma warning disable`, or a lower severity in `.editorconfig`
- changing a test's category so a filter skips it
- deleting a red test, or marking it `[Ignore]`
- retrying or quarantining a flaky E2E test
- editing `.gate-baseline.json` to allow more warnings

If a stage fails for a reason outside your change, stop and say so in the pull request or an issue.

### Warning baselines

`packages/<Name>/.gate-baseline.json` holds each package's warning count by code. A change can't add
warnings. A change that removes warnings lowers the baseline in the same pull request: run the gate with
`--overwrite-baseline` and commit the file. CI fails a pull request that raises a baseline.

### Exceptions

- An advisory without a fix: `<NuGetAuditSuppress Include="<advisory url>" />`.
- An intended API break: the `CompatibilitySuppressions.xml` from
  `dotnet build -p:ApiCompatGenerateSuppressionFile=true`, plus a migration entry
  ([public-api.md](public-api.md#retiring-surface-and-migration-guides)).

## What the gate can't check

The reviewer checks these by reading the change:

- [ ] Tests assert behavior through the public surface; hard-to-test code got a better design, not exposed internals.
- [ ] Approved wire-shape snapshots are right, not only unchanged.
- [ ] The `CancellationToken` reaches the HTTP call.
- [ ] Code reads as named steps; failures surface as the package's typed exception.
- [ ] The public surface is minimal and documented; entry points have an `<example>`.
- [ ] Differences from supabase-js are listed in the pull request description.
- [ ] The pull request title follows [commits-and-releases.md](commits-and-releases.md).

## In CI

| Workflow | Job | Runs |
|---|---|---|
| `build-and-test.yml` | Gate (unit) | `--unit`; on a pull request, compares coverage with `master`'s; on `master`, saves coverage and the packages to release |
| `build-and-test.yml` | Gate (E2E) | starts a local Supabase while building, then `--e2e` |
| `build-and-test.yml` | Waiting for the test suite to finish | passes when both parts pass; the required check |
| `build-and-test.yml` | Compare baselines | fails a pull request that raises a warning baseline |
| `build-and-test.yml` | Check spelling | runs `typos` |
| `build-and-test.yml` | Check links | runs `lychee` on every Markdown file: a link to a missing file or heading fails |
| `build-and-test.yml` | Quality gate tests | the gate's own tests, when `scripts/quality-gate/` changes |
| `mutation.yml` | Mutation testing | Stryker on changed files, then `--mutation`; not a required check |
| `release.yml` | Publish tested packages | pushes the packages the gate built for the released commit |

`build-and-test.yml` also runs on the merge queue and on a schedule on `master`; a failed scheduled run opens an issue.

How the gate is built, configured and tested: [scripts/quality-gate/README.md](../../scripts/quality-gate/README.md).
