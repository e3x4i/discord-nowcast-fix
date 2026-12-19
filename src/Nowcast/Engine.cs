using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;

namespace Nowcast
{
	internal class Engine
	{
		internal sealed class Trial
		{
			public readonly Settings Settings;

			public readonly string Picture;

			public Trial(Settings settings, string picture)
			{
				Settings = settings;
				Picture = picture;
			}
		}

		private sealed class MusicClock
		{
			public string Key;

			public long? Start;

			public double Paused;

			public bool Playing;
		}

		internal sealed class PreviewSnapshot
		{
			public readonly Track Track, Original;
            public readonly object Selection;
            public readonly MediaEdit Edit;

			public readonly string Image;

			public readonly string Lyric;

			public PreviewSnapshot(Track original, Track track, object selection, MediaEdit edit, string image, string lyric)
			{
				Track = track;
                Original = original;
                Selection = selection;
                Edit = edit;
				Image = image;
				Lyric = lyric;
			}
		}

		internal readonly UsageTime Usage = new UsageTime();

		private readonly Discord discord = new Discord();

		private readonly AutoResetEvent wake = new AutoResetEvent(false);

		private readonly FileSystemWatcher watcher;

		private Thread thread;

		private volatile bool stopping;

		private volatile bool reload;

		private Settings settings;

		private Settings persisted;

		private DateTime nextMediaTry;

		private bool mediaReady;

		private string mediaError;

		private volatile Trial trial;

		private DateTime? beforeTrialPause;

		private readonly Automation automation = new Automation();

		private Trial previousTrial;

		private string ownPicture;

		private volatile string pinnedMusicSource;
		private string selectedMusicKey, selectedMusicApp, selectedMusicSource;

		private volatile MusicClock musicClock;

		public volatile bool InterfaceOpen;

		private string sentKey;
        private MediaEdit sentEdit;
        private string sentTitle;
        private MediaEdit mediaEdit;
        internal readonly TitleRules TitleRules = new TitleRules(Path.Combine(Log.Folder, "title-rules.json"));

		private long? sentStart;

		private long sentDuration;

		private string timelineKey;

		private double timelinePosition;

		private long timelineUpdated;

		private bool timelinePlaying;

		private long? timelineStart;

		private double timelinePausedPosition;

		internal static Func<long> TimelineNow = () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

		private bool? sentPlaying;

		private string sentImage;

		private string sentLyric;

		private DateTime sentAt = DateTime.MinValue;

		private DateTime nextConnect = DateTime.MinValue;

		private DateTime? resendAt;

		private string shownKey;

		private string ownKey;

		private long ownStart;

		private string seenKey;

		private DateTime seenAt;

		private volatile PreviewSnapshot preview;

		internal Discord.UserProfile DiscordUser
		{
			get
			{
				return discord.CurrentUser;
			}
		}

		internal Settings ActiveSettings
		{
			get
			{
				return settings;
			}
		}

		public bool IsTrying
		{
			get
			{
				return trial != null;
			}
		}

		internal Trial ActiveTrial
		{
			get
			{
				return trial;
			}
		}

		public Track MusicTrack { get; private set; }

		internal string PinnedMusicSource
		{
			get
			{
				return pinnedMusicSource;
			}
		}

		public DateTime HiddenUntil { get; private set; }

		public string Status { get; private set; }

		public List<Track> Sessions { get; private set; }

		internal PreviewSnapshot Preview
		{
			get
			{
				return preview;
			}
		}

		public Settings Settings
		{
			get
			{
				return settings;
			}
		}

		public string DiscordState
		{
			get
			{
				if (discord.IsConnected)
				{
					return "connected, application " + discord.ClientId;
				}
				return "not connected" + ((discord.LastMiss != null) ? (": " + discord.LastMiss) : "");
			}
		}

		public event Action Changed;

        internal bool EditMedia(object selection, MediaEdit edit)
        {
            var snapshot = preview;
            if (snapshot == null || selection == null || snapshot.Selection != selection) return false;
            Volatile.Write(ref mediaEdit, edit);
            wake.Set();
            return true;
        }

        internal void RefreshMedia() { wake.Set(); }

