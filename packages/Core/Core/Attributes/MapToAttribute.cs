using System;

namespace Supabase.Core.Attributes
{
    /// <summary>
    /// Maps an enum field to the string the Supabase service uses for it. Read it with
    /// <see cref="Helpers.GetMappedToAttr(System.Enum)"/>.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public class MapToAttribute : Attribute
    {
        /// <summary>
        /// The string the field maps to, for example <c>magiclink</c>.
        /// </summary>
        public string Mapping { get; set; }

        /// <summary>
        /// An optional format string stored with the mapping, for example <c>O</c>, or null when none is given.
        /// Supabase.Core does not apply it; the code that reads the attribute decides how to use it.
        /// </summary>
        public string? Formatter { get; set; }

        /// <summary>
        /// Maps the field to <paramref name="mapping"/>, for example an enum value whose name differs from the
        /// string the service uses.
        /// </summary>
        /// <param name="mapping">The string the field maps to.</param>
        /// <param name="formatter">An optional format string stored in <see cref="Formatter"/>.</param>
        public MapToAttribute(string mapping, string? formatter = null)
        {
            this.Mapping = mapping;
            this.Formatter = formatter;
        }
    }
}
