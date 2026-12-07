using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Supabase.Core;
using Supabase.Core.Attributes;
using Supabase.Functions.Interfaces;
using Supabase.Gotrue;
using Supabase.Gotrue.Interfaces;
using Supabase.Interfaces;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.Models;
using Supabase.Postgrest.Responses;
using Supabase.Realtime;
using Supabase.Realtime.Interfaces;
using Supabase.Storage;
using Supabase.Storage.Interfaces;
using Supabase.ThirdPartyAuth;
using static Supabase.Gotrue.Constants;

namespace Supabase;

/// <summary>
/// A class representing the Supabase Client, coordinating between all child APIs
/// </summary>
public class Client : ISupabaseClient<User, Session, RealtimeSocket, RealtimeChannel, Bucket, FileObject>
{
    /// <summary>
    /// Supabase Auth allows you to create and manage user sessions for access to data that is secured by access policies.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// <see cref="SupabaseOptions.ThirdPartyAccessToken"/> is set, so the client has no Supabase Auth client.
    /// </exception>
    public IGotrueClient<User, Session> Auth
    {
        get => this.OwnAuth;
        set
        {
            this.OwnAuth.RemoveStateChangedListener(this.Auth_StateChanged);
            this.auth = value;
            value.AddStateChangedListener(this.Auth_StateChanged);
        }
    }

    private IGotrueClient<User, Session>? auth;

    private IGotrueClient<User, Session> OwnAuth => this.auth ?? throw ThirdPartyAuthorization.AuthDisabled();

    /// <summary>
    /// Returns a Stateless Gotrue Admin client given a service_key JWT. This should really only be accessed from a
    /// server environment where a private service_key would remain secure.
    /// </summary>
    /// <param name="serviceKey">
    /// A secret key (<c>sb_secret_…</c>) or the legacy <c>service_role</c> key. It grants elevated,
    /// RLS-bypassing access, so only supply it from a secure server environment.
    /// </param>
    /// <returns>An admin client scoped to the supplied service key.</returns>
    /// <exception cref="InvalidOperationException">
    /// <see cref="SupabaseOptions.ThirdPartyAccessToken"/> is set, so the client has no Supabase Auth client.
    /// </exception>
    public IGotrueAdminClient<User> AdminAuth(string serviceKey) =>
        this.auth is null ? throw ThirdPartyAuthorization.AuthDisabled() : this.AdminClientFor(serviceKey);

    private AdminClient AdminClientFor(string serviceKey) =>
        new AdminClient(serviceKey, new Gotrue.ClientOptions
        {
            Url = string.Format(this.options.AuthUrlFormat, this.supabaseUrl),
            AutoRefreshToken = this.options.AutoRefreshToken,
            HttpClient = this.options.HttpClient,
            Proxy = this.options.Proxy,
            Retry = this.options.GotrueRetry,
            TracePropagation = this.options.TracePropagation,
            Logger = this.options.LoggerFor(GotrueDiagnostics.SourceName),
            TimeProvider = this.options.TimeProvider
        })
        {
            GetHeaders = () => this.GetAuthHeaders(),
        };

    /// <summary>
    /// Supabase Realtime allows for realtime feedback on database changes.
    /// </summary>
    public IRealtimeClient<RealtimeSocket, RealtimeChannel> Realtime
    {
        get => this.realtime;
        set
        {
            // Disconnect from previous RealtimeSocket (if applicable)
            this.realtime.Disconnect();
            this.realtime = value;
        }
    }

    private IRealtimeClient<RealtimeSocket, RealtimeChannel> realtime;

    /// <summary>
    /// Supabase Edge functions allow you to deploy and invoke edge functions.
    /// </summary>
    public IFunctionsClient Functions
    {
        get => this.functions;
        set => this.functions = value;
    }

    private IFunctionsClient functions;

    /// <summary>
    /// Supabase Postgrest allows for strongly typed REST interactions with your database.
    /// </summary>
    public IPostgrestClient Postgrest
    {
        get => this.postgrest;
        set => this.postgrest = value;
    }

    private IPostgrestClient postgrest;

