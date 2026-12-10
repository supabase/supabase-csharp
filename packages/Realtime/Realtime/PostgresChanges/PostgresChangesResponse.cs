using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.Models;
using Supabase.Realtime.Socket;

namespace Supabase.Realtime.PostgresChanges;

/// <summary>
/// A postgres_changes message whose record is read into <typeparamref name="T"/>.
/// </summary>
/// <typeparam name="T">The model the record and old record are read into.</typeparam>
public class PostgresChangesResponse<T> : SocketResponse<PostgresChangesPayload<T>> where T : class
{
    /// <summary>Parameterless constructor used by System.Text.Json when deserializing.</summary>
    public PostgresChangesResponse() { }

    /// <inheritdoc />
    public PostgresChangesResponse(JsonSerializerOptions serializerSettings) : base(serializerSettings)
    {
    }
}

/// <summary>
/// A postgres changes event.
/// </summary>
public class PostgresChangesResponse : SocketResponse<PostgresChangesPayload<SocketResponsePayload>>
{
    /// <summary>Parameterless constructor used by System.Text.Json when deserializing.</summary>
    public PostgresChangesResponse() { }

    /// <inheritdoc />
    public PostgresChangesResponse(JsonSerializerOptions serializerSettings) : base(serializerSettings)
    {
    }

    /// <summary>
    /// Postgrest client set by <see cref="Supabase.Realtime.RealtimeChannel"/> from
    /// <see cref="Supabase.Realtime.ClientOptions.PostgrestClient"/>, used to attach its context to models
    /// returned by <see cref="Model{TModel}"/>/<see cref="OldModel{TModel}"/>.
    /// </summary>
    internal IPostgrestClient? PostgrestClient { get; set; }

    /// <summary>
    /// Reads the changed record into <typeparamref name="TModel"/>. When <see cref="ClientOptions.PostgrestClient"/>
    /// is set, the model is attached to it, so it can be updated or deleted directly in the table the change happened in.
    /// </summary>
    /// <typeparam name="TModel">The model the record is read into.</typeparam>
    /// <returns>The record, or null when the change carries none, such as a delete.</returns>
    /// <example>
    /// <code><![CDATA[
    /// channel.OnPostgresChange((_, change) => Console.WriteLine(change.Model<Todo>()?.Title),
    ///     PostgresChangesOptions.ListenType.Inserts, new PostgresChangesFilter { Table = "todos" });
    /// ]]></code>
    /// </example>
    public virtual TModel? Model<TModel>() where TModel : BaseModel, new()
    {
        if (this.Json == null || this.Payload?.Data == null)
            return null;

        var response = JsonSerializer.Deserialize<PostgresChangesResponse<TModel>>(this.Json, this.SerializerSettings);
        var model = response?.Payload?.Data?.Record;
        if (model != null)
            this.AttachToTheTableOfTheChange(model);
        return model;
    }

    /// <summary>
    /// Reads the record as it was before an update or delete into <typeparamref name="TModel"/>. When
    /// <see cref="ClientOptions.PostgrestClient"/> is set, the model is attached to it, for the table the change happened in.
    /// The server sends the whole previous row only when the table's replica identity is full:
    /// <c>ALTER TABLE your_table REPLICA IDENTITY FULL</c>.
    /// </summary>
    /// <typeparam name="TModel">The model the old record is read into.</typeparam>
    /// <returns>The old record, or null when the change carries none, such as an insert.</returns>
    public virtual TModel? OldModel<TModel>() where TModel : BaseModel, new()
    {
        if (this.Json == null || this.Payload?.Data == null)
            return null;

        var response = JsonSerializer.Deserialize<PostgresChangesResponse<TModel>>(this.Json, this.SerializerSettings);
        var model = response?.Payload?.Data?.OldRecord;
        if (model != null)
            this.AttachToTheTableOfTheChange(model);
        return model;
    }

    private void AttachToTheTableOfTheChange<TModel>(TModel model) where TModel : BaseModel
    {
        var table = this.Payload?.Data?.Table;
        if (table == null)
            this.PostgrestClient?.Attach(model);
        else
            this.PostgrestClient?.Attach(model, table);
    }
}

/// <summary>
/// The payload of a postgres_changes message.
/// </summary>
/// <typeparam name="T">The type the record and old record are read into.</typeparam>
public class PostgresChangesPayload<T> where T : class
{
    /// <summary>
    /// The change: its table, type, record and old record.
    /// </summary>
    [JsonPropertyName("data")]
    public SocketResponsePayload<T>? Data { get; set; }

    /// <summary>
    /// The ids of the channel's postgres_changes listeners the change matches.
    /// </summary>
    [JsonPropertyName("ids")]
    public List<int?> Ids { get; set; }
}
