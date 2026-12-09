#region

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using Supabase.Core.ClientIdentification;
using Supabase.Core.Diagnostics;
using Supabase.Core.Http;
using Supabase.Gotrue.Exceptions;
using Supabase.Gotrue.Responses;

#endregion

namespace Supabase.Gotrue;

/// <summary>
/// Utility methods to assist with flow. Includes nonce generation and verification.
/// </summary>
public static class Helpers
{
    /// <summary>
    /// Serialization settings tuned to match the previous Newtonsoft.Json behavior: case-insensitive
    /// property matching on deserialize, and relaxed escaping so characters such as '+', '&amp;' and
    /// non-ASCII are written literally rather than as \u escapes. Shared by every serialize/deserialize
    /// call in the package.
    /// </summary>
    internal static readonly JsonSerializerOptions SerializerOptions = new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new Serialization.ObjectToInferredTypesConverter() },
    };

    private static readonly FallbackHttpClient Client = new(() => DefaultHttpClientFactory.Create());

    // One client per proxy, freed with it.
    private static readonly ConditionalWeakTable<IWebProxy, HttpClient> ProxyClients = new();

    /// <summary>The injected client, else the one for the proxy. Null means the shared default <see cref="Client"/>.</summary>
    internal static HttpClient? ResolveHttpClient(HttpClient? httpClient, IWebProxy? proxy) =>
        httpClient ?? (proxy != null ? ProxyClients.GetValue(proxy, p => DefaultHttpClientFactory.Create(proxy: p)) : null);

    /// <summary>
    /// Generates a nonce (code verifier)
    /// Used with PKCE flow and Apple/Google Sign in.
    /// Paired with <see cref="GeneratePKCENonceVerifier(string)"/>
    ///
    /// Sourced from: https://stackoverflow.com/a/65220376/3629438
    /// </summary>
    /// <returns>A random 128-character string of lowercase letters and digits.</returns>
    public static string GenerateNonce()
    {
        // ReSharper disable once StringLiteralTypo
        const string chars = "abcdefghijklmnopqrstuvwxyz123456789";
        var nonce = new char[128];
        for (var i = 0; i < nonce.Length; i++)
        {
            nonce[i] = chars[RandomNumberGenerator.GetInt32(0, chars.Length)];
        }

        return new string(nonce);
    }

    /// <summary>
    /// Generates a PKCE SHA256 code challenge given a nonce (code verifier)
    /// 
    /// Paired with <see cref="GenerateNonce"/>
    ///
    /// Sourced from: https://stackoverflow.com/a/65220376/3629438
    /// </summary>
    /// <param name="codeVerifier">The code verifier, as returned by <see cref="GenerateNonce" />.</param>
    /// <returns>The base64url-encoded SHA-256 hash of <paramref name="codeVerifier" />, without padding.</returns>
    public static string GeneratePKCENonceVerifier(string codeVerifier)
    {
        using var sha256 = SHA256.Create();
        var hash = sha256.ComputeHash(Encoding.UTF8.GetBytes(codeVerifier));
        var b64Hash = Convert.ToBase64String(hash);
        var code = Regex.Replace(b64Hash, "\\+", "-");
        code = Regex.Replace(code, "\\/", "_");
        code = Regex.Replace(code, "=+$", "");
        return code;
    }

    /// <summary>
    /// Generates a SHA256 nonce given a raw nonce, used with Apple and Google sign-in.
    /// </summary>
    /// <param name="rawNonce">The raw nonce, as returned by <see cref="GenerateNonce" />.</param>
    /// <returns>The lowercase hex SHA-256 hash of <paramref name="rawNonce" />.</returns>
    public static string GenerateSHA256NonceFromRawNonce(string rawNonce)
    {
        var sha = new SHA256Managed();
        var utf8RawNonce = Encoding.UTF8.GetBytes(rawNonce);
        var hash = sha.ComputeHash(utf8RawNonce);

        var result = string.Empty;
        foreach (var t in hash)
            result += t.ToString("x2");

        return result;
    }

    /// <summary>
    /// Generates the relevant login URL for a third-party provider.
    ///
    /// Modeled after: https://github.com/supabase/auth-js/blob/92fefbd49f25e20793ca74d5b83142a1bb805a18/src/GoTrueClient.ts#L2294-L2332
    /// </summary>
    /// <param name="url"></param>
    /// <param name="provider"></param>
    /// <param name="options"></param>
    /// <returns></returns>
    internal static ProviderAuthState GetUrlForProvider(string url, Constants.Provider provider, SignInOptions? options = null)
    {
        var builder = new UriBuilder(url);
        var result = new ProviderAuthState(builder.Uri);

        var attr = Core.Helpers.GetMappedToAttr(provider);
        var query = HttpUtility.ParseQueryString("");
        options ??= new SignInOptions();

        if (options.FlowType == Constants.OAuthFlowType.PKCE)
        {
            var codeVerifier = GenerateNonce();
            var codeChallenge = GeneratePKCENonceVerifier(codeVerifier);

            query.Add("flow_type", "pkce");
            query.Add("code_challenge", codeChallenge);
            query.Add("code_challenge_method", "s256");

            result.PKCEVerifier = codeVerifier;
        }

        if (attr == null)
            throw new Exception("Unknown provider");

        // The OAuth `state` is generated and validated by the GoTrue server (its flow_state);
        // it is not a client parameter. Sending our own collides with that round-trip and makes
        // sign-in fail with `bad_oauth_state` (issue #377), so we no longer add it — matching
        // auth-js. For server-side CSRF correlation, carry a token on `RedirectTo`, which GoTrue
        // echoes back to your callback.
        query.Add("provider", attr.Mapping);

        if (!string.IsNullOrEmpty(options.Scopes))
            query.Add("scopes", options.Scopes);

        if (!string.IsNullOrEmpty(options.RedirectTo))
            query.Add("redirect_to", options.RedirectTo);

        if (options.QueryParams != null)
            foreach (var param in options.QueryParams)
                query[param.Key] = param.Value;

        builder.Query = query.ToString();

        result.Uri = builder.Uri;
        return result;
    }

    /// <summary>
    /// Appends <paramref name="redirectTo"/> as a URL-encoded <c>redirect_to</c> query parameter, or returns
    /// <paramref name="url"/> unchanged when there is none.
    /// </summary>
    internal static string WithRedirectTo(string url, string? redirectTo) =>
        string.IsNullOrWhiteSpace(redirectTo)
            ? url
            : AddQueryParams(url, new Dictionary<string, string> { { "redirect_to", redirectTo! } }).ToString();

    /// <summary>
    /// Adds query params to a given Url
    /// </summary>
    /// <param name="url"></param>
    /// <param name="data"></param>
    /// <returns></returns>
    internal static Uri AddQueryParams(string url, Dictionary<string, string> data)
    {
        var builder = new UriBuilder(url);
        var query = HttpUtility.ParseQueryString(builder.Query);

        foreach (var param in data)
            query[param.Key] = param.Value;

        builder.Query = query.ToString();

        return builder.Uri;
    }

    /// <summary>
    /// Helper to make a request using the defined parameters to an API Endpoint and coerce into a model.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="method"></param>
    /// <param name="url"></param>
    /// <param name="data"></param>
    /// <param name="headers"></param>
    /// <param name="httpClient">The client to send through. Defaults to a shared client when null.</param>
    /// <param name="retry">Retry policy to apply. Defaults to no retries.</param>
    /// <param name="tracePropagation">Whether to add the current trace context to the request. Defaults to enabled.</param>
    /// <param name="logger">Receives the request diagnostics when not null.</param>
    /// <param name="timeProvider">The clock the retry backoff waits on. Defaults to the system clock.</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    internal static async Task<T?> MakeRequestAsync<T>(HttpMethod method, string url, object? data = null, Dictionary<string, string>? headers = null,
        HttpClient? httpClient = null, RetryOptions? retry = null, TracePropagation tracePropagation = TracePropagation.Enabled, Microsoft.Extensions.Logging.ILogger? logger = null, TimeProvider? timeProvider = null, CancellationToken cancellationToken = default)
        where T : class
    {
        var baseResponse = await MakeRequestAsync(method, url, data, headers, httpClient, retry, tracePropagation, logger, timeProvider, cancellationToken).ConfigureAwait(false);
        return baseResponse.Content != null ? DeserializeBody<T>(baseResponse) : default;
    }

    /// <summary>
    /// Deserializes a 2xx body and throws a GotrueException when it can't be read, e.g. a proxy's HTML page.
    /// </summary>
    internal static T? DeserializeBody<T>(BaseResponse response) =>
        JsonBodyReader.Deserialize<T>(response.Content!, SerializerOptions, e => new GotrueException(e.Message, e)
        {
            Response = response.ResponseMessage,
            StatusCode = (int) (response.ResponseMessage?.StatusCode ?? 0)
        }.WithTraceIdOf(response.ResponseMessage?.RequestMessage));

    /// <summary>
    /// Helper to make a request using the defined parameters to an API Endpoint.
    /// </summary>
    /// <param name="method"></param>
    /// <param name="url"></param>
    /// <param name="data"></param>
    /// <param name="headers"></param>
    /// <param name="httpClient">The client to send through. Defaults to a shared client when null.</param>
    /// <param name="retry">Retry policy to apply. Defaults to no retries.</param>
    /// <param name="tracePropagation">Whether to add the current trace context to the request. Defaults to enabled.</param>
    /// <param name="logger">Receives the request diagnostics when not null.</param>
    /// <param name="timeProvider">The clock the retry backoff waits on. Defaults to the system clock.</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    internal static async Task<BaseResponse> MakeRequestAsync(HttpMethod method, string url, object? data = null, Dictionary<string, string>? headers = null,
        HttpClient? httpClient = null, RetryOptions? retry = null, TracePropagation tracePropagation = TracePropagation.Enabled, Microsoft.Extensions.Logging.ILogger? logger = null, TimeProvider? timeProvider = null, CancellationToken cancellationToken = default)
    {
        var uri = BuildUri(url, method, data);

        using var activity = GotrueInstrumentation.StartCallActivity(method, uri);

        try
        {
            using var response = await RetryExecutor.SendAsync(Client.Or(httpClient), () => BuildRequestMessage(method, uri, data, headers),
                RetryRule.Of(retry ?? new RetryOptions()), null, GotrueInstrumentation.Attempts, tracePropagation, logger, timeProvider ?? TimeProvider.System,
                HttpCompletionOption.ResponseContentRead, cancellationToken).ConfigureAwait(false);
            activity.SetHttpResponseTags((int) response.StatusCode);

            var content = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var e = new GotrueException(content ?? "Request Failed")
                {
                    Content = content,
                    Response = response,
                    StatusCode = (int) response.StatusCode
                }.WithTraceIdOf(response.RequestMessage);
                e.AddReason();
                throw e;
            }
            return new BaseResponse { Content = content, ResponseMessage = response };
        }
        catch (HttpRequestException hre)
        {
            activity.SetFailure(hre);
            throw new GotrueException(hre.Message, FailureHint.Reason.Offline, hre).WithTraceId(hre.GetTraceId());
        }
    }

    private static Uri BuildUri(string url, HttpMethod method, object? data)
    {
        var builder = new UriBuilder(url);
        var query = HttpUtility.ParseQueryString(builder.Query);

        // Case if it's a Get request the data object is a dictionary<string,string>
        if (method == HttpMethod.Get && data is Dictionary<string, string> reqParams)
        {
            foreach (var param in reqParams)
                query[param.Key] = param.Value;
        }

        builder.Query = query.ToString();
        return builder.Uri;
    }

    private static HttpRequestMessage BuildRequestMessage(HttpMethod method, Uri uri, object? data, Dictionary<string, string>? headers)
    {
        var request = new HttpRequestMessage(method, uri);

        if (data != null && method != HttpMethod.Get)
        {
            request.Content = new StringContent(JsonSerializer.Serialize(data, SerializerOptions), Encoding.UTF8, "application/json");
        }

        if (headers != null)
        {
            foreach (var kvp in headers)
            {
                request.Headers.TryAddWithoutValidation(kvp.Key, kvp.Value);
            }
        }

        request.Headers.AddClientInfo(typeof(Client));
        return request;
    }
}
