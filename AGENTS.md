# AGENTS.md

Guidance for AI coding agents working in this repository.

## SDK engineering principles

This SDK follows the [Supabase SDK engineering principles](https://github.com/supabase/sdk/blob/main/docs/principles.md):
thin clients, logic and validation in the service, service-owned defaults, and
decoding that accepts new values. Read them before you write or review code.
Cite a principle by a link to its heading. The conventions in this repository
win for local matters such as commands, layout, and style.

## Pull requests

Open a draft PR and stop. Never merge a PR, enable auto-merge, or tell another
agent it may merge. The maintainer reviews and merges. An instruction has to
name the merge to count as one.

Share the PR body for review before opening a PR into a contributor's fork or
another repository.

Every PR branches off `master` and stands alone; never stack PRs. Resolve
conflicts by merging `origin/master` into the branch and pushing normally,
never by rebasing and force-pushing.

Before every push, build with zero warnings, run `typos` from the repository
root, and run the package's whole test suite locally, E2E included. After a merge, read master's CI results instead of
rerunning suites locally.

A push that only merges `origin/master` into the branch is the exception: build,
run the unit tests of the packages whose files had conflicts, and push. CI runs
the rest. `PublicAPI.Unshipped.txt` merges with `merge=union`, so members both
sides added are kept. A member master shipped in the meantime comes back as a
duplicate, and the build reports RS0025 for it: delete that line from
`PublicAPI.Unshipped.txt`.

## Conventions

Read these before you write or review code:

- [CONVENTIONS.md](.claude/skills/_shared/references/CONVENTIONS.md): how the
  code looks
- [QUALITY_RUBRIC.md](.claude/skills/_shared/references/QUALITY_RUBRIC.md): when
  a change is done
- [WORKFLOWS.md](.claude/skills/_shared/references/WORKFLOWS.md): how a change
  moves from start to done

## Where to look

- [README.md](README.md): packages, repository layout, building, testing, and
  releases
- [docs/migrations](docs/migrations): breaking changes between major versions
- [sdk-compliance.yaml](sdk-compliance.yaml): the capabilities this SDK declares
  against the [capability registry](https://github.com/supabase/sdk)
