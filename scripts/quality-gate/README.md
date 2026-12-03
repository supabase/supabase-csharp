# Quality gate

`gate.sh` decides whether a change is done. CI, contributors and agents run the same script.
Each stage passes, fails or is skipped; a non-blocking stage warns where a blocking one fails. A skipped blocking stage makes the run incomplete, never green.

## Running it

```sh
./scripts/quality-gate/gate.sh packages            # every package
./scripts/quality-gate/gate.sh packages/Gotrue     # one package
./scripts/quality-gate/gate.sh packages --fast     # build, format, unit tests, public API
./scripts/quality-gate/gate.sh --help
```

Requires `dotnet`, `jq`, `git`, the .NET 8 and .NET 10 runtimes, and a local Supabase (`supabase start`) for E2E tests.

The gate always builds the `.sln` at the repository root. A package is a directory holding a test project the solution lists (`*Tests*.csproj`) and the project it tests. The directory you pass only picks which packages get tests, coverage and report rows, so one package and every package build and pack the same way.

## Stages

| id | Stage               | Blocks      | Fails when                                                                      |
|----|---------------------|-------------|---------------------------------------------------------------------------------|
| 1a | Build               | yes         | a package has more warnings of any code than its baseline                       |
| 1b | Format              | yes         | a changed `.cs` file isn't `dotnet format`-clean under the project that owns it, or no project owns it |
| 2  | Tests               | yes         | a test fails or is skipped, or a package runs no test; also on .NET 8           |
| 2b | Coverage            | in CI       | a package's unit-test line coverage falls more than 0.5 point below master's (CI only; locally, it's reported) |
| 2c | Diff coverage       | yes         | a changed production line isn't covered by unit tests                           |
| 3  | Mutation            | yes         | a mutant survives on a changed line (`--mutation` only)                         |
| 4  | Vulnerabilities     | when caused | a shipped package has a known advisory and the change touches dependencies      |
| 5a | Public API declared | yes         | `PublicAPI.*.txt` doesn't match the compiled public surface                     |
| 5  | Public API diff     | yes         | a shipped member is removed without a change under `docs/migrations/`           |
| 6  | Package smoke test  | yes         | `scripts/package-smoke-test` doesn't build or run against the packages this build produced anywhere in the repository |
| 6b | Trim analysis       | no          | reports the packages' trim warnings from a trimmed publish of that app          |
| 7  | E2E                 | yes         | an E2E test fails or is skipped (`--e2e`)                                       |

Unit tests are the `Unit` and `Contract` categories. Packing also validates each package against its last NuGet release.

## Options

| Option                 | Runs                                                                |
|------------------------|---------------------------------------------------------------------|
| *(none)*               | everything but mutation                                             |
| `--fast`               | build, format, unit tests on .NET 10, public API declared           |
| `--unit`               | everything but E2E, without a local Supabase                        |
| `--e2e`                | an incremental build, then E2E                                      |
| `--mutation`           | stage 3 only, from a Stryker report                                 |
| `--bypass-format`      | stage 1b without failing                                            |
| `--overwrite-baseline` | also saves lower warning counts to the baseline                     |

Exit codes: 0 pass, 1 fail, 2 incomplete, 3 usage or environment error. Any other stop is a bug in the gate: it prints the command that failed and writes no report. The report is `<dir>/.gate/report.json`, with logs in `<dir>/.gate/logs/`. A failed build lists its errors; in CI, a failed gate job keeps `.gate/` as an artifact.

## Configuration

- `.gate-config.json` (repository root): `formatBaseRef`, `e2eHealthUrl`, `migrationsDir`, `smokeTestProject`.
- `packages/<Name>/.gate-baseline.json`: warnings by code. Only `--overwrite-baseline` writes it; a PR that removes warnings commits the lower count. `compare-baselines.sh` fails a PR that loosens one.
- `<dir>/.gate/coverage.json`: each package's unit-test line coverage. On a PR, `master-coverage.sh` downloads the one master saved for the PR's base commit and `compare-coverage.sh` compares the two.

An advisory without a fix is accepted with `<NuGetAuditSuppress Include="<advisory url>" />`.
An intended API break is accepted with the `CompatibilitySuppressions.xml` from `dotnet build -p:ApiCompatGenerateSuppressionFile=true`.

## CI

| Workflow             | Job                                  | Runs                                                             |
|----------------------|--------------------------------------|------------------------------------------------------------------|
| `build-and-test.yml` | Gate (unit)                          | `--unit`; on a PR, compares coverage with master's; on master, saves coverage and the packages to release |
| `build-and-test.yml` | Gate (E2E)                           | starts a local Supabase while building, then `--e2e`             |
| `build-and-test.yml` | Waiting for the test suite to finish | passes when both parts pass; the check to require                |
| `build-and-test.yml` | Quality gate tests                   | the six test suites below, when `scripts/quality-gate/` changes  |
| `mutation.yml`       | Mutation testing                     | Stryker on changed files, then `--mutation`                      |
| `release.yml`        | Publish tested packages              | pushes the packages the gate built for the released commit       |

`build-and-test.yml` also runs on the merge queue and on a schedule on master; a failed scheduled run opens an issue.

## Testing the gate

```sh
./scripts/quality-gate/fixtures/run-fixtures.sh              # every fixture
./scripts/quality-gate/fixtures/run-fixtures.sh clean        # named fixtures
./scripts/quality-gate/fixtures-compare-baselines/run.sh
./scripts/quality-gate/fixtures-compare-coverage/run.sh
./scripts/quality-gate/fixtures-identify-changes/run.sh
./scripts/quality-gate/fixtures-unexpected-exit/run.sh
./scripts/quality-gate/fixtures-mark-api/run.sh
```

Each fixture is a small repository with one defect and the verdict the gate must give. `_base` holds a package and the `Sample.sln` that lists it; a fixture with other projects brings its own `Sample.sln`. Fixtures run in parallel; `runsAfter` in `expect.json` orders one after another, `target` gates a subdirectory of the fixture instead of its root, and a stage's `package` picks one of several rows with the same id. A behavior change needs a fixture.
