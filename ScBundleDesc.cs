using System;
using System.Collections.Generic;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round BS1 (2026-12-05): the bundle items' descriptions name the units this world's sizes give them
    /// (BundleUnits&lt;Resource&gt;), not only the 1, 2, 3 written into Config/Localization.csv - and the packing station's
    /// description stops naming 1, 2, 3 once any resource has other sizes. Round DF1 (2026-12-07): the CSV's 1, 2, 3 is the
    /// texts' baseline (ScConfig.TextBundle*), no longer the settings' default (3, 5, 7; Luxury 2, 3, 4): every test here
    /// compares with the baseline, so at the shipped settings every sized text (all 21 sizes differ, Luxury's included), the
    /// old bundles' "worth one unit" and the station's sentence are rewritten; at an explicit 1,2,3 nothing is.
    ///
    /// Least invasive (the ScWatchDesc way, without a second row per text): the 42 sized and 10 old one-size description rows
    /// (52) stay as they are, and Apply (ModApi's GameStartDone, after ScConfig.EnsureParsed) rewrites only the phrase that names
    /// the units, in the game's Localization dictionary, language column by language column (only a column whose text has
    /// the English phrase; the CSV has English only):
    ///   - a sized bundle's text starts "One unit" / "Two units" / "Three units" (Small, Medium, Large): for a size that holds
    ///     another number it becomes scBundleUnitsLead ("{0} units") - "10 units of food for the community stockpile. ...";
    ///   - an old one-size bundle's text says "worth one unit": with a Small size above 1 it becomes scBundleWorthUnits
    ///     ("worth {0} units"; it counts as a Small bundle);
    ///   - scPackingStationDesc's "a Large bundle holds three units, a Medium two, a Small one." becomes scPackingSizesSet
    ///     while any resource has other sizes.
    /// The rows scBundleUnitsLead, scBundleWorthUnits and scPackingSizesSet: wording approved 2026-12-05.
    /// Every rewrite starts from the text as first seen (kept here), so a later world with sizes 1, 2, 3 shows the CSV's
    /// text again. At 1, 2, 3 nothing is written. Should the game reload its localization mid-game (the dictionary's arrays
    /// replaced), the texts show the CSV's units until the next world start, as ScWatchDesc's. Every
    /// machine: the sizes are the server's on every machine (the game sends the server's blocks.xml to every player).
    /// </summary>
    public static class ScBundleDesc
    {
        public const string LeadKey = "scBundleUnitsLead", WorthKey = "scBundleWorthUnits", StationSizesKey = "scPackingSizesSet";
        public const string StationKey = "scPackingStationDesc";

        /// <summary>
        /// The CSV's leads of a Small, a Medium and a Large bundle's text (index = (int)BundleSize - 1): the texts' baseline,
        /// ScConfig.TextBundle* (round DF1: was named DefaultLeads).
        /// </summary>
        public static readonly string[] TextLeads = { "One unit", "Two units", "Three units" };
        /// <summary>The CSV's phrase in an old one-size bundle's text (ScConfig.TextBundleSmall's one unit).</summary>
        public const string LegacyWorth = "worth one unit";
        /// <summary>The CSV's sentence in the packing station's text that names the texts' sizes, 1, 2, 3.</summary>
        public const string StationSizes = "a Large bundle holds three units, a Medium two, a Small one.";

        private static readonly string[] Suffixes = { "Desc", "DescOpen" };

        private struct Kept
        {
            public string[] Live;       // the dictionary's own array (written in place)
            public string[] Original;   // its text as first seen
        }

        private static readonly Dictionary<string, Kept> kept = new Dictionary<string, Kept>(StringComparer.OrdinalIgnoreCase);

        public static void Apply()
        {
            try
            {
                ScConfig.EnsureParsed();
                var dict = Localization.Dictionary;
                if (dict == null) return;
                int restored = Restore(dict);
                int written = 0, missed = 0;
                bool any = false;
                for (int i = 0; i < ScNames.ResourceCount; i++)
                {
                    var r = (Resource)i;
                    // round DF1: against the texts' baseline (1, 2, 3), never the settings' default (3, 5, 7; Luxury 2, 3, 4)
                    if (ScConfig.BundleUnitsAsText(r)) continue;
                    any = true;
                    for (int s = 1; s <= 3; s++)
                    {
                        var size = (BundleSize)s;
                        int units = ScConfig.BundleUnits(r, size);
                        if (units == ScConfig.TextBundleUnits(size)) continue;     // this size holds what its text says
                        foreach (string suffix in Suffixes)
                            Rewrite(dict, ScNames.BundleItem(r, size) + suffix, TextLeads[s - 1], LeadKey, units, true, ref written, ref missed);
                    }
                    int small = ScConfig.BundleUnits(r, BundleSize.Small);
                    if (small != ScConfig.TextBundleSmall)
                        foreach (string suffix in Suffixes)         // the five classic resources (no old water or luxury bundle)
                            Rewrite(dict, ScNames.BundleItem(r) + suffix, LegacyWorth, WorthKey, small, false, ref written, ref missed);
                }
                if (any) Rewrite(dict, StationKey, StationSizes, StationSizesKey, 0, false, ref written, ref missed);
                if (written > 0 || restored > 0 || missed > 0)
                    ScLog.Out("bundle sizes: " + written + " description text(s) name this world's units (" + ScConfig.BundleUnitsText() + ")"
                              + (restored > 0 ? ", " + restored + " put back to the CSV's text first" : "")
                              + (missed > 0 ? " - " + missed + " text(s) without the CSV's phrase kept as they are" : ""));
            }
            catch (Exception e)
            {
                ScLog.Once("bundle-desc", e);
            }
        }

        /// <summary>
        /// Round BS1: text with its CSV units phrase replaced - pure (the offline harness runs it): lead true replaces the
        /// phrase only at the start, else its first occurrence; null when the phrase is not there.
        /// </summary>
        public static string Replaced(string text, string phrase, string with, bool lead)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(phrase) || with == null) return null;
            if (lead) return text.StartsWith(phrase, StringComparison.Ordinal) ? with + text.Substring(phrase.Length) : null;
            int at = text.IndexOf(phrase, StringComparison.Ordinal);
            return at < 0 ? null : text.Substring(0, at) + with + text.Substring(at + phrase.Length);
        }

        /// <summary>
        /// Every text written before back to its first-seen words (in place); a key whose array the game replaced is
        /// forgotten.
        /// </summary>
        private static int Restore(Dictionary<string, string[]> dict)
        {
            int n = 0;
            var gone = new List<string>();
            foreach (var kv in kept)
            {
                string[] now;
                if (!dict.TryGetValue(kv.Key, out now) || !ReferenceEquals(now, kv.Value.Live)) { gone.Add(kv.Key); continue; }
                for (int i = 0; i < now.Length && i < kv.Value.Original.Length; i++)
                {
                    if (string.Equals(now[i], kv.Value.Original[i], StringComparison.Ordinal)) continue;
                    now[i] = kv.Value.Original[i];
                    n++;
                }
            }
            foreach (string k in gone) kept.Remove(k);
            return n;
        }

        /// <summary>
        /// One key's texts, column by column: the phrase replaced by the format row (that column's, else Localization.Get's)
        /// filled with units. Round BS1 (fix round 1): nothing is written when the format row is missing, or for a column whose
        /// units row has no {0} - never a key's name, never a text without its units.
        /// </summary>
        private static void Rewrite(Dictionary<string, string[]> dict, string key, string phrase, string formatKey, int units, bool lead,
                                    ref int written, ref int missed)
        {
            string[] texts;
            if (!dict.TryGetValue(key, out texts) || texts == null) return;          // no such row (an item that never existed)
            string[] fmt;
            if (!dict.TryGetValue(formatKey, out fmt) || fmt == null)
            {
                // round BS1 (fix round 1, the review's NIT 2): never a key's name in a description - no format row, no rewrite
                missed++;
                ScLog.Once("bundle-desc-nofmt-" + formatKey, "bundle sizes: " + formatKey + " is missing from the localization - "
                                                             + key + " keeps the CSV's units");
                return;
            }
            if (!kept.ContainsKey(key)) kept[key] = new Kept { Live = texts, Original = (string[])texts.Clone() };
            bool any = false;
            for (int i = 0; i < texts.Length; i++)
            {
                if (string.IsNullOrEmpty(texts[i])) continue;
                string f = i < fmt.Length && !string.IsNullOrEmpty(fmt[i]) ? fmt[i] : Localization.Get(formatKey);
                if (string.IsNullOrEmpty(f) || (units > 0 && f.IndexOf("{0}", StringComparison.Ordinal) < 0)) continue;   // NIT 2
                string with;
                try { with = string.Format(System.Globalization.CultureInfo.InvariantCulture, f, units); }
                catch (FormatException) { with = null; }
                string next = with != null ? Replaced(texts[i], phrase, with, lead) : null;
                if (next == null) continue;
                texts[i] = next;
                written++;
                any = true;
            }
            if (!any)
            {
                missed++;
                ScLog.Once("bundle-desc-miss-" + key, "bundle sizes: " + key + " does not have \"" + phrase + "\" (or " + formatKey
                                                        + " has no {0}) - its text keeps the CSV's units");
            }
        }
    }
}
