using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace Nowcast
{
	internal sealed class UsageTime
	{
		private readonly object gate = new object();

		private readonly Func<long> milliseconds;

		private Dictionary<string, Dictionary<string, long>> totals;

		private string account;

		private string previous;

		private long last;

		private long saved;

		private bool dirty;

		private bool unavailable;

		private string FileName
		{
			get
			{
				return Path.Combine(Log.Folder, "usage-ms.json");
			}
		}

		internal UsageTime()
		{
			Stopwatch clock = Stopwatch.StartNew();
			milliseconds = () => clock.ElapsedMilliseconds;
		}

		internal UsageTime(Func<long> time)
		{
			milliseconds = time;
		}

		private void Load()
		{
			if (totals != null)
			{
				return;
			}
			try
			{
				totals = (File.Exists(FileName) ? new JavaScriptSerializer().Deserialize<Dictionary<string, Dictionary<string, long>>>(File.ReadAllText(FileName)) : new Dictionary<string, Dictionary<string, long>>());
				if (totals == null || totals.Values.Any((Dictionary<string, long> row) => row == null))
				{
					throw new InvalidDataException();
				}
			}
			catch (Exception ex)
			{
				unavailable = true;
				totals = new Dictionary<string, Dictionary<string, long>>();
				Log.Write("Usage data unavailable: " + ex.GetType().Name);
			}
		}

		internal void SelectAccount(string id)
		{
			lock (gate)
			{
				if (!(account == id))
				{
					Flush();
					previous = null;
					account = id;
				}
			}
		}

		internal void Sample(string source)
		{
			lock (gate)
			{
				long num = milliseconds();
				long num2 = num - last;
				if (account != null && previous != null && previous == source && num2 > 0 && num2 <= 5000)
				{
					Load();
					Dictionary<string, long> value;
					if (!totals.TryGetValue(account, out value))
					{
						value = (totals[account] = new Dictionary<string, long>());
					}
					long value2;
					value.TryGetValue(source, out value2);
					value[source] = value2 + num2;
					dirty = true;
				}
				previous = source;
				last = num;
				if (num - saved >= 15000)
				{
					Flush();
				}
			}
		}

		internal void Flush()
		{
			lock (gate)
			{
				if (dirty && !unavailable)
				{
					try
					{
						Atomic.Write(FileName, new JavaScriptSerializer().Serialize(totals));
						dirty = false;
					}
					catch (IOException ex)
					{
						Log.Write("Usage save: " + ex.Message);
					}
					catch (UnauthorizedAccessException ex2)
					{
						Log.Write("Usage save: " + ex2.Message);
					}
				}
				saved = milliseconds();
			}
		}

		internal KeyValuePair<string, long>[] Snapshot()
		{
			lock (gate)
			{
				Load();
				Dictionary<string, long> value;
				return (account != null && totals.TryGetValue(account, out value)) ? (from x in value
					where x.Value > 0
					orderby x.Value descending, x.Key
					select x).ToArray() : new KeyValuePair<string, long>[0];
			}
		}

		internal static string Duration(long ms)
		{
			if (ms <= 0)
			{
				return "0 с";
			}
			if (ms < 1000)
			{
				return "< 1 с";
			}
			long num = ms / 1000;
			long num2 = num / 60;
			if (num2 == 0L)
			{
				return num + " с";
			}
			if (num2 < 60)
			{
				return num2 + " мин" + ((num % 60 > 0) ? (" " + num % 60 + " с") : "");
			}
			return num2 / 60 + " ч " + num2 % 60 + " мин";
		}

		internal string Summary()
		{
			lock (gate)
			{
				KeyValuePair<string, long>[] array = Snapshot();
				if (unavailable)
				{
					return "Не удалось прочитать файл статистики";
				}
				if (account == null)
				{
					return "Определяем аккаунт…";
				}
				return (array.Length == 0) ? "Пока нет активности" : ("Всего " + Duration(array.Sum((KeyValuePair<string, long> x) => x.Value)) + " · " + array[0].Key + " " + Duration(array[0].Value));
			}
		}
	}
}
