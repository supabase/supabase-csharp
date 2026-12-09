#nullable enable

#region

using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Supabase.Gotrue.Mfa;

#endregion

#pragma warning disable CS1591

namespace Supabase.Gotrue;

/// <summary>
///     A user of the project, as the auth server returns it.
/// </summary>
public class User
{
    /// <summary>
    /// Data about the user that only a service role can change, such as the sign-in providers.
    /// </summary>
    [JsonPropertyName("app_metadata")]
    public Dictionary<string, object> AppMetadata { get; set; } = new Dictionary<string, object>();

    /// <summary>
    /// The audience of the user's access tokens, usually <c>authenticated</c>.
    /// </summary>
    [JsonPropertyName("aud")]
    public string? Aud { get; set; }

    /// <summary>
    /// When the last confirmation message was sent.
    /// </summary>
    [JsonPropertyName("confirmation_sent_at")]
    public DateTime? ConfirmationSentAt { get; set; }

    /// <summary>
    /// When the user was confirmed.
    /// </summary>
    [JsonPropertyName("confirmed_at")]
    public DateTime? ConfirmedAt { get; set; }

    /// <summary>
    /// When the user was created.
    /// </summary>
    [JsonPropertyName("created_at")]
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// The user's email address.
    /// </summary>
    [JsonPropertyName("email")]
    public string? Email { get; set; }

    /// <summary>
    /// When the user confirmed their email address.
    /// </summary>
    [JsonPropertyName("email_confirmed_at")]
    public DateTime? EmailConfirmedAt { get; set; }

    /// <summary>
    /// The user's id.
    /// </summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    /// <summary>
    /// The identities linked to the user, one per sign-in provider.
    /// </summary>
    [JsonPropertyName("identities")]
    public List<UserIdentity> Identities { get; set; } = new List<UserIdentity>();

    /// <summary>
    /// When the user was invited.
    /// </summary>
    [JsonPropertyName("invited_at")]
    public DateTime? InvitedAt { get; set; }

    /// <summary>
    /// When the user last signed in.
    /// </summary>
    [JsonPropertyName("last_sign_in_at")]
    public DateTime? LastSignInAt { get; set; }

    /// <summary>
    /// The user's phone number.
    /// </summary>
    [JsonPropertyName("phone")]
    public string? Phone { get; set; }

    /// <summary>
    /// When the user confirmed their phone number.
    /// </summary>
    [JsonPropertyName("phone_confirmed_at")]
    public DateTime? PhoneConfirmedAt { get; set; }

    /// <summary>
    /// When the last password recovery message was sent.
    /// </summary>
    [JsonPropertyName("recovery_sent_at")]
    public DateTime? RecoverySentAt { get; set; }

    /// <summary>
    /// The Postgres role the user's requests run as, usually <c>authenticated</c>.
    /// </summary>
    [JsonPropertyName("role")]
    public string? Role { get; set; }

    /// <summary>
    /// When the user was last updated.
    /// </summary>
    [JsonPropertyName("updated_at")]
    public DateTime? UpdatedAt { get; set; }

    /// <summary>
    /// When the user's ban ends. Null when the user is not banned.
    /// </summary>
    [JsonPropertyName("banned_until")]
    public DateTime? BannedUntil { get; set; }

    /// <summary>
    /// Whether the user signed in anonymously.
    /// </summary>
    [JsonPropertyName("is_anonymous")]
    public bool IsAnonymous { get; set; }

    /// <summary>
    /// The MFA factors enrolled on the user.
    /// </summary>
    [JsonPropertyName("factors")]
    public List<Factor> Factors { get; set; } = new List<Factor>();

    /// <summary>
    /// Data about the user that the user can change, such as a display name.
    /// </summary>
    [JsonPropertyName("user_metadata")]
    public Dictionary<string, object> UserMetadata { get; set; } = new Dictionary<string, object>();

    /// <summary>
    ///     Whether the user has been confirmed by any means: an explicit confirmation, or email or phone
    ///     verification. Auto-confirmed sign-ups (with <c>enable_confirmations = false</c>) populate only
    ///     <see cref="EmailConfirmedAt" /> / <see cref="PhoneConfirmedAt" />, not <see cref="ConfirmedAt" />.
    /// </summary>
    [JsonIgnore]
    public bool IsConfirmed =>
        this.ConfirmedAt != null || this.EmailConfirmedAt != null || this.PhoneConfirmedAt != null;
}

/// <summary>
///     The details an admin sets when creating or updating a user. Requires a service role key.
/// </summary>
public class AdminUserAttributes : UserAttributes
{
    /// <summary>
    ///     The user's app_metadata. Can be any JSON serializable data.
    ///     Only a service role can modify it.
    /// </summary>
    [JsonPropertyName("app_metadata")]
    public Dictionary<string, object> AppMetadata { get; set; } = new Dictionary<string, object>();

    /// <summary>
    ///     A custom data object for user_metadata. Can be any JSON serializable data.
    ///     Only a service role can modify.
    /// </summary>
    [JsonPropertyName("user_metadata")]
    public Dictionary<string, object> UserMetadata { get; set; } = new Dictionary<string, object>();

