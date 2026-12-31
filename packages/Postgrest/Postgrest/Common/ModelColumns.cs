using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.Linq;

namespace Supabase.Postgrest.Common;

internal static class ModelColumns
{
    internal static string Only<TModel>(Expression<Func<TModel, object>> predicate)
    {
        var columns = ColumnsOf(predicate);

        if (columns.Count == 0)
            throw new ArgumentException("Expected predicate to return a reference to a Model column.");

        if (columns.Count > 1)
            throw new ArgumentException("Only one column should be returned from the predicate.");

        return columns[0];
    }

    internal static IReadOnlyList<string> Selected<TModel>(Expression<Func<TModel, object[]>> predicate)
    {
        var columns = ColumnsOf(predicate);

        return columns.Count == 0
            ? throw new ArgumentException(
                "Unable to find column(s) to select from the given predicate, did you return an array of Model Properties?")
            : columns;
    }

    internal static IPostgrestQueryFilter? Condition<TModel>(Expression<Func<TModel, bool>> predicate,
        bool enumsAsStrings)
    {
        var visitor = new WhereExpressionVisitor(enumsAsStrings);
        visitor.Visit(predicate);

        if (visitor.ConstantValue == true)
            return null;

        if (visitor.ConstantValue == false)
            throw new ArgumentException(
                "The supplied predicate always evaluates to false, so no row would ever match. Evaluate the condition outside of `Where` and build the query conditionally instead.");

        return visitor.Filter ?? throw new ArgumentException(
            "Unable to parse the supplied predicate, did you return a predicate where each left hand of the condition is a Model property?");
    }

    private static List<string> ColumnsOf(LambdaExpression predicate)
    {
        var visitor = new SelectExpressionVisitor();
        visitor.Visit(predicate);
        return visitor.Columns;
    }
}
