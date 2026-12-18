# Supabase.Typegen

[![NuGet](https://img.shields.io/nuget/vpre/Supabase.Typegen)](https://www.nuget.org/packages/Supabase.Typegen/)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](https://github.com/supabase/supabase-csharp/blob/master/LICENSE)

`supabase-typegen` turns the database schema that `supabase gen types` describes into C# types for
[`Supabase.Postgrest`](https://github.com/supabase/supabase-csharp/blob/master/packages/Postgrest/README.md): queries, inserts and updates are then checked by the compiler.

## Installation

Install it as a local tool of the project that receives the types, at the version of the project's
`Supabase.Postgrest`:

```sh
dotnet new tool-manifest
dotnet tool install Supabase.Typegen --version <Supabase.Postgrest version>
```

## Usage

Run the Supabase CLI (3.7 or newer) from the project's directory. It runs the tool with the schema of your database:

```sh
supabase gen types --lang csharp --local --schema public > Database.g.cs
```

```csharp
var books = await client.CallFunction(DatabaseFunctions.SearchBooks(query: "dune")).Limit(10).Get();
long? count = await client.CallFunctionAsync(DatabaseFunctions.CountBooks(authorId: 2));
```

| Option | Default |
| --- | --- |
| `--csharp-namespace <namespace>` | `<RootNamespace>.Database`, read from the one `.csproj` in the current directory |

The CLI does not show the tool's notes, such as a warning that its version differs from the project's
`Supabase.Postgrest`, or the functions it skipped and why. To see them, pipe the CLI's `json` output into the tool, which takes `--namespace`:

```sh
supabase gen types --lang json --local --schema public | dotnet tool run supabase-typegen > Database.g.cs
```

The tool writes the code to standard output and its notes to standard error. Exit codes: `0` generated, `64` usage error
(no namespace to use), `65` the document is malformed or of another version.

## What it generates

| Database | C# |
| --- | --- |
| A table, view or materialized view | A `BaseModel` row class with `[Table]`, `[PrimaryKey]` and `[Column]` properties, queried with `client.Table<Books>()` |
| A table, or a view that accepts inserts | `BooksInsert : IPostgrestInsert<Books>`, for `InsertAsync`, `InsertManyAsync`, `UpsertAsync` and `UpsertManyAsync` |
| A table, or a view that accepts updates | `BooksUpdate : IPostgrestUpdate<Books>`, for `UpdateAsync` |
| A foreign key between two tables of one schema | A `[Reference]` property on both rows, read with `GetAsync(book => new { book.Title, book.Authors!.Name })` |
| An enum | A C# enum, with an `Unknown` member that a label added later reads as |
| A function | A `<Function>Function` record per overload and a method on `<Schema>Functions` (`DatabaseFunctions` for `public`) that builds it: rows go to `client.CallFunction(...)`, a value or a set of values to `CallFunctionAsync(...)`, `void` to `ExecuteFunctionAsync(...)` |

- The insert record takes a constructor parameter for each column of a table that is `NOT NULL` without a default.
  Every other column is an `init` property: a column left out takes its default, and `null` writes SQL `NULL`.
  Generated and `GENERATED ALWAYS` identity columns are left out of both records.
- In both records, a `date`, `time`, `timestamp` or `timestamptz` column is a `ServerTimeOr<T>`: assign a time, or
  `ServerTime.Now` to write the database server's time (sent as `"now"`). The row class keeps the plain type.
- Objects of `public` are named after themselves (`books` becomes `Books`); objects of another schema carry it as a
  prefix (`inventory.books` becomes `InventoryBooks`) and their row class targets that schema.
- When two foreign keys join the same tables, each relation property is named after its columns:
  `AuthorsByEditorId`.
- A foreign key into another schema and one that points at its own table get no property, with a note.
- A type with no C# counterpart is read as `JsonElement`, with a note.
- A `RETURNS TABLE` function gets a `<Function>Row` class for its rows. A defaulted argument is optional and left out
  when `null`, so the function's default applies. Overloads that would take the same C# parameters get a numbered
  method, with a note.
- A function gets no call, with a note, when PostgREST cannot resolve the overload, when it takes a row or its whole
  body as one unnamed json parameter, and when it returns a single row or rows of a relation the file does not declare.
- Computed fields and computed relationships are not generated yet.

`timestamp` and `date` columns are `DateTime`, `timestamptz` is `DateTimeOffset`, `time` is `TimeSpan`, `json` and
`jsonb` are `JsonElement`, `int4range` is `IntRange`, arrays are `IReadOnlyList<T>`.
