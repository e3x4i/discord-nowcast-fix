using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace Nowcast
{
	internal sealed class ProfileArtworkMotion
	{
		private readonly CatalogBannerPlayer player;

		private readonly int budget;

		private string lastSource;

		private int version;

		internal ProfileArtworkMotion(Border target, int pixelBudget)
		{
			player = new CatalogBannerPlayer(target);
			budget = pixelBudget;
		}

		internal async void Bind(string localData, string url)
		{
			string text = (string.IsNullOrEmpty(localData) ? url : localData);
			if (text == lastSource)
			{
				player.RestoreFrame();
				return;
			}
			lastSource = text;
			int request = ++version;
			player.Set(null);
			if (string.IsNullOrEmpty(text))
			{
				return;
			}
			try
			{
				string text2 = (string.IsNullOrEmpty(localData) ? DiscordBannerMotion.AnimatedUrl(url) : null);
				if (text2 != null)
				{
					List<DiscordBannerMotion.Frame> value = await DiscordBannerMotion.Load(text2);
					if (request == version)
					{
						player.Set(value);
					}
					return;
				}
				byte[] array = ((!string.IsNullOrEmpty(localData)) ? Convert.FromBase64String(localData) : (await NowcastAccountClient.Avatar(url)));
				byte[] bytes = array;
				if (request == version && GifImage.IsGif(bytes))
				{
					List<DiscordBannerMotion.Frame> value2 = await Task.Run(() => DiscordBannerMotion.Decode(bytes, budget));
					if (request == version)
					{
						player.Set(value2);
					}
				}
			}
			catch (Exception ex)
			{
				Log.Write("Profile animation: " + ex.GetType().Name);
			}
		}
	}
}
