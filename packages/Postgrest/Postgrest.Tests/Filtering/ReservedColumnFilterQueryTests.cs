using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest.Interfaces;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.Filtering;

/// <summary>
///     Reads and writes filtered on a column named like an option of the request, against a live PostgREST. Each test
///     inserts three quotas of a batch of its own and removes them.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class ReservedColumnFilterQueryTests
{
    private readonly string batch = $"quotas-{Guid.NewGuid():N}";

    [TestInitialize]
    public Task InsertThreeQuotas() => LocalStack.Client().Table<Quota>().Insert(new List<Quota>
    {
        new() { Batch = this.batch, Limit = 100, Order = 1 },
        new() { Batch = this.batch, Limit = 500, Order = 2 },
        new() { Batch = this.batch, Limit = 1000, Order = 3 }
    });

    [TestCleanup]
    public Task DeleteTheQuotas() => this.Quotas().Delete();

    [TestMethod]
    public async Task Get_ShouldSelectTheMatchingRow_GivenAFilterOnLimit() =>
        (await this.Quotas().Filter("limit", Operator.Equals, 100).Get()).Models.Select(quota => quota.Limit).Should()
        .Equal(100);

    [TestMethod]
    public async Task Get_ShouldSelectTheMatchingRows_GivenARawFilterOnOrder() =>
        (await this.Quotas().Filter("order", "gte", "2").Order("order", Ordering.Descending).Get()).Models
        .Select(quota => quota.Order).Should().Equal(3, 2);

    [TestMethod]
    public async Task Delete_ShouldLeaveTheOtherRows_GivenAFilterOnLimit()
    {
        await this.Quotas().Filter("limit", Operator.Equals, 100).Delete();
        (await this.Quotas().Get()).Models.Select(quota => quota.Limit).Should().BeEquivalentTo(new[] { 500, 1000 });
    }

    [TestMethod]
    public async Task Update_ShouldLeaveTheOtherRows_GivenAFilterOnLimit()
    {
        await this.Quotas().Where(quota => quota.Limit == 100).Set(quota => quota.Order, 9).Update();
        (await this.Quotas().Get()).Models.Select(quota => quota.Order).Should().BeEquivalentTo(new[] { 9, 2, 3 });
    }

    private IPostgrestTable<Quota> Quotas() =>
        LocalStack.Client().Table<Quota>().Filter("batch", Operator.Equals, this.batch);
}
