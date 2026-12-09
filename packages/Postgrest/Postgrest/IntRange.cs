using System;
using System.Runtime.CompilerServices;
using Supabase.Postgrest;

// https://github.com/dotnet/runtime/blob/419e949d258ecee4c40a460fb09c66d974229623/src/libraries/System.Private.CoreLib/src/System/Index.cs
// https://github.com/dotnet/runtime/blob/419e949d258ecee4c40a460fb09c66d974229623/src/libraries/System.Private.CoreLib/src/System/Range.cs
namespace Supabase.Postgrest
{
    /// <summary>
    /// A position counted from the start or from the end, used as a bound of an <see cref="IntRange"/>. An
    /// <see cref="int"/> converts to an index from the start.
    /// </summary>
    public class Index : IEquatable<Index>
    {
        private readonly int _value;

        /// <summary>Creates an index from a value, counted from the start or from the end.</summary>
        /// <param name="value">The index value, zero or positive.</param>
        /// <param name="fromEnd">Whether the value counts from the end.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is negative.</exception>
        /// <remarks>
        /// If the Index constructed from the end, index value 1 means pointing at the last element and index value 0 means pointing at beyond last element.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Index(int value, bool fromEnd = false)
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "value must be non-negative");
            }

            if (fromEnd)
                _value = ~value;
            else
                _value = value;
        }

        // The following private constructors mainly created for perf reason to avoid the checks
        private Index(int value)
        {
            _value = value;
        }

        /// <summary>An index pointing at the first element.</summary>
        public static Index Start => new Index(0);

        /// <summary>An index pointing just past the last element.</summary>
        public static Index End => new Index(~0);

        /// <summary>Creates an index counted from the start.</summary>
        /// <param name="value">The index value from the start, zero or positive.</param>
        /// <returns>The index.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is negative.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Index FromStart(int value)
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "value must be non-negative");
            }

            return new Index(value);
        }

        /// <summary>Creates an index counted from the end.</summary>
        /// <param name="value">The index value from the end, zero or positive.</param>
        /// <returns>The index.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is negative.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Index FromEnd(int value)
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "value must be non-negative");
            }

            return new Index(~value);
        }

        /// <summary>The index value, counted from the start or from the end as <see cref="IsFromEnd"/> says.</summary>
        public int Value
        {
            get
            {
                if (_value < 0)
                {
                    return ~_value;
                }
                else
                {
                    return _value;
                }
            }
        }

        /// <summary>Indicates whether the index is from the start or the end.</summary>
        public bool IsFromEnd => _value < 0;

        /// <summary>Computes the offset from the start in a collection of the given length.</summary>
        /// <param name="length">The length of the collection the index is used with, zero or positive.</param>
        /// <returns>The offset from the start.</returns>
        /// <remarks>
        /// For performance reason, we don't validate the input length parameter and the returned offset value against negative values.
        /// we don't validate either the returned offset is greater than the input length.
        /// It is expected Index will be used with collections which always have non negative length/count. If the returned offset is negative and
        /// then used to index a collection will get out of range exception which will be same affect as the validation.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetOffset(int length)
        {
            var offset = _value;
            if (IsFromEnd)
            {
                // offset = length - (~value)
                // offset = length + (~(~value) + 1)
                // offset = length + value + 1

                offset += length + 1;
            }
            return offset;
        }

        /// <summary>Indicates whether this index equals another object.</summary>
        /// <param name="value">An object to compare with this index.</param>
        /// <returns>True when <paramref name="value"/> is an index with the same value and direction.</returns>
        public override bool Equals(object? value) => value is Index index && _value == index._value;

        /// <summary>Indicates whether this index equals another index.</summary>
        /// <param name="other">An index to compare with this one.</param>
        /// <returns>True when both have the same value and direction.</returns>
        public bool Equals(Index other) => _value == other._value;

        /// <summary>Returns the hash code for this instance.</summary>
        /// <returns>The hash code.</returns>
        public override int GetHashCode() => _value;

        /// <summary>Converts an integer to an index counted from the start.</summary>
        /// <param name="value">The index value from the start, zero or positive.</param>
        /// <returns>The index.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is negative.</exception>
        public static implicit operator Index(int value) => FromStart(value);

        /// <summary>Returns the index as text, prefixed with <c>^</c> when it counts from the end.</summary>
        /// <returns>The text, such as <c>3</c> or <c>^1</c>.</returns>
        public override string ToString()
        {
            if (IsFromEnd)
                return "^" + ((uint)Value).ToString();

            return ((uint)Value).ToString();
        }
    }

    /// <summary>
    /// A range of integers that includes both bounds, the value of a Postgres <c>int4range</c> column
    /// and the criterion of the range operators. It is written to Postgres as <c>[start,end]</c>.
    /// </summary>
    /// <example>
    /// <code><![CDATA[
    /// var reservations = await client.Table<Reservation>()
    ///     .Filter("seats", Operator.Overlap, new IntRange(1, 4))
    ///     .Get();
    /// ]]></code>
    /// </example>
    public class IntRange : IEquatable<IntRange>
    {
        /// <summary>The start of the range, included.</summary>
        public Index Start { get; }

        /// <summary>The end of the range, included when the range is sent to or read from Postgres.</summary>
        public Index End { get; }

        /// <summary>Creates a range between two bounds.</summary>
        /// <param name="start">The start of the range, included.</param>
        /// <param name="end">The end of the range, included when the range is sent to Postgres.</param>
        public IntRange(Index start, Index end)
        {
            Start = start;
            End = end;
        }

        /// <summary>Indicates whether this range equals another object.</summary>
        /// <param name="value">An object to compare with this range.</param>
        /// <returns>True when <paramref name="value"/> is a range with the same bounds.</returns>
        public override bool Equals(object? value) =>
            value is IntRange r &&
            r.Start.Equals(Start) &&
            r.End.Equals(End);

        /// <summary>Indicates whether this range equals another range.</summary>
        /// <param name="other">A range to compare with this one.</param>
        /// <returns>True when both have the same bounds.</returns>
        public bool Equals(IntRange other) => other.Start.Equals(Start) && other.End.Equals(End);

        /// <summary>Returns the hash code for this instance.</summary>
        /// <returns>The hash code.</returns>
        public override int GetHashCode()
        {
            return Start.GetHashCode() * 31 + End.GetHashCode();
        }

        /// <summary>Returns the range as text, in C# range syntax.</summary>
        /// <returns>The text, such as <c>1..4</c>.</returns>
        public override string ToString()
        {
            return Start + ".." + End;
        }

        /// <summary>Creates a range from <paramref name="start"/> to <see cref="Index.End"/>.</summary>
        /// <param name="start">The start of the range.</param>
        /// <returns>The range.</returns>
        public static IntRange StartAt(Index start) => new IntRange(start, Index.End);

        /// <summary>Creates a range from <see cref="Index.Start"/> to <paramref name="end"/>.</summary>
        /// <param name="end">The end of the range.</param>
        /// <returns>The range.</returns>
        public static IntRange EndAt(Index end) => new IntRange(Index.Start, end);

        /// <summary>A range from <see cref="Index.Start"/> to <see cref="Index.End"/>.</summary>
        public static IntRange All => new IntRange(Index.Start, Index.End);

        /// <summary>Computes the start offset and the length of the range in a collection of the given length, with the end excluded.</summary>
        /// <param name="length">The length of the collection the range is used with, zero or positive.</param>
        /// <returns>The offset of the start, and the number of elements up to the end.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The range does not fit in <paramref name="length"/>.</exception>
        /// <remarks>
        /// For performance reason, we don't validate the input length parameter against negative values.
        /// It is expected Range will be used with collections which always have non negative length/count.
        /// We validate the range is inside the length scope though.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public (int Offset, int Length) GetOffsetAndLength(int length)
        {
            int start;
            var startIndex = Start;
            if (startIndex.IsFromEnd)
                start = length - startIndex.Value;
            else
                start = startIndex.Value;

            int end;
            var endIndex = End;
            if (endIndex.IsFromEnd)
                end = length - endIndex.Value;
            else
                end = endIndex.Value;

            if ((uint)end > (uint)length || (uint)start > (uint)end)
            {
                throw new ArgumentOutOfRangeException(nameof(length));
            }

            return (start, end - start);
        }
    }
}

namespace System.Runtime.CompilerServices
{
    internal static class RuntimeHelpers
    {
        /// <summary>
        /// Slices the specified array using the specified range.
        /// </summary>
        public static T[] GetSubArray<T>(T[] array, IntRange range)
        {
            if (array == null)
            {
                throw new ArgumentNullException(nameof(array));
            }

            (int offset, int length) = range.GetOffsetAndLength(array.Length);

            if (default(T) != null || typeof(T[]) == array.GetType())
            {
                // We know the type of the array to be exactly T[].

                if (length == 0)
                {
                    return Array.Empty<T>();
                }

                var dest = new T[length];
                Array.Copy(array, offset, dest, 0, length);
                return dest;
            }
            else
            {
                // The array is actually a U[] where U:T.
                var dest = (T[])Array.CreateInstance(array.GetType().GetElementType(), length);
                Array.Copy(array, offset, dest, 0, length);
                return dest;
            }
        }
    }
}
