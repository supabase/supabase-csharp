using System;
using System.Text.Json.Serialization;

namespace Supabase.Gotrue.Mfa;

/// <summary>
/// An MFA factor enrolled on a user.
/// </summary>
public class Factor
{
    /// <summary>
    /// The factor's id.
    /// </summary>
    [JsonPropertyName("id")]
    public string Id { get; set; }

    /// <summary>
    /// The name given to the factor at enrollment, if any.
    /// </summary>
    [JsonPropertyName("friendly_name")]
    public string? FriendlyName { get; set; }

    /// <summary>
    /// The kind of factor, for example <c>totp</c> or <c>phone</c>.
    /// </summary>
    [JsonPropertyName("factor_type")]
    public string FactorType { get; set; }

    /// <summary>
    /// <c>verified</c> once the user has completed a challenge with the factor, <c>unverified</c> before that.
    /// </summary>
    [JsonPropertyName("status")]
    public string Status { get; set; }

    /// <summary>
    /// When the factor was enrolled.
    /// </summary>
    [JsonPropertyName("created_at")]
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// When the factor last changed.
    /// </summary>
    [JsonPropertyName("updated_at")]
    public DateTime UpdatedAt { get; set; }

    /// <summary>
    /// Phone factors only: the phone number codes are sent to, in E.164 format without the leading <c>+</c>. Null on other
    /// factor types.
    /// </summary>
    [JsonPropertyName("phone")]
    public string? Phone { get; set; }
}
