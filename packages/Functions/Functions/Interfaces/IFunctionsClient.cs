using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Core.Interfaces;

namespace Supabase.Functions.Interfaces;

/// <summary>
/// Represents a contract for a Supabase Functions Client
/// </summary>
public interface IFunctionsClient : IGettableHeaders
{
    /// <summary>
    /// Invokes a function and reads its response body as a string.
    /// </summary>
    /// <param name="url">The name of the function, appended to the client's base URL.</param>
    /// <param name="token">
    /// The bearer token for this call. When null, the client uses <see cref="ClientOptions.RetrieveAccessToken"/>
    /// or the token set with <see cref="SetAuth"/>.
    /// </param>
    /// <param name="options">The body, headers, method, region and timeout of the call. Null uses the defaults.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task whose result is the response body.</returns>
    /// <exception cref="Exceptions.FunctionsException">
    /// The function returns a non-success status code, or the Edge Functions relay returns an error in its place.
    /// </exception>
    /// <exception cref="TaskCanceledException">The request takes longer than <see cref="Client.InvokeFunctionOptions.HttpTimeout"/>.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var greeting = await client.Invoke("hello-world", options: new Client.InvokeFunctionOptions
    /// {
    ///     Body = new Dictionary<string, object> { ["name"] = "Ada" }
    /// });
    /// ]]></code>
    /// </example>
    Task<string> Invoke(string url, string? token = null, Client.InvokeFunctionOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Invokes a function and deserializes its JSON response body into <typeparamref name="T"/>.
    /// </summary>
    /// <param name="url">The name of the function, appended to the client's base URL.</param>
    /// <param name="token">
    /// The bearer token for this call. When null, the client uses <see cref="ClientOptions.RetrieveAccessToken"/>
    /// or the token set with <see cref="SetAuth"/>.
    /// </param>
    /// <param name="options">The body, headers, method, region and timeout of the call. Null uses the defaults.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <typeparam name="T">The type the response body is deserialized into.</typeparam>
    /// <returns>A task whose result is the deserialized body, or null when the body is empty.</returns>
    /// <exception cref="Exceptions.FunctionsException">
    /// The function returns a non-success status code, or the Edge Functions relay returns an error in its place.
    /// </exception>
    /// <exception cref="TaskCanceledException">The request takes longer than <see cref="Client.InvokeFunctionOptions.HttpTimeout"/>.</exception>
    /// <exception cref="System.Text.Json.JsonException">The response body is not valid JSON for <typeparamref name="T"/>.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var order = await client.Invoke<Order>("create-order", options: new Client.InvokeFunctionOptions
    /// {
    ///     Body = new Dictionary<string, object> { ["productId"] = 42, ["quantity"] = 2 }
    /// });
    /// ]]></code>
    /// </example>
    Task<T?> Invoke<T>(string url, string? token = null, Client.InvokeFunctionOptions? options = null, CancellationToken cancellationToken = default) where T : class;

    /// <summary>
    /// Invokes a function and returns its response content, read in full, to read as a string, a stream or bytes.
    /// </summary>
    /// <param name="url">The name of the function, appended to the client's base URL.</param>
    /// <param name="token">
    /// The bearer token for this call. When null, the client uses <see cref="ClientOptions.RetrieveAccessToken"/>
    /// or the token set with <see cref="SetAuth"/>.
    /// </param>
    /// <param name="options">The body, headers, method, region and timeout of the call. Null uses the defaults.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task whose result is the response content.</returns>
    /// <exception cref="Exceptions.FunctionsException">
    /// The function returns a non-success status code, or the Edge Functions relay returns an error in its place.
    /// </exception>
    /// <exception cref="TaskCanceledException">The request takes longer than <see cref="Client.InvokeFunctionOptions.HttpTimeout"/>.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var content = await client.RawInvoke("render-image");
    /// var bytes = await content.ReadAsByteArrayAsync();
    /// ]]></code>
    /// </example>
    Task<HttpContent> RawInvoke(string url, string? token = null, Client.InvokeFunctionOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Invokes a function and returns a successful response as soon as its headers arrive, so the body can be read
    /// as it streams. <see cref="Client.InvokeFunctionOptions.HttpTimeout"/> covers the request and any error body.
    /// </summary>
    /// <param name="url">The name of the function, appended to the client's base URL.</param>
    /// <param name="token">
    /// The bearer token for this call. When null, the client uses <see cref="ClientOptions.RetrieveAccessToken"/>
    /// or the token set with <see cref="SetAuth"/>.
    /// </param>
    /// <param name="options">The body, headers, method, region and timeout of the call. Null uses the defaults.</param>
    /// <param name="cancellationToken">Cancels the request and error-body reads. Cancel successful body reads separately.</param>
    /// <returns>A task whose result is the response, which the caller must dispose.</returns>
    /// <exception cref="Exceptions.FunctionsException">
    /// The function returns a non-success status code, or the Edge Functions relay returns an error in its place.
    /// </exception>
    /// <exception cref="TaskCanceledException">The request takes longer than <see cref="Client.InvokeFunctionOptions.HttpTimeout"/>.</exception>
    /// <example>
    /// <code><![CDATA[
    /// using var response = await client.InvokeStream("chat");
    /// using var reader = new StreamReader(await response.Content.ReadAsStreamAsync());
    /// while (await reader.ReadLineAsync() is { } line)
    ///     Console.WriteLine(line);
    /// ]]></code>
    /// </example>
    Task<HttpResponseMessage> InvokeStream(string url, string? token = null, Client.InvokeFunctionOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets the bearer token for calls that pass no token. It replaces any other Authorization header,
    /// including the session token that Supabase.Client sends.
    /// </summary>
    /// <param name="token">The bearer token, usually a user's access token.</param>
    /// <example>
    /// <code><![CDATA[
    /// client.SetAuth(session.AccessToken);
    /// var profile = await client.Invoke("get-profile");
    /// ]]></code>
    /// </example>
    void SetAuth(string token);
}
