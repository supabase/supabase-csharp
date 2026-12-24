using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Core.Interfaces;
using Supabase.Postgrest.Common;
using Supabase.Postgrest.Explain;
using Supabase.Postgrest.GetGeoJson;
using Supabase.Postgrest.Models;
using Supabase.Postgrest.Responses;
using Supabase.Postgrest.RetryTransientFailures;
using Supabase.Postgrest.WriteRowValues;

namespace Supabase.Postgrest.Interfaces;

/// <summary>
/// A query builder for one table or view. Filters and modifiers are chained on it, and a terminal call such as
/// <see cref="Get"/>, <see cref="Insert(TModel, QueryOptions, CancellationToken)"/> or
/// <see cref="Delete(QueryOptions, CancellationToken)"/> sends the request and clears the pending query.
/// </summary>
/// <typeparam name="TModel">The model the table's rows are read into.</typeparam>
/// <example>
/// <code><![CDATA[
/// var movies = await client.Table<Movie>()
///     .Where(movie => movie.Name == "Alien")
///     .Order(movie => movie.CreatedAt, Ordering.Descending)
///     .Limit(10)
///     .Get();
/// ]]></code>
/// </example>
public interface IPostgrestTable<TModel> : IGettableHeaders where TModel : BaseModel, new()
{
    /// <summary>
    /// The base URL of the PostgREST API the requests are sent to.
    /// </summary>
    string BaseUrl { get; }

    /// <summary>
    /// The name of the table: the name passed to <see cref="IPostgrestClient.From{T}(string)"/>, otherwise the name the
    /// model's <see cref="Attributes.TableAttribute"/> gives, or the model's class name when it has none.
    /// </summary>
    string TableName { get; }

    /// <summary>
    /// The schema every request on this table targets: the schema of a client returned by
    /// <see cref="IPostgrestClient.WithSchema"/>, otherwise <see cref="Attributes.TableAttribute.Schema"/> when the
    /// model names one, otherwise <see cref="ClientOptions.Schema"/>.
    /// </summary>
    string Schema { get; }

    /// <summary>
    /// Builds the URL, with its encoded query parameters, that the pending query would be sent to.
    /// </summary>
    /// <returns>The absolute request URL.</returns>
    string GenerateUrl();

    /// <summary>
    /// Adds a filter that matches the rows matching every one of <paramref name="filters"/>.
    /// </summary>
    /// <param name="filters">The filters to combine.</param>
    /// <returns>The same table, for chaining.</returns>
    IPostgrestTable<TModel> And(List<IPostgrestQueryFilter> filters);

    /// <summary>
    /// Clears the pending query: its filters, orderings, paging, selected columns, values to set and modifiers.
    /// Every terminal call clears it after sending the request.
    /// </summary>
    void Clear();

    /// <summary>
    /// Names the columns an insert or upsert writes, sent as the <c>columns</c> query parameter. Keys of the
    /// payload outside these columns are ignored, and a bulk insert is faster because PostgREST passes the JSON
    /// to Postgres without parsing it.
    /// See <see href="https://postgrest.org/en/stable/api.html#specifying-columns"/>.
    /// </summary>
    /// <param name="columns">The column names.</param>
    /// <returns>The same table, for chaining.</returns>
    IPostgrestTable<TModel> Columns(string[] columns);

    /// <summary>
    /// Names the columns an insert or upsert writes, sent as the <c>columns</c> query parameter. Keys of the
    /// payload outside these columns are ignored, and a bulk insert is faster because PostgREST passes the JSON
    /// to Postgres without parsing it.
    /// See <see href="https://postgrest.org/en/stable/api.html#specifying-columns"/>.
    /// </summary>
    /// <param name="predicate">Returns an array of the model's column properties, such as <c>x => new object[] { x.Id, x.Name }</c>.</param>
    /// <returns>The same table, for chaining.</returns>
    /// <exception cref="ArgumentException"><paramref name="predicate"/> returns no column of the model.</exception>
    IPostgrestTable<TModel> Columns(Expression<Func<TModel, object[]>> predicate);

