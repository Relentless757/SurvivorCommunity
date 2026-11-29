namespace SurvivorCommunity
{
    /// <summary>
    /// Round IN1: the config keys of Influence (ScInfluence) - the master switch, the starting grant, the shared pool and the session
    /// history's length. Kept apart from ScConfig.cs's long lists, as ScConfigStuck. Config/blocks.xml, block ConfigSurvivorCommunity,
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

        private static void ResetInfluence()
        {
            Influence = true;
            InfluenceStart = 50;
            InfluenceShared = false;
            InfluenceHistory = 8;
        }

        private static void ParseInfluence(DynamicProperties p)
        {
            ParseBoolKey(p, "Influence", ref Influence);
            ParseInt(p, "InfluenceStart", ref InfluenceStart, 0, 100000);
            ParseBoolKey(p, "InfluenceShared", ref InfluenceShared);
            ParseInt(p, "InfluenceHistory", ref InfluenceHistory, 0, 50);
        }

        /// <summary>The config line's Influence part.</summary>
        private static string InfluenceLine()
        {
            return (Influence ? "on" : "off") + " start=" + InfluenceStart + " shared=" + (InfluenceShared ? "one pool per community" : "per player")
                   + " history=" + InfluenceHistory;
        }
    }
}
