using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Nowcast
{
	internal static class DetailBridge
	{
		internal static readonly string[] AdapterIds = new string[39]
		{
			"fl-studio", "reaper", "blender", "claude-code", "vs-code", "cursor", "vscodium", "neovim", "obs-studio", "dota-2",
			"counter-strike-2", "sublime-text", "freecad", "krita", "qgis", "kodi", "obsidian", "mpv", "vim", "emacs",
			"aseprite", "godot", "unity-editor", "factorio", "renoise", "ets2", "ats", "intellij-idea", "pycharm", "webstorm",
			"rider", "clion", "phpstorm", "goland", "rubymine", "datagrip", "android-studio", "mpd", "vlc"
		};

		internal static string Folder
		{
			get
			{
				return Path.Combine(Log.Folder, "integrations");
			}
		}

		internal static string PathFor(string id)
		{
			if (!AppCatalog.All.Any((CatalogApp a) => a.Id == id))
			{
				throw new ArgumentException("Unknown integration");
			}
			return Path.Combine(Folder, id + ".json");
		}

		internal static DetailSnapshot Read(string id, long now)
		{
			try
			{
				switch (id)
				{
				case "mpd":
					return MpdPlayback.Current(now);
				case "ets2":
				case "ats":
					return TruckTelemetry.Read(id, now);
				default:
				{
					bool flag = id == "factorio";
					string text = (flag ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Factorio", "script-output", "nowcast.json") : PathFor(id));
					if (!File.Exists(text) || new FileInfo(text).Length > 16384)
					{
						return null;
					}
					DetailSnapshot detailSnapshot = new JavaScriptSerializer().Deserialize<DetailSnapshot>(File.ReadAllText(text));
					if (flag && detailSnapshot != null)
					{
						detailSnapshot.Updated = new DateTimeOffset(File.GetLastWriteTimeUtc(text)).ToUnixTimeMilliseconds();
					}
					long num = ((detailSnapshot == null) ? long.MaxValue : (now - detailSnapshot.Updated));
					if (detailSnapshot == null || num < -5000 || num > ((id == "claude-code") ? 120000 : (flag ? 12000 : 45000)) || string.IsNullOrWhiteSpace(detailSnapshot.Title))
					{
						return null;
					}
					detailSnapshot.Title = Clean(detailSnapshot.Title);
					detailSnapshot.State = Clean(detailSnapshot.State);
					if (detailSnapshot.Title.Length < 2)
					{
						return null;
					}
					if (detailSnapshot.Started < 946684800000L || detailSnapshot.Started > now + 5000)
					{
						detailSnapshot.Started = 0L;
					}
					return detailSnapshot;
				}
				}
			}
			catch (IOException)
			{
				return null;
			}
			catch (UnauthorizedAccessException)
			{
				return null;
			}
			catch (ArgumentException)
			{
				return null;
			}
			catch (InvalidOperationException)
			{
				return null;
			}
		}

		internal static string Clean(string value)
		{
			value = Regex.Replace(value ?? "", "[\\x00-\\x1f\\x7f]", " ").Trim();
			value = Regex.Replace(value, "[A-Za-z]:[\\\\/][^\\r\\n|]*", (Match m) => Path.GetFileName(m.Value.Trim()));
			if (value.Length > 128)
			{
				value = value.Substring(0, char.IsHighSurrogate(value[127]) ? 127 : 128);
			}
			return value;
		}

		internal static string Capability(CatalogApp app)
		{
			switch (app.Id)
			{
			case "mpd":
				return "Локальный протокол · трек, исполнитель, пауза";
			case "vlc":
				return "Lua Interface · заголовок, исполнитель, пауза";
			case "sublime-text":
				return "Файл и синтаксис";
			case "freecad":
				return "Документ, верстак, объекты";
			case "krita":
				return "Документ, размер, цветовая модель";
			case "qgis":
				return "Проект, слои, система координат";
			case "kodi":
				return "Медиазаголовок, позиция, пауза";
			case "obsidian":
				return "Заметка и хранилище";
			case "mpv":
				return "Название, позиция и пауза";
			case "vim":
				return "Файл, тип и режим";
			case "emacs":
				return "Файл и основной режим";
			case "aseprite":
				return "Спрайт, размер и кадры";
			case "godot":
				return "Проект и редактируемая сцена";
			case "unity-editor":
				return "Проект, сцена и режим Play/Edit";
			case "factorio":
				return "Поверхность и текущее исследование";
			case "renoise":
				return "Композиция, BPM и транспорт";
			case "ets2":
				return "Модель грузовика, скорость, пауза";
			case "ats":
				return "Модель грузовика, скорость, пауза";
			case "intellij-idea":
				return "Открытый проект, файл и тип";
			case "pycharm":
				return "Открытый проект, файл и тип";
			case "webstorm":
				return "Открытый проект, файл и тип";
			case "rider":
				return "Открытый проект, файл и тип";
			case "clion":
				return "Открытый проект, файл и тип";
			case "phpstorm":
				return "Открытый проект, файл и тип";
			case "goland":
				return "Открытый проект, файл и тип";
			case "rubymine":
				return "Открытый проект, файл и тип";
			case "datagrip":
				return "Открытый проект, файл и тип";
			case "android-studio":
				return "Открытый проект, файл и тип";
			case "dota-2":
				return "GSI · герой, уровень, K/D/A, время матча";
			case "counter-strike-2":
				return "GSI · карта, раунд, K/D/A";
			case "fl-studio":
				return "MIDI-скрипт · проект, BPM, запись / воспроизведение";
			case "reaper":
				return "ReaScript · проект, BPM, дорожки, транспорт";
			case "blender":
				return "Аддон · проект, сцена, кадр, рендер";
			case "claude-code":
				return "Hooks · проект, обработка, инструмент, ожидание";
			case "vs-code":
			case "vscodium":
			case "cursor":
				return "Расширение · проект, файл, язык, отладка";
			case "neovim":
				return "Lua · проект, файл, язык, режим";
			case "obs-studio":
				return "Lua-скрипт · сцена, эфир, запись";
			default:
				if (!CanShareTitle(app))
				{
					return "Название программы · время сессии";
				}
				return "Сессия · название окна по желанию";
			}
		}

		internal static bool CanShareTitle(CatalogApp app)
		{
			if ((app.Category == "Код" || app.Category == "Графика и видео" || app.Category == "Музыка" || app.Category == "Игровые редакторы" || app.Category == "Документы") && app.Id != "claude-code" && app.Id != "codex" && app.Id != "pi" && app.Id != "opencode" && app.Id != "outlook")
			{
				return app.Id != "thunderbird";
			}
			return false;
		}

		internal static string Status(CatalogApp app)
		{
			if (!AdapterIds.Contains(app.Id))
			{
				return Capability(app);
			}
			return ((Read(app.Id, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) == null) ? "Нет свежих данных · " : "Получены свежие данные · ") + Capability(app);
		}
	}
}