		public void Try(Settings value, string picture)
		{
			if (trial == null)
			{
				beforeTrialPause = HiddenUntil;
			}
			trial = new Trial(value, picture);
			wake.Set();
		}

		public void EndTrial()
		{
			trial = null;
			RestoreTrialPause();
			wake.Set();
		}

		public void RestoreTrialPause()
		{
			if (beforeTrialPause.HasValue)
			{
				HiddenUntil = beforeTrialPause.Value;
				beforeTrialPause = null;
			}
		}

		public void Reload()
		{
			reload = true;
			wake.Set();
		}

		internal void PinMusicSource(string source)
		{
			source = string.IsNullOrWhiteSpace(source) ? null : source;
			Settings saved = Settings.Load();
			saved.PinnedMusicSource = source;
			saved.Save();
			pinnedMusicSource = source;
			Reload();
		}

		internal double MusicPosition(Track track)
		{
			MusicClock musicClock = this.musicClock;
			if (track == null)
			{
				return 0.0;
			}
			if (musicClock == null || musicClock.Key != track.Key)
			{
				return Math.Max(0.0, track.Position);
			}
			double num = ((musicClock.Playing && musicClock.Start.HasValue) ? Math.Max(0.0, (double)(TimelineNow() - musicClock.Start.Value) / 1000.0) : musicClock.Paused);
			if (!(track.Duration > 0.0))
			{
				return num;
			}
			return Math.Min(track.Duration, num);
		}

		public Engine()
		{
			settings = (persisted = Settings.Load());
			pinnedMusicSource = persisted.PinnedMusicSource;
			Status = Text.Starting;
			Sessions = new List<Track>();
			watcher = new FileSystemWatcher(Log.Folder, "config.json");
			watcher.Changed += delegate
			{
				reload = true;
				wake.Set();
			};
			watcher.Created += delegate
			{
				reload = true;
				wake.Set();
			};
			watcher.EnableRaisingEvents = true;
			Covers.Ready += () =>
			{
				wake.Set();
			};
			Lyrics.Ready += () =>
			{
				wake.Set();
			};
		}

		public void Start()
		{
			thread = new Thread(Loop)
			{
				IsBackground = true,
				Name = "engine"
			};
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
		}

		public void Stop()
		{
			stopping = true;
			wake.Set();
			if (thread != null)
			{
				thread.Join(5000);
			}
			Usage.Flush();
			watcher.Dispose();
		}

		public void Hide(TimeSpan time)
		{
			HiddenUntil = DateTime.Now + time;
			Usage.Sample(null);
			wake.Set();
		}

		public void Show()
		{
			HiddenUntil = DateTime.MinValue;
			wake.Set();
		}

		private void Loop()
		{
			string text = null;
			while (!stopping)
			{
				try
				{
					Tick();
					text = null;
				}
				catch (Exception ex)
				{
					string text2 = ex.ToString();
					if (text2 != text)
					{
						Log.Write("Error: " + text2);
					}
					text = text2;
				}
				wake.WaitOne(1000);
			}
			if (discord.IsConnected)
			{
				try
				{
					discord.SetActivity(null);
				}
				catch (Exception)
				{
				}
			}
			discord.Dispose();
		}

