using System;
using System.Collections.Generic;
using System.Linq;

namespace Supabase.Storage.SetHeader;

internal sealed class HeaderOverrides
{
    internal static readonly HeaderOverrides None = new(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

    private readonly Dictionary<string, string> values;

    private HeaderOverrides(Dictionary<string, string> values) => this.values = values;

    internal static HeaderOverrides CarriedBy(Dictionary<string, string> headers) =>
        headers is OverriddenHeaders overridden ? overridden.Overrides : None;

    internal HeaderOverrides With(string name, string value)
    {
        ThrowIfNotSendable(name, value);
        var values = new Dictionary<string, string>(this.values, StringComparer.OrdinalIgnoreCase);
        values.Remove(name);
        values.Add(name, value);
        return new HeaderOverrides(values);
    }

    internal bool Contains(string name) => this.values.ContainsKey(name);

    internal Dictionary<string, string> AppliedTo(Dictionary<string, string> headers) =>
        new OverriddenHeaders(this, headers.Where(header => !this.Contains(header.Key)).Concat(this.values));

    private static void ThrowIfNotSendable(string name, string value)
    {
        if (name is null)
            throw new ArgumentNullException(nameof(name));

        if (value is null)
            throw new ArgumentNullException(nameof(value));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A header name can't be empty or whitespace.", nameof(name));
    }
}
