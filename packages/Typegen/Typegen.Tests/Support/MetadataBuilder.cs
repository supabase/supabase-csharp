using System.Text.Json;
using System.Text.Json.Nodes;

namespace Typegen.Tests.Support;

/// <summary>A column of a relation in a GeneratorMetadata document built by a test.</summary>
internal sealed record ColumnSpec(
    string Name,
    string Format,
    bool Nullable = false,
    string TypeSchema = "pg_catalog",
    string? Default = null,
    bool Identity = false,
    string? IdentityGeneration = null,
    bool Generated = false,
    bool Updatable = true,
    bool PrimaryKey = false);

/// <summary>A parameter of a function overload in a GeneratorMetadata document built by a test.</summary>
internal sealed record ArgumentSpec(string Name, string Format, bool HasDefault = false, string TypeSchema = "pg_catalog", string? Row = null);

/// <summary>What a function overload returns in a GeneratorMetadata document built by a test.</summary>
internal sealed record ReturnsSpec(string Format, string TypeSchema = "pg_catalog", string? Relation = null, string? SetOf = null,
    IReadOnlyList<ReturnColumnSpec>? Columns = null);

/// <summary>A column of a <c>RETURNS TABLE</c> result in a GeneratorMetadata document built by a test.</summary>
internal sealed record ReturnColumnSpec(string Name, string Format, bool? Nullable = null, string TypeSchema = "pg_catalog");

/// <summary>Builds the GeneratorMetadata document that <c>supabase gen types --lang json</c> emits, one object at a time.</summary>
internal sealed class MetadataBuilder
{
    private readonly JsonArray schemas = new() { new JsonObject { ["id"] = 1, ["name"] = "public", ["owner"] = "postgres" } };
    private readonly JsonArray tables = new();
    private readonly JsonArray views = new();
    private readonly JsonArray materializedViews = new();
    private readonly JsonArray columns = new();
    private readonly JsonArray primaryKeys = new();
    private readonly JsonArray relationships = new();
    private readonly JsonArray types = new();
    private readonly JsonArray functions = new();
    private readonly Dictionary<string, int> relationIds = new();
    private bool listsFunctions = true;
    private int nextId = 100;
    private int version = 1;

    internal MetadataBuilder Version(int value)
    {
        this.version = value;
        return this;
    }

    internal MetadataBuilder Schema(string name)
    {
        this.schemas.Add(new JsonObject { ["id"] = this.nextId++, ["name"] = name, ["owner"] = "postgres" });
        return this;
    }

    internal MetadataBuilder Table(string name, params ColumnSpec[] specs) => this.Table("public", name, specs);

    internal MetadataBuilder Table(string schema, string name, params ColumnSpec[] specs) =>
        this.Relation(this.tables, new JsonObject { ["schema"] = schema, ["name"] = name, ["rls_enabled"] = false }, specs);

    internal MetadataBuilder View(string name, bool? insertEnabled, bool? updateEnabled, bool? updatable, params ColumnSpec[] specs)
    {
        var view = new JsonObject { ["schema"] = "public", ["name"] = name };
        if (insertEnabled is { } insert)
            view["is_insert_enabled"] = insert;
        if (updateEnabled is { } update)
            view["is_update_enabled"] = update;
        if (updatable is { } any)
            view["is_updatable"] = any;
        return this.Relation(this.views, view, specs);
    }

    internal MetadataBuilder MaterializedView(string name, params ColumnSpec[] specs) =>
        this.Relation(this.materializedViews, new JsonObject { ["schema"] = "public", ["name"] = name, ["is_populated"] = true }, specs);

    internal MetadataBuilder Enum(string schema, string name, params string[] labels)
    {
        this.types.Add(new JsonObject
        {
            ["id"] = this.nextId++, ["name"] = name, ["schema"] = schema, ["format"] = $"{schema}.{name}",
            ["enums"] = new JsonArray(labels.Select(label => (JsonNode) label!).ToArray()), ["attributes"] = new JsonArray()
        });
        return this;
    }

    internal MetadataBuilder ForeignKey(string name, string relation, string[] columnNames, string referenced, bool isOneToOne = false,
        string schema = "public", string referencedSchema = "public")
    {
        this.relationships.Add(new JsonObject
        {
            ["foreign_key_name"] = name, ["schema"] = schema, ["relation"] = relation,
            ["columns"] = new JsonArray(columnNames.Select(column => (JsonNode) column!).ToArray()), ["is_one_to_one"] = isOneToOne,
            ["referenced_schema"] = referencedSchema, ["referenced_relation"] = referenced,
            ["referenced_columns"] = new JsonArray("id")
        });
        return this;
    }

    internal MetadataBuilder WithoutFunctionList()
    {
        this.listsFunctions = false;
        return this;
    }

