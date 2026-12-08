using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace Supabase.Gotrue.Claims;

/// <summary>
/// A compact-serialized JWT, split into its segments and decoded without verifying the signature.
/// </summary>
/// <remarks>
/// Reads the same tokens, with the same claim values, as System.IdentityModel.Tokens.Jwt 7.x did before it
/// was replaced, so callers keep their outcomes. An encrypted (five-segment) token reads with its header only.
/// </remarks>
internal sealed class DecodedJwt
{
    /// <summary>IdentityModel's default JwtSecurityTokenHandler.MaximumTokenSizeInBytes, compared against the length.</summary>
    private const int MaximumLength = 250 * 1024;

    /// <summary>2^63: Convert.ToInt64(double) accepts [-2^63, 2^63) and rounds half to even.</summary>
    private const double Int64Bound = 9223372036854775808d;

    private static readonly DateTime UnixEpoch = new(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime LatestUtc = DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc);
    private static readonly long LatestSecondsAfterEpoch = (DateTime.MaxValue - UnixEpoch).Ticks / TimeSpan.TicksPerSecond;
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly JsonElement NoClaims = ParseObject(Encoding.UTF8.GetBytes("{}"));

    private readonly JsonElement header;
    private readonly JsonElement payload;

    private DecodedJwt(string rawHeader, JsonElement header, string? rawPayload, JsonElement payload, string rawSignature)
    {
        this.RawHeader = rawHeader;
        this.header = header;
        this.RawPayload = rawPayload;
        this.payload = payload;
        this.RawSignature = rawSignature;
    }

    /// <summary>The base64url header segment, as received.</summary>
    internal string RawHeader { get; }

    /// <summary>The base64url payload segment, as received; null for an encrypted token.</summary>
    internal string? RawPayload { get; }

    /// <summary>The base64url signature segment, as received; empty for an encrypted token.</summary>
    internal string RawSignature { get; }

    /// <summary>The header's alg parameter.</summary>
    internal string? Alg => HeaderParameter(this.header, "alg");

    /// <summary>The header's kid parameter.</summary>
    internal string? Kid => HeaderParameter(this.header, "kid");

    /// <summary>The exp claim as a UTC time, or null when the token has none.</summary>
    internal DateTime? ExpiresAt => NumericDateClaim(this.payload, "exp");

    /// <summary>The iat claim as a UTC time, or null when the token has none.</summary>
    internal DateTime? IssuedAt => NumericDateClaim(this.payload, "iat");

    /// <summary>The bytes a JWS signature covers: ASCII(header + "." + payload).</summary>
    internal byte[] SigningInput => Encoding.ASCII.GetBytes($"{this.RawHeader}.{this.RawPayload}");

    /// <summary>
    /// The amr claim's entries as text: each string entry as is, any other entry as its JSON. A single
    /// non-array value counts as one entry; an object, a null or no claim at all means none.
    /// </summary>
    internal IReadOnlyList<string> AuthenticationMethods =>
        TryGetLast(this.payload, "amr", out var amr) ? AuthenticationMethodEntries(amr) : Array.Empty<string>();

    /// <summary>
    /// Whether the token is shaped like a compact JWS (three segments) or JWE (five segments) of base64url
    /// text. Nothing is decoded.
    /// </summary>
    internal static bool CanRead(string? token)
    {
        if (string.IsNullOrWhiteSpace(token) || token!.Length > MaximumLength)
        {
            return false;
        }
        var segments = WithoutFinalLineFeed(token).Split('.');
        return segments.Length switch
        {
            3 => IsNonEmptySegment(segments[0]) && IsNonEmptySegment(segments[1]) && IsSegmentOrEmpty(segments[2]),
            5 => IsNonEmptySegment(segments[0]) && IsSegmentOrEmpty(segments[1]) && segments.Skip(2).All(IsNonEmptySegment),
            _ => false,
        };
    }

