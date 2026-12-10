using System;
using System.Globalization;

namespace Supabase.Postgrest.Common;

internal static class CriterionText
{
    internal static string Of(object? criterion) =>
        criterion switch
        {
            DateTime dateTime => dateTime.ToString("o", CultureInfo.InvariantCulture),
            DateTimeOffset dateTimeOffset => dateTimeOffset.ToString("o", CultureInfo.InvariantCulture),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => criterion?.ToString() ?? string.Empty
        };
}
