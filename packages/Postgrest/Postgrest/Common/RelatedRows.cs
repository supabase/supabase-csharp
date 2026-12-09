using System;
using System.Collections.Generic;
using System.Linq;
using Supabase.Postgrest.Attributes;

namespace Supabase.Postgrest.Common;

/// <summary>
/// Related rows to nest in the result of a query, following a foreign key that PostgREST discovers: a table,
/// a view or a computed relationship embedded by name, optionally renamed, disambiguated, joined, flattened or
/// nested. It is immutable: every method returns a new instance.
/// </summary>
/// <example>
/// <code><![CDATA[
/// var channels = await client.Table<Channel>()
///     .Select("id,slug")
///     .Embed(RelatedRows.Of("messages")
///         .As("posts")
///         .Joined(ReferenceAttribute.JoinType.Inner)
///         .Select("id", "message")
///         .Embedding(RelatedRows.Of("users").Select("username")))
///     .Get();
/// ]]></code>
/// </example>
public sealed record RelatedRows
{
    private const string AllColumns = "*";

    private RelatedRows(string relationship) => this.Relationship = relationship;

    internal string Relationship { get; }
    internal string? Alias { get; init; }
    internal string? Hint { get; init; }
    internal ReferenceAttribute.JoinType? Join { get; init; }
    internal bool IsSpread { get; init; }
    internal IReadOnlyList<string> Columns { get; init; } = new[] { AllColumns };
    internal IReadOnlyList<RelatedRows> Nested { get; init; } = Array.Empty<RelatedRows>();

    /// <summary>Starts the embedding of the related rows found under a relationship name.</summary>
    /// <param name="relationship">The name of the related table or view, or of a computed relationship.</param>
    /// <returns>The related rows, with every column selected.</returns>
    /// <exception cref="ArgumentException">The relationship is null, empty or whitespace.</exception>
    public static RelatedRows Of(string relationship) =>
        new(Named(relationship, "relationship"));

    /// <summary>Renames the nested property in the result, so the same relationship can be embedded more than once.</summary>
    /// <param name="alias">The name the nested rows are returned under.</param>
    /// <returns>A copy with the alias.</returns>
    /// <exception cref="ArgumentException">The alias is null, empty or whitespace.</exception>
    public RelatedRows As(string alias) => this with { Alias = Named(alias, "alias") };

    /// <summary>Names the foreign key constraint or column that disambiguates the relationship.</summary>
    /// <param name="hint">The constraint or column name.</param>
    /// <returns>A copy with the hint.</returns>
    /// <exception cref="ArgumentException">The hint is null, empty or whitespace.</exception>
    public RelatedRows Through(string hint) => this with { Hint = Named(hint, "hint") };

    /// <summary>
    /// Makes the join explicit: <see cref="ReferenceAttribute.JoinType.Inner"/> drops the parent rows without a
    /// match, <see cref="ReferenceAttribute.JoinType.Left"/> keeps them.
    /// </summary>
    /// <param name="join">The kind of join.</param>
    /// <returns>A copy with the join.</returns>
    public RelatedRows Joined(ReferenceAttribute.JoinType join) => this with { Join = join };

    /// <summary>Returns the related columns directly on the parent row instead of nested under the relationship.</summary>
    /// <returns>A copy that spreads the related columns.</returns>
    public RelatedRows Spread() => this with { IsSpread = true };

    /// <summary>Chooses the related columns to return; every column is returned when this is not called.</summary>
    /// <param name="columns">The columns to return.</param>
    /// <returns>A copy that selects <paramref name="columns"/>.</returns>
    /// <exception cref="ArgumentException">No column is given.</exception>
    public RelatedRows Select(params string[] columns) =>
        columns is { Length: > 0 }
            ? this with { Columns = columns.ToArray() }
            : throw new ArgumentException("At least one column must be selected.", nameof(columns));

    /// <summary>Embeds related rows of these related rows, to any depth the server allows.</summary>
    /// <param name="nested">The related rows to nest inside these.</param>
    /// <returns>A copy that also embeds <paramref name="nested"/>.</returns>
    /// <exception cref="ArgumentNullException">The nested related rows are null.</exception>
    public RelatedRows Embedding(RelatedRows nested) =>
        this with { Nested = this.Nested.Append(nested ?? throw new ArgumentNullException(nameof(nested))).ToArray() };

    internal static RelatedRows For(ReferenceAttribute reference) =>
        new(string.IsNullOrEmpty(reference.ForeignKey) ? reference.TableName : reference.ForeignKey!)
        {
            Alias = string.IsNullOrEmpty(reference.ForeignKey) ? null : reference.ColumnName ?? string.Empty,
            Join = reference.UseInnerJoin ? ReferenceAttribute.JoinType.Inner : null,
            Columns = reference.Columns.ToArray()
        };

    internal string Render() =>
        $"{(this.IsSpread ? "..." : string.Empty)}{this.AliasPrefix()}{this.Relationship}{this.HintSuffix()}{this.JoinSuffix()}({this.Selection()})";

    private string AliasPrefix() => this.Alias == null ? string.Empty : $"{this.Alias}:";

    private string HintSuffix() => this.Hint == null ? string.Empty : $"!{this.Hint}";

    private string JoinSuffix() =>
        this.Join switch
        {
            ReferenceAttribute.JoinType.Inner => "!inner",
            ReferenceAttribute.JoinType.Left => "!left",
            _ => string.Empty
        };

    private string Selection() =>
        string.Join(",", this.Columns.Concat(this.Nested.Select(related => related.Render())));

    private static string Named(string? value, string what) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException($"The {what} must not be null or empty.", what)
            : value!;
}
