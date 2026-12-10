using System.Threading.Tasks;
using Supabase.Functions.Interfaces;
using Supabase.Gotrue;
using Supabase.Gotrue.Interfaces;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.Models;
using Supabase.Postgrest.Responses;
using Supabase.Realtime.Interfaces;
using Supabase.Storage;
using Supabase.Storage.Interfaces;

namespace Supabase.Interfaces;

/// <summary>
/// The Supabase client: one entry point to Auth, the Database, Realtime, Storage and Edge Functions of a project.
/// </summary>
/// <typeparam name="TUser">Model representing a User</typeparam>
/// <typeparam name="TSession">Model representing a Session</typeparam>
/// <typeparam name="TSocket">Class that conforms to <see cref="IRealtimeSocket"/></typeparam>
/// <typeparam name="TChannel">Class that conforms to <see cref="IRealtimeChannel"/></typeparam>
/// <typeparam name="TBucket">Model representing <see cref="Bucket"/></typeparam>
/// <typeparam name="TFileObject">Model representing <see cref="FileObject"/></typeparam>
public interface ISupabaseClient<TUser, TSession, TSocket, TChannel, TBucket, TFileObject>
    where TUser : User
    where TSession : Session
    where TSocket : IRealtimeSocket
    where TChannel : IRealtimeChannel
    where TBucket : Bucket
    where TFileObject : FileObject
{
    /// <summary>
    /// Supabase Auth: signs users in and out and manages their sessions. Setting it replaces the Auth client, and the
    /// client passes the new one's access token to Realtime as the session changes.
    /// </summary>
    /// <exception cref="System.InvalidOperationException">
    /// <see cref="SupabaseOptions.ThirdPartyAccessToken"/> is set, so the client has no Supabase Auth client.
    /// </exception>
    /// <example>
    /// <code><![CDATA[
    /// var session = await client.Auth.SignInWithPassword(email, password);
    /// var user = client.Auth.CurrentUser;
    /// ]]></code>
    /// </example>
    IGotrueClient<TUser, TSession> Auth { get; set; }

    /// <summary>
    /// Returns a stateless Auth admin client that authenticates with a secret key. Use it only from a server
    /// environment where the key stays secret.
    /// </summary>
    /// <param name="serviceKey">
    /// A secret key (<c>sb_secret_…</c>) or the legacy <c>service_role</c> key. It grants elevated,
    /// RLS-bypassing access, so only supply it from a secure server environment.
    /// </param>
    /// <returns>An admin client scoped to the supplied service key.</returns>
    /// <exception cref="System.InvalidOperationException">
    /// <see cref="SupabaseOptions.ThirdPartyAccessToken"/> is set, so the client has no Supabase Auth client.
    /// </exception>
    /// <example>
    /// <code><![CDATA[
    /// var admin = client.AdminAuth(secretKey);
    /// var user = await admin.CreateUser("someone@example.com", "a-strong-password");
    /// ]]></code>
    /// </example>
    IGotrueAdminClient<User> AdminAuth(string serviceKey);

    /// <summary>
    /// Supabase Edge Functions: invokes the functions deployed to the project.
    /// </summary>
    /// <example>
    /// <code><![CDATA[
    /// var reply = await client.Functions.Invoke("hello-world");
    /// ]]></code>
    /// </example>
    IFunctionsClient Functions { get; set; }

    /// <summary>
    /// The Database client: strongly typed queries against the project's tables and functions through PostgREST.
    /// <see cref="From{TModel}()"/> is the usual way in.
    /// </summary>
    IPostgrestClient Postgrest { get; set; }

    /// <summary>
    /// Supabase Realtime: listens to database changes, broadcasts and presence over a WebSocket. Setting it
    /// disconnects the Realtime client it replaces.
    /// </summary>
    IRealtimeClient<TSocket, TChannel> Realtime { get; set; }

    /// <summary>
    /// Supabase Storage: manages buckets and the files in them, such as photos or videos.
    /// </summary>
    /// <example>
    /// <code><![CDATA[
    /// var path = await client.Storage.From("avatars").Upload(bytes, "users/42.png");
    /// ]]></code>
    /// </example>
    IStorageClient<TBucket, TFileObject> Storage { get; set; }

    /// <summary>
    /// Starts a query on the table <typeparamref name="TModel"/> maps to. The returned table also listens to that
    /// table's changes through Realtime.
    /// </summary>
    /// <typeparam name="TModel">The model that maps to the table.</typeparam>
    /// <returns>A table to build the query on, or to listen to changes through.</returns>
    /// <example>
    /// <code><![CDATA[
    /// var response = await client.From<Todo>()
    ///     .Where(todo => todo.Done == false)
    ///     .Get();
    /// var todos = response.Models;
    /// ]]></code>
    /// </example>
    ISupabaseTable<TModel, TChannel> From<TModel>() where TModel : BaseModel, new();

    /// <summary>
    /// Starts a query on the table or view named <paramref name="tableName"/>, whose rows have the shape
    /// <typeparamref name="TModel"/> maps, so one model serves several tables with the same columns. The returned table
    /// also listens to that table's changes through Realtime. Only the name changes: the schema is still the one the
    /// model's <see cref="Supabase.Postgrest.Attributes.TableAttribute"/> or the database client selects.
    /// </summary>
    /// <remarks>
    /// The models the query returns update and delete their rows in <paramref name="tableName"/>. A model read from a
    /// Realtime change is attached without the name, so its <c>Update</c> and <c>Delete</c> act on the table its
    /// <see cref="Supabase.Postgrest.Attributes.TableAttribute"/> names: write it back through
    /// <c>From&lt;TModel&gt;(tableName)</c> instead.
    /// </remarks>
    /// <param name="tableName">
    /// The table or view to query, in place of the one <typeparamref name="TModel"/>'s
    /// <see cref="Supabase.Postgrest.Attributes.TableAttribute"/> names. It is sent as one path segment, escaped.
    /// </param>
    /// <typeparam name="TModel">The model the table's rows are read into.</typeparam>
    /// <returns>A table to build the query on, or to listen to changes through.</returns>
    /// <exception cref="System.ArgumentException"><paramref name="tableName"/> is null, empty, whitespace, <c>.</c> or <c>..</c>.</exception>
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
    ISupabaseTable<TModel, TChannel> From<TModel>(string tableName) where TModel : BaseModel, new();


    /// <summary>
    /// Restores the session that <see cref="SupabaseOptions.SessionHandler"/> persisted and refreshes it, then connects
    /// Realtime when <see cref="SupabaseOptions.AutoConnectRealtime"/> is set. With
    /// <see cref="SupabaseOptions.ThirdPartyAccessToken"/> set there is no session to restore, so it only connects Realtime.
    /// </summary>
    /// <returns>A task whose result is this client, once initialized.</returns>
    /// <example>
    /// <code><![CDATA[
    /// var client = new Supabase.Client(url, publishableKey, new SupabaseOptions { AutoConnectRealtime = true });
    /// await client.InitializeAsync();
    /// ]]></code>
    /// </example>
    Task<ISupabaseClient<TUser, TSession, TSocket, TChannel, TBucket, TFileObject>> InitializeAsync();

    /// <summary>
    /// Calls a database function (stored procedure).
    /// </summary>
    /// <param name="procedureName">The function name to call</param>
    /// <param name="parameters">The parameters to pass to the function call</param>
    /// <returns>A task whose result is the raw response; its <c>Content</c> holds the returned JSON.</returns>
    /// <exception cref="Supabase.Postgrest.Exceptions.PostgrestException">The server rejects the call.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var response = await client.Rpc("add_one", new Dictionary<string, object> { { "value", 41 } });
    /// var json = response.Content;
    /// ]]></code>
    /// </example>
    /// <remarks>
    /// To filter, order or page the rows a function returns, call <c>Postgrest.CallFunction</c> instead. Rpc stays
    /// for a function that returns a single value, a type that is not a model, or nothing.
    /// </remarks>
    Task<BaseResponse> Rpc(string procedureName, object? parameters);

    /// <summary>
    /// Calls a database function (stored procedure) and deserializes what it returns.
    /// </summary>
    /// <param name="procedureName">The function name to call</param>
    /// <param name="parameters">The parameters to pass to the function call</param>
    /// <typeparam name="TModeledResponse">The type the response body is deserialized into.</typeparam>
    /// <returns>A task whose result is the deserialized response, or the default value when the function returns nothing.</returns>
    /// <exception cref="Supabase.Postgrest.Exceptions.PostgrestException">
    /// The server rejects the call, or the response cannot be deserialized into <typeparamref name="TModeledResponse"/>.
    /// </exception>
    /// <example>
    /// <code><![CDATA[
    /// var total = await client.Rpc<int>("count_todos", null);
    /// ]]></code>
    /// </example>
    /// <remarks>
    /// To filter, order or page the rows a function returns, call <c>Postgrest.CallFunction</c> instead. Rpc stays
    /// for a function that returns a single value, a type that is not a model, or nothing.
    /// </remarks>
    Task<TModeledResponse?> Rpc<TModeledResponse>(string procedureName, object? parameters);
}
