# Quality gate

`gate.sh` decides whether a change is done. CI, contributors and agents run the same script.
Each stage passes, fails or is skipped; a skipped blocking stage makes the run incomplete, never green.

## Running it

```sh
./scripts/quality-gate/gate.sh packages            # every package
./scripts/quality-gate/gate.sh packages/Gotrue     # one package
./scripts/quality-gate/gate.sh packages --fast     # build, format, unit tests, public API
./scripts/quality-gate/gate.sh --help
```

Requires `dotnet`, `jq`, `git`, the .NET 8 and .NET 10 runtimes, and a local Supabase (`supabase start`) for E2E tests.

## Stages

| id | Stage                 | Blocks      | Fails when                                                                        |
|----|-----------------------|-------------|-----------------------------------------------------------------------------------|
| 1a | Build                 | yes         | a package has more warnings of any code than its baseline                         |
| 1b | Format                | yes         | a changed `.cs` file isn't `dotnet format`-clean                                  |
| 2  | Tests                 | yes         | a test fails or is skipped, or a package runs no test; also on .NET 8             |
| 2b | Coverage              | yes         | a package's unit-test line coverage drops more than 1 point below its baseline    |
| 2c | Changed-line coverage | yes         | a changed production line isn't covered by unit tests                             |
| 3  | Mutation              | yes         | a mutant survives on a changed line (`--mutation` only)                           |
| 4  | Vulnerabilities       | when caused | a shipped package has a known advisory and the change touches dependencies        |
| 5a | Public API declared   | yes         | `PublicAPI.*.txt` doesn't match the compiled public surface                       |
| 5  | Public API diff       | yes         | a shipped member is removed without a change under `docs/migrations/`             |
| 6  | Package consumer      | yes         | `scripts/package-consumer` doesn't build or run against this build's packages      |
| 6b | Trim analysis         | no          | reports the packages' trim warnings from a trimmed publish of that app            |
| 7  | E2E                   | yes         | an E2E test fails or is skipped (`--part e2e`)                                    |

Unit tests are the `Unit` and `Contract` categories. Packing also validates each package against its last NuGet release.

## Options

| Option                 | Runs                                                                |
|------------------------|---------------------------------------------------------------------|
| *(none)*               | everything but mutation                                             |
| `--fast`               | build, format, unit tests on .NET 10, public API declared          |
| `--part hermetic`      | everything but E2E, without a local Supabase                        |
| `--part e2e`           | an incremental build, then E2E                                      |
| `--mutation`           | stage 3 only, from a Stryker report                                 |
| `--bypass-format`      | stage 1b without failing                                            |
| `--overwrite-baseline` | also saves lower warning counts and higher coverage to the baseline |

Exit codes: 0 pass, 1 fail, 2 incomplete, 3 usage or environment error. The report is `<dir>/.gate/report.json`, with logs in `<dir>/.gate/logs/`.

## Configuration

- `.gate-config.json` (repository root): `formatBaseRef`, `e2eHealthUrl`, `migrationsDir`, `consumerProject`.
- `packages/<Name>/.gate-baseline.json`: warnings by code and line coverage. Only `--overwrite-baseline` writes it, after a merge to master. `baseline-tightened.sh` fails a PR that loosens one.

An advisory without a fix is accepted with `<NuGetAuditSuppress Include="<advisory url>" />`.
An intended API break is accepted with the `CompatibilitySuppressions.xml` from `dotnet build -p:ApiCompatGenerateSuppressionFile=true`.

## CI

| Workflow             | Job             | Runs                                                                      |
|----------------------|-----------------|---------------------------------------------------------------------------|
| `build-and-test.yml` | Gate (hermetic) | `--part hermetic`; on master, saves baselines and the packages to release |
| `build-and-test.yml` | Gate (E2E)      | starts a local Supabase while building, then `--part e2e`                 |
| `build-and-test.yml` | build-and-test  | passes when both parts pass; the check to require                         |
| `build-and-test.yml` | Gate self-tests | the four test suites below, when `scripts/quality-gate/` changes          |
| `mutation.yml`       | mutation        | Stryker on changed files, then `--mutation`                               |
| `release.yml`        | publish         | pushes the packages the gate built for the released commit                |

`build-and-test.yml` also runs on the merge queue and every night on master; a failed night opens an issue.

## Testing the gate

```sh
./scripts/quality-gate/fixtures/run-fixtures.sh              # every fixture
./scripts/quality-gate/fixtures/run-fixtures.sh clean        # named fixtures
./scripts/quality-gate/fixtures-baseline-tightened/run.sh
./scripts/quality-gate/fixtures-changed-areas/run.sh
./scripts/quality-gate/fixtures-mark-api/run.sh
```

Each fixture is a small package with one defect and the verdict the gate must give. Fixtures run in parallel; `runsAfter` in `expect.json` orders one after another. A behavior change needs a fixture.
