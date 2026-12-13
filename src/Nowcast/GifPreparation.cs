using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace Nowcast
{
	internal static class GifPreparation
	{
		internal static byte[] Prepare(string input, int side, int beginning, int length, CancellationToken token, int byteLimit = 2097152)
		{
			if (new FileInfo(input).Length > 67108864)
			{
				throw new InvalidOperationException("Для тестовой версии выбери GIF до 64 МиБ.");
			}
			string text = null;
			string[] array = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';');
			foreach (string text2 in array)
			{
				try
				{
					string text3 = Path.Combine(text2.Trim('"'), "ffmpeg.exe");
					if (File.Exists(text3))
					{
						text = text3;
						break;
					}
				}
				catch (ArgumentException)
				{
				}
			}
			if (text == null)
			{
				throw new InvalidOperationException("FFmpeg не найден в PATH. Эта функция требует установленный FFmpeg.");
			}
			string text4 = Path.Combine(Log.Folder, "gif-" + Guid.NewGuid().ToString("N") + ".gif");
			try
			{
				int[] array2 = new int[3] { 128, 64, 32 };
				foreach (int num in array2)
				{
					token.ThrowIfCancellationRequested();
					string text5 = "fps=15,scale=" + side + ":" + side + ":force_original_aspect_ratio=decrease:flags=lanczos,split[a][b];[a]palettegen=max_colors=" + num + "[p];[b][p]paletteuse";
					ProcessStartInfo startInfo = new ProcessStartInfo(text, "-hide_banner -loglevel error -y -ss " + beginning + " -i \"" + input + "\"" + ((length > 0) ? (" -t " + length) : "") + " -filter_complex \"" + text5 + "\" -frames:v " + ((length > 0) ? 180 : 201) + " -loop 0 \"" + text4 + "\"")
					{
						UseShellExecute = false,
						CreateNoWindow = true,
						RedirectStandardError = true
					};
					Process process = Process.Start(startInfo);
					try
					{
						using (token.Register(() =>
						{
							try
							{
								if (!process.HasExited)
								{
									process.Kill();
								}
							}
							catch (InvalidOperationException)
							{
							}
						}))
						{
							string text6 = process.StandardError.ReadToEnd();
							process.WaitForExit();
							token.ThrowIfCancellationRequested();
							if (process.ExitCode != 0)
							{
								throw new InvalidOperationException("Не удалось обработать GIF. " + text6.Substring(0, Math.Min(350, text6.Length)));
							}
						}
					}
					finally
					{
						if (process != null)
						{
							((IDisposable)process).Dispose();
						}
					}
					byte[] array3 = File.ReadAllBytes(text4);
					if (array3.Length <= byteLimit)
					{
						GifImage.Validate(array3);
						return array3;
					}
				}
				throw new InvalidOperationException("Файл ещё больше 2 МиБ. Уменьши длительность или разрешение.");
			}
			finally
			{
				if (File.Exists(text4))
				{
					File.Delete(text4);
				}
			}
		}
	}
}
