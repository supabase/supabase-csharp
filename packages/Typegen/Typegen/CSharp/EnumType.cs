using Supabase.Typegen.Schema;

namespace Supabase.Typegen.CSharp;

internal static class EnumType
{
    private const string UnknownMember = "Unknown";

    internal static void Write(SourceText text, PostgresEnum type, TypeNames names)
    {
        var scope = new NameScope(Array.Empty<string>());
        var members = type.Labels
            .Select(label => ($"[global::System.Runtime.Serialization.EnumMember(Value = {Literal.Of(label)})]", scope.Claim(Identifier.Pascal(label))))
            .ToList();
        members.Add(("[global::Supabase.Postgrest.Attributes.UnknownLabel]", scope.Claim(UnknownMember)));

        text.Line("[global::System.Text.Json.Serialization.JsonConverter(typeof(global::Supabase.Postgrest.Converters.PostgrestStringEnumConverter))]")
            .Open($"public enum {names.Enums[(type.Schema, type.Name)]}");
        for (var index = 0; index < members.Count; index++)
        {
            if (index > 0)
                text.Blank();
            text.Line(members[index].Item1).Line(index == members.Count - 1 ? members[index].Item2 : $"{members[index].Item2},");
        }

        text.Close();
    }
}
