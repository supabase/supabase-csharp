using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Storage.Tests.Support;
using Supabase.Storage.AnalyticsBuckets.Iceberg.Common;
using Supabase.Storage.AnalyticsBuckets.Iceberg.CreateNamespace;
using Supabase.Storage.Exceptions;

namespace Storage.Tests.AnalyticsBuckets.Iceberg.LoadNamespace;

/// <summary>End-to-end tests for <c>LoadNamespaceAsync</c> against the local stack with Iceberg enabled.</summary>
[TestClass]
[TestCategory("E2E")]
public class LoadNamespaceE2ETests : IcebergE2EFixture
{
    [TestMethod]
    public async Task LoadNamespaceAsync_ShouldReturnTheNamespaceWithItsProperties()
    {
        var sales = IcebergNamespace.Of("sales");
        await this.Catalog.CreateNamespaceAsync(sales, new CreateNamespaceOptions { Properties = new Dictionary<string, string> { ["owner"] = "data-team" } });
        var loaded = await this.Catalog.LoadNamespaceAsync(sales);
        using (new AssertionScope())
        {
            loaded.Namespace.Should().Be(sales);
            loaded.Properties.Should().Contain("owner", "data-team");
        }
    }

    [TestMethod]
    public async Task LoadNamespaceAsync_ShouldThrowNotFound_GivenMissingNamespace()
    {
        var act = () => this.Catalog.LoadNamespaceAsync(IcebergNamespace.Of("missing"));
        (await act.Should().ThrowAsync<SupabaseStorageException>()).Which.Reason.Should().Be(FailureHint.Reason.NotFound);
    }
}
