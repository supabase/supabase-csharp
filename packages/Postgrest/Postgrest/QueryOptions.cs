using System.Collections.Generic;
using Supabase.Core.Attributes;
using Supabase.Postgrest.Extensions;
#pragma warning disable CS1591
namespace Supabase.Postgrest;


/// <summary>
/// The preferences of a write: what it returns, whether it counts the affected rows, and how an insert resolves
/// conflicts and fields that rows leave out. Sent in the <c>Prefer</c> header.
/// </summary>
/// <example>
/// <code><![CDATA[
/// await client.Table<Movie>().Insert(movie, new QueryOptions { Returning = QueryOptions.ReturnType.Minimal });
/// ]]></code>
/// </example>
public class QueryOptions
{
    /// <summary>
    /// What a write returns.
    /// </summary>
    public enum ReturnType
    {
        /// <summary>
        /// Nothing: the response holds no rows.
        /// </summary>
        [MapTo("minimal")]
        Minimal,
        /// <summary>
        /// The written rows.
        /// </summary>
        [MapTo("representation")]
        Representation
    };

    /// <summary>
    /// How Postgres counts the rows a write affects.
    /// </summary>
    public enum CountType
    {
        /// <summary>
        /// No count.
        /// </summary>
        [MapTo("none")]
        None,
        /// <summary>
        /// Counts the rows exactly, with <c>COUNT(*)</c>.
        /// </summary>
        [MapTo("exact")]
        Exact,
        /// <summary>
        /// Uses the row count the Postgres planner estimates.
        /// </summary>
        [MapTo("planned")]
        Planned,
        /// <summary>
        /// Counts exactly up to the server's <c>db-max-rows</c>, and uses the planner's estimate beyond it.
        /// </summary>
        [MapTo("estimated")]
        Estimated
    };

    /// <summary>
    /// What an upsert does with a row that conflicts with an existing one.
    /// </summary>
    public enum DuplicateResolutionType
    {
        /// <summary>
        /// Updates the existing row with the new values.
        /// </summary>
        [MapTo("merge-duplicates")]
        MergeDuplicates,
        /// <summary>
        /// Keeps the existing row and skips the new one.
        /// </summary>
        [MapTo("ignore-duplicates")]
        IgnoreDuplicates
    }

    /// <summary>
    /// What a bulk insert or upsert writes for a field that some rows leave out.
    /// </summary>
    public enum MissingFieldType
    {
        /// <summary>
        /// SQL <c>NULL</c>.
        /// </summary>
        [MapTo("null")]
        Null,
        /// <summary>
        /// The column's database default.
        /// </summary>
        [MapTo("default")]
        ColumnDefault
    }

    /// <summary>
    /// What the write returns. Defaults to <see cref="ReturnType.Representation"/>, the written rows; set it to
    /// <see cref="ReturnType.Minimal"/> when they are not needed.
    /// </summary>
    [ImplementedCapability("database.mutate.select_after_mutation", "Mutations return the affected rows by default (QueryOptions.Returning = Representation).")]
    public ReturnType Returning { get; set; } = ReturnType.Representation;

    /// <summary>
    /// What an upsert does with a row that conflicts with an existing one. Defaults to
    /// <see cref="DuplicateResolutionType.MergeDuplicates"/>, which updates it.
    /// </summary>
    public DuplicateResolutionType DuplicateResolution { get; set; } = DuplicateResolutionType.MergeDuplicates;

    /// <summary>
    /// How Postgres counts the affected rows, read back from <see cref="Responses.ModeledResponse{T}.Count"/>.
    /// Defaults to <see cref="CountType.None"/>.
    /// </summary>
    [ImplementedCapability("database.mutate.count", "Applied to Insert/Upsert/Update/Delete; the count is read back from ModeledResponse.Count.")]
    public CountType Count { get; set; } = CountType.None;

    /// <summary>
    /// What a bulk insert or upsert writes for a field that some rows omit: SQL NULL (default), or the column's
    /// database DEFAULT with <see cref="MissingFieldType.ColumnDefault"/>. An explicitly supplied null stays null.
    /// Only affects bulk writes, which name the union of the rows' fields in the columns parameter.
    /// </summary>
    /// <example>
    /// <code><![CDATA[
    /// await table.Insert(rows, new QueryOptions { MissingFields = QueryOptions.MissingFieldType.ColumnDefault });
    /// ]]></code>
    /// </example>
    [ImplementedCapability("database.mutate.missing_defaults", "Applied to bulk Insert/Upsert; sends Prefer: missing=default.")]
    public MissingFieldType MissingFields { get; set; } = MissingFieldType.Null;

    /// <summary>
    /// Whether an insert resolves conflicts with existing rows as <see cref="DuplicateResolution"/> says, instead of
    /// failing. <c>Upsert</c> sets it.
    /// </summary>
    public bool Upsert { get; set; }

    /// <summary>
    /// The column, or comma-separated columns, an upsert resolves conflicts on, instead of the primary key. They need
    /// a UNIQUE constraint.
    /// </summary>
    public string? OnConflict { get; set; }

    internal QueryOptions Clone() => (QueryOptions) this.MemberwiseClone();

    /// <summary>
    /// Builds the request headers these options stand for: the <c>Prefer</c> header, and <c>Accept</c> when
    /// nothing is returned.
    /// </summary>
    /// <returns>The headers, keyed by name.</returns>
    public Dictionary<string, string> ToHeaders()
    {
        var headers = new Dictionary<string, string>();
        var prefersHeaders = new List<string>();

        if (this.Upsert)
        {
            var resolverAttr = this.DuplicateResolution.GetAttribute<MapToAttribute>();
            prefersHeaders.Add($"resolution={resolverAttr?.Mapping}");
        }

        var returnAttr = this.Returning.GetAttribute<MapToAttribute>();
        if (returnAttr != null)
        {
            prefersHeaders.Add($"return={returnAttr.Mapping}");
        }

        var countAttr = this.Count.GetAttribute<MapToAttribute>();
        if (this.Count != CountType.None && countAttr != null)
        {
            prefersHeaders.Add($"count={countAttr.Mapping}");
        }

        if (this.MissingFields == MissingFieldType.ColumnDefault)
        {
            prefersHeaders.Add($"missing={this.MissingFields.GetAttribute<MapToAttribute>()?.Mapping}");
        }

        headers.Add("Prefer", string.Join(",", prefersHeaders.ToArray()));

        if (this.Returning == ReturnType.Minimal)
        {
            headers.Add("Accept", "*/*");
        }

        return headers;
    }
}
