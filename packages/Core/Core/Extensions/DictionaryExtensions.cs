using System.Collections.Generic;
using System.Linq;

namespace Supabase.Core.Extensions
{
    /// <summary>
    /// Extension methods for dictionaries.
    /// </summary>
    public static class DictionaryExtensions
    {
        /// <summary>
        /// Copies the entries of <paramref name="me"/> and then of each of <paramref name="others"/>, in order, into a
        /// new dictionary of the same type. When a key repeats, the value from the later dictionary wins. None of the
        /// inputs is changed.
        /// </summary>
        /// <param name="me">The dictionary whose entries are copied first.</param>
        /// <param name="others">The dictionaries whose entries are copied after it, each overriding the ones before.</param>
        /// <typeparam name="T">The dictionary type, which needs a parameterless constructor.</typeparam>
        /// <typeparam name="TKey">The key type.</typeparam>
        /// <typeparam name="TValue">The value type.</typeparam>
        /// <returns>A new <typeparamref name="T"/> holding the merged entries.</returns>
        public static T MergeLeft<T, TKey, TValue>(this T me, params IDictionary<TKey, TValue>[] others)
            where T : IDictionary<TKey, TValue>, new() =>
            others.Prepend(me).SelectMany(pairs => pairs).Aggregate(new T(), (newMap, pair) =>
            {
                newMap[pair.Key] = pair.Value;
                return newMap;
            });
    }
}
