using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Nowcast
{
    static class FilmPosters
    {
        // Windows supplies the page title, but no tab URL. Require the browser
        // and the full title pattern before sending anything to Wikipedia.
        static readonly Regex RezkaTitle = new Regex(
            @"^смотреть\s+фильм\s+(.+?)\s+онлайн(?:\s+бесплатно)?\s+в\s+хорошем\s+качестве(?:\s+в\s+озвучке\s+\S.*?)?$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex FilmQualifier = new Regex(
            @"\s*\(фильм(?:,\s*\d{4})?\)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static string Title(Track track)
        {
            if (!track.Source.IsBrowser) return null;
            var match = RezkaTitle.Match(track.Title.Trim());
            return match.Success ? match.Groups[1].Value.Trim() : null;
        }

        public static Covers.Result Find(string title)
        {
            var query = "intitle:\"" + title.Replace("\"", "") + "\"";
            var url = "https://ru.wikipedia.org/w/api.php?action=query&format=json&formatversion=2"
                + "&generator=search&gsrnamespace=0&gsrlimit=12&gsrsearch=" + Uri.EscapeDataString(query)
                + "&prop=pageimages%7Cpageprops&ppprop=disambiguation&piprop=thumbnail&pithumbsize=400&pilicense=any";
            using (var request = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Get, url))
            {
                request.Headers.TryAddWithoutValidation("User-Agent",
                    "Discord-Nowcast/" + Program.Version + " (https://github.com/" + Program.Repo + ")");
                using (var response = Hosts.Http.SendAsync(request).GetAwaiter().GetResult())
                {
                    response.EnsureSuccessStatusCode();
                    var poster = Select(response.Content.ReadAsStringAsync().GetAwaiter().GetResult(), title);
                    return new Covers.Result
                    {
                        Answered = true,
                        Entry = poster == null ? null : new Covers.Entry
                        {
                            Url = poster, Gone = DateTime.MaxValue, Renew = DateTime.MaxValue,
                        },
                    };
                }
            }
        }

        sealed class Reply { public Query query { get; set; } public object error { get; set; } }
        sealed class Query { public List<Page> pages { get; set; } }
        sealed class Page
        {
            public string title { get; set; }
            public int index { get; set; }
            public Dictionary<string, object> pageprops { get; set; }
            public Thumbnail thumbnail { get; set; }
        }
        sealed class Thumbnail { public string source { get; set; } }

        internal static string Select(string json, string title)
        {
            var reply = new JavaScriptSerializer().Deserialize<Reply>(json);
            if (reply == null || reply.error != null) throw new InvalidOperationException("Wikipedia poster lookup failed");
            if (reply.query == null || reply.query.pages == null) return null;

            foreach (var page in reply.query.pages.OrderBy(p => p.index))
            {
                if (page.title == null || page.thumbnail == null
                    || (page.pageprops != null && page.pageprops.ContainsKey("disambiguation"))) continue;
                if (!string.Equals(FilmQualifier.Replace(page.title, ""), title, StringComparison.OrdinalIgnoreCase)) continue;

                Uri image;
                if (Uri.TryCreate(page.thumbnail.source, UriKind.Absolute, out image) && image.Scheme == Uri.UriSchemeHttps
                    && (image.Host == "upload.wikimedia.org" || image.Host == "thumb.wikimedia.org"))
                    return image.GetLeftPart(UriPartial.Path);
            }
            return null;
        }
    }
}
