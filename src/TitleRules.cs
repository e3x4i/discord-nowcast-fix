using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;

namespace Nowcast
{
    sealed class TitleRule
    {
        public string App { get; set; }
        public string Prefix { get; set; }
        public string Suffix { get; set; }

        public static TitleRule Learn(Track original, string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return null;
            var source = original.Title.Trim();
            var start = source.IndexOf(title, StringComparison.Ordinal);
            if (start < 0 || source == title || source.IndexOf(title, start + 1, StringComparison.Ordinal) >= 0)
                return null;
            return new TitleRule
            {
                App = original.App,
                Prefix = source.Substring(0, start),
                Suffix = source.Substring(start + title.Length),
            };
        }

        public string Clean(Track track)
        {
            if (!string.Equals(App, track.App, StringComparison.OrdinalIgnoreCase)) return null;
            var title = track.Title.Trim();
            int length = title.Length - Prefix.Length - Suffix.Length;
            if (length <= 0 || !title.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)
                || !title.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase)) return null;
            var cleaned = title.Substring(Prefix.Length, length).Trim();
            return cleaned.Length == 0 ? null : cleaned;
        }
    }

    sealed class TitleRules
    {
        readonly string path;
        TitleRule[] rules = new TitleRule[0];

        public TitleRules(string path)
        {
            this.path = path;
            try
            {
                if (File.Exists(path))
                {
                    var stored = new JavaScriptSerializer().Deserialize<TitleRule[]>(File.ReadAllText(path));
                    if (stored != null) rules = stored.Where(rule => rule != null && !string.IsNullOrEmpty(rule.App)
                        && rule.Prefix != null && rule.Suffix != null && rule.Prefix.Length + rule.Suffix.Length > 0).ToArray();
                }
            }
            catch (Exception e) { Log.Write("Title rules could not be read: " + e.Message); }
        }

        public string Clean(Track track)
        {
            return Match(Volatile.Read(ref rules), track).Value ?? FilmPosters.Title(track) ?? track.Title;
        }

        public bool HasMatch(Track track)
        {
            return Match(Volatile.Read(ref rules), track).Key != null;
        }

        static KeyValuePair<TitleRule, string> Match(TitleRule[] rules, Track track)
        {
            TitleRule best = null;
            string title = null;
            var specificity = 0;
            foreach (var rule in rules)
            {
                int length = rule.Prefix.Length + rule.Suffix.Length;
                if (length < specificity) continue;
                var cleaned = rule.Clean(track);
                if (cleaned == null) continue;
                best = rule;
                title = cleaned;
                specificity = length;
            }
            return new KeyValuePair<TitleRule, string>(best, title);
        }

        public void Add(TitleRule rule)
        {
            var current = Volatile.Read(ref rules);
            if (current.Any(item => string.Equals(item.App, rule.App, StringComparison.OrdinalIgnoreCase)
                && string.Equals(item.Prefix, rule.Prefix, StringComparison.OrdinalIgnoreCase)
                && string.Equals(item.Suffix, rule.Suffix, StringComparison.OrdinalIgnoreCase))) return;
            Save(current.Concat(new[] { rule }).ToArray());
        }

        public bool RemoveMatch(Track track)
        {
            var current = Volatile.Read(ref rules);
            var match = Match(current, track).Key;
            if (match == null) return false;
            Save(current.Where(rule => rule != match).ToArray());
            return true;
        }

        void Save(TitleRule[] updated)
        {
            var temp = path + ".tmp";
            try
            {
                File.WriteAllText(temp, new JavaScriptSerializer().Serialize(updated));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                Volatile.Write(ref rules, updated);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
    }
}
