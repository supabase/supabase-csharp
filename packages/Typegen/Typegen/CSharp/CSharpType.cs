namespace Supabase.Typegen.CSharp;

internal sealed record CSharpType(string Name, bool IsNonNullableReference)
{
    internal static CSharpType Of(string name, bool isValueType, bool isNullable) =>
        new(isNullable ? $"{name}?" : name, !isValueType && !isNullable);
}
