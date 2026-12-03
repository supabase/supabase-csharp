using System;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace Postgrest.Tests.Models;

[Table("private_notes")]
public class PrivateNote : BaseModel
{
    [PrimaryKey("id")]
    public long Id { get; set; }

    [Column("owner", ignoreOnInsert: true, ignoreOnUpdate: true)]
    public Guid Owner { get; set; }

    [Column("body")]
    public string Body { get; set; } = string.Empty;
}
