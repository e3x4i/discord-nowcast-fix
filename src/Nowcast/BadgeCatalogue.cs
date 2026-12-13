using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Nowcast
{
	internal sealed class BadgeCatalogue
	{
		private readonly string path;

		internal const string Endpoint = "https://discord.com/api/v9/applications/detectable";

		internal string Note { get; private set; }

		internal BadgeCatalogue(string folder)
		{
			path = Path.Combine(folder, "games.json");
		}

		internal static string SafeRelativePath(string name)
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				return null;
			}
			string text = name.Trim().TrimStart('>').Trim()
				.Replace('/', '\\');
			if (text.StartsWith("\\") || text.Contains(":"))
			{
				return null;
			}
			string[] array = text.Split('\\');
			if (array.Length > 12)
			{
				return null;
			}
			foreach (string text2 in array)
			{
				if (text2.Length == 0 || text2 == "." || text2 == ".." || text2.Length > 100 || text2 != text2.TrimEnd(' ', '.') || text2.Any((char c) => c < ' ' || "<>:\"|?*".IndexOf(c) >= 0))
				{
					return null;
				}
				string text3 = text2.Split('.')[0].ToUpperInvariant();
				if (new string[5] { "CON", "PRN", "AUX", "NUL", "CLOCK$" }.Contains(text3) || Regex.IsMatch(text3, "^(COM|LPT)[0-9]$"))
				{
					return null;
				}
			}
			if (Path.GetExtension(text).Length == 0)
			{
				text += ".exe";
			}
			if (text.Length > 180 || !text.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
			{
				return null;
			}
			return text;
		}

		private static object Value(Dictionary<string, object> d, string key)
		{
			object value;
			if (!d.TryGetValue(key, out value))
			{
				return null;
			}
			return value;
		}

		internal static List<BadgeGame> Parse(string text)
		{
			object[] array = new JavaScriptSerializer
			{
				MaxJsonLength = 40000000,
				RecursionLimit = 40
			}.DeserializeObject(text) as object[];
			if (array == null || array.Length > 100000)
			{
				throw new InvalidDataException("Некорректный каталог игр.");
			}
			List<BadgeGame> list = new List<BadgeGame>();
			HashSet<string> hashSet = new HashSet<string>();
			object[] array2 = array;
			for (int i = 0; i < array2.Length; i++)
			{
				Dictionary<string, object> dictionary = array2[i] as Dictionary<string, object>;
				if (dictionary == null)
				{
					continue;
				}
				string text2 = Value(dictionary, "id") as string;
				string text3 = Value(dictionary, "name") as string;
				if (text2 == null || text2.Length == 0 || text2.Length > 24 || !text2.All(char.IsDigit) || string.IsNullOrWhiteSpace(text3) || text3.Length > 200 || !hashSet.Add(text2))
				{
					continue;
				}
				object[] array3 = Value(dictionary, "executables") as object[];
				if (array3 == null)
				{
					continue;
				}
				Dictionary<string, object> dictionary2 = null;
				string executable = null;
				foreach (Dictionary<string, object> item in from x in array3.OfType<Dictionary<string, object>>()
					orderby object.Equals(Value(x, "is_launcher"), true) ? 1 : 0
					select x)
				{
					if (string.Equals(Value(item, "os") as string, "win32", StringComparison.OrdinalIgnoreCase))
					{
						string text4 = SafeRelativePath(Value(item, "name") as string);
						if (text4 != null)
						{
							dictionary2 = item;
							executable = text4;
							break;
						}
					}
				}
				if (dictionary2 != null)
				{
					object[] array4 = Value(dictionary, "themes") as object[];
					bool adult = array4 != null && array4.Any((object x) => string.Equals(x as string, "erotic", StringComparison.OrdinalIgnoreCase));
					Dictionary<string, object> dictionary3 = Value(dictionary, "content_classification") as Dictionary<string, object>;
					Dictionary<string, object> dictionary4 = ((dictionary3 == null) ? null : (Value(dictionary3, "agency_ratings") as Dictionary<string, object>));
					Dictionary<string, object> dictionary5 = ((dictionary4 == null) ? null : (Value(dictionary4, "esrb") as Dictionary<string, object>));
					if (dictionary5 != null && Convert.ToString(Value(dictionary5, "rating")) == "5")
					{
						adult = true;
					}
					string text5 = Value(dictionary2, "arguments") as string;
					if (text5 != null && (text5.Length > 1000 || text5.Any((char c) => c < ' ')))
					{
						text5 = null;
					}
					list.Add(new BadgeGame
					{
						Id = text2,
						Name = text3.Trim(),
						Executable = executable,
						Arguments = text5,
						Adult = adult
					});
				}
			}
			return list.OrderBy((BadgeGame g) => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
		}

		private BadgeCatalogueCache ReadCache()
		{
			if (!File.Exists(path))
			{
				return null;
			}
			try
			{
				if (new FileInfo(path).Length > 40000000)
				{
					return null;
				}
				BadgeCatalogueCache badgeCatalogueCache = new JavaScriptSerializer
				{
					MaxJsonLength = 40000000
				}.Deserialize<BadgeCatalogueCache>(File.ReadAllText(path));
				if (badgeCatalogueCache == null || badgeCatalogueCache.Version != 1 || badgeCatalogueCache.Games == null)
				{
					return null;
				}
				badgeCatalogueCache.Games = (from g in badgeCatalogueCache.Games
					where g != null && !string.IsNullOrWhiteSpace(g.Id) && g.Id.Length <= 24 && g.Id.All(char.IsDigit) && !string.IsNullOrWhiteSpace(g.Name) && !string.IsNullOrWhiteSpace(g.Executable) && SafeRelativePath(g.Executable) == g.Executable
					group g by g.Id into g
					select g.First()).ToList();
				return (badgeCatalogueCache.Games.Count > 0) ? badgeCatalogueCache : null;
			}
			catch (Exception ex)
			{
				Log.Write("Badge catalogue cache: " + ex.Message);
				return null;
			}
		}

		internal async Task<List<BadgeGame>> Load(bool refresh, CancellationToken token)
		{
			BadgeCatalogueCache cache = await Task.Run(() => ReadCache(), token);
			if (!refresh && cache != null && (DateTime.UtcNow - cache.FetchedAt).TotalHours < 12.0)
			{
				Note = "Сохранённый каталог · " + cache.FetchedAt.ToLocalTime().ToString("dd.MM HH:mm");
				return cache.Games;
			}
			try
			{
				using (HttpClient client = new HttpClient
				{
					Timeout = TimeSpan.FromSeconds(30.0)
				})
				{
					client.DefaultRequestHeaders.UserAgent.ParseAdd("Nowcast/3.4.2.20");
					using (HttpResponseMessage response = await client.GetAsync("https://discord.com/api/v9/applications/detectable", HttpCompletionOption.ResponseHeadersRead, token))
					{
						if (response.StatusCode == (HttpStatusCode)429)
						{
							throw new InvalidOperationException("Discord ограничил обновление каталога (429). Повтори позже.");
						}
						response.EnsureSuccessStatusCode();
						if (response.Content.Headers.ContentLength > 40000000)
						{
							throw new InvalidDataException("Слишком большой каталог игр.");
						}
						using (Stream input = await response.Content.ReadAsStreamAsync())
						{
							using (MemoryStream output = new MemoryStream())
							{
								byte[] buffer = new byte[32768];
								int num;
								while ((num = await input.ReadAsync(buffer, 0, buffer.Length, token)) > 0)
								{
									if (output.Length + num > 40000000)
									{
										throw new InvalidDataException("Слишком большой каталог игр.");
									}
									output.Write(buffer, 0, num);
								}
								string json = Encoding.UTF8.GetString(output.ToArray());
								List<BadgeGame> games = await Task.Run(() => Parse(json), token);
								if (games.Count == 0)
								{
									throw new InvalidDataException("В каталоге нет подходящих Windows-игр.");
								}
								BadgeCatalogueCache next = new BadgeCatalogueCache
								{
									FetchedAt = DateTime.UtcNow,
									Games = games
								};
								token.ThrowIfCancellationRequested();
								await Task.Run(() =>
								{
									Atomic.Write(path, new JavaScriptSerializer
									{
										MaxJsonLength = 40000000
									}.Serialize(next));
								}, token);
								Note = "Каталог обновлён · " + DateTime.Now.ToString("HH:mm");
								return games;
							}
						}
					}
				}
			}
			catch (OperationCanceledException)
			{
				throw;
			}
			catch (Exception ex2)
			{
				if (cache == null)
				{
					throw;
				}
				Note = ex2.Message + " Используется сохранённый каталог.";
				return cache.Games;
			}
		}
	}
}
