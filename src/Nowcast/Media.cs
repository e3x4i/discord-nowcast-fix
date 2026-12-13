using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Nowcast
{
	internal static class Media
	{
		private const string Control = "Windows.Media.Control";

		private static Type managerType;

		private static Type sessionType;

		private static Type propertiesType;

		private static Type timelineType;

		private static Type playbackType;

		private static Type referenceType;

		private static Type streamType;

		private static object manager;

		private static readonly Dictionary<string, SourceInfo> sites = new Dictionary<string, SourceInfo>();

		private static readonly Dictionary<string, DateTime> lookAgainAt = new Dictionary<string, DateTime>();

		private static readonly Regex junk = new Regex("\\s*[(\\[](?:official\\s+)?(?:music\\s+|lyric\\s+)?(?:video|audio|visuali[sz]er|lyrics?)(?:\\s+video)?[)\\]]|\\s*[(\\[](?:hd|hq|4k|official|клип|премьера клипа|премьера)[)\\]]", RegexOptions.IgnoreCase);

		private static readonly Regex dashed = new Regex("^(.+?)\\s+[-–—]\\s+(.+)$");

		public static void Open()
		{
			managerType = WinRT.Type("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager", "Windows.Media.Control");
			sessionType = WinRT.Type("Windows.Media.Control.GlobalSystemMediaTransportControlsSession", "Windows.Media.Control");
			propertiesType = WinRT.Type("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties", "Windows.Media.Control");
			timelineType = WinRT.Type("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionTimelineProperties", "Windows.Media.Control");
			playbackType = WinRT.Type("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackInfo", "Windows.Media.Control");
			referenceType = WinRT.Type("Windows.Storage.Streams.IRandomAccessStreamReference", "Windows.Storage.Streams");
			streamType = WinRT.Type("Windows.Storage.Streams.IRandomAccessStreamWithContentType", "Windows.Storage.Streams");
			manager = WinRT.Await(managerType.GetMethod("RequestAsync").Invoke(null, null), managerType, 15000);
		}

		public static List<Track> Read(Settings settings)
		{
			List<Track> list = new List<Track>();
			if (manager == null)
			{
				Open();
			}
			object obj;
			IEnumerable enumerable;
			try
			{
				obj = WinRT.Call(manager, managerType, "GetCurrentSession");
				enumerable = (IEnumerable)WinRT.Call(manager, managerType, "GetSessions");
			}
			catch (Exception)
			{
				manager = null;
				throw;
			}
			string text = ((obj == null) ? null : ((string)WinRT.Get(obj, sessionType, "SourceAppUserModelId")));
			foreach (object item in enumerable)
			{
				try
				{
					object obj2 = WinRT.Await(WinRT.Call(item, sessionType, "TryGetMediaPropertiesAsync"), propertiesType, 3000);
					if (obj2 == null)
					{
						continue;
					}
					string text2 = ((string)WinRT.Get(obj2, propertiesType, "Artist")) ?? "";
					string text3 = ((string)WinRT.Get(obj2, propertiesType, "Title")) ?? "";
					if (!(text2 == "") || !(text3 == ""))
					{
						string text4 = ((string)WinRT.Get(item, sessionType, "SourceAppUserModelId")) ?? "";
						object target = WinRT.Call(item, sessionType, "GetPlaybackInfo");
						Track track = new Track
						{
							App = text4,
							Source = Sources.Resolve(text4, settings),
							Artist = text2,
							Title = text3,
							Album = (((string)WinRT.Get(obj2, propertiesType, "AlbumTitle")) ?? ""),
							IsPlaying = (WinRT.Get(target, playbackType, "PlaybackStatus").ToString() == "Playing"),
							IsCurrent = (text4 == text),
							Thumbnail = WinRT.Get(obj2, propertiesType, "Thumbnail")
						};
						if (track.Source.IsBrowser)
						{
							track.Source = Site(text4, text2, text3) ?? track.Source;
						}
						ReadTimeline(item, track);
						Repair(track);
						list.Add(track);
					}
				}
				catch (Exception)
				{
				}
			}
			return list;
		}

		private static SourceInfo Site(string app, string artist, string title)
		{
			string key = app + "|" + artist + "|" + title;
			SourceInfo value;
			if (sites.TryGetValue(key, out value))
			{
				return value;
			}
			DateTime value2;
			if (lookAgainAt.TryGetValue(key, out value2) && DateTime.Now < value2)
			{
				return null;
			}
			value = Sources.FromWindows(title, artist);
			if (sites.Count > 100)
			{
				sites.Clear();
			}
			if (lookAgainAt.Count > 100)
			{
				lookAgainAt.Clear();
			}
			if (value != null)
			{
				sites[key] = value;
			}
			else
			{
				lookAgainAt[key] = DateTime.Now.AddSeconds(5.0);
			}
			return value;
		}

		private static void ReadTimeline(object session, Track track)
		{
			try
			{
				object target = WinRT.Call(session, sessionType, "GetTimelineProperties");
				TimeSpan timeSpan = (TimeSpan)WinRT.Get(target, timelineType, "StartTime");
				TimeSpan timeSpan2 = (TimeSpan)WinRT.Get(target, timelineType, "EndTime");
				TimeSpan timeSpan3 = (TimeSpan)WinRT.Get(target, timelineType, "Position");
				DateTimeOffset dateTimeOffset = (DateTimeOffset)WinRT.Get(target, timelineType, "LastUpdatedTime");
				track.Position = (timeSpan3 - timeSpan).TotalSeconds;
				track.Duration = (timeSpan2 - timeSpan).TotalSeconds;
				track.UpdatedAt = ((dateTimeOffset.Year > 2000) ? dateTimeOffset.ToUnixTimeMilliseconds() : 0);
			}
			catch (Exception)
			{
				track.Position = (track.Duration = 0.0);
				track.UpdatedAt = 0L;
			}
		}

		private static void Repair(Track track)
		{
			string text = track.Artist.Trim();
			string text2 = junk.Replace(track.Title, "").Trim();
			if (text == "" && FilmPosters.Title(track) == null)
			{
				Match match = dashed.Match(text2);
				if (match.Success)
				{
					text = match.Groups[1].Value;
					text2 = match.Groups[2].Value;
				}
			}
			if ((Regex.IsMatch(text, "\\s*-\\s*Topic$", RegexOptions.IgnoreCase) || Regex.IsMatch(text, "VEVO$")) && track.Source.IsVideo && track.Source.Name == "YouTube")
			{
				track.Source = new SourceInfo
				{
					Name = track.Source.Name,
					Search = track.Source.Search,
					ClientId = track.Source.ClientId,
					IsBrowser = track.Source.IsBrowser
				};
			}
			text = Regex.Replace(text, "\\s*-\\s*Topic$", "", RegexOptions.IgnoreCase);
			text = Regex.Replace(text, "VEVO$", "");
			track.Artist = text.Trim();
			track.Title = text2;
		}

		public static byte[] ReadThumbnail(Track track)
		{
			if (track.Thumbnail == null)
			{
				return null;
			}
			using (Stream stream = WinRT.AsStream(WinRT.Await(WinRT.Call(track.Thumbnail, referenceType, "OpenReadAsync"), streamType, 5000)))
			{
				using (MemoryStream memoryStream = new MemoryStream())
				{
					stream.CopyTo(memoryStream);
					return (memoryStream.Length > 1) ? memoryStream.ToArray() : null;
				}
			}
		}
	}
}