    /// <summary>
    /// Supabase Storage allows you to manage user-generated content, such as photos or videos.
    /// </summary>
    public IStorageClient<Bucket, FileObject> Storage
    {
        get => this.storage;
        set => this.storage = value;
    }

    private IStorageClient<Bucket, FileObject> storage;

    private readonly string? supabaseUrl;
    private readonly string? supabaseKey;
    private readonly SupabaseOptions options;

    /// <summary>
    /// Constructor supplied for dependency injection support. The children are used as provided; the
    /// caller is responsible for wiring their auth headers (unlike the url/key constructor, which
    /// builds and wires them itself).
    /// </summary>
    /// <param name="auth">The Gotrue (auth) client.</param>
    /// <param name="realtime">The Realtime client; its <c>Options.PostgrestClient</c> is set to <paramref name="postgrest"/>.</param>
    /// <param name="functions">The Edge Functions client.</param>
    /// <param name="postgrest">The Postgrest (database) client.</param>
    /// <param name="storage">The Storage client.</param>
    /// <param name="options">Client configuration.</param>
    public Client(IGotrueClient<User, Session> auth, IRealtimeClient<RealtimeSocket, RealtimeChannel> realtime,
        IFunctionsClient functions, IPostgrestClient postgrest, IStorageClient<Bucket, FileObject> storage,
        SupabaseOptions options)
    {
        this.auth = auth;
        this.realtime = realtime;
        this.functions = functions;
        this.postgrest = postgrest;
        this.storage = storage;
        this.options = options;
        this.realtime.Options.PostgrestClient = this.postgrest;
    }

    /// <summary>
    /// Creates a new Supabase Client.
    /// </summary>
    /// <param name="supabaseUrl">
    /// The project URL from <b>Settings → API</b>, e.g. <c>https://xyzcompany.supabase.co</c>. The
    /// service URLs (auth, rest, realtime, storage, functions) are derived from it.
    /// </param>
    /// <param name="supabaseKey">
    /// The project API key. Use a publishable key (<c>sb_publishable_…</c>) or the legacy public
    /// (anon) key for client-side apps; a secret key (<c>sb_secret_…</c>) or the legacy
    /// <c>service_role</c> key only in trusted server-side contexts, as it bypasses RLS. New-format
    /// (<c>sb_…</c>) keys are opaque, not JWTs, and are sent on the <c>apikey</c> header.
    /// </param>
    /// <param name="options">Client configuration; a default <see cref="SupabaseOptions"/> is used when null.</param>
    public Client(string supabaseUrl, string? supabaseKey, SupabaseOptions? options = null)
    {
        this.supabaseUrl = supabaseUrl;
        this.supabaseKey = supabaseKey;
        this.options = options ?? new SupabaseOptions();

        ApiKey.CheckFormat(supabaseKey);
        ThirdPartyAuthorization.RejectConflictingAuthorizationHeader(this.options);
        var thirdPartyAccessToken = this.options.ThirdPartyAccessToken;

        var authUrl = string.Format(this.options.AuthUrlFormat, supabaseUrl);
        var restUrl = string.Format(this.options.RestUrlFormat, supabaseUrl);
        var realtimeUrl = string.Format(this.options.RealtimeUrlFormat, supabaseUrl).Replace("http", "ws");
        var storageUrl = string.Format(this.options.StorageUrlFormat, supabaseUrl);
        var schema = this.options.Schema;

        // See: https://github.com/supabase/supabase-js/blob/09065a65f171bc28a9fd7b831af2c24e5f1a380b/src/SupabaseClient.ts#L77-L83
        var isPlatform = new Regex(@"(supabase\.co)|(supabase\.in)").Match(supabaseUrl);

        string? functionsUrl;
        if (isPlatform.Success)
        {
            var parts = supabaseUrl.Split('.');
            functionsUrl = $"{parts[0]}.functions.{parts[1]}.{parts[2]}";
        }
        else
        {
            functionsUrl = string.Format(this.options.FunctionsUrlFormat, supabaseUrl);
        }

        this.auth = thirdPartyAccessToken is null ? this.SupabaseAuth(authUrl) : null;
        var postgrestOptions = new Postgrest.ClientOptions
        {
            Schema = schema,
            AutoRetry = this.options.PostgrestAutoRetry,
            TracePropagation = this.options.TracePropagation,
            Logger = this.options.LoggerFor(Supabase.Postgrest.PostgrestDiagnostics.SourceName),
            TimeProvider = this.options.TimeProvider,
            Timeout = this.options.PostgrestTimeout,
            HttpClient = this.options.HttpClient,
            Proxy = this.options.Proxy,
            RetrieveAccessToken = thirdPartyAccessToken
        };
        this.options.ApplyPostgrestRetry(postgrestOptions);
        this.postgrest = new Postgrest.Client(restUrl, postgrestOptions);
        this.postgrest.GetHeaders = () => this.GetAuthHeaders();

        // Init Realtime

        var realtimeOptions = new Realtime.ClientOptions
        {
            Parameters = { ApiKey = this.supabaseKey },
            PostgrestClient = this.postgrest,
            WebSocketFactory = this.options.WebSocketFactory,
            HttpClient = this.options.HttpClient,
            TracePropagation = this.options.TracePropagation,
            Proxy = this.options.Proxy,
            Logger = this.options.LoggerFor(Supabase.Realtime.RealtimeLogging.Category),
            TimeProvider = this.options.TimeProvider,
            RetrieveAccessToken = ThirdPartyAuthorization.RealtimeAccessToken(thirdPartyAccessToken, this.supabaseKey)
        };
        this.realtime = new Realtime.Client(realtimeUrl, realtimeOptions);
        this.realtime.GetHeaders = this.GetRealtimeHeaders;
        this.functions = new Functions.Client(functionsUrl, options: new Functions.ClientOptions
        {
            HttpClient = this.options.HttpClient,
            Proxy = this.options.Proxy,
            Retry = this.options.FunctionsRetry,
            TracePropagation = this.options.TracePropagation,
            Logger = this.options.LoggerFor(Supabase.Functions.FunctionsDiagnostics.SourceName),
            TimeProvider = this.options.TimeProvider,
            RetrieveAccessToken = thirdPartyAccessToken
        });
        // Edge Functions must not receive a new-format (opaque) API key on the Authorization
        // header — the gateway would try to parse it as a JWT and reject the request.
        this.functions.GetHeaders = () => this.GetAuthHeaders(omitApiKeyAsBearer: true);
        this.storage = new Storage.Client(storageUrl, StorageConfiguration.For(this.options, thirdPartyAccessToken));
        this.storage.GetHeaders = () => this.GetAuthHeaders();
    }

