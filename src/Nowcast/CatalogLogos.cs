using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Nowcast
{
	internal static class CatalogLogos
	{
		private static readonly Dictionary<string, BitmapSource> cache = new Dictionary<string, BitmapSource>();

		internal static string FileFor(string id)
		{
			return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "catalog", id + ".png");
		}

		internal static FrameworkElement Create(string id)
		{
			BitmapSource value;
			if (!cache.TryGetValue(id, out value))
			{
				string text = FileFor(id);
				if (!File.Exists(text))
				{
					return UiIcons.Create("Приложения", Brushes.LightGray, 26.0);
				}
				BitmapImage bitmapImage = new BitmapImage();
				bitmapImage.BeginInit();
				bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
				bitmapImage.UriSource = new Uri(text);
				bitmapImage.EndInit();
				bitmapImage.Freeze();
				value = bitmapImage;
				cache[id] = value;
			}
			return new Image
			{
				Source = value,
				Width = 24.0,
				Height = 24.0,
				Stretch = Stretch.Uniform,
				IsHitTestVisible = false
			};
		}
	}
}
