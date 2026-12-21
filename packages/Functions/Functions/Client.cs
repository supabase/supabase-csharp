using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using Supabase.Core.Attributes;
using Supabase.Core.ClientIdentification;
using Supabase.Core.Diagnostics;
using Supabase.Core.Http;
using Supabase.Functions.Exceptions;
using Supabase.Functions.Interfaces;

[assembly: InternalsVisibleTo("Functions.Tests")]

namespace Supabase.Functions;

/// <summary>
/// Invokes Supabase Edge Functions over HTTP. See <see cref="IFunctionsClient"/>.
/// </summary>
public partial class Client : IFunctionsClient
{
    /// <summary>
    /// Serialization settings tuned to match the previous Newtonsoft.Json behavior: case-insensitive
    /// property matching on deserialize, and relaxed escaping so characters such as '+', '&amp;' and
    /// non-ASCII are written literally rather than as \u escapes.
    /// </summary>
    private static readonly JsonSerializerOptions SerializerOptions = new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly HttpClient httpClient;
    private readonly string baseUrl;
    private readonly FunctionRegion region;
    private string? token;

    /// <summary>
    /// Returns headers to send with every invocation. Headers in <see cref="InvokeFunctionOptions.Headers"/> take
    /// precedence over the ones it returns, and a bearer token replaces any Authorization it returns.
    /// </summary>
    public Func<Dictionary<string, string>>? GetHeaders { get; set; }

    /// <summary>The options this client was constructed with.</summary>
    public ClientOptions Options { get; }

    /// <summary>
    /// Creates a client for the Edge Functions at <paramref name="baseUrl"/>.
    /// </summary>
    /// <param name="baseUrl">The Functions URL, such as <c>https://&lt;project-ref&gt;.supabase.co/functions/v1</c>.</param>
    /// <param name="region">
    /// The region invocations run in unless their options name one. Null means <see cref="FunctionRegion.Any"/>.
    /// </param>
    /// <param name="options">The HTTP transport settings. Null uses the defaults.</param>
    public Client(string baseUrl, FunctionRegion? region = null, ClientOptions? options = null)
    {
        this.baseUrl = baseUrl;
        this.region = region ?? FunctionRegion.Any;
        this.Options = options ?? new ClientOptions();
        this.httpClient = this.Options.HttpClient ?? DefaultHttpClientFactory.Create(Timeout.InfiniteTimeSpan, this.Options.Proxy);
    }

    /// <inheritdoc />
    [ImplementedCapability("functions.invocation.auth_token")]
    public void SetAuth(string token) => this.token = token;

    /// <summary>
    /// Invokes a function and returns its response content, read in full, to read as a string, a stream or bytes.
    /// </summary>
    /// <param name="functionName">The name of the function, appended to the client's base URL.</param>
    /// <param name="token">
    /// The bearer token for this call. When null, the client uses <see cref="ClientOptions.RetrieveAccessToken"/>
    /// or the token set with <see cref="SetAuth"/>.
    /// </param>
    /// <param name="options">The body, headers, method, region and timeout of the call. Null uses the defaults.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task whose result is the response content.</returns>
    /// <exception cref="FunctionsException">
    /// The function returns a non-success status code, or the Edge Functions relay returns an error in its place.
    /// </exception>
    /// <exception cref="TaskCanceledException">The request takes longer than <see cref="InvokeFunctionOptions.HttpTimeout"/>.</exception>
    /// <seealso cref="IFunctionsClient.RawInvoke"/>
    [ImplementedCapability("functions.invocation.invoke", "Three return shapes — string, deserialized T, and raw HttpContent.")]
    public async Task<HttpContent> RawInvoke(
        string functionName,
        string? token = null,
        InvokeFunctionOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        var url = $"{this.baseUrl}/{functionName}";

        return (await this.HandleRequest(functionName, url, token, options, cancellationToken).ConfigureAwait(false)).Content;
    }

    /// <summary>
    /// Invokes a function and returns a successful response as soon as its headers arrive, so the body can be read
    /// as it streams. <see cref="InvokeFunctionOptions.HttpTimeout"/> covers the request and any error body.
    /// </summary>
    /// <param name="functionName">The name of the function, appended to the client's base URL.</param>
    /// <param name="token">
    /// The bearer token for this call. When null, the client uses <see cref="ClientOptions.RetrieveAccessToken"/>
    /// or the token set with <see cref="SetAuth"/>.
    /// </param>
    /// <param name="options">The body, headers, method, region and timeout of the call. Null uses the defaults.</param>
    /// <param name="cancellationToken">Cancels the request and error-body reads. Cancel successful body reads separately.</param>
    /// <returns>A task whose result is the response, which the caller must dispose.</returns>
    /// <exception cref="FunctionsException">
    /// The function returns a non-success status code, or the Edge Functions relay returns an error in its place.
    /// </exception>
    /// <exception cref="TaskCanceledException">The request takes longer than <see cref="InvokeFunctionOptions.HttpTimeout"/>.</exception>
    /// <seealso cref="IFunctionsClient.InvokeStream"/>
    [ImplementedCapability("functions.invocation.streaming_response", "InvokeStream returns response bodies for incremental reading.")]
    public Task<HttpResponseMessage> InvokeStream(
        string functionName,
        string? token = null,
        InvokeFunctionOptions? options = null,
        CancellationToken cancellationToken = default
    ) => this.HandleRequest(functionName, $"{this.baseUrl}/{functionName}", token, options, cancellationToken, HttpCompletionOption.ResponseHeadersRead);

