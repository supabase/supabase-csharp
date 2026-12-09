namespace Supabase.Realtime.Models;

/// <summary>
/// A <c>system</c> message the server sends on a channel, such as the postgres_changes subscription result or
/// that the replication connection is ready.
/// </summary>
public class SystemMessage
{
    /// <summary>
    /// The part of the server the message is about, such as <c>postgres_changes</c> or <c>system</c>.
    /// </summary>
    public string? Extension { get; }

    /// <summary>
    /// <c>ok</c> or <c>error</c>.
    /// </summary>
    public string? Status { get; }

    /// <summary>
    /// The server's description of what happened.
    /// </summary>
    public string? Message { get; }

    /// <summary>
    /// The channel the message is about.
    /// </summary>
    public string? Channel { get; }

    /// <summary>
    /// Initializes a system message.
    /// </summary>
    /// <param name="extension">The part of the server the message is about.</param>
    /// <param name="status"><c>ok</c> or <c>error</c>.</param>
    /// <param name="message">The server's description of what happened.</param>
    /// <param name="channel">The channel the message is about.</param>
    public SystemMessage(string? extension, string? status, string? message, string? channel)
    {
        this.Extension = extension;
        this.Status = status;
        this.Message = message;
        this.Channel = channel;
    }
}
