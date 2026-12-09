using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Supabase.Postgrest.Extensions;
using Supabase.Postgrest.Models;

namespace Supabase.Postgrest.Responses;


/// <summary>
/// A successful response from PostgREST whose body is read into models.
/// </summary>
/// <typeparam name="T">The model the rows are read into.</typeparam>
public class ModeledResponse<T> : BaseResponse where T : BaseModel, new()
{
    /// <summary>
    /// The first row of the response, or null when it holds none.
    /// </summary>
    public T? Model => this.Models.FirstOrDefault();

    /// <summary>
    /// The rows of the response, empty when it holds none.
    /// </summary>
    public List<T> Models { get; } = new();

    /// <summary>
    /// The total number of rows the request matched, read from the <c>Content-Range</c> header. It is -1 when a
    /// response with a body carries no total, and 0 when the response has no body.
    /// </summary>
    public int Count = 0;

    /// <summary>
    /// Reads the body of <paramref name="baseResponse"/> into models, and attaches each to the client so it can be
    /// updated or deleted directly.
    /// </summary>
    /// <param name="baseResponse">The response to read.</param>
    /// <param name="serializerSettings">The JSON options used to read the rows.</param>
    /// <param name="getHeaders">Supplies headers for later requests made through the models.</param>
    /// <param name="shouldParse">Whether to read the body; false leaves <see cref="Models"/> empty.</param>
    /// <exception cref="Exceptions.PostgrestException">The body is not valid JSON.</exception>
    public ModeledResponse(BaseResponse baseResponse, JsonSerializerOptions serializerSettings, Func<Dictionary<string, string>>? getHeaders = null, bool shouldParse = true) : base(baseResponse.ClientOptions, baseResponse.ResponseMessage, baseResponse.Content)
    {
        this.Content = baseResponse.Content;
        this.ResponseMessage = baseResponse.ResponseMessage;

        if (!shouldParse || string.IsNullOrEmpty(this.Content)) return;

        var token = Helpers.DeserializeBody<JsonNode>(this, serializerSettings);

        switch (token)
        {
            // A List of models has been returned
            case JsonArray:
                {
                    var deserialized = JsonSerializer.Deserialize<List<T>>(this.Content!, serializerSettings);

                    if (deserialized != null)
                        this.Models = deserialized;

                    foreach (var model in this.Models)
                    {
                        model.AttachTo(baseResponse.ResponseMessage?.RequestMessage?.RequestUri?.GetInstanceUrl().Replace(model.TableName, "").TrimEnd('/'), this.ClientOptions, getHeaders);
                    }

                    break;
                }
            // A single model has been returned
            case JsonObject:
                {
                    this.Models.Clear();

                    var obj = JsonSerializer.Deserialize<T>(this.Content!, serializerSettings);

                    if (obj != null)
                    {
                        obj.AttachTo(baseResponse.ResponseMessage?.RequestMessage?.RequestUri?.GetInstanceUrl().Replace(obj.TableName, "").TrimEnd('/'), this.ClientOptions, getHeaders);

                        this.Models.Add(obj);
                    }

                    break;
                }
        }

        try
        {
            var countStr = baseResponse.ResponseMessage?.Content.Headers.GetValues("Content-Range")
                .FirstOrDefault();
            this.Count = int.Parse(countStr?.Split('/')[1] ?? throw new InvalidOperationException());
        }
        catch (Exception e)
        {
            Debugger.Instance.Log(this, e.Message);
            this.Count = -1;
        }

        Debugger.Instance.Log(this, $"Response: [{baseResponse.ResponseMessage?.StatusCode}]\n" + $"Parsed Models <{typeof(T).Name}>:\n\t{JsonSerializer.Serialize(this.Models, serializerSettings)}\n");
    }
}
