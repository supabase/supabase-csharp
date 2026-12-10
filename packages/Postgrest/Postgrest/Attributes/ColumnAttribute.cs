using System;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
namespace Supabase.Postgrest.Attributes;


/// <summary>
/// Maps a property of a model to a column of its table.
/// </summary>
/// <remarks>
/// Date and time columns map to these property types: <c>timestamp</c>, <c>timestamptz</c> and <c>date</c> to
/// <see cref="DateTime"/> or <see cref="DateTimeOffset"/> (or <c>DateOnly</c> for <c>date</c>); <c>time</c> to
/// <see cref="TimeSpan"/> or <c>TimeOnly</c>; <c>timetz</c> to <see cref="string"/>, such as <c>"12:30:00+05"</c>. A
/// <see cref="DateTime"/> or <see cref="DateTimeOffset"/> is sent as a full timestamp, which <c>time</c> and
/// <c>timetz</c> columns reject.
/// </remarks>
/// <example>
/// <code><![CDATA[
/// class User : BaseModel
/// {
///     [Column("first_name")]
///     public string FirstName { get; set; }
///
///     [Column("created_at", ignoreOnInsert: true, ignoreOnUpdate: true)]
///     public DateTime CreatedAt { get; set; }
/// }
/// ]]></code>
/// </example>
[AttributeUsage(AttributeTargets.Property)]
public class ColumnAttribute : Attribute
{
    /// <summary>
    /// The name of the column in the database.
    /// </summary>
    public string ColumnName { get; }

    /// <summary>
    /// Specifies what should be serialized in the event this column's value is NULL. Defaults to
    /// <see cref="JsonIgnoreCondition.Never"/> (the column is always written, matching the previous
    /// <c>NullValueHandling.Include</c>); use <see cref="JsonIgnoreCondition.WhenWritingNull"/> to omit it.
    /// </summary>
    public JsonIgnoreCondition NullValueHandling { get; set; }

    /// <summary>
    /// Whether inserts and upserts leave the column out, as for a column the database fills in.
    /// </summary>
    public bool IgnoreOnInsert { get; }

    /// <summary>
    /// Whether updates, and upserts, leave the column out.
    /// </summary>
    public bool IgnoreOnUpdate { get; }

    /// <summary>
    /// Maps the property to the column <paramref name="columnName"/>.
    /// </summary>
    /// <param name="columnName">The name of the column in the database. Defaults to the name of the property.</param>
    /// <param name="nullValueHandling">Whether a null value is written; see <see cref="NullValueHandling"/>.</param>
    /// <param name="ignoreOnInsert">Whether inserts and upserts leave the column out.</param>
    /// <param name="ignoreOnUpdate">Whether updates and upserts leave the column out.</param>
    public ColumnAttribute([CallerMemberName] string? columnName = null, JsonIgnoreCondition nullValueHandling = JsonIgnoreCondition.Never, bool ignoreOnInsert = false, bool ignoreOnUpdate = false)
    {
        this.ColumnName = columnName!; // Will either be user specified or given by runtime compiler.
        this.NullValueHandling = nullValueHandling;
        this.IgnoreOnInsert = ignoreOnInsert;
        this.IgnoreOnUpdate = ignoreOnUpdate;
    }
}
