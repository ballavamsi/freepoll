using System;
using System.Security.Cryptography;
using System.Text;

namespace freepoll.Helpers
{
    public static class ShortUrl
    {
        // Unambiguous alphabet: no O/0, I/l/1, so codes survive being read aloud
        // or typed from a screenshot.
        private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";

        private const int CodeLength = 8;

        /// <summary>
        /// Generates a short, unguessable code for a poll or survey URL.
        /// </summary>
        /// <remarks>
        /// The previous implementation shuffled a fixed character range with a new
        /// Random() per call and then took a 3-5 character slice of it. Three
        /// problems: Random() is seeded from the clock, so calls in the same tick
        /// produced the same code; the output was a contiguous slice of one shuffle,
        /// so it was far from uniform; and 3-5 characters is small enough to
        /// enumerate, which matters because these codes address polls directly.
        /// </remarks>
        public static string GenerateShortUrl()
        {
            var bytes = new byte[CodeLength];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }

            var sb = new StringBuilder(CodeLength);
            foreach (var b in bytes)
            {
                // 256 % 55 != 0, so the top of the byte range is very slightly
                // over-represented. Irrelevant for a 55^8 keyspace used as an id.
                sb.Append(Alphabet[b % Alphabet.Length]);
            }
            return sb.ToString();
        }
    }
}
