using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;

namespace Supabase.Interfaces;

/// <summary>
/// Contract representing a wrapper <see cref="Functions"/> client.
/// </summary>
public interface ISupabaseFunctions
{
    /// <summary>
    /// Invokes an Edge Function.
    /// </summary>
    /// <param name="functionName">The name of the function to invoke.</param>
    /// <param name="body">The body to send, or null to send none.</param>
    /// <returns>A task whose result is the response body as a string.</returns>
    Task<string> Invoke(string functionName, Dictionary<string, object>? body = null);

    /// <summary>
    /// Invokes an Edge Function and deserializes the response body.
    /// </summary>
    /// <param name="functionName">The name of the function to invoke.</param>
    /// <param name="body">The body to send, or null to send none.</param>
    /// <typeparam name="T">Model representing data to deserialize the response into</typeparam>
    /// <returns>A task whose result is the deserialized model.</returns>
    Task<T?> Invoke<T>(string functionName, Dictionary<string, object>? body = null) where T : class;

    /// <summary>
    /// Invokes an Edge Function and returns the <see cref="HttpContent"/> for the caller to parse.
    /// </summary>
    /// <param name="functionName">The name of the function to invoke.</param>
    /// <param name="body">The body to send, or null to send none.</param>
    /// <returns>A task whose result is the response content.</returns>
    Task<HttpContent> RawInvoke(string functionName, Dictionary<string, object>? body = null);
}
