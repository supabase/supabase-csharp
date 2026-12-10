using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Core.Attributes;
using Supabase.Core.Extensions;
using Supabase.Postgrest.CallFunction;
using Supabase.Postgrest.CallTypedFunction;
using Supabase.Postgrest.Common;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.Models;
using Supabase.Postgrest.QueryTableByName;
using Supabase.Postgrest.Responses;

namespace Supabase.Postgrest;

/// <inheritdoc />
[NotApplicableCapability("database.query.openapi_spec", "Not exposed: the OpenAPI description is aimed at tooling, not application code at run time. Type generation is covered by `supabase gen types`, and the document is one `GET /` request with `Accept: application/openapi+json`.")]
public class Client : IPostgrestClient
{
    /// <summary>
    /// Builds the serializer options (column-name mapping, per-column null handling and the Postgrest
    /// range/date/array converters) used for encoding and decoding Postgrest JSON responses.
    /// </summary>
    /// <param name="options">The client options whose <see cref="ClientOptions.SerializeEnumsAsStrings"/> applies, or null for the defaults.</param>
    /// <returns>A new set of serializer options.</returns>
    public static JsonSerializerOptions SerializerSettings(ClientOptions? options = null)
    {
        options ??= new ClientOptions();
        return PostgrestSerializerOptions.Build(options.SerializeEnumsAsStrings, PostgrestOperation.None);
    }

    /// <inheritdoc />
    public string BaseUrl { get; }

    /// <inheritdoc />
    public ClientOptions Options { get; }

    private readonly HttpClient? httpClient;

    /// <inheritdoc />
    public void AddRequestPreparedHandler(OnRequestPreparedEventHandler handler) =>
        Hooks.Instance.AddRequestPreparedHandler(handler);

    /// <inheritdoc />
    public void RemoveRequestPreparedHandler(OnRequestPreparedEventHandler handler) =>
        Hooks.Instance.AddRequestPreparedHandler(handler);

    /// <inheritdoc />
    public void ClearRequestPreparedHandlers() =>
        Hooks.Instance.ClearRequestPreparedHandlers();

    /// <inheritdoc />
    [Obsolete("The debug handler is replaced by OpenTelemetry-compatible diagnostics: subscribe to the ActivitySource and Meter named \"supabase.postgrest\". This member will be removed in a future major version.")]
    public void AddDebugHandler(IPostgrestDebugger.DebugEventHandler handler) =>
        Debugger.Instance.AddDebugHandler(handler);

    /// <inheritdoc />
    [Obsolete("The debug handler is replaced by OpenTelemetry-compatible diagnostics: subscribe to the ActivitySource and Meter named \"supabase.postgrest\". This member will be removed in a future major version.")]
    public void RemoveDebugHandler(IPostgrestDebugger.DebugEventHandler handler) =>
        Debugger.Instance.RemoveDebugHandler(handler);

    /// <inheritdoc />
    [Obsolete("The debug handler is replaced by OpenTelemetry-compatible diagnostics: subscribe to the ActivitySource and Meter named \"supabase.postgrest\". This member will be removed in a future major version.")]
    public void ClearDebugHandlers() => Debugger.Instance.ClearDebugHandlers();

    /// <summary>
    /// Function that can be set to return dynamic headers.
    /// 
    /// Headers specified in the constructor options will ALWAYS take precedence over headers returned by this function.
    /// </summary>
    public Func<Dictionary<string, string>>? GetHeaders { get; set; }

    /// <summary>
    /// Creates a client for a PostgREST API. No request is sent until a query or function call runs.
    /// </summary>
    /// <param name="baseUrl">The PostgREST API URL, such as <c>http://localhost:3000</c>, without a trailing slash.</param>
    /// <param name="options">Optional client configuration.</param>
    public Client(string baseUrl, ClientOptions? options = null)
    {
        this.BaseUrl = baseUrl;
        this.Options = options ?? new ClientOptions();
        this.httpClient = Helpers.ResolveHttpClient(this.Options);
    }


    /// <inheritdoc />
    [ImplementedCapability("database.query.from_table")]
    [PartialCapability("database.generated_types.typed_queries", "Generate with `supabase gen types --lang json | dotnet tool run supabase-typegen` until the CLI registers `--lang csharp`. Computed fields and computed relationships are not generated yet.")]
    public IPostgrestTable<T> Table<T>() where T : BaseModel, new() =>
        new Table<T>(this.BaseUrl, SerializerSettings(this.Options), this.Options)
        {
            GetHeaders = this.GetHeaders
        };

    /// <inheritdoc />
    public IPostgrestTable<T> From<T>(string tableName) where T : BaseModel, new() =>
        new Table<T>(this.BaseUrl, tableName, SerializerSettings(this.Options), this.Options)
        {
            GetHeaders = this.GetHeaders
        };

    /// <inheritdoc />
    public IPostgrestTableWithCache<T> Table<T>(IPostgrestCacheProvider cacheProvider)
        where T : BaseModel, new() =>
        new TableWithCache<T>(this.BaseUrl, cacheProvider, SerializerSettings(this.Options), this.Options)
        {
            GetHeaders = this.GetHeaders
        };

    /// <inheritdoc />
    [ImplementedCapability("database.query.schema_selection")]
    public IPostgrestClient WithSchema(string schema) => this.Derive(this.Options.ScopedTo(schema ?? throw new ArgumentNullException(nameof(schema))));

    /// <inheritdoc />
    [ImplementedCapability("database.configuration.access_token")]
    public IPostgrestClient WithAccessToken(string accessToken)
    {
        var options = this.Options.Copy();
        options.FixedAccessToken = accessToken ?? throw new ArgumentNullException(nameof(accessToken));
        options.RetrieveAccessToken = null;
        return this.Derive(options);
    }