		private void Tick()
		{
			if (reload)
			{
				reload = false;
				this.settings = (persisted = Settings.Load());
				pinnedMusicSource = persisted.PinnedMusicSource;
				automation.Invalidate();
				sentKey = null;
				Log.Write("Settings reloaded");
			}
			Trial trial = this.trial;
			bool flag = DateTime.Now < HiddenUntil;
			if (flag && !InterfaceOpen && sentKey == "none" && trial == null)
			{
				return;
			}
			this.settings = ((trial == null) ? persisted : trial.Settings);
			ownPicture = ((trial == null) ? Settings.OwnPicturePath : trial.Picture);
			if (trial != previousTrial)
			{
				sentKey = null;
				ownKey = null;
				previousTrial = trial;
			}
			List<Track> sessions = new List<Track>();
			if ((!flag || InterfaceOpen) && (mediaReady || DateTime.UtcNow >= nextMediaTry))
			{
				try
				{
					if (!mediaReady)
					{
						Media.Open();
					}
					sessions = Media.Read(this.settings);
					mediaReady = true;
					mediaError = null;
				}
				catch (Exception e)
				{
					string text = Describe(Unwrap(e));
					if (text != mediaError)
					{
						Log.Write("Media sessions unavailable: " + text);
					}
					mediaError = text;
					mediaReady = false;
					nextMediaTry = DateTime.UtcNow.AddSeconds(30.0);
				}
			}
			MusicTrack = Pick(sessions, true);
			selectedMusicKey = MusicTrack == null ? null : MusicTrack.Key;
			selectedMusicApp = MusicTrack == null ? null : MusicTrack.App;
			selectedMusicSource = MusicTrack == null ? null : MusicTrack.Source.Name;
			if (SourceSelection.UseApplications(this.settings, pinnedMusicSource, MusicTrack, trial != null, flag))
			{
				Settings automatic = automation.Resolve(this.settings);
				if (automatic != this.settings)
				{
					this.settings = automatic;
					ownPicture = automation.Picture;
				}
			}
			if (MusicTrack != null)
			{
				long? start = StartFor(MusicTrack);
				musicClock = new MusicClock
				{
					Key = MusicTrack.Key,
					Start = start,
					Playing = MusicTrack.IsPlaying,
					Paused = ((MusicTrack.IsPlaying || !start.HasValue) ? MusicTrack.Position : timelinePausedPosition)
				};
			}
			else
			{
				musicClock = null;
			}
			bool flag2 = DateTime.Now < HiddenUntil;
			bool flag3 = !flag2 && this.settings.ShowsOwn;
			Track track = ((flag2 | flag3) ? null : Pick(sessions));
			PreviewSnapshot previewSnapshot = preview;
			bool flag4 = previewSnapshot != null && previewSnapshot.Original != null && track != null && previewSnapshot.Original.Key == track.Key;
            object selection = track == null ? null : flag4 ? previewSnapshot.Selection : new object();
            MediaEdit edit = Volatile.Read(ref mediaEdit);
            if (edit != null && edit.Selection != selection)
            {
                Interlocked.CompareExchange(ref mediaEdit, null, edit);
                edit = null;
            }
            Track display = track;
            if (track != null) display = edit == null ? track.WithMetadata(TitleRules.Clean(track), track.Artist, track.Album) : edit.Apply(track);
            if (display != null && MusicTrack != null && display.Key == MusicTrack.Key) MusicTrack = display;
			preview = new PreviewSnapshot(track, display, selection, edit, flag4 ? previewSnapshot.Image : null, (flag4 && this.settings.Lyrics) ? previewSnapshot.Lyric : null);
			if (!flag3)
			{
				ownKey = null;
			}
			Sessions = sessions;
			if (discord.IsConnected && !discord.IsAlive)
			{
				Log.Write("Discord closed the connection");
				discord.Dispose();
				nextConnect = DateTime.Now;
			}
			string text2;
			if (flag3)
			{
				text2 = this.settings.OwnClientIdFor();
			}
			else
			{
				text2 = ((track != null) ? this.settings.ClientIdFor(track.Source) : (discord.ClientId ?? this.settings.ClientId));
			}
			string text3;
			if (flag3)
			{
				text3 = this.settings.ActivityNameOverride;
			}
			else
			{
				text3 = ((track == null) ? null : this.settings.MusicActivityName(track.Source.Name));
			}
			if (discord.IsConnected && (discord.ClientId != text2 || discord.ActivityName != text3))
			{
				string text4;
				if (flag3)
				{
					text4 = "one's own status";
				}
				else
				{
					text4 = ((track != null) ? track.Source.Name : "settings changed");
				}
				Log.Write("Switching Discord activity connection: " + text4);
				discord.Dispose();
				nextConnect = DateTime.Now;
			}
			if (!discord.IsConnected && DateTime.Now >= nextConnect)
			{
				if (discord.Connect(text2, text3))
				{
					sentKey = null;
					resendAt = DateTime.Now.AddSeconds(10.0);
				}
				else
				{
					nextConnect = DateTime.Now.AddSeconds(3.0);
				}
			}
			Engine engine = this;
			string status;
			if (discord.IsConnected)
			{
				if (flag2)
				{
					status = "Публикация приостановлена";
				}
				else if (flag3)
				{
					status = string.Format(Text.OwnShown, this.settings.OwnTitle.Trim());
				}
				else if (track != null)
				{
					status = Describe(display);
				}
				else
				{
					status = (mediaReady ? Text.NothingPlaying : Text.MediaUnavailable);
				}
			}
			else
			{
				status = (discord.IsDenied ? Text.DiscordElevated : Text.DiscordOff);
			}
			engine.Report(status);
			bool flag5 = !this.settings.RuntimeActivityPaused && (this.settings.OwnTiming != "music" || (MusicTrack != null && MusicTrack.IsPlaying));
			UsageTime usage = Usage;
			string source;
			if (!discord.IsConnected | flag2)
			{
				source = null;
			}
			else if (flag3)
			{
				if (flag5)
				{
					source = ((trial != null || persisted.ShowsOwn) ? "Свой статус" : (automation.SourceName ?? "Свой статус"));
				}
				else
				{
					source = null;
				}
			}
			else
			{
				source = ((track != null && track.IsPlaying) ? track.Source.Name : null);
			}
			usage.Sample(source);
			if (!discord.IsConnected)
			{
				return;
			}
			if (flag3)
			{
				Own();
				return;
			}
			string text5 = ((track == null) ? "none" : track.Key);
			if (track != null && seenKey != text5)
			{
				seenKey = text5;
				seenAt = DateTime.Now;
			}
			string text6 = ((track == null) ? null : Activity.Image(track, this.settings, edit));
			long? num = ((track == null) ? ((long?)null) : StartFor(track));
			bool? flag6 = ((track == null) ? ((bool?)null) : new bool?(track.IsPlaying));
			bool flag7 = TimingChanged(track, num);
			bool flag8 = resendAt.HasValue && DateTime.Now >= resendAt.Value;
			bool flag9 = text5 == sentKey && track != null && text6 != sentImage;
			string text7 = null;
			if (track != null && this.settings.Lyrics && track.IsPlaying && num.HasValue && !track.Source.IsVideo)
			{
				text7 = Lyrics.Line(Lyrics.Find(track), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - num.Value);
			}
			preview = new PreviewSnapshot(track, display, selection, edit, text6, text7);
			bool flag10 = text5 == sentKey && track != null && text7 != sentLyric;
			if (!((text5 != sentKey || flag6 != sentPlaying || sentTitle != (display == null ? null : display.Title) || sentEdit != edit) | flag7 | flag8 | flag9 | flag10) || (DateTime.Now - sentAt).TotalSeconds < 4.0)
			{
				return;
			}
			if (flag8)
			{
				resendAt = null;
			}
			try
			{
				if (track == null)
				{
					discord.SetActivity(null);
					Log.Write("Status cleared");
				}
				else
				{
					Dictionary<string, object> dictionary = Activity.BuildWithImage(display, num, this.settings, text6, text7, track);
					if (discord.SetActivity(dictionary) != null && Activity.UseLinks)
					{
						Activity.UseLinks = false;
						dictionary = Activity.BuildWithImage(display, num, this.settings, text6, text7, track);
						discord.SetActivity(dictionary);
					}
					if (!flag10 || !(text5 == sentKey) || flag6 != sentPlaying || flag7 || flag8 || flag9)
					{
						Log.Write("Status: " + Describe(track) + (dictionary.ContainsKey("assets") ? "" : " (no cover)") + ((text5 != sentKey && seenKey == text5) ? (" [" + (int)(DateTime.Now - seenAt).TotalMilliseconds + " ms after the track was seen]") : ""));
					}
				}
				shownKey = ((track == null) ? null : text5);
				sentKey = text5;
				sentImage = text6;
                sentEdit = edit;
                sentTitle = display == null ? null : display.Title;
				sentLyric = text7;
				sentStart = num;
				sentDuration = DurationMillis(track);
				sentPlaying = flag6;
				sentAt = DateTime.Now;
			}
			catch (Exception ex)
			{
				Log.Write("Lost Discord: " + ex.Message);
				discord.Dispose();
				nextConnect = DateTime.Now.AddSeconds(5.0);
			}
		}

