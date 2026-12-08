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
/// Client interface for Postgrest
/// </summary>
/// <typeparam name="TModel"></typeparam>
public interface IPostgrestTable<TModel> : IGettableHeaders where TModel : BaseModel, new()
{
    /// <summary>
    /// API Base Url for subsequent calls.
    /// </summary>
    string BaseUrl { get; }

    /// <summary>
    /// Name of the Table parsed by the Model.
    /// </summary>
    string TableName { get; }

    /// <summary>
    /// The schema every request on this table targets: the schema of a client returned by
    /// <see cref="IPostgrestClient.WithSchema"/>, otherwise <see cref="Attributes.TableAttribute.Schema"/> when the
    /// model names one, otherwise <see cref="ClientOptions.Schema"/>.
    /// </summary>
    string Schema { get; }

    /// <summary>
    /// Generates the encoded URL with defined query parameters that will be sent to the Postgrest API.
    /// </summary>
    string GenerateUrl();

    /// <summary>
    /// Adds an AND Filter to the current query args.
    /// </summary>
    /// <param name="filters"></param>
    /// <returns></returns>
    IPostgrestTable<TModel> And(List<IPostgrestQueryFilter> filters);

    /// <summary>
    /// Clears currently defined query values.
    /// </summary>
    void Clear();

    /// <summary>
    /// By using the columns query parameter it’s possible to specify the payload keys that will be inserted and ignore the rest of the payload.
    /// 
    /// The rest of the JSON keys will be ignored.
    /// Using this also has the side-effect of being more efficient for Bulk Insert since PostgREST will not process the JSON and it’ll send it directly to PostgreSQL.
    /// 
    /// See: https://postgrest.org/en/stable/api.html#specifying-columns
    /// </summary>
    /// <param name="columns"></param>
    /// <returns></returns>
    IPostgrestTable<TModel> Columns(string[] columns);

    /// <summary>
    /// By using the columns query parameter it’s possible to specify the payload keys that will be inserted and ignore the rest of the payload.
    /// 
    /// The rest of the JSON keys will be ignored.
    /// Using this also has the side-effect of being more efficient for Bulk Insert since PostgREST will not process the JSON and it’ll send it directly to PostgreSQL.
    /// 
    /// See: https://postgrest.org/en/stable/api.html#specifying-columns
    /// </summary>
    /// <param name="predicate"></param>
    /// <returns></returns>
    IPostgrestTable<TModel> Columns(Expression<Func<TModel, object[]>> predicate);

