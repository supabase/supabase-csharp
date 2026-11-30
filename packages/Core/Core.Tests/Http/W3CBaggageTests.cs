using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Core.Http;

namespace Core.Tests.Http;

/// <summary>
/// The <c>baggage</c> header matches what the .NET 10 W3C propagator writes for the same items, so the SDK sends the same
/// header on every runtime (client.observability.trace_propagation). Each expected value was produced by that propagator.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class W3CBaggageTests
{
    [TestMethod]
    public void Format_ShouldWriteEachItemInItsOrder_GivenSeveralItems() =>
        W3CBaggage.Format(Items(("k3", "v3"), ("region", "eu west,1;x=é%"), ("tenant", "acme"))).Should().Be(
            "k3 = v3, region = eu%20west%2C1%3Bx=%C3%A9%25, tenant = acme",
            "items keep their order, and a value is percent-encoded where the specification requires it");

    [TestMethod]
    public void Format_ShouldEncodeOnlyWhatTheSpecificationExcludes_GivenEveryBoundaryCharacter() =>
        W3CBaggage.Format(Items(("k", "!\"#$%&'()*+,-./09:;<=>?@AZ[\\]^_`az{|}~\u007f é"))).Should().Be(
            "k = !%22#$%25&'()*+%2C-./09:%3B<=>?@AZ[%5C]^_`az{|}~%7F%20%C3%A9",
            "a baggage octet is sent as is, except the percent sign that starts an escape");

    [TestMethod]
    [DataRow("AZaz09")]
    [DataRow("a!#$%&'*+-.^_`|~z")]
    public void Format_ShouldKeepTheKey_GivenAToken(string key) =>
        W3CBaggage.Format(Items((key, "v"))).Should().Be($"{key} = v", "a key is a token, written as is");

    [TestMethod]
    [DataRow("")]
    [DataRow("a b")]
    [DataRow("a=b")]
    [DataRow("a,b")]
    [DataRow("a/b")]
    [DataRow("a:b")]
    [DataRow("a@b")]
    [DataRow("a[b")]
    [DataRow("a{b")]
    [DataRow("a\"b")]
    [DataRow("a(b")]
    public void Format_ShouldWriteNoHeader_GivenTheOnlyKeyIsNotAToken(string key) =>
        W3CBaggage.Format(Items((key, "v"))).Should().BeNull("an item whose key isn't a token is left out, and nothing is left");

    [TestMethod]
    public void Format_ShouldLeaveOutTheItem_GivenItsKeyIsNotAToken() =>
        W3CBaggage.Format(Items(("bad key", "2"), ("ok", "1"))).Should().Be("ok = 1", "the other items are still sent");

    [TestMethod]
    public void Format_ShouldWriteAnEmptyValue_GivenANullValue() =>
        W3CBaggage.Format(Items(("k", null))).Should().Be("k = ", "the item is kept, with nothing after the separator");

    [TestMethod]
    public void Format_ShouldWriteNoHeader_GivenNoItem() =>
        W3CBaggage.Format(Items()).Should().BeNull("an activity without baggage sends no baggage header");

    private static IEnumerable<KeyValuePair<string, string?>> Items(params (string Key, string? Value)[] items) =>
        items.Select(item => new KeyValuePair<string, string?>(item.Key, item.Value));
}
