using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace Nowcast
{
	internal sealed class BadgeHistory
	{
		private readonly string path;

		private readonly HashSet<string> completed;

		internal int Count
		{
			get
			{
				lock (completed)
				{
					return completed.Count;
				}
			}
		}

		internal BadgeHistory(string folder)
		{
			path = Path.Combine(folder, "history.json");
			completed = Read();
		}

		private HashSet<string> Read()
		{
			if (!File.Exists(path))
			{
				return new HashSet<string>();
			}
			if (new FileInfo(path).Length > 4000000)
			{
				throw new InvalidDataException("История игр слишком большая.");
			}
			try
			{
				return new HashSet<string>(new JavaScriptSerializer
				{
					MaxJsonLength = 4000000
				}.Deserialize<string[]>(File.ReadAllText(path)) ?? new string[0]);
			}
			catch (Exception ex)
			{
				throw new InvalidDataException("Не удалось прочитать историю игр. Исходный файл сохранён. " + ex.Message);
			}
		}

		internal HashSet<string> Copy()
		{
			lock (completed)
			{
				return new HashSet<string>(completed);
			}
		}

		internal void Record(IEnumerable<string> ids)
		{
			lock (completed)
			{
				HashSet<string> hashSet = new HashSet<string>(completed);
				foreach (string id in ids)
				{
					hashSet.Add(id);
				}
				Atomic.Write(path, new JavaScriptSerializer
				{
					MaxJsonLength = 4000000
				}.Serialize(hashSet.ToArray()));
				completed.Clear();
				completed.UnionWith(hashSet);
			}
		}

		internal void Import(string file)
		{
			if (new FileInfo(file).Length > 4000000)
			{
				throw new InvalidDataException("История слишком большая.");
			}
			object obj = new JavaScriptSerializer
			{
				MaxJsonLength = 4000000
			}.DeserializeObject(File.ReadAllText(file));
			Dictionary<string, object> dictionary = obj as Dictionary<string, object>;
			object[] array = ((dictionary != null && dictionary.ContainsKey("played_ids")) ? dictionary["played_ids"] : obj) as object[];
			if (array == null || array.Any((object x) => !(x is string) || ((string)x).Length < 1 || ((string)x).Length > 24 || !((string)x).All(char.IsDigit)))
			{
				throw new InvalidDataException("Ожидается список ID игр или history.json от mimic.");
			}
			Record(array.Cast<string>());
		}

		internal void Export(string file)
		{
			Atomic.Write(file, new JavaScriptSerializer
			{
				MaxJsonLength = 4000000
			}.Serialize(Copy().ToArray()));
		}

		internal void Clear()
		{
			lock (completed)
			{
				Atomic.Write(path, "[]");
				completed.Clear();
			}
		}
	}
}
