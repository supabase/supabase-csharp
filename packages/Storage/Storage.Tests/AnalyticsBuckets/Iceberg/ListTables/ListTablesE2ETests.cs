using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Storage.Tests.Support;
using Supabase.Storage.AnalyticsBuckets.Iceberg.Common;

namespace Storage.Tests.AnalyticsBuckets.Iceberg.ListTables;

/// <summary>End-to-end tests for <c>ListTablesAsync</c> against the local stack with Iceberg enabled.</summary>
[TestClass]
[TestCategory("E2E")]
public class ListTablesE2ETests : IcebergE2EFixture
{
    [TestMethod]
    public async Task ListTablesAsync_ShouldListTheTablesOfTheNamespaceOnly()
    {
        var sales = IcebergNamespace.Of("sales");
        var marketing = IcebergNamespace.Of("marketing");
        await this.Catalog.CreateNamespaceAsync(sales);
        await this.Catalog.CreateNamespaceAsync(marketing);
        await this.Catalog.CreateTableAsync(sales.Table("orders"), NameSchema);
        await this.Catalog.CreateTableAsync(marketing.Table("campaigns"), NameSchema);
        var page = await this.Catalog.ListTablesAsync(sales);
        page.Items.Select(table => table.Name).Should().Equal("orders");
    }
}
