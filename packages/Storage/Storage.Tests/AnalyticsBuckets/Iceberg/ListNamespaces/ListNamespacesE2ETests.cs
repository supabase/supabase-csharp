using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Storage.Tests.Support;
using Supabase.Storage.AnalyticsBuckets.Iceberg.Common;

namespace Storage.Tests.AnalyticsBuckets.Iceberg.ListNamespaces;

/// <summary>End-to-end tests for <c>ListNamespacesAsync</c> against the local stack with Iceberg enabled.</summary>
[TestClass]
[TestCategory("E2E")]
public class ListNamespacesE2ETests : IcebergE2EFixture
{
    [TestMethod]
    public async Task ListNamespacesAsync_ShouldListEveryNamespaceOfTheBucket()
    {
        await this.Catalog.CreateNamespaceAsync(IcebergNamespace.Of("sales"));
        await this.Catalog.CreateNamespaceAsync(IcebergNamespace.Of("marketing"));
        var page = await this.Catalog.ListNamespacesAsync();
        page.Items.Select(item => item.ToString()).Should().BeEquivalentTo("sales", "marketing");
    }

    [TestMethod]
    public async Task ListNamespacesAsync_ShouldListNothing_GivenNoNamespaces()
    {
        (await this.Catalog.ListNamespacesAsync()).Items.Should().BeEmpty();
    }
}
