# C# SDK Quality Rubric

The bar a change must clear to be *done*. [CONVENTIONS.md](CONVENTIONS.md) says how code should look; this says when it's finished and how that is enforced.

A change **passes** only if every non-negotiable is met. Preferences are strong defaults, tradeable with a stated reason.

The current release line is **v8** (`.release-please-manifest.json`). **v9** is the next major: it carries the return-based error model, the typed transport and every deferred break. Anything this document defers "to the major" means v9.

---

## 1. Definition of done — parity features

Done when:

1. **Behavior-equivalent** to the capability's contract on every path it supports (happy, documented errors, handled edges). The contract is assembled from the capability-matrix spec (when one exists), the service's API spec, and the supabase-js implementation as a behavioral reference. Signatures may differ; behavior may not. (CONVENTIONS §12)
2. **Idiomatic and discoverable** — usable from IntelliSense without reading source: typed inputs/outputs, XML docs on every public member, an `<example>` on the entry point. DX is pass/fail.
3. **Minimal public surface** — only what a caller needs is public; everything else is `internal` or `private`. New public types are justified by a caller's need, not by testability.
4. **Immutable, typed models** — `record`s with `init`-only members for new request/options/response types (CONVENTIONS §5); no `Dictionary<string, object>` bodies.
5. **Error model of v8** — operation failures throw the package's typed exception (`GotrueException`, `SupabaseStorageException`, `PostgrestException`, `FunctionsException`, `RealtimeException`) carrying the right reason/hint. No `Result` type on new surface until v9: two error contracts side by side would confuse callers (CONVENTIONS §9).
6. **Async idiom** — new public I/O uses the `Async` suffix and takes a `CancellationToken` that is honored through the whole call path.
7. **Declarative, comment-free** — orchestration reads as named intent, mechanics pushed into named private helpers (CONVENTIONS §5.5). No explanatory comments in code: a method that needs one is extracted and renamed.
8. **Annotated** — the entry point carries `[ImplementedCapability("<key>")]` (or `[PartialCapability("<key>", "<what is missing>")]`). `sdk-compliance.yaml` is generated from these after merge and is never hand-edited. A capability that is browser-only or otherwise not applicable carries `[NotApplicableCapability(key, reason)]` on the public member a .NET caller uses instead (`session_url_detection` goes on `GetSessionFromUrl(Uri)`), never at assembly level and never as a generator exemption.
9. **Additive** (§5). If parity truly needs a break, the additive version ships and the break is logged for v9.
10. Intentional deviations from the reference are listed in the PR description.

## 2. Test strategy

An E2E test against a real Supabase is too broad to pin logic; unit and contract tests against WireMock exercise nothing real. Write both.

- **E2E tests** run against a local Supabase (`supabase/config.toml` at the repository root). A feature starts with a failing E2E test that proves the real behavior.
- **Unit and contract tests** run without any live service. Contract tests (WireMock) pin the HTTP interaction; unit tests pin pure logic; approval tests (Verify) pin the exact request bytes.

| Tier | Marker | Against | Runs |
|---|---|---|---|
| **E2E** | `[TestCategory("E2E")]` | Local Supabase | Locally with `supabase start`; on every PR in CI. Excluded from mutation. |
| **Contract** | `[TestCategory("Contract")]` | The package's WireMock server (e.g. `MockGotrueServer`) | Every build. |
| **Unit** | `[TestCategory("Unit")]` | Pure, no I/O | Every build. |

- **E2E are the highest-value tests and must be deterministic.** Flakiness is a design defect, never masked with retries or quarantine. Every test isolates its own state (unique names/emails) and tears it down, so runs are independent and can share one local Supabase.
- **Every test class carries exactly one tier** — `Unit` included. `TestConventions` enforces this and the naming pattern at build time.
- A package that owns no wire contract (the `Supabase` umbrella) legitimately has no Contract tier.

## 3. Test requirements (non-negotiable)

- **Written first**, starting from a failing E2E test, then unit and contract tests.
- **Every new or changed production line is covered by unit tests, and no mutant survives on it.** The gate's diff coverage stage blocks an uncovered line; the mutation workflow reports survivors. Code not worth testing gets `[ExcludeFromCodeCoverage]`, visible in review, never a lower bar.
- **Test behavior, not implementation.** Assert outcomes and side effects observed **through the public surface** — never internals, private state, or call counts that encode *how* it works.
- **Honor the design feedback.** A test that is hard to write, or needs to reach into internals, signals an awkward API: fix the design, never expose the internal.
- **No test-only code in production.** No setter, constructor parameter, or member that exists only so a test can reach it. The seam is a `protected virtual` overridden by a double in the test project.
- **Tests earn their place.** Each pins a real contract and kills a mutant no other test kills. Don't assert language- or framework-guaranteed behavior. One behavior per test; check for an existing test before adding one.
- **Style & naming (CONVENTIONS §5.6):** `Sut_ShouldConsequence_GivenScenario`, FluentAssertions, fluent and inline, NSubstitute for collaborators, no hand-written fakes, no magic numbers in assertions.
- **The whole suite is green** at the end — not just the new tests.

## 4. The quality gate

`scripts/quality-gate/gate.sh` decides whether a change is done; `scripts/quality-gate/README.md` lists its stages. Contributors, agents and CI run the same script.

- A stage that couldn't run is never a pass: the verdict is INCOMPLETE.
- A change can't add warnings. A change that removes warnings lowers its package's baseline with `--overwrite-baseline`.
- Every changed production line is covered by unit tests.
- `TreatWarningsAsErrors` is on for `Core` and `CapabilityMatrix`; other packages switch once they reach zero warnings. New code adds no warning.
- Capability annotations are validated against the capability matrix on every PR.

