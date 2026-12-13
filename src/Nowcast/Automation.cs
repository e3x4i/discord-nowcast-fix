using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace Nowcast
{
	internal sealed class Automation
	{
		private DateTime next;

		private Preset chosen;

		private string picture;

		private long? chosenStart;

		private bool chosenPaused;

		private readonly Dictionary<string, long> detectedStarts = new Dictionary<string, long>();

		internal Func<IEnumerable<string>, List<AppProcess>> ProcessReader = AppCatalog.Scan;

		internal string SourceName { get; private set; }

		public string Picture
		{
			get
			{
				return picture;
			}
		}

		internal void Invalidate()
		{
			next = DateTime.MinValue;
		}

		public Settings Resolve(Settings settings)
		{
			if (settings.ShowsOwn)
			{
				return settings;
			}
			if (DateTime.UtcNow >= next)
			{
				next = DateTime.UtcNow.AddSeconds(4.0);
				chosen = null;
				chosenStart = null;
				chosenPaused = false;
				SourceName = null;
				try
				{
					LibraryData libraryData = (File.Exists(Library.FilePath) ? new JavaScriptSerializer
					{
						MaxJsonLength = 40000000
					}.Deserialize<LibraryData>(File.ReadAllText(Library.FilePath)) : new LibraryData());
					foreach (AppRule application in libraryData.Applications)
					{
						if (!application.Enabled || string.IsNullOrWhiteSpace(application.Process))
						{
							continue;
						}
						string text = null;
						Process[] processesByName = Process.GetProcessesByName(application.Process);
						foreach (Process process in processesByName)
						{
							using (process)
							{
								try
								{
									if (text == null)
									{
										text = process.MainWindowTitle;
									}
								}
								catch (InvalidOperationException)
								{
								}
							}
						}
						if (text != null)
						{
							SourceName = application.Name;
							chosen = new Preset
							{
								Name = application.Name,
								Title = "Работает в " + application.Name,
								Line2 = ((text.Length > 128) ? text.Substring(0, 128) : text),
								Type = "playing"
							};
							break;
						}
					}
					if (chosen == null)
					{
						CatalogOptions options = AppCatalog.Read();
						CatalogApp[] array = AppCatalog.All.Where((CatalogApp a) => options.Enabled.Contains(a.Id)).ToArray();
						GameStateServer.Ensure(array.Any((CatalogApp a) => a.Id == "dota-2" || a.Id == "counter-strike-2"));
						if (array.Length != 0)
						{
							long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
							List<AppProcess> running = ProcessReader(array.SelectMany((CatalogApp a) => a.Processes));
							if (options.Enabled.Contains("mpd") && !Program.Offline)
							{
								MpdPlayback.Poll();
							}
							TruckTelemetry.Poll(from a in array
								where running.Any((AppProcess p) => a.Processes.Contains(p.Name, StringComparer.OrdinalIgnoreCase))
								select a.Id);
							Dictionary<string, DetailSnapshot> details = array.ToDictionary((CatalogApp a) => a.Id, (CatalogApp a) => DetailBridge.Read(a.Id, now));
							foreach (CatalogApp item in array.Where((CatalogApp a) => details[a.Id] != null && !running.Any((AppProcess p) => a.Processes.Contains(p.Name, StringComparer.OrdinalIgnoreCase))))
							{
								running.Add(new AppProcess
								{
									Name = item.Processes[0],
									Id = 0,
									StartedAt = ((details[item.Id].Started > 0) ? new long?(details[item.Id].Started) : ((long?)null))
								});
							}
							CatalogApp app = AppCatalog.Select(options, running);
							if (app != null)
							{
								SourceName = app.Name;
								chosen = AppCatalog.Presence(app);
								AppProcess appProcess = (from p in running
									where app.Processes.Contains(p.Name, StringComparer.OrdinalIgnoreCase)
									orderby p.Foreground descending, p.StartedAt ?? long.MaxValue
									select p).First();
								string key = app.Id + ":" + appProcess.Id;
								if (!detectedStarts.ContainsKey(key))
								{
									detectedStarts[key] = now;
								}
								chosenStart = appProcess.StartedAt ?? detectedStarts[key];
								DetailSnapshot detailSnapshot = details[app.Id];
								if (detailSnapshot != null)
								{
									chosen.Title = detailSnapshot.Title;
									chosen.Line2 = detailSnapshot.State;
									chosenPaused = detailSnapshot.Paused;
									if (detailSnapshot.Started > 0)
									{
										chosenStart = detailSnapshot.Started;
									}
								}
								else if (options.ShareWindowTitles && DetailBridge.CanShareTitle(app) && !string.IsNullOrWhiteSpace(appProcess.WindowTitle))
								{
									chosen.Line2 = DetailBridge.Clean(appProcess.WindowTitle);
								}
							}
							HashSet<string> alive = new HashSet<string>(array.SelectMany((CatalogApp a) => from p in running
								where a.Processes.Contains(p.Name, StringComparer.OrdinalIgnoreCase)
								select a.Id + ":" + p.Id));
							string[] array2 = detectedStarts.Keys.Where((string k) => !alive.Contains(k)).ToArray();
							foreach (string key2 in array2)
							{
								detectedStarts.Remove(key2);
							}
						}
					}
					if (chosen == null && settings.LocalPro)
					{
						ScheduleRule schedule = libraryData.Schedules.FirstOrDefault((ScheduleRule r) => r.Matches(DateTime.Now.Hour));
						if (schedule != null)
						{
							chosen = libraryData.Presets.FirstOrDefault((Preset p) => p.Id == schedule.PresetId);
						}
					}
					if (chosen != null)
					{
						chosen.Validate();
						picture = ((chosen.Picture == null) ? null : Path.Combine(Log.Folder, "automatic-picture"));
						if (picture != null)
						{
							byte[] array3 = Convert.FromBase64String(chosen.Picture);
							if (!File.Exists(picture) || !File.ReadAllBytes(picture).SequenceEqual(array3))
							{
								File.WriteAllBytes(picture, array3);
							}
						}
					}
				}
				catch (Exception ex2)
				{
					chosen = null;
					Log.Write("Automatic activity: " + ex2.Message);
				}
			}
			if (chosen == null)
			{
				return settings;
			}
			Settings settings2 = chosen.ApplyTo(new JavaScriptSerializer().Deserialize<Settings>(new JavaScriptSerializer().Serialize(settings)));
			settings2.RuntimeActivityStartedAt = chosenStart;
			settings2.RuntimeActivityPaused = chosenPaused;
			return settings2;
		}
	}
}