    internal MetadataBuilder Function(string name, ArgumentSpec[] arguments, ReturnsSpec returns, bool setReturning = false,
        string? error = null, string schema = "public")
    {
        var function = this.functions.OfType<JsonObject>()
            .FirstOrDefault(existing => existing["schema"]!.GetValue<string>() == schema && existing["name"]!.GetValue<string>() == name);
        if (function is null)
        {
            function = new JsonObject { ["schema"] = schema, ["name"] = name, ["overloads"] = new JsonArray() };
            this.functions.Add(function);
        }

        function["overloads"]!.AsArray().Add(new JsonObject
        {
            ["function_id"] = this.nextId++,
            ["args"] = new JsonArray(arguments.Select(argument => (JsonNode) new JsonObject
            {
                ["type_id"] = 1, ["format"] = argument.Format, ["type_schema"] = argument.TypeSchema, ["name"] = argument.Name,
                ["mode"] = "in", ["has_default"] = argument.HasDefault,
                ["relation_id"] = argument.Row is null ? null : this.relationIds[argument.Row]
            }).ToArray()),
            ["returns"] = new JsonObject
            {
                ["type_id"] = 1, ["format"] = returns.Format, ["type_schema"] = returns.TypeSchema,
                ["relation_id"] = returns.Relation is null ? null : this.relationIds.GetValueOrDefault(returns.Relation, 9999),
                ["columns"] = returns.Columns is null ? null : new JsonArray(returns.Columns.Select(column => (JsonNode) ColumnOf(column)).ToArray())
            },
            ["is_set_returning"] = setReturning,
            ["rows_estimate"] = null,
            ["setof_options"] = returns.SetOf is null ? null : new JsonObject { ["from"] = "*", ["to"] = returns.SetOf, ["is_one_to_one"] = false, ["is_setof_return"] = setReturning },
            ["computed_field_of"] = null,
            ["error"] = error
        });
        return this;
    }

    internal string Json() =>
        new JsonObject
        {
            ["version"] = this.version,
            ["schemas"] = this.schemas.DeepClone(),
            ["tables"] = this.tables.DeepClone(),
            ["foreignTables"] = new JsonArray(),
            ["views"] = this.views.DeepClone(),
            ["materializedViews"] = this.materializedViews.DeepClone(),
            ["columns"] = this.columns.DeepClone(),
            ["primaryKeys"] = this.primaryKeys.DeepClone(),
            ["relationships"] = this.relationships.DeepClone(),
            ["functions"] = new JsonArray(),
            ["types"] = this.types.DeepClone(),
            ["rpcFunctions"] = this.listsFunctions ? this.functions.DeepClone() : null
        }.ToJsonString(new JsonSerializerOptions { WriteIndented = true });

    private MetadataBuilder Relation(JsonArray kind, JsonObject relation, IReadOnlyList<ColumnSpec> specs)
    {
        var id = this.nextId++;
        relation["id"] = id;
        this.relationIds[relation["name"]!.GetValue<string>()] = id;
        relation["comment"] = null;
        kind.Add(relation);
        for (var index = 0; index < specs.Count; index++)
            this.AddColumn(id, relation["schema"]!.GetValue<string>(), relation["name"]!.GetValue<string>(), index + 1, specs[index]);
        return this;
    }

    private static JsonObject ColumnOf(ReturnColumnSpec column)
    {
        var json = new JsonObject { ["type_id"] = 1, ["format"] = column.Format, ["type_schema"] = column.TypeSchema, ["name"] = column.Name };
        if (column.Nullable is { } nullable)
            json["is_nullable"] = nullable;
        return json;
    }

    private void AddColumn(int tableId, string schema, string table, int position, ColumnSpec spec)
    {
        this.columns.Add(new JsonObject
        {
            ["table_id"] = tableId, ["schema"] = schema, ["table"] = table, ["id"] = $"{tableId}.{position}",
            ["ordinal_position"] = position, ["name"] = spec.Name, ["default_value"] = spec.Default,
            ["data_type"] = spec.Format, ["format"] = spec.Format, ["type_schema"] = spec.TypeSchema,
            ["is_identity"] = spec.Identity, ["identity_generation"] = spec.IdentityGeneration,
            ["is_generated"] = spec.Generated, ["is_nullable"] = spec.Nullable, ["is_updatable"] = spec.Updatable,
            ["is_unique"] = false, ["enums"] = new JsonArray(), ["check"] = null, ["comment"] = null
        });
        if (spec.PrimaryKey)
            this.primaryKeys.Add(new JsonObject { ["table_id"] = tableId, ["schema"] = schema, ["table_name"] = table, ["name"] = spec.Name });
    }
}
