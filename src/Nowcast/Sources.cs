using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Nowcast
{
	internal static class Sources
	{
		private class Rule
		{
			public Regex Pattern;

			public string Name;

			public string Search;

			public string ClientId;

			public bool IsVideo;

			public bool IsBrowser;

			public Rule(string pattern, string name, string search, string clientId = null, bool isVideo = false)
			{
				Pattern = new Regex(pattern, RegexOptions.IgnoreCase);
				Name = name;
				Search = search;
				ClientId = clientId;
				IsVideo = isVideo;
			}
		}

		private static readonly Rule[] rules = new Rule[22]
		{
			new Rule("yandex.*music|music.*yandex|яндекс.?музык", Text.Ru ? "Яндекс Музыка" : "Yandex Music", null, "1568314129486315666"),
			new Rule("spotify", "Spotify", "https://open.spotify.com/search/", "1568314291021549699"),
			new Rule("soundcloud", "SoundCloud", "https://soundcloud.com/search?q=", "1568314399570001951"),
			new Rule("youtube.?music", "YouTube Music", "https://music.youtube.com/search?q=", "1568314503563575306"),
			new Rule("youtube", "YouTube", "https://www.youtube.com/results?search_query=", "1568314610195636346", true),
			new Rule("twitch", "Twitch", "https://www.twitch.tv/search?term=", "1568314750859739188", true),
			new Rule("telegram", "Telegram", null, "1568314861254086716"),
			new Rule("vk.?music|vk музык|vkontakte|вконтакте|\\bvk\\b|\\bвк\\b", Text.Ru ? "VK Музыка" : "VK Music", "https://vk.com/audio?q=", "1568314940681359361"),
			new Rule("applemusic|apple music|itunes", "Apple Music", "https://music.apple.com/search?term=", "1568315041386602636"),
			new Rule("zunemusic", Text.Ru ? "Медиаплеер Windows" : "Windows Media Player", null),
			new Rule("aimp", "AIMP", null),
			new Rule("foobar", "foobar2000", null),
			new Rule("vlc", "VLC", null),
			new Rule("musicbee", "MusicBee", null),
			Browser("yandex|^browser", Text.Ru ? "Яндекс Браузер" : "Yandex Browser"),
			Browser("chrome", "Chrome"),
			Browser("msedge|microsoftedge", "Edge"),
			Browser("firefox|^[0-9a-f]{16}$", "Firefox"),
			Browser("opera", "Opera"),
			Browser("vivaldi", "Vivaldi"),
			Browser("brave", "Brave"),
			Browser("thorium", "Thorium")
		};

		private static readonly Dictionary<string, string> startMenu = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

		private static DateTime startMenuReadAt = DateTime.MinValue;

		private static Rule Browser(string pattern, string name)
		{
			return new Rule(pattern, name, null)
			{
				IsBrowser = true
			};
		}

		public static SourceInfo Resolve(string app, Settings settings)
		{
			string text = null;
			foreach (KeyValuePair<string, string> name in settings.Names)
			{
				if (app.IndexOf(name.Key, StringComparison.OrdinalIgnoreCase) >= 0)
				{
					text = name.Value;
				}
			}
			bool flag = false;
			if (text == null && (app.Contains("_crx_") || app.Contains("!")))
			{
				text = StartMenuName(app);
				flag = text != null;
			}
			Rule rule = ((text == null) ? null : Match(text));
			Rule rule2 = rule ?? Match(app);
			if (flag && rule != null && rule.ClientId != null)
			{
				text = rule.Name;
			}
			if (text == null)
			{
				text = ((rule2 != null) ? rule2.Name : Fallback(app));
			}
			return Info(text, rule2);
		}

		private static SourceInfo Info(string name, Rule rule)
		{
			return new SourceInfo
			{
				Name = name,
				Search = ((rule != null) ? rule.Search : null),
				ClientId = ((rule != null) ? rule.ClientId : null),
				IsVideo = (rule != null && rule.IsVideo),
				IsBrowser = (rule != null && rule.IsBrowser && rule.Name == name)
			};
		}

		public static SourceInfo FromWindows(string title, string artist)
		{
			foreach (string item in WindowTitles.Read())
			{
				string text = item;
				bool flag = false;
				string[] array = new string[2] { title, artist };
				foreach (string text2 in array)
				{
					if (text2.Length >= 3 && text.IndexOf(text2, StringComparison.OrdinalIgnoreCase) >= 0)
					{
						text = Regex.Replace(text, Regex.Escape(text2), " ", RegexOptions.IgnoreCase);
						flag = true;
					}
				}
				if (flag)
				{
					if (title.Length >= 2 && artist.Length >= 2 && item.IndexOf(title + " by " + artist, StringComparison.OrdinalIgnoreCase) >= 0)
					{
						Rule rule = Match("soundcloud");
						return Info(rule.Name, rule);
					}
					if (title.Length >= 2 && artist.Length >= 2 && item.IndexOf(title + " • " + artist, StringComparison.OrdinalIgnoreCase) >= 0)
					{
						Rule rule2 = Match("spotify");
						return Info(rule2.Name, rule2);
					}
					Rule rule3 = Match(text);
					if (rule3 != null && rule3.ClientId != null)
					{
						return Info(rule3.Name, rule3);
					}
				}
			}
			return null;
		}

		private static Rule Match(string text)
		{
			Rule[] array = rules;
			foreach (Rule rule in array)
			{
				if (rule.Pattern.IsMatch(text))
				{
					return rule;
				}
			}
			return null;
		}

		private static string Fallback(string app)
		{
			string input = Regex.Replace(app, "!.*$", "");
			input = Regex.Replace(input, "_[a-z0-9]{13}$", "");
			input = Regex.Replace(input, "\\.exe$", "", RegexOptions.IgnoreCase);
			string[] array = input.Split('.');
			input = array[array.Length - 1];
			if (!(input != ""))
			{
				if (!Text.Ru)
				{
					return "Music";
				}
				return "Музыка";
			}
			return input;
		}

		private static string StartMenuName(string app)
		{
			string value;
			if (startMenu.TryGetValue(app, out value))
			{
				return value;
			}
			if ((DateTime.Now - startMenuReadAt).TotalSeconds < 60.0)
			{
				return null;
			}
			startMenuReadAt = DateTime.Now;
			try
			{
				Type typeFromProgID = Type.GetTypeFromProgID("Shell.Application");
				object target = Activator.CreateInstance(typeFromProgID);
				object obj = typeFromProgID.InvokeMember("NameSpace", BindingFlags.InvokeMethod, null, target, new object[1] { "shell:AppsFolder" });
				foreach (object item in (IEnumerable)obj.GetType().InvokeMember("Items", BindingFlags.InvokeMethod, null, obj, null))
				{
					string text = item.GetType().InvokeMember("Path", BindingFlags.GetProperty, null, item, null) as string;
					string value2 = item.GetType().InvokeMember("Name", BindingFlags.GetProperty, null, item, null) as string;
					if (!string.IsNullOrEmpty(text) && !string.IsNullOrEmpty(value2))
					{
						startMenu[text] = value2;
					}
				}
			}
			catch (Exception ex)
			{
				Log.Write("Start menu names unavailable: " + ex.Message);
			}
			if (!startMenu.TryGetValue(app, out value))
			{
				return null;
			}
			return value;
		}
	}
}