    /// <summary>
    ///     Sets if a user has confirmed their email address.
    ///     Only a service role can modify
    /// </summary>
    [JsonPropertyName("email_confirm")]
    public bool? EmailConfirm { get; set; }

    /// <summary>
    ///     Sets if a user has confirmed their phone number.
    ///     Only a service role can modify
    /// </summary>
    [JsonPropertyName("phone_confirm")]
    public bool? PhoneConfirm { get; set; }

    /// <summary>
    ///     <para>Determines how long a user is banned for. </para>
    ///     <para>
    ///         This property is ignored when creating a user.
    ///         If you want to create a user banned, first create the user then update it sending this property.
    ///     </para>
    ///     <para>
    ///         The format for the ban duration follows a strict sequence of decimal numbers with a unit suffix.
    ///         Valid time units are "ns", "us" (or "µs"), "ms", "s", "m", "h".
    ///     </para>
    ///     <para>For example, some possible durations include: '300ms', '2h45m', '1200s'.</para>
    ///     <para>Setting the ban duration to "none" lifts the ban on the user.</para>
    ///     <para>Only a service role can modify.</para>
    /// </summary>
    [JsonPropertyName("ban_duration")]
    public string? BanDuration { get; set; }
}

/// <summary>
///     The details of a user to change, such as the email, phone, password or metadata.
/// </summary>
public class UserAttributes
{
    /// <summary>
    /// The new email address.
    /// </summary>
    [JsonPropertyName("email")]
    public string? Email { get; set; }

    /// <summary>
    /// The token that confirms an email change.
    /// </summary>
    [JsonPropertyName("email_change_token")]
    public string? EmailChangeToken { get; set; }

    /// <summary>
    /// The reauthentication code, required to change the password when secure password change is enabled.
    /// </summary>
    [JsonPropertyName("nonce")]
    public string? Nonce { get; set; }

    /// <summary>
    /// The new password.
    /// </summary>
    [JsonPropertyName("password")]
    public string? Password { get; set; }

    /// <summary>
    /// The new phone number.
    /// </summary>
    [JsonPropertyName("phone")]
    public string? Phone { get; set; }

    /// <summary>
    ///     A custom data object for user_metadata that a user can modify. Can be any JSON.
    /// </summary>
    [JsonPropertyName("data")]
    public Dictionary<string, object> Data { get; set; } = new Dictionary<string, object>();
}

/// <summary>
///     The details for verifying a one-time code sent by email or SMS.
/// </summary>
public class VerifyOTPParams
{
    /// <summary>
    /// The email address the code was sent to.
    /// </summary>
    [JsonPropertyName("email")]
    public string? Email { get; set; }

    /// <summary>
    /// The phone number the code was sent to.
    /// </summary>
    [JsonPropertyName("phone")]
    public string? Phone { get; set; }

    /// <summary>
    /// The one-time code.
    /// </summary>
    [JsonPropertyName("token")]
    public string? Token { get; set; }

    /// <summary>
    /// The kind of code, such as <c>signup</c>, <c>recovery</c> or <c>sms</c>.
    /// </summary>
    [JsonPropertyName("type")]
    public string? Type { get; set; }
}

/// <summary>
/// A page of users, as listed by an admin.
/// </summary>
/// <typeparam name="TUser">The user model.</typeparam>
public class UserList<TUser>
    where TUser : User
{
    /// <summary>
    /// The audience of the listed users.
    /// </summary>
    [JsonPropertyName("aud")]
    public string? Aud { get; set; }

    /// <summary>
    /// The users in the page.
    /// </summary>
    [JsonPropertyName("users")]
    public List<TUser> Users { get; set; } = new List<TUser>();
}

/// <summary>
///     An identity linked to a user, one per sign-in provider.
/// </summary>
public class UserIdentity
{
    /// <summary>
    /// The id of the user at the provider.
    /// </summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    /// <summary>
    /// The id of the user the identity belongs to.
    /// </summary>
    [JsonPropertyName("user_id")]
    public string? UserId { get; set; }

    /// <summary>
    /// The profile data the provider returned, such as the email and name.
    /// </summary>
    [JsonPropertyName("identity_data")]
    public Dictionary<string, object> IdentityData { get; set; } = new Dictionary<string, object>();

    /// <summary>
    /// The identity's id, used to unlink it.
    /// </summary>
    [JsonPropertyName("identity_id")]
    public string IdentityId { get; set; } = null!;

    /// <summary>
    /// The name of the provider, such as <c>email</c> or <c>github</c>.
    /// </summary>
    [JsonPropertyName("provider")]
    public string? Provider { get; set; }

    /// <summary>
    /// When the identity was linked.
    /// </summary>
    [JsonPropertyName("created_at")]
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// When the user last signed in with the identity.
    /// </summary>
    [JsonPropertyName("last_sign_in_at")]
    public DateTime LastSignInAt { get; set; }

    /// <summary>
    /// When the identity was last updated.
    /// </summary>
    [JsonPropertyName("updated_at")]
    public DateTime? UpdatedAt { get; set; }
}
