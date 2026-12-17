using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round k4 (the user, 2026-11-15: "the changes to home defense may need to be dialed back. Several times zombies have been
    /// lurking inside and members don't do anything about it. If a zombie not engaged with any member or the player is inside the
    /// base, members should investigate."). Round n08 made a resident at home leave alone an enemy that hunts nobody (the MayEngage
    /// postfix through UAIConsiderationScIntruder.LeavesAlone), and the base defense (ScDefendBase / ScDefendHold, ScIntruder) only
    /// walks to an enemy that is after a member or a player - so an idle zombie inside the base was ignored.
    ///
    /// Once a second (ScTicker, host only) this scans the home zone for INTRUDERS: an awake enemy of the community's members
    /// (SCore's IsEnemy, not inert; a dormant POI sleeper is left alone - the sweeps of ScTeam, ScIntruder and the census skip
    /// sleepers too, and a base built in a POI's sleeper volume would otherwise send members to wake them) that is after nobody
    /// (UAIConsiderationScIntruder.HuntsSomeone false, its 10 s latch included) and stands inside the home zone (the Fable review
    /// of k3+k4, F4: the user's "inside the base" - InvestigateEnterMargin, 0, widens it, never past ResidentRoamZoneMargin less
    /// the defense walk's stray band, so a responder never strays chasing it), or anywhere in the defended area during a live
    /// base attack - and on the base's levels (F5: within InvestigateHeight, 6 m, below the lowest and above the highest of the
    /// home block and the residents' posts, so a cellar, a mine or a roof under or over the base is not "inside"). Each gets
    /// InvestigateResponders (2) RESPONDERS: the nearest free
    /// residents within InvestigateRadius (0: the whole zone) - at home, on the Guard order, not on watch, not on a work shift, not
    /// Cowardly, not sheltering or kiting hurt (rt1, k5), at TeamLowHealth health or more (the MELEE line), not asleep, not in another
    /// fight, not resting after a stray, and (a resident who does not roam the zone) within DefendBaseRadius of her post - that
    /// one also while she answers (F7: past it ScReturn's leash would walk her back, and she would pace). One intruder per
    /// responder. A responder stays one while she stays free (no flip to a nearer member); only one who is not is replaced.
    /// Everyone else keeps her routine.
    ///
    /// For its responders only: LeavesAlone no longer applies to that intruder (the MayEngage postfix lets the pack's attacks at
    /// it), and ScIntruder accepts it (no "after nobody", no DefendBaseRadius, the zone test this file's own), so ScDefendBase walks
    /// her to it - seen or not - until she can engage (farther than FarWalk, beyond what SCore's UAI scores for her, SCResident's
    /// ScInvestigateWalk runs her toward it first), ScDefendHold holds while you or an ally stand in the line, and H1's
    /// HoldEngaged may face it. She fights it under her posture (ScPosture: INVESTIGATE with the melee or the gun stance); a gun
    /// holder shoots from range once she sees it. Outside the zone nothing changes: a wanderer there is still left alone.
    ///
    /// Release: the intruder dies or goes; it falls asleep; it stays outside the zone + ResidentRoamZoneMargin (or off the base's
    /// levels) for LeaveSeconds (5 s); or someone is fighting it (it is after a member or you): then the base defense has it, as for any intruder that
    /// hunts somebody. A released intruder that goes idle again within RememberSeconds gets its old responders back first.
    /// InvestigateIntruders false: nothing is tracked - round n08's rule as before.
    /// Round MP6 (part H): one per community - each community's base has its own intruders, answered by its own residents.
    ///
    /// Round sk1 (the user's log, 2026-12-02: Eli stood on a dew collector for 20 minutes "investigating" a zombie 39 m off,
    /// never reaching it; k4 had no end for a responder who stays free): every responder has a GainClock on her intruder - a
    /// gain is 1 m closer than she has been (her mark) or a hit on it (it lost health, whoever hit it). With no gain for
    /// InvestigateGiveUpSeconds (60) she GIVES UP: back to her routine, and not sent to that intruder again for
    /// InvestigateRetrySeconds (120). The sk1 review (5): the decision is per intruder - once InvestigateResponders residents
    /// (2) gave up on it and are still cooling down on it, the intruder itself is left to the base defense for
    /// InvestigateRetrySeconds: its other responders go back to their routine and nobody is sent to it in that time (the defense
    /// takes it once it goes after someone, and a member within EngageWanderersWithin of it still fights it, round wp1). Who
    /// else is still on it does not matter (a responder dropped for a shift, say, neither counts nor blocks it). A single
    /// give-up leaves it to the next free resident. InvestigateGiveUpSeconds 0: k4's rule (no end); InvestigateRetrySeconds 0:
    /// no cooldown, so nothing is ever left to the defense (she may be sent again at once).
    ///
    /// Round PT1 (navigation fix 4): the far walk (UAITaskInvestigateWalkSC) plans again only when the intruder has moved 2 m
    /// from where she aimed or her plan has ended (it was every second), aims at a spot a body can stand on by the intruder
    /// (StandAim), and when her fresh route to it comes back partial on the loaded path grid and ends farther than FarWalkDone
    /// from it (the PT1 review, M1: nearer, she walks it as before and the defense takes over there; a route her home zone's
    /// walls cut short plans without them first) she gives up at once (RoutePartial, read by the next Assign: sk1's give-up
    /// and cooldown, its own log words) instead of walking the partial route for InvestigateGiveUpSeconds. A responder dropped
    /// or released loses her record (the review's L3).
    /// </summary>
    public static class ScInvestigate
    {
        /// <summary>
        /// Round sk1: one body's progress on one target - pure (no Unity call: the caller passes the clock), so the sk1 harness
        /// drives it offline. A gain: GainMeters closer than her mark (her distance at the last gain), or the target lost
        /// health since the last look. The mark only goes down: a target that paces back and forth (an idle zombie's wander) or
        /// walks off, or a body moved back to her post, does not restart the clock - only a meter past the mark or a hit does. A new target id
        /// starts it again. ScPosture's perch rule uses it too.
        /// </summary>
        internal sealed class GainClock
        {
            internal const float GainMeters = 1f;
            public int Target = -1;
            /// <summary>The mark: her distance at the last gain, only ever lower (-1: no look yet); the target's health at the last look (-1: unknown).</summary>
            public float Mark = -1f, Hp = -1f;
            /// <summary>When the clock started (this target) and when the last gain was.</summary>
            public float Since, GainAt;
            /// <summary>What the last gain was ("closer", "a hit"; "start" for none yet).</summary>
            public string How = "";

            /// <summary>One look: the target's id, her distance d to it, its health hp (negative: unknown), the clock. True on a gain or a (re)start.</summary>
            public bool Look(int target, float d, float hp, float now)
            {
                if (Mark < 0f || target != Target)
                {
                    Target = target;
                    Mark = d;
                    Hp = hp;
                    Since = GainAt = now;
                    How = "start";
                    return true;
                }
                bool hit = hp >= 0f && Hp >= 0f && hp < Hp;
                bool closer = d <= Mark - GainMeters;
                if (hp >= 0f) Hp = hp;                                     // a heal is a new health mark, not a gain
                if (hit || closer)
                {
                    if (d < Mark) Mark = d;                                // the best only goes down (a pacing target restarts nothing)
                    GainAt = now;
                    How = hit ? "a hit" : "closer";
                    return true;
                }
                return false;
            }

            /// <summary>Seconds since the last gain (0 before the first look).</summary>
            public float Idle(float now) { return Mark < 0f ? 0f : now - GainAt; }

            /// <summary>No gain for limit seconds (limit 0 or less: never).</summary>
            public bool Expired(float now, float limit) { return limit > 0f && Mark >= 0f && now - GainAt >= limit; }

            public void Clear()
            {
                Target = -1;
                Mark = Hp = -1f;
                Since = GainAt = 0f;
                How = "";
            }
        }

        /// <summary>Round sk1: a responder who gave up - who, on which intruder, until when she is not sent to it again.</summary>
        internal sealed class Cool
        {
            public int Responder, Intruder;
            public float Until, At;
        }

        /// <summary>The sk1 review (6): a give-up's key - one per (responder, intruder), so a second give-up keeps the first. Pure.</summary>
        internal static long CoolKey(int rid, int iid) { return ((long)rid << 32) | (uint)iid; }

        /// <summary>Round sk1: responder rid gave up on intruder iid at now - her cooldown on it until now + retry (0 or less: none). Pure.</summary>
        internal static void AddCool(Dictionary<long, Cool> cool, int rid, int iid, float now, float retry)
        {
            if (cool == null || retry <= 0f) return;
            cool[CoolKey(rid, iid)] = new Cool { Responder = rid, Intruder = iid, Until = now + retry, At = now };
        }

        /// <summary>Round sk1: is responder rid cooling down on intruder iid at now (left: the seconds still to wait)? Pure.</summary>
        internal static bool Cooling(Dictionary<long, Cool> cool, int rid, int iid, float now, out float left)
        {
            left = 0f;
            Cool c;
            if (cool == null || !cool.TryGetValue(CoolKey(rid, iid), out c) || now >= c.Until) return false;
            left = c.Until - now;
            return true;
        }

        /// <summary>The sk1 review (5): how many residents gave up on intruder iid and are still cooling down on it at now. Pure.</summary>
        internal static int CoolingOn(Dictionary<long, Cool> cool, int iid, float now)
        {
            int n = 0;
            if (cool == null) return 0;
            foreach (var kv in cool) if (kv.Value.Intruder == iid && now < kv.Value.Until) n++;
            return n;
        }

        /// <summary>
        /// The sk1 review (5): the intruder is left to the base defense - coolingOnIt residents gave up on it and still cool down on
        /// it, at least responders (InvestigateResponders, 1 at the least) of them. retry 0 or less: never (no cooldown). Pure.
        /// </summary>
        internal static bool LeaveToDefense(int coolingOnIt, int responders, float retry)
        {
            return retry > 0f && coolingOnIt >= Math.Max(1, responders);
        }

        /// <summary>Round sk1: is intruder iid left to the base defense at now (left: the seconds still to wait)? Pure.</summary>
        internal static bool LeftAlone(Dictionary<int, float> leftTo, int iid, float now, out float left)
        {
            left = 0f;
            float until;
            if (leftTo == null || !leftTo.TryGetValue(iid, out until) || now >= until) return false;
            left = until - now;
            return true;
        }

        /// <summary>Round sk1: the cooldowns and "left to the defense" marks that ran out by now go. Pure.</summary>
        internal static void PruneCool(Dictionary<long, Cool> cool, Dictionary<int, float> leftTo, float now, List<long> scratchKeys, List<int> scratchIds)
        {
            scratchKeys.Clear();
            foreach (var kv in cool) if (now >= kv.Value.Until) scratchKeys.Add(kv.Key);
            foreach (long key in scratchKeys) cool.Remove(key);
            scratchKeys.Clear();
            scratchIds.Clear();
            foreach (var kv in leftTo) if (now >= kv.Value) scratchIds.Add(kv.Key);
            foreach (int id in scratchIds) leftTo.Remove(id);
            scratchIds.Clear();
        }
        private const float ScanSeconds = 1f;
        /// <summary>Outside the zone + ResidentRoamZoneMargin this long: released (the user's "about 5 s").</summary>
        private const float LeaveSeconds = 5f;
        /// <summary>A released intruder keeps its responders this long for a re-pick (no flip if it goes idle again).</summary>
        private const float RememberSeconds = 30f;
        /// <summary>At most this many intruders are tracked at once (the scan's cost is bounded).</summary>
        private const int MaxTracked = 12;
        /// <summary>A live base attack's defended area is scanned this far above and below the home's claim block.</summary>
        private const float HalfHeight = 40f;
        /// <summary>
        /// SCore's UAI scores only entities in the NPC's bounds grown by its see distance - about 30 m each way - so ScDefendBase
        /// never sees an intruder farther off. Beyond FarWalk the far walk (ScInvestigateWalk, UAITaskInvestigateWalkSC) runs her
        /// toward it; it stops at FarWalkDone, where the defense walk and the pack's attacks have it.
        /// </summary>
        public const float FarWalk = 22f, FarWalkDone = 18f;

        private sealed class Intruder
        {
            public int Id;
            public string Name = "";
            public Vector3 Pos;
            public float FirstAt, SeenAt, OutsideSince, ReleasedAt;
            public bool Live, Logged, NoneLogged;
            public string ReleaseWhy;
            public readonly List<int> Responders = new List<int>();
            /// <summary>Round sk1: each responder's progress on it (her body id -> her clock).</summary>
            public readonly Dictionary<int, GainClock> Clocks = new Dictionary<int, GainClock>();
        }

        private sealed class Candidate
        {
            public Member M;
            public EntityAlive Npc;
        }

        /// <summary>
        /// Round MP6 (part H): one home's intruders - who is tracked, who answers whom, its residents, its levels and its clock.
        /// One per community (ScHomeState): each community's base is scanned for its own intruders and answers with its own
        /// residents. The old statics below read the row of the community in scope; the pure reads (Responds, IntruderOf) read
        /// the asking resident's own community's.
        /// </summary>
        private sealed class HomeState
        {
            public readonly Dictionary<int, Intruder> Tracked = new Dictionary<int, Intruder>();
            public readonly Dictionary<int, int> ResponderOf = new Dictionary<int, int>();
            public readonly List<Candidate> Cands = new List<Candidate>();
            public float NextScan;
            public float LevelMin, LevelMax;
            /// <summary>Round sk1: give-ups (CoolKey(responder, intruder) -> until when; the sk1 review, 6), and intruders left to the base defense (id -> until).</summary>
            public readonly Dictionary<long, Cool> Cool = new Dictionary<long, Cool>();
            public readonly Dictionary<int, float> Left = new Dictionary<int, float>();
        }
        private static readonly ScHomeState<HomeState> homes = new ScHomeState<HomeState>();

        private static Dictionary<int, Intruder> tracked { get { return homes.Current.Tracked; } }
        /// <summary>A responder's body id -> the live intruder she answers.</summary>
        private static Dictionary<int, int> responderOf { get { return homes.Current.ResponderOf; } }
        private static readonly List<Entity> near = new List<Entity>();
        private static List<Candidate> cands { get { return homes.Current.Cands; } }
        private static readonly List<int> scratch = new List<int>();
        private static readonly List<long> scratchKeys = new List<long>();     // round sk1: PruneCool's
        private static float nextScan { get { return homes.Current.NextScan; } set { homes.Current.NextScan = value; } }
        /// <summary>F5: the lowest and highest of the home block and the residents' posts (Levels, each scan).</summary>
        private static float levelMin { get { return homes.Current.LevelMin; } set { homes.Current.LevelMin = value; } }
        private static float levelMax { get { return homes.Current.LevelMax; } set { homes.Current.LevelMax = value; } }
        /// <summary>Round sk1: the community in scope's give-ups and intruders left to the defense.</summary>
        private static Dictionary<long, Cool> cool { get { return homes.Current.Cool; } }
        private static Dictionary<int, float> leftTo { get { return homes.Current.Left; } }
        private static int seen, assigned, unanswered, replaced, released, gaveUp, leftAlone;
        /// <summary>
        /// Round PT1 (fix 4): a responder whose far walk's route to her intruder came back partial - her body id -> that intruder's
        /// id and the route's words - until the next Assign gives up for her (GivesUp). Every community's (body ids are unique).
        /// </summary>
        private static readonly Dictionary<int, KeyValuePair<int, string>> partialRoutes = new Dictionary<int, KeyValuePair<int, string>>();

        public static void Reset()
        {
            homes.Reset();                        // round MP6 (part H): every community's intruders, responders and clocks
            near.Clear();
            scratch.Clear();
            scratchKeys.Clear();
            seen = assigned = unanswered = replaced = released = 0;
            gaveUp = leftAlone = 0;               // round sk1
            partialRoutes.Clear();                // round PT1
        }

        /// <summary>
        /// Round PT1 (fix 4): UAITaskInvestigateWalkSC - her route to intruder t comes back partial (why: where it ends). The next
        /// Assign gives up for her (GivesUp). Main thread.
        /// </summary>
        internal static void RoutePartial(EntityAlive self, EntityAlive t, string why)
        {
            if (self == null || t == null) return;
            partialRoutes[self.entityId] = new KeyValuePair<int, string>(t.entityId, why ?? "its route comes back partial");
            Patches_Xnpc.Count("investigate-route-partial");
        }

        /// <summary>A despawned body: as a responder and as an intruder (entity ids are recycled). Round MP6 (part H): in every community's.</summary>
        public static void Forget(int entityId)
        {
            partialRoutes.Remove(entityId);       // round PT1
            if (ScCommunities.Count < 2) { ForgetIn(homes.For(ScPlayers.SharedCommunity), entityId); return; }
            homes.ForEach((cid, s) => ForgetIn(s, entityId));
        }

        private static void ForgetIn(HomeState s, int entityId)
        {
            s.ResponderOf.Remove(entityId);
            s.Tracked.Remove(entityId);
            // round sk1: her give-up, and the intruder's own marks (a recycled id is a new body)
            s.Left.Remove(entityId);
            List<long> gone = null;
            foreach (var kv in s.Cool)
                if (kv.Value.Responder == entityId || kv.Value.Intruder == entityId) (gone ?? (gone = new List<long>())).Add(kv.Key);
            if (gone != null) foreach (long key in gone) s.Cool.Remove(key);
        }

        /// <summary>
        /// Round MP6 (part H): the row of the community this resident belongs to (her member record's), for the pure reads; null for
        /// anyone who is no member (a responder always is one). With one community, community 0's at once.
        /// </summary>
        private static HomeState StateOf(EntityAlive self)
        {
            if (ScCommunities.Count < 2) return homes.For(ScPlayers.SharedCommunity);
            int cid = ScCommunities.CommunityOfMember(self.entityId);
            return cid >= 0 ? homes.For(cid) : null;
        }

        /// <summary>
        /// The enter area, on the base's levels (InLevels): inside the home zone (F4; InvestigateEnterMargin meters outside it
        /// too, at most ResidentRoamZoneMargin less the defense walk's stray band and 1 m of slack); during a live base attack the
        /// defended area. A pure read.
        /// </summary>
        public static bool InArea(Vector3 p)
        {
            if (!InLevels(p.y)) return false;
            if (ScBaseAttack.WideDefence) return ScBaseAttack.InDefenceArea(p);
            float m = EnterMargin;
            return m <= 0f ? ScZone.Contains(p) : ScZone.DistanceOutside(p) <= m;
        }

        private static float EnterMargin
        {
            get { return Mathf.Min(ScConfig.InvestigateEnterMargin, Mathf.Max(0f, ScConfig.ResidentRoamZoneMargin - UAI.UAIConsiderationScIntruder.StrayMarginInside - 1f)); }
        }

        /// <summary>F5: feet at this height are on the base's levels - InvestigateHeight below the lowest and above the highest of
        /// the home block and the residents' posts. A pure read (the levels are taken at each scan).</summary>
        public static bool InLevels(float y)
        {
            return y >= levelMin - ScConfig.InvestigateHeight && y <= levelMax + ScConfig.InvestigateHeight;
        }

        /// <summary>F5: the base's levels - the home block and every resident's post at home.</summary>
        private static void Levels()
        {
            levelMin = levelMax = ScZone.Home.y;
            foreach (Member m in ScRegistry.Members.Values)
            {
                if (m.Status != MemberStatus.Resident || m.Post == Vector3i.zero) continue;
                if (!UAI.UAIConsiderationScNotHomeMember.AtHome(m.Post.ToVector3())) continue;
                levelMin = Mathf.Min(levelMin, m.Post.y);
                levelMax = Mathf.Max(levelMax, m.Post.y);
            }
        }

        // ------------------------------------------------------------------ the scan (ScTicker, every second) ----

        public static void Tick(World w, EntityPlayer player)     // round MP0: any player (the anchor); not used here
        {
            try
            {
                if (!ScConfig.InvestigateIntruders || w == null || !ScRegistry.Loaded || !ScZone.HasHome)
                {
                    if (tracked.Count > 0) ReleaseAll("off", "investigation off, or no home");
                    return;
                }
                float now = Time.time;
                if (now < nextScan) return;
                nextScan = now + ScanSeconds;
                if (GameManager.Instance != null && GameManager.Instance.IsPaused()) return;
                Candidates();
                if (cands.Count == 0)
                {
                    if (tracked.Count > 0) ReleaseAll("no-residents", "no resident's body in the world");
                    return;
                }
                Levels();
                Scan(w, cands[0].Npc, now);
                Assign(now);
            }
            catch (Exception e)
            {
                ScLog.Once("investigate-tick", e);
            }
        }

        /// <summary>Every resident with a post whose body is in the world (the probe for IsEnemy, and the pool of responders).</summary>
        private static void Candidates()
        {
            cands.Clear();
            foreach (Member m in ScRegistry.Members.Values)
            {
                if (m.Status != MemberStatus.Resident || m.Post == Vector3i.zero) continue;
                EntityAlive npc = ScCommunity.FindNpc(m.Id);
                if (npc == null || npc.IsDead() || !ScXnpc.IsBody(npc)) continue;
                cands.Add(new Candidate { M = m, Npc = npc });
            }
        }

        private static void Scan(World w, EntityAlive probe, float now)
        {
            int xMin, xMax, zMin, zMax;
            ScZone.Bounds(out xMin, out xMax, out zMin, out zMax);
            float pad = ScConfig.ResidentRoamZoneMargin + 1f;
            Vector3 home = ScZone.Home.ToVector3();
            var box = new Bounds();
            box.SetMinMax(new Vector3(xMin - pad, levelMin - ScConfig.InvestigateHeight - 1f, zMin - pad),
                          new Vector3(xMax + 1 + pad, levelMax + ScConfig.InvestigateHeight + 2f, zMax + 1 + pad));
            Bounds wide;
            if (ScBaseAttack.WideDefence && ScBaseAttack.DefenceBounds(home.y, HalfHeight, 0f, out wide)) box.Encapsulate(wide);
            if (cool.Count > 0 || leftTo.Count > 0) PruneCool(cool, leftTo, now, scratchKeys, scratch);     // round sk1: the ones that ran out
            near.Clear();
            w.GetEntitiesInBounds(typeof(EntityAlive), box, near);
            try
            {
                for (int i = 0; i < near.Count; i++)
                {
                    EntityAlive a = near[i] as EntityAlive;
                    if (a == null || a is EntityPlayer || a.IsDead() || a.IsSleeping) continue;
                    if (!EntityTargetingUtilities.IsEnemy(probe, a) || global::Harmony.ZombieFeatures.InertEntity.IsInert(a)) continue;
                    Intruder it;
                    tracked.TryGetValue(a.entityId, out it);
                    bool live = it != null && it.Live;
                    if (!UAI.UAIConsiderationScNotHomeMember.AtHome(a.position) || !InLevels(a.position.y))
                    {
                        if (live && it.OutsideSince <= 0f) it.OutsideSince = now;      // past the zone + margin, or off its levels: the leave clock
                        continue;
                    }
                    if (UAI.UAIConsiderationScIntruder.HuntsSomeone(a))
                    {
                        if (live) Release(it, "engaged", "it is after a member or you now - the base defense has it", now);
                        continue;
                    }
                    if (live)
                    {
                        it.SeenAt = now;
                        it.Pos = a.position;
                        if (InArea(a.position)) it.OutsideSince = 0f;                 // between the enter area and the margin: kept, no clock
                        continue;
                    }
                    if (!InArea(a.position)) continue;                                 // not yet inside: no new intruder
                    float lw;
                    if (LeftAlone(leftTo, a.entityId, now, out lw)) continue;          // round sk1: given up on - the base defense's for now
                    if (it == null)
                    {
                        if (CountLive() >= MaxTracked) continue;
                        tracked[a.entityId] = it = new Intruder { Id = a.entityId, Name = a.EntityName, FirstAt = now };
                        seen++;
                        Patches_Xnpc.Count("investigate-seen");
                    }
                    it.Live = true;
                    it.SeenAt = now;
                    it.OutsideSince = 0f;
                    it.Pos = a.position;
                    it.ReleaseWhy = null;
                }
            }
            finally { near.Clear(); }
            // the live ones this scan did not find inside: dead, gone, asleep, outside the box, or past the margin too long
            scratch.Clear();
            foreach (var kv in tracked) scratch.Add(kv.Key);
            foreach (int id in scratch)
            {
                Intruder it = tracked[id];
                if (!it.Live)
                {
                    if (now - it.ReleasedAt > RememberSeconds) tracked.Remove(id);
                    continue;
                }
                EntityAlive a = w.GetEntity(id) as EntityAlive;
                if (a == null || a.IsDead()) { Release(it, "dead", "it is dead or gone", now); continue; }
                if (a.IsSleeping) { Release(it, "asleep", "it went to sleep", now); continue; }
                if (it.SeenAt < now - 0.5f && it.OutsideSince <= 0f) it.OutsideSince = now;   // left the scan's box
                if (it.OutsideSince > 0f && now - it.OutsideSince >= LeaveSeconds)
                    Release(it, "left", "it stayed outside the zone + " + F0(ScConfig.ResidentRoamZoneMargin) + " m (or off its levels) for " + F0(LeaveSeconds) + " s", now);
            }
        }

        private static int CountLive()
        {
            int n = 0;
            foreach (var kv in tracked) if (kv.Value.Live) n++;
            return n;
        }

        /// <summary>Keeps each live intruder's free responders, drops the ones who are not, fills up to InvestigateResponders.</summary>
        private static void Assign(float now)
        {
            scratch.Clear();
            foreach (var kv in tracked) if (kv.Value.Live) scratch.Add(kv.Key);
            scratch.Sort((a, b) => tracked[a].FirstAt.CompareTo(tracked[b].FirstAt));   // the oldest intruder chooses first
            World w = GameManager.Instance != null ? GameManager.Instance.World : null;
            foreach (int id in scratch)
            {
                Intruder it = tracked[id];
                EntityAlive t = w != null ? w.GetEntity(id) as EntityAlive : null;
                if (t == null) continue;
                // keep the free ones (no flip to a nearer member), drop the rest
                for (int i = it.Responders.Count - 1; i >= 0; i--)
                {
                    int rid = it.Responders[i];
                    Candidate c = Find(rid);
                    int other;
                    string why = c == null ? "no longer a resident in the world" : responderOf.TryGetValue(rid, out other) && other != id ? "sent to another intruder"
                               : NotFree(c.M, c.Npc, t, false);
                    // round sk1: free, but no meter gained toward it and no hit on it for InvestigateGiveUpSeconds - she gives up
                    GainClock clock = null;
                    string early = null;
                    if (why == null && GivesUp(it, c, t, now, out clock, out early)) why = "gave up";
                    if (why == null) { responderOf[rid] = id; continue; }
                    it.Responders.RemoveAt(i);
                    it.Clocks.Remove(rid);
                    partialRoutes.Remove(rid);                                         // round PT1 review (L3): no stale record
                    if (responderOf.TryGetValue(rid, out other) && other == id) responderOf.Remove(rid);
                    // logged there, whatever the record's age; the sk1 review (5): when it left the intruder to the defense (released
                    // it), the rest of its responders are no longer kept - none goes back into responderOf
                    if (clock != null) { if (GiveUp(it, c, t, clock, now, early)) break; continue; }
                    if (!it.Logged) continue;                                          // a memory from an earlier round: quietly
                    replaced++;
                    Patches_Xnpc.Count("investigate-responder-dropped");
                    ScLog.Verbose("investigate: " + (c != null ? c.M.Name : "#" + rid) + " stops going to " + it.Name + " (" + id + "): " + why);
                }
                // round sk1: enough gave up on it - it is the base defense's now (GiveUp released it): nobody is sent
                if (!it.Live) continue;
                // fill up with the nearest free residents
                while (it.Responders.Count < ScConfig.InvestigateResponders)
                {
                    Candidate best = null;
                    float bestD2 = float.MaxValue;
                    foreach (Candidate c in cands)
                    {
                        if (responderOf.ContainsKey(c.Npc.entityId) || it.Responders.Contains(c.Npc.entityId)) continue;
                        if (NotFree(c.M, c.Npc, t, true) != null) continue;
                        float d2 = (c.Npc.position - t.position).sqrMagnitude;
                        if (d2 < bestD2) { bestD2 = d2; best = c; }
                    }
                    if (best == null) break;
                    it.Responders.Add(best.Npc.entityId);
                    responderOf[best.Npc.entityId] = id;
                    StartClock(it, best.Npc, t, now);                                  // round sk1: her give-up clock starts as she is sent
                    if (it.Logged)
                    {
                        Patches_Xnpc.Count("investigate-responder-added");
                        ScLog.Verbose("investigate: " + best.M.Name + " also goes to " + it.Name + " (" + id + "), " + F0(Mathf.Sqrt(bestD2)) + " m off");
                    }
                }
                if (it.Responders.Count > 0 && !it.Logged)
                {
                    it.Logged = true;
                    assigned++;
                    Patches_Xnpc.Count("investigate-assigned");
                    ScLog.Out("investigate: " + it.Name + " (" + id + ") is inside the base at " + ScRetreat.Cell(it.Pos) + " and after nobody - " + Names(it.Responders)
                              + " go" + (it.Responders.Count == 1 ? "es" : "") + " to it (round k4; the others keep their routine)");
                }
                else if (it.Responders.Count == 0 && !it.NoneLogged)
                {
                    it.NoneLogged = true;
                    unanswered++;
                    Patches_Xnpc.Count("investigate-unanswered");
                    ScLog.Verbose("investigate: " + it.Name + " (" + id + ") is inside the base at " + ScRetreat.Cell(it.Pos) + " and after nobody, but no resident is free to go to it ("
                                  + FirstRefusal(t) + ")");
                }
            }
        }

        /// <summary>Round sk1: a responder's give-up clock starts (she was just sent, or kept with none yet).</summary>
        private static void StartClock(Intruder it, EntityAlive npc, EntityAlive t, float now)
        {
            var k = new GainClock();
            k.Look(t.entityId, Vector3.Distance(npc.position, t.position), t.Health, now);
            it.Clocks[npc.entityId] = k;
        }

        /// <summary>
        /// Round sk1: one look at a free responder's progress (each scan): true when she has gained no meter toward t and t has lost
        /// no health for InvestigateGiveUpSeconds (clock: hers). 0 turns it off (k4: she answers as long as she stays free).
        /// </summary>
        private static bool GivesUp(Intruder it, Candidate c, EntityAlive t, float now, out GainClock clock, out string early)
        {
            clock = null;
            early = null;
            if (c == null || c.Npc == null || t == null) return false;
            GainClock k;
            // round PT1 (fix 4): her far walk's route to it came back partial - she gives up now (the clock as it is)
            KeyValuePair<int, string> pr;
            if (partialRoutes.TryGetValue(c.Npc.entityId, out pr))
            {
                partialRoutes.Remove(c.Npc.entityId);
                if (pr.Key == it.Id)
                {
                    if (!it.Clocks.TryGetValue(c.Npc.entityId, out k)) { StartClock(it, c.Npc, t, now); k = it.Clocks[c.Npc.entityId]; }
                    clock = k;
                    early = pr.Value;
                    return true;
                }
            }
            if (!it.Clocks.TryGetValue(c.Npc.entityId, out k)) { StartClock(it, c.Npc, t, now); return false; }
            k.Look(t.entityId, Vector3.Distance(c.Npc.position, t.position), t.Health, now);
            if (!k.Expired(now, ScConfig.InvestigateGiveUpSeconds)) return false;
            clock = k;
            return true;
        }

        /// <summary>
        /// Round sk1: she gave up on it (already off its responders): logged, and her cooldown on it (InvestigateRetrySeconds, keyed
        /// by her and it - the sk1 review, 6). The sk1 review (5): once InvestigateResponders residents are cooling down on it
        /// (LeaveToDefense), the intruder is left to the base defense for as long - released (its other responders back to their
        /// routine), and not taken up again. True: it was released.
        /// </summary>
        private static bool GiveUp(Intruder it, Candidate c, EntityAlive t, GainClock k, float now, string early = null)
        {
            gaveUp++;
            Patches_Xnpc.Count(early != null ? "investigate-gave-up-partial-route" : "investigate-gave-up");
            float retry = ScConfig.InvestigateRetrySeconds;
            EntityAlive npc = c.Npc;
            AddCool(cool, npc.entityId, it.Id, now, retry);
            int coolingOn = CoolingOn(cool, it.Id, now);
            bool leave = LeaveToDefense(coolingOn, ScConfig.InvestigateResponders, retry);
            string on;
            bool perched = ScBackOff.OnObstacle(npc.world, npc.position, out on);
            // round PT1 (fix 4): early - her far walk's route to it came back partial (its words), not the no-gain clock
            ScLog.Out("investigate: " + c.M.Name + " gives up on " + it.Name + " (" + it.Id + "): "
                      + (early != null ? "no way to it - " + early : "no meter gained toward it and no hit on it for " + F0(now - k.GainAt) + " s")
                      + " (" + F0(Vector3.Distance(npc.position, t.position)) + " m off" + (perched ? ", " + ScRetreat.She(npc) + " stands " + on : "")
                      + "; sent " + F0(now - k.Since) + " s ago) - back to " + ScRetreat.Her(npc) + " routine"
                      + (retry > 0f ? ", not sent to it again for " + F0(retry) + " s" : "")
                      + (leave ? "; " + coolingOn + (coolingOn == 1 ? " resident has" : " residents have") + " given up on it: it is left to the base defense for " + F0(retry) + " s"
                               : retry > 0f ? " (" + coolingOn + " of " + Math.Max(1, ScConfig.InvestigateResponders) + " give-ups leave it to the base defense)" : "")
                      + (early != null ? " (rounds sk1 and PT1)" : " (round sk1)"));
            if (!leave) return false;
            leftTo[it.Id] = now + retry;
            leftAlone++;
            Patches_Xnpc.Count("investigate-left-to-defense");
            Release(it, "given-up", coolingOn + " give-up(s) on it: no closer to it and no hit on it - the base defense has it (round sk1)", now);
            return true;
        }

        /// <summary>
        /// Why this resident is not free to answer t, or null. fresh: a new pick (also not mid medical use, not resting after a stray,
        /// within InvestigateRadius); a responder already answering keeps it through those short states, so she is not swapped for
        /// another (no flip). Not roaming the zone: within DefendBaseRadius of her post, fresh or not (F7).
        /// </summary>
        private static string NotFree(Member m, EntityAlive npc, EntityAlive t, bool fresh)
        {
            if (m == null || npc == null || npc.IsDead()) return "not in the world";
            // round RD2 (the RD1 follow-up): seated in a vehicle (a run's car, sc drivetest) - never sent to an intruder from the seat
            if (ScResidentDrive.Holds(npc.entityId) || npc.AttachedToEntity != null) return "seated in a vehicle (driving)";
#if SC_V34
            if (ScDowned.IsDown(npc)) return "down";                                              // round U2: down, or a medic on her way to one
            if (ScDowned.IsReviving(npc.entityId)) return "on the way to revive a downed member";
            if (ScPatients.Held(npc)) return "a patient in the Infirmary";                         // round FA2b: she lies sick or injured
#endif
            if (m.Status != MemberStatus.Resident || m.Post == Vector3i.zero) return "not a resident at a post";
            if (!UAI.UAIConsiderationScNotHomeMember.AtHome(npc.position)) return "not at home";
            if (ScWatch.OnWatch(m)) return "on watch";
#if SC_V34
            if (ScWork.OnShift(m.Id)) return "on a work shift";
            if (ScSleep.IsAsleep(npc)) return "asleep";
            if (ScTraining.Busy(m)) return ScTraining.BusyWhat(m);      // round AS1: she stays at her piece or target (a fight that comes to her is still hers)
#endif
            if (npc.Buffs == null || !npc.Buffs.HasCustomVar("CurrentOrder")
                || Mathf.RoundToInt(npc.Buffs.GetCustomVar("CurrentOrder")) != (int)EntityUtilities.Orders.Guard) return "not on the Guard order";
            if (ScTraits.IsTimid(m)) return "Cowardly";
            if (ScRetreat.Owns(npc)) return "sheltering or kiting hurt";
            if (ScPosture.Holds(npc)) return "holding " + ScRetreat.Her(npc) + " spot after a back-off, a heal or a reload (round cb1)";   // round wp2 (review): the pronoun
            int max = npc.GetMaxHealth();
            // round wp2 (1): her own hurt line (ScTeam.HurtLines: lower for a strong fighter)
            float hurtOff, hurtOn;
            ScTeam.HurtLines(m, out hurtOff, out hurtOn);
            if (max > 0 && (float)npc.Health / max < hurtOff) return "hurt below " + F0(hurtOff * 100f) + "%";
            // round wp1 (review WP1-M2): an own target round n08 leaves her alone with (a wanderer she may not attack) is no fight -
            // she stood by it, "in another fight", and nobody went to the intruder (log: "Mia: in another fight; Holly: down").
            // Round wp1 (re-check WP1R-n4): the attack target and the revenge target each on its own (ScTeam.OwnFight); her attack
            // target being this intruder still makes her free for it, as before
            EntityAlive atk = npc.GetAttackTarget();
            EntityAlive own = atk != null && !atk.IsDead() && atk == t ? null : ScTeam.OwnFight(npc, atk);
            if (own == null && !(atk != null && !atk.IsDead() && atk == t)) own = ScTeam.OwnFight(npc, npc.GetRevengeTarget());
            if (own != null && own != t && EntityTargetingUtilities.IsEnemy(npc, own)) return "in another fight";
            // the Fable review of k3+k4 (F7): a resident who does not roam the zone answers only within DefendBaseRadius of her
            // post, also while she answers - past it ScReturn's leash walks her back and the defense walk out again (pacing)
            if (!ScBaseAttack.WideDefence && !UAI.UAIConsiderationScIntruder.Roams(m)
                && (t.position - ScCommunity.PostCenter(m)).sqrMagnitude > (float)ScConfig.DefendBaseRadius * ScConfig.DefendBaseRadius)
                return "beyond DefendBaseRadius of her post";
            if (!fresh) return null;
            float coolLeft;
            if (Cooling(cool, npc.entityId, t.entityId, Time.time, out coolLeft))                    // round sk1: she gave up on it
                return "gave up on it - not sent again for " + F0(coolLeft) + " s (round sk1)";
            if (ScMedic.IsUsing(npc.entityId)) return "using a medical item";
            if (UAI.ScDefendState.RestLeft(npc.entityId) > 0f) return "resting after a stray";
            if (ScConfig.InvestigateRadius > 0f && (t.position - npc.position).sqrMagnitude > ScConfig.InvestigateRadius * ScConfig.InvestigateRadius)
                return "farther than InvestigateRadius";
            return null;
        }

        private static Candidate Find(int id)
        {
            foreach (Candidate c in cands) if (c.Npc.entityId == id) return c;
            return null;
        }

        private static string FirstRefusal(EntityAlive t)
        {
            var parts = new List<string>();
            foreach (Candidate c in cands)
            {
                int other;
                string why = responderOf.TryGetValue(c.Npc.entityId, out other) ? "answers another intruder" : NotFree(c.M, c.Npc, t, true);
                if (why != null) parts.Add(c.M.Name + ": " + why);
                if (parts.Count >= 4) break;
            }
            return parts.Count > 0 ? string.Join("; ", parts.ToArray()) : "none";
        }

        private static void Release(Intruder it, string key, string why, float now)
        {
            if (!it.Live) return;
            it.Live = false;
            it.ReleasedAt = now;
            it.ReleaseWhy = why;
            it.Clocks.Clear();                                                         // round sk1: a re-pick starts its clocks again
            foreach (int rid in it.Responders)
            {
                int other;
                if (responderOf.TryGetValue(rid, out other) && other == it.Id) responderOf.Remove(rid);
                partialRoutes.Remove(rid);                                             // round PT1 review (L3): no stale record
            }
            released++;
            Patches_Xnpc.Count("investigate-released-" + key);
            if (it.Logged) ScLog.Verbose("investigate: " + it.Name + " (" + it.Id + ") released - " + why + (it.Responders.Count > 0 ? " (" + Names(it.Responders) + " back to their routine)" : ""));
        }

        private static void ReleaseAll(string key, string why)
        {
            float now = Time.time;
            foreach (var kv in tracked) Release(kv.Value, key, why, now);
            tracked.Clear();
            responderOf.Clear();
        }

        private static string Names(List<int> ids)
        {
            var parts = new List<string>();
            foreach (int id in ids)
            {
                Member m = ScRegistry.GetMember(id);
                parts.Add(m != null ? m.Name : "#" + id);
            }
            return parts.Count == 0 ? "nobody" : parts.Count == 1 ? parts[0] : string.Join(", ", parts.GetRange(0, parts.Count - 1).ToArray()) + " and " + parts[parts.Count - 1];
        }

        private static string F0(float f) { return f.ToString("0", CultureInfo.InvariantCulture); }

        // ------------------------------------------------------------------ pure reads ----

        /// <summary>
        /// This resident answers t, a live intruder after nobody (LeavesAlone and ScIntruder stand aside for her). A pure read: it
        /// runs inside the MayEngage postfix and the defense's considerations for every candidate.
        /// </summary>
        public static bool Responds(EntityAlive self, EntityAlive t)
        {
            int id;
            Intruder it;
            HomeState s = self != null ? StateOf(self) : null;      // round MP6 (part H): her own community's intruders
            return s != null && t != null && s.ResponderOf.TryGetValue(self.entityId, out id) && id == t.entityId
                   && s.Tracked.TryGetValue(id, out it) && it.Live;
        }

        /// <summary>The live intruder this resident answers, or null. A pure read.</summary>
        public static EntityAlive IntruderOf(EntityAlive self)
        {
            int id;
            Intruder it;
            HomeState s = self != null ? StateOf(self) : null;      // round MP6 (part H): her own community's intruders
            if (s == null || self.world == null || !s.ResponderOf.TryGetValue(self.entityId, out id) || !s.Tracked.TryGetValue(id, out it) || !it.Live) return null;
            EntityAlive t = self.world.GetEntity(id) as EntityAlive;
            return t != null && !t.IsDead() ? t : null;
        }

        // ------------------------------------------------------------------ console ----

        /// <summary>sc team: the intruders now, their responders and why nobody else goes.</summary>
        public static void ListLines(List<string> lines)
        {
            if (!ScConfig.InvestigateIntruders) { lines.Add("[SC] intruders (round k4): off (InvestigateIntruders false: n08's rule - a wanderer at home is left alone)"); return; }
            int live = CountLive();
            lines.Add("[SC] intruders (round k4): " + live + " inside the base and after nobody, " + ScConfig.InvestigateResponders + " responder(s) each "
                      + (ScConfig.InvestigateRadius > 0f ? "within " + F0(ScConfig.InvestigateRadius) + " m" : "from anywhere in the zone") + "; levels y "
                      + F0(levelMin - ScConfig.InvestigateHeight) + " to " + F0(levelMax + ScConfig.InvestigateHeight) + ", "
                      + (EnterMargin > 0f ? "up to " + F0(EnterMargin) + " m outside the zone" : "inside the zone only") + "; " + Report());
            World w = GameManager.Instance != null ? GameManager.Instance.World : null;
            float now = Time.time;
            foreach (var kv in tracked)
            {
                Intruder it = kv.Value;
                if (!it.Live) continue;
                EntityAlive t = w != null ? w.GetEntity(it.Id) as EntityAlive : null;
                var sb = new StringBuilder("[SC]   ").Append(it.Name).Append(" (").Append(it.Id).Append(") at ").Append(ScRetreat.Cell(it.Pos))
                    .Append(", tracked ").Append((now - it.FirstAt).ToString("0", CultureInfo.InvariantCulture)).Append(" s")
                    .Append(it.OutsideSince > 0f ? ", OUTSIDE the zone or its levels for " + (now - it.OutsideSince).ToString("0.0", CultureInfo.InvariantCulture) + " s" : "")
                    .Append(" - responders: ").Append(it.Responders.Count > 0 ? Names(it.Responders) : "nobody free (" + (t != null ? FirstRefusal(t) : "-") + ")");
                foreach (int rid in it.Responders)
                {
                    EntityAlive r = w != null ? w.GetEntity(rid) as EntityAlive : null;
                    if (r != null && t != null) sb.Append("; ").Append(ScCommunity.DisplayName(r)).Append(' ').Append((r.position - t.position).magnitude.ToString("0", CultureInfo.InvariantCulture)).Append(" m off");
                    GainClock k;
                    if (r != null && it.Clocks.TryGetValue(rid, out k) && ScConfig.InvestigateGiveUpSeconds > 0f)     // round sk1
                        sb.Append(", no gain for ").Append(F0(k.Idle(now))).Append(" of ").Append(F0(ScConfig.InvestigateGiveUpSeconds)).Append(" s");
                }
                lines.Add(sb.ToString());
            }
            // round sk1: the give-ups still cooling, and the intruders left to the base defense
            if (cool.Count > 0)
            {
                var sb = new StringBuilder("[SC]   gave up (round sk1, not sent to that intruder again yet):");
                foreach (var kv in cool)
                {
                    if (now >= kv.Value.Until) continue;
                    Member m = ScRegistry.GetMember(kv.Value.Responder);
                    Intruder it;
                    string who = tracked.TryGetValue(kv.Value.Intruder, out it) ? it.Name : "#" + kv.Value.Intruder;
                    sb.Append(' ').Append(m != null ? m.Name : "#" + kv.Value.Responder).Append(" on ").Append(who).Append(" (").Append(kv.Value.Intruder).Append(") for ")
                      .Append(F0(kv.Value.Until - now)).Append(" s;");
                }
                lines.Add(sb.ToString());
            }
            if (leftTo.Count > 0)
            {
                var sb = new StringBuilder("[SC]   left to the base defense (round sk1, nobody sent):");
                foreach (var kv in leftTo)
                {
                    if (now >= kv.Value) continue;
                    EntityAlive t = w != null ? w.GetEntity(kv.Key) as EntityAlive : null;
                    sb.Append(' ').Append(t != null ? t.EntityName : "?").Append(" (").Append(kv.Key).Append(") for ").Append(F0(kv.Value - now)).Append(" s;");
                }
                lines.Add(sb.ToString());
            }
        }

        /// <summary>The totals (sc team, sc xnpc).</summary>
        public static string Report()
        {
            return seen + " seen, " + assigned + " answered, " + unanswered + " with nobody free, " + replaced + " responder(s) dropped, " + released
                   + " released, " + gaveUp + " give-up(s), " + leftAlone + " left to the base defense this session (counters investigate-*)"
                   + (ScConfig.InvestigateGiveUpSeconds > 0f ? "; a responder gives up after " + F0(ScConfig.InvestigateGiveUpSeconds) + " s with no gain (retry "
                      + F0(ScConfig.InvestigateRetrySeconds) + " s, round sk1)" : "; no give-up (InvestigateGiveUpSeconds 0)");
        }

        /// <summary>One line for sc xnpc &lt;id&gt;.</summary>
        public static string Line(EntityAlive e)
        {
            if (!ScConfig.InvestigateIntruders) return "investigate: off";
            EntityAlive t = IntruderOf(e);
            if (t != null)
            {
                float d = (t.position - e.position).magnitude;
                string gain = "";
                HomeState hs = StateOf(e);
                Intruder it;
                GainClock k;
                if (hs != null && hs.Tracked.TryGetValue(t.entityId, out it) && it.Clocks.TryGetValue(e.entityId, out k))       // round sk1
                    gain = ", no gain for " + F0(k.Idle(Time.time)) + " s (last: " + k.How + ")";
                return "investigate: RESPONDER - sent to " + t.EntityName + " (" + t.entityId + ") at " + d.ToString("0", CultureInfo.InvariantCulture) + " m"
                       + (d > FarWalk ? " (the far walk: beyond the defense walk's reach)" : "") + gain;
            }
            Member m = ScRegistry.GetMember(e.entityId);
            if (m == null || m.Status != MemberStatus.Resident) return "investigate: not a resident";
            HomeState own = StateOf(e);
            Cool c = null;
            int coolCount = 0;
            if (own != null)                                                                                                     // round sk1
                foreach (var kv in own.Cool)
                {
                    if (kv.Value.Responder != e.entityId || Time.time >= kv.Value.Until) continue;
                    coolCount++;
                    if (c == null || kv.Value.At > c.At) c = kv.Value;                                                           // the latest
                }
            if (c != null)
                return "investigate: gave up on #" + c.Intruder + " " + F0(Time.time - c.At) + " s ago - not sent to it again for " + F0(c.Until - Time.time) + " s"
                       + (coolCount > 1 ? " (and on " + (coolCount - 1) + " more)" : "") + " (" + CountLive() + " tracked)";
            return "investigate: not answering an intruder (" + CountLive() + " tracked)";
        }
    }
}

