using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Supabase.Core;
using Supabase.Extensions;
using Supabase.Functions.Interfaces;
using Supabase.Postgrest.Models;
using Supabase.Postgrest.Responses;
using Supabase.Storage;
using Supabase.Storage.Interfaces;

namespace Supabase;

/// <summary>
/// Builds standalone Supabase clients and their options from a URL and key, without the session handling of
/// <see cref="Client"/>. Requests authenticate with the key alone, or with an <c>Authorization</c> header set in
/// <see cref="SupabaseOptions.Headers"/>.
/// </summary>
public static class StatelessClient
{
    /// <summary>
    /// Builds the <see cref="Gotrue.ClientOptions"/> for an Auth client of the project.
    /// </summary>
    /// <param name="supabaseUrl">The project URL.</param>
    /// <param name="supabaseKey">The project API key, or null to send none.</param>
    /// <param name="options">Client configuration; a default <see cref="SupabaseOptions"/> is used when null.</param>
    /// <returns>The Auth client options, with the key and <see cref="SupabaseOptions.Headers"/> set as headers.</returns>
    public static Gotrue.ClientOptions GetAuthOptions(string supabaseUrl, string? supabaseKey = null, SupabaseOptions? options = null)
    {
        options ??= new SupabaseOptions();

        var headers = GetAuthHeaders(supabaseKey, options).MergeLeft(options.Headers);

        return new Gotrue.ClientOptions
        {
            Url = string.Format(options.AuthUrlFormat, supabaseUrl),
            Headers = headers,
            HttpClient = options.HttpClient,
            Proxy = options.Proxy,
            Retry = options.GotrueRetry,
            TracePropagation = options.TracePropagation,
            Logger = options.LoggerFor(Supabase.Gotrue.GotrueDiagnostics.SourceName),
            TimeProvider = options.TimeProvider,
            FlowType = options.AuthFlowType
        };
    }

    /// <summary>
    /// Builds the <see cref="Postgrest.ClientOptions"/> for a Database client of the project.
    /// </summary>
    /// <param name="supabaseKey">The project API key, or null to send none.</param>
    /// <param name="options">Client configuration; a default <see cref="SupabaseOptions"/> is used when null.</param>
    /// <returns>The Database client options, with the key and <see cref="SupabaseOptions.Headers"/> set as headers.</returns>
    public static Postgrest.ClientOptions GetRestOptions(string? supabaseKey = null, SupabaseOptions? options = null)
    {
        options ??= new SupabaseOptions();

        var headers = GetAuthHeaders(supabaseKey, options).MergeLeft(options.Headers);

        var restOptions = new Postgrest.ClientOptions
        {
            Schema = options.Schema,
            Headers = headers,
            AutoRetry = options.PostgrestAutoRetry,
            TracePropagation = options.TracePropagation,
            Logger = options.LoggerFor(Supabase.Postgrest.PostgrestDiagnostics.SourceName),
            TimeProvider = options.TimeProvider,
            Timeout = options.PostgrestTimeout,
            HttpClient = options.HttpClient,
            Proxy = options.Proxy
        };
        options.ApplyPostgrestRetry(restOptions);
        return restOptions;
    }

    /// <summary>
    /// Creates a Storage client for the project, which manages buckets and the files in them.
    /// </summary>
    /// <param name="supabaseUrl">The project URL.</param>
    /// <param name="supabaseKey">The project API key, or null to send none.</param>
    /// <param name="options">Client configuration; a default <see cref="SupabaseOptions"/> is used when null.</param>
    /// <returns>A Storage client that sends the key on every request.</returns>
    public static IStorageClient<Bucket, FileObject> Storage(string supabaseUrl, string? supabaseKey = null, SupabaseOptions? options = null)
    {
        options ??= new SupabaseOptions();

        var headers = GetAuthHeaders(supabaseKey, options).MergeLeft(options.Headers);

        return new Storage.Client(string.Format(options.StorageUrlFormat, supabaseUrl), StorageConfiguration.For(options, null), headers);
    }

    /// <summary>
    /// Creates an Edge Functions client for the project.
    /// </summary>
    /// <param name="supabaseUrl">The project URL.</param>
    /// <param name="supabaseKey">The project API key.</param>
    /// <param name="options">Client configuration; a default <see cref="SupabaseOptions"/> is used when null.</param>
    /// <returns>An Edge Functions client that sends the key on every request.</returns>
    public static IFunctionsClient Functions(string supabaseUrl, string supabaseKey, SupabaseOptions? options = null)
    {
        options ??= new SupabaseOptions();

        // See: https://github.com/supabase/supabase-js/blob/09065a65f171bc28a9fd7b831af2c24e5f1a380b/src/SupabaseClient.ts#L77-L83
        var isPlatform = new Regex(@"/(supabase\.co)|(supabase\.in)/").Match(supabaseUrl);

        string functionsUrl;
        if (isPlatform.Success)
        {
            var parts = supabaseUrl.Split('.');
            functionsUrl = $"{parts[0]}.functions.{parts[1]}.{parts[2]}";
        }
        else
        {
            functionsUrl = string.Format(options.FunctionsUrlFormat, supabaseUrl);
        }

        var headers = GetAuthHeaders(supabaseKey, options, omitApiKeyAsBearer: true).MergeLeft(options.Headers);
        var client = new Functions.Client(functionsUrl, options: new Functions.ClientOptions
        {
            HttpClient = options.HttpClient,
            Proxy = options.Proxy,
            Retry = options.FunctionsRetry,
            TracePropagation = options.TracePropagation,
            Logger = options.LoggerFor(Supabase.Functions.FunctionsDiagnostics.SourceName),
            TimeProvider = options.TimeProvider
        });
        client.GetHeaders = () => headers;

        return client;
    }

