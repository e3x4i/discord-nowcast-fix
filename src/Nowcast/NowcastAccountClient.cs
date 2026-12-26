using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Nowcast
{
	internal sealed class NowcastAccountClient
	{
        internal sealed class CatalogUnavailableException : IOException {
            internal CatalogUnavailableException() : base("Каталог временно недоступен.") {}
        }
		internal const string Site = AccountClient.Origin;

		private static readonly HttpClient Http = new HttpClient(new HttpClientHandler
		{
			AllowAutoRedirect = false
		})
		{
			Timeout = TimeSpan.FromSeconds(12.0),
			MaxResponseContentBufferSize = 2100000L
		};

		private static readonly Regex Code = new Regex("^[A-Za-z0-9_-]{43}$");

		private string access;

		private string refresh;

		private readonly AccountSessionStore sessionStore;

		private readonly HttpClient transport;

		private readonly SemaphoreSlim profileGate = new SemaphoreSlim(1, 1);

		internal bool HasSession { get { return own.HasSession; } }
        private readonly AccountClient own;
        private Action<string> openLogin;

		internal NowcastAccountClient()
			: this(Http, Program.Offline ? null : AccountSessionStore.DefaultPath)
		{
		}

		internal NowcastAccountClient(HttpClient transport, string sessionPath)
        {
            this.transport = transport;
            own = new AccountClient(transport, sessionPath == null
                ? Path.Combine(Log.Folder, "offline-account-session.bin")
                : Path.Combine(Path.GetDirectoryName(sessionPath), "fix-account-session.bin"),
                delegate(string url) { if (openLogin != null) openLogin(url); });
        }

		internal void ForgetSession() { own.Forget(); }

		internal Task<bool> HasSignupProvider(CancellationToken cancellation)
        { cancellation.ThrowIfCancellationRequested(); return Task.FromResult(true); }

		internal async Task<Dictionary<string, object>> SignIn(Action<string> open, CancellationToken cancellation)
        {
            openLogin = open;
            try { return NativeProfile(await own.Login(cancellation)); }
            finally { openLogin = null; }
        }
        private static Dictionary<string, object> NativeProfile(AccountProfile profile)
        {
            if (profile == null) throw new UnauthorizedAccessException("РЎРµСЃСЃРёСЏ РёСЃС‚РµРєР»Р°.");
            var avatar = DiscordImage("avatars", profile.discord_id, profile.avatar, 256);
            var banner = DiscordImage("banners", profile.discord_id, profile.banner, 1024);
            var name = string.IsNullOrWhiteSpace(profile.global_name) ? profile.username : profile.global_name;
            var accent = profile.accent_color.HasValue ? "#" + profile.accent_color.Value.ToString("X6") : "";
            return new Dictionary<string, object> {
                {"id", profile.discord_id}, {"display_name", name},
                {"cosmetics", profile.cosmetics ?? new DiscordCosmetics()},
                {"username", profile.username}, {"avatar_url", avatar},
                {"avatar", avatar}, {"banner", banner}, {"accent", accent}, {"plan", "free"}, {"role", "user"},
                {"identities", new string[] {"discord"}},
                {"discord_profile", new Dictionary<string, object> {
                    {"id", profile.discord_id}, {"name", name},
                    {"username", profile.username}, {"avatar", avatar}, {"banner", banner}, {"accent", accent}}}
            };
        }
        internal static string DiscordImage(string kind, string id, string image, int size)
        {
            if (string.IsNullOrEmpty(image) || !Regex.IsMatch(image, "^(a_)?[a-f0-9]{32}$") || !Regex.IsMatch(id ?? "", "^[0-9]{15,22}$")) return "";
            return "https://cdn.discordapp.com/" + kind + "/" + id + "/" + image + (image.StartsWith("a_") ? ".gif" : ".png") + "?size=" + size;
        }

		internal async Task<Dictionary<string, object>> Profile(CancellationToken cancellation)
        { return NativeProfile(await own.Restore(cancellation)); }

		internal Task<string> Link(string provider, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            if (provider != "discord") throw new IOException("РќР°С€ СЃРµСЂРІРµСЂ РїРѕРґРґРµСЂР¶РёРІР°РµС‚ РІС…РѕРґ С‡РµСЂРµР· Discord.");
            return Task.FromResult(Site);
        }

		internal Task<Dictionary<string, object>> ImportDiscord(CancellationToken cancellation)
        { return Profile(cancellation); }

		internal static bool Includes(Dictionary<string, object> data, string field, string expected)
		{
			object value;
			if (data == null || !data.TryGetValue(field, out value))
			{
				return false;
			}
			IEnumerable enumerable = value as IEnumerable;
			if (enumerable == null)
			{
				return false;
			}
			foreach (object item in enumerable)
			{
				if (object.Equals(item, expected))
				{
					return true;
				}
			}
			return false;
		}

		internal static Discord.UserProfile LinkedDiscord(Dictionary<string, object> data)
		{
			object value;
			if (data == null || !data.TryGetValue("discord_profile", out value))
			{
				return null;
			}
			Dictionary<string, object> data2 = value as Dictionary<string, object>;
			string text = Value(data2, "id");
			if (!Regex.IsMatch(text, "\\A[0-9]{16,21}\\z"))
			{
				return null;
			}
			string text2 = Value(data2, "accent");
			int result;
			int? accentColor = ((Regex.IsMatch(text2, "\\A#[0-9a-fA-F]{6}\\z") && int.TryParse(text2.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out result)) ? new int?(result) : ((int?)null));
			return new Discord.UserProfile(Value(data2, "name"), Value(data2, "avatar"), Value(data2, "username"), text, Value(data2, "banner"), accentColor);
		}

		internal async Task<Dictionary<string, object>> MarketCatalog(bool includeMine, CancellationToken cancellation, int page = 1, string kind = "", string query = "")
		{
			string path = "/marketplace?page=" + Math.Max(1, page) + "&page_size=12&exact=1";
			if (kind.Length > 0)
			{
				path = path + "&kind=" + Uri.EscapeDataString(kind);
			}
			if (query.Length > 0)
			{
				path = path + "&q=" + Uri.EscapeDataString(query);
			}
			return await Request(HttpMethod.Get, path, null, false, cancellation);
		}

		internal Task<Dictionary<string, object>> Author(string id, int page, CancellationToken token)
		{
			Guid result;
			if (!Guid.TryParseExact(id, "D", out result))
			{
				throw new ArgumentException("Недействительный ID автора.");
			}
			return Request(HttpMethod.Get, "/authors/" + result.ToString("D") + "?page=" + Math.Max(1, page) + "&page_size=20", null, false, token);
		}

		internal async Task<Dictionary<string, object>> UpdateProfile(Dictionary<string, object> fields, CancellationToken token)
		{
			await Profile(token);
			return await Request(new HttpMethod("PATCH"), "/me", fields, true, token);
		}

		internal Task<Dictionary<string, object>> UpdatePhoto(string slot, string base64, CancellationToken token)
		{
			if (slot != "avatar" && slot != "banner")
			{
				throw new ArgumentException("Недействительный тип изображения.");
			}
			return Request((base64 == null) ? HttpMethod.Delete : HttpMethod.Put, "/me/media/" + slot, (base64 == null) ? null : new ByteArrayContent(Convert.FromBase64String(base64)), true, token);
		}

		internal async Task ModerateOrReport(string listingId, bool remove, string reason, CancellationToken token)
		{
			Guid id;
			if (!Guid.TryParseExact(listingId, "D", out id))
			{
				throw new ArgumentException("Недействительный набор.");
			}
			await Profile(token);
			object value = (remove ? ((object)new
			{
				note = reason
			}) : ((object)new { reason }));
			await Request(HttpMethod.Post, "/marketplace/" + id.ToString("D") + (remove ? "/remove" : "/report"), value, true, token);
		}

		internal async Task<Dictionary<string, object>> ApplyMarketSet(string id, CancellationToken cancellation)
		{
			Guid listing;
			if (!Guid.TryParseExact(id, "D", out listing))
			{
				throw new ArgumentException("Недействительный набор.");
			}
			await Profile(cancellation);
			return await Request(HttpMethod.Post, "/marketplace/" + listing.ToString("D") + "/apply", new { }, true, cancellation);
		}

		internal async Task SubmitMarketSet(string title, string description, string accent, byte[] avatar, byte[] banner, string kind, Preset preset, CancellationToken cancellation)
		{
			await Profile(cancellation);
			using (MultipartFormDataContent content = new MultipartFormDataContent())
			{
				content.Add(new StringContent(title, Encoding.UTF8), "title");
				content.Add(new StringContent(description, Encoding.UTF8), "description");
				content.Add(new StringContent(accent, Encoding.UTF8), "accent");
				content.Add(new StringContent(kind), "kind");
				if (preset != null)
				{
					JavaScriptSerializer javaScriptSerializer = new JavaScriptSerializer
					{
						MaxJsonLength = 4000000
					};
					Dictionary<string, object> dictionary = javaScriptSerializer.Deserialize<Dictionary<string, object>>(javaScriptSerializer.Serialize(preset));
					dictionary.Remove("Id");
					dictionary.Remove("Picture");
					content.Add(new StringContent(javaScriptSerializer.Serialize(dictionary), Encoding.UTF8), "preset");
					if (preset.Picture != null)
					{
						content.Add(new ByteArrayContent(Convert.FromBase64String(preset.Picture)), "preset_picture", "status-image");
					}
				}
				if (avatar != null)
				{
					content.Add(new ByteArrayContent(avatar), "avatar", "avatar");
				}
				if (banner != null)
				{
					content.Add(new ByteArrayContent(banner), "banner", "banner");
				}
				await Request(HttpMethod.Post, "/marketplace", content, true, cancellation);
			}
		}

		internal static async Task<byte[]> MarketArtwork(string id, string slot)
		{
			Guid result;
			if (!Guid.TryParseExact(id, "D", out result) || (slot != "avatar" && slot != "banner" && slot != "preset_picture"))
			{
				return null;
			}
			return await Http.GetByteArrayAsync("https://accounts.discord-nowcast.ru/accounts/marketplace/" + result.ToString("D") + "/media/" + slot);
		}

		internal async Task<byte[]> OwnerArtwork(string id, string slot)
		{
			Guid result;
			if (!Guid.TryParseExact(id, "D", out result) || (slot != "avatar" && slot != "banner" && slot != "preset_picture") || string.IsNullOrEmpty(access))
			{
				return null;
			}
			using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, "https://accounts.discord-nowcast.ru/accounts/marketplace/" + result.ToString("D") + "/media/" + slot))
			{
				request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
				using (HttpResponseMessage reply = await transport.SendAsync(request))
				{
					reply.EnsureSuccessStatusCode();
					return await reply.Content.ReadAsByteArrayAsync();
				}
			}
		}

		internal async Task SignOut(CancellationToken cancellation)
        { await own.Logout(cancellation); }

		internal static async Task<byte[]> Avatar(string value)
		{
			Uri result;
			if (!Uri.TryCreate(value, UriKind.Absolute, out result) || !string.IsNullOrEmpty(result.UserInfo) || result.Scheme != "https")
			{
				return null;
			}
			bool flag = result.Host == "cdn.discordapp.com" && result.IsDefaultPort;
			bool flag2 = flag && result.AbsolutePath.StartsWith("/banners/", StringComparison.Ordinal);
			if (!result.GetLeftPart(UriPartial.Path).StartsWith("https://accounts.discord-nowcast.ru/accounts/media/", StringComparison.Ordinal) && !flag2 && (!flag || !result.AbsolutePath.StartsWith("/avatars/", StringComparison.Ordinal)))
			{
				return null;
			}
			return await Http.GetByteArrayAsync(result);
		}

		private async Task<Dictionary<string, object>> Request(HttpMethod method, string path, object value, bool authenticated, CancellationToken cancellation)
		{
            // Original catalog remains public; our session never leaves our own server.
            if (method == HttpMethod.Get && (path.StartsWith("/marketplace") || path.StartsWith("/authors/"))) authenticated = false;
            else throw new IOException("Р­С‚Р° СЃРµСЂРІРµСЂРЅР°СЏ С„СѓРЅРєС†РёСЏ РµС‰С‘ РЅРµ РїРµСЂРµРЅРµСЃРµРЅР° РЅР° nowcast.e3x4i.cc.");
			JavaScriptSerializer json = new JavaScriptSerializer();
			using (HttpRequestMessage request = new HttpRequestMessage(method, "https://accounts.discord-nowcast.ru/accounts/api/v1" + path))
			{
				if (authenticated)
				{
					if (string.IsNullOrEmpty(access))
					{
						throw new UnauthorizedAccessException();
					}
					request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
				}
				if (value != null)
				{
					request.Content = (value as HttpContent) ?? new StringContent(json.Serialize(value), Encoding.UTF8, "application/json");
				}
				using (HttpResponseMessage response = await transport.SendAsync(request, cancellation))
				{
					if (response.StatusCode == HttpStatusCode.Unauthorized || response.StatusCode == HttpStatusCode.Forbidden)
					{
                        // This is the upstream public catalog, not our account authority.
                        throw new CatalogUnavailableException();
					}
					if (response.StatusCode == HttpStatusCode.Forbidden && path == "/identities/discord/link")
					{
						return new Dictionary<string, object> { { "reauthenticate", true } };
					}
					if (!response.IsSuccessStatusCode)
					{
						if (path.StartsWith("/marketplace", StringComparison.Ordinal) || path.StartsWith("/me", StringComparison.Ordinal) || path.StartsWith("/authors/", StringComparison.Ordinal))
						{
							string input = await response.Content.ReadAsStringAsync();
							Dictionary<string, object> data = null;
							try
							{
								data = json.Deserialize<Dictionary<string, object>>(input);
							}
							catch (ArgumentException)
							{
							}
							catch (InvalidOperationException)
							{
							}
							string text = Value(data, "error");
							if (text.Length > 0)
							{
								throw new IOException(text);
							}
						}
						throw new IOException("Аккаунты Nowcast временно недоступны (" + (int)response.StatusCode + ").");
					}
					if (response.StatusCode == HttpStatusCode.NoContent)
					{
						return new Dictionary<string, object>();
					}
					JavaScriptSerializer javaScriptSerializer = json;
					return javaScriptSerializer.Deserialize<Dictionary<string, object>>(await response.Content.ReadAsStringAsync());
				}
			}
		}

		private void SetTokens(Dictionary<string, object> values)
		{
			string input = Value(values, "access_token");
			string input2 = Value(values, "refresh_token");
			if (!Code.IsMatch(input) || !Code.IsMatch(input2))
			{
				throw new IOException("Сервер вернул недействительную сессию.");
			}
			access = input;
			refresh = input2;
			if (sessionStore == null)
			{
				return;
			}
			try
			{
				sessionStore.Write(refresh);
			}
			catch (Exception ex)
			{
				if (!(ex is IOException) && !(ex is UnauthorizedAccessException) && !(ex is CryptographicException))
				{
					throw;
				}
				Log.Write("Account session could not be saved: " + ex.GetType().Name);
			}
		}

		internal static string Value(Dictionary<string, object> data, string field)
		{
			object value;
			if (data == null || !data.TryGetValue(field, out value))
			{
				return "";
			}
			return (value as string) ?? "";
		}

		private static string Encode(byte[] value)
		{
			return Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-')
				.Replace('/', '_');
		}

		private static async Task<string> ReadCallback(NetworkStream stream, int port, CancellationToken stop)
		{
			byte[] bytes = new byte[4096];
			using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(stop))
			{
				using (timeout.Token.Register(stream.Close))
				{
					timeout.CancelAfter(TimeSpan.FromSeconds(3.0));
					int used = 0;
					try
					{
						while (used < bytes.Length)
						{
							int num = await stream.ReadAsync(bytes, used, bytes.Length - used, timeout.Token);
							if (num == 0)
							{
								break;
							}
							used += num;
							string text = Encoding.ASCII.GetString(bytes, 0, used);
							if (text.Contains("\r\n\r\n"))
							{
								string[] array = text.Split(new string[1] { "\r\n" }, StringSplitOptions.None);
								Match match = Regex.Match(array[0], "^GET /nowcast/callback\\?code=([A-Za-z0-9_-]{43}) HTTP/1\\.[01]$");
								if (match.Success && Array.Exists(array, (string line) => string.Equals(line, "Host: 127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase)))
								{
									return match.Groups[1].Value;
								}
								await Reply(stream, "404 Not Found", "Вернись в Nowcast и повтори вход.");
								return null;
							}
						}
					}
					catch (IOException)
					{
					}
					catch (ObjectDisposedException)
					{
					}
					catch (OperationCanceledException)
					{
					}
					return null;
				}
			}
		}

		private static async Task Reply(NetworkStream stream, string status, string text)
		{
			bool flag = status == "200 OK";
			byte[] body = Encoding.UTF8.GetBytes(flag ? "<!doctype html>\r\n<html lang=\"ru\">\r\n<meta charset=\"utf-8\">\r\n<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">\r\n<meta name=\"referrer\" content=\"no-referrer\">\r\n<title>Вход выполнен · Nowcast</title>\r\n<style>\r\n:root {color-scheme:dark;font:16px/1.55 \"Segoe UI\",sans-serif;background:#101216;color:#f2f4f8}\r\nbody {min-height:100vh;min-height:100dvh;display:grid;place-items:center;margin:0}\r\nmain {box-sizing:border-box;width:min(30rem,calc(100% - 2rem));padding:clamp(1.5rem,5vw,3rem);background:#181c23;border:1px solid #353d48;border-radius:1rem}\r\nb {color:#9cc9ff} h1 {font-size:clamp(1.65rem,4vw,2.2rem);line-height:1.15;margin:1.4rem 0 .65rem}\r\np {color:#c5cdd8;margin:0}\r\n</style>\r\n<main><b>Nowcast</b><h1>Вход выполнен</h1><p>Вернись в приложение Nowcast. Эту вкладку можно закрыть.</p></main>\r\n</html>\r\n" : text);
			byte[] bytes = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + "\r\nContent-Type: " + (flag ? "text/html" : "text/plain") + "; charset=utf-8\r\nContent-Security-Policy: default-src 'none'; style-src 'unsafe-inline'; frame-ancestors 'none'; base-uri 'none'\r\nReferrer-Policy: no-referrer\r\nCache-Control: no-store\r\nConnection: close\r\nContent-Length: " + body.Length + "\r\n\r\n");
			await stream.WriteAsync(bytes, 0, bytes.Length);
			await stream.WriteAsync(body, 0, body.Length);
		}
	}
}
