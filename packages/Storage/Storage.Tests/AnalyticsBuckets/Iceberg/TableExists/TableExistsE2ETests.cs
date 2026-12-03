using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Storage.Tests.Support;
using Supabase.Storage.AnalyticsBuckets.Iceberg.Common;

namespace Storage.Tests.AnalyticsBuckets.Iceberg.TableExists;

/// <summary>End-to-end tests for <c>TableExistsAsync</c> against the local stack with Iceberg enabled.</summary>
[TestClass]
[TestCategory("E2E")]
public class TableExistsE2ETests : IcebergE2EFixture
{
    [TestMethod]
    public async Task TableExistsAsync_ShouldBeTrueOnlyOnceTheTableIsCreated()
    {
        var sales = IcebergNamespace.Of("sales");
        await this.Catalog.CreateNamespaceAsync(sales);
        var before = await this.Catalog.TableExistsAsync(sales.Table("orders"));
        await this.Catalog.CreateTableAsync(sales.Table("orders"), NameSchema);
        var after = await this.Catalog.TableExistsAsync(sales.Table("orders"));
        (before, after).Should().Be((false, true));
    }
}