    private IGotrueClient<User, Session> SupabaseAuth(string authUrl)
    {
        var supabaseAuth = new Gotrue.Client(new Gotrue.ClientOptions
        {
            Url = authUrl,
            AutoRefreshToken = this.options.AutoRefreshToken,
            HttpClient = this.options.HttpClient,
            Proxy = this.options.Proxy,
            Retry = this.options.GotrueRetry,
            TracePropagation = this.options.TracePropagation,
            Logger = this.options.LoggerFor(GotrueDiagnostics.SourceName),
            TimeProvider = this.options.TimeProvider,
            FlowType = this.options.AuthFlowType
        });
        supabaseAuth.SetPersistence(this.options.SessionHandler);
        supabaseAuth.AddStateChangedListener(this.Auth_StateChanged);
        supabaseAuth.GetHeaders = () => this.GetAuthHeaders();
        return supabaseAuth;
    }

    /// <summary>
    /// Restores the session persisted by <see cref="SupabaseOptions.SessionHandler"/>, refreshes it, and connects to realtime (if `options.AutoConnectRealtime` is set).
    /// With <see cref="SupabaseOptions.ThirdPartyAccessToken"/> set there is no session to restore, so it only connects to realtime.
    /// </summary>
    public async Task<ISupabaseClient<User, Session, RealtimeSocket, RealtimeChannel, Bucket, FileObject>>
        InitializeAsync()
    {
        if (this.auth is not null)
            await RestoreSessionAsync(this.auth).ConfigureAwait(false);

        if (this.options.AutoConnectRealtime)
            await this.Realtime.ConnectAsync().ConfigureAwait(false);

        return this;
    }

