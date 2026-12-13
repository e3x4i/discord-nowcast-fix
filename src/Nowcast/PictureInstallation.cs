using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Nowcast
{
	internal static class PictureInstallation
	{
		private static readonly object gate = new object();

		internal static string IdentityPath = Path.Combine(Log.Folder, "status-installation");

		internal static string PublicId()
		{
			using (SHA256 sHA = SHA256.Create())
			{
				return BitConverter.ToString(sHA.ComputeHash(Encoding.UTF8.GetBytes(Installation()))).Replace("-", "").ToLowerInvariant();
			}
		}

		internal static string Installation()
		{
			lock (gate)
			{
				if (File.Exists(IdentityPath))
				{
					string text = File.ReadAllText(IdentityPath).Trim();
					if (!Regex.IsMatch(text, "^[a-f0-9]{64}$"))
					{
						throw new IOException("Invalid installation token");
					}
					return text;
				}
				Directory.CreateDirectory(Path.GetDirectoryName(IdentityPath));
				string text2 = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
				using (FileStream stream = new FileStream(IdentityPath, FileMode.CreateNew, FileAccess.Write))
				{
					using (StreamWriter streamWriter = new StreamWriter(stream))
					{
						streamWriter.Write(text2);
					}
				}
				return text2;
			}
		}
	}
}
