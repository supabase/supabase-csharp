using System.Collections.Generic;
using System.Text.Json.Serialization;
#pragma warning disable CS1591

namespace Supabase.Gotrue;

/// <summary>
/// Settings data retrieved from the GoTrue server.
/// </summary>
public class Settings
{
    /// <summary>
    /// Whether new users are blocked from signing up.
    /// </summary>
    [JsonPropertyName("disable_signup")]
    public bool? DisableSignup { get; set; }

    /// <summary>
    /// Whether email sign-ups are confirmed without a confirmation email.
    /// </summary>
    [JsonPropertyName("mailer_autoconfirm")]
    public bool? MailerAutoConfirm { get; set; }

    /// <summary>
    /// Whether phone sign-ups are confirmed without an SMS code.
    /// </summary>
    [JsonPropertyName("phone_autoconfirm")]
    public bool? PhoneAutoConfirm { get; set; }

    /// <summary>
    /// The name of the SMS provider, such as <c>twilio</c>.
    /// </summary>
    [JsonPropertyName("sms_provider")]
    public string? SmsProvider { get; set; }

    /// <summary>
    /// Whether MFA is enabled.
    /// </summary>
    [JsonPropertyName("mfa_enabled")]
    public bool? MFAEnabled { get; set; }

    // SAML = SSO enabled
    /// <summary>
    /// Whether SAML single sign-on is enabled.
    /// </summary>
    [JsonPropertyName("saml_enabled")]
    public bool? SAMLEnabled { get; set; }

    /// <summary>
    /// Each external sign-in provider, such as <c>github</c>, and whether it is enabled.
    /// </summary>
    [JsonPropertyName("external")]
    public Dictionary<string, bool>? ExternalProviders { get; set; }
}
