using System;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Core.Interfaces;
using Supabase.Postgrest.CallFunction;
using Supabase.Postgrest.CallTypedFunction;
using Supabase.Postgrest.Models;
using Supabase.Postgrest.Responses;

namespace Supabase.Postgrest.Interfaces;

/// <summary>
/// The client for a PostgREST API: it starts table queries and database function calls.
/// </summary>
/// <example>
/// <code><![CDATA[
/// var client = new Client("https://<project>.supabase.co/rest/v1", new ClientOptions
/// {
///     Headers = { ["apikey"] = publishableKey }
/// });
/// var movies = await client.Table<Movie>().Where(movie => movie.Name == "Alien").Get();
/// ]]></code>
/// </example>
public interface IPostgrestClient : IGettableHeaders
{
    /// <summary>
    /// The base URL of the PostgREST API the requests are sent to.
    /// </summary>
    string BaseUrl { get; }

    /// <summary>
    /// The options this client was created with.
    /// </summary>
    ClientOptions Options { get; }

    /// <summary>
    /// Adds a handler that is called with each table request just before it is sent: its method, URL, body and
    /// headers. Handlers are shared by every client in the process.
    /// </summary>
    /// <param name="handler">The handler to add.</param>
    void AddRequestPreparedHandler(OnRequestPreparedEventHandler handler);

    /// <summary>
    /// Removes a handler added with <see cref="AddRequestPreparedHandler"/>.
    /// </summary>
    /// <param name="handler">The handler to remove.</param>
    void RemoveRequestPreparedHandler(OnRequestPreparedEventHandler handler);

    /// <summary>
    /// Removes every handler added with <see cref="AddRequestPreparedHandler"/>.
    /// </summary>
    void ClearRequestPreparedHandlers();

    /// <summary>
    /// Adds a handler that receives the client's debug messages and the exceptions they report.
    /// </summary>
    /// <param name="handler">The handler to add.</param>
    [Obsolete("The debug handler is replaced by OpenTelemetry-compatible diagnostics: subscribe to the ActivitySource and Meter named \"supabase.postgrest\". This member will be removed in a future major version.")]
    void AddDebugHandler(IPostgrestDebugger.DebugEventHandler handler);

    /// <summary>
    /// Removes a handler added with <see cref="AddDebugHandler"/>.
    /// </summary>
    /// <param name="handler">The handler to remove.</param>
    [Obsolete("The debug handler is replaced by OpenTelemetry-compatible diagnostics: subscribe to the ActivitySource and Meter named \"supabase.postgrest\". This member will be removed in a future major version.")]
    void RemoveDebugHandler(IPostgrestDebugger.DebugEventHandler handler);

    /// <summary>
    /// Removes every handler added with <see cref="AddDebugHandler"/>.
    /// </summary>
    [Obsolete("The debug handler is replaced by OpenTelemetry-compatible diagnostics: subscribe to the ActivitySource and Meter named \"supabase.postgrest\". This member will be removed in a future major version.")]
    void ClearDebugHandlers();

    /// <summary>
    /// Calls a database function and returns the raw response.
    /// </summary>
    /// <param name="procedureName">The function name to call.</param>
    /// <param name="parameters">The arguments of the function, serialized as the JSON body of the request, or null for none.</param>
    /// <returns>The response, whose <see cref="BaseResponse.Content"/> holds the function's result as JSON.</returns>
    /// <exception cref="Exceptions.PostgrestException">The server rejects the call.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var response = await client.Rpc("archive_old_todos", new { older_than = "2024-01-01" });
    /// ]]></code>
    /// </example>
    /// <remarks>
    /// To filter, order or page the rows a function returns, call <see cref="CallFunction{TModel}(string, object)"/> instead. Rpc
    /// stays for a function that returns a single value, a type that is not a model, or nothing.
    /// </remarks>
    Task<BaseResponse> Rpc(string procedureName, object? parameters);

