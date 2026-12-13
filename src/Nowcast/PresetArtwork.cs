using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Nowcast
{
	internal sealed class PresetArtwork : Button
	{
		private sealed class Frame
		{
			public BitmapSource Image;

			public int Delay;
		}

		private static PresetArtwork active;

		private readonly string picture;

		private readonly System.Windows.Controls.Image image = new System.Windows.Controls.Image
		{
			Stretch = Stretch.UniformToFill
		};

		private readonly Border badge = new Border
		{
			Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(210, 20, 20, 20)),
			CornerRadius = new CornerRadius(4.0),
			Padding = new Thickness(4.0),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness(4.0)
		};

		private readonly DispatcherTimer timer = new DispatcherTimer();

		private List<Frame> frames;

		private int index;

		private int request;

		private bool loaded;

		private bool gif;

		private bool playing;

		internal bool IsPlaying
		{
			get
			{
				return timer.IsEnabled;
			}
		}

		internal bool IsGif
		{
			get
			{
				return gif;
			}
		}

		internal event Action PlaybackChanged;

		public PresetArtwork(string encoded, System.Windows.Media.Brush ink)
		{
			PresetArtwork presetArtwork = this;
			gif = encoded != null && (encoded.StartsWith("R0lGODlh", StringComparison.Ordinal) || encoded.StartsWith("R0lGODdh", StringComparison.Ordinal));
			picture = encoded;
			Width = (Height = 80.0);
			Padding = new Thickness(0.0);
			BorderThickness = new Thickness(0.0);
			Background = System.Windows.Media.Brushes.Transparent;
			Focusable = false;
			IsHitTestVisible = false;
			HorizontalContentAlignment = HorizontalAlignment.Stretch;
			VerticalContentAlignment = VerticalAlignment.Stretch;
			Grid grid = (Grid)(Content = new Grid
			{
				Width = 78.0,
				Height = 78.0,
				ClipToBounds = true
			});
			grid.Children.Add(UiIcons.Create("Image", ink, 28.0));
			grid.Children.Add(image);
			grid.Children.Add(badge);
			badge.Visibility = Visibility.Collapsed;
			ToolTip = "Изображение статуса";
			AutomationProperties.SetName(this, "Предпросмотр изображения статуса");
			Loaded += async delegate
			{
				if (presetArtwork.loaded || presetArtwork.picture == null)
				{
					return;
				}
				presetArtwork.loaded = true;
				try
				{
					byte[] bytes = Convert.FromBase64String(presetArtwork.picture);
					presetArtwork.gif = GifImage.IsGif(bytes);
					List<Frame> list = await Task.Run(() => Decode(bytes, false));
					if (list.Count > 0)
					{
						presetArtwork.image.Source = list[0].Image;
					}
					if (presetArtwork.gif)
					{
						presetArtwork.badge.Child = UiIcons.Create("Play", ink, 14.0);
						presetArtwork.badge.Visibility = Visibility.Collapsed;
						presetArtwork.ToolTip = "GIF: используй кнопку «Смотреть GIF»";
					}
					if (presetArtwork.PlaybackChanged != null)
					{
						presetArtwork.PlaybackChanged();
					}
				}
				catch (Exception ex)
				{
					presetArtwork.ToolTip = "Не удалось прочитать изображение: " + ex.Message;
				}
			};
			Click += async delegate
			{
				if (presetArtwork.gif)
				{
					if (!presetArtwork.playing)
					{
						int version = ++presetArtwork.request;
						presetArtwork.playing = true;
						if (active != null && active != presetArtwork)
						{
							active.Stop();
						}
						active = presetArtwork;
						try
						{
							if (presetArtwork.frames == null)
							{
								presetArtwork.IsEnabled = false;
								List<Frame> list = await Task.Run(() => Decode(Convert.FromBase64String(presetArtwork.picture), true));
								presetArtwork.frames = list;
							}
							if (version == presetArtwork.request && presetArtwork.IsVisible && presetArtwork.playing)
							{
								presetArtwork.badge.Child = UiIcons.Create("Pause", ink, 14.0);
								presetArtwork.ToolTip = "Остановить GIF";
								presetArtwork.index = 0;
								presetArtwork.Advance();
								presetArtwork.timer.Start();
								if (presetArtwork.PlaybackChanged != null)
								{
									presetArtwork.PlaybackChanged();
								}
							}
							return;
						}
						catch (Exception ex)
						{
							presetArtwork.Stop();
							presetArtwork.ToolTip = ex.Message;
							return;
						}
						finally
						{
							presetArtwork.IsEnabled = true;
						}
					}
					presetArtwork.Stop();
				}
			};
			timer.Tick += delegate
			{
				presetArtwork.Advance();
			};
			IsVisibleChanged += delegate
			{
				if (!presetArtwork.IsVisible)
				{
					presetArtwork.Stop();
				}
			};
			Unloaded += delegate
			{
				presetArtwork.Stop();
			};
		}

		private void Advance()
		{
			if (frames != null && frames.Count != 0)
			{
				Frame frame = frames[index++ % frames.Count];
				image.Source = frame.Image;
				timer.Interval = TimeSpan.FromMilliseconds(frame.Delay);
			}
		}

		internal void Stop()
		{
			request++;
			playing = false;
			timer.Stop();
			if (frames != null && frames.Count > 0)
			{
				image.Source = frames[0].Image;
			}
			if (active == this)
			{
				active = null;
			}
			if (gif)
			{
				badge.Child = UiIcons.Create("Play", Foreground, 14.0);
				ToolTip = "Нажми, чтобы воспроизвести GIF";
			}
			if (PlaybackChanged != null)
			{
				PlaybackChanged();
			}
		}

		internal static void StopActive()
		{
			if (active != null)
			{
				active.Stop();
			}
		}

		private static List<Frame> Decode(byte[] bytes, bool animate)
		{
			if (GifImage.IsGif(bytes))
			{
				GifImage.Validate(bytes);
			}
			List<Frame> list = new List<Frame>();
			using (MemoryStream stream = new MemoryStream(bytes))
			{
				using (System.Drawing.Image image = System.Drawing.Image.FromStream(stream))
				{
					int num = ((!animate || !GifImage.IsGif(bytes)) ? 1 : image.GetFrameCount(FrameDimension.Time));
					byte[] array = null;
					try
					{
						array = image.GetPropertyItem(20736).Value;
					}
					catch (ArgumentException)
					{
					}
					for (int i = 0; i < num; i++)
					{
						if (num > 1)
						{
							image.SelectActiveFrame(FrameDimension.Time, i);
						}
						using (Bitmap bitmap = new Bitmap(80, 80))
						{
							using (Graphics graphics = Graphics.FromImage(bitmap))
							{
								using (MemoryStream memoryStream = new MemoryStream())
								{
									graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
									graphics.Clear(System.Drawing.Color.Transparent);
									double num2 = Math.Min(80.0 / (double)image.Width, 80.0 / (double)image.Height);
									int num3 = (int)((double)image.Width * num2);
									int num4 = (int)((double)image.Height * num2);
									graphics.DrawImage(image, (80 - num3) / 2, (80 - num4) / 2, num3, num4);
									bitmap.Save(memoryStream, ImageFormat.Png);
									memoryStream.Position = 0L;
									BitmapImage bitmapImage = new BitmapImage();
									bitmapImage.BeginInit();
									bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
									bitmapImage.StreamSource = memoryStream;
									bitmapImage.EndInit();
									bitmapImage.Freeze();
									int delay = ((array != null && array.Length >= i * 4 + 4) ? Math.Max(40, Math.Min(10000, BitConverter.ToInt32(array, i * 4) * 10)) : 100);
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
