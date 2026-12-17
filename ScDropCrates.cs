using System;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL1: the aimed supply crate both radio calls drop - an ally's (E9, ScEncCalls) and GRANITE's (ScMilDrops) -
    /// extracted from ScEncCalls.ArriveDrop / DropSpot / OpenColumn unchanged. Spot finds an open column EnclaveDropRangeMin..Max
    /// meters from a player (any side; loaded, the terrain the top block there and in its eight neighbors within two blocks of
    /// it - no roof, wall or tree in the way - never water, never a trader's area); Spawn makes the crate of a class (vanilla's
    /// sc_General when the class did not load) EnclaveDropHeight above it, at most CrateCeiling, and registers it with the air drop
    /// director as vanilla's own crates are (AddSupplyCrate, SetSupplyCratePosition, RefreshCrates): the supply_drop map marker,
    /// the smoke, and breaking it warns nothing. From then on the crate is vanilla's. Server only, main thread; no Harmony patch.
    /// Round MIL1p: GRANITE's crates start where its plane releases them instead (Spawn's startY; ScMilDrops), an ally's as before.
    /// </summary>
    public static class ScDropCrates
    {
        /// <summary>Random spots tried per search (each search is one tick's).</summary>
        private const int DropTries = 24;
        /// <summary>The highest a crate may start (vanilla's planes fly at most 276).</summary>
        private const float CrateCeiling = 250f;
        /// <summary>Vanilla's air drop crate: the class every SC crate extends, used when one did not load.</summary>
        public const string CrateFallback = "sc_General";

        /// <summary>The world's air drop director (null without one).</summary>
        public static AIDirectorAirDropComponent AirDrops()
        {
            World w = ScCommunity.World;
            return w != null && w.aiDirector != null ? w.aiDirector.GetComponent<AIDirectorAirDropComponent>() : null;
        }

        /// <summary>
        /// An open column for a crate EnclaveDropRangeMin..Max m from near, any side: loaded, the terrain its top block (a plant on
        /// it at most) and its eight neighbors. too within two blocks of it, never water, never a trader's area. ground: the cell
        /// on the terrain. False when none of DropTries random spots is open.
        /// </summary>
        public static bool Spot(World w, Vector3 near, out Vector3 ground)
        {
            ground = Vector3.zero;
            GameRandom r = w != null ? w.GetGameRandom() : null;
            if (r == null) return false;
            float min = Mathf.Max(3f, ScConfig.EnclaveDropRangeMin), max = Mathf.Max(min, ScConfig.EnclaveDropRangeMax);
            for (int i = 0; i < DropTries; i++)
            {
                float ang = r.RandomFloat * 360f, dist = min + r.RandomFloat * (max - min);
                Vector3 at = near + Quaternion.Euler(0f, ang, 0f) * Vector3.forward * dist;
                int x = Mathf.FloorToInt(at.x), z = Mathf.FloorToInt(at.z), t;
                if (!OpenColumn(w, x, z, out t)) continue;
                bool open = true;
                for (int dx = -1; dx <= 1 && open; dx++)
                {
                    for (int dz = -1; dz <= 1 && open; dz++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        int tn;
                        if (!OpenColumn(w, x + dx, z + dz, out tn) || Math.Abs(tn - t) > 2) open = false;
                    }
                }
                if (!open || w.IsWithinTraderArea(new Vector3i(x, t, z))) continue;
                ground = new Vector3(x + 0.5f, t + 1, z + 0.5f);
                return true;
            }
            return false;
        }

        /// <summary>A loaded column whose highest block is the terrain or one block on it (grass, a plant), and no water at the top.</summary>
        private static bool OpenColumn(World w, int x, int z, out int terrain)
        {
            terrain = 0;
            if (w.GetChunkFromWorldPos(x, 0, z) == null) return false;
            terrain = w.GetTerrainHeight(x, z);
            int top = w.GetHeight(x, z);
            if (terrain <= 0 || top > terrain + 1) return false;
            return !w.IsWater(x, terrain + 1, z) && !w.IsWater(x, top, z);
        }

        /// <summary>
        /// The crate of class cls (CrateFallback when that class did not load - logged once under who, "radio calls" or "GRANITE")
        /// spawned EnclaveDropHeight above ground (at least 10, at most CrateCeiling) with a random heading, registered with the air
        /// drop director. Null when no crate could be made (err says why); used: the class it is, at: where it starts.
        /// contents (round MIL1, optional): put in the crate's bag before it enters the world - vanilla rolls loot only into an
        /// empty, untouched bag (LootManager.LootBagOpened), so these are what it holds, whatever the sandbox's loot abundance, and
        /// they are saved with it. An item that will not go in is logged; with none in, the crate's own loot list rolls at the
        /// first open as usual.
        /// startY (round MIL1p, optional): the height the crate starts at instead of EnclaveDropHeight above ground - GRANITE's
        /// plane releases it under itself (ScMilDrops), as vanilla's planes do: at that height even above CrateCeiling (up to
        /// 266 under the plane's 276 cap), still at least 10 above ground. Left out (or 0 and below): EnclaveDropHeight, at most
        /// CrateCeiling, as before, so an ally's drop (ScEncCalls) is unchanged.
        /// </summary>
        public static Entity Spawn(World w, string cls, Vector3 ground, string who, out string used, out Vector3 at, out string err, ItemStack[] contents = null,
                                   float startY = -1f)
        {
            used = cls;
            at = ground;
            err = null;
            int cid = EntityClass.FromString(cls);
            if (!ScCommunity.ClassExists(cid))
            {
                ScLog.Once("dropcrate-class-" + cls, who + ": no entity class " + cls + " (Config/entityclasses.xml did not apply) - the drop uses vanilla's " + CrateFallback);
                used = CrateFallback;
                cid = EntityClass.FromString(used);
            }
            if (!ScCommunity.ClassExists(cid)) { err = "no supply crate class (" + used + ")"; return null; }
            GameRandom r = w.GetGameRandom();
            float top = startY > 0f ? startY : Mathf.Min(ground.y + Math.Max(10, ScConfig.EnclaveDropHeight), CrateCeiling);
            at = new Vector3(ground.x, Mathf.Max(top, ground.y + 10f), ground.z);
            Entity crate = EntityFactory.CreateEntity(cid, at, new Vector3(0f, r != null ? r.RandomFloat * 360f : 0f, 0f));
            if (crate == null) { err = "the factory made no " + used; return null; }
            if (contents != null) Fill(crate, contents, who);
            w.SpawnEntityInWorld(crate);
            // MIL1 review L1: the crate is in the world from here on, so nothing below may throw out of Spawn - a caller whose
            // Spawn threw would keep its call due and spawn another crate on its next tick
            try
            {
                AIDirectorAirDropComponent comp = AirDrops();
                if (comp != null)
                {
                    // as AIDirectorAirDropComponent.SpawnSupplyCrate registers its own (without its random class and its eviction of
                    // the oldest of 12): the crate's landing sets its position, and breaking it removes it, with no warning
                    comp.AddSupplyCrate(crate.entityId);
                    comp.SetSupplyCratePosition(crate.entityId, World.worldToBlockPos(ground));
                    comp.RefreshCrates();
                }
                else ScLog.Once("dropcrate-noairdrops", who + ": the world has no air drop director - the crate is not registered with it (breaking it may warn)");
            }
            catch (Exception e)
            {
                ScLog.Once("dropcrate-register", e);   // the crate stays: no marker or smoke for it
            }
            return crate;
        }

        /// <summary>Spawn's contents into the new crate's bag (made from its loot list's size when the entity was made).</summary>
        private static void Fill(Entity crate, ItemStack[] contents, string who)
        {
            try
            {
                if (crate.bag == null) { ScLog.Warn(who + ": the crate " + crate.EntityClass?.entityClassName + " has no bag - its loot list rolls instead"); return; }
                foreach (ItemStack s in contents)
                {
                    if (s == null || s.IsEmpty()) continue;
                    if (!crate.bag.AddItem(s.Clone())) ScLog.Warn(who + ": " + s.count + " " + s.itemValue.ItemClass?.GetItemName() + " would not go into the crate");
                }
            }
            catch (Exception e)
            {
                ScLog.Once("dropcrate-fill", e);
            }
        }
    }
}
