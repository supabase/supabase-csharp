using System.Threading.Tasks;
using Supabase.Functions.Interfaces;
using Supabase.Interfaces;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.Models;
using Supabase.Postgrest.Responses;
using Supabase.Realtime;
using Supabase.Storage;
using Supabase.Storage.Interfaces;

namespace Supabase.AspNetCore.Authentication;

internal sealed class UserSupabaseClient(Client client) : IUserSupabaseClient
{
    public IPostgrestClient Postgrest => client.Postgrest;

    public IStorageClient<Bucket, FileObject> Storage => client.Storage;

    public IFunctionsClient Functions => client.Functions;

    public ISupabaseTable<TModel, RealtimeChannel> From<TModel>() where TModel : BaseModel, new() => client.From<TModel>();

    public ISupabaseTable<TModel, RealtimeChannel> From<TModel>(string tableName) where TModel : BaseModel, new() => client.From<TModel>(tableName);

    public Task<BaseResponse> Rpc(string procedureName, object? parameters) => client.Rpc(procedureName, parameters);

    public Task<TModeledResponse?> Rpc<TModeledResponse>(string procedureName, object? parameters) => client.Rpc<TModeledResponse>(procedureName, parameters);
}
