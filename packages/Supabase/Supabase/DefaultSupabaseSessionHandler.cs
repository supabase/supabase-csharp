using Supabase.Gotrue;
using Supabase.Gotrue.Interfaces;

namespace Supabase;

/// <summary>
/// A session handler that persists nothing, so the session lives only in memory.
/// </summary>
[System.Obsolete("Use SessionPersistence.Disabled. DefaultSupabaseSessionHandler is removed in 9.0.0.")]
public class DefaultSupabaseSessionHandler : IGotrueSessionPersistence<Session>
{
    /// <summary>
    /// Does nothing.
    /// </summary>
    /// <param name="session">The session, which is not saved.</param>
    public void SaveSession(Session session)
    {
    }

    /// <summary>
    /// Does nothing.
    /// </summary>
    public void DestroySession()
    {
    }

    /// <summary>
    /// Loads nothing.
    /// </summary>
    /// <returns>Always null.</returns>
    public Session? LoadSession() => null;
}