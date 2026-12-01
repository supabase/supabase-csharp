using System;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Supabase.Postgrest;
using Supabase.Postgrest.Exceptions;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.CallFunction;

/// <summary>
///     The argument misuse <c>CallFunction</c> and its chain reject before any request is made.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class FunctionNameTests
{
    private readonly Client client = new("http://localhost:54321/rest/v1");

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow(".")]
    [DataRow("..")]
    public void CallFunction_ShouldThrow_GivenANameThatCannotBeASingleSegment(string? name)
    {
        var act = () => this.client.CallFunction<User>(name!);
        act.Should().Throw<ArgumentException>().WithMessage("The function name must be*");
    }

    [TestMethod]
    public void Not_ShouldThrow_GivenANullFilter()
    {
        var act = () => this.client.CallFunction<User>("f").Not(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [TestMethod]
    public void Where_ShouldThrow_GivenAPredicateThatIsAlwaysFalse()
    {
        var act = () => this.client.CallFunction<User>("f").Where(user => false);
        act.Should().Throw<ArgumentException>().WithMessage("The supplied predicate always evaluates to false*");
    }

    [TestMethod]
    public void Where_ShouldThrow_GivenAPredicateItCannotRead()
    {
        var act = () => this.client.CallFunction<User>("f").Where(user => (bool) (object) user.Username!);
        act.Should().Throw<ArgumentException>().WithMessage("Unable to parse the supplied predicate*");
    }

    [TestMethod]
    public void Where_ShouldAcceptAPredicateThatIsAlwaysTrue()
    {
        var act = () => this.client.CallFunction<User>("f").Where(user => true);
        act.Should().NotThrow();
    }

    [TestMethod]
    public void Filter_ShouldThrow_GivenAProjectionOfSeveralColumns()
    {
        var act = () => this.client.CallFunction<User>("f")
            .Filter(user => new object[] { user.Username!, user.Status! }, Operator.Equals, "x");
        act.Should().Throw<ArgumentException>().WithMessage("Only one column should be returned*");
    }

    [TestMethod]
    public void Select_ShouldThrow_GivenAPredicateWithoutColumns()
    {
        var act = () => this.client.CallFunction<User>("f").Select(user => Array.Empty<object>());
        act.Should().Throw<ArgumentException>().WithMessage("Unable to find column(s) to select*");
    }

    [TestMethod]
    public void Filter_ShouldThrow_GivenACriterionOfAnUnknownType()
    {
        var act = () => this.client.CallFunction<User>("f").Filter("username", Operator.Equals, new object());
        act.Should().Throw<PostgrestException>().WithMessage("Unknown criterion type*")
            .Which.Reason.Should().Be(FailureHint.Reason.InvalidArgument);
    }

    [TestMethod]
    public void Filter_ShouldThrow_GivenANullCriterionAndAnOperatorThatCannotCompareToNull()
    {
        var act = () => this.client.CallFunction<User>("f").Filter<string>("username", Operator.GreaterThan, null);
        act.Should().Throw<PostgrestException>().WithMessage("NOT filters must use*")
            .Which.Reason.Should().Be(FailureHint.Reason.InvalidArgument);
    }

    [TestMethod]
    public void Filter_ShouldThrow_GivenAProjectionOfNoColumn()
    {
        var act = () => this.client.CallFunction<User>("f").Filter(user => "x", Operator.Equals, "x");
        act.Should().Throw<ArgumentException>().WithMessage("Expected predicate to return a reference to a Model column*");
    }
}
