using System;
using System.Text.Json.Serialization;

namespace Supabase.Postgrest.WriteServerTime;

/// <summary>
/// The value of a date or time column in a row to insert or update: either a <typeparamref name="T"/> from the client,
/// sent the way the column's values are, or <see cref="ServerTime.Now"/>, sent as <c>"now"</c>. Both convert to it
/// implicitly, and no other string does.
/// </summary>
/// <typeparam name="T">The type of the column's values, such as <see cref="DateTime"/> or <see cref="DateTimeOffset"/>.</typeparam>
[JsonConverter(typeof(ServerTimeOrConverter))]
public readonly struct ServerTimeOr<T> : IEquatable<ServerTimeOr<T>> where T : struct
{
    private ServerTimeOr(T value, bool isServerTime)
    {
        this.Value = value;
        this.IsServerTime = isServerTime;
    }

    internal T Value { get; }

    internal bool IsServerTime { get; }

    internal static JsonConverter Converter { get; } = new ServerTimeOrConverter<T>();

    /// <summary>A time from the client.</summary>
    /// <param name="value">The time.</param>
    /// <returns>A value holding <paramref name="value"/>.</returns>
    public static implicit operator ServerTimeOr<T>(T value) => new(value, false);

    /// <summary>The database server's current time.</summary>
    /// <param name="serverTime"><see cref="ServerTime.Now"/>.</param>
    /// <returns>A value standing for the server's time.</returns>
    public static implicit operator ServerTimeOr<T>(ServerTime serverTime) => new(default, true);

    /// <summary>Whether both are the server's time, or both the same time from the client.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns>True when they are equal.</returns>
    public static bool operator ==(ServerTimeOr<T> left, ServerTimeOr<T> right) => left.Equals(right);

    /// <summary>Whether one is the server's time and the other not, or both are different times from the client.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns>True when they differ.</returns>
    public static bool operator !=(ServerTimeOr<T> left, ServerTimeOr<T> right) => !left.Equals(right);

    /// <inheritdoc />
    public bool Equals(ServerTimeOr<T> other) =>
        this.IsServerTime == other.IsServerTime && this.Value.Equals(other.Value);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is ServerTimeOr<T> other && this.Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(this.IsServerTime, this.Value);

    /// <summary>Returns the value as text.</summary>
    /// <returns><c>now</c> for the server's time, or the client's time as text.</returns>
    public override string ToString() => this.IsServerTime ? ServerTimeOrConverter.Now : this.Value.ToString();
}
