using System;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace Postgrest.Tests.Models;

[Table("temporal_values")]
public class TemporalValue : BaseModel
{
    [PrimaryKey("id")]
    public Guid Id { get; set; }

    [Column("label")]
    public string Label { get; set; } = string.Empty;

    [Column("timestamp_value")]
    public DateTime? TimestampValue { get; set; }

    [Column("timestamptz_value")]
    public DateTime? TimestamptzValue { get; set; }

    [Column("date_value")]
    public DateTime? DateValue { get; set; }

    [Column("time_value")]
    public TimeSpan? TimeValue { get; set; }

    [Column("timetz_value")]
    public string? TimetzValue { get; set; }
}
