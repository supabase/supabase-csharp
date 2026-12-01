using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Storage.Tests.Support;
using Supabase.Storage.AnalyticsBuckets.Iceberg.Common;

namespace Storage.Tests.AnalyticsBuckets.Iceberg.NamespaceExists;

/// <summary>End-to-end tests for <c>NamespaceExistsAsync</c> against the local stack with Iceberg enabled.</summary>
[TestClass]
[TestCategory("E2E")]
public class NamespaceExistsE2ETests : IcebergE2EFixture
{
    [TestMethod]
    public async Task NamespaceExistsAsync_ShouldBeTrueOnlyOnceTheNamespaceIsCreated()
    {
        var sales = IcebergNamespace.Of("sales");
        var before = await this.Catalog.NamespaceExistsAsync(sales);
        await this.Catalog.CreateNamespaceAsync(sales);
        var after = await this.Catalog.NamespaceExistsAsync(sales);
        (before, after).Should().Be((false, true));
    }
}
