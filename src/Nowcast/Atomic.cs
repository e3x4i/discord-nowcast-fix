using System.IO;
using System.Text;

namespace Nowcast
{
	internal static class Atomic
	{
		private static readonly object gate = new object();

		public static void Write(string path, string contents)
		{
			lock (gate)
			{
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				string text = path + ".tmp";
				File.WriteAllText(text, contents, new UTF8Encoding(false));
				if (File.Exists(path))
				{
					File.Replace(text, path, path + ".bak");
				}
				else
				{
					File.Move(text, path);
				}
			}
		}
	}
}
