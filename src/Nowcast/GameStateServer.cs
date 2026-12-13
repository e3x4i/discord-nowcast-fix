using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Nowcast
{
	internal static class GameStateServer
	{
		internal const int Port = 28943;

		private static readonly object gate = new object();

		private static TcpListener listener;

		private static DateTime retry;

		internal static string Token
		{
			get
			{
				lock (gate)
				{
					Directory.CreateDirectory(DetailBridge.Folder);
					string path = Path.Combine(DetailBridge.Folder, "gsi-token.txt");
					if (!File.Exists(path))
					{
						Atomic.Write(path, Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"));
					}
					return File.ReadAllText(path).Trim();
				}
			}
		}

		internal static int BoundPort
		{
			get
			{
				lock (gate)
				{
					return (listener != null) ? ((IPEndPoint)listener.LocalEndpoint).Port : 0;
				}
			}
		}

		internal static void Ensure(bool enabled, int port = 28943)
		{
			lock (gate)
			{
				if (!enabled)
				{
					if (listener != null)
					{
						listener.Stop();
						listener = null;
					}
				}
				else
				{
					if (listener != null || DateTime.UtcNow < retry || Program.Offline)
					{
						return;
					}
					retry = DateTime.UtcNow.AddSeconds(30.0);
					try
					{
						TcpListener server = new TcpListener(IPAddress.Loopback, port);
						server.Start(4);
						listener = server;
						Thread thread = new Thread(() =>
						{
							Serve(server);
						});
						thread.IsBackground = true;
						thread.Name = "Nowcast GSI";
						thread.Start();
						return;
					}
					catch (SocketException ex)
					{
						Log.Write("GSI: " + ex.Message);
						return;
					}
				}
			}
		}

		private static void Serve(TcpListener server)
		{
			while (true)
			{
				TcpClient tcpClient;
				try
				{
					tcpClient = server.AcceptTcpClient();
				}
				catch (SocketException)
				{
					break;
				}
				catch (ObjectDisposedException)
				{
					break;
				}
				catch (InvalidOperationException)
				{
					break;
				}
				using (tcpClient)
				{
					try
					{
						tcpClient.ReceiveTimeout = 1500;
						tcpClient.SendTimeout = 1000;
						using (NetworkStream networkStream = tcpClient.GetStream())
						{
							List<byte> list = new List<byte>();
							int num;
							while (list.Count < 8192 && (num = networkStream.ReadByte()) >= 0)
							{
								list.Add((byte)num);
								int count = list.Count;
								if (count >= 4 && list[count - 4] == 13 && list[count - 3] == 10 && list[count - 2] == 13 && list[count - 1] == 10)
								{
									break;
								}
							}
							string text = Encoding.ASCII.GetString(list.ToArray());
							int result = 0;
							bool flag = text.StartsWith("POST / HTTP/1.1\r\n", StringComparison.Ordinal) || text.StartsWith("POST / HTTP/1.0\r\n", StringComparison.Ordinal);
							string[] array = text.Split(new string[1] { "\r\n" }, StringSplitOptions.None);
							foreach (string text2 in array)
							{
								if (text2.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
								{
									int.TryParse(text2.Substring(15).Trim(), out result);
								}
							}
							bool flag2 = false;
							if (flag && result > 0 && result <= 65536 && !text.ToLowerInvariant().Contains("transfer-encoding:"))
							{
								byte[] array2 = new byte[result];
								int j;
								int num2;
								for (j = 0; j < result; j += num2)
								{
									num2 = networkStream.Read(array2, j, result - j);
									if (num2 == 0)
									{
										break;
									}
								}
								if (j == result)
								{
									flag2 = Accept(Encoding.UTF8.GetString(array2), Token, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
								}
							}
							byte[] bytes = Encoding.ASCII.GetBytes("HTTP/1.1 " + (flag2 ? "200 OK" : "400 Bad Request") + "\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
							networkStream.Write(bytes, 0, bytes.Length);
						}
					}
					catch (IOException)
					{
					}
					catch (Exception ex5)
					{
						Log.Write("GSI request: " + ex5.GetType().Name);
					}
				}
			}
		}

		private static Dictionary<string, object> Obj(Dictionary<string, object> value, string key)
		{
			object value2;
			if (value == null || !value.TryGetValue(key, out value2))
			{
				return null;
			}
			return value2 as Dictionary<string, object>;
		}

		private static string Str(Dictionary<string, object> value, string key)
		{
			object value2;
			if (value == null || !value.TryGetValue(key, out value2))
			{
				return "";
			}
			return Convert.ToString(value2, CultureInfo.InvariantCulture);
		}

		private static int Num(Dictionary<string, object> value, string key)
		{
			int result;
			if (!int.TryParse(Str(value, key), out result))
			{
				return 0;
			}
			return result;
		}

		private static bool Flag(Dictionary<string, object> value, string key)
		{
			return Str(value, key).Equals("True", StringComparison.OrdinalIgnoreCase);
		}

		internal static bool Accept(string json, string token, long now)
		{
			if (json.Length > 65536)
			{
				return false;
			}
			try
			{
				Dictionary<string, object> dictionary = new JavaScriptSerializer
				{
					MaxJsonLength = 65536
				}.Deserialize<Dictionary<string, object>>(json);
				if (dictionary == null || string.IsNullOrEmpty(token) || Str(Obj(dictionary, "auth"), "token") != token)
				{
					return false;
				}
				int num = Num(Obj(dictionary, "provider"), "appid");
				object obj;
				switch (num)
				{
				default:
					obj = null;
					break;
				case 730:
					obj = "counter-strike-2";
					break;
				case 570:
					obj = "dota-2";
					break;
				}
				string text = (string)obj;
				if (text == null)
				{
					return false;
				}
				Dictionary<string, object> dictionary2 = Obj(dictionary, "map");
				Dictionary<string, object> dictionary3 = Obj(dictionary, "player");
				if (dictionary2 == null)
				{
					return false;
				}
				DetailSnapshot detailSnapshot = new DetailSnapshot
				{
					Updated = now
				};
				if (num == 570)
				{
					Dictionary<string, object> dictionary4 = Obj(dictionary, "hero");
					string text2 = Str(dictionary2, "game_state");
					string key = Str(dictionary4, "name");
					int num2 = Num(dictionary4, "level");
					bool flag = text2 == "DOTA_GAMERULES_STATE_GAME_IN_PROGRESS" || text2 == "DOTA_GAMERULES_STATE_PRE_GAME";
					bool flag2 = dictionary3 != null && dictionary3.ContainsKey("kills") && dictionary4 != null && num2 > 0;
					
					string text3;
					if (flag & flag2)
					{
						text3 = HeroName(key) + " · уровень " + num2;
					}
					else if (text2 == "DOTA_GAMERULES_STATE_HERO_SELECTION")
					{
						text3 = "Выбирает героя";
					}
					else
					{
						text3 = ((text2 == "DOTA_GAMERULES_STATE_POST_GAME") ? "Матч завершён" : "В меню Dota 2");
					}
					detailSnapshot.Title = text3;
					int num3 = Num(dictionary2, "clock_time");
					bool flag3 = Flag(dictionary2, "paused");
					detailSnapshot.State = ((flag & flag2) ? (Num(dictionary3, "kills") + " / " + Num(dictionary3, "deaths") + " / " + Num(dictionary3, "assists") + " · " + (flag3 ? "Пауза · " : "") + Clock(num3)) : "Dota 2");
					detailSnapshot.Paused = (!flag | flag3) || num3 < 0;
					detailSnapshot.Started = ((flag && num3 >= 0) ? (now - (long)num3 * 1000L) : 0);
				}
				else
				{
					Dictionary<string, object> dictionary5 = Obj(dictionary3, "match_stats");
					string text4 = Str(dictionary2, "name");
					detailSnapshot.Title = ((text4.Length > 0) ? text4 : "Counter-Strike 2") + " · раунд " + (Num(dictionary2, "round") + 1);
					detailSnapshot.State = ((dictionary5 == null) ? "В меню" : (Num(dictionary5, "kills") + " / " + Num(dictionary5, "deaths") + " / " + Num(dictionary5, "assists") + " · " + Str(Obj(dictionary, "round"), "phase")));
					detailSnapshot.Paused = true;
				}
				Directory.CreateDirectory(DetailBridge.Folder);
				Atomic.Write(DetailBridge.PathFor(text), new JavaScriptSerializer().Serialize(detailSnapshot));
				return true;
			}
			catch (ArgumentException)
			{
				return false;
			}
			catch (InvalidOperationException)
			{
				return false;
			}
			catch (FormatException)
			{
				return false;
			}
		}

		private static string Clock(int seconds)
		{
			long num = Math.Abs((long)seconds);
			return ((seconds < 0) ? "−" : "") + num / 60 + ":" + (num % 60).ToString("00");
		}

		private static string HeroName(string key)
		{
			try
			{
				string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "dota-heroes.json");
				string value;
				if (new JavaScriptSerializer().Deserialize<Dictionary<string, string>>(File.ReadAllText(path)).TryGetValue(key, out value))
				{
					return value;
				}
			}
			catch (IOException)
			{
			}
			string text = key.Replace("npc_dota_hero_", "").Replace('_', ' ');
			if (text.Length != 0)
			{
				return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(text);
			}
			return "Dota 2";
		}

		internal static string Configuration(string id = "dota-2")
		{
			string text = ((id == "counter-strike-2") ? "\"player_id\" \"1\" \"player_state\" \"1\" \"player_match_stats\" \"1\" \"round\" \"1\"" : "\"player\" \"1\" \"hero\" \"1\"");
			return "\"Nowcast\"\n{\n  \"uri\" \"http://127.0.0.1:" + 28943 + "/\"\n  \"timeout\" \"2.0\"\n  \"buffer\" \"1.0\"\n  \"throttle\" \"4.0\"\n  \"heartbeat\" \"10.0\"\n  \"auth\" { \"token\" \"" + Token + "\" }\n  \"data\" { \"provider\" \"1\" \"map\" \"1\" " + text + " }\n}\n";
		}
	}
}
