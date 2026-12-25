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

        /// <summary>Round EV3: outside a home, for those who wait near its gate: under open sky, no trader's; on the claim itself only some way off the door.</summary>
        internal static bool OutsideGate(World w, Vector3 at, EvGate g)
        {
            Vector3i b = World.worldToBlockPos(at + Vector3.up * 0.05f);
            return !w.IsWithinTraderArea(b) && w.IsOpenSkyAbove(b.x, b.y, b.z) && (!ScZone.Contains(b) || ScRunners.XZ(at, g.DoorAt) >= YardMargin);
        }
        private const float YardMargin = 15f;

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
        /// A spot out of everybody's sight, min to max meters from a player (or a point: cover - and behind something, seen from there), on open ground at about their height, apart from those
        /// already taken and on their side (side: the first one's direction in degrees; NaN: any, and set to it).
        /// </summary>
        internal static bool Hidden(World w, Vector3 center, List<Vector3> taken, ref float side, float min, float max, int tries, bool cover, out Vector3 spot, EvGate gate = null)
        {
            spot = Vector3.zero;
            GameRandom r = w.GetGameRandom();
            if (r == null) return false;
            for (int i = 0; i < tries; i++)
            {
                float ang = float.IsNaN(side) ? r.RandomFloat * 360f : side + (r.RandomFloat * 2f - 1f) * Arc;
                Vector3 at = center + Quaternion.Euler(0f, ang, 0f) * Vector3.forward * (min + r.RandomFloat * (max - min));
                int x = Mathf.FloorToInt(at.x), z = Mathf.FloorToInt(at.z), y;
                if (!ScRunners.GroundSpotFirm(w, x, z, out y) || Mathf.Abs(y - center.y) > Level) continue;
                var s = new Vector3(x + 0.5f, y, z + 0.5f);
                bool near = false;
                foreach (Vector3 q in taken) if ((q - s).sqrMagnitude < Apart * Apart) { near = true; break; }
                if (near || !(gate != null ? OutsideGate(w, s, gate) : Allowed(w, s, 0f)) || !ScRunners.Settled(w, s) || Seen(w, s) || (cover && ScShelter.ClearLine(w, center + Vector3.up * 1.6f, s + Vector3.up * 1.6f, false))) continue;
                spot = s;
                if (float.IsNaN(side)) side = ang;
                return true;
            }
            return false;
        }

        /// <summary>A spot on a ring round a point: open settled ground, apart from those taken; hidden: out of everybody's sight, else only not right before their eyes (seen: there too). side: a way to go from the point, within 70 degrees (zero: any).</summary>
        internal static bool Round(World w, Vector3 center, List<Vector3> taken, float min, float max, bool hidden, out Vector3 spot, bool seen = false, Vector3 side = default(Vector3))
        {
            spot = Vector3.zero;
            bool any = side.x == 0f && side.z == 0f;
            float yaw = any ? 0f : Mathf.Atan2(side.x, side.z) * Mathf.Rad2Deg - 70f;
            GameRandom r = w.GetGameRandom();
            for (int i = 0; i < 24; i++)
            {
                Vector3 at = center + Quaternion.Euler(0f, yaw + r.RandomFloat * (any ? 360f : 140f), 0f) * Vector3.forward * (min + r.RandomFloat * Mathf.Max(0f, max - min));
                int x = Mathf.FloorToInt(at.x), z = Mathf.FloorToInt(at.z), y;
                if (!ScRunners.GroundSpotFirm(w, x, z, out y) || Mathf.Abs(y - center.y) > Level * 2f) continue;
                var s = new Vector3(x + 0.5f, y, z + 0.5f);
                bool near = false;
                foreach (Vector3 q in taken) if ((q - s).sqrMagnitude < 4f) { near = true; break; }
                if (near || !Allowed(w, s, 0f) || !ScRunners.Settled(w, s) || (hidden ? Seen(w, s) : !seen && ScBands.PopsIn(w, s))) continue;
                spot = s;
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ round EV2: beside a parked vehicle ----

        /// <summary>A vehicle counts as parked when it has stood this long with nobody in it (seconds), its owner this far away (meters).</summary>
        internal const float OwnerMin = 18f;
        private const float ParkedSeconds = 150f;
        /// <summary>Not farther than bodies are made, or the plan would wait for the owner and be dropped.</summary>
        private static float OwnerMax { get { return ScConfig.BandSpawnRange - 8f; } }
        private static readonly Dictionary<int, KeyValuePair<Vector3, float>> stands = new Dictionary<int, KeyValuePair<Vector3, float>>();

        internal static void ResetVehicles() { stands.Clear(); }

        /// <summary>Every few seconds: which vehicles stand still with nobody in them, and since when.</summary>
        internal static void WatchVehicles(float t)
        {
            VehicleManager vm = VehicleManager.Instance;
            if (vm == null) return;
            foreach (EntityVehicle v in vm.vehiclesActive)
            {
                if (v == null) continue;
                KeyValuePair<Vector3, float> was;
                if (Ridden(v)) stands.Remove(v.entityId);
                else if (!stands.TryGetValue(v.entityId, out was) || (was.Key - v.position).sqrMagnitude > 1f || was.Value > t) stands[v.entityId] = new KeyValuePair<Vector3, float>(v.position, t);
            }
            if (stands.Count > 200) stands.Clear();
        }

        internal static bool Ridden(EntityVehicle v)
        {
            if (v.HasDriver) return true;
            for (int i = 0; i < v.GetAttachMaxCount(); i++) if (v.GetAttached(i) != null) return true;
            return false;
        }

        /// <summary>Is this vehicle this player's own?</summary>
        internal static bool Owns(EntityVehicle v, EntityPlayer p)
        {
            PlatformUserIdentifierAbs me = v != null && v.vehicle != null && p != null ? ScVehicleLend.UserOf(p) : null;
            return me != null && v.vehicle.OwnerId != null && v.vehicle.OwnerId.Equals(me);
        }

        /// <summary>Has one of these players a vehicle in the world as far as it is loaded?</summary>
        internal static bool AnyVehicle(IEnumerable<EntityPlayer> players)
        {
            VehicleManager vm = VehicleManager.Instance;
            if (vm == null) return false;
            foreach (EntityPlayer p in players) foreach (EntityVehicle v in vm.vehiclesActive) if (v != null && !v.IsDead() && Owns(v, p)) return true;
            return false;
        }

        /// <summary>The player's own vehicle nearest to them (the console).</summary>
        internal static EntityVehicle NearestOwn(EntityPlayer p, float range)
        {
            EntityVehicle best = null;
            if (VehicleManager.Instance != null)
                foreach (EntityVehicle v in VehicleManager.Instance.vehiclesActive)
                    if (v != null && !v.IsDead() && Owns(v, p) && ScRunners.XZ(v.position, p.position) < range) { best = v; range = ScRunners.XZ(v.position, p.position); }
            return best;
        }

        /// <summary>Beside a parked vehicle: no trader's, no home, claim, bed or enclave near it. A building's grounds will do - people park there.</summary>
        internal static bool AllowedBeside(World w, Vector3 at)
        {
            Vector3i b = World.worldToBlockPos(at);
            var lo = new Vector3i(b.x - 25, b.y, b.z - 25);
            var hi = new Vector3i(b.x + 25, b.y, b.z + 25);
            return !w.IsWithinTraderArea(b) && !w.IsWithinTraderArea(lo, hi) && !w.isPositionInRangeOfBedrolls(at) && ScZone.CommunityAt(at) < 0 && !ScEnclaves.NearEnclave(at, EnclaveMargin)
                   && GameUtils.CheckForAnyPlayerHome(w, lo, hi) == GameUtils.EPlayerHomeType.None && !NearAHome(at, ScEvents.HomeMargin);
        }

        /// <summary>
        /// A vehicle one of these players has parked away from home while they are busy elsewhere, and a spot beside it on their side, in the
        /// open and seen by nobody. False: none now (why).
        /// </summary>
        internal static bool Parked(World w, IEnumerable<EntityPlayer> players, float t, out EntityPlayer owner, out EntityVehicle car, out Vector3 at, out string why)
        {
            owner = null;
            car = null;
            at = Vector3.zero;
            why = "nobody has parked a vehicle";
            VehicleManager vm = VehicleManager.Instance;
            if (vm == null) return false;
            foreach (EntityPlayer p in players)
            {
                if (p == null || p.IsDead()) continue;
                foreach (EntityVehicle v in vm.vehiclesActive)
                {
                    if (v == null || v.IsDead() || !Owns(v, p) || Ridden(v)) continue;
                    KeyValuePair<Vector3, float> s;
                    float d = ScRunners.XZ(v.position, p.position);
                    int lent;
                    string guid, name = p.EntityName + "'s " + ScDriveTest.CarName(v);
                    if (ScVehicleLend.TryStamp(v, out lent, out guid)) { why = name + " is lent to the community"; continue; }
                    if (d < OwnerMin || d > OwnerMax) { why = name + " is " + Mathf.RoundToInt(d) + " m from them"; continue; }
                    if (!stands.TryGetValue(v.entityId, out s) || t - s.Value < ParkedSeconds) { why = name + " has not stood long enough"; continue; }
                    if (!AllowedBeside(w, v.position)) { why = name + " is parked near a home or a trader"; continue; }
                    if (!Beside(w, v, p.position, true, out at)) { why = "there is no spot beside " + name + " that nobody sees"; continue; }
                    owner = p;
                    car = v;
                    return true;
                }
            }
            return false;
        }

        /// <summary>A spot beside a vehicle, 0.6 to 2.2 m from its body, the nearest to a point: level with it, under the open sky, the vehicle in plain view.</summary>
        internal static bool Beside(World w, EntityVehicle v, Vector3 toward, bool unseen, out Vector3 at)
        {
            at = Vector3.zero;
            float best = float.MaxValue;
            Vector3 c = v.position;
            var hull = new List<Bounds>();
            foreach (Transform part in new[] { v.RootTransform, v.PhysicsTransform })
                if (part != null) foreach (Collider k in part.GetComponentsInChildren<Collider>()) if (k.enabled && !k.isTrigger) hull.Add(k.bounds);
            for (int i = 0; i < 24; i++)
                for (float r = 1.5f; r <= 6f; r += 0.75f)
                {
                    Vector3 p = c + Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward * r;
                    int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z), y;
                    if (!ScRunners.GroundSpotFirm(w, x, z, out y) || Mathf.Abs(y - c.y) > 1.6f || w.GetHeight(x, z) > y) continue;
                    var s = new Vector3(x + 0.5f, y, z + 0.5f);
                    float cost = ScRunners.XZ(s, toward) + r * 0.5f, off = ScRunners.XZ(s, c) - 1f;
                    foreach (Bounds h in hull) off = Mathf.Min(off, Mathf.Sqrt(h.SqrDistance(s + Vector3.up * 0.9f - Origin.position)));
                    if (cost >= best || off < 0.6f || off > 2.2f || !ScRunners.Settled(w, s) || !ScShelter.ClearLine(w, s + Vector3.up * 1.5f, c + Vector3.up * 1.2f, false) || (unseen && Seen(w, s))) continue;
                    best = cost;
                    at = s;
                }
            return best < float.MaxValue;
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
                ScEventGate.Walk p = ScEventGate.Walk.Between(from, to, r => done(Arrives(r, from, to)));
                p.calculatePartial = true;
                p.enabledTags = 265;
                p.CanBreakBlocks = false;
                p.traversalProvider = new ScEventGate.Walker(null);                    // round EV3: not through a fence or a window
                p.CostScale = 1f;
                p.PartialPathHeightScale = 0f;
                int graph = ScEventGate.GraphOf(from, to);                             // round EV3: of several path grids one that holds both ends - a search never leaves the one it begins in
                if (graph >= 0) p.nnConstraint = new PathNNConstraint { constrainArea = true, graphMask = 1 << graph };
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
