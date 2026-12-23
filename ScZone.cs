using System;
using System.Collections.Generic;
using System.Reflection;

namespace SurvivorCommunity
{
    /// <summary>
    /// The home zone: the land claim the community lives in. When LandClaimUpgrade is loaded its zone
    /// (LcbuRegistry.Covers / GetZone) is used through reflection; otherwise the vanilla square of half-extent
    /// (LandClaimSize-1)/2 around the home block. The home block is the registry's: since round 32a it is set only
    /// when the player starts the community from a claim's radial (or moves it there), unless AutoHomeFirstClaim
    /// brings back the old adoption of the owner's first land claim that still exists.
    /// </summary>
    public static class ScZone
    {
        private static bool lcbuProbed;
        private static MethodInfo lcbuCovers;      // static bool Covers(Vector3i claim, int vanillaRadius, Vector3i target)
        private static MethodInfo lcbuGetZone;     // static LcbuZone GetZone(Vector3i claim)
        private static PropertyInfo lcbuBoundsProp; // LcbuZone.Bounds -> LcbuRect (a public readonly FIELD in LandClaimUpgrade; the
        private static FieldInfo lcbuBoundsField;   //   property form is probed too in case that ever changes)
        private static FieldInfo rxMin, rxMax, rzMin, rzMax;
        private static FieldInfo lcbuPiecesField;   // LcbuZone.Pieces (LcbuRect[]): the rectangles an upgraded claim is made of

        public static bool LcbuAvailable
        {
            get { Probe(); return lcbuCovers != null; }
        }

        /// <summary>Per-world reset (the LCBU assembly does not change, but be safe about statics).</summary>
        public static void Reset()
        {
            // the probe is process-wide; the rectangle cache is per world. Round MP6 (part H): every community's
            rectState.Reset();
        }

        // ---- distance and random spots (round hz: residents roam the zone, ScHomeHold keeps it loaded) ----

        /// <summary>Round MP6 (part H): a community's zone rectangles as last read (CachedRects) - one cache per community.</summary>
        private sealed class RectState
        {
            public readonly List<int[]> Cache = new List<int[]>();
            public float At = -100f;
        }
        private static readonly ScHomeState<RectState> rectState = new ScHomeState<RectState>();
        // round MP6 (part H): the old statics, now the row of the community in scope
        private static List<int[]> rectCache { get { return rectState.Current.Cache; } }
        private static float rectCacheAt { get { return rectState.Current.At; } set { rectState.Current.At = value; } }
        private const float RectCacheSeconds = 2f;

        /// <summary>The zone's rectangles (Rects), read again at most every RectCacheSeconds: AI scoring asks five times a second per resident.</summary>
        private static List<int[]> CachedRects()
        {
            float now = UnityEngine.Time.unscaledTime;
            if (rectCache.Count == 0 || now - rectCacheAt > RectCacheSeconds)
            {
                Rects(rectCache);
                rectCacheAt = now;
            }
            return rectCache;
        }

        /// <summary>Horizontal metres from the position to the nearest part of the home zone: 0 inside it, float.MaxValue with no home.</summary>
        public static float DistanceOutside(UnityEngine.Vector3 p)
        {
            if (!HasHome) return float.MaxValue;
            List<int[]> rs = CachedRects();
            float best = float.MaxValue;
            for (int i = 0; i < rs.Count; i++)
            {
                int[] r = rs[i];
                // inclusive block bounds: block xMax covers world x up to xMax + 1
                float dx = Math.Max(Math.Max(r[0] - p.x, p.x - (r[1] + 1)), 0f);
                float dz = Math.Max(Math.Max(r[2] - p.z, p.z - (r[3] + 1)), 0f);
                float d = (float)Math.Sqrt(dx * dx + dz * dz);
                if (d < best) best = d;
            }
            return best;
        }

        /// <summary>A random point in the zone (y 0), each rectangle weighted by its area. False with no home.</summary>
        public static bool RandomPoint(out UnityEngine.Vector3 p)
        {
            p = UnityEngine.Vector3.zero;
            if (!HasHome) return false;
            List<int[]> rs = CachedRects();
            if (rs.Count == 0) return false;
            long total = 0;
            for (int i = 0; i < rs.Count; i++) total += (long)(rs[i][1] - rs[i][0] + 1) * (rs[i][3] - rs[i][2] + 1);
            if (total <= 0) return false;
            long pick = (long)(UnityEngine.Random.value * total);
            int[] r = rs[rs.Count - 1];
            for (int i = 0; i < rs.Count; i++)
            {
                long a = (long)(rs[i][1] - rs[i][0] + 1) * (rs[i][3] - rs[i][2] + 1);
                if (pick < a) { r = rs[i]; break; }
                pick -= a;
            }
            p = new UnityEngine.Vector3(UnityEngine.Random.Range(r[0], r[1] + 1) + 0.5f, 0f, UnityEngine.Random.Range(r[2], r[3] + 1) + 0.5f);
            return true;
        }

