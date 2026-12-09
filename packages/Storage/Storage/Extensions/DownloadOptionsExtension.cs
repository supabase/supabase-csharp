using System.Collections.Specialized;
using System.Web;

namespace Supabase.Storage.Extensions
{
    /// <summary>
    /// Translates <see cref="DownloadOptions"/> into the query string of a download URL.
    /// </summary>
    public static class DownloadOptionsExtension
    {
        /// <summary>
        /// Transforms the options into a <see cref="NameValueCollection"/> to be used with a <see cref="System.UriBuilder"/>.
        /// </summary>
        /// <param name="download">The download options to translate.</param>
        /// <returns>A query collection with <c>download</c> and <c>cacheNonce</c> when they are set, empty when neither is.</returns>
        public static NameValueCollection ToQueryCollection(this DownloadOptions download)
        {
            var query = HttpUtility.ParseQueryString(string.Empty);

            if (download.FileName != null)
            {
                query.Add("download", string.IsNullOrEmpty(download.FileName) ? "true" : download.FileName);
            }
            
            
            if (download.CacheNonce != null)
            {
                query.Add("cacheNonce", download.CacheNonce);
            }

            return query;
        }
    }
}