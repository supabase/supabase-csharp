using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Storage.Tests.Support;
using Supabase.Storage.AnalyticsBuckets.Iceberg.Common;

namespace Storage.Tests.AnalyticsBuckets.Iceberg.DeleteTable;

/// <summary>End-to-end tests for <c>DeleteTableAsync</c> against the local stack with Iceberg enabled.</summary>
[TestClass]
[TestCategory("E2E")]
public class DeleteTableE2ETests : IcebergE2EFixture
{
    [TestMethod]
    public async Task DeleteTableAsync_ShouldRemoveTheTable()
    {
        var sales = IcebergNamespace.Of("sales");
        await this.Catalog.CreateNamespaceAsync(sales);
        await this.Catalog.CreateTableAsync(sales.Table("orders"), NameSchema);
        await this.Catalog.DeleteTableAsync(sales.Table("orders"));
        (await this.Catalog.TableExistsAsync(sales.Table("orders"))).Should().BeFalse();
    }
}
