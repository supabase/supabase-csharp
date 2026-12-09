# C# SDK Conventions

The quality bar we are building **toward**. This is a target spec, benchmarked against best-in-class .NET SDKs (Azure SDK, Stripe.net) and the maintainer's Vonage .NET SDK, not a description of the code as it stands today. Where a rule and the existing code disagree, the rule is right and the code is debt: new and changed code meets the bar; untouched code is migrated deliberately, not churned.

Some rules can only land with a breaking release. They are marked **v9** (the next major; v8 is current) and new v8 code follows the **v8** column instead — introducing them piecemeal would leave callers with two contracts side by side.

> Companion: [QUALITY_RUBRIC.md](QUALITY_RUBRIC.md) defines when a change is *done*. Each section notes the **From → To** so the direction is explicit.

---

## 0. Guiding principles

These decide any call the specific rules don't cover:

1. **Developer experience is the top priority.** A developer must be able to use the SDK correctly from IntelliSense, without reading its source — via clear types, predictable patterns, and examples in the docs.
2. **"Familiar" means the Supabase house style, expressed in idiomatic C#.** The end state is the transparent, `{ data, error }`-style contract Supabase developers know across every Supabase SDK, honored through C#'s type system (§9, v9). Until then, new surface stays consistent with the v8 surface beside it.
3. **Lean on the type system.** Make illegal states unrepresentable: immutability by default, results and optionality expressed as types rather than nulls, exceptions, or convention. C# is a functional language — use it.
4. **Typed contracts over stringly-typed anything.** Requests and responses are types, not dictionaries.
5. **Code reads like a story.** Orchestration says *what* it does (intent), not *how*; mechanics live below in named helpers (§5.5). This is a first-class readability requirement, not a nicety.
6. **The reference SDK's *behavior* is the spec; the *shape* is ours.** Port what supabase-js does, expressed idiomatically (§12).

## 1. Project & target frameworks

- **The monorepo cutover is done and v8 has shipped.** Library packages target `netstandard2.1`; test projects target `net10.0`. New code may assume the `netstandard2.1` feature set (`IAsyncEnumerable<T>`, nullable annotations, `Span<T>`); `PolySharp` supplies `init`/`record` support.
- **Never use APIs missing from `netstandard2.1`** in library code.

## 2. Solution & folder structure — vertical slices

**From:** flat per-package folders (`Gotrue/*.cs`) mixing clients, models, and options.
**v8:** new code is laid out by **use case** (screaming architecture): what changes together lives together. The operation is still exposed on the client interface that already owns its group, but everything else it needs gets a folder under the product, named for the use case. The name describes what the caller does and is usually the method's name without `Async` (`CreateCustomProviderAsync` → `CreateCustomProvider/`). What two or more use cases share goes in the product's `Common/` folder:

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

- **A type belongs to the use case that uses it.** Public inputs and outputs, internal wire DTOs, mapping and validation used by one use case go in its folder.
- **Promote only what is shared.** A type moves to `Common/` when a second use case needs it, never ahead of time; the PR that adds the second use case makes the move.
- **A product with several domains gets one folder per domain.** Storage has file, vector and analytics buckets: each domain is a folder (`FileBuckets/`, `VectorBuckets/`, `AnalyticsBuckets/`) holding its use cases and its own `Common/`. The product's `Common/` keeps only what two domains share. A sub-domain reached through another domain's entry point nests inside it (the Iceberg catalog, reached from an analytics bucket, is `AnalyticsBuckets/Iceberg/`). A domain's shipped code stays where it is until the v9 migration, so a domain may sit partly at the package root and partly in its folder.
- **No shared type serving several use cases through a mode switch.** One wire body per use case beats one body with `ForCreation`/`ForChanges` factories: each use case can then change without touching the other. Put the shared mapping in a helper in `Common/` instead.
- **Namespaces follow folders** (`Supabase.Gotrue.CreateCustomProvider`, `Supabase.Gotrue.Common`), so a use case's public types sit in their own namespace. Never name a folder after a type in scope; it would shadow the type (`CS0118`).
- **A use case with no types of its own needs no folder.** Its tests still get one.
- **Tests mirror the same tree** (`Gotrue.Tests/CreateCustomProvider/`): the use case's E2E, contract, approval and unit test classes sit together, with its `Data/` fixtures.
- Shipped code is not moved to fit this layout. Moving it is a deliberate migration in its own PR.
- The client classes (`Api`, `AdminClient`) stay where they are in v8. Their new members delegate to the use case's types and keep the use case's mechanics (body building, response mapping) out of the client.

**To (v9):** one folder per **operation** (Vonage-style vertical slices):

