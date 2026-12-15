using System;
using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FV2 (2026-12-11, research favors_v2 DESIGN.md section 6): the config keys of the home visit - the morale bars of the
    /// verdict, desperation, the look around, the refusal's days, the guest cap and the escort's leash (ScVisit). Kept apart from
    /// ScConfig.cs's long lists, as ScConfigNpc306. Config/blocks.xml, block ConfigSurvivorCommunity, after PoiFavourRange; each
    /// key is commented there.
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>Round FV2: a tier 1 survivor (not desperate) joins at this community morale or more (the user: 50).</summary>
        public static int VisitMoraleT1 = 50;
        /// <summary>Round FV2: a skilled survivor (tier 2 or 3, not desperate) joins at this morale or more (the user: 80).</summary>
        public static int VisitMoraleSkilled = 80;
        /// <summary>Round FV2 (D9): the chance a survivor is desperate (accepts any morale), by tier 1, 2, 3 - rolled once.</summary>
        public static readonly float[] DesperateChance = { 0.70f, 0.15f, 0.10f };
        /// <summary>Round FV2 (D8): she has seen the home after this many seconds inside its claim with you there.</summary>
        public static int VisitLookSeconds = 20;
        /// <summary>
        /// Round TG1 (D3): she looks around your home on a tour - up to four stops of what the base has, a line and a gesture at
        /// each, about two minutes - before her verdict (ScTour); false: the VisitLookSeconds clock alone, as before.
        /// </summary>
        public static bool VisitTour = true;
        /// <summary>Round FV2 (D13): after a refusal she stays this many game days as a guest, then leaves for good.</summary>
        public static int VisitRefusedDays = 2;
        /// <summary>Round FV2 (D16): at most this many survivors visiting or waiting at your home at once. 0: no cap.</summary>
        public static int MaxGuests = 3;
        /// <summary>Round FV2 (D23): an escort ends when she is farther than this from you ...</summary>
        public static int EscortLeashMeters = 150;
        /// <summary>... for this many seconds in a row (also covers a respawn far away).</summary>
        public static int EscortLeashSeconds = 60;

        private static void ResetVisit()
        {
            VisitMoraleT1 = 50;
            VisitMoraleSkilled = 80;
            DesperateChance[0] = 0.70f;
            DesperateChance[1] = 0.15f;
            DesperateChance[2] = 0.10f;
            VisitLookSeconds = 20;
            VisitTour = true;                // round TG1
            VisitRefusedDays = 2;
            MaxGuests = 3;
            EscortLeashMeters = 150;
            EscortLeashSeconds = 60;
            ScVisit.Reset();                 // the per-world escorts, look clocks and leavers
        }

        private static void ParseVisit(DynamicProperties p)
        {
            ParseInt(p, "VisitMoraleT1", ref VisitMoraleT1, 0, 100);
            ParseInt(p, "VisitMoraleSkilled", ref VisitMoraleSkilled, 0, 100);
            ParseInt(p, "VisitLookSeconds", ref VisitLookSeconds, 0, 600);
            ParseBoolKey(p, "VisitTour", ref VisitTour);                 // round TG1
            ParseInt(p, "VisitRefusedDays", ref VisitRefusedDays, 1, 60);
            ParseInt(p, "MaxGuests", ref MaxGuests, 0, 50);
            ParseInt(p, "EscortLeashMeters", ref EscortLeashMeters, 20, 2000);
            ParseInt(p, "EscortLeashSeconds", ref EscortLeashSeconds, 5, 3600);
            string v;
            if (p.Values.TryGetValue("DesperateChance", out v) && !string.IsNullOrEmpty(v)) ParseDesperate(v);
        }

        /// <summary>DesperateChance: "tier:chance" pairs split by '|' (1:0.70|2:0.15|3:0.10); a tier left out keeps its value.</summary>
        private static void ParseDesperate(string s)
        {
            foreach (string part in s.Split('|'))
            {
                string[] kv = part.Split(':');
                int tier;
                float chance;
                if (kv.Length == 2 && int.TryParse(kv[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out tier) && tier >= 1 && tier <= 3
                    && float.TryParse(kv[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out chance))
                    DesperateChance[tier - 1] = Math.Max(0f, Math.Min(1f, chance));
                else if (part.Trim().Length > 0) ScLog.Warn("config DesperateChance: cannot parse '" + part + "' (tier:chance, tier 1 to 3)");
            }
        }

        /// <summary>The config line's FV2 part.</summary>
        internal static string VisitLine()
        {
            return "bars T1 " + VisitMoraleT1 + " / skilled " + VisitMoraleSkilled
                   + ", desperate " + Pct(DesperateChance[0]) + "/" + Pct(DesperateChance[1]) + "/" + Pct(DesperateChance[2])
                   + ", look " + VisitLookSeconds + " s, tour " + (VisitTour ? "on" : "off") + ", refused " + VisitRefusedDays + " d, guests " + (MaxGuests > 0 ? MaxGuests.ToString(CultureInfo.InvariantCulture) : "no cap")
                   + ", leash " + EscortLeashMeters + " m for " + EscortLeashSeconds + " s";
        }

        private static string Pct(float f) { return Mathf0(f * 100f) + "%"; }

        private static string Mathf0(float f) { return f.ToString("0.#", CultureInfo.InvariantCulture); }
    }
}
