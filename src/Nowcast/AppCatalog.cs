using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;

namespace Nowcast
{
	internal static class AppCatalog
	{
		internal static readonly CatalogApp[] All = new CatalogApp[147]
		{
			new CatalogApp("fl-studio", "FL Studio", "Музыка", "FL|FL64|FL64 (scaled)"),
			new CatalogApp("ableton-live", "Ableton Live", "Музыка", "Ableton Live 12 Suite|Ableton Live 12 Standard|Ableton Live 12 Intro|Ableton Live 11 Suite|Ableton Live 11 Standard"),
			new CatalogApp("reaper", "REAPER", "Музыка", "reaper"),
			new CatalogApp("bitwig-studio", "Bitwig Studio", "Музыка", "Bitwig Studio"),
			new CatalogApp("cubase", "Cubase", "Музыка", "Cubase15|Cubase14|Cubase13|Cubase12|Cubase11|Cubase10.5"),
			new CatalogApp("nuendo", "Nuendo", "Музыка", "Nuendo14|Nuendo13|Nuendo12"),
			new CatalogApp("studio-one", "Studio One", "Музыка", "Studio One"),
			new CatalogApp("reason", "Reason", "Музыка", "Reason"),
			new CatalogApp("renoise", "Renoise", "Музыка", "Renoise"),
			new CatalogApp("lmms", "LMMS", "Музыка", "lmms"),
			new CatalogApp("cakewalk-sonar", "Cakewalk Sonar", "Музыка", "Sonar|Cakewalk"),
			new CatalogApp("cakewalk-next", "Cakewalk Next", "Музыка", "Cakewalk Next"),
			new CatalogApp("tracktion-waveform", "Tracktion Waveform", "Музыка", "Waveform"),
			new CatalogApp("mixcraft", "Mixcraft", "Музыка", "mixcraft10|mixcraft9|mixcraft"),
			new CatalogApp("pro-tools", "Pro Tools", "Музыка", "ProTools"),
			new CatalogApp("audacity", "Audacity", "Музыка", "Audacity"),
			new CatalogApp("sound-forge", "Sound Forge", "Музыка", "Forge180|Forge170|Forge160"),
			new CatalogApp("acid-pro", "ACID Pro", "Музыка", "acidpro"),
			new CatalogApp("ardour", "Ardour", "Музыка", "ardour|ardour-8.0|ardour-7.0"),
			new CatalogApp("fmod-studio", "FMOD Studio", "Музыка", "FMOD Studio"),
			new CatalogApp("wwise", "Wwise", "Музыка", "Wwise"),
			new CatalogApp("rekordbox", "Rekordbox", "Музыка", "rekordbox"),
			new CatalogApp("serato-dj-pro", "Serato DJ Pro", "Музыка", "Serato DJ Pro"),
			new CatalogApp("traktor-pro", "Traktor Pro", "Музыка", "Traktor"),
			new CatalogApp("blender", "Blender", "Графика и видео", "blender"),
			new CatalogApp("davinci-resolve", "DaVinci Resolve", "Графика и видео", "Resolve"),
			new CatalogApp("photoshop", "Photoshop", "Графика и видео", "Photoshop"),
			new CatalogApp("premiere-pro", "Premiere Pro", "Графика и видео", "Adobe Premiere Pro"),
			new CatalogApp("after-effects", "After Effects", "Графика и видео", "AfterFX"),
			new CatalogApp("illustrator", "Illustrator", "Графика и видео", "Illustrator"),
			new CatalogApp("audition", "Audition", "Графика и видео", "Adobe Audition"),
			new CatalogApp("adobe-animate", "Adobe Animate", "Графика и видео", "Animate"),
			new CatalogApp("indesign", "InDesign", "Графика и видео", "InDesign"),
			new CatalogApp("incopy", "InCopy", "Графика и видео", "InCopy"),
			new CatalogApp("dreamweaver", "Dreamweaver", "Графика и видео", "Dreamweaver"),
			new CatalogApp("lightroom-classic", "Lightroom Classic", "Графика и видео", "Lightroom"),
			new CatalogApp("adobe-xd", "Adobe XD", "Графика и видео", "Adobe XD"),
			new CatalogApp("krita", "Krita", "Графика и видео", "krita"),
			new CatalogApp("aseprite", "Aseprite", "Графика и видео", "Aseprite"),
			new CatalogApp("cinema-4d", "Cinema 4D", "Графика и видео", "Cinema 4D"),
			new CatalogApp("houdini", "Houdini", "Графика и видео", "houdini|houdinifx"),
			new CatalogApp("freecad", "FreeCAD", "Графика и видео", "FreeCAD"),
			new CatalogApp("figma", "Figma", "Графика и видео", "Figma"),
			new CatalogApp("gimp", "GIMP", "Графика и видео", "gimp-3|gimp-2.10|gimp"),
			new CatalogApp("inkscape", "Inkscape", "Графика и видео", "inkscape"),
			new CatalogApp("paint-net", "Paint.NET", "Графика и видео", "paintdotnet"),
			new CatalogApp("affinity-photo", "Affinity Photo", "Графика и видео", "Photo"),
			new CatalogApp("affinity-designer", "Affinity Designer", "Графика и видео", "Designer"),
			new CatalogApp("affinity-publisher", "Affinity Publisher", "Графика и видео", "Publisher"),
			new CatalogApp("obs-studio", "OBS Studio", "Графика и видео", "obs64|obs32"),
			new CatalogApp("claude-code", "Claude Code", "Код", "claude"),
            new CatalogApp("chatgpt", "ChatGPT", "Инструменты", "ChatGPT"),
			new CatalogApp("codex", "Codex (Desktop / CLI)", "Код", "Codex"),
			new CatalogApp("pi", "Pi CLI", "Код", "pi"),
			new CatalogApp("opencode", "OpenCode", "Код", "opencode"),
			new CatalogApp("vs-code", "VS Code", "Код", "Code|Code - Insiders"),
			new CatalogApp("cursor", "Cursor", "Код", "Cursor"),
			new CatalogApp("vscodium", "VSCodium", "Код", "VSCodium"),
			new CatalogApp("intellij-idea", "IntelliJ IDEA", "Код", "idea64|idea"),
			new CatalogApp("pycharm", "PyCharm", "Код", "pycharm64|pycharm"),
			new CatalogApp("webstorm", "WebStorm", "Код", "webstorm64|webstorm"),
			new CatalogApp("rider", "Rider", "Код", "rider64|rider"),
			new CatalogApp("clion", "CLion", "Код", "clion64|clion"),
			new CatalogApp("phpstorm", "PhpStorm", "Код", "phpstorm64|phpstorm"),
			new CatalogApp("goland", "GoLand", "Код", "goland64|goland"),
			new CatalogApp("rubymine", "RubyMine", "Код", "rubymine64|rubymine"),
			new CatalogApp("datagrip", "DataGrip", "Код", "datagrip64|datagrip"),
			new CatalogApp("android-studio", "Android Studio", "Код", "studio64"),
			new CatalogApp("visual-studio", "Visual Studio", "Код", "devenv"),
			new CatalogApp("neovim", "Neovim", "Код", "nvim"),
			new CatalogApp("notepad", "Notepad++", "Код", "notepad++"),
			new CatalogApp("sublime-text", "Sublime Text", "Код", "sublime_text"),
			new CatalogApp("zed", "Zed", "Код", "Zed"),
			new CatalogApp("lapce", "Lapce", "Код", "lapce"),
			new CatalogApp("pulsar", "Pulsar", "Код", "Pulsar"),
			new CatalogApp("eclipse", "Eclipse", "Код", "eclipse"),
			new CatalogApp("unity-editor", "Unity Editor", "Игровые редакторы", "Unity"),
			new CatalogApp("unreal-editor", "Unreal Editor", "Игровые редакторы", "UnrealEditor|UE4Editor"),
			new CatalogApp("godot", "Godot", "Игровые редакторы", "Godot|Godot_v4.5-stable_win64|Godot_v4.4-stable_win64|Godot_v4.3-stable_win64|Godot_v4.2-stable_win64"),
			new CatalogApp("roblox-studio", "Roblox Studio", "Игровые редакторы", "RobloxStudioBeta"),
			new CatalogApp("gamemaker", "GameMaker", "Игровые редакторы", "GameMaker"),
			new CatalogApp("word", "Word", "Документы", "WINWORD"),
			new CatalogApp("excel", "Excel", "Документы", "EXCEL"),
			new CatalogApp("powerpoint", "PowerPoint", "Документы", "POWERPNT"),
			new CatalogApp("outlook", "Outlook", "Документы", "OUTLOOK|olk"),
			new CatalogApp("obsidian", "Obsidian", "Документы", "Obsidian"),
			new CatalogApp("notion", "Notion", "Документы", "Notion"),
			new CatalogApp("windows-terminal", "Windows Terminal", "Инструменты", "WindowsTerminal"),
			new CatalogApp("wave-terminal", "Wave Terminal", "Инструменты", "Wave|waveterm"),
			new CatalogApp("docker-desktop", "Docker Desktop", "Инструменты", "Docker Desktop"),
			new CatalogApp("github-desktop", "GitHub Desktop", "Инструменты", "GitHubDesktop"),
			new CatalogApp("vmware-workstation", "VMware Workstation", "Инструменты", "vmware"),
			new CatalogApp("onecommander", "OneCommander", "Инструменты", "OneCommander"),
			new CatalogApp("remote-desktop-manager", "Remote Desktop Manager", "Инструменты", "RemoteDesktopManager"),
			new CatalogApp("tabularis", "Tabularis", "Инструменты", "Tabularis"),
			new CatalogApp("dota-2", "Dota 2", "Игры", "dota2"),
			new CatalogApp("counter-strike-2", "Counter-Strike 2", "Игры", "cs2"),
			new CatalogApp("gitkraken", "GitKraken", "Код", "gitkraken"),
			new CatalogApp("sublime-merge", "Sublime Merge", "Код", "sublime_merge"),
			new CatalogApp("dbeaver", "DBeaver", "Код", "dbeaver"),
			new CatalogApp("postman", "Postman", "Код", "Postman"),
			new CatalogApp("insomnia", "Insomnia", "Код", "Insomnia"),
			new CatalogApp("bruno", "Bruno", "Код", "bruno"),
			new CatalogApp("rstudio", "RStudio", "Код", "rstudio"),
			new CatalogApp("spyder", "Spyder", "Код", "spyder"),
			new CatalogApp("arduino-ide", "Arduino IDE", "Код", "Arduino IDE|arduino"),
			new CatalogApp("qt-creator", "Qt Creator", "Код", "qtcreator"),
			new CatalogApp("netbeans", "Apache NetBeans", "Код", "netbeans64|netbeans"),
			new CatalogApp("processing", "Processing", "Код", "processing"),
			new CatalogApp("handbrake", "HandBrake", "Графика и видео", "HandBrake"),
			new CatalogApp("vlc", "VLC", "Графика и видео", "vlc"),
			new CatalogApp("mpv", "mpv", "Графика и видео", "mpv"),
			new CatalogApp("shotcut", "Shotcut", "Графика и видео", "shotcut"),
			new CatalogApp("kdenlive", "Kdenlive", "Графика и видео", "kdenlive"),
			new CatalogApp("openshot", "OpenShot", "Графика и видео", "openshot-qt"),
			new CatalogApp("darktable", "darktable", "Графика и видео", "darktable"),
			new CatalogApp("rawtherapee", "RawTherapee", "Графика и видео", "rawtherapee"),
			new CatalogApp("scribus", "Scribus", "Графика и видео", "scribus"),
			new CatalogApp("digikam", "digiKam", "Графика и видео", "digikam"),
			new CatalogApp("typora", "Typora", "Документы", "Typora"),
			new CatalogApp("logseq", "Logseq", "Документы", "Logseq"),
			new CatalogApp("zettlr", "Zettlr", "Документы", "Zettlr"),
			new CatalogApp("mark-text", "Mark Text", "Документы", "MarkText"),
			new CatalogApp("zotero", "Zotero", "Документы", "zotero"),
			new CatalogApp("calibre", "Calibre", "Документы", "calibre"),
			new CatalogApp("thunderbird", "Thunderbird", "Документы", "thunderbird"),
			new CatalogApp("libreoffice", "LibreOffice", "Документы", "soffice.bin"),
			new CatalogApp("onlyoffice", "ONLYOFFICE", "Документы", "DesktopEditors"),
			new CatalogApp("sumatra-pdf", "SumatraPDF", "Документы", "SumatraPDF"),
			new CatalogApp("filezilla", "FileZilla", "Инструменты", "filezilla"),
			new CatalogApp("winscp", "WinSCP", "Инструменты", "WinSCP"),
			new CatalogApp("putty", "PuTTY", "Инструменты", "putty"),
			new CatalogApp("virtualbox", "VirtualBox", "Инструменты", "VirtualBoxVM|VirtualBox"),
			new CatalogApp("wireshark", "Wireshark", "Инструменты", "Wireshark"),
			new CatalogApp("7zip", "7-Zip", "Инструменты", "7zFM|7zG"),
			new CatalogApp("keepassxc", "KeePassXC", "Инструменты", "KeePassXC"),
			new CatalogApp("qbittorrent", "qBittorrent", "Инструменты", "qbittorrent"),
			new CatalogApp("everything", "Everything", "Инструменты", "Everything|Everything64"),
			new CatalogApp("powertoys", "PowerToys", "Инструменты", "PowerToys.Settings"),
			new CatalogApp("mpd", "Music Player Daemon", "Музыка", "mpd"),
			new CatalogApp("kodi", "Kodi", "Графика и видео", "kodi"),
			new CatalogApp("vim", "Vim", "Код", "vim|gvim"),
			new CatalogApp("emacs", "GNU Emacs", "Код", "emacs"),
			new CatalogApp("qgis", "QGIS", "Графика и видео", "qgis-bin|qgis-ltr-bin"),
			new CatalogApp("ets2", "Euro Truck Simulator 2", "Игры", "eurotrucks2"),
			new CatalogApp("ats", "American Truck Simulator", "Игры", "amtrucks"),
			new CatalogApp("factorio", "Factorio", "Игры", "factorio")
		};

