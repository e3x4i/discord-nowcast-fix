using System;
using System.IO;

namespace Nowcast
{
	internal static class Migration
	{
        internal static void ImportFixRules()
        {
            var old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "discord-nowcast", "title-rules.json");
            var destination = Path.Combine(Log.Folder, "title-rules.json");
            if (!File.Exists(destination) && File.Exists(old))
            {
                try { Directory.CreateDirectory(Log.Folder); File.Copy(old, destination, false); }
                catch (IOException error) { Log.Write("Could not import saved title rules: " + error.GetType().Name); }
                catch (UnauthorizedAccessException) { Log.Write("Could not access saved title rules."); }
            }
        }
		internal static bool ImportOfficial(string root, string destination)
		{
			for (int num = 19; num > 0; num--)
			{
				string[] array = new string[2]
				{
					"official-r" + num,
					"3.4.2-beta" + num
				};
				foreach (string path in array)
				{
					string path2 = Path.Combine(root, path, "data");
					if (!Directory.Exists(path2))
					{
						continue;
					}
					string text = destination + ".import-" + Guid.NewGuid().ToString("N");
					try
					{
						CopyDirectory(new DirectoryInfo(path2), text);
						Directory.Move(text, destination);
						return true;
					}
					finally
					{
						if (Directory.Exists(text))
						{
							Directory.Delete(text, true);
						}
					}
				}
			}
			return false;
		}

		private static void CopyDirectory(DirectoryInfo source, string destination)
		{
			if ((source.Attributes & FileAttributes.ReparsePoint) != 0)
			{
				throw new IOException("Не удалось перенести данные из папки-ссылки.");
			}
			Directory.CreateDirectory(destination);
			foreach (FileSystemInfo item in source.EnumerateFileSystemInfos())
			{
				if ((item.Attributes & FileAttributes.ReparsePoint) == 0)
				{
					string text = Path.Combine(destination, item.Name);
					DirectoryInfo directoryInfo = item as DirectoryInfo;
					if (directoryInfo != null)
					{
						CopyDirectory(directoryInfo, text);
					}
					else
					{
						File.Copy(item.FullName, text);
					}
				}
			}
		}

		public static void ImportOnce()
		{
			string folder = Log.Folder;
			if (Directory.Exists(folder) || (Log.Installed && ImportOfficial(Log.InstallRoot, folder)))
			{
				return;
			}
			string fullPath = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "nowcast-v2-alpha", "data"));
			string text = folder + ".import";
			Directory.CreateDirectory(text);
			if (Directory.Exists(fullPath))
			{
				string text2 = Path.Combine(text, "legacy-backup");
				Directory.CreateDirectory(text2);
				string[] files = Directory.GetFiles(fullPath);
				foreach (string text3 in files)
				{
					string fileName = Path.GetFileName(text3);
					File.Copy(text3, Path.Combine(text2, fileName), true);
					switch (fileName)
					{
					case "config.json":
					case "presets.json":
					case "own-picture":
					case "fallback-picture":
					case "status-installation":
						File.Copy(text3, Path.Combine(text, fileName), true);
						break;
					}
				}
			}
			Directory.Move(text, folder);
		}
	}
}
