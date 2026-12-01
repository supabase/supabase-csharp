using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace Postgrest.Tests.Models;

[Table("channels")]
public class Channel : BaseModel
{
    [PrimaryKey("id")]
    public int Id { get; set; }

    [Column("slug")]
    public string? Slug { get; set; }
}
