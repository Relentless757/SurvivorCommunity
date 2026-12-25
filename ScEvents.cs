#if SC_V34
using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round EV1 (2026-12-24, the user's request): random events - encounters on the road that Config/sc_events.xml describes and any
    /// mod can add to (ScEventDefs). This part: the people of the events running now, and their truce.
    ///
    /// The truce (Patches_Trust's faction postfix asks it before anything else, one volatile read while no event is on):
    ///  - the people of one event are never each other's enemies, whatever their factions (a survivor who is bait for raiders);
    ///  - people waiting in ambush (Band.Holding) and the player's side - players, and anybody on the NPC framework who is not of the
    ///    event - are no enemies either, until the event turns them loose. SCore calls a target an enemy below 200 and refuses to hurt
    ///    one from 400 up: 300 lies between, so nobody fights, and a shot at one of them still lands. Nor is a zombie or an animal
    ///    that is after somebody else: they fight what comes at them, and give themselves away for nothing less (in the first test
    ///    they ran 40 m after zombies, shooting, while the player still talked).
    /// The hold is the server's business alone: only the server's NPCs think. Host only, main thread.
    /// </summary>
    internal static partial class ScEvents
    {
        /// <summary>On every body of an event, synced: the event's id - below 0 for somebody who has nothing to say in it (their talk is the event's: ScEventTalk); with a half for somebody who gives no warning (IsRough).</summary>
        internal const string EventCvar = "sc_event";
        private const float PactRelation = 800f, HeldRelation = 300f;

        private sealed class Fellow
        {
            public int Event;
            public bool Holding;
            /// <summary>Round EV3: a survivor who has turned on a community (its id + 1; 0: on none): its players, members and followers are their enemies, and they theirs.</summary>
            public int Against;
        }

        /// <summary>By entity id. Never changed, only replaced (as ScBands' veto list): the relation between two bodies may be asked from any thread.</summary>
        private static volatile Dictionary<int, Fellow> fellows = new Dictionary<int, Fellow>();
        /// <summary>Any body of an event in the world: the faction postfix's one read.</summary>
        internal static volatile bool AnyFellow;

        /// <summary>One of an event's people, as their band stands now (made, holding, turned loose).</summary>
        internal static void Enroll(EntityAlive npc, Band b)
        {
            if (npc == null || b == null) return;
            int cid;
            EntityPlayer after = b.Loose && !b.IsRaiders ? ScPlayers.ByEntity(b.After) : null;
            fellows = new Dictionary<int, Fellow>(fellows) { [npc.entityId] = new Fellow { Event = b.EventId, Holding = b.Holding, Against = after != null && ScPlayers.TryCommunityOf(after, out cid) ? cid + 1 : 0 } };
            AnyFellow = true;
            EvRun run = ById(b.EventId);
            float mark = b.EventId + (b.Rough ? 0.5f : 0f) + (b.Guest ? 0.2f : 0f);
            ScCommunity.SetSynced(npc, EventCvar, run != null && run.Def.Nodes.Count > 0 && !b.IsRaiders ? mark : -mark);
        }

        /// <summary>No longer of an event (an ordinary stranger from now on).</summary>
        internal static void Discharge(EntityAlive npc)
        {
            if (npc == null) return;
            Forget(npc.entityId);
            ScCommunity.ClearSynced(npc, EventCvar);
        }

        internal static void Forget(int entityId)
        {
            if (!fellows.ContainsKey(entityId)) return;
            var left = new Dictionary<int, Fellow>(fellows);
            left.Remove(entityId);
            fellows = left;
            AnyFellow = left.Count > 0;
        }

        /// <summary>A body of a running event, on any machine (the synced mark).</summary>
        internal static bool IsEventBody(EntityAlive e) { return e != null && e.Buffs != null && e.Buffs.GetCustomVar(EventCvar) != 0f; }

        /// <summary>Round EV2: one of them who takes a player's first hit as what it is (friendly="false"), on any machine: no warnings, no softened damage.</summary>
        internal static bool IsRough(EntityAlive e)
        {
            float v = e != null && e.Buffs != null ? Mathf.Abs(e.Buffs.GetCustomVar(EventCvar)) : 0f;
            return v - Mathf.Floor(v) > 0.4f;
        }

        /// <summary>Round EV3: one of them who has been let in for the night, on any machine: a home's guest.</summary>
        internal static bool IsGuest(EntityAlive e)
        {
            float v = e != null && e.Buffs != null ? Mathf.Abs(e.Buffs.GetCustomVar(EventCvar)) : 0f;
            v -= Mathf.Floor(v);
            return (v > 0.1f && v < 0.3f) || v > 0.6f;
        }

        /// <summary>The community whose guest this is (the server's); -1: nobody's.</summary>
        internal static int HostOf(EntityAlive e) { EvRun run = RunOf(e); return run != null ? run.Cid : -1; }

        /// <summary>One of them with nothing to say: no talk with them on any machine.</summary>
        internal static bool IsMute(EntityAlive e) { return e != null && e.Buffs != null && e.Buffs.GetCustomVar(EventCvar) < 0f; }

        /// <summary>Waiting in ambush, its fire held (turrets and motion sensors leave it alone as people do). Host.</summary>
        internal static bool IsHolding(Entity e)
        {
            Fellow f;
            return AnyFellow && e != null && fellows.TryGetValue(e.entityId, out f) && f.Holding;
        }

        /// <summary>Somebody an ambush holds its fire on: a player, or one of the NPC framework's people (never the dead or an animal).</summary>
        internal static bool PlayersSide(EntityAlive e) { return e is EntityPlayer || ScNpc.IsFramework(e); }

        /// <summary>Whom somebody waiting in ambush leaves alone: the player's side, and the dead and the animals that are not after one of the event's.</summary>
        private static bool Leaves(EntityAlive e, int ev)
        {
            if (PlayersSide(e)) return true;
            Fellow f;
            EntityAlive after = e.GetAttackTarget() ?? e.GetRevengeTarget();
            return after == null || !fellows.TryGetValue(after.entityId, out f) || f.Event != ev;
        }

        /// <summary>Is this one after somebody of the same event as npc (then even people in hiding fight it)?</summary>
        internal static bool IsAfter(EntityAlive foe, EntityAlive npc)
        {
            Fellow f;
            return foe != null && npc != null && fellows.TryGetValue(npc.entityId, out f) && !Leaves(foe, f.Event);
        }

        /// <summary>Two of the same event.</summary>
        internal static bool Together(EntityAlive a, EntityAlive b)
        {
            Fellow x, y;
            return a != null && b != null && fellows.TryGetValue(a.entityId, out x) && fellows.TryGetValue(b.entityId, out y) && x.Event == y.Event;
        }

        /// <summary>The faction postfix's question for two bodies: a relation the events set between them (true), else nothing of theirs.</summary>
        internal static bool Truce(EntityAlive self, EntityAlive target, ref float relation)
        {
            if (self == null || target == null) return false;
            Dictionary<int, Fellow> all = fellows;
            Fellow a, b;
            bool ha = all.TryGetValue(self.entityId, out a), hb = all.TryGetValue(target.entityId, out b);
            if (!ha && !hb) return false;
            if (ha && hb && a.Event == b.Event) { relation = PactRelation; return true; }
            if ((ha && a.Holding && Leaves(target, a.Event)) || (hb && b.Holding && PlayersSide(self))) { relation = HeldRelation; return true; }
            if ((ha && a.Against > 0 && ScRelations.SideCid(target) == a.Against - 1) || (hb && b.Against > 0 && ScRelations.SideCid(self) == b.Against - 1)) { relation = 0f; return true; }
            return false;
        }
    }

    /// <summary>
    /// Round EV1: raiders (or anybody) gathering out of sight round a player while something keeps them busy, one a second, their fire
    /// held until the event turns them loose. Spots are drawn a few at a time and asked for a way to the player first; a spot somebody
    /// can see by the time its raider would come is dropped. None found: nobody comes, and there is no ambush.
    /// </summary>
    internal sealed class ScEventGather
    {
        private const int TriesPerSecond = 18, AskedAtOnce = 3;

        internal readonly Band Band;
        internal int Want;
        internal readonly int PlayerId;
        /// <summary>Whom to make, by their number: the event's own choice of class, look and weapons.</summary>
        private readonly Func<World, Band, int, Vector3, Vector3, EntityAlive> make;
        private readonly List<Vector3> ready = new List<Vector3>(), taken = new List<Vector3>();
        /// <summary>Round EV3: they lie in wait round this point, Min to Max meters off, and none of them is seen from there if there is any cover; null: round the player.</summary>
        internal Vector3? Round;
        internal float Min = ScEventSpots.HiddenMin, Max = ScEventSpots.HiddenMax;
        /// <summary>Round EV3: that point is a home's gate: outside its walls, buildings near by or not.</summary>
        internal EvGate Gate;
        private int looked;
        /// <summary>For so many seconds the ground there is readied (the path grid ends 38 m from a player), and only cover will do.</summary>
        private const int ReadySeconds = 3, CoverSeconds = 9;
        private float side = float.NaN;
        private int asked;
        internal int Made, Refused, NoWay, Lost;
        /// <summary>Nobody more comes (the event wants no more, or it is over), or not after this moment (the attack began: a talk soon over does not make it a small one).</summary>
        internal bool Closed;
        internal float CloseAt = float.MaxValue;

        internal ScEventGather(Band band, int want, EntityPlayer player, Func<World, Band, int, Vector3, Vector3, EntityAlive> make)
        {
            Band = band;
            Want = Math.Max(0, want);
            PlayerId = player != null ? player.entityId : -1;
            this.make = make;
        }

        internal bool Done { get { return Closed || Made >= Want || Time.unscaledTime >= CloseAt; } }

        /// <summary>One second: the next one comes when a spot is ready, and more spots are looked for. True: somebody came.</summary>
        internal bool Tick(World w)
        {
            EntityPlayer p = ScPlayers.ByEntity(PlayerId);
            if (Done || w == null || p == null || p.IsDead()) return false;
            Vector3 center = Round ?? p.position;
            if (Round.HasValue) AstarManager.Instance?.AddLocation(center, 64);
            else foreach (Vector3 s in taken) AstarManager.Instance?.AddLocationLine(s, p.position, 64);
            bool came = false;
            while (ready.Count > 0 && !came)
            {
                Vector3 s = ready[0];
                ready.RemoveAt(0);
                float d = ScRunners.XZ(s, center);
                if (d < Min * 0.75f || d > Max * 1.5f || ScEventSpots.Seen(w, s)) { Lost++; taken.Remove(s); continue; }
                EntityAlive npc = make(w, Band, Made, s, center);
                if (npc == null) { Closed = true; return false; }
                Made++;
                came = true;
            }
            if (Round.HasValue && looked++ < ReadySeconds) return came;
            int open = Want - Made - ready.Count - asked;
            for (int i = 0; i < Math.Min(open, AskedAtOnce); i++)
            {
                Vector3 s;
                if (Round.HasValue) side = float.NaN;                                       // on every side of it
                if (!ScEventSpots.Hidden(w, center, taken, ref side, Min, Max, TriesPerSecond, Round.HasValue && looked < CoverSeconds, out s, Gate))
                {
                    Refused++;
                    if (taken.Count == 0 && ready.Count == 0) side = float.NaN;      // that side has nothing: any other
                    break;
                }
                taken.Add(s);
                asked++;
                ScEventSpots.AskWay(s, center, ok =>
                {
                    asked--;
                    if (ok) { ready.Add(s); return; }
                    NoWay++;
                    taken.Remove(s);
                    if (taken.Count == 0) side = float.NaN;
                });
            }
            return came;
        }
    }
}
#endif