		private void Own()
		{
			string text = settings.OwnTitle.Trim();
			string text2 = "own|" + settings.ActivityNameOverride + "|" + settings.OwnType + "|" + text + "|" + settings.OwnLine2.Trim() + "|" + settings.OwnMinutes + "|" + settings.OwnTiming + "|" + settings.OwnDuration + "|" + settings.OwnPosition;
			if (text2 != ownKey)
			{
				ownKey = text2;
				ownStart = settings.RuntimeActivityStartedAt ?? (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - ((settings.OwnTiming == "manual") ? ((long)settings.OwnPosition * 1000L) : ((long)settings.OwnMinutes * 60000L)));
			}
			string text3 = (string.IsNullOrEmpty(ownPicture) ? null : Covers.FindFile(ownPicture));
			if (settings.RuntimeActivityStartedAt.HasValue)
			{
				ownStart = settings.RuntimeActivityStartedAt.Value;
			}
			Track musicTrack = MusicTrack;
			long? start;
			if (settings.OwnTiming == "music")
			{
				start = ((musicTrack == null) ? ((long?)null) : StartFor(musicTrack));
			}
			else
			{
				start = ownStart;
			}
			double num;
			if (settings.OwnTiming == "manual")
			{
				num = settings.OwnDuration;
			}
			else
			{
				num = ((settings.OwnTiming == "music" && musicTrack != null) ? musicTrack.Duration : 0.0);
			}
			bool playing = !settings.RuntimeActivityPaused && (settings.OwnTiming != "music" || (musicTrack != null && musicTrack.IsPlaying));
			string text4 = "|" + ((musicTrack == null || settings.OwnTiming != "music") ? "" : musicTrack.Key) + "|" + playing + "|" + num;
			text2 += text4;
			bool flag = start.HasValue != sentStart.HasValue || (start.HasValue && sentStart.HasValue && Math.Abs(start.Value - sentStart.Value) > 3000);
			bool flag2 = resendAt.HasValue && DateTime.Now >= resendAt.Value;
			if (!((text2 != sentKey || text3 != sentImage) | flag2 | flag) || (DateTime.Now - sentAt).TotalSeconds < 4.0)
			{
				return;
			}
			if (flag2)
			{
				resendAt = null;
			}
			try
			{
				Dictionary<string, object> activity = OwnActivity(settings, text, text3, start, num, playing);
				if (discord.SetActivity(activity) != null && Activity.UseLinks)
				{
					Activity.UseLinks = false;
					discord.SetActivity(OwnActivity(settings, text, text3, start, num, playing));
				}
				Log.Write("Status: own, " + text + ((text3 != null) ? "" : " (no picture)"));
				shownKey = null;
				sentKey = text2;
				sentImage = text3;
				sentStart = start;
				sentDuration = (long)(num * 1000.0);
				sentPlaying = null;
				sentAt = DateTime.Now;
			}
			catch (Exception ex)
			{
				Log.Write("Lost Discord: " + ex.Message);
				discord.Dispose();
				nextConnect = DateTime.Now.AddSeconds(5.0);
			}
		}

