# Commits and releases

Pull requests are squashed, so the pull request title becomes the commit on `master`.
[release-please](https://github.com/googleapis/release-please) reads those commits to pick the next
version and write `CHANGELOG.md`. A wrong type in a title can publish a release, or leave a fix out of one.

## Title format

The title is a [Conventional Commit](https://www.conventionalcommits.org/): `type(scope): description`.

```
feat(auth): verify ES384 and ES512 tokens locally in GetClaimsAsync
fix(realtime): rejoin a channel after it crashes
fix(storage): infer the content type on file updates
```

- The description says what a caller can now do, or what was fixed, in lower case.
- `!` before the colon marks a breaking change: `feat(storage)!: ...`.
- Leave the scope out for a change that touches several products.

## Types

| Type | Use for | Releases |
|---|---|---|
| `feat` | A new capability in a shipped package | minor |
| `fix` | A bug fix in a shipped package | patch |
| `perf` | A runtime speedup of a shipped package | patch |
| `feat!`, `fix!` | A breaking change | major |
| `refactor` | Code change with no behavior change | no |
| `tests` | Test-only changes | no |
| `docs` | Documentation only | no |
| `ci` | Workflows and gate scripts (`ci(quality-gate)`) | no |
| `build` | Build configuration | no |
| `chore` | Tooling and maintenance | no |

Never use `feat`, `fix` or `perf` for CI, gate or test-only changes: they publish a release.

## Scopes

| Scope | Covers |
|---|---|
| `auth` | `packages/Gotrue` (not `gotrue`) |
| `postgrest` | `packages/Postgrest` |
| `storage` | `packages/Storage` |
| `realtime` | `packages/Realtime` |
| `functions` | `packages/Functions` |
| `core` | `packages/Core` |
| `supabase` | `packages/Supabase`, the unified client |
| `typegen` | `packages/Typegen` |
| `dependency-injection` | `packages/extensions/DependencyInjection` |
| `aspnetcore` | `packages/extensions/AspNetCore.Authentication` |
| `quality-gate` | `scripts/quality-gate` |
| `capability-matrix` | `packages/CapabilityMatrix` and `sdk-compliance.yaml` |
| `release` | release workflow and release-please configuration |
| `deps` | dependency updates |

## Releases

- release-please opens a release pull request on `master` and keeps it up to date. Merging it tags the
  release; `release.yml` then publishes the packages the gate built and tested for that commit.
- All packages are versioned together: every release bumps every `Supabase.*` package.
- Don't edit `CHANGELOG.md` or version numbers by hand.
- To fix the type or text of a merged pull request, put `BEGIN_COMMIT_OVERRIDE` ... `END_COMMIT_OVERRIDE`
  in its body and let release-please rerun on the next push to `master`.
- `release.yml` runs only on pushes to `master`. If its publish job fails, rerun the failed jobs of that run.
- Breaking changes and how to adapt to them go in [docs/migrations](../migrations), see
  [public-api.md](public-api.md#retiring-surface-and-migration-guides).
