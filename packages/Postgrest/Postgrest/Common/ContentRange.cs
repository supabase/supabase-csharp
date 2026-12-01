using System;
using System.Linq;
using Supabase.Postgrest.Responses;

namespace Supabase.Postgrest.Common;

internal static class ContentRange
{
    internal static int TotalOf(BaseResponse response) =>
        int.Parse(response.ResponseMessage?.Content.Headers.GetValues("Content-Range").FirstOrDefault()?.Split('/')[1]
                  ?? throw new InvalidOperationException());
}
