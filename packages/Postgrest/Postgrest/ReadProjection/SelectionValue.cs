using System;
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

    internal static SelectionValue Of(Expression node) =>
        node switch
        {
            ParameterExpression => new SelectionValue(row => row, Enumerable.Empty<IReadOnlyList<MemberInfo>>(), TheRow),
            ConstantExpression constant => Computed(_ => constant.Value),
            MemberExpression { Expression: { } owner } member => MemberOf(Of(owner), member.Member),
            MemberExpression staticMember => Computed(_ => ValueOf(staticMember.Member, null)),
            UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } conversion =>
                Converted(Of(conversion.Operand), conversion.Type),
            NewExpression creation => Created(creation),
            MemberInitExpression initialization => Initialized(initialization),
            NewArrayExpression { NodeType: ExpressionType.NewArrayInit } array => Filled(array),
            _ => throw Unsupported($"{node.NodeType} expression")
        };

    private static SelectionValue Computed(Func<object, object?> evaluate) =>
        new(evaluate, Enumerable.Empty<IReadOnlyList<MemberInfo>>());

    private static SelectionValue MemberOf(SelectionValue owner, MemberInfo member) =>
        new(row => owner.Evaluate(row) is { } instance ? ValueOf(member, instance) : null,
            owner.closedReads, owner.rowPath?.Append(member).ToList());

    private static SelectionValue Converted(SelectionValue operand, Type type) =>
        new(row => ConvertedTo(type, operand.Evaluate(row)), operand.Reads);

    private static SelectionValue Created(NewExpression creation)
    {
        var arguments = creation.Arguments.Select(Of).ToList();
        var constructor = creation.Constructor;
        Func<object, object?> evaluate = constructor is null
            ? _ => Activator.CreateInstance(creation.Type)
            : row => constructor.Invoke(arguments.Select(argument => argument.Evaluate(row)).ToArray());
        return new SelectionValue(evaluate, arguments.SelectMany(argument => argument.Reads));
    }

    private static SelectionValue Initialized(MemberInitExpression initialization)
    {
        var creation = Created(initialization.NewExpression);
        var assignments = initialization.Bindings.Select(AssignmentOf).ToList();
        return new SelectionValue(
            row => assignments.Aggregate(creation.Evaluate(row)!, (target, assignment) => Assigned(target, assignment, row)),
            creation.Reads.Concat(assignments.SelectMany(assignment => assignment.Value.Reads)));
    }

    private static SelectionValue Filled(NewArrayExpression array)
    {
        var elements = array.Expressions.Select(Of).ToList();
        var elementType = array.Type.GetElementType()!;
        return new SelectionValue(row => ArrayOf(elementType, elements.Select(element => element.Evaluate(row)).ToList()),
            elements.SelectMany(element => element.Reads));
    }

    private static (MemberInfo Member, SelectionValue Value) AssignmentOf(MemberBinding binding) =>
        binding is MemberAssignment assignment
            ? (assignment.Member, Of(assignment.Expression))
            : throw Unsupported($"{binding.BindingType} binding");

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
}
