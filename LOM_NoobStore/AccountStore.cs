using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace LOM_NoobStore
{
    // A local, optional user profile. Passwords are never stored: only a random
    // salt and a salted, iterated SHA-256 hash. Works on .NET Framework 4.5.1
    // (so no Rfc2898DeriveBytes-SHA256 dependency is needed).
    public class UserAccount
    {
        public string DisplayName { get; set; } = "";
        public string Email { get; set; } = "";
        public string PasswordSalt { get; set; } = "";
        public string PasswordHash { get; set; } = "";
        public string AvatarPath { get; set; } = "";
        public string CreatedUtc { get; set; } = "";
        public bool SignedIn { get; set; }

        public bool HasPassword => !string.IsNullOrEmpty(PasswordSalt) && !string.IsNullOrEmpty(PasswordHash);
    }

    internal static class AccountStore
    {
        // Iteration count for the salted SHA-256 hash. Higher = slower to brute-force.
        private const int Iterations = 120000;

        public static string DataDir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LOM_NoobStore");

        public static string FilePath => Path.Combine(DataDir, "account.ini");
        public static string AvatarDir => Path.Combine(DataDir, "avatars");

        public static UserAccount? Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return null;
                var a = new UserAccount();
                foreach (var raw in File.ReadAllLines(FilePath))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string val = line.Substring(eq + 1).Trim();
                    switch (key)
                    {
                        case "display_name": a.DisplayName = val; break;
                        case "email": a.Email = val; break;
                        case "password_salt": a.PasswordSalt = val; break;
                        case "password_hash": a.PasswordHash = val; break;
                        case "avatar_path": a.AvatarPath = val; break;
                        case "created_utc": a.CreatedUtc = val; break;
                        case "signed_in": a.SignedIn = val == "1" || string.Equals(val, "true", StringComparison.OrdinalIgnoreCase); break;
                    }
                }
                if (string.IsNullOrEmpty(a.Email) && string.IsNullOrEmpty(a.DisplayName) && !a.HasPassword)
                    return null;
                return a;
            }
            catch { return null; }
        }

        public static void Save(UserAccount a)
        {
            if (a == null) return;
            try
            {
                Directory.CreateDirectory(DataDir);
                if (string.IsNullOrEmpty(a.CreatedUtc))
                    a.CreatedUtc = DateTime.UtcNow.ToString("o");
                var lines = new[]
                {
                    "# LOM_Noob Store local account",
                    "# Password is stored as a salted, iterated SHA-256 hash (never plain text).",
                    "display_name=" + Clean(a.DisplayName),
                    "email=" + Clean(a.Email),
                    "password_salt=" + Clean(a.PasswordSalt),
                    "password_hash=" + Clean(a.PasswordHash),
                    "avatar_path=" + Clean(a.AvatarPath),
                    "created_utc=" + Clean(a.CreatedUtc),
                    "signed_in=" + (a.SignedIn ? "1" : "0")
                };
                File.WriteAllLines(FilePath, lines);
            }
            catch { /* ignore write failures */ }
        }

        public static void Delete()
        {
            try { if (File.Exists(FilePath)) File.Delete(FilePath); } catch { }
            ClearAvatar();
        }

        public static string NewSalt()
        {
            var bytes = new byte[16];
            using (var rng = RandomNumberGenerator.Create())
                rng.GetBytes(bytes);
            return Convert.ToBase64String(bytes);
        }

        // Salted, iterated SHA-256. The salt makes rainbow tables useless and the
        // iterations make each guess expensive.
        public static string HashPassword(string password, string salt)
        {
            byte[] data = Encoding.UTF8.GetBytes((salt ?? "") + ":" + (password ?? ""));
            using (var sha = SHA256.Create())
            {
                for (int i = 0; i < Iterations; i++)
                    data = sha.ComputeHash(data);
            }
            return Convert.ToBase64String(data);
        }

        public static bool VerifyPassword(UserAccount account, string password)
        {
            if (account == null || !account.HasPassword) return false;
            string hash = HashPassword(password ?? "", account.PasswordSalt);
            return FixedTimeEquals(hash, account.PasswordHash);
        }

        public static string ImportAvatar(string sourcePath)
        {
            try
            {
                Directory.CreateDirectory(AvatarDir);
                string ext = (Path.GetExtension(sourcePath) ?? "").ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" &&
                    ext != ".bmp" && ext != ".gif")
                    ext = ".png";

                // Remove old avatar files so switching pictures does not leak files.
                foreach (var f in Directory.GetFiles(AvatarDir, "avatar.*"))
                {
                    try { File.Delete(f); } catch { }
                }

                string dest = Path.Combine(AvatarDir, "avatar" + ext);
                File.Copy(sourcePath, dest, true);
                return dest;
            }
            catch { return ""; }
        }

        public static void ClearAvatar()
        {
            try
            {
                if (!Directory.Exists(AvatarDir)) return;
                foreach (var f in Directory.GetFiles(AvatarDir, "avatar.*"))
                {
                    try { File.Delete(f); } catch { }
                }
            }
            catch { }
        }

        private static bool FixedTimeEquals(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        private static string Clean(string? value)
            => (value ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
    }
}
