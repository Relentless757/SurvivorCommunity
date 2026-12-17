using System;
using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL1 (2026-12-16, the military design's section 3.9): GRANITE's settings - the switch, reputation (start, bands,
    /// the passive gains and their daily cap, the freeze), the aimed drops' costs, clocks and arrival window. Config/blocks.xml,
    /// block ConfigSurvivorCommunity, after InfluenceGearFactor; each is commented there. The aimed standard drop costs what the
    /// radio's air drop costs (InfluenceRadioDrop, free with InfluenceRadio false) and lands where an ally's supply drop does
    /// (EnclaveDropRangeMin..Max m from the caller, from EnclaveDropHeight): no keys of its own for those.
    /// Round MILv: MilitaryVoice, GRANITE's voice on the radio (ScMilVoice); its volume and effect are the radio's own
    /// (RunnerRadioVolume, RunnerRadioEffect), and VoiceLines false silences it with every other voice.
    /// Round MIL1p: MilitaryDropPlane, vanilla's supply plane flies GRANITE's aimed drops in (ScMilDrops.Launch).
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>GRANITE answers the radio: reputation, the aimed drops, the Military tab's sections. false: the radio's air drop as before MIL1.</summary>
        public static bool Military = true;
        /// <summary>The reputation a community starts with (a new one, and one from a save before MIL1): 0-100.</summary>
        public static int MilitaryRepStart = 0;
        /// <summary>Where Recognized, Trusted and Honored begin (ascending, 1-100); under the first is Unknown.</summary>
        public static readonly int[] MilitaryBands = { 20, 50, 80 };
        /// <summary>The most reputation the passive gains below add in one day (the request clock's day), per community. 0: none.</summary>
        public static int MilitaryPassiveCap = 6;
        /// <summary>Passive gains: an infestation cleared with a community player near, a raider band wiped out, an enclave's siege won, a base attack held.</summary>
        public static int MilitaryGainInfestation = 3, MilitaryGainRaiders = 3, MilitaryGainSiege = 3, MilitaryGainBaseHeld = 2;
        /// <summary>How long a freeze closes the channel, in game days (the console's sc mil freeze in MIL1; a soldier killed, later).</summary>
        public static int MilitaryFreezeDays = 3;
        /// <summary>The aimed standard drop's clock: the sandbox roll this many days sooner at Recognized and Trusted, and at Honored (at least 1 day).</summary>
        public static int MilitarySoonerDays = 1, MilitarySoonerDaysHonored = 2;
        /// <summary>A supply drop's Influence: Food, Water, Materials, Fuel; Meds, Ammo; Luxury. 0 = free.</summary>
        public static int MilitaryCostSupplies = 250, MilitaryCostSuppliesValuable = 300, MilitaryCostSuppliesLuxury = 250;
        /// <summary>One supply drop per community every this many game days (every kind shares the clock).</summary>
        public static int MilitaryClockSupplies = 1;
        /// <summary>An aimed crate lands this many game minutes after the call (low, high: rolled per call).</summary>
        public static int MilitaryDropMinutesMin = 20, MilitaryDropMinutesMax = 40;
        /// <summary>The sandbox's air drops off (frequency Never): supply drops off too. The aimed standard drop is off then whatever this says.</summary>
        public static bool MilitaryDropsFollowSandboxOff = true;
        /// <summary>Round MILv: GRANITE also speaks its moments on the radio, in its own voice, beside the text (ScMilVoice). false: the text alone.</summary>
        public static bool MilitaryVoice = true;
        /// <summary>Round MIL1p: vanilla's supply plane flies an aimed drop in and the crate falls from it. false: the crate appears in the sky above the spot (as MIL1).</summary>
        public static bool MilitaryDropPlane = true;

        private static void ResetMilitary()
        {
            Military = true;
            MilitaryRepStart = 0;
            MilitaryBands[0] = 20;
            MilitaryBands[1] = 50;
            MilitaryBands[2] = 80;
            MilitaryPassiveCap = 6;
            MilitaryGainInfestation = 3;
            MilitaryGainRaiders = 3;
            MilitaryGainSiege = 3;
            MilitaryGainBaseHeld = 2;
            MilitaryFreezeDays = 3;
            MilitarySoonerDays = 1;
            MilitarySoonerDaysHonored = 2;
            MilitaryCostSupplies = 250;
            MilitaryCostSuppliesValuable = 300;
            MilitaryCostSuppliesLuxury = 250;
            MilitaryClockSupplies = 1;
            MilitaryDropMinutesMin = 20;
            MilitaryDropMinutesMax = 40;
            MilitaryDropsFollowSandboxOff = true;
            MilitaryVoice = true;                      // round MILv
            MilitaryDropPlane = true;                  // round MIL1p
        }

        private static void ParseMilitary(DynamicProperties p)
        {
            ParseBoolKey(p, "Military", ref Military);
            ParseInt(p, "MilitaryRepStart", ref MilitaryRepStart, 0, 100);
            string v;
            if (p.Values.TryGetValue("MilitaryBands", out v) && !string.IsNullOrEmpty(v)) ParseMilitaryBands(v);
            ParseInt(p, "MilitaryPassiveCap", ref MilitaryPassiveCap, 0, 100);
            ParseInt(p, "MilitaryGainInfestation", ref MilitaryGainInfestation, 0, 100);
            ParseInt(p, "MilitaryGainRaiders", ref MilitaryGainRaiders, 0, 100);
            ParseInt(p, "MilitaryGainSiege", ref MilitaryGainSiege, 0, 100);
            ParseInt(p, "MilitaryGainBaseHeld", ref MilitaryGainBaseHeld, 0, 100);
            ParseInt(p, "MilitaryFreezeDays", ref MilitaryFreezeDays, 1, 30);
            if (p.Values.TryGetValue("MilitarySoonerDays", out v) && !string.IsNullOrEmpty(v))
                ParseMilitaryPair("MilitarySoonerDays", v, 0, 30, ref MilitarySoonerDays, ref MilitarySoonerDaysHonored);
            ParseInt(p, "MilitaryCostSupplies", ref MilitaryCostSupplies, 0, 100000);
            ParseInt(p, "MilitaryCostSuppliesValuable", ref MilitaryCostSuppliesValuable, 0, 100000);
            ParseInt(p, "MilitaryCostSuppliesLuxury", ref MilitaryCostSuppliesLuxury, 0, 100000);
            ParseInt(p, "MilitaryClockSupplies", ref MilitaryClockSupplies, 1, 30);
            if (p.Values.TryGetValue("MilitaryDropMinutes", out v) && !string.IsNullOrEmpty(v))
                ParseMilitaryPair("MilitaryDropMinutes", v, 1, 600, ref MilitaryDropMinutesMin, ref MilitaryDropMinutesMax);
            ParseBoolKey(p, "MilitaryDropsFollowSandboxOff", ref MilitaryDropsFollowSandboxOff);
            ParseBoolKey(p, "MilitaryVoice", ref MilitaryVoice);           // round MILv
            ParseBoolKey(p, "MilitaryDropPlane", ref MilitaryDropPlane);   // round MIL1p
        }

        /// <summary>"20,50,80": three ascending numbers within 1..100. Anything else keeps the bands as they were, with a warning.</summary>
        private static void ParseMilitaryBands(string s)
        {
            string[] parts = s.Split(',');
            var b = new int[3];
            bool ok = parts.Length == 3;
            for (int i = 0; ok && i < 3; i++)
                ok = int.TryParse(parts[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out b[i]) && b[i] >= 1 && b[i] <= 100 && (i == 0 || b[i] > b[i - 1]);
            if (!ok) { ScLog.Warn("config MilitaryBands '" + s + "' needs three ascending numbers within 1..100 (\"20,50,80\") - kept"); return; }
            for (int i = 0; i < 3; i++) MilitaryBands[i] = b[i];
        }

        /// <summary>"low,high" (a single number is both) within min..max, low at most high. Anything else keeps both, with a warning.</summary>
        private static void ParseMilitaryPair(string key, string s, int min, int max, ref int lo, ref int hi)
        {
            string[] parts = s.Split(',');
            int a, b;
            if (parts.Length < 1 || parts.Length > 2 || !int.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out a)
                || !int.TryParse(parts[parts.Length - 1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out b) || a < min || b > max || a > b)
            {
                ScLog.Warn("config " + key + " '" + s + "' needs \"low,high\" within " + min + ".." + max + " - kept");
                return;
            }
            lo = a;
            hi = b;
        }

        internal static string MilitaryLine()
        {
            return (Military ? "on" : "OFF") + " repStart=" + MilitaryRepStart + " bands=" + MilitaryBands[0] + "/" + MilitaryBands[1] + "/" + MilitaryBands[2]
                   + " passive=+" + MilitaryGainInfestation + " infestation, +" + MilitaryGainRaiders + " raiders, +" + MilitaryGainSiege + " siege, +"
                   + MilitaryGainBaseHeld + " base held (at most +" + MilitaryPassiveCap + " a day) freeze=" + MilitaryFreezeDays + "d"
                   + " standard=" + MilitarySoonerDays + "/" + MilitarySoonerDaysHonored + "d sooner supplies=" + MilitaryCostSupplies + "/"
                   + MilitaryCostSuppliesValuable + "/" + MilitaryCostSuppliesLuxury + " every " + MilitaryClockSupplies + "d lands="
                   + MilitaryDropMinutesMin + "-" + MilitaryDropMinutesMax + "min followSandboxOff=" + MilitaryDropsFollowSandboxOff
                   + " voice=" + (MilitaryVoice ? "on" : "off")                                        // round MILv
                   + " plane=" + (MilitaryDropPlane ? "on" : "off");                                   // round MIL1p
        }
    }
}
