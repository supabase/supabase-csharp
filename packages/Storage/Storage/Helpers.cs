using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using Supabase.Core.ClientIdentification;
using Supabase.Core.Diagnostics;
using Supabase.Core.Http;
using Supabase.Storage.Exceptions;
using Supabase.Storage.RetryTransientFailures;
using Supabase.Storage.SetHeader;

[assembly: InternalsVisibleTo("Storage.Tests")]
namespace Supabase.Storage;

internal static class Helpers
{
    private const string AuthorizationHeader = "Authorization";

    /// <summary>
    /// Serialization settings tuned to match the previous Newtonsoft.Json behavior: case-insensitive
    /// property matching on deserialize, relaxed escaping so characters such as '+', '&amp;' and
    /// non-ASCII are written literally rather than as \u escapes, public-field handling (Newtonsoft
    /// serialized public fields such as <see cref="FileObject.MetaData"/>; System.Text.Json ignores
    /// them unless <see cref="JsonSerializerOptions.IncludeFields"/> is set), numbers read leniently
    /// from JSON strings (the Storage API returns error <c>statusCode</c> as a quoted string, which
    /// Newtonsoft coerced to <see cref="int"/> and <see cref="FailureHint.DetectReason"/> relies on),
    /// and native CLR typing for <see cref="object"/>-valued members. Shared by every
    /// serialize/deserialize call in the package.
    /// </summary>
    internal static readonly JsonSerializerOptions SerializerOptions = new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true,
        IncludeFields = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new Serialization.ObjectToInferredTypesConverter() },
    };

    /// <summary>
    /// Resolves the client that carries metadata/API requests (list, create, delete, sign, etc.), once
    /// per <see cref="StorageBucketApi"/>/<see cref="StorageFileApi"/> construction: the caller-injected
    /// <see cref="ClientOptions.HttpRequestClient"/>, else a timeout/proxy-configured client of its own.
    /// </summary>
    internal static HttpClient ResolveRequestClient(ClientOptions options) =>
        options.HttpRequestClient ?? DefaultHttpClientFactory.Create(options.HttpRequestTimeout, options.Proxy);

    /// <summary>Resolves the client that carries file uploads, mirroring <see cref="ResolveRequestClient"/>.</summary>
    internal static HttpClient ResolveUploadClient(ClientOptions options) =>
        options.HttpUploadClient ?? DefaultHttpClientFactory.Create(options.HttpUploadTimeout, options.Proxy);

    /// <summary>Resolves the client that carries file downloads, mirroring <see cref="ResolveRequestClient"/>.</summary>
    internal static HttpClient ResolveDownloadClient(ClientOptions options) =>
        options.HttpDownloadClient ?? DefaultHttpClientFactory.Create(options.HttpDownloadTimeout, options.Proxy);

    /// <summary>
    /// Helper to make a request using the defined parameters to an API Endpoint and coerce into a model.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="httpClient">The resolved client to send through.</param>
    /// <param name="options">The options carrying this request's retry policy and access token.</param>
    /// <param name="method"></param>
    /// <param name="url"></param>
    /// <param name="data"></param>
    /// <param name="headers"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public static Task<T?> MakeRequestAsync<T>(HttpClient httpClient, ClientOptions options, HttpMethod method, string url, object? data,
        Dictionary<string, string> headers, CancellationToken cancellationToken = default) where T : class =>
        ReadAsync<T>(MakeRequestAsync(httpClient, options, method, url, data, headers, cancellationToken));

    /// <summary>
    /// Sends a listing and coerces the answer into a model. A listing is a <c>POST</c> that only reads, so it is retried as a read.
    /// </summary>
    public static Task<T?> MakeListingRequestAsync<T>(HttpClient httpClient, ClientOptions options, string url, object? data,
        Dictionary<string, string> headers, CancellationToken cancellationToken = default) where T : class =>
        ReadAsync<T>(SendAsync(httpClient, options, HttpMethod.Post, url, data, headers, RequestRetry.ForListing(options), cancellationToken));

    private static async Task<T?> ReadAsync<T>(Task<HttpResponseMessage> sending) where T : class
    {
        var response = await sending.ConfigureAwait(false);
        // Stryker disable once Boolean : the body is already buffered and an earlier await left the caller's context
        var content = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

        return JsonBodyReader.Deserialize<T>(content, SerializerOptions, e => new SupabaseStorageException(e.Message, e)
        {
            Content = content,
            Response = response,
            StatusCode = (int) response.StatusCode,
        }.WithTraceIdOf(response.RequestMessage));
    }

    /// <summary>
    /// Helper to make a request using the defined parameters to an API Endpoint.
    /// </summary>
    /// <param name="httpClient">The resolved client to send through.</param>
    /// <param name="options">The options carrying this request's retry policy and access token.</param>
    /// <param name="method"></param>
    /// <param name="url"></param>
    /// <param name="data"></param>
    /// <param name="headers"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public static Task<HttpResponseMessage> MakeRequestAsync(HttpClient httpClient, ClientOptions options, HttpMethod method, string url, object? data, Dictionary<string, string> headers, CancellationToken cancellationToken = default) =>
        SendAsync(httpClient, options, method, url, data, headers, RequestRetry.For(options), cancellationToken);

    private static async Task<HttpResponseMessage> SendAsync(HttpClient httpClient, ClientOptions options, HttpMethod method, string url, object? data, Dictionary<string, string> headers, RetryRule retry, CancellationToken cancellationToken)
    {
        var builder = new UriBuilder(url);
        var query = HttpUtility.ParseQueryString(builder.Query);

        if (data != null && method != HttpMethod.Get)
        {
            // Case if it's a Get request the data object is a dictionary<string,string>
            if (data is Dictionary<string, string> reqParams)
            {
                foreach (var param in reqParams)
                    query[param.Key] = param.Value;
            }
        }

        builder.Query = query.ToString();

        var body = data != null && method != HttpMethod.Get
            ? JsonSerializer.Serialize(data, SerializerOptions)
            : null;

        var authorizedHeaders = await AuthorizeAsync(options, headers, cancellationToken).ConfigureAwait(false);

        HttpRequestMessage CreateRequest()
        {
            var requestMessage = new HttpRequestMessage(method, builder.Uri);

            if (body != null)
                requestMessage.Content = new StringContent(body, Encoding.UTF8, "application/json");

            foreach (var kvp in authorizedHeaders)
                requestMessage.Headers.TryAddWithoutValidation(kvp.Key, kvp.Value);

            requestMessage.Headers.AddClientInfo(typeof(Client));
            return requestMessage;
        }

        using var activity = StorageInstrumentation.StartCallActivity(method, builder.Uri);

        try
        {
            var response = await RetryExecutor.SendAsync(httpClient, CreateRequest, retry, null, StorageInstrumentation.Attempts, options.TracePropagation, options.Logger, options.TimeProvider, HttpCompletionOption.ResponseContentRead, cancellationToken).ConfigureAwait(false);
            activity.SetHttpResponseTags((int) response.StatusCode);

            // Stryker disable once Boolean : the body is already buffered and an earlier await left the caller's context
            var content = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                var errorResponse = ErrorResponse.TryParse(content);
                var resolvedStatus = errorResponse?.StatusCode is > 0 ? errorResponse.StatusCode : (int) response.StatusCode;
                var e = new SupabaseStorageException(errorResponse?.Message ?? content)
                {
                    Content = content,
                    Response = response,
                    StatusCode = resolvedStatus,
                    Code = errorResponse?.Code,
                }.WithTraceIdOf(response.RequestMessage);

                e.AddReason();
                throw e;
            }

            return response;
        }
        catch (Exception e) when (!(e is SupabaseStorageException))
        {
            // Transport-level failures (no response); Storage surfaces these raw, so tag and rethrow.
            activity.SetFailure(e);
            throw;
        }
    }

    /// <summary>
    /// Returns the headers with <c>Authorization: Bearer</c> set to the token from
    /// <see cref="ClientOptions.RetrieveAccessToken"/>, or the headers unchanged when there is no token or the caller
    /// set <c>Authorization</c> with <c>SetHeader</c>.
    /// </summary>
    internal static async Task<Dictionary<string, string>> AuthorizeAsync(ClientOptions options, Dictionary<string, string> headers, CancellationToken cancellationToken)
    {
        var accessToken = options.RetrieveAccessToken is null || IsAuthorizationOverridden(headers)
            ? null
            : await options.RetrieveAccessToken(cancellationToken).ConfigureAwait(false);

        return accessToken is null ? headers : WithBearer(headers, accessToken);
    }

    private static bool IsAuthorizationOverridden(Dictionary<string, string> headers) =>
        HeaderOverrides.CarriedBy(headers).Contains(AuthorizationHeader);

    private static Dictionary<string, string> WithBearer(Dictionary<string, string> headers, string accessToken)
    {
        var authorized = headers
            .Where(header => !string.Equals(header.Key, AuthorizationHeader, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(header => header.Key, header => header.Value);
        authorized[AuthorizationHeader] = $"Bearer {accessToken}";
        return authorized;
    }
}

/// <summary>
/// A message the service returns to acknowledge a request.
/// </summary>
public class GenericResponse
{
    /// <summary>
    /// The message, such as <c>Successfully deleted</c>.
    /// </summary>
    [JsonPropertyName("message")]
    public string? Message { get; set; }
}

/// <summary>
/// The body of an error the service returns.
/// </summary>
public class ErrorResponse
{
    /// <summary>
    /// The HTTP status code the body reports.
    /// </summary>
    [JsonPropertyName("statusCode")]
    public int StatusCode { get; set; }

    /// <summary>
    /// The error code the Storage service returned, such as <c>NoSuchKey</c>.
    /// </summary>
    [JsonPropertyName("code")]
    public string? Code { get; set; }

    /// <summary>
    /// The error message.
    /// </summary>
    [JsonPropertyName("message")]
    public string? Message { get; set; }

    /// <summary>
    /// Parses a Storage error body, returning null when the body is not the expected JSON
    /// (e.g. a gateway or plain-text error) so callers fall back to the raw content and status.
    /// </summary>
    /// <param name="content">The raw response body.</param>
    internal static ErrorResponse? TryParse(string content)
    {
        try
        {
            return ReadIcebergEnvelope(content) ?? JsonSerializer.Deserialize<ErrorResponse>(content, Helpers.SerializerOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static ErrorResponse? ReadIcebergEnvelope(string content)
    {
        var envelope = JsonSerializer.Deserialize<ErrorEnvelope>(content, Helpers.SerializerOptions)?.Error;
        return envelope is { ValueKind: JsonValueKind.Object }
            ? ToErrorResponse(envelope.Value.Deserialize<IcebergError>(Helpers.SerializerOptions)!)
            : null;
    }

    private static ErrorResponse ToErrorResponse(IcebergError error) =>
        new() { Message = error.Message, Code = error.Type };

    private sealed class ErrorEnvelope
    {
        [JsonPropertyName("error")]
        public JsonElement? Error { get; set; }
    }

    private sealed class IcebergError
    {
        [JsonPropertyName("message")]
        public string? Message { get; set; }

        [JsonPropertyName("type")]
        public string? Type { get; set; }
    }
}
