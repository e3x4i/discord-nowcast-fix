using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Nowcast
{
	internal static class MpdPlayback
	{
		private static volatile DetailSnapshot latest;

		private static int pending;

		internal static DetailSnapshot Current(long now)
		{
			DetailSnapshot detailSnapshot = latest;
			if (detailSnapshot == null || Math.Abs(now - detailSnapshot.Updated) >= 9000)
			{
				return null;
			}
			return detailSnapshot;
		}

		internal static void Poll()
		{
			if (Interlocked.Exchange(ref pending, 1) != 0)
			{
				return;
			}
			Task.Run(() =>
			{
				try
				{
					latest = Query(6600);
				}
				catch (IOException)
				{
					latest = null;
				}
				catch (SocketException)
				{
					latest = null;
				}
				finally
				{
					Interlocked.Exchange(ref pending, 0);
				}
			});
		}

		internal static DetailSnapshot Query(int port)
		{
			using (TcpClient tcpClient = new TcpClient())
			{
				IAsyncResult asyncResult = tcpClient.BeginConnect(IPAddress.Loopback, port, null, null);
				using (WaitHandle waitHandle = asyncResult.AsyncWaitHandle)
				{
					if (!waitHandle.WaitOne(1200))
					{
						return null;
					}
					tcpClient.EndConnect(asyncResult);
				}
				int sendTimeout = (tcpClient.ReceiveTimeout = 1200);
				tcpClient.SendTimeout = sendTimeout;
				using (NetworkStream networkStream = tcpClient.GetStream())
				{
					using (MemoryStream memoryStream = new MemoryStream())
					{
						byte[] bytes = Encoding.ASCII.GetBytes("command_list_begin\nstatus\ncurrentsong\ncommand_list_end\nclose\n");
						networkStream.Write(bytes, 0, bytes.Length);
						byte[] array = new byte[2048];
						Stopwatch stopwatch = Stopwatch.StartNew();
						int count;
						while (stopwatch.ElapsedMilliseconds < 2000 && memoryStream.Length < 65536 && (count = networkStream.Read(array, 0, array.Length)) > 0)
						{
							memoryStream.Write(array, 0, count);
						}
						if (memoryStream.Length >= 65536 || stopwatch.ElapsedMilliseconds >= 2000)
						{
							return null;
						}
						return Parse(Encoding.UTF8.GetString(memoryStream.ToArray()));
					}
				}
			}
		}

		internal static DetailSnapshot Parse(string response)
		{
			string[] array = response.TrimEnd().Split('\n');
			if (array.Length < 3 || !array[0].StartsWith("OK MPD ") || array[array.Length - 1].Trim() != "OK")
			{
				return null;
			}
			Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			List<string> list = new List<string>();
			string[] array2 = array;
			foreach (string text in array2)
			{
				if (text.StartsWith("ACK "))
				{
					return null;
				}
				int num = text.IndexOf(": ", StringComparison.Ordinal);
				if (num <= 0)
				{
					continue;
				}
				string text2 = text.Substring(0, num);
				string value = text.Substring(num + 2).Trim();
				if (text2.Equals("Artist", StringComparison.OrdinalIgnoreCase))
				{
					if (value.Length > 0 && !list.Exists((string a) => a.Equals(value, StringComparison.OrdinalIgnoreCase)))
					{
						list.Add(value);
					}
				}
				else
				{
					dictionary[text2] = value;
				}
			}
			string value2;
			string value3;
			if (!dictionary.TryGetValue("state", out value2) || (value2 != "play" && value2 != "pause") || !dictionary.TryGetValue("Title", out value3) || string.IsNullOrWhiteSpace(value3))
			{
				return null;
			}
			string value4 = string.Join(", ", list);
			return new DetailSnapshot
			{
				Title = DetailBridge.Clean(value3),
				State = DetailBridge.Clean(value4),
				Paused = (value2 == "pause"),
				Updated = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
			};
		}
	}
}
