using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Storage.Tests.Support;
using Supabase.Storage.AnalyticsBuckets.Iceberg.Common;
using Supabase.Storage.AnalyticsBuckets.Iceberg.CreateTable;

namespace Storage.Tests.AnalyticsBuckets.Iceberg.CreateTable;

/// <summary>End-to-end tests for <c>CreateTableAsync</c> against the local stack with Iceberg enabled.</summary>
[TestClass]
[TestCategory("E2E")]
public class CreateTableE2ETests : IcebergE2EFixture
{
    [TestMethod]
    public async Task CreateTableAsync_ShouldCreateTheTableWithItsSchema()
    {
        var sales = IcebergNamespace.Of("sales");
        await this.Catalog.CreateNamespaceAsync(sales);
        var created = await this.Catalog.CreateTableAsync(sales.Table("orders"), NameSchema);
        using (new AssertionScope())
        {
            created.CurrentSchema.Fields.Should().ContainSingle().Which.Name.Should().Be("name");
            (await this.Catalog.TableExistsAsync(sales.Table("orders"))).Should().BeTrue();
        }
    }

    [TestMethod]
    public async Task CreateTableAsync_ShouldStoreTheProperties()
    {
        var sales = IcebergNamespace.Of("sales");
        await this.Catalog.CreateNamespaceAsync(sales);
        var options = new CreateTableOptions { Properties = new Dictionary<string, string> { ["owner"] = "data-team" } };
        var created = await this.Catalog.CreateTableAsync(sales.Table("orders"), NameSchema, options);
        created.Properties.Should().Contain("owner", "data-team");
    }
}
