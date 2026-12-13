using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Nowcast
{
	internal sealed class CatalogBannerPlayer
	{
		private readonly Border target;
        private readonly Stretch stretch;

		private readonly DispatcherTimer timer = new DispatcherTimer();

		private List<DiscordBannerMotion.Frame> frames;

		private int index;

		internal CatalogBannerPlayer(Border target, Stretch stretch = Stretch.UniformToFill)
		{
			this.target = target;
            this.stretch = stretch;
			timer.Tick += delegate
			{
				index = (index + 1) % frames.Count;
				Paint();
			};
			target.IsVisibleChanged += delegate
			{
				UpdateTimer();
			};
		}

		internal static List<DiscordBannerMotion.Frame> Decode(byte[] bytes, int pixelBudget = 8000000)
		{
            if(PngAnimation.IsAnimated(bytes))return PngAnimation.Decode(bytes,pixelBudget);
			if (GifImage.IsGif(bytes))
			{
				return DiscordBannerMotion.Decode(bytes, pixelBudget);
			}
			using (MemoryStream streamSource = new MemoryStream(bytes))
			{
				BitmapImage bitmapImage = new BitmapImage();
				bitmapImage.BeginInit();
				bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
				bitmapImage.DecodePixelWidth = 680;
				bitmapImage.StreamSource = streamSource;
				bitmapImage.EndInit();
				bitmapImage.Freeze();
				return new List<DiscordBannerMotion.Frame>
				{
					new DiscordBannerMotion.Frame
					{
						Image = bitmapImage,
						Delay = 100
					}
				};
			}
		}

		internal void Set(List<DiscordBannerMotion.Frame> value)
		{
			timer.Stop();
			frames = value;
			index = 0;
			if (frames != null && frames.Count > 0)
			{
				Paint();
			}
			UpdateTimer();
		}

		internal void RestoreFrame()
		{
			if (frames != null && frames.Count > 0)
			{
				Paint();
			}
		}

		private void Paint()
		{
			target.Background = new ImageBrush(frames[index].Image)
			{
				Stretch = stretch
			};
			timer.Interval = TimeSpan.FromMilliseconds(frames[index].Delay);
		}

		private void UpdateTimer()
		{
			if (target.IsVisible && frames != null && frames.Count > 1)
			{
				timer.Start();
			}
			else
			{
				timer.Stop();
			}
		}
	}
}
