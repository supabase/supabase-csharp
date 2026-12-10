using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace Supabase.Tests.QueryTableByName;

[Table("shelf_items")]
public class ShelfItem : BaseModel
{
    [PrimaryKey("code", true)]
    public string Code { get; set; } = null!;

    [Column("name")]
    public string? Name { get; set; }
}
