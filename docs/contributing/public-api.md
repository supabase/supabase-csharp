# Public API

What a caller can see, how it is tracked, and how it may change.

## Design

- Minimal surface. Implementation classes, helpers and wire DTOs that callers never construct are
  `internal`. A type becomes public only when a caller needs to name it, never for testability.
- New surface is built to the target in [code-style.md](code-style.md), not to match the legacy code
  beside it.
- Expose capabilities on the interface, not only the concrete class. XML docs and `<example>` live on
  the interface member; the implementation uses `<inheritdoc/>`.
- Don't duplicate a public member only to override a parameter. Gotrue ships user methods and
  `IGotrueApi.XAsync(string jwt, ...)` twins; they are released, so v8 stays consistent and new members
  keep the twin, with an `Admin` prefix only where it would overload a user-level twin (RS0026). Say in the
  API proposal that a second public member exists and that it is a cost. Never propose a new `string jwt`
  parameter without a typed token alternative. v9 removes the twins.
- Identifiers build their children: `IcebergNamespace.Of("sales").Table("events")`, not
  `IcebergTable.Of(IcebergNamespace.Of("sales"), "events")`. A value object exposes its own escaped
  `internal Path`; the client only adds its base URL. Watch `params` overloads, which make two-string
  factories ambiguous.
- A shared helper extends the type that carries its meaning, nothing wider.
  `HttpHeaders.AddClientInfo(Type, features)`, never an extension on `IDictionary<string, string>`. A
  caller holding another shape gets a value to add itself. Take the meaningful input (`Type`) instead of a
  prebuilt intermediate.
- Start a thread in the [Ideas](https://github.com/supabase/supabase-csharp/discussions/categories/ideas) discussion before adding new public API, so the shape is agreed
  before the code is written.

## Tracking: `PublicAPI.*.txt`

The public surface is tracked in `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt` next to each
library project, by `Microsoft.CodeAnalysis.PublicApiAnalyzers`. The gate fails when they don't match the
compiled surface.

- New public members go in `PublicAPI.Unshipped.txt`; a removed member goes there with the `*REMOVED*`
  prefix.
- Do not edit `PublicAPI.Shipped.txt`. Entries move from unshipped to shipped at release time.
- Do not write entries by hand. Let the analyzer write them, then commit the result:

  ```sh
  dotnet format analyzers <project> --severity info --diagnostics RS0016 RS0017
  ```

- On a change that touches an existing record, diff `PublicAPI.Unshipped.txt` after running the fixer: it
  can delete the record's synthesized `Equals`, `GetHashCode`, `operator ==` and `<Clone>$` lines.
- `PublicAPI.Unshipped.txt` merges with `merge=union`, so members both sides added are kept. A member
  `master` shipped in the meantime comes back as a duplicate and the build reports RS0025: delete that line.

## Changing the API: additive only in v8

- Additive or opt-in only until v9. New members, overloads and opt-in options with safe defaults.
  Changing a signature, default, serialized shape or error contract on an existing member is breaking: it
  waits for the next major and needs maintainer agreement in the [Ideas](https://github.com/supabase/supabase-csharp/discussions/categories/ideas) discussion first.
- Adding a member to a public interface is additive. Callers consume the SDK's interfaces; they don't
  implement them. New interface members are plain abstract declarations, with no default interface method
  bodies to make an addition "non-breaking". Two exceptions:
  - `IGotrueSessionPersistence`, where the default body is the feature.
  - The interfaces that supabase-typegen's generated code implements (`IPostgrestInsert<TModel>`,
    `IPostgrestUpdate<TModel>`, `IPostgrestFunction` and its typed forms). A new member breaks generated
    code until it is regenerated, so they stay small, one per use case, get no default bodies either, and
    each one's docs say "Implemented by code that supabase-typegen generates. A release may add members;
    regenerate after upgrading."
- Entries only in `PublicAPI.Unshipped.txt` can change freely. Moving or renaming a type no release
  contains breaks nobody. The gate's public API diff reports them as removed because it can't tell
  unshipped from shipped: check `git tag --contains <commit>` for the introducing commit, say in the pull
  request that the removals are unshipped, and add no `[Obsolete]` or migration entry.
- When unsure whether a change breaks callers, state the affected callers and how they would fail in the
  pull request, and default to the opt-in version.

## Retiring surface and migration guides

- Retire surface with `[Obsolete("… Favor <new API> instead.")]` pointing at the replacement, and record it
  in the next major's guide under [docs/migrations](../migrations).
- A migration entry needs a workaround to document. It is warranted when the compiler error doesn't say
  what to do (a rename), or when behavior changes with no compile error. It is not warranted for additive
  changes (including a new optional trailing parameter), interface member additions, bug fixes or new
  capabilities: those belong in `CHANGELOG.md`, which release-please writes.
- An intended break is accepted by the gate with the `CompatibilitySuppressions.xml` from
  `dotnet build -p:ApiCompatGenerateSuppressionFile=true`.

## Capability annotations

`sdk-compliance.yaml` declares which [capability registry](https://github.com/supabase/sdk) entries this
SDK implements. It is generated from attributes in the code after merge; never edit it by hand.

- The public entry point of a capability carries `[ImplementedCapability("<key>")]`, or
  `[PartialCapability("<key>", "<what is missing>")]`. Supporting types are not annotated.
- A capability that is browser-only or otherwise doesn't apply to .NET carries
  `[NotApplicableCapability(key, reason)]` on the public member a .NET caller uses instead
  (`session_url_detection` goes on `GetSessionFromUrl(Uri)`), never at assembly level and never as a
  generator exemption.
- CI validates every annotation against the capability matrix on every pull request.