        private static void Probe()
        {
            if (lcbuProbed) return;
            lcbuProbed = true;
            try
            {
                Type reg = null;
                foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (!a.GetName().Name.Equals("LandClaimUpgrade", StringComparison.OrdinalIgnoreCase)) continue;
                    reg = a.GetType("LandClaimUpgrade.LcbuRegistry", false);
                    break;
                }
                if (reg == null) { ScLog.Out("LandClaimUpgrade not loaded - home zone = vanilla land claim square"); return; }
                lcbuCovers = reg.GetMethod("Covers", BindingFlags.Public | BindingFlags.Static, null,
                    new[] { typeof(Vector3i), typeof(int), typeof(Vector3i) }, null);
                lcbuGetZone = reg.GetMethod("GetZone", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Vector3i) }, null);
                if (lcbuGetZone != null)
                {
                    Type zoneType = lcbuGetZone.ReturnType;
                    lcbuBoundsField = zoneType.GetField("Bounds", BindingFlags.Public | BindingFlags.Instance);
                    lcbuBoundsProp = lcbuBoundsField == null ? zoneType.GetProperty("Bounds", BindingFlags.Public | BindingFlags.Instance) : null;
                    lcbuPiecesField = zoneType.GetField("Pieces", BindingFlags.Public | BindingFlags.Instance);
                    Type rect = lcbuBoundsField != null ? lcbuBoundsField.FieldType : (lcbuBoundsProp != null ? lcbuBoundsProp.PropertyType : null);
                    if (rect != null)
                    {
                        rxMin = rect.GetField("xMin"); rxMax = rect.GetField("xMax");
                        rzMin = rect.GetField("zMin"); rzMax = rect.GetField("zMax");
                    }
                }
                if (lcbuCovers == null) ScLog.Warn("LandClaimUpgrade is loaded but LcbuRegistry.Covers was not found - falling back to the vanilla square");
                else ScLog.Out("LandClaimUpgrade detected - home zone follows the upgraded claim" + (rxMin == null ? " (bounds unreadable: POI favours may not exclude the base)" : ""));
            }
            catch (Exception e)
            {
                ScLog.Err("LandClaimUpgrade probe failed: " + e.Message);
                lcbuCovers = null;
            }
        }

        public static int VanillaRadius
        {
            get
            {
                try { return Math.Max(1, (GameStats.GetInt(EnumGameStats.LandClaimSize) - 1) / 2); }
                catch (Exception) { return 20; }
            }
        }

        /// <summary>
        /// True when the community has a home whose land claim still stands. Round 32a: the home is opt-in - it is started
        /// only from a land claim's radial ("Start a community here", SetHome) or by `sc home set`, so this no longer adopts a
        /// claim by itself and a save without a home stays without one. AutoHomeFirstClaim true brings back the old adoption:
        /// the owner's first live claim that is not an outpost's, also when the home's own claim is gone. A home the save
        /// already has is never dropped: with its claim gone this answers false and the record keeps it (NeedHomeKey tells
        /// the player to pick Set as community home on another claim).
        /// </summary>
        public static bool EnsureHome(EntityPlayer owner)
        {
            try
            {
                Community c = ScRegistry.Community;
                var pp = GameManager.Instance != null ? GameManager.Instance.persistentPlayers : null;
                if (pp == null) return c.HasHome;
                if (c.HasHome && pp.m_lpBlockMap != null && pp.m_lpBlockMap.ContainsKey(c.Home)) return true;
                ScConfig.EnsureParsed();
                if (!ScConfig.AutoHomeFirstClaim) return false;     // opt-in: no claim becomes the home by itself
                // round MP7 (core), the user's decision 3: a player's own relations (PerPlayer/PerParty) become a community only by
                // Start a community here - never by this adoption
                if (ScRegistry.Current.Personal) return false;
                // round db1 (review): m5 - a disbanded community 0 starts again only by a player's choice (a radial's Start, sc home set),
                // never by this adoption of whatever claim of theirs comes first
                if (ScRegistry.CurrentId == ScPlayers.SharedCommunity && ScRegistry.WorldState.ZeroNoAutoHome) return false;
                Vector3i lp;
                if (!FirstOwnClaim(owner, out lp)) return false;
                // round MP6 (fix G-m2): never another community's home or outpost ground (home.set's own refusal)
                if (ScGates.OtherCommunityInClaim(lp, ScRegistry.CurrentId) >= 0) return false;
                bool started = !c.HasHome;
                if (started && ScClaimPower.WhyNotPowered(lp) != null) return false;       // round LC3: this adoption starts a community too
                c.Home = lp;
                c.HasHome = true;
                if (started) NoteFounded(c);
                // round MP7 (core), the user's decision 11: the owner is written only when the community starts, and only when it has
                // none - re-adopting a claim for a home whose claim is gone never changes it
                if (started && string.IsNullOrEmpty(c.OwnerId) && string.IsNullOrEmpty(c.Owner))
                {
                    c.Owner = owner.PlayerDisplayName ?? "";
                    c.OwnerId = ScPlayers.IdOf(owner);              // round MP0
                }
                if (started) ScMembership.LockMode();           // round MP7 (core): the first home start fixes the mode into the save
                ScLog.Out("community home set to the land claim at " + lp + " (AutoHomeFirstClaim)");
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("zone-ensurehome", e);
                return ScRegistry.Community.HasHome;
            }
        }

        /// <summary>
        /// Round MP2 (review members MINOR 3): EnsureHome's answer without its adoption - the community has a home whose land
        /// claim still stands. Never changes anything.
        /// </summary>
        public static bool HomeStands()
        {
            try
            {
                Community c = ScRegistry.Community;
                var pp = GameManager.Instance != null ? GameManager.Instance.persistentPlayers : null;
                if (pp == null) return c.HasHome;
                return c.HasHome && pp.m_lpBlockMap != null && pp.m_lpBlockMap.ContainsKey(c.Home);
            }
            catch (Exception e)
            {
                ScLog.Once("zone-homestands", e);
                return ScRegistry.Community.HasHome;
            }
        }

        /// <summary>
        /// Round MP2 (review members MINOR 3): EnsureHome for the host's own player (single player and the host: unchanged, the
        /// AutoHomeFirstClaim adoption included), HomeStands for a remote one - a talk, a favour or a join never adopts a
        /// client's claim as the home and makes them the owner (home.set, an Owner op, is the way: the radial's entries).
        /// </summary>
        public static bool EnsureHomeFor(EntityPlayer player)
        {
            return player is EntityPlayerLocal ? EnsureHome(player) : HomeStands();
        }

        /// <summary>The owner's first land claim that still stands and is not an outpost's (EnsureHome's old pick; `sc home set`'s fallback).</summary>
        public static bool FirstOwnClaim(EntityPlayer owner, out Vector3i claim)
        {
            claim = Vector3i.zero;
            var pp = GameManager.Instance != null ? GameManager.Instance.persistentPlayers : null;
            if (pp == null || owner == null) return false;
            PersistentPlayerData ppd = pp.GetPlayerDataFromEntityID(owner.entityId);
            if (ppd == null || ppd.LPBlocks == null) return false;
            for (int i = 0; i < ppd.LPBlocks.Count; i++)
            {
                Vector3i lp = ppd.LPBlocks[i];
                if (pp.m_lpBlockMap != null && !pp.m_lpBlockMap.ContainsKey(lp)) continue;
                if (ScOutposts.IsOutpostClaim(lp)) continue;       // an outpost is never the home
                claim = lp;
                return true;
            }
            return false;
        }

        /// <summary>The owner's live land claim (not an outpost's) whose zone holds the position: `sc home set` on the spot.</summary>
        public static bool OwnClaimAt(EntityPlayer owner, Vector3i pos, out Vector3i claim)
        {
            claim = Vector3i.zero;
            var pp = GameManager.Instance != null ? GameManager.Instance.persistentPlayers : null;
            if (pp == null || owner == null) return false;
            PersistentPlayerData ppd = pp.GetPlayerDataFromEntityID(owner.entityId);
            if (ppd == null || ppd.LPBlocks == null) return false;
            var rects = new List<int[]>();
            for (int i = 0; i < ppd.LPBlocks.Count; i++)
            {
                Vector3i lp = ppd.LPBlocks[i];
                if (pp.m_lpBlockMap != null && !pp.m_lpBlockMap.ContainsKey(lp)) continue;
                if (ScOutposts.IsOutpostClaim(lp)) continue;
                rects.Clear();
                ClaimRects(lp, rects);
                foreach (int[] r in rects)
                {
                    if (pos.x < r[0] || pos.x > r[1] || pos.z < r[2] || pos.z > r[3]) continue;
                    claim = lp;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Why there is no usable home, as a Localization key, for the callers of EnsureHome that refuse: no home yet
        /// ("scNeedHome": start a community from a claim's radial), or a home whose land claim is gone ("scOpHomeGone": pick
        /// Set as community home on another claim).
        /// </summary>
        public static string NeedHomeKey()
        {
            return HasHome ? "scOpHomeGone" : "scNeedHome";
        }

        /// <summary>
        /// Makes a specific claim the home (the land claim radial's "starthome" / "sethome", `sc home set`). Round MP7 (core), the
        /// user's decision 11: owner becomes the community's owner only when this starts it (no home before) and it has none yet - a
        /// founder's own relations and a community "sc community new" made already have theirs; moving the home never changes the
        /// owner, in every mode. A start fixes the community mode into the save (ScMembership.LockMode). The caller saves.
        /// </summary>
        public static void SetHome(Vector3i claim, EntityPlayer owner)
        {
            Community c = ScRegistry.Community;
            bool started = !c.HasHome;
            c.Home = claim;
            c.HasHome = true;
            if (started) NoteFounded(c);                        // round LC3
            if (owner != null && started && string.IsNullOrEmpty(c.OwnerId) && string.IsNullOrEmpty(c.Owner))
            {
                c.Owner = owner.PlayerDisplayName ?? "";
                string id = ScPlayers.IdOf(owner);              // round MP0: who the community belongs to
                if (id.Length > 0) c.OwnerId = id;
            }
            if (started) ScMembership.LockMode();
            // round db1 (review): m5 - a player started community 0 again: AutoHomeFirstClaim may adopt for it once more
            if (started && ScRegistry.CurrentId == ScPlayers.SharedCommunity) ScRegistry.WorldState.ZeroNoAutoHome = false;
            // round IN1: a community started (every way a first home is set: "Start a community here", home.set, sc home set, the
            // adoption) - its players get Influence's starting grant once; a founder's personal balance is already their entry here
            if (started) ScInfluence.OnFounded(ScRegistry.Current);
        }

        /// <summary>Round LC3: when a community starts (GRANITE's first call waits from it: ScMilIntro).</summary>
        private static void NoteFounded(Community c)
        {
            World w = ScCommunity.World;
            c.FoundedAt = w != null ? Math.Max(1UL, w.worldTime) : 0UL;
        }

        public static bool HasHome { get { return ScRegistry.Community.HasHome; } }
        public static Vector3i Home { get { return ScRegistry.Community.Home; } }

        /// <summary>Is the block position inside the home zone?</summary>
        public static bool Contains(Vector3i p)
        {
            return ContainsIn(ScRegistry.Community, p);     // round MP6 (part H): the community in scope, as before
        }

        /// <summary>
        /// Round MP6 (part H): the community whose home zone holds the block position (its id), or -1 when none does - for code
        /// that has a position and no community (a block placed or removed, a sound heard, a door). Lowest id first should two
        /// zones overlap. Never reads ScRegistry.Current. With one community: 0 exactly where Contains is true, else -1.
        /// </summary>
        public static int CommunityAt(Vector3i p)
        {
            IReadOnlyList<CommunityState> all = ScCommunities.All;
            for (int i = 0; i < all.Count; i++)
                if (ContainsIn(all[i].Community, p)) return all[i].Id;
            return -1;
        }

        /// <summary>Round MP6 (part H): CommunityAt for a world position.</summary>
        public static int CommunityAt(UnityEngine.Vector3 world)
        {
            return CommunityAt(World.worldToBlockPos(world));
        }

        /// <summary>Round MP6 (part H): is the block position inside community cid's home zone? False for a community that does not exist.</summary>
        public static bool ContainsFor(int cid, Vector3i p)
        {
            CommunityState cs = ScCommunities.ById(cid);
            return cs != null && ContainsIn(cs.Community, p);
        }

        /// <summary>Round MP6 (part H): Contains for a given community's record (the body Contains always had).</summary>
        private static bool ContainsIn(Community c, Vector3i p)
        {
            if (c == null || !c.HasHome) return false;
            try
            {
                Probe();
                if (lcbuCovers != null)
                {
                    object r = lcbuCovers.Invoke(null, new object[] { c.Home, VanillaRadius, p });
                    if (r is bool) return (bool)r;
                }
            }
            catch (Exception e)
            {
                ScLog.Once("zone-covers", e);
                lcbuCovers = null;
            }
            int vr = VanillaRadius;
            return Math.Abs(p.x - c.Home.x) <= vr && Math.Abs(p.z - c.Home.z) <= vr;
        }

        public static bool Contains(UnityEngine.Vector3 world)
        {
            return Contains(World.worldToBlockPos(world));
        }

        /// <summary>Inclusive XZ bounds of the zone.</summary>
        public static void Bounds(out int xMin, out int xMax, out int zMin, out int zMax)
        {
            Community c = ScRegistry.Community;
            int vr = VanillaRadius;
            xMin = c.Home.x - vr; xMax = c.Home.x + vr; zMin = c.Home.z - vr; zMax = c.Home.z + vr;
            if (!c.HasHome) return;
            try
            {
                Probe();
                if (lcbuGetZone != null && (lcbuBoundsField != null || lcbuBoundsProp != null) && rxMin != null)
                {
                    object zone = lcbuGetZone.Invoke(null, new object[] { c.Home });
                    if (zone != null)
                    {
                        object rect = lcbuBoundsField != null ? lcbuBoundsField.GetValue(zone) : lcbuBoundsProp.GetValue(zone, null);
                        if (rect != null)
                        {
                            xMin = (int)rxMin.GetValue(rect); xMax = (int)rxMax.GetValue(rect);
                            zMin = (int)rzMin.GetValue(rect); zMax = (int)rzMax.GetValue(rect);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                ScLog.Once("zone-bounds", e);
            }
        }

        /// <summary>
        /// The zone as inclusive rectangles {xMin, xMax, zMin, zMax}: an upgraded claim's pieces (a plus, an L or
        /// a T is several), else one rectangle, the Bounds. One reflection call per use - callers test many
        /// chunks against the result.
        /// </summary>
        public static void Rects(List<int[]> into)
        {
            into.Clear();
            if (!HasHome) return;
            try
            {
                Probe();
                if (lcbuGetZone != null && lcbuPiecesField != null && rxMin != null && rxMax != null && rzMin != null && rzMax != null)
                {
                    object zone = lcbuGetZone.Invoke(null, new object[] { Home });
                    Array pieces = zone != null ? lcbuPiecesField.GetValue(zone) as Array : null;
                    if (pieces != null && pieces.Length > 0)
                    {
                        foreach (object r in pieces)
                            into.Add(new[] { (int)rxMin.GetValue(r), (int)rxMax.GetValue(r), (int)rzMin.GetValue(r), (int)rzMax.GetValue(r) });
                        return;
                    }
                }
            }
            catch (Exception e)
            {
                ScLog.Once("zone-rects", e);
                into.Clear();
            }
            int xMin, xMax, zMin, zMax;
            Bounds(out xMin, out xMax, out zMin, out zMax);
            into.Add(new[] { xMin, xMax, zMin, zMax });
        }

        /// <summary>
        /// Any claim's rectangles {xMin, xMax, zMin, zMax}, ADDED to the list (Rects is the home's): its LandClaimUpgrade
        /// pieces when LCBU is loaded (a claim it stores nothing for comes back as the vanilla square), else the vanilla
        /// square round the block. The enclave late seed keeps its distance from every player's claims with it.
        /// </summary>
        public static void ClaimRects(Vector3i claim, List<int[]> into)
        {
            try
            {
                Probe();
                if (lcbuGetZone != null && lcbuPiecesField != null && rxMin != null && rxMax != null && rzMin != null && rzMax != null)
                {
                    object zone = lcbuGetZone.Invoke(null, new object[] { claim });
                    Array pieces = zone != null ? lcbuPiecesField.GetValue(zone) as Array : null;
                    if (pieces != null && pieces.Length > 0)
                    {
                        foreach (object r in pieces)
                            into.Add(new[] { (int)rxMin.GetValue(r), (int)rxMax.GetValue(r), (int)rzMin.GetValue(r), (int)rzMax.GetValue(r) });
                        return;
                    }
                }
            }
            catch (Exception e)
            {
                ScLog.Once("zone-claimrects", e);
            }
            int vr = VanillaRadius;
            into.Add(new[] { claim.x - vr, claim.x + vr, claim.z - vr, claim.z + vr });
        }

        /// <summary>Is the chunk holding this block position loaded?</summary>
        public static bool IsLoaded(Vector3i p)
        {
            World w = GameManager.Instance != null ? GameManager.Instance.World : null;
            return w != null && w.GetChunkSync(World.toChunkXZ(p.x), World.toChunkXZ(p.z)) != null;
        }

        public static bool HomeLoaded { get { return HasHome && IsLoaded(Home); } }
    }
}
