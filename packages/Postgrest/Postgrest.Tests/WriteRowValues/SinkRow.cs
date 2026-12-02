using System;
using System.Collections.Generic;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;
using Supabase.Postgrest.WriteRowValues;

namespace Postgrest.Tests.WriteRowValues;

[Table("kitchen_sink")]
public class SinkRow : BaseModel
{
    [PrimaryKey("id", true)] public Guid? Id { get; set; }

    [Column("string_value")] public string? StringValue { get; set; }

    [Column("bool_value")] public bool? BoolValue { get; set; }
}

public sealed record SinkValues(IReadOnlyDictionary<string, object?> Values) : IPostgrestInsert<SinkRow>, IPostgrestUpdate<SinkRow>;
