using System;
using Supabase.Realtime.Exceptions;

namespace Supabase.Realtime.Interfaces;

/// <summary>
/// Passes the client's debug messages to the handlers added to it.
/// </summary>
public interface IRealtimeDebugger
{
    /// <summary>
    /// Handles a debug message.
    /// </summary>
    /// <param name="sender">The object that logged the message.</param>
    /// <param name="message">The message.</param>
    /// <param name="exception">The exception the message is about, or null.</param>
    delegate void DebugEventHandler(object sender, string message, Exception? exception);

    /// <summary>
    /// Adds a handler called for every debug message.
    /// </summary>
    /// <param name="handler">The handler to add.</param>
    void AddDebugHandler(DebugEventHandler handler);

    /// <summary>
    /// Removes a handler added with <see cref="AddDebugHandler"/>.
    /// </summary>
    /// <param name="handler">The handler to remove.</param>
    void RemoveDebugHandler(IRealtimeDebugger.DebugEventHandler handler);

    /// <summary>
    /// Removes every debug handler.
    /// </summary>
    void ClearDebugHandlers();

    /// <summary>
    /// Passes a debug message to every handler.
    /// </summary>
    /// <param name="sender">The object logging the message.</param>
    /// <param name="message">The message.</param>
    /// <param name="exception">The exception the message is about, or null.</param>
    void Log(object sender, string message, Exception? exception = null);
}