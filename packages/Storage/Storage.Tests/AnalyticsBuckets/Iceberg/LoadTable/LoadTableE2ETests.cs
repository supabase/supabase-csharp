using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Storage.Tests.Support;
using Supabase.Storage.AnalyticsBuckets.Iceberg.Common;
using Supabase.Storage.Exceptions;

namespace Storage.Tests.AnalyticsBuckets.Iceberg.LoadTable;

/// <summary>End-to-end tests for <c>LoadTableAsync</c> against the local stack with Iceberg enabled.</summary>
[TestClass]
[TestCategory("E2E")]
public class LoadTableE2ETests : IcebergE2EFixture
{
    [TestMethod]
    public async Task LoadTableAsync_ShouldReturnTheMetadataOfTheCreatedTable()
    {
        var sales = IcebergNamespace.Of("sales");
        await this.Catalog.CreateNamespaceAsync(sales);
        var created = await this.Catalog.CreateTableAsync(sales.Table("orders"), NameSchema);
        var loaded = await this.Catalog.LoadTableAsync(sales.Table("orders"));
        using (new AssertionScope())
        {
            loaded.TableUuid.Should().Be(created.TableUuid);
            loaded.CurrentSchema.Fields.Should().ContainSingle().Which.Name.Should().Be("name");
        }
    }

    [TestMethod]
    public async Task LoadTableAsync_ShouldThrowNotFound_GivenMissingTable()
    {
        var sales = IcebergNamespace.Of("sales");
        await this.Catalog.CreateNamespaceAsync(sales);
        var act = () => this.Catalog.LoadTableAsync(sales.Table("missing"));
        (await act.Should().ThrowAsync<SupabaseStorageException>()).Which.Reason.Should().Be(FailureHint.Reason.NotFound);
    }
}
