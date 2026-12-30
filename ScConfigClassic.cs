using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round CC1: the garments of the Classic Clothing System on SC's people (ScClassic). Config/blocks.xml, block
    /// ConfigSurvivorCommunity, after XnpcFilesKeep.
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>SC's people wear its garments when that mod is there. False: the game's armor, as before.</summary>
        public static bool ClassicClothes = true;
        /// <summary>Protection on top of the garments' own for T1, T2 and T3, so that they are as sturdy as in the game's armor.</summary>
        public static readonly float[] ClassicResist = { 30f, 31f, 26f };
        /// <summary>The bonus never takes the whole protection above this.</summary>
        public static float ClassicResistMax = 85f;
        /// <summary>GRANITE's soldiers: their protection in all, whatever the uniform (more only where the clothes alone give more).</summary>
        public static float ClassicSoldierResist = 68f;
        /// <summary>The sets of MilitaryIntroArmor, MilitaryOverwatchArmor and MilitarySoldierArmor in garments: "set:piece,piece/or this/-;set:...".</summary>
        public static string ClassicUniforms = DefaultUniforms;
        private const string DefaultUniforms =
            "ArmyCombat:ArmyHelmet/ArmyHelmetHighCut,ArmyCarrierLight/ArmyCarrierMedium/ArmyCarrierHeavy,ArmyShirt,ArmyGloves,ArmyPants,ArmyBoots,Balaclava/-/-;"
            + "Ghillie:GhillieHood,GhillieChest,ArmyShirt,ArmyGloves,GhillieLegs,ArmyPants,ArmyBoots;"
            + "Commando:MilitaryHelmet,MilitaryVest,BduTop,MilitaryGloves,MilitaryLegs,BduBottoms,MilitaryBoots;"
            + "Nomad:SkullCap/BaseballCap,MilitaryVest,BduTop,MilitaryGloves,BduBottoms,MilitaryBoots,Shades/-";

        private static void ResetClassic()
        {
            ClassicClothes = true;
            ClassicResist[0] = 30f; ClassicResist[1] = 31f; ClassicResist[2] = 26f;
            ClassicSoldierResist = 68f;
            ClassicResistMax = 85f;
            ClassicUniforms = DefaultUniforms;
        }

        private static void ParseClassic(DynamicProperties p)
        {
            bool on = ClassicClothes;
            if (p.Values.ContainsKey("ClassicClothes")) p.ParseBool("ClassicClothes", ref on);
            ClassicClothes = on;
            string v;
            if (p.Values.TryGetValue("ClassicResist", out v) && v != null)
            {
                string[] f = v.Split(',');
                float x;
                for (int i = 0; i < 3 && i < f.Length; i++)
                    if (float.TryParse(f[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out x)) ClassicResist[i] = x < 0f ? 0f : x > 85f ? 85f : x;
            }
            ParseFloat(p, "ClassicSoldierResist", ref ClassicSoldierResist, 0f, 95f);
            ParseFloat(p, "ClassicResistMax", ref ClassicResistMax, 0f, 95f);
            if (p.Values.TryGetValue("ClassicUniforms", out v) && !string.IsNullOrEmpty(v)) ClassicUniforms = v.Trim();
        }

        /// <summary>The config line's part.</summary>
        internal static string ClassicLine()
        {
            return "classicClothes=" + (ClassicClothes ? "on" : "off") + ", resist +" + ClassicResist[0].ToString("0.#", CultureInfo.InvariantCulture) + "/"
                   + ClassicResist[1].ToString("0.#", CultureInfo.InvariantCulture) + "/" + ClassicResist[2].ToString("0.#", CultureInfo.InvariantCulture)
                   + " up to " + ClassicResistMax.ToString("0.#", CultureInfo.InvariantCulture);
        }
    }
}
