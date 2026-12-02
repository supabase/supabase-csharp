using System;

namespace Supabase.Postgrest.Attributes;

/// <summary>
/// Maps a model to a Postgres table or view, optionally in a schema of its own.
/// </summary>
/// <example>
/// <code><![CDATA[
/// [Table("stock", Schema = "inventory")]
/// public class Stock : BaseModel
/// {
///     [PrimaryKey("id")]
///     public int Id { get; set; }
/// }
/// ]]></code>
/// </example>
[AttributeUsage(AttributeTargets.Class)]
public class TableAttribute : Attribute
{
    /// <summary>
    /// The name of the table or view.
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// The schema the table or view lives in, which every request on the table targets. A client returned by
    /// <see cref="Interfaces.IPostgrestClient.WithSchema"/> targets its own schema instead; when this is null or
    /// empty, requests target <see cref="ClientOptions.Schema"/>. The schema must be one the API exposes.
    /// </summary>
    public string? Schema { get; init; }

    /// <summary>
    /// Maps the model to <paramref name="tableName"/>.
    /// </summary>
    /// <param name="tableName">The name of the table or view.</param>
    public TableAttribute(string tableName) => this.Name = tableName;
}
