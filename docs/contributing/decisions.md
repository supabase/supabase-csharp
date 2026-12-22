# Decisions

Choices that have been made on purpose, with the reason. Don't propose changing one without new
information; if you have some, open an issue.

| Decision | Reason |
|---|---|
| Mutation testing is reported, not a required check. | Some mutants are hard to kill or fine to leave alive. A survivor needs a reason in the pull request. |
| CI runs the Supabase CLI's `beta` channel, unpinned. | The CLI team asked for it, so CLI regressions show up here before a stable release. |
| CI runs the latest `dotnet-stryker`, unpinned. | It finds what users hit first. |
| No "no new warnings on changed lines" check. | The target is zero warnings everywhere with `TreatWarningsAsErrors`; the per-package baseline gets there. |
| Trim analysis reports and never blocks. | It shows trim warnings without stopping unrelated changes. |
| Package line coverage is not kept in a committed baseline. | That needed a pull request after every merge. CI compares against the coverage `master` saved for the pull request's base commit, and fails a drop of more than 0.5 point. |
| A codeowner may approve their own pull request; no required code-owner review and no protection against editing the gate. | Repository permissions are handled in the repository settings. |
| A merge queue is acceptable once the gate is fast. | It was avoided because re-syncing around an 8-minute gate cost too much. |
| Every pull request branches off `master`; no stacked pull requests. | CI runs only on pull requests against `master`, and merging a stacked pull request on GitHub lands it in the branch below, not in `master`. |
| Conflicts are resolved by merging `origin/master` into the branch, never by rebasing and force-pushing. | Reviewers keep their place in the history, and review comments stay attached. |
