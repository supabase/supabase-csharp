using System;
using System.Runtime.CompilerServices;
#pragma warning disable CS1591

namespace Supabase.Postgrest.Attributes;


/// <summary>
/// Maps a property of a model to a primary key column of its table. A composite key marks several properties.
/// </summary>
/// <example>
/// <code><![CDATA[
/// class User : BaseModel
/// {
///     [PrimaryKey("id")]
///     public string Id { get; set; }
/// }
/// ]]></code>
/// </example>
[AttributeUsage(AttributeTargets.Property)]
public class PrimaryKeyAttribute : Attribute
{
    /// <summary>
    /// The name of the column in the database.
    /// </summary>
    public string ColumnName { get; }

    /// <summary>
    /// Whether inserts and updates send the key. False, the default, leaves it to the database to generate; an
    /// upsert sends it either way.
    /// </summary>
    public bool ShouldInsert { get; }

    /// <summary>
    /// Maps the property to the primary key column <paramref name="columnName"/>.
    /// </summary>
    /// <param name="columnName">The name of the column in the database. Defaults to the name of the property.</param>
    /// <param name="shouldInsert">Whether inserts and updates send the key; leave it false when the database generates it.</param>
    public PrimaryKeyAttribute([CallerMemberName] string? columnName = null, bool shouldInsert = false)
    {
        this.ColumnName = columnName!; // Either given by user or specified by runtime compiler.
        this.ShouldInsert = shouldInsert;
    }
}
