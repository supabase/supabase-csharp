using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Core.Http;
using Supabase.Realtime.Broadcast;
using Supabase.Realtime.Exceptions;

namespace Supabase.Realtime.HttpSend;

/// <summary>
/// Sends a channel's broadcasts through the Realtime REST API.
/// </summary>
internal sealed class HttpBroadcaster
{
    private const string TopicPrefix = "realtime:";

    private static readonly FallbackHttpClient Client = new();

    private static readonly ConditionalWeakTable<IWebProxy, HttpClient> ProxyClients = new();

    private readonly string endpoint;
    private readonly ClientOptions options;
    private readonly Func<Dictionary<string, string>> getHeaders;

    internal HttpBroadcaster(string realtimeUrl, ClientOptions options, Func<Dictionary<string, string>> getHeaders)
    {
        this.endpoint = $"http{realtimeUrl.Substring(2)}/api/broadcast";
        this.options = options;
        this.getHeaders = getHeaders;
    }

    internal async Task SendAsync(RealtimeChannel channel, string eventName, object payload, BroadcastPersistence? persistence, CancellationToken cancellationToken)
    {
        var url = this.BuildUrl(channel, eventName, persistence);
        var headers = this.BuildHeaders(channel.Options.RetrieveAccessToken());
        using var timeoutCts = this.options.TimeProvider.CreateCancellationTokenSource(this.options.Timeout);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);
        using var response = await RetryExecutor.SendAsync(Client.Or(this.ResolveHttpClient()), () => BuildRequest(url, payload, channel.Options.SerializerSettings, headers),
            RetryRule.None, this.options.TracePropagation, this.options.Logger, this.options.TimeProvider, HttpCompletionOption.ResponseContentRead,
            linkedCts.Token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            throw new RealtimeException(await response.Content.ReadAsStringAsync().ConfigureAwait(false)) { StatusCode = (int) response.StatusCode }
                .WithTraceIdOf(response.RequestMessage);
    }

    private static HttpRequestMessage BuildRequest(string url, object payload, JsonSerializerOptions serializerOptions, Dictionary<string, string> headers)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = BuildContent(payload, serializerOptions) };
        foreach (var header in headers)
            request.Headers.TryAddWithoutValidation(header.Key, header.Value);
        return request;
    }

    private HttpClient? ResolveHttpClient() =>
        this.options.HttpClient ?? (this.options.Proxy != null
            ? ProxyClients.GetValue(this.options.Proxy, proxy => DefaultHttpClientFactory.Create(proxy: proxy))
            : null);

    private string BuildUrl(RealtimeChannel channel, string eventName, BroadcastPersistence? persistence)
    {
        var topic = channel.Topic.StartsWith(TopicPrefix, StringComparison.Ordinal)
            ? channel.Topic.Substring(TopicPrefix.Length)
            : channel.Topic;
        var url = $"{this.endpoint}/{Uri.EscapeDataString(topic)}/events/{Uri.EscapeDataString(eventName)}";
        if (!channel.Options.IsPrivate)
            return url;
        return persistence == null ? $"{url}?private=true" : $"{url}?private=true&{persistence.Query}";
    }

    private static HttpContent BuildContent(object payload, JsonSerializerOptions serializerOptions) =>
        payload is byte[] bytes
            ? new ByteArrayContent(bytes) { Headers = { ContentType = new MediaTypeHeaderValue("application/octet-stream") } }
            : new StringContent(JsonSerializer.Serialize(payload, serializerOptions), Encoding.UTF8, "application/json");

    private Dictionary<string, string> BuildHeaders(string? accessToken)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var header in this.getHeaders())
            headers[header.Key] = header.Value;
        if (this.options.Parameters.ApiKey != null)
            headers["apikey"] = this.options.Parameters.ApiKey;
        if (!string.IsNullOrEmpty(accessToken))
            headers["Authorization"] = $"Bearer {accessToken}";
        return headers;
    }
}
