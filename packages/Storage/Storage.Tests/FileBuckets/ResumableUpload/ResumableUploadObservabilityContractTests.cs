using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Storage;

namespace Storage.Tests.FileBuckets.ResumableUpload;

/// <summary>
/// Contract tests for the span and the transfer metrics a resumable upload emits: one operation for the whole upload.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class ResumableUploadObservabilityContractTests : ResumableUploadContractFixture
{
    private const string UploadSpan = "POST /storage/v1/upload/resumable";

    private readonly List<Activity> activities = new();
    private readonly List<(string Name, double Value, Dictionary<string, object?> Tags)> measurements = new();
    private ActivityListener activityListener = null!;
    private MeterListener meterListener = null!;

    [TestInitialize]
    public void StartListening()
    {
        this.activityListener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == StorageDiagnostics.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity => { lock (this.activities) this.activities.Add(activity); },
        };
        ActivitySource.AddActivityListener(this.activityListener);
        this.meterListener = new MeterListener
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == StorageDiagnostics.SourceName)
                    listener.EnableMeasurementEvents(instrument);
            },
        };
        this.meterListener.SetMeasurementEventCallback<double>((instrument, value, tags, _) => this.Capture(instrument.Name, value, tags));
        this.meterListener.SetMeasurementEventCallback<long>((instrument, value, tags, _) => this.Capture(instrument.Name, value, tags));
        this.meterListener.Start();
    }

    [TestCleanup]
    public void StopListening()
    {
        this.activityListener.Dispose();
        this.meterListener.Dispose();
    }

    [TestMethod]
    public async Task StartResumableUpload_ShouldRecordOneUploadTransferWithItsSize()
    {
        await this.Start().Completion;
        await this.UntilAsync(() => this.Measured("supabase.storage.transfer.size").Any());
        var size = this.Measured("supabase.storage.transfer.size").Single();
        using (new AssertionScope())
        {
            size.Value.Should().Be(PayloadSize);
            size.Tags["storage.transfer.direction"].Should().Be("upload");
            size.Tags["url.path"].Should().Be("/storage/v1/upload/resumable");
            this.Measured("supabase.storage.transfer.duration").Should().ContainSingle();
            this.SingleSpan().GetTagItem("storage.transfer.direction").Should().Be("upload");
            this.SingleSpan().Status.Should().NotBe(ActivityStatusCode.Error);
        }
    }

    [TestMethod]
    public async Task StartResumableUpload_ShouldMarkTheSpanAndTheMetricsAsFailed_GivenARejectedUpload()
    {
        this.Server.ReplyNext("POST", 413, "Maximum size exceeded");
        await FailureOf(this.Start().Completion);
        await this.UntilAsync(() => this.Measured("supabase.storage.transfer.duration").Any());
        using (new AssertionScope())
        {
            this.SingleSpan().Status.Should().Be(ActivityStatusCode.Error);
            this.Measured("supabase.storage.transfer.duration").Single().Tags["error.type"].Should().Be(typeof(Supabase.Storage.Exceptions.SupabaseStorageException).FullName);
        }
    }

    private IEnumerable<(string Name, double Value, Dictionary<string, object?> Tags)> Measured(string name)
    {
        lock (this.measurements)
            return this.measurements.Where(measurement => measurement.Name == name).ToList();
    }

    private Activity SingleSpan()
    {
        lock (this.activities)
            return this.activities.Single(activity => activity.OperationName == UploadSpan);
    }

    private void Capture(string name, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        var recorded = tags.ToArray().ToDictionary(tag => tag.Key, tag => tag.Value);
        lock (this.measurements)
            this.measurements.Add((name, value, recorded));
    }
}