    private static async Task RestoreSessionAsync(IGotrueClient<User, Session> supabaseAuth)
    {
        if (supabaseAuth.CurrentSession == null)
            await supabaseAuth.LoadSessionAsync().ConfigureAwait(false);
        await supabaseAuth.RetrieveSessionAsync().ConfigureAwait(false);
    }

    private void Auth_StateChanged(object sender, AuthState e)
    {
        switch (e)
        {
            // Pass new Auth down to Realtime
            // Ref: https://github.com/supabase-community/supabase-csharp/issues/12
            case AuthState.SignedIn:
            case AuthState.TokenRefreshed:
            case AuthState.UserUpdated:
            case AuthState.MfaChallengeVerified:
                if (this.Auth.CurrentSession?.AccessToken != null)
                    this.Realtime.SetAuth(this.Auth.CurrentSession.AccessToken);
                break;
            // Go back to the API key and remove Realtime subscriptions on sign-out.
            case AuthState.SignedOut:
                this.Realtime.SetAuth(this.supabaseKey!);
                this.Realtime.Subscriptions.Values?.ToList().ForEach(subscription => subscription.Unsubscribe());
                break;
            case AuthState.PasswordRecovery:
            case AuthState.Shutdown: break;
            default: throw new ArgumentOutOfRangeException(nameof(e), e, null);
        }
    }

    /// <summary>
    /// Gets the Postgrest client to prepare for a query.
    /// </summary>
    /// <typeparam name="TModel"></typeparam>
    /// <returns></returns>
    [ImplementedCapability("database.query.from_table")]
    public ISupabaseTable<TModel, RealtimeChannel> From<TModel>() where TModel : BaseModel, new() =>
        new SupabaseTable<TModel>(this.Postgrest, this.Realtime);

    /// <inheritdoc />
    public Task<BaseResponse> Rpc(string procedureName, object? parameters) => this.postgrest.Rpc(procedureName, parameters);

    /// <inheritdoc />
    public Task<TModeledResponse?> Rpc<TModeledResponse>(string procedureName, object? parameters) => this.postgrest.Rpc<TModeledResponse>(procedureName, parameters);

    private Dictionary<string, string> GetRealtimeHeaders()
    {
        var headers = this.GetAuthHeaders();
        if (!this.DeveloperSetAuthorization)
            headers.Remove("Authorization");
        return headers;
    }

    private bool DeveloperSetAuthorization => this.options.Headers.ContainsKey("Authorization");

    /// <summary>
    /// Produces a dictionary of Headers that will be supplied to child clients.
    /// </summary>
    /// <param name="omitApiKeyAsBearer">
    /// When true, a new-format (opaque) API key is not used as the <c>Authorization: Bearer</c>
    /// stand-in for an absent session — only the <c>apikey</c> header carries it. Used by the Edge
    /// Functions path, whose gateway rejects opaque keys parsed as a JWT.
    /// </param>
    [ImplementedCapability("client.authentication_integration.cross_client_token_sync", "Umbrella Client listens to auth state changes and injects the current JWT into every sub-client via a shared GetAuthHeaders callback.")]
    internal Dictionary<string, string> GetAuthHeaders(bool omitApiKeyAsBearer = false)
    {
        var headers = CaseInsensitiveHeaders();
        headers["X-Client-Info"] = Util.GetAssemblyVersion(typeof(Client));

        if (this.supabaseKey != null)
            headers["apiKey"] = this.supabaseKey;

        // In Regard To: https://github.com/supabase/supabase-csharp/issues/5
        if (this.options.Headers.TryGetValue("Authorization", out var header))
        {
            headers["Authorization"] = header;
        }
        else
        {
            var accessToken = this.auth?.CurrentSession?.AccessToken;
            if (accessToken != null)
                headers["Authorization"] = $"Bearer {accessToken}";
            else if (!(omitApiKeyAsBearer && ApiKey.IsNewApiKey(this.supabaseKey)))
                headers["Authorization"] = $"Bearer {this.supabaseKey}";
        }

        // Add supplied headers from `ClientOptions` by developer
        foreach (var kvp in this.options.Headers)
            headers[kvp.Key] = kvp.Value;

        return headers;
    }

    private static Dictionary<string, string> CaseInsensitiveHeaders() => new(StringComparer.OrdinalIgnoreCase);
}
