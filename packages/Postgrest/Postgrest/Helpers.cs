using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using Supabase.Core.ClientIdentification;
using Supabase.Core.Diagnostics;
using Supabase.Core.Extensions;
using Supabase.Core.Http;
using Supabase.Postgrest.Common;
using Supabase.Postgrest.Exceptions;
using Supabase.Postgrest.Models;
using Supabase.Postgrest.Responses;
using Supabase.Postgrest.RetryTransientFailures;
using Supabase.Postgrest.WriteRowValues;

[assembly: InternalsVisibleTo("Postgrest.Tests")]

namespace Supabase.Postgrest;


internal static class Helpers
{
    private static readonly FallbackHttpClient Client = new(() => DefaultHttpClientFactory.Create());

    // One client per proxy object. It is freed when the proxy is.
    private static readonly ConditionalWeakTable<IWebProxy, HttpClient> ProxyClients = new();

    /// <summary>
    /// Resolves the client a request should be sent through, once per <see cref="Postgrest.Client"/>/<see cref="Table{TModel}"/>
    /// construction: the caller-injected <see cref="ClientOptions.HttpClient"/>, else the client for
    /// <see cref="ClientOptions.Proxy"/> when it is set, else null (callers fall back to the shared default <see cref="Client"/>).
    /// </summary>
    internal static HttpClient? ResolveHttpClient(ClientOptions options) =>
        options.HttpClient ?? (options.Proxy != null
            ? ProxyClients.GetValue(options.Proxy, proxy => DefaultHttpClientFactory.Create(proxy: proxy))
            : null);

    /// <summary>
    /// Mirrors Newtonsoft's <c>JToken.HasValues</c>: true only when the serialized payload is a non-empty
    /// object or array. An empty body (e.g. an update whose columns were all dropped) is not sent.
    /// </summary>
    private static bool HasValues(string json)
    {
        var node = JsonNode.Parse(json);
        return node switch
        {
            JsonObject obj => obj.Count > 0,
            JsonArray array => array.Count > 0,
            _ => false
        };
    }

    /// <summary>
    /// Helper to make a request using the defined parameters to an API Endpoint and coerce into a model.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="clientOptions"></param>
    /// <param name="httpClient">The resolved client to send through. Defaults to a shared client when null.</param>
    /// <param name="method"></param>
    /// <param name="url"></param>
    /// <param name="data"></param>
    /// <param name="headers"></param>
    /// <param name="serializerSettings"></param>
    /// <param name="getHeaders"></param>
    /// <param name="cancellationToken"></param>
    /// <param name="call">What the request is about (operation and table or function), recorded on telemetry.</param>
    /// <param name="requestedRetry">The request's own retry override, or null to follow the client's settings.</param>
    /// <returns></returns>
    public static async Task<ModeledResponse<T>> MakeRequestAsync<T>(ClientOptions clientOptions, HttpClient? httpClient, HttpMethod method, PostgrestCall call, AutoRetry? requestedRetry, string url, JsonSerializerOptions serializerSettings, object? data,
        Dictionary<string, string> headers, Func<Dictionary<string, string>>? getHeaders = null, CancellationToken cancellationToken = default) where T : BaseModel, new()
    {
        var baseResponse = await MakeRequestAsync(clientOptions, httpClient, method, call, requestedRetry, url, serializerSettings, data, headers, cancellationToken).ConfigureAwait(false);
        return new ModeledResponse<T>(baseResponse, serializerSettings, getHeaders);
    }

