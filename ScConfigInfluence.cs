namespace SurvivorCommunity
{
    /// <summary>
    /// Round IN1: the config keys of Influence (ScInfluence) - the master switch, the starting grant, the shared pool and the session
    /// history's length. Round IN2: what each earn pays, the Survivor Origins Leadership bonus and the daily cap (ScInfluenceEarn). Round IN3: what
    /// each spend costs - the stockpile's Take, the radio's acts, a member's own gear (ScInfluenceSpend, ScInfluenceGear). Round IN5: what killing
    /// a special zombie pays and whether a follower's kill counts (ScInfluenceKills). Kept apart from ScConfig.cs's long lists, as ScConfigStuck. Config/blocks.xml, block ConfigSurvivorCommunity,
    /// after MaxCommunities; each key is commented there.
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>Round IN1: Influence on (default). false: nothing is granted, earned or charged (every spend passes); balances are kept.</summary>
        public static bool Influence = true;
        /// <summary>
        /// Round IN1: the starting grant (0: none). Round IN3, the user's decision: once per player per WORLD - the first community a player is
        /// ever in gives it; founding again or joining another never does (ScInfluence.EnsureGranted).
        /// </summary>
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
        /// Round DF1 (2026-12-07): default 2 (was 3), the value the user tuned.
        /// </summary>
        public static int InfluenceDeposit = 2;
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

        // ---- round IN3: what each spend costs (ScInfluenceSpend, ScInfluenceGear; the user's IN3 decisions of 2026-11-29) ----
        /// <summary>Round IN3: taking one unit of Food, Water, Materials or Fuel from the stockpile (stock.withdraw). 0: free.</summary>
        public static int InfluenceTake = 10;
        /// <summary>Round IN3: taking one unit of Meds or Ammo. 0: free.</summary>
        public static int InfluenceTakeValuable = 15;
        /// <summary>Round IN3: taking one unit of Luxury. 0: free.</summary>
        public static int InfluenceTakeLuxury = 20;
        /// <summary>Round IN3, the user's decision 9: the radio's acts cost Influence (on by default; false: all four free).</summary>
        public static bool InfluenceRadio = true;
        /// <summary>Round IN3: the radio's air drop. 0: free.</summary>
        public static int InfluenceRadioDrop = 100;
        /// <summary>Round IN3: scouting over the radio. 0: free.</summary>
        public static int InfluenceRadioScout = 25;
        /// <summary>Round IN3: an ally's fighter called over the radio. 0: free.</summary>
        public static int InfluenceRadioFighter = 50;
        /// <summary>Round IN3: an ally's supply drop called over the radio. 0: free.</summary>
        public static int InfluenceRadioAllyDrop = 50;
        /// <summary>
        /// Round IN3, decision 14: a member's own gear - a change that leaves a weapon or armor slot further below what she joined with
        /// costs this many times the score it drops (ScInfluenceGear). 0: member gear is free.
        /// </summary>
        public static int InfluenceGearFactor = 2;

        // ---- round IN5: special zombie kills (ScInfluenceKills; the user's numbers of 2026-12-01) ----
        /// <summary>
        /// Round IN5: InfluenceKills' default - the user's numbers: vanilla's special zombies (Spider, Cop, Screamer, Rancher, Chuck, Demolition,
        /// Mutated, Dire Wolf, Zombie Bear, Grace), then Elisk's Zombie Pack's (Hush, Mole, Charger, Conductor, Reaper; its Mole's base class
        /// is zombieMoleFeral; round PK1, the user's numbers of 2026-12-22: Bloodshot, Apex Bloodshot, Reaper Harvester - the first two paid
        /// as the Spider they extend before, the third nothing). AtmosphericWeather's hallucination spider extends zombieSpiderFeral and dies at a touch: listed at 0.
        /// </summary>
        public const string InfluenceKillsDefault = "zombieSpider:2,zombieFatCop:5,zombieScreamer:8,zombieRancher:10,zombieChuck:15,zombieDemolition:20,"
                                                    + "zombieMutated:15,animalDireWolf:15,animalZombieBear:20,animalBossGrace:50,"
                                                    + "zombieHush:5,zombieMoleFeral:15,zombieCharger:50,zombieConductor:35,zombieReaper:25,"
                                                    + "zombieBloodshot:5,zombieBloodshotApex:30,zombieReaperHarvester:50,"
                                                    + "zombieHallucinationSpider:0";
        /// <summary>
        /// Round IN5: what killing a special zombie pays, "class:amount" entries separated by commas; each class's variants and children pay as
        /// it does (its extends chain: the nearest class listed decides; 0 stops it); "name*:n" matches by name. Empty: no kill pays.
        /// </summary>
        public static string InfluenceKills = InfluenceKillsDefault;
        /// <summary>Round IN5: a kill by one of SC's members who follows a player pays that player (false: only the player's own kills pay).</summary>
        public static bool InfluenceKillsByFollowers = true;
        /// <summary>
        /// Round IN5b, the user's decision: a listed special that blows itself up (a Cop, a Demolition zombie) pays the last player who hurt it
        /// within this many seconds. 0: it pays nobody. A Cop explodes about 6.5 s after the hit that primes it (a Demolition zombie about
        /// 2.6 s), so a value under 7 stops a Cop's paying: ScInfluenceKills.LogTable warns at load for 1-6.
        /// </summary>
        public static int InfluenceKillsLastHitSeconds = 10;

        private static void ResetInfluence()
        {
            Influence = true;
            InfluenceStart = 50;
            InfluenceShared = false;
            InfluenceHistory = 8;
            // round IN2: the earns
            InfluenceDeposit = 2;                  // round DF1: was 3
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
            // round IN3: the spends
            InfluenceTake = 10;
            InfluenceTakeValuable = 15;
            InfluenceTakeLuxury = 20;
            InfluenceRadio = true;
            InfluenceRadioDrop = 100;
            InfluenceRadioScout = 25;
            InfluenceRadioFighter = 50;
            InfluenceRadioAllyDrop = 50;
            InfluenceGearFactor = 2;
            // round IN5: special zombie kills
            InfluenceKills = InfluenceKillsDefault;
            InfluenceKillsByFollowers = true;
            InfluenceKillsLastHitSeconds = 10;     // round IN5b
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
            // round IN3: the spends
            ParseInt(p, "InfluenceTake", ref InfluenceTake, 0, 100000);
            ParseInt(p, "InfluenceTakeValuable", ref InfluenceTakeValuable, 0, 100000);
            ParseInt(p, "InfluenceTakeLuxury", ref InfluenceTakeLuxury, 0, 100000);
            ParseBoolKey(p, "InfluenceRadio", ref InfluenceRadio);
            ParseInt(p, "InfluenceRadioDrop", ref InfluenceRadioDrop, 0, 100000);
            ParseInt(p, "InfluenceRadioScout", ref InfluenceRadioScout, 0, 100000);
            ParseInt(p, "InfluenceRadioFighter", ref InfluenceRadioFighter, 0, 100000);
            ParseInt(p, "InfluenceRadioAllyDrop", ref InfluenceRadioAllyDrop, 0, 100000);
            ParseInt(p, "InfluenceGearFactor", ref InfluenceGearFactor, 0, 100);
            // round IN5: special zombie kills - present replaces the default (an empty value: no kill pays); entries are read (and a bad one
            // warned about) by ScInfluenceKills.Current
            string kills;
            if (p.Values.TryGetValue("InfluenceKills", out kills)) InfluenceKills = (kills ?? "").Trim();
            ParseBoolKey(p, "InfluenceKillsByFollowers", ref InfluenceKillsByFollowers);
            ParseInt(p, "InfluenceKillsLastHitSeconds", ref InfluenceKillsLastHitSeconds, 0, 120);      // round IN5b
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
                   + (InfluenceDailyCap > 0 ? InfluenceDailyCap.ToString(System.Globalization.CultureInfo.InvariantCulture) : "none")
                   // round IN3: the spends
                   + "; spends: take " + InfluenceTake + "/" + InfluenceTakeValuable + "/" + InfluenceTakeLuxury + " a unit (meds and ammo, luxury), radio "
                   + (InfluenceRadio ? "drop " + InfluenceRadioDrop + ", scout " + InfluenceRadioScout + ", ally fighter " + InfluenceRadioFighter + ", ally drop " + InfluenceRadioAllyDrop : "free")
                   + ", member gear " + InfluenceGearFactor + " x the score lost"
                   // round IN5: special zombie kills
                   + "; kills: " + ScInfluenceKills.ConfigText();
        }
    }
}
