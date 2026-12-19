using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace Nowcast
{
	internal class Settings
	{
		internal long? RuntimeActivityStartedAt;

		internal bool RuntimeActivityPaused;

		public static readonly string FilePath = Path.Combine(Log.Folder, "config.json");

		public const string DefaultClientId = "1568313886258757733";

		public const string OwnClientId = "1568313886258757733";

		public static readonly string OwnPicturePath = Path.Combine(Log.Folder, "own-picture");

		public static readonly string FallbackPicturePath = Path.Combine(Log.Folder, "fallback-picture");

		public const int MaxOwnMinutes = 6000;

		public string ClientId = "1568313886258757733";

		public string ActivityName = "";

		public Dictionary<string, string> SourceActivityNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

		public bool InvisibleActivityName;

		public string InList = "source";

		public bool ShowPaused;

		public bool PreferPlayingMedia = true;

		public string PinnedMusicSource;

		public bool StartInTray = true;

		public string CoverSource = "player";

		public bool CoverSearch = true;

		public bool Buttons = true;

		public bool HideAlbum;

		public bool Lyrics;

		public bool CheckUpdates = true;

		public string Image = "";

		public bool Own;

		public string OwnType = "listening";

		public string OwnTitle = "";

		public string OwnLine2 = "";

		public int OwnMinutes;

		public string OwnTiming = "elapsed";

		public int OwnDuration = 180;

		public int OwnPosition;

		public bool LocalPro;

		public string ActivePresetId = "";

		public string MusicType = "auto";

		public string Button1Label = "";

		public string Button1Url = "";

		public string Button2Label = "";

		public string Button2Url = "";

		public string OwnImageUrl = "";

		public List<string> Hide = new List<string>();

		public Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

		public string ActivityNameOverride
		{
			get
			{
				if (InvisibleActivityName)
				{
					return "⠀⠀";
				}
				string text = (ActivityName ?? "").Trim();
				if (text.Length == 0)
				{
					return null;
				}
				if (text.Length > 128)
				{
					text = text.Substring(0, char.IsHighSurrogate(text[127]) ? 127 : 128);
				}
				if (text.Length < 2)
				{
					text += "⠀";
				}
				return text;
			}
		}

		public bool ShowsOwn
		{
			get
			{
				if (Own)
				{
					return OwnTitle.Trim().Length >= 2;
				}
				return false;
			}
		}

		public bool Covers
		{
			get
			{
				if (!(CoverSource == "player"))
				{
					return CoverSource == "itunes";
				}
				return true;
			}
		}

		internal string MusicActivityName(string source)
		{
			string value;
			if (source == null || !SourceActivityNames.TryGetValue(source, out value))
			{
				return ActivityNameOverride;
			}
			value = (value ?? "").Trim();
			if (value.Length == 0)
			{
				return null;
			}
			if (value.Length > 128)
			{
				value = value.Substring(0, char.IsHighSurrogate(value[127]) ? 127 : 128);
			}
			if (value.Length >= 2)
			{
				return value;
			}
			return value + "⠀";
		}

		public static Settings Load()
		{
			Settings settings = new Settings();
			try
			{
				Directory.CreateDirectory(Log.Folder);
				if (!File.Exists(FilePath))
				{
					settings.Save();
				}
				Dictionary<string, object> dictionary = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(FilePath, Encoding.UTF8));
				if (dictionary != null)
				{
					settings.Apply(dictionary);
				}
			}
			catch (Exception ex)
			{
				Log.Write("config.json could not be read, using the defaults: " + ex.Message);
			}
			return settings;
		}

		public void Save()
		{
			JavaScriptSerializer javaScriptSerializer = new JavaScriptSerializer();
			List<string> list = new List<string>();
			foreach (KeyValuePair<string, string> name in Names)
			{
				list.Add(javaScriptSerializer.Serialize(name.Key) + ": " + javaScriptSerializer.Serialize(name.Value));
			}
			string text = "  " + javaScriptSerializer.Serialize("sourceActivityNames") + ": " + javaScriptSerializer.Serialize(SourceActivityNames);
			string[] value = new string[34]
			{
				text,
				"  \"preferPlayingMedia\": " + javaScriptSerializer.Serialize(PreferPlayingMedia),
				"  \"pinnedMusicSource\": " + javaScriptSerializer.Serialize(PinnedMusicSource),
				"  \"clientId\": " + javaScriptSerializer.Serialize(ClientId),
				"  \"activityName\": " + javaScriptSerializer.Serialize(ActivityName),
				"  \"invisibleActivityName\": " + javaScriptSerializer.Serialize(InvisibleActivityName),
				"  \"inList\": " + javaScriptSerializer.Serialize(InList),
				"  \"showPaused\": " + javaScriptSerializer.Serialize(ShowPaused),
				"  \"startInTray\": " + javaScriptSerializer.Serialize(StartInTray),
				"  \"coverSource\": " + javaScriptSerializer.Serialize(CoverSource),
				"  \"coverSearch\": " + javaScriptSerializer.Serialize(CoverSearch),
				"  \"buttons\": " + javaScriptSerializer.Serialize(Buttons),
				"  \"hideAlbum\": " + javaScriptSerializer.Serialize(HideAlbum),
				"  \"lyrics\": " + javaScriptSerializer.Serialize(Lyrics),
				"  \"checkUpdates\": " + javaScriptSerializer.Serialize(CheckUpdates),
				"  \"image\": " + javaScriptSerializer.Serialize(Image),
				"  \"own\": " + javaScriptSerializer.Serialize(Own),
				"  \"ownType\": " + javaScriptSerializer.Serialize(OwnType),
				"  \"ownTitle\": " + javaScriptSerializer.Serialize(OwnTitle),
				"  \"ownLine2\": " + javaScriptSerializer.Serialize(OwnLine2),
				"  \"ownMinutes\": " + javaScriptSerializer.Serialize(OwnMinutes),
				"  \"ownTiming\": " + javaScriptSerializer.Serialize(OwnTiming),
				"  \"ownDuration\": " + javaScriptSerializer.Serialize(OwnDuration),
				"  \"ownPosition\": " + javaScriptSerializer.Serialize(OwnPosition),
				"  \"localPro\": " + javaScriptSerializer.Serialize(LocalPro),
				"  \"activePresetId\": " + javaScriptSerializer.Serialize(ActivePresetId),
				"  \"musicType\": " + javaScriptSerializer.Serialize(MusicType),
				"  \"button1Label\": " + javaScriptSerializer.Serialize(Button1Label),
				"  \"button1Url\": " + javaScriptSerializer.Serialize(Button1Url),
				"  \"button2Label\": " + javaScriptSerializer.Serialize(Button2Label),
				"  \"button2Url\": " + javaScriptSerializer.Serialize(Button2Url),
				"  \"ownImageUrl\": " + javaScriptSerializer.Serialize(OwnImageUrl),
				"  \"hide\": " + javaScriptSerializer.Serialize(Hide),
				"  \"names\": {" + string.Join(", ", list) + "}"
			};
			Directory.CreateDirectory(Log.Folder);
			Atomic.Write(FilePath, "{\r\n" + string.Join(",\r\n", value) + "\r\n}\r\n");
		}

		public string OwnClientIdFor()
		{
			if (!(ClientId != "1568313886258757733"))
			{
				return "1568313886258757733";
			}
			return ClientId;
		}

		public string ClientIdFor(SourceInfo source)
		{
			if (ClientId != "1568313886258757733" || source.ClientId == null)
			{
				return ClientId;
			}
			return source.ClientId;
		}

		public bool Hides(string app, string source)
		{
			foreach (string item in Hide)
			{
				if (app.IndexOf(item, StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return true;
				}
				if (source.IndexOf(item, StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return true;
				}
			}
			return false;
		}

		public List<SourceChoice> SourceChoices(IEnumerable<Track> sessions)
		{
			List<SourceChoice> list = new List<SourceChoice>();
			HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (Track session in sessions)
			{
				if (hashSet.Add(session.Source.Name))
				{
					list.Add(new SourceChoice
					{
						Name = session.Source.Name,
						App = session.App,
						IsShown = !Hides(session.App, session.Source.Name)
					});
				}
			}
			foreach (string item in Hide)
			{
				if (hashSet.Add(item))
				{
					list.Add(new SourceChoice
					{
						Name = item,
						App = item,
						IsShown = false
					});
				}
			}
			return list;
		}

		public void SetHidden(string app, string source, bool isHidden)
		{
			if (isHidden)
			{
				if (!Hides(app, source))
				{
					Hide.Add(source);
				}
			}
			else
			{
				Hide.RemoveAll((string word) => app.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0 || source.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0);
			}
		}

		private void Apply(Dictionary<string, object> values)
		{
			ActivityName = Get<string>(values, "activityName") ?? ActivityName;
			InvisibleActivityName = Get(values, "invisibleActivityName", InvisibleActivityName);
			string text = Get<string>(values, "clientId");
			if (text != null && text.Trim() != "")
			{
				ClientId = text.Trim();
			}
			if (ClientId == "1562901782579912804")
			{
				ClientId = "1568313886258757733";
			}
			InList = Get<string>(values, "inList") ?? InList;
			ShowPaused = Get(values, "showPaused", ShowPaused);
			PreferPlayingMedia = Get(values, "preferPlayingMedia", true);
			PinnedMusicSource = Get<string>(values, "pinnedMusicSource");
			if (string.IsNullOrWhiteSpace(PinnedMusicSource)) PinnedMusicSource = null;
			StartInTray = Get(values, "startInTray", StartInTray);
			string text2 = Get<string>(values, "coverSource");
			switch (text2)
			{
			case "player":
			case "itunes":
			case "picture":
			case "none":
				CoverSource = text2;
				break;
			default:
				if (!Get(values, "covers", true))
				{
					CoverSource = "none";
				}
				break;
			}
			CoverSearch = Get(values, "coverSearch", CoverSearch);
			Buttons = Get(values, "buttons", Buttons);
			HideAlbum = Get(values, "hideAlbum", HideAlbum);
			Lyrics = Get(values, "lyrics", Lyrics);
			CheckUpdates = Get(values, "checkUpdates", CheckUpdates);
			Image = Get<string>(values, "image") ?? Image;
			Own = Get(values, "own", Own);
			string text3 = Get<string>(values, "ownType");
			switch (text3)
			{
			case "listening":
			case "watching":
			case "playing":
				OwnType = text3;
				break;
			}
			OwnTitle = Get<string>(values, "ownTitle") ?? OwnTitle;
			OwnLine2 = Get<string>(values, "ownLine2") ?? OwnLine2;
			OwnMinutes = Math.Max(0, Math.Min(6000, Get(values, "ownMinutes", OwnMinutes)));
			OwnTiming = Get<string>(values, "ownTiming") ?? OwnTiming;
			OwnDuration = Math.Max(1, Math.Min(86400, Get(values, "ownDuration", OwnDuration)));
			OwnPosition = Math.Max(0, Math.Min(OwnDuration, Get(values, "ownPosition", OwnPosition)));
			LocalPro = Get(values, "localPro", LocalPro);
			ActivePresetId = Get<string>(values, "activePresetId") ?? "";
			MusicType = Get<string>(values, "musicType") ?? "auto";
			Button1Label = Get<string>(values, "button1Label") ?? "";
			Button1Url = Get<string>(values, "button1Url") ?? "";
			Button2Label = Get<string>(values, "button2Label") ?? "";
			Button2Url = Get<string>(values, "button2Url") ?? "";
			OwnImageUrl = Get<string>(values, "ownImageUrl") ?? "";
			ArrayList arrayList = Get<ArrayList>(values, "hide");
			if (arrayList != null)
			{
				foreach (object item in arrayList)
				{
					if (item is string && (string)item != "")
					{
						Hide.Add((string)item);
					}
				}
			}
			Dictionary<string, object> dictionary = Get<Dictionary<string, object>>(values, "sourceActivityNames");
			if (dictionary != null)
			{
				foreach (KeyValuePair<string, object> item2 in dictionary)
				{
					string text4 = item2.Value as string;
					if (text4 != null && item2.Key.Length <= 128 && text4.Length <= 128)
					{
						SourceActivityNames[item2.Key] = text4;
					}
				}
			}
			Dictionary<string, object> dictionary2 = Get<Dictionary<string, object>>(values, "names");
			if (dictionary2 == null)
			{
				return;
			}
			foreach (KeyValuePair<string, object> item3 in dictionary2)
			{
				if (item3.Value is string)
				{
					Names[item3.Key] = (string)item3.Value;
				}
			}
		}

		private static T Get<T>(Dictionary<string, object> values, string key) where T : class
		{
			object value;
			if (!values.TryGetValue(key, out value))
			{
				return null;
			}
			return value as T;
		}

		private static bool Get(Dictionary<string, object> values, string key, bool fallback)
		{
			object value;
			if (!values.TryGetValue(key, out value) || !(value is bool))
			{
				return fallback;
			}
			return (bool)value;
		}

		private static int Get(Dictionary<string, object> values, string key, int fallback)
		{
			object value;
			if (!values.TryGetValue(key, out value) || !(value is int))
			{
				return fallback;
			}
			return (int)value;
		}
	}
}
