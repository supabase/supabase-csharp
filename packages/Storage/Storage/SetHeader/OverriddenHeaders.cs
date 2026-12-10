using System.Collections.Generic;

namespace Supabase.Storage.SetHeader;

internal sealed class OverriddenHeaders : Dictionary<string, string>
{
    internal OverriddenHeaders(HeaderOverrides overrides, IEnumerable<KeyValuePair<string, string>> headers)
    {
        this.Overrides = overrides;

        foreach (var header in headers)
            this[header.Key] = header.Value;
    }

    internal HeaderOverrides Overrides { get; }
}
