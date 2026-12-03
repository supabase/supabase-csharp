using System;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Storage;

namespace Storage.Tests.FileBuckets.GetVersionInfo;

/// <summary>
/// Unit tests for the checks made before the wire when reading the details of a specific version of a file.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class GetVersionInfoTests
{
    private readonly Client sut = new("http://localhost:1/storage/v1");

    [TestMethod]
    public async Task GetVersionInfoAsync_ShouldThrowArgumentNullException_GivenNoVersionId() =>
        (await FluentActions.Awaiting(() => this.sut.From("avatars").GetVersionInfoAsync("avatar.png", null!))
            .Should().ThrowAsync<ArgumentNullException>("without a version the current one would be described"))
            .Which.ParamName.Should().Be("versionId");
}
