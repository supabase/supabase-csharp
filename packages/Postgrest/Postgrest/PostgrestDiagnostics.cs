using Supabase.Core.Attributes;

namespace Supabase.Postgrest;

/// <summary>
/// Names of the diagnostic sources the Postgrest client emits to. Pass these when wiring up
/// OpenTelemetry rather than repeating the name as a string literal:
/// <c>TracerProviderBuilder.AddSource(PostgrestDiagnostics.SourceName)</c> and
/// <c>MeterProviderBuilder.AddMeter(PostgrestDiagnostics.SourceName)</c>.
/// </summary>
public static class PostgrestDiagnostics
{
    /// <summary>
    /// The name shared by the Postgrest client's <see cref="System.Diagnostics.ActivitySource"/>
    /// and <see cref="System.Diagnostics.Metrics.Meter"/>.
    /// </summary>
    [ImplementedCapability("database.observability.client_spans", "Per the retries RFC, each attempt of a retried call gets its own client span and http.client.request.duration measurement, so every attempt carries a parent-id of its own; an internal span named and tagged like them covers the whole call with the final outcome.")]
    public const string SourceName = "supabase.postgrest";
}
