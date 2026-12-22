# Definition of done

When a change is ready for review. The [quality gate](quality-gate.md) checks part of this; the rest is
checked by the author first and the reviewer second.

## Every change

- The [quality gate](quality-gate.md) gives a PASS, or `--fast` gives a PARTIAL locally and the full gate
  is green in CI.
- The code follows [code-style.md](code-style.md); the tests follow [testing.md](testing.md).
- The public API follows [public-api.md](public-api.md): additive in v8, declared in
  `PublicAPI.Unshipped.txt`, minimal and documented.
- A new abstraction earns its place; otherwise the change reuses the package's existing helper or pattern.
- One concern per pull request, small enough to review in one sitting.

## By kind of change

The steps are the same for every kind of change: agree on the expected behavior, design, write the tests
first, implement, clean up, run the gate. What changes is where the expected behavior comes from and what
counts as done.

| Kind | Expected behavior comes from | Done when | An unplanned change in behavior, wire or API is |
|---|---|---|---|
| Feature | The capability's contract: capability-matrix spec, service API spec, supabase-js as an example | The new behavior exists and the full gate passes | the point of the change |
| Bug fix | The bug report's expected vs actual result | A new test for the reported case passes and nothing else changes | a regression |
| Refactor | The current behavior, pinned with snapshots and E2E tests before any change | The shape is better and the wire snapshots and API diff are empty | a defect to investigate |
| Test refactor | E2E tests and wire snapshots, not the unit tests being changed | The new tests read better and the mutation score holds | not applicable |

- A refactor says in the pull request whether it is pure (behavior frozen) or also fixes design smells it
  finds. The two need different safety nets, and mixing them makes the diff hard to review.
- A test refactor can't use the tests as its safety net. Work in small steps: add the new test, check it
  fails when the bug the old test caught is put back, then delete the old test.

### Feature

A feature closes a row of the capability matrix. Done when:

1. It behaves like the capability's contract on every path the contract covers: success, documented
   errors and edge cases. The contract comes from the capability-matrix spec (when one exists), the
   service's API spec, and supabase-js as an example of the behavior. Signatures may differ; behavior
   may not ([code-style.md](code-style.md#parity-with-supabase-js)).
2. A developer can use it from IntelliSense without reading the source: typed inputs and outputs, XML docs
   on every public member, an `<example>` on the entry point.
3. Only what a caller needs is public.
4. New request, options and response types are immutable records with `init`-only members, with no
   `Dictionary<string, object>` bodies.
5. Failures throw the package's typed exception with the right reason or hint, with no `Result` type
   until v9 ([code-style.md](code-style.md#error-model)).
6. New public I/O uses the `Async` suffix and takes a `CancellationToken` that reaches the HTTP call.
7. The entry point carries its capability annotation
   ([public-api.md](public-api.md#capability-annotations)).
8. The change is additive. If parity needs a break, the additive version ships and the break waits for v9.
9. Deliberate differences from supabase-js are listed in the pull request description.

## Before you open the pull request

- [ ] Package built with zero new warnings; its whole test suite, E2E included, run locally before the push.
- [ ] Full gate PASS locally, or `--fast` PARTIAL locally with the full gate green in CI.
- [ ] Every changed production line covered by unit tests; no surviving mutant on changed lines, or the reason given.
- [ ] Wire-shape approval snapshots reviewed: every payload diff is intended.
- [ ] Tests assert behavior through the public surface; hard-to-test code fixed in the design.
- [ ] New code laid out by use case, tests mirroring the tree ([code-style.md](code-style.md#folder-structure-vertical-slices)).
- [ ] Format clean; `PublicAPI.Unshipped.txt` updated by the analyzer.
- [ ] Public surface minimal and documented; the entry point has an `<example>` on the interface and `<inheritdoc/>` on the implementation.
- [ ] `ConfigureAwait(false)` on every new await; `CancellationToken` passed through the call path.
- [ ] Capability annotation present, with the exact key.
- [ ] `typos` reports nothing.
- [ ] Pull request title follows [commits-and-releases.md](commits-and-releases.md).
- [ ] Pull request description lists new public surface, deviations from supabase-js, and the gate summary.
