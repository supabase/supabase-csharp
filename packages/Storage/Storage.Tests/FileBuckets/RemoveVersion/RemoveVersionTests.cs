using System;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Storage;

namespace Storage.Tests.FileBuckets.RemoveVersion;

/// <summary>
/// Unit tests for the checks made before the wire when deleting a specific version of a file.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class RemoveVersionTests
{
    private readonly Client sut = new("http://localhost:1/storage/v1");

    [TestMethod]
    public async Task RemoveVersionAsync_ShouldThrowArgumentNullException_GivenNoVersionId() =>
        (await FluentActions.Awaiting(() => this.sut.From("avatars").RemoveVersionAsync("avatar.png", null!))
            .Should().ThrowAsync<ArgumentNullException>("without a version the current one would be deleted"))
            .Which.ParamName.Should().Be("versionId");
}
