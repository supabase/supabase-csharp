# Quality gate

`gate.sh` decides whether a change is ready to merge. CI, contributors and agents run the same script.

What the gate runs, its options, verdicts and CI jobs are in
[docs/contributing/quality-gate.md](../../docs/contributing/quality-gate.md). This page is for working on
the gate itself.

## How it works

Requires `dotnet`, `jq`, `git`, the .NET 8 and .NET 10 runtimes, and a local Supabase (`supabase start`) for E2E tests.

The gate always builds the `.sln` at the repository root. A package is a directory holding a test project the solution lists (`*Tests*.csproj`) and the project it tests. The directory you pass only picks which packages get tests, coverage and report rows, so one package and every package build and pack the same way.

Each stage passes, fails or is skipped; a non-blocking stage warns where a blocking one fails. A skipped blocking stage makes the run incomplete, never green.

Exit codes: 0 pass, 1 fail, 2 incomplete, 3 usage or environment error. Any other stop is a bug in the gate: it prints the command that failed and writes no report. A failed build lists its errors; in CI, a failed gate job keeps `.gate/` as an artifact.

## Configuration

- `.gate-config.json` (repository root): `formatBaseRef`, `e2eHealthUrl`, `migrationsDir`, `smokeTestProject`.
- `packages/<Name>/.gate-baseline.json`: warnings by code. Only `--overwrite-baseline` writes it; a PR that removes warnings commits the lower count. `compare-baselines.sh` fails a PR that loosens one.
- `<dir>/.gate/coverage.json`: each package's unit-test line coverage. On a PR, `master-coverage.sh` downloads the one master saved for the PR's base commit and `compare-coverage.sh` compares the two.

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