		internal static Dictionary<string, object> OwnActivity(Settings value, string title, string image, long? start, double duration, bool playing)
		{
			Dictionary<string, object> dictionary = Activity.Own(value.OwnType, title, value.OwnLine2, start.GetValueOrDefault(), image, value.ActivityNameOverride);
			Activity.ApplyButtons(dictionary, value);
			if (value.LocalPro)
			{
				dictionary.Remove("details_url");
			}
			object value2;
			if (dictionary.TryGetValue("assets", out value2))
			{
				Dictionary<string, object> dictionary2 = (Dictionary<string, object>)value2;
				dictionary2.Remove("large_url");
				string text = (value.LocalPro ? (value.OwnImageUrl ?? "").Trim() : "https://github.com/e3x4i/discord-nowcast-fix");
				if (Activity.UseLinks && text.Length > 0)
				{
					Preset.ValidateButton("Изображение", text);
					dictionary2["large_url"] = text;
				}
			}
			if (!start.HasValue || !playing)
			{
				dictionary.Remove("timestamps");
			}
			else if (duration > 0.0 && value.OwnType != "playing")
			{
				((Dictionary<string, object>)dictionary["timestamps"])["end"] = start.Value + (long)(duration * 1000.0);
			}
			return dictionary;
		}

		private Track Pick(List<Track> sessions, bool includePaused = false)
		{
			return SourceSelection.Pick(sessions, settings, pinnedMusicSource, selectedMusicKey, includePaused, selectedMusicApp, selectedMusicSource);
		}