```
<Feature>/
  I<Feature>Client.cs        // public interface
  <Feature>Client.cs         // internal implementation
  <Operation>/
    <Operation>Request.cs    // immutable request, IRequest
    <Operation>Response.cs   // immutable response
```

- Clients are `internal` classes behind public interfaces (`I<Feature>Client`).
- Each operation is self-contained and is the unit the parity workflow and any future codegen produce.

## 3. Language & nullability

- Nullable reference types are `enable`d everywhere; a nullable warning is a bug.
- Model optionality precisely (`T?` vs non-nullable-and-initialized). Prefer a `Maybe<T>`/optional type over `null` where "absent" is a meaningful state (§9).
- File-scoped namespaces, one public type per file, filename = type name. **Spaces, indent 4** (per the repo-wide `.editorconfig`, which is the machine-enforced source of truth — §13); `dotnet format --verify-no-changes` is the gate. *(The repo-wide config has landed and the former tab-indented packages, e.g. gotrue, are migrated.)*

## 4. Naming

- Standard .NET naming: `PascalCase` types/members, `camelCase` private fields, `IPascalCase` interfaces. **From → To:** the `_camelCase` underscore-prefix convention is retired — new and changed code uses a plain `camelCase` field name (no `_`); existing underscore-prefixed fields are debt, migrated deliberately, not churned.
- **From → To:** existing async methods have no suffix. **New async public methods use the `Async` suffix** (`SignUpAsync`); the suffix-free surface is renamed at the breaking major. Don't mix styles within a new surface.
- Names come from .NET/Supabase vocabulary, not JS transliteration (a JS `onAuthStateChange` callback → a .NET `event`/`IObservable`/`IAsyncEnumerable`).
- **Names say what a thing is or does in the domain, not the mechanism.** No agent-noun classes ending in `-er`/`-or` (`SymbolWalker`, `CommandRunner`, `ComplianceComparer`) and no vague names (`ComplianceYaml`). `Check` is not a verb to use: say what is being checked.
- A helper that returns a value or throws says so: `RetrieveAccessTokenOrThrow`, not `RequireAccessToken`.

**Async & cancellation (library correctness):**
- **`ConfigureAwait(false)` on every await in library code.** We ship a library, not app code — never capture a caller's synchronization context. Non-negotiable on new/changed code.
- **Honor the `CancellationToken`, don't just accept it.** Thread it through the entire call path (transport, retries, streaming) and let it actually cancel in-flight I/O. A token parameter that's swallowed is worse than none — it lies to the caller (QUALITY_RUBRIC §7).

## 5. Models, requests & responses — immutable, typed, per-operation

**From:** mutable `{ get; set; }` classes with `[JsonProperty]`, one bag reused for send and receive.
**To:**

- **Immutable is mandatory.** Prefer `record` types (or `readonly struct` for small value-like requests, à la Vonage) with `init`-only members.
- **Separate request and response types per operation** (§2). A single type for both is allowed only when it is *not* an anemic DTO — i.e. it carries real behavior/invariants.
- **v9:** a request owns its HTTP representation via `IRequest.BuildRequestMessage()` (§8). **v8:** requests go through the package's existing transport helper (e.g. `Helpers.MakeRequestAsync` in Gotrue).
- Collections are exposed read-only (`IReadOnlyList<T>`, `IReadOnlyDictionary<K,V>`) and never null.
- **New public timestamps are `DateTimeOffset`.** A type still only in `PublicAPI.Unshipped.txt` may be switched from `DateTime`. Shipped types stay `DateTime` until v9; don't copy a neighbour's `DateTime` into a new member.
- **Return a named record carrying exactly what the caller needs, never a tuple** and never a larger result because one path needs part of it.
- **Domain primitives over raw strings** where the SDK validates anyway: `Email`, `PhoneNumber`, etc. — parse, don't stringly-type.
- **Serializer is System.Text.Json.** The Newtonsoft → STJ migration is complete SDK-wide (no Newtonsoft references remain in `packages/`). Keep serialization at the model/transport boundary. Map wire names with the serializer's snake_case convention; the C# surface is PascalCase.

## 5.5. Declarative composition — code reads like a story

The single most important readability rule, and a defining trait of the Vonage SDK we're modelling on.

