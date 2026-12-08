using System.Text.Json.Serialization;

namespace Supabase.Typegen.Metadata;

internal sealed record GeneratorMetadata(
    [property: JsonRequired] int Version,
    [property: JsonRequired] IReadOnlyList<MetadataSchema> Schemas,
    [property: JsonRequired] IReadOnlyList<MetadataRelation> Tables,
    [property: JsonRequired] IReadOnlyList<MetadataRelation> Views,
    [property: JsonRequired, JsonPropertyName("materializedViews")] IReadOnlyList<MetadataRelation> MaterializedViews,
    [property: JsonRequired] IReadOnlyList<MetadataColumn> Columns,
    [property: JsonRequired, JsonPropertyName("primaryKeys")] IReadOnlyList<MetadataPrimaryKey> PrimaryKeys,
    [property: JsonRequired] IReadOnlyList<MetadataRelationship> Relationships,
    [property: JsonRequired] IReadOnlyList<MetadataType> Types,
    [property: JsonPropertyName("rpcFunctions")] IReadOnlyList<MetadataRpcFunction>? RpcFunctions = null);

internal sealed record MetadataSchema([property: JsonRequired] string Name);

internal sealed record MetadataRelation(
    [property: JsonRequired] long Id,
    [property: JsonRequired] string Schema,
    [property: JsonRequired] string Name,
    bool? IsUpdatable = null,
    bool? IsInsertEnabled = null,
    bool? IsUpdateEnabled = null);

internal sealed record MetadataColumn(
    [property: JsonRequired] long TableId,
    [property: JsonRequired] int OrdinalPosition,
    [property: JsonRequired] string Name,
    [property: JsonRequired] string Format,
    [property: JsonRequired] string TypeSchema,
    [property: JsonRequired] bool IsNullable,
    [property: JsonRequired] bool IsIdentity,
    [property: JsonRequired] bool IsGenerated,
    [property: JsonRequired] bool IsUpdatable,
    string? IdentityGeneration = null,
    object? DefaultValue = null);

internal sealed record MetadataPrimaryKey([property: JsonRequired] long TableId, [property: JsonRequired] string Name);

internal sealed record MetadataRelationship(
    [property: JsonRequired] string ForeignKeyName,
    [property: JsonRequired] string Schema,
    [property: JsonRequired] string Relation,
    [property: JsonRequired] IReadOnlyList<string> Columns,
    [property: JsonRequired] bool IsOneToOne,
    [property: JsonRequired] string ReferencedSchema,
    [property: JsonRequired] string ReferencedRelation);

internal sealed record MetadataType(
    [property: JsonRequired] string Schema,
    [property: JsonRequired] string Name,
    [property: JsonRequired] IReadOnlyList<string> Enums);

internal sealed record MetadataRpcFunction(
    [property: JsonRequired] string Schema,
    [property: JsonRequired] string Name,
    [property: JsonRequired] IReadOnlyList<MetadataOverload> Overloads);

internal sealed record MetadataOverload(
    [property: JsonRequired] IReadOnlyList<MetadataArgument> Args,
    [property: JsonRequired] MetadataReturns Returns,
    [property: JsonRequired] bool IsSetReturning,
    string? Error = null,
    MetadataSetofOptions? SetofOptions = null);

internal sealed record MetadataArgument(
    [property: JsonRequired] string Name,
    [property: JsonRequired] string Format,
    [property: JsonRequired] string TypeSchema,
    [property: JsonRequired] bool HasDefault,
    long? RelationId = null);

internal sealed record MetadataReturns(
    [property: JsonRequired] string Format,
    [property: JsonRequired] string TypeSchema,
    long? RelationId = null,
    IReadOnlyList<MetadataReturnColumn>? Columns = null);

internal sealed record MetadataReturnColumn(
    [property: JsonRequired] string Name,
    [property: JsonRequired] string Format,
    [property: JsonRequired] string TypeSchema,
    bool? IsNullable = null);

internal sealed record MetadataSetofOptions([property: JsonRequired] string To);
