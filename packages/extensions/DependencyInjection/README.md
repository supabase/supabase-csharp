# Supabase.Extensions.DependencyInjection

[![Build and Test](https://github.com/supabase/supabase-csharp/actions/workflows/build-and-test.yml/badge.svg)](https://github.com/supabase/supabase-csharp/actions/workflows/build-and-test.yml)
[![NuGet](https://img.shields.io/nuget/vpre/Supabase.Extensions.DependencyInjection)](https://www.nuget.org/packages/Supabase.Extensions.DependencyInjection/)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](https://github.com/supabase/supabase-csharp/blob/master/LICENSE)

ASP.NET Core / `Microsoft.Extensions.DependencyInjection` integration for the
official [Supabase C# SDK](https://github.com/supabase/supabase-csharp), maintained by Supabase.

Registers a `Supabase.Client` — and each of its sub-clients individually — against
`IHttpClientFactory`-managed, pooled `HttpClient`s. Without this, an app that resolves a
new `Supabase.Client` per request builds a new `HttpClient` (and socket) per request too;
under sustained load that exhausts the connection pool. `IHttpClientFactory` fixes that by
pooling the underlying `SocketsHttpHandler` across resolutions.

## Installation

```sh
dotnet add package Supabase.Extensions.DependencyInjection
```

Targets .NET Standard 2.1.

## Usage

```csharp
builder.Services.AddSupabase(
    supabaseUrl: "https://xyz.supabase.co",
    supabaseKey: builder.Configuration["Supabase:Key"]!,
    configureOptions: options =>
    {
        options.AutoConnectRealtime = true;
        options.PostgrestRetry = new RetryOptions { MaxRetries = 3 };
    });
```

This registers a scoped `Supabase.Client`, plus each sub-client individually
(`IGotrueClient<User, Session>`, `IPostgrestClient`, `IStorageClient<Bucket, FileObject>`,
`IFunctionsClient`, `IRealtimeClient<RealtimeSocket, RealtimeChannel>`), so a handler can
inject just the one it needs:

```csharp
app.MapGet("/todos", async (IPostgrestClient postgrest) =>
    await postgrest.Table<Todo>().Get());
```

Any `HttpClient` set directly via `configureOptions` is overwritten — this package
supplies those from `IHttpClientFactory` so every client's traffic goes through the pooled,
DI-managed handlers instead of a handler the SDK builds and owns itself. A proxy set via
`configureOptions` (`Proxy`, `StorageClientOptions.Proxy`) is kept and applied to those handlers.

To build options from registered services, such as a session handler that needs
`IJSRuntime` to save the session to `localStorage` in Blazor WebAssembly, use the overload
that passes the scope's `IServiceProvider`:

```csharp
builder.Services.AddScoped<IGotrueSessionPersistence<Session>, LocalStorageSessionPersistence>();
builder.Services.AddSupabase(
    supabaseUrl: "https://xyz.supabase.co",
    supabaseKey: builder.Configuration["Supabase:Key"]!,
    configure: (services, options) =>
        options.SessionHandler = services.GetRequiredService<IGotrueSessionPersistence<Session>>());
```

Anything built from scoped services lives as long as the scope: a request in ASP.NET Core,
a circuit in Blazor Server, the app in Blazor WebAssembly.

## Platform guides

Step-by-step setup with this package for a specific platform:

- [ASP.NET Core](https://supabase.com/docs/guides/getting-started/quickstarts/aspnet-core)
- [Blazor WebAssembly](https://supabase.com/docs/guides/getting-started/quickstarts/blazor-webassembly)
