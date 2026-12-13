using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Nowcast
{
	internal sealed class AccountSessionStore
	{
		private readonly string path;

		private static readonly byte[] Purpose = Encoding.UTF8.GetBytes("Nowcast desktop refresh session v1");

		internal static string DefaultPath
		{
			get
			{
				return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NowcastFixNative", "account.session");
			}
		}

		internal AccountSessionStore(string path)
		{
			this.path = path;
		}

		internal string Read()
		{
			try
			{
				if (!File.Exists(path))
				{
					return null;
				}
				if (new FileInfo(path).Length > 4096)
				{
					return null;
				}
				return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path), Purpose, DataProtectionScope.CurrentUser));
			}
			catch (Exception ex)
			{
				if (!(ex is IOException) && !(ex is UnauthorizedAccessException) && !(ex is CryptographicException))
				{
					throw;
				}
				return null;
			}
		}

		internal void Write(string token)
		{
			byte[] bytes = Encoding.UTF8.GetBytes(token);
			byte[] bytes2;
			try
			{
				bytes2 = ProtectedData.Protect(bytes, Purpose, DataProtectionScope.CurrentUser);
			}
			finally
			{
				Array.Clear(bytes, 0, bytes.Length);
			}
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			string sourceFileName = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
			try
			{
				File.WriteAllBytes(sourceFileName, bytes2);
				if (File.Exists(path))
				{
					File.Replace(sourceFileName, path, null);
				}
				else
				{
					File.Move(sourceFileName, path);
				}
			}
			finally
			{
				if (File.Exists(sourceFileName))
				{
					File.Delete(sourceFileName);
				}
			}
		}

		internal void Clear()
		{
			if (File.Exists(path))
			{
				File.Delete(path);
			}
		}
	}
}
