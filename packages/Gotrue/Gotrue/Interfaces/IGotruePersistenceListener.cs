using System.Threading;
using System.Threading.Tasks;

namespace Supabase.Gotrue.Interfaces;

/// <summary>
/// Interface for a session persistence auth state handler.
/// </summary>
/// <typeparam name="TSession">The session model.</typeparam>
public interface IGotruePersistenceListener<TSession> where TSession : Session
{
    /// <summary>
    /// The persistence implementation for the client (e.g. file system, local storage, etc).
    /// </summary>
    IGotrueSessionPersistence<TSession> Persistence { get; }

    /// <summary>
    /// Routes auth state changes to the persistence implementation: saves the session when the user signs in, is
    /// updated, verifies an MFA challenge or refreshes the token, and destroys it when the user signs out.
    /// </summary>
    /// <param name="sender">The client whose state changed.</param>
    /// <param name="stateChanged">The auth state the client moved to.</param>
    void EventHandler(IGotrueClient<User, TSession> sender, Constants.AuthState stateChanged);

    /// <summary>
    /// Routes auth state changes to the persistence implementation asynchronously, so an async-only
    /// store (e.g. Blazor WASM local storage) can be awaited instead of blocked.
    /// </summary>
    /// <param name="sender">The client whose state changed.</param>
    /// <param name="stateChanged">The auth state the client moved to.</param>
    /// <param name="cancellationToken">Cancels the persistence call.</param>
    /// <returns>A task that completes once the persistence implementation has handled the change.</returns>
    Task EventHandlerAsync(IGotrueClient<User, TSession> sender, Constants.AuthState stateChanged, CancellationToken cancellationToken = default);
}
