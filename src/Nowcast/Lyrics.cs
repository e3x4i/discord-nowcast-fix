using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Nowcast
{
	internal static class Lyrics
	{
		private static readonly Dictionary<string, List<LyricLine>> found = new Dictionary<string, List<LyricLine>>();

		private static readonly Dictionary<string, Task<List<LyricLine>>> pending = new Dictionary<string, Task<List<LyricLine>>>();

		private static readonly Dictionary<string, DateTime> retryAt = new Dictionary<string, DateTime>();

		private static readonly Dictionary<string, int> failures = new Dictionary<string, int>();

		public static Func<DateTime> Now = () => DateTime.Now;

		public static Func<Track, List<LyricLine>> LookUp = FromLrclib;

		private static readonly Regex stamp = new Regex("\\[(\\d+):(\\d+(?:[.,]\\d+)?)\\]");

		public static event Action Ready;

		public static List<LyricLine> Find(Track track)
		{
			string key = track.Key + "|" + track.Album + "|" + Math.Round(track.Duration).ToString(CultureInfo.InvariantCulture);
			List<LyricLine> value;
			if (found.TryGetValue(key, out value))
			{
				if (value.Count <= 0)
				{
					return null;
				}
				return value;
			}
			Task<List<LyricLine>> value2;
			if (pending.TryGetValue(key, out value2))
			{
				if (!value2.IsCompleted)
				{
					return null;
				}
				pending.Remove(key);
				if (value2.Result != null)
				{
					if (found.Count > 200)
					{
						found.Clear();
					}
					found[key] = value2.Result;
					failures.Remove(key);
					retryAt.Remove(key);
					if (value2.Result.Count <= 0)
					{
						return null;
					}
					return value2.Result;
				}
				int value3;
				failures.TryGetValue(key, out value3);
				value3 = (failures[key] = value3 + 1);
				retryAt[key] = Now().AddSeconds(Math.Min(60, 1 << Math.Min(value3, 6)));
				return null;
			}
			DateTime value4;
			if (retryAt.TryGetValue(key, out value4) && Now() < value4)
			{
				return null;
			}
			value2 = Task.Run(() =>
			{
				try
				{
					return LookUp(track);
				}
				catch (Exception ex)
				{
					Log.Write("Lyrics lookup failed: " + ex.GetBaseException().Message);
					return (List<LyricLine>)null;
				}
			});
			pending[key] = value2;
			value2.ContinueWith((Task<List<LyricLine>> t) =>
			{
				Action ready = Ready;
				if (ready != null)
				{
					ready();
				}
			});
			return null;
		}

		public static void Reset()
		{
			found.Clear();
			pending.Clear();
			retryAt.Clear();
			failures.Clear();
		}

		public static string Line(List<LyricLine> lines, long ms)
		{
			if (lines == null)
			{
				return null;
			}
			string text = null;
			foreach (LyricLine line in lines)
			{
				if (line.At > ms)
				{
					break;
				}
				text = line.Text;
			}
			if (text == null)
			{
				return null;
			}
			if (!(text.Trim() == ""))
			{
				return text.Trim();
			}
			return "♪";
		}

		public static List<LyricLine> Parse(string lrc)
		{
			List<LyricLine> list = new List<LyricLine>();
			if (string.IsNullOrEmpty(lrc))
			{
				return list;
			}
			string[] array = lrc.Split('\n');
			foreach (string text in array)
			{
				MatchCollection matchCollection = stamp.Matches(text);
				if (matchCollection.Count == 0)
				{
					continue;
				}
				Match match = matchCollection[matchCollection.Count - 1];
				string text2 = text.Substring(match.Index + match.Length).Trim();
				foreach (Match item in matchCollection)
				{
					int num = int.Parse(item.Groups[1].Value, CultureInfo.InvariantCulture);
					double num2 = double.Parse(item.Groups[2].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
					list.Add(new LyricLine
					{
						At = (long)(((double)(num * 60) + num2) * 1000.0),
						Text = text2
					});
				}
			}
			list.Sort((LyricLine a, LyricLine b) => a.At.CompareTo(b.At));
			return list;
		}

		private static List<LyricLine> FromLrclib(Track track)
		{
			if (track.Artist == "" || track.Title == "")
			{
				return new List<LyricLine>();
			}
			string text = "artist_name=" + Uri.EscapeDataString(track.Artist) + "&track_name=" + Uri.EscapeDataString(track.Title);
			string text2 = null;
			if (!string.IsNullOrWhiteSpace(track.Album) && track.Duration > 0.0)
			{
				Dictionary<string, object> dictionary = Get("https://lrclib.net/api/get?" + text + "&album_name=" + Uri.EscapeDataString(track.Album) + "&duration=" + Math.Round(track.Duration).ToString(CultureInfo.InvariantCulture)) as Dictionary<string, object>;
				if (dictionary == null)
				{
					return null;
				}
				text2 = Field(dictionary, "syncedLyrics");
				if (dictionary.ContainsKey("instrumental") && object.Equals(dictionary["instrumental"], true))
				{
					return new List<LyricLine>();
				}
			}
			if (string.IsNullOrWhiteSpace(text2))
			{
				object[] array = Get("https://lrclib.net/api/search?" + text) as object[];
				if (array == null)
				{
					return null;
				}
				text2 = BestMatch(track, array);
				if (text2 == null && Credits(track.Artist).Length > 1)
				{
					object[] array2 = Get("https://lrclib.net/api/search?track_name=" + Uri.EscapeDataString(track.Title)) as object[];
					if (array2 == null)
					{
						return null;
					}
					text2 = BestMatch(track, array2);
				}
			}
			List<LyricLine> list = Parse(text2);
			Log.Write("Lyrics for " + Engine.Describe(track) + ": " + ((list.Count > 0) ? (list.Count + " lines") : "none"));
			return list;
		}

		private static string Field(Dictionary<string, object> row, string key)
		{
			object value;
			if (!row.TryGetValue(key, out value))
			{
				return null;
			}
			return value as string;
		}

		private static bool Same(string first, string second)
		{
			return string.Equals((first ?? "").Trim(), (second ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
		}

		private static string[] Credits(string value)
		{
			string[] array = Regex.Split(value ?? "", "\\s*(?:[,;]|\\s+(?:&|feat\\.?|ft\\.?|featuring|x)\\s+)\\s*", RegexOptions.IgnoreCase);
			Array.Sort(array, StringComparer.OrdinalIgnoreCase);
			return array;
		}

		internal static string BestMatch(Track track, object[] results)
		{
			string text = null;
			bool flag = false;
			bool flag2 = false;
			double num = double.MaxValue;
			for (int i = 0; i < results.Length; i++)
			{
				Dictionary<string, object> dictionary = results[i] as Dictionary<string, object>;
				if (dictionary == null || !Same(track.Title, Field(dictionary, "trackName")) || !Same(string.Join(";", Credits(track.Artist)), string.Join(";", Credits(Field(dictionary, "artistName")))))
				{
					continue;
				}
				string text2 = Field(dictionary, "syncedLyrics");
				if (string.IsNullOrWhiteSpace(text2))
				{
					continue;
				}
				bool flag3 = !string.IsNullOrWhiteSpace(track.Album) && Same(track.Album, Field(dictionary, "albumName"));
				double num2 = 0.0;
				if (track.Duration > 0.0)
				{
					object value;
					double result;
					if (!dictionary.TryGetValue("duration", out value) || !double.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out result))
					{
						continue;
					}
					num2 = Math.Abs(track.Duration - result);
					if (!(num2 <= 3.0))
					{
						continue;
					}
				}
				if (text == null || (flag3 && !flag) || (flag3 == flag && num2 < num))
				{
					text = text2;
					num = num2;
					flag = flag3;
					flag2 = false;
				}
				else if (flag3 == flag && num2 == num && text2 != text)
				{
					flag2 = true;
				}
			}
			if (!flag2)
			{
				return text;
			}
			return null;
		}

		private static object Get(string url)
		{
			using (HttpResponseMessage httpResponseMessage = Hosts.Http.GetAsync(url).Result)
			{
				int statusCode = (int)httpResponseMessage.StatusCode;
				if (statusCode == 404)
				{
					return new Dictionary<string, object> { { "syncedLyrics", null } };
				}
				if (!httpResponseMessage.IsSuccessStatusCode)
				{
					Log.Write("lrclib.net: " + statusCode);
					return null;
				}
				return new JavaScriptSerializer
				{
					MaxJsonLength = 16777216
				}.DeserializeObject(httpResponseMessage.Content.ReadAsStringAsync().Result);
			}
		}
	}
}
