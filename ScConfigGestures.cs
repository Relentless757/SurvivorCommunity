#if SC_V34
using System;
using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round GS1 (2026-12-04): the config keys of the members' gestures (ScGestures) - the homecoming greeting and its silent
    /// wavers, ordinary greetings, the talk window, idle moments, chatter and the all clear. Each default is what the user
    /// chose; MemberGestures turns all of SC's gestures off. Config/blocks.xml, block ConfigSurvivorCommunity, after
    /// ScGreetGroupRange; each key is commented there. ResetGestures runs at GameStarting with the rest of ScConfig.Reset.
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>The master switch: false - SC starts no gesture at all (0-XNPCCore's own reactions for hires are
        /// unchanged).</summary>
        public static bool MemberGestures = true;
        /// <summary>The homecoming: the greeting member's gesture by her band, and the silent wavers.</summary>
        public static bool GestureHomecoming = true;
        /// <summary>Up to this many more members wave (or nod) silently at a homecoming, one after another (0: only the
        /// greeter).</summary>
        public static int GestureSilentWavers = 2;
        /// <summary>A silent waver stands within this many meters of the player and can see them.</summary>
        public static float GestureWaverRange = 20f;
        /// <summary>A Thriving member who greets you at a homecoming cheers instead of waving this share of the time.</summary>
        public static float GestureCheerChance = 0.15f;
        /// <summary>An ordinary greeting (not a homecoming; members, an enclave's people, a trusted band) has a gesture this share
        /// of the time.</summary>
        public static float GestureGreetChance = 0.5f;
        /// <summary>The talk window: her opener, agreeing, refusing, her progress report.</summary>
        public static bool GestureTalk = true;
        /// <summary>At most one talk gesture on the same member this often (seconds).</summary>
        public static float GestureTalkGapSeconds = 4f;
        /// <summary>Idle moments for free residents standing still near a player.</summary>
        public static bool GestureIdle = true;
        /// <summary>Each resident's next idle moment comes a random time between these two (real-time seconds while the game
        /// runs - Time.time - not in-game time).</summary>
        public static float GestureIdleMinSeconds = 60f;
        public static float GestureIdleMaxSeconds = 120f;
        /// <summary>At most this many idle moments play at once in a community.</summary>
        public static int GestureIdleMaxAtOnce = 2;
        /// <summary>An idle moment needs a player within this many meters.</summary>
        public static float GestureIdleRange = 40f;
        /// <summary>A resident's chatter line gets 0-XNPCCore's talk gesture.</summary>
        public static bool GestureChatter = true;
        /// <summary>A base attack held (the all clear): up to GestureAllClearCount residents within GestureAllClearRange of a
        /// player react.</summary>
        public static bool GestureAllClear = true;
        public static int GestureAllClearCount = 3;
        public static float GestureAllClearRange = 30f;

        private static void ResetGestures()
        {
            MemberGestures = true;
            GestureHomecoming = true;
            GestureSilentWavers = 2;
            GestureWaverRange = 20f;
            GestureCheerChance = 0.15f;
            GestureGreetChance = 0.5f;
            GestureTalk = true;
            GestureTalkGapSeconds = 4f;
            GestureIdle = true;
            GestureIdleMinSeconds = 60f;
            GestureIdleMaxSeconds = 120f;
            GestureIdleMaxAtOnce = 2;
            GestureIdleRange = 40f;
            GestureChatter = true;
            GestureAllClear = true;
            GestureAllClearCount = 3;
            GestureAllClearRange = 30f;
        }

        private static void ParseGestures(DynamicProperties p)
        {
            ParseBoolKey(p, "MemberGestures", ref MemberGestures);
            ParseBoolKey(p, "GestureHomecoming", ref GestureHomecoming);
            ParseInt(p, "GestureSilentWavers", ref GestureSilentWavers, 0, 5);
            ParseFloat(p, "GestureWaverRange", ref GestureWaverRange, 5f, 60f);
            ParseFloat(p, "GestureCheerChance", ref GestureCheerChance, 0f, 1f);
            ParseFloat(p, "GestureGreetChance", ref GestureGreetChance, 0f, 1f);
            ParseBoolKey(p, "GestureTalk", ref GestureTalk);
            ParseFloat(p, "GestureTalkGapSeconds", ref GestureTalkGapSeconds, 1f, 60f);
            ParseBoolKey(p, "GestureIdle", ref GestureIdle);
            ParseFloat(p, "GestureIdleMinSeconds", ref GestureIdleMinSeconds, 10f, 3600f);
            ParseFloat(p, "GestureIdleMaxSeconds", ref GestureIdleMaxSeconds, 10f, 3600f);
            if (GestureIdleMaxSeconds < GestureIdleMinSeconds) GestureIdleMaxSeconds = GestureIdleMinSeconds;
            ParseInt(p, "GestureIdleMaxAtOnce", ref GestureIdleMaxAtOnce, 1, 10);
            ParseFloat(p, "GestureIdleRange", ref GestureIdleRange, 5f, 100f);
            ParseBoolKey(p, "GestureChatter", ref GestureChatter);
            ParseBoolKey(p, "GestureAllClear", ref GestureAllClear);
            ParseInt(p, "GestureAllClearCount", ref GestureAllClearCount, 0, 10);
            ParseFloat(p, "GestureAllClearRange", ref GestureAllClearRange, 5f, 100f);
        }

        /// <summary>For the world-load config line and sc gestures: the gesture keys in one line.</summary>
        public static string GesturesLine()
        {
            Func<float, string> f = v => v.ToString("0.##", CultureInfo.InvariantCulture);
            if (!MemberGestures) return "MemberGestures=False (SC starts no gesture)";
            return "MemberGestures=True; homecoming " + GestureHomecoming + " (" + GestureSilentWavers + " silent waver(s) within " + f(GestureWaverRange)
                   + " m, cheer " + f(GestureCheerChance) + "), greetings " + f(GestureGreetChance) + "; talk " + GestureTalk + " (gap "
                   + f(GestureTalkGapSeconds) + " s); idle " + GestureIdle + " (" + f(GestureIdleMinSeconds) + "-" + f(GestureIdleMaxSeconds) + " s, "
                   + GestureIdleMaxAtOnce + " at once, a player within " + f(GestureIdleRange) + " m); chatter " + GestureChatter + "; all clear "
                   + GestureAllClear + " (" + GestureAllClearCount + " within " + f(GestureAllClearRange) + " m)";
        }
    }
}
#endif
