using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Supabase.AspNetCore.Authentication;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace AspNetCore.Authentication.Tests.Support;

/// <summary>
/// The calls the test API makes through <see cref="IUserSupabaseClient"/>, by name, each answering what it read.
/// </summary>
internal static class UserClientCalls
{
    internal static async Task<IResult> RunAsync(string call, IUserSupabaseClient supabase) =>
        Results.Ok(call switch
        {
            "table" => (await supabase.From<PrivateNote>().Get()).Models.Count,
            "named-table" => (await supabase.From<PrivateNote>("private_notes").Get()).Models.Count,
            "postgrest" => (await supabase.Postgrest.Table<PrivateNote>().Get()).Models.Count,
            "rpc" => (await supabase.Rpc("echo", null)).Content,
            "typed-rpc" => (await supabase.Rpc<List<object>>("echo", null))!.Count,
            "storage" => (await supabase.Storage.ListBucketsAsync())!.Count,
            "functions" => await supabase.Functions.Invoke("echo"),
            "private-notes" => await WriteThenReadAsync(supabase),
            _ => throw new ArgumentOutOfRangeException(nameof(call), call, null),
        });

    private static async Task<object> WriteThenReadAsync(IUserSupabaseClient supabase)
    {
        var note = (await supabase.From<PrivateNote>().Insert(new PrivateNote { Body = "written as the user" })).Model!;
        var visible = (await supabase.From<PrivateNote>().Get()).Models.Count;
        await note.Delete<PrivateNote>();
        return visible;
    }

    [Table("private_notes")]
    internal sealed class PrivateNote : BaseModel
    {
        [PrimaryKey("id")]
        public long Id { get; set; }

        [Column("body")]
        public string Body { get; set; } = string.Empty;
    }
}
