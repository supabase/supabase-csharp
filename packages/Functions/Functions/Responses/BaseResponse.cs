using System.Net.Http;
using System.Text.Json.Serialization;

namespace Supabase.Functions.Responses;

/// <summary>
/// An HTTP response and its body as a string.
/// </summary>
public class BaseResponse
{
    /// <summary>
    /// The HTTP response.
    /// </summary>
    [JsonIgnore]
    public HttpResponseMessage? ResponseMessage { get; set; }

    /// <summary>
    /// The response body.
    /// </summary>
    [JsonIgnore]
    public string? Content { get; set; }
}
