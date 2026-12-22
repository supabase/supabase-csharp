# Code style

How the code looks. These rules apply to every new and changed line, whoever writes it.

This is a target, not a description of the code as it stands. Where a rule and the existing code
disagree, the rule is right and the code is debt: new and changed code meets the rule, and untouched
code is migrated in its own pull request, not churned on the way past.

Some rules can only land with a breaking release. They are marked **v9** (the next major; v8 is
current), and new v8 code follows the **v8** rule beside them instead: introducing them piecemeal would
leave callers with two contracts side by side.

Public API rules (additive changes, breaking changes, `PublicAPI.*.txt`, capability annotations) are in
[public-api.md](public-api.md). Test code rules are in [testing.md](testing.md).

## Guiding principles

These decide any call the specific rules don't cover:

1. Developer experience comes first. A developer must be able to use the SDK correctly from
   IntelliSense, without reading its source: clear types, predictable patterns, examples in the docs.
2. "Familiar" means the Supabase house style, in idiomatic C#. The end state is the `{ data, error }`
   contract Supabase developers know from every Supabase SDK, expressed through C#'s type system
   ([Error model](#error-model), v9). Until then, new surface stays consistent with the v8 surface beside it.
3. Lean on the type system. Make illegal states unrepresentable: immutable by default, results and
   optionality expressed as types rather than nulls, exceptions or convention.
4. Typed contracts over stringly-typed anything. Requests and responses are types, not dictionaries.
5. Code reads like a story. Orchestration says what it does; mechanics live below in named helpers
   ([Declarative composition](#declarative-composition)).
6. The reference SDK's behavior is the spec; the shape is ours. Port what supabase-js does, expressed
   idiomatically ([Parity with supabase-js](#parity-with-supabase-js)).

## Target frameworks

- Library packages target `netstandard2.1`, except Supabase.AspNetCore.Authentication, which targets `net8.0`
  and `net10.0`. SDK test projects target `net8.0` and `net10.0`.
- Library code may use the `netstandard2.1` feature set (`IAsyncEnumerable<T>`, nullable annotations,
  `Span<T>`); `PolySharp` supplies `init` and `record` support.
- Never use an API missing from `netstandard2.1` in library code.

## Folder structure: vertical slices

**v8:** new code is laid out by **use case**: what changes together lives together. The operation is
still exposed on the client interface that already owns its group, but everything else it needs gets a
folder under the product, named for the use case. The name says what the caller does and is usually the
method's name without `Async` (`CreateCustomProviderAsync` → `CreateCustomProvider/`). What two or more
use cases share goes in the product's `Common/` folder:

```
Gotrue/
  Common/                           // only what two or more use cases share
    CustomProvider.cs               //   the result create, get, list and update return
    CustomProviderOptions.cs        //   settings create and update both accept
  CreateCustomProvider/             // use case: only what creation needs
    NewCustomProvider.cs            //   public input
    CreateCustomProviderBody.cs     //   internal wire body
  UpdateCustomProvider/
    CustomProviderChanges.cs
    UpdateCustomProviderBody.cs
```

- A type belongs to the use case that uses it. Public inputs and outputs, internal wire DTOs, mapping
  and validation used by one use case go in its folder.
- Promote only what is shared. A type moves to `Common/` when a second use case needs it, never ahead
  of time; the pull request that adds the second use case makes the move.
- A product with several domains gets one folder per domain. Storage has file, vector and analytics
  buckets: each domain is a folder (`FileBuckets/`, `VectorBuckets/`, `AnalyticsBuckets/`) holding its use
  cases and its own `Common/`. The product's `Common/` keeps only what two domains share. A sub-domain
  reached through another domain's entry point nests inside it (the Iceberg catalog, reached from an
  analytics bucket, is `AnalyticsBuckets/Iceberg/`). A domain's shipped code stays where it is until the
  v9 migration, so a domain may sit partly at the package root and partly in its folder.
- No shared type serving several use cases through a mode switch. One wire body per use case beats one
  body with `ForCreation`/`ForChanges` factories: each use case can then change without touching the
  other. Put the shared mapping in a helper in `Common/` instead.
- Namespaces follow folders (`Supabase.Gotrue.CreateCustomProvider`, `Supabase.Gotrue.Common`). Never
  name a folder after a type in scope; it shadows the type (`CS0118`).
- A use case with no types of its own needs no folder. Its tests still get one.
- Tests mirror the same tree (`Gotrue.Tests/CreateCustomProvider/`), see [testing.md](testing.md#layout).
- Shipped code is not moved to fit this layout. Moving it is a deliberate migration in its own pull request.
- The client classes (`Api`, `AdminClient`) stay where they are in v8. Their new members delegate to the
  use case's types and keep the use case's mechanics (body building, response mapping) out of the client.

**v9:** one folder per **operation**:

```
<Feature>/
  I<Feature>Client.cs        // public interface
  <Feature>Client.cs         // internal implementation
  <Operation>/
    <Operation>Request.cs    // immutable request, IRequest
    <Operation>Response.cs   // immutable response
```

- Clients are `internal` classes behind public interfaces (`I<Feature>Client`).
- Each operation is self-contained.

## Language and nullability

- Nullable reference types are on everywhere; a nullable warning is a bug.
- Model optionality precisely (`T?` vs non-nullable and initialized). Prefer an optional type over `null`
  where "absent" is a meaningful state ([Error model](#error-model), v9).
- File-scoped namespaces, one public type per file, file name = type name. Spaces, indent 4, as the
  repository-wide `.editorconfig` sets; `dotnet format --verify-no-changes` is the check.

## Naming

- Standard .NET naming: `PascalCase` types and members, `camelCase` private fields, `IPascalCase`
  interfaces. Private fields have no `_` prefix; fields that still have one are debt.
- New async public methods use the `Async` suffix (`SignUpAsync`). Existing suffix-free methods are
  renamed at the next major. Don't mix styles within a new surface.
- Names come from .NET and Supabase vocabulary, not JS transliteration (a JS `onAuthStateChange` callback
  becomes a .NET `event`, `IObservable` or `IAsyncEnumerable`).
- Names say what a thing is or does in the domain, not the mechanism. No vague names (`ComplianceYaml`,
  `Manager`, `Helper`, `Processor`). Avoid agent-noun classes ending in `-er`/`-or` (`SymbolWalker`,
  `CommandRunner`, `ComplianceComparer`); use one only when no reasonable name exists without it. `Check`
  is not a verb to use: say what is being checked.
- A helper that returns a value or throws says so: `RetrieveAccessTokenOrThrow`, not `RequireAccessToken`.

## Async and cancellation

- `ConfigureAwait(false)` on every await in library code. The SDK is a library and never captures a
  caller's synchronization context. The build enforces it (CA2007 is an error in shipped packages).
- Honor the `CancellationToken`. Thread it through the whole call path
  (transport, retries, streaming) so it cancels in-flight I/O. A token that's swallowed lies to the caller.

## Models, requests and responses

- Immutable is mandatory. Prefer `record` types (or `readonly struct` for small value-like requests)
  with `init`-only members.
- Separate request and response types per operation. One type for both is allowed only when it
  carries real behavior or invariants, not when it is a plain DTO.
- v8: requests go through the package's existing transport helper (e.g. `Helpers.MakeRequestAsync` in
  Gotrue). v9: a request owns its HTTP representation via `IRequest.BuildRequestMessage()`.
- Collections are exposed read-only (`IReadOnlyList<T>`, `IReadOnlyDictionary<K,V>`) and are never null.
- New public timestamps are `DateTimeOffset`. A type only in `PublicAPI.Unshipped.txt` may be switched
  from `DateTime`. Shipped types stay `DateTime` until v9; don't copy a neighbour's `DateTime` into a new
  member.
- Return a named record carrying exactly what the caller needs, never a tuple, and never a larger
  result because one path needs part of it.
- Domain primitives over raw strings where the SDK validates anyway: `Email`, `PhoneNumber`, etc.
- The serializer is System.Text.Json. Keep serialization at the model and transport boundary. Map wire
  names with the serializer's snake_case convention; the C# surface is PascalCase.

## Declarative composition

The most important readability rule.

- Orchestration methods read top to bottom as a sequence of named intentions, not a wall of mechanics.
  For example `request.Map(BuildAuthorizeRequest).BindAsync(SendAuthorizeRequest).Map(BuildAuthenticateResponse)`:
  each step names what happens, and a private method below does the work.
- Push implementation details down. Loops, parsing, header assembly, string building and null handling
  go into well-named private methods, so the high-level method stays a list of intentions.
- Name for intent, not mechanism (`BuildAuthenticationHeader`, not `ConcatTokenString`).
- No inline comments in code. A method you can't read as prose without stepping into it needs extracting
  and renaming, not a comment: use a named local or a named method instead. Inline comments drift away
  from the code they describe when it is refactored. When something still needs explaining, put it in
  `<remarks>` in the XML docs of the member, private members included, so it moves with the symbol. Leave
  comments in untouched code alone.
- Declarative over imperative. Prefer pure projections, pattern matching and immutable records to loops
  that mutate.
- A `bool` parameter on a constructor or method is a smell: `new Thing("x", true)` carries no intent
  at the call site. Use a named static factory per case (`PresenceOptions.WithTracking(key)`) and make the
  raw constructor private. A shorter overload that silently hardcodes the bool is the same smell.
- Don't add copy N+1. When a method you add repeats a block already repeated in its type (a guard, a
  boilerplate throw), extract a helper. If that touches existing code, propose it as its own refactor pull
  request off `master` rather than pasting the block again.

## Options and construction

- Optional inputs go in an immutable `XxxOptions` record (init-only), passed as a single defaulted
  parameter with safe defaults, so passing nothing reproduces the previous behavior.
- Core clients are constructable without a DI container, through a public constructor or factory, usable from
  a console app, Unity or any host. **Core packages take no `Microsoft.Extensions.*` dependency** (DI,
  `IHttpClientFactory`, options binding). The one exception is `Microsoft.Extensions.Logging.Abstractions`,
  the standard .NET logging contract. Container registration ships separately in
  `Supabase.Extensions.DependencyInjection`, on top of the plain constructors.
- v9: fluent builders with compile-time-safe mandatory fields, together with the error model, because a
  builder must not throw. Until then: immutable `init`-only records.

## Platform neutrality

The shipped packages run on hosts with one thread and no thread pool, raw sockets or System.Net
networking, notably Unity WebGL. Work the SDK sends to the thread pool there never runs, and the call
freezes.

- No thread pool, timers or blocking. `BannedSymbols.txt` bans `Task.Run`, `Task.Delay`, `Thread`,
  `System.Threading.Timer`, `.Result`/`.Wait()`, `SemaphoreSlim`, `RunContinuationsAsynchronously` and the
  like in shipped packages (RS0030 is an error). Wait and schedule through the client's `TimeProvider`
  (`Delay`, `CreateTimer`, `CreateCancellationTokenSource`), and await instead of blocking.
- Complete tasks outside any lock, with no synchronization context current, so their
  `ConfigureAwait(false)` continuations run inline (Storage `InlineCompletion`, Gotrue `SerialGate`).
- Transports are injected. Take the caller's `HttpClient` and Realtime `IWebSocketFactory`. Only the
  platform defaults, `DefaultHttpClientFactory` and `DefaultWebSocketFactory`, construct one, and they
  suppress RS0030 with a justification.
- Tests, test support and tooling (CapabilityMatrix, Typegen) are exempt. `SingleThreadedHostTests` runs
  the SDK the way a WebGL player does.

## Transport

**v8:** reuse the package's existing transport helper; send typed request records, never dictionaries.

- A caller-supplied value placed in a request path is escaped as one segment, or rejected before the
  request with `ArgumentException` when escaping would change what the server reads. Never interpolate it
  raw: `System.Uri` resolves `..` segments, so `x/../../users/<id>` reaches another route.

**v9:**

- One generic transport, `HttpClient<TError>.SendAsync<TRequest, TResponse>(request)`, owns headers,
  base-URL composition, serialization, error mapping and OpenTelemetry. Call sites say what they send, not how.
- Requests implement `IRequest.BuildRequestMessage()`; responses are typed models.
- Standard headers (`X-Client-Info` with the assembly version) and per-request headers are the transport's
  concern.

## Error model

**v8 (all new surface follows this):** operation failures throw the package's typed exception
(`GotrueException` with `FailureHint.Reason`, `SupabaseStorageException`, `PostgrestException`,
`FunctionsException`, `RealtimeException`), mapped by the package's existing error-handling path. A new
failure mode extends the existing reason or hint enum rather than inventing a new exception type. Argument
misuse throws `ArgumentException` before any I/O.

**v9 (do not introduce piecemeal):** failures are values in the return type: the Supabase
`{ data, error }` style as a `Result`-style return, with a typed failure hierarchy (`HttpFailure`,
`ParsingFailure`, `AuthenticationFailure`, …). It ships for the whole SDK at once; shipping it on single
v8 methods would leave callers with two error contracts.

- Never put secrets, tokens or full auth URLs in failures, spans or logs: route URLs through `UrlSanitizer`.

## Observability

- New I/O participates in the existing OpenTelemetry `Activity` instrumentation (`Supabase.Core`
  `Diagnostics`/`Instrumentation`, the per-package `*Diagnostics`), not ad-hoc logging.

## Security

This is an auth SDK.

- No secrets in telemetry, exceptions or logs. Tokens, full auth URLs and credentials go through
  `UrlSanitizer` or redaction.
- Token and session-at-rest handling is deliberate. Persistence stores only what's needed, through the
  explicit, overridable storage seam.
- Never put keys, tokens or real user data in code, tests, fixtures, logs or pull request descriptions.

## Documentation

- Every public type and member has an XML `<summary>`; parameters, returns and failures are documented
  when not self-evident.
- Primary entry points carry an `<example>`, so IntelliSense reads like a tutorial.
  `GenerateDocumentationFile` is on; a missing doc on public API is a warning to fix, not suppress.
- `<code>` examples are plain C# inside CDATA: `<code><![CDATA[ ... ]]></code>`, never `&lt;Movie&gt;`
  escaping. Legacy escaped examples are not precedent.
- XML docs and `<example>` live on the interface member; the implementation uses `<inheritdoc/>`.

## Parity with supabase-js

Behavior comes from the capability's **contract**: the capability-matrix spec when one exists, the
service's API spec (OpenAPI) for the wire, and supabase-js (auth-js, storage-js, postgrest-js,
realtime-js, functions-js) as a worked example of the SDK-layer behavior. Match what the reference
does, not how it is written.

- supabase-js is inspiration, never source. Do not port, transliterate or adapt JS code. Read it to
  learn the behavior (defaults, checks before the wire, state changes, edge cases), then design the C# from
  the contract. Where the JS is loose (stringly-typed unions, untyped bags, swallowed errors), the C# does
  better and the pull request says so.
- JS callbacks become .NET events or `IAsyncEnumerable`; JS option bags become immutable `XxxOptions`
  records; JS `{ data, error }` becomes the return value plus the typed exception (v8) or the result type
  (v9); JS loose unions become enums or overloads.

## Tooling

- The repository-wide `.editorconfig` and `.globalconfig` enforce formatting, naming and analyzer
  severities; `dotnet format` settles anything this page doesn't state.
- Analyzers: the .NET analyzers at `AnalysisLevel` latest, plus `Microsoft.CodeAnalysis.PublicApiAnalyzers`
  tracking the public surface.
- `TreatWarningsAsErrors` turns on per project once it reaches zero warnings. It is on in the projects
  whose `.csproj` sets it; the others still carry warning debt. A change adds no warning, so the debt only
  shrinks ([quality-gate.md](quality-gate.md)).

## Scripts, workflows and written docs

- No comments in shell scripts, workflows, fixtures or skills. Configuration files with no symbol to
  document (`Directory.Build.props`, `.editorconfig`, `BannedSymbols.txt`) may carry a comment that explains
  why a setting exists. `--help` text is a `usage()` function,
  not a header comment. Intent lives in names and in one-sentence fixture descriptions.
- Plain engineer vocabulary. No coined terms ("hermetic", "ratchet", "signal stage"): say unit tests,
  can't regress, non-blocking, scheduled run. A file name says what it does (`compare-baselines.sh`).
- Short. A README states what and how in tables and one-line facts. A pull request description is a
  few lines and a table, and says in one sentence what the change does.
- No emojis in code, docs, commits or pull request descriptions.