		internal static string OptionsPath
		{
			get
			{
				return Path.Combine(Log.Folder, "applications.json");
			}
		}

		internal static CatalogOptions Read()
		{
			if (!File.Exists(OptionsPath))
			{
				return new CatalogOptions();
			}
			if (new FileInfo(OptionsPath).Length > 100000)
			{
				throw new InvalidDataException("Слишком большой файл настроек каталога.");
			}
			CatalogOptions catalogOptions = new JavaScriptSerializer().Deserialize<CatalogOptions>(File.ReadAllText(OptionsPath));
			if (catalogOptions == null || catalogOptions.Enabled == null)
			{
				throw new InvalidDataException("Не удалось прочитать настройки каталога.");
			}
			catalogOptions.Enabled = catalogOptions.Enabled.Distinct().ToList();
			return catalogOptions;
		}

		internal static void Save(CatalogOptions options)
		{
			Atomic.Write(OptionsPath, new JavaScriptSerializer().Serialize(options));
		}

		[DllImport("user32.dll")]
		private static extern IntPtr GetForegroundWindow();

		[DllImport("user32.dll")]
		private static extern uint GetWindowThreadProcessId(IntPtr window, out uint id);

		internal static List<AppProcess> Scan(IEnumerable<string> relevant)
		{
			HashSet<string> hashSet = new HashSet<string>(relevant, StringComparer.OrdinalIgnoreCase);
			List<AppProcess> list = new List<AppProcess>();
			uint id;
			GetWindowThreadProcessId(GetForegroundWindow(), out id);
			Process[] processes = Process.GetProcesses();
			foreach (Process process in processes)
			{
				using (process)
				{
					try
					{
						string processName = process.ProcessName;
						if (hashSet.Contains(processName))
						{
							long? startedAt = null;
							try
							{
								startedAt = new DateTimeOffset(process.StartTime.ToUniversalTime()).ToUnixTimeMilliseconds();
							}
							catch (Win32Exception)
							{
							}
							list.Add(new AppProcess
							{
								Name = processName,
								WindowTitle = process.MainWindowTitle,
								Id = process.Id,
								Foreground = (process.Id == id),
								StartedAt = startedAt
							});
						}
					}
					catch (InvalidOperationException)
					{
					}
					catch (Win32Exception)
					{
					}
				}
			}
			return list;
		}

