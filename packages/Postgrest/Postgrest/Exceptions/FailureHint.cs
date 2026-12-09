using static Supabase.Postgrest.Exceptions.FailureHint.Reason;
#pragma warning disable CS1591

namespace Supabase.Postgrest.Exceptions;


/// <summary>
/// Reads the cause of a failure from the status code and error code PostgREST answers with.
/// See <see href="https://postgrest.org/en/stable/references/errors.html"/>.
/// </summary>
public static class FailureHint
{
    /// <summary>
    /// The cause of a <see cref="PostgrestException"/>, in <see cref="PostgrestException.Reason"/>.
    /// </summary>
    public enum Reason
    {
        /// <summary>No known cause matches the answer.</summary>
        Unknown,
        /// <summary>The request was not authorized: status 401, or 403 about the API key.</summary>
        NotAuthorized,
        /// <summary>A foreign key constraint was violated (Postgres error 23503).</summary>
        ForeignKeyViolation,
        /// <summary>A unique constraint was violated (Postgres error 23505).</summary>
        UniquenessViolation,
        /// <summary>The server failed with status 500.</summary>
        ServerError,
        /// <summary>The table or view does not exist, or is not in the schema cache.</summary>
        UndefinedTable,
        /// <summary>No function with this name takes these arguments.</summary>
        UndefinedFunction,
        /// <summary>The SDK rejected an argument before sending the request.</summary>
        InvalidArgument,
        /// <summary>The request URL is too long (status 414).</summary>
        UriTooLong,
        /// <summary>The write would affect more rows than <c>MaxAffected</c> allows (PGRST124).</summary>
        MaxAffectedExceeded,
        /// <summary>A read expected exactly one row and matched none or several (PGRST116).</summary>
        UnexpectedRowCount,
        /// <summary>The server cannot answer in the requested format (PGRST107), as when plans are disabled for <c>ExplainAsync</c>.</summary>
        MediaTypeNotAcceptable,
        /// <summary>The schema is not one the API exposes (PGRST106).</summary>
        InvalidSchema,
        /// <summary>No relationship between the tables was found for an embed (PGRST200).</summary>
        UndefinedRelationship
    }

    /// <summary>
    /// Finds the cause of <paramref name="pgex"/> from its status code and content.
    /// </summary>
    /// <param name="pgex">The exception to read.</param>
    /// <returns>The cause, or <see cref="Reason.Unknown"/> when none matches.</returns>
    public static Reason DetectReason(PostgrestException pgex)
    {
        if (pgex.Content == null)
            return Unknown;

        return pgex.StatusCode switch
        {
            401 => NotAuthorized,
            403 when pgex.Content.Contains("apikey") => NotAuthorized,
            404 when pgex.Content.Contains("42883") => UndefinedFunction,
            404 when pgex.Content.Contains("42P01") => UndefinedTable,
            404 when pgex.Content.Contains("PGRST205") => UndefinedTable,
            404 when pgex.Content.Contains("PGRST202") => UndefinedFunction,
            409 when pgex.Content.Contains("23503") => ForeignKeyViolation,
            409 when pgex.Content.Contains("23505") => UniquenessViolation,
            400 when pgex.Content.Contains("PGRST124") => MaxAffectedExceeded,
            400 when pgex.Content.Contains("PGRST200") => UndefinedRelationship,
            406 when pgex.Content.Contains("PGRST116") => UnexpectedRowCount,
            406 when pgex.Content.Contains("PGRST107") => MediaTypeNotAcceptable,
            406 when pgex.Content.Contains("PGRST106") => InvalidSchema,
            414 => UriTooLong,
            500 => ServerError,
            _ => Unknown
        };
    }
}
