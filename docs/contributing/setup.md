# Setup

What you need to build the SDK and run every test.

## Tools

| Tool | Used for |
|---|---|
| The .NET SDK pinned in [`global.json`](../../global.json), and the .NET 8 and .NET 10 runtimes | Building and testing |
| [Supabase CLI](https://supabase.com/docs/guides/cli) and Docker | The local stack for E2E tests |
| `jq`, `git` | The quality gate |
| [`typos`](https://github.com/crate-ci/typos) | Spelling, checked in CI |
| [`lychee`](https://lychee.cli.rs/) | Links between repository files, checked in CI |
| [`dotnet-stryker`](https://stryker-mutator.io/) | Mutation testing, optional locally |

On macOS:

```sh
brew install supabase/tap/supabase jq typos-cli lychee
dotnet tool install --global dotnet-stryker
```

Pull requests run the E2E tests on the latest stable CLI, which is what the commands above install. The
nightly scheduled run uses the `beta` channel ([why](decisions.md)).

## Build and test

```sh
dotnet restore
dotnet build Supabase.sln --configuration Release
dotnet test  Supabase.sln --configuration Release --filter "TestCategory!=E2E"
```

## The local stack

E2E tests run against a local Supabase started from `supabase/config.toml` at the repository root:

```sh
supabase start
./scripts/dev/enable-storage-test-features.sh
dotnet test Supabase.sln --configuration Release --filter "TestCategory=E2E"
```

`enable-storage-test-features.sh` turns on the Storage features the Storage E2E tests use.

If a feature needs a service turned on in the stack, change `supabase/config.toml` in your branch (CI starts
the stack from it) and restart the stack.

## Spelling

```sh
typos        # report
typos -w     # apply the fixes it is sure of
```

A flagged word that is correct, such as a Postgres term or test data, goes in `[default.extend-words]` in
[`_typos.toml`](../../_typos.toml).

## Links

```sh
lychee './**/*.md'
```

It reads [`lychee.toml`](../../lychee.toml) and checks links between repository files only, headings
included. It doesn't check external links.

## Next

The [quality gate](quality-gate.md) runs on every pull request. Run it locally for faster feedback.
