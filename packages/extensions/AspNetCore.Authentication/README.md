# Supabase.AspNetCore.Authentication

[![Build and Test](https://github.com/supabase/supabase-csharp/actions/workflows/build-and-test.yml/badge.svg)](https://github.com/supabase/supabase-csharp/actions/workflows/build-and-test.yml)
[![NuGet](https://img.shields.io/nuget/vpre/Supabase.AspNetCore.Authentication)](https://www.nuget.org/packages/Supabase.AspNetCore.Authentication/)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](https://github.com/supabase/supabase-csharp/blob/master/LICENSE)

The official ASP.NET Core authentication for [Supabase Auth](https://supabase.com/docs/guides/auth): validates the
access tokens Supabase Auth issues, so an API knows which user sent each request, and calls Supabase as that user.

Part of the official [Supabase C# SDK](https://github.com/supabase/supabase-csharp), maintained by Supabase. Install it
in the API your apps call. The apps themselves sign users in with
[`Supabase`](https://github.com/supabase/supabase-csharp/blob/master/packages/Supabase/README.md) and send the
user's access token with each request.

## Installation

```sh
dotnet add package Supabase.AspNetCore.Authentication
```

Targets .NET 8 and .NET 10.

## Usage

`appsettings.json`:

```json
{
  "Supabase": { "Url": "https://xyz.supabase.co", "PublishableKey": "sb_publishable_..." }
}
```

`Program.cs`:

```csharp
using System.Security.Claims;
using Supabase.AspNetCore.Authentication;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddAuthentication()
    .AddSupabaseJwtBearer(builder.Configuration.GetSection("Supabase"));
builder.Services.AddAuthorization();

var app = builder.Build();
app.MapGet("/me", (ClaimsPrincipal user) => user.GetSupabaseUserId())
    .RequireAuthorization();
app.Run();
```

The client sends the user's access token in the `Authorization: Bearer <token>` header. A missing or invalid token gets `401`.

## What it checks

| Check | Default |
|---|---|
| Signature | The project's signing keys, read from its Auth server and refreshed when the keys rotate. Tokens signed with the legacy JWT secret or a newly rotated key are verified by the Auth server |
| Issuer | The project's Auth server, as it announces itself (custom domains included) |
| Audience | `authenticated` (`Audiences` to change) |
| Expiry | Expired tokens are rejected |

Claim names stay as Supabase writes them (`sub`, `role`, `aal`, `is_anonymous`, ...). Every rejection is logged with its reason under the `Supabase.AspNetCore.Authentication` category; tokens and claim values never are.

## Users

| Call | Returns |
|---|---|
| `user.GetSupabaseUserId()` | The user's id (`auth.uid()`), as a `Guid` |
| `user.IsAnonymousSupabaseUser()` | Whether the user signed in with Supabase anonymous sign-in (`false` when no user is signed in) |
| `user.GetAppMetadata<T>()` | `app_metadata`, which only the server can change |
| `user.GetUserMetadata<T>()` | `user_metadata`, which the user can change: never use it for authorization |

## Policies

| Policy | Lets through |
|---|---|
| `RequireAuthorization()` | Any signed-in user, anonymous users included |
| `RequireAuthorization(SupabasePolicies.NonAnonymousUser)` | Signed-in users who did not sign in anonymously |
| `RequireAuthorization(SupabasePolicies.Mfa)` | Users who completed multi-factor authentication (`aal2` or higher) |

`RequireNonAnonymousUser()` and `RequireMfa()` add the same requirements to your own policies.

## Calling Supabase as the user

`AddSupabaseUserClient` registers an `IUserSupabaseClient` that calls the project's Database, Storage and Edge Functions
with the request's access token, so Row Level Security applies to the user who sent the request:

```csharp
builder.Services.AddSupabaseUserClient();

app.MapGet("/todos", async (IUserSupabaseClient supabase) =>
    (await supabase.From<Todo>().Get()).Models)
    .RequireAuthorization();
```

It uses the scheme's `Url` and `PublishableKey`. A request without a valid token calls Supabase as the anon role.
`IUserSupabaseClient` is registered under no other type, so it never resolves as a client registered with `AddSupabase`
from `Supabase.Extensions.DependencyInjection`. Pass the scheme's name for a scheme other than `Bearer`, and
`configureOptions` to set `SupabaseOptions`: `AddSupabaseUserClient(configureOptions: options => options.Schema = "api")`.

## Options

| Option | Meaning |
|---|---|
| `Url` | The project's URL. Required. |
| `PublishableKey` | The project's publishable key, or its legacy anon key. Required: sent when the Auth server verifies a token. |
| `Audiences` | The audiences a token may carry. When empty, the default: `authenticated`. |

The underlying `JwtBearerOptions`, events included, stay yours: pass a second delegate to `AddSupabaseJwtBearer`.

The scheme is named `Bearer`. An API that already uses `Bearer` for another issuer passes its own name first:
`AddSupabaseJwtBearer("Supabase", builder.Configuration.GetSection("Supabase"))`.

## Local development

Point `Url` at the local stack (`http://127.0.0.1:54321`) and `PublishableKey` at its publishable key (`supabase status`). HTTP is accepted for loopback addresses only.
