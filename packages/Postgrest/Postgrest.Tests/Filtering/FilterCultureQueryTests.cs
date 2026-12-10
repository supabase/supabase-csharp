using System;
using System.Globalization;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.Filtering;

/// <summary>
///     Filters on numeric columns sent from a culture with a decimal comma select the same rows against a live
///     PostgREST as from the invariant culture.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class FilterCultureQueryTests
{
    private readonly string label = Guid.NewGuid().ToString();
    private CultureInfo? callerCulture;

    [TestInitialize]
    public void UseGermanCulture()
    {
        this.callerCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
    }

    [TestCleanup]
    public void RestoreCulture() => CultureInfo.CurrentCulture = this.callerCulture!;

    [TestMethod]
    public async Task FilterDouble_ShouldSelectTheRow_GivenACommaDecimalCulture()
    {
        await LocalStack.Client().Table<KitchenSink>().Insert(new KitchenSink { StringValue = this.label, DoubleValue = 1.5 });
        var filtered = await LocalStack.Client().Table<KitchenSink>().Filter("string_value", Operator.Equals, this.label)
            .Where(row => row.DoubleValue == 1.5).Get();
        filtered.Models.Should().ContainSingle().Which.StringValue.Should().Be(this.label);
    }
}