namespace UAI
{
    using SurvivorCommunity;

    /// <summary>
    /// Round k4 (SCResident's ScInvestigateWalk, IsSelf): 1 while this resident answers an intruder (ScInvestigate) that is
    /// farther than ScInvestigate.FarWalk - beyond what SCore's UAI scores for her (about 30 m each way), so ScDefendBase cannot
    /// take her there - else 0. A pure read; a throw is logged once and means 0.
    /// </summary>
    public class UAIConsiderationScInvestigateFar : UAIConsiderationBase
    {
        public override float GetScore(Context _context, object target)
        {
            try
            {
                EntityAlive self = _context.Self;
                EntityAlive t = ScInvestigate.IntruderOf(self);
                return t != null && (t.position - self.position).sqrMagnitude > ScInvestigate.FarWalk * ScInvestigate.FarWalk ? 1f : 0f;
            }
            catch (System.Exception e)
            {
                ScLog.Once("uai-investigate-far", e);
                return 0f;
            }
        }
    }

    /// <summary>
    /// Round k4, ScInvestigateWalk's task: runs a responder toward her intruder (FindPath at ScRetreat.RunSpeed, as the retreat's
    /// walks - never an SCore move task) until it is within ScInvestigate.FarWalkDone (then ScDefendBase and the pack's attacks
    /// have it) or she no longer answers it. Shared singleton, per-entity state.
    /// Round PT1 (navigation fix 4): it planned again every second, so a body pushing at a gap got a fresh path into it each
    /// second. Now she plans again only when the intruder has moved RepathMoved meters from where she aimed, or her plan ended
    /// (at most every RepathSeconds); she aims at a spot a body can stand on by it (StandAim), not its exact position (a ledge,
    /// mid-jump); and her fresh route, looked at once, when it comes back partial on the loaded path grid (ScBaseAreas
    /// .PartialRoute and OnGrid): first the walls' fallback (ScStuck.WallsFallBack: cut short by her home zone's walls, she
    /// plans without them); else, ending farther than FarWalkDone from the intruder, it ends the walk at once: she stands, and
    /// the next scan gives up for her (ScInvestigate.RoutePartial: sk1's give-up and cooldown). Ending nearer, she walks it as
    /// before and ScDefendBase takes over there (the PT1 review, M1).
    /// </summary>
    public class UAITaskInvestigateWalkSC : UAITaskBase
    {
        private const float RepathSeconds = 1f, RepathMoved = 2f;
        /// <summary>Round PT1: how long she stands after a partial route, waiting for the give-up (seconds); then she tries again.</summary>
        private const float HeldSeconds = 5f;

