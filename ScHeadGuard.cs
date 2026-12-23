using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round NB1: the EFTX pack's head guard (Slow Progress 3.4.3.13 and later, class SdcsHeadGuard: a prefix on SDCSUtils' TP and UI
    /// builds) and Vanity Vault's skin tones.
    ///
    /// The guard is there for a saved look whose head is gone: it looks for the head's file under the look's own race and face, and
    /// swaps in White 01 when there is none. A look of Vanity Vault's has a tone for its race ("Warm Ivory" 14); its head is found
    /// through Vanity Vault's patches on the game's own path getters (White, Native, Black or Asian 01-04), which the guard does not
    /// ask - so every survivor of SC's, and the player's own character, wore the one same head and skin (found 2026-12-22: twenty
    /// survivors of twenty in a test, each with its own face again once the guard was off).
    ///
    /// Two prefixes stand round the guard's on each of those builds. Before it, a look whose head does exist - as the game resolves
    /// it, every mod's patches on the getters included - gets that head's own race and face, which the guard then finds; after it,
    /// the look gets its tone back. A look whose head is really gone is left to the guard. (Patching the guard's own method did
    /// nothing: it is short enough for the JIT to have put it inside the patched build already.) Bound by the guard's class name,
    /// from Harmony's record of who patches the build, at its own priority; without the EFTX pack there is nothing to bind.
    /// </summary>
    public static class ScHeadGuard
    {
        private const string GuardClass = "SdcsHeadGuard";
        private static bool bound;
        private static int passed;
        private static Archetype held;
        private static string race;
        private static int variant;

        /// <summary>How many builds kept their own head (sc spawnprobe report).</summary>
        internal static int Passed { get { return passed; } }

        /// <summary>The main menu's first opening (every mod is loaded and patched by then; the character screen comes after it), and each GameStarting until it is bound.</summary>
        internal static void Bind()
        {
            if (bound) return;
            try
            {
                var builds = new List<KeyValuePair<MethodBase, int>>();
                foreach (MethodInfo m in typeof(SDCSUtils).GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly))
                {
                    HarmonyLib.Patches info = m.Name.StartsWith("CreateViz", StringComparison.Ordinal) ? HarmonyLib.Harmony.GetPatchInfo(m) : null;
                    if (info == null) continue;
                    foreach (HarmonyLib.Patch p in info.Prefixes)
                        if (p != null && p.PatchMethod != null && p.PatchMethod.DeclaringType != null && p.PatchMethod.DeclaringType.Name == GuardClass)
                        { builds.Add(new KeyValuePair<MethodBase, int>(m, p.priority)); break; }
                }
                if (builds.Count == 0) return;
                bound = true;
                var h = new HarmonyLib.Harmony(SurvivorCommunityModApi.HarmonyId);
                foreach (KeyValuePair<MethodBase, int> b in builds)
                {
                    h.Patch(b.Key, prefix: new HarmonyMethod(AccessTools.DeclaredMethod(typeof(ScHeadGuard), "Before")) { priority = b.Value + 1 });
                    h.Patch(b.Key, prefix: new HarmonyMethod(AccessTools.DeclaredMethod(typeof(ScHeadGuard), "After")) { priority = b.Value - 1 });
                }
                ScLog.Out("looks: the EFTX pack's head guard sees the head a look really has (" + builds.Count + " build(s)) - Vanity Vault's skin tones keep their own faces (round NB1)");
            }
            catch (Exception e)
            {
                ScLog.Once("nb1-headguard", e);
            }
        }

        /// <summary>Right before the guard: a look whose head exists under another name shows it that name.</summary>
        public static void Before(Archetype _archetype)
        {
            After();          // never left over: the guard threw between the two
            try
            {
                string r;
                int v;
                if (_archetype == null || !ScDress.RealHead(_archetype, out r, out v)) return;
                held = _archetype;
                race = _archetype.Race;
                variant = _archetype.Variant;
                _archetype.Race = r;
                _archetype.Variant = v;
                passed++;
            }
            catch (Exception e)
            {
                ScLog.Once("nb1-headguard-before", e);
            }
        }

        /// <summary>
        /// A hat that is fitted to the face (Morphable.MorphHeadgear: Fiber, Stealth and others) is fitted from a file named by the
        /// look's race and face, and Vanity Vault's tones have none: a red error a build and the hat as it comes. For that call the
        /// look goes by its real head's name.
        /// </summary>
        [HarmonyPatch(typeof(Morphable), "MorphHeadgear")]
        public static class Patch_FitHat
        {
            [HarmonyPrefix]
            public static void Prefix(Archetype archetype, out KeyValuePair<string, int>? __state)
            {
                __state = null;
                try
                {
                    string r;
                    int v;
                    if (archetype == null || !ScDress.RealHead(archetype, out r, out v) || r == archetype.Race && v == archetype.Variant) return;
                    __state = new KeyValuePair<string, int>(archetype.Race, archetype.Variant);
                    archetype.Race = r;
                    archetype.Variant = v;
                }
                catch (Exception e)
                {
                    ScLog.Once("nb1-hat", e);
                }
            }

            [HarmonyFinalizer]
            public static void Finalizer(Archetype archetype, KeyValuePair<string, int>? __state)
            {
                if (!__state.HasValue || archetype == null) return;
                archetype.Race = __state.Value.Key;
                archetype.Variant = __state.Value.Value;
            }
        }

        /// <summary>Right after the guard: the look as it was.</summary>
        public static void After()
        {
            if (held == null) return;
            held.Race = race;
            held.Variant = variant;
            held = null;
        }
    }
}
