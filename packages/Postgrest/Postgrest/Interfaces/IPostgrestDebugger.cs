using Supabase.Postgrest.Exceptions;

namespace Supabase.Postgrest.Interfaces;

/// <summary>
/// Receives the debug messages of the Postgrest client.
/// </summary>
public interface IPostgrestDebugger
{
    /// <summary>
    /// Receives a debug message.
    /// </summary>
    /// <param name="sender">The object that logged the message.</param>
    /// <param name="message">The message.</param>
    /// <param name="exception">The exception the message reports, if any.</param>
    delegate void DebugEventHandler(object? sender, string message, PostgrestException? exception);

    /// <summary>
    /// Adds a handler that receives the debug messages.
    /// </summary>
    /// <param name="handler">The handler to add.</param>
    void AddDebugHandler(DebugEventHandler handler);
    /// <summary>
    /// Removes a handler added with <see cref="AddDebugHandler"/>.
    /// </summary>
    /// <param name="handler">The handler to remove.</param>
    void RemoveDebugHandler(DebugEventHandler handler);
    /// <summary>
    /// Removes every handler added with <see cref="AddDebugHandler"/>.
    /// </summary>
    void ClearDebugHandlers();
    /// <summary>
    /// Sends a message to every handler.
    /// </summary>
    /// <param name="sender">The object that logs the message.</param>
    /// <param name="message">The message.</param>
    /// <param name="exception">The exception the message reports, if any.</param>
    void Log(object? sender, string message, PostgrestException? exception = null);
}