        private sealed class Walk
        {
            public int Target = -1;
            public Vector3 Aim, Was;
            public float Next;
            public GamePath.PathEntity Seen;
            /// <summary>Her route came back partial: she stands until the give-up (no more plans for this intruder).</summary>
            public bool Held;
        }

        private readonly Dictionary<int, Walk> walks = new Dictionary<int, Walk>();

        public override void Start(Context _context)
        {
            base.Start(_context);
            try
            {
                EntityAlive self = _context.Self;
                EntityAlive t = ScInvestigate.IntruderOf(self);
                if (t == null) { Stop(_context); return; }
                Walk wk = new Walk();
                walks[self.entityId] = wk;
                Plan(self, t, wk);
                Patches_Xnpc.Count("investigate-far-walk");
            }
            catch (System.Exception e)
            {
                ScLog.Once("investigate-walk-start", e);
                Stop(_context);
            }
        }

        public override void Update(Context _context)
        {
            try
            {
                EntityAlive self = _context.Self;
                EntityAlive t = ScInvestigate.IntruderOf(self);
                if (t == null || (t.position - self.position).sqrMagnitude <= ScInvestigate.FarWalkDone * ScInvestigate.FarWalkDone) { Stop(_context); return; }
                Walk wk;
                if (!walks.TryGetValue(self.entityId, out wk)) walks[self.entityId] = wk = new Walk();
                if (wk.Target != t.entityId) { wk.Held = false; Plan(self, t, wk); return; }
                if (wk.Held)
                {
                    if (Time.time < wk.Next) return;
                    wk.Held = false;                                             // no give-up came (she was kept): she tries again
                }
                GamePath.PathNavigate nav = self.getNavigator();
                GamePath.PathEntity path = nav != null ? nav.getPath() : null;
                bool pending = ScCommunity.PathPending(self);
                // round PT1: her fresh route, once - partial on the loaded path grid. The review's M1: first the walls' fallback
                // (a route her home zone's walls cut short plans again without them - she plans at once); then she gives up only
                // when it ends farther than FarWalkDone from the intruder (no way near it from here). A route that ends nearer -
                // say inside the base's wall, a few meters from a zombie bashing it - she walks as before, and ScDefendBase takes
                // over there (shooting over the wall). With InvestigateGiveUpSeconds 0 nobody gives up: she walks it as before
                if (path != null && !path.isFinished() && !pending && !ReferenceEquals(path, wk.Seen))
                {
                    wk.Seen = path;
                    if (ScBaseAreas.PartialRoute(wk.Aim, path.toPos, path.rawEndPos) && ScBaseAreas.OnGrid(self.position, wk.Aim, path.rawEndPos))
                    {
                        if (ScStuck.WallsFallBack(self)) { wk.Next = Time.time; return; }      // the path dropped: a plan without the walls
                        float shortBy = Vector3.Distance(path.rawEndPos, t.position);
                        if (ScConfig.InvestigateGiveUpSeconds > 0f && shortBy > ScInvestigate.FarWalkDone)
                        {
                            wk.Held = true;
                            wk.Next = Time.time + HeldSeconds;
                            nav.clearPath();
                            ScInvestigate.RoutePartial(self, t, ScRetreat.Her(self) + " route ends at " + ScRetreat.Cell(path.rawEndPos) + ", "
                                                       + shortBy.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " m from it");
                            return;
                        }
                    }
                }
                bool moved = (t.position - wk.Was).sqrMagnitude >= RepathMoved * RepathMoved;
                bool ended = !pending && (path == null || path.isFinished());
                if ((moved || ended) && Time.time >= wk.Next) Plan(self, t, wk);
            }
            catch (System.Exception e)
            {
                ScLog.Once("investigate-walk-update", e);
                Stop(_context);
            }
        }

