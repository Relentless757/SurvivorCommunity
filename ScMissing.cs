using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Members whose entity is gone from the world - not merely unloaded. A resident is missing when the player is
    /// home, the resident's post chunk has been loaded and settled for GraceSeconds, and no entity with their id
    /// exists anywhere loaded (the watchdog keeps residents at their post, so one that far out is not "wandered off").
    /// Something outside the mod removed the body - a chunk rebuilt under them, a world tool - while the registry
    /// still holds the survivor.
    ///
    /// The window shows them as Missing, and "Call back" (or the console's "sc restore") respawns them at their post
    /// from their record: the class, look and worn gear, name, skills, specialty, traits and mood. What they carried
    /// is lost. They come back under a new entity id; the old id goes on the Doomed list, so if the old body ever
    /// loads again it is removed rather than doubled. Host only (round MP2: a client's "Call back" is a member.follow request).
    ///
    /// Round RD2 (the phase 0 drive test, 2026-12-09): a resident whose body was last seen leaving the world with its chunk
    /// (World.EntityUnloadedDelegates, reason Unloaded - fired before OnEntityUnload) at a spot outside the 3x3 chunks round her
    /// post is not missing: her body is in that chunk's save. She walked home from a drive, the player went home faster, and
    /// her chunk unloaded behind them. Member.UnloadedAt keeps that spot (saved: a reload does not forget it); the absence clock
    /// waits until those chunks are loaded and settled too - then her body is back (HasBody clears the spot) or she is really
    /// gone (GraceSeconds more, as before, and the spot is cleared). A body that vanished any other way keeps the old rule.
    /// Review B: the hiding lasts UnloadedGraceTicks (about two in-game days) at most from the unload (Member.UnloadedTime), and
    /// never past MissingDaysToPurge - then she is listed missing exactly as before (the tell, Call back, the old body doomed),
    /// so ScTicker's purge (unchanged: MissingDays counts on through the grace) never takes one who was never listed.
    /// </summary>
    public static class ScMissing
    {
        public const float GraceSeconds = 45f;
        /// <summary>Review B: the longest a body that unloaded away from home hides her from the missing list (two in-game days).</summary>
        public const ulong UnloadedGraceTicks = 2UL * 24000UL;

        /// <summary>Round RD2: the world whose EntityUnloadedDelegates this listens to.</summary>
        private static World hooked;

        private static readonly Dictionary<int, float> absentSince = new Dictionary<int, float>();
        /// <summary>Round RD2: since when the chunks round Member.UnloadedAt have been settled with no body of hers.</summary>
        private static readonly Dictionary<int, float> spotSince = new Dictionary<int, float>();
        private static readonly HashSet<int> missing = new HashSet<int>();
        private static readonly HashSet<int> told = new HashSet<int>();
        private static readonly ScHomeState<ScHomeTimer> homeTicks = new ScHomeState<ScHomeTimer>();     // round MP6 (part H): the ticker step's throttle, one per community
        private static float nextTick { get { return homeTicks.Current.Next; } set { homeTicks.Current.Next = value; } }

        public static void Reset()
        {
            absentSince.Clear();
            spotSince.Clear();
            missing.Clear();
            told.Clear();
            homeTicks.Reset();                    // round MP6 (fix H-N3): every community's throttle (was the scope's row only)
            Unhook();                             // round RD2
        }

        // ------------------------------------------------------------------ round RD2: a body that unloaded away from home ----

        private static void Hook(World w)
        {
            if (hooked == w) return;
            Unhook();
            w.EntityUnloadedDelegates += OnEntityUnloaded;             // fired BEFORE OnEntityUnload: the body is intact
            hooked = w;
        }

        private static void Unhook()
        {
            if (hooked != null) { try { hooked.EntityUnloadedDelegates -= OnEntityUnloaded; } catch (Exception) { } }
            hooked = null;
        }

        /// <summary>
        /// Round RD2: a resident's living body leaves the world with its chunk (reason Unloaded) - where, when that is outside the
        /// 3x3 chunks round her post (no save of its own: the next registry save carries it, as BodyAt). Any other reason, or a
        /// spot by her post, clears the spot: the old rule answers.
        /// </summary>
        private static void OnEntityUnloaded(Entity e, EnumRemoveEntityReason reason)
        {
            try
            {
                if (e == null || !ScCommunity.IsHost || !ScRegistry.Loaded) return;
                Member m = ScRegistry.GetMember(e.entityId);
                if (m == null || m.Status != MemberStatus.Resident) return;
                EntityAlive npc = e as EntityAlive;
                Vector3i at = World.worldToBlockPos(e.position);
                if (reason != EnumRemoveEntityReason.Unloaded || npc == null || npc.IsDead() || NearPost(m.Post, at))
                {
                    ForgetSpot(m);
                    return;
                }
                m.UnloadedAt = at;
                m.UnloadedTime = GameManager.Instance != null && GameManager.Instance.World != null ? GameManager.Instance.World.worldTime : 0UL;
                ScLog.Out(m.Name + " (id " + m.Id + ", a resident) left the world with her chunk at " + at + ", "
                          + Mathf.RoundToInt(Vector2.Distance(new Vector2(at.x, at.z), new Vector2(m.Post.x, m.Post.z))) + " m from her post - "
                          + "not counted missing until those chunks are loaded again (round RD2)");
            }
            catch (Exception ex)
            {
                ScLog.Once("missing-unload", ex);
            }
        }

        /// <summary>Round RD2: no unload spot (and no grace clock) any more.</summary>
        private static void ForgetSpot(Member m)
        {
            m.UnloadedAt = Vector3i.zero;
            m.UnloadedTime = 0UL;
        }

        /// <summary>Round RD2: the spot's chunk is one of the 3x3 round the post's (PostSettled there covers it already).</summary>
        private static bool NearPost(Vector3i post, Vector3i at)
        {
            return Math.Abs(World.toChunkXZ(at.x) - World.toChunkXZ(post.x)) <= 1 && Math.Abs(World.toChunkXZ(at.z) - World.toChunkXZ(post.z)) <= 1;
        }

        public static bool IsMissing(Member m)
        {
            if (m != null && ScMirror.Active) return ScMirror.InList("missing", m.Id);   // round MP1: the server's set (runtime, never saved)
            return m != null && missing.Contains(m.Id);
        }

        public static int Count { get { return missing.Count; } }

        /// <summary>ScTicker, every second (works every 2).</summary>
        public static void Tick(World w, EntityPlayer player)     // round MP0: any player (the anchor)
        {
            try
            {
                if (w != null && ScCommunity.IsHost) Hook(w);           // round RD2: a body that unloads away from home
                if (w == null || player == null || ScRegistry.Members.Count == 0) return;
                float now = Time.unscaledTime;
                if (now < nextTick) return;
                nextTick = now + 2f;
                bool atHome = ScPlayers.AnyHome(true);       // round MP0 (A 14): any community player at home, no longer the host alone
                foreach (var m in ScRegistry.Members.Values)
                {
                    // followers, runners and posted members are hidden or away by design (E12: and one still on the way, Arriving)
                    if (m.Status != MemberStatus.Resident) { Clear(m.Id); ForgetSpot(m); continue; }
                    if (ScNpc.HasBody(w, m.Id)) { Clear(m.Id); told.Remove(m.Id); ForgetSpot(m); continue; }    // being built counts, unforced
                    // round RD2: her body unloaded away from home - in that chunk's save, not gone, until those chunks are in again
                    // (whoever loads them: no one need be home). In and settled for GraceSeconds with no body of hers: she is not
                    // there either - the spot is cleared (a reload does not hide her again) and the old rule below answers.
                    float since;
                    if (m.UnloadedAt != Vector3i.zero)
                    {
                        // review B: the grace's clock - a spot saved with no time (or a world time set back) starts it now
                        if (m.UnloadedTime == 0UL || m.UnloadedTime > w.worldTime) m.UnloadedTime = w.worldTime;
                        bool graceOver = w.worldTime - m.UnloadedTime >= UnloadedGraceTicks || m.MissingDays >= ScConfig.MissingDaysToPurge;
                        if (graceOver)
                        {
                            ScLog.Warn(m.Name + " (id " + m.Id + "): her body unloaded at " + m.UnloadedAt + " " + ((w.worldTime - m.UnloadedTime) / 1000UL)
                                       + " game hours ago and is not back (missing days " + m.MissingDays + ") - the missing check goes by her post again (round RD2, review B)");
                            ForgetSpot(m);
                            spotSince.Remove(m.Id);
                        }
                        else
                        {
                            absentSince.Remove(m.Id);
                            if (!PostSettled(w, m.UnloadedAt)) { spotSince.Remove(m.Id); continue; }
                            if (!spotSince.TryGetValue(m.Id, out since)) { spotSince[m.Id] = now; continue; }
                            if (now - since < GraceSeconds) continue;
                            ScLog.Warn(m.Name + " (id " + m.Id + "): the chunks where her body unloaded (" + m.UnloadedAt + ") were loaded for "
                                       + GraceSeconds + " s and her body is not there - the missing check goes by her post again (round RD2)");
                            ForgetSpot(m);
                            spotSince.Remove(m.Id);
                        }
                    }
                    if (!atHome || !PostSettled(w, m.Post)) { absentSince.Remove(m.Id); continue; }
                    if (!absentSince.TryGetValue(m.Id, out since)) { absentSince[m.Id] = now; continue; }
                    if (now - since < GraceSeconds || !missing.Add(m.Id)) continue;
                    ScLog.Warn(m.Name + " (id " + m.Id + ") is a resident but no such entity exists with their post loaded for "
                               + GraceSeconds + " s - marked missing (Community window: Call back)");
                    // round MP4 (part: tells): this file's tells go by localization key (ScCommunity.TellKey / ScPlayers.TellCommunityKey), so each player reads them in their own language
                    if (told.Add(m.Id)) ScPlayers.TellCommunityKey("scMissingTip", "ui_denied", m.Name);   // round MP0: the community's news
                }
            }
            catch (Exception e)
            {
                ScLog.Once("missing-tick", e);
            }
        }

        private static void Clear(int id)
        {
            absentSince.Remove(id);
            spotSince.Remove(id);
            missing.Remove(id);
        }

        /// <summary>The post's chunk and its eight neighbours are loaded and past decoration.</summary>
        private static bool PostSettled(World w, Vector3i post)
        {
            int cx = World.toChunkXZ(post.x), cz = World.toChunkXZ(post.z);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    Chunk ch = w.GetChunkSync(cx + dx, cz + dz) as Chunk;
                    if (ch == null || ch.NeedsDecoration || ch.InProgressUnloading) return false;
                }
            }
            return true;
        }

        /// <summary>
        /// "Call back": a missing (or, from the console, any unloaded) resident respawns at their post. Round MP2: any player (the
        /// member.follow request's sender, ScActionsMembers): the tell goes to them (ShowTooltipMP reaches a remote one).
        /// </summary>
        public static bool Restore(Member m, EntityPlayer player, bool force, out string error)
        {
            error = null;
            try
            {
                if (!ScCommunity.IsHost) { error = "scHostOnly"; return false; }
                World w = ScCommunity.World;
                if (m == null || w == null) { error = "scInternal"; return false; }
                if (m.Status == MemberStatus.OnRun) { error = "scOnRun"; return false; }      // a runner out of range has no body by design
                if (m.Status == MemberStatus.Arriving) { error = "scEncJoinOnTheWay"; return false; }     // E12: still on the way - they turn up at home
                if (m.Status == MemberStatus.Transit) { error = "scOpOnTheWay"; return false; }           // round op1: on the road to or from an outpost
                // round op1: posted with their body in the registry - a second body at home would double them on the walk home
                if (ScRunners.HeldOffline(m)) { error = "scOpPostedAway"; return false; }
                if (ScNpc.IsFramework(w.GetEntity(m.Id))) { error = "scMissingNotMissing"; return false; }
                if (!force && !IsMissing(m)) { error = "scMissingNotYet"; return false; }
                if (!ScZone.IsLoaded(m.Post)) { error = "scNotLoaded"; return false; }
                if (!ScSpawn.ClassOf(m, out _)) { error = "scMissingNoClass"; return false; }

                // the same class, face, hair, worn gear and name (ScSpawn); the registry is re-keyed below
                Vector3 at = ScRadio.SpotNear(w, m.Post, 4);
                // round FX10 (review N1, N3): her own body (own: m), hers from its PostInit - re-keyed below
                EntityAlive npc = ScSpawn.Body(w, m, at, Vector3.zero, true, null, m);
                if (npc == null) { error = "scInternal"; return false; }

                // the one re-key every respawn under a new id uses (migration M4.4): the registry entry, the birth time,
                // the threat marker, the doomed list (should the old body ever load again, it goes rather than doubles), the
                // look cache, a rescue quest's member id, the runner session and the old body's inventory window
                int oldId = m.Id;
                ScRunners.Rekey(w, player, m, npc, oldId, true);
                m.MissingDays = 0;
                m.StandInId = -1;
                ForgetSpot(m);                      // round RD2
                Clear(oldId);
                told.Remove(oldId);

                npc.SetSpawnerSource(EnumSpawnerSource.StaticSpawner);
                npc.Buffs.SetCustomVar("Persist", 1f);
                ScCommunity.StampCvars(m, npc, player);
                ScTraits.ApplyBuffs(m, npc);
                ScCommunity.ApplyAiPackage(npc);
                ScCommunity.Station(m, npc);
                ScRegistry.SaveAtomic();
                if (player != null) ScCommunity.TellKey(player, "scMissingRestored", "", m.Name);
                ScLog.Out(m.Name + " called back: respawned at the post " + m.Post + " as entity " + m.Id + " (was " + oldId + ", now on the doomed list)");
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("missing-restore", e);
                error = "scInternal";
                return false;
            }
        }
    }
}