    /// <summary>
    /// Starts a query on the table <typeparamref name="T"/> maps to, through a new Database client. The returned table
    /// also listens to that table's changes through a new Realtime client.
    /// </summary>
    /// <param name="supabaseUrl">The project URL.</param>
    /// <param name="supabaseKey">The project API key.</param>
    /// <param name="options">Client configuration; a default <see cref="SupabaseOptions"/> is used when null.</param>
    /// <typeparam name="T">The model that maps to the table.</typeparam>
    /// <returns>A table to build the query on, or to listen to changes through.</returns>
    public static SupabaseTable<T> From<T>(string supabaseUrl, string supabaseKey, SupabaseOptions? options = null) where T : BaseModel, new()
    {
        options ??= new SupabaseOptions();

        var restUrl = string.Format(options.RestUrlFormat, supabaseUrl);
        var realtimeUrl = string.Format(options.RealtimeUrlFormat, supabaseUrl).Replace("http", "ws");

        var restOptions = GetRestOptions(supabaseKey, options);
        restOptions.Headers.MergeLeft(options.Headers);

        var postgrestClient = new Postgrest.Client(restUrl, restOptions);
        var realtimeClient = new Realtime.Client(realtimeUrl, GetRealtimeOptions(supabaseKey, options));

        return new SupabaseTable<T>(postgrestClient, realtimeClient);
    }

    /// <summary>
    /// The options of the Realtime client a <see cref="From{T}"/> table listens through: the key, and the
    /// transport and clock the caller chose, so a host without System.Net networking (Unity WebGL) keeps its
    /// injected HttpClient for HTTP broadcasts.
    /// </summary>
    internal static Realtime.ClientOptions GetRealtimeOptions(string supabaseKey, SupabaseOptions options) => new()
    {
        Parameters = { ApiKey = supabaseKey },
        WebSocketFactory = options.WebSocketFactory,
        TimeProvider = options.TimeProvider,
        HttpClient = options.HttpClient
    };

    /// <summary>
    /// Calls a database function (stored procedure) through a new Database client.
    /// </summary>
    /// <param name="supabaseUrl">The project URL.</param>
    /// <param name="supabaseKey">The project API key.</param>
    /// <param name="procedureName">The function name to call.</param>
    /// <param name="parameters">The parameters to pass to the function call.</param>
    /// <param name="options">Client configuration; a default <see cref="SupabaseOptions"/> is used when null.</param>
    /// <returns>A task whose result is the raw response; its <c>Content</c> holds the returned JSON.</returns>
    /// <exception cref="Supabase.Postgrest.Exceptions.PostgrestException">The server rejects the call.</exception>
    public static Task<BaseResponse> Rpc(string supabaseUrl, string supabaseKey, string procedureName, Dictionary<string, object> parameters, SupabaseOptions? options = null)
    {
        options ??= new SupabaseOptions();

        return new Postgrest.Client(string.Format(options.RestUrlFormat, supabaseUrl), GetRestOptions(supabaseKey, options)).Rpc(procedureName, parameters);
    }


    internal static Dictionary<string, string> GetAuthHeaders(string? supabaseKey, SupabaseOptions options, bool omitApiKeyAsBearer = false)
    {
        ApiKey.CheckFormat(supabaseKey);

        var headers = new Dictionary<string, string>();

        headers["X-Client-Info"] = Util.GetAssemblyVersion(typeof(Client));

        if (supabaseKey != null)
        {
            headers["apiKey"] = supabaseKey;
        }

        // In Regard To: https://github.com/supabase/supabase-csharp/issues/5
        if (options.Headers.TryGetValue("Authorization", out var header))
        {
            headers["Authorization"] = header;
        }
        // The stateless client has no session, so the key is the only Bearer candidate. A
        // new-format (opaque) key must not be sent as a Bearer token on the Edge Functions path.
        else if (!(omitApiKeyAsBearer && ApiKey.IsNewApiKey(supabaseKey)))
        {
            headers["Authorization"] = $"Bearer {supabaseKey}";
        }

        return headers;
    }
}
