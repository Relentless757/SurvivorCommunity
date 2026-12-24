#if SC_V34
using System;
using System.Collections.Generic;
using Pathfinding;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round EV1: where an event's people come (ScEvents). Unseen here means what a player thinks it means: outside the view of every
    /// player, or behind something solid - the game's own test only asks for the view, and a player's is 180 degrees wide. Host only.
    /// </summary>
    internal static class ScEventSpots
    {
        /// <summary>
        /// How far from the player people hide. The game's path grid ends 38 m from each player, and a raider with a gun closes in on
        /// somebody up to 40 m away.
        /// </summary>
        internal const float HiddenMin = 25f, HiddenMax = 38f;
        /// <summary>People of one group stand this far apart, within this many degrees of the first one's side, at most this much higher or lower than the player.</summary>
        private const float Apart = 3f, Arc = 40f, Level = 6f;
        /// <summary>Nobody is drawn farther away than this (EntityNPC: 90 m).</summary>
        private const float DrawRange = 90f;
        private const float EnclaveMargin = 40f;

        /// <summary>Could any player see somebody standing here?</summary>
        internal static bool Seen(World w, Vector3 feet)
        {
            List<EntityPlayer> list = w != null && w.Players != null ? w.Players.list : null;
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++)
            {
                EntityPlayer p = list[i];
                if (p == null || ScRunners.XZ(feet, p.position) > DrawRange || !p.IsInViewCone(feet)) continue;
                Vector3 eye = p.getHeadPosition();
                if (ScShelter.ClearLine(w, eye, feet + Vector3.up * 1.7f, false) || ScShelter.ClearLine(w, eye, feet + Vector3.up * 0.8f, false)) return true;
            }
            return false;
        }

        /// <summary>
        /// A place an event may use: no trader's, no bedroll's, not in a building, not in or near a community's home (its zone and
        /// homeMargin meters round it) nor an enclave, no player's land claim, no outpost. homeMargin 0: a spot to hide in, close to these is fine.
        /// </summary>
        internal static bool Allowed(World w, Vector3 at, float homeMargin)
        {
            Vector3i b = World.worldToBlockPos(at);
            int m = homeMargin > 0f ? Mathf.RoundToInt(EnclaveMargin) : 0;           // where an event takes place: not right beside one of these either
            var lo = new Vector3i(b.x - m, b.y, b.z - m);
            var hi = new Vector3i(b.x + m, b.y, b.z + m);
            if (w.IsWithinTraderArea(b) || (m > 0 && w.IsWithinTraderArea(lo, hi)) || w.isPositionInRangeOfBedrolls(at) || w.GetPOIAtPosition(at) != null) return false;
            if (ScZone.CommunityAt(at) >= 0 || ScEnclaves.NearEnclave(at, EnclaveMargin)) return false;
            // a player's own land claim (an outpost's too) or bed, in any community or none
            if (GameUtils.CheckForAnyPlayerHome(w, lo, hi) != GameUtils.EPlayerHomeType.None) return false;
            return homeMargin <= 0f || !NearAHome(at, homeMargin);
        }

        /// <summary>Within this many meters of any community's home.</summary>
        internal static bool NearAHome(Vector3 at, float margin)
        {
            foreach (CommunityState cs in ScCommunities.All)
            {
                if (cs == null || cs.Community == null || !cs.Community.HasHome) continue;
                using (ScRegistry.Use(cs.Id)) if (ScZone.HasHome && ScRunners.XZ(at, ScZone.Home.ToVector3()) <= margin) return true;
            }
            return false;
        }

        /// <summary>
        /// A spot out of everybody's sight, min to max meters from a player, on open ground at about their height, apart from those
        /// already taken and on their side (side: the first one's direction in degrees; NaN: any, and set to it).
        /// </summary>
        internal static bool Hidden(World w, EntityPlayer p, List<Vector3> taken, ref float side, float min, float max, int tries, out Vector3 spot)
        {
            spot = Vector3.zero;
            GameRandom r = w.GetGameRandom();
            if (r == null || p == null) return false;
            for (int i = 0; i < tries; i++)
            {
                float ang = float.IsNaN(side) ? r.RandomFloat * 360f : side + (r.RandomFloat * 2f - 1f) * Arc;
                Vector3 at = p.position + Quaternion.Euler(0f, ang, 0f) * Vector3.forward * (min + r.RandomFloat * (max - min));
                int x = Mathf.FloorToInt(at.x), z = Mathf.FloorToInt(at.z), y;
                if (!ScRunners.GroundSpotFirm(w, x, z, out y) || Mathf.Abs(y - p.position.y) > Level) continue;
                var s = new Vector3(x + 0.5f, y, z + 0.5f);
                bool near = false;
                foreach (Vector3 q in taken) if ((q - s).sqrMagnitude < Apart * Apart) { near = true; break; }
                if (near || !Allowed(w, s, 0f) || !ScRunners.Settled(w, s) || Seen(w, s)) continue;
                spot = s;
                if (float.IsNaN(side)) side = ang;
                return true;
            }
            return false;
        }

        /// <summary>A spot on a ring round a point: open settled ground, apart from those taken; hidden: out of everybody's sight, else only not right before their eyes.</summary>
        internal static bool Round(World w, Vector3 center, List<Vector3> taken, float min, float max, bool hidden, out Vector3 spot)
        {
            spot = Vector3.zero;
            GameRandom r = w.GetGameRandom();
            for (int i = 0; i < 24; i++)
            {
                Vector3 at = center + Quaternion.Euler(0f, r.RandomFloat * 360f, 0f) * Vector3.forward * (min + r.RandomFloat * Mathf.Max(0f, max - min));
                int x = Mathf.FloorToInt(at.x), z = Mathf.FloorToInt(at.z), y;
                if (!ScRunners.GroundSpotFirm(w, x, z, out y) || Mathf.Abs(y - center.y) > Level * 2f) continue;
                var s = new Vector3(x + 0.5f, y, z + 0.5f);
                bool near = false;
                foreach (Vector3 q in taken) if ((q - s).sqrMagnitude < 4f) { near = true; break; }
                if (near || !Allowed(w, s, 0f) || !ScRunners.Settled(w, s) || (hidden ? Seen(w, s) : ScBands.PopsIn(w, s))) continue;
                spot = s;
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ the road ahead ----

        private static int asphalt = -1, gravel = -1;

        /// <summary>
        /// A road here? The game's own map of the world's roads (highways and country roads, no chunk needed); in towns, which that
        /// map leaves blank, the ground itself where it is loaded.
        /// </summary>
        internal static bool OnRoad(World w, int x, int z)
        {
            if (asphalt < 0)
            {
                asphalt = Block.GetBlockValue("terrAsphalt").type;
                gravel = Block.GetBlockValue("terrGravel").type;
            }
            int id = w.ChunkCache.ChunkProvider.GetPOIBlockIdOverride(x, z);
            if (id == 0 && w.GetChunkFromWorldPos(x, 0, z) != null) id = w.GetBlock(new Vector3i(x, w.GetTerrainHeight(x, z), z)).type;
            return id != 0 && (id == asphalt || id == gravel);
        }

        /// <summary>
        /// A place from to to meters ahead of somebody going that way, the one straightest ahead: beside a road (its shoulder), or any
        /// ground. The land need not be loaded: the ground itself is looked at again when somebody comes near. False: there is none.
        /// </summary>
        internal static bool Ahead(World w, Vector3 from, Vector3 way, float min, float max, bool road, out Vector3 at)
        {
            at = Vector3.zero;
            float best = float.MaxValue;
            GameRandom r = w.GetGameRandom();
            float step = road ? 8f : 16f, turn = road ? 5f : 12f, start = min + r.RandomFloat * step;
            for (float d = start; d <= max; d += step)
                for (float a = -45f; a <= 45f; a += turn)
                {
                    Vector3 p = from + Quaternion.Euler(0f, a, 0f) * way * d;
                    int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
                    if (road && !OnRoad(w, x, z)) continue;
                    if (road && !Shoulder(w, ref x, ref z)) continue;
                    float cost = Mathf.Abs(a) + d * 0.05f + r.RandomFloat * 8f;
                    if (cost >= best) continue;
                    var q = new Vector3(x + 0.5f, w.GetHeightAt(x, z), z + 0.5f);
                    if (!InWorld(w, x, z) || w.GetWaterAt(x, z) || Steep(w, x, z) || !Allowed(w, q, ScEvents.HomeMargin)) continue;
                    best = cost;
                    at = q;
                }
            return best < float.MaxValue;
        }

        /// <summary>From a cell of a road to the ground beside it, one or two cells past its edge.</summary>
        private static bool Shoulder(World w, ref int x, ref int z)
        {
            for (int d = 1; d <= 8; d++)
                for (int k = 0; k < 4; k++)
                {
                    int dx = k == 0 ? 1 : k == 1 ? -1 : 0, dz = k == 2 ? 1 : k == 3 ? -1 : 0;
                    if (OnRoad(w, x + dx * d, z + dz * d) || OnRoad(w, x + dx * (d + 1), z + dz * (d + 1))) continue;
                    x += dx * d;
                    z += dz * d;
                    return true;
                }
            return false;
        }

        private static bool Steep(World w, int x, int z)
        {
            float h = w.GetHeightAt(x, z);
            return Mathf.Abs(w.GetHeightAt(x + 3, z) - h) > 2.5f || Mathf.Abs(w.GetHeightAt(x - 3, z) - h) > 2.5f || Mathf.Abs(w.GetHeightAt(x, z + 3) - h) > 2.5f || Mathf.Abs(w.GetHeightAt(x, z - 3) - h) > 2.5f;
        }

        private static bool InWorld(World w, int x, int z)
        {
            Vector3i lo, hi;
            return !w.GetWorldExtent(out lo, out hi) || (x > lo.x + 64 && x < hi.x - 64 && z > lo.z + 64 && z < hi.z - 64);
        }

        /// <summary>
        /// Can somebody walk from here to there? The game's own path finder, without breaking blocks; the answer comes a moment later
        /// on the main thread. A route that cannot arrive looks like any other, so its end is what counts, and no long way round.
        /// </summary>
        internal static void AskWay(Vector3 from, Vector3 to, Action<bool> done)
        {
            try
            {
                if (AstarPath.active == null) { done(false); return; }
                ABPath p = ABPath.Construct(from - Origin.position, to - Origin.position, r => done(Arrives(r, from, to)));
                p.calculatePartial = true;
                p.enabledTags = 265;
                p.CanBreakBlocks = false;
                p.traversalProvider = new GamePath.TraversalProviderNoBreak();
                p.CostScale = 1f;
                p.PartialPathHeightScale = 0f;
                AstarPath.StartPath(p);
            }
            catch (Exception e)
            {
                ScLog.Once("event-way", e);
                done(false);
            }
        }

        private static bool Arrives(Path p, Vector3 from, Vector3 to)
        {
            try
            {
                if (p == null || p.error || p.path == null || p.path.Count == 0) return false;
                float len = 0f;
                Vector3 last = from;
                foreach (GraphNode n in p.path)
                {
                    Vector3 q = (Vector3)n.position + Origin.position;
                    len += Vector3.Distance(last, q);
                    last = q;
                }
                return ScRunners.XZ(last, to) <= 3f && Mathf.Abs(last.y - to.y) <= 3f && len <= 20f + 2f * Vector3.Distance(from, to);
            }
            catch (Exception e)
            {
                ScLog.Once("event-way-read", e);
                return false;
            }
        }
    }
}
#endif
