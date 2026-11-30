using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Supabase.Core.Http;

/// <summary>
/// The W3C <c>baggage</c> header, written the way the .NET 10 W3C propagator writes it, on every runtime: the default
/// propagator of .NET 8 sends <c>Correlation-Context</c> instead.
/// </summary>
internal static class W3CBaggage
{
    internal const string Header = "baggage";

    private const string TokenSymbols = "!#$%&'*+-.^_`|~";
    private const byte PercentSign = 0x25;

    /// <summary>
    /// The header value for <paramref name="items"/>, in their order, or <c>null</c> when none has a valid key. An item
    /// whose key isn't a token is left out; a value is percent-encoded wherever the specification requires it.
    /// </summary>
    internal static string? Format(IEnumerable<KeyValuePair<string, string?>> items)
    {
        var members = items.Where(item => IsToken(item.Key)).Select(item => $"{item.Key} = {Encode(item.Value ?? string.Empty)}").ToList();
        return members.Count == 0 ? null : string.Join(", ", members);
    }

    private static bool IsToken(string key) =>
        key.Length > 0 && key.All(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' || TokenSymbols.Contains(c));

    private static string Encode(string value) =>
        string.Concat(Encoding.UTF8.GetBytes(value).Select(octet => IsSentAsIs(octet) ? ((char) octet).ToString() : $"%{octet:X2}"));

    private static bool IsSentAsIs(byte octet) =>
        octet != PercentSign && octet is 0x21 or >= 0x23 and <= 0x2B or >= 0x2D and <= 0x3A or >= 0x3C and <= 0x5B or >= 0x5D and <= 0x7E;
}
