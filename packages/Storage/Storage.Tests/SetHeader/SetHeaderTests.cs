using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Storage;

namespace Storage.Tests.SetHeader;

/// <summary>
/// <see cref="Client.SetHeader"/> and <see cref="StorageFileApi.SetHeader"/> without the wire: both return the same
/// instance for chaining, reject a name or value that can't be sent, leave the caller's constructor dictionary
/// untouched, and the client's <see cref="StorageBucketApi.Headers"/> reads the set header back.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class SetHeaderTests
{
    private const string StorageUrl = "http://localhost:5000/storage/v1";
    private const string TraceHeader = "x-trace-id";

    [TestMethod]
    public void ClientSetHeader_ShouldReturnTheSameClient()
    {
        var client = new Client(StorageUrl);
        client.SetHeader(TraceHeader, "trace-1").Should().BeSameAs(client, "SetHeader chains");
    }

    [TestMethod]
    public void FileApiSetHeader_ShouldReturnTheSameFileApi()
    {
        var files = new StorageFileApi(StorageUrl, "bucket", null);
        files.SetHeader(TraceHeader, "trace-1").Should().BeSameAs(files, "SetHeader chains");
    }

    [TestMethod]
    public void ClientSetHeader_ShouldThrowArgumentNullException_GivenNullName()
    {
        var act = () => new Client(StorageUrl).SetHeader(null!, "trace-1");
        act.Should().Throw<ArgumentNullException>().WithParameterName("name");
    }

    [TestMethod]
    public void ClientSetHeader_ShouldThrowArgumentNullException_GivenNullValue()
    {
        var act = () => new Client(StorageUrl).SetHeader(TraceHeader, null!);
        act.Should().Throw<ArgumentNullException>().WithParameterName("value");
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    public void ClientSetHeader_ShouldThrowArgumentException_GivenNameWithoutCharacters(string name)
    {
        var act = () => new Client(StorageUrl).SetHeader(name, "trace-1");
        act.Should().Throw<ArgumentException>().WithMessage("A header name can't be empty or whitespace.*").WithParameterName("name");
    }

    [TestMethod]
    public void FileApiSetHeader_ShouldThrowArgumentNullException_GivenNullName()
    {
        var act = () => new StorageFileApi(StorageUrl, "bucket", null).SetHeader(null!, "trace-1");
        act.Should().Throw<ArgumentNullException>().WithParameterName("name");
    }

    [TestMethod]
    public void ClientSetHeader_ShouldKeepAnEmptyValue() =>
        new Client(StorageUrl).SetHeader(TraceHeader, string.Empty).Headers.Should().Contain(TraceHeader, string.Empty);

    [TestMethod]
    public void ClientHeaders_ShouldIncludeTheSetHeader_GivenGetHeaders()
    {
        var client = new Client(StorageUrl) { GetHeaders = () => new Dictionary<string, string> { { TraceHeader, "dynamic" } } };
        client.SetHeader(TraceHeader, "trace-1").Headers.Should().Contain(TraceHeader, "trace-1");
    }

    [TestMethod]
    public void ClientSetHeader_ShouldLeaveTheConstructorHeadersUnchanged()
    {
        var headers = new Dictionary<string, string> { { "apikey", "key" } };
        new Client(StorageUrl, headers).SetHeader(TraceHeader, "trace-1");
        headers.Should().Equal(new Dictionary<string, string> { { "apikey", "key" } });
    }

    [TestMethod]
    public void FileApiSetHeader_ShouldLeaveTheConstructorHeadersUnchanged()
    {
        var headers = new Dictionary<string, string> { { "apikey", "key" } };
        new StorageFileApi(StorageUrl, "bucket", null, headers).SetHeader(TraceHeader, "trace-1");
        headers.Should().Equal(new Dictionary<string, string> { { "apikey", "key" } });
    }

    [TestMethod]
    public void ClientSetHeader_ShouldKeepEveryHeader_GivenConcurrentCalls()
    {
        var client = new Client(StorageUrl);
        var names = Enumerable.Range(0, 200).Select(index => $"x-header-{index}").ToList();
        Parallel.ForEach(names, name => client.SetHeader(name, "set"));
        client.Headers.Keys.Should().Contain(names, "concurrent calls each take effect");
    }
}
