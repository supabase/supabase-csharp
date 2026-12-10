using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Supabase.Postgrest.Models;
using Supabase.Postgrest.QueryTableByName;
using Supabase.Postgrest.Responses;

namespace Supabase.Postgrest.Common;

internal sealed class ModelAttachment
{
    private readonly string baseUrl;
    private readonly ClientOptions options;
    private readonly Func<Dictionary<string, string>>? getHeaders;
    private readonly RelationName? relation;

    internal ModelAttachment(string baseUrl, ClientOptions options, Func<Dictionary<string, string>>? getHeaders, RelationName? relation)
    {
        this.baseUrl = baseUrl;
        this.options = options;
        this.getHeaders = getHeaders;
        this.relation = relation;
    }

    internal void Apply(BaseModel model) => model.AttachTo(this.baseUrl, this.options, this.getHeaders, this.relation);

    internal async Task<ModeledResponse<TModel>> ApplyToModelsOfAsync<TModel>(Task<ModeledResponse<TModel>> pending)
        where TModel : BaseModel, new()
    {
        var response = await pending.ConfigureAwait(false);
        foreach (var model in response.Models)
            this.Apply(model);
        return response;
    }
}
