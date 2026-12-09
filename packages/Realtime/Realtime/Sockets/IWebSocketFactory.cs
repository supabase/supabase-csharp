using System;
using System.Collections.Generic;
using Websocket.Client;

namespace Supabase.Realtime.Sockets;

/// <summary>
/// Builds the WebSocket transport a <see cref="RealtimeSocket"/> connects through. Implement this to
/// swap in a platform-specific transport, for example a browser-native WebSocket adapter for Unity
/// IL2CPP/WebGL builds, where <see cref="System.Net.WebSockets.ClientWebSocket"/> isn't available.
/// Leave <see cref="ClientOptions.WebSocketFactory"/> unset to use the default
/// <see cref="System.Net.WebSockets.ClientWebSocket"/>-backed transport.
/// </summary>
public interface IWebSocketFactory
{
    /// <summary>
    /// Creates a client targeting <paramref name="uri"/>, not yet started. The returned client should call
    /// <paramref name="headers"/> on each connection attempt rather than caching its result, because headers such
    /// as the access token change over time.
    /// </summary>
    /// <param name="uri">The websocket url to connect to, with the query string.</param>
    /// <param name="headers">Returns the headers to send when connecting.</param>
    /// <returns>The websocket client, not yet started.</returns>
    IWebsocketClient Create(Uri uri, Func<Dictionary<string, string>> headers);
}
