using System;
using System.Collections.Generic;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;
using Supabase.Postgrest.WriteRowValues;
using Supabase.Postgrest.WriteServerTime;

namespace Postgrest.Tests.WriteServerTime;

[Table("kitchen_sink")]
public class SinkTimes : BaseModel
{
    [PrimaryKey("id", true)] public Guid? Id { get; set; }

    [Column("string_value")] public string? Marker { get; set; }

    [Column("datetime_value")] public DateTime? First { get; set; }

    [Column("datetime_value_1")] public DateTime? Second { get; set; }
}

/// <summary>The values of a <c>kitchen_sink</c> row, written by hand the way a generator writes insert and update types.</summary>
public sealed record SinkTimesValues(string Marker, ServerTimeOr<DateTime>? First, ServerTimeOr<DateTime>? Second)
    : IPostgrestInsert<SinkTimes>, IPostgrestUpdate<SinkTimes>
{
    public IReadOnlyDictionary<string, object?> Values => new Dictionary<string, object?>
    {
        ["string_value"] = this.Marker,
        ["datetime_value"] = this.First,
        ["datetime_value_1"] = this.Second
    };
}