        /// <summary>Round PT1: a plan toward t - aimed at a spot a body can stand on by it (StandAim).</summary>
        private static void Plan(EntityAlive self, EntityAlive t, Walk wk)
        {
            wk.Target = t.entityId;
            wk.Was = t.position;
            wk.Aim = StandAim(self.world, t.position);
            wk.Next = Time.time + RepathSeconds;
            self.FindPath(wk.Aim, ScRetreat.RunSpeed(self), false, null);
        }

        /// <summary>
        /// Round PT1 (fix 4): a spot a body can stand on by p (the intruder's feet; ScCommunity.Standable: two cells of air over a
        /// floor) - p's own cell, then one up, one down; then the eight around it at those heights. None: p itself.
        /// </summary>
        internal static Vector3 StandAim(World w, Vector3 p)
        {
            if (w == null) return p;
            Vector3i c = World.worldToBlockPos(p);
            for (int ring = 0; ring <= 1; ring++)
            {
                for (int dy = 0; dy <= 2; dy++)
                {
                    int y = c.y + (dy == 0 ? 0 : dy == 1 ? 1 : -1);
                    for (int dx = -ring; dx <= ring; dx++)
                    {
                        for (int dz = -ring; dz <= ring; dz++)
                        {
                            if (ring > 0 && dx == 0 && dz == 0) continue;
                            if (ScCommunity.Standable(w, c.x + dx, y, c.z + dz)) return new Vector3(c.x + dx + 0.5f, y, c.z + dz + 0.5f);
                        }
                    }
                }
            }
            return p;
        }

        public override void Stop(Context _context)
        {
            try
            {
                EntityAlive self = _context.Self;
                if (self != null)
                {
                    walks.Remove(self.entityId);
                    if (self.getNavigator() != null) self.getNavigator().clearPath();
                }
            }
            catch (System.Exception e) { ScLog.Once("investigate-walk-stop", e); }
            base.Stop(_context);
        }
    }
}
