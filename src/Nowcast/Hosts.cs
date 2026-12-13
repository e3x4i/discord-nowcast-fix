using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;

namespace Nowcast
{
	internal static class Hosts
	{
		public class Uploaded
		{
			public string Url;

			public TimeSpan Keep;
		}

		public class Rejected : InvalidOperationException
		{
			public readonly int Status;

			public Rejected(int status, string message)
				: base(status + " " + message)
			{
				Status = status;
			}
		}

		public static readonly HttpClient Http = Client();

		internal static HttpClient UploadHttp = new HttpClient(new HttpClientHandler
		{
			AllowAutoRedirect = false,
			UseCookies = false
		})
		{
			Timeout = TimeSpan.FromSeconds(30.0),
			MaxResponseContentBufferSize = 4096L
		};

		internal const string UploadBase = "https://nowcast.e3x4i.cc/covers";

		internal const string ImageBase = "https://nowcast.e3x4i.cc/covers";

		private static HttpClient Client()
		{
			HttpClient httpClient = new HttpClient();
			httpClient.Timeout = TimeSpan.FromSeconds(20.0);
			httpClient.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "discord-nowcast-fix/2.0.0");
			httpClient.DefaultRequestHeaders.ExpectContinue = false;
			return httpClient;
		}

		public static Uploaded Upload(byte[] image)
		{
			return Managed(image, "");
		}

		public static Uploaded UploadOwn(byte[] image)
		{
			return Managed(image, "?kind=own");
		}

		public static Uploaded UploadOwn(byte[] image, string slot)
		{
			return Managed(image, "?kind=own", slot);
		}

		private static Uploaded Managed(byte[] image, string query, string slot = null)
		{
			return new Uploaded
			{
				Url = To(UploadBase, image, query, slot),
				Keep = TimeSpan.FromHours((query == "") ? 1 : 6)
			};
		}

		private static string To(string origin, byte[] image, string query, string slot)
		{
			using (ByteArrayContent byteArrayContent = new ByteArrayContent(image))
			{
				using (HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, origin + "/upload" + query))
				{
					HttpContentHeaders headers = byteArrayContent.Headers;
					string value;
					if (GifImage.IsGif(image))
					{
						value = "image/gif";
					}
					else
					{
						value = (IsPng(image) ? "image/png" : "image/jpeg");
					}
					headers.TryAddWithoutValidation("Content-Type", value);
					httpRequestMessage.Content = byteArrayContent;
                    httpRequestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CoverSession());
					httpRequestMessage.Headers.TryAddWithoutValidation("User-Agent", "discord-nowcast-fix/2.0.0");
					if (query == "?kind=own")
					{
						httpRequestMessage.Headers.TryAddWithoutValidation("X-Nowcast-Installation", PictureInstallation.Installation());
						httpRequestMessage.Headers.TryAddWithoutValidation("X-Nowcast-Slot", slot ?? "status");
					}
					else
					{
						httpRequestMessage.Headers.TryAddWithoutValidation("X-Nowcast-Client", PictureInstallation.Installation());
					}
					httpRequestMessage.Headers.ExpectContinue = false;
					using (HttpResponseMessage httpResponseMessage = UploadHttp.SendAsync(httpRequestMessage).GetAwaiter().GetResult())
					{
						string text = httpResponseMessage.Content.ReadAsStringAsync().GetAwaiter().GetResult()
							.Trim();
						int statusCode = (int)httpResponseMessage.StatusCode;
						if (statusCode == 400 || (statusCode == 403 && text == "Banned") || statusCode == 413 || statusCode == 415 || statusCode == 451)
						{
							throw new Rejected(statusCode, Short(text));
						}
						if (!httpResponseMessage.IsSuccessStatusCode)
						{
							throw new InvalidOperationException(statusCode + " " + Short(text));
						}
						if (!Regex.IsMatch(text, "^" + Regex.Escape(ImageBase) + "/[0-9a-f]{64}\\.(jpg|png|gif)$"))
						{
							throw new InvalidOperationException(Short(text));
						}
						return text;
					}
				}
			}
		}

		private static bool IsPng(byte[] image)
		{
			if (image.Length > 1 && image[0] == 137)
			{
				return image[1] == 80;
			}
			return false;
		}

        internal static string CoverSession()
        {
            var path=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(AccountSessionStore.DefaultPath),"fix-account-session.bin");
            if(!System.IO.File.Exists(path))throw new InvalidOperationException("Sign in to Nowcast Fix to upload covers.");
            var bytes=System.Security.Cryptography.ProtectedData.Unprotect(System.IO.File.ReadAllBytes(path),null,System.Security.Cryptography.DataProtectionScope.CurrentUser);
            var token=System.Text.Encoding.UTF8.GetString(bytes);
            if(!Regex.IsMatch(token,"^[A-Za-z0-9_-]{43}$"))throw new InvalidOperationException("Sign in to Nowcast Fix again.");
            return token;
        }

		private static string Short(string text)
		{
			Match match = Regex.Match(text, "<title>(.*?)</title>|<h1>(.*?)</h1>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
			text = (match.Success ? (match.Groups[1].Value + match.Groups[2].Value) : text);
			text = Regex.Replace(text, "\\s+", " ").Trim();
			if (text.Length <= 120)
			{
				return text;
			}
			return text.Substring(0, 120) + "…";
		}
	}
}
