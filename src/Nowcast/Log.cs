using System;
using System.IO;
using System.Text;

namespace Nowcast
{
	internal static class Log
	{
        static Log() { }
		internal static readonly string InstallRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NowcastFixNative");

		internal static readonly bool Installed = string.Equals(Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar), Path.Combine(InstallRoot, "Client-r" + 20), StringComparison.OrdinalIgnoreCase);

		public static readonly string Folder = Installed ? Path.Combine(InstallRoot, "user-data") : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data");

		public static readonly string FilePath = Path.Combine(Folder, "log.txt");

		private static readonly object gate = new object();

		public static void Start()
		{
			Directory.CreateDirectory(Folder);
			lock (gate)
			{
				try
				{
					File.WriteAllText(FilePath, "", Encoding.UTF8);
				}
				catch (IOException)
				{
				}
			}
		}

		public static void Write(string text)
		{
			lock (gate)
			{
				try
				{
					FileInfo fileInfo = new FileInfo(FilePath);
					if (fileInfo.Exists && fileInfo.Length > 1048576)
					{
						File.WriteAllText(FilePath, "", Encoding.UTF8);
					}
					File.AppendAllText(FilePath, DateTime.Now.ToString("HH:mm:ss") + " " + text + Environment.NewLine, Encoding.UTF8);
				}
				catch (IOException)
				{
				}
				catch (UnauthorizedAccessException)
				{
				}
			}
		}
	}
}
