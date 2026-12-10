using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Text.Json.Serialization;
using Supabase.Postgrest.Exceptions;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.Linq;
using static Supabase.Postgrest.Constants;

namespace Supabase.Postgrest;

/// <summary>
/// A filter on a column chosen by a property of the model, for <c>And</c>, <c>Or</c> and <c>Not</c>.
/// </summary>
/// <typeparam name="TModel">The model whose property names the column.</typeparam>
/// <typeparam name="TCriterion">The type of the value to compare with.</typeparam>
public class QueryFilter<TModel, TCriterion> : IPostgrestQueryFilter
{
    /// <inheritdoc />
    public object? Criteria { get; }

    /// <inheritdoc />
    public Operator Op { get; }

    /// <inheritdoc />
    public string? Property { get; }

    /// <summary>
    /// Creates a filter on the column <paramref name="predicate"/> returns.
    /// </summary>
    /// <param name="predicate">Returns the model property of the column, such as <c>x => x.Name</c>.</param>
    /// <param name="op">The operator to apply.</param>
    /// <param name="criterion">The value to compare with.</param>
    /// <exception cref="ArgumentException"><paramref name="predicate"/> returns no column of the model, or more than one.</exception>
    /// <exception cref="PostgrestException">The criterion does not suit <paramref name="op"/>.</exception>
    public QueryFilter(Expression<Func<TModel, object>> predicate, Operator op, TCriterion? criterion)
    {
        var visitor = new SelectExpressionVisitor();
        visitor.Visit(predicate);

        if (visitor.Columns.Count == 0)
            throw new ArgumentException("Expected predicate to return a reference to a Model column.");

        if (visitor.Columns.Count > 1)
            throw new ArgumentException("Only one column should be returned from the predicate.");

        var filter = new QueryFilter(visitor.Columns.First(), op, criterion);

        this.Criteria = filter.Criteria;
        this.Op = filter.Op;
        this.Property = filter.Property;
    }
}

/// <summary>
/// A filter on a column, or a group of filters, for <c>And</c>, <c>Or</c> and <c>Not</c>.
/// </summary>
/// <example>
/// <code><![CDATA[
/// var users = await client.Table<User>()
///     .Or(new List<IPostgrestQueryFilter>
///     {
///         new QueryFilter("status", Operator.Equals, "ONLINE"),
///         new QueryFilter("catchphrase", Operator.FTS, new FullTextSearchConfig("cat", "english"))
///     })
///     .Get();
/// ]]></code>
/// </example>
public class QueryFilter : IPostgrestQueryFilter
{
    /// <summary>
    /// The text sent for a null criterion.
    /// </summary>
    public const string NullVal = "null";

    /// <inheritdoc />
    public string? Property { get; private set; }

    /// <inheritdoc />
    public Operator Op { get; private set; }

    /// <inheritdoc />
    public object? Criteria { get; private set; }

    /// <summary>
    /// Creates a filter that compares a column with a value or a list of values.
    /// </summary>
    /// <param name="property">The column name.</param>
    /// <param name="op">A comparison, pattern or list operator, such as <c>Equals</c>, <c>ILike</c> or <c>In</c>.</param>
    /// <param name="criteria">
    /// The value to compare with; a list or a dictionary for a list operator such as <c>In</c>. <c>Contains</c>,
    /// <c>ContainedIn</c> and <c>Overlap</c> also take a string, sent as is: a literal of the column's type, such as
    /// <c>"[2024-01-01 09:00, 2024-01-01 10:00)"</c> for a <c>tsrange</c> or <c>"&lt;(0,0),2&gt;"</c> for a <c>circle</c>.
    /// </param>
    /// <exception cref="PostgrestException">
    /// <paramref name="op"/> is a list operator and <paramref name="criteria"/> is neither a list nor a dictionary (nor a
    /// string or an <see cref="IntRange"/> for <c>Contains</c>, <c>ContainedIn</c> and <c>Overlap</c>), <paramref name="op"/>
    /// is a range operator and <paramref name="criteria"/> is not an <see cref="IntRange"/>, or <paramref name="op"/> is a full
    /// text search operator or <c>Or</c>, which take another constructor.
    /// </exception>
    public QueryFilter(string property, Operator op, object? criteria)
    {
        if (criteria is DateTime dateTime)
            criteria = dateTime.ToString("o", CultureInfo.InvariantCulture);
        if (criteria is DateTimeOffset dateTimeOffset)
            criteria = dateTimeOffset.ToString("o", CultureInfo.InvariantCulture);

        switch (op)
        {
            case Operator.And:
            case Operator.Equals:
            case Operator.GreaterThan:
            case Operator.GreaterThanOrEqual:
            case Operator.LessThan:
            case Operator.LessThanOrEqual:
            case Operator.NotEqual:
            case Operator.Is:
            case Operator.Not:
            case Operator.Like:
            case Operator.ILike:
            case Operator.RegexMatch:
            case Operator.RegexIMatch:
            case Operator.IsDistinct:
                this.Retain(property, op, criteria);
                break;
            case Operator.Contains or Operator.ContainedIn or Operator.Overlap when criteria is IntRange:
                this.Retain(property, op, criteria);
                break;
            case Operator.StrictlyLeft:
            case Operator.StrictlyRight:
            case Operator.NotRightOf:
            case Operator.NotLeftOf:
            case Operator.Adjacent:
                if (criteria is not IntRange)
                    throw new PostgrestException("Range filters such as Adjacent take an IntRange as criteria.")
                    { Reason = FailureHint.Reason.InvalidArgument };
                this.Retain(property, op, criteria);
                break;
            case Operator.Contains:
            case Operator.ContainedIn:
            case Operator.Overlap:
                if (criteria is not (IList or IDictionary or string))
                    throw new PostgrestException(
                            "List, Dictionary or string must be supplied as criteria with containment and overlap filters.")
                    { Reason = FailureHint.Reason.InvalidArgument };
                this.Retain(property, op, criteria);
                break;
            case Operator.In:
            case Operator.LikeAny:
            case Operator.LikeAll:
            case Operator.ILikeAny:
            case Operator.ILikeAll:
                if (criteria is not (IList or IDictionary))
                    throw new PostgrestException(
                            "List or Dictionary must be used supplied as criteria with filters that accept an array of arguments.")
                    { Reason = FailureHint.Reason.InvalidArgument };
                this.Retain(property, op, criteria);
                break;
            default:
                throw new PostgrestException("Advanced filters require a constructor with more specific arguments")
                { Reason = FailureHint.Reason.InvalidArgument };
        }
    }

