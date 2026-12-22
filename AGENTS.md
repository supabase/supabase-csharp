# AGENTS.md

Guidance for AI coding agents working in this repository.

## Start here

Agents meet the same bar as every contributor. Read [CONTRIBUTING.md](CONTRIBUTING.md) and the
[contributor docs](docs/contributing/README.md) before you write or review code. They cover setup, code
style, public API, testing, the quality gate, the definition of done, and commit titles.

The SDK follows the
[Supabase SDK engineering principles](https://github.com/supabase/sdk/blob/main/docs/principles.md). Cite
a principle by a link to its heading.

## Rules for agents

These apply to agents on top of CONTRIBUTING.md.

- Open a draft pull request and stop. Never merge a pull request, turn on auto-merge, or tell another
  agent it may merge. The maintainer reviews and merges. An instruction has to name the merge to count as
  one.
- Share the pull request body for review before opening a pull request into a contributor's fork or
  another repository.
- Before every push, build with zero new warnings, run `typos` from the repository root, and run the
  package's whole test suite locally, E2E included. After a merge, read `master`'s CI results instead of
  rerunning suites locally.
- A push that only merges `origin/master` into the branch is the exception: build, run the unit tests of
  the packages whose files had conflicts, and push. CI runs the rest. A member `master` shipped in the
  meantime comes back as a duplicate in `PublicAPI.Unshipped.txt` and the build reports RS0025: delete
  that line.

## Skills

Procedures for common tasks live in [.claude/skills](.claude/skills). They follow the contributor docs
and don't replace them.

| Skill | Use for |
|---|---|
| `implement-capability` | Implementing a capability-matrix feature |
| `sdk-quality-gate` | Running the gate and reporting its verdict |
| `review-pr` | Reviewing a pull request against the contributor docs and supabase-js |

## Where else to look

- [README.md](README.md): packages and repository layout
- [docs/migrations](docs/migrations): breaking changes between major versions
- [sdk-compliance.yaml](sdk-compliance.yaml): the capabilities this SDK declares against the
  [capability registry](https://github.com/supabase/sdk)
