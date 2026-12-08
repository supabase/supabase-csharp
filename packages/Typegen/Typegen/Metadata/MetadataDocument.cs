using System.Text.Json;

namespace Supabase.Typegen.Metadata;

internal static class MetadataDocument
{
    internal const int SupportedVersion = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    internal static GeneratorMetadata Read(string json) =>
        Supported(Parse(json));

    private static GeneratorMetadata Parse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<GeneratorMetadata>(json, Options)
                   ?? throw new RejectedDocumentException("The GeneratorMetadata document is null.");
        }
        catch (JsonException failure)
        {
            throw new RejectedDocumentException($"The GeneratorMetadata document is malformed: {failure.Message}");
        }
    }

    private static GeneratorMetadata Supported(GeneratorMetadata metadata) =>
        metadata.Version == SupportedVersion
            ? metadata
            : throw new RejectedDocumentException(
                $"The GeneratorMetadata document is version {metadata.Version}; supabase-typegen reads version {SupportedVersion}. Update supabase-typegen and the Supabase CLI so both agree.");
}
