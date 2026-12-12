using System;
using System.Security.Cryptography;

namespace freepoll.Common
{
    public static class Security
    {
        /// <summary>
        /// Creates an opaque, unguessable session token.
        /// </summary>
        /// <remarks>
        /// This replaces the previous AES helper, which derived the IV from the key
        /// (so it was constant across every call, making identical plaintext produce
        /// identical ciphertext), used a hardcoded salt with Rfc2898DeriveBytes at its
        /// SHA-1/1000-iteration default, applied CBC with no authentication tag, and
        /// carried an "isLocal" branch that returned a fixed user GUID.
        ///
        /// A session token has no reason to be reversible: it only needs to be
        /// unpredictable and unique, which 256 bits from a CSPRNG gives us. The
        /// token is a cache key, so nothing is derived from its contents.
        /// </remarks>
        public static string NewSessionToken()
        {
            var bytes = new byte[32];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }

            // URL-safe base64 so the value survives headers and query strings
            // without escaping (the old code had to patch " " back to "+").
            return Convert.ToBase64String(bytes)
                .Replace('+', '-')
                .Replace('/', '_')
                .TrimEnd('=');
        }
    }
}