- **Orchestration methods read top-to-bottom as a sequence of named intentions**, not a wall of mechanics. The Vonage `SimSwapClient` is the reference: `request.Map(BuildAuthorizeRequest).BindAsync(SendAuthorizeRequest).Map(BuildAuthenticateResponse)` — each step names *what* happens; the *how* is a private method below.
- **Push implementation details down.** Loops, parsing, header assembly, string building, null/absence handling — extract into well-named private methods/functions so the high-level method stays a narrative of intent.
- **Name for intent, not mechanism** (`BuildAuthenticationHeader`, not `ConcatTokenString`).
- This pairs with the return-based composition of §9 (`Map`/`Bind` pipelines, v9) — the error model and the declarative style reinforce each other.
- **No comments in code.** A method you can't read as prose without stepping into it is a signal to extract and rename, not to add a comment. Replace an explanatory comment with a named local or a named method carrying the same meaning. XML docs on public surface are documentation, not comments, and are required (§11). Leave comments in untouched code alone.
- **Declarative over imperative.** Prefer pure projections, pattern matching and immutable records to loops that mutate.
- **A `bool` parameter on a constructor or method is a smell:** `new Thing("x", true)` carries no intent at the call site. Use named static factory methods for each case (`PresenceOptions.WithTracking(key)`) and make the raw constructor private. A shorter overload that silently hardcodes the bool is the same smell.
- **Don't add copy N+1.** When a method you add repeats a block already repeated in its type (a guard, a boilerplate throw), extract a helper. If that touches existing code, propose it as its own refactor PR off `master` rather than pasting the block again.

## 5.6. Test code — held to the production bar

Tests are code a developer reads to learn the surface; they get the same care as shipping code.

- **Name by contract:** `Sut_ShouldConsequence_GivenScenario`, or `Sut_ShouldConsequence` when there is no scenario. The method name *is* the spec — do not restate it in a `[TestMethod(DisplayName = …)]`; a redundant display name is noise. (`[DataTestMethod]` is obsolete: use `[TestMethod]` + `[DataRow]`.) The *why* lives in the FluentAssertions reason string, citing the spec/RFC/issue.
- **Class name states the element + scenario (the use case), not the tier or a mechanism.** The `[TestCategory(...)]` conveys the tier, so the name describes *what is under test*: the element and, where it varies, the scenario — `StorageBucketTests` / `StorageBucketAnonTests` / `StorageBucketUnauthenticatedTests`. Never a tier (`ClientSmokeE2ETests`) and never a cross-cutting *mechanism* (`ExceptionTests`, `AuthorizationTests`) — a mechanism name scatters an element's behaviour across the suite. If the tests probe `CreateBucket`, they belong in the bucket element's scenario family, not a theme bucket. A class `<summary>` says what you'll find inside.
- **Lay the test project out by domain, not by tier — a screaming architecture.** Folders, and matching nested namespaces (as the production project does — `Storage/Extensions`, `Storage/Exceptions`), mirror the element/concern under test — `Buckets/`, `Files/`, `Errors/`, `Options/`, `Observability/` — so a reader finds *everything about buckets* in one place instead of scanning a flat pile. **Do not** create `Unit/`, `Contract/`, `E2E/` folders: the tier is already carried by `[TestCategory]` + the class name, and a tier-first layout screams the test taxonomy rather than the domain (the anti-pattern). The project root holds only shared test support (`Helpers`, `TestConventions`) and assets. A folder must not be named after a type in scope — a `Client/` folder becomes a `…Client` namespace that shadows the `Client` type (`CS0118`); name it for the concern (`Headers/`).
- **Substitute, don't hand-roll.** Use **NSubstitute** for collaborators; never hand-written stub/fake classes — they carry uncovered lines and break the moment an interface gains a member. Capture callbacks with `sub.When(...).Do(...)`; verify boundary effects with `Received()` / `DidNotReceive()`.
- **One assertion where possible.** Give the API a comparable return instead of a tuple that forces two asserts. No long tests and no `try`/`catch` in a test. Sample source and payloads live in `Data/` text files, not inline string blobs. Test class name equals its file name.
- **Tight and inline.** No blank lines between the arrange/act/assert phases; assert directly on the expression (`sut.Call().Should()...`) rather than parking it in a throwaway local. FluentAssertions throughout, with an `AssertionScope` when several facets of one outcome are asserted together.

## 6. Options & construction

- Optional inputs go in an immutable `XxxOptions` (init-only), passed as a single defaulted parameter with safe defaults, so passing nothing reproduces prior behavior (keeps new options additive — §7).
- **Core clients are constructable without a DI container.** A public constructor / factory, no service-locator assumptions — usable directly from a console app, Unity, or any host. **Core packages take no `Microsoft.Extensions.*` dependency** (DI, `IHttpClientFactory`, options binding): those drag in framework-flavored deps that make no sense outside ASP.NET. The one exception is `Microsoft.Extensions.Logging.Abstractions`: diagnostic logging (`ILogger`) is the standard .NET logging contract, and the package is a thin set of interfaces. Container registration (`services.AddSupabase(...)`) ships as a separate `Supabase.Extensions.DependencyInjection` package (`packages/extensions/DependencyInjection`) that layers on top of these plain constructors — the constructability seam is what keeps that possible.
- **Fluent builders with compile-time-safe mandatory fields** (the Vonage `[Builder]`/`[Mandatory]`/`[ValidationRule]` source generator) are the target ergonomics for request construction — **deferred to v9 with the error model (§9)**, because a builder must not throw. Until then: immutable `init`-only records.

