using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Win32.SafeHandles;

namespace Nowcast
{
	internal class Discord : IDisposable
	{
		internal sealed class UserProfile
		{
			internal readonly string Name;

			internal readonly string Avatar;

			internal readonly string Username;

			internal readonly string Id;

			internal readonly string Banner;

			internal readonly int? AccentColor;

			internal UserProfile(string name, string avatar, string username, string id, string banner, int? accentColor)
			{
				Name = name;
				Avatar = avatar;
				Username = username;
				Id = id;
				Banner = banner;
				AccentColor = accentColor;
			}
		}

		[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
		private struct FindData
		{
			public int Attributes;

			public int Created0;

			public int Created1;

			public int Accessed0;

			public int Accessed1;

			public int Written0;

			public int Written1;

			public int SizeHigh;

			public int SizeLow;

			public int Reserved0;

			public int Reserved1;

			[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
			public string Name;

			[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)]
			public string ShortName;
		}

		private const int Handshake = 0;

		private const int Frame = 1;

		private const int Close = 2;

		private const int Ping = 3;

		private const int Pong = 4;

		private readonly JavaScriptSerializer json = new JavaScriptSerializer();

		private NamedPipeClientStream pipe;

		private string lastMiss;

		internal static string UploadNick;

		private volatile UserProfile currentUser;

		public string LastMiss
		{
			get
			{
				return lastMiss;
			}
		}

		public bool IsDenied { get; private set; }

		public bool IsConnected
		{
			get
			{
				return pipe != null;
			}
		}

		public string ClientId { get; private set; }

		internal string ActivityName { get; private set; }

		internal UserProfile CurrentUser
		{
			get
			{
				return currentUser;
			}
		}

		public bool IsAlive
		{
			get
			{
				int available;
				if (pipe != null)
				{
					return PeekNamedPipe(pipe.SafePipeHandle, IntPtr.Zero, 0, IntPtr.Zero, out available, IntPtr.Zero);
				}
				return false;
			}
		}

		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern bool PeekNamedPipe(SafePipeHandle pipe, IntPtr buffer, int size, IntPtr read, out int available, IntPtr left);

		internal static UserProfile ReadUserProfile(Dictionary<string, object> user)
		{
			if (user == null)
			{
				return null;
			}
			string text = Value(user, "global_name").Trim();
			string text2 = Value(user, "username").Trim();
			if (text.Length == 0)
			{
				text = text2;
			}
			if (text.Length == 0)
			{
				return null;
			}
			string text3 = Value(user, "id");
			string text4 = Value(user, "avatar");
			string avatar = null;
			if (Regex.IsMatch(text3, "\\A[0-9]{16,21}\\z") && Regex.IsMatch(text4, "\\A(?:a_)?[a-f0-9]{32}\\z"))
			{
				avatar = "https://cdn.discordapp.com/avatars/" + text3 + "/" + text4 + ".png?size=128";
			}
			string banner = null;
			string text5 = Value(user, "banner");
			if (!Regex.IsMatch(text3, "\\A[0-9]{16,21}\\z"))
			{
				text3 = null;
			}
			if (text3 != null && Regex.IsMatch(text5, "\\A(?:a_)?[a-f0-9]{32}\\z"))
			{
				banner = "https://cdn.discordapp.com/banners/" + text3 + "/" + text5 + ".png?size=512";
			}
			int result;
			int? accentColor = ((int.TryParse(Value(user, "accent_color"), out result) && result >= 0 && result <= 16777215) ? new int?(result) : ((int?)null));
			return new UserProfile(text, avatar, text2, text3, banner, accentColor);
		}

		public bool Connect(string clientId, string activityName = null)
		{
			ActivityName = activityName;
			HashSet<string> hashSet = PipeNames();
			string text = "no discord-ipc pipe: Discord is closed, or it is the browser version";
			IsDenied = false;
			for (int i = 0; i < 10; i++)
			{
				string text2 = "discord-ipc-" + i;
				if (!hashSet.Contains(text2))
				{
					continue;
				}
				NamedPipeClientStream namedPipeClientStream = new NamedPipeClientStream(".", text2, PipeDirection.InOut, PipeOptions.Asynchronous);
				try
				{
					namedPipeClientStream.Connect(300);
				}
				catch (Exception ex)
				{
					if (ex is UnauthorizedAccessException)
					{
						IsDenied = true;
					}
					text = text2 + ": " + ex.Message;
					namedPipeClientStream.Dispose();
					continue;
				}
				try
				{
					Send(namedPipeClientStream, 0, new Dictionary<string, object>
					{
						{ "v", 1 },
						{ "client_id", clientId }
					});
					Dictionary<string, object> dictionary = Read(namedPipeClientStream);
					if (Value(dictionary, "evt") == "READY")
					{
						pipe = namedPipeClientStream;
						ClientId = clientId;
						object value = null;
						object value2;
						Dictionary<string, object> dictionary2 = (dictionary.TryGetValue("data", out value2) ? (value2 as Dictionary<string, object>) : null);
						if (dictionary2 != null)
						{
							dictionary2.TryGetValue("user", out value);
						}
						Dictionary<string, object> dictionary3 = value as Dictionary<string, object>;
						currentUser = ReadUserProfile(dictionary3);
						UploadNick = ((dictionary3 == null) ? null : Value(dictionary3, "username"));
						Log.Write("Connected to Discord" + ((dictionary3 == null) ? "" : (" as " + Value(dictionary3, "username"))));
						lastMiss = null;
						IsDenied = false;
						return true;
					}
					Log.Write("Discord refused: " + json.Serialize(dictionary));
				}
				catch (Exception ex2)
				{
					Log.Write("Discord refused: " + ex2.Message);
				}
				namedPipeClientStream.Dispose();
				text = null;
			}
			if (text != null && text != lastMiss)
			{
				Log.Write("Discord not found: " + text);
			}
			lastMiss = text;
			return false;
		}

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern IntPtr FindFirstFile(string pattern, out FindData data);

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern bool FindNextFile(IntPtr find, out FindData data);

		[DllImport("kernel32.dll")]
		private static extern bool FindClose(IntPtr find);

		private static HashSet<string> PipeNames()
		{
			HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			FindData data;
			IntPtr intPtr = FindFirstFile("\\\\.\\pipe\\*", out data);
			if (intPtr == new IntPtr(-1))
			{
				return hashSet;
			}
			try
			{
				do
				{
					if (data.Name != null)
					{
						hashSet.Add(data.Name);
					}
				}
				while (FindNextFile(intPtr, out data));
				return hashSet;
			}
			finally
			{
				FindClose(intPtr);
			}
		}

		public string SetActivity(Dictionary<string, object> activity)
		{
			Dictionary<string, object> dictionary = new Dictionary<string, object> { 
			{
				"pid",
				Process.GetCurrentProcess().Id
			} };
			if (activity != null)
			{
				dictionary["activity"] = activity;
			}
			Send(pipe, 1, new Dictionary<string, object>
			{
				{ "cmd", "SET_ACTIVITY" },
				{ "args", dictionary },
				{
					"nonce",
					Guid.NewGuid().ToString()
				}
			});
			Dictionary<string, object> dictionary2 = Read(pipe);
			if (Value(dictionary2, "evt") == "ERROR")
			{
				Dictionary<string, object> dictionary3 = dictionary2["data"] as Dictionary<string, object>;
				string text = ((dictionary3 == null) ? "" : Value(dictionary3, "message"));
				Log.Write("Discord did not take the status: " + text);
				return text;
			}
			return null;
		}

		public void Dispose()
		{
			currentUser = null;
			if (pipe != null)
			{
				try
				{
					pipe.Dispose();
				}
				catch (Exception)
				{
				}
				pipe = null;
				ClientId = null;
				UploadNick = null;
			}
		}

		private void Send(Stream stream, int op, object body)
		{
			byte[] bytes = Encoding.UTF8.GetBytes(json.Serialize(body));
			byte[] array = new byte[8 + bytes.Length];
			BitConverter.GetBytes(op).CopyTo(array, 0);
			BitConverter.GetBytes(bytes.Length).CopyTo(array, 4);
			bytes.CopyTo(array, 8);
			stream.Write(array, 0, array.Length);
			stream.Flush();
		}

		private Dictionary<string, object> Read(Stream stream)
		{
			while (true)
			{
				byte[] value = ReadExactly(stream, 8);
				int num = BitConverter.ToInt32(value, 0);
				int num2 = BitConverter.ToInt32(value, 4);
				string input = ((num2 > 0) ? Encoding.UTF8.GetString(ReadExactly(stream, num2)) : "{}");
				Dictionary<string, object> dictionary = json.Deserialize<Dictionary<string, object>>(input) ?? new Dictionary<string, object>();
				switch (num)
				{
				case 3:
					break;
				case 2:
					throw new IOException("Discord closed the connection: " + Value(dictionary, "message"));
				default:
					return dictionary;
				}
				Send(stream, 4, dictionary);
			}
		}

		private static byte[] ReadExactly(Stream stream, int count)
		{
			byte[] array = new byte[count];
			Task<int> task;
			for (int i = 0; i < count; i += task.Result)
			{
				task = stream.ReadAsync(array, i, count - i);
				if (!task.Wait(10000))
				{
					throw new IOException("Discord does not answer");
				}
				if (task.Result <= 0)
				{
					throw new IOException("Discord closed the connection");
				}
			}
			return array;
		}

		private static string Value(Dictionary<string, object> values, string key)
		{
			object value;
			if (!values.TryGetValue(key, out value) || value == null)
			{
				return "";
			}
			return value.ToString();
		}
	}
}
