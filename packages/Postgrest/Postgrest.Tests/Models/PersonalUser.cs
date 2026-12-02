using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace Postgrest.Tests.Models;

[Table("users", Schema = "personal")]
public class PersonalUser : BaseModel
{
    [PrimaryKey("username", true)] public string? Username { get; set; }

    [Column("status")] public string? Status { get; set; }
}