    /// <summary>
    /// Returns ONLY a count from the specified query.
    ///
    /// See: https://postgrest.org/en/v7.0.0/api.html?highlight=count
    /// </summary>
    /// <param name="type">The kind of count.</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<int> Count(Constants.CountType type, CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes a delete request using the defined query params on the current instance.
    ///
    /// The deleted rows are returned in <see cref="ModeledResponse{T}.Models"/> (subject to
    /// <see cref="QueryOptions.Returning"/>). A row-level-security policy that hides a row, or a filter that
    /// matches nothing, is not an error in PostgREST: the request succeeds and returns an empty representation.
    /// Inspect <see cref="ModeledResponse{T}.Models"/> to tell "nothing was deleted" apart from "deleted" —
    /// the SDK does not decide that for you.
    /// </summary>
    /// <returns>The response, whose <see cref="ModeledResponse{T}.Models"/> holds the rows that were deleted.</returns>
    /// <example>
    /// <code>
    /// var response = await client.Table&lt;Todo&gt;().Filter("id", Operator.Equals, "1").Delete();
    /// if (response.Models.Count == 0)
    /// {
    ///     // Nothing was deleted: the row did not exist, or an RLS policy hid it. Decide how to react.
    /// }
    /// </code>
    /// </example>
    Task<ModeledResponse<TModel>> Delete(QueryOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes a delete request using the model's primary key as the filter for the request.
    /// </summary>
    /// <param name="model"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<ModeledResponse<TModel>> Delete(TModel model, QueryOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Add a Filter to a query request
    /// </summary>
    /// <param name="columnName">Column Name in Table.</param>
    /// <param name="op">Operation to perform.</param>
    /// <param name="criterion">
    /// Value to filter with. Comparison and pattern operators (<c>Equals</c>, <c>Like</c>, <c>ILike</c>, ...) take a
    /// <c>string</c> or a scalar. List operators (<c>In</c>, <c>Contains</c>, <c>ContainedIn</c>, <c>Overlap</c>,
    /// <c>LikeAny</c>, <c>LikeAll</c>, <c>ILikeAny</c>, <c>ILikeAll</c>) take a list, and <c>In</c>, <c>Contains</c>,
    /// <c>ContainedIn</c> and <c>Overlap</c> also take a <c>Dictionary&lt;string, object&gt;</c>. Full text search operators take a
    /// <c>FullTextSearchConfig</c>. Range operators take an <c>IntRange</c>.
    /// </param>
    /// <returns></returns>
    /// <example>
    /// <code><![CDATA[
    /// var users = await client.Table<User>()
    ///     .Filter("username", Operator.LikeAny, new List<string> { "super%", "kiwi%" })
    ///     .Get();
    /// ]]></code>
    /// </example>
    IPostgrestTable<TModel> Filter<TCriterion>(string columnName, Constants.Operator op, TCriterion? criterion);

    /// <summary>
    /// Add a filter to a query request using a predicate to select column.
    /// </summary>
    /// <param name="predicate">Expects a columns from the Model to be returned</param>
    /// <param name="op">Operation to perform.</param>
    /// <param name="criterion">Value to filter with, must be a `string`, `List&lt;object&gt;`, `Dictionary&lt;string, object&gt;`, `FullTextSearchConfig`, or `Range`</param>
    /// <returns></returns>
    /// <exception cref="ArgumentException"></exception>
    IPostgrestTable<TModel> Filter<TCriterion>(Expression<Func<TModel, object>> predicate, Constants.Operator op,
        TCriterion? criterion);

    /// <summary>
    /// Adds a raw PostgREST filter, sent as <c>column=op.criterion</c> with the operator and the criterion exactly
    /// as given: no quoting, escaping or wildcard translation. An escape hatch for filters the
    /// <see cref="Constants.Operator"/> members do not cover; the caller writes and sanitizes the PostgREST syntax.
    /// </summary>
    /// <param name="columnName">Column name in the table.</param>
    /// <param name="op">A PostgREST operator, such as <c>in</c>, optionally prefixed with <c>not.</c>.</param>
    /// <param name="criterion">The value in PostgREST syntax, such as <c>("Han","Yoda")</c> for <c>in</c>.</param>
    /// <returns></returns>
    /// <example>
    /// <code><![CDATA[
    /// var users = await client.Table<User>()
    ///     .Filter("username", "in", "(\"kiwicopple\",\"dragarcia\")")
    ///     .Get();
    /// ]]></code>
    /// </example>
    IPostgrestTable<TModel> Filter(string columnName, string op, string criterion);

    /// <summary>
    /// Executes the query using the defined filters on the current instance.
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <param name="countType"></param>
    /// <returns></returns>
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
    /// Executes a BULK INSERT query using the defined query params on the current instance.
    /// Rows may carry different fields (for example when a column omits its null value): the request names the
    /// union of the fields in the `columns` query parameter, unless <see cref="Columns(string[])"/> was called.
    /// An empty collection writes nothing.
    /// </summary>
    /// <example>
    /// <code>
    /// await client.Table&lt;User&gt;().Insert(new[] { new User { Username = "ann" }, new User { Username = "bob", Data = "{}" } });
    /// </code>
    /// </example>
    /// <param name="models"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns>A typed model response from the database.</returns>
    Task<ModeledResponse<TModel>> Insert(ICollection<TModel> models, QueryOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes an INSERT query using the defined query params on the current instance.
    /// </summary>
    /// <param name="model"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns>A typed model response from the database.</returns>
    Task<ModeledResponse<TModel>> Insert(TModel model, QueryOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets a limit with an optional foreign table reference. 
    /// </summary>
    /// <param name="limit"></param>
    /// <param name="foreignTableName"></param>
    /// <returns></returns>
    IPostgrestTable<TModel> Limit(int limit, string? foreignTableName = null);

    /// <summary>
    /// Finds all rows whose columns match the specified `query` object.
    /// </summary>
    /// <param name="query">The object to filter with, with column names as keys mapped to their filter values.</param>
    /// <returns></returns>
    IPostgrestTable<TModel> Match(Dictionary<string, string> query);

    /// <summary>
    /// Fills in query parameters based on a given model's primary key(s).
    /// </summary>
    /// <param name="model">A model with a primary key column</param>
    /// <returns></returns>
    IPostgrestTable<TModel> Match(TModel model);

    /// <summary>
    /// Adds a NOT filter to the current query args.
    /// </summary>
    /// <param name="filter"></param>
    /// <returns></returns>
    IPostgrestTable<TModel> Not(IPostgrestQueryFilter filter);

    /// <summary>
    /// Adds a NOT filter to the current query args.
    /// </summary>
    /// <param name="columnName"></param>
    /// <param name="op"></param>
    /// <param name="criteria"></param>
    /// <returns></returns>
    IPostgrestTable<TModel> Not(string columnName, Constants.Operator op, Dictionary<string, object> criteria);

    /// <summary>
    /// Adds a NOT filter to the current query args.
    /// </summary>
    /// <param name="predicate">Expects a column from the model to be returned.</param>
    /// <param name="op"></param>
    /// <param name="criteria"></param>
    /// <returns></returns>
    IPostgrestTable<TModel> Not(Expression<Func<TModel, object>> predicate, Constants.Operator op, Dictionary<string, object> criteria);

    /// <summary>
    /// Adds a NOT filter to the current query args.
    /// Allows queries like:
    /// <code>
    /// await client.Table&lt;User&gt;().Not("status", Operators.In, new List&lt;string&gt; {"AWAY", "OFFLINE"}).Get();
    /// </code>
    /// </summary>
    /// <param name="columnName"></param>
    /// <param name="op"></param>
    /// <param name="criteria"></param>
    /// <returns></returns>
    IPostgrestTable<TModel> Not<TCriterion>(string columnName, Constants.Operator op, List<TCriterion> criteria);

    /// <summary>
    /// Adds a NOT filter to the current query args.
    /// Allows queries like:
    /// <code>
    /// await client.Table&lt;User&gt;().Not("status", Operators.In, new List&lt;string&gt; {"AWAY", "OFFLINE"}).Get();
    /// </code>
    /// </summary>
    /// <param name="predicate">Expects a column from the model to be returned.</param>
    /// <param name="op"></param>
    /// <param name="criteria"></param>
    /// <returns></returns>
    IPostgrestTable<TModel> Not<TCriterion>(Expression<Func<TModel, object>> predicate, Constants.Operator op,
        List<TCriterion> criteria);

    /// <summary>
    /// Adds a NOT filter to the current query args.
    ///
    /// Allows queries like:
    /// <code>
    /// await client.Table&lt;User&gt;().Not("status", Operators.Equal, "OFFLINE").Get();
    /// </code>
    /// </summary>
    /// <param name="columnName"></param>
    /// <param name="op"></param>
    /// <param name="criterion"></param>
    /// <returns></returns>
    IPostgrestTable<TModel> Not<TCriterion>(string columnName, Constants.Operator op, TCriterion? criterion);


    /// <summary>
    /// Adds a NOT filter to the current query args.
    /// 
    /// Allows queries like:
    /// <code>
    /// await client.Table&lt;User&gt;().Not("status", Operators.Equal, "OFFLINE").Get();
    /// </code>
    /// </summary>
    /// <param name="predicate">Expects a column from the model to be returned.</param>
    /// <param name="op"></param>
    /// <param name="criterion"></param>
    /// <returns></returns>
    IPostgrestTable<TModel> Not<TCriterion>(Expression<Func<TModel, object>> predicate, Constants.Operator op,
        TCriterion? criterion);

    /// <summary>
    /// Sets an offset with an optional foreign table reference.
    /// </summary>
    /// <param name="offset"></param>
    /// <param name="foreignTableName"></param>
    /// <returns></returns>
    IPostgrestTable<TModel> Offset(int offset, string? foreignTableName = null);

    /// <summary>
    /// By specifying the onConflict query parameter, you can make UPSERT work on a column(s) that has a UNIQUE constraint.
    /// </summary>
    /// <param name="columnName"></param>
    /// <returns></returns>
    IPostgrestTable<TModel> OnConflict(string columnName);

    /// <summary>
    /// Set an onConflict query parameter for UPSERTing on a column that has a UNIQUE constraint using a linq predicate.
    /// </summary>
    /// <param name="predicate">Expects a column from the model to be returned.</param>
    /// <returns></returns>
    IPostgrestTable<TModel> OnConflict(Expression<Func<TModel, object>> predicate);

    /// <summary>
    /// Adds a OR Filter to the current query args.
    /// </summary>
    /// <param name="filters"></param>
    /// <returns></returns>
    IPostgrestTable<TModel> Or(List<IPostgrestQueryFilter> filters);

    /// <summary>
    /// Adds an ordering to the current query args.
    /// 
    /// NOTE: If multiple orderings are required, chain this function with another call to <see>
    ///     <cref>Order(Expression{Func{T,object}},Ordering,NullPosition)</cref>
    /// </see>
    /// .
    /// </summary>
    /// <param name="column">Column Name</param>
    /// <param name="ordering"></param>
    /// <param name="nullPosition"></param>
    /// <returns></returns>
    IPostgrestTable<TModel> Order(string column, Constants.Ordering ordering,
        Constants.NullPosition nullPosition = Constants.NullPosition.First);

    /// <summary>
    /// Adds an ordering to the current query args using a predicate function.
    /// 
    /// NOTE: If multiple orderings are required, chain this function with another call to <see>
    ///     <cref>Order(Expression{Func{T,object}},Ordering,NullPosition)</cref>
    /// </see>
    /// .
    /// </summary>
    /// <param name="predicate"></param>
    /// <param name="ordering">>Expects a columns from the Model to be returned</param>
    /// <param name="nullPosition"></param>
    /// <returns></returns>
    IPostgrestTable<TModel> Order(Expression<Func<TModel, object>> predicate, Constants.Ordering ordering,
        Constants.NullPosition nullPosition = Constants.NullPosition.First);

    /// <summary>
    /// Adds an ordering to the current query args.
    /// 
    /// NOTE: If multiple orderings are required, chain this function with another call to <see>
    ///     <cref>Order(Expression{Func{T,object}},Ordering,NullPosition)</cref>
    /// </see>
    /// .
    /// </summary>
    /// <param name="foreignTable"></param>
    /// <param name="column"></param>
    /// <param name="ordering"></param>
    /// <param name="nullPosition"></param>
    /// <returns></returns>
    IPostgrestTable<TModel> Order(string foreignTable, string column, Constants.Ordering ordering,
        Constants.NullPosition nullPosition = Constants.NullPosition.First);

    /// <summary>
    /// Sets a FROM range, similar to a `StartAt` query.
    /// </summary>
    /// <param name="from"></param>
    /// <returns></returns>
    IPostgrestTable<TModel> Range(int from);

    /// <summary>
    /// Sets a bounded range to the current query.
    /// </summary>
    /// <param name="from"></param>
    /// <param name="to"></param>
    /// <returns></returns>
    IPostgrestTable<TModel> Range(int from, int to);

    /// <summary>
    /// Select columns for query. 
    /// </summary>
    /// <param name="columnQuery"></param>
    /// <returns></returns>
    IPostgrestTable<TModel> Select(string columnQuery);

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
    IPostgrestTable<TModel> Embed(RelatedRows relatedRows);

    /// <summary>
    /// Select columns using a predicate function.
    /// 
    /// For example: 
    ///		`Table&lt;Movie&gt;().Select(x => new[] { x.Id, x.Name, x.CreatedAt }).Get();`
    /// </summary>
    /// <param name="predicate">Expects an array of columns from the Model to be returned.</param>
    /// <returns></returns>
    IPostgrestTable<TModel> Select(Expression<Func<TModel, object[]>> predicate);

    /// <summary>
    /// Filter a query based on a predicate expression. The expression is translated into a
    /// Postgrest filter and evaluated server-side - it is never executed as C# code.
    ///
    /// Note: Chaining multiple <see cref="Where(Expression{Func{TModel, bool}})"/> calls will
    /// be parsed as an "AND" query.
    ///
    /// Examples:
    ///		`Table&lt;Movie&gt;().Where(x =&gt; x.Name == "Top Gun").Get();`
    ///		`Table&lt;Movie&gt;().Where(x =&gt; x.Name == "Top Gun" || x.Name == "Mad Max").Get();`
    ///		`Table&lt;Movie&gt;().Where(x =&gt; x.Name.Contains("Gun")).Get();`
    ///		`Table&lt;Movie&gt;().Where(x =&gt; x.CreatedAt &lt;= new DateTime(2022, 08, 21)).Get();`
    ///		`Table&lt;Movie&gt;().Where(x =&gt; x.Id > 5 &amp;&amp; x.Name.Contains("Max")).Get();`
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
    /// Postgrest has no column-to-column filter syntax, so it throws an <see cref="ArgumentException"/> —
    /// use a database computed/generated column or an RPC instead.
    ///
    /// Invoking a delegate (`Func&lt;TModel, bool&gt;`) inside the predicate is not supported: a compiled
    /// delegate cannot be translated into a Postgrest filter and throws an <see cref="ArgumentException"/>.
    /// To apply an optional filter, declare it as an `Expression&lt;Func&lt;TModel, bool&gt;&gt;` and pass it
    /// conditionally:
    /// <code>
    ///	var query = client.Table&lt;Movie&gt;();
    ///	if (optionalFilter != null)
    ///		query = query.Where(optionalFilter);
    /// </code>
    /// </remarks>
    /// <param name="predicate"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentException">The predicate contains an expression that cannot be translated into a Postgrest filter, or never matches any row.</exception>
    IPostgrestTable<TModel> Where(Expression<Func<TModel, bool>> predicate);

    /// <summary>
    /// Executes a query that returns at most one row, as a single model rather than a list.
    /// Returns null when the query matches no rows. To have no match throw instead, use <see cref="SingleOrThrowAsync"/>.
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <exception cref="Exceptions.PostgrestException">The query matches more than one row.</exception>
    /// <returns></returns>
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
    /// <code>
    /// var csv = await client.Table&lt;Movie&gt;().Order(x =&gt; x.Id, Ordering.Ascending).Range(0, 99).GetCsvAsync();
    /// await File.WriteAllTextAsync("movies.csv", csv);
    /// </code>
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
    /// <code>
    /// var plan = await client.Table&lt;Movie&gt;()
    ///     .Filter("name", Operator.Equals, "Alien")
    ///     .ExplainAsync(new ExplainOptions { Analyze = true });
    /// var root = plan[0].GetProperty("Plan");
    /// Console.WriteLine($"{root.GetProperty("Node Type")} in {plan[0].GetProperty("Execution Time")} ms");
    /// </code>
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
    /// <param name="cancellationToken"></param>
    /// <returns>The only row the query matches.</returns>
    /// <exception cref="Exceptions.PostgrestException">The query matches no row or more than one row (<see cref="Exceptions.FailureHint.Reason.UnexpectedRowCount"/>).</exception>
    /// <example>
    /// <code>
    /// var todo = await client.Table&lt;Todo&gt;().Filter("id", Operator.Equals, "1").SingleOrThrowAsync();
    /// </code>
    /// </example>
    Task<TModel> SingleOrThrowAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Specifies a key and value to be updated. Should be combined with filters/where clauses.
    /// 
    /// Can be called multiple times to set multiple values.
    /// </summary>
    /// <param name="keySelector"></param>
    /// <param name="value"></param>
    /// <returns></returns>
    IPostgrestTable<TModel> Set(Expression<Func<TModel, object>> keySelector, object? value);

    /// <summary>
    /// Specifies a KeyValuePair to be updated. Should be combined with filters/where clauses.
    /// 
    /// Can be called multiple times to set multiple values.
    /// </summary>
    /// <param name="keyValuePairExpression"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentException"></exception>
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
    /// <code>
    /// await client.Table&lt;Todo&gt;().Filter("done", Operator.Equals, "true").MaxAffected(10).Delete();
    /// </code>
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
    /// <example>
    /// <code><![CDATA[
    /// var movies = await client.Table<Movie>().Retry(AutoRetry.Disabled).Get();
    /// ]]></code>
    /// </example>
    IPostgrestTable<TModel> Retry(AutoRetry autoRetry);

    /// <summary>
    /// Leaves null values out of the returned rows. Needs PostgREST 11.2 or later.
    /// </summary>
    IPostgrestTable<TModel> StripNulls();

    /// <summary>
    /// Calls an Update function after `Set` has been called.
    /// </summary>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentException"></exception>
    Task<ModeledResponse<TModel>> Update(QueryOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes an UPDATE query using the defined query params on the current instance.
    /// </summary>
    /// <param name="model"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns>A typed response from the database.</returns>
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
    /// Executes an UPSERT query using the defined query params on the current instance.
    ///
    /// By default the new record is returned. Set QueryOptions.ReturnType to Minimal if you don't need this value.
    /// By specifying the QueryOptions.OnConflict parameter, you can make UPSERT work on a column(s) that has a UNIQUE constraint.
    /// QueryOptions.DuplicateResolution.IgnoreDuplicates Specifies if duplicate rows should be ignored and not inserted.
    /// Rows may carry different fields: the request names the union of the fields in the `columns` query parameter,
    /// unless <see cref="Columns(string[])"/> was called.
    /// </summary>
    /// <param name="model"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<ModeledResponse<TModel>> Upsert(ICollection<TModel> model, QueryOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes an UPSERT query using the defined query params on the current instance.
    /// 
    /// By default the new record is returned. Set QueryOptions.ReturnType to Minimal if you don't need this value.
    /// By specifying the QueryOptions.OnConflict parameter, you can make UPSERT work on a column(s) that has a UNIQUE constraint.
    /// QueryOptions.DuplicateResolution.IgnoreDuplicates Specifies if duplicate rows should be ignored and not inserted.
    /// </summary>
    /// <param name="model"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<ModeledResponse<TModel>> Upsert(TModel model, QueryOptions? options = null,
        CancellationToken cancellationToken = default);
}
