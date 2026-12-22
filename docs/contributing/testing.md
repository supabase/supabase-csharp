# Testing

How the SDK is tested, where the tests live, and why each kind of test exists.

## Test tiers

Every package has three tiers of tests. An E2E test against a real Supabase proves the feature works,
but it is too broad to pin down logic or every failure. A WireMock test pins the exact HTTP exchange, but
it never talks to a real service. Each tier covers what the others can't, so a change needs both kinds.

| Tier | Marker | Runs against | Catches | Runs |
|---|---|---|---|---|
| E2E | `[TestCategory("E2E")]` | A local Supabase started from `supabase/config.toml` | The feature doesn't work against the real service | Locally with `supabase start`, and on every pull request |
| Contract | `[TestCategory("Contract")]` | The package's WireMock server (e.g. `MockGotrueServer`) | Wrong method, path, headers, query or body; a server error mapped to the wrong exception | Every build |
| Unit | `[TestCategory("Unit")]` | Nothing: pure code, no I/O | Wrong logic, missing checks before the request | Every build |

Two more kinds of test sit inside the Contract and Unit tiers:

- Approval tests (Verify, through the package's `RequestApprovalFixture`) snapshot the exact request
  bytes. A change to the payload shows up as a diff in a `.verified` file, which the reviewer reads.
- Property-based tests (FsCheck) cover pure logic, invariants and serialization round-trips. They add to
  example-based tests; they don't replace them.

The gate calls Contract and Unit tests "unit tests": they need no live service and run with
`TestCategory!=E2E`.

## Where tests live

| What | Where |
|---|---|
| A package's tests | `packages/<Name>/<Name>.Tests/` |
| A package's fixtures: WireMock server, `RequestApprovalFixture`, E2E client factories | `packages/<Name>/<Name>.Tests/Support/` |
| Test support shared across packages | `packages/Supabase.TestSupport/` |
| The local stack the E2E tests run against | `supabase/` at the repository root (`config.toml`, migrations, functions) |
| Payload samples and expected output | `Data/` folders next to the tests that use them |

Reuse the package's fixtures. Don't add a second WireMock server or E2E client factory.

## Running the tests

```sh
dotnet test packages/<Name>/<Name>.Tests --filter "TestCategory!=E2E"
dotnet test packages/<Name>/<Name>.Tests --filter "TestCategory=E2E"
```

E2E tests need the local stack: see [setup.md](setup.md). The [quality gate](quality-gate.md) runs both
tiers, measures coverage and gives the verdict a pull request needs.

## What a change needs

- Tests come first. A feature starts with a failing E2E test that proves the real behavior, then unit and
  contract tests, red to green. A bug fix starts with the cheapest test that reproduces the bug: a unit
  test for a logic bug, an E2E test only when the bug needs the real service.
- Every new or changed production line is covered by unit tests. The gate fails an uncovered line. Code
  not worth testing gets `[ExcludeFromCodeCoverage]`, where the reviewer can see it, never a lower bar.
- No mutant survives on a changed line. Mutation testing changes your code (flips a condition, removes a
  call) and checks that a test fails. A surviving mutant means no test notices that change. See
  [Mutation testing](#mutation-testing).
- Every failure and edge case in the contract has a test, not only the happy path.
- The whole suite is green at the end, not only the new tests.

## How to write a test

### What to test

- Test behavior, not implementation. Assert outcomes and side effects seen through the public surface:
  never internals, private state, or call counts that encode how the code works.
- A test that is hard to write, or needs to reach into internals, points to an awkward API. Fix the
  design; don't expose the internal.
- No test-only code in production: no setter, constructor parameter or member that exists only so a test
  can reach it. The seam is a `protected virtual` method that a test double overrides.
- Each test pins a real contract. Don't assert what the language or framework already guarantees. One behavior per test; check for an existing test before adding one.

### E2E tests

- E2E tests must be deterministic. A flaky test is a design defect: fix it, never hide it with retries or
  quarantine.
- Each test isolates its own state (unique names and emails) and cleans up after itself, so runs don't
  depend on each other and can share one local Supabase.
- When a test needs state that another, unimplemented capability creates, seed it through the service's
  API with a plain `HttpClient`, not through SDK code that doesn't exist yet.

### Naming

- Method: `Sut_ShouldConsequence_GivenScenario`, or `Sut_ShouldConsequence` with no scenario. The
  name is the spec, so don't repeat it in `[TestMethod(DisplayName = …)]`. Use `[TestMethod]` with
  `[DataRow]`; `[DataTestMethod]` is obsolete. The reason behind an assertion goes in the
  FluentAssertions reason string, citing the spec, RFC or issue.
- Class: the element under test and, where it varies, the scenario: `StorageBucketTests`,
  `StorageBucketAnonTests`, `StorageBucketUnauthenticatedTests`. Never the tier (`ClientSmokeE2ETests`)
  and never a cross-cutting mechanism (`ExceptionTests`, `AuthorizationTests`), which scatters one
  element's behavior across the suite. A class `<summary>` says what's inside.
- Every test class carries exactly one tier, `Unit` included. `TestConventions` checks the tier and the
  naming at build time.

### Layout

- Lay out the test project by domain, not by tier. Folders and their namespaces mirror the production
  project: `Gotrue.Tests/CreateCustomProvider/` holds that use case's E2E, contract, approval and unit
  test classes, with its `Data/` fixtures.
- No `Unit/`, `Contract/` or `E2E/` folders: the tier is already in `[TestCategory]`.
- The project root holds only shared test support (`Helpers`, `TestConventions`) and assets.
- Don't name a folder after a type in scope: a `Client/` folder becomes a `…Client` namespace that shadows
  the `Client` type (`CS0118`). Name it for the concern (`Headers/`).
- A package that owns no wire contract (the `Supabase` umbrella) has no Contract tier.

### Style

- Prefer NSubstitute for collaborators. A hand-written test double is fine where it fits better, such as
  overriding a `protected virtual` seam. Capture callbacks with `sub.When(...).Do(...)` and check
  boundary effects with `Received()` / `DidNotReceive()`.
- One assertion where possible. Give the API a comparable return value instead of a tuple that forces two
  asserts. Use FluentAssertions, with an `AssertionScope` when several facets of one outcome are checked
  together.
- No long tests, no `try`/`catch` in a test, no magic numbers in assertions.
- Sample source and payloads live in `Data/` text files, not inline strings.
- Keep tests tight: no blank lines between arrange, act and assert, and assert on the expression
  (`sut.Call().Should()...`) instead of parking it in a local first.
- The test class name equals its file name.

## Mutation testing

[Stryker](https://stryker-mutator.io/) mutates the changed lines and runs the unit tests against each
mutant. The `Mutation` workflow does this on every pull request that changes C# code, and fails when a
mutant survives on a changed line. E2E tests don't run during mutation.

The `Mutation` check is not a required check: a mutant that can't reasonably be killed doesn't block the
merge, as long as the pull request says why. To run it locally:

```sh
(cd packages/<Name>/<Name>.Tests && STRYKER_MUTATION=true dotnet stryker --since:origin/master)
./scripts/quality-gate/gate.sh packages/<Name> --mutation
```

In a `git worktree`, `--since` finds no changes: name the files with `-m '**/<File>.cs'`. A run that
tested no mutant is not a pass.

Reading a survivor:

- Kill what the public surface can reach. Don't chase the score by casting to concrete types or asserting
  internals.
- A survivor on code that a later step overwrites is dead code: delete it.
- A survivor that only an E2E test can kill is a design smell: move the logic behind a seam a unit test can
  reach.
