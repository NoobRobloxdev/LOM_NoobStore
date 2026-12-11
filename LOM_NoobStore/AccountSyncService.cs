using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace LOM_NoobStore
{
    // Settings used for the optional server account sync. Only the salted password
    // hash is ever sent; the plain-text password never leaves this computer.
    public class AccountSyncOptions
    {
        public bool Enabled { get; set; }
        public string BaseUrl { get; set; } = "";
        public string Token { get; set; } = "";
        public bool AutoUpload { get; set; } = true;
        public bool RequireHttps { get; set; } = true;
        public int TimeoutSeconds { get; set; } = 30;
    }

    internal static class AccountSyncService
    {
        private const int MaxAvatarBytes = 512 * 1024;
        private const string StoreVersion = "2.7";

        static AccountSyncService()
        {
#if NET451
            // .NET Framework 4.5.1 does not enable TLS 1.2 by default. Most modern
            // HTTPS servers require it, so opt in explicitly.
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; }
            catch { /* keep the platform default */ }
#endif
        }

        // The server uses this as the account file name: SHA-256(lower-case email).
        public static string AccountId(string email)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes((email ?? "").Trim().ToLowerInvariant()));
                var sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        public static void Validate(AccountSyncOptions options)
        {
            if (options == null)
                throw new InvalidOperationException("Account sync is not configured.");

            string url = (options.BaseUrl ?? "").Trim().TrimEnd('/');
            if (url.Length == 0)
                throw new InvalidOperationException("Set an account server URL first (or enable Server mode).");

            Uri? uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri) ||
                uri == null ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                throw new InvalidOperationException(
                    "The account server URL must start with http:// or https://.");

            if (options.RequireHttps && uri.Scheme == Uri.UriSchemeHttp && !IsPrivateHost(uri.Host))
                throw new InvalidOperationException(
                    "Require HTTPS is on. Use an https:// URL, or turn off \"Require HTTPS for remote servers\" for a trusted LAN server.");
        }

        public static async Task<string> TestAsync(AccountSyncOptions options, CancellationToken token)
        {
            Validate(options);
            string url = options.BaseUrl.Trim().TrimEnd('/') + "/accounts/";

            using (var client = CreateClient(options))
            using (var request = new HttpRequestMessage(HttpMethod.Get, url))
            {
                AddToken(request, options);
                using (var response = await client.SendAsync(request, token))
                {
                    if (response.StatusCode == HttpStatusCode.NotFound)
                        return "Reached the server, but it has no account API. Uploads need lom_server.py.";
                    if (response.StatusCode == HttpStatusCode.Forbidden)
                        throw new InvalidOperationException("The server rejected the sync token.");
                    if (!response.IsSuccessStatusCode)
                        throw new InvalidOperationException(
                            "The account server returned " + (int)response.StatusCode + " " + response.ReasonPhrase + ".");

                    string body = await response.Content.ReadAsStringAsync();
                    int count = CountAccounts(body);
                    return count >= 0
                        ? "Account sync ready - " + count + " account(s) stored on the server."
                        : "Account sync server reached.";
                }
            }
        }

        public static async Task UploadAsync(AccountSyncOptions options, UserAccount account,
                                             string previousPasswordHash, CancellationToken token)
        {
            Validate(options);
            if (account == null)
                throw new InvalidOperationException("Create or sign in to a local account first.");
            if (string.IsNullOrWhiteSpace(account.Email))
                throw new InvalidOperationException("The account needs an email address before it can be uploaded.");
            if (!account.HasPassword)
                throw new InvalidOperationException("The account has no password hash to upload.");

            string id = AccountId(account.Email);
            string url = options.BaseUrl.Trim().TrimEnd('/') + "/accounts/" + id + ".json";
            string json = BuildJson(account, previousPasswordHash);

            using (var client = CreateClient(options))
            using (var request = new HttpRequestMessage(HttpMethod.Put, url))
            {
                request.Content = new StringContent(json, Encoding.UTF8, "application/json");
                AddToken(request, options);

                using (var response = await client.SendAsync(request, token))
                {
                    if (response.IsSuccessStatusCode) return;

                    string detail = await SafeBody(response);
                    if (response.StatusCode == HttpStatusCode.Conflict)
                        throw new InvalidOperationException(
                            "The server already has a different password for this account. Restore it from the server, or change the local password to match. " + detail);
                    if (response.StatusCode == HttpStatusCode.Forbidden)
                        throw new InvalidOperationException(
                            "The server rejected the sync token. Check the token in Settings. " + detail);
                    if (response.StatusCode == HttpStatusCode.NotFound ||
                        response.StatusCode == HttpStatusCode.MethodNotAllowed)
                        throw new InvalidOperationException(
                            "This server does not accept account uploads. Run lom_server.py instead of a plain static file server. " + detail);
                    if (response.StatusCode == HttpStatusCode.RequestEntityTooLarge)
                        throw new InvalidOperationException(
                            "The account record is too large. Choose a smaller profile picture. " + detail);

                    throw new InvalidOperationException(
                        "The account server returned " + (int)response.StatusCode + " " + response.ReasonPhrase + ". " + detail);
                }
            }
        }

        public static async Task<UserAccount> DownloadAsync(AccountSyncOptions options, string email,
                                                            CancellationToken token)
        {
            Validate(options);
            email = (email ?? "").Trim();
            if (email.Length == 0)
                throw new InvalidOperationException("Enter the email address of the account to restore.");

            string id = AccountId(email);
            string url = options.BaseUrl.Trim().TrimEnd('/') + "/accounts/" + id + ".json";

            using (var client = CreateClient(options))
            using (var request = new HttpRequestMessage(HttpMethod.Get, url))
            {
                AddToken(request, options);
                using (var response = await client.SendAsync(request, token))
                {
                    if (response.StatusCode == HttpStatusCode.NotFound)
                        throw new InvalidOperationException(
                            "No account was found on the server for " + email + ".");
                    if (response.StatusCode == HttpStatusCode.Forbidden)
                        throw new InvalidOperationException("The server rejected the sync token.");
                    if (!response.IsSuccessStatusCode)
                        throw new InvalidOperationException(
                            "The account server returned " + (int)response.StatusCode + " " + response.ReasonPhrase + ".");

                    string json = await response.Content.ReadAsStringAsync();
                    return ParseAccount(json);
                }
            }
        }

        // ---------- JSON ----------

        private static string BuildJson(UserAccount account, string previousPasswordHash)
        {
            string avatarName, avatarBase64;
            ReadAvatar(account, out avatarName, out avatarBase64);

            var fields = new List<KeyValuePair<string, string>>
            {
                Pair("schema", "1"),
                Pair("display_name", account.DisplayName ?? ""),
                Pair("email", (account.Email ?? "").Trim()),
                Pair("password_salt", account.PasswordSalt ?? ""),
                Pair("password_hash", account.PasswordHash ?? ""),
                Pair("previous_password_hash", previousPasswordHash ?? ""),
                Pair("created_utc", account.CreatedUtc ?? ""),
                Pair("store_version", StoreVersion),
                Pair("avatar_name", avatarName),
                Pair("avatar_base64", avatarBase64)
            };

            var sb = new StringBuilder();
            sb.Append('{');
            for (int i = 0; i < fields.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Quote(fields[i].Key)).Append(':').Append(Quote(fields[i].Value));
            }
            sb.Append('}');
            return sb.ToString();
        }

        private static UserAccount ParseAccount(string json)
        {
            var root = JsonLite.Parse(json) as Dictionary<string, object?>;
            if (root == null)
                throw new FormatException("The server account record is not valid JSON.");

            string email = JsonLite.Str(root, "email") ?? "";
            string salt = JsonLite.Str(root, "password_salt") ?? "";
            string hash = JsonLite.Str(root, "password_hash") ?? "";
            if (string.IsNullOrWhiteSpace(email))
                throw new InvalidOperationException("The server record has no email address.");
            if (string.IsNullOrWhiteSpace(salt) || string.IsNullOrWhiteSpace(hash))
                throw new InvalidOperationException("The server record has no password hash.");

            var account = new UserAccount
            {
                DisplayName = JsonLite.Str(root, "display_name") ?? "",
                Email = email,
                PasswordSalt = salt,
                PasswordHash = hash,
                CreatedUtc = JsonLite.Str(root, "created_utc") ?? "",
                SignedIn = false,
                AvatarPath = ""
            };

            string avatarName = JsonLite.Str(root, "avatar_name") ?? "";
            string avatarBase64 = JsonLite.Str(root, "avatar_base64") ?? "";
            if (!string.IsNullOrWhiteSpace(avatarBase64))
                SaveAvatar(account, avatarName, avatarBase64);

            return account;
        }

        private static void SaveAvatar(UserAccount account, string avatarName, string avatarBase64)
        {
            try
            {
                byte[] bytes = Convert.FromBase64String(avatarBase64);
                if (bytes.Length == 0 || bytes.Length > MaxAvatarBytes) return;

                Directory.CreateDirectory(AccountStore.AvatarDir);
                string ext = (Path.GetExtension(avatarName) ?? "").ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" &&
                    ext != ".bmp" && ext != ".gif")
                    ext = ".png";

                foreach (string old in Directory.GetFiles(AccountStore.AvatarDir, "avatar.*"))
                {
                    try { File.Delete(old); } catch { }
                }

                string dest = Path.Combine(AccountStore.AvatarDir, "avatar" + ext);
                File.WriteAllBytes(dest, bytes);
                account.AvatarPath = dest;
            }
            catch { /* a bad avatar must not block the account restore */ }
        }

        private static void ReadAvatar(UserAccount account, out string name, out string base64)
        {
            name = "";
            base64 = "";
            try
            {
                string path = account.AvatarPath ?? "";
                if (path.Length == 0 || !File.Exists(path)) return;

                var info = new FileInfo(path);
                if (info.Length <= 0 || info.Length > MaxAvatarBytes) return;

                name = Path.GetFileName(path);
                base64 = Convert.ToBase64String(File.ReadAllBytes(path));
            }
            catch { /* sync without the avatar if it cannot be read */ }
        }

        private static KeyValuePair<string, string> Pair(string key, string value)
            => new KeyValuePair<string, string>(key, value ?? "");

        private static string Quote(string value)
        {
            var sb = new StringBuilder();
            sb.Append('"');
            foreach (char c in value ?? "")
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        // ---------- Helpers ----------

        private static HttpClient CreateClient(AccountSyncOptions options)
        {
            return new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(Math.Max(5, options.TimeoutSeconds))
            };
        }

        private static void AddToken(HttpRequestMessage request, AccountSyncOptions options)
        {
            if (!string.IsNullOrWhiteSpace(options.Token))
                request.Headers.Add("X-Store-Token", options.Token.Trim());
        }

        private static async Task<string> SafeBody(HttpResponseMessage response)
        {
            try
            {
                string body = await response.Content.ReadAsStringAsync();
                body = (body ?? "").Trim();
                if (body.Length > 300) body = body.Substring(0, 300);
                return body;
            }
            catch { return ""; }
        }

        private static int CountAccounts(string json)
        {
            try
            {
                var root = JsonLite.Parse(json) as Dictionary<string, object?>;
                if (root == null) return -1;
                if (!root.TryGetValue("accounts", out object? value)) return -1;
                if (value is long l) return (int)l;
                if (value is double d) return (int)d;
                return -1;
            }
            catch { return -1; }
        }

        private static bool IsPrivateHost(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) return false;
            if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase)) return true;

            IPAddress? ip;
            if (!IPAddress.TryParse(host, out ip) || ip == null) return false;
            if (IPAddress.IsLoopback(ip)) return true;

            byte[] bytes = ip.GetAddressBytes();
            if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && bytes.Length == 4)
            {
                if (bytes[0] == 10) return true;
                if (bytes[0] == 192 && bytes[1] == 168) return true;
                if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) return true;
                if (bytes[0] == 169 && bytes[1] == 254) return true;
            }
            if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
            {
                if (ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal) return true;
                if (bytes.Length > 0 && (bytes[0] & 0xFE) == 0xFC) return true; // fc00::/7
            }
            return false;
        }
    }
}
