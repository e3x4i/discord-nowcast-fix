using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Nowcast
{
	internal static class TruckTelemetry
	{
		private static readonly HttpClient http = new HttpClient(new HttpClientHandler
		{
			UseProxy = false,
			AllowAutoRedirect = false
		})
		{
			Timeout = TimeSpan.FromSeconds(2.0),
			MaxResponseContentBufferSize = 131072L
		};

		private static readonly object gate = new object();

		private static int busy;

		private static string source;

		private static DetailSnapshot latest;

		internal static DetailSnapshot Read(string id, long now)
		{
			lock (gate)
			{
				return (id == source && latest != null && Math.Abs(now - latest.Updated) < 9000) ? latest : null;
			}
		}

		internal static void Poll(IEnumerable<string> active)
		{
			if (!Program.Offline && active.Any((string id) => id == "ets2" || id == "ats") && Interlocked.Exchange(ref busy, 1) == 0)
			{
				Fetch();
			}
		}

		private static async void Fetch()
		{
			string id = null;
			DetailSnapshot value = null;
			try
			{
				value = Parse(await http.GetStringAsync("http://127.0.0.1:25555/api/ets2/telemetry").ConfigureAwait(false), out id);
			}
			catch (HttpRequestException)
			{
			}
			catch (TaskCanceledException)
			{
			}
			catch (ArgumentException)
			{
			}
			catch (InvalidOperationException)
			{
			}
			catch (FormatException)
			{
			}
			catch (OverflowException)
			{
			}
			finally
			{
				lock (gate)
				{
					source = id;
					latest = value;
				}
				Interlocked.Exchange(ref busy, 0);
			}
		}

		internal static DetailSnapshot Parse(string json, out string id)
		{
			id = null;
			Dictionary<string, object> dictionary = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
			object value;
			object value2;
			if (dictionary == null || !dictionary.TryGetValue("game", out value) || !dictionary.TryGetValue("truck", out value2))
			{
				return null;
			}
			Dictionary<string, object> dictionary2 = value as Dictionary<string, object>;
			Dictionary<string, object> dictionary3 = value2 as Dictionary<string, object>;
			object value3;
			if (dictionary2 == null || dictionary3 == null || !dictionary2.TryGetValue("connected", out value3) || !object.Equals(value3, true))
			{
				return null;
			}
			string text = NowcastAccountClient.Value(dictionary2, "gameName");
			if (text != "ETS2" && text != "ATS")
			{
				return null;
			}
			id = ((text == "ATS") ? "ats" : "ets2");
			object value4;
			double result;
			if (!dictionary3.TryGetValue("speed", out value4) || !double.TryParse(Convert.ToString(value4, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out result) || double.IsNaN(result) || double.IsInfinity(result))
			{
				return null;
			}
			object value5;
			bool flag = dictionary2.TryGetValue("paused", out value5) && object.Equals(value5, true);
			string text2 = DetailBridge.Clean(NowcastAccountClient.Value(dictionary3, "make") + " " + NowcastAccountClient.Value(dictionary3, "model"));
			return new DetailSnapshot
			{
				Title = ((text2.Length > 1) ? text2 : text),
				State = (flag ? "Пауза" : (Math.Round(result) + " км/ч")),
				Paused = flag,
				Updated = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
			};
		}
	}
}
