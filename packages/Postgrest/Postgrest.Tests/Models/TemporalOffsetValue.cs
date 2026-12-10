using System;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace Postgrest.Tests.Models;

[Table("temporal_values")]
public class TemporalOffsetValue : BaseModel
{
    [PrimaryKey("id")]
    public Guid Id { get; set; }

    [Column("label")]
    public string Label { get; set; } = string.Empty;

    [Column("timestamp_value")]
    public DateTimeOffset? TimestampValue { get; set; }

    [Column("timestamptz_value")]
    public DateTimeOffset? TimestamptzValue { get; set; }

    [Column("date_value")]
    public DateTimeOffset? DateValue { get; set; }
}
