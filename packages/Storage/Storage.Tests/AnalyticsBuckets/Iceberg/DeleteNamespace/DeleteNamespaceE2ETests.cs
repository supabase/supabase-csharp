using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Storage.Tests.Support;
using Supabase.Storage.AnalyticsBuckets.Iceberg.Common;

namespace Storage.Tests.AnalyticsBuckets.Iceberg.DeleteNamespace;

/// <summary>End-to-end tests for <c>DeleteNamespaceAsync</c> against the local stack with Iceberg enabled.</summary>
[TestClass]
[TestCategory("E2E")]
public class DeleteNamespaceE2ETests : IcebergE2EFixture
{
    [TestMethod]
    public async Task DeleteNamespaceAsync_ShouldRemoveTheNamespace()
    {
        var sales = IcebergNamespace.Of("sales");
        await this.Catalog.CreateNamespaceAsync(sales);
        await this.Catalog.DeleteNamespaceAsync(sales);
        (await this.Catalog.NamespaceExistsAsync(sales)).Should().BeFalse();
    }
}
