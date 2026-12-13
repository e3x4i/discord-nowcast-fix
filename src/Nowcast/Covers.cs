using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Nowcast
{
	internal static class Covers
	{
		public class Entry
		{
			public string Url;

			public bool FromITunes;

			public DateTime Renew;

			public DateTime Gone;
		}

		public class Result
		{
			public Entry Entry;

			public string Print;

			public bool Failed;

			public bool Answered;

			public bool Permanent;

			public long RetryVersion;

			public string Error;
		}

		private class Seen
		{
			public string Key;

			public string Print;

			public string Album;
		}

		private class FileState
		{
			public string Print;

			public Entry Entry;

			public Task<Result> Job;

			public DateTime RetryAt;

			public int Failures;

			public long RetryVersion;
		}

		private class PictureProgress
		{
			public string Print;

			public string Message;
		}

		private static readonly Dictionary<string, Entry> cache = new Dictionary<string, Entry>();

		private static readonly Dictionary<string, Entry> byPrint = new Dictionary<string, Entry>();

		private static readonly Dictionary<string, DateTime> retryAt = new Dictionary<string, DateTime>();

		private static readonly Dictionary<string, int> failures = new Dictionary<string, int>();

		private static readonly HashSet<string> searched = new HashSet<string>();

		private static DateTime iTunesPausedUntil;

		private static readonly object iTunesBook = new object();

		private static readonly Dictionary<string, Seen> lastByApp = new Dictionary<string, Seen>();

		private static readonly Dictionary<string, int> staleLooks = new Dictionary<string, int>();

		private static readonly Dictionary<string, int> noPicture = new Dictionary<string, int>();

		private const int PictureLooks = 5;

		private const int LookEvery = 5;

		private static string current;

		private static string mode;

		public static Func<DateTime> Now = () => DateTime.Now;

		public static Func<Track, byte[]> ReadPicture = Media.ReadThumbnail;

		public static Func<byte[], Hosts.Uploaded> Upload = (byte[] image) => Hosts.Upload(CoverImage.Prepare(image));

		public static Func<Track, Result> LookUp = FromITunes;

		public static Func<byte[], string, Hosts.Uploaded> UploadOwn = (byte[] image, string slot) => Hosts.UploadOwn(CoverImage.Prepare(image), slot);

		private static readonly Dictionary<string, Task<Result>> pending = new Dictionary<string, Task<Result>>();

		private static readonly ConcurrentDictionary<string, PictureProgress> progress = new ConcurrentDictionary<string, PictureProgress>();

		private static readonly ConcurrentDictionary<string, long> retryRequests = new ConcurrentDictionary<string, long>();

		private static readonly Dictionary<string, FileState> files = new Dictionary<string, FileState>();

		public static event Action Ready;

		private static void Notify()
		{
			Action ready = Ready;
			if (ready != null)
			{
				ready();
			}
		}

		public static string Find(Track track, Settings settings)
		{
			bool flag = settings.CoverSource == "itunes";
			bool flag2 = flag || settings.CoverSearch;
			string key = track.Key;
			DateTime dateTime = Now();
			string text = settings.CoverSource + "|" + settings.CoverSearch;
			if (text != mode)
			{
				Reset();
				mode = text;
			}
			if (cache.Count + retryAt.Count > 1000)
			{
				Reset();
			}
			if (key != current)
			{
				current = key;
				retryAt.Remove(key);
				failures.Remove(key);
				noPicture.Remove(key);
			}
			var film = FilmPosters.Title(track);
            if (film != null) return flag2 ? FindFilmPoster(film, dateTime) : null;
            Task<Result> value;
            if (pending.TryGetValue(key, out value))
			{
				if (!value.IsCompleted)
				{
					return Usable(key, dateTime);
				}
				pending.Remove(key);
				Take(key, value.Result, flag, dateTime);
			}
			Entry value2;
			cache.TryGetValue(key, out value2);
			if (value2 != null && dateTime >= value2.Gone)
			{
				cache.Remove(key);
				value2 = null;
			}
			bool flag3 = value2 != null && (dateTime >= value2.Renew || (value2.FromITunes && !flag));
			if (value2 != null && !flag3)
			{
				return value2.Url;
			}
			DateTime value3;
			if (retryAt.TryGetValue(key, out value3) && dateTime < value3)
			{
				return Usable(key, dateTime);
			}
			byte[] image;
			try
			{
				image = ReadPicture(track);
			}
			catch (Exception e)
			{
				Log.Write("Cover not read: " + Message(e));
				image = null;
			}
			if (((flag && value2 == null) & flag2) && !searched.Contains(key) && ITunesOpen(dateTime))
			{
				byte[] picture = ((image != null && !IsStale(track, CoverImage.Fingerprint(image))) ? image : null);
				Start(key, () =>
				{
					Result result = LookUp(track);
					if (result.Entry == null && picture != null)
					{
						Result result2 = FromPlayer(track, picture, null, false);
						result2.Answered = result.Answered;
						return result2;
					}
					return result;
				});
				return null;
			}
			if (image != null)
			{
				string print = CoverImage.Fingerprint(image);
				if (IsStale(track, print))
				{
					retryAt[key] = dateTime.AddSeconds(1.0);
					return Usable(key, dateTime);
				}
				lastByApp[track.App] = new Seen
				{
					Key = key,
					Print = print,
					Album = track.Album
				};
				Entry value4;
				if (byPrint.TryGetValue(print, out value4) && dateTime < value4.Renew)
				{
					cache[key] = value4;
					return value4.Url;
				}
				bool orITunes = ((value2 == null) & flag2) && !searched.Contains(key) && ITunesOpen(dateTime);
				Start(key, () => FromPlayer(track, image, print, orITunes));
				return Usable(key, dateTime);
			}
			if (value2 != null)
			{
				retryAt[key] = dateTime.AddSeconds(5.0);
				return value2.Url;
			}
			int value5;
			noPicture.TryGetValue(key, out value5);
			value5 = (noPicture[key] = value5 + 1);
			if (flag2 && value5 >= 5 && !searched.Contains(key) && ITunesOpen(dateTime))
			{
				Start(key, () => LookUp(track));
				return null;
			}
			retryAt[key] = dateTime.AddSeconds((value5 < 5) ? 1 : 5);
			return null;
		}

		private static string FindFilmPoster(string title, DateTime now)
        {
            var key = "film-poster|" + title;
            Task<Result> job;
            if (pending.TryGetValue(key, out job))
            {
                if (!job.IsCompleted) return null;
                pending.Remove(key);
                Take(key, job.Result, false, now);
            }
            DateTime retry;
            if (!searched.Contains(key) && (!retryAt.TryGetValue(key, out retry) || now >= retry))
                Start(key, () => FilmPosters.Find(title));
            return Usable(key, now);
        }

        private static void Take(string key, Result result, bool iTunesFirst, DateTime now)
		{
			if (result.Answered)
			{
				searched.Add(key);
			}
			if (result.Entry != null)
			{
				cache[key] = result.Entry;
				if (result.Print != null)
				{
					byPrint[result.Print] = result.Entry;
				}
				failures.Remove(key);
				retryAt.Remove(key);
				if (result.Entry.FromITunes && !iTunesFirst)
				{
					retryAt[key] = now.AddSeconds(5.0);
				}
			}
			else if (result.Failed)
			{
				int value;
				failures.TryGetValue(key, out value);
				value = (failures[key] = value + 1);
				retryAt[key] = now.AddSeconds(Math.Min(60, 1 << value));
			}
			else
			{
				retryAt[key] = now.AddSeconds(5.0);
			}
		}

		private static string Usable(string key, DateTime now)
		{
			Entry value;
			if (!cache.TryGetValue(key, out value) || !(now < value.Gone))
			{
				return null;
			}
			return value.Url;
		}

		public static void Reset()
		{
			cache.Clear();
			byPrint.Clear();
			retryAt.Clear();
			failures.Clear();
			searched.Clear();
			staleLooks.Clear();
			noPicture.Clear();
			lastByApp.Clear();
			pending.Clear();
			current = null;
		}

		private static void Start(string key, Func<Result> work)
		{
			Task<Result> task = Task.Run(() =>
			{
				try
				{
					return work();
				}
				catch (Exception e)
				{
					Log.Write("Cover lookup failed: " + Message(e));
					return new Result
					{
						Failed = true
					};
				}
			});
			pending[key] = task;
			task.ContinueWith((Task<Result> t) =>
			{
				Notify();
			});
		}

		private static Result FromPlayer(Track track, byte[] image, string print, bool orITunes)
		{
			DateTime dateTime = Now();
			try
			{
				Entry entry = Uploaded(Upload(image));
				Log.Write("Cover from the player: " + Engine.Describe(track) + " " + entry.Url + " (" + (int)(Now() - dateTime).TotalMilliseconds + " ms)");
				return new Result
				{
					Entry = entry,
					Print = print
				};
			}
			catch (Exception e)
			{
				Log.Write("Cover not uploaded, will try again: " + Message(e));
				if (!orITunes)
				{
					return new Result
					{
						Failed = true
					};
				}
				Result result = LookUp(track);
				result.Failed = true;
				return result;
			}
		}

		private static Entry Uploaded(Hosts.Uploaded uploaded)
		{
			DateTime dateTime = Now();
			return new Entry
			{
				Url = uploaded.Url,
				Renew = dateTime + TimeSpan.FromTicks(uploaded.Keep.Ticks * 8 / 10),
				Gone = dateTime + uploaded.Keep - TimeSpan.FromMinutes(10.0)
			};
		}

		public static string PictureStatus(string path)
		{
			FileInfo fileInfo = new FileInfo(path);
			if (!fileInfo.Exists)
			{
				return "";
			}
			string text = fileInfo.LastWriteTimeUtc.Ticks + ":" + fileInfo.Length;
			PictureProgress value;
			if (!progress.TryGetValue(path, out value) || !(value.Print == text))
			{
				return Text.PictureWaiting;
			}
			return value.Message;
		}

		private static void Progress(string path, string print, string message)
		{
			progress[path] = new PictureProgress
			{
				Print = print,
				Message = message
			};
		}

		public static void RetryPicture(string path)
		{
			retryRequests.AddOrUpdate(path, 1L, (string key, long version) => version + 1);
			FileInfo fileInfo = new FileInfo(path);
			if (fileInfo.Exists)
			{
				Progress(path, fileInfo.LastWriteTimeUtc.Ticks + ":" + fileInfo.Length, Text.PictureWaiting);
			}
			Notify();
		}

		public static string FindFile(string path)
		{
			DateTime dateTime = Now();
			FileState value;
			if (!files.TryGetValue(path, out value))
			{
				value = (files[path] = new FileState());
			}
			FileInfo fileInfo = new FileInfo(path);
			string print = (fileInfo.Exists ? (fileInfo.LastWriteTimeUtc.Ticks + ":" + fileInfo.Length) : null);
			if (print != value.Print)
			{
				value.Print = print;
				value.Entry = null;
				value.Failures = 0;
				value.RetryAt = DateTime.MinValue;
			}
			long requested;
			retryRequests.TryGetValue(path, out requested);
			if (requested != value.RetryVersion)
			{
				value.RetryVersion = requested;
				value.Entry = null;
				value.Failures = 0;
				value.RetryAt = DateTime.MinValue;
			}
			if (print == null)
			{
				return null;
			}
			if (value.Job != null)
			{
				if (!value.Job.IsCompleted)
				{
					return FileUsable(value, dateTime);
				}
				Result result = value.Job.Result;
				value.Job = null;
				if (result.Print == print && result.RetryVersion == requested)
				{
					if (result.Entry != null)
					{
						value.Entry = result.Entry;
						value.Failures = 0;
						Progress(path, print, Text.PictureUploaded);
					}
					else
					{
						value.RetryAt = (result.Permanent ? DateTime.MaxValue : dateTime.AddSeconds(Math.Min(60, 1 << Math.Min(6, ++value.Failures))));
						if (result.Permanent)
						{
							value.Entry = null;
						}
						Progress(path, print, result.Error ?? Text.PictureRetry);
					}
				}
			}
			if (value.Entry != null && dateTime < value.Entry.Renew)
			{
				return value.Entry.Url;
			}
			if (dateTime < value.RetryAt)
			{
				return FileUsable(value, dateTime);
			}
			string name = Path.GetFileName(path);
			Progress(path, print, Text.PictureUploading);
			value.Job = Task.Run(() =>
			{
				try
				{
					Entry entry = Uploaded(UploadOwn(File.ReadAllBytes(path), (path == Settings.OwnPicturePath) ? "status" : "fallback"));
					Log.Write("Picture " + name + ": " + entry.Url);
					return new Result
					{
						Entry = entry,
						Print = print,
						RetryVersion = requested
					};
				}
				catch (Exception ex)
				{
					Hosts.Rejected rejected = ex as Hosts.Rejected;
					bool flag = rejected != null || ex is InvalidDataException;
					string error = Text.PictureRetry;
					if (rejected != null)
					{
						error = ((rejected.Status == 403) ? Text.PictureBanned : ((rejected.Status == 451) ? Text.PictureBlocked : string.Format(Text.PictureRejected, rejected.Message)));
					}
					else if (ex is InvalidDataException)
					{
						error = ex.Message;
					}
					Log.Write("Picture " + name + " not uploaded" + (flag ? ": " : ", will try again: ") + Message(ex));
					return new Result
					{
						Failed = true,
						Print = print,
						Permanent = flag,
						Error = error,
						RetryVersion = requested
					};
				}
			});
			value.Job.ContinueWith((Task<Result> t) =>
			{
				Notify();
			});
			return FileUsable(value, dateTime);
		}

		private static string FileUsable(FileState state, DateTime now)
		{
			if (state.Entry == null || !(now < state.Entry.Gone))
			{
				return null;
			}
			return state.Entry.Url;
		}

		private static Result FromITunes(Track track)
		{
			bool answered;
			string text = Search(track, out answered);
			if (text == null)
			{
				return new Result
				{
					Answered = answered,
					Failed = !answered
				};
			}
			Log.Write("Cover from iTunes: " + Engine.Describe(track) + " " + text);
			Entry entry = new Entry
			{
				Url = text,
				FromITunes = true,
				Renew = DateTime.MaxValue,
				Gone = DateTime.MaxValue
			};
			return new Result
			{
				Entry = entry,
				Answered = true
			};
		}

		private static bool ITunesOpen(DateTime now)
		{
			lock (iTunesBook)
			{
				return now >= iTunesPausedUntil;
			}
		}

		private static bool IsStale(Track track, string print)
		{
			Seen value;
			if (!lastByApp.TryGetValue(track.App, out value) || value.Key == track.Key || value.Print != print)
			{
				return false;
			}
			if (track.Album != "" && string.Equals(value.Album, track.Album, StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}
			int value2;
			staleLooks.TryGetValue(track.Key, out value2);
			value2 = (staleLooks[track.Key] = value2 + 1);
			if (value2 > 4)
			{
				return false;
			}
			Log.Write("The picture of " + Engine.Describe(track) + " is still the previous track's, looking again");
			return true;
		}

		private static string Search(Track track, out bool answered)
		{
			answered = true;
			if (track.Source.IsVideo || track.Artist == "" || track.Title == "")
			{
				return null;
			}
			string text = Norm(Regex.Split(track.Artist, ",|&|\\bfeat\\.?|\\bft\\.?|\\bx\\b", RegexOptions.IgnoreCase)[0]);
			string text2 = Norm(track.Title);
			if (text.Length < 2 || text2.Length < 2)
			{
				return null;
			}
			string text3 = Uri.EscapeDataString(track.Artist + " " + Regex.Replace(track.Title, "\\s*[(\\[].*?[)\\]]", ""));
			string[] array = ((!Text.Ru) ? new string[1] { "US" } : new string[2] { "RU", "US" });
			foreach (string text4 in array)
			{
				try
				{
					using (HttpResponseMessage httpResponseMessage = Hosts.Http.GetAsync("https://itunes.apple.com/search?entity=song&limit=10&country=" + text4 + "&term=" + text3).Result)
					{
						int statusCode = (int)httpResponseMessage.StatusCode;
						if (statusCode == 403 || statusCode == 429)
						{
							lock (iTunesBook)
							{
								iTunesPausedUntil = Now().AddMinutes(10.0);
							}
						}
						if (!httpResponseMessage.IsSuccessStatusCode)
						{
							throw new InvalidOperationException(statusCode + " " + httpResponseMessage.ReasonPhrase);
						}
						string result = httpResponseMessage.Content.ReadAsStringAsync().Result;
						foreach (Dictionary<string, object> item in (ArrayList)new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(result)["results"])
						{
							string found = Norm((item["artistName"] as string) ?? "");
							string found2 = Norm((item["trackName"] as string) ?? "");
							string text5 = (item.ContainsKey("artworkUrl100") ? (item["artworkUrl100"] as string) : null);
							if (text5 != null && Alike(found, text) && Alike(found2, text2))
							{
								return text5.Replace("100x100bb", "600x600bb");
							}
						}
					}
				}
				catch (Exception e)
				{
					Log.Write("iTunes search failed: " + Message(e));
					answered = false;
					return null;
				}
			}
			return null;
		}

		private static string Norm(string text)
		{
			text = Regex.Replace(text, "[(\\[].*?[)\\]]", "");
			text = Regex.Replace(text, "\\s(feat|ft)\\.?\\s.*$", "", RegexOptions.IgnoreCase);
			return Regex.Replace(text.ToLowerInvariant(), "[^\\p{L}\\p{N}]", "");
		}

		private static bool Alike(string found, string wanted)
		{
			if (found == wanted)
			{
				return true;
			}
			if (Math.Min(found.Length, wanted.Length) >= 4)
			{
				if (!found.StartsWith(wanted))
				{
					return wanted.StartsWith(found);
				}
				return true;
			}
			return false;
		}

		private static string Message(Exception e)
		{
			return e.GetBaseException().Message;
		}
	}
}
