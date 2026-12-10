using System;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace Postgrest.Tests.Models;

[Table("delivery_zones")]
public class DeliveryZone : BaseModel
{
    [PrimaryKey("id")]
    public Guid Id { get; set; }

    [Column("label")]
    public string Label { get; set; } = string.Empty;

    [Column("area")]
    public string Area { get; set; } = string.Empty;

    [Column("open_hours")]
    public string? OpenHours { get; set; }
}
