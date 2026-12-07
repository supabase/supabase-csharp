using System;
using System.Diagnostics;
using System.Linq;
using System.Security.Cryptography;

namespace Supabase.Core.Http;

internal static class OriginatedTraceIds
{
    private const int TraceIdLength = 16;
    private const int SpanIdLength = 8;

    internal static ActivityTraceId NewTraceId()
    {
        Span<byte> bytes = stackalloc byte[TraceIdLength];
        FillWithSecureRandomBytes(bytes);
        return ActivityTraceId.CreateFromBytes(bytes);
    }

    internal static ActivitySpanId NewSpanId()
    {
        Span<byte> bytes = stackalloc byte[SpanIdLength];
        FillWithSecureRandomBytes(bytes);
        return ActivitySpanId.CreateFromBytes(bytes);
    }

    // Stryker disable all : an all-zero draw has a probability of 2^-64 or less, so no test can make the SDK draw again
    private static void FillWithSecureRandomBytes(Span<byte> bytes)
    {
        do RandomNumberGenerator.Fill(bytes); while (IsAllZeros(bytes));
    }

    private static bool IsAllZeros(ReadOnlySpan<byte> bytes) => bytes.ToArray().All(value => value == 0);
    // Stryker restore all
}