    /// <summary>
    /// Counts the rows the query matches, without returning them. Sends a <c>HEAD</c> request.
    /// See <see href="https://postgrest.org/en/stable/references/api/pagination_count.html"/>.
    /// </summary>
    /// <param name="type">How Postgres counts the rows: exactly, from the planner's estimate, or a mix of the two.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The number of rows the query matches.</returns>
    /// <exception cref="Exceptions.PostgrestException">The server rejects the query.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var online = await client.Table<User>().Filter("status", Operator.Equals, "ONLINE").Count(CountType.Exact);
    /// ]]></code>
    /// </example>
    Task<int> Count(Constants.CountType type, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the rows the query filters.
    ///
    /// The deleted rows are returned in <see cref="ModeledResponse{T}.Models"/> (subject to
    /// <see cref="QueryOptions.Returning"/>). A row-level-security policy that hides a row, or a filter that
    /// matches nothing, is not an error in PostgREST: the request succeeds and returns an empty representation.
    /// Inspect <see cref="ModeledResponse{T}.Models"/> to tell "nothing was deleted" apart from "deleted":
    /// the SDK does not decide that for you.
    /// </summary>
    /// <param name="options">The representation and count to return.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The response, whose <see cref="ModeledResponse{T}.Models"/> holds the rows that were deleted.</returns>
    /// <exception cref="Exceptions.PostgrestException">The server rejects the delete.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var response = await client.Table<Todo>().Filter("id", Operator.Equals, "1").Delete();
    /// if (response.Models.Count == 0)
    /// {
    ///     Console.WriteLine("Nothing was deleted: the row did not exist, or an RLS policy hid it.");
    /// }
    /// ]]></code>
    /// </example>
    Task<ModeledResponse<TModel>> Delete(QueryOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the row whose primary key matches <paramref name="model"/>'s, on top of any filter already added.
    /// </summary>
    /// <param name="model">The model whose primary key selects the row.</param>
    /// <param name="options">The representation and count to return.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The response, whose <see cref="ModeledResponse{T}.Models"/> holds the row that was deleted.</returns>
    /// <exception cref="Exceptions.PostgrestException">The model has no <see cref="Attributes.PrimaryKeyAttribute"/>, or the server rejects the delete.</exception>
    Task<ModeledResponse<TModel>> Delete(TModel model, QueryOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a filter on a column to the query.
    /// </summary>
    /// <param name="columnName">The column name in the table.</param>
    /// <param name="op">The operator to apply.</param>
    /// <param name="criterion">
    /// Value to filter with. Comparison and pattern operators (<c>Equals</c>, <c>Like</c>, <c>ILike</c>, ...) take a
    /// <c>string</c> or a scalar: a <c>bool</c>, a number, a <see cref="DateTime"/>, <see cref="DateTimeOffset"/>,
    /// <see cref="TimeSpan"/>, a <see cref="Guid"/>, an enum, or any other <see cref="IFormattable"/> value; a <c>DateOnly</c>
    /// is sent as <c>2024-02-01</c> and a <c>TimeOnly</c> as <c>12:30:15</c>. List operators (<c>In</c>, <c>Contains</c>, <c>ContainedIn</c>, <c>Overlap</c>,
    /// <c>LikeAny</c>, <c>LikeAll</c>, <c>ILikeAny</c>, <c>ILikeAll</c>) take a list, and <c>In</c>, <c>Contains</c>,
    /// <c>ContainedIn</c> and <c>Overlap</c> also take a <c>Dictionary&lt;string, object&gt;</c>. <c>Contains</c>, <c>ContainedIn</c>
    /// and <c>Overlap</c> also take a <c>string</c>, sent as is: a literal of the column's type, such as
    /// <c>"[2024-01-01 09:00, 2024-01-01 10:00)"</c> for a <c>tsrange</c> or <c>"&lt;(0,0),2&gt;"</c> for a <c>circle</c>. Full
    /// text search operators take a <see cref="FullTextSearchConfig"/>. Range operators take an <see cref="IntRange"/>. A null criterion matches
    /// null values with <c>Equals</c> or <c>Is</c>, and non-null values with <c>Not</c>, <c>NotEqual</c> or <c>IsDistinct</c>.
    /// </param>
    /// <typeparam name="TCriterion">The type of the criterion.</typeparam>
    /// <returns>The same table, for chaining.</returns>
    /// <exception cref="Exceptions.PostgrestException">
    /// The criterion's type is not supported, does not suit the operator, or is null with an operator other than the ones listed above
    /// (<see cref="Exceptions.FailureHint.Reason.InvalidArgument"/>).
    /// </exception>
    /// <example>
    /// <code><![CDATA[
    /// var users = await client.Table<User>()
    ///     .Filter("username", Operator.LikeAny, new List<string> { "super%", "kiwi%" })
    ///     .Get();
    /// var zones = await client.Table<DeliveryZone>()
    ///     .Filter("area", Operator.Contains, "<(1,1),0>")
    ///     .Get();
    /// ]]></code>
    /// </example>
    IPostgrestTable<TModel> Filter<TCriterion>(string columnName, Constants.Operator op, TCriterion? criterion);

    /// <summary>
    /// Adds a filter on a column, chosen by a property of the model, to the query.
    /// </summary>
    /// <param name="predicate">Returns the model property of the column, such as <c>x => x.Name</c>.</param>
    /// <param name="op">The operator to apply.</param>
    /// <param name="criterion">The value to filter with, as for <see cref="Filter{TCriterion}(string, Constants.Operator, TCriterion)"/>.</param>
    /// <typeparam name="TCriterion">The type of the criterion.</typeparam>
    /// <returns>The same table, for chaining.</returns>
    /// <exception cref="ArgumentException"><paramref name="predicate"/> returns no column of the model, or more than one.</exception>
    /// <exception cref="Exceptions.PostgrestException">The criterion's type is not supported or does not suit the operator.</exception>
    IPostgrestTable<TModel> Filter<TCriterion>(Expression<Func<TModel, object>> predicate, Constants.Operator op,
        TCriterion? criterion);

    /// <summary>
    /// Adds a raw PostgREST filter, sent as <c>column=op.criterion</c> with the operator and the criterion exactly
    /// as given: no quoting, escaping or wildcard translation. An escape hatch for filters the
    /// <see cref="Constants.Operator"/> members do not cover; the caller writes and sanitizes the PostgREST syntax.
    /// </summary>
    /// <param name="columnName">Column name in the table. It always names a column, never an option of the request such as <c>order</c>.</param>
    /// <param name="op">A PostgREST operator, such as <c>in</c>, optionally prefixed with <c>not.</c>.</param>
    /// <param name="criterion">The value in PostgREST syntax, such as <c>("Han","Yoda")</c> for <c>in</c>.</param>
    /// <returns>The same table, for chaining.</returns>
    /// <example>
    /// <code><![CDATA[
    /// var users = await client.Table<User>()
    ///     .Filter("username", "in", "(\"kiwicopple\",\"dragarcia\")")
    ///     .Get();
    /// ]]></code>
    /// </example>
    IPostgrestTable<TModel> Filter(string columnName, string op, string criterion);

    /// <summary>
    /// Reads the rows the query matches.
    /// </summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <param name="countType">How Postgres counts the matching rows; the total is in <see cref="ModeledResponse{T}.Count"/>.</param>
    /// <returns>The response, whose <see cref="ModeledResponse{T}.Models"/> holds the rows.</returns>
    /// <exception cref="Exceptions.PostgrestException">The server rejects the query.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var response = await client.Table<Movie>().Filter("name", Operator.Equals, "Alien").Get();
    /// foreach (var movie in response.Models)
    ///     Console.WriteLine(movie.Name);
    /// ]]></code>
    /// </example>
    Task<ModeledResponse<TModel>> Get(CancellationToken cancellationToken = default, Constants.CountType countType = Constants.CountType.Estimated);

    /// <summary>
    /// Executes the query and returns, for each row, the value the selection builds from it. Only the columns and
    /// relations the selection reads are requested: a property marked <see cref="Attributes.ColumnAttribute"/> or
    /// <see cref="Attributes.PrimaryKeyAttribute"/> is a column, and one marked
    /// <see cref="Attributes.ReferenceAttribute"/> embeds the related rows, through its foreign key when it names
    /// one. A to-one relation is read column by column; a to-many relation is read whole, unless the selection
    /// maps each of its rows with <c>Select</c>, which requests only what that mapping reads. Selecting the row
    /// itself requests every column. The selection replaces any earlier
    /// <c>Select</c> or <c>Embed</c>; the filters, ordering and paging apply as for <c>Get</c>. A related row the
    /// server leaves empty reads as <c>null</c>, or as the default of a value type.
    /// </summary>
    /// <param name="selection">
    /// Builds the result from a row: anonymous types, constructors, object and array initializers, conversions and
    /// constants, over columns and relations of the row, and <c>Select</c> over a to-many relation. Other method
    /// calls and operators are not supported.
    /// </param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <typeparam name="TResult">The type the selection builds.</typeparam>
    /// <returns>One value per row, in the order the server returns the rows.</returns>
    /// <exception cref="ArgumentNullException">The selection is null.</exception>
    /// <exception cref="ArgumentException">
    /// The selection reads no column or relation, reads a member that is neither, contains an expression other
    /// than the ones listed above, or reads the row from inside a <c>Select</c> over one of its relations.
    /// </exception>
    /// <exception cref="Exceptions.PostgrestException">The server rejects the query.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var titles = await client.Table<Book>()
    ///     .Where(book => book.PublishedOn != null)
    ///     .GetAsync(book => new
    ///     {
    ///         book.Id,
    ///         book.Title,
    ///         Author = book.Author!.Name,
    ///         Reviews = book.Reviews.Select(review => new { review.Rating, review.Body })
    ///     });
    /// ]]></code>
    /// </example>
    Task<IReadOnlyList<TResult>> GetAsync<TResult>(Expression<Func<TModel, TResult>> selection,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Inserts several rows in one request.
    /// Rows may carry different fields (for example when a column omits its null value): the request names the
    /// union of the fields in the `columns` query parameter, unless <see cref="Columns(string[])"/> was called.
    /// An empty collection writes nothing.
    /// </summary>
    /// <example>
    /// <code><![CDATA[
    /// await client.Table<User>().Insert(new[] { new User { Username = "ann" }, new User { Username = "bob", Data = "{}" } });
    /// ]]></code>
    /// </example>
    /// <param name="models">The rows to insert.</param>
    /// <param name="options">The upsert, representation, count and missing-field handling to use.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The inserted rows, unless <see cref="QueryOptions.Returning"/> asks for none.</returns>
    /// <exception cref="Exceptions.PostgrestException">The server rejects the rows.</exception>
    Task<ModeledResponse<TModel>> Insert(ICollection<TModel> models, QueryOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Inserts a row. Every column the model maps is sent, unless its <see cref="Attributes.ColumnAttribute"/>
    /// or <see cref="Attributes.PrimaryKeyAttribute"/> leaves it out of inserts.
    /// </summary>
    /// <param name="model">The row to insert.</param>
    /// <param name="options">The upsert, representation and count to use.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The inserted row, unless <see cref="QueryOptions.Returning"/> asks for none.</returns>
    /// <exception cref="Exceptions.PostgrestException">The server rejects the row.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var response = await client.Table<Movie>().Insert(new Movie { Name = "Alien" });
    /// Console.WriteLine(response.Model!.Id);
    /// ]]></code>
    /// </example>
    Task<ModeledResponse<TModel>> Insert(TModel model, QueryOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Limits the number of rows returned, or, with <paramref name="foreignTableName"/>, the number of rows of an
    /// embedded table.
    /// </summary>
    /// <param name="limit">The most rows to return.</param>
    /// <param name="foreignTableName">The embedded table to limit, or null to limit the top-level rows.</param>
    /// <returns>The same table, for chaining.</returns>
    IPostgrestTable<TModel> Limit(int limit, string? foreignTableName = null);

    /// <summary>
    /// Adds an equality filter for each entry of <paramref name="query"/>, so only rows whose columns hold all
    /// the given values match.
    /// </summary>
    /// <param name="query">The column names mapped to the values they must equal.</param>
    /// <returns>The same table, for chaining.</returns>
    IPostgrestTable<TModel> Match(Dictionary<string, string> query);

    /// <summary>
    /// Adds an equality filter for each primary key column of <paramref name="model"/>.
    /// </summary>
    /// <param name="model">A model whose primary key values select the row.</param>
    /// <returns>The same table, for chaining.</returns>
    /// <exception cref="Exceptions.PostgrestException">The model has no <see cref="Attributes.PrimaryKeyAttribute"/>.</exception>
    IPostgrestTable<TModel> Match(TModel model);

    /// <summary>
    /// Adds a filter that matches the rows <paramref name="filter"/> does not match.
    /// </summary>
    /// <param name="filter">The filter to negate.</param>
    /// <returns>The same table, for chaining.</returns>
    IPostgrestTable<TModel> Not(IPostgrestQueryFilter filter);

    /// <summary>
    /// Adds a filter that matches the rows where the column does not satisfy the operator with a set of values.
    /// </summary>
    /// <param name="columnName">The column name in the table.</param>
    /// <param name="op">A list operator, such as <c>In</c>, <c>Contains</c>, <c>ContainedIn</c> or <c>Overlap</c>.</param>
    /// <param name="criteria">The values to compare with.</param>
    /// <returns>The same table, for chaining.</returns>
    /// <exception cref="Exceptions.PostgrestException"><paramref name="op"/> is a full text search or range operator, which this overload does not take.</exception>
    IPostgrestTable<TModel> Not(string columnName, Constants.Operator op, Dictionary<string, object> criteria);

    /// <summary>
    /// Adds a filter that matches the rows where the column, chosen by a property of the model, does not satisfy
    /// the operator with a set of values.
    /// </summary>
    /// <param name="predicate">Returns the model property of the column, such as <c>x => x.Tags</c>.</param>
    /// <param name="op">A list operator, such as <c>In</c>, <c>Contains</c>, <c>ContainedIn</c> or <c>Overlap</c>.</param>
    /// <param name="criteria">The values to compare with.</param>
    /// <returns>The same table, for chaining.</returns>
    /// <exception cref="ArgumentException"><paramref name="predicate"/> returns no column of the model, or more than one.</exception>
    /// <exception cref="Exceptions.PostgrestException"><paramref name="op"/> is a full text search or range operator, which this overload does not take.</exception>
    IPostgrestTable<TModel> Not(Expression<Func<TModel, object>> predicate, Constants.Operator op, Dictionary<string, object> criteria);

    /// <summary>
    /// Adds a filter that matches the rows where the column does not satisfy the operator with a list of values.
    /// </summary>
    /// <param name="columnName">The column name in the table.</param>
    /// <param name="op">A list operator, such as <c>In</c>.</param>
    /// <param name="criteria">The values to compare with.</param>
    /// <typeparam name="TCriterion">The type of the values.</typeparam>
    /// <returns>The same table, for chaining.</returns>
    /// <exception cref="Exceptions.PostgrestException"><paramref name="op"/> is a full text search or range operator, which this overload does not take.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var users = await client.Table<User>().Not("status", Operator.In, new List<string> { "AWAY", "OFFLINE" }).Get();
    /// ]]></code>
    /// </example>
    IPostgrestTable<TModel> Not<TCriterion>(string columnName, Constants.Operator op, List<TCriterion> criteria);

    /// <summary>
    /// Adds a filter that matches the rows where the column, chosen by a property of the model, does not satisfy
    /// the operator with a list of values.
    /// </summary>
    /// <param name="predicate">Returns the model property of the column, such as <c>x => x.Status</c>.</param>
    /// <param name="op">A list operator, such as <c>In</c>.</param>
    /// <param name="criteria">The values to compare with.</param>
    /// <typeparam name="TCriterion">The type of the values.</typeparam>
    /// <returns>The same table, for chaining.</returns>
    /// <exception cref="ArgumentException"><paramref name="predicate"/> returns no column of the model, or more than one.</exception>
    /// <exception cref="Exceptions.PostgrestException"><paramref name="op"/> is a full text search or range operator, which this overload does not take.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var users = await client.Table<User>().Not(x => x.Status, Operator.In, new List<string> { "AWAY", "OFFLINE" }).Get();
    /// ]]></code>
    /// </example>
    IPostgrestTable<TModel> Not<TCriterion>(Expression<Func<TModel, object>> predicate, Constants.Operator op,
        List<TCriterion> criteria);

    /// <summary>
    /// Adds a filter that matches the rows where the column does not satisfy the operator with a value.
    /// </summary>
    /// <param name="columnName">The column name in the table.</param>
    /// <param name="op">The operator to negate.</param>
    /// <param name="criterion">The value to compare with.</param>
    /// <typeparam name="TCriterion">The type of the value.</typeparam>
    /// <returns>The same table, for chaining.</returns>
    /// <exception cref="Exceptions.PostgrestException">
    /// The criterion does not suit <paramref name="op"/>: a list operator given neither a list nor a dictionary (nor a string
    /// for <c>Contains</c>, <c>ContainedIn</c> and <c>Overlap</c>), or a full text search or range operator, which this
    /// overload does not take.
    /// </exception>
    /// <example>
    /// <code><![CDATA[
    /// var users = await client.Table<User>().Not("status", Operator.Equals, "OFFLINE").Get();
    /// ]]></code>
    /// </example>
    IPostgrestTable<TModel> Not<TCriterion>(string columnName, Constants.Operator op, TCriterion? criterion);


    /// <summary>
    /// Adds a filter that matches the rows where the column, chosen by a property of the model, does not satisfy
    /// the operator with a value.
    /// </summary>
    /// <param name="predicate">Returns the model property of the column, such as <c>x => x.Status</c>.</param>
    /// <param name="op">The operator to negate.</param>
    /// <param name="criterion">The value to compare with.</param>
    /// <typeparam name="TCriterion">The type of the value.</typeparam>
    /// <returns>The same table, for chaining.</returns>
    /// <exception cref="ArgumentException"><paramref name="predicate"/> returns no column of the model, or more than one.</exception>
    /// <exception cref="Exceptions.PostgrestException">
    /// The criterion does not suit <paramref name="op"/>: a list operator given neither a list nor a dictionary (nor a string
    /// for <c>Contains</c>, <c>ContainedIn</c> and <c>Overlap</c>), or a full text search or range operator, which this
    /// overload does not take.
    /// </exception>
    /// <example>
    /// <code><![CDATA[
    /// var users = await client.Table<User>().Not(x => x.Status, Operator.Equals, "OFFLINE").Get();
    /// ]]></code>
    /// </example>
    IPostgrestTable<TModel> Not<TCriterion>(Expression<Func<TModel, object>> predicate, Constants.Operator op,
        TCriterion? criterion);

    /// <summary>
    /// Skips a number of rows, or, with <paramref name="foreignTableName"/>, a number of rows of an embedded table.
    /// </summary>
    /// <param name="offset">The number of rows to skip.</param>
    /// <param name="foreignTableName">The embedded table to offset, or null to offset the top-level rows.</param>
    /// <returns>The same table, for chaining.</returns>
    IPostgrestTable<TModel> Offset(int offset, string? foreignTableName = null);

    /// <summary>
    /// Sets the column an upsert resolves conflicts on, sent as the <c>on_conflict</c> query parameter. The column
    /// needs a UNIQUE constraint.
    /// </summary>
    /// <param name="columnName">The column name, or several separated by commas.</param>
    /// <returns>The same table, for chaining.</returns>
    IPostgrestTable<TModel> OnConflict(string columnName);

    /// <summary>
    /// Sets the column an upsert resolves conflicts on, chosen by a property of the model. The column needs a
    /// UNIQUE constraint.
    /// </summary>
    /// <param name="predicate">Returns the model property of the column, such as <c>x => x.Email</c>.</param>
    /// <returns>The same table, for chaining.</returns>
    /// <exception cref="ArgumentException"><paramref name="predicate"/> returns no column of the model, or more than one.</exception>
    IPostgrestTable<TModel> OnConflict(Expression<Func<TModel, object>> predicate);

    /// <summary>
    /// Adds a filter that matches the rows matching at least one of <paramref name="filters"/>.
    /// </summary>
    /// <param name="filters">The filters to combine.</param>
    /// <returns>The same table, for chaining.</returns>
    /// <example>
    /// <code><![CDATA[
    /// var users = await client.Table<User>()
    ///     .Or(new List<IPostgrestQueryFilter>
    ///     {
    ///         new QueryFilter("status", Operator.Equals, "ONLINE"),
    ///         new QueryFilter("status", Operator.Equals, "AWAY")
    ///     })
    ///     .Get();
    /// ]]></code>
    /// </example>
    IPostgrestTable<TModel> Or(List<IPostgrestQueryFilter> filters);

    /// <summary>
    /// Orders the rows by a column. Call it again to add further orderings, which apply in the order they are added.
    /// </summary>
    /// <param name="column">The column name.</param>
    /// <param name="ordering">Ascending or descending.</param>
    /// <param name="nullPosition">Whether null values come first or last.</param>
    /// <returns>The same table, for chaining.</returns>
    IPostgrestTable<TModel> Order(string column, Constants.Ordering ordering,
        Constants.NullPosition nullPosition = Constants.NullPosition.First);

    /// <summary>
    /// Orders the rows by a column chosen by a property of the model. Call it again to add further orderings,
    /// which apply in the order they are added.
    /// </summary>
    /// <param name="predicate">Returns the model property of the column, such as <c>x => x.CreatedAt</c>.</param>
    /// <param name="ordering">Ascending or descending.</param>
    /// <param name="nullPosition">Whether null values come first or last.</param>
    /// <returns>The same table, for chaining.</returns>
    /// <exception cref="ArgumentException"><paramref name="predicate"/> returns no column of the model, or more than one.</exception>
    IPostgrestTable<TModel> Order(Expression<Func<TModel, object>> predicate, Constants.Ordering ordering,
        Constants.NullPosition nullPosition = Constants.NullPosition.First);

    /// <summary>
    /// Orders the rows of an embedded table by one of its columns. Call it again to add further orderings, which
    /// apply in the order they are added.
    /// </summary>
    /// <param name="foreignTable">The embedded table whose rows are ordered.</param>
    /// <param name="column">The column name in the embedded table.</param>
    /// <param name="ordering">Ascending or descending.</param>
    /// <param name="nullPosition">Whether null values come first or last.</param>
    /// <returns>The same table, for chaining.</returns>
    IPostgrestTable<TModel> Order(string foreignTable, string column, Constants.Ordering ordering,
        Constants.NullPosition nullPosition = Constants.NullPosition.First);

    /// <summary>
    /// Returns the rows from a zero-based position onward, sent as the <c>Range</c> header.
    /// </summary>
    /// <param name="from">The zero-based position of the first row.</param>
    /// <returns>The same table, for chaining.</returns>
    IPostgrestTable<TModel> Range(int from);

    /// <summary>
    /// Returns the rows between two zero-based positions, both included, sent as the <c>Range</c> header.
    /// </summary>
    /// <param name="from">The zero-based position of the first row.</param>
    /// <param name="to">The zero-based position of the last row.</param>
    /// <returns>The same table, for chaining.</returns>
    IPostgrestTable<TModel> Range(int from, int to);

    /// <summary>
    /// Sets the columns, and the embedded relations, to return, written in PostgREST's <c>select</c> syntax.
    /// </summary>
    /// <param name="columnQuery">The <c>select</c> value, such as <c>id,name,messages(id,message)</c>.</param>
    /// <returns>The same table, for chaining.</returns>
    /// <example>
    /// <code><![CDATA[
    /// var users = await client.Table<User>().Select("username,status").Get();
    /// ]]></code>
    /// </example>
    IPostgrestTable<TModel> Select(string columnQuery);

    /// <summary>Nests related rows in the result, following a foreign key PostgREST discovers.</summary>
    /// <param name="relatedRows">The related rows to embed.</param>
    /// <returns>The same table, for chaining.</returns>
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
    IPostgrestTable<TModel> Embed(RelatedRows relatedRows);

    /// <summary>
    /// Sets the columns to return, chosen by properties of the model.
    /// </summary>
    /// <param name="predicate">Returns an array of the model's column properties.</param>
    /// <returns>The same table, for chaining.</returns>
    /// <exception cref="ArgumentException"><paramref name="predicate"/> returns no column of the model, or a property that is not a column.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var movies = await client.Table<Movie>().Select(x => new object[] { x.Id, x.Name, x.CreatedAt }).Get();
    /// ]]></code>
    /// </example>
    IPostgrestTable<TModel> Select(Expression<Func<TModel, object[]>> predicate);

    /// <summary>
    /// Filter a query based on a predicate expression. The expression is translated into a
    /// Postgrest filter and evaluated server-side: it is never executed as C# code.
    ///
    /// Note: Chaining multiple <see cref="Where(Expression{Func{TModel, bool}})"/> calls will
    /// be parsed as an "AND" query.
    /// </summary>
    /// <remarks>
    /// Supported predicate shapes:
    /// <list type="bullet">
    /// <item><description>The left side of a comparison must be a Model property (with a `Column` or `PrimaryKey` attribute); the right side a constant, captured variable, or instantiation (`new DateTime(...)`).</description></item>
    /// <item><description>Comparisons (`==`, `!=`, `&gt;`, `&gt;=`, `&lt;`, `&lt;=`) can be combined with `&amp;&amp;` and `||`, and `String`/collection `Contains` is supported.</description></item>
    /// <item><description>`Contains` translates by which side is the Model: a column containing a constant (`x =&gt; x.Tags.Contains("a")`) becomes a `cs`/`like` filter, while a captured collection containing a column (`x =&gt; ids.Contains(x.Id)`) becomes an `in` filter.</description></item>
    /// <item><description>A boolean column can be used as a predicate on its own: `x =&gt; x.IsActive` becomes an `eq` filter and `x =&gt; !x.IsActive` a `not.eq` filter.</description></item>
    /// <item><description>Negation (`!`) is translated to a Postgrest `not.` filter: `x =&gt; !(x.Name == "Top Gun")` becomes `not.eq`, and a negated group `x =&gt; !(x.Name == "Top Gun" || x.Id &gt; 5)` becomes `not.or=(...)`.</description></item>
    /// <item><description>Null checks translate to Postgrest `is null` filters: `x =&gt; x.Name == null` and `x =&gt; x.Name == null || x.Name == "Top Gun"` both work.</description></item>
    /// <item><description>Conditions that never reference the Model (i.e. `x =&gt; localVariable == null`) are evaluated locally: an always-true predicate applies no filter, an always-false one throws.</description></item>
    /// </list>
    ///
    /// Comparing two Model columns to each other (`x =&gt; x.StartDate &lt; x.EndDate`) is not supported:
    /// Postgrest has no column-to-column filter syntax, so it throws an <see cref="ArgumentException"/>.
    /// Use a database computed or generated column, or an RPC, instead.
    ///
    /// Invoking a delegate (`Func&lt;TModel, bool&gt;`) inside the predicate is not supported: a compiled
    /// delegate cannot be translated into a Postgrest filter and throws an <see cref="ArgumentException"/>.
    /// To apply an optional filter, declare it as an `Expression&lt;Func&lt;TModel, bool&gt;&gt;` and pass it
    /// conditionally:
    /// <code><![CDATA[
    /// var query = client.Table<Movie>();
    /// if (optionalFilter != null)
    ///     query = query.Where(optionalFilter);
    /// ]]></code>
    /// </remarks>
    /// <param name="predicate">The condition a row must meet, over the model's column properties.</param>
    /// <returns>The same table, for chaining.</returns>
    /// <exception cref="ArgumentException">The predicate contains an expression that cannot be translated into a Postgrest filter, or never matches any row.</exception>
    /// <example>
    /// <code><![CDATA[
    /// await client.Table<Movie>().Where(x => x.Name == "Top Gun").Get();
    /// await client.Table<Movie>().Where(x => x.Name == "Top Gun" || x.Name == "Mad Max").Get();
    /// await client.Table<Movie>().Where(x => x.Name.Contains("Gun")).Get();
    /// await client.Table<Movie>().Where(x => x.CreatedAt <= new DateTime(2022, 08, 21)).Get();
    /// await client.Table<Movie>().Where(x => x.Id > 5 && x.Name.Contains("Max")).Get();
    /// ]]></code>
    /// </example>
    IPostgrestTable<TModel> Where(Expression<Func<TModel, bool>> predicate);

    /// <summary>
    /// Executes a query that returns at most one row, as a single model rather than a list.
    /// Returns null when the query matches no rows. To have no match throw instead, use <see cref="SingleOrThrowAsync"/>.
    /// </summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <exception cref="Exceptions.PostgrestException">The query matches more than one row, or the server rejects it.</exception>
    /// <returns>The only row the query matches, or null when it matches none.</returns>
    /// <example>
    /// <code><![CDATA[
    /// var todo = await client.Table<Todo>().Filter("id", Operator.Equals, "1").Single();
    /// ]]></code>
    /// </example>
    Task<TModel?> Single(CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes the read and returns the matching rows as CSV text instead of models: a header line of column
    /// names, then one line per row. Filters, ordering, <see cref="Limit"/>, <see cref="Offset"/> and
    /// <see cref="Range(int, int)"/> apply as they do to <see cref="Get"/>.
    /// </summary>
    /// <remarks>
    /// The text is returned exactly as PostgREST sends it, so a query that matches no row returns an empty
    /// line without a header. <see cref="StripNulls"/> has no effect on CSV.
    /// </remarks>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The rows as CSV text.</returns>
    /// <exception cref="Exceptions.PostgrestException">PostgREST refuses the request.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var csv = await client.Table<Movie>().Order(x => x.Id, Ordering.Ascending).Range(0, 99).GetCsvAsync();
    /// await File.WriteAllTextAsync("movies.csv", csv);
    /// ]]></code>
    /// </example>
    Task<string> GetCsvAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes the read and returns the matching rows as a GeoJSON <c>FeatureCollection</c>: one feature per row,
    /// holding the row's geometry and its other selected columns as the model. Filters, ordering,
    /// <see cref="Limit"/>, <see cref="Offset"/> and <see cref="Range(int, int)"/> apply as they do to <see cref="Get"/>.
    /// </summary>
    /// <remarks>
    /// PostgREST builds the collection with PostGIS, so the database needs the <c>postgis</c> extension and the
    /// relation a geometry column; the first geometry column becomes each feature's geometry.
    /// The models are attached to the table, like those <see cref="Get"/> returns. <see cref="StripNulls"/> has no effect on GeoJSON.
    /// </remarks>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The rows as GeoJSON features.</returns>
    /// <exception cref="Exceptions.PostgrestException">PostgREST refuses the request, for example
    /// <see cref="Exceptions.FailureHint.Reason.UndefinedFunction"/> when PostGIS is not installed.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var shops = await client.Table<Shop>().Select("id,address,location").GetGeoJsonAsync();
    /// foreach (var shop in shops.Features)
    ///     Console.WriteLine($"{shop.Properties.Address}: {shop.Geometry}");
    /// ]]></code>
    /// </example>
    Task<GeoJsonFeatureCollection<TModel>> GetGeoJsonAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the Postgres execution plan of the read instead of its rows, as the JSON output of
    /// <c>EXPLAIN (FORMAT JSON)</c>: an array holding one plan object, whose <c>Plan</c> is the root node.
    /// Filters, ordering, <see cref="Limit"/>, <see cref="Offset"/> and <see cref="Range(int, int)"/> shape the
    /// planned query as they do for <see cref="Get"/>.
    /// </summary>
    /// <remarks>
    /// PostgREST serves plans only when its <c>db-plan-enabled</c> setting is on, which is not the default: run
    /// <c>alter role authenticator set pgrst.db_plan_enabled to 'true'; notify pgrst, 'reload config';</c>.
    /// A plan reveals details of the database, so enable it outside production, or restrict it with a
    /// pre-request function. The root node is the aggregate PostgREST wraps around the query.
    /// </remarks>
    /// <param name="options">The extra details to include. None by default.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The plan, as Postgres reports it.</returns>
    /// <exception cref="Exceptions.PostgrestException">PostgREST does not serve plans
    /// (<see cref="Exceptions.FailureHint.Reason.MediaTypeNotAcceptable"/>), or refuses the request.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var plan = await client.Table<Movie>()
    ///     .Filter("name", Operator.Equals, "Alien")
    ///     .ExplainAsync(new ExplainOptions { Analyze = true });
    /// var root = plan[0].GetProperty("Plan");
    /// Console.WriteLine($"{root.GetProperty("Node Type")} in {plan[0].GetProperty("Execution Time")} ms");
    /// ]]></code>
    /// </example>
    Task<JsonElement> ExplainAsync(ExplainOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes a read that must match exactly one row, and returns that row. The server enforces the count
    /// by answering with a single object, so a query that matches no row or several rows throws.
    /// </summary>
    /// <remarks>
    /// This is the strict twin of <see cref="Single"/>, which is the lenient "at most one row" read: it
    /// returns null for no match. In v9, <c>Single</c> becomes the strict one and <c>MaybeSingle</c> the lenient one.
    /// Only reads are supported: a write takes its row expectation from <see cref="QueryOptions"/>, and an RPC call is terminal.
    /// </remarks>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The only row the query matches.</returns>
    /// <exception cref="Exceptions.PostgrestException">The query matches no row or more than one row (<see cref="Exceptions.FailureHint.Reason.UnexpectedRowCount"/>).</exception>
    /// <example>
    /// <code><![CDATA[
    /// var todo = await client.Table<Todo>().Filter("id", Operator.Equals, "1").SingleOrThrowAsync();
    /// ]]></code>
    /// </example>
    Task<TModel> SingleOrThrowAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets a column to a value for the next <see cref="Update(QueryOptions, CancellationToken)"/>. Combine it with
    /// filters to choose the rows. Call it once per column to set several.
    /// </summary>
    /// <param name="keySelector">Returns the model property of the column, such as <c>x => x.Name</c>.</param>
    /// <param name="value">The value to write, of the property's type.</param>
    /// <returns>The same table, for chaining.</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="keySelector"/> does not return a column of the model, <paramref name="value"/> is not of the
    /// property's type, or the column was already set.
    /// </exception>
    /// <example>
    /// <code><![CDATA[
    /// await client.Table<User>().Where(x => x.Username == "ann").Set(x => x.Status, "OFFLINE").Update();
    /// ]]></code>
    /// </example>
    IPostgrestTable<TModel> Set(Expression<Func<TModel, object>> keySelector, object? value);

    /// <summary>
    /// Sets a column to a value for the next <see cref="Update(QueryOptions, CancellationToken)"/>, both given as a
    /// <see cref="KeyValuePair{TKey, TValue}"/>. Combine it with filters to choose the rows. Call it once per column
    /// to set several.
    /// </summary>
    /// <param name="keyValuePairExpression">
    /// Returns a pair of the model property of the column and its value, such as
    /// <c>x => new KeyValuePair&lt;object, object?&gt;(x.Status, "OFFLINE")</c>.
    /// </param>
    /// <returns>The same table, for chaining.</returns>
    /// <exception cref="ArgumentException">
    /// The expression does not return such a pair, its key is not a column of the model, its value is not of the
    /// property's type, or the column was already set.
    /// </exception>
    IPostgrestTable<TModel> Set(Expression<Func<TModel, KeyValuePair<object, object?>>> keyValuePairExpression);

    /// <summary>
    /// Sets the maximum number of rows an <c>Update</c> or <c>Delete</c> may affect. When the mutation would
    /// affect more rows, PostgREST rolls it back and the call throws. Needs PostgREST 13 or later: an older
    /// server ignores the limit.
    /// </summary>
    /// <param name="rows">The most rows the mutation may affect; zero forbids any affected row.</param>
    /// <returns>The same table, for chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="rows"/> is negative.</exception>
    /// <exception cref="InvalidOperationException">The terminal call is not an Update or a Delete.</exception>
    /// <exception cref="Exceptions.PostgrestException">The mutation would affect more than <paramref name="rows"/> rows (<see cref="Exceptions.FailureHint.Reason.MaxAffectedExceeded"/>).</exception>
    /// <example>
    /// <code><![CDATA[
    /// await client.Table<Todo>().Filter("done", Operator.Equals, "true").MaxAffected(10).Delete();
    /// ]]></code>
    /// </example>
    IPostgrestTable<TModel> MaxAffected(int rows);

    /// <summary>
    /// Runs the next request as a dry run: PostgREST executes it, then rolls its transaction back instead of
    /// committing. The response still carries what the request would have returned, after row level security,
    /// triggers and constraints ran, but no row is inserted, updated or deleted.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Sends <c>Prefer: tx=rollback</c>. PostgREST honors it only when its <c>db-tx-end</c> setting allows an
    /// override, for example <c>alter role authenticator set pgrst.db_tx_end to 'commit-allow-override'; notify pgrst, 'reload config';</c>.
    /// </para>
    /// <para>
    /// Warning: with the default <c>db-tx-end</c> of <c>commit</c>, PostgREST ignores the preference and commits
    /// the change silently. Nothing in the answer reports it as an error, so enable the setting before relying on a dry run.
    /// </para>
    /// <para>
    /// Applies only to the next request, whatever its terminal. It does not group several requests into one
    /// transaction: use a database function for that.
    /// </para>
    /// </remarks>
    /// <returns>The same table, for chaining.</returns>
    /// <example>
    /// <code><![CDATA[
    /// var wouldInsert = await client.Table<Movie>().DryRun().Insert(new Movie { Name = "Alien" });
    /// Console.WriteLine(wouldInsert.Model!.Id);
    /// ]]></code>
    /// </example>
    IPostgrestTable<TModel> DryRun();

    /// <summary>
    /// Overrides <see cref="ClientOptions.AutoRetry"/> for the next request, in either direction.
    /// <see cref="AutoRetry.Enabled"/> retries a read that fails transiently, even on a client that disabled retries.
    /// <see cref="AutoRetry.Disabled"/> sends the request once, whatever the client's retry settings.
    /// </summary>
    /// <remarks>
    /// Only a <c>GET</c> or <c>HEAD</c>, such as <see cref="Get"/>, <see cref="Single"/> or <see cref="Count"/>, is retried after a
    /// transient failure: a write is not, even when retries are enabled. Renewing a rejected access token
    /// (<see cref="ClientOptions.RetrieveAccessToken"/>) can send a write again, which is safe because PostgREST rejects the token
    /// before it runs the query; <see cref="AutoRetry.Disabled"/> turns that off too. Applies only to the next request, whatever its terminal.
    /// </remarks>
    /// <param name="autoRetry">Whether the next request is retried after a transient failure.</param>
    /// <returns>The same table, for chaining.</returns>
    /// <example>
    /// <code><![CDATA[
    /// var movies = await client.Table<Movie>().Retry(AutoRetry.Disabled).Get();
    /// ]]></code>
    /// </example>
    IPostgrestTable<TModel> Retry(AutoRetry autoRetry);

    /// <summary>
    /// Leaves null values out of the returned rows. Needs PostgREST 11.2 or later.
    /// </summary>
    /// <returns>The same table, for chaining.</returns>
    IPostgrestTable<TModel> StripNulls();

    /// <summary>
    /// Updates the rows the query filters with the values given to <see cref="Set(Expression{Func{TModel, object}}, object)"/>.
    /// </summary>
    /// <param name="options">The representation and count to return.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The updated rows, unless <see cref="QueryOptions.Returning"/> asks for none.</returns>
    /// <exception cref="ArgumentException">No value was set with <c>Set</c>.</exception>
    /// <exception cref="Exceptions.PostgrestException">The server rejects the update.</exception>
    /// <example>
    /// <code><![CDATA[
    /// await client.Table<User>().Where(x => x.Username == "ann").Set(x => x.Status, "OFFLINE").Update();
    /// ]]></code>
    /// </example>
    Task<ModeledResponse<TModel>> Update(QueryOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates the row whose primary key matches <paramref name="model"/>'s with the model's values. Every column
    /// the model maps is sent, unless its <see cref="Attributes.ColumnAttribute"/> or
    /// <see cref="Attributes.PrimaryKeyAttribute"/> leaves it out of updates.
    /// </summary>
    /// <param name="model">The row to write, whose primary key selects the row to update.</param>
    /// <param name="options">The representation and count to return.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The updated row, unless <see cref="QueryOptions.Returning"/> asks for none.</returns>
    /// <exception cref="Exceptions.PostgrestException">The model has no <see cref="Attributes.PrimaryKeyAttribute"/>, or the server rejects the update.</exception>
    Task<ModeledResponse<TModel>> Update(TModel model, QueryOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Inserts a row with only the columns <paramref name="values"/> sets: a column it leaves out takes its database
    /// default, and a column set to <c>null</c> is written as SQL <c>NULL</c>. <see cref="QueryOptions.Upsert"/> is
    /// ignored; use <c>UpsertAsync</c> to insert or update, and <c>InsertManyAsync</c> for several rows.
    /// </summary>
    /// <param name="values">The values of the row.</param>
    /// <param name="options">The representation and count to return.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The inserted row, unless <see cref="QueryOptions.Returning"/> asks for none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="values"/> or its values are null.</exception>
    /// <exception cref="Exceptions.PostgrestException">The server rejects the row.</exception>
    /// <example>
    /// <code><![CDATA[
    /// await client.Table<Books>().InsertAsync(new BooksInsert(authorId: 2, title: "Dune") { PublishedOn = null });
    /// ]]></code>
    /// </example>
    Task<ModeledResponse<TModel>> InsertAsync(IPostgrestInsert<TModel> values, QueryOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Inserts several rows in one request. Each row sends only the columns it sets, and a column a row leaves out
    /// takes its database default even when another row sets it. <see cref="QueryOptions.Upsert"/> and
    /// <see cref="QueryOptions.MissingFields"/> are ignored.
    /// </summary>
    /// <param name="values">The values of each row.</param>
    /// <param name="options">The representation and count to return.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The inserted rows, unless <see cref="QueryOptions.Returning"/> asks for none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="values"/>, one of its rows or a row's values are null.</exception>
    /// <exception cref="Exceptions.PostgrestException">The server rejects the rows.</exception>
    Task<ModeledResponse<TModel>> InsertManyAsync(IReadOnlyCollection<IPostgrestInsert<TModel>> values,
        QueryOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Inserts a row, or updates the row it conflicts with, with only the columns <paramref name="values"/> sets.
    /// The conflict is resolved on the primary key, or on <see cref="QueryOptions.OnConflict"/> when it is set.
    /// </summary>
    /// <param name="values">The values of the row.</param>
    /// <param name="options">The conflict target, duplicate resolution, representation and count.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The written row, unless <see cref="QueryOptions.Returning"/> asks for none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="values"/> or its values are null.</exception>
    /// <exception cref="Exceptions.PostgrestException">The server rejects the row.</exception>
    Task<ModeledResponse<TModel>> UpsertAsync(IPostgrestInsert<TModel> values, QueryOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Inserts several rows, or updates the rows they conflict with, in one request. A column a row leaves out
    /// takes its database default even when another row sets it, and that holds for a row that already exists:
    /// its stored value in that column is replaced by the default. Send rows that set different columns in
    /// separate calls to keep stored values.
    /// </summary>
    /// <param name="values">The values of each row.</param>
    /// <param name="options">The conflict target, duplicate resolution, representation and count.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The written rows, unless <see cref="QueryOptions.Returning"/> asks for none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="values"/>, one of its rows or a row's values are null.</exception>
    /// <exception cref="Exceptions.PostgrestException">The server rejects the rows.</exception>
    Task<ModeledResponse<TModel>> UpsertManyAsync(IReadOnlyCollection<IPostgrestInsert<TModel>> values,
        QueryOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates the rows the query filters with only the columns <paramref name="changes"/> sets: a column it leaves
    /// out keeps its value, and a column set to <c>null</c> is written as SQL <c>NULL</c>. An update that sets no
    /// column changes nothing; with <see cref="QueryOptions.ReturnType.Representation"/> PostgREST then answers with
    /// no rows whether or not the filter matched, so the response cannot tell the two apart. Check that
    /// <see cref="IPostgrestUpdate{TModel}.Values"/> is empty before calling when that matters.
    /// </summary>
    /// <param name="changes">The changes to make.</param>
    /// <param name="options">The representation and count to return.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The updated rows, unless <see cref="QueryOptions.Returning"/> asks for none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="changes"/> or its values are null.</exception>
    /// <exception cref="Exceptions.PostgrestException">The server rejects the update.</exception>
    /// <example>
    /// <code><![CDATA[
    /// await client.Table<Books>().Where(book => book.Id == 7).UpdateAsync(new BooksUpdate { Title = "Renamed" });
    /// ]]></code>
    /// </example>
    Task<ModeledResponse<TModel>> UpdateAsync(IPostgrestUpdate<TModel> changes, QueryOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Inserts several rows, or updates the rows they conflict with, in one request.
    ///
    /// The written rows are returned unless <see cref="QueryOptions.Returning"/> is <see cref="QueryOptions.ReturnType.Minimal"/>.
    /// Conflicts are resolved on the primary key, or on <see cref="QueryOptions.OnConflict"/>, a column with a UNIQUE constraint,
    /// when it is set. <see cref="QueryOptions.DuplicateResolution"/> chooses whether a conflicting row is updated or left as it is.
    /// Rows may carry different fields: the request names the union of the fields in the `columns` query parameter,
    /// unless <see cref="Columns(string[])"/> was called.
    /// </summary>
    /// <param name="model">The rows to write.</param>
    /// <param name="options">The conflict target, duplicate resolution, representation and count.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The written rows, unless <see cref="QueryOptions.Returning"/> asks for none.</returns>
    /// <exception cref="Exceptions.PostgrestException">The server rejects the rows.</exception>
    Task<ModeledResponse<TModel>> Upsert(ICollection<TModel> model, QueryOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Inserts a row, or updates the row it conflicts with.
    ///
    /// The written row is returned unless <see cref="QueryOptions.Returning"/> is <see cref="QueryOptions.ReturnType.Minimal"/>.
    /// Conflicts are resolved on the primary key, or on <see cref="QueryOptions.OnConflict"/>, a column with a UNIQUE constraint,
    /// when it is set. <see cref="QueryOptions.DuplicateResolution"/> chooses whether a conflicting row is updated or left as it is.
    /// </summary>
    /// <param name="model">The row to write.</param>
    /// <param name="options">The conflict target, duplicate resolution, representation and count.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The written row, unless <see cref="QueryOptions.Returning"/> asks for none.</returns>
    /// <exception cref="Exceptions.PostgrestException">The server rejects the row.</exception>
    /// <example>
    /// <code><![CDATA[
    /// await client.Table<User>().Upsert(new User { Username = "ann", Status = "ONLINE" },
    ///     new QueryOptions { OnConflict = "username" });
    /// ]]></code>
    /// </example>
    Task<ModeledResponse<TModel>> Upsert(TModel model, QueryOptions? options = null,
        CancellationToken cancellationToken = default);
}
