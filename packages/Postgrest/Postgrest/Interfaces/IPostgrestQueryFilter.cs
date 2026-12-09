#pragma warning disable CS1591
namespace Supabase.Postgrest.Interfaces;

/// <summary>
/// A filter on a query: a column, an operator and the value to compare with, or a group of filters.
/// <see cref="QueryFilter"/> builds one.
/// </summary>
public interface IPostgrestQueryFilter
{
    /// <summary>
    /// The value to compare with: a scalar, a list, a dictionary, a <see cref="FullTextSearchConfig"/>, an
    /// <see cref="IntRange"/>, the filters of an <c>And</c> or <c>Or</c> group, or the filter a <c>Not</c> negates.
    /// </summary>
    object? Criteria { get; }
    /// <summary>
    /// The operator of the filter.
    /// </summary>
    Constants.Operator Op { get; }
    /// <summary>
    /// The column the filter applies to, or null for an <c>And</c>, <c>Or</c> or <c>Not</c> group.
    /// </summary>
    string? Property { get; }
}
