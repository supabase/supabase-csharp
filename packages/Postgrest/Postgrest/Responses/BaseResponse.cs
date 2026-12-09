using System.Net.Http;
using System.Text.Json.Serialization;
#pragma warning disable CS1591
namespace Supabase.Postgrest.Responses;


/// <summary>
/// A successful response from PostgREST: the HTTP response and its body.
/// </summary>
public class BaseResponse
{
    /// <summary>
    /// The HTTP response, with its status code and headers.
    /// </summary>
    [JsonIgnore]
    public HttpResponseMessage? ResponseMessage { get; set; }

    /// <summary>
    /// The body of the response, as text.
    /// </summary>
    [JsonIgnore]
    public string? Content { get; set; }

    /// <summary>
    /// The options of the client that sent the request.
    /// </summary>
    [JsonIgnore]
    public ClientOptions ClientOptions { get; set; }

    /// <summary>
    /// Creates a response.
    /// </summary>
    /// <param name="clientOptions">The options of the client that sent the request.</param>
    /// <param name="responseMessage">The HTTP response.</param>
    /// <param name="content">The body of the response, as text.</param>
    public BaseResponse(ClientOptions clientOptions, HttpResponseMessage? responseMessage, string? content)
    {
        this.ClientOptions = clientOptions;
        this.ResponseMessage = responseMessage;
        this.Content = content;
    }
}
