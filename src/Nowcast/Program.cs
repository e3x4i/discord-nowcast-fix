using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace Nowcast
{
	internal static class Program
	{
		public const string Version = "2.0.1";

		public const string Repo = "e3x4i/discord-nowcast-fix";

		public const string DiscordInvite = "https://github.com/e3x4i/discord-nowcast-fix";

		public const string TelegramChannel = "https://github.com/e3x4i/discord-nowcast-fix";

		public static bool Offline;

		[STAThread]
		public static void Main(string[] args)
		{
			UiLanguage.Initialize(args);
			string installer;
			RunClient(args, out installer);
			if (string.IsNullOrEmpty(installer))
			{
				return;
			}
			try
			{
				Process.Start(new ProcessStartInfo(installer)
				{
					UseShellExecute = true
				});
			}
			catch (Win32Exception)
			{
				LocalizedMessageBox.Show("Установка не запущена. Открой Nowcast, чтобы попробовать снова.", "Обновление Nowcast");
			}
		}

		private static void RunClient(string[] args, out string installer)
		{
			installer = null;
			
			Offline = Array.IndexOf(args, "--offline") >= 0;
			bool flag = Array.IndexOf(args, "--tray") >= 0;
			using (EventWaitHandle eventWaitHandle = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\nowcast-fix-native-activate"))
			{
				using (Mutex mutex = new Mutex(false, "Local\\nowcast-fix-native"))
				{
					bool flag2;
					try
					{
						flag2 = mutex.WaitOne(0);
					}
					catch (AbandonedMutexException)
					{
						flag2 = true;
					}
					if (!flag2)
					{
						if (!flag)
						{
							eventWaitHandle.Set();
						}
						return;
					}
					try
					{
						Migration.ImportOnce();
						Migration.ImportFixRules();
						flag = flag && Settings.Load().StartInTray;
						Log.Start();
						ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
						ServicePointManager.Expect100Continue = false;
						Application application = new Application
						{
							ShutdownMode = ShutdownMode.OnExplicitShutdown
						};
						application.DispatcherUnhandledException += (object s, DispatcherUnhandledExceptionEventArgs e) =>
						{
							Log.Write(e.Exception.ToString());
							LocalizedMessageBox.Show(e.Exception.Message, "Nowcast — ошибка");
							e.Handled = true;
						};
						if (!Offline && !flag)
						{
							try
							{
								WindowsStartup.FirstRun(WindowsStartup.Ask);
							}
							catch (Exception ex2)
							{
								if (!(ex2 is IOException) && !(ex2 is UnauthorizedAccessException))
								{
									throw;
								}
								LocalizedMessageBox.Show("Не удалось сохранить настройку автозапуска. Её можно изменить позже в настройках Nowcast.", "Автозагрузка");
							}
						}
						Shell window = new Shell();
						window.StartBackgroundServices();
						
						application.MainWindow = window;
						RegisteredWaitHandle registeredWaitHandle = ThreadPool.RegisterWaitForSingleObject(eventWaitHandle, delegate
						{
							window.Dispatcher.BeginInvoke(new Action(window.Restore));
						}, null, -1, false);
						try
						{
							if (flag)
							{
								application.Run();
							}
							else
							{
								application.Run(window);
							}
						}
						finally
						{
							registeredWaitHandle.Unregister(null);
						}
						installer = window.RequestedInstaller;
					}
					catch (Exception ex3)
					{
						LocalizedMessageBox.Show(ex3.ToString(), "Nowcast — запуск");
					}
					finally
					{
						mutex.ReleaseMutex();
					}
				}
			}
		}
	}
}
