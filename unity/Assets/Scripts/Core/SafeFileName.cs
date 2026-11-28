// Campaign ids are free text from a file; they become part of a file name only through here.
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace KnowledgeEmpire.Core
{
    internal static class SafeFileName
    {
        private const int MaxIdLength = 64;

        /// <summary>
        /// prefix-id.json, keeping only lowercase letters, digits, '-' and '_'. Any other id, or a long one,
        /// gets a hash of the original appended, so two ids never share a file (also on case-insensitive
        /// disks, which is why uppercase counts as a change). No separators, no "..", no reserved device name.
        /// </summary>
        public static string For(string prefix, string id) => $"{prefix}-{SafeId(id)}.json";

        private static string SafeId(string id)
        {
            var kept = new string(id.Select(c => IsSafe(char.ToLowerInvariant(c)) ? char.ToLowerInvariant(c) : '_').ToArray());
            if (kept == id && id.Length <= MaxIdLength) return id;
            var shortened = kept.Length > MaxIdLength ? kept.Substring(0, MaxIdLength) : kept;
            return $"{shortened}-{Hash(id)}";
        }

        private static bool IsSafe(char c) => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_';

        private static string Hash(string id)
        {
            using var sha = SHA256.Create();
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(id));
            return string.Concat(bytes.Take(4).Select(b => b.ToString("x2")));
        }
    }
}
