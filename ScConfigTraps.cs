#if SC_V34
namespace SurvivorCommunity
{
    /// <summary>
    /// Round TI1 (2026-12-04): the config key of members' trap immunity (ScTrapImmunity). Config/blocks.xml, block
    /// ConfigSurvivorCommunity, after FallingTreesHurtSurvivors. ResetTraps runs at GameStarting with the rest of
    /// ScConfig.Reset (and clears the session's trap counts).
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>
        /// True (the default, the user's choice): no trap block hurts a member - spikes, barbed wire, a blade trap, an electric
        /// fence and its shock, a dart trap, a turret, a land mine (a member does not set one off either). False: vanilla, traps
        /// hurt members as they hurt anyone.
        /// </summary>
        public static bool MemberTrapImmunity = true;

        private static void ResetTraps()
        {
            MemberTrapImmunity = true;
            ScTrapImmunity.ResetSession();
        }

        private static void ParseTraps(DynamicProperties p)
        {
            ParseBoolKey(p, "MemberTrapImmunity", ref MemberTrapImmunity);
        }

        /// <summary>For the world-load config line and sc traps.</summary>
        public static string TrapsLine()
        {
            return "MemberTrapImmunity=" + MemberTrapImmunity + (MemberTrapImmunity
                ? " (no trap hurts a member: spikes, barbed wire, blade traps, electric fences, dart traps, turrets, land mines)"
                : " (traps hurt members as in vanilla)");
        }
    }
}
#endif