		private bool IsHidden(Track track)
		{
			return settings.Hides(track.App, track.Source.Name);
		}

		private long? StartFor(Track track)
		{
			long num = TimelineNow();
			bool flag = track.Key == timelineKey;
			bool flag2 = flag && track.IsPlaying == timelinePlaying;
			bool flag3 = !flag || track.Position != timelinePosition;
			if (track.Duration <= 0.0 && track.Position <= 0.0 && track.UpdatedAt == 0L)
			{
				if (flag2 && timelineStart.HasValue)
				{
					return timelineStart;
				}
				timelineKey = track.Key;
				timelinePlaying = track.IsPlaying;
				timelinePosition = track.Position;
				timelineUpdated = track.UpdatedAt;
				timelineStart = null;
				return null;
			}
			if (flag2 && timelineStart.HasValue && !flag3)
			{
				timelineUpdated = track.UpdatedAt;
				return timelineStart;
			}
			long updatedAt = ((flag && track.UpdatedAt == timelineUpdated) ? 0 : track.UpdatedAt);
			long num3;
			if (flag && !flag2 && timelineStart.HasValue && !flag3)
			{
				double num2 = (timelinePlaying ? ((double)Math.Max(0L, num - timelineStart.Value) / 1000.0) : timelinePausedPosition);
				if (track.Duration > 0.0)
				{
					num2 = Math.Min(num2, track.Duration);
				}
				num3 = num - (long)(num2 * 1000.0);
			}
			else
			{
				num3 = StartedAt(track, updatedAt, num);
			}
			if (flag2 && track.IsPlaying && timelineStart.HasValue && Math.Abs(num3 - timelineStart.Value) <= 1500)
			{
				num3 = timelineStart.Value;
			}
			timelineKey = track.Key;
			timelinePlaying = track.IsPlaying;
			timelinePosition = track.Position;
			timelineUpdated = track.UpdatedAt;
			timelineStart = num3;
			if (!track.IsPlaying)
			{
				timelinePausedPosition = (double)Math.Max(0L, num - num3) / 1000.0;
			}
			return timelineStart;
		}

		internal bool TimingChanged(Track track, long? start)
		{
			if (start.HasValue != sentStart.HasValue)
			{
				return true;
			}
			if (!start.HasValue)
			{
				return false;
			}
			long num = DurationMillis(track);
			if (Math.Abs(start.Value - sentStart.Value) <= 3000 && num == 0 == (sentDuration == 0))
			{
				return Math.Abs(num - sentDuration) >= 1000;
			}
			return true;
		}

		private static long DurationMillis(Track track)
		{
			if (track != null && !(track.Duration <= 0.0))
			{
				return (long)(track.Duration * 1000.0);
			}
			return 0L;
		}

		private static long StartedAt(Track track, long updatedAt, long now)
		{
			double num = track.Position * 1000.0;
			if (track.IsPlaying && updatedAt > 0)
			{
				num += (double)Math.Max(0L, now - updatedAt);
			}
			if (track.Duration > 0.0)
			{
				num = Math.Min(num, track.Duration * 1000.0);
			}
			return now - (long)num;
		}

		public static string Describe(Track track)
		{
			return ((track.Artist != "") ? (track.Artist + " — " + track.Title) : track.Title) + " · " + track.Source.Name;
		}

		private static Exception Unwrap(Exception e)
		{
			while ((e is AggregateException || e is TargetInvocationException) && e.InnerException != null)
			{
				e = e.InnerException;
			}
			return e;
		}

		private static string Describe(Exception e)
		{
			return e.GetType().Name + " 0x" + e.HResult.ToString("X8") + ": " + e.Message;
		}

		private void Report(string status)
		{
			if (!(status == Status))
			{
				Status = status;
				Action action = Changed;
				if (action != null)
				{
					action();
				}
			}
		}
	}
}