    /// <summary>
    /// Decodes a compact JWT without verifying it.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The token is not a compact JWS or JWE, its header or payload is not a base64url JSON object, or a
    /// registered claim (exp, iat, nbf, iss, jti, sub, aud) does not have its RFC 7519 type.
    /// </exception>
    internal static DecodedJwt Read(string token)
    {
        if (string.IsNullOrEmpty(token))
        {
            throw new ArgumentNullException(nameof(token));
        }
        if (!CanRead(token))
        {
            throw new ArgumentException("The token is not a compact JWS or JWE.", nameof(token));
        }
        var segments = token.Split('.');
        var header = DecodeObject(segments[0], "header", Base64Url.Decode);
        EnsureParameterTypes(header);
        if (segments.Length == 5)
        {
            return new DecodedJwt(segments[0], header, null, NoClaims, string.Empty);
        }
        var payload = DecodeObject(segments[1], "payload", DecodeUtf8);
        EnsureClaimTypes(payload);
        return new DecodedJwt(segments[0], header, segments[1], payload, segments[2]);
    }

    /// <summary>
    /// A claim's value as text: a string as is, a number or boolean formatted with the current culture, an
    /// object or array as its JSON; null when the claim is absent or null.
    /// </summary>
    internal string? ClaimText(string name) =>
        TryGetLast(this.payload, name, out var value) ? ValueText(value) : null;

    /// <summary>
    /// The token without one final line feed: the regular expressions IdentityModel matched tokens against end
    /// in $, which also matches before a final line feed.
    /// </summary>
    private static string WithoutFinalLineFeed(string token) =>
        token.EndsWith("\n", StringComparison.Ordinal) ? token.Substring(0, token.Length - 1) : token;

    private static bool IsNonEmptySegment(string segment) => segment.Length > 0 && IsSegmentOrEmpty(segment);

    private static bool IsSegmentOrEmpty(string segment) => segment.All(Base64Url.IsUrlSafeCharacter);

    private static JsonElement DecodeObject(string segment, string name, Func<string, byte[]> decode)
    {
        try
        {
            return ParseObject(decode(segment));
        }
        catch (Exception ex) when (ex is FormatException or JsonException or DecoderFallbackException)
        {
            throw new ArgumentException($"The token's {name} is not a base64url-encoded JSON object.", ex);
        }
    }

    /// <summary>
    /// Decodes a segment that must be well-formed UTF-8: IdentityModel refused a payload that was not, though
    /// it let the header through.
    /// </summary>
    private static byte[] DecodeUtf8(string segment)
    {
        var bytes = Base64Url.Decode(segment);
        StrictUtf8.GetCharCount(bytes);
        return bytes;
    }

