using System.Collections.Generic;
using System.Text.Json.Serialization;
using Supabase.Core.Attributes;

namespace Supabase.Realtime.PostgresChanges;

/// <summary>
/// A postgres_changes listener: the schema, table, row filter and change type a channel listens to.
/// </summary>
/// <example>
/// <code><![CDATA[
/// new PostgresChangesOptions("public", "messages", PostgresChangesOptions.ListenType.Inserts, $"room_id=eq.{roomId}");
/// ]]></code>
/// </example>
public class PostgresChangesOptions
{
    /// <summary>
    /// The change types a listener can receive.
    /// </summary>
    public enum ListenType
    {
        /// <summary>
        /// Every change type.
        /// </summary>
        [MapTo("*")]
        All,
        /// <summary>
        /// INSERT events
        /// </summary>
        [MapTo("INSERT")]
        Inserts,
        /// <summary>
        /// UPDATE events
        /// </summary>
        [MapTo("UPDATE")]
        Updates,
        /// <summary>
        /// DELETE events
        /// </summary>
        [MapTo("DELETE")]
        Deletes
    }

    /// <summary>
    /// The schema for this listener, likely: `public`
    /// </summary>
    [JsonPropertyName("schema")]
    public string Schema { get; set; }

    /// <summary>
    /// The table for this listener, can be: `*` matching all tables in schema. When <c>null</c>
    /// (a schema-wide listener), the <c>table</c> key is omitted from the join payload rather than
    /// sent as <c>null</c>.
    /// </summary>
    [JsonPropertyName("table")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Table { get; set; }

    /// <summary>
    /// The filter for this listener. Comma-joined conditions are applied as AND.
    /// </summary>
    [JsonPropertyName("filter")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [ImplementedCapability("realtime.subscriptions.postgres_changes_filter", "Filter is a hand-built PostgREST string (e.g. 'user_id=eq.{id}'), untied to the model.")]
    [ImplementedCapability("realtime.subscriptions.postgres_changes_multiple_filters")]
    public string? Filter { get; set; }

    /// <summary>
    /// Extra parameters sent with the listener.
    /// </summary>
    [JsonPropertyName("parameters")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, string>? Parameters { get; set; }

    /// <summary>
    /// The change type as the server names it: <c>*</c>, <c>INSERT</c>, <c>UPDATE</c> or <c>DELETE</c>.
    /// </summary>
    [JsonPropertyName("event")]
    public string Event => Core.Helpers.GetMappedToAttr(this.listenType).Mapping!;

    private readonly ListenType listenType;

    /// <summary>
    /// Initializes a postgres_changes listener.
    /// </summary>
    /// <param name="schema">The Postgres schema to listen to.</param>
    /// <param name="table">The table to listen to, or null for every table in the schema.</param>
    /// <param name="eventType">The change type to listen to.</param>
    /// <param name="filter">A row filter in PostgREST syntax, such as <c>id=eq.1</c>, or null for every row.</param>
    /// <param name="parameters">Extra parameters sent with the listener.</param>
    public PostgresChangesOptions(string schema, string? table = null, ListenType eventType = ListenType.All, string? filter = null, Dictionary<string, string>? parameters = null)
    {
        this.listenType = eventType;
        this.Schema = schema;
        this.Table = table;
        this.Filter = filter;
        this.Parameters = parameters;
    }

    private bool Equals(PostgresChangesOptions other) => this.listenType == other.listenType && this.Schema == other.Schema && this.Table == other.Table && this.Filter == other.Filter;

    /// <summary>
    /// Whether <paramref name="obj"/> is a listener with the same change type, schema, table and filter.
    /// <see cref="Parameters"/> is not compared.
    /// </summary>
    /// <param name="obj">The object to compare with.</param>
    /// <returns><c>true</c> when the listeners match, <c>false</c> otherwise.</returns>
    public override bool Equals(object? obj)
    {
        if (obj is null) return false;
        if (obj.GetType() != this.GetType()) return false;
        return this.Equals((PostgresChangesOptions) obj);
    }

    /// <summary>
    /// Returns a hash code built from the change type, schema, table and filter.
    /// </summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode()
    {
        unchecked
        {
            var hashCode = (int) this.listenType;
            hashCode = (hashCode * 397) ^ this.Schema.GetHashCode();
            hashCode = (hashCode * 397) ^ (this.Table != null ? this.Table.GetHashCode() : 0);
            hashCode = (hashCode * 397) ^ (this.Filter != null ? this.Filter.GetHashCode() : 0);
            return hashCode;
        }
    }
}
