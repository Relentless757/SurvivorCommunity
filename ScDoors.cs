using System;
using System.Collections.Generic;
using System.Reflection;
using GamePath;
using HarmonyLib;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Doors for community members.
    ///
    /// SCore's own NPC door opener (SCoreUtils.CheckForClosedDoor) works on 3.x doors since SCore 3.2.36 (it goes
    /// through TEFeatureDoor now; up to 3.2.7 it was a silent no-op), but it still only runs from SCore's move tasks
    /// after a 0.2 s block, never from Guard, IdleSDX or our own WanderHomeSC / TravelSC; it cannot open a double door
    /// or gate from the child leaf, refuses every locked door, and shuts the door after a blind 2 s. It also serves
    /// every npc-tagged NPC, so raiders now open unlocked doors too (the user's call, 2026-10-01: allowed). Meanwhile
    /// the A* planner routes paths through closed doors anyway, so without this members walk into shut doors and
    /// stand there until a watchdog teleports them.
    ///
    /// Vanilla 3.2 has a working opener in the move helper: EntityMoveHelper.CheckForDoorAndOpen, run from the move
    /// helper's obstacle check (every 4th move tick, while roughly facing the move target) when moveHelper.CanOpenDoors
    /// is set. Only EntityBandit sets it. Members get the flag (ScCommunity.ApplyAiPackage), which covers every task
    /// that walks a path. For community NPCs of either SCore class - members, and the stand-ins that are them
    /// (UsesOurOpener) - the prefix below replaces the vanilla body to:
    ///   (a) resolve a multi-block child leaf (double doors, gates) to its parent - vanilla looks up the tile entity on
    ///       the child cell and finds none;
    ///   (b) look ahead along the path (every node within LookAhead metres), so a running NPC does not meet a
    ///       still-swinging leaf;
    ///   (c) let members through the community owner's own LOCKED doors (MembersOpenOwnerLockedDoors) - a locked door
    ///       without that owner's permission (a POI's, another player's) stays shut, as in vanilla and SCore;
    ///   (d) drawbridges and hatches too, unless MembersOpenHatches is false (the user's call, 2026-10-01: a base
    ///       whose only way out is a hatch or a bridge must not trap its people; (e) raises the bridge again);
    ///   (e) remember the door and shut it behind them, as SCore meant to - vanilla never closes.
    /// A door 0-XNPCCore's follow (Voice Control) opens for one of them is remembered and shut the same way
    /// (Patch_VoiceFollowDoor). Host only: the move helper exists on the server.
    /// Round MP6 (part H): the owner in (c) is each community's own (its anchor's), and a member opens by her own community's
    /// owner; the doors opened are the world's, shut once a second whichever community ticks.
    /// </summary>
    public static class ScDoors
    {
        private const float CloseDelay = 2f;        // real seconds after opening before it may shut (SCore used 2 s)
        private const float ClearDistance = 2f;     // XZ metres the opener must be from the door
        private const float MaxHold = 15f;          // after this, standing near the door no longer keeps it open (a post beside a door)
        private const float LookAhead = 4.5f;       // XZ metres of path ahead in which doors are opened
        private const float Margin = 0.75f;         // anyone this close to the door's cells keeps it open

        private struct Opened
        {
            public int By;
            public float Since;
        }

        private static readonly Dictionary<Vector3i, Opened> opened = new Dictionary<Vector3i, Opened>();   // keyed by the door's parent block
        private static readonly List<Vector3i> done = new List<Vector3i>();
        private static readonly List<Entity> near = new List<Entity>();
        /// <summary>Round MP6 (part H): a community's door owner - one per community (ScHomeState).</summary>
        private sealed class OwnerState
        {
            public PlatformUserIdentifierAbs Owner;
        }
        private static readonly ScHomeState<OwnerState> owners = new ScHomeState<OwnerState>();
        /// <summary>
        /// The community owner (the host player), refreshed once a second by Tick. Round MP6 (part H): the community in scope's (each
        /// community's anchor's); a member opens by her own community's (LockedForMembers).
        /// </summary>
        private static PlatformUserIdentifierAbs ownerId { get { return owners.Current.Owner; } set { owners.Current.Owner = value; } }
        /// <summary>Round MP6 (part H): the frame Tick last shut doors (once a frame: the doors are the world's, whichever community opened one).</summary>
        private static int shutFrame = -1;

        public static void Reset()
        {
            opened.Clear();
            held.Clear();                        // round EV3
            nextWide.Clear();                    // round PT1
            owners.Reset();                      // round MP6 (part H): every community's owner
            shutFrame = -1;
        }

        /// <summary>
        /// Round MP6 (part H): the community whose owner's locks a member may open - the opener's own (her record's, or the member an
        /// outpost or rescue stand-in stands in for); anyone else, the community in scope. With one community always community 0.
        /// </summary>
        private static int OpenerCommunity(EntityAlive npc)
        {
            if (npc == null || ScCommunities.Count < 2) return ScRegistry.CurrentId;
            int cid = ScCommunities.CommunityOfMember(npc.entityId);
            if (cid < 0 && npc.Buffs != null && npc.Buffs.HasCustomVar(ScRadio.StandInCvar))
                cid = ScCommunities.CommunityOfMember((int)npc.Buffs.GetCustomVar(ScRadio.StandInCvar));
            // round PT2: the stranded soldier opens by the community he called (sc_soldier holds its id + 1), a favor's partner
            // by the favor's community (sc_partner, the same; the review's NIT-4)
            if (cid < 0 && npc.Buffs != null && npc.Buffs.GetCustomVar(ScMilIntro.SoldierCvar) > 0f)
            {
                int sc = Mathf.RoundToInt(npc.Buffs.GetCustomVar(ScMilIntro.SoldierCvar)) - 1;
                if (ScCommunities.ById(sc) != null) cid = sc;
            }
            if (cid < 0 && npc.Buffs != null && npc.Buffs.GetCustomVar(ScFavorPartner.PartnerCvar) > 0f)
            {
                int pc = Mathf.RoundToInt(npc.Buffs.GetCustomVar(ScFavorPartner.PartnerCvar)) - 1;
                if (ScCommunities.ById(pc) != null) cid = pc;
            }
            if (cid < 0 && ScEvents.IsGuest(npc)) cid = ScEvents.HostOf(npc);     // round EV3: a random event's guest, by the home they are in
            if (cid < 0 && ScMilPilot.IsPilotBody(npc) && ScCommunities.ById(ScMilPilot.CommunityOf(npc)) != null) cid = ScMilPilot.CommunityOf(npc);     // round MIL6b: a downed pilot, by the community that brings them home
            // round MIL6: a patrol's soldier walking with a player, by that player's community
            if (cid < 0 && ScMilitary.IsPatrolBody(npc))
            {
                EntityPlayer lead = ScPlayers.ByEntity(ScCommunity.HiredBy(npc));
                if (lead != null) cid = ScPlayers.CommunityOf(lead);
            }
            return cid >= 0 ? cid : ScRegistry.CurrentId;
        }

        /// <summary>Switches vanilla's NPC door opener on or off. The move helper only exists on the server (EntityAlive.Awake).</summary>
        public static void Enable(EntityAlive npc, bool on)
        {
            if (npc != null && npc.moveHelper != null && npc.moveHelper.CanOpenDoors != on) npc.moveHelper.CanOpenDoors = on;
        }

        /// <summary>The door occupying a cell: a Door-tagged composite block, child leaves resolved to the parent.</summary>
        public static bool FindDoor(World w, Vector3i pos, out TileEntityComposite te, out TEFeatureDoor door, out Vector3i at)
        {
            te = null;
            door = null;
            at = pos;
            if (w == null) return false;
            BlockValue bv = w.GetBlock(pos);
            Block b = bv.Block;
            if (b == null || !b.HasTag(BlockTags.Door) || !(b is BlockCompositeTileEntity)) return false;
            if (bv.ischild) at = new Vector3i(pos.x + bv.parentx, pos.y + bv.parenty, pos.z + bv.parentz);   // = Block.MultiBlockArray.GetParentPos
            te = w.GetTileEntity(at) as TileEntityComposite;
            return te != null && te.TryGetSelfOrFeature<TEFeatureDoor>(out door) && door != null;
        }

        /// <summary>A drawbridge or a hatch: base defences, opened only while MembersOpenHatches is true.</summary>
        private static bool Defence(World w, Vector3i at, TEFeatureDoor door)
        {
            if (door.isDrawBridge) return true;
            Block b = w.GetBlock(at).Block;
            string name = b != null ? b.GetBlockName() : null;
            return name != null && name.IndexOf("hatch", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Locked against members: locked, and (unless allowed) not a lock the community owner may open. Round MP6 (part H): the owner
        /// of community cid (the opener's: OpenerCommunity).
        /// </summary>
        private static bool LockedForMembers(TileEntityComposite te, int cid, bool savedOwner = false)
        {
            TEFeatureLockable lk;
            if (!te.TryGetSelfOrFeature<TEFeatureLockable>(out lk) || lk == null || !lk.IsLocked()) return false;
            PlatformUserIdentifierAbs owner = owners.For(cid).Owner;
            // round MP6 (fix H-m4): a community that has not ticked this session (none of its players online, its members loaded by
            // another community's player) has no anchor noted yet - its saved owner's locks then (never with one community).
            // Round PT1: ScWalls asks for the saved owner with one community too (its first scan can come before the first Tick)
            if (owner == null && (savedOwner || ScCommunities.Count > 1)) owner = SavedOwner(cid);
            return !(ScConfig.MembersOpenOwnerLockedDoors && owner != null && lk.IsUserAllowed(owner));
        }

        /// <summary>
        /// Round PT1 (ScWalls): may community cid's members open this door (TryOpenAt's rules)? False for a hatch or a drawbridge with
        /// MembersOpenHatches off, and for a lock whose rights the community owner does not hold (LockedForMembers). Main thread.
        /// </summary>
        internal static bool MembersCanOpen(World w, TileEntityComposite te, TEFeatureDoor door, Vector3i at, int cid)
        {
            if (w == null || te == null || door == null) return true;
            if (!ScConfig.MembersOpenHatches && Defence(w, at, door)) return false;
            return !LockedForMembers(te, cid, true);
        }

        /// <summary>Round EV3: a door as people use one - no hatch, no drawbridge - that community cid's people may open (MembersCanOpen). Main thread.</summary>
        internal static bool CommunityDoor(World w, TileEntityComposite te, TEFeatureDoor door, Vector3i at, int cid)
        {
            return w != null && te != null && door != null && !Defence(w, at, door) && !LockedForMembers(te, cid, true);
        }

        // ------------------------------------------------------------------ round EV3: a door somebody holds open ----

        private struct Held { public int By; public float Until; }
        private static readonly Dictionary<Vector3i, Held> held = new Dictionary<Vector3i, Held>();
        /// <summary>Whoever stands this near to a door that is held open may shut it: it stays shut while they are there.</summary>
        private const float HeldBy = 3f;

        /// <summary>
        /// Round EV3 (ScEvents.OpenGate): a door swings open and is held open for so long - what shuts it in the meantime (a member who went
        /// through a moment ago, 0-XNPCCore, the door's own clockwork) finds it open again, but not a player who stands by it. After that it is
        /// shut as any door one of ours opened, once nobody is in it. False: there is no such door. The caller asks whether it may be opened.
        /// </summary>
        internal static bool Hold(World w, Vector3i cell, float seconds, int by)
        {
            TileEntityComposite te;
            TEFeatureDoor door;
            Vector3i at;
            if (!FindDoor(w, cell, out te, out door, out at)) return false;
            held[at] = new Held { By = by, Until = Time.time + seconds };
            opened.Remove(at);
            if (!door.IsOpen()) door.SetOpen(true, true);
            return true;
        }

        private static void TickHeld(World w, float now)
        {
            if (held.Count == 0) return;
            foreach (KeyValuePair<Vector3i, Held> kv in new List<KeyValuePair<Vector3i, Held>>(held))
            {
                TileEntityComposite te;
                TEFeatureDoor door;
                Vector3i at;
                if (!FindDoor(w, kv.Key, out te, out door, out at)) { held.Remove(kv.Key); continue; }
                if (now >= kv.Value.Until)
                {
                    held.Remove(kv.Key);
                    if (door.IsOpen()) opened[at] = new Opened { By = kv.Value.By, Since = now };
                    continue;
                }
                if (door.IsOpen()) continue;
                var c = new Vector3(at.x + 0.5f, at.y, at.z + 0.5f);
                if (!ScPlayers.All.Exists(p => p != null && !p.IsDead() && ScRunners.XZ(p.position, c) < HeldBy && Mathf.Abs(p.position.y - c.y) < 3f)) door.SetOpen(true, true);
            }
        }

        /// <summary>Round MP6 (fix H-m4): community cid's saved owner (Community.OwnerId), or null.</summary>
        private static PlatformUserIdentifierAbs SavedOwner(int cid)
        {
            CommunityState cs = ScCommunities.ById(cid);
            string id = cs != null ? cs.Community.OwnerId : null;
            PlatformUserIdentifierAbs u;
            return !string.IsNullOrEmpty(id) && PlatformUserIdentifierAbs.TryFromCombinedString(id, out u) ? u : null;
        }

        private static PathEntity LivePath(EntityAlive npc)
        {
            PathNavigate nav = npc.getNavigator();
            PathEntity path = nav != null ? nav.getPath() : null;
            return path != null && path.HasPoints() && !path.isFinished() ? path : null;
        }

        /// <summary>Round PT1 (fix 2): the path's legs are sampled this often (meters) for the cells they cross.</summary>
        private const float SampleStep = 0.5f;
        /// <summary>Round PT1 (fix 2): the four cells beside the path are looked at this far along it (XZ meters), while she is blocked.</summary>
        private const float SideReach = 1.5f;
        /// <summary>Round PT1 (fix 2): the wide look (the legs and the side cells) at most this often per body (seconds).</summary>
        private const float WideSeconds = 0.25f;
        private static readonly Dictionary<int, float> nextWide = new Dictionary<int, float>();
        private static readonly List<Vector3i> pathCells = new List<Vector3i>(32);

        /// <summary>
        /// The CheckForDoorAndOpen body for the NPCs UsesOurOpener picks: opens the closed doors on the path within LookAhead meters.
        /// Round PT1 (fix 2): the path's points are not always in the door's cell - the path finder smooths its inner points, and
        /// PathPoint.GetBlockPos truncates (a negative coordinate lands one cell off) - so every quarter second also the cells
        /// her path's legs cross from where she stands, out to LookAhead (PathCells), and, while the move helper says she is
        /// blocked, the four cells beside them within SideReach: a door at the corner of a smoothed turn.
        /// </summary>
        public static void TryOpen(EntityAlive npc)
        {
            PathEntity path = LivePath(npc);
            if (path == null) return;
            int from = path.getCurrentPathIndex(), len = path.getCurrentPathLength();
            for (int i = from; i < len && i < from + 4; i++)
            {
                PathPoint pt = path.getPathPointFromIndex(i);
                if (pt == null) break;
                if (i > from && ScRunners.XZ(pt.projectedLocation, npc.position) > LookAhead) break;
                TryOpenAt(npc, pt.GetBlockPos());
            }
            float now = Time.time, due;
            if (nextWide.TryGetValue(npc.entityId, out due) && now < due) return;
            nextWide[npc.entityId] = now + WideSeconds;
            if (nextWide.Count > 256) nextWide.Clear();                  // bodies come and go: never a long list
            EntityMoveHelper mh = npc.moveHelper;
            bool blocked = mh != null && (mh.BlockedFlags != 0 || mh.BlockedTime > 0f);
            PathCells(npc, path, LookAhead, blocked ? SideReach : 0f, pathCells);
            for (int i = 0; i < pathCells.Count; i++) TryOpenAt(npc, pathCells[i]);
            pathCells.Clear();
        }

        /// <summary>
        /// Round PT1 (fix 2): the cells her path's legs cross - from where she stands through its points from the current one on,
        /// sampled every SampleStep, out to maxMeters (XZ) - each once; with sideReach above 0, also the four cells beside each
        /// sample within that many meters. A leg's sample takes the height of its nearer end (never one between two floors).
        /// </summary>
        internal static void PathCells(EntityAlive npc, PathEntity path, float maxMeters, float sideReach, List<Vector3i> into)
        {
            into.Clear();
            if (npc == null || path == null) return;
            Vector3 a = npc.position;
            float walked = 0f;
            int from = path.getCurrentPathIndex(), len = path.getCurrentPathLength();
            for (int i = from; i < len && walked <= maxMeters; i++)
            {
                PathPoint pt = path.getPathPointFromIndex(i);
                if (pt == null) break;
                Vector3 b = pt.projectedLocation;
                float seg = ScRunners.XZ(a, b);
                int steps = Mathf.Max(1, Mathf.CeilToInt(seg / SampleStep));
                for (int s = 1; s <= steps; s++)
                {
                    float t = (float)s / steps;
                    if (walked + seg * t > maxMeters) break;
                    Vector3 q = Vector3.Lerp(a, b, t);
                    q.y = t < 0.5f ? a.y : b.y;
                    Vector3i c = new Vector3i(Mathf.FloorToInt(q.x), Mathf.FloorToInt(q.y + 0.1f), Mathf.FloorToInt(q.z));
                    if (!into.Contains(c)) into.Add(c);
                    if (walked + seg * t > sideReach) continue;
                    for (int d = 0; d < 4; d++)
                    {
                        Vector3i n = new Vector3i(c.x + (d == 0 ? 1 : d == 1 ? -1 : 0), c.y, c.z + (d == 2 ? 1 : d == 3 ? -1 : 0));
                        if (!into.Contains(n)) into.Add(n);
                    }
                }
                walked += seg;
                a = b;
            }
        }

        private static void TryOpenAt(EntityAlive npc, Vector3i cell)
        {
            TileEntityComposite te;
            TEFeatureDoor door;
            Vector3i at;
            if (!FindDoor(npc.world, cell, out te, out door, out at) || door.IsOpen()) return;
            if ((!ScConfig.MembersOpenHatches && Defence(npc.world, at, door)) || LockedForMembers(te, OpenerCommunity(npc))) return;   // round MP6 (part H): her community's owner
            if (ScEvents.IsGuest(npc) && !ScEvents.GuestOpens(npc, te, at)) return;               // round EV3: a guest: the gate, and what is not locked
            door.SetOpen(true, true);        // what vanilla does: animation, sound, SetBlockRPC sync
            opened[at] = new Opened { By = npc.entityId, Since = Time.time };
            ScLog.Verbose(npc.EntityName + " (" + npc.entityId + ") opened the door at " + at);
        }

        private static bool HeadingFor(EntityAlive npc, Vector3i door)
        {
            PathEntity path = LivePath(npc);
            if (path == null) return false;
            int from = path.getCurrentPathIndex(), len = path.getCurrentPathLength();
            TileEntityComposite te;
            TEFeatureDoor d;
            Vector3i at;
            for (int i = from; i < len && i < from + 4; i++)
            {
                PathPoint pt = path.getPathPointFromIndex(i);
                if (pt == null) break;
                if (i > from && ScRunners.XZ(pt.projectedLocation, npc.position) > LookAhead) break;
                if (FindDoor(npc.world, pt.GetBlockPos(), out te, out d, out at) && at == door) return true;
            }
            // round PT1 (fix 2): the cells her path's legs cross too (TryOpen opens by them)
            PathCells(npc, path, LookAhead, 0f, headingCells);
            for (int i = 0; i < headingCells.Count; i++)
                if (FindDoor(npc.world, headingCells[i], out te, out d, out at) && at == door) { headingCells.Clear(); return true; }
            headingCells.Clear();
            return false;
        }

        private static readonly List<Vector3i> headingCells = new List<Vector3i>(32);

        /// <summary>Anyone alive (player, NPC, zombie) in the door's cells - every leaf of a multi-block door - or within margin of them.</summary>
        private static bool Occupied(World w, Vector3i at, float margin, bool drawBridge = false)
        {
            BlockValue bv = w.GetBlock(at);
            Block b = bv.Block;
            Vector3 min = at;
            Vector3 max = min + Vector3.one;
            if (b != null && b.isMultiBlock && b.multiBlockPos != null)
            {
                for (int i = 0; i < b.multiBlockPos.Length; i++)
                {
                    Vector3 c = at + b.multiBlockPos.Get(i, bv.type, bv.rotation);
                    min = Vector3.Min(min, c);
                    max = Vector3.Max(max, c + Vector3.one);
                }
            }
            if (drawBridge)
            {
                // the raised bridge's footprint is a wall; lowered, the deck lies flat out to its own height on one side.
                // Which side is not worth working out here: hold it for anyone within that reach either way.
                float reach = Mathf.Max(max.x - min.x, Mathf.Max(max.y - min.y, max.z - min.z));
                min -= new Vector3(reach, 0f, reach);
                max += new Vector3(reach, 0f, reach);
            }
            Bounds box = new Bounds();
            box.SetMinMax(min - new Vector3(margin, 0.1f, margin), max + new Vector3(margin, 0.1f, margin));
            near.Clear();
            w.GetEntitiesInBounds(typeof(EntityAlive), box, near);
            for (int i = 0; i < near.Count; i++)
            {
                EntityAlive e = near[i] as EntityAlive;
                if (e != null && !e.IsDead()) return true;
            }
            return false;
        }

        /// <summary>Another loaded member whose path runs through this door.</summary>
        private static bool MemberHeadingFor(World w, Vector3i at, int except)
        {
            foreach (var m in ScCommunities.AllMembers())      // round MP6 (part G): never shut a door on anyone's member
            {
                if (m.Id == except) continue;
                EntityAlive npc = ScCommunity.FindNpc(m.Id);
                if (npc != null && !npc.IsDead() && HeadingFor(npc, at)) return true;
            }
            return false;
        }

        /// <summary>1 Hz (ScTicker): shuts each door a member opened once they are past it and the doorway is clear.</summary>
        private const float PlayerHold = 2.5f;      // the player this close to a door (XZ) keeps it open: never shut it in your face

        /// <summary>
        /// Round MP0 (D 4.7): a living player - any of them, not only the host's own - within PlayerHold (XZ) of the door and 3 m
        /// of its height: never shut it in anyone's face. Single player: you, as before.
        /// </summary>
        private static bool PlayerHolds(Vector3 dc)
        {
            List<EntityPlayer> all = ScPlayers.All;
            for (int i = 0; i < all.Count; i++)
            {
                EntityPlayer p = all[i];
                if (p != null && !p.IsDead() && ScRunners.XZ(p.position, dc) < PlayerHold && Mathf.Abs(p.position.y - dc.y) < 3f) return true;
            }
            return false;
        }

        public static void Tick(World w, EntityPlayer player)
        {
            try
            {
                // round MP0: the lock rights stay the anchor's (the host's own on a host, as before; on a dedicated server the
                // owner while online) - the community's players' rights come with Stage 2's permission rules
                if (player != null && GameManager.Instance != null && GameManager.Instance.persistentPlayers != null)
                {
                    PersistentPlayerData ppd = GameManager.Instance.persistentPlayers.GetPlayerDataFromEntityID(player.entityId);
                    if (ppd != null) ownerId = ppd.PrimaryId;
                }
                if ((opened.Count == 0 && held.Count == 0) || w == null) return;
                // round MP6 (part H): the owner above is each community's (every pass); the doors are shut once a frame, whichever
                // community's pass comes first (with one community: every tick, as before)
                if (shutFrame == Time.frameCount) return;
                shutFrame = Time.frameCount;
                float now = Time.time;
                TickHeld(w, now);                                   // round EV3
                done.Clear();
                foreach (var kv in opened)
                {
                    if (now - kv.Value.Since < CloseDelay || held.ContainsKey(kv.Key)) continue;
                    TileEntityComposite te;
                    TEFeatureDoor door;
                    Vector3i at;
                    // gone, unloaded, or already shut by someone else: forget it
                    if (!FindDoor(w, kv.Key, out te, out door, out at) || !door.IsOpen()) { done.Add(kv.Key); continue; }
                    // the opener still coming through (its path runs through this door), or still beside it for a while
                    EntityAlive by = w.GetEntity(kv.Value.By) as EntityAlive;
                    if (by != null && !by.IsDead())
                    {
                        Vector3 c = new Vector3(at.x + 0.5f, at.y, at.z + 0.5f);
                        if (HeadingFor(by, at) || (now - kv.Value.Since < MaxHold && ScRunners.XZ(by.position, c) < ClearDistance)) continue;
                    }
                    // right beside the door only counts for MaxHold (a member posted next to a door must not hold it open all
                    // night); anyone actually in the doorway, or the player close by, always does
                    bool fresh = now - kv.Value.Since < MaxHold;
                    Vector3 dc = new Vector3(at.x + 0.5f, at.y, at.z + 0.5f);
                    if (PlayerHolds(dc)) continue;       // round MP0: any player near, no longer the host alone
                    if (Occupied(w, at, fresh ? Margin : 0f, door.isDrawBridge) || MemberHeadingFor(w, at, kv.Value.By)) continue;
                    door.SetOpen(false, true);
                    done.Add(kv.Key);
                    ScLog.Verbose("shut the door at " + at + " behind " + (by != null ? by.EntityName : "entity " + kv.Value.By));
                }
                for (int i = 0; i < done.Count; i++) opened.Remove(done[i]);
                done.Clear();
            }
            catch (Exception e)
            {
                ScLog.Once("doors-tick", e);
            }
        }

        /// <summary>
        /// Who gets ScDoors.TryOpen, which opens the community owner's own locked doors, hatches and drawbridges: a
        /// community member of either SCore class (legacy EntityAliveSDX or 0-XNPCCore's V4), or an outpost / rescue
        /// stand-in, who IS that member. Membership, not the CanOpenDoors flag: Voice Control sets the flag on every human
        /// NPC it gives a chat component (NPCChatComponent.Initialize - its warm-up attaches one to every survivor near the
        /// player), so on its own the flag does not mean "one of ours", and a wild survivor must not walk through the
        /// owner's locked doors (migration M4.5; before it, any SDX NPC with the flag got this opener). Everyone else -
        /// strangers, vanilla bandits - keeps vanilla's opener (unlocked doors only). Round PT2: also the two bodies SC places
        /// and leads for the community - the stranded soldier (ScMilIntro) and a favor's partner (sc_partner) - so they open a
        /// double door or a gate from either leaf and shut it behind them; a POI's locked door stays shut for them as for a member.
        /// </summary>
        public static bool UsesOurOpener(EntityAlive e)
        {
            if (e == null || !ScNpc.IsFramework(e)) return false;
            if (ScRegistry.GetMember(e.entityId) != null) return true;
            if (e.Buffs == null) return false;
            if (e.Buffs.HasCustomVar(ScRadio.StandInCvar) || ScEvents.IsGuest(e)) return true;      // round EV3: somebody let in for the night
            // round MIL6: a patrol on the road opens what vanilla lets any NPC open; walking with a player it goes where they lead
            if (ScMilitary.IsPatrolBody(e)) return ScCommunity.HiredBy(e) > 0;
            return ScMilitary.IsGraniteBody(e) || e.Buffs.GetCustomVar(ScFavorPartner.PartnerCvar) > 0f;     // round MIL4: GRANITE's soldiers
        }

        /// <summary>
        /// Remembers a door someone of ours opened by another route, so Tick shuts it behind them like one TryOpen opened
        /// (Voice Control's follow opens a door its follower is blocked by and never closes it).
        /// </summary>
        public static void Track(EntityAlive npc, Vector3i pos)
        {
            if (npc == null || npc.world == null) return;
            TileEntityComposite te;
            TEFeatureDoor door;
            Vector3i at;
            // Voice Control looks for the tile entity at the hit block and then one block below it: so does this
            if (!FindDoor(npc.world, pos, out te, out door, out at) && !FindDoor(npc.world, pos + Vector3i.down, out te, out door, out at)) return;
            if (!door.IsOpen()) return;
            opened[at] = new Opened { By = npc.entityId, Since = Time.time };
            ScLog.Verbose(npc.EntityName + " (" + npc.entityId + ") opened the door at " + at + " (Voice Control's follow) - shut behind them");
        }

        /// <summary>
        /// Round rt1 (I12, decision 7): the shelter task, every half second of a retreat's walk - each door on her path between
        /// lastIndex and the point she is at now that STANDS OPEN (one you or someone else left open) is remembered as hers, so
        /// Tick shuts it behind her by its own rules (2 s, she is past it, nobody in or beside the doorway - a zombie following
        /// her keeps it open - no other member's path through it, never within 2.5 m of you). Never a drawbridge or a hatch: one
        /// she opened herself is already remembered, and raising a bridge you lowered could shut you out. Nor a door with you
        /// within 2.5 m of it now. A door she opened herself (TryOpen) is already remembered and left as it is. pathRef and
        /// lastIndex are the caller's (a new path starts from where she is); lastDoor: the last door cell she passed, open or
        /// not (she faces the way she came in). Returns how many doors it remembered.
        /// </summary>
        public static int TrackPassed(EntityAlive npc, ref PathEntity pathRef, ref int lastIndex, ref Vector3 lastDoor, ref bool hasDoor)
        {
            if (npc == null || npc.world == null) return 0;
            PathEntity path = LivePath(npc);
            if (path == null) return 0;
            int cur = path.getCurrentPathIndex();
            if (!ReferenceEquals(path, pathRef)) { pathRef = path; lastIndex = Math.Max(0, cur - 1); }
            int n = 0;
            World w = npc.world;
            for (int i = Math.Max(0, lastIndex); i < cur; i++)
            {
                PathPoint pt = path.getPathPointFromIndex(i);
                if (pt == null) break;
                TileEntityComposite te;
                TEFeatureDoor door;
                Vector3i at;
                if (!FindDoor(w, pt.GetBlockPos(), out te, out door, out at)) continue;
                Vector3 dc = new Vector3(at.x + 0.5f, at.y, at.z + 0.5f);
                lastDoor = dc;
                hasDoor = true;
                if (!door.IsOpen() || opened.ContainsKey(at) || held.ContainsKey(at) || Defence(w, at, door)) continue;
                if (PlayerHolds(dc)) continue;           // round MP0: any player near, no longer the host alone
                opened[at] = new Opened { By = npc.entityId, Since = Time.time };
                n++;
                Patches_Xnpc.Count("retreat-door-tracked");
                ScLog.Verbose(npc.EntityName + " (" + npc.entityId + ") passed the open door at " + at + " on " + ScRetreat.Her(npc) + " retreat - shut behind " + ScRetreat.HerObj(npc) + " (round rt1)");
            }
            lastIndex = Math.Max(lastIndex, cur);
            return n;
        }

        /// <summary>
        /// EntityMoveHelper.CheckForDoorAndOpen runs from the move helper's obstacle check while CanOpenDoors is set.
        /// Community NPCs (UsesOurOpener) get ScDoors.TryOpen; everyone else keeps the vanilla body.
        /// </summary>
        [HarmonyPatch(typeof(EntityMoveHelper), "CheckForDoorAndOpen")]
        public static class Patch_CheckForDoorAndOpen
        {

            // a missing target must not throw inside PatchAll (it would skip the patch classes after it)
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return AccessTools.Method(typeof(EntityMoveHelper), "CheckForDoorAndOpen", new Type[0]) != null;
            }

            [HarmonyPrefix]
            public static bool Prefix(EntityAlive ___entity)
            {
                if (!UsesOurOpener(___entity)) return true;
                try
                {
                    using (ScGates.ScopeOf(___entity)) ScDoors.TryOpen(___entity);     // round MP6 (part G): her community's door rules
                }
                catch (Exception e)
                {
                    ScLog.Once("doors-open", e);
                }
                return false;
            }
        }

        // ------------------------------------------------------------------ Voice Control's follow ----

        private const string VcActuatorType = "XNPCVoiceControl.Movement.EntityMovementActuator";

        /// <summary>Voice Control's follow actuator's door opener, bound by name (null without Voice Control).</summary>
        public static MethodBase VcDoorTarget()
        {
            Type t = ScTypes.Find(VcActuatorType);
            return t != null ? AccessTools.DeclaredMethod(t, "TryOpenBlockingDoor", new Type[0]) : null;
        }

        private static bool VcHasSelf()
        {
            Type t = ScTypes.Find(VcActuatorType);
            FieldInfo f = t != null ? AccessTools.Field(t, "_self") : null;
            return f != null && f.FieldType == typeof(EntityAlive);
        }

        /// <summary>
        /// 0-XNPCCore's DynamicFollow (Voice Control's FollowLoop) opens an unlocked door its follower is blocked by
        /// (EntityMovementActuator.TryOpenBlockingDoor: SetOpen, no close) - the route by which a following member most often
        /// meets a door now that DynamicFollow does the following. For one of ours the door is remembered, so Tick shuts it
        /// behind them like every other door they open. The prefix notes the blocking block (the move helper's hit, which
        /// the actuator reads), the postfix tracks it when the result is Opened (Voice Control's enum, compared by name).
        /// Without Voice Control the patch is off (Prepare).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_VoiceFollowDoor
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                try { return VcDoorTarget() != null && VcHasSelf(); }
                catch (Exception e) { ScLog.Once("doors-vc-bind", e); return false; }
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return VcDoorTarget(); }

            /// <summary>____self is the actuator's private _self field (Harmony's three underscores plus the name).</summary>
            [HarmonyPrefix]
            public static void Prefix(EntityAlive ____self, out Vector3i __state)
            {
                __state = Vector3i.invalid;
                try
                {
                    if (UsesOurOpener(____self) && ____self.moveHelper != null && ____self.moveHelper.HitInfo != null)
                        __state = ____self.moveHelper.HitInfo.hit.blockPos;
                }
                catch (Exception e)
                {
                    ScLog.Once("doors-vc-pre", e);
                }
            }

            [HarmonyPostfix]
            public static void Postfix(EntityAlive ____self, object __result, Vector3i __state)
            {
                try
                {
                    if (__state != Vector3i.invalid && __result != null && __result.ToString() == "Opened") Track(____self, __state);
                }
                catch (Exception e)
                {
                    ScLog.Once("doors-vc-post", e);
                }
            }
        }
