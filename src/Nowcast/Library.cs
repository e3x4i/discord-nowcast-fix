using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace Nowcast
{
	internal static class Library
	{
		private static readonly JavaScriptSerializer json = new JavaScriptSerializer
		{
			MaxJsonLength = 40000000
		};

		internal static bool AccountPro;

		internal static DateTimeOffset? AccountProUntil;

		private static LibraryData data;

		public static int Revision { get; private set; }

		internal static string FilePath
		{
			get
			{
				return Path.Combine(Log.Folder, "presets.json");
			}
		}

		public static int Limit
		{
			get
			{
				if ((!AccountPro || (AccountProUntil.HasValue && !(AccountProUntil.Value > DateTimeOffset.UtcNow))) && (!Program.Offline || !Settings.Load().LocalPro))
				{
					return 3;
				}
				return 10;
			}
		}

		public static LibraryData Data
		{
			get
			{
				if (data == null)
				{
					data = Load();
				}
				return data;
			}
		}

		public static bool IsLocked(Preset preset)
		{
			return Data.Presets.FindIndex((Preset p) => p.Id == preset.Id) >= Limit;
		}

		public static void EnsureAccessible(Preset preset)
		{
			if (IsLocked(preset))
			{
				throw new InvalidOperationException("Этот статус сохранён, но доступен только в Pro. Переключи тестовый режим в настройках.");
			}
		}

		private static LibraryData Load()
		{
			if (!File.Exists(FilePath))
			{
				return new LibraryData();
			}
			try
			{
				LibraryData libraryData = json.Deserialize<LibraryData>(File.ReadAllText(FilePath, Encoding.UTF8));
				if (libraryData == null || libraryData.Presets == null || libraryData.Applications == null || libraryData.Schedules == null)
				{
					throw new InvalidDataException("Некорректная библиотека.");
				}
				foreach (Preset preset in libraryData.Presets)
				{
					preset.Validate(false);
				}
				return libraryData;
			}
			catch (Exception ex)
			{
				throw new InvalidDataException("Не удалось прочитать presets.json. Исходный файл сохранён; восстанови резервную копию. " + ex.Message, ex);
			}
		}

		public static void Write()
		{
			Directory.CreateDirectory(Log.Folder);
			string text = FilePath + ".tmp";
			File.WriteAllText(text, json.Serialize(Data), new UTF8Encoding(false));
			if (File.Exists(FilePath))
			{
				File.Replace(text, FilePath, FilePath + ".bak");
			}
			else
			{
				File.Move(text, FilePath);
			}
			Revision++;
		}

		public static void Save(Preset value)
		{
			value.Validate();
			int num = Data.Presets.FindIndex((Preset p) => p.Id == value.Id);
			if (num < 0 && Data.Presets.Count >= Limit)
			{
				throw new InvalidOperationException("Достигнут лимит: " + Limit + " статусов. Можно изменить существующий или переключить тестовый режим.");
			}
			Preset value2 = ((num >= 0) ? Data.Presets[num] : null);
			if (num < 0)
			{
				Data.Presets.Add(value);
			}
			else
			{
				Data.Presets[num] = value;
			}
			try
			{
				Write();
			}
			catch
			{
				if (num < 0)
				{
					Data.Presets.Remove(value);
				}
				else
				{
					Data.Presets[num] = value2;
				}
				throw;
			}
		}

		public static Preset Import(string path)
		{
			if (new FileInfo(path).Length > 4000000)
			{
				throw new InvalidDataException("Файл статуса слишком большой.");
			}
			Preset preset = json.Deserialize<Preset>(File.ReadAllText(path, Encoding.UTF8));
			if (preset == null)
			{
				throw new InvalidDataException("Пустой статус.");
			}
			preset.Id = Guid.NewGuid().ToString("N");
			preset.Validate();
			return preset;
		}

		public static void Export(Preset value, string path)
		{
			File.WriteAllText(path, json.Serialize(value), new UTF8Encoding(false));
		}

		public static string PictureFile(Preset preset)
		{
			if (preset.Picture == null)
			{
				return null;
			}
			string text = Path.Combine(Log.Folder, "preview-picture");
			byte[] bytes = Convert.FromBase64String(preset.Picture);
			File.WriteAllBytes(text, bytes);
			return text;
		}

		public static void Activate(Preset preset, Engine engine)
		{
			EnsureAccessible(preset);
			preset.Validate();
			Settings settings = preset.ApplyTo(Settings.Load());
			if (preset.Picture == null)
			{
				if (File.Exists(Settings.OwnPicturePath))
				{
					File.Delete(Settings.OwnPicturePath);
				}
			}
			else
			{
				File.WriteAllBytes(Settings.OwnPicturePath, Convert.FromBase64String(preset.Picture));
			}
			settings.Save();
			engine.EndTrial();
			engine.Reload();
			engine.Show();
		}
	}
}
