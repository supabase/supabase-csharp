using System;
using System.Linq;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Supabase.AspNetCore.Authentication;

internal static class SupabaseJwtBearerOptionsValidation
{
    private const int MinimumLegacyJwtSecretBytes = 32;

    internal static OptionsBuilder<SupabaseJwtBearerOptions> ValidateOnStartup(this OptionsBuilder<SupabaseJwtBearerOptions> options) =>
        options
            .Validate(HasProjectUrl,
                "SupabaseJwtBearerOptions.Url must be the project's absolute http or https URL, for example https://xyz.supabase.co.")
            .Validate(HasAudience,
                "SupabaseJwtBearerOptions.Audiences must not hold an empty audience.")
            .Validate(HasUsableLegacyJwtSecret,
                "SupabaseJwtBearerOptions.LegacyJwtSecret must be the project's JWT secret, at least 32 characters long, when it is set.")
            .ValidateOnStart();

    private static bool HasProjectUrl(SupabaseJwtBearerOptions options) =>
        Uri.TryCreate(options.Url, UriKind.Absolute, out var url) && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp);

    private static bool HasAudience(SupabaseJwtBearerOptions options) =>
        options.Audiences is { } audiences && audiences.All(audience => !string.IsNullOrWhiteSpace(audience));

    private static bool HasUsableLegacyJwtSecret(SupabaseJwtBearerOptions options) =>
        options.LegacyJwtSecret is null || Encoding.UTF8.GetByteCount(options.LegacyJwtSecret) >= MinimumLegacyJwtSecretBytes;
}
