using System;
using System.Collections.Specialized;
using System.Web;

namespace Supabase.Storage.Extensions
{
	/// <summary>
	/// Translates <see cref="TransformOptions"/> into the query string of an image transformation URL.
	/// </summary>
	public static class TransformOptionsExtension
	{
        /// <summary>
        /// Transforms the options into a <see cref="NameValueCollection"/> to be used with a <see cref="UriBuilder"/>.
        /// </summary>
        /// <param name="transform">The image transformation to translate.</param>
        /// <returns>A query collection with the width and height when set, and the format, resize mode and quality.</returns>
        public static NameValueCollection ToQueryCollection(this TransformOptions transform)
        {
            var query = HttpUtility.ParseQueryString(string.Empty);

            if (transform.Width != null)
                query.Add("width", transform.Width.ToString());

            if (transform.Height != null)
                query.Add("height", transform.Height.ToString());

            if (transform.Format != null)
                query.Add("format", transform.Format);

            var mapResizeTo = Supabase.Core.Helpers.GetMappedToAttr(transform.Resize);
            query.Add("resize", mapResizeTo.Mapping);

            query.Add("quality", transform.Quality.ToString());

            return query;
        }
    }
}

