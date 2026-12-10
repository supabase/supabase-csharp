using System;
using System.Collections.Generic;
using System.Linq;

namespace Supabase.Postgrest.Common;

internal static class PreferHeader
{
    private const string Name = "Prefer";
    private const char Separator = ',';

    internal static void Append(Dictionary<string, string> headers, string preference) =>
        headers[Name] = headers.TryGetValue(Name, out var preferences) ? $"{preferences},{preference}" : preference;

    internal static void Compose(Dictionary<string, string> headers, IEnumerable<IDictionary<string, string>?> callerHeaders,
        IDictionary<string, string>? operationHeaders, CallerPreferences callerPreferences)
    {
        var preferences = Ordered(callerHeaders.SelectMany(PreferencesIn), PreferencesIn(operationHeaders).ToList(), callerPreferences)
            .Distinct()
            .ToList();
        RemoveFrom(headers);

        if (preferences.Count > 0)
            headers[Name] = string.Join(Separator.ToString(), preferences);
    }

    private static IEnumerable<string> Ordered(IEnumerable<string> callerPreferences, IReadOnlyCollection<string> operationPreferences,
        CallerPreferences order) =>
        order == CallerPreferences.ReplacedByTheOperation && operationPreferences.Count > 0
            ? operationPreferences
            : callerPreferences.Concat(operationPreferences);

    private static void RemoveFrom(Dictionary<string, string> headers)
    {
        foreach (var name in headers.Keys.Where(IsPrefer).ToList())
            headers.Remove(name);
    }

    private static IEnumerable<string> PreferencesIn(IDictionary<string, string>? headers) =>
        (headers ?? new Dictionary<string, string>())
            .Where(header => IsPrefer(header.Key))
            .SelectMany(header => header.Value.Split(Separator))
            .Select(preference => preference.Trim())
            .Where(preference => preference.Length > 0);

    private static bool IsPrefer(string name) => string.Equals(name, Name, StringComparison.OrdinalIgnoreCase);
}
