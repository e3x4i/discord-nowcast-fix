using System;
using System.Drawing;
using System.IO;

namespace Nowcast
{
	public sealed class Preset
	{
		public string Id = Guid.NewGuid().ToString("N");

		public string Name = "Новый статус";

		public string Type = "listening";

		public string Title = "";

		public string Line2 = "";

		public string Timing = "elapsed";

		public int Minutes;

		public int Duration = 180;

		public int Position;

		public string Picture;

		public string ActivityName = "";

		public string Button1Label = "";

		public string Button1Url = "";

		public string Button2Label = "";

		public string Button2Url = "";

		public string ImageUrl = "";

		public bool InvisibleName;

		public override string ToString()
		{
			return Name;
		}

		internal static Preset Capture(Settings s, string picture)
		{
			return new Preset
			{
				Type = s.OwnType,
				Title = s.OwnTitle,
				Line2 = s.OwnLine2,
				Timing = s.OwnTiming,
				Minutes = s.OwnMinutes,
				Duration = s.OwnDuration,
				Position = s.OwnPosition,
				Picture = ((picture != null && File.Exists(picture)) ? Convert.ToBase64String(File.ReadAllBytes(picture)) : null),
				ActivityName = s.ActivityName,
				InvisibleName = s.InvisibleActivityName,
				ImageUrl = s.OwnImageUrl,
				Button1Label = s.Button1Label,
				Button1Url = s.Button1Url,
				Button2Label = s.Button2Label,
				Button2Url = s.Button2Url
			};
		}

		internal Settings ApplyTo(Settings s)
		{
			s.Own = true;
			s.OwnType = Type;
			s.OwnTitle = Title;
			s.OwnLine2 = Line2;
			s.OwnTiming = Timing;
			s.OwnMinutes = Minutes;
			s.OwnDuration = Duration;
			s.OwnPosition = Position;
			s.ActivityName = ActivityName ?? "";
			s.InvisibleActivityName = InvisibleName;
			s.ActivePresetId = Id;
			s.OwnImageUrl = ImageUrl ?? "";
			s.Button1Label = Button1Label ?? "";
			s.Button1Url = Button1Url ?? "";
			s.Button2Label = Button2Label ?? "";
			s.Button2Url = Button2Url ?? "";
			return s;
		}

		internal void Validate(bool decodeImage = true)
		{
			if (string.IsNullOrWhiteSpace(Name) || Name.Length > 64)
			{
				throw new InvalidDataException("Название: от 1 до 64 символов.");
			}
			if (Title == null || Title.Trim().Length < 2 || Title.Length > 128 || Line2 == null || Line2.Length > 128)
			{
				throw new InvalidDataException("Первая строка: от 2 до 128 символов. Вторая: до 128.");
			}
			if (Type != "listening" && Type != "watching" && Type != "playing")
			{
				throw new InvalidDataException("Неизвестный тип активности.");
			}
			if (Timing != "elapsed" && Timing != "manual" && Timing != "music")
			{
				throw new InvalidDataException("Неизвестный режим таймера.");
			}
			if ((ActivityName ?? "").Length > 128)
			{
				throw new InvalidDataException("Название приложения: до 128 символов.");
			}
			ValidateButton(Button1Label, Button1Url);
			ValidateButton(Button2Label, Button2Url);
			if (!string.IsNullOrWhiteSpace(ImageUrl))
			{
				ValidateButton("Изображение", ImageUrl);
				if (ImageUrl.Length > 256)
				{
					throw new InvalidDataException("Ссылка изображения: до 256 символов.");
				}
			}
			if (Minutes < 0 || Minutes > 6000 || Duration < 1 || Duration > 86400 || Position < 0 || Position > Duration)
			{
				throw new InvalidDataException("Проверь позицию и длительность таймера.");
			}
			if (Picture == null)
			{
				return;
			}
			if (Picture.Length > 2796204)
			{
				throw new InvalidDataException("Изображение превышает 2 МиБ.");
			}
			if (!decodeImage)
			{
				return;
			}
			byte[] array = Convert.FromBase64String(Picture);
			if (array.Length > 2097152)
			{
				throw new InvalidDataException("Изображение превышает 2 МиБ.");
			}
			if (GifImage.IsGif(array))
			{
				GifImage.Validate(array);
				return;
			}
			using (MemoryStream stream = new MemoryStream(array))
			{
				using (Image image = Image.FromStream(stream))
				{
					if (image.Width > 512 || image.Height > 512)
					{
						throw new InvalidDataException("Изображение больше 512 пикселей.");
					}
				}
			}
		}

		internal static void ValidateButton(string label, string url)
		{
			Uri result;
			if ((!string.IsNullOrWhiteSpace(label) || !string.IsNullOrWhiteSpace(url)) && (string.IsNullOrWhiteSpace(label) || label.Length > 32 || string.IsNullOrWhiteSpace(url) || url.Length > 512 || !Uri.TryCreate(url, UriKind.Absolute, out result) || (result.Scheme != "http" && result.Scheme != "https")))
			{
				throw new InvalidDataException("Для кнопки укажи название до 32 символов и ссылку http/https до 512 символов.");
			}
		}
	}
}
