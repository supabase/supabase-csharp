# Supabase.Typegen

[![NuGet](https://img.shields.io/nuget/vpre/Supabase.Typegen)](https://www.nuget.org/packages/Supabase.Typegen/)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](../../LICENSE)

`supabase-typegen` turns the database schema that `supabase gen types` describes into C# types for
[`Supabase.Postgrest`](../Postgrest/README.md): queries, inserts and updates are then checked by the compiler.

## Installation

Install it as a local tool of the project that receives the types, so the project pins its version. Use the version
of the project's `Supabase.Postgrest`; the tool says so on standard error when they differ.

```sh
dotnet new tool-manifest
dotnet tool install Supabase.Typegen
```

## Usage

Run it from the project's directory. Until the Supabase CLI registers `--lang csharp`, pipe its `json` output into the
tool (the `json` language needs Supabase CLI 3.6 or newer):

```sh
supabase gen types --lang json --local --schema public | dotnet tool run supabase-typegen > Database.g.cs
```

| Option | Default |
| --- | --- |
| `--namespace <namespace>` | `<RootNamespace>.Database`, read from the one `.csproj` in the current directory |

Exit codes: `0` generated, `64` usage error (no namespace to use), `65` the document is malformed or of another version.
Notes go to standard error, the code to standard output.

## What it generates

| Database | C# |
| --- | --- |
| A table, view or materialized view | A `BaseModel` row class with `[Table]`, `[PrimaryKey]` and `[Column]` properties, queried with `client.Table<Books>()` |
| A table, or a view that accepts inserts | `BooksInsert : IPostgrestInsert<Books>`, for `InsertAsync`, `InsertManyAsync`, `UpsertAsync` and `UpsertManyAsync` |
| A table, or a view that accepts updates | `BooksUpdate : IPostgrestUpdate<Books>`, for `UpdateAsync` |
| A foreign key between two tables of one schema | A `[Reference]` property on both rows, read with `GetAsync(book => new { book.Title, book.Authors!.Name })` |
| An enum | A C# enum, with an `Unknown` member that a label added later reads as |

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
- Computed fields, computed relationships and functions are not generated yet.

`timestamp` and `date` columns are `DateTime`, `timestamptz` is `DateTimeOffset`, `time` is `TimeSpan`, `json` and
`jsonb` are `JsonElement`, `int4range` is `IntRange`, arrays are `IReadOnlyList<T>`.
