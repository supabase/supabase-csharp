using System;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.Filtering;

/// <summary>
///     The generic <c>Filter</c> given a <see cref="double" /> or a <see cref="Guid" /> selects the matching row
///     against a live PostgREST.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class FilterScalarCriteriaQueryTests
{
    private readonly string label = Guid.NewGuid().ToString();

    [TestMethod]
    public async Task FilterDouble_ShouldSelectTheMatchingRow()
    {
        await LocalStack.Client().Table<KitchenSink>().Insert(new KitchenSink { StringValue = this.label, DoubleValue = 2 });
        var filtered = await LocalStack.Client().Table<KitchenSink>().Filter("string_value", Operator.Equals, this.label)
            .Filter("double_value", Operator.Equals, 2d).Get();
        filtered.Models.Should().ContainSingle().Which.StringValue.Should().Be(this.label);
    }

    [TestMethod]
    public async Task FilterGuid_ShouldSelectTheMatchingRow()
    {
        var uuid = Guid.NewGuid();
        await LocalStack.Client().Table<KitchenSink>().Insert(new KitchenSink { StringValue = this.label, Uuidv4 = uuid });
        var filtered = await LocalStack.Client().Table<KitchenSink>().Filter("uuidv4", Operator.Equals, uuid).Get();
        filtered.Models.Should().ContainSingle().Which.StringValue.Should().Be(this.label);
    }
}
