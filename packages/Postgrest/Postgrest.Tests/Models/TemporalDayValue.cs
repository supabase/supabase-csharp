using System;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace Postgrest.Tests.Models;

[Table("temporal_values")]
public class TemporalDayValue : BaseModel
{
    [PrimaryKey("id")]
    public Guid Id { get; set; }

    [Column("label")]
    public string Label { get; set; } = string.Empty;

    [Column("date_value")]
    public DateOnly? DateValue { get; set; }

    [Column("time_value")]
    public TimeOnly? TimeValue { get; set; }
}
