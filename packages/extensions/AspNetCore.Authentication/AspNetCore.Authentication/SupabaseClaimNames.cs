namespace Supabase.AspNetCore.Authentication;

internal static class SupabaseClaimNames
{
    internal const string Subject = "sub";
    internal const string Role = "role";
    internal const string IsAnonymous = "is_anonymous";
    internal const string AuthenticatorAssuranceLevel = "aal";
    internal const string AppMetadata = "app_metadata";
    internal const string UserMetadata = "user_metadata";
}
