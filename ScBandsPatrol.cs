#if SC_V34
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL6 (2026-12-22; research: the military design's 3.8, the user's decisions of that day): GRANITE's patrols - two or
    /// three of its soldiers (ScMilSoldier) walking from building to building, a band of a kind of its own (Band.Patrol) on the
    /// framework of the bands on the road: the walk worked out from the clock, bodies only near a player, seen once and then on
    /// the map (sc_patrol), halted while anybody talks to one of them, one attacker's community against them. They walk by night
    /// too (round NB1, the user: "Patrols should walk day and night"; ScBands.Camps), where a band camps.
    /// What is theirs alone is here:
    ///  - Their own switch, count and daily chance (MilitaryPatrols, MilitaryPatrolMax, MilitaryPatrolDailyChance) beside the bands',
    ///    from the day GRANITE has made contact with a community; Bands off leaves them on, and the other way round.
    ///  - The trip passes a contacted community, never an enclave's building, and crosses nobody's home zone (ClearOfHomes); a home
    ///    founded on their road later, they pass unseen.
    ///  - The soldiers (GeneratePatrol): their own classes, 6 or 7 stars, their own gear; at most one marksman (Ghillie and a sniper
    ///    rifle), decided as they set out. Their rounds never run out (KeepPatrol).
    ///  - They help (Help): when a zombie, a hostile animal or a raider near them is after a player they are at peace with or one of
    ///    the friendly people, those with nothing to fight take it on. A siege or a raid does not hold their bodies back (HoldsBack:
    ///    a blood moon does).
    ///  - Walking with a player (WalkUntil, TickWalk): they follow by SC's hire shape, as the Overwatch soldier (never billed, no
    ///    follower of theirs, no other order), come again out of sight near the player when left behind, and go back to their road
    ///    when the time is up, the player sends them back, leaves the game for long or the community, or hits them.
    ///  - A soldier killed (PatrolLoss): by a player, that player's community loses reputation and the channel closes, once a patrol;
    ///    on a walk by anything else, the community they walk with loses a little.
    /// Saved in sections of their own ([patrol], [patrolperson]: ScRegistry), which a build from before the round skips. The talk is
    /// ScMilPatrol. Host only, main thread.
    /// </summary>
    public static partial class ScBands
    {
        private const string NavPatrol = "sc_patrol";
        /// <summary>How often a patrol looks for somebody to help (seconds).</summary>
        private const float HelpSeconds = 2f;
        /// <summary>A walk waits this long (real seconds) for its player to come back to the game.</summary>
        private const float WalkAwaySeconds = 300f;
        /// <summary>A walk whose time is up waits at most this long (real seconds) for a fight or a talk to end (as the Overwatch soldier: FightCapSeconds).</summary>
        private const float WalkBusySeconds = 180f;
        /// <summary>So long after a player's hit took a soldier's last health, or after they were last seen down, a death is still that player's.</summary>
        private const float FellSeconds = 5f;
        private const int WalkSpotTries = 24;

        private static int patrolDay = -1;
        private static int patrolsMade, helped, walks, soldiersLost;

        private static void ResetPatrols()
        {
            patrolDay = -1;
            patrolsMade = helped = walks = soldiersLost = 0;
        }

        /// <summary>Are GRANITE's patrols on (MilitaryPatrols, and Military)?</summary>
        public static bool PatrolsOn { get { return ScConfig.MilitaryPatrols && ScConfig.Military; } }

        /// <summary>This band's kind is switched on.</summary>
        private static bool Enabled(Band b) { return b.IsEvent || (b.IsPatrol ? PatrolsOn : Configured); }

        /// <summary>A band whose kind is switched off while the other's is on: its bodies go now, its marker too. True: something changed.</summary>
        private static bool SwitchedOff(Band b, ulong now)
        {
            bool changed = false;
            if (b.Walking) { EndWalk(b, "patrols are switched off", false); changed = true; }
            EntityAlive lead = LeadBody(b);
            if (lead != null || HasBodyIds(b)) { Despawn(b, lead != null ? lead.position : Where(b), now, b.IsPatrol ? "patrols are off" : "Bands is off"); changed = true; }
            if (b.Marker != null) RemoveMarker(b);
            return changed;
        }

        /// <summary>
        /// Whose map shows this band's marker, in the scope's community: its kind is on, and it is not a patrol walking with one of
        /// that community's players (their soldiers carry the followers' own marks).
        /// </summary>
        private static bool Shown(Band b) { return Enabled(b) && !(b.Walking && b.WalkCid == ScRelations.Cid); }

        /// <summary>A fight that keeps a band's bodies out of the world: FightNear's for the bands; a patrol only waits out a blood moon.</summary>
        private static bool HoldsBack(World w, Band b, EntityPlayer player) { return b.IsPatrol ? ScSiege.BloodMoonActive(w) : FightNear(w, player); }

        private static int PatrolCount()
        {
            int n = 0;
            foreach (Band b in ScRegistry.Bands) if (b.IsPatrol) n++;
            return n;
        }

        private static int PatrolSize(GameRandom r)
        {
            int lo = Math.Max(1, ScConfig.MilitaryPatrolSizeMin), hi = Math.Max(lo, ScConfig.MilitaryPatrolSizeMax);
            return r.RandomRange(lo, hi + 1);
        }

        /// <summary>One of them the marksman by MilitarySoldierGhillieChance (or asked for), when a Ghillie set is installed.</summary>
        private static void PickMarksman(Band b, GameRandom r, bool ask)
        {
            b.Marksman = ScMilSoldier.GhillieInstalled() && (ask || r.RandomFloat < ScConfig.MilitarySoldierGhillieChance) ? r.RandomRange(0, Math.Max(1, b.Size)) : -1;
            ScRegistry.SaveAtomic();
        }

        // ------------------------------------------------------------------ setting out ----

        /// <summary>
        /// The day's roll (ScTicker.RunWorld, after the bands'): with GRANITE's contact made, a chance for one more patrol while
        /// fewer than MilitaryPatrolMax are out. It passes the home (or a player) of one of the communities in contact, drawn at
        /// random. force: the console's, without the chance and the day's guard.
        /// </summary>
        public static string DailyPatrols(EntityPlayer player, bool force = false)
        {
            try
            {
                if (!ScRegistry.Loaded) return "the registry is not loaded";
                World w = ScCommunity.World;
                int now = ScEncRequests.Now;
                if (!force)
                {
                    if (now == patrolDay) return "";
                    patrolDay = now;
                }
                if (!PatrolsOn) return "patrols are off (MilitaryPatrols or Military)";
                if (w == null || !ScPoiIndex.EnsureBuilt()) return "the POI index is not ready";
                var near = new List<CommunityState>();
                foreach (CommunityState cs in ScCommunities.All)
                {
                    if (cs == null || cs.Personal || !ScMilIntro.Contacted(cs)) continue;
                    using (ScRegistry.Use(cs.Id)) if (ScZone.HasHome || NearestCommunity(Vector3.zero, null) != null) near.Add(cs);
                }
                if (near.Count == 0) return "GRANITE is in contact with no community that has a home or a player here";
                if (PatrolCount() >= Math.Max(0, ScConfig.MilitaryPatrolMax)) return "MilitaryPatrolMax " + ScConfig.MilitaryPatrolMax + " patrols are on the road already";
                GameRandom r = GameRandomManager.Instance.CreateGameRandom(SeedFor(w, now, force ? "patrol console:" + Time.frameCount : "patrol"));
                try
                {
                    if (!force && r.RandomFloat >= ScConfig.MilitaryPatrolDailyChance)
                    {
                        ScLog.Verbose("patrols: no new patrol today (day " + now + ", " + Pct(ScConfig.MilitaryPatrolDailyChance) + " a day)");
                        return "no new patrol today";
                    }
                    CommunityState to = near[near.Count == 1 ? 0 : r.RandomRange(0, near.Count)];
                    using (ScRegistry.Use(to.Id))
                    {
                        Vector3 anchor;
                        if (!HomePoint(out anchor))
                        {
                            EntityPlayer pass = RandomCommunityPlayer(r) ?? player;
                            if (pass == null) return "no home and no player to pass";
                            anchor = pass.position;
                        }
                        string why;
                        Trip t = PickTrip(w, Band.Patrol, anchor, ScConfig.BandPassRange, r, out why);
                        if (t == null)
                        {
                            ScLog.Out("patrols: a GRANITE patrol would set out today (day " + now + "), but " + why);
                            return "no trip: " + why;
                        }
                        ulong depart = w.worldTime + (ulong)r.RandomRange(0, 4) * 1000UL;
                        Band b = NewBand(t, Band.Patrol, PatrolSize(r), false, depart, r.RandomInt, force ? "the console's roll" : "the day's roll, day " + now);
                        PickMarksman(b, r, false);
                        patrolsMade++;
                        return "patrol " + b.Id + " (" + b.Size + " soldiers) sets out from " + b.FromName + " for " + b.ToName;
                    }
                }
                finally
                {
                    GameRandomManager.Instance.FreeGameRandom(r);
                }
            }
            catch (Exception e)
            {
                ScLog.Once("patrols-daily", e);
                return "failed: " + e.Message;
            }
        }

        /// <summary>A trip that crosses no community's home zone (its margin included): both ends and every stretch between.</summary>
        private static bool ClearOfHomes(Vector3 at, bool hasVia, Vector3 via, Vector3 to)
        {
            foreach (CommunityState cs in ScCommunities.All)
            {
                if (cs == null) continue;
                using (ScRegistry.Use(cs.Id))
                {
                    Vector3 h;
                    if (!HomePoint(out h)) continue;
                    float r = ZoneRadius();
                    if (hasVia ? SegDist(h, at, via) < r || SegDist(h, via, to) < r : SegDist(h, at, to) < r) return false;
                }
            }
            return true;
        }

        // ------------------------------------------------------------------ the soldiers ----

        /// <summary>
        /// Generate for a patrol: one of GRANITE's soldiers - a woman with MilitarySoldierFemaleChance, else a man, of the soldiers'
        /// own class, with their look, armor, gun and melee weapon (ScMilSoldier.Gear; the marksman the Ghillie set) - then the
        /// person of the band the framework keeps (Capture, Dress), so every later body wears and carries the same.
        /// </summary>
        private static bool GeneratePatrol(World w, Band b, int k, Vector3 spot, float yaw)
        {
            GameRandom r = GameRandomManager.Instance.CreateGameRandom(b.Seed ^ unchecked((k + 1) * 19349663));
            EntityAlive npc;
            string what;
            bool ghillie = k == b.Marksman;
            try
            {
                bool male = r.RandomFloat >= ScConfig.MilitarySoldierFemaleChance;
                string cls = ScMilSoldier.ClassFor(male);
                if (string.IsNullOrEmpty(cls)) { male = !male; cls = ScMilSoldier.ClassFor(male); }
                int cid = string.IsNullOrEmpty(cls) ? 0 : EntityClass.FromString(cls);
                if (!ScCommunity.ClassExists(cid))
                {
                    ScLog.Once("bands-noclass-" + b.Id, "patrol " + b.Id + ": no class to make its soldiers from - none made");
                    return false;
                }
                Look look;
                Loadout loadout;
                ScMilSoldier.Gear(r, male, ref ghillie, out look, out loadout, out what);
                npc = ScSpawn.Create(cid, spot + Nudge, new Vector3(0f, yaw, 0f), look, loadout, null, "GRANITE patrol",
                                     ScLoadout.BandWho(b.Id, ScRegistry.Community.NextBandPersonId + 1));
                if (npc == null) { ScLog.Once("bands-create-" + b.Id, "patrol " + b.Id + ": the factory made no body of class " + cls); return false; }
                w.SpawnEntityInWorld(npc);
            }
            catch (Exception ex)
            {
                ScLog.Once("bands-generate-" + b.Id, ex);
                return false;
            }
            finally
            {
                GameRandomManager.Instance.FreeGameRandom(r);
            }
            if (k == b.Marksman && !ghillie) b.Marksman = -1;           // the set left the game since they set out
            var p = new BandPerson { BandId = b.Id, Role = k == 0 || LeaderOf(b) == null ? BandPerson.Leader : BandPerson.MemberRole };
            Capture(p, npc);
            Dress(b, p, npc, spot);
            if (PeopleOf(b).Count >= b.Size) b.PeopleMade = true;
            ScRegistry.SaveAtomic();
            ScLog.Out("patrol " + b.Id + ": " + (p.IsLeader ? "the leader " : "") + p.Name + " (" + p.Who.Class + ", bp" + p.Id + (ghillie ? ", the marksman" : "") + ", stars "
                      + ScMilSoldier.StarsText(p.Who) + ") wears and carries " + what + ", met at " + World.worldToBlockPos(spot) + " - " + PeopleOf(b).Count + " of " + b.Size + " (round MIL6)");
            return true;
        }

        /// <summary>
        /// Every second while they are out: their rounds kept up; nothing in the loot container 0-SCore would drop for a leader; who took
        /// one down remembered while they lie there, forgotten once they stand again.
        /// </summary>
        private static void KeepPatrol(Band b, List<KeyValuePair<BandPerson, EntityAlive>> live, float t)
        {
            foreach (KeyValuePair<BandPerson, EntityAlive> kv in live)
            {
                if (kv.Key.Rounds == null) kv.Key.Rounds = new ScMilSoldier.Rounds();
                ScMilSoldier.KeepPatrolRounds(kv.Value, kv.Key.Rounds, t);
                ScMilSoldier.ClearLoot(kv.Value);
                if (kv.Key.FellCid < 0) continue;
                if (ScDowned.IsDown(kv.Value)) kv.Key.FellAt = t;
                else if (t - kv.Key.FellAt > FellSeconds) kv.Key.FellCid = -1;
            }
        }

        /// <summary>
        /// A player's landed hit on a patrol's soldier (OnHitBy): when it left them no more than 0-XNPCCore's downed floor it was a killing
        /// one that it caught - the soldier goes down, or dies a moment later with nobody named - and that is this player's
        /// (BandPerson.FellCid). A hit that kills outright names its killer itself.
        /// </summary>
        private static void NoteFell(BandPerson p, EntityAlive npc, EntityPlayer player)
        {
            if (npc.IsDead() || ScDowned.IsDown(npc) || npc.Health > ScDowned.FloorHealth) return;
            p.FellCid = ScPlayers.CommunityOf(player);
            p.FellTo = player.PlayerDisplayName;
            p.FellAt = Time.unscaledTime;       // the bands' tick's clock
        }

        // ------------------------------------------------------------------ helping ----

        /// <summary>
        /// Every HelpSeconds with bodies out: the nearest zombie, hostile animal or raider within MilitaryPatrolHelpRange meters that is
        /// after somebody they stand by (Stands) - their soldiers with no living target of their own take it on. What comes at them or
        /// in their sight they fight anyway (0-XNPCCore's own rules, as every band).
        /// </summary>
        private static void Help(World w, Band b, List<KeyValuePair<BandPerson, EntityAlive>> live, float t)
        {
            float range = ScConfig.MilitaryPatrolHelpRange;
            if (range <= 0f || t < b.NextHelp || live.Count == 0) return;
            b.NextHelp = t + HelpSeconds;
            bool idle = false;
            foreach (KeyValuePair<BandPerson, EntityAlive> kv in live) if (!HasTarget(kv.Value)) { idle = true; break; }
            if (!idle) return;
            EntityAlive lead = live[0].Value, foe = null, whom = null;
            float best = range * range;
            List<Entity> all = w.Entities.list;
            for (int i = 0; i < all.Count; i++)
            {
                EntityAlive a = all[i] as EntityAlive;
                if (a == null || a is EntityPlayer || a.IsDead()) continue;
                float d = (a.position - lead.position).sqrMagnitude;
                if (d >= best || !Foe(a, lead)) continue;
                EntityAlive at = a.GetAttackTarget() ?? a.GetRevengeTarget();
                if (at == null || at.IsDead() || !Stands(b, at)) continue;
                best = d;
                foe = a;
                whom = at;
            }
            if (foe == null) return;
            int n = 0;
            foreach (KeyValuePair<BandPerson, EntityAlive> kv in live)
            {
                if (HasTarget(kv.Value)) continue;
                kv.Value.SetAttackTarget(foe, AttackTargetTicks);
                n++;
            }
            helped++;
            ScLog.Verbose("patrol " + b.Id + ": " + n + " soldier(s) take on " + ScCommunity.DisplayName(foe) + " (" + foe.entityId + "), which is after " + ScCommunity.DisplayName(whom));
        }

        private static bool HasTarget(EntityAlive npc)
        {
            EntityAlive at = npc.GetAttackTarget();
            return at != null && !at.IsDead();
        }

        /// <summary>What a patrol fights: raiders, the game's bandits, zombies, hostile animals, any other framework NPC that is its enemy.</summary>
        private static bool Foe(EntityAlive a, EntityAlive soldier)
        {
            if (!ScNpc.IsFramework(a)) return ScMilRecon.HostileCreature(a);
            if (ScXnpc.IsRaider(a)) return true;
            if (ScMilitary.IsGraniteBody(a) || ScXnpc.IsCommunity(a) || ScCommunity.HiredBy(a) > 0 || ScEnclavePeople.IsEnclaveNpc(a) || IsBandNpc(a) || ScTrust.IsTrader(a)) return false;
            return EntityTargetingUtilities.IsEnemy(a, soldier);
        }

        /// <summary>Somebody they stand by: a player whose community they are at peace with, or one of the friendly people (never a raider).</summary>
        private static bool Stands(Band b, EntityAlive who)
        {
            EntityPlayer pl = who as EntityPlayer;
            if (pl != null) using (ScRegistry.Use(pl)) return b.Trust >= 0;
            return ScNpc.IsFramework(who) && !ScXnpc.IsRaider(who);
        }

        // ------------------------------------------------------------------ walking with a player ----

        /// <summary>The player a patrol walks with, in the game now (this machine's own for the empty id), or null.</summary>
        private static EntityPlayer WalkPlayer(Band b)
        {
            if (!b.Walking) return null;
            if (b.WalkFor.Length > 0) return ScPlayers.ById(b.WalkFor);
            EntityPlayerLocal lp = ScCommunity.LocalPlayer;
            return lp != null && ScPlayers.IdOf(lp).Length == 0 ? lp : null;
        }

        private static string WalkerName(Band b)
        {
            EntityPlayer p = WalkPlayer(b);
            return p != null ? p.PlayerDisplayName : "a player who is away";
        }

        /// <summary>Does this patrol walk with this player?</summary>
        internal static bool WalksWith(Band b, EntityPlayer player) { return b != null && player != null && b.Walking && ReferenceEquals(WalkPlayer(b), player); }

        /// <summary>How many patrol soldiers are out walking with this player (ScPartyCap: they take nobody's place in the party).</summary>
        internal static int WalkersWith(EntityPlayer player)
        {
            if (player == null || !ScRegistry.Loaded) return 0;
            int n = 0;
            foreach (Band b in ScRegistry.Bands)
            {
                if (!WalksWith(b, player)) continue;
                foreach (BandPerson p in ScRegistry.BandPeople) if (p.BandId == b.Id && p.Alive && p.EntityId >= 0) n++;
            }
            return n;
        }

        /// <summary>"Walk with us.": the patrol follows this player from now, for MilitaryPatrolWalkHours game hours. In the player's community's scope.</summary>
        internal static void StartWalk(Band b, EntityPlayer player, string how)
        {
            World w = ScCommunity.World;
            b.WalkUntil = Math.Max(1UL, (w != null ? w.worldTime : 0UL) + (ulong)Math.Max(1, ScConfig.MilitaryPatrolWalkHours) * 1000UL);
            b.WalkFor = ScPlayers.IdOf(player) ?? "";
            b.WalkCid = ScRegistry.CurrentId;
            b.WalkAwaySince = b.WalkBusySince = -1f;
            b.Arrived = false;
            b.Halted = b.Camped = false;
            b.SteeredAt = b.ProgressSince = b.GoalBestAt = -1f;
            b.HasVia = false;
            foreach (BandPerson p in Living(b))
            {
                EntityAlive npc = BodyOf(p);
                if (npc != null && !npc.IsDead()) ScMilOverwatch.Hire(npc, player);
            }
            if (b.Marker != null && ScMarkers.HostOwner() != null) RemoveMarker(b);        // drawn again at the next pass where it still shows (Shown)
            walks++;
            ScRegistry.SaveAtomic();
            ScLog.Out("patrol " + b.Id + " walks with " + player.PlayerDisplayName + " (" + ScRegistry.Current.Label + ") until " + Clock(b.WalkUntil) + " (" + how + ", round MIL6)");
        }

        /// <summary>
        /// One second of a walk (TickBand; every living body in live, pending: bodies still being built). The player gone for long or
        /// in another community, or the time up (after a fight or a talk, WalkBusySeconds at most, and never with a soldier down): it
        /// ends. Else every soldier follows the
        /// player (hired again after a load, the follow order again after another), and one left far behind, unloaded or not out
        /// yet comes again out of sight near them. True: something to save.
        /// </summary>
        private static bool TickWalk(World w, Band b, List<KeyValuePair<BandPerson, EntityAlive>> live, int pending, float t, ulong now, ref int budget)
        {
            EntityPlayer p = WalkPlayer(b);
            bool over = now >= b.WalkUntil;
            bool changed = false;
            if (live.Count > 0)
            {
                b.LastPos = live[0].Value.position;
                b.HasLastPos = true;
                b.At = B(b.LastPos);
            }
            if (p == null)
            {
                if (b.WalkAwaySince < 0f)
                {
                    b.WalkAwaySince = t;
                    foreach (KeyValuePair<BandPerson, EntityAlive> kv in live)
                    {
                        if (ScCommunity.HiredBy(kv.Value) > 0) LetGoOfPlayer(kv.Value);
                        ScEnclavePeople.GuardAt(kv.Value, kv.Value.position, kv.Value.position + kv.Value.GetLookVector() * 4f);
                    }
                }
                if (!over && t - b.WalkAwaySince < WalkAwaySeconds) return changed;
                EndWalk(b, over ? "its time ran out with its player away" : "its player is away", false);
                return true;
            }
            b.WalkAwaySince = -1f;
            if (!ScPlayers.InCommunity(p, b.WalkCid)) { EndWalk(b, p.PlayerDisplayName + " is of another community now", false); return true; }
            if (live.Count == 0) b.At = B(p.position);
            bool down = false;
            foreach (KeyValuePair<BandPerson, EntityAlive> kv in live) if (ScDowned.IsDown(kv.Value)) down = true;
            if (!over) b.WalkBusySince = -1f;
            else if (!down)
            {
                // a horde night or a zombie nobody reaches never keeps them (review L1); the clock runs on while one lies down
                bool busy = Fighting(live) || InTalk(b, live);
                if (busy && (b.WalkBusySince < 0f || t < b.WalkBusySince)) b.WalkBusySince = t;
                if (!busy || t - b.WalkBusySince >= WalkBusySeconds)
                {
                    EndWalk(b, busy ? "its time is up (a fight or a talk went on for " + Mathf.RoundToInt(t - b.WalkBusySince) + " s)" : "its time is up", true);
                    return true;
                }
            }
            foreach (KeyValuePair<BandPerson, EntityAlive> kv in live)
            {
                EntityAlive npc = kv.Value;
                if (ScDowned.IsDown(npc) || p.IsDead()) continue;
                if (ScRunners.XZ(npc.position, p.position) > ScConfig.BandDespawnRange && !ScEnclavePeople.SeenByAny(w, npc.position))
                {
                    Record(kv.Key, npc);
                    Remove(kv.Key, npc);              // left behind: again near the player, below
                    changed = true;
                    continue;
                }
                if (ScCommunity.HiredBy(npc) != p.entityId) { ScMilOverwatch.Hire(npc, p); continue; }
                // "no other orders" (the brief): whatever set one (a spoken "stay", the order wheel), they follow again
                if (EntityUtilities.GetCurrentOrder(npc.entityId) == EntityUtilities.Orders.Follow || HasTarget(npc)) continue;
                npc.Buffs.RemoveBuff("buffOrderGuard");
                npc.Buffs.SetCustomVar("CurrentOrder", (float)EntityUtilities.Orders.Follow);
                ScNpc.SetLeaderAndOwner(npc.entityId, p.entityId);
            }
            if (over || pending > 0 || budget <= 0 || p.IsDead() || t < b.NoSpawnUntil || HoldsBack(w, b, p)) return changed;
            bool missing = !b.PeopleMade;
            foreach (BandPerson q in Living(b)) if (q.EntityId < 0 && q.SpawnFailures < ScEnclavePeople.MaxSpawnFailures) missing = true;
            Vector3 at;
            if (!missing || !WalkSpot(w, p, out at)) return changed;
            if (SpawnNext(w, b, at, Vector3.forward, true)) { budget--; changed = true; }
            return changed;
        }

        /// <summary>A spot near the walk's player for one who is not with them: out of every player's sight, loose settled ground (as an ally's fighter comes).</summary>
        private static bool WalkSpot(World w, EntityPlayer player, out Vector3 pos)
        {
            pos = Vector3.zero;
            GameRandom r = w.GetGameRandom();
            if (r == null) return false;
            float min = Mathf.Max(5f, ScConfig.EnclaveCallSpawnMin), max = Mathf.Max(min, ScConfig.EnclaveCallSpawnMax);
            for (int i = 0; i < WalkSpotTries; i++)
            {
                Vector3 at = player.position + Quaternion.Euler(0f, r.RandomFloat * 360f, 0f) * Vector3.forward * (min + r.RandomFloat * (max - min)), q;
                if (!ScBaseAttack.LooseSpot(w, at, player.position.y, min * 0.8f, out q)) continue;
                if (ScEnclavePeople.SeenByAny(w, q) || !ScRunners.Settled(w, q)) continue;
                pos = q;
                return true;
            }
            return false;
        }

        /// <summary>A soldier's hire ended and the body a band's again: no leader, not kept by the world (Dynamic; the veto stands).</summary>
        private static void LetGoOfPlayer(EntityAlive npc)
        {
            try
            {
                ScMilOverwatch.Unhire(npc);
                npc.Buffs.RemoveCustomVar("Persist");
                npc.SetSpawnerSource(EnumSpawnerSource.Dynamic);
            }
            catch (Exception e) { ScLog.Once("patrol-letgo", e); }
        }

        /// <summary>
        /// The walk is over: the soldiers let go of the player and stand; the patrol's road starts again where they are - round a home
        /// zone when one lies between - toward the building it was heading for, with its days counted from now. say: one of them says
        /// so (sol.pt.walkend) and the player is told.
        /// </summary>
        internal static void EndWalk(Band b, string cause, bool say)
        {
            EntityPlayer p = WalkPlayer(b);
            World w = ScCommunity.World;
            ulong now = w != null ? w.worldTime : 0UL;
            b.WalkUntil = 0UL;
            b.WalkFor = "";
            b.WalkCid = -1;
            b.WalkAwaySince = b.WalkBusySince = -1f;
            EntityAlive speaker = null;
            foreach (BandPerson q in Living(b))
            {
                EntityAlive npc = BodyOf(q);
                if (npc == null || npc.IsDead()) continue;
                if (ScCommunity.HiredBy(npc) > 0) LetGoOfPlayer(npc);
                ScCommunity.DropPath(npc);
                ScEnclavePeople.GuardAt(npc, npc.position, npc.position + npc.GetLookVector() * 4f);
                if (speaker == null || q.IsLeader) speaker = npc;
            }
            b.Halted = b.Camped = false;
            b.SteeredAt = b.ProgressSince = b.GoalBestAt = -1f;
            b.HasVia = false;
            b.Depart = now;
            b.StartDay = ScEncRequests.Now;
            Replan(b, speaker != null ? speaker.position : V(b.At), now);
            foreach (CommunityState cs in ScCommunities.All)
            {
                Vector3 via;
                using (ScRegistry.Use(cs.Id)) if (!Bend(V(b.At), V(b.ToAt), out via)) continue;
                b.Via = B(OnHeightmap(via));
                b.HasVia = true;
                break;
            }
            if (say && speaker != null) ScMilPatrol.Say(speaker, ScMilPatrol.WalkEnd, p);
            if (say && p != null) ScCommunity.TellKey(p, "scPatrolWalkOver", "");
            ScRegistry.SaveAtomic();
            ScLog.Out("patrol " + b.Id + " walks with nobody any more (" + cause + ") - back to its road for " + b.ToName + ", " + Mathf.RoundToInt(RouteLength(b)) + " m (round MIL6)");
        }

        // ------------------------------------------------------------------ a soldier killed ----

        /// <summary>
        /// Died, for a patrol. cid, name: the player behind it and their community - they or somebody of theirs killed the soldier, or
        /// their hit took the soldier down (BandPerson.FellCid) - or -1. That community loses MilitaryPatrolKillRep reputation and
        /// GRANITE closes the channel MilitaryFreezeDays days - the patrol's first kill by that community only; on a walk, killed by
        /// anybody else, the community they walk with loses MilitaryPatrolLostRep. Anything else costs nothing.
        /// </summary>
        private static void PatrolLoss(Band b, int cid, string name)
        {
            try
            {
                CommunityState cs = cid >= 0 ? ScCommunities.ById(cid) : null;
                if (cs != null)
                {
                    BandRel r = b.Rels.Get(cid);
                    if (!r.Billed)
                    {
                        r.Billed = true;
                        if (!cs.Personal && ScConfig.Military)
                            using (ScRegistry.Use(cid))
                            {
                                ScMilitary.AddRep(-Math.Max(0, ScConfig.MilitaryPatrolKillRep), "scMilWhyPatrolKilled", "a patrol soldier killed by " + name);
                                ScMilitary.Freeze(ScConfig.MilitaryFreezeDays, "a patrol soldier killed by " + name);
                            }
                    }
                }
                if (!b.Walking || (cid >= 0 && cid == b.WalkCid)) return;
                CommunityState with = ScCommunities.ById(b.WalkCid);
                if (with == null || with.Personal || !ScConfig.Military || ScConfig.MilitaryPatrolLostRep <= 0) return;
                soldiersLost++;
                using (ScRegistry.Use(with.Id)) ScMilitary.AddRep(-ScConfig.MilitaryPatrolLostRep, "scMilWhyPatrolLost", "a patrol soldier lost while walking with " + WalkerName(b));
            }
            catch (Exception e) { ScLog.Once("patrol-loss", e); }
        }

        /// <summary>sc mil's line: the patrols out and this session's counters.</summary>
        internal static string PatrolLine()
        {
            return "patrols: " + PatrolCount() + " of " + ScConfig.MilitaryPatrolMax + " on the map" + (PatrolsOn ? "" : " (OFF)") + ", " + patrolsMade + " set out, " + helped + " time(s) they helped, "
                   + walks + " walk(s), " + soldiersLost + " lost on one (sc mil patrol for more)";
        }

        // ------------------------------------------------------------------ what they have seen ----

        /// <summary>
        /// "What have you seen?", in the asking community's scope: the nearest infestation, raider band on the road or enclave within
        /// MilitaryPatrolSeenRange meters of the patrol that the community does not know is known from now, with its marker. What it is
        /// (ScMilPatrol's kinds), its name and place; 0: nothing unknown there. A crew holed up for a favor stays the favor's.
        /// </summary>
        internal static int TellSeen(Band patrol, Vector3 from, EntityPlayer asker, out string name, out Vector3 at)
        {
            name = null;
            at = Vector3.zero;
            float best = ScConfig.MilitaryPatrolSeenRange;
            Infestation inf = null;
            Band raiders = null;
            Enclave enc = null;
            foreach (Infestation x in ScInfestations.All)
            {
                if (x == null || x.Known) continue;
                Vector3 c = new Vector3(x.Poi.x + x.Size.x * 0.5f, x.Poi.y, x.Poi.z + x.Size.z * 0.5f);
                float d = ScRunners.XZ(from, c);
                if (d < best) { best = d; inf = x; at = c; }
            }
            foreach (Band x in ScRegistry.Bands)
            {
                if (!x.IsRaiders || x.Holed || x.IsEvent || x.Arrived || x.Known || !Enabled(x)) continue;
                Vector3 c = Where(x);
                float d = ScRunners.XZ(from, c);
                if (d < best) { best = d; raiders = x; inf = null; at = c; }
            }
            foreach (Enclave x in ScEnclaves.All)
            {
                if (x == null || x.Lost || x.Known) continue;
                float d = ScRunners.XZ(from, x.Centre);
                if (d < best) { best = d; enc = x; raiders = null; inf = null; at = x.Centre; }
            }
            if (enc != null) { name = enc.Name; ScEnclaves.SetKnown(enc, true, asker); return ScMilPatrol.KindEnclave; }
            if (raiders != null)
            {
                name = DestText(raiders);
                MarkSeen(raiders);
                return ScMilPatrol.KindRaiders;
            }
            if (inf == null) return 0;
            name = inf.PoiName;
            ScInfestations.SetKnown(inf, true, asker);
            return ScMilPatrol.KindInfest;
        }

        /// <summary>A band somebody told the community in scope of: known from now, with its marker.</summary>
        internal static void MarkSeen(Band b)
        {
            b.Known = true;
            b.KnownDay = ScCommunity.Today;
            AddMarker(b, ScMarkers.HostOwner());
        }

        // ------------------------------------------------------------------ the console ----

        private static Band PatrolArg(List<string> p, int at, EntityPlayer me)
        {
            int id;
            if (p.Count > at && int.TryParse(p[at], out id))
            {
                Band x = ById(id);
                return x != null && x.IsPatrol ? x : null;
            }
            Band best = null;
            float bd = float.MaxValue;
            foreach (Band b in ScRegistry.Bands)
            {
                if (!b.IsPatrol) continue;
                float d = me != null ? ScRunners.XZ(Where(b), me.position) : 0f;
                if (best == null || d < bd) { best = b; bd = d; }
            }
            return best;
        }

        /// <summary>
        /// sc mil patrol [status | spawn [ghillie] | roll | here [id] | go [id] [hours] | walk [id] | back [id] | end [id|all] | reset | gear]:
        /// the patrols; one walking past you now (with a marksman); the day's roll now; one brought 140 m from you; one moved on along
        /// its road; one walking with you (free, no wait); sent back; taken off the map; your community may ask, be given supplies and
        /// walk again; the soldiers' gear pools in this game. id: none, the nearest.
        /// </summary>
        internal static void PatrolCommand(List<string> p, Action<string> output, EntityPlayer me)
        {
            string a = p.Count > 2 ? p[2].ToLowerInvariant() : "status";
            World w = ScCommunity.World;
            if (w == null) { output("[SC] no world"); return; }
            ulong now = w.worldTime;
            switch (a)
            {
                case "status":
                {
                    output("[SC] " + PatrolCount() + " patrol(s) on the map (MilitaryPatrolMax " + ScConfig.MilitaryPatrolMax + "; " + (PatrolsOn ? Pct(ScConfig.MilitaryPatrolDailyChance) + " a day" : "OFF")
                           + "); this session: " + patrolsMade + " set out, " + helped + " time(s) they helped, " + walks + " walk(s), " + soldiersLost + " lost on one; " + ScMilSoldier.Counters());
                    foreach (Band b in ScRegistry.Bands)
                    {
                        if (!b.IsPatrol) continue;
                        output("[SC]   " + Line(b, me, now));
                        BandRel r = b.Rels.Peek(ScRegistry.CurrentId) ?? ScRelations.NoBand;
                        output("[SC]     " + ScRegistry.Current.Label + ": " + (r.Trust < 0 ? "against you" : "at peace") + (r.Asked ? ", asked what they've seen" : "") + (r.Spared ? ", supplies given" : "")
                               + (r.Billed ? ", one of them killed" : ""));
                        foreach (BandPerson q in PeopleOf(b))
                            output("[SC]     bp" + q.Id + " " + q.Name + (q.IsLeader ? " (leader)" : "") + (q.Alive ? "" : " DEAD") + ", " + q.Who.Class + ", stars " + ScMilSoldier.StarsText(q.Who)
                                   + ", " + (q.Who.Loadout != null ? q.Who.Loadout.Ranged + " + " + q.Who.Loadout.Melee : "no pair") + ", " + (q.Who.Look != null ? string.Join(" ", q.Who.Look.Gear).Trim() : "no look")
                                   + ", health " + Pct(q.Health) + (q.EntityId >= 0 ? ", entity " + q.EntityId : ""));
                    }
                    ulong ready = ScMilitary.Clock(ScRegistry.Community, ScMilPatrol.WalkClock);
                    output("[SC]   walk with us: " + (ready > now ? "again in " + ScMilitary.HoursUntil(ready) + " h" : "ready") + "; settings: " + ScConfig.MilitaryPatrolLine());
                    return;
                }
                case "gear":
                    foreach (string line in ScMilSoldier.Describe()) output("[SC] " + line);
                    return;
                case "roll":
                    output("[SC] " + DailyPatrols(me, true));
                    return;
                case "spawn":
                    if (me == null) { output("[SC] sc mil patrol spawn needs a player in the world"); return; }
                    output("[SC] " + ConsoleSpawn(w, me, Band.Patrol, false, p.Count > 3 && p[3].Equals("ghillie", StringComparison.OrdinalIgnoreCase)));
                    return;
                case "reset":
                {
                    foreach (Band b in ScRegistry.Bands)
                    {
                        BandRel r = b.IsPatrol ? b.Rels.Peek(ScRegistry.CurrentId) : null;
                        if (r != null) r.Asked = r.Spared = r.Billed = false;
                    }
                    ScRegistry.Community.Mil.Clocks.Remove(ScMilPatrol.WalkClock);
                    ScRegistry.SaveAtomic();
                    output("[SC] " + ScRegistry.Current.Label + " may ask every patrol again, be given supplies again and have one walk with it now");
                    return;
                }
                case "end":
                    if (p.Count > 3 && p[3].Equals("all", StringComparison.OrdinalIgnoreCase))
                    {
                        int n = 0;
                        foreach (Band b in ScRegistry.Bands.ToArray()) if (b.IsPatrol) { if (b.Walking) EndWalk(b, "the console", false); End(b, "the console"); n++; }
                        output("[SC] " + n + " patrol(s) taken off the map");
                        return;
                    }
                    break;
                case "here": case "go": case "walk": case "back": break;
                default:
                    output("[SC] usage: sc mil patrol [status | spawn [ghillie] | roll | here [id] | go [id] [hours] | walk [id] | back [id] | end [id|all] | reset | gear]");
                    return;
            }
            Band one = PatrolArg(p, 3, me);
            if (one == null) { output("[SC] no such patrol (sc mil patrol spawn)"); return; }
            switch (a)
            {
                case "end":
                    if (one.Walking) EndWalk(one, "the console", false);
                    End(one, "the console");
                    output("[SC] patrol " + one.Id + " taken off the map");
                    return;
                case "here":
                    if (me == null) { output("[SC] sc mil patrol here needs a player in the world"); return; }
                    if (one.Walking) EndWalk(one, "the console", false);
                    output("[SC] patrol " + one.Id + ": " + Here(w, me, one, "the console"));
                    return;
                case "go":
                {
                    float hours;
                    if (p.Count <= 4 || !float.TryParse(p[4], NumberStyles.Float, CultureInfo.InvariantCulture, out hours)) hours = 1f;
                    if (one.Walking) EndWalk(one, "the console", false);
                    output("[SC] " + Advance(w, one, Mathf.Clamp(hours, 0.1f, 240f)));
                    return;
                }
                case "walk":
                    if (me == null) { output("[SC] sc mil patrol walk needs a player in the world"); return; }
                    if (one.Trust < 0) { output("[SC] patrol " + one.Id + " is against you"); return; }
                    if (one.Walking) EndWalk(one, "the console", false);
                    StartWalk(one, me, "the console: free, no clock");
                    output("[SC] patrol " + one.Id + " walks with you until " + Clock(one.WalkUntil) + " (free, no clock)" + (BodiesOut(one) == 0 ? " - its soldiers come out of sight near you" : ""));
                    return;
                case "back":
                    if (!one.Walking) { output("[SC] patrol " + one.Id + " walks with nobody"); return; }
                    EndWalk(one, "the console", true);
                    output("[SC] patrol " + one.Id + " goes back to its road");
                    return;
            }
        }
    }
}
#endif
