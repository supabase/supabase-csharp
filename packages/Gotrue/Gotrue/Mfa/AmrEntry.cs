namespace Supabase.Gotrue.Mfa;

/// <summary>
/// One entry of the access token's <c>amr</c> claim: a method the user signed in with, and when.
/// </summary>
public class AmrEntry
{
    /// <summary>
    /// Authentication method name.
    /// </summary>
    public string Method { get; set; }

    /// <summary>
    /// Timestamp when the method was successfully used. Represents number of
    /// seconds since 1st January 1970 (UNIX epoch) in UTC.
    /// </summary>
    public long Timestamp { get; set; }
}