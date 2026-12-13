using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Nowcast
{
    sealed class AccountProfile
    {
        public string discord_id { get; set; }
        public string username { get; set; }
        public string avatar { get; set; }
        public string global_name { get; set; }
        public string banner { get; set; }
        public int? accent_color { get; set; }
        public DiscordCosmetics cosmetics { get; set; }
    }

    // A Nowcast session is protected by the current Windows user's DPAPI key.
    // Discord access tokens and the application's client secret stay on the Worker.
    sealed class AccountClient
    {
        internal const string Origin = "https://nowcast.e3x4i.cc";
        readonly HttpClient http;
        readonly string path;
        readonly Action<string> openBrowser;
        readonly JavaScriptSerializer json = new JavaScriptSerializer();
        string token;

        internal bool HasSession { get { return token != null || File.Exists(path); } }

        public AccountClient() : this(Hosts.Http, Path.Combine(Log.Folder, "account-session.bin"),
            delegate(string url) { Process.Start(url); }) { }

        internal AccountClient(HttpClient http, string path, Action<string> openBrowser)
        {
            this.http = http;
            this.path = path;
            this.openBrowser = openBrowser;
        }

        internal static string CreateVerifier()
        {
            var bytes = new byte[32];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            return Base64Url(bytes);
        }

        internal static string Challenge(string verifier)
        {
            using (var sha = SHA256.Create()) return Base64Url(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
        }

        static string Base64Url(byte[] bytes)
        {
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        internal static bool ValidLoginUrl(string value)
        {
            Uri url;
            return Uri.TryCreate(value, UriKind.Absolute, out url) && url.GetLeftPart(UriPartial.Authority) == Origin
                && url.AbsolutePath == "/auth/discord" && url.UserInfo == "" && url.Fragment == "";
        }

        public async Task<AccountProfile> Restore(CancellationToken cancel)
        {
            if (token == null && File.Exists(path))
            {
                try { token = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser)); }
                catch (CryptographicException) { File.Delete(path); return null; }
            }
            if (token == null) return null;
            return await Profile(token, cancel);
        }

        public async Task<AccountProfile> Login(CancellationToken cancel)
        {
            var verifier = CreateVerifier();
            var flow = await Post("/desktop/start", new { challenge = Challenge(verifier) }, cancel);
            var loginUrl = (string)flow["login_url"];
            if (!ValidLoginUrl(loginUrl)) throw new InvalidOperationException("Unexpected login address");
            cancel.ThrowIfCancellationRequested();
            openBrowser(loginUrl);
            using (var expiry = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            {
                expiry.CancelAfter(TimeSpan.FromMinutes(10));
                while (true)
                {
                    var result = await Post("/desktop/poll", new { flow_id = (string)flow["flow_id"],
                        poll_token = (string)flow["poll_token"], verifier }, expiry.Token);
                    object status;
                    if (result.TryGetValue("status", out status) && (string)status == "pending")
                    {
                        await Task.Delay(2000, expiry.Token);
                        continue;
                    }
                    var issued = (string)result["token"];
                    var profile = await Profile(issued, expiry.Token);
                    if (profile == null) throw new InvalidOperationException("Session expired");
                    cancel.ThrowIfCancellationRequested();
                    Save(issued);
                    token = issued;
                    return profile;
                }
            }
        }

        async Task<AccountProfile> Profile(string bearer, CancellationToken cancel)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, Origin + "/api/me"))
            {
                request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", bearer);
                using (var response = await http.SendAsync(request, cancel))
                {
                    if (response.StatusCode == HttpStatusCode.Unauthorized)
                    {
                        if (token == bearer) Forget();
                        return null;
                    }
                    response.EnsureSuccessStatusCode();
                    var profile = json.Deserialize<AccountProfile>(await response.Content.ReadAsStringAsync());
                    if (profile == null || string.IsNullOrEmpty(profile.discord_id) || string.IsNullOrEmpty(profile.username))
                        throw new InvalidOperationException("Invalid account response");
                    return profile;
                }
            }
        }

        async Task<Dictionary<string, object>> Post(string endpoint, object data, CancellationToken cancel)
        {
            using (var content = new StringContent(json.Serialize(data), Encoding.UTF8, "application/json"))
            using (var response = await http.PostAsync(Origin + endpoint, content, cancel))
            {
                response.EnsureSuccessStatusCode();
                return json.Deserialize<Dictionary<string, object>>(await response.Content.ReadAsStringAsync());
            }
        }

        public async Task Logout(CancellationToken cancel)
        {
            var previous = token;
            if (previous == null && File.Exists(path))
            {
                try { previous = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser)); }
                catch (CryptographicException) { }
            }
            Forget();
            if (previous == null) return;
            using (var request = new HttpRequestMessage(HttpMethod.Post, Origin + "/logout"))
            {
                request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", previous);
                using (var response = await http.SendAsync(request, cancel)) response.EnsureSuccessStatusCode();
            }
        }

        internal void Forget()
        {
            if (File.Exists(path)) File.Delete(path);
            token = null;
        }

        void Save(string value)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temporary = path + ".tmp";
            try
            {
                File.WriteAllBytes(temporary, ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser));
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
