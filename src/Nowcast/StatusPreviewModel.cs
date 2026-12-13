using System.Collections.Generic;

namespace Nowcast
{
	internal sealed class StatusPreviewModel
	{
		public string Header;

		public string Details;

		public string State;

		public string Extra;

		public string Button;

		public string Member;

		public string Hint;

		public static StatusPreviewModel Music(Track track, Settings settings, bool hasImage, string lyric)
		{
			bool flag = track == null;
			if (flag)
			{
				track = new Track
				{
					App = "preview",
					Source = new SourceInfo
					{
						Name = "Nowcast",
						ClientId = "1568313886258757733"
					},
					Title = Text.PreviewTitle,
					Artist = Text.PreviewArtist,
					Album = Text.PreviewAlbum,
					IsPlaying = true
				};
			}
			Dictionary<string, object> dictionary = Activity.BuildWithImage(track, null, settings, hasImage ? "preview" : null, lyric);
			string text;
			if (settings.ClientId != "1568313886258757733")
			{
				text = Text.PreviewApplication;
			}
			else
			{
				text = ((track.Source.ClientId != null) ? track.Source.Name : "Nowcast");
			}
			text = settings.MusicActivityName(track.Source.Name) ?? text;
			StatusPreviewModel statusPreviewModel = From(dictionary, text);
			int num = (int)dictionary["status_display_type"];
			string previewMember = Text.PreviewMember;
			string text2 = Prefix((int)dictionary["type"]);
			string text3;
			switch (num)
			{
			default:
				text3 = text;
				break;
			case 2:
				text3 = statusPreviewModel.Details;
				break;
			case 1:
				text3 = statusPreviewModel.State;
				break;
			}
			statusPreviewModel.Member = previewMember + text2 + text3;
			statusPreviewModel.Hint = (flag ? Text.PreviewExample : Text.PreviewHint);
			return statusPreviewModel;
		}

		public static StatusPreviewModel Own(string type, string title, string line2, int minutes, bool hasImage, string activityName = null)
		{
			StatusPreviewModel statusPreviewModel = From(Activity.Own(type, string.IsNullOrWhiteSpace(title) ? Text.PreviewOwnTitle : title, line2, 0L, hasImage ? "preview" : null, activityName), activityName ?? "Nowcast");
			statusPreviewModel.Extra = string.Format("{0:00}:{1:00}:00", minutes / 60, minutes % 60);
			statusPreviewModel.Member = Text.PreviewMember + statusPreviewModel.Header;
			statusPreviewModel.Hint = Text.PreviewHint;
			return statusPreviewModel;
		}

		private static string Prefix(int type)
		{
			switch (type)
			{
			default:
				return Text.PreviewListening;
			case 3:
				return Text.PreviewWatching;
			case 0:
				return Text.PreviewPlaying;
			}
		}

		private static StatusPreviewModel From(Dictionary<string, object> activity, string app)
		{
			StatusPreviewModel statusPreviewModel = new StatusPreviewModel
			{
				Header = Prefix((int)activity["type"]) + app,
				Details = Read(activity, "details"),
				State = Read(activity, "state"),
				Extra = "",
				Button = ""
			};
			object value;
			if (activity.TryGetValue("assets", out value))
			{
				statusPreviewModel.Extra = Read((Dictionary<string, object>)value, "large_text");
			}
			if (activity.TryGetValue("buttons", out value))
			{
				Dictionary<string, object>[] array = (Dictionary<string, object>[])value;
				if (array.Length != 0)
				{
					statusPreviewModel.Button = Read(array[0], "label");
				}
			}
			return statusPreviewModel;
		}

		private static string Read(Dictionary<string, object> values, string key)
		{
			object value;
			if (!values.TryGetValue(key, out value))
			{
				return "";
			}
			return (string)value;
		}
	}
}
