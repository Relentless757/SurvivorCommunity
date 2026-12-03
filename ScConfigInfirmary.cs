using System;
using System.Collections.Generic;
using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FA2a (2026-12-02; FACILITIES_PLAN.md sections 2c and 2d, revisions 3 and 8, decisions 3, 9, 28, 29, 46): the config
    /// keys of the Infirmary (ScInfirmary), latrine sickness (ScSickness) and Dry out (the hidden Alcoholic's cure). Config/blocks.xml,
    /// block ConfigSurvivorCommunity, right after the KS1 kitchen keys; each key is commented there. Round FA2b adds the patients'
    /// three (ScPatients): InfirmaryPatients, InfirmaryRoundHours, InfirmaryCurtainMood.
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>The Infirmary's anchor: pill cases (prefixes; round IC1, was cntMedicineCabinet - cntPillCase is the closed case
        /// and the open, empty one an emptied case turns into; looted POI ones count). Its site is around one.</summary>
        public static readonly List<string> InfirmaryCabinetBlocks = new List<string>();
        public const string DefaultInfirmaryCabinetBlocks = "cntPillCase";
        /// <summary>The Infirmary's beds (prefixes): only these count, and only in the cabinet's site. BedBlocks decides which are also beds to sleep in (hospital beds, not gurneys).</summary>
        public static readonly List<string> InfirmaryBlocks = new List<string>();
        public const string DefaultInfirmaryBlocks = "hospitalBed,gurneyBed";
        /// <summary>IV stands, sinks and SC's X-ray viewers (prefixes): the level 2 and 3 equipment. An X-ray viewer counts only while lit.</summary>
        public static readonly List<string> InfirmaryIvBlocks = new List<string>();
        public const string DefaultInfirmaryIvBlocks = "standIV";
        public static readonly List<string> InfirmarySinkBlocks = new List<string>();
        public const string DefaultInfirmarySinkBlocks = "counterMountedSinkCommercial";
        public static readonly List<string> InfirmaryXRayBlocks = new List<string>();
        public const string DefaultInfirmaryXRayBlocks = "scXRayViewer";
        /// <summary>Curtains (prefixes, minus the excludes: the dirty ones and the bare rod). Counted, never required: patient comfort (round FA2b).</summary>
        public static readonly List<string> InfirmaryCurtainBlocks = new List<string>();
        public const string DefaultInfirmaryCurtainBlocks = "curtainDrapes";
        public static readonly List<string> InfirmaryCurtainBlocksExclude = new List<string>();
        public const string DefaultInfirmaryCurtainBlocksExclude =
            "curtainDrapesRod,curtainDrapesFullTopDirty,curtainDrapesFullTileDirty,curtainDrapesFullBottomDirty,curtainDrapesLeftHalfTopDirty,"
            + "curtainDrapesLeftHalfTileDirty,curtainDrapesLeftHalfBottomDirty,curtainDrapesRightHalfTopDirty,curtainDrapesRightHalfTileDirty,"
            + "curtainDrapesRightHalfBottomDirty";
        /// <summary>The site: pieces within this many blocks of the cabinet, sideways (a square); FacilitySpan up or down.</summary>
        public static int InfirmaryRadius = 6;
        /// <summary>Infirmary beds in the site for levels 1, 2 and 3.</summary>
        public static int[] InfirmaryLevelBeds = { 1, 2, 3 };
        /// <summary>From these levels on the site also needs an IV stand, a sink, a lit X-ray viewer (0: never).</summary>
        public static int InfirmaryIvFromLevel = 2, InfirmarySinkFromLevel = 2, InfirmaryXRayFromLevel = 3;
        /// <summary>Members the Infirmary treats free at each rollover at levels 1, 2 and 3 (at home; the sick first).</summary>
        public static int[] InfirmaryFreeCare = { 1, 2, 3 };
        /// <summary>A medic at home with a working Infirmary: this many more heals from every Meds bundle.</summary>
        public static int InfirmaryMedicBundleHeals = 1;
        /// <summary>What buying Infirmary level 2 / 3 gives the player who pressed Upgrade (item:count,...; "none": nothing).</summary>
        public static string InfirmaryKit2 = DefaultInfirmaryKit2, InfirmaryKit3 = DefaultInfirmaryKit3;
        public const string DefaultInfirmaryKit2 = "scInfirmaryBedHelper:2,counterMountedSinkCommercial:1";
        public const string DefaultInfirmaryKit3 = "scInfirmaryBedHelper:1,scXRayViewer:1";

        /// <summary>Latrine sickness (decision 3): while the base is short of latrines, members may fall sick at the rollover.</summary>
        public static bool LatrineSickness = true;
        /// <summary>A member's chance at each rollover: this x the latrines missing x her SicknessMult (Iron Stomach 0).</summary>
        public static float LatrineSickChance = 0.05f;
        /// <summary>Days a member stays sick (counted down at each rollover; the Infirmary or a Meds unit cures her sooner).</summary>
        public static int LatrineSickDays = 2;
        /// <summary>Her mood while sick: minus this.</summary>
        public static int LatrineSickMood = 10;
        /// <summary>Dry out: days in the Infirmary with a medic at home that cure a drinker (the hidden Alcoholic); 0: no Dry out.</summary>
        public static int DryOutDays = 5;

        // round FA2b: patients and the medic's rounds (ScPatients)
        /// <summary>By day the sick and the injured at home lie in the Infirmary's beds (0-XNPCCore's sleep posture).</summary>
        public static bool InfirmaryPatients = true;
        /// <summary>A medic at home visits the patients every this many game hours (0: no rounds; Treat everyone still sends one).</summary>
        public static int InfirmaryRoundHours = 3;
        /// <summary>A patient lying with a clean curtain within 2 blocks of her bed: mood plus this (0: no bonus).</summary>
        public static int InfirmaryCurtainMood = 5;

        private static void ResetInfirmary()
        {
            InfirmaryFill(InfirmaryCabinetBlocks, DefaultInfirmaryCabinetBlocks);
            InfirmaryFill(InfirmaryBlocks, DefaultInfirmaryBlocks);
            InfirmaryFill(InfirmaryIvBlocks, DefaultInfirmaryIvBlocks);
            InfirmaryFill(InfirmarySinkBlocks, DefaultInfirmarySinkBlocks);
            InfirmaryFill(InfirmaryXRayBlocks, DefaultInfirmaryXRayBlocks);
            InfirmaryFill(InfirmaryCurtainBlocks, DefaultInfirmaryCurtainBlocks);
            InfirmaryFill(InfirmaryCurtainBlocksExclude, DefaultInfirmaryCurtainBlocksExclude);
            InfirmaryRadius = 6;
            InfirmaryLevelBeds = new[] { 1, 2, 3 };
            InfirmaryIvFromLevel = 2;
            InfirmarySinkFromLevel = 2;
            InfirmaryXRayFromLevel = 3;
            InfirmaryFreeCare = new[] { 1, 2, 3 };
            InfirmaryMedicBundleHeals = 1;
            InfirmaryKit2 = DefaultInfirmaryKit2;
            InfirmaryKit3 = DefaultInfirmaryKit3;
            LatrineSickness = true;
            LatrineSickChance = 0.05f;
            LatrineSickDays = 2;
            LatrineSickMood = 10;
            DryOutDays = 5;
            InfirmaryPatients = true;               // round FA2b
            InfirmaryRoundHours = 3;
            InfirmaryCurtainMood = 5;
        }

        private static void InfirmaryFill(List<string> into, string value)
        {
            into.Clear();
            into.AddRange(SplitList(value));
        }

        private static void ParseInfirmary(DynamicProperties p)
        {
            ParseList(p, "InfirmaryCabinetBlocks", InfirmaryCabinetBlocks);
            ParseList(p, "InfirmaryBlocks", InfirmaryBlocks);
            ParseList(p, "InfirmaryIvBlocks", InfirmaryIvBlocks);
            ParseList(p, "InfirmarySinkBlocks", InfirmarySinkBlocks);
            ParseList(p, "InfirmaryXRayBlocks", InfirmaryXRayBlocks);
            ParseList(p, "InfirmaryCurtainBlocks", InfirmaryCurtainBlocks);
            ParseList(p, "InfirmaryCurtainBlocksExclude", InfirmaryCurtainBlocksExclude);
            ParseInt(p, "InfirmaryRadius", ref InfirmaryRadius, 0, 32);
            ParseInts(p, "InfirmaryLevelBeds", ref InfirmaryLevelBeds, 1, 32, 3, 3, true);
            ParseInt(p, "InfirmaryIvFromLevel", ref InfirmaryIvFromLevel, 0, 3);
            ParseInt(p, "InfirmarySinkFromLevel", ref InfirmarySinkFromLevel, 0, 3);
            ParseInt(p, "InfirmaryXRayFromLevel", ref InfirmaryXRayFromLevel, 0, 3);
            ParseInts(p, "InfirmaryFreeCare", ref InfirmaryFreeCare, 0, 12, 3, 3, false);
            ParseInt(p, "InfirmaryMedicBundleHeals", ref InfirmaryMedicBundleHeals, 0, 10);
            ParseKit(p, "InfirmaryKit2", ref InfirmaryKit2);
            ParseKit(p, "InfirmaryKit3", ref InfirmaryKit3);
            ParseBoolKey(p, "LatrineSickness", ref LatrineSickness);
            ParseFloat(p, "LatrineSickChance", ref LatrineSickChance, 0f, 1f);
            ParseInt(p, "LatrineSickDays", ref LatrineSickDays, 1, 30);
            ParseInt(p, "LatrineSickMood", ref LatrineSickMood, 0, 100);
            ParseInt(p, "DryOutDays", ref DryOutDays, 0, 60);
            ParseBoolKey(p, "InfirmaryPatients", ref InfirmaryPatients);           // round FA2b
            ParseInt(p, "InfirmaryRoundHours", ref InfirmaryRoundHours, 0, 24);
            ParseInt(p, "InfirmaryCurtainMood", ref InfirmaryCurtainMood, 0, 50);
        }

        /// <summary>Round FA2a: the config log line.</summary>
        private static string InfirmaryLine()
        {
            Func<int[], string> j = a => string.Join("/", Array.ConvertAll(a, x => x.ToString(CultureInfo.InvariantCulture)));
            return InfirmaryCabinetBlocks.Count + " pill case prefix(es) (the anchor), " + InfirmaryBlocks.Count + " bed prefix(es), radius " + InfirmaryRadius
                   + ", levels at " + j(InfirmaryLevelBeds) + " beds" + (InfirmaryIvFromLevel > 0 ? ", an IV stand from level " + InfirmaryIvFromLevel : "")
                   + (InfirmarySinkFromLevel > 0 ? ", a sink from level " + InfirmarySinkFromLevel : "")
                   + (InfirmaryXRayFromLevel > 0 ? ", a lit X-ray viewer from level " + InfirmaryXRayFromLevel : "")
                   + ", " + InfirmaryCurtainBlocks.Count + " curtain prefix(es) (" + InfirmaryCurtainBlocksExclude.Count + " excluded); free care " + j(InfirmaryFreeCare)
                   + " a day, +" + InfirmaryMedicBundleHeals + " heal(s) a Meds bundle with a medic at home; kits: level 2 " + (InfirmaryKit2.Length > 0 ? InfirmaryKit2 : "none")
                   + ", level 3 " + (InfirmaryKit3.Length > 0 ? InfirmaryKit3 : "none")
                   + "; latrine sickness " + (LatrineSickness ? "on: " + F2(LatrineSickChance * 100f) + "% a missing latrine a day, " + LatrineSickDays + " day(s), mood -" + LatrineSickMood : "off")
                   + "; dry out " + (DryOutDays > 0 ? DryOutDays + " day(s)" : "off")
                   // round FA2b
                   + "; patients " + (InfirmaryPatients ? "on" : "off") + ", rounds " + (InfirmaryRoundHours > 0 ? "every " + InfirmaryRoundHours + " game hour(s)" : "off")
                   + ", curtain mood +" + InfirmaryCurtainMood;
        }
    }
}
