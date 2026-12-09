using System;
using System.Collections.Generic;
using System.Text.Json;
using Supabase.Core.Attributes;

namespace Supabase.Realtime.Channel;

/// <summary>
/// Represents configuration options for a Realtime channel.
/// </summary>
/// <remarks>
/// This class contains all the necessary configuration options for establishing and maintaining
/// a Realtime channel connection, including authentication, parameters, and serialization settings.
/// </remarks>
public class ChannelOptions
{
    /// <summary>
    /// A function that returns the current access token.
    /// </summary>
    public Func<string?> RetrieveAccessToken { get; private set; }

    /// <summary>
    /// Not sent to the server. The channel sets an empty dictionary when it is null.
    /// </summary>
    public Dictionary<string, string>? Parameters { get; set; }

    /// <summary>
    /// The options of the client the channel belongs to.
    /// </summary>
    public ClientOptions ClientOptions { get; }

    /// <summary>
    /// The JSON serializer options the channel reads its messages with.
    /// </summary>
    public JsonSerializerOptions SerializerSettings { get; }

    /// <summary>
    /// Whether the channel is private, i.e. authorized against the server's Row Level Security
    /// policies. Private channels are required for broadcast replay.
    /// </summary>
    public bool IsPrivate { get; }

    /// <summary>
    /// The Channel Options (typically only called from within the <see cref="Client"/>). Creates
    /// options for a public channel; use <see cref="Private"/> for a private one.
    /// </summary>
    /// <param name="clientOptions">The client configuration options.</param>
    /// <param name="retrieveAccessToken">A function that returns the current access token.</param>
    /// <param name="serializerSettings">The JSON serializer settings to be used for message serialization.</param>
    public ChannelOptions(
        ClientOptions clientOptions,
        Func<string?> retrieveAccessToken,
        JsonSerializerOptions serializerSettings
    ) : this(clientOptions, retrieveAccessToken, serializerSettings, false)
    {
    }

    private ChannelOptions(
        ClientOptions clientOptions,
        Func<string?> retrieveAccessToken,
        JsonSerializerOptions serializerSettings,
        bool isPrivate
    )
    {
        this.ClientOptions = clientOptions;
        this.SerializerSettings = serializerSettings;
        this.RetrieveAccessToken = retrieveAccessToken;
        this.IsPrivate = isPrivate;
    }

    /// <summary>
    /// Creates options for a public channel.
    /// </summary>
    /// <param name="clientOptions">The client configuration options.</param>
    /// <param name="retrieveAccessToken">A function that returns the current access token.</param>
    /// <param name="serializerSettings">The JSON serializer settings to be used for message serialization.</param>
    /// <returns>The options of a public channel.</returns>
    public static ChannelOptions Public(
        ClientOptions clientOptions,
        Func<string?> retrieveAccessToken,
        JsonSerializerOptions serializerSettings
    ) => new(clientOptions, retrieveAccessToken, serializerSettings, false);

    /// <summary>
    /// Creates options for a private channel, i.e. one authorized against the server's Row Level
    /// Security policies. Required for broadcast replay.
    /// </summary>
    /// <param name="clientOptions">The client configuration options.</param>
    /// <param name="retrieveAccessToken">A function that returns the current access token.</param>
    /// <param name="serializerSettings">The JSON serializer settings to be used for message serialization.</param>
    /// <returns>The options of a private channel.</returns>
    [ImplementedCapability("realtime.subscriptions.private_channel")]
    public static ChannelOptions Private(
        ClientOptions clientOptions,
        Func<string?> retrieveAccessToken,
        JsonSerializerOptions serializerSettings
    ) => new(clientOptions, retrieveAccessToken, serializerSettings, true);
}
