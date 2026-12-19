using System;
using System.Collections.Generic;
using System.Linq;

namespace Nowcast
{
    internal static class SourceSelection
    {
        internal static Track Pick(IEnumerable<Track> sessions, Settings settings, string pin, string previousKey, bool includePaused, string previousApp = null, string previousSource = null)
        {
            var available = sessions.Where(t => !settings.Hides(t.App, t.Source.Name) &&
                (pin == null || string.Equals(t.Source.Name, pin, StringComparison.OrdinalIgnoreCase))).ToList();
            var playing = available.Where(t => t.IsPlaying).ToList();
            var candidates = playing.Count > 0 ? playing : (settings.ShowPaused || includePaused ? available : new List<Track>());
            // Keep the selected playing track even when another window becomes active.
            var previous = candidates.FirstOrDefault(t => t.Key == previousKey);
            if (previous != null) return previous;
            var sameSource = candidates.FirstOrDefault(t => previousApp != null &&
                string.Equals(t.App, previousApp, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(t.Source.Name, previousSource, StringComparison.OrdinalIgnoreCase));
            if (sameSource != null) return sameSource;
            var timed = candidates.Where(t => t.Duration > 0).ToList();
            if (timed.Count > 0) candidates = timed;
            return candidates.FirstOrDefault(t => t.IsCurrent) ?? candidates.FirstOrDefault();
        }

        internal static bool UseApplications(Settings settings, string pin, Track music, bool trial, bool hidden)
        {
            return !trial && !hidden && !settings.ShowsOwn && pin == null &&
                !(settings.PreferPlayingMedia && music != null && music.IsPlaying);
        }
    }
}