    /// <summary>
    /// Calls a database function and reads its result as <typeparamref name="TModeledResponse"/>.
    /// </summary>
    /// <param name="procedureName">The function name to call.</param>
    /// <param name="parameters">The arguments of the function, serialized as the JSON body of the request, or null for none.</param>
    /// <typeparam name="TModeledResponse">The type the JSON result is read into with System.Text.Json.</typeparam>
    /// <returns>The result, or the default of <typeparamref name="TModeledResponse"/> when the function returns no content.</returns>
    /// <exception cref="Exceptions.PostgrestException">The server rejects the call, or its result cannot be read as JSON.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var status = await client.Rpc<string>("get_status", new { name_param = "leroyjenkins" });
    /// ]]></code>
    /// </example>
    /// <remarks>
    /// To filter, order or page the rows a function returns, call <see cref="CallFunction{TModel}(string, object)"/> instead. Rpc
    /// stays for a function that returns a single value, a type that is not a model, or nothing.
    /// </remarks>
    Task<TModeledResponse?> Rpc<TModeledResponse>(string procedureName, object? parameters = null);

    /// <summary>
    /// Starts a call to a database function that returns rows, on which filters and modifiers can be chained
    /// before the request is sent.
    /// </summary>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="parameters">The arguments of the function, serialized as the JSON body of the request.</param>
    /// <typeparam name="TModel">The model the returned rows are read into.</typeparam>
    /// <returns>The call, sent by <c>Get</c>, <c>Single</c>, <c>SingleOrThrowAsync</c> or <c>Count</c>.</returns>
    /// <exception cref="ArgumentException">The function name is null, empty, whitespace, <c>.</c> or <c>..</c>.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var users = await client.CallFunction<User>("list_users_by_status", new { wanted_status = "ONLINE" })
    ///     .Filter("username", Operator.ILike, "s%")
    ///     .Order("username", Ordering.Ascending)
    ///     .Limit(10)
    ///     .Get();
    /// ]]></code>
    /// </example>
    /// <remarks>
    /// For a function that returns rows of a model. A function that returns a single value, a type that is not a
    /// model, or nothing is called with <see cref="Rpc{TModeledResponse}"/>, whose result cannot be filtered.
    /// </remarks>
    IPostgrestFunctionCall<TModel> CallFunction<TModel>(string functionName, object? parameters = null)
        where TModel : BaseModel, new();

    /// <summary>
    /// Starts a call to a database function that returns rows, described by a typed function call, on which filters
    /// and modifiers can be chained before the request is sent. The call targets the function's schema, unless this
    /// client was returned by <see cref="WithSchema"/>.
    /// </summary>
    /// <param name="function">The function and the arguments the call sets.</param>
    /// <typeparam name="TModel">The model the returned rows are read into.</typeparam>
    /// <returns>The call, sent by <c>Get</c>, <c>Single</c>, <c>SingleOrThrowAsync</c> or <c>Count</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="function"/> or its arguments are null.</exception>
    /// <exception cref="ArgumentException">The function name is empty, whitespace, <c>.</c> or <c>..</c>.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var books = await client.CallFunction(new SearchBooksFunction(query: "dune"))
    ///     .Order(book => book.Title, Ordering.Ascending)
    ///     .Limit(10)
    ///     .Get();
    /// ]]></code>
    /// </example>
    IPostgrestFunctionCall<TModel> CallFunction<TModel>(IPostgrestRowsFunction<TModel> function)
        where TModel : BaseModel, new();