## 6.5. Platform neutrality

The shipped packages run on hosts with one thread and no thread pool, raw sockets or System.Net networking, notably Unity WebGL. Work the SDK sends to the thread pool there never runs, and the call freezes.

- **No thread pool, timers or blocking.** `BannedSymbols.txt` bans `Task.Run`, `Task.Delay`, `Thread`, `System.Threading.Timer`, `.Result`/`.Wait()`, `SemaphoreSlim`, `RunContinuationsAsynchronously` and the like in shipped packages (RS0030 is an error). Wait and schedule through the client's `TimeProvider` (`Delay`, `CreateTimer`, `CreateCancellationTokenSource`), and await instead of blocking.
- **Complete tasks outside any lock, with no synchronization context current**, so their `ConfigureAwait(false)` continuations run inline (Storage `InlineCompletion`, Gotrue `SerialGate`).
- **Transports are injected.** Take the caller's `HttpClient` and Realtime `IWebSocketFactory`. Only the platform defaults, `DefaultHttpClientFactory` and `DefaultWebSocketFactory`, construct one, and they suppress RS0030 with a justification.
- Tests, test support and tooling (CapabilityMatrix, Typegen) are exempt. `SingleThreadedHostTests` runs the SDK the way a WebGL player does.

## 7. Public API design (additive today, idiomatic always)

- **Additive / opt-in only until v9.** New members/overloads/opt-in options with safe defaults. Changing a signature, default, serialized shape, or error contract on an existing member is breaking — batch it into the planned major with maintainer sign-off.
- **New surface is built to the target now**, not to match the legacy code beside it.
- **Deprecation discipline:** retire surface with `[Obsolete("… Favor <new API> instead.")]` pointing at the replacement, and record it in `MIGRATION_v9.md`.
- Adding a member to a public interface is additive, not breaking: callers consume the SDK's interfaces, they do not implement them. New interface members are plain abstract declarations: no default interface method bodies to make an addition "non-breaking". The one exception is `IGotrueSessionPersistence`, where the default body is the feature. The second exception is the interfaces that code generated by supabase-typegen implements (`IPostgrestInsert<TModel>`, `IPostgrestUpdate<TModel>`, `IPostgrestFunction` and its typed forms): a new member breaks generated code until it is regenerated, so they stay small, one per use case, get no default bodies either, and each one's docs say "Implemented by code that supabase-typegen generates. A release may add members; regenerate after upgrading."
- **Don't duplicate a public member just to override a parameter.** Gotrue ships user methods and `IGotrueApi.XAsync(string jwt, ...)` twins; they are released, so v8 stays consistent and new members keep the twin, with an `Admin` prefix only where it would overload a user-level twin (RS0026). Say in the API proposal that a second public member exists and that it is a cost. Never propose a new `string jwt` parameter without a typed token alternative. v9 removes the twins.
- **Identifiers build their children:** `IcebergNamespace.Of("sales").Table("events")`, not `IcebergTable.Of(IcebergNamespace.Of("sales"), "events")`. A value object exposes its own escaped `internal Path`; the client only adds its base URL. Watch `params` overloads, which make two-string factories ambiguous.
- **A shared helper extends the type that carries its meaning, nothing wider.** `HttpHeaders.AddClientInfo(Type, features)`, never an extension on `IDictionary<string, string>`. A caller holding another shape gets a value to add itself. Take the meaningful input (`Type`) instead of a prebuilt intermediate.
- Expose capabilities on the interface, not only the concrete class. XML docs and `<example>` live on the interface member; the implementation uses `<inheritdoc/>`.
- **Encapsulation by default.** Implementation classes, helpers and wire DTOs that callers never construct are `internal`. A type becomes public only when a caller needs to name it.

## 8. Transport — typed, generic, centralized (v9)

**From:** `Dictionary<string, object>` bodies built inline and per-method deserialization.
**v8:** reuse the package's existing transport helper; send typed request records, never dictionaries.

