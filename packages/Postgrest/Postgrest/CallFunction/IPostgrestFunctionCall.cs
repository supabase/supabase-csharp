using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Postgrest.Common;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.Models;
using Supabase.Postgrest.Responses;

namespace Supabase.Postgrest.CallFunction;

/// <summary>
/// A call to a database function that returns rows, on which filters and modifiers can be chained before the
/// request is sent. Obtained from <see cref="IPostgrestClient.CallFunction{TModel}(string, object)"/>.
/// </summary>
/// <typeparam name="TModel">The model the rows returned by the function are read into.</typeparam>
/// <example>
/// <code><![CDATA[
/// var users = await client.CallFunction<User>("list_users_by_status", new { wanted_status = "ONLINE" })
///     .Filter("username", Operator.ILike, "s%")
///     .Order("username", Ordering.Ascending)
///     .Limit(10)
///     .Get();
/// ]]></code>
/// </example>
public interface IPostgrestFunctionCall<TModel> where TModel : BaseModel, new()
{
    /// <summary>Keeps the rows where the column satisfies the operator and the criterion.</summary>
    /// <param name="columnName">The column to filter on.</param>
    /// <param name="op">The operator.</param>
    /// <param name="criterion">The value to compare with.</param>
    /// <exception cref="Exceptions.PostgrestException">The criterion is of a type the operator cannot take.</exception>
    IPostgrestFunctionCall<TModel> Filter<TCriterion>(string columnName, Constants.Operator op, TCriterion? criterion);

    /// <summary>Keeps the rows where the model column satisfies the operator and the criterion.</summary>
    /// <param name="predicate">Selects one column of the model.</param>
    /// <param name="op">The operator.</param>
    /// <param name="criterion">The value to compare with.</param>
    /// <exception cref="ArgumentException">The predicate does not select exactly one column.</exception>
    IPostgrestFunctionCall<TModel> Filter<TCriterion>(Expression<Func<TModel, object>> predicate, Constants.Operator op,
        TCriterion? criterion);

    /// <summary>
    /// Keeps the rows that satisfy a raw PostgREST filter, sent as <c>column=op.criterion</c> with the operator and
    /// the criterion exactly as given. The caller writes and sanitizes the PostgREST syntax.
    /// </summary>
    /// <param name="columnName">The column to filter on.</param>
    /// <param name="op">A PostgREST operator, such as <c>in</c>, optionally prefixed with <c>not.</c>.</param>
    /// <param name="criterion">The value in PostgREST syntax.</param>
    IPostgrestFunctionCall<TModel> Filter(string columnName, string op, string criterion);

    /// <summary>Keeps the rows that do not satisfy the filter.</summary>
    /// <param name="filter">The filter to negate.</param>
    /// <exception cref="ArgumentNullException">The filter is null.</exception>
    IPostgrestFunctionCall<TModel> Not(IPostgrestQueryFilter filter);

    /// <summary>Keeps the rows where the column does not satisfy the operator and the criterion.</summary>
    /// <param name="columnName">The column to filter on.</param>
    /// <param name="op">The operator.</param>
    /// <param name="criterion">The value to compare with.</param>
    IPostgrestFunctionCall<TModel> Not<TCriterion>(string columnName, Constants.Operator op, TCriterion? criterion);

    /// <summary>Keeps the rows that satisfy all the filters.</summary>
    /// <param name="filters">The filters of the group.</param>
    IPostgrestFunctionCall<TModel> And(List<IPostgrestQueryFilter> filters);

    /// <summary>Keeps the rows that satisfy at least one of the filters.</summary>
    /// <param name="filters">The filters of the group.</param>
    IPostgrestFunctionCall<TModel> Or(List<IPostgrestQueryFilter> filters);

    /// <summary>Keeps the rows whose columns equal the given values.</summary>
    /// <param name="query">The expected value of each column.</param>
    IPostgrestFunctionCall<TModel> Match(Dictionary<string, string> query);

    /// <summary>Keeps the rows whose primary key equals the model's.</summary>
    /// <param name="model">The model holding the primary key.</param>
    IPostgrestFunctionCall<TModel> Match(TModel model);

    /// <summary>Keeps the rows that satisfy the predicate on the model's columns.</summary>
    /// <param name="predicate">A condition whose left-hand sides are model properties.</param>
    /// <exception cref="ArgumentException">The predicate is always false or cannot be read.</exception>
    IPostgrestFunctionCall<TModel> Where(Expression<Func<TModel, bool>> predicate);

    /// <summary>Selects the columns to return.</summary>
    /// <param name="columnQuery">The columns, in PostgREST select syntax.</param>
    IPostgrestFunctionCall<TModel> Select(string columnQuery);

    /// <summary>Selects the columns to return.</summary>
    /// <param name="predicate">An array of the model properties to return.</param>
    /// <exception cref="ArgumentException">The predicate selects no column.</exception>
    IPostgrestFunctionCall<TModel> Select(Expression<Func<TModel, object[]>> predicate);