    /// <summary>
    /// Calls a database function described by a typed function call and reads its result as
    /// <typeparamref name="TResult"/>: a value, a set of values, or anything else the function returns. The call
    /// targets the function's schema, unless this client was returned by <see cref="WithSchema"/>.
    /// </summary>
    /// <param name="function">The function and the arguments the call sets.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <typeparam name="TResult">The type the result is read as.</typeparam>
    /// <returns>The result, or the default of <typeparamref name="TResult"/> when the function returns no content.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="function"/> or its arguments are null.</exception>
    /// <exception cref="ArgumentException">The function name is empty, whitespace, <c>.</c> or <c>..</c>.</exception>
    /// <exception cref="Exceptions.PostgrestException">
    /// The server rejects the call, with <see cref="Exceptions.FailureHint.Reason.UndefinedFunction"/> when no function
    /// takes these arguments.
    /// </exception>
    /// <example>
    /// <code><![CDATA[
    /// long? count = await client.CallFunctionAsync(new CountBooksFunction(genre: Genre.SciFi));
    /// ]]></code>
    /// </example>
    Task<TResult> CallFunctionAsync<TResult>(IPostgrestFunction<TResult> function,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Calls a database function described by a typed function call without reading its result, as for a function
    /// that returns <c>void</c>. The call targets the function's schema, unless this client was returned by
    /// <see cref="WithSchema"/>.
    /// </summary>
    /// <param name="function">The function and the arguments the call sets.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <exception cref="ArgumentNullException"><paramref name="function"/> or its arguments are null.</exception>
    /// <exception cref="ArgumentException">The function name is empty, whitespace, <c>.</c> or <c>..</c>.</exception>
    /// <exception cref="Exceptions.PostgrestException">The server rejects the call.</exception>
    /// <example>
    /// <code><![CDATA[
    /// await client.ExecuteFunctionAsync(new ArchiveBooksFunction(olderThan: cutoff));
    /// ]]></code>
    /// </example>
    Task ExecuteFunctionAsync(IPostgrestFunction function, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns a client whose table queries and function calls target <paramref name="schema"/> instead of
    /// <see cref="ClientOptions.Schema"/>, including tables whose <see cref="Attributes.TableAttribute.Schema"/> names a
    /// schema of their own. It keeps this client's URL, options and headers; this client is unchanged.
    /// </summary>
    /// <param name="schema">
    /// The schema to target. It must be one of the schemas the API exposes; the request is otherwise rejected with
    /// <see cref="Exceptions.FailureHint.Reason.InvalidSchema"/>.
    /// </param>
    /// <returns>A new client for <paramref name="schema"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="schema"/> is null.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var personal = client.WithSchema("personal");
    /// var users = await personal.Table<User>().Get();
    /// var status = await personal.Rpc<string>("get_status", new { name_param = "leroyjenkins" });
    /// ]]></code>
    /// </example>
    IPostgrestClient WithSchema(string schema);

    /// <summary>
    /// Returns a client whose requests carry <paramref name="accessToken"/> as <c>Authorization: Bearer</c>, so they run
    /// under that user's Row Level Security policies. The <c>apikey</c> and every other header keep travelling. It keeps
    /// this client's URL, schema and options; this client is unchanged.
    /// </summary>
    /// <param name="accessToken">An access token the project accepts, sent as given. It is never renewed.</param>
    /// <returns>A new client acting as the token's user.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="accessToken"/> is null.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var asUser = client.WithAccessToken(session.AccessToken);
    /// var notes = await asUser.Table<Note>().Get();
    /// ]]></code>
    /// </example>
    IPostgrestClient WithAccessToken(string accessToken);

    /// <summary>
    /// Returns a client that awaits <paramref name="retrieveAccessToken"/> before every request and sends its token as
    /// <c>Authorization: Bearer</c>, so requests run under that user's Row Level Security policies. The <c>apikey</c> and
    /// every other header keep travelling. It keeps this client's URL, schema and options; this client is unchanged.
    /// </summary>
    /// <param name="retrieveAccessToken">
    /// Supplies the token, given the request's cancellation token. When it returns null, the request carries the
    /// Authorization this client would send without it, such as the signed-in session's token or the API key. When it
    /// throws, the request fails with that exception and is not sent.
    /// </param>
    /// <remarks>
    /// When PostgREST rejects the token with <c>401</c>, the callback is awaited again and the request, a write included, is
    /// sent again at once with the new token. Each renewal spends one of the request's retries (see
    /// <see cref="ClientOptions.AutoRetry"/>), at most three, so none happens when retries are disabled. When the callback
    /// supplies no token on renewal, or the retries are spent, the request fails with the last <c>401</c>.
    /// </remarks>
    /// <returns>A new client acting as the user whose token the callback supplies.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="retrieveAccessToken"/> is null.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var asCaller = client.WithAccessToken(cancellationToken => tokens.CurrentAsync(cancellationToken));
    /// var notes = await asCaller.Table<Note>().Get();
    /// ]]></code>
    /// </example>
    IPostgrestClient WithAccessToken(Func<CancellationToken, Task<string?>> retrieveAccessToken);

    /// <summary>
    /// Starts a query on the table or view <typeparamref name="T"/> maps, named by its <see cref="Attributes.TableAttribute"/>.
    /// Each call returns a new query builder.
    /// </summary>
    /// <typeparam name="T">The model the table's rows are read into.</typeparam>
    /// <returns>A query builder for the table.</returns>
    /// <example>
    /// <code><![CDATA[
    /// var response = await client.Table<Movie>()
    ///     .Filter("name", Operator.Equals, "Alien")
    ///     .Get();
    /// var movie = response.Model;
    /// ]]></code>
    /// </example>
    IPostgrestTable<T> Table<T>() where T : BaseModel, new();

    /// <summary>
    /// Starts a query on the table or view named <paramref name="tableName"/>, whose rows have the shape
    /// <typeparamref name="T"/> maps, so one model serves several tables with the same columns. Only the name changes:
    /// the schema is still the one <see cref="Attributes.TableAttribute.Schema"/> or <see cref="WithSchema"/> selects.
    /// Each call returns a new query builder.
    /// </summary>
    /// <remarks>
    /// The models the query returns update and delete their rows in <paramref name="tableName"/>.
    /// </remarks>
    /// <param name="tableName">
    /// The table or view to query, in place of the one <typeparamref name="T"/>'s <see cref="Attributes.TableAttribute"/>
    /// names. It is sent as one path segment, escaped; a dot is part of the name, not a schema separator.
    /// </param>
    /// <typeparam name="T">The model the table's rows are read into.</typeparam>
    /// <returns>A query builder for the table.</returns>
    /// <exception cref="ArgumentException"><paramref name="tableName"/> is null, empty, whitespace, <c>.</c> or <c>..</c>.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var response = await client.From<Product>("products_archive")
    ///     .Filter("category", Operator.Equals, "tea")
    ///     .Get();
    /// var product = response.Models.First();
    /// product.Price = "9.99";
    /// await product.Update<Product>();
    /// ]]></code>
    /// </example>
    IPostgrestTable<T> From<T>(string tableName) where T : BaseModel, new();

    /// <summary>
    /// Starts a query on the table or view <typeparamref name="T"/> maps, whose reads answer from
    /// <paramref name="cacheProvider"/> first, then from the server.
    /// </summary>
    /// <param name="cacheProvider">Stores the results of reads.</param>
    /// <typeparam name="T">The model the table's rows are read into.</typeparam>
    /// <returns>A query builder for the table.</returns>
    /// <example>
    /// <code><![CDATA[
    /// var request = await client.Table<Movie>(cacheProvider).Get();
    /// Render(request.Models);
    /// ]]></code>
    /// </example>
    IPostgrestTableWithCache<T> Table<T>(IPostgrestCacheProvider cacheProvider) where T : BaseModel, new();

    /// <summary>
    /// Attaches this client's context (<see cref="BaseModel.BaseUrl"/>, <see cref="BaseModel.RequestClientOptions"/>,
    /// and its headers callback) to a model, so that <c>Update</c>/<c>Delete</c> can be called directly on the
    /// model afterward.
    ///
    /// Intended for models that were deserialized by something other than this client's own <c>Table&lt;T&gt;</c>
    /// responses (which already attach this context automatically), for example a model deserialized from a
    /// Realtime event.
    /// </summary>
    /// <param name="model">The model to attach context to. Mutated in place and also returned for chaining.</param>
    /// <typeparam name="T">The model type, derived from <see cref="BaseModel"/>.</typeparam>
    /// <returns>The same model instance, for convenience.</returns>
    T Attach<T>(T model) where T : BaseModel;

    /// <summary>
    /// Attaches this client's context to a model whose row is in the table or view named <paramref name="tableName"/>,
    /// so that <c>Update</c>/<c>Delete</c> called on the model act on its row in that table rather than in the table
    /// its <see cref="Attributes.TableAttribute"/> names. Realtime attaches the models of a change this way, with the
    /// table the change happened in.
    /// </summary>
    /// <param name="model">The model to attach context to. Mutated in place and also returned for chaining.</param>
    /// <param name="tableName">The table or view the model's row is in, sent as one path segment, escaped.</param>
    /// <typeparam name="T">The model type, derived from <see cref="BaseModel"/>.</typeparam>
    /// <returns>The same model instance, for convenience.</returns>
    /// <exception cref="ArgumentException"><paramref name="tableName"/> is null, empty, whitespace, <c>.</c> or <c>..</c>.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var product = client.Attach(new Product { Id = 42, Price = "9.99" }, "products_archive");
    /// await product.Update<Product>();
    /// ]]></code>
    /// </example>
    T Attach<T>(T model, string tableName) where T : BaseModel;
}