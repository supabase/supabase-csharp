using Websocket.Client;

namespace Supabase.Realtime.Exceptions;

/// <summary>
/// Classifies why a Realtime operation failed.
/// </summary>
public static class FailureHint
{
    /// <summary>
    /// The kinds of failure, carried by <see cref="RealtimeException.Reason"/>.
    /// </summary>
    public enum Reason
    {
        /// <summary>
        /// Catchall for any kind of failure that is presently untyped.
        /// </summary>
        Unknown,

        /// <summary>
        /// A push timeout
        /// </summary>
        PushTimeout,

        /// <summary>
        /// Channel is not open
        /// </summary>
        ChannelNotOpen,

        /// <summary>
        /// Channel cannot be joined
        /// </summary>
        ChannelJoinFailure,

        /// <summary>
        /// Socket has errored, either in connection or reconnection.
        /// </summary>
        SocketError,

        /// <summary>
        /// Connection has been lost
        /// </summary>
        ConnectionLost,

        /// <summary>
        /// No message has been received, usually given by server.
        /// If seen, please open an issue.
        /// </summary>
        ConnectionStale,

        /// <summary>
        /// Cannot make changes after subscribe
        /// </summary>
        StateInvalid,

        /// <summary>
        /// The sender has no policy that lets it store a broadcast. The broadcast was delivered but not stored.
        /// </summary>
        PersistenceUnauthorized,

        /// <summary>
        /// The server failed to store a broadcast. The broadcast was delivered but not stored.
        /// </summary>
        PersistenceFailed,

        /// <summary>
        /// The server refused the ttl. The broadcast was neither delivered nor stored.
        /// </summary>
        PersistenceInvalidTtl,
    }

    /// <summary>
    /// Reads the failure reason from a websocket disconnection.
    /// </summary>
    /// <param name="info">What the websocket reported about the disconnection.</param>
    /// <returns><see cref="Reason.SocketError"/> for an error, <see cref="Reason.ConnectionStale"/> when no message
    /// arrived in time, <see cref="Reason.ConnectionLost"/> for a lost connection, and <see cref="Reason.Unknown"/>
    /// otherwise.</returns>
    public static Reason Parse(DisconnectionInfo info)
    {
        return info.Type switch
        {
            DisconnectionType.Error => Reason.SocketError,
            DisconnectionType.NoMessageReceived => Reason.ConnectionStale,
            DisconnectionType.Lost => Reason.ConnectionLost,
            DisconnectionType.ByServer => Reason.Unknown,
            _ => Reason.Unknown,
        };
    }

    internal static Reason Parse(string? code) => code switch
    {
        "persistence_unauthorized" => Reason.PersistenceUnauthorized,
        "persistence_failed" => Reason.PersistenceFailed,
        "persistence_invalid_ttl" => Reason.PersistenceInvalidTtl,
        _ => Reason.Unknown,
    };
}
