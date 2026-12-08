using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace Supabase.Postgrest.ReadProjection;

internal sealed class SelectionValue
{
    private static readonly IReadOnlyList<MemberInfo> TheRow = Array.Empty<MemberInfo>();

    private readonly IReadOnlyList<IReadOnlyList<MemberInfo>> closedReads;
    private readonly IReadOnlyList<MemberInfo>? rowPath;

    private SelectionValue(Func<object, object?> evaluate, IEnumerable<IReadOnlyList<MemberInfo>> closedReads,
        IReadOnlyList<MemberInfo>? rowPath = null)
    {
        this.Evaluate = evaluate;
        this.closedReads = closedReads.ToList();
        this.rowPath = rowPath;
    }

    internal Func<object, object?> Evaluate { get; }

    internal IEnumerable<IReadOnlyList<MemberInfo>> Reads =>
        this.rowPath is null ? this.closedReads : new[] { this.rowPath };

    internal static SelectionValue Of(LambdaExpression selection) => new Reading(selection.Parameters[0]).Of(selection.Body);

    private static SelectionValue Computed(Func<object, object?> evaluate) =>
        new(evaluate, Enumerable.Empty<IReadOnlyList<MemberInfo>>());

    private static SelectionValue MemberOf(SelectionValue owner, MemberInfo member) =>
        new(row => owner.Evaluate(row) is { } instance ? ValueOf(member, instance) : null,
            owner.closedReads, owner.rowPath?.Append(member).ToList());

    private static SelectionValue Converted(SelectionValue operand, Type type) =>
        new(row => ConvertedTo(type, operand.Evaluate(row)), operand.Reads);

    private static SelectionValue EachOf(SelectionValue relation, LambdaExpression selection)
    {
        var path = relation.rowPath ?? throw Unsupported("selection over a value that is not a relation of the row");
        var element = Of(selection);
        var reads = element.Reads.Select(read => (IReadOnlyList<MemberInfo>) path.Concat(read).ToList()).DefaultIfEmpty(path);
        return new SelectionValue(
            row => relation.Evaluate(row) is IEnumerable rows ? ArrayOf(selection.ReturnType, EachEvaluated(element, rows)) : null,
            reads);
    }

    private static IReadOnlyList<object?> EachEvaluated(SelectionValue element, IEnumerable rows) =>
        rows.Cast<object>().Select(element.Evaluate).ToList();

    private static bool IsSelectionOfEachRow(MethodCallExpression call) =>
        call.Method.DeclaringType == typeof(Enumerable) &&
        call.Method.Name == nameof(Enumerable.Select) &&
        call.Arguments[1] is LambdaExpression { Parameters.Count: 1 };

    private static object Assigned(object target, (MemberInfo Member, SelectionValue Value) assignment, object row)
    {
        var value = assignment.Value.Evaluate(row);

        if (assignment.Member is PropertyInfo property)
            property.SetValue(target, value);
        else
            ((FieldInfo) assignment.Member).SetValue(target, value);

        return target;
    }

    private static Array ArrayOf(Type elementType, IReadOnlyList<object?> values)
    {
        var array = Array.CreateInstance(elementType, values.Count);

        for (var index = 0; index < values.Count; index++)
            array.SetValue(values[index], index);

        return array;
    }

    private static object? ValueOf(MemberInfo member, object? instance) =>
        member is PropertyInfo property ? property.GetValue(instance) : ((FieldInfo) member).GetValue(instance);

    private static object? ConvertedTo(Type type, object? value) =>
        value is null || type.IsInstanceOfType(value)
            ? value
            : Convert.ChangeType(value, Nullable.GetUnderlyingType(type) ?? type, CultureInfo.InvariantCulture);

    private static ArgumentException Unsupported(string what) =>
        new($"The selection can only read columns and relations of the row and build a value from them: a {what} is not supported.",
            "selection");

    private sealed class Reading
    {
        private readonly ParameterExpression row;

        internal Reading(ParameterExpression row) => this.row = row;

        internal SelectionValue Of(Expression node) =>
            node switch
            {
                ParameterExpression parameter when parameter == this.row =>
                    new SelectionValue(value => value, Enumerable.Empty<IReadOnlyList<MemberInfo>>(), TheRow),
                ParameterExpression => throw Unsupported("read of the row of an enclosing selection"),
                ConstantExpression constant => Computed(_ => constant.Value),
                MemberExpression { Expression: { } owner } member => MemberOf(this.Of(owner), member.Member),
                MemberExpression staticMember => Computed(_ => ValueOf(staticMember.Member, null)),
                UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } conversion =>
                    Converted(this.Of(conversion.Operand), conversion.Type),
                MethodCallExpression call when IsSelectionOfEachRow(call) =>
                    EachOf(this.Of(call.Arguments[0]), (LambdaExpression) call.Arguments[1]),
                NewExpression creation => this.Created(creation),
                MemberInitExpression initialization => this.Initialized(initialization),
                NewArrayExpression { NodeType: ExpressionType.NewArrayInit } array => this.Filled(array),
                _ => throw Unsupported($"{node.NodeType} expression")
            };

        private SelectionValue Created(NewExpression creation)
        {
            var arguments = creation.Arguments.Select(this.Of).ToList();
            var constructor = creation.Constructor;
            Func<object, object?> evaluate = constructor is null
                ? _ => Activator.CreateInstance(creation.Type)
                : value => constructor.Invoke(arguments.Select(argument => argument.Evaluate(value)).ToArray());
            return new SelectionValue(evaluate, arguments.SelectMany(argument => argument.Reads));
        }

        private SelectionValue Initialized(MemberInitExpression initialization)
        {
            var creation = this.Created(initialization.NewExpression);
            var assignments = initialization.Bindings.Select(this.AssignmentOf).ToList();
            return new SelectionValue(
                value => assignments.Aggregate(creation.Evaluate(value)!, (target, assignment) => Assigned(target, assignment, value)),
                creation.Reads.Concat(assignments.SelectMany(assignment => assignment.Value.Reads)));
        }

        private SelectionValue Filled(NewArrayExpression array)
        {
            var elements = array.Expressions.Select(this.Of).ToList();
            var elementType = array.Type.GetElementType()!;
            return new SelectionValue(value => ArrayOf(elementType, elements.Select(element => element.Evaluate(value)).ToList()),
                elements.SelectMany(element => element.Reads));
        }

        private (MemberInfo Member, SelectionValue Value) AssignmentOf(MemberBinding binding) =>
            binding is MemberAssignment assignment
                ? (assignment.Member, this.Of(assignment.Expression))
                : throw Unsupported($"{binding.BindingType} binding");
    }
}
