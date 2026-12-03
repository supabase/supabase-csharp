using static Supabase.Postgrest.Exceptions.FailureHint.Reason;
#pragma warning disable CS1591

namespace Supabase.Postgrest.Exceptions;


/// <summary>
/// https://postgrest.org/en/v10.2/errors.html?highlight=exception#http-status-codes
/// </summary>
public static class FailureHint
{
    public enum Reason
    {
        Unknown,
        NotAuthorized,
        ForeignKeyViolation,
        UniquenessViolation,
        ServerError,
        UndefinedTable,
        UndefinedFunction,
        InvalidArgument,
        UriTooLong,
        MaxAffectedExceeded,
        UnexpectedRowCount,
        MediaTypeNotAcceptable,
        InvalidSchema,
        UndefinedRelationship
    }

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
