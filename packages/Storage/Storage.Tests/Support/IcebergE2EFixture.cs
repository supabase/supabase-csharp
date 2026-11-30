using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Storage;
using Supabase.Storage.AnalyticsBuckets.Iceberg;
using Supabase.Storage.AnalyticsBuckets.Iceberg.Common;
using Supabase.Storage.Exceptions;

namespace Storage.Tests.Support;

/// <summary>
///     Base fixture for E2E tests of the Iceberg catalog. Each test gets its own uniquely named analytics bucket, removed
///     whatever the outcome. Iceberg is off on the stock CLI stack: run <c>scripts/dev/enable-storage-test-features.sh</c> first.
/// </summary>
public abstract class IcebergE2EFixture
{
    /// <summary>Service-role client: the catalog accepts no other role.</summary>
    protected Client Storage { get; } = Helpers.GetServiceClient();

    /// <summary>The name of this test's analytics bucket.</summary>
    protected string BucketName { get; } = $"e2e-{Guid.NewGuid():N}";

    /// <summary>The catalog of this test's analytics bucket.</summary>
    protected IIcebergCatalog Catalog => this.Storage.Analytics.From(this.BucketName);

    /// <summary>A schema of one required string column, the smallest a table accepts.</summary>
    protected static IcebergSchema NameSchema { get; } = new()
    {
        Fields = new[] { new IcebergField { Id = 1, Name = "name", Type = IcebergPrimitiveType.String, Required = true } }
    };

    [TestInitialize]
    public Task CreateAnalyticsBucket() => this.Storage.Analytics.CreateBucketAsync(this.BucketName);

    [TestCleanup]
    public async Task RemoveAnalyticsBucket()
    {
        try
        {
            await this.RemoveNamespaces();
            await this.Storage.Analytics.DeleteBucketAsync(this.BucketName);
        }
        catch (SupabaseStorageException) { }
    }

    private async Task RemoveNamespaces()
    {
        foreach (var @namespace in (await this.Catalog.ListNamespacesAsync()).Items)
        {
            foreach (var table in (await this.Catalog.ListTablesAsync(@namespace)).Items)
                await this.Catalog.DeleteTableAsync(table);
            await this.Catalog.DeleteNamespaceAsync(@namespace);
        }
    }
}
