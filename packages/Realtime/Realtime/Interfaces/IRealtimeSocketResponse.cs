using Supabase.Realtime.Socket;

namespace Supabase.Realtime.Interfaces;

/// <summary>
/// A message received from the Realtime server.
/// </summary>
public interface IRealtimeSocketResponse
{
    /// <summary>
    /// The event name as the server sent it, such as <c>phx_reply</c> or <c>broadcast</c>.
    /// </summary>
    string? _event { get; set; }
        
    /// <summary>
    /// The kind of event, read from the event name or the payload.
    /// </summary>
    Constants.EventType Event { get; }
        
    /// <summary>
    /// The payload.
    /// </summary>
    SocketResponsePayload? Payload { get; set; }
        
    /// <summary>
    /// The ref of the message this one replies to, or null when it is not a reply.
    /// </summary>
    string? Ref { get; set; }
        
    /// <summary>
    /// The topic of the channel the message belongs to.
    /// </summary>
    string? Topic { get; set; }
}