using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Supabase.Postgrest.Exceptions;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.Models;
using static Supabase.Postgrest.Constants;

namespace Supabase.Postgrest.Common;

internal static class FilterCriteria
{
    internal static IPostgrestQueryFilter For<TCriterion>(string columnName, Operator op, TCriterion? criterion) =>
        criterion switch
        {
            null => ForNull(columnName, op),
            string or bool or IFormattable or IDictionary or IList => new QueryFilter(columnName, op, (object?) criterion),
            IntRange range => new QueryFilter(columnName, op, range),
            FullTextSearchConfig search => new QueryFilter(columnName, op, search),
            _ => throw new PostgrestException(
                "Unknown criterion type, is it a `string`, a `bool`, a number, a date or time, a `Guid`, an enum, a `List`, a `Dictionary<string, object>`, a `FullTextSearchConfig`, or an `IntRange`?")
            {
                Reason = FailureHint.Reason.InvalidArgument
            }
        };

    internal static IEnumerable<IPostgrestQueryFilter> ForPrimaryKey(BaseModel model) =>
        model.PrimaryKey.Select(key => new QueryFilter(key.Key.ColumnName, Operator.Equals, key.Value));

    internal static IEnumerable<IPostgrestQueryFilter> ForEntries(Dictionary<string, string> entries) =>
        entries.Select(entry => new QueryFilter(entry.Key, Operator.Equals, entry.Value));

    private static IPostgrestQueryFilter ForNull(string columnName, Operator op) =>
        op switch
        {
            Operator.Equals or Operator.Is => new QueryFilter(columnName, Operator.Is, QueryFilter.NullVal),
            Operator.Not or Operator.NotEqual or Operator.IsDistinct => new QueryFilter(columnName, Operator.Not,
                new QueryFilter(columnName, Operator.Is, QueryFilter.NullVal)),
            _ => throw new PostgrestException("NOT filters must use the `Equals`, `Is`, `IsDistinct`, `Not` or `NotEqual` operators")
            {
                Reason = FailureHint.Reason.InvalidArgument
            }
        };
}
