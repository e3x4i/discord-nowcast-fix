using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Nowcast
{
	internal sealed class BadgeSession : IDisposable
	{
		private readonly string folder;

		private readonly string helper;

		private readonly BadgeHistory history;

		private readonly object gate = new object();

		private readonly AutoResetEvent wake = new AutoResetEvent(false);

		private readonly Stopwatch clock = new Stopwatch();

		private Task worker;

		private volatile bool cancel;

		private volatile bool paused;

		private bool disposed;

		private volatile BadgeSnapshot snapshot = new BadgeSnapshot("idle", "Сессия не запущена", new string[0], new int[0], 0, 0, 0, 0.0, 0.0);

		internal Func<bool> DiscordRunning = IsDiscordRunning;

		internal Func<double> ReadElapsed;

		internal bool IsPaused
		{
			get
			{
				return paused;
			}
		}

		internal BadgeSnapshot Snapshot
		{
			get
			{
				return snapshot;
			}
		}

		internal bool Busy
		{
			get
			{
				lock (gate)
				{
					return worker != null && !worker.IsCompleted;
				}
			}
		}

		internal BadgeHistory History
		{
			get
			{
				return history;
			}
		}

		private double Elapsed
		{
			get
			{
				lock (gate)
				{
					return ReadElapsed();
				}
			}
		}

		internal string SessionsRoot
		{
			get
			{
				return Path.Combine(Path.GetTempPath(), "Nowcast-badges");
			}
		}

		internal BadgeSession(string folder)
		{
			this.folder = folder;
			ReadElapsed = () => clock.Elapsed.TotalSeconds;
			helper = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "Nowcast.BadgeHost.exe");
			Directory.CreateDirectory(folder);
			history = new BadgeHistory(folder);
		}

		internal static bool IsDiscordRunning()
		{
			string[] array = new string[4] { "Discord", "DiscordCanary", "DiscordPTB", "DiscordDevelopment" };
			for (int i = 0; i < array.Length; i++)
			{
				Process[] processesByName = Process.GetProcessesByName(array[i]);
				int num = 0;
				if (num < processesByName.Length)
				{
					using (processesByName[num])
					{
						return true;
					}
				}
			}
			return false;
		}

		internal static List<BadgeGame> SelectGames(IEnumerable<BadgeGame> all, BadgeOptions options, HashSet<string> past)
		{
			options.Validate();
			IEnumerable<BadgeGame> pool = all.Where(g => g != null && (!options.ExcludeAdult || !g.Adult) &&
                (g.IsRpc ? options.BetaEnabled && options.Method != "process" : options.Method != "rpc" && !string.IsNullOrWhiteSpace(g.Executable) && BadgeCatalogue.SafeRelativePath(g.Executable)==g.Executable));
			if (options.Hours)
			{
				pool = (from id in options.Selected
					select pool.FirstOrDefault((BadgeGame g) => g.Id == id) into g
					where g != null
					select g).ToArray();
			}
			else if (options.SkipHistory)
			{
				pool = pool.Where((BadgeGame g) => !past.Contains(g.Id));
			}
			return (from g in pool
				group g by g.Id into g
				select g.First()).Take(options.Hours ? 20 : options.Limit).ToList();
		}

		internal void Start(IEnumerable<BadgeGame> games, BadgeOptions options)
		{
			lock (gate)
			{
				if (disposed)
				{
					throw new ObjectDisposedException("BadgeSession");
				}
				if (worker != null && !worker.IsCompleted)
				{
					throw new InvalidOperationException("Сессия уже работает. Сначала останови её.");
				}
				if (!File.Exists(helper))
				{
					throw new FileNotFoundException("Не найден помощник активности. Выполни сборку Nowcast.", helper);
				}
				if (!DiscordRunning())
				{
					throw new InvalidOperationException("Запусти настольный Discord перед началом сессии.");
				}
				List<BadgeGame> selected = SelectGames(games, options, history.Copy());
				if (selected.Count == 0)
				{
					throw new InvalidOperationException("Нет подходящих игр: проверь выбор, фильтры и историю.");
				}
                BadgeOptions copy = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<BadgeOptions>(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(options));
				cancel = (paused = false);
				clock.Reset();
				clock.Start();
				snapshot = new BadgeSnapshot("starting", "Подготовка сессии", new string[0], new int[0], 0, selected.Count, 0, 0.0, copy.DurationMinutes * 60);
				worker = Task.Run(() =>
				{
					Run(selected, copy);
				});
			}
		}

		internal void Pause()
		{
			lock (gate)
			{
				if (worker == null || worker.IsCompleted)
				{
					return;
				}
				paused = true;
				clock.Stop();
			}
			wake.Set();
		}

		internal void Resume()
		{
			lock (gate)
			{
				if (worker == null || worker.IsCompleted)
				{
					return;
				}
				paused = false;
				clock.Start();
			}
			wake.Set();
		}

		internal Task StopAsync()
		{
			lock (gate)
			{
				if (disposed)
				{
					return worker ?? Task.FromResult(0);
				}
				cancel = true;
				paused = false;
				clock.Stop();
				wake.Set();
				return worker ?? Task.FromResult(0);
			}
		}

		private void Publish(string state, string message, List<Tuple<BadgeGame, BadgeChild>> active, int done, int total, int failed, BadgeOptions options)
		{
			double elapsed = Elapsed;
			snapshot = new BadgeSnapshot(state, message, active.Select((Tuple<BadgeGame, BadgeChild> x) => x.Item1.Name).ToArray(), active.Select((Tuple<BadgeGame, BadgeChild> x) => x.Item2.Id).ToArray(), done, total, failed, elapsed, (options.DurationMinutes == 0) ? 0.0 : Math.Max(0.0, (double)(options.DurationMinutes * 60) - elapsed));
		}

		private bool TimeUp(BadgeOptions options)
		{
			if (options.DurationMinutes > 0)
			{
				return Elapsed >= (double)(options.DurationMinutes * 60);
			}
			return false;
		}

		private void Run(List<BadgeGame> pending, BadgeOptions options)
		{
			string path = Path.Combine(SessionsRoot, Guid.NewGuid().ToString("N"));
			List<Tuple<BadgeGame, BadgeChild>> list = new List<Tuple<BadgeGame, BadgeChild>>();
			int num = 0;
			int num2 = 0;
			int count = pending.Count;
			bool flag = false;
			try
			{
				Directory.CreateDirectory(path);
				using (BadgeProcessGroup badgeProcessGroup = new BadgeProcessGroup())
				{
					int num3 = 0; int rotationIndex=0; var completedIds=new HashSet<string>();
					while (pending.Count > 0 && !cancel && !TimeUp(options))
					{
						HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
						List<BadgeGame> list2 = new List<BadgeGame>();
						foreach (BadgeGame item in pending.Skip(options.Hours ? rotationIndex % pending.Count : 0))
						{
							if (list2.Count < (options.Hours ? 1 : options.Parallel))
							{
								if (hashSet.Add(item.IsRpc ? "rpc:"+item.Id : Path.GetFileName(item.Executable)))
								{
									list2.Add(item);
								}
								continue;
							}
							break;
						}
						bool launchedAny=false; double num4 = 0.0; double hold=options.Hours ? options.RotationMinutes*60 : options.HoldSeconds+(options.Jitter ? num3%3+1 : 0);
						while (!cancel && !TimeUp(options))
						{
							if (paused)
							{
								KillBatch(badgeProcessGroup, list);
								Publish("paused", "Пауза · процессы остановлены", list, num, count, num2, options);
								while (paused && !cancel && !TimeUp(options))
								{
									wake.WaitOne(1000);
								}
								if (cancel || TimeUp(options))
								{
									break;
								}
							}
							if (list.Count == 0)
							{
								if (!DiscordRunning())
								{
									throw new InvalidOperationException("Discord закрыт. Сессия остановлена.");
								}
								foreach (BadgeGame item2 in list2)
								{
									if (cancel || paused)
									{
										break;
									}
									Process[] processesByName = (item2.IsRpc ? new Process[0] : Process.GetProcessesByName(Path.GetFileNameWithoutExtension(item2.Executable)));
									bool flag2 = processesByName.Length != 0;
									Process[] array = processesByName;
									for (int i = 0; i < array.Length; i++)
									{
										array[i].Dispose();
									}
									if (flag2)
									{
										num2++;
										Log.Write("Badge activity skipped: process already running for " + item2.Name);
										continue;
									}
									try
									{
										var launch=item2.IsRpc ? new BadgeGame {Id=item2.Id,Name=item2.Name,Executable="rpc\\"+item2.Id+".exe"} : item2;
                                    var child=badgeProcessGroup.Launch(launch,path,helper);
                                    try {if(item2.IsRpc)child.Rpc=new BadgeRpc(item2,child.Id);list.Add(Tuple.Create(item2,child));launchedAny=true;}
                                    catch {child.Dispose();throw;}
									}
									catch (Exception ex)
									{
										num2++;
										Log.Write("Badge helper: " + ex.Message);
										snapshot = new BadgeSnapshot("starting", ex.Message, new string[0], new int[0], num, count, num2, Elapsed, 0.0);
									}
								}
								if (paused)
								{
									continue;
								}
								if (list.Count == 0)
								{
									break;
								}
							}
							double elapsed = Elapsed;
							Publish("running", options.Hours ? "Накопление часов · выбранные игры" : ("Перебор игр · удержание " + options.HoldSeconds + " с"), list, num, count, num2, options);
							wake.WaitOne(500);
							double elapsed2 = Elapsed;
							num4 += Math.Max(0.0, elapsed2 - elapsed);
							if (list.Any((Tuple<BadgeGame, BadgeChild> x) => !x.Item2.Alive))
							{
								throw new InvalidOperationException("Один из процессов завершился. Сессия остановлена; незавершённый интервал не добавлен в историю.");
							}
							if (num4 >= hold)
							{
								break;
							}
							if ((int)elapsed2 / 5 != (int)elapsed / 5 && !DiscordRunning())
							{
								throw new InvalidOperationException("Discord закрыт. Сессия остановлена.");
							}
						}
						if (!cancel && !paused && list.Count > 0 && (num4 >= hold || (options.Hours && TimeUp(options) && num4 > 0)))
						{
							history.Record(list.Select((Tuple<BadgeGame, BadgeChild> x) => x.Item1.Id));
							foreach(var finished in list)completedIds.Add(finished.Item1.Id); num=completedIds.Count;
						}
						KillBatch(badgeProcessGroup, list);
						if (options.Hours) {if(launchedAny)rotationIndex++;else foreach(var failed in list2)pending.Remove(failed);continue;}
						foreach (BadgeGame item3 in list2)
						{
							pending.Remove(item3);
						}
						num3++;
						if (options.CooldownEnabled && num3 % options.CooldownBatches == 0 && pending.Count > 0 && !cancel && !TimeUp(options))
						{
							double num5 = Elapsed + options.CooldownSeconds;
							while (Elapsed < num5 && !cancel && !paused && !TimeUp(options))
							{
								Publish("running", "Перерыв между сериями · " + options.CooldownSeconds + " с", list, num, count, num2, options);
								wake.WaitOne(1000);
							}
						}
					}
				}
				flag = true;
				clock.Stop();
				BadgeSession badgeSession = this;
				string state = (cancel ? "stopped" : "finished");
				string message;
				if (cancel)
				{
					message = "Сессия остановлена";
				}
				else
				{
					message = (TimeUp(options) ? "Сессия завершена по таймеру" : "Обработка списка завершена");
				}
				badgeSession.Publish(state, message, list, num, count, num2, options);
			}
			catch (Exception ex2)
			{
				clock.Stop();
				foreach (Tuple<BadgeGame, BadgeChild> item4 in list)
				{
					item4.Item2.Dispose();
				}
				list.Clear();
				Publish("error", ex2.Message, list, num, count, num2, options);
				Log.Write("Badge session: " + ((ex2 != null) ? ex2.ToString() : null));
			}
			finally
			{
				foreach (Tuple<BadgeGame, BadgeChild> item5 in list)
				{
					item5.Item2.Dispose();
				}
				try
				{
					SafeCleanup(path);
				}
				catch (Exception ex3)
				{
					Log.Write("Badge session cleanup: " + ex3.Message);
				}
				if (!flag)
				{
					clock.Stop();
				}
			}
		}

		private static void KillBatch(BadgeProcessGroup group, List<Tuple<BadgeGame, BadgeChild>> children)
		{
			group.Kill();
			foreach (Tuple<BadgeGame, BadgeChild> child in children)
			{
				child.Item2.Dispose();
			}
			children.Clear();
		}

		private void SafeCleanup(string path)
		{
			string value = Path.GetFullPath(SessionsRoot) + Path.DirectorySeparatorChar;
			string fullPath = Path.GetFullPath(path);
			if (!fullPath.StartsWith(value, StringComparison.OrdinalIgnoreCase) || !Regex.IsMatch(Path.GetFileName(fullPath), "^[a-f0-9]{32}$"))
			{
				throw new IOException("Недопустимая папка сессии.");
			}
			if (Directory.Exists(fullPath))
			{
				Directory.Delete(fullPath, true);
			}
		}

		public void Dispose()
		{
			Task task;
			lock (gate)
			{
				if (disposed)
				{
					return;
				}
				disposed = true;
				cancel = true;
				paused = false;
				clock.Stop();
				wake.Set();
				task = worker ?? Task.FromResult(0);
			}
			task.GetAwaiter().GetResult();
			wake.Dispose();
		}
	}
}
