using System;
using System.Globalization;
using System.Reflection;
using System.Runtime.Serialization;

namespace Supabase.Postgrest.Common;

internal static class CriterionText
{
    private const string IsoDate = "yyyy-MM-dd";
    private const string IsoTimeOfDay = "HH:mm:ss.FFFFFFF";

    internal static string Of(object? criterion) =>
        criterion switch
        {
            DateTime dateTime => dateTime.ToString("o", CultureInfo.InvariantCulture),
            DateTimeOffset dateTimeOffset => dateTimeOffset.ToString("o", CultureInfo.InvariantCulture),
            Enum label => LabelOf(label),
            IFormattable formattable => formattable.ToString(IsoFormatOf(formattable), CultureInfo.InvariantCulture),
            _ => criterion?.ToString() ?? string.Empty
        };

    private static string LabelOf(Enum value)
    {
        var name = value.ToString();

        return value.GetType().GetField(name)?.GetCustomAttribute<EnumMemberAttribute>()?.Value ?? name;
    }

    private static string? IsoFormatOf(IFormattable value) =>
        value.GetType().FullName switch
        {
            "System.DateOnly" => IsoDate,
            "System.TimeOnly" => IsoTimeOfDay,
            _ => null
        };
}
