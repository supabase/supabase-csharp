using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Storage.Tests.Support;
using Supabase.Storage.AnalyticsBuckets.Iceberg.Common;
using Supabase.Storage.AnalyticsBuckets.Iceberg.CreateNamespace;

namespace Storage.Tests.AnalyticsBuckets.Iceberg.CreateNamespace;

/// <summary>
/// End-to-end test for creating a namespace against a local stack whose Storage was restarted by
/// <c>scripts/dev/enable-storage-test-features.sh</c>, which the CLI alone does not offer (Iceberg is off by default).
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class CreateNamespaceE2ETests : IcebergE2EFixture
{
    [TestMethod]
    public async Task CreateNamespaceAsync_ShouldStoreTheNamespaceAndItsProperties()
    {
        var sales = IcebergNamespace.Of("sales");
        var created = await this.Catalog.CreateNamespaceAsync(sales, new CreateNamespaceOptions { Properties = new Dictionary<string, string> { ["owner"] = "data-team" } });
        var listed = await this.Catalog.ListNamespacesAsync();
        using (new AssertionScope())
        {
            created.Namespace.Should().Be(sales);
            created.Properties.Should().Contain("owner", "data-team");
            listed.Items.Should().Contain(sales, "the catalog lists what it just created");
        }
    }
}
