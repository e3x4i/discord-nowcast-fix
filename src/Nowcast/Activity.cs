using System;
using System.Collections.Generic;

namespace Nowcast
{
	internal static class Activity
	{
		public static bool UseLinks = true;

		public static Dictionary<string, object> Build(Track track, long? startedAt, Settings settings, string lyric = null)
		{
			return BuildWithImage(track, startedAt, settings, Image(track, settings), lyric);
		}

		internal static Dictionary<string, object> BuildWithImage(Track track, long? startedAt, Settings settings, string image, string lyric = null, Track original = null)
		{
			string name = track.Source.Name;
			string state = ((track.Artist != "") ? track.Artist : name);
			Dictionary<string, object> dictionary = new Dictionary<string, object>
			{
				{
					"type",
					track.Source.IsVideo ? 3 : 2
				},
				{ "instance", false }
			};
			if (settings.MusicType == "listening")
			{
				dictionary["type"] = 2;
			}
			else if (settings.MusicType == "watching")
			{
				dictionary["type"] = 3;
			}
			else if (settings.MusicType == "playing")
			{
				dictionary["type"] = 0;
			}
			if (settings.MusicActivityName(name) != null)
			{
				dictionary["name"] = settings.MusicActivityName(name);
			}
			switch (settings.InList)
			{
			case "artist":
				Lines(dictionary, track.Title, state, 1);
				break;
			case "title":
				Lines(dictionary, track.Title, state, 2);
				break;
			case "app":
				Lines(dictionary, track.Title, state, 0);
				break;
			default:
				if (track.Source.ClientId != null && settings.ClientIdFor(track.Source) == track.Source.ClientId)
				{
					Lines(dictionary, track.Title, state, 0);
				}
				else
				{
					Lines(dictionary, (track.Artist != "") ? (track.Artist + " — " + track.Title) : track.Title, name, 1);
				}
				break;
			}
			string text = (string)dictionary["state"];
			if (!track.IsPlaying)
			{
				dictionary["state"] = Limit(text + " · " + Text.Paused);
			}
			Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
			if (image != null)
			{
				dictionary2["large_image"] = image;
				if (!settings.HideAlbum && track.Album != "")
				{
					dictionary2["large_text"] = Limit(track.Album);
				}
			}
			if (lyric != null && track.IsPlaying)
			{
				if (dictionary2.ContainsKey("large_image"))
				{
					dictionary2["large_text"] = Limit(lyric);
				}
				else
				{
					dictionary["state"] = Limit(lyric);
				}
			}
			if (dictionary2.Count > 0)
			{
				dictionary["assets"] = dictionary2;
			}
			if (startedAt.HasValue && track.IsPlaying)
			{
				Dictionary<string, object> dictionary3 = new Dictionary<string, object> { { "start", startedAt.Value } };
				if (track.Duration > 0.0 && (int)dictionary["type"] != 0)
				{
					dictionary3["end"] = startedAt.Value + (long)(track.Duration * 1000.0);
				}
				dictionary["timestamps"] = dictionary3;
			}
			Dictionary<string, object> dictionary4 = Button(original ?? track);
			dictionary["buttons"] = new Dictionary<string, object>[1] { dictionary4 };
			string text2 = (string)dictionary4["url"];
			if (UseLinks && text2.Length <= 256)
			{
				dictionary["details_url"] = text2;
				if (dictionary2.ContainsKey("large_image"))
				{
					dictionary2["large_url"] = text2;
				}
			}
			return dictionary;
		}

		internal static void ApplyButtons(Dictionary<string, object> activity, Settings settings)
		{
			List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
			if (!settings.LocalPro)
			{
				list.Add(new Dictionary<string, object>
				{
					{ "label", "Получить Nowcast" },
					{ "url", "https://github.com/e3x4i/discord-nowcast-fix" }
				});
			}
			string[][] array = ((!settings.LocalPro) ? new string[1][] { new string[2] { settings.Button2Label, settings.Button2Url } } : new string[2][]
			{
				new string[2] { settings.Button1Label, settings.Button1Url },
				new string[2] { settings.Button2Label, settings.Button2Url }
			});
			foreach (string[] array2 in array)
			{
				if (!string.IsNullOrWhiteSpace(array2[0]) || !string.IsNullOrWhiteSpace(array2[1]))
				{
					Preset.ValidateButton(array2[0], array2[1]);
					list.Add(new Dictionary<string, object>
					{
						{
							"label",
							array2[0]
						},
						{
							"url",
							array2[1]
						}
					});
				}
			}
			if (list.Count == 0)
			{
				activity.Remove("buttons");
			}
			else
			{
				activity["buttons"] = list.ToArray();
			}
		}

