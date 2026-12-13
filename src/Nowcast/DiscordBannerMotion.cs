using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace Nowcast
{
	internal static class DiscordBannerMotion
	{
		internal sealed class Frame
		{
			internal BitmapSource Image;

			internal int Delay;
		}

		private static readonly HttpClient Http = new HttpClient(new HttpClientHandler
		{
			AllowAutoRedirect = false
		})
		{
			Timeout = TimeSpan.FromSeconds(12.0)
		};

		internal static string AnimatedUrl(string value)
		{
			Uri result;
			if (!Uri.TryCreate(value, UriKind.Absolute, out result) || result.Scheme != "https" || result.Host != "cdn.discordapp.com" || !result.IsDefaultPort || result.UserInfo.Length != 0 || !Regex.IsMatch(result.AbsolutePath, "\\A/banners/[0-9]{16,21}/a_[a-f0-9]{32}\\.(?:png|gif|webp)\\z"))
			{
				return null;
			}
			return new UriBuilder(result)
			{
				Path = result.AbsolutePath.Substring(0, result.AbsolutePath.LastIndexOf('.')) + ".gif",
				Query = "size=512",
				Fragment = ""
			}.Uri.AbsoluteUri;
		}

		internal static async Task<List<Frame>> Load(string url)
		{
			if (AnimatedUrl(url) != url)
			{
				throw new InvalidDataException("Invalid Discord banner URL");
			}
			using (HttpResponseMessage response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
			{
				response.EnsureSuccessStatusCode();
				if (response.Content.Headers.ContentLength > 8388608)
				{
					throw new InvalidDataException("Banner too large");
				}
				using (CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12.0)))
				{
					using (Stream source = await response.Content.ReadAsStreamAsync())
					{
						using (MemoryStream data = new MemoryStream())
						{
							byte[] buffer = new byte[16384];
							int num;
							while ((num = await source.ReadAsync(buffer, 0, buffer.Length, timeout.Token)) != 0)
							{
								if (data.Length + num > 8388608)
								{
									throw new InvalidDataException("Banner too large");
								}
								data.Write(buffer, 0, num);
							}
							byte[] bytes = data.ToArray();
							return await Task.Run(() => Decode(bytes));
						}
					}
				}
			}
		}

		internal static List<Frame> Decode(byte[] bytes, int pixelBudget = 8000000)
		{
			if (bytes.Length > 8388608 || !GifImage.IsGif(bytes))
			{
				throw new InvalidDataException("Invalid GIF");
			}
			using (MemoryStream stream = new MemoryStream(bytes))
			{
				using (Image image = Image.FromStream(stream))
				{
					if (image.Width > 4096 || image.Height > 4096)
					{
						throw new InvalidDataException("Banner dimensions too large");
					}
					int frameCount = image.GetFrameCount(FrameDimension.Time);
					if (frameCount > 200 || (long)image.Width * (long)image.Height * frameCount > 45000000)
					{
						throw new InvalidDataException("Banner animation exceeds decode limit");
					}
					int val = (int)Math.Sqrt((double)pixelBudget * (double)image.Width / (double)image.Height / (double)frameCount);
					int num = Math.Min(Math.Max(1, val), Math.Min(480, image.Width));
					int num2 = Math.Max(1, (int)((double)image.Height * (double)num / (double)image.Width));
					if ((long)num * (long)num2 * 4 * frameCount > 33554432)
					{
						throw new InvalidDataException("Banner animation exceeds memory limit");
					}
					byte[] array = null;
					try
					{
						array = image.GetPropertyItem(20736).Value;
					}
					catch (ArgumentException)
					{
					}
					List<Frame> list = new List<Frame>();
					for (int i = 0; i < frameCount; i++)
					{
						image.SelectActiveFrame(FrameDimension.Time, i);
						using (Bitmap bitmap = new Bitmap(num, num2))
						{
							using (Graphics graphics = Graphics.FromImage(bitmap))
							{
								using (MemoryStream memoryStream = new MemoryStream())
								{
									graphics.Clear(Color.Transparent);
									graphics.DrawImage(image, 0, 0, num, num2);
									bitmap.Save(memoryStream, ImageFormat.Png);
									memoryStream.Position = 0L;
									BitmapImage bitmapImage = new BitmapImage();
									bitmapImage.BeginInit();
									bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
									bitmapImage.StreamSource = memoryStream;
									bitmapImage.EndInit();
									bitmapImage.Freeze();
									int delay = (int)((array != null && array.Length >= i * 4 + 4) ? Math.Max(50L, Math.Min(10000L, (long)BitConverter.ToInt32(array, i * 4) * 10L)) : 100);
									list.Add(new Frame
									{
										Image = bitmapImage,
										Delay = delay
									});
								}
							}
						}
					}
					return list;
				}
			}
		}
	}
}