    /// <inheritdoc />
    [ImplementedCapability("database.configuration.access_token")]
    public IPostgrestClient WithAccessToken(Func<CancellationToken, Task<string?>> retrieveAccessToken)
    {
        var options = this.Options.Copy();
        options.RetrieveAccessToken = retrieveAccessToken ?? throw new ArgumentNullException(nameof(retrieveAccessToken));
        options.FixedAccessToken = null;
        return this.Derive(options);
    }

    private Client Derive(ClientOptions options) =>
        new(this.BaseUrl, options) { GetHeaders = this.GetHeaders };

    /// <inheritdoc />
    public T Attach<T>(T model) where T : BaseModel
    {
        model.AttachTo(this.BaseUrl, this.Options, this.GetHeaders);
        return model;
    }

    /// <inheritdoc />
    public T Attach<T>(T model, string tableName) where T : BaseModel
    {
        model.AttachTo(this.BaseUrl, this.Options, this.GetHeaders, RelationName.Of(tableName));
        return model;
    }


    /// <inheritdoc />
    [ImplementedCapability("database.query.rpc")]
    public IPostgrestFunctionCall<TModel> CallFunction<TModel>(string functionName, object? parameters = null)
        where TModel : BaseModel, new() =>
        new FunctionCall<TModel>(FunctionName.Of(functionName), parameters, this.BaseUrl, this.httpClient,
            SerializerSettings(this.Options), this.Options, this.GetHeaders);

    /// <inheritdoc />
    [PartialCapability("database.generated_types.typed_rpc", "Generate with `supabase gen types --lang json | dotnet tool run supabase-typegen` until the CLI registers `--lang csharp`. Overloads PostgREST cannot resolve, functions that take a row or an unnamed json body, and functions that return a single row are not generated.")]
    public IPostgrestFunctionCall<TModel> CallFunction<TModel>(IPostgrestRowsFunction<TModel> function)
        where TModel : BaseModel, new()
    {
        var called = TypedFunction.Of(function);
        var options = called.OptionsFrom(this.Options);
        return new FunctionCall<TModel>(called.Name, called.Arguments, this.BaseUrl, this.httpClient,
            SerializerSettings(options), options, this.GetHeaders);
    }

    /// <inheritdoc />
    [PartialCapability("database.generated_types.typed_rpc", "Generate with `supabase gen types --lang json | dotnet tool run supabase-typegen` until the CLI registers `--lang csharp`. Overloads PostgREST cannot resolve, functions that take a row or an unnamed json body, and functions that return a single row are not generated.")]
    public async Task<TResult> CallFunctionAsync<TResult>(IPostgrestFunction<TResult> function,
        CancellationToken cancellationToken = default)
    {
        var called = TypedFunction.Of(function);
        var response = await this.Send(called, cancellationToken).ConfigureAwait(false);
        return string.IsNullOrEmpty(response.Content)
            ? default!
            : Helpers.DeserializeBody<TResult>(response, SerializerSettings(called.OptionsFrom(this.Options)))!;
    }

    /// <inheritdoc />
    [PartialCapability("database.generated_types.typed_rpc", "Generate with `supabase gen types --lang json | dotnet tool run supabase-typegen` until the CLI registers `--lang csharp`. Overloads PostgREST cannot resolve, functions that take a row or an unnamed json body, and functions that return a single row are not generated.")]
    public Task ExecuteFunctionAsync(IPostgrestFunction function, CancellationToken cancellationToken = default) =>
        this.Send(TypedFunction.Of(function), cancellationToken);

    private Task<BaseResponse> Send(TypedFunction function, CancellationToken cancellationToken)
    {
        var options = function.OptionsFrom(this.Options);
        var serializerSettings = SerializerSettings(options);
        return Helpers.MakeRequestAsync(options, this.httpClient, HttpMethod.Post,
            PostgrestCall.ToTypedFunction(function.Name.Value), null, $"{this.BaseUrl}/rpc/{function.Name.Segment}",
            serializerSettings, FunctionArguments.From(function.Arguments, serializerSettings),
            this.FunctionHeaders(options), cancellationToken);
    }

    private Dictionary<string, string> FunctionHeaders(ClientOptions options)
    {
        var headers = Helpers.PrepareRequestHeaders(HttpMethod.Post, new Dictionary<string, string>(options.Headers), options);
        return this.GetHeaders == null ? headers : this.GetHeaders().MergeLeft(headers);
    }

    /// <inheritdoc />
    public async Task<TModeledResponse?> Rpc<TModeledResponse>(string procedureName, object? parameters = null)
    {
        var response = await this.Invoke(procedureName, parameters, PostgrestCall.ToTypedFunction(procedureName)).ConfigureAwait(false);

        return string.IsNullOrEmpty(response.Content) ? default : Helpers.DeserializeBody<TModeledResponse>(response, SerializerSettings(this.Options));
    }

    /// <inheritdoc />
    public Task<BaseResponse> Rpc(string procedureName, object? parameters = null) =>
        this.Invoke(procedureName, parameters, PostgrestCall.ToFunction(procedureName));

    private Task<BaseResponse> Invoke(string procedureName, object? parameters, PostgrestCall call)
    {
        // Build Uri
        var builder = new UriBuilder($"{this.BaseUrl}/rpc/{procedureName}");

        var canonicalUri = builder.Uri.ToString();

        var serializerSettings = SerializerSettings(this.Options);

        // Prepare parameters
        var data = FunctionArguments.From(parameters, serializerSettings);

        // Send request
        var request =
            Helpers.MakeRequestAsync(this.Options, this.httpClient, HttpMethod.Post, call, null, canonicalUri, serializerSettings, data,
                this.FunctionHeaders(this.Options));
        return request;
    }
}
