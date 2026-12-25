#if SC_V34
using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>Round EV1 (ScEvents): some of the people of a random event.</summary>
    public sealed partial class Band
    {
        /// <summary>The running event these people belong to (ScEvents.Run.Id); 0: a band on the road. Such a band is never saved.</summary>
        public int EventId;
        public bool IsEvent { get { return EventId > 0; } }
        /// <summary>Which of the event's people they are: the name of a person or a group in sc_events.xml.</summary>
        public string Part = "";
        /// <summary>Waiting out of sight with their fire held (ScEvents.Truce).</summary>
        public bool Holding;
        /// <summary>Turned loose on a player: whom they are after (entity id; -1: nobody).</summary>
        public bool Loose;
        public int After = -1;
        /// <summary>Walking off for good (EventLeave): since when (real time; below 0: not).</summary>
        public float LeavingSince = -1f;
        /// <summary>Round EV2: they leave at a run. And running to a player to stay with them (entity id; below 0: not); reached them once.</summary>
        public bool LeavesFast, Reached;
        /// <summary>RunTo: they got no farther and stopped to defend themselves; since when that is looked at, and from where - theirs while they run, the player's while they hold out.</summary>
        public bool HoldsOut;
        public float RunSince;
        public Vector3 RunAt;

        /// <summary>RunTo: with the player now.</summary>
        public bool With { get { return Reached && !HoldsOut; } }
        /// <summary>Not friendly (friendly="false"): a player's first hit turns them, no warnings before (ScEvents.IsRough).</summary>
        public bool Rough;
        public int RunTo = -1;
        /// <summary>Round EV3: told to go somewhere (EventGo): what for (the file's to=; "": nowhere), where, and which way they look there. RunSince, RunAt: since when they get no nearer, and from where.</summary>
        public string GoesFor = "";
        public Vector3 GoesTo, GoesLook;
        /// <summary>Stuck on the way: whether there is one at all (ScBands.GoNotAsked and on).</summary>
        internal int GoAsked;
        /// <summary>Round EV3: let in for the night. The home's doors open for them, its traps spare them, and they do not turn after every player (ScEvents.IsGuest).</summary>
        public bool Guest;
        /// <summary>Round EV3: turned loose outside a home: to the spot before its gate first, then to the one behind it, then at the player; how far each of them is.</summary>
        public Vector3[] Through;
        public readonly Dictionary<int, int> ThroughStep = new Dictionary<int, int>();
        /// <summary>Round EV3: turned loose, and since when none of them has seen a player, or been seen by one (0: not yet looked).</summary>
        public float IdleSince;
    }

    /// <summary>
    /// Round EV1 (2026-12-24; research/events): the bands' side of a random event (ScEvents). An event's people are a band as any -
    /// never written with a chunk, off every path that hires, recruits or trusts a stranger, fighting at will - with these
    /// differences, each a hook in ScBands.cs:
    ///   - nobody travels and nothing is saved: the event makes them where it wants them, one at a time (EventPerson), and ends
    ///     them; a world closed in the middle of an event forgets it;
    ///   - they are on no map and nobody is told of them (no marker, no "raiders on the road", no "one of them died");
    ///   - people waiting in ambush hold their fire (Holding: ScEvents.Truce keeps them and everybody on the player's side from
    ///     being enemies) until the event turns them loose (EventLoose): then they run at the player, seen or not (the AI
    ///     package SCEvent, UaiEvents.cs);
    ///   - a hit or a death goes to the event (ScEvents.OnHit, OnDied).
    /// Host only, main thread.
    /// </summary>
    public static partial class ScBands
    {
        internal const string EventPackage = "SCEvent";
        /// <summary>People turned loose look for another player within this of them when theirs is dead or gone.</summary>
        private const float LooseRange = 120f;
        /// <summary>Somebody walking off gets a new step this often (real seconds), and goes once nobody sees them, after LeaveMin; LeaveMax at most.</summary>
        private const float LeaveStep = 5f, LeaveMin = 6f, LeaveMax = 300f;

        private static int EventBandCount()
        {
            int n = 0;
            foreach (Band b in ScRegistry.Bands) if (b.IsEvent) n++;
            return n;
        }

        /// <summary>A band for one part of an event: nobody in it yet.</summary>
        internal static Band NewEvent(int eventId, string part, string kind, Vector3 at)
        {
            World w = ScCommunity.World;
            Vector3i p = B(at);
            int day = ScEncRequests.Now;
            var b = new Band
            {
                Id = ++ScRegistry.Community.NextBandId, Kind = kind, Size = 0, From = p, To = p, ToAt = p, At = p, Via = p,
                Depart = w != null ? w.worldTime : 0UL, StartDay = day, Seed = SeedFor(w, day, "event:" + eventId + ":" + part), PeopleMade = true,
                EventId = eventId, Part = part ?? ""
            };
            ScRegistry.Bands.Add(b);
            return b;
        }

        /// <summary>
        /// One more of an event's people, at a spot, facing a point: a body of the class, their record as any band's person
        /// (Capture, Dress), standing guard there. name: theirs for good (null: a rolled one). Null: no body could be made.
        /// </summary>
        internal static EntityAlive EventPerson(World w, Band b, int cls, Vector3 spot, Vector3 look, Look wears, Loadout carries, string name)
        {
            if (w == null || b == null || !ScCommunity.ClassExists(cls)) return null;
            Vector3 d = look - spot;
            float yaw = Yaw(d);
            EntityAlive npc;
            try
            {
                npc = ScSpawn.Create(cls, spot + Nudge, new Vector3(0f, yaw, 0f), wears, carries, null, "event",
                                     ScLoadout.BandWho(b.Id, ScRegistry.Community.NextBandPersonId + 1));
                if (npc == null) { ScLog.Once("event-create-" + cls, "event: the factory made no body of class " + cls); return null; }
                if (!string.IsNullOrEmpty(name)) { ScStreamerNames.Keep(npc); ScNpc.SetName(npc, name, ""); }
                ScEvents.Enroll(npc, b);                 // before the spawn: the marks go out with the body, and nobody is an enemy for a moment
                w.SpawnEntityInWorld(npc);
            }
            catch (Exception ex)
            {
                ScLog.Once("event-spawn-" + b.Part, ex);
                return null;
            }
            var p = new BandPerson { BandId = b.Id, Role = LeaderOf(b) == null ? BandPerson.Leader : BandPerson.MemberRole };
            Capture(p, npc);
            Dress(b, p, npc, spot);
            b.Size = PeopleOf(b).Count;
            ScEnclavePeople.GuardAt(npc, spot, d.sqrMagnitude > 0.01f ? look : spot + Vector3.forward);
            EntityPlayer after = b.Loose ? ScPlayers.ByEntity(b.After) : null;
            if (after != null) LooseOne(b, npc, after);            // the others charge already
            return npc;
        }

        /// <summary>The bodies of an event's band that are in the world and alive.</summary>
        internal static List<EntityAlive> EventBodies(Band b)
        {
            var list = new List<EntityAlive>();
            if (b == null) return list;
            foreach (BandPerson p in PeopleOf(b))
            {
                EntityAlive npc = p.Alive ? BodyOf(p) : null;
                if (npc != null && !npc.IsDead()) list.Add(npc);
            }
            return list;
        }

        /// <summary>How many of theirs are alive, a body in the world or not.</summary>
        internal static int EventLiving(Band b) { return b == null ? 0 : Living(b).Count; }

        /// <summary>
        /// One of an event's bands, once a second (TickBand, before anything of the road). Holding: whoever of the player's side a
        /// body has taken as its target is let go. A player it was hit by is the end of the hold (ScEvents.OnHit). Loose: the player
        /// they are after, given again to whoever has no living target; dead or gone, the nearest player near them.
        /// </summary>
        private static void TickEvent(World w, Band b, List<KeyValuePair<BandPerson, EntityAlive>> live, float t)
        {
            if (live.Count == 0) return;
            b.LastPos = live[0].Value.position;
            b.HasLastPos = true;
            b.At = B(b.LastPos);
            foreach (var kv in live)                 // a stray bullet from one of their own: SCore makes whoever hit them last an enemy, truce or not
            {
                EntityAlive npc = kv.Value;
                if (ScEvents.Together(npc, npc.GetRevengeTarget())) npc.SetRevengeTarget(null);
                if (ScEvents.Together(npc, npc.GetAttackTarget())) npc.SetAttackTarget(null, 0);
            }
            if (b.LeavingSince >= 0f) { TickLeaving(w, b, live, t); return; }
            if (b.Holding)
            {
                foreach (var kv in live)
                {
                    EntityAlive npc = kv.Value;
                    EntityPlayer by = KillerPlayer(npc.GetRevengeTarget());
                    if (by != null)          // a blast may have reached several of them: all looked at now, one hit
                    {
                        npc.SetRevengeTarget(null);
                        ScEvents.OnHit(b, npc, by);
                        if (!b.Holding) return;
                        continue;
                    }
                    EntityAlive cur = npc.GetAttackTarget();
                    if (cur != null && !ScEvents.IsAfter(cur, npc)) npc.SetAttackTarget(null, 0);
                }
                return;
            }
            if (b.Guest) foreach (var kv in live) ScCommunity.HoldSleeperLeave(kv.Value);            // a home in a building of the world: 0-XNPCCore would walk them out of it at the first enemy
            if (!b.Loose && b.GoesFor.Length > 0) { TickGo(w, b, live[0].Value, t); return; }
            if (!b.Loose && b.RunTo >= 0) { TickRunTo(w, b, live, t); return; }
            if (!b.Loose) { foreach (var kv in live) if (!b.Guest || ScMilIntro.InTalk(kv.Value)) WatchPlayer(kv.Value); return; }
            if (b.Through != null && AstarManager.Instance != null && live.Exists(q => StepOf(b, q.Value) < 2)) AstarManager.Instance.AddLocation(b.Through[0], 64);
            if (ScEvents.GaveUp(b, live.ConvertAll(q => q.Value), t)) return;                 // round EV3
            EntityPlayer p = ScPlayers.ByEntity(b.After);
            if (p == null || p.IsDead() || !WithinOf(live, p, LooseRange))
            {
                p = null;
                float best = LooseRange;
                foreach (EntityPlayer q in ScPlayers.All)
                {
                    if (q == null || q.IsDead()) continue;
                    float d = ScRunners.XZ(q.position, live[0].Value.position);
                    if (d < best) { best = d; p = q; }
                }
                b.After = p != null ? p.entityId : -1;
                if (p == null) return;
                if (!b.IsRaiders) foreach (var kv in live) { Grudge(kv.Value, p); ScEvents.Enroll(kv.Value, b); }
            }
            if (t < b.NextAssert) return;
            b.NextAssert = t + AssertSeconds;
            foreach (var kv in live)
            {
                EntityAlive cur = kv.Value.GetAttackTarget();
                if (cur == null || cur.IsDead()) kv.Value.SetAttackTarget(p, AttackTargetTicks);
            }
        }

        /// <summary>Somebody standing there turns toward the nearest player who is close: they are waiting for you, not for the horizon.</summary>
        private static void WatchPlayer(EntityAlive npc)
        {
            World w = ScCommunity.World;
            IEntityOrderReceiverSDX o = ScNpc.Orders(npc);
            if (w == null || o == null || npc.GetAttackTarget() != null) return;
            EntityPlayer to = null;
            float best = WatchRange * WatchRange;
            foreach (EntityPlayer p in w.Players.list)
            {
                float d = p != null && !p.IsDead() ? (p.position - npc.position).sqrMagnitude : float.MaxValue;
                if (d < best) { best = d; to = p; }
            }
            if (to == null) return;
            ScNpc.SetGuard(npc, o.GuardPosition, to.position);
            // the Guard task turns them only as it starts, and the game's own turn (SeekYaw) is cut off by it after a few frames
            if (Mathf.Abs(Mathf.DeltaAngle(npc.rotation.y, Yaw(to.position - npc.position))) > WatchTurn) turning[npc.entityId] = to.position;
        }
        private const float WatchRange = 30f, WatchTurn = 25f, TurnSpeed = 130f;
        private static readonly Dictionary<int, Vector3> turning = new Dictionary<int, Vector3>();
        private static readonly List<int> turned = new List<int>();

        /// <summary>Nobody turns any more: the last event is over, or the world is.</summary>
        internal static void TurnNobody() { turning.Clear(); }

        /// <summary>Every frame while an event is on (ScEvents.EveryFrame): whoever turns toward somebody turns a little more.</summary>
        internal static void TurnStep(World w)
        {
            if (turning.Count == 0) return;
            turned.Clear();
            foreach (KeyValuePair<int, Vector3> kv in turning)
            {
                EntityAlive npc = ScNpc.As(ScNpc.Loaded(w, kv.Key));
                float yaw = npc != null ? Yaw(kv.Value - npc.position) : 0f;
                if (npc == null || npc.IsDead() || npc.GetAttackTarget() != null || (npc.moveHelper != null && npc.moveHelper.IsActive)
                    || Mathf.Abs(Mathf.DeltaAngle(npc.rotation.y, yaw)) < 2f) { turned.Add(kv.Key); continue; }
                npc.rotation.y = Mathf.MoveTowardsAngle(npc.rotation.y, yaw, TurnSpeed * Time.deltaTime);
            }
            foreach (int id in turned) turning.Remove(id);
        }

        /// <summary>
        /// An event's people are turned loose on a player: no more truce with the player's side, a grudge against the community
        /// (survivors: raiders are everybody's enemy anyway), the player as their target at once, the run at them (SCEvent), the
        /// fight's markers. In the player's community's scope. How many.
        /// </summary>
        internal static int EventLoose(World w, Band b, EntityPlayer p)
        {
            if (b == null || p == null || b.Loose) return 0;
            b.Holding = false;
            b.Loose = true;
            b.LeavingSince = -1f;
            b.RunTo = -1;
            b.GoesFor = "";
            b.Guest = false;                                            // their doors, their traps: not any more
            b.IdleSince = 0f;
            b.After = p.entityId;
            b.NextAssert = Time.unscaledTime + AssertSeconds;
            if (!b.IsRaiders) b.Trust = -1;
            int n = 0;
            foreach (EntityAlive npc in EventBodies(b))
            {
                LooseOne(b, npc, p);
                n++;
            }
            return n;
        }

        private static void LooseOne(Band b, EntityAlive npc, EntityPlayer p)
        {
            ScEvents.Enroll(npc, b);
            if (!b.IsRaiders) GrudgeCommunity(npc, p);
            AddEventPackage(npc);
            npc.SetAttackTarget(p, AttackTargetTicks);
            int cid;
            ScFightMarkers.Mark(npc, ScPlayers.TryCommunityOf(p, out cid) ? cid : ScRegistry.CurrentId);
        }

        /// <summary>The AI package SCEvent (UaiEvents.cs): the run at a player they do not see, the walk away.</summary>
        private static void AddEventPackage(EntityAlive npc)
        {
            if (npc.AIPackages == null || npc.AIPackages.Contains(EventPackage)) return;
            if (UAI.UAIBase.AIPackages.ContainsKey(EventPackage)) npc.AIPackages.Add(EventPackage);
            else ScLog.Once("no-event-package", "ai_package " + EventPackage + " is not registered - Config/utilityai.xml did not apply (an event's people only fight whom they see, and run where they should walk)");
        }

        /// <summary>
        /// UaiEvents: the player this body runs at without seeing them - one of an event's people turned loose, whose player is
        /// alive, out of their sight and not beside them. Null: nobody (the pack's own moves have the fight).
        /// </summary>
        internal static EntityPlayer ChargeTarget(EntityAlive self)
        {
            BandPerson p = PersonOf(self);
            Band b = p != null ? ById(p.BandId) : null;
            if (b == null || !b.Loose || b.After < 0) return null;
            EntityPlayer t = ScPlayers.ByEntity(b.After);
            if (t == null || t.IsDead()) return null;
            EntityAlive cur = self.GetAttackTarget();
            if (cur != null && !cur.IsDead() && !ReferenceEquals(cur, t) && self.CanSee(cur)) return null;       // somebody else is in the way: that fight first
            // round EV3: through the gate first - somebody they see on the walls does not keep them out there, somebody in the doorway does
            if (b.Through != null && StepOf(b, self) < 2) return (t.position - self.position).sqrMagnitude < ThroughFight * ThroughFight && self.CanSee(t) ? null : t;
            return (t.position - self.position).sqrMagnitude > ChargeNear * ChargeNear && !self.CanSee(t) ? t : null;
        }
        private const float ChargeNear = 4f, ThroughFight = 8f;

        /// <summary>An event's people have had enough: they walk away from a point, and are gone once nobody sees them.</summary>
        internal static void EventLeave(Band b, Vector3 from, bool fast = false)
        {
            if (b == null || b.Loose || b.LeavingSince >= 0f) return;
            b.LeavingSince = Time.unscaledTime;
            b.LeavesFast = fast;
            b.RunTo = -1;
            b.SteeredAt = -1f;
            b.Via = B(from);
            foreach (EntityAlive npc in EventBodies(b)) AddEventPackage(npc);
        }

        /// <summary>A player talks to one of an event's people: if they were walking, they stop where they are, at once.</summary>
        internal static void EventStay(EntityAlive npc, EntityPlayer p)
        {
            BandPerson who = PersonOf(npc);
            Band b = who != null ? ById(who.BandId) : null;
            if (b == null || p == null || (b.LeavingSince < 0f && b.RunTo < 0 && b.GoesFor.Length == 0)) return;
            b.RunTo = -1;
            ScEnclavePeople.GuardAt(npc, npc.position, p.position);
            if (npc.getNavigator() != null) npc.getNavigator().clearPath();
            if (npc.moveHelper != null) npc.moveHelper.Stop();
            turning[npc.entityId] = p.position;
        }

        /// <summary>UaiEvents: where one of an event's people who leaves walks to next (the Guard order alone would have them run). False: they do not leave, or are there.</summary>
        internal static bool WalkOffTo(EntityAlive self, out Vector3 to) { bool fast; return WalkOffTo(self, out to, out fast); }

        internal static bool WalkOffTo(EntityAlive self, out Vector3 to, out bool fast)
        {
            to = Vector3.zero;
            fast = false;
            BandPerson p = PersonOf(self);
            Band b = p != null ? ById(p.BandId) : null;
            if (b != null && b.GoesFor.Length > 0 && !b.Loose && b.LeavingSince < 0f)                     // round EV3
            {
                to = b.GoesTo;
                fast = b.LeavesFast;
                return ScRunners.XZ(self.position, to) > GoNear && !ScMilIntro.InTalk(self);
            }
            IEntityOrderReceiverSDX o = b != null && b.LeavingSince >= 0f ? ScNpc.Orders(self) : null;
            if (o == null) return false;
            to = o.GuardPosition;
            fast = b.LeavesFast;
            return ScRunners.XZ(self.position, to) > 1.2f;
        }

        // ------------------------------------------------------------------ round EV3: going somewhere, and through a gate ----

        /// <summary>There: this near. No nearer for GoStuck seconds: put there if there is a way and nobody sees it; else, after GoGiveUp, they stay where they are.</summary>
        private const float GoNear = 0.9f, GoStuck = 8f, GoGiveUp = 25f;

        /// <summary>One of an event's persons walks to a spot and stands there, looking at a point. what: for the hook arrived. False: they fight, or leave.</summary>
        internal static bool EventGo(Band b, Vector3 to, Vector3 look, string what, bool fast)
        {
            List<EntityAlive> who = EventBodies(b);
            if (who.Count == 0 || b.Loose || b.LeavingSince >= 0f || string.IsNullOrEmpty(what)) return false;
            b.Holding = false;
            b.RunTo = -1;
            b.GoesFor = what;
            b.GoesTo = to;
            b.GoesLook = look;
            b.GoAsked = GoNotAsked;
            b.LeavesFast = fast;
            b.RunAt = who[0].position;
            b.RunSince = Time.unscaledTime + 3f;                       // the first seconds go into finding the way
            foreach (EntityAlive npc in who) { ScEvents.Enroll(npc, b); AddEventPackage(npc); }
            return true;
        }

        private static void TickGo(World w, Band b, EntityAlive npc, float t)
        {
            if (GameManager.Instance.IsPaused()) { b.RunSince = t; return; }
            if (ScMilIntro.InTalk(npc)) { WatchPlayer(npc); b.RunSince = t; return; }             // stopped for that (EventStay); they go on afterwards
            if (ScRunners.XZ(npc.position, b.GoesTo) <= GoNear + 0.4f && Mathf.Abs(npc.position.y - b.GoesTo.y) < 2f) { There(b, npc, true); return; }
            ScEnclavePeople.GuardAt(npc, b.GoesTo, b.GoesLook);
            if (AstarManager.Instance != null) AstarManager.Instance.AddLocationLine(npc.position, b.GoesTo, 64);
            if (ScRunners.XZ(npc.position, b.RunAt) > 1f || InFight(npc)) { b.RunAt = npc.position; b.RunSince = t; b.GoAsked = GoNotAsked; return; }
            if (t - b.RunSince < GoStuck) return;
            if (b.GoesFor == ScEvents.Out) { There(b, npc, false); return; }                      // on their way out of here: they are gone once nobody sees them
            if (b.GoAsked == GoNotAsked)
            {
                if (!ScEventGate.OnGrid(npc.position, b.GoesTo) && t - b.RunSince < GoGiveUp) { ScEvents.KeepGrid(b); return; }      // it is being made
                b.GoAsked = GoAsking;
                Vector3 to = b.GoesTo;
                ScEvents.CanWalk(b, npc, to, ok => { if (b.GoAsked == GoAsking && b.GoesTo == to) b.GoAsked = ok ? GoCan : GoCannot; });
            }
            if (b.GoAsked == GoAsking) return;
            if (b.GoAsked == GoCannot)                                                            // a door that is shut to them, a wall: they stay where they are
            {
                ScLog.Out("event " + b.EventId + ": " + npc.EntityName + " finds no way from " + World.worldToBlockPos(npc.position) + " to " + World.worldToBlockPos(b.GoesTo) + " (" + b.GoesFor + ")");
                There(b, npc, false);
            }
            else if (!ScEventSpots.Seen(w, npc.position) && !ScEventSpots.Seen(w, b.GoesTo))
            {
                ScLog.Out("event " + b.EventId + ": " + npc.EntityName + " got no farther at " + World.worldToBlockPos(npc.position) + " - put where they were going (" + b.GoesFor + "), unseen");
                ScCommunity.DropPath(npc);
                npc.SetPosition(b.GoesTo, true);
                There(b, npc, true);
            }
            else if (t - b.RunSince > GoGiveUp)
            {
                ScLog.Out("event " + b.EventId + ": " + npc.EntityName + " gets no farther at " + World.worldToBlockPos(npc.position) + " on the way to " + World.worldToBlockPos(b.GoesTo) + " (" + b.GoesFor + ")");
                There(b, npc, false);
            }
        }

        /// <summary>Somebody is near enough to matter: 0-XNPCCore's people keep a target 45 m off as well, through walls.</summary>
        internal static bool InFight(EntityAlive npc)
        {
            EntityAlive foe = npc.GetAttackTarget();
            return foe != null && !foe.IsDead() && (foe.position - npc.position).sqrMagnitude < FightRange * FightRange;
        }
        private const float FightRange = 20f;

        private static void There(Band b, EntityAlive npc, bool there)
        {
            string what = b.GoesFor;
            b.GoesFor = "";
            ScCommunity.DropPath(npc);
            ScEnclavePeople.GuardAt(npc, there ? b.GoesTo : npc.position, b.GoesLook);
            turning[npc.entityId] = b.GoesLook;
            ScEvents.OnThere(b, npc, what, there);
        }
        private const int GoNotAsked = 0, GoAsking = 1, GoCan = 2, GoCannot = 3;

        private static int StepOf(Band b, EntityAlive npc) { int s; return b.ThroughStep.TryGetValue(npc.entityId, out s) ? s : 0; }

        /// <summary>UaiEvents: where somebody turned loose runs to now - through the gate, one spot after the other, then at the player they are after.</summary>
        internal static Vector3 ChargeAim(EntityAlive self, EntityPlayer t)
        {
            BandPerson p = PersonOf(self);
            Band b = p != null ? ById(p.BandId) : null;
            if (b == null || b.Through == null) return t.position;
            int s = StepOf(b, self);
            if (s < 2 && ScRunners.XZ(self.position, b.Through[s]) < 1.6f && Mathf.Abs(self.position.y - b.Through[s].y) < 2.5f) b.ThroughStep[self.entityId] = ++s;
            return s < 2 ? b.Through[s] : t.position;
        }

        // ------------------------------------------------------------------ round EV2: running to a player ----

        /// <summary>Told to run to somebody: near them they stop; when the player has moved on farther than this, they run again.</summary>
        private const float RunNear = 3.5f, RunAgain = 9f, RunStuck = 6f, RunMoved = 3f, RunHoldOut = 8f, RunRetry = 20f;

        /// <summary>They run (again), from where they are.</summary>
        private static void Off(Band b, EntityAlive npc, float t)
        {
            b.Reached = b.HoldsOut = false;
            b.RunAt = npc != null ? npc.position : Vector3.zero;
            b.RunSince = t;
        }

        /// <summary>An event's people run to a player and stay with them. False: they fight or leave, or run to them already.</summary>
        internal static bool EventRunTo(Band b, EntityPlayer p)
        {
            if (b == null || p == null || b.Loose || b.LeavingSince >= 0f || b.RunTo == p.entityId) return false;
            b.Holding = false;
            b.RunTo = p.entityId;
            List<EntityAlive> who = EventBodies(b);
            Off(b, who.Count > 0 ? who[0] : null, Time.unscaledTime + RunStuck);            // the first seconds go into getting ready and finding the way
            foreach (EntityAlive npc in who) { ScEvents.Enroll(npc, b); AddEventPackage(npc); }
            TickRunTo(ScCommunity.World, b, Pairs(b), Time.unscaledTime);
            return true;
        }

        private static List<KeyValuePair<BandPerson, EntityAlive>> Pairs(Band b)
        {
            var l = new List<KeyValuePair<BandPerson, EntityAlive>>();
            foreach (EntityAlive npc in EventBodies(b)) l.Add(new KeyValuePair<BandPerson, EntityAlive>(PersonOf(npc), npc));
            return l;
        }

        /// <summary>UaiEvents: the player this body runs to now. Null: nobody, or it is with them.</summary>
        internal static EntityPlayer RunTarget(EntityAlive self)
        {
            BandPerson p = PersonOf(self);
            Band b = p != null ? ById(p.BandId) : null;
            if (b == null || b.RunTo < 0 || b.Loose || b.LeavingSince >= 0f) return null;
            EntityPlayer t = ScPlayers.ByEntity(b.RunTo);
            if (t == null || t.IsDead()) return null;
            return !b.HoldsOut && ScRunners.XZ(t.position, self.position) > (b.Reached ? RunAgain : RunNear) ? t : null;      // up on a roof counts as there: from below it they fight
        }

        /// <summary>
        /// Once a second while they run or stay with somebody: the ground between is on the path grid (it ends 38 m from a player), and they
        /// guard where they are - the order would walk them back to where they came from. On one spot for RunStuck seconds (a closed door, a
        /// ledge): they hold out there and defend themselves, and try again once the player has moved, or after RunRetry seconds.
        /// </summary>
        private static void TickRunTo(World w, Band b, List<KeyValuePair<BandPerson, EntityAlive>> live, float t)
        {
            if (GameManager.Instance.IsPaused()) { b.RunSince = t; return; }              // a pause is no standing still
            EntityPlayer p = ScPlayers.ByEntity(b.RunTo);
            if (p == null || p.IsDead())
            {
                b.RunTo = -1;
                foreach (EntityPlayer q in ScPlayers.All) if (q != null && !q.IsDead() && WithinOf(live, q, LooseRange)) { b.RunTo = q.entityId; p = q; break; }
                if (b.RunTo < 0) return;
                Off(b, null, t);
            }
            foreach (var kv in live)
            {
                EntityAlive npc = kv.Value;
                float d = ScRunners.XZ(p.position, npc.position), since = t - b.RunSince;
                if (d <= RunNear) { b.Reached = true; b.HoldsOut = false; }
                else if (b.HoldsOut ? since > RunRetry || (since > RunHoldOut && ScRunners.XZ(p.position, b.RunAt) > RunMoved) : b.Reached && d > RunAgain) Off(b, npc, t);
                if (!b.Reached)
                {
                    if (ScRunners.XZ(npc.position, b.RunAt) > RunMoved) { b.RunAt = npc.position; b.RunSince = t; }
                    else if (t - b.RunSince > RunStuck) { b.Reached = b.HoldsOut = true; b.RunAt = p.position; b.RunSince = t; }
                    if (AstarManager.Instance != null) AstarManager.Instance.AddLocationLine(npc.position, p.position, 64);
                }
                ScEnclavePeople.GuardAt(npc, npc.position, p.position);
            }
        }

        private static void TickLeaving(World w, Band b, List<KeyValuePair<BandPerson, EntityAlive>> live, float t)
        {
            float gone = t - b.LeavingSince;
            bool step = b.SteeredAt < 0f || t - b.SteeredAt >= LeaveStep;
            if (step) b.SteeredAt = t;
            foreach (var kv in live)
            {
                EntityAlive npc = kv.Value;
                if (ScMilIntro.InTalk(npc))          // somebody talks to them again: they stopped for that (EventStay), and go on afterwards
                {
                    WatchPlayer(npc);
                    b.SteeredAt = -1f;
                    b.LeavingSince = Mathf.Max(b.LeavingSince, t - LeaveMin + 2f);
                    continue;
                }
                if (gone >= LeaveMax || (gone >= LeaveMin && !ScEventSpots.Seen(w, npc.position))) { Remove(kv.Key, npc); continue; }
                if (!step) continue;
                Vector3 d = npc.position - V(b.Via), at;
                d.y = 0f;
                if (d.sqrMagnitude < 1f) d = Vector3.forward;
                if (ScEnclaveDeals.StepToward(w, npc.position, npc.position + d.normalized * 40f, out at)) ScEnclavePeople.GuardAt(npc, at, at + d.normalized * 4f);
            }
        }

        /// <summary>One of them slips away for good (nobody sees it).</summary>
        internal static void EventDrop(Band b, EntityAlive npc)
        {
            BandPerson p = PersonOf(npc);
            if (b == null || p == null || p.BandId != b.Id) return;
            Remove(p, npc);
            ScRegistry.BandPeople.Remove(p);
            b.Size = PeopleOf(b).Count;
        }

        /// <summary>The event is over for one of its bands: bodies still out go at once, the record with them.</summary>
        internal static void EventEnd(Band b, string why)
        {
            if (b == null || !ScRegistry.Bands.Contains(b)) return;
            World w = ScCommunity.World;
            foreach (BandPerson p in PeopleOf(b))
            {
                if (p.EntityId < 0 || SweepWhenBuilt(w, p)) continue;
                EntityAlive npc = BodyOf(p);
                if (npc != null && !npc.IsDead()) Remove(p, npc);
                else Unbody(p, false);
            }
            ScRegistry.BandPeople.RemoveAll(p => p.BandId == b.Id);
            ScRegistry.Bands.Remove(b);
            ScLog.Verbose("event " + b.EventId + ": its " + b.Part + " (band " + b.Id + ") are gone: " + why);
        }

        /// <summary>
        /// One of an event's people becomes an ordinary stranger where they stand: no band's body any more - no veto, no mark, no
        /// record here - so the talk, the visit and the community treat them as any survivor met in the wild.
        /// </summary>
        internal static bool EventRelease(Band b, EntityAlive npc)
        {
            BandPerson p = PersonOf(npc);
            if (b == null || p == null || p.BandId != b.Id || npc.IsDead()) return false;
            bodies.Remove(npc.entityId);
            var s = new Dictionary<int, KeyValuePair<int, ulong>>(vetoIds);
            s.Remove(npc.entityId);
            vetoIds = s;
            ScRegistry.BandPeople.Remove(p);
            if (npc.AIPackages != null) npc.AIPackages.Remove(EventPackage);
            ScCommunity.ClearSynced(npc, BandCvar);
            ScEvents.Discharge(npc);
            return true;
        }

        /// <summary>
        /// Died, for one of an event's people: the event hears of it (ScEvents.OnDied), nobody is told, and no band turns. Raiders
        /// wiped out are GRANITE's business as any band's (Destroyed).
        /// </summary>
        private static void EventDied(Band b, BandPerson p, EntityPlayer by)
        {
            ScLog.Out("event " + b.EventId + ": " + p.Name + " of its " + b.Part + " died" + (by != null ? " - killed by " + by.EntityName : ""));
            if (b.IsRaiders && b.Loose && Living(b).Count == 0)
            {
                Vector3 at = b.HasLastPos ? b.LastPos : V(b.At);
                ScMilitary.PassiveNear(q => ScRunners.XZ(at, q.position) <= ScConfig.BandDespawnRange, by, ScConfig.MilitaryGainRaiders, "scMilWhyRaiders",
                                       "the raiders of event " + b.EventId + " wiped out");
            }
            ScEvents.OnDied(b, p, by);
        }
    }
}
#endif
