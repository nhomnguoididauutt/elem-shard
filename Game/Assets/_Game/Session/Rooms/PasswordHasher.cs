using System.Security.Cryptography;
using System.Text;

namespace Arena.Session
{
    public static class PasswordHasher
    {
        public static string ComputeHash(string roomId, string passwordPlain)
        {
            if (string.IsNullOrEmpty(passwordPlain))
            {
                return string.Empty;
            }

            string material = $"{roomId}:{passwordPlain}";
            byte[] bytes = Encoding.UTF8.GetBytes(material);
            using var sha256 = SHA256.Create();
            byte[] digest = sha256.ComputeHash(bytes);

            var builder = new StringBuilder(digest.Length * 2);
            for (int i = 0; i < digest.Length; i++)
            {
                builder.Append(digest[i].ToString("x2"));
            }

            return builder.ToString();
        }

        public static bool FixedTimeEquals(string expectedHash, string providedHash)
        {
            byte[] a = Encoding.UTF8.GetBytes(expectedHash ?? string.Empty);
            byte[] b = Encoding.UTF8.GetBytes(providedHash ?? string.Empty);
            if (a.Length != b.Length)
            {
                return false;
            }

            int diff = 0;
            for (int i = 0; i < a.Length; i++)
            {
                diff |= a[i] ^ b[i];
            }

            return diff == 0;
        }
    }
}
