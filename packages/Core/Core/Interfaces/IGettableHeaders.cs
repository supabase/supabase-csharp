using System;
using System.Collections.Generic;

namespace Supabase.Core.Interfaces
{
    /// <summary>
    /// A client whose request headers are supplied from outside, on every request.
    /// </summary>
    public interface IGettableHeaders
    {
        /// <summary>
        /// Returns the headers to add to each request, or null when none are added.
        /// </summary>
        Func<Dictionary<string, string>>? GetHeaders { get; set; }
    }
}
