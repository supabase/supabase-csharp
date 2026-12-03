using System.Linq;
using System.Net;
using Supabase.Postgrest.Exceptions;
using Supabase.Postgrest.Models;
using Supabase.Postgrest.Responses;

namespace Supabase.Postgrest.Common;

internal static class SingleRow
{
    internal static TModel? AtMostOneOf<TModel>(ModeledResponse<TModel> response) where TModel : BaseModel, new() =>
        response.Models.Count > 1
            ? throw new PostgrestException($"The query matched {response.Models.Count} rows when at most one was expected.")
            {
                Response = response.ResponseMessage,
                StatusCode = (int) HttpStatusCode.NotAcceptable
            }
            : response.Models.FirstOrDefault();

    internal static TModel ExactlyOneOf<TModel>(ModeledResponse<TModel> response) where TModel : BaseModel, new() =>
        response.Models.Count == 1
            ? response.Models[0]
            : throw new PostgrestException($"The query matched {response.Models.Count} rows when exactly one was expected.")
            {
                Response = response.ResponseMessage,
                StatusCode = (int) HttpStatusCode.NotAcceptable,
                Reason = FailureHint.Reason.UnexpectedRowCount
            };
}