**Settled gate decisions** (don't re-propose):
- Mutation is reported, not required: some mutants are hard to kill or fine to leave alive.
- A codeowner approves their own PR; repository permissions are handled on the repository side. No required code-owner review and no gate-tampering protections.
- CI runs the Supabase CLI's `beta` channel on purpose: the CLI team asked for it so CLI regressions show up here before a stable release. Pull requests, the merge queue and pushes to master use the release pinned in `SUPABASE_CLI_VERSION`, so a CLI regression never blocks an unrelated change; the nightly scheduled run uses the latest `beta` and opens an issue when it fails. Bump the pin once the scheduled run is green on a newer `beta`.
- CI runs the latest `dotnet-stryker` on purpose: it hits what customers hit first. No pinning.
- The target is zero warnings everywhere with `TreatWarningsAsErrors`, so a "no new warnings on changed lines" check isn't wanted.
- Trim analysis reports the packages' trim warnings and never blocks.
- A package's line coverage isn't kept in a committed baseline: that meant a PR after every merge. CI compares it with the coverage master saved for the PR's base commit, and fails a drop of more than 0.5 point.
- A merge queue is acceptable once the gate is fast; it was avoided because re-syncing around an 8-minute gate was costly.

**Reading the mutation score.** Kill what is reachable through the public surface. Don't chase the number by casting to concrete types or asserting internals. A survivor on code that a later step overwrites is dead code: delete it. A survivor that only an E2E test can kill is a design smell: move the logic behind a seam a unit test can reach.

**Property-based testing (FsCheck)** where it earns its place: pure logic, invariants, serialization round-trips. Not a substitute for example-based tests.

## 5. Breaking-change gate (non-negotiable)

- The public API diff is **additive** in v8: no changed signatures, defaults, serialized shapes, or error contracts on existing members without maintainer sign-off.
- Retiring surface uses `[Obsolete("… Favor <new> instead.")]` and an entry under `docs/migrations/`.
- When unsure, state the affected consumer population and failure mode in the PR and default to the opt-in version.
- **A migration entry needs a workaround to document.** It is warranted when the compiler error doesn't say what to do (a rename), or when behavior changes with no compile error. It is not warranted for purely additive changes, including a new optional trailing parameter, for interface member additions, or for bug fixes and new capabilities, which belong in `CHANGELOG.md`.
- **Entries only in `PublicAPI.Unshipped.txt` can change freely.** Moving or renaming a type no release contains breaks nobody. The gate's public API diff reports them as REMOVED because it can't tell unshipped from shipped: check `git tag --contains <commit>` for the introducing commit, say in the PR that the removals are unshipped, and add no `[Obsolete]` or migration entry.
- After `dotnet format analyzers --diagnostics RS0016 RS0017` on a change that touches an existing record, diff `PublicAPI.Unshipped.txt`: the fixer can delete the record's synthesized `Equals`, `GetHashCode`, `operator ==` and `<Clone>$` lines.

## 6. Code quality (non-negotiable)

- Conforms to [CONVENTIONS.md](CONVENTIONS.md).
- New abstractions justify themselves; otherwise reuse the package's existing helper or pattern.
- New I/O participates in the package's OpenTelemetry instrumentation.

**Security (this is an auth SDK):**
- **No secrets in telemetry, exceptions, or logs** — tokens, full auth URLs and credentials go through `UrlSanitizer` / redaction.
- **Token and session-at-rest handling is deliberate** — persistence stores only what's needed, through the explicit, overridable storage seam.

## 7. Preferences (strong defaults, tradeable with a reason)

- One capability per PR; small, reviewable diffs.
- Reach for the pattern a Supabase/.NET developer would predict before inventing one.
- Keep serialization at the model/transport boundary.

## 8. Before opening the PR

- [ ] Package built with zero warnings and its whole test suite, E2E included, run locally before the push.
- [ ] Full gate PASS locally, or `--fast` PARTIAL locally with the full gate green in CI.
- [ ] Every changed production line covered by unit tests; no surviving mutant on changed lines.
- [ ] Wire-shape approval snapshots reviewed — every payload diff is intended.
- [ ] Tests assert behavior through the public surface; testability friction fixed in the design.
- [ ] New code laid out by use case: each type in the folder of the use case that uses it, only shared types in the product's `Common/`, tests mirroring the tree (CONVENTIONS §2).
- [ ] Format clean; zero new warnings; `PublicAPI.Unshipped.txt` updated.
- [ ] Public surface minimal and documented; the entry point has an `<example>` on the interface, `<inheritdoc/>` on the implementation.
- [ ] `ConfigureAwait(false)` on every new await; `CancellationToken` honored through the call path.
- [ ] Capability annotation present, key exact.
- [ ] Parity deviations and new public surface listed in the PR description.
- [ ] Commits follow `type(scope): description`. The scope names the affected product (`auth`, `storage`, `postgrest`, `realtime`, `functions`, `core`, `supabase`); omit it for cross-cutting changes; `!` before the colon marks a break.
- [ ] The commit type matches what release-please does with it: only `feat`, `fix`, `perf` and `!` are releasable, and `perf` opens a patch release. CI and workflow changes are `ci(...)`, gate scripts are `ci(quality-gate)`, test-only changes are `tests(...)`, tooling is `chore`. Reserve `perf` for runtime speedups of the shipped library. To repair a merged PR, put `BEGIN_COMMIT_OVERRIDE ... END_COMMIT_OVERRIDE` in its body and let release-please rerun on the next master push; never `workflow_dispatch` `release.yml`, whose publish job runs on any dispatch.
