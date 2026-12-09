using System;
namespace Supabase.Storage
{
    /// <summary>
    /// A signed upload URL, which lets anyone holding it upload a file to its path without other credentials.
    /// </summary>
    public class UploadSignedUrl
    {
        /// <summary>
        /// The full signed URL.
        /// </summary>
        public Uri SignedUrl { get; }

        /// <summary>
        /// The token that authorizes the upload.
        /// </summary>
        public string Token { get; }

        /// <summary>
        /// The file path within the bucket the URL uploads to.
        /// </summary>
        public string Key { get; }

        /// <summary>
        /// Wraps a signed upload URL. <see cref="Interfaces.IStorageFileApi{TFileObject}.CreateUploadSignedUrlAsync"/> creates one.
        /// </summary>
        /// <param name="signedUrl">The full signed URL.</param>
        /// <param name="token">The token that authorizes the upload.</param>
        /// <param name="key">The file path within the bucket the URL uploads to.</param>
        public UploadSignedUrl(Uri signedUrl, string token, string key)
        {
            SignedUrl = signedUrl;
            Token = token;
            Key = key;
        }
    }
}

