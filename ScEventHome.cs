#if SC_V34
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>Round EV3: somebody of an event helps themselves from the home's boxes (the action Steal; ScEvents.TickTheft).</summary>
    internal sealed class EvTheft
    {
        /// <summary>The flags it leaves: how it went, and what is gone.</summary>
        public static readonly string[] Flags = { "stolen", "caught", "nothing", "took_food", "took_money" };

        public string Part = "";
        public int Food, Money;
        public bool WantsMoney;
        /// <summary>The boxes that hold what they want, the best first, and the spot beside each they would stand at; which one is being tried.</summary>
        public List<KeyValuePair<Vector3i, Vector3>> Boxes;
        public int Next;
        public Vector3i Box;
        /// <summary>Choosing, asking for a way, walking, at the box.</summary>
        public int Stage;
        public float Since;
        /// <summary>So many seconds were waited for the path grid; it has to be kept there (the players' own do not reach).</summary>
        public int Waits;
        public bool Far;
        public const int Choosing = 0, Asking = 1, Walking = 2, There = 3;
    }

    /// <summary>
    /// Round EV3 (research/events/R3_KNOCK.md): what an event does at a home - place="gate" and what goes with it. Somebody walks up to
    /// the gate (ScEventGate) and calls; let in (the action Go to="inside") they are the community's guest: its doors open for them, its
    /// traps spare them (Band.Guest), they walk to a spot indoors and stay there. What happens in the night hangs on the clock (the hook
    /// clock: an hour of the day, or so many hours after they came in). Somebody may help themselves from the boxes that have no lock on
    /// (Steal), or open the gate for others (Ambush near="gate", OpenGate, Attack through="gate"). Host only, main thread.
    /// </summary>
    internal static partial class ScEvents
    {
        /// <summary>To the gate from inside, then away: EventGo's own word for somebody who leaves a home.</summary>
        internal const string Out = "out", ToBox = "box";
        /// <summary>A gate event that finds no moment is dropped after this; it comes to a gate found no longer ago than this (seconds).</summary>
        private const float GatePlanSeconds = 180f;
        internal const float GateFresh = 60f;
        /// <summary>Somebody at the gate comes from at least this far (meters along the way), if nobody sees them there.</summary>
        private const float FromAtLeast = 8f;

        // ------------------------------------------------------------------ up to the gate ----

        /// <summary>One at the gate, planned: the gate is looked for, and once nobody sees the road to it, they come.</summary>
        private static void TickGate(World w, EvRun run)
        {
            if (++run.Waited > GatePlanSeconds) { Finish(run, "there was no moment to come to the gate"); return; }
            EntityPlayer p = AtHome(run.Cid);
            if (p == null) { Finish(run, "nobody is at home"); return; }
            string why = NotNow(w, p) ?? HomeBusy(w);
            if (why != null) { Finish(run, why); return; }
            EvGate g = ScEventGate.Known(GateFresh);
            if (g == null) { ScEventGate.Want(false, GateFresh); return; }
            if (!g.Found) { Finish(run, "the home has no gate: " + g.Why); return; }
            Vector3 from = g.Call;
            if (!run.InSight)
            {
                int i = g.Way.FindIndex(q => ScRunners.XZ(q, g.DoorAt) >= FromAtLeast && ScRunners.Settled(w, q) && !ScEventSpots.Seen(w, q));
                if (i < 0 || i >= g.Edge) return;                                             // somebody watches the way: later
                from = g.Way[i];
            }
            else if (!ScRunners.Settled(w, from)) return;
            run.Gate = g;
            run.ForPlayer = p.entityId;
            run.Place = g.Call;
            run.Look = g.DoorAt;
            Put(w, run, from);
            if (!run.Placed || !runs.Contains(run)) return;
            run.Touched = true;                                                               // that was tonight's, whatever becomes of them: nobody else comes for whoever died out there
            Vector3 side = Vector3.Cross(Vector3.up, g.DoorAt - g.Call).normalized;
            for (int k = 0; k < run.Def.Persons.Count; k++)                                   // the first right before it, the others beside them
            {
                Vector3 at = g.Call + side * (1.4f * ((k + 1) / 2) * (k % 2 == 1 ? 1f : -1f));
                Vector3i b = World.worldToBlockPos(at + Vector3.up * 0.1f);
                ScBands.EventGo(run.Bands[run.Def.Persons[k].Name], k > 0 && ScCommunity.StandableWalk(w, b.x, b.y, b.z) ? at : g.Call, g.DoorAt, "gate", false);
            }
        }

        /// <summary>Nobody came to the door for as long as they wait (wait_minutes): they go, and that was the visit.</summary>
        private static void NobodyAnswered(EvRun run)
        {
            run.Ending = true;
            run.Put.Clear();                                                                  // they do not call any more
            Say(run, "nobody came to the gate");
            Leave(new ScEventContext(run, NearestPlayer(run, 200f), null), "all");
        }

        /// <summary>The action Go: a person walks inside for the night, to the gate from outside, or to the door from inside.</summary>
        internal static void Go(ScEventContext c, string who, string to, bool fast)
        {
            EvRun run = c.Run;
            EvGate g = run.Gate;
            if (g == null) return;
            foreach (KeyValuePair<string, Band> kv in BandsOf(run, who))
            {
                Band b = kv.Value;
                if (run.Def.Person(kv.Key) == null || b.Loose) continue;
                if (b.LeavingSince >= 0f || b.GoesFor == Out)                                  // on their way already, and somebody asks them in after all
                {
                    b.LeavingSince = -1f;
                    run.Ending = false;
                }
                if (to != "gate")
                {
                    if (run.LetInAt == 0UL) run.LetInAt = Math.Max(1UL, c.World.worldTime);
                    b.Guest = true;
                }
                if (ScBands.EventGo(b, to == "inside" ? g.Floor : to == "door" ? g.Inner : g.Call, g.DoorAt, to, fast)) Say(run, "its " + kv.Key + " goes " + (to == "inside" ? "in, to " + World.worldToBlockPos(g.Floor) : "to the " + to));
            }
        }

        /// <summary>ScBands.TickGo: is there a way for them from where they are - through the gate, or a door with no lock on? The answer comes a moment later.</summary>
        internal static void CanWalk(Band b, EntityAlive npc, Vector3 to, Action<bool> done)
        {
            EvRun run = ById(b.EventId);
            if (run == null) { done(false); return; }
            using (Scope(run, null)) ScEventGate.Walkable(run.Gate, npc.position, to, done);
        }

        /// <summary>ScBands.TickGo: their way is on no path grid - a player's own ends 38 m from them: the home's from now on.</summary>
        internal static void KeepGrid(Band b)
        {
            EvRun run = ById(b.EventId);
            if (run != null) using (Scope(run, null)) ScEventGate.KeepGrid();
        }

        /// <summary>Somebody told to go somewhere is there, or (there: false) gets no farther and stays (ScBands.TickGo): a door shut to them, say. Then nothing they went for happens.</summary>
        internal static void OnThere(Band b, EntityAlive npc, string what, bool there)
        {
            EvRun run = ById(b.EventId);
            if (run == null) return;
            using (Scope(run, null))
            {
                if (what == Out)
                {
                    b.Guest = false;
                    Enroll(npc, b);
                    ScBands.EventLeave(b, ScZone.HasHome ? ScZone.Home.ToVector3Center() : run.Place, b.LeavesFast);
                }
                else if (what == ToBox)
                {
                    if (run.Theft == null) return;
                    run.Theft.Stage = there ? EvTheft.There : EvTheft.Choosing;                 // not there: the next box
                    run.Theft.Since = Time.unscaledTime;
                }
                else if (there) Fire(run, "arrived", NearestPlayer(run, 200f), npc, b.Part, what);
            }
        }

        /// <summary>A guest leaves by the gate they came in by, whatever is behind the walls. False: this one is no guest, or fights.</summary>
        private static bool LeavesByGate(EvRun run, Band b, bool fast)
        {
            if (!b.Guest || run.Gate == null || b.Loose || b.LeavingSince >= 0f) return false;
            if (run.Theft != null && string.Equals(run.Theft.Part, b.Part, StringComparison.OrdinalIgnoreCase)) run.Theft = null;
            return ScBands.EventGo(b, run.Gate.Call, run.Gate.From, Out, fast);
        }

        /// <summary>ScDoors: may this guest open that door of the home? The gate they came by, and any without a lock on.</summary>
        internal static bool GuestOpens(EntityAlive npc, TileEntityComposite te, Vector3i door)
        {
            EvRun run = RunOf(npc);
            return run != null && ScEventGate.GuestOpens(ScCommunity.World, run.Gate, te, door);
        }

        /// <summary>The action OpenGate: the gate swings open and is held open for so long, if it is a door the community's people may open.</summary>
        internal static void OpenGate(ScEventContext c, float seconds)
        {
            EvRun run = c.Run;
            if (run.Gate == null || !run.Gate.HasDoor) return;
            if (!ScEventGate.Opens(run.Gate)) { Say(run, "its gate at " + run.Gate.Door + " is none that can be opened"); return; }
            EntityAlive by = run.Bands.Values.SelectMany(ScBands.EventBodies).FirstOrDefault();
            if (ScDoors.Hold(c.World, run.Gate.Door, seconds, by != null ? by.entityId : -1)) Say(run, "the gate at " + run.Gate.Door + " is open, for " + Mathf.RoundToInt(seconds) + " s");
        }

        internal static string OnlyAtGate(string what) { return what + " works with place=\"gate\" only"; }

        /// <summary>The requirement HomeQuiet.</summary>
        internal static bool HomeQuiet(ScEventContext c, bool opens)
        {
            EvRun run = c.Run;
            EntityPlayer p = AtHome(run.Cid);
            if (p == null || run.Gate == null || (NotNow(c.World, p) ?? HomeBusy(c.World)) != null) return false;
            return !opens || !run.Gate.HasDoor || ScEventGate.Opens(run.Gate);
        }

        /// <summary>Raiders of an event are in this community's home, or at its gate and on their way in: no horde is called on top of them (ScBaseAttack.WhyNoCall).</summary>
        internal static bool RaidAt(int cid)
        {
            foreach (EvRun run in runs) if (run.Cid == cid && run.Gate != null && run.Fighting && !run.Won) return true;
            return false;
        }

        /// <summary>
        /// Somebody turned loose at a home has not seen a player, nor been seen by one, for a long time - stuck in the yard, behind a door
        /// nobody opened: they give it up and go. (On the road that needs no rule: the player walks on.)
        /// </summary>
        internal static bool GaveUp(Band b, List<EntityAlive> live, float t)
        {
            EvRun run = ById(b.EventId);
            if (run == null || run.Gate == null) return false;
            World w = ScCommunity.World;
            bool busy = b.IdleSince <= 0f || live.Exists(e =>
            {
                EntityAlive foe = e.GetAttackTarget();
                return ScEventSpots.Seen(w, e.position) || (foe != null && !foe.IsDead() && e.CanSee(foe));
            });
            if (busy) { b.IdleSince = t; return false; }
            if (t - b.IdleSince < GiveUpSeconds) return false;
            Say(run, live.Count + " of its " + b.Part + " found nobody to fight and give it up");
            run.GaveUp = true;
            b.Loose = false;
            b.Through = null;
            ScBands.EventLeave(b, ScZone.HasHome ? ScZone.Home.ToVector3Center() : run.Place, true);
            return true;
        }
        private const float GiveUpSeconds = 120f;

        // ------------------------------------------------------------------ the clock ----

        /// <summary>When a hook clock is due, and until when: world times. False: not yet known.</summary>
        private static bool Span(EvRun run, EvHook h, out ulong from, out ulong to)
        {
            ulong since = run.LetInAt > 0UL ? run.LetInAt : run.BeganAt;
            from = h.After >= 0f ? since + (ulong)(h.After * 1000f) : NextHour(run.BeganAt, h.Hour);
            to = h.Until >= 0f ? NextHour(h.After >= 0f ? since : from, h.Until) : ulong.MaxValue;               // let in shortly before until=: not tonight any more
            return run.BeganAt > 0UL;
        }

        /// <summary>The next time after this one that the clock shows so many hours.</summary>
        private static ulong NextHour(ulong after, float hour)
        {
            ulong at = after - after % DayTicks + (ulong)(hour * 1000f);
            return at > after ? at : at + DayTicks;
        }

        /// <summary>The hooks clock: from their hour on, the first moment their conditions hold - once.</summary>
        private static void Clock(World w, EvRun run)
        {
            ulong now = w.worldTime;
            if (now + 2000UL < run.BeganAt) { if (run.LetInAt > 0UL) run.LetInAt = Math.Max(1UL, now); run.BeganAt = Math.Max(1UL, now); }       // the world's clock was set back
            foreach (EvHook h in run.Def.Hooks)
            {
                ulong from, to;
                if (h.On != "clock" || run.Fired.Contains(h) || !Span(run, h, out from, out to) || now < from || now >= to) continue;
                ScEventContext c = Now(run, h);
                if (!h.When.Holds(c)) continue;
                run.Fired.Add(h);
                Do(run, h.Actions, c);
                if (!runs.Contains(run)) return;
            }
        }

        /// <summary>What a hook clock asks its conditions about; a chance among them is rolled once, not every second.</summary>
        private static ScEventContext Now(EvRun run, EvHook h)
        {
            int time;
            if (!run.Inside.TryGetValue(h, out time)) run.Inside[h] = time = ++run.Times;
            return new ScEventContext(run, NearestPlayer(run, 200f), null) { Asking = -time };
        }

        /// <summary>Something is still to come though nobody of the event is left: the note the next morning.</summary>
        private static bool Ahead(World w, EvRun run)
        {
            foreach (EvHook h in run.Def.Hooks)
            {
                ulong from, to;
                if (h.On == "clock" && !run.Fired.Contains(h) && Span(run, h, out from, out to) && from < to && w.worldTime < to && h.When.Holds(Now(run, h))) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ the community's own people ----

        /// <summary>The community's people near a player who are up and free - or on watch - the nearest first.</summary>
        internal static List<EntityAlive> Residents(Vector3 at, float range)
        {
            var l = new List<EntityAlive>();
            foreach (Member m in ScRegistry.Members.Values)
            {
                EntityAlive npc = m.Status == MemberStatus.Resident ? ScCommunity.FindNpc(m.Id) : null;
                if (npc == null || npc.IsDead() || Vector3.Distance(npc.position, at) > range || ScSleep.IsAsleep(npc) || ScDowned.IsDown(npc)) continue;
                if (ScWatch.OnWatch(m) || ScSocial.MemberWhy(m, npc) == null) l.Add(npc);
            }
            l.Sort((a, b) => (a.position - at).sqrMagnitude.CompareTo((b.position - at).sqrMagnitude));
            return l;
        }

        // ------------------------------------------------------------------ the theft ----

        /// <summary>The action Steal: from now on somebody waits for a moment when nobody sees them, goes to a box without a lock and takes something.</summary>
        internal static void Steal(ScEventContext c, string who, int food, int money)
        {
            EvRun run = c.Run;
            KeyValuePair<string, Band> kv = BandsOf(run, who.Length > 0 ? who : run.Def.Persons.Count > 0 ? run.Def.Persons[0].Name : "").FirstOrDefault();
            if (run.Theft != null || kv.Value == null || kv.Value.Loose) return;
            run.Theft = new EvTheft { Part = kv.Key, Food = food, Money = money, Since = Time.unscaledTime };
            Say(run, "its " + kv.Key + " looks for something to take");
        }

        private static bool IsFood(ItemValue iv) { return iv.ItemClass != null && iv.ItemClass.GetItemName() != "foodRottingFlesh" && ScCategories.Is(iv.ItemClass, Resource.Food); }

        private static Func<ItemValue, bool> Coins()
        {
            int type = ItemClass.GetItem(string.IsNullOrEmpty(TraderInfo.CurrencyItem) ? "casinoCoin" : TraderInfo.CurrencyItem).type;
            return iv => iv.type == type;
        }

        private static void TickTheft(World w, EvRun run, float t)
        {
            EvTheft f = run.Theft;
            Band b;
            EntityAlive npc = run.Bands.TryGetValue(f.Part, out b) ? ScBands.EventBodies(b).FirstOrDefault() : null;
            if (npc == null || b.Loose || b.LeavingSince >= 0f) { run.Theft = null; return; }
            if (f.Far && f.Stage != EvTheft.There) ScEventGate.KeepGrid();
            switch (f.Stage)
            {
                case EvTheft.Choosing:
                    if (ScMilIntro.InTalk(npc) || ScBands.InFight(npc) || Watched(w, npc)) return;                          // not before somebody's eyes
                    Choose(w, run, f, npc);
                    return;
                case EvTheft.Walking:
                    if (b.GoesFor != ToBox) { f.Stage = EvTheft.Choosing; f.Boxes = null; }                                  // sent somewhere else in the meantime
                    return;
                case EvTheft.There:
                    if (t - f.Since < TakeSeconds) return;
                    if (ScMilIntro.InTalk(npc) || Watched(w, npc) || Noticed(w, npc)) { TheftOver(run, npc, "caught"); return; }
                    Take(run, f, npc);
                    return;
            }
        }
        /// <summary>So long they stand at the box; a player who looks at them from this near sees what they are doing; one of the community's people notices it, this often.</summary>
        private const float TakeSeconds = 4f, WatchedFrom = 30f, NoticedFrom = 14f, NoticedShare = 0.6f;
        private const int GridWaits = 20;

        private static bool Watched(World w, EntityAlive npc)
        {
            return ScPlayers.All.Any(p => p != null && !p.IsDead() && ScRunners.XZ(p.position, npc.position) <= WatchedFrom) && ScEventSpots.Seen(w, npc.position);
        }

        private static bool Noticed(World w, EntityAlive npc)
        {
            Vector3 eye = npc.position + Vector3.up * 1.4f;
            return Residents(npc.position, NoticedFrom).Any(e => ScShelter.ClearLine(w, e.position + Vector3.up * 1.6f, eye, false)) && w.GetGameRandom().RandomFloat < NoticedShare;
        }

        /// <summary>Dukes or food, whatever the unlocked boxes hold (either, at random, where they hold both), and a box they can walk up to. None in reach - behind a door that is locked to them, say: nothing.</summary>
        private static void Choose(World w, EvRun run, EvTheft f, EntityAlive npc)
        {
            if (f.Boxes == null)
            {
                Func<ItemValue, bool> coins = Coins();
                List<KeyValuePair<Vector3i, TEFeatureStorage>> all = ScStorage.UnlockedBoxes().ToList(), money = all.Where(q => ScStorage.CountIn(q.Value, coins) > 0).ToList(), food = all.Where(q => ScStorage.CountIn(q.Value, IsFood) > 0).ToList();
                if (f.Money <= 0) money.Clear();
                if (f.Food <= 0) food.Clear();
                if (money.Count + food.Count == 0) { TheftOver(run, npc, "nothing"); return; }
                f.WantsMoney = money.Count > 0 && (food.Count == 0 || w.GetGameRandom().RandomFloat < 0.5f);
                Func<ItemValue, bool> want = f.WantsMoney ? coins : IsFood;
                int most = f.WantsMoney ? f.Money : f.Food;
                f.Boxes = new List<KeyValuePair<Vector3i, Vector3>>();
                f.Next = 0;
                foreach (KeyValuePair<Vector3i, TEFeatureStorage> q in (f.WantsMoney ? money : food).OrderByDescending(q => Math.Min(most, ScStorage.CountIn(q.Value, want))).ThenBy(q => (q.Key.ToVector3Center() - npc.position).sqrMagnitude).Take(8))
                {
                    Vector3 at;
                    if (BesideBox(w, q.Key, npc.position, out at)) f.Boxes.Add(new KeyValuePair<Vector3i, Vector3>(q.Key, at));
                }
            }
            if (f.Next >= f.Boxes.Count) { TheftOver(run, npc, "nothing"); return; }
            KeyValuePair<Vector3i, Vector3> box = f.Boxes[f.Next];
            if (!ScEventGate.OnGrid(npc.position, box.Value) && f.Waits++ < GridWaits) { f.Far = true; return; }      // it is made from now on (KeepGrid)
            f.Next++;
            f.Stage = EvTheft.Asking;
            ScEventGate.Walkable(run.Gate, npc.position, box.Value, ok =>
            {
                if (run.Theft != f || f.Stage != EvTheft.Asking) return;
                Band b;
                f.Stage = EvTheft.Choosing;                                             // no way: the next box, a second later
                if (!ok || !run.Bands.TryGetValue(f.Part, out b)) return;
                f.Box = box.Key;
                f.Stage = EvTheft.Walking;
                using (Scope(run, null)) if (!ScBands.EventGo(b, box.Value, box.Key.ToVector3Center(), ToBox, false)) run.Theft = null;
            });
        }

        /// <summary>A spot right beside a box, on its level or a step below, the nearest to them.</summary>
        private static bool BesideBox(World w, Vector3i box, Vector3 from, out Vector3 at)
        {
            at = Vector3.zero;
            float best = float.MaxValue;
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                    for (int dy = 0; dy >= -1; dy--)
                    {
                        if (dx == 0 && dz == 0) continue;
                        if (!ScCommunity.StandableWalk(w, box.x + dx, box.y + dy, box.z + dz)) continue;
                        var q = new Vector3(box.x + dx + 0.5f, box.y + dy, box.z + dz + 0.5f);
                        float d = (q - from).sqrMagnitude + (dx != 0 && dz != 0 ? 4f : 0f);
                        if (d < best) { best = d; at = q; }
                    }
            return best < float.MaxValue;
        }

        private static void Take(EvRun run, EvTheft f, EntityAlive npc)
        {
            int got = 0;
            foreach (KeyValuePair<Vector3i, TEFeatureStorage> q in ScStorage.UnlockedBoxes().Where(q => q.Key == f.Box).ToList())
                got += ScStorage.TakeFrom(q.Key, q.Value, f.WantsMoney ? Coins() : IsFood, (f.WantsMoney ? f.Money : f.Food) - got, run.Given);      // with them wherever they go: DropGiven
            if (got == 0) { TheftOver(run, npc, "nothing"); return; }
            run.Took = got;
            run.Flags.Add(f.WantsMoney ? "took_money" : "took_food");
            Say(run, "its " + f.Part + " took " + got + (f.WantsMoney ? " dukes" : " food items") + " from the home's boxes");
            TheftOver(run, npc, "stolen");
        }

        private static void TheftOver(EvRun run, EntityAlive npc, string flag)
        {
            string part = run.Theft.Part;
            run.Theft = null;
            run.Flags.Add(flag);
            run.Changed = true;
            Say(run, "its " + part + ": " + flag);
            Fire(run, "theft", NearestPlayer(run, 200f), npc, part);
        }
    }
}
#endif
