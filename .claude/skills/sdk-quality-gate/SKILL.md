---
name: sdk-quality-gate
description: Use before declaring any Supabase C# SDK change done or opening a PR, and as the Verify step of every flow. Runs scripts/quality-gate/gate.sh and reports its verdict. Do not report a change as done without a PASS.
---

# Skill: SDK quality gate

Run the gate and report what it says. What the gate runs, its options, verdicts, baselines and failure
rules are in [quality-gate.md](../../../docs/contributing/quality-gate.md): read it now, not from memory.

## Run

```
scripts/quality-gate/gate.sh packages/<Name>              # full gate, before a PR
scripts/quality-gate/gate.sh packages/<Name> --fast       # build, format, unit tests, public API
scripts/quality-gate/gate.sh packages/<Name> --mutation   # surviving mutants on changed lines
```

Use `packages` for every package. The full gate needs a local Supabase ([setup.md](../../../docs/contributing/setup.md)).

To check mutation before pushing:

```
(cd packages/<Name>/<Name>.Tests && STRYKER_MUTATION=true dotnet stryker --since:origin/master)
scripts/quality-gate/gate.sh packages/<Name> --mutation
```

In a `git worktree`, `--since` finds no changes: name the files with `-m '**/<File>.cs'`. A run that
tested no mutant is not a pass.

## Report

- Paste the gate's summary as printed, and the verdict.
- Only `PASS` means done. Never report a SKIP, a `PARTIAL` or an `INCOMPLETE` as a pass.
- Report every WARN: it doesn't stop a PASS, but the maintainer wants to see it.
- For a public API change, say whether it's additive or a break.
- Details are in `<dir>/.gate/report.json` and `<dir>/.gate/logs/`.

## On failure

Fix the cause, never the check: follow "When a stage fails" in
[quality-gate.md](../../../docs/contributing/quality-gate.md#when-a-stage-fails). If a stage fails for a
reason outside the change, stop and report it.

## After a PASS

Walk "What the gate can't check" in
[quality-gate.md](../../../docs/contributing/quality-gate.md#what-the-gate-cant-check) against the diff,
item by item, and report anything that doesn't hold.
