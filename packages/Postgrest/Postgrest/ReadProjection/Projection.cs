using System;
using System.Linq.Expressions;

namespace Supabase.Postgrest.ReadProjection;

internal sealed class Projection<TModel, TResult>
{
    private readonly Func<object, object?> evaluate;

    private Projection(string select, Func<object, object?> evaluate)
    {
        this.Select = select;
        this.evaluate = evaluate;
    }

    internal string Select { get; }

    internal static Projection<TModel, TResult> Of(Expression<Func<TModel, TResult>>? selection)
    {
        var value = SelectionValue.Of((selection ?? throw new ArgumentNullException(nameof(selection))).Body);
        return new Projection<TModel, TResult>(SelectedRelation.SelectOf(typeof(TModel), value.Reads), value.Evaluate);
    }

    internal TResult ApplyTo(TModel row) => this.evaluate(row!) is TResult result ? result : default!;
}
