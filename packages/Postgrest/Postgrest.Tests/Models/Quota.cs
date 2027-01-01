using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace Postgrest.Tests.Models;

/// <summary>
///     A row whose columns are named like options of a PostgREST request.
/// </summary>
[Table("quotas")]
public class Quota : BaseModel
{
    [PrimaryKey("id")]
    public long Id { get; set; }

    [Column("batch")]
    public string? Batch { get; set; }

    [Column("limit")]
    public int Limit { get; set; }

    [Column("order")]
    public int Order { get; set; }
}
