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
        public static readonly float[] ClassicResist = { 28f, 32f, 28f };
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

        /// <summary>The share of people whose clothes are put together piece by piece; the others get a whole outfit of that mod's list.</summary>
        public static float ClassicMix = 0.75f;
        /// <summary>The chance of a piece of armor at each of head, chest, hands, legs and feet, for T1, T2 and T3 (mixed clothes).</summary>
        public static readonly float[] ClassicArmorChance = { 0.15f, 0.45f, 0.75f };
        /// <summary>What mixed clothes are made of (ScClassic.Pool): clothing, and armor for T1|T2|T3.</summary>
        public static string ClassicClothing = DefaultClothing, ClassicArmor = DefaultArmor, ClassicRaiderClothing = DefaultRaiderClothing, ClassicRaiderArmor = DefaultRaiderArmor;
        private const string DefaultClothing =
            "*,Skirt@women,NightVisionGoggles@3,-HeavyBanditGasmask,-Army*,-Balaclava,-GasMask*,"
            + "BaseballCap,CowboyHat,PoliceCap,PressBoyCap,SkullCap,WoolBeanie,PlantFiberHat,PlantFiberHood,HazmatMask,"
            + "WoolGloves,PlantFiberGloves,HazmatGloves,"
            + "WornBoots,RunningShoes,CowboyBoots,DressShoes,GothBoots,PlantFiberShoes,FireBoots,HazmatBoots";
        private const string DefaultArmor =
            "Cloth*,Leather*,AnimalHide*|Leather*,AnimalHide*,Scrap*,Mining*,Football*,FireHelmet,KevlarVest|Iron*,Military*,Swat*,Steel*,KevlarVest";
        private const string DefaultRaiderClothing =
            "TankTop,TShirt,HoodedSweatshirt,Sweatshirt,FlannelShirt,FootballShirt,DenimPants,GothPants,BduBottoms,FootballPants,"
            + "BikerJacket,LeatherDuster,Jacket,SkullCap,BaseballCap,CowboyHat,Shades,StrongGlasses,Goggles,"
            + "Bandana,FacialPiercings,Cigarette,Cigar,MiningMask@2,HeavyBanditGasmask@3,WoolGloves,LeatherGloves,WornBoots,RunningShoes,GothBoots,CowboyBoots";
        private const string DefaultRaiderArmor = "Cloth*,Leather*|Scrap*,Football*,Leather*|HeavyBandit*,Iron*,Scrap*,Military*";

        private static void ResetClassic()
        {
            ClassicMix = 0.75f;
            ClassicArmorChance[0] = 0.15f; ClassicArmorChance[1] = 0.45f; ClassicArmorChance[2] = 0.75f;
            ClassicClothing = DefaultClothing; ClassicArmor = DefaultArmor;
            ClassicRaiderClothing = DefaultRaiderClothing; ClassicRaiderArmor = DefaultRaiderArmor;
            ClassicClothes = true;
            ClassicResist[0] = 28f; ClassicResist[1] = 32f; ClassicResist[2] = 28f;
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
            ParseFloat(p, "ClassicMix", ref ClassicMix, 0f, 1f);
            if (p.Values.TryGetValue("ClassicArmorChance", out v) && v != null)
            {
                string[] f = v.Split(',');
                float x;
                for (int i = 0; i < 3 && i < f.Length; i++)
                    if (float.TryParse(f[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out x)) ClassicArmorChance[i] = x < 0f ? 0f : x > 1f ? 1f : x;
            }
            if (p.Values.TryGetValue("ClassicClothing", out v) && !string.IsNullOrEmpty(v)) ClassicClothing = v.Trim();
            if (p.Values.TryGetValue("ClassicArmor", out v) && !string.IsNullOrEmpty(v)) ClassicArmor = v.Trim();
            if (p.Values.TryGetValue("ClassicRaiderClothing", out v) && !string.IsNullOrEmpty(v)) ClassicRaiderClothing = v.Trim();
            if (p.Values.TryGetValue("ClassicRaiderArmor", out v) && !string.IsNullOrEmpty(v)) ClassicRaiderArmor = v.Trim();
            ParseFloat(p, "ClassicSoldierResist", ref ClassicSoldierResist, 0f, 95f);
            ParseFloat(p, "ClassicResistMax", ref ClassicResistMax, 0f, 95f);
            if (p.Values.TryGetValue("ClassicUniforms", out v) && !string.IsNullOrEmpty(v)) ClassicUniforms = v.Trim();
        }

        /// <summary>The config line's part.</summary>
        internal static string ClassicLine()
        {
            return "classicClothes=" + (ClassicClothes ? "on" : "off") + ", mixed " + ClassicMix.ToString("0.##", CultureInfo.InvariantCulture) + ", resist +" + ClassicResist[0].ToString("0.#", CultureInfo.InvariantCulture) + "/"
                   + ClassicResist[1].ToString("0.#", CultureInfo.InvariantCulture) + "/" + ClassicResist[2].ToString("0.#", CultureInfo.InvariantCulture)
                   + " up to " + ClassicResistMax.ToString("0.#", CultureInfo.InvariantCulture);
        }
    }
}
