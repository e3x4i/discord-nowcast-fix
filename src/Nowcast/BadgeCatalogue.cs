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

        internal static List<BadgeGame> Normalize(IEnumerable<BadgeGame> games)
        {
            var result=new List<BadgeGame>();var seen=new HashSet<string>();
            foreach(var game in games) {
                if(game==null||string.IsNullOrWhiteSpace(game.Id)||game.Id.Length>24||!game.Id.All(char.IsDigit)||string.IsNullOrWhiteSpace(game.Name)||game.Name.Length>200||!seen.Add(game.Id))continue;
                game.Name=game.Name.Trim();game.Executable=SafeRelativePath(game.Executable);
                game.Method=game.Executable==null?"rpc":"process";
                if(!Regex.IsMatch(game.IconHash??"","^[a-f0-9]{32}$"))game.IconHash=null;
                if(game.Arguments!=null&&(game.Arguments.Length>1000||game.Arguments.Any(c=>c<' ')))game.Arguments=null;
                result.Add(game);
            }
            return result.OrderBy(g=>g.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        internal static List<BadgeGame> Parse(string text)
        {
            var array=new JavaScriptSerializer {MaxJsonLength=40000000,RecursionLimit=40}.DeserializeObject(text) as object[];
            if(array==null||array.Length>100000)throw new InvalidDataException("Некорректный каталог игр.");
            var games=new List<BadgeGame>();
            foreach(var d in array.OfType<Dictionary<string,object>>()) {
                var executables=Value(d,"executables") as object[]??new object[0];
                string exe=null,args=null;
                foreach(var candidate in executables.OfType<Dictionary<string,object>>().OrderBy(x=>object.Equals(Value(x,"is_launcher"),true)?1:0)) {
                    if(!string.Equals(Value(candidate,"os") as string,"win32",StringComparison.OrdinalIgnoreCase))continue;
                    exe=SafeRelativePath(Value(candidate,"name") as string);
                    if(exe!=null){args=Value(candidate,"arguments") as string;break;}
                }
                var themes=Value(d,"themes") as object[];
                var classification=Value(d,"content_classification") as Dictionary<string,object>;
                var agencies=classification==null?null:Value(classification,"agency_ratings") as Dictionary<string,object>;
                var esrb=agencies==null?null:Value(agencies,"esrb") as Dictionary<string,object>;
                games.Add(new BadgeGame {Id=Value(d,"id") as string,Name=Value(d,"name") as string,Executable=exe,Arguments=args,IconHash=(Value(d,"icon_hash")??Value(d,"icon")) as string,
                    Adult=(themes!=null&&themes.Any(t=>string.Equals(t as string,"erotic",StringComparison.OrdinalIgnoreCase)))||(esrb!=null&&Convert.ToString(Value(esrb,"rating"))=="5")});
            }
            return Normalize(games);
        }

        internal static BadgeCatalogueCache Bundled()
        {
            var file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","badge-catalogue.json");
            if(!File.Exists(file))return null;
            var cache=new JavaScriptSerializer {MaxJsonLength=40000000}.Deserialize<BadgeCatalogueCache>(File.ReadAllText(file));
            if(cache==null||cache.Games==null||cache.Version!=2)return null;
            cache.Games=Normalize(cache.Games);return cache;
        }

        internal void ClearCache(){if(File.Exists(path))File.Delete(path);}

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
				if (badgeCatalogueCache == null || badgeCatalogueCache.Version != 2 || badgeCatalogueCache.Games == null)
				{
					return null;
				}
                badgeCatalogueCache.Games=Normalize(badgeCatalogueCache.Games);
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
			BadgeCatalogueCache cache = await Task.Run(() => ReadCache() ?? Bundled(), token);
			if (!refresh && cache != null)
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
