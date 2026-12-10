using System;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace Postgrest.Tests.Models;

[Table("dated_rows")]
public class DatedRow : BaseModel
{
    [PrimaryKey("id")]
    public int Id { get; set; }

    [Column("day")]
    public DateOnly Day { get; set; }
}
