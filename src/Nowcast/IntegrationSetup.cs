using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Nowcast
{
	internal static class IntegrationSetup
	{
		internal static bool IsGame(string id)
		{
			if (!(id == "dota-2"))
			{
				return id == "counter-strike-2";
			}
			return true;
		}

		internal static string SavedGamePath(string id)
		{
			try
			{
				Dictionary<string, string> dictionary = new JavaScriptSerializer().Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(DetailBridge.Folder, "game-paths.json")));
				string value;
				return (dictionary != null && dictionary.TryGetValue(id, out value)) ? value : "";
			}
			catch (IOException)
			{
				return "";
			}
			catch (ArgumentException)
			{
				return "";
			}
			catch (InvalidOperationException)
			{
				return "";
			}
		}

		internal static string ResolveGameDirectory(string id, string input)
		{
			if (!IsGame(id))
			{
				throw new ArgumentException("Неизвестная игра.");
			}
			string text = (input ?? "").Trim();
			if (text.Length >= 2 && ((text[0] == '"' && text[text.Length - 1] == '"') || (text[0] == '\'' && text[text.Length - 1] == '\'')))
			{
				text = text.Substring(1, text.Length - 2);
			}
			text = Environment.ExpandEnvironmentVariables(text);
			if (string.IsNullOrWhiteSpace(text))
			{
				throw new IOException("Вставь путь к папке игры. В Steam: ПКМ по игре → Управление → Просмотреть локальные файлы. Скопируй адрес из строки Проводника.");
			}
			if (!Path.IsPathRooted(text))
			{
				throw new IOException("Нужен полный путь, например D:\\SteamLibrary\\steamapps\\common\\dota 2 beta.");
			}
			text = Path.GetFullPath(text);
			string leaf = ((id == "dota-2") ? "dota" : "csgo");
			List<string> list = new List<string>
			{
				Path.Combine(text, "game", leaf),
				Path.Combine(text, leaf),
				text
			};
			DirectoryInfo parent = Directory.GetParent(text);
			int num = 0;
			while (num < 3 && parent != null)
			{
				list.Add(parent.FullName);
				num++;
				parent = parent.Parent;
			}
			string text2 = list.FirstOrDefault((string p) => Directory.Exists(Path.Combine(p, "cfg")) && Path.GetFileName(p.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)).Equals(leaf, StringComparison.OrdinalIgnoreCase));
			if (text2 == null)
			{
				throw new IOException("В этой папке не найден " + leaf + "\\cfg. Укажи папку установленной игры, а не ярлык или steam.exe. Можно вставить путь к папке " + ((id == "dota-2") ? "dota 2 beta" : "Counter-Strike Global Offensive") + ", game\\" + leaf + " или её cfg.");
			}
			return text2;
		}

		internal static string ConnectGame(string id, string input)
		{
			string text = ResolveGameDirectory(id, input);
			string path = Path.Combine(text, "cfg", "gamestate_integration", "gamestate_integration_nowcast.cfg");
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			Atomic.Write(path, GameStateServer.Configuration(id));
			string path2 = Path.Combine(DetailBridge.Folder, "game-paths.json");
			JavaScriptSerializer javaScriptSerializer = new JavaScriptSerializer();
			Dictionary<string, string> dictionary = (File.Exists(path2) ? javaScriptSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path2)) : new Dictionary<string, string>());
			if (dictionary == null)
			{
				dictionary = new Dictionary<string, string>();
			}
			dictionary[id] = text;
			Atomic.Write(path2, javaScriptSerializer.Serialize(dictionary));
			CatalogOptions catalogOptions = AppCatalog.Read();
			if (!catalogOptions.Enabled.Contains(id))
			{
				catalogOptions.Enabled.Add(id);
				AppCatalog.Save(catalogOptions);
			}
			Settings settings = Settings.Load();
			settings.Own = false;
			settings.Save();
			if (!(id == "dota-2"))
			{
				return "Папка сохранена. CS2 и автовыбор включены. Полностью перезапусти игру и зайди на карту.";
			}
			return "Папка сохранена. Dota 2 и автовыбор включены. Теперь добавь параметр ниже в Steam и полностью перезапусти Dota 2. Здесь появится статус «Данные подключены», когда игра пришлёт сигнал.";
		}

		internal static string Prepare(string id)
		{
			string text;
			switch (id)
			{
			default:
				text = id;
				break;
			case "vs-code":
			case "cursor":
			case "vscodium":
				text = "vscode";
				break;
			}
			string text2 = text;
			bool flag = Array.IndexOf(new string[10] { "intellij-idea", "pycharm", "webstorm", "rider", "clion", "phpstorm", "goland", "rubymine", "datagrip", "android-studio" }, id) >= 0;
			if (flag)
			{
				text2 = "jetbrains";
			}
			string text3 = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "integrations", text2);
			if (!Directory.Exists(text3))
			{
				throw new IOException("Файлы адаптера не найдены.");
			}
			string text4 = Path.Combine(DetailBridge.Folder, "packages", flag ? id : text2);
			Directory.CreateDirectory(text4);
			Directory.CreateDirectory(DetailBridge.Folder);
			string[] files = Directory.GetFiles(text3, "*", SearchOption.AllDirectories);
			foreach (string obj in files)
			{
				string path = obj.Substring(text3.Length + 1);
				string path2 = Path.Combine(text4, path);
				Directory.CreateDirectory(Path.GetDirectoryName(path2));
				string text5 = DetailBridge.Folder.Replace('\\', '/');
				text5 = ((!obj.EndsWith(".ps1")) ? text5.Replace("'", "\\'") : text5.Replace("'", "''"));
				string newValue = string.Concat(Encoding.Default.GetBytes(DetailBridge.Folder.Replace('\\', '/')).Select((byte b) =>
				{
					int num = b;
					return "\\" + num.ToString("000");
				}));
				string text6 = File.ReadAllText(obj).Replace("__NOWCAST_ADAPTER__", id).Replace("__NOWCAST_JSON_PATH__", new JavaScriptSerializer().Serialize(DetailBridge.Folder.Replace('\\', '/')))
					.Replace("__NOWCAST_VIM_PATH__", DetailBridge.Folder.Replace('\\', '/').Replace("'", "''"))
					.Replace("__NOWCAST_BRIDGE__", text5)
					.Replace("__NOWCAST_BRIDGE_ANSI__", newValue);
				if (text6.Contains("# NOWCAST_PYTHON_WRITER"))
				{
					string text7 = File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "integrations", "shared", "bridge.py"));
					text6 = text6.Replace("# NOWCAST_PYTHON_WRITER", text7.Replace("__NOWCAST_BRIDGE__", text5));
				}
				if (obj.EndsWith(".ps1"))
				{
					File.WriteAllText(path2, text6, new UTF8Encoding(true));
				}
				else
				{
					File.WriteAllText(path2, text6, new UTF8Encoding(false));
				}
			}
			if (id == "renoise")
			{
				string text8 = Path.Combine(text4, "com.nowcast.Presence.xrnx");
				string text9 = text8 + ".new";
				using (FileStream stream = File.Create(text9))
				{
					using (ZipArchive zipArchive = new ZipArchive(stream, ZipArchiveMode.Create))
					{
						files = new string[2] { "main.lua", "manifest.xml" };
						foreach (string text10 in files)
						{
							using (Stream destination = zipArchive.CreateEntry(text10).Open())
							{
								using (FileStream fileStream = File.OpenRead(Path.Combine(text4, text10)))
								{
									fileStream.CopyTo(destination);
								}
							}
						}
					}
				}
				if (File.Exists(text8))
				{
					File.Replace(text9, text8, null);
				}
				else
				{
					File.Move(text9, text8);
				}
			}
			return text4;
		}

		internal static string Connect(string id)
		{
			if (id == "dota-2" || id == "counter-strike-2")
			{
				using (FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog
				{
					Description = "Выбери папку установки " + ((id == "dota-2") ? "Dota 2 (dota 2 beta)" : "Counter-Strike 2")
				})
				{
					if (folderBrowserDialog.ShowDialog() != DialogResult.OK)
					{
						return "Подключение отменено.";
					}
					return ConnectGame(id, folderBrowserDialog.SelectedPath);
				}
			}
			string text = Prepare(id);
			switch (id)
			{
			case "claude-code":
				InstallClaude(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "settings.json"), Path.Combine(text, "hook.ps1"));
				return "Hooks добавлены с сохранением прежних настроек и резервной копией .bak. Перезапусти Claude Code. Включи его в каталоге и автовыбор.";
			case "vs-code":
			case "cursor":
			case "vscodium":
			{
				string path;
				if (id == "cursor")
				{
					path = ".cursor";
				}
				else
				{
					path = ((id == "vscodium") ? ".vscode-oss" : ".vscode");
				}
				string text2 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), path, "extensions", "nowcast-local.nowcast-local-presence-1.0.0");
				Directory.CreateDirectory(text2);
				string[] files = Directory.GetFiles(text);
				foreach (string text3 in files)
				{
					File.Copy(text3, Path.Combine(text2, Path.GetFileName(text3)), true);
				}
				return "Расширение установлено локально. Полностью перезапусти редактор. Работает в доверенных локальных проектах. Включи программу в каталоге и автовыбор.";
			}
			default:
				Process.Start(new ProcessStartInfo(text)
				{
					UseShellExecute = true
				});
				return "Файлы подготовлены. " + Instructions(id) + " Включи приложение в каталоге и выбери автовыбор активности.";
			}
		}

		internal static void InstallClaude(string file, string hook)
		{
			JavaScriptSerializer json = new JavaScriptSerializer();
			Dictionary<string, object> dictionary = (File.Exists(file) ? json.Deserialize<Dictionary<string, object>>(File.ReadAllText(file)) : new Dictionary<string, object>());
			if (dictionary == null)
			{
				throw new IOException("Не удалось прочитать настройки Claude Code.");
			}
			object value;
			Dictionary<string, object> dictionary2;
			if (dictionary.TryGetValue("hooks", out value))
			{
				dictionary2 = value as Dictionary<string, object>;
				if (dictionary2 == null)
				{
					throw new IOException("Неизвестный формат hooks; исходный файл сохранён.");
				}
			}
			else
			{
				dictionary2 = new Dictionary<string, object>();
			}
			string[] array = new string[7] { "SessionStart", "UserPromptSubmit", "PreToolUse", "PostToolUse", "Stop", "Notification", "SessionEnd" };
			foreach (string key in array)
			{
				List<object> list = new List<object>();
				if (dictionary2.TryGetValue(key, out value))
				{
					IEnumerable obj = value as IEnumerable;
					if (obj == null || value is string)
					{
						throw new IOException("Неизвестный формат события hooks.");
					}
					foreach (object item in obj)
					{
						list.Add(item);
					}
				}
				string value2 = "powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + hook.Replace('\\', '/') + "\"";
				if (!list.Any((object e) => json.Serialize(e).Contains("/claude-code/hook.ps1")))
				{
					Dictionary<string, object> dictionary3 = new Dictionary<string, object>
					{
						{ "type", "command" },
						{ "command", value2 },
						{ "timeout", 3 }
					};
					list.Add(new Dictionary<string, object> { 
					{
						"hooks",
						new Dictionary<string, object>[1] { dictionary3 }
					} });
				}
				dictionary2[key] = list;
			}
			dictionary["hooks"] = dictionary2;
			Directory.CreateDirectory(Path.GetDirectoryName(file));
			Atomic.Write(file, json.Serialize(dictionary));
		}

		internal static string Instructions(string id)
		{
			switch (id)
			{
			case "mpd":
				return "В конфигурации MPD используй bind_to_address 127.0.0.1, порт 6600 и право read для локального подключения. Включи Music Player Daemon в каталоге и автовыбор. Сервер с обязательным паролем без права чтения не поддерживается.";
			case "vlc":
				return "VLC 3.x для Windows. Скопируй nowcast.lua в %APPDATA%/vlc/lua/intf. Добавь к обычному запуску VLC параметры --extraintf=luaintf --lua-intf=nowcast. Перезапусти VLC и включи его в каталоге.";
			case "sublime-text":
				return "Sublime Text 4 → Preferences → Browse Packages → User. Скопируй nowcast_presence.py.";
			case "freecad":
				return "Macro → Macros → открой Nowcast.FCMacro и нажми Execute. Повтори при новом запуске FreeCAD.";
			case "krita":
				return "Settings → Manage Resources → Open Resource Folder. Скопируй nowcast.desktop и папку nowcast в pykrita. После перезапуска включи Nowcast в Python Plugin Manager.";
			case "qgis":
				return "Settings → User Profiles → Open Active Profile Folder. Скопируй папку nowcast в python/plugins и включи Nowcast в Plugins → Manage and Install Plugins.";
			case "kodi":
				return "Kodi 19+ для Windows. Скопируй service.nowcast в %APPDATA%/Kodi/addons. Перезапусти Kodi и включи Nowcast в My add-ons → Services.";
			case "obsidian":
				return "Скопируй main.js и manifest.json в .obsidian/plugins/nowcast-local выбранного хранилища. Включи Nowcast в Settings → Community plugins. Имена заметок и хранилища будут видны в Discord.";
			case "mpv":
				return "Скопируй nowcast.lua в %APPDATA%/mpv/scripts (для portable — portable_config/scripts). Перезапусти mpv и открой файл.";
			case "vim":
				return "Скопируй nowcast.vim в ~/vimfiles/plugin (для Vim из Git Bash — ~/.vim/plugin). Перезапусти Vim с поддержкой +timers и открой файл.";
			case "emacs":
				return "Загрузи nowcast.el через M-x load-file. Для автозапуска добавь (load-file \"путь/nowcast.el\") в init.el.";
			case "aseprite":
				return "Aseprite 1.3 с Lua JSON. File → Scripts → Open Scripts Folder, скопируй nowcast.lua, выбери Rescan и запусти скрипт. Разреши запись локального файла.";
			case "godot":
				return "Godot 4 → скопируй addons/nowcast в проект, включи Nowcast в Project Settings → Plugins и открой сцену.";
			case "unity-editor":
				return "Скопируй NowcastEditor.cs в Assets/Editor своего проекта и дождись компиляции Unity Editor.";
			case "factorio":
				return "Factorio 2.0 → скопируй nowcast_1.0.0 в %APPDATA%/Factorio/mods и включи мод. Работает в одиночной игре со стандартным каталогом script-output. Мод влияет на доступность достижений Steam в этом сохранении.";
			case "renoise":
				return "Renoise с API 6.2 → открой com.nowcast.Presence.xrnx из подготовленной папки и подтверди установку инструмента.";
			case "ets2":
				return "При запущенном совместимом Funbit ETS2 Telemetry Server проверь /api/ets2/telemetry на 127.0.0.1:25555. Настрой свой локальный сервер по его документации.";
			case "ats":
				return "Нужен локальный Funbit Telemetry Server с поддержкой ATS. Проверь /api/ets2/telemetry на 127.0.0.1:25555.";
			case "intellij-idea":
				return "Нужна совместимая версия LivePlugin для этой IDE. Settings → Plugins → LivePlugin. В Live Plugins создай локальный Groovy Plugin, замени plugin.groovy подготовленным файлом и нажми Run Plugin. Можно включить Run Plugins on IDE Start.";
			case "pycharm":
				return "Нужна совместимая версия LivePlugin для этой IDE. Settings → Plugins → LivePlugin. В Live Plugins создай локальный Groovy Plugin, замени plugin.groovy подготовленным файлом и нажми Run Plugin. Можно включить Run Plugins on IDE Start.";
			case "webstorm":
				return "Нужна совместимая версия LivePlugin для этой IDE. Settings → Plugins → LivePlugin. В Live Plugins создай локальный Groovy Plugin, замени plugin.groovy подготовленным файлом и нажми Run Plugin. Можно включить Run Plugins on IDE Start.";
			case "rider":
				return "Нужна совместимая версия LivePlugin для этой IDE. Settings → Plugins → LivePlugin. В Live Plugins создай локальный Groovy Plugin, замени plugin.groovy подготовленным файлом и нажми Run Plugin. Можно включить Run Plugins on IDE Start.";
			case "clion":
				return "Нужна совместимая версия LivePlugin для этой IDE. Settings → Plugins → LivePlugin. В Live Plugins создай локальный Groovy Plugin, замени plugin.groovy подготовленным файлом и нажми Run Plugin. Можно включить Run Plugins on IDE Start.";
			case "phpstorm":
				return "Нужна совместимая версия LivePlugin для этой IDE. Settings → Plugins → LivePlugin. В Live Plugins создай локальный Groovy Plugin, замени plugin.groovy подготовленным файлом и нажми Run Plugin. Можно включить Run Plugins on IDE Start.";
			case "goland":
				return "Нужна совместимая версия LivePlugin для этой IDE. Settings → Plugins → LivePlugin. В Live Plugins создай локальный Groovy Plugin, замени plugin.groovy подготовленным файлом и нажми Run Plugin. Можно включить Run Plugins on IDE Start.";
			case "rubymine":
				return "Нужна совместимая версия LivePlugin для этой IDE. Settings → Plugins → LivePlugin. В Live Plugins создай локальный Groovy Plugin, замени plugin.groovy подготовленным файлом и нажми Run Plugin. Можно включить Run Plugins on IDE Start.";
			case "datagrip":
				return "Нужна совместимая версия LivePlugin для этой IDE. Settings → Plugins → LivePlugin. В Live Plugins создай локальный Groovy Plugin, замени plugin.groovy подготовленным файлом и нажми Run Plugin. Можно включить Run Plugins on IDE Start.";
			case "android-studio":
				return "Нужна совместимая версия LivePlugin для этой IDE. Settings → Plugins → LivePlugin. В Live Plugins создай локальный Groovy Plugin, замени plugin.groovy подготовленным файлом и нажми Run Plugin. Можно включить Run Plugins on IDE Start.";
			case "dota-2":
				return "3. Добавь параметр в Steam\nБиблиотека → ПКМ по Dota 2 → Свойства → Общие → Параметры запуска. Вставь -gamestateintegration. Если там уже есть текст, допиши параметр через пробел; прежние параметры оставь. Повторно добавлять его не нужно.\n\n4. Перезапусти игру\nПолностью закрой Dota 2 и запусти снова через Steam. Nowcast и настольный Discord должны работать.\n\n5. Проверь в матче\nЗайди в тренировку с ботами или обычный матч. Здесь появится «Данные подключены», а в активности — герой, уровень, K/D/A и время матча. Обновление примерно раз в 4 секунды. В меню личной статистики нет.\n\nЕсли сигнала нет\nПроверь путь и параметр запуска, затем перезапусти игру. Если вместо Dota остаётся свой статус — нажми «Подключить Dota 2» ещё раз. Свои правила в разделе «Приложения» имеют приоритет над каталогом.";
			case "counter-strike-2":
				return "2. Перезапусти CS2\nПосле подключения полностью закрой игру и запусти снова через Steam. Дополнительный параметр запуска не нужен.\n\n3. Зайди на карту\nОставь Nowcast и настольный Discord открытыми. Здесь появится «Данные подключены». В активности будут карта, раунд и K/D/A, если режим игры передаёт эти данные.";
			case "claude-code":
				return "Кнопка добавит локальные hooks в ~/.claude/settings.json, сохранив остальные настройки. Передаются только имя папки проекта и событие. Промпты, ответы, команды и содержимое файлов не читаются. Событие без обновлений исчезает через 2 минуты.";
			case "vs-code":
			case "vscodium":
			case "cursor":
				return "Кнопка установит локальное расширение. Перезапусти редактор. Передаются имя рабочей папки, имя файла, язык и отладка. Содержимое файлов и полные пути не читаются. Удаление: Extensions → Nowcast Local Presence → Uninstall.";
			case "blender":
				return "Подготовь файлы. Blender → Preferences → Add-ons → Install from Disk → nowcast_presence.py; включи Nowcast Local Presence. Для новых версий может потребоваться Legacy Add-on. Передаются имя .blend, сцена, кадр и состояние рендера.";
			case "fl-studio":
				return "Подготовь файлы. Скопируй device_Nowcast.py в пользовательскую папку FL Studio/Settings/Hardware/Nowcast. MIDI Settings → выбери свободный входной MIDI-порт → Controller type: Nowcast Local Presence. Если порта нет, нужен виртуальный MIDI-порт; драйвер Nowcast не устанавливает. Не заменяй скрипт своего контроллера. Название проекта требует API v38; на старых версиях остаётся название FL Studio.";
			case "reaper":
				return "Подготовь файлы. Actions → Show action list → ReaScript: Load → Nowcast.lua, затем Run. Для постоянного запуска добавь действие в свой startup workflow. Передаются имя проекта, BPM, число дорожек и транспорт.";
			case "obs-studio":
				return "Подготовь файлы. OBS → Инструменты → Скрипты → + → Nowcast.lua. Python, WebSocket и ключ эфира не нужны. Передаются имя сцены, состояние эфира и записи.";
			case "neovim":
				return "Подготовь файлы. Скопируй nowcast.lua в stdpath('config')/lua/, затем добавь require('nowcast').setup() в init.lua. Требуется Neovim 0.10+. Передаются имя проекта, файла, язык и режим.";
			default:
				return "";
			}
		}
	}
}