		internal static CatalogApp Select(CatalogOptions options, IEnumerable<AppProcess> running)
		{
			AppProcess[] processes = running.ToArray();
			HashSet<string> enabled = new HashSet<string>(options.Enabled, StringComparer.Ordinal);
			CatalogApp[] source = All.Where((CatalogApp a) => enabled.Contains(a.Id) && processes.Any((AppProcess p) => a.Processes.Contains(p.Name, StringComparer.OrdinalIgnoreCase))).ToArray();
			return source.FirstOrDefault((CatalogApp a) => processes.Any((AppProcess p) => p.Foreground && a.Processes.Contains(p.Name, StringComparer.OrdinalIgnoreCase))) ?? source.FirstOrDefault();
		}

		internal static Preset Presence(CatalogApp app)
		{
			bool flag = app.Category == "Игры";
			string path = CatalogLogos.FileFor(app.Id);
			return new Preset
			{
				Id = "catalog-" + app.Id,
				Name = app.Name,
				ActivityName = app.Name,
				Type = "playing",
				Title = (flag ? "Играет в " : "Работает в ") + app.Name,
				Line2 = "",
				Timing = "elapsed",
				Picture = (File.Exists(path) ? Convert.ToBase64String(File.ReadAllBytes(path)) : null)
			};
		}
	}
}
