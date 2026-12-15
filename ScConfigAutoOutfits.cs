using System;
using System.Collections.Generic;
using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round AO1 (2026-12-15): the config keys of the automatic outfits (ScAutoOutfits). Config/blocks.xml, block
    /// ConfigSurvivorCommunity, after the Outfits table; each key is commented there.
    ///  - AutoOutfits: on (the default) or off - SC also dresses survivors and raiders in 0-XNPCCore's armor pool's sets
    ///    from mod packs that neither the Outfits table nor the vanilla set lists name.
    ///  - AutoOutfitPackWeight: one pack's whole weight (2), shared by its sets, so a pack with many sets weighs no more
    ///    than one with a single set.
    ///  - AutoOutfitPackWeights: "Pack:weight,..." - a pack's own weight instead (0 = that pack is never rolled).
    ///  - AutoOutfitExclude: pack, ArmorGroup or item names never used (a trailing * matches a prefix).
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>Round AO1: dress NPCs in the armor pool's mod sets the Outfits table does not name.</summary>
        public static bool AutoOutfits = true;
        /// <summary>Round AO1: one automatic pack's weight among the outfits, split evenly across its sets.</summary>
        public static float AutoOutfitPackWeight = 2f;
        /// <summary>Round AO1: per pack weights instead of AutoOutfitPackWeight (pack = the mod's name, folder or display name).</summary>
        public static readonly Dictionary<string, float> AutoOutfitPackWeights = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Round AO1: pack, ArmorGroup or item names left out of the automatic outfits (Listed: a trailing * is a prefix).</summary>
        public static readonly List<string> AutoOutfitExclude = new List<string>();

        private static void ResetAutoOutfits()
        {
            AutoOutfits = true;
            AutoOutfitPackWeight = 2f;
            AutoOutfitPackWeights.Clear();
            AutoOutfitExclude.Clear();
            ScAutoOutfits.Reset();          // the table is rebuilt from this world's config and items
        }

        private static void ParseAutoOutfits(DynamicProperties p)
        {
            bool on = AutoOutfits;
            if (p.Values.ContainsKey("AutoOutfits")) p.ParseBool("AutoOutfits", ref on);
            AutoOutfits = on;
            ParseFloat(p, "AutoOutfitPackWeight", ref AutoOutfitPackWeight, 0f, 100f);
            ParseList(p, "AutoOutfitExclude", AutoOutfitExclude);
            string s;
            if (p.Values.TryGetValue("AutoOutfitPackWeights", out s) && !string.IsNullOrEmpty(s)) ParsePackWeights(s);
        }

        /// <summary>
        /// "Pack:weight,..." (an = works as well as the colon): the last separator splits, so a pack name may hold either one.
        /// An unreadable entry is skipped with a warning.
        /// </summary>
        private static void ParsePackWeights(string s)
        {
            foreach (string part in SplitList(s))
            {
                int c = Math.Max(part.LastIndexOf('='), part.LastIndexOf(':'));
                float w;
                string name = c > 0 ? part.Substring(0, c).Trim() : "";
                if (name.Length == 0 || !float.TryParse(part.Substring(c + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out w)
                    || w < 0f || float.IsNaN(w) || float.IsInfinity(w))
                {
                    ScLog.Warn("config AutoOutfitPackWeights entry '" + part + "' is not pack:weight (a weight of 0 or more) - skipped");
                    continue;
                }
                AutoOutfitPackWeights[name] = Math.Min(w, 100f);
            }
        }

        /// <summary>The config line's text (also the first line of sc gear auto).</summary>
        internal static string AutoOutfitsLine()
        {
            if (!AutoOutfits) return "off";
            var parts = new List<string>();
            foreach (var kv in AutoOutfitPackWeights) parts.Add(kv.Key + ":" + F2(kv.Value));
            return "on, pack weight " + F2(AutoOutfitPackWeight)
                   + (parts.Count > 0 ? " (" + string.Join(",", parts.ToArray()) + ")" : "")
                   + (AutoOutfitExclude.Count > 0 ? ", exclude " + string.Join(",", AutoOutfitExclude.ToArray()) : "");
        }
    }
}