		public static Dictionary<string, object> Own(string type, string title, string line2, long startedAt, string image, string activityName = null)
		{
			Dictionary<string, object> dictionary = new Dictionary<string, object>
			{
				{
					"type",
					(!(type == "playing")) ? ((type == "watching") ? 3 : 2) : 0
				},
				{ "instance", false }
			};
			if (activityName != null)
			{
				dictionary["name"] = activityName;
			}
			dictionary["buttons"] = new Dictionary<string, object>[1]
			{
				new Dictionary<string, object>
				{
					{ "label", "Получить Nowcast" },
					{ "url", "https://github.com/e3x4i/discord-nowcast-fix" }
				}
			};
			dictionary["details"] = Limit(title);
			if (line2.Trim() != "")
			{
				dictionary["state"] = Limit(line2);
			}
			dictionary["status_display_type"] = 0;
			dictionary["timestamps"] = new Dictionary<string, object> { { "start", startedAt } };
			if (UseLinks)
			{
				dictionary["details_url"] = "https://github.com/e3x4i/discord-nowcast-fix";
			}
			if (image != null)
			{
				Dictionary<string, object> dictionary2 = new Dictionary<string, object> { { "large_image", image } };
				if (UseLinks)
				{
					dictionary2["large_url"] = "https://github.com/e3x4i/discord-nowcast-fix";
				}
				dictionary["assets"] = dictionary2;
			}
			return dictionary;
		}

		public static string Image(Track track, Settings settings, MediaEdit edit = null)
        {
            if (edit != null && edit.PictureUrl != null) return edit.PictureUrl;
            if (edit != null && edit.UseLocalPicture)
            {
                var local = Covers.FindFile(Settings.FallbackPicturePath);
                if (local != null) return local;
            }
			if (settings.CoverSource == "none")
			{
				return null;
			}
			string text = (settings.Covers ? Covers.Find(track, settings) : null);
			if (text != null)
			{
				return text;
			}
			string text2 = Covers.FindFile(Settings.FallbackPicturePath);
			if (text2 != null)
			{
				return text2;
			}
			if (!(settings.Image != ""))
			{
				return null;
			}
			return settings.Image;
		}

		private static void Lines(Dictionary<string, object> activity, string details, string state, int inList)
		{
			activity["details"] = Limit(details);
			activity["state"] = Limit(state);
			activity["status_display_type"] = inList;
		}

		internal static Dictionary<string, object> Button(Track track)
		{
			string text = ((track.Source.Name == "Twitch" && track.Artist != "") ? track.Artist : (track.Artist + " " + track.Title));
			bool flag = track.Source.Search != null;
			string text2 = "Найти в " + (flag ? track.Source.Name : "YouTube");
			string text3 = (flag ? track.Source.Search : "https://www.youtube.com/results?search_query=");
			text = text.Trim();
			string text4 = Uri.EscapeDataString(text);
			while (text3.Length + text4.Length > 512 && text.Length > 1)
			{
				text = Cut(text, text.Length * 9 / 10).TrimEnd();
				text4 = Uri.EscapeDataString(text);
			}
			string value = text3 + text4;
			return new Dictionary<string, object>
			{
				{
					"label",
					Limit(text2, 32)
				},
				{ "url", value }
			};
		}

		private static string Limit(string text, int max = 128)
		{
			text = text.Trim();
			if (text.Length > max)
			{
				text = Cut(text, max - 1) + "…";
			}
			while (text.Length < 2)
			{
				text += "⠀";
			}
			return text;
		}

		private static string Cut(string text, int length)
		{
			if (length < text.Length && length > 0 && char.IsHighSurrogate(text[length - 1]))
			{
				length--;
			}
			return text.Substring(0, length);
		}
	}
}