    private static JsonElement ParseObject(byte[] json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Expected a JSON object.");
        }
        return document.RootElement.Clone();
    }

    /// <summary>
    /// Refuses a cty header parameter holding an array of anything but strings, as IdentityModel did.
    /// </summary>
    private static void EnsureParameterTypes(JsonElement header)
    {
        foreach (var parameter in header.EnumerateObject())
        {
            if (parameter.NameEquals("cty") && parameter.Value.ValueKind == JsonValueKind.Array && !IsArrayOfStrings(parameter.Value))
            {
                throw new ArgumentException("The token's cty header parameter is not text.");
            }
        }
    }

    /// <summary>
    /// Refuses a registered claim without its RFC 7519 type. Every occurrence is checked, duplicates included,
    /// as IdentityModel read each one.
    /// </summary>
    private static void EnsureClaimTypes(JsonElement payload)
    {
        foreach (var claim in payload.EnumerateObject())
        {
            if (!HasRegisteredType(claim))
            {
                throw new ArgumentException($"The token's {claim.Name} claim does not have the type RFC 7519 gives it.");
            }
        }
    }

    private static bool HasRegisteredType(JsonProperty claim) => claim.Name switch
    {
        "exp" or "iat" or "nbf" => TryReadNumericDate(claim.Value, out _),
        "iss" or "jti" => claim.Value.ValueKind is JsonValueKind.String or JsonValueKind.Null,
        "sub" => claim.Value.ValueKind is JsonValueKind.String or JsonValueKind.Number or JsonValueKind.Null,
        "aud" => claim.Value.ValueKind is JsonValueKind.String or JsonValueKind.Null || IsArrayOfStringsOrNulls(claim.Value),
        _ => true,
    };

    private static bool IsArrayOfStrings(JsonElement value) =>
        value.ValueKind == JsonValueKind.Array &&
        value.EnumerateArray().All(entry => entry.ValueKind == JsonValueKind.String);

    private static bool IsArrayOfStringsOrNulls(JsonElement value) =>
        value.ValueKind == JsonValueKind.Array &&
        value.EnumerateArray().All(entry => entry.ValueKind is JsonValueKind.String or JsonValueKind.Null);

    private static DateTime? NumericDateClaim(JsonElement payload, string name) =>
        TryGetLast(payload, name, out var value) && TryReadNumericDate(value, out var seconds) ? ToUtcDateTime(seconds) : null;

    /// <summary>
    /// Reads a NumericDate as IdentityModel read it: a JSON number, or a string parsed with the current
    /// culture, rounded half to even to whole seconds.
    /// </summary>
    private static bool TryReadNumericDate(JsonElement value, out long seconds)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Number:
                return value.TryGetInt64(out seconds) ||
                       TryRoundToSeconds(value.TryGetDouble(out var number) ? number : double.NaN, out seconds);
            case JsonValueKind.String:
                var text = value.GetString()!;
                return long.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out seconds) ||
                       TryRoundToSeconds(ParseDouble(text), out seconds);
            default:
                seconds = 0;
                return false;
        }
    }

    private static double ParseDouble(string text) =>
        double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var number) ? number : double.NaN;

    /// <summary>Rounds to whole seconds; NaN and values outside the long range do not round.</summary>
    private static bool TryRoundToSeconds(double value, out long seconds)
    {
        var inRange = value >= -Int64Bound && value < Int64Bound;
        seconds = inRange ? Convert.ToInt64(value) : 0;
        return inRange;
    }

    /// <summary>
    /// The UTC time of a NumericDate. Times at or before the epoch read as the epoch, and times past
    /// DateTime.MaxValue as DateTime.MaxValue.
    /// </summary>
    private static DateTime ToUtcDateTime(long secondsSinceEpoch)
    {
        if (secondsSinceEpoch <= 0)
        {
            return UnixEpoch;
        }
        return secondsSinceEpoch > LatestSecondsAfterEpoch ? LatestUtc : UnixEpoch.AddTicks(secondsSinceEpoch * TimeSpan.TicksPerSecond);
    }

    /// <summary>
    /// A header parameter as text. A number or boolean reads as empty text, as IdentityModel read it.
    /// </summary>
    private static string? HeaderParameter(JsonElement header, string name)
    {
        if (!TryGetLast(header, name, out var value))
        {
            return null;
        }
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Null => null,
            JsonValueKind.Object or JsonValueKind.Array => value.GetRawText(),
            _ => string.Empty,
        };
    }

    private static IReadOnlyList<string> AuthenticationMethodEntries(JsonElement amr) => amr.ValueKind switch
    {
        JsonValueKind.Array => amr.EnumerateArray().Select(EntryText).ToArray(),
        JsonValueKind.Object or JsonValueKind.Null => Array.Empty<string>(),
        _ => new[] { ValueText(amr)! },
    };

    private static string EntryText(JsonElement entry) =>
        entry.ValueKind == JsonValueKind.String ? entry.GetString()! : entry.GetRawText();

    private static string? ValueText(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Number => NumberText(value),
        JsonValueKind.True => bool.TrueString,
        JsonValueKind.False => bool.FalseString,
        JsonValueKind.Null => null,
        _ => value.GetRawText(),
    };

    private static string NumberText(JsonElement value)
    {
        if (value.TryGetInt64(out var whole))
        {
            return whole.ToString(CultureInfo.CurrentCulture);
        }
        return value.TryGetDouble(out var number) ? number.ToString(CultureInfo.CurrentCulture) : value.GetRawText();
    }

    /// <summary>
    /// Finds the last occurrence of a property: duplicate names resolve to it, as they did in IdentityModel.
    /// </summary>
    private static bool TryGetLast(JsonElement element, string name, out JsonElement value)
    {
        var found = false;
        value = default;
        foreach (var property in element.EnumerateObject())
        {
            if (property.NameEquals(name))
            {
                value = property.Value;
                found = true;
            }
        }
        return found;
    }
}