namespace SurvivorCommunity
{
    /// <summary>
    /// Round IN1: the config keys of Influence (ScInfluence) - the master switch, the starting grant, the shared pool and the session
    /// history's length. Round IN2: what each earn pays, the Survivor Origins Leadership bonus and the daily cap (ScInfluenceEarn). Kept apart from ScConfig.cs's long lists, as ScConfigStuck. Config/blocks.xml, block ConfigSurvivorCommunity,
    /// after MaxCommunities; each key is commented there.
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>Round IN1: Influence on (default). false: nothing is granted, earned or charged (every spend passes); balances are kept.</summary>
        public static bool Influence = true;
        /// <summary>Round IN1: the starting grant - once per player per community, founders and joiners alike (0: none).</summary>
        public static int InfluenceStart = 50;
        /// <summary>
        /// Round IN1, the user's decision 22: true = one shared balance per community that every player of it earns into and spends from;
        /// false (default) = each player has their own. Switching it on pools every entry of a community; switching it off splits the pool
        /// evenly over them (ScInfluence.SyncPool).
        /// </summary>
        public static bool InfluenceShared = false;
        /// <summary>Round IN1: how many of each player's recent changes the session keeps (sc influence log; IN4's UI). 0: none.</summary>
        public static int InfluenceHistory = 8;

        // ---- round IN2: what each earn pays (ScInfluenceEarn; the Influence plan's section 3b, the user's decisions of 2026-11-29) ----
        /// <summary>
        /// Round IN2: Influence per unit deposited at a packing station or an outpost box (Food, Materials, Fuel, Water). 0: none. Round IN2
        /// (review): paid only while Take is charged (ScInfluence.TakeCharged: from round IN3) - both deposit keys wait until then.
        /// </summary>
        public static int InfluenceDeposit = 3;
        /// <summary>Round IN2: Influence per unit of Meds, Ammo or Luxury deposited. 0: none.</summary>
        public static int InfluenceDepositValuable = 4;
        /// <summary>Round IN2: a finished enclave request pays this percent of its standing gain (GainFor, 10-30) to its acceptor. 0: none.</summary>
        public static int InfluenceRequestPercent = 100;
        /// <summary>Round IN2: a survivor's favor done, to the player who finished it. 0: none.</summary>
        public static int InfluenceFavor = 15;
        /// <summary>Round IN2: a runner's distress call answered, to each community player at the call. 0: none.</summary>
        public static int InfluenceRescue = 20;
        /// <summary>Round IN2: an outpost held against an attack, to each community player at the fight. 0: none.</summary>
        public static int InfluenceOutpostHeld = 20;
        /// <summary>Round IN2: the home held against an attack, to each community player within BaseAttackLeaveRange. 0: none.</summary>
        public static int InfluenceBaseHeld = 20;
        /// <summary>Round IN2: a contested outpost cleared again, to the community player nearest it. 0: none.</summary>
        public static int InfluenceOutpostRetaken = 10;
        /// <summary>Round IN2: the daily stipend at morale InfluenceStipendMorale or more, to each player seen online that day. 0: none.</summary>
        public static int InfluenceStipend = 5;
        /// <summary>Round IN2: the daily stipend at morale HighMoraleThreshold (75) or more, instead of InfluenceStipend. 0: none.</summary>
        public static int InfluenceStipendHigh = 10;
        /// <summary>Round IN2: the lowest morale that pays a stipend (below it nothing).</summary>
        public static int InfluenceStipendMorale = 60;
        /// <summary>Round IN2: threatening an enclave (robbing it) costs the threatener this much, never below 0. 0: no penalty.</summary>
        public static int InfluenceThreat = 25;
        /// <summary>
        /// Round IN2, the user's decision 11: with Survivor Origins, each earn is multiplied by 1 + this x the earning player's own
        /// Leadership level (0-100, from the $soLeadXpMult cvar SO publishes). Without SO the level reads 0 (x1). 0: no bonus. Round IN2
        /// (review), the user's decision: 0.005 a level - at most x1.5 (level 100); x1.05 at level 10.
        /// </summary>
        public static float InfluenceLeadership = 0.005f;
        /// <summary>
        /// Round IN2, the user's decision 20: the most Influence one player may earn in a game day (every earn together); past it the
        /// rest is dropped and logged. 0: no cap (default).
        /// </summary>
        public static int InfluenceDailyCap = 0;

        private static void ResetInfluence()
        {
            Influence = true;
            InfluenceStart = 50;
            InfluenceShared = false;
            InfluenceHistory = 8;
            // round IN2: the earns
            InfluenceDeposit = 3;
            InfluenceDepositValuable = 4;
            InfluenceRequestPercent = 100;
            InfluenceFavor = 15;
            InfluenceRescue = 20;
            InfluenceOutpostHeld = 20;
            InfluenceBaseHeld = 20;
            InfluenceOutpostRetaken = 10;
            InfluenceStipend = 5;
            InfluenceStipendHigh = 10;
            InfluenceStipendMorale = 60;
            InfluenceThreat = 25;
            InfluenceLeadership = 0.005f;
            InfluenceDailyCap = 0;
        }

        private static void ParseInfluence(DynamicProperties p)
        {
            ParseBoolKey(p, "Influence", ref Influence);
            ParseInt(p, "InfluenceStart", ref InfluenceStart, 0, 100000);
            ParseBoolKey(p, "InfluenceShared", ref InfluenceShared);
            ParseInt(p, "InfluenceHistory", ref InfluenceHistory, 0, 50);
            // round IN2: the earns
            ParseInt(p, "InfluenceDeposit", ref InfluenceDeposit, 0, 1000);
            ParseInt(p, "InfluenceDepositValuable", ref InfluenceDepositValuable, 0, 1000);
            ParseInt(p, "InfluenceRequestPercent", ref InfluenceRequestPercent, 0, 1000);
            ParseInt(p, "InfluenceFavor", ref InfluenceFavor, 0, 10000);
            ParseInt(p, "InfluenceRescue", ref InfluenceRescue, 0, 10000);
            ParseInt(p, "InfluenceOutpostHeld", ref InfluenceOutpostHeld, 0, 10000);
            ParseInt(p, "InfluenceBaseHeld", ref InfluenceBaseHeld, 0, 10000);
            ParseInt(p, "InfluenceOutpostRetaken", ref InfluenceOutpostRetaken, 0, 10000);
            ParseInt(p, "InfluenceStipend", ref InfluenceStipend, 0, 10000);
            ParseInt(p, "InfluenceStipendHigh", ref InfluenceStipendHigh, 0, 10000);
            ParseInt(p, "InfluenceStipendMorale", ref InfluenceStipendMorale, 0, 100);
            ParseInt(p, "InfluenceThreat", ref InfluenceThreat, 0, 100000);
            ParseFloat(p, "InfluenceLeadership", ref InfluenceLeadership, 0f, 0.05f);      // round IN2 (re-check): at most x6 even when raised
            ParseInt(p, "InfluenceDailyCap", ref InfluenceDailyCap, 0, 1000000);
        }

        /// <summary>The config line's Influence part.</summary>
        private static string InfluenceLine()
        {
            return (Influence ? "on" : "off") + " start=" + InfluenceStart + " shared=" + (InfluenceShared ? "one pool per community" : "per player")
                   + " history=" + InfluenceHistory
                   // round IN2: the earns
                   + " earns: deposit " + InfluenceDeposit + "/" + InfluenceDepositValuable + " a unit (the second for meds, ammo, luxury), request "
                   + InfluenceRequestPercent + "% of its gain, favor " + InfluenceFavor + ", rescue " + InfluenceRescue + ", outpost held " + InfluenceOutpostHeld
                   + ", base held " + InfluenceBaseHeld + ", outpost retaken " + InfluenceOutpostRetaken + ", stipend " + InfluenceStipend + " at morale "
                   + InfluenceStipendMorale + "+ or " + InfluenceStipendHigh + " at " + HighMoraleThreshold + "+; threat -" + InfluenceThreat
                   + "; leadership x(1 + " + InfluenceLeadership.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " a level); daily cap "
                   + (InfluenceDailyCap > 0 ? InfluenceDailyCap.ToString(System.Globalization.CultureInfo.InvariantCulture) : "none");
        }
    }
}