    /// <summary>Nests related rows in the result, following a foreign key PostgREST discovers.</summary>
    /// <param name="relatedRows">The related rows to embed.</param>
    /// <exception cref="ArgumentNullException">The related rows are null.</exception>
    /// <remarks>
    /// The same relationship can also be written in the string given to <c>Select</c>, or declared with a
    /// <c>[Reference]</c> attribute on the model; the three produce the same <c>select</c> parameter. Filters on
    /// the nested rows are written with the relationship or alias as a prefix, for example <c>"messages.message"</c>.
    /// </remarks>
    /// <example>
    /// <code><![CDATA[
    /// var channels = await client.Table<Channel>()
    ///     .Select("id,slug")
    ///     .Embed(RelatedRows.Of("messages").Select("id", "message"))
    ///     .Get();
    /// ]]></code>
    /// </example>
    IPostgrestFunctionCall<TModel> Embed(RelatedRows relatedRows);

    /// <summary>Orders the rows by a column, with nulls first.</summary>
    /// <param name="column">The column to order by.</param>
    /// <param name="ordering">The direction.</param>
    IPostgrestFunctionCall<TModel> Order(string column, Constants.Ordering ordering);

    /// <summary>Orders the rows by a column.</summary>
    /// <param name="column">The column to order by.</param>
    /// <param name="ordering">The direction.</param>
    /// <param name="nullPosition">Whether nulls come first or last.</param>
    IPostgrestFunctionCall<TModel> Order(string column, Constants.Ordering ordering, Constants.NullPosition nullPosition);

    /// <summary>Orders the rows by a model column, with nulls first.</summary>
    /// <param name="predicate">Selects one column of the model.</param>
    /// <param name="ordering">The direction.</param>
    /// <exception cref="ArgumentException">The predicate does not select exactly one column.</exception>
    IPostgrestFunctionCall<TModel> Order(Expression<Func<TModel, object>> predicate, Constants.Ordering ordering);

    /// <summary>Orders the rows by a model column.</summary>
    /// <param name="predicate">Selects one column of the model.</param>
    /// <param name="ordering">The direction.</param>
    /// <param name="nullPosition">Whether nulls come first or last.</param>
    /// <exception cref="ArgumentException">The predicate does not select exactly one column.</exception>
    IPostgrestFunctionCall<TModel> Order(Expression<Func<TModel, object>> predicate, Constants.Ordering ordering,
        Constants.NullPosition nullPosition);

    /// <summary>Orders the rows by a column of an embedded table, with nulls first.</summary>
    /// <param name="foreignTable">The embedded table.</param>
    /// <param name="column">The column to order by.</param>
    /// <param name="ordering">The direction.</param>
    IPostgrestFunctionCall<TModel> Order(string foreignTable, string column, Constants.Ordering ordering);

    /// <summary>Orders the rows by a column of an embedded table.</summary>
    /// <param name="foreignTable">The embedded table.</param>
    /// <param name="column">The column to order by.</param>
    /// <param name="ordering">The direction.</param>
    /// <param name="nullPosition">Whether nulls come first or last.</param>
    IPostgrestFunctionCall<TModel> Order(string foreignTable, string column, Constants.Ordering ordering,
        Constants.NullPosition nullPosition);

    /// <summary>Returns at most the given number of rows.</summary>
    /// <param name="limit">The maximum number of rows.</param>
    /// <param name="foreignTableName">An embedded table to limit instead of the result.</param>
    IPostgrestFunctionCall<TModel> Limit(int limit, string? foreignTableName = null);

    /// <summary>Skips the given number of rows.</summary>
    /// <param name="offset">The number of rows to skip.</param>
    /// <param name="foreignTableName">An embedded table to offset instead of the result.</param>
    IPostgrestFunctionCall<TModel> Offset(int offset, string? foreignTableName = null);

    /// <summary>Returns the rows from the given position on.</summary>
    /// <param name="from">The first row, counting from zero.</param>
    IPostgrestFunctionCall<TModel> Range(int from);

    /// <summary>Returns the rows between the two positions, inclusive.</summary>
    /// <param name="from">The first row, counting from zero.</param>
    /// <param name="to">The last row.</param>
    IPostgrestFunctionCall<TModel> Range(int from, int to);

    /// <summary>Calls the function and returns its rows.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <param name="countType">How the total row count is computed, read back from the response.</param>
    /// <exception cref="Exceptions.PostgrestException">The server answered with a failure.</exception>
    Task<ModeledResponse<TModel>> Get(CancellationToken cancellationToken = default,
        Constants.CountType countType = Constants.CountType.Estimated);

    /// <summary>Calls the function and returns how many rows it returns, without returning them.</summary>
    /// <param name="type">How the count is computed.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <exception cref="Exceptions.PostgrestException">The server answered with a failure.</exception>
    Task<int> Count(Constants.CountType type, CancellationToken cancellationToken = default);

    /// <summary>Calls the function and returns its row, or null when it returns none.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <exception cref="Exceptions.PostgrestException">The function returned several rows.</exception>
    Task<TModel?> Single(CancellationToken cancellationToken = default);

    /// <summary>Calls the function and returns its only row.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <exception cref="Exceptions.PostgrestException">
    /// The function returned no row or several, with <see cref="Exceptions.FailureHint.Reason.UnexpectedRowCount"/>.
    /// </exception>
    Task<TModel> SingleOrThrowAsync(CancellationToken cancellationToken = default);
}
