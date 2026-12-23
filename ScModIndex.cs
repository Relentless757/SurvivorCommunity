using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round NB1: vanilla's pick of a random attachment (ItemClassModifier.GetDesiredItemModWithAnyTags) from a list of the
    /// attachments instead of from every item of the game.
    ///
    /// Each time a weapon is made with attachments - a survivor's pair (ScLoadout.Canonical), the loot 0-XNPCCore rolls into every new
    /// survivor's pack on their first frame (SdcsStockSeedFrame), any loot container - vanilla walks ItemClass.list once per wanted
    /// kind of attachment, about 2 ms a weapon in the user's game: 7-8 ms of a survivor's build and 8 ms of the frame after it.
    /// The same walk over the attachments alone finds the same ones in the same order, and the one random number is drawn the same
    /// way, so every roll comes out as it did.
    ///
    /// The list is made per ItemClass.list (a new world, a server's items) once the game has started; until then, and when another
    /// mod rewrites the method (a transpiler), the game's own runs. The first CheckCalls picks of a world are compared with a walk
    /// over every item: one difference turns this off for the session, with a line in the log.
    /// </summary>
    public static class ScModIndex
    {
        private const int CheckCalls = 12;

        private static ItemClass[] of;
        private static readonly List<ItemClassModifier> all = new List<ItemClassModifier>();
        private static readonly List<int> ids = new List<int>();
        private static readonly List<int> walked = new List<int>();
        private static bool off;
        private static int checks;

        /// <summary>Per world (GameStarting): the items may be others.</summary>
        public static void Reset()
        {
            of = null;
            all.Clear();
            checks = 0;
        }

        private static bool Ready()
        {
            ItemClass[] list = ItemClass.list;
            if (off || list == null) return false;
            if (ReferenceEquals(of, list)) return true;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.World == null || gm.gameStateManager == null || !gm.gameStateManager.IsGameStarted()) return false;
            HarmonyLib.Patches others = HarmonyLib.Harmony.GetPatchInfo(Patch_Desired.TargetMethod());
            if (others != null && (others.Transpilers.Count > 0 || others.ILManipulators.Count > 0)) { off = true; return false; }
            all.Clear();
            for (int i = 0; i < list.Length; i++)
            {
                ItemClassModifier m = list[i] as ItemClassModifier;
                if (m != null) all.Add(m);
            }
            of = list;
            checks = 0;
            return true;
        }

        private static bool Fits(ItemClassModifier m, FastTags<TagGroup.Global> tags, FastTags<TagGroup.Global> installed, bool noneInstalled,
                                 FastTags<TagGroup.Global> desired, bool anyKind)
        {
            // vanilla's test, in vanilla's order (3.5, ItemClassModifier.cs:87)
            return (noneInstalled || !m.HasAnyTags(installed)) && (anyKind || m.HasAnyTags(desired)) && m.InstallableTags.Test_AnySet(tags) && !m.DisallowedTags.Test_AnySet(tags);
        }

        /// <summary>The first picks of a world against vanilla's own walk.</summary>
        private static bool SameAsVanilla(FastTags<TagGroup.Global> tags, FastTags<TagGroup.Global> installed, FastTags<TagGroup.Global> desired)
        {
            walked.Clear();
            bool noneInstalled = installed.IsEmpty, anyKind = desired.IsEmpty;
            ItemClass[] list = ItemClass.list;
            for (int i = 0; i < list.Length; i++)
            {
                ItemClassModifier m = list[i] as ItemClassModifier;
                if (m != null && Fits(m, tags, installed, noneInstalled, desired, anyKind)) walked.Add(m.Id);
            }
            if (walked.Count != ids.Count) return false;
            for (int i = 0; i < ids.Count; i++) if (walked[i] != ids[i]) return false;
            return true;
        }

        [HarmonyPatch]
        public static class Patch_Desired
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                if (TargetMethod() != null) return true;
                ScLog.Warn("ItemClassModifier.GetDesiredItemModWithAnyTags not found (game update?) - weapons with attachments are rolled at vanilla's own speed (round NB1)");
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod()
            {
                return AccessTools.DeclaredMethod(typeof(ItemClassModifier), "GetDesiredItemModWithAnyTags",
                                                  new[] { typeof(FastTags<TagGroup.Global>), typeof(FastTags<TagGroup.Global>), typeof(FastTags<TagGroup.Global>), typeof(GameRandom) });
            }

            [HarmonyPrefix]
            public static bool Prefix(FastTags<TagGroup.Global> tags, FastTags<TagGroup.Global> installedModTypes, FastTags<TagGroup.Global> desiredModTypes, GameRandom random,
                                      ref ItemClassModifier __result)
            {
                try
                {
                    if (!Ready()) return true;
                    ids.Clear();
                    bool noneInstalled = installedModTypes.IsEmpty, anyKind = desiredModTypes.IsEmpty;
                    for (int i = 0; i < all.Count; i++)
                        if (Fits(all[i], tags, installedModTypes, noneInstalled, desiredModTypes, anyKind)) ids.Add(all[i].Id);
                    if (checks < CheckCalls)
                    {
                        checks++;
                        if (!SameAsVanilla(tags, installedModTypes, desiredModTypes))
                        {
                            off = true;
                            ScLog.Warn("the attachments' list does not match the game's own search - vanilla's is used from here on (round NB1)");
                            return true;
                        }
                    }
                    __result = ids.Count == 0 ? null : ItemClass.GetForId(ids[random.RandomRange(ids.Count)]) as ItemClassModifier;
                    return false;
                }
                catch (Exception e)
                {
                    off = true;
                    ScLog.Once("nb1-modindex", e);
                    return true;
                }
            }
        }
    }
}