- A caller-supplied value placed in a request path is escaped as one segment, or rejected before the request with `ArgumentException` when escaping would change what the server reads. Never interpolate it raw: `System.Uri` resolves `..` segments, so `x/../../users/<id>` reaches another route.
**To (v9, Vonage shape):**

- One generic transport — `HttpClient<TError>.SendAsync<TRequest, TResponse>(request)` — owns headers, base-URL composition, serialization, error mapping (§9), and OTel. Call sites describe *what*, not *how*.
- Requests implement `IRequest.BuildRequestMessage()`; responses are typed models. No stringly-typed dictionaries in call implementations.
- This layer is the seam the codegen objective plugs into — treat request/response types and transport as if they could be generated from OpenAPI.
- Standard headers (`X-Client-Info` with assembly version) and dynamic per-request headers are the transport's concern.

## 9. Error model

**v8 (current — all new surface follows this):** operation failures throw the package's typed exception (`GotrueException` with `FailureHint.Reason`, `SupabaseStorageException`, `PostgrestException`, `FunctionsException`, `RealtimeException`), mapped by the package's existing error-handling path. A new failure mode extends the existing reason/hint enum rather than inventing a new exception type. Argument misuse throws `ArgumentException` before any I/O.

**v9 (target — do not introduce piecemeal):** failures are **values in the return type** — the Supabase `{ data, error }` house style as a `Result`-style return, with a typed failure hierarchy (Vonage-style: `HttpFailure`, `ParsingFailure`, `AuthenticationFailure`, …). It ships for the whole SDK at once in v9; shipping it on individual v8 methods would leave callers with two error contracts.
- Never put secrets/tokens/full auth URLs in failures, spans, or logs — route URLs through `UrlSanitizer`.

## 10. Observability

- New I/O participates in the existing OpenTelemetry `Activity` instrumentation (`Supabase.Core` `Diagnostics`/`Instrumentation`, per-package `*Diagnostics`), not ad-hoc logging.

## 11. Documentation (part of DX)

- Every public **type and member** has an XML `<summary>`; parameters, returns, and failures are documented when not self-evident.
- **Primary entry points carry an `<example>`** (Vonage does this pervasively — IntelliSense reads like a tutorial). `GenerateDocumentationFile` is on; a missing doc on public API is a warning we fix, not suppress.
- **`<code>` examples are plain C# inside CDATA:** `<code><![CDATA[ ... ]]></code>`, never `&lt;Movie&gt;` escaping. Legacy escaped examples are not precedent.

## 12. Parity mapping principle

Behavior comes from the capability's **contract**: the capability-matrix spec when one exists, the service's API spec (OpenAPI) for the wire, and supabase-js (auth-js, storage-js, postgrest-js, realtime-js, functions-js) as a worked example of the SDK-layer behavior. Match what the reference *does*, not how it is written.

- **supabase-js is inspiration, never source.** Do not port, transliterate or adapt JS code. Read it to learn the behavior (defaults, validation before the wire, state changes, edge cases), then design the C# from the contract. Not all of it meets this bar: where the JS is loose (stringly-typed unions, untyped bags, swallowed errors), the C# does better and the PR says so.
- JS callbacks → .NET events/`IAsyncEnumerable`; JS options bags → immutable `XxxOptions` records; JS `{ data, error }` → the return value plus the typed exception (v8), the result type (v9); JS loose unions → enums or overloads.

## 13. Tooling & enforcement

- Repo-wide `.editorconfig` (seeded from the Vonage SDK's) and `.globalconfig` enforce formatting, naming and analyzer severities; `dotnet format` is the tie-breaker for anything unstated here.
- Analyzers: the .NET analyzers at `AnalysisLevel` latest, plus `Microsoft.CodeAnalysis.PublicApiAnalyzers` tracking the public surface in `PublicAPI.Shipped.txt` / `PublicAPI.Unshipped.txt`.
- **`TreatWarningsAsErrors` flips on per package once it reaches zero warnings** — already on for `Core`; the remaining packages still carry warning debt. New and changed code introduces **zero new warnings** so the debt only shrinks. See QUALITY_RUBRIC §4.

## 14. Scripts, workflows and written docs

- **No comments** in shell scripts, workflows, fixtures or skills. `--help` text is a `usage()` function, not a header comment. Intent lives in names and in one-sentence fixture descriptions.
- **Plain engineer vocabulary.** No coined terms ("hermetic", "ratchet", "signal stage"): say unit tests, can't regress, non-blocking, scheduled run. A file name says what it does (`compare-baselines.sh`).
- **Short.** A README states what and how in tables and one-line facts, with no rationale paragraphs. A PR description is a few lines and a table, and says in one sentence what the change does.
- No emojis in code, docs, commits or PR descriptions.
