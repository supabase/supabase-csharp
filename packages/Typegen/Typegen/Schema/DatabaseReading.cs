using Supabase.Typegen.Metadata;

namespace Supabase.Typegen.Schema;

internal static class DatabaseReading
{
    private const string AlwaysGenerated = "ALWAYS";

    internal static Database From(GeneratorMetadata metadata, ICollection<string> notes)
    {
        var relations = RelationsOf(metadata);
        var functions = FunctionReading.From(metadata, relations, notes);
        return new Database(relations, EnumsOf(metadata, relations, functions), LinksOf(metadata, relations, notes), functions);
    }

    private static List<Relation> RelationsOf(GeneratorMetadata metadata)
    {
        var primaryKeys = metadata.PrimaryKeys.Select(key => (key.TableId, key.Name)).ToHashSet();
        var columns = metadata.Columns.ToLookup(column => column.TableId);

        Relation RelationOf(MetadataRelation relation, RelationKind kind) =>
            new(relation.Id, relation.Schema, relation.Name, kind,
                columns[relation.Id].OrderBy(column => column.OrdinalPosition)
                    .Select(column => ColumnOf(column, primaryKeys.Contains((relation.Id, column.Name)))).ToList(),
                IsInsertable(relation, kind), IsUpdatable(relation, kind));

        return metadata.Tables.Select(table => RelationOf(table, RelationKind.Table))
            .Concat(metadata.Views.Select(view => RelationOf(view, RelationKind.View)))
            .Concat(metadata.MaterializedViews.Select(view => RelationOf(view, RelationKind.MaterializedView)))
            .OrderBy(relation => relation.Schema, StringComparer.Ordinal)
            .ThenBy(relation => relation.Name, StringComparer.Ordinal)
            .ToList();
    }

    private static Column ColumnOf(MetadataColumn column, bool isPrimaryKey) =>
        new(column.Name, TypeOf(column), column.IsNullable, isPrimaryKey,
            column.DefaultValue != null || column.IsIdentity,
            column.IsGenerated || column.IdentityGeneration == AlwaysGenerated,
            column.IsUpdatable);

    private static PostgresType TypeOf(MetadataColumn column) => TypeOf(column.TypeSchema, column.Format);

    internal static PostgresType TypeOf(string schema, string format) =>
        format.StartsWith('_')
            ? new PostgresType(schema, format[1..], true)
            : new PostgresType(schema, format, false);

    private static bool IsInsertable(MetadataRelation relation, RelationKind kind) =>
        kind switch
        {
            RelationKind.Table => true,
            RelationKind.View => relation.IsInsertEnabled ?? relation.IsUpdatable ?? false,
            _ => false
        };

    private static bool IsUpdatable(MetadataRelation relation, RelationKind kind) =>
        kind switch
        {
            RelationKind.Table => true,
            RelationKind.View => relation.IsUpdateEnabled ?? relation.IsUpdatable ?? false,
            _ => false
        };

    private static List<PostgresEnum> EnumsOf(GeneratorMetadata metadata, IReadOnlyList<Relation> relations,
        IReadOnlyList<DatabaseFunction> functions)
    {
        var schemas = metadata.Schemas.Select(schema => schema.Name).ToHashSet();
        var used = relations.SelectMany(relation => relation.Columns).Select(column => column.Type)
            .Concat(functions.SelectMany(TypesOf))
            .Select(type => (type.Schema, type.Name)).ToHashSet();
        return metadata.Types
            .Where(type => type.Enums.Count > 0 && (schemas.Contains(type.Schema) || used.Contains((type.Schema, type.Name))))
            .Select(type => new PostgresEnum(type.Schema, type.Name, type.Enums))
            .OrderBy(type => type.Schema, StringComparer.Ordinal)
            .ThenBy(type => type.Name, StringComparer.Ordinal)
            .ToList();
    }

    private static IEnumerable<PostgresType> TypesOf(DatabaseFunction function) =>
        function.Arguments.Select(argument => argument.Type)
            .Concat(function.Result.Rows?.Columns.Select(column => column.Type) ?? Enumerable.Empty<PostgresType>())
            .Concat(function.Result.Type is { } type ? new[] { type } : Enumerable.Empty<PostgresType>());

    private static List<RelationLink> LinksOf(GeneratorMetadata metadata, IReadOnlyList<Relation> relations, ICollection<string> notes)
    {
        var tables = relations.Where(relation => relation.Kind == RelationKind.Table)
            .ToDictionary(relation => (relation.Schema, relation.Name));
        var links = new List<RelationLink>();

        foreach (var relationship in metadata.Relationships
                     .OrderBy(relationship => relationship.Relation, StringComparer.Ordinal)
                     .ThenBy(relationship => relationship.ForeignKeyName, StringComparer.Ordinal))
        {
            if (!tables.TryGetValue((relationship.Schema, relationship.Relation), out var referencing) ||
                !tables.TryGetValue((relationship.ReferencedSchema, relationship.ReferencedRelation), out var referenced))
                continue;

            if (Skipped(relationship, notes))
                continue;

            links.Add(new RelationLink(relationship.ForeignKeyName, referencing, relationship.Columns, referenced, relationship.IsOneToOne));
        }

        return links;
    }

    private static bool Skipped(MetadataRelationship relationship, ICollection<string> notes)
    {
        var reason = relationship.Schema != relationship.ReferencedSchema
            ? $"it points into schema {relationship.ReferencedSchema}, and PostgREST embeds within the schema of the request only"
            : relationship.Relation == relationship.ReferencedRelation
                ? "it points at its own table, which PostgREST embeds through a computed relationship only"
                : null;

        if (reason != null)
            notes.Add($"{relationship.Schema}.{relationship.Relation}: foreign key {relationship.ForeignKeyName} gets no relation property: {reason}.");

        return reason != null;
    }
}
