using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Storage.Tests.Support;
using Supabase.Storage.AnalyticsBuckets.Iceberg.Common;
using Supabase.Storage.AnalyticsBuckets.Iceberg.UpdateTable;

namespace Storage.Tests.AnalyticsBuckets.Iceberg.UpdateTable;

/// <summary>End-to-end tests for <c>UpdateTableAsync</c> against the local stack with Iceberg enabled.</summary>
[TestClass]
[TestCategory("E2E")]
public class UpdateTableE2ETests : IcebergE2EFixture
{
    [TestMethod]
    public async Task UpdateTableAsync_ShouldCommitANewSchema()
    {
        var sales = IcebergNamespace.Of("sales");
        await this.Catalog.CreateNamespaceAsync(sales);
        var created = await this.Catalog.CreateTableAsync(sales.Table("orders"), NameSchema);
        var widened = new IcebergSchema
        {
            Fields = NameSchema.Fields.Append(new IcebergField { Id = 2, Name = "quantity", Type = IcebergPrimitiveType.Int, Required = false }).ToArray()
        };
        var updated = await this.Catalog.UpdateTableAsync(sales.Table("orders"), new IcebergTableChanges { Schema = widened, BasedOn = created });
        updated.CurrentSchema.Fields.Select(field => field.Name).Should().Equal("name", "quantity");
    }
}
