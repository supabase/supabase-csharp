using Supabase.Core.Attributes;
using System;
using System.Linq;

namespace Supabase.Core
{
    /// <summary>
    /// Reflection shortcuts for reading property values and attributes from objects, types and enum values.
    /// </summary>
    public static class Helpers
    {
        /// <summary>
        /// Reads the value of a public instance property by name.
        /// </summary>
        /// <param name="obj">The object to read the property from.</param>
        /// <param name="propName">The name of the property.</param>
        /// <typeparam name="T">The type to cast the value to.</typeparam>
        /// <returns>The property's current value, cast to <typeparamref name="T"/>.</returns>
        public static T GetPropertyValue<T>(object obj, string propName) => (T)obj.GetType().GetProperty(propName).GetValue(obj, null);

        /// <summary>
        /// Reads an attribute applied to the runtime type of an object, including one inherited from a base type.
        /// </summary>
        /// <param name="obj">The object whose type is inspected.</param>
        /// <typeparam name="T">The attribute type.</typeparam>
        /// <returns>The attribute, or null when the type has none.</returns>
        public static T GetCustomAttribute<T>(object obj) where T : Attribute => (T)Attribute.GetCustomAttribute(obj.GetType(), typeof(T));

        /// <summary>
        /// Reads an attribute applied to a type, including one inherited from a base type.
        /// </summary>
        /// <param name="type">The type to inspect.</param>
        /// <typeparam name="T">The attribute type.</typeparam>
        /// <returns>The attribute, or null when the type has none.</returns>
        public static T GetCustomAttribute<T>(Type type) where T : Attribute => (T)Attribute.GetCustomAttribute(type, typeof(T));

        /// <summary>
        /// Reads the <see cref="MapToAttribute"/> applied to an enum value's field.
        /// </summary>
        /// <param name="obj">The enum value.</param>
        /// <returns>The attribute, or null when the field has none.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="obj"/> is not a named value of its enum type.</exception>
        public static MapToAttribute GetMappedToAttr(Enum obj)
        {
            var type = obj.GetType();
            var name = Enum.GetName(type, obj);
            return type.GetField(name).GetCustomAttributes(false).OfType<MapToAttribute>().SingleOrDefault();
        }
    }
}
