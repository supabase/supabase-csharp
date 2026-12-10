using System.Collections.Generic;
using System.Threading.Tasks;
using Supabase.Core.Attributes;
using Supabase.Interfaces;
using Supabase.Postgrest;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.Models;
using Supabase.Realtime;
using Supabase.Realtime.Interfaces;
using static Supabase.Realtime.PostgresChanges.PostgresChangesOptions;

namespace Supabase;

/// <summary>
/// A Supabase wrapper for a Postgrest Table.
/// </summary>
/// <typeparam name="TModel">Model that implements <see cref="BaseModel"/></typeparam>
public class SupabaseTable<TModel> : Table<TModel>, ISupabaseTable<TModel, RealtimeChannel>
    where TModel : BaseModel, new()
{
    private RealtimeChannel? channel;
    private readonly IPostgrestClient postgrestClient;
    private readonly IRealtimeClient<RealtimeSocket, RealtimeChannel> realtimeClient;
    private readonly string? listeningSchema;

    /// <summary>
    /// A Supabase wrapper for a Postgrest table, whose changes are listened to in the schema its requests target
    /// (<see cref="Table{TModel}.Schema"/>).
    /// </summary>
    /// <param name="postgrestClient">The client the table's requests go through.</param>
    /// <param name="realtimeClient">The client the table's changes are listened to through.</param>
    public SupabaseTable(IPostgrestClient postgrestClient,
        IRealtimeClient<RealtimeSocket, RealtimeChannel> realtimeClient) : base(
        postgrestClient.BaseUrl, Postgrest.Client.SerializerSettings(postgrestClient.Options),
        postgrestClient.Options)
    {
        this.postgrestClient = postgrestClient;
        this.realtimeClient = realtimeClient;
        this.GetHeaders = postgrestClient.GetHeaders;
    }

    /// <summary>
    /// A Supabase wrapper for a Postgrest table, whose changes are listened to in <paramref name="schema"/>.
    /// </summary>
    /// <param name="postgrestClient">The client the table's requests go through.</param>
    /// <param name="realtimeClient">The client the table's changes are listened to through.</param>
    /// <param name="schema">The schema to listen to the table's changes in.</param>
    public SupabaseTable(IPostgrestClient postgrestClient,
        IRealtimeClient<RealtimeSocket, RealtimeChannel> realtimeClient, string schema = "public")
        : this(postgrestClient, realtimeClient) => this.listeningSchema = schema;

    internal SupabaseTable(string tableName, IPostgrestClient postgrestClient,
        IRealtimeClient<RealtimeSocket, RealtimeChannel> realtimeClient) : base(
        postgrestClient.BaseUrl, tableName, Postgrest.Client.SerializerSettings(postgrestClient.Options),
        postgrestClient.Options)
    {
        this.postgrestClient = postgrestClient;
        this.realtimeClient = realtimeClient;
        this.GetHeaders = postgrestClient.GetHeaders;
    }

    /// <inheritdoc />
    [ImplementedCapability("realtime.subscriptions.postgres_changes", "Model-typed path via SupabaseTable.On (blessed) plus the low-level Channel().Register(PostgresChangesOptions).")]
    public async Task<RealtimeChannel> On(ListenType listenType, IRealtimeChannel.PostgresChangesHandler handler)
    {
        if (this.channel == null)
        {
            var parameters = new Dictionary<string, string>();

            // In regard to: https://github.com/supabase/supabase-js/pull/270
            var headers = this.postgrestClient?.GetHeaders?.Invoke();
            if (headers != null && headers.TryGetValue("Authorization", out var header))
            {
                parameters.Add("user_token", header.Split(' ')[1]);
            }

            this.channel = this.realtimeClient.Channel("realtime", this.listeningSchema ?? this.Schema, this.TableName, parameters: parameters);
        }

        if (this.realtimeClient.Socket == null || !this.realtimeClient.Socket.IsConnected)
            await this.realtimeClient.ConnectAsync().ConfigureAwait(false);

        this.channel.AddPostgresChangeHandler(listenType, handler);

        await this.channel.Subscribe().ConfigureAwait(false);
        return this.channel;
    }
}
