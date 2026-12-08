namespace Supabase.Typegen.CSharp;

internal static class Reserved
{
    internal static readonly string[] ObjectMembers =
    {
        "Equals", "GetHashCode", "ToString", "GetType", "MemberwiseClone", "ReferenceEquals", "Finalize"
    };

    internal static readonly string[] BaseModelMembers =
        new[] { "BaseUrl", "RequestClientOptions", "Update", "Delete", "TableName", "PrimaryKey" }.Concat(ObjectMembers).ToArray();

    internal static readonly string[] RecordMembers =
        new[] { "EqualityContract", "PrintMembers", "Deconstruct" }.Concat(ObjectMembers).ToArray();

    private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue",
        "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern", "false", "finally",
        "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
        "long", "namespace", "new", "null", "object", "operator", "out", "override", "params", "private", "protected",
        "public", "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string",
        "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort",
        "using", "virtual", "void", "volatile", "while"
    };

    internal static string Parameter(string camel) => Keywords.Contains(camel) ? $"@{camel}" : camel;
}
