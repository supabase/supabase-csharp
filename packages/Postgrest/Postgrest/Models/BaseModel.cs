using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Exceptions;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.QueryTableByName;
using Supabase.Postgrest.Responses;

#pragma warning disable CS1591

namespace Supabase.Postgrest.Models;


/// <summary>
/// The base class of a model: a C# class whose properties map the columns of a table or view, marked with
/// <see cref="TableAttribute"/>, <see cref="PrimaryKeyAttribute"/>, <see cref="ColumnAttribute"/> and
/// <see cref="ReferenceAttribute"/>.
/// </summary>
/// <example>
/// <code><![CDATA[
/// [Table("movies")]
/// public class Movie : BaseModel
/// {
///     [PrimaryKey("id")]
///     public int Id { get; set; }
///
///     [Column("name")]
///     public string Name { get; set; } = "";
/// }
/// ]]></code>
/// </example>
public abstract class BaseModel
{
    /// <summary>
    /// The base URL of the PostgREST API the model was read from, used by <see cref="Update{T}"/> and
    /// <see cref="Delete{T}"/>. Set when a client returns or attaches the model.
    /// </summary>
    [JsonIgnore]
    public string? BaseUrl { get; set; }

    /// <summary>
    /// The options of the client the model was read from, used by <see cref="Update{T}"/> and <see cref="Delete{T}"/>.
    /// Set when a client returns or attaches the model.
    /// </summary>
    [JsonIgnore]
    public ClientOptions? RequestClientOptions { get; set; }

    [JsonIgnore]
    internal Func<Dictionary<string, string>>? GetHeaders { get; set; }

    private RelationName? readFrom;

    internal void AttachTo(string? baseUrl, ClientOptions? options, Func<Dictionary<string, string>>? getHeaders)
    {
        this.BaseUrl = baseUrl;
        this.RequestClientOptions = options;
        this.GetHeaders = getHeaders;
    }

    internal void AttachTo(string? baseUrl, ClientOptions? options, Func<Dictionary<string, string>>? getHeaders, RelationName? relation)
    {
        this.AttachTo(baseUrl, options, getHeaders);
        this.readFrom = relation;
    }


    /// <summary>
    /// Updates the row whose primary key matches this model's with the model's values, through the client the model
    /// was read from. A model read from a table opened by name with <see cref="IPostgrestClient.From{T}(string)"/>
    /// updates its row in that table; any other model updates its row in the table its <see cref="TableAttribute"/> names.
    /// </summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <typeparam name="T">The model type, the type of this instance.</typeparam>
    /// <returns>The updated row, as the server returns it.</returns>
    /// <exception cref="PostgrestException"><see cref="BaseUrl"/> is not set, the model has no primary key, or the server rejects the update.</exception>
    /// <example>
    /// <code><![CDATA[
    /// movie.Name = "Aliens";
    /// await movie.Update<Movie>();
    /// ]]></code>
    /// </example>
    public Task<ModeledResponse<T>> Update<T>(CancellationToken cancellationToken = default) where T : BaseModel, new()
    {
        if (this.BaseUrl != null)
        {
            var client = new Client(this.BaseUrl, this.RequestClientOptions)
            {
                GetHeaders = this.GetHeaders
            };
            return this.TableOfThisRow<T>(client).Update((T) this, cancellationToken: cancellationToken);
        }

        throw new PostgrestException("`BaseUrl` should be set in the model.");
    }

    /// <summary>
    /// Deletes the row whose primary key matches this model's, through the client the model was read from. A model read
    /// from a table opened by name with <see cref="IPostgrestClient.From{T}(string)"/> deletes its row in that table; any
    /// other model deletes its row in the table its <see cref="TableAttribute"/> names.
    /// </summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <typeparam name="T">The model type, the type of this instance.</typeparam>
    /// <returns>A task that completes when the row is deleted.</returns>
    /// <exception cref="PostgrestException"><see cref="BaseUrl"/> is not set, the model has no primary key, or the server rejects the delete.</exception>
    public virtual Task Delete<T>(CancellationToken cancellationToken = default) where T : BaseModel, new()
    {
        if (this.BaseUrl == null)
            throw new PostgrestException("`BaseUrl` should be set in the model.") { Reason = FailureHint.Reason.ServerError };

        var client = new Client(this.BaseUrl, this.RequestClientOptions)
        {
            GetHeaders = this.GetHeaders
        };

        return this.TableOfThisRow<T>(client).Delete((T) this, cancellationToken: cancellationToken);
    }

    private IPostgrestTable<T> TableOfThisRow<T>(Client client) where T : BaseModel, new() =>
        this.readFrom is null ? client.Table<T>() : client.From<T>(this.readFrom.Value);


    /// <summary>
    /// The name of the model's table, from its <see cref="TableAttribute"/>, or the class name when it has none.
    /// </summary>
    [JsonIgnore]
    public string TableName
    {
        get
        {
            var attribute = Attribute.GetCustomAttribute(this.GetType(), typeof(TableAttribute));

            return attribute is TableAttribute tableAttr ? tableAttr.Name : this.GetType().Name;
        }
    }

    /// <summary>
    /// The values of the model's primary key columns, keyed by the <see cref="PrimaryKeyAttribute"/> of each.
    /// A composite key has several entries.
    /// </summary>
    /// <exception cref="PostgrestException">No property of the model has a <see cref="PrimaryKeyAttribute"/>.</exception>
    [JsonIgnore]
    public Dictionary<PrimaryKeyAttribute, object> PrimaryKey
    {
        get
        {
            var result = new Dictionary<PrimaryKeyAttribute, object>();
            var propertyInfos = this.GetType().GetProperties();

            foreach (var info in propertyInfos)
            {
                var hasAttr = Attribute.GetCustomAttribute(info, typeof(PrimaryKeyAttribute));

                if (hasAttr is PrimaryKeyAttribute pka)
                {
                    result.Add(pka, info.GetValue(this));
                }
            }

            if (result.Count > 0)
                return result;

            throw new PostgrestException("Models must specify their Primary Key via the [PrimaryKey] Attribute") { Reason = FailureHint.Reason.InvalidArgument };
        }
    }
}
