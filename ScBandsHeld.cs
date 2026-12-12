using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>Round FV5 (ScFavorRaiders): a raider crew holed up in a building for a guest's favor.</summary>
    public sealed partial class Band
    {
        /// <summary>
        /// Round FV5 (D35): a crew holed up for a favor - it never travels (From = To, At = ToAt: the building's
        /// center), its bodies hold the building's spots, no trip clock ends it and BandMax does not count it. hold=1.
        /// </summary>
        public bool Holed;
        /// <summary>Round FV5: the favor it was made for - the community and the prospect's id
        /// (favor=cid:pid).</summary>
        public int FavorCid, FavorPid;
    }

    /// <summary>
    /// Round FV5 (2026-12-12; research favors_v2 DESIGN.md 3 F, D35): the bands' side of Raider trouble
    /// (ScFavorRaiders). A crew holed up for a favor is a raider band like any - its records saved (the dead stay
    /// dead), its bodies session-only, made when a player comes within BandSpawnRange and gone when none is within
    /// BandDespawnRange and nobody sees them; RV1's raider voices (ScTaunts: any raider body) - with these
    /// differences, each a hook in ScBands.cs:
    ///   - its place is the building's center (VirtualPos: HeldPos), never a walk (GoOnline, Replan: nothing to
    ///     start again);
    ///   - its bodies come at the building's indoor spots (Place: E2's spot finder, ScEnclavePeople.SpotsIn - under a
    ///     roof first, then the best rank), once the whole footprint's chunks are settled (HeldSettled), and hold them
    ///     (SteerHeld: the Guard order at each one's spot again every ResteerSeconds, unless they fight);
    ///   - no trip clock ends it, BandMax does not count it (Daily); sc band here / advance refuse it;
    ///   - its words say holed up in a building, not heading for one (SeenKey, LedgerKey, MarkerKey, GoneKey,
    ///     LedgerGoneKey);
    ///   - destroyed, it completes the favor (ScFavorRaiders.OnDestroyed); ended any other way it withdraws it
    ///     (OnBandEnded); a crew no favor holds any more ends (ScFavorRaiders.Orphaned, at its tick).
    /// The bands' rules that keep a base safe hold as for any band: no body comes during a base attack near the player,
    /// an outpost fight, an enclave's siege or a blood moon (FightNear), none pops in within BandNoPopRange in a
    /// player's view, and a band never sets out for a home (this one never sets out at all; its building is at least
    /// BandDespawnRange from the home: ScFavorRaiders.PickBuilding).
    /// </summary>
    public static partial class ScBands
    {
        /// <summary>Each crew's spots this session (by band id), found once its building's chunks were there.</summary>
        private sealed class HeldSpots
        {
            public Vector3i Key;
            public readonly List<Vector3> Pos = new List<Vector3>();
            public readonly List<float> Yaw = new List<float>();
            /// <summary>None found yet: look again after this (real time).</summary>
            public float RetryAt;
        }

        private static readonly Dictionary<int, HeldSpots> heldSpots = new Dictionary<int, HeldSpots>();
        private const float HeldSpotRetrySeconds = 10f;

        /// <summary>How many crews are holed up for a favor (BandMax counts the others).</summary>
        internal static int HeldCount()
        {
            int n = 0;
            foreach (Band b in ScRegistry.Bands) if (b.Holed) n++;
            return n;
        }

        /// <summary>Any band whose end (or hideout) is this building, but 'except'.</summary>
        internal static Band BandAt(Vector3i key, Band except = null)
        {
            foreach (Band b in ScRegistry.Bands) if (b != except && b.To == key) return b;
            return null;
        }

        /// <summary>VirtualPos for a crew holed up: the building's center on the heightmap; never arrived, never
        /// moving.</summary>
        private static Vector3 HeldPos(Band b, out Vector3 dir, out bool arrived)
        {
            dir = Vector3.forward;
            arrived = false;
            return OnHeightmap(V(b.At));
        }

        /// <summary>The crew's building, its chunks settled - its corners and center
        /// (ScEnclavePeople.BoxSettled).</summary>
        private static bool HeldSettled(World w, Band b)
        {
            PrefabInstance pi = ScSecurity.PoiByKey(b.To);
            if (pi == null) return ScRunners.Settled(w, V(b.At));
            return ScEnclavePeople.BoxSettled(w, pi.boundingBoxPosition, pi.boundingBoxSize);
        }

        /// <summary>
        /// Where the k-th of n comes (SpawnNext): a crew holed up for a favor at its building's k-th spot (HeldSpot);
        /// any band (and a crew whose building has no spot) in file behind 'at' facing dir, or round its camp (Slot,
        /// GroundNear).
        /// </summary>
        private static bool Place(World w, Band b, int k, int n, Vector3 at, Vector3 dir, bool camp, out Vector3 spot, out float yaw)
        {
            if (b.Holed && HeldSpot(w, b, k, out spot, out yaw)) return true;
            yaw = 0f;
            if (!GroundNear(w, Slot(k, n, at, dir, camp), out spot)) return false;
            yaw = camp ? Yaw(at - spot) : Yaw(dir);
            return true;
        }

        /// <summary>
        /// The k-th person's spot in the crew's building (k: their place in PeopleOf; more people than spots share them
        /// in turn): E2's spot finder over the footprint (its sleeper spawn points, then a ground-floor scan), under a
        /// roof first, then the best rank, equals in the band's own order. False with none (the building not there, or
        /// nowhere to stand).
        /// </summary>
        private static bool HeldSpot(World w, Band b, int k, out Vector3 spot, out float yaw)
        {
            spot = Vector3.zero;
            yaw = 0f;
            HeldSpots hs;
            if (!heldSpots.TryGetValue(b.Id, out hs) || hs.Key != b.To || (hs.Pos.Count == 0 && Time.unscaledTime >= hs.RetryAt))
            {
                hs = FindHeldSpots(w, b);
                heldSpots[b.Id] = hs;
            }
            if (hs.Pos.Count == 0) return false;
            int i = Math.Max(0, k) % hs.Pos.Count;
            spot = hs.Pos[i];
            yaw = hs.Yaw[i];
            return true;
        }

        private static HeldSpots FindHeldSpots(World w, Band b)
        {
            var hs = new HeldSpots { Key = b.To, RetryAt = Time.unscaledTime + HeldSpotRetrySeconds };
            PrefabInstance pi = ScSecurity.PoiByKey(b.To);
            if (w == null || pi == null) return hs;
            Vector3i poi = pi.boundingBoxPosition, size = pi.boundingBoxSize;
            var center = new Vector3(poi.x + size.x * 0.5f, poi.y, poi.z + size.z * 0.5f);
            int fromSleepers;
            List<ScEnclavePeople.Spot> list;
            try { list = ScEnclavePeople.SpotsIn(w, pi, poi, size, center, Math.Max(6, b.Size * 2), out fromSleepers); }
            catch (Exception ex)
            {
                ScLog.Once("bands-heldspots-" + b.Id, ex);
                return hs;
            }
            // under a roof first, then the best rank; equals in the band's own order (its seed), so a reload puts them
            // back
            var keyed = new List<KeyValuePair<int, ScEnclavePeople.Spot>>();
            foreach (ScEnclavePeople.Spot s in list)
            {
                int tie = (s.Pos.x * 73856093 ^ s.Pos.y * 19349663 ^ s.Pos.z * 83492791 ^ b.Seed) & 0xFFFF;
                keyed.Add(new KeyValuePair<int, ScEnclavePeople.Spot>(((s.Roofed ? 0 : 10) + s.Rank) * 0x10000 + tie, s));
            }
            keyed.Sort((x, y) => x.Key.CompareTo(y.Key));
            for (int i = 0; i < keyed.Count && hs.Pos.Count < Math.Max(1, b.Size); i++)
            {
                Vector3i p = keyed[i].Value.Pos;
                hs.Pos.Add(new Vector3(p.x + 0.5f, p.y, p.z + 0.5f));
                hs.Yaw.Add(keyed[i].Value.Yaw);
            }
            ScLog.Verbose("band " + b.Id + " (holed up at " + b.ToName + "): " + hs.Pos.Count + " spot(s) of " + list.Count + " found, " + fromSleepers + " of them sleeper spawn points");
            return hs;
        }

        /// <summary>
        /// Steer for a crew holed up for a favor (TickOnline): each body holds its spot - the Guard order there again
        /// every ResteerSeconds, unless one of them fights (the fight takes them where it goes; their spots again once
        /// it is over).
        /// </summary>
        private static bool SteerHeld(World w, Band b, List<KeyValuePair<BandPerson, EntityAlive>> live, float t)
        {
            if (b.SteeredAt >= 0f && t - b.SteeredAt < ResteerSeconds) return false;
            b.SteeredAt = t;
            if (Fighting(live)) return false;
            List<BandPerson> people = PeopleOf(b);
            foreach (var kv in live)
            {
                int k = people.IndexOf(kv.Key);
                Vector3 spot;
                float yaw;
                if (k < 0 || !HeldSpot(w, b, k, out spot, out yaw)) continue;     // no spot: where Dress put them
                ScEnclavePeople.GuardAt(kv.Value, spot, spot + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 4f);
            }
            return false;
        }

        // the words: a crew holed up is met at its building, not on the road
        private static string SeenKey(Band b) { return b.Holed ? "scBandSeenRaidersHeld" : b.IsRaiders ? "scBandSeenRaiders" : "scBandSeenDrifters"; }
        private static string LedgerKey(Band b) { return b.Holed ? "scBandLedgerRaidersHeld" : b.IsRaiders ? "scBandLedgerRaiders" : "scBandLedgerDrifters"; }
        private static string MarkerKey(Band b) { return b.Holed ? "scBandMarkerRaidersHeld" : b.IsRaiders ? "scBandMarkerRaiders" : "scBandMarkerDrifters"; }
        private static string GoneKey(Band b) { return b.Holed ? "scBandGoneHeld" : "scBandGone"; }
        private static string LedgerGoneKey(Band b) { return b.Holed ? "scBandLedgerGoneHeld" : "scBandLedgerGone"; }

        /// <summary>sc band here / advance: a crew holed up for a favor travels nowhere.</summary>
        private static bool HeldRefused(Band b, List<string> into)
        {
            if (!b.Holed) return false;
            // AWAITING APPROVAL (round FV5): console reply
            into.Add("refused: band " + b.Id + " is holed up at " + b.ToName + " for a favor - it travels nowhere (sc favor <id|name> crew [kill|end])");
            return true;
        }

        /// <summary>
        /// ScFavorRaiders.TakeOn (server, the favor's community in scope): her crew, holed up at the building - size
        /// people (made when a player first comes near), known at once to her community (the marker: the host's own map
        /// here, remote players' through ScMarkers). The caller saves.
        /// </summary>
        internal static Band NewHeld(Prospect p, PrefabInstance pi, string name, int size, int cid)
        {
            World w = ScCommunity.World;
            Vector3i key = pi.boundingBoxPosition, sz = pi.boundingBoxSize;
            Vector3 c = OnHeightmap(new Vector3(key.x + sz.x * 0.5f, 0f, key.z + sz.z * 0.5f));
            int day = ScEncRequests.Now;
            var b = new Band
            {
                Id = ++ScRegistry.Community.NextBandId,
                Kind = Band.Raiders,
                Size = Math.Max(1, size),
                From = key,
                FromName = name ?? "",
                To = key,
                ToName = name ?? "",
                ToAt = B(c),
                At = B(c),
                Depart = w != null ? w.worldTime : 0UL,
                Via = B(c),
                HasVia = false,
                StartDay = day,
                Seed = SeedFor(w, day, "favor:" + cid + ":" + p.Id + ":" + key),
                Holed = true,
                FavorCid = cid,
                FavorPid = p.Id
            };
            ScRegistry.Bands.Add(b);
            heldSpots.Remove(b.Id);
            using (ScRegistry.Use(cid))
            {
                b.Known = true;
                b.KnownDay = ScCommunity.Today;
            }
            AddMarker(b, ScMarkers.HostOwner());
            ScLog.Out("band " + b.Id + " (raiders, " + b.Size + " people) holed up at " + b.ToName + " " + key + " for " + p.Name + "'s favor (community " + cid
                      + ", round FV5) - known to her community, its people made when a player comes within " + ScConfig.BandSpawnRange + " m");
            return b;
        }

        /// <summary>ScFavorRaiders: a crew whose favor is withdrawn or gone ends (End: its bodies and records
        /// go).</summary>
        internal static void EndHeld(Band b, string cause)
        {
            if (b == null || !ScRegistry.Bands.Contains(b)) return;
            heldSpots.Remove(b.Id);
            End(b, cause);
        }

        /// <summary>
        /// sc favor &lt;id|name&gt; crew kill: every living one of them dies (sc band kill all) - the last destroys the
        /// crew, which completes the favor; a crew none of whose people were made yet (nobody went near) is destroyed
        /// at once.
        /// </summary>
        internal static string ConsoleDestroy(Band b)
        {
            if (Living(b).Count > 0) return Kill(b, "all");
            b.PeopleMade = true;
            ScLog.Out("band " + b.Id + " (raiders, " + DisplayName(b) + "): destroyed by the console with none of its people alive (" + PeopleOf(b).Count + " of " + b.Size + " made)");
            Destroyed(b, null);
            return "band " + b.Id + " destroyed (none of its people were alive or made yet)";
        }

        /// <summary>The console's line for a crew holed up (sc favor ... crew).</summary>
        internal static string HeldLine(Band b)
        {
            int alive = 0, dead = 0, out_ = 0;
            foreach (BandPerson q in PeopleOf(b))
            {
                if (!q.Alive) { dead++; continue; }
                alive++;
                if (q.EntityId >= 0) out_++;
            }
            bool known;
            using (ScRegistry.Use(b.FavorCid)) known = b.Known;
            return "band " + b.Id + " (" + DisplayName(b) + ") holed up at " + b.ToName + " " + b.To + " (center " + b.At + "): " + b.Size + " people, "
                   + (b.PeopleMade ? "all made" : (alive + dead) + " made so far") + ", " + alive + " alive, " + dead + " dead, " + out_ + " in the world"
                   + (known ? ", marked for community " + b.FavorCid : "") + (Configured ? "" : " (Bands=false: no bodies)");
        }
    }
}