#if SC_V34

        /// <summary>3.4: Voice Control's door opener at a given block (EntityMovementActuator.TryOpenDoorAtBlock(Vector3i)), or null.</summary>
        public static MethodBase VcPointDoorTarget()
        {
            Type t = ScTypes.Find(VcActuatorType);
            return t != null ? AccessTools.DeclaredMethod(t, "TryOpenDoorAtBlock", new[] { typeof(Vector3i) }) : null;
        }

        /// <summary>
        /// 3.4: the doors a member opens on the way to a Point formation spot (Voice Control 3.4's FollowLoop opens the door
        /// at the block its path crosses: TryOpenDoorAtBlock(blockPos) - SetOpen, no close, like TryOpenBlockingDoor) are shut
        /// behind them too: the prefix notes the block for one of ours, the postfix tracks it when the result is Opened.
        /// Without Voice Control the patch is off (Prepare).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_VoicePointDoor
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                try { return VcPointDoorTarget() != null && VcHasSelf(); }
                catch (Exception e) { ScLog.Once("doors-vc-point-bind", e); return false; }
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return VcPointDoorTarget(); }

            [HarmonyPrefix]
            public static void Prefix(EntityAlive ____self, Vector3i blockPos, out Vector3i __state)
            {
                __state = Vector3i.invalid;
                try
                {
                    if (UsesOurOpener(____self)) __state = blockPos;
                }
                catch (Exception e)
                {
                    ScLog.Once("doors-vc-point-pre", e);
                }
            }

            [HarmonyPostfix]
            public static void Postfix(EntityAlive ____self, object __result, Vector3i __state)
            {
                try
                {
                    if (__state != Vector3i.invalid && __result != null && __result.ToString() == "Opened") Track(____self, __state);
                }
                catch (Exception e)
                {
                    ScLog.Once("doors-vc-point-post", e);
                }
            }
        }
#endif
    }
}
