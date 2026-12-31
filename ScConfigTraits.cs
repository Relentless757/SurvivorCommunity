#if SC_V34
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round m1t (T1 + T2, 2026-11-17, ROADMAP.md section 3 item 3): the config keys of the life skills round m1t added
    /// (ScLifeSkills) - how often a new recruit rolls each one, and the numbers behind their effects. The trait keys
    /// (nightwatch, wake, defense, haul, barter, heal, sickness, books, rangexp, gymxp, nomedic, wear, aim, excludes) are
    /// per trait, in the Traits class (ScConfig.ParseTrait). Kept apart from ScConfig.cs's long lists, as ScConfigSocial.
    /// Config/blocks.xml, block ConfigSurvivorCommunity, after the Traits class; each key is commented there. ResetTraits runs
    /// at GameStarting with the rest of ScConfig.Reset.
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>
        /// The default roll weights of a new recruit's life skill (Specialty name: weight). A trait's spec= still wins. Round nc1
        /// (the user): Fitness and Firearms Instructor weigh 0 - they do nothing until the gym and the range exist. Round FA3a
        /// (decision 23): the Gym and the Range exist, so they weigh 2 like the other new life skills.
        /// </summary>
        public const string DefaultSpecialtyWeights =
            "Medicine:3,Cooking:3,Mechanics:3,Gardening:3,Chemistry:3,Craftsmanship:3,"
            + "Construction:2,Logistics:2,Bartering:2,Recon:2,Entertainment:2,Fitness:2,FirearmsInstructor:2";

        /// <summary>A new recruit's life skill is rolled by these weights, index = (int)Specialty (0 = None, never rolled).</summary>
        public static readonly float[] SpecialtyWeights = new float[Enum.GetValues(typeof(Specialty)).Length];

        /// <summary>
        /// Logistics: how much more an opened bundle holds with the best Logistics member at home at 7 stars, as a part of what it holds anyway
        /// (0.5: half again as much; a seventh of it per star). ScBundleOpen.ShareCap still keeps opening from paying.
        /// </summary>
        public static float LogisticsOpenBonus = 0.5f;
        /// <summary>Round SP2: the fewest and the most specialty stars a new survivor starts with, any number between as likely, whatever the tier.</summary>
        public static readonly int[] SpecialtyStartStars = { 1, 7 };
        /// <summary>Logistics: the best Logistics member gets this much specialty XP per bundle opened.</summary>
        public static float LogisticsXpPerBundle = 1f;

        /// <summary>
        /// Bartering, by the best Bartering member's stars (1..7): bundles fewer you give on a radio or ally barter (never below
        /// one, and a trade is never better than one for one).
        /// </summary>
        public static readonly int[] BarteringCutByStars = { 1, 1, 1, 1, 2, 2, 2 };

        /// <summary>Recon: with a Recon member at home, the radio's scouting marks this many sites (RadioScoutCount without one).</summary>
        public static int ReconScoutCount = 5;

        /// <summary>
        /// Construction, by her stars (1..7): the strongest blocks she may repair on a Base repair duty - 0-XNPCCore's repair
        /// tiers, 0 wood, 1 cobblestone, 2 concrete, 3 steel (its RepairSkill settings). SC raises her repair XP to that tier's
        /// threshold; what she learns by repairing on top still counts, and nothing is ever taken away.
        /// </summary>
        public static readonly int[] ConstructionRepairTiers = { 1, 1, 2, 2, 3, 3, 3 };
        /// <summary>Construction: specialty XP per point of 0-XNPCCore repair XP she earns (a full wood repair pays about 4).</summary>
        public static float ConstructionXpPerRepairXp = 0.25f;

        /// <summary>Entertainment: a round of drinks lifts morale this much more per star of the best entertainer at home (rounded up).</summary>
        public static float EntertainmentDrinksPerStar = 0.5f;

        /// <summary>Specialty XP for using a life skill once: a barter (Bartering), a scouting (Recon), a round of drinks (Entertainment).</summary>
        public static float LifeSkillUseXp = 3f;

        // ---- round H1 (2026-12-01): hidden traits (ScHidden; the hidden-traits plan, section 4) ----

        /// <summary>
        /// Hidden traits on or off. false: no new recruit gets one, and the ones members have do nothing and never reveal (a
        /// concealed one stays concealed; a revealed one still shows on the card).
        /// </summary>
        public static bool HiddenTraits = true;
        /// <summary>The share of new recruits who carry one hidden trait (rolled at the join; existing members never get one). 0 = none.</summary>
        public static float HiddenTraitChance = 0.33f;
        /// <summary>Her Bond (ScBond.MoodTerm) at which she confides: every hidden trait of hers reveals. 0 = never.</summary>
        public static int HiddenRevealBond = 8;
        /// <summary>Days as a member (from her join day) after which every hidden trait of hers reveals. 0 = never.</summary>
        public static int HiddenRevealDays = 10;
        /// <summary>
        /// Round H2 (the user, 2026-12-01: on by default): a trait with stubborn=N makes her refuse orders while her mood is under N.
        /// The P2 rule that members never refuse for their mood (RefuseOrdersBelowMood 0) stays for everyone else. false: never.
        /// </summary>
        public static bool HiddenTraitRefusals = true;

        private static void ResetTraits()
        {
            ParseSpecialtyWeights(DefaultSpecialtyWeights, false);
            LogisticsOpenBonus = 0.5f;
            SpecialtyStartStars[0] = 1; SpecialtyStartStars[1] = 7;
            LogisticsXpPerBundle = 1f;
            int[] cut = { 1, 1, 1, 1, 2, 2, 2 };
            Array.Copy(cut, BarteringCutByStars, cut.Length);
            ReconScoutCount = 5;
            int[] tiers = { 1, 1, 2, 2, 3, 3, 3 };
            Array.Copy(tiers, ConstructionRepairTiers, tiers.Length);
            ConstructionXpPerRepairXp = 0.25f;
            EntertainmentDrinksPerStar = 0.5f;
            LifeSkillUseXp = 3f;
            HiddenTraits = true;             // round H1
            HiddenTraitChance = 0.33f;
            HiddenRevealBond = 8;
            HiddenRevealDays = 10;
            HiddenTraitRefusals = true;          // round H2
            ScTraitEffects.Reset();          // their session state (counters, the toasts said) goes with the world, as ScBond's
            ScLifeSkills.Reset();
            ScHidden.Reset();                // round H1: its counters and clocks
        }

        private static void ParseTraits(DynamicProperties p)
        {
            string s;
            if (p.Values.TryGetValue("SpecialtyWeights", out s) && !string.IsNullOrEmpty(s)) ParseSpecialtyWeights(s, true);
            if (p.Values.TryGetValue("SpecialtyStartStars", out s) && !string.IsNullOrEmpty(s))
            {
                string[] f = s.Split('-', ',');
                int lo, hi;
                if (int.TryParse(f[0].Trim(), out lo) && int.TryParse(f[f.Length - 1].Trim(), out hi))
                {
                    SpecialtyStartStars[0] = Math.Max(1, Math.Min(Member.MaxStars, Math.Min(lo, hi)));
                    SpecialtyStartStars[1] = Math.Max(1, Math.Min(Member.MaxStars, Math.Max(lo, hi)));
                }
                else ScLog.Warn("config SpecialtyStartStars: '" + s + "' is not two numbers such as 1-7");
            }
            if (p.Values.ContainsKey("LogisticsShareTop")) ScLog.Warn("config: LogisticsShareTop does nothing any more - LogisticsOpenBonus says how much a Logistics member adds");
            ParseFloat(p, "LogisticsOpenBonus", ref LogisticsOpenBonus, 0f, 5f);
            ParseFloat(p, "LogisticsXpPerBundle", ref LogisticsXpPerBundle, 0f, 100f);
            if (p.Values.TryGetValue("BarteringCutByStars", out s) && !string.IsNullOrEmpty(s)) ParseTierInts("BarteringCutByStars", s, BarteringCutByStars, 0, 20);
            ParseInt(p, "ReconScoutCount", ref ReconScoutCount, 1, 10);
            if (p.Values.TryGetValue("ConstructionRepairTiers", out s) && !string.IsNullOrEmpty(s)) ParseTierInts("ConstructionRepairTiers", s, ConstructionRepairTiers, 0, 3);
            ParseFloat(p, "ConstructionXpPerRepairXp", ref ConstructionXpPerRepairXp, 0f, 100f);
            ParseFloat(p, "EntertainmentDrinksPerStar", ref EntertainmentDrinksPerStar, 0f, 20f);
            ParseFloat(p, "LifeSkillUseXp", ref LifeSkillUseXp, 0f, 100f);
            ParseBoolKey(p, "HiddenTraits", ref HiddenTraits);                     // round H1
            ParseFloat(p, "HiddenTraitChance", ref HiddenTraitChance, 0f, 1f);
            ParseInt(p, "HiddenRevealBond", ref HiddenRevealBond, 0, 100);
            ParseInt(p, "HiddenRevealDays", ref HiddenRevealDays, 0, 1000);
            // round H2; the review: renamed (its first name gave away which trait it is about) - the first name is still read, and
            // the new one wins when a config has both
            ParseBoolKey(p, "StubbornRefuses", ref HiddenTraitRefusals);
            ParseBoolKey(p, "HiddenTraitRefusals", ref HiddenTraitRefusals);
        }

        /// <summary>"Medicine:3,Recon:2,..." into SpecialtyWeights. A specialty the list leaves out weighs 0 (never rolled).</summary>
        private static void ParseSpecialtyWeights(string s, bool warn)
        {
            var w = new float[SpecialtyWeights.Length];
            float total = 0f;
            foreach (string part in s.Split(','))
            {
                string[] kv = part.Split(':');
                if (kv.Length != 2) { if (warn && part.Trim().Length > 0) ScLog.Warn("config SpecialtyWeights: '" + part + "' is not Name:weight - skipped"); continue; }
                Specialty sp;
                float x;
                if (!ScNames.TrySpecialty(kv[0], out sp) || sp == Specialty.None)
                {
                    if (warn) ScLog.Warn("config SpecialtyWeights: no specialty '" + kv[0].Trim() + "' - skipped");
                    continue;
                }
                if (!float.TryParse(kv[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out x) || x < 0f || float.IsNaN(x) || float.IsInfinity(x))
                {
                    if (warn) ScLog.Warn("config SpecialtyWeights: " + sp + " weight '" + kv[1].Trim() + "' is not a number of 0 or more - skipped");
                    continue;
                }
                w[(int)sp] = x;
                total += x;
            }
            if (total <= 0f)
            {
                if (warn) ScLog.Warn("config SpecialtyWeights '" + s + "': no specialty with a weight above 0 - kept the previous weights");
                return;
            }
            Array.Copy(w, SpecialtyWeights, w.Length);
        }

        /// <summary>For sc spec and the load log: the life-skill keys in one line.</summary>
        public static string LifeSkillsLine()
        {
            var sb = new StringBuilder("weights ");
            for (int i = 1; i < SpecialtyWeights.Length; i++)
            {
                if (i > 1) sb.Append(',');
                sb.Append((Specialty)i).Append(':').Append(SpecialtyWeights[i].ToString("0.##", CultureInfo.InvariantCulture));
            }
            sb.Append("; new survivors start at ").Append(SpecialtyStartStars[0]).Append('-').Append(SpecialtyStartStars[1]).Append(" stars");
            sb.Append("; Logistics opens +").Append(LogisticsOpenBonus.ToString("0.###", CultureInfo.InvariantCulture))
              .Append(" (+").Append(LogisticsXpPerBundle.ToString("0.##", CultureInfo.InvariantCulture)).Append(" XP a bundle)")
              .Append("; Bartering cut ").Append(Join(BarteringCutByStars))
              .Append("; Recon marks ").Append(ReconScoutCount)
              .Append("; Construction repair tiers ").Append(Join(ConstructionRepairTiers))
              .Append(" (").Append(ConstructionXpPerRepairXp.ToString("0.##", CultureInfo.InvariantCulture)).Append(" XP per repair XP)")
              .Append("; Entertainment +").Append(EntertainmentDrinksPerStar.ToString("0.##", CultureInfo.InvariantCulture)).Append(" drinks morale a star")
              .Append("; use XP ").Append(LifeSkillUseXp.ToString("0.##", CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        /// <summary>Round H1: for sc traits and the load log: the hidden-trait keys in one line.</summary>
        public static string HiddenLine()
        {
            return "HiddenTraits " + HiddenTraits + ", HiddenTraitChance " + HiddenTraitChance.ToString("0.###", CultureInfo.InvariantCulture)
                   + " of new recruits, reveal at Bond " + (HiddenRevealBond > 0 ? HiddenRevealBond.ToString(CultureInfo.InvariantCulture) : "never")
                   + ", after " + (HiddenRevealDays > 0 ? HiddenRevealDays + " days" : "never") + ", HiddenTraitRefusals " + HiddenTraitRefusals;
        }

        private static string Join(int[] a)
        {
            var parts = new string[a.Length];
            for (int i = 0; i < a.Length; i++) parts[i] = a[i].ToString(CultureInfo.InvariantCulture);
            return string.Join("/", parts);
        }
    }
}
#endif