    private void Retain(string property, Operator op, object? criteria)
    {
        this.Property = property;
        this.Op = op;
        this.Criteria = criteria;
    }

    /// <summary>
    /// Creates a full text search filter.
    /// </summary>
    /// <param name="property">The column name.</param>
    /// <param name="op"><c>FTS</c>, <c>PLFTS</c>, <c>PHFTS</c> or <c>WFTS</c>.</param>
    /// <param name="fullTextSearchConfig">The query text and its configuration.</param>
    /// <exception cref="PostgrestException"><paramref name="op"/> is not a full text search operator.</exception>
    public QueryFilter(string property, Operator op, FullTextSearchConfig fullTextSearchConfig)
    {
        switch (op)
        {
            case Operator.FTS:
            case Operator.PHFTS:
            case Operator.PLFTS:
            case Operator.WFTS:
                this.Property = property;
                this.Op = op;
                this.Criteria = fullTextSearchConfig;
                break;
            default:
                throw new PostgrestException("Constructor must be called with a full text search operator")
                { Reason = FailureHint.Reason.InvalidArgument };
        }
    }

    /// <summary>
    /// Creates a filter that compares a range column with a range.
    /// </summary>
    /// <param name="property">The column name.</param>
    /// <param name="op"><c>Overlap</c>, <c>Contains</c>, <c>ContainedIn</c>, <c>StrictlyLeft</c>, <c>StrictlyRight</c>, <c>NotRightOf</c>, <c>NotLeftOf</c> or <c>Adjacent</c>.</param>
    /// <param name="range">The range to compare with.</param>
    /// <exception cref="PostgrestException"><paramref name="op"/> does not take a range.</exception>
    public QueryFilter(string property, Operator op, IntRange range)
    {
        switch (op)
        {
            case Operator.Overlap:
            case Operator.Contains:
            case Operator.ContainedIn:
            case Operator.StrictlyLeft:
            case Operator.StrictlyRight:
            case Operator.NotRightOf:
            case Operator.NotLeftOf:
            case Operator.Adjacent:
                this.Property = property;
                this.Op = op;
                this.Criteria = range;
                break;
            default:
                throw new PostgrestException("Constructor must be called with a filter that accepts a range")
                {
                    Reason = FailureHint.Reason.InvalidArgument
                };
        }
    }

    /// <summary>
    /// Creates a group that matches the rows matching all (<c>And</c>) or any (<c>Or</c>) of <paramref name="filters"/>.
    /// </summary>
    /// <param name="op"><c>And</c> or <c>Or</c>.</param>
    /// <param name="filters">The filters of the group.</param>
    /// <exception cref="PostgrestException"><paramref name="op"/> is neither <c>And</c> nor <c>Or</c>.</exception>
    public QueryFilter(Operator op, List<IPostgrestQueryFilter> filters)
    {
        switch (op)
        {
            case Operator.Or:
            case Operator.And:
                this.Op = op;
                this.Criteria = filters;
                break;
            default:
                throw new PostgrestException("Constructor can only be used with `or` or `and` filters")
                { Reason = FailureHint.Reason.InvalidArgument };
        }
    }

    /// <summary>
    /// Creates a filter that matches the rows <paramref name="filter"/> does not match.
    /// </summary>
    /// <param name="op"><c>Not</c>.</param>
    /// <param name="filter">The filter to negate.</param>
    /// <exception cref="PostgrestException"><paramref name="op"/> is not <c>Not</c>.</exception>
    public QueryFilter(Operator op, IPostgrestQueryFilter filter)
    {
        switch (op)
        {
            case Operator.Not:
                this.Op = op;
                this.Criteria = filter;
                break;
            default:
                throw new PostgrestException("Constructor can only be used with `not` filter")
                { Reason = FailureHint.Reason.InvalidArgument };
        }
    }
}

/// <summary>
/// The criterion of a full text search filter: the query text and the text search configuration.
/// See <see href="https://postgrest.org/en/stable/references/api/tables_views.html#full-text-search"/>.
/// </summary>
public class FullTextSearchConfig
{
    /// <summary>
    /// The text to search for, in the syntax the operator expects.
    /// </summary>
    [JsonPropertyName("queryText")]
    public string QueryText { get; private set; }

    /// <summary>
    /// The text search configuration, such as <c>english</c>. Defaults to <c>english</c>.
    /// </summary>
    [JsonPropertyName("config")]
    public string Config { get; private set; } = "english";

    /// <summary>
    /// Creates a full text search criterion.
    /// </summary>
    /// <param name="queryText">The text to search for.</param>
    /// <param name="config">The text search configuration, or null or empty for <c>english</c>.</param>
    public FullTextSearchConfig(string queryText, string? config)
    {
        this.QueryText = queryText;

        if (!string.IsNullOrEmpty(config))
            this.Config = config!;
    }
}
