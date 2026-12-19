using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round VS1 (2026-12-19, the vehicle lineup): GRANITE does not offer every vehicle it flies at once. Each tier offers
    /// MilitaryVehicleLineup of them (default 2) and the lineup turns over every MilitaryVehicleRotationDays game days (default
    /// 7: new vehicles on day 1, 8, 15, ...). One lineup for the whole world: every community sees the same one.
    ///
    /// THE ROLL. No save key: the lineup is worked out from the world. A tier's vehicles (ScMilVehicles.Flown, by item name so
    /// the host's language does not matter) are put in an order once, shuffled by a generator seeded with the world's seed and
    /// the tier; period p (the day's (day - 1) / RotationDays) takes the order's entries k*p .. k*p + k - 1, counted round
    /// the end (k = MilitaryVehicleLineup). So every vehicle comes up as often as the others, and two lineups in a row share no
    /// vehicle while the tier has at least 2k of them (with fewer, a vehicle can come back the next period). A tier with k or
    /// fewer vehicles shows them all; a tier with none has no page.
    ///
    /// THE HOST DECIDES. Only the server rolls: a client gets the lineup in the radio's view (radio.view's hints vl, vd, vp:
    /// ScActionsMilitary.View) and shows what it is told, whatever its own vehicle list says. The server checks a vehicle
    /// drop's vehicle against the lineup again (ScMilDrops.WhyNot: scMilVehicleRotated).
    ///
    /// sc mil lineup next moves the lineup on by one period, in memory only (the next world start forgets it), to test a
    /// rotation; sc mil lineup reset takes that back.
    /// </summary>
    public static class ScMilLineup
    {
        /// <summary>One vehicle on offer: its placeable's item name, its name (in the host's language on a client: the server sends it), its tier.</summary>
        public sealed class Pick
        {
            public string Item = "", Name = "";
            public int Tier;
        }

        /// <summary>sc mil lineup next / reset: periods added to the day's, until the world is left (Reset).</summary>
        private static int offset;

        private static List<Pick> cached;
        private static int cachedPeriod = -1, cachedPerTier = -1, cachedSeed;
        private static List<ScMilVehicles.Entry> cachedFrom;

        /// <summary>Per world (ModEvents.GameStarting): the console's offset goes, the lineup is worked out again.</summary>
        public static void Reset()
        {
            offset = 0;
            cached = null;
            cachedFrom = null;
            cachedPeriod = cachedPerTier = -1;
        }

        /// <summary>MilitaryVehicleRotationDays (1-30).</summary>
        public static int RotationDays { get { return Math.Max(1, Math.Min(30, ScConfig.MilitaryVehicleRotationDays)); } }

        /// <summary>MilitaryVehicleLineup: the vehicles each tier offers at a time (1-6).</summary>
        public static int PerTier { get { return Math.Max(1, Math.Min(6, ScConfig.MilitaryVehicleLineup)); } }

        /// <summary>The day's period (no offset): day 1 to RotationDays is period 0.</summary>
        private static int DayPeriod() { return Math.Max(0, ScCommunity.Today - 1) / RotationDays; }

        /// <summary>The period the lineup shows: the day's, plus sc mil lineup next's offset.</summary>
        public static int Period() { return Math.Max(0, DayPeriod() + offset); }

        /// <summary>The day the lineup next changes by itself (the first day of the next period).</summary>
        public static int ChangeDay() { return (DayPeriod() + 1) * RotationDays + 1; }

        /// <summary>The console's offset (sc mil lineup).</summary>
        public static int Offset { get { return offset; } }

        /// <summary>sc mil lineup next (one period on) and reset (back to the day's).</summary>
        public static void Next() { offset++; cached = null; }
        public static void ResetOffset() { offset = 0; cached = null; }

        /// <summary>
        /// The lineup now, by tier, then the name (this machine's language), then the item: the server's roll (a client asks the
        /// radio's view instead - this is its own list's roll, which it never shows).
        /// </summary>
        public static List<Pick> Current()
        {
            List<ScMilVehicles.Entry> flown = ScMilVehicles.Flown();
            int period = Period(), k = PerTier;
            World w = ScCommunity.World;
            int seed = w != null ? w.Seed : 0;
            if (cached != null && period == cachedPeriod && k == cachedPerTier && seed == cachedSeed && ReferenceEquals(flown, cachedFrom)) return cached;
            var o = new List<Pick>();
            for (int tier = 0; tier <= ScMilVehicles.TopTier; tier++)
            {
                var all = new List<ScMilVehicles.Entry>();
                foreach (ScMilVehicles.Entry e in flown) if (e.Tier == tier) all.Add(e);
                if (all.Count == 0) continue;
                all.Sort((x, y) => string.CompareOrdinal(x.Item, y.Item));
                var picked = new List<ScMilVehicles.Entry>();
                if (all.Count <= k) picked.AddRange(all);
                else
                {
                    Shuffle(all, seed, tier);
                    long start = (long)k * period;
                    for (int j = 0; j < k; j++) picked.Add(all[(int)((start + j) % all.Count)]);
                }
                var names = new List<Pick>();
                foreach (ScMilVehicles.Entry e in picked) names.Add(new Pick { Item = e.Item, Name = e.Name, Tier = tier });
                names.Sort((x, y) =>
                {
                    int n = string.Compare(x.Name, y.Name, StringComparison.CurrentCultureIgnoreCase);
                    return n != 0 ? n : string.CompareOrdinal(x.Item, y.Item);
                });
                o.AddRange(names);
            }
            cached = o;
            cachedPeriod = period;
            cachedPerTier = k;
            cachedSeed = seed;
            cachedFrom = flown;
            return o;
        }

        /// <summary>The vehicle is in the server's lineup now (case ignored, as ScMilVehicles.Find).</summary>
        public static bool Has(string item)
        {
            if (string.IsNullOrEmpty(item)) return false;
            foreach (Pick p in Current()) if (string.Equals(p.Item, item, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>The lineup's entry for a vehicle, or null.</summary>
        public static Pick Find(List<Pick> lineup, string item)
        {
            if (lineup == null || string.IsNullOrEmpty(item)) return null;
            foreach (Pick p in lineup) if (string.Equals(p.Item, item, StringComparison.OrdinalIgnoreCase)) return p;
            return null;
        }

        /// <summary>The lowest level any tier of a lineup opens at (0: the lineup is empty).</summary>
        public static int FirstLevel(List<Pick> lineup)
        {
            int best = 0;
            if (lineup == null) return 0;
            foreach (Pick p in lineup)
            {
                int l = ScMilVehicles.LevelFor(p.Tier);
                if (best == 0 || l < best) best = l;
            }
            return best;
        }

        /// <summary>
        /// The order a tier's vehicles come up in: a Fisher-Yates shuffle by a small fixed generator (mulberry32) seeded with the
        /// world's seed and the tier - the same on every run of the world, whatever the platform.
        /// </summary>
        private static void Shuffle(List<ScMilVehicles.Entry> list, int seed, int tier)
        {
            uint s = unchecked((uint)seed * 0x9E3779B1u ^ (uint)(tier + 1) * 0x85EBCA77u ^ 0x5C4D3E2Fu);
            for (int i = list.Count - 1; i > 0; i--)
            {
                unchecked
                {
                    s += 0x6D2B79F5u;
                    uint z = s;
                    z = (z ^ (z >> 15)) * (z | 1u);
                    z ^= z + (z ^ (z >> 7)) * (z | 61u);
                    z ^= z >> 14;
                    int j = (int)(z % (uint)(i + 1));
                    ScMilVehicles.Entry t = list[i];
                    list[i] = list[j];
                    list[j] = t;
                }
            }
        }

        // ------------------------------------------------------------------ the view (radio.view's vl) ----

        /// <summary>The lineup as radio.view's vl hint carries it: "tier:item:name|..." (each part's '%', '|' and ':' escaped).</summary>
        public static string Encode(List<Pick> lineup)
        {
            var sb = new StringBuilder();
            foreach (Pick p in lineup)
            {
                if (sb.Length > 0) sb.Append('|');
                sb.Append(p.Tier.ToString(CultureInfo.InvariantCulture)).Append(':').Append(Esc(p.Item)).Append(':').Append(Esc(p.Name));
            }
            return sb.ToString();
        }

        /// <summary>The vl hint back into a lineup (an entry that does not read is skipped).</summary>
        public static List<Pick> Decode(string s)
        {
            var o = new List<Pick>();
            if (string.IsNullOrEmpty(s)) return o;
            foreach (string part in s.Split('|'))
            {
                string[] f = part.Split(':');
                int tier;
                if (f.Length < 3 || !int.TryParse(f[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out tier)) continue;
                string item = Unesc(f[1]);
                if (item.Length == 0) continue;
                o.Add(new Pick { Item = item, Name = Unesc(f[2]), Tier = Math.Max(0, Math.Min(ScMilVehicles.TopTier, tier)) });
            }
            return o;
        }

        private static string Esc(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("%", "%25").Replace("|", "%7C").Replace(":", "%3A");
        }

        private static string Unesc(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf('%') < 0) return s ?? "";
            return s.Replace("%7C", "|").Replace("%3A", ":").Replace("%25", "%");
        }

        // ------------------------------------------------------------------ the console ----

        /// <summary>sc mil vehicles' and sc mil lineup's lines: the lineup by tier, the day it changes, the console's offset.</summary>
        public static List<string> ConsoleLines()
        {
            var o = new List<string>();
            List<Pick> now = Current();
            int today = ScCommunity.Today, change = ChangeDay();
            o.Add("vehicle lineup (round VS1): " + PerTier + " per tier, new every " + RotationDays + " day(s); period " + Period()
                  + (offset != 0 ? " (the day's " + DayPeriod() + ", sc mil lineup offset " + (offset > 0 ? "+" : "") + offset + ")" : "")
                  + "; day " + today + ", changes on day " + change + " (in " + Math.Max(0, change - today) + " day(s))");
            if (now.Count == 0) o.Add("  empty: GRANITE flies no vehicles in this game");
            int shown = -1;
            var line = new StringBuilder();
            foreach (Pick p in now)
            {
                if (p.Tier != shown)
                {
                    if (line.Length > 0) o.Add(line.ToString());
                    int of = 0;
                    foreach (ScMilVehicles.Entry e in ScMilVehicles.Flown()) if (e.Tier == p.Tier) of++;
                    line.Length = 0;
                    line.Append("  tier " + p.Tier + " (level " + ScMilVehicles.LevelFor(p.Tier) + ", " + ScMilVehicles.Cost(p.Tier) + " Influence, "
                                + of + " flown): ");
                    shown = p.Tier;
                }
                else line.Append(", ");
                line.Append(p.Item + " \"" + p.Name + "\"");
            }
            if (line.Length > 0) o.Add(line.ToString());
            return o;
        }
    }
}
