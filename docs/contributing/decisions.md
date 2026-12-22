# Decisions

Choices that have been made on purpose, with the reason. Don't propose changing one unless its
"Revisit when" condition is met or you have new information; then start a thread in the
[Ideas](https://github.com/supabase/supabase-csharp/discussions/categories/ideas) discussion.

"Recorded" is the date the decision was first written down in this repository, not necessarily the date it
was made.

| Decision | Reason | Revisit when | Recorded |
|---|---|---|---|
| Mutation testing is reported, not a required check. | Some mutants are hard to kill or fine to leave alive. A survivor needs a reason in the pull request. | Survivors merge without a reason. | 2026-12-01 |
| The nightly scheduled run uses the Supabase CLI's `beta` channel; pull requests, the merge queue and pushes to `master` use the latest stable CLI. | The CLI team asked for `beta`, so CLI regressions show up here before a stable release. Keeping it out of the required checks means a `beta` regression never blocks an unrelated change. | The CLI team no longer needs the `beta` run. | 2026-12-22 |
| CI runs the latest `dotnet-stryker`, unpinned. | It finds what users hit first. | A Stryker release breaks the Mutation check for unrelated changes. | 2026-12-01 |
| No "no new warnings on changed lines" check. | The target is zero warnings everywhere with `TreatWarningsAsErrors`; the per-package baseline gets there. | Never: it ends when every project has `TreatWarningsAsErrors`. | 2026-12-01 |
| Trim analysis reports and never blocks. | It shows trim warnings without stopping unrelated changes. | The packages have no trim warnings left; then it can block. | 2026-12-01 |
| Package line coverage is not kept in a committed baseline. | That needed a pull request after every merge. CI compares against the coverage `master` saved for the pull request's base commit, and fails a drop of more than 0.5 point. | The coverage `master` saves is often missing. | 2026-12-02 |
| A merge queue is acceptable once the gate is fast. | It was avoided because re-syncing around an 8-minute gate cost too much. | The gate runs well under 8 minutes. | 2026-12-01 |
| Every pull request branches off `master`; no stacked pull requests. | CI runs only on pull requests against `master`, and merging a stacked pull request on GitHub lands it in the branch below, not in `master`. | CI runs on pull requests against any branch. | 2026-12-01 |
| Conflicts are resolved by merging `origin/master` into the branch, never by rebasing and force-pushing. | Reviewers keep their place in the history, and review comments stay attached. | | 2026-12-01 |