    /// <summary>
    /// Invokes a function and reads its response body as a string.
    /// </summary>
    /// <param name="functionName">The name of the function, appended to the client's base URL.</param>
    /// <param name="token">
    /// The bearer token for this call. When null, the client uses <see cref="ClientOptions.RetrieveAccessToken"/>
    /// or the token set with <see cref="SetAuth"/>.
    /// </param>
    /// <param name="options">The body, headers, method, region and timeout of the call. Null uses the defaults.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task whose result is the response body.</returns>
    /// <exception cref="FunctionsException">
    /// The function returns a non-success status code, or the Edge Functions relay returns an error in its place.
    /// </exception>
    /// <exception cref="TaskCanceledException">The request takes longer than <see cref="InvokeFunctionOptions.HttpTimeout"/>.</exception>
    /// <seealso cref="IFunctionsClient.Invoke(string, string, InvokeFunctionOptions, CancellationToken)"/>
    [ImplementedCapability("functions.invocation.invoke", "Three return shapes — string, deserialized T, and raw HttpContent.")]
    [ImplementedCapability("functions.invocation.request_cancellation", "Every invoke method (Invoke/Invoke<T>/RawInvoke/InvokeStream) accepts a CancellationToken.")]
    public async Task<string> Invoke(
        string functionName,
        string? token = null,
        InvokeFunctionOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        var url = $"{this.baseUrl}/{functionName}";
        var response = await this.HandleRequest(functionName, url, token, options, cancellationToken).ConfigureAwait(false);

        return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Invokes a function and deserializes its JSON response body into <typeparamref name="T"/>.
    /// </summary>
    /// <param name="functionName">The name of the function, appended to the client's base URL.</param>
    /// <param name="token">
    /// The bearer token for this call. When null, the client uses <see cref="ClientOptions.RetrieveAccessToken"/>
    /// or the token set with <see cref="SetAuth"/>.
    /// </param>
    /// <param name="options">The body, headers, method, region and timeout of the call. Null uses the defaults.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <typeparam name="T">The type the response body is deserialized into.</typeparam>
    /// <returns>A task whose result is the deserialized body, or null when the body is empty.</returns>
    /// <exception cref="FunctionsException">
    /// The function returns a non-success status code, or the Edge Functions relay returns an error in its place.
    /// </exception>
    /// <exception cref="TaskCanceledException">The request takes longer than <see cref="InvokeFunctionOptions.HttpTimeout"/>.</exception>
    /// <exception cref="System.Text.Json.JsonException">The response body is not valid JSON for <typeparamref name="T"/>.</exception>
    /// <seealso cref="IFunctionsClient.Invoke{T}"/>
    public async Task<T?> Invoke<T>(
        string functionName,
        string? token = null,
        InvokeFunctionOptions? options = null,
        CancellationToken cancellationToken = default
    )
        where T : class
    {
        var url = $"{this.baseUrl}/{functionName}";
        var response = await this.HandleRequest(functionName, url, token, options, cancellationToken).ConfigureAwait(false);

        var content = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

        return string.IsNullOrEmpty(content) ? default : JsonSerializer.Deserialize<T>(content, SerializerOptions);
    }

    private async Task<string?> ResolveBearerTokenAsync(string? invocationToken, InvokeFunctionOptions options, CancellationToken cancellationToken)
    {
        if (invocationToken is not null)
            return invocationToken;

        if (this.Options.RetrieveAccessToken is null)
            return this.token;

        if (CarriesAuthorization(options.Headers))
            return null;

        return await this.Options.RetrieveAccessToken(cancellationToken).ConfigureAwait(false) ?? this.token;
    }

    private static bool CarriesAuthorization(Dictionary<string, string> headers) =>
        headers.Keys.Any(key => string.Equals(key, "Authorization", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Internal request handling
    /// </summary>
    /// <param name="functionName"></param>
    /// <param name="url"></param>
    /// <param name="token"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <param name="completionOption"></param>
    /// <returns></returns>
    /// <exception cref="FunctionsException"></exception>
    private async Task<HttpResponseMessage> HandleRequest(
        string functionName,
        string url,
        string? token = null,
        InvokeFunctionOptions? options = null,
        CancellationToken cancellationToken = default,
        HttpCompletionOption completionOption = HttpCompletionOption.ResponseContentRead
    )
    {
        options ??= new InvokeFunctionOptions();

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var header in (this.GetHeaders?.Invoke() ?? new Dictionary<string, string>()).Concat(options.Headers))
            headers[header.Key] = header.Value;

        var bearerToken = await this.ResolveBearerTokenAsync(token, options, cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrEmpty(bearerToken))
        {
            headers["Authorization"] = $"Bearer {bearerToken}";
        }

        var region = options.FunctionRegion ?? this.region;
        if (region != FunctionRegion.Any)
        {
            headers["x-region"] = region.ToString();
        }

        var uri = BuildUri(url);

        using var activity = FunctionsInstrumentation.StartInvokeActivity(options.HttpMethod, uri, functionName);

        using var timeoutCts = this.Options.TimeProvider.CreateCancellationTokenSource(options.HttpTimeout);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

        try
        {
            var response = await RetryExecutor.SendAsync(this.httpClient, () => BuildRequestMessage(options, headers, uri), RetryRule.Of(this.Options.Retry), null,
                FunctionsInstrumentation.AttemptsOf(functionName), this.Options.TracePropagation, this.Options.Logger, this.Options.TimeProvider, completionOption, linkedCts.Token).ConfigureAwait(false);
            var isRelayError = response.Headers.Contains(FunctionsInstrumentation.RelayErrorHeader);
            activity.SetHttpResponseTags((int) response.StatusCode);

            if (response.IsSuccessStatusCode && !isRelayError)
                return response;

            // A relay error is a failure even when the status code is a success, so it is not
            // covered by SetHttpResponseTags' status-code check above.
            if (isRelayError)
            {
                activity?.SetTag("error.type", FunctionsInstrumentation.RelayErrorHeader);
                activity?.SetStatus(ActivityStatusCode.Error);
            }

            var content = completionOption == HttpCompletionOption.ResponseContentRead
                ? await response.Content.ReadAsStringAsync().ConfigureAwait(false)
                : await BufferErrorBody(response, linkedCts.Token).ConfigureAwait(false);
            var exception = new FunctionsException(content)
            {
                Content = content,
                Response = response,
                StatusCode = (int) response.StatusCode,
            }.WithTraceIdOf(response.RequestMessage);
            exception.AddReason();
            throw exception;
        }
        // Stryker disable once Logical : the operators differ only when the caller cancels at the instant the timeout fires, a race no test can order
        catch (OperationCanceledException e) when (timeoutCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            var timeoutException = new TimeoutException($"The request timed out after {options.HttpTimeout}.");
            activity.SetFailure(timeoutException);
            throw new TaskCanceledException(timeoutException.Message, timeoutException, cancellationToken).WithTraceId(e.GetTraceId());
        }
        catch (Exception e) when (e is not FunctionsException)
        {
            // Transport-level failures (no response); Functions surfaces these raw, so tag and rethrow.
            activity.SetFailure(e);
            throw;
        }
    }

    // Keep the error body readable through FunctionsException.Response.
    private static async Task<string> BufferErrorBody(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            using var buffer = new MemoryStream();
            var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
            await stream.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);

            var buffered = new ByteArrayContent(buffer.ToArray());
            foreach (var header in response.Content.Headers)
                buffered.Headers.TryAddWithoutValidation(header.Key, header.Value);

            response.Content.Dispose();
            response.Content = buffered;

            return await buffered.ReadAsStringAsync().ConfigureAwait(false);
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    private static Uri BuildUri(string url)
    {
        var builder = new UriBuilder(url);
        var query = HttpUtility.ParseQueryString(builder.Query);
        builder.Query = query.ToString();
        return builder.Uri;
    }

    private static HttpRequestMessage BuildRequestMessage(InvokeFunctionOptions options, Dictionary<string, string> headers, Uri uri)
    {
        var content = new StringContent(JsonSerializer.Serialize(options.Body, SerializerOptions), Encoding.UTF8, "application/json");
        var request = new HttpRequestMessage(options.HttpMethod, uri) { Content = content };

        foreach (var kvp in headers)
        {
            if (string.Equals(kvp.Key, "Content-Type", StringComparison.OrdinalIgnoreCase))
            {
                content.Headers.Remove("Content-Type");
                content.Headers.TryAddWithoutValidation("Content-Type", kvp.Value);
            }
            else
            {
                request.Headers.TryAddWithoutValidation(kvp.Key, kvp.Value);
            }
        }

        request.Headers.AddClientInfo(typeof(Client));
        return request;
    }
}
