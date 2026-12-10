using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace Postgrest.Tests.QueryTableByName;

[Table("shelf_items")]
public class ShelfItem : BaseModel
{
    [PrimaryKey("code", true)]
    public string Code { get; set; } = null!;

    [Column("name")]
    public string? Name { get; set; }

    [Column("price")]
    public string? Price { get; set; }
}
