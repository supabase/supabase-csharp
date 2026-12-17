using System;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Supabase.AspNetCore.Authentication;

internal static class SupabaseJwtBearerOptionsValidation
{
    internal static OptionsBuilder<SupabaseJwtBearerOptions> ValidateOnStartup(this OptionsBuilder<SupabaseJwtBearerOptions> options) =>
        options
            .Validate(HasProjectUrl,
                "SupabaseJwtBearerOptions.Url must be the project's absolute http or https URL, for example https://xyz.supabase.co.")
            .Validate(HasAudience,
                "SupabaseJwtBearerOptions.Audiences must not hold an empty audience.")
            .Validate(HasPublishableKey,
                "SupabaseJwtBearerOptions.PublishableKey must be the project's publishable key, or its legacy anon key.")
            .ValidateOnStart();

    private static bool HasProjectUrl(SupabaseJwtBearerOptions options) =>
        Uri.TryCreate(options.Url, UriKind.Absolute, out var url) && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp);

    private static bool HasAudience(SupabaseJwtBearerOptions options) =>
        options.Audiences.All(audience => !string.IsNullOrWhiteSpace(audience));

    private static bool HasPublishableKey(SupabaseJwtBearerOptions options) =>
        !string.IsNullOrWhiteSpace(options.PublishableKey);
}
