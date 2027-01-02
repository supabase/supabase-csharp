using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using Supabase.Core.Attributes;
using Supabase.Postgrest.Extensions;
using Supabase.Postgrest.Interfaces;
using static Supabase.Postgrest.Constants;

namespace Supabase.Postgrest.Common;

internal static class FilterParameter
{
    private static readonly char[] LogicTreeDelimiters = { ',', '(', ')', '"' };
    private static readonly char[] ArrayDelimiters = { ',', '{', '}', '"', '\\' };

    internal static KeyValuePair<string, string> From(IPostgrestQueryFilter filter)
    {
        var parameter = Render(filter, Verbatim);

        return IsLogicalGroup(filter) || parameter.Key is null
            ? parameter
            : new KeyValuePair<string, string>(FilterKey.Of(parameter.Key), parameter.Value);
    }

    private static KeyValuePair<string, string> Render(IPostgrestQueryFilter filter, Func<string, string> literal)
    {
        var asAttribute = filter.Op.GetAttribute<MapToAttribute>();
        var strBuilder = new StringBuilder();

        if (asAttribute == null)
            return new KeyValuePair<string, string>();

        switch (filter.Op)
        {
            case Operator.Or:
            case Operator.And:
                if (filter.Criteria is List<IPostgrestQueryFilter> subFilters)
                {
                    foreach (var subFilter in subFilters)
                    {
                        if (subFilter == null)
                            throw new ArgumentException(
                                $"Expected all filters supplied to a `{filter.Op}` filter to be non-null.");

                        var preppedFilter = Render(subFilter, QuotedWhenDelimited);

                        // PostgREST wants `or(a,b)`, not `or.(a,b)` - only column filters take the dot (issue #336).
                        var separator = IsLogicalGroup(subFilter) ? "" : ".";
                        strBuilder.Append($"{preppedFilter.Key}{separator}{preppedFilter.Value},");
                    }

                    return new KeyValuePair<string, string>(asAttribute.Mapping,
                        $"({strBuilder.ToString().Trim(',')})");
                }

                break;
            case Operator.Not:
                if (filter.Criteria is IPostgrestQueryFilter notFilter)
                    return NegatePreparedFilter(notFilter, Render(notFilter, literal));

                break;
            case Operator.Like:
            case Operator.ILike:
                if (filter is { Criteria: string likeCriteria, Property: not null })
                {
                    return new KeyValuePair<string, string>(filter.Property,
                        $"{asAttribute.Mapping}.{literal(likeCriteria.Replace("%", "*"))}");
                }

                break;
            case Operator.LikeAny:
            case Operator.LikeAll:
            case Operator.ILikeAny:
            case Operator.ILikeAll:
                if (filter is { Criteria: IList patterns, Property: not null })
                {
                    return new KeyValuePair<string, string>(filter.Property,
                        $"{asAttribute.Mapping}.{new PatternList(patterns).Render()}");
                }

                break;
            case Operator.In:
                if (filter is { Criteria: IList inCriteria, Property: not null })
                {
                    var values = inCriteria.Cast<object?>().Select(item => Quoted(CriterionText.Of(item)));

                    return new KeyValuePair<string, string>(filter.Property,
                        $"{asAttribute.Mapping}.({string.Join(",", values)})");
                }

                if (filter is { Criteria: IDictionary inDictCriteria, Property: not null })
                {
                    return new KeyValuePair<string, string>(filter.Property,
                        $"{asAttribute.Mapping}.{JsonSerializer.Serialize(inDictCriteria, inDictCriteria.GetType(), PostgrestSerializerOptions.Passthrough)}");
                }

                break;
            case Operator.Contains:
            case Operator.ContainedIn:
            case Operator.Overlap:
                switch (filter.Criteria)
                {
                    case IList listCriteria when filter.Property != null:
                        {
                            var elements = listCriteria.Cast<object?>().Select(QuotedWhenArrayLiteralWouldMisread);

                            return new KeyValuePair<string, string>(filter.Property,
                                $"{asAttribute.Mapping}.{{{string.Join(",", elements)}}}");
                        }
                    case IDictionary dictCriteria when filter.Property != null:
                        return new KeyValuePair<string, string>(filter.Property,
                            $"{asAttribute.Mapping}.{JsonSerializer.Serialize(dictCriteria, dictCriteria.GetType(), PostgrestSerializerOptions.Passthrough)}");
                    case IntRange rangeCriteria when filter.Property != null:
                        return new KeyValuePair<string, string>(filter.Property,
                            $"{asAttribute.Mapping}.{literal(rangeCriteria.ToPostgresString())}");
                    case string literalCriteria when filter.Property != null:
                        return new KeyValuePair<string, string>(filter.Property,
                            $"{asAttribute.Mapping}.{literal(literalCriteria)}");
                }

                break;
            case Operator.StrictlyLeft:
            case Operator.StrictlyRight:
            case Operator.NotRightOf:
            case Operator.NotLeftOf:
            case Operator.Adjacent:
                if (filter is { Criteria: IntRange rangeCriterion, Property: not null })
                {
                    return new KeyValuePair<string, string>(filter.Property,
                        $"{asAttribute.Mapping}.{literal(rangeCriterion.ToPostgresString())}");
                }

                break;
            case Operator.FTS:
            case Operator.PHFTS:
            case Operator.PLFTS:
            case Operator.WFTS:
                if (filter is { Criteria: FullTextSearchConfig searchConfig, Property: not null })
                {
                    return new KeyValuePair<string, string>(filter.Property,
                        $"{asAttribute.Mapping}({searchConfig.Config}).{literal(searchConfig.QueryText)}");
                }

                break;
            default:
                return new KeyValuePair<string, string>(filter.Property ?? "",
                    $"{asAttribute.Mapping}.{literal(CriterionText.Of(filter.Criteria))}");
        }

        return new KeyValuePair<string, string>();
    }

    /// <summary>
    /// Applies a `not.` negation to an already-prepared filter. A negated logical group is expressed as
    /// `not.and=(...)` / `not.or=(...)`, with the `not.` prefixing the key; a negated column filter keeps
    /// the `not.` on the value (`not.eq.foo`).
    /// </summary>
    private static KeyValuePair<string, string> NegatePreparedFilter(IPostgrestQueryFilter inner, KeyValuePair<string, string> prepared) =>
        inner.Op is Operator.And or Operator.Or
            ? new KeyValuePair<string, string>($"not.{prepared.Key}", prepared.Value)
            : new KeyValuePair<string, string>(prepared.Key, $"not.{prepared.Value}");

    private static string Verbatim(string literal) => literal;

    private static string QuotedWhenDelimited(string literal) =>
        literal.IndexOfAny(LogicTreeDelimiters) < 0 ? literal : Quoted(literal);

    internal static string Quoted(string literal) =>
        $"\"{literal.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"";

    private static string QuotedWhenArrayLiteralWouldMisread(object? item)
    {
        if (item is null)
            return "NULL";

        var text = CriterionText.Of(item);
        var needsQuotes = text.Length == 0
                          || text.IndexOfAny(ArrayDelimiters) >= 0
                          || char.IsWhiteSpace(text[0])
                          || char.IsWhiteSpace(text[text.Length - 1])
                          || text.Equals("NULL", StringComparison.OrdinalIgnoreCase);

        return needsQuotes ? Quoted(text) : text;
    }

    private static bool IsLogicalGroup(IPostgrestQueryFilter filter) =>
        filter.Op is Operator.And or Operator.Or ||
        (filter.Op is Operator.Not && filter.Criteria is IPostgrestQueryFilter { Op: Operator.And or Operator.Or });
}