    /// <summary>
    /// Helper to make a request using the defined parameters to an API Endpoint.
    /// </summary>
    /// <param name="clientOptions"></param>
    /// <param name="httpClient">The resolved client to send through. Defaults to a shared client when null.</param>
    /// <param name="method"></param>
    /// <param name="url"></param>
    /// <param name="data"></param>
    /// <param name="headers"></param>
    /// <param name="serializerSettings"></param>
    /// <param name="cancellationToken"></param>
    /// <param name="call">What the request is about (operation and table or function), recorded on telemetry.</param>
    /// <param name="requestedRetry">The request's own retry override, or null to follow the client's settings.</param>
    /// <returns></returns>
    public static async Task<BaseResponse> MakeRequestAsync(ClientOptions clientOptions, HttpClient? httpClient, HttpMethod method, PostgrestCall call, AutoRetry? requestedRetry, string url, JsonSerializerOptions serializerSettings, object? data,
        Dictionary<string, string> headers, CancellationToken cancellationToken = default)
    {
        var builder = new UriBuilder(url);
        var query = HttpUtility.ParseQueryString(builder.Query);

        if (data != null && method == HttpMethod.Get)
        {
            // Case if it's a Get request the data object is a dictionary<string,string>
            if (data is Dictionary<string, string> reqParams)
            {
                foreach (var param in reqParams)
                    query[param.Key] = param.Value;
            }
        }

        builder.Query = query.ToString();

        string? body = null;

        if (data is RowValues rows)
        {
            body = rows.Json;
        }
        else if (data != null && method != HttpMethod.Get)
        {
            var stringContent = JsonSerializer.Serialize(data, serializerSettings);

            if (!string.IsNullOrWhiteSpace(stringContent) && HasValues(stringContent))
            {
                body = stringContent;
            }
        }

        var authorization = await RequestAuthorization.RetrieveAsync(clientOptions, headers, cancellationToken).ConfigureAwait(false);

        HttpRequestMessage CreateRequest()
        {
            var requestMessage = new HttpRequestMessage(method, builder.Uri);

            if (body != null)
            {
                requestMessage.Content = new StringContent(body, Encoding.UTF8, "application/json");
            }

            foreach (var kvp in authorization.Headers)
            {
                requestMessage.Headers.TryAddWithoutValidation(kvp.Key, kvp.Value);
            }

            requestMessage.Headers.AddClientInfo(typeof(Client), call.Features);
            return requestMessage;
        }

        using var activity = PostgrestInstrumentation.StartCallActivity(method, builder.Uri, call);

        using var timeoutCts = clientOptions.TimeProvider.CreateCancellationTokenSource(clientOptions.Timeout ?? Timeout.InfiniteTimeSpan);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

        try
        {
            using var response = await RetryExecutor.SendAsync(Client.Or(httpClient), CreateRequest, RequestRetry.For(clientOptions, requestedRetry), authorization.Renewal, PostgrestInstrumentation.AttemptsOf(call), clientOptions.TracePropagation, clientOptions.Logger, clientOptions.TimeProvider, HttpCompletionOption.ResponseContentRead, linkedCts.Token).ConfigureAwait(false);
            activity.SetHttpResponseTags((int) response.StatusCode);

            var content = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
                return new BaseResponse(clientOptions, response, content);

            var exception = new PostgrestException(content)
            {
                Content = content,
                Response = response,
                StatusCode = (int) response.StatusCode
            }.WithTraceIdOf(response.RequestMessage);
            exception.AddReason();
            throw exception;
        }
        // Stryker disable once Logical : the operators differ only when the caller cancels at the instant the timeout fires, a race no test can order
        catch (OperationCanceledException e) when (timeoutCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            var timeoutException = new TimeoutException($"The request timed out after {clientOptions.Timeout}.");
            activity.SetFailure(timeoutException);
            throw new TaskCanceledException(timeoutException.Message, timeoutException, cancellationToken).WithTraceId(e.GetTraceId());
        }
        catch (Exception e) when (e is not PostgrestException)
        {
            // Transport-level failures (no response); Postgrest surfaces these raw, so tag and rethrow.
            activity.SetFailure(e);
            throw;
        }
    }

    /// <summary>
    /// Deserializes a 2xx body and throws a PostgrestException when it can't be read, e.g. a proxy's HTML page.
    /// </summary>
    internal static T? DeserializeBody<T>(BaseResponse response, JsonSerializerOptions options) =>
        JsonBodyReader.Deserialize<T>(response.Content!, options, e => new PostgrestException(response.Content, e)
        {
            Content = response.Content,
            Response = response.ResponseMessage,
            StatusCode = (int) (response.ResponseMessage?.StatusCode ?? 0)
        }.WithTraceIdOf(response.ResponseMessage?.RequestMessage));

    /// <summary>
    /// Prepares the request with appropriate HTTP headers expected by Postgrest.
    /// </summary>
    /// <param name="method"></param>
    /// <param name="headers"></param>
    /// <param name="options"></param>
    /// <param name="rangeFrom"></param>
    /// <param name="rangeTo"></param>
    /// <returns></returns>
    public static Dictionary<string, string> PrepareRequestHeaders(HttpMethod method, Dictionary<string, string>? headers = null, ClientOptions? options = null, int rangeFrom = int.MinValue, int rangeTo = int.MinValue)
    {
        options ??= new ClientOptions();

        headers = headers == null ? new Dictionary<string, string>(options.Headers) : options.Headers.MergeLeft(headers);

        if (!string.IsNullOrEmpty(options.Schema))
        {
            headers.Add(ProfileHeaderFor(method), options.Schema);
        }

        if (rangeFrom != int.MinValue)
        {
            var formatRangeTo = rangeTo != int.MinValue ? rangeTo.ToString() : null;

            headers.Add("Range-Unit", "items");
            headers.Add("Range", $"{rangeFrom}-{formatRangeTo}");
        }

        return headers;
    }

    internal static Dictionary<string, string> ComposeRequestHeaders(HttpMethod method, Dictionary<string, string>? operationHeaders,
        ClientOptions options, Func<Dictionary<string, string>>? getHeaders, CallerPreferences callerPreferences,
        int rangeFrom = int.MinValue, int rangeTo = int.MinValue)
    {
        var callerHeaders = getHeaders?.Invoke();
        var headers = PrepareRequestHeaders(method, operationHeaders, options, rangeFrom, rangeTo);

        if (callerHeaders != null)
            headers = callerHeaders.MergeLeft(headers);

        PreferHeader.Compose(headers, [options.Headers, callerHeaders], operationHeaders, callerPreferences);
        return headers;
    }

    private static string ProfileHeaderFor(HttpMethod method) =>
        method == HttpMethod.Get || method == HttpMethod.Head ? "Accept-Profile" : "Content-Profile";
}
