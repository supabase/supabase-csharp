using static Supabase.Functions.Exceptions.FailureHint.Reason;

namespace Supabase.Functions.Exceptions
{
    /// <summary>
    /// Classifies why a function invocation failed.
    /// </summary>
    public static class FailureHint
    {
        /// <summary>
        /// Why a function invocation failed.
        /// </summary>
        public enum Reason
        {
            /// <summary>
            /// The status code and body match no known reason.
            /// </summary>
            Unknown,
            /// <summary>
            /// The request was not authorized: a 401, or a 403 whose body mentions the API key.
            /// </summary>
            NotAuthorized,
            /// <summary>
            /// The function failed with a 500. Check the function's logs in Supabase.
            /// </summary>
            Internal,
        }

        /// <summary>
        /// Detects why an invocation failed from the status code and body of <paramref name="ex"/>.
        /// </summary>
        /// <param name="ex">The exception of the failed invocation.</param>
        /// <returns>The detected reason, or <see cref="Reason.Unknown"/> when the exception has no body or no known reason matches.</returns>
        public static Reason DetectReason(FunctionsException ex)
        {
            if (ex.Content == null)
                return Unknown;

            return ex.StatusCode switch
            {
                401 => NotAuthorized,
                403 when ex.Content.Contains("apikey") => NotAuthorized,
                500 => Internal,
                _ => Unknown
            };
        }
    }
}