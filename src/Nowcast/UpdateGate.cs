using System;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Microsoft.Win32.SafeHandles;

namespace Nowcast
{
	internal static class UpdateGate
	{
		internal sealed class Release
		{
			public int revision { get; set; }

			public string download_sha256 { get; set; }
		}

		private const string Downloads = "https://discord-nowcast.ru/downloads/";

		private static readonly HttpClient http = new HttpClient(new HttpClientHandler
		{
			AllowAutoRedirect = false
		})
		{
			Timeout = TimeSpan.FromSeconds(6.0),
			MaxResponseContentBufferSize = 32768L
		};

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);

		private static void MarkDownload(string file)
		{
			using (SafeFileHandle safeFileHandle = CreateFile(file + ":Zone.Identifier", 1073741824u, 0u, IntPtr.Zero, 2u, 128u, IntPtr.Zero))
			{
				if (safeFileHandle.IsInvalid)
				{
					throw new IOException("Не удалось пометить файл как скачанный.");
				}
				using (FileStream stream = new FileStream(safeFileHandle, FileAccess.Write))
				{
					using (StreamWriter streamWriter = new StreamWriter(stream))
					{
						streamWriter.Write("[ZoneTransfer]\r\nZoneId=3\r\nHostUrl=https://discord-nowcast.ru/downloads/Nowcast.exe\r\n");
					}
				}
			}
		}

		internal static Release Newer(string json)
		{
			Release release = new JavaScriptSerializer().Deserialize<Release>(json);
			if (release == null || release.revision <= 0 || !Regex.IsMatch(release.download_sha256 ?? "", "\\A[0-9a-fA-F]{64}\\z"))
			{
				throw new InvalidDataException("Некорректное описание выпуска.");
			}
			if (release.revision <= 20)
			{
				return null;
			}
			return release;
		}

		internal static async Task<Release> CheckAsync()
		{
			return Newer(await http.GetStringAsync("https://discord-nowcast.ru/downloads/release.json"));
		}

		internal static string Prompt(Release release, bool startDownload = false)
		{
			CompactDialog window = new CompactDialog("Обновление Nowcast", "Доступна версия r" + release.revision + ".", Application.Current.MainWindow);
			TextBlock note = window.Detail;
			Button button = new Button
			{
				Content = "Обновить",
				IsDefault = true,
				Style = (Style)window.FindResource("Primary")
			};
			window.Actions.Children.Add(button);
			string installer = null;
			button.Click += async delegate
			{
				button.IsEnabled = false;
				note.Text = "Скачиваем и проверяем обновление…";
				string text = Path.Combine(Path.GetTempPath(), "NowcastUpdate-" + Guid.NewGuid().ToString("N"));
				string file = Path.Combine(text, "Nowcast.exe");
				try
				{
					Directory.CreateDirectory(text);
					using (HttpClient client = new HttpClient(new HttpClientHandler
					{
						AllowAutoRedirect = false
					})
					{
						Timeout = TimeSpan.FromMinutes(2.0),
						MaxResponseContentBufferSize = 67108864L
					})
					{
						byte[] array = await client.GetByteArrayAsync("https://discord-nowcast.ru/downloads/Nowcast.exe");
						using (SHA256 sHA = SHA256.Create())
						{
							if (!string.Equals(BitConverter.ToString(sHA.ComputeHash(array)).Replace("-", ""), release.download_sha256, StringComparison.OrdinalIgnoreCase))
							{
								throw new InvalidDataException("Файл не совпал с описанием выпуска. Перезапусти Nowcast для повторной проверки.");
							}
						}
						File.WriteAllBytes(file, array);
						MarkDownload(file);
					}
					if (window.IsVisible)
					{
						installer = file;
						window.DialogResult = true;
					}
				}
				catch (Exception ex)
				{
					note.Text = ((ex is InvalidDataException) ? ex.Message : "Не удалось скачать обновление. Проверь подключение и попробуй ещё раз.");
					Log.Write("Update download: " + ex.GetBaseException().Message);
					button.IsEnabled = true;
					if (File.Exists(file))
					{
						File.Delete(file);
					}
				}
			};
			if (startDownload)
			{
				window.ContentRendered += delegate
				{
					if (button.IsEnabled)
					{
						button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
					}
				};
			}
			window.ShowDialog();
			return installer ?? "";
		}
	}
}
