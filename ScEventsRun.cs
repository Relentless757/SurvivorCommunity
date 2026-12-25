#if SC_V34
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>The talk of an event (or of a survivor's story): whom, which statement, who is talking to them. Every change counts Seq up.</summary>
    internal sealed class EvTalk
    {
        public int Npc = -1, By = -1, Seq = 1;
        /// <summary>Where they last talked.</summary>
        public Vector3 At;
        public EvNode Node;
        /// <summary>The statement's words (one of its texts), and what an action added behind them.</summary>
        public string Text = "";
        public readonly List<ScEncToken> Notes = new List<ScEncToken>();
        /// <summary>The last statement leads nowhere: there is nothing more to say.</summary>
        public bool Over;
        /// <summary>The ordinary talk goes on from here (one of SC's own statements; "start": wherever it begins).</summary>
        public string Goto = "";
    }

    /// <summary>One event under way. Session only: a world closed in the middle of one forgets it.</summary>
    internal sealed class EvRun
    {
        public sealed class Later
        {
            public float At;
            public ScEventAction Action;
            public int Player, Npc;
        }

        public int Id, Cid;
        public EvDef Def;
        public readonly Dictionary<string, string> Rolls = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> Flags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Where it takes place, and what they face there.</summary>
        public Vector3 Place, Look;
        public bool Placed;
        public float PlacedAt = -1f, SettledAt = -1f;
        /// <summary>For how many seconds it has waited: planned, then with nobody near its people (counted: the clock runs on while the game is paused).</summary>
        public int Waited;
        /// <summary>When a player's hit on one of its bands was last answered (OnHit).</summary>
        public readonly Dictionary<Band, float> HitAt = new Dictionary<Band, float>();
        /// <summary>Something happened: whoever is in a talk with them may have other answers now (EveryFrame).</summary>
        public bool Changed;
        /// <summary>The player it was planned for (entity id).</summary>
        public int ForPlayer = -1;
        /// <summary>Round EV2, place=vehicle: the vehicle it takes place at (entity id; -1: none), where that stands, and its class - the key of its name.</summary>
        public int Vehicle = -1;
        public Vector3 VehicleAt;
        public string VehicleClass = "";
        public bool VehicleGone;
        public readonly Dictionary<string, Band> Bands = new Dictionary<string, Band>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, List<int>> Zombies = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Round EV3: its crates (entity ids), and those somebody has opened or broken.</summary>
        public readonly Dictionary<string, int> Crates = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> Opened = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Round EV2: whom each group of the dead was brought for (entity id): Chase.</summary>
        public readonly Dictionary<string, int> Prey = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, Vector3> LastAt = new Dictionary<string, Vector3>(StringComparer.OrdinalIgnoreCase);
        public readonly List<ScEventGather> Gathers = new List<ScEventGather>();
        public readonly List<Later> Put = new List<Later>();
        public readonly HashSet<EvHook> Fired = new HashSet<EvHook>();
        /// <summary>The hooks near and away whose player is there (or gone) now: which time this is, counted through the event; 0 once they ran, this time.</summary>
        public readonly Dictionary<EvHook, int> Inside = new Dictionary<EvHook, int>();
        public int Times;
        /// <summary>The statements said so far and the answers given (their actions run once), and the closing answers that did something (offered once).</summary>
        public readonly HashSet<EvNode> Said = new HashSet<EvNode>();
        public readonly HashSet<EvChoice> Answered = new HashSet<EvChoice>(), Picked = new HashSet<EvChoice>();
        /// <summary>What a chance came to (ScEventContext.Asking): an answer does not flicker, and nobody has a new chance every second.</summary>
        public readonly Dictionary<ScEventRequirement, KeyValuePair<int, float>> Chances = new Dictionary<ScEventRequirement, KeyValuePair<int, float>>();
        /// <summary>Where the next talk begins (the action Talk); "": at "start".</summary>
        public string TalkFrom = "";
        /// <summary>A plan is dropped when every player is farther from its place than this.</summary>
        public float PlanRange;
        public EvTalk Talk;
        /// <summary>Somebody dealt with it (talked, fought, stood by them for a while): it counts as today's event.</summary>
        public bool Touched;
        /// <summary>Put before the player's eyes by the console (sc event start NAME here): whoever belongs there from the start appears there too.</summary>
        public bool InSight;
        public float HeardFor;
        public bool Fighting, Won, Ending;
        /// <summary>Round EV3: in the save already as one that came (NoteNow). The home's gate it is at (place=gate). When it began, and when somebody was let in (world times; 0: not).</summary>
        public bool Noted;
        public EvGate Gate;
        public ulong BeganAt, LetInAt;
        /// <summary>Round EV3: somebody is about to steal; how many pieces were taken; whom of the community the requirement Member found last; how many of its people died.</summary>
        public EvTheft Theft;
        public int Took, Member = -1, Dead;
        /// <summary>Round EV3: some of its people found nobody to fight and went (ScEvents.GaveUp); since when no player is anywhere near (0: one is).</summary>
        public bool GaveUp;
        public float AloneSince;
        public readonly List<ItemStack> Given = new List<ItemStack>();
        /// <summary>While a choice is answered: the player whose machine puts these into their bag with the answer.</summary>
        public EntityPlayer AnswerTo;
        public readonly List<ItemStack> Answer = new List<ItemStack>();

        /// <summary>Where its first person (or group) is now, or was last; with nobody but people in hiding: its place.</summary>
        public Vector3 Where
        {
            get
            {
                string first = Def.Persons.Count > 0 ? Def.Persons[0].Name : Def.Groups.Count > 0 ? Def.Groups[0].Name : "";
                Vector3 at;
                Band b;
                if (Def.Persons.Count == 0 && Bands.TryGetValue(first, out b) && b.Holding) return Place;
                return LastAt.TryGetValue(first, out at) ? at : Place;
            }
        }

        public void Give(EntityPlayer p, ItemStack s)
        {
            if (p == null || s == null || s.IsEmpty()) return;
            if (AnswerTo != null && ReferenceEquals(p, AnswerTo)) { Answer.Add(s); return; }
            EntityPlayerLocal lp = p as EntityPlayerLocal;
            if (lp != null) { ScItemTx.GiveToLocal(lp, new[] { s }); return; }
            string give = ScNet.ClientMatches(p) ? ScItemTx.StacksToHint(new[] { s }) : null;                              // round EV3: into a joined player's bag as well, not to their feet
            if (give == null || !ScNet.ToPlayer(p, () => NetPackageManager.GetPackage<NetPackageScGive>().Setup(give), null)) GameManager.Instance.ItemDropServer(s, p.GetDropPosition(), Vector3.zero, -1, 60f);
        }
    }

    /// <summary>
    /// Round EV1: an event from its place on the road to its end (ScEvents.cs: its people's truce; ScEventsPlan.cs: when and where one
    /// comes; ScEventTalk.cs: its talk). In its community's scope, once a second:
    ///  - planned: a spot ahead of the player; its persons are made there once a player is near enough for the ground to be there, and
    ///    nobody watches;
    ///  - there: they wait, call out (the hook near), are talked to (talk, closed), hit (hit) or left alone;
    ///  - a group told to wait in ambush gathers out of sight while the talk lasts (ScEventGather) and holds its fire until an Attack;
    ///  - a fight: over when everybody turned loose is dead (won);
    ///  - the end: nobody of it left, or no player near and nobody watching.
    /// What happens in between is the file's (EvHook, the statements' and the responses' actions). Host only, main thread.
    /// </summary>
    internal static partial class ScEvents
    {
        /// <summary>A plan nobody comes near is dropped after this (seconds), or farther than this from every player (meters).</summary>
        private const float PlanSeconds = 240f, PlanRange = 280f;
        /// <summary>Everybody of an event is let go once no player is this near and nobody sees them.</summary>
        private const float AloneRange = 180f;
        /// <summary>A player who stood by somebody calling this long (seconds) has met them, talk or not.</summary>
        private const float HeardSeconds = 6f, HeardRange = 25f;
        /// <summary>An event told to end is over after this long, whoever still walks (seconds).</summary>
        private const float EndingSeconds = 320f;
        /// <summary>People still on their way into hiding when the attack begins may come for this long (seconds).</summary>
        private const float LateSeconds = 6f;
        /// <summary>Hits on one band within this long are one (seconds).</summary>
        private const float SameHitSeconds = 1.5f;

        private static readonly List<EvRun> runs = new List<EvRun>();
        private static int nextRun;
        private static bool anyPut;
        private static float nextTick;

        internal static List<EvRun> Runs { get { return runs; } }

        internal static EvRun ById(int id)
        {
            for (int i = 0; i < runs.Count; i++) if (runs[i].Id == id) return runs[i];
            return null;
        }

        /// <summary>The event this body belongs to (the server's), or null.</summary>
        internal static EvRun RunOf(EntityAlive npc)
        {
            Fellow f;
            return npc != null && fellows.TryGetValue(npc.entityId, out f) ? ById(f.Event) : null;
        }

        /// <summary>
        /// Whose community what an event does is done in: the player's it is about - whoever helps the stranger gets the thanks, the tip
        /// and the survivor, one of the event's community or not - else the event's own (community 0 once that one is gone).
        /// </summary>
        internal static ScScope Scope(EvRun run, EntityPlayer p)
        {
            int cid;
            if (p == null || !ScPlayers.TryCommunityOf(p, out cid)) cid = ScCommunities.ById(run.Cid) != null ? run.Cid : 0;
            return ScRegistry.Use(cid);
        }

        /// <summary>ScMembership.Merge: a community's events, the one under way too, are the other's now.</summary>
        internal static void Moved(CommunityState from, CommunityState into)
        {
            if (from == null || into == null) return;
            into.Events.Take(from.Events);
            foreach (EvRun run in runs) if (run.Cid == from.Id) run.Cid = into.Id;
        }

        internal static EvRun OfCommunity(int cid)
        {
            for (int i = 0; i < runs.Count; i++) if (runs[i].Cid == cid) return runs[i];
            return null;
        }

        /// <summary>No event carries into another world (ModApi).</summary>
        internal static void Reset()
        {
            runs.Clear();
            fellows = new Dictionary<int, Fellow>();
            AnyFellow = false;
            anyPut = false;
            nextTick = 0f;
            ScBands.TurnNobody();
            ResetPlans();
            ScEventTalk.Reset();
            ScEventDefs.Reset();
        }

        private static void Say(EvRun run, string what) { ScLog.Out("event " + run.Id + " '" + run.Def.Name + "': " + what); }

        // ------------------------------------------------------------------ starting one ----

        /// <summary>A new event of this community: its rolls drawn (rolls: some set by the console), planned at a place.</summary>
        internal static EvRun Begin(EvDef d, EntityPlayer p, Vector3 place, Vector3 look, Dictionary<string, string> set, EntityVehicle car = null)
        {
            GameRandom r = ScCommunity.World.GetGameRandom();
            var run = new EvRun { Id = ++nextRun, Def = d, Cid = ScRegistry.CurrentId, Place = place, Look = look, ForPlayer = p != null ? p.entityId : -1 };
            if (car != null) { run.Vehicle = car.entityId; run.VehicleAt = car.position; run.VehicleClass = EntityClass.list[car.entityClass].entityClassName; }
            foreach (EvRoll roll in d.Rolls)
            {
                string v;
                run.Rolls[roll.Name] = set != null && set.TryGetValue(roll.Name, out v) ? v : Draw(roll, r);
            }
            run.PlanRange = Mathf.Max(PlanRange, (p != null ? ScRunners.XZ(p.position, place) : 0f) + 80f);
            runs.Add(run);
            Say(run, "planned for " + (p != null ? p.EntityName : "nobody") + " at " + World.worldToBlockPos(place)
                + (run.Rolls.Count > 0 ? " (" + string.Join(", ", run.Rolls.Select(q => q.Key + " " + q.Value)) + ")" : "")
                + (p != null ? ", " + Mathf.RoundToInt(ScRunners.XZ(p.position, place)) + " m " + (car != null ? "away, at their " + ScDriveTest.CarName(car) : "ahead") : ""));
            return run;
        }

        /// <summary>One value by weight; a roll that follows a setting: its last value by that chance, the others share the rest.</summary>
        private static string Draw(EvRoll roll, GameRandom r)
        {
            int n = roll.Values.Count;
            if (roll.Setting.Length > 0 && n > 1)
            {
                if (r.RandomFloat < ScConfig.EventFakeChance) return roll.Values[n - 1].Key;
                n--;
            }
            float total = 0f;
            for (int i = 0; i < n; i++) total += roll.Values[i].Value;
            float x = r.RandomFloat * total;
            for (int i = 0; i < n; i++) { x -= roll.Values[i].Value; if (x < 0f) return roll.Values[i].Key; }
            return roll.Values[n - 1].Key;
        }

        // ------------------------------------------------------------------ the tick ----

        /// <summary>ScTicker, once a second for each community with a player online, in its scope: its next event.</summary>
        internal static void Tick(World w, EntityPlayer anchor)
        {
            if (w == null || !ScRegistry.Loaded || !ScCommunity.IsHost) return;
            try { TickPlan(w, anchor, Time.unscaledTime); }
            catch (Exception e) { ScLog.Once("event-plan", e); }
        }

        /// <summary>
        /// Once a second: every event under way, whoever is online - its community may have nobody left, or be gone itself, while
        /// another's players stand in the middle of it.
        /// </summary>
        private static void TickRuns(World w, float t)
        {
            for (int i = runs.Count - 1; i >= 0; i--)
            {
                EvRun run = runs[i];
                try { using (Scope(run, null)) TickRun(w, run, t); }
                catch (Exception e)
                {
                    ScLog.Once("event-tick-" + run.Def.Name, e);
                    Finish(run, "it went wrong (see the log)");
                }
            }
        }

        /// <summary>Every frame: the events under way, once a second, and the actions that waited for their delay.</summary>
        internal static void EveryFrame()
        {
            if (runs.Count == 0) { anyPut = false; ScBands.TurnNobody(); return; }
            World w = ScCommunity.World;
            if (w == null || !ScRegistry.Loaded || !ScCommunity.IsHost || GameManager.Instance.IsPaused()) return;
            float t = Time.unscaledTime;
            if (t >= nextTick || nextTick > t + 5f) { nextTick = t + 1f; TickRuns(w, t); }
            ScBands.TurnStep(w);
            for (int i = runs.Count - 1; i >= 0; i--) Renew(runs[i]);
            if (!anyPut) return;
            bool left = false;
            for (int i = runs.Count - 1; i >= 0; i--)
            {
                EvRun run = runs[i];
                for (int k = 0; k < run.Put.Count; k++)
                {
                    EvRun.Later l = run.Put[k];
                    if (t < l.At) { left = true; continue; }
                    run.Put.RemoveAt(k--);
                    EntityPlayer p = ScPlayers.ByEntity(l.Player) ?? NearestPlayer(run, 200f);
                    using (Scope(run, p)) l.Action.Do(new ScEventContext(run, p, Body(l.Npc)));
                    if (!l.Action.OnlyShown) run.Changed = true;
                }
            }
            anyPut = left;
        }

        /// <summary>Something happened in the middle of a talk: whoever has their window open with them sees their answers anew.</summary>
        private static void Renew(EvRun run)
        {
            if (!run.Changed) return;
            run.Changed = false;
            EntityAlive with = run.Talk != null && run.Talk.By >= 0 ? Body(run.Talk.Npc) : null;
            if (with != null && ReferenceEquals(RunOf(with), run)) ScEventTalk.Renew(with, null);
        }

        private static EntityAlive Body(int id)
        {
            World w = ScCommunity.World;
            return id >= 0 && w != null ? w.GetEntity(id) as EntityAlive : null;
        }

        /// <summary>Its living bodies: all, those who fight, those in hiding. And where each of its people is now.</summary>
        private static void Count(EvRun run, out int bodies, out int loose, out int hiding)
        {
            bodies = loose = hiding = 0;
            foreach (KeyValuePair<string, Band> kv in run.Bands)
            {
                List<EntityAlive> list = ScBands.EventBodies(kv.Value);
                if (list.Count > 0) run.LastAt[kv.Key] = list[0].position;
                bodies += list.Count;
                if (kv.Value.Loose) loose += list.Count;
                if (kv.Value.Holding) hiding += list.Count;
            }
            foreach (List<int> ids in run.Zombies.Values)
            {
                ids.RemoveAll(id => { EntityAlive z = Body(id); return z == null || z.IsDead(); });
                bodies += ids.Count;
                loose += ids.Count;
            }
        }

        /// <summary>
        /// Round EV2, once a second: the dead stay after whom they were brought for. The game's own AI drops a target it cannot see for a
        /// moment (EAISetNearestEntityAsTarget.Continue): it is given again, and the ground they are on is on the path grid. That one dead: the
        /// nearest player. The fight's markers come once they are near a player: nothing gives them away before.
        /// </summary>
        private static void Chase(EvRun run)
        {
            float marks = run.Bands.Values.Any(b => b.With) ? ChaseRange : MarkRange;           // whom they were after is with you: now the last of them can be found
            foreach (KeyValuePair<string, List<int>> kv in run.Zombies)
            {
                int id;
                EntityAlive prey = run.Prey.TryGetValue(kv.Key, out id) ? Body(id) : null;
                if (prey == null || prey.IsDead()) prey = NearestPlayer(run, ChaseRange);
                if (prey == null) continue;
                Vector3 sum = Vector3.zero;
                int n = 0;
                foreach (int z in kv.Value)
                {
                    EntityAlive e = Body(z), after = e != null ? e.GetAttackTarget() : null;
                    if (e == null || e.IsDead()) continue;
                    sum += e.position;
                    n++;
                    if ((after == null || after.IsDead()) && ScRunners.XZ(e.position, prey.position) <= ChaseRange) e.SetAttackTarget(prey, 1200);
                    if (ScPlayers.All.Any(q => q != null && !q.IsDead() && ScRunners.XZ(q.position, e.position) <= marks)) ScFightMarkers.Mark(e, ScRegistry.CurrentId);
                }
                if (n > 0 && AstarManager.Instance != null) AstarManager.Instance.AddLocation(sum / n, 64);
            }
        }
        private const float ChaseRange = 90f, MarkRange = 40f;

        private static void TickRun(World w, EvRun run, float t)
        {
            if (!run.Placed) { if (run.Def.AtGate) TickGate(w, run); else TickPlanned(w, run, t); return; }
            NoteNow(run);
            foreach (ScEventGather g in run.Gathers) g.Tick(w);
            if (run.Zombies.Count > 0) Chase(run);
            int bodies, loose, hiding;
            Count(run, out bodies, out loose, out hiding);
            bool talking = run.Talk != null && run.Talk.By >= 0;
            if (talking)
            {
                EntityAlive with = Body(run.Talk.Npc);
                if (with == null || with.IsDead()) { run.Talk.By = -1; talking = false; }
                else if (!ScMilIntro.InTalk(with)) { OnTalkClosed(run.Talk.By, run.Talk.Npc); talking = false; }
            }
            if (run.Crates.Count > 0) LookAtCrates(w, run);
            // at a gate they wait for somebody to open, whoever is near; let in, they stay as long as the night
            run.Waited = talking || (run.Gate != null ? run.Bands.Values.Any(b => b.Guest) : NearestPlayer(run, HeardRange) != null) ? 0 : run.Waited + 1;
            Clock(w, run);
            if (!runs.Contains(run)) return;
            if (run.Theft != null) TickTheft(w, run, t);
            if (run.Gate != null && !run.Ending && !run.Fighting && run.LetInAt == 0UL && run.Waited > run.Def.WaitMinutes * 60f) NobodyAnswered(run);
            Near(run);
            if (!run.Fighting || run.Won) foreach (Band b in run.Bands.Values) if (b.RunTo >= 0 && b.With) b.RunTo = -1;       // nobody is after them (any more): they are there, that is all
            if ((!run.Fighting || run.Won) && !talking && run.Talk != null) Away(run);
            if (run.Vehicle >= 0) AtVehicle(w, run, talking);
            Count(run, out bodies, out loose, out hiding);                                // a hook may have brought somebody just now
            if (run.Fighting && !run.Won && loose == 0 && !Coming(run, true) && run.Gathers.TrueForAll(g => g.Done))
            {
                if (run.Dead == 0 && run.Zombies.Count == 0) { Finish(run, run.GaveUp ? "they gave it up" : "nobody came to fight"); return; }      // round EV3: nobody fell, nobody won
                run.Won = true;                                                          // whoever runs to a player still comes over, and tries again at once where they held out
                foreach (Band b in run.Bands.Values) if (b.HoldsOut) b.RunSince = float.MinValue;
                Say(run, "won: nobody of theirs is left");
                Fire(run, "won", NearestPlayer(run, 150f), null, null);
                Count(run, out bodies, out loose, out hiding);
            }
            if (talking || Coming(run, false)) return;
            bool watched = false, box = run.Crates.Count > run.Opened.Count;            // a crate nobody has opened is somebody, as far as the event's end goes
            foreach (Band b in run.Bands.Values) foreach (EntityAlive e in ScBands.EventBodies(b)) if (!watched && ScEventSpots.Seen(w, e.position)) watched = true;
            foreach (string q in run.Crates.Keys) if (!watched && !run.Opened.Contains(q) && ScEventSpots.Seen(w, run.LastAt[q])) watched = true;
            bool people = run.Def.Persons.Count > 0, came = people || run.Bands.Count > 0 || run.Zombies.Count > 0 || run.Crates.Count > 0;       // an event of groups only waits for whoever triggers it
            if (bodies == 0 && came && Ahead(w, run)) return;                              // round EV3: a hook clock can still run (another mod's; SC's own note waits by itself, ScEvents.Later)
            if (bodies == 0 && came && !box && run.Gathers.TrueForAll(g => g.Done || (people && g.Made == 0))) Finish(run, "nobody of it is here any more");
            else if (people && bodies == hiding && bodies > 0 && !run.Fighting && run.Gathers.TrueForAll(g => g.Done) && !watched) Finish(run, "only people in hiding are left");
            else if (!watched && Alone(run, t))
            {
                Fire(run, "left", null, null, null);
                Finish(run, "every player is gone");
            }
            else if (!watched && loose == 0 && run.Gate == null && run.Waited > run.Def.WaitMinutes * 60f) Finish(run, run.Touched ? "nobody has been near for a long time" : "nobody came by");
            else if (!watched && run.Ending && loose == 0 && t - run.PlacedAt > EndingSeconds) Finish(run, "it is over");
        }

        /// <summary>No player is anywhere near. Round EV3, at a home: for two minutes - whoever died there is back by then, or it was a bad connection.</summary>
        private static bool Alone(EvRun run, float t)
        {
            if (NearestPlayer(run, AloneRange) != null) { run.AloneSince = 0f; return false; }
            if (!run.Def.AtGate) return true;
            if (run.AloneSince <= 0f) run.AloneSince = t;
            return t - run.AloneSince > HomeAloneSeconds;
        }
        private const float HomeAloneSeconds = 120f;

        /// <summary>
        /// Is anything with a delay= still to come? What its if= has ruled out by now holds up nothing (round EV3: somebody calls again after
        /// two minutes, unless they were answered), and what is only said or shown (matters) does not hold up the end of a fight.
        /// </summary>
        private static bool Coming(EvRun run, bool matters)
        {
            if (run.Put.Count == 0) return false;
            var c = new ScEventContext(run, null, null);
            return run.Put.Exists(l => !(matters && l.Action.OnlyShown) && l.Action.When.If.TrueForAll(q => q.Holds(c)));
        }

        // ------------------------------------------------------------------ coming into the world ----

        private static void TickPlanned(World w, EvRun run, float t)
        {
            EntityPlayer p = NearestPlayer(run, run.PlanRange);
            if (p == null) { Finish(run, "the players went another way"); return; }
            if (++run.Waited > PlanSeconds) { Finish(run, "nobody came near its place"); return; }
            if (ScRunners.XZ(p.position, run.Place) > ScConfig.BandSpawnRange || !ScRunners.Settled(w, run.Place)) { run.SettledAt = -1f; return; }
            if (run.SettledAt < 0f) { run.SettledAt = t; return; }                       // settled for one full tick first
            string why = NotNow(w, p);
            if (why != null) { Finish(run, why); return; }
            if (run.Vehicle >= 0)
            {
                EntityVehicle car = w.GetEntity(run.Vehicle) as EntityVehicle;
                if (car == null || car.IsDead() || ScEventSpots.Ridden(car) || (car.position - run.VehicleAt).sqrMagnitude > 1f) { Finish(run, "its vehicle does not stand there any more"); return; }
                if (ScPlayers.All.Any(q => q != null && !q.IsDead() && ScRunners.XZ(q.position, run.Place) < ScEventSpots.OwnerMin)) return;       // somebody came back to it: nobody appears behind them
            }
            Vector3 at;
            if (!Ground(w, run.Place, out at) || !(run.Vehicle >= 0 ? ScEventSpots.AllowedBeside(w, at) : ScEventSpots.Allowed(w, at, HomeMargin))) { Finish(run, "its place is no good after all"); return; }
            if (ScBands.PopsIn(w, at)) return;                                           // nobody appears in front of somebody's eyes
            run.Place = at;
            Put(w, run);
        }

        /// <summary>Its persons are made where it takes place, beside each other.</summary>
        /// <param name="from">Round EV3: they appear here, on their way to where it takes place.</param>
        internal static void Put(World w, EvRun run, Vector3? from = null)
        {
            run.Placed = true;
            run.PlacedAt = Time.unscaledTime;
            run.BeganAt = Math.Max(1UL, w.worldTime);
            run.Waited = 0;
            EntityPlayer p = ScPlayers.ByEntity(run.ForPlayer) ?? NearestPlayer(run, PlanRange);
            Vector3 side = Vector3.Cross(Vector3.up, run.Look - run.Place).normalized;
            int k = 0;
            foreach (EvPerson who in run.Def.Persons)
            {
                Vector3 at = from ?? run.Place;
                if (k > 0 && !Ground(w, at + side * (1.6f * ((k + 1) / 2) * (k % 2 == 1 ? 1f : -1f)), out at)) at = from ?? run.Place;
                Band b = ScBands.NewEvent(run.Id, who.Name, Band.Drifters, at);
                b.Rough = !who.Friendly;
                run.Bands[who.Name] = b;
                EntityAlive npc = MakePerson(w, b, who, p, at, run.Look);
                if (npc == null) { Finish(run, "no body could be made for its " + who.Name); return; }
                run.LastAt[who.Name] = at;
                k++;
            }
            k = 0;
            foreach (EvCrate q in run.Def.Crates)
            {
                Vector3 at = run.Place;
                if (run.Def.Persons.Count + k > 0 && !Ground(w, run.Place - side * 2.5f * (k + 1), out at)) at = run.Place;
                if (!MakeCrate(w, run, q, at)) { Finish(run, "its crate '" + q.Name + "' could not be made"); return; }
                k++;
            }
            Say(run, "in the world at " + World.worldToBlockPos(run.Place) + (run.Def.Persons.Count > 0 ? ": " + string.Join(", ", run.Bands.Values.SelectMany(ScBands.EventBodies).Select(e => e.EntityName)) : ""));
            Fire(run, "placed", p, null, null);
        }

        private static bool Ground(World w, Vector3 near, out Vector3 at)
        {
            at = near;
            for (int r = 0; r <= 6; r += 2)
                for (int i = 0; i < (r == 0 ? 1 : 8); i++)
                {
                    float a = i * Mathf.PI / 4f;
                    int x = Mathf.FloorToInt(near.x + Mathf.Sin(a) * r), z = Mathf.FloorToInt(near.z + Mathf.Cos(a) * r), y;
                    if (!ScRunners.GroundSpotFirm(w, x, z, out y)) continue;
                    at = new Vector3(x + 0.5f, y, z + 0.5f);
                    return true;
                }
            return false;
        }

        private static int TierOf(EntityPlayer p, int lo, int hi)
        {
            if (lo >= 0) return ScCommunity.World.GetGameRandom().RandomRange(lo, Math.Max(lo, hi) + 1);
            int gs = p != null ? p.gameStage : 0;
            return gs >= 100 ? 2 : gs >= 50 ? 1 : 0;           // the wild groups' own steps
        }

        /// <summary>Round EV3: a crate of the event, on the ground, with its own loot list or its class's: rolled when somebody opens it, as any crate's.</summary>
        private static bool MakeCrate(World w, EvRun run, EvCrate q, Vector3 at)
        {
            Entity e = EntityFactory.CreateEntity(EntityClass.FromString(q.Class), at + Vector3.up * 0.02f, new Vector3(0f, w.GetGameRandom().RandomFloat * 360f, 0f));
            if (e == null) return false;
            if (q.Loot.Length > 0) ((EntityScCrate)e).Holds(q.Loot);           // the file's check: only with such a class
            w.SpawnEntityInWorld(e);
            run.Crates[q.Name] = e.entityId;
            run.LastAt[q.Name] = at;
            return true;
        }

        /// <summary>Once a second: a crate somebody has opened, or broken - the hooks opened.</summary>
        private static void LookAtCrates(World w, EvRun run)
        {
            foreach (KeyValuePair<string, int> kv in run.Crates.ToList())
            {
                if (run.Opened.Contains(kv.Key)) continue;
                Entity e = w.GetEntity(kv.Value);
                EntityPlayer p = NearestPlayer(run, 80f);
                if (e == null ? p == null : !e.IsDead() && (e.bag == null || !e.bag.Touched)) continue;        // gone with the ground under it is not gone
                run.Opened.Add(kv.Key);
                run.Touched = true;
                Say(run, "its " + kv.Key + (e == null || e.IsDead() ? " is broken" : " was opened"));
                Fire(run, "opened", p, null, kv.Key);
            }
        }

        private static EntityAlive MakePerson(World w, Band b, EvPerson who, EntityPlayer p, Vector3 at, Vector3 look)
        {
            GameRandom r = w.GetGameRandom();
            bool male = who.Sex == "male" || (who.Sex == "" && r.RandomFloat < 0.5f);
            string cls = who.Class.Length > 0 ? who.Class : ScXnpc.ClassFor(male, TierOf(p, who.TierLo, who.TierHi));
            if (string.IsNullOrEmpty(cls)) return null;
            Look wears = Wears(who.Armor, cls, r);
            Loadout carries = who.Gun.Length + who.Melee.Length > 0 ? new Loadout(who.Gun.Length > 0 ? who.Gun : null, who.Melee.Length > 0 ? who.Melee : null) : null;
            EntityAlive npc = ScBands.EventPerson(w, b, EntityClass.FromString(cls), at, look, wears, carries, who.DisplayName.Length > 0 ? who.DisplayName : null);
            if (npc != null && who.Mood >= 0) ScProfile.Feel(npc, who.Mood);
            return npc;
        }

        private static EntityAlive MakeOne(World w, Band b, EvGroup g, EntityPlayer p, Vector3 at, Vector3 look)
        {
            GameRandom r = w.GetGameRandom();
            bool male = r.RandomFloat < 0.5f;
            int tier = TierOf(p, g.TierLo, g.TierHi);
            string cls = g.Classes.Length > 0 ? g.Classes[r.RandomRange(0, g.Classes.Length)] : g.Kind == EvGroup.Raiders ? ScXnpc.RaiderClassFor(male, tier) : ScXnpc.ClassFor(male, tier);
            return string.IsNullOrEmpty(cls) ? null : ScBands.EventPerson(w, b, EntityClass.FromString(cls), at, look, Wears(g.Armor, cls, r), null, null);
        }

        /// <summary>A rolled look in an armor set (armor=), or what GRANITE's patrols wear ("soldiers"); null: as rolled.</summary>
        private static Look Wears(string set, string cls, GameRandom r)
        {
            if (set.Length == 0) return null;
            string which;
            string[] armor = set == EvPerson.Soldiers ? ScMilSoldier.Armor(r, false, out which) : ScArmorSets.Pick(set, r, out which);
            Look wears = ScLooks.Roll(ScLooks.ClassIsMale(cls), r, true);
            if (armor != null) for (int i = 0; i < ScArmorSets.Slots; i++) wears.Gear[i] = armor[i];
            return wears;
        }

        /// <summary>How many of a group come: more for a high game stage and for players with company.</summary>
        private static int CountOf(EvGroup g, EntityPlayer p, int cap)
        {
            float f = Mathf.Clamp01((p != null ? p.gameStage : 0) / 150f + 0.25f * Companions(p, 40f).Count + 0.35f * (PlayersBy(p, 60f) - 1));
            float n = g.Lo + (g.Hi - g.Lo) * Mathf.Clamp01(f + (ScCommunity.World.GetGameRandom().RandomFloat - 0.5f) * 0.5f);
            return Math.Max(1, Math.Min(cap, Mathf.RoundToInt(n)));
        }

        /// <summary>How many other players are with this one.</summary>
        internal static int PlayersBeside(EntityPlayer p, float range) { return p == null ? 0 : PlayersBy(p, range) - 1; }

        private static int PlayersBy(EntityPlayer p, float range)
        {
            int n = 0;
            if (p != null) foreach (EntityPlayer q in ScPlayers.All) if (q != null && !q.IsDead() && ScRunners.XZ(q.position, p.position) <= range) n++;
            return Math.Max(1, n);
        }

        // ------------------------------------------------------------------ who is there ----

        internal static List<EntityPlayer> PlayersNear(EvRun run, float range)
        {
            var l = new List<EntityPlayer>();
            foreach (EntityPlayer p in ScPlayers.All) if (p != null && !p.IsDead() && ScRunners.XZ(p.position, run.Where) <= range) l.Add(p);
            return l;
        }

        /// <summary>Whom it is about: anybody on the road; at a home its community's players, whoever else passes by (round EV3).</summary>
        private static IEnumerable<EntityPlayer> PlayersOf(EvRun run) { return run.Def.AtGate ? ScPlayers.Community(run.Cid) : (IEnumerable<EntityPlayer>)ScPlayers.All; }

        /// <summary>May this player speak for the home somebody knocks at? One of its community. On the road: anybody.</summary>
        internal static bool Answers(EvRun run, EntityPlayer p)
        {
            int cid;
            return !run.Def.AtGate || (p != null && ScPlayers.TryCommunityOf(p, out cid) && cid == run.Cid);
        }

        private static EntityPlayer NearestPlayer(EvRun run, float range)
        {
            EntityPlayer best = null;
            Vector3 at = run.Placed ? run.Where : run.Place;
            foreach (EntityPlayer p in PlayersOf(run))
            {
                float d = p != null && !p.IsDead() ? ScRunners.XZ(p.position, at) : float.MaxValue;
                if (d > range) continue;
                range = d;
                best = p;
            }
            return best;
        }

        /// <summary>The player's companions within range of them, the nearest first: anybody on the NPC framework who follows them.</summary>
        internal static List<EntityAlive> Companions(EntityPlayer p, float range)
        {
            var l = new List<EntityAlive>();
            World w = ScCommunity.World;
            if (p == null || w == null) return l;
            foreach (Entity e in w.Entities.list)
            {
                EntityAlive a = e as EntityAlive;
                if (a == null || a is EntityPlayer || a.IsDead() || !ScNpc.IsFramework(a) || ScCommunity.HiredBy(a) != p.entityId || ScDowned.IsDown(a)) continue;
                if ((a.position - p.position).sqrMagnitude <= range * range) l.Add(a);
            }
            l.Sort((a, b) => (a.position - p.position).sqrMagnitude.CompareTo((b.position - p.position).sqrMagnitude));
            return l;
        }

        /// <summary>Somebody's stars in a skill: a member's, an enclave person's, a GRANITE soldier's; 2 for anybody else.</summary>
        internal static int StarsOf(EntityAlive e, Skill s)
        {
            Member m = ScRegistry.GetMember(e.entityId);
            if (m == null) { EncPerson ep = ScEnclavePeople.PersonOf(e); if (ep != null) m = ep.Who; }
            if (m == null) { BandPerson bp = ScBands.PersonOf(e); if (bp != null) m = bp.Who; }
            return m != null ? m.Stars(s) : ScMilitary.IsGraniteBody(e) ? 6 : 2;
        }

        internal static List<EntityAlive> People(EvRun run, string who, EntityPlayer p)
        {
            var l = new List<EntityAlive>();
            foreach (string n in ScEventDefs.Words(who))
            {
                if (n == "follower") { l.AddRange(Companions(p, 25f).Take(1)); continue; }
                if (n == "member")                                       // round EV3: whom the requirement Member found, else the nearest who is up and free
                {
                    List<EntityAlive> all = p != null ? Residents(p.position, 25f) : new List<EntityAlive>();
                    EntityAlive one = all.Find(e => e.entityId == run.Member) ?? all.FirstOrDefault();
                    if (one != null) l.Add(one);
                    continue;
                }
                foreach (KeyValuePair<string, Band> kv in run.Bands) if (n == "all" || string.Equals(kv.Key, n, StringComparison.OrdinalIgnoreCase)) l.AddRange(ScBands.EventBodies(kv.Value));
                foreach (KeyValuePair<string, List<int>> kv in run.Zombies)
                    if (n == "all" || string.Equals(kv.Key, n, StringComparison.OrdinalIgnoreCase)) l.AddRange(kv.Value.Select(Body).Where(z => z != null && !z.IsDead()));
            }
            return l;
        }

        private static IEnumerable<KeyValuePair<string, Band>> BandsOf(EvRun run, string who)
        {
            string[] names = ScEventDefs.Words(who);
            return run.Bands.Where(kv => names.Contains("all") || names.Any(n => string.Equals(n, kv.Key, StringComparison.OrdinalIgnoreCase))).ToList();
        }

        internal static bool HourWithin(ulong time, int from, int to)
        {
            int h = GameUtils.WorldTimeToHours(time);
            return from <= to ? h >= from && h < to : h >= from || h < to;
        }

        // ------------------------------------------------------------------ what happens ----

        /// <summary>The hooks of one name: each once (unless it repeats), when its conditions hold. How many fired.</summary>
        internal static int Fire(EvRun run, string on, EntityPlayer p, EntityAlive npc, string who, string to = null)
        {
            if (firing >= FiringMax)       // an Attack in <on event="attack" repeat="true">: without this the game would hang itself
            {
                ScLog.Once("event-round-" + run.Def.Name, "event '" + run.Def.Name + "': its <on event=\"" + on + "\"> sets itself off, again and again - stopped");
                return 0;
            }
            int n = 0;
            firing++;
            try
            {
                using (Scope(run, p))
                {
                    var c = new ScEventContext(run, p, npc);
                    foreach (EvHook h in run.Def.Hooks)
                    {
                        if (h.On != on || (h.Who.Length > 0 && who != null && !string.Equals(h.Who, who, StringComparison.OrdinalIgnoreCase))) continue;
                        if (!h.Repeat && run.Fired.Contains(h)) continue;
                        if (h.To.Length > 0 && to != null && h.To != to) continue;
                        if (!h.When.Holds(c)) continue;
                        run.Fired.Add(h);
                        n++;
                        Do(run, h.Actions, c);
                    }
                }
            }
            finally { firing--; }
            return n;
        }
        private const int FiringMax = 8;
        private static int firing;

        internal static void Do(EvRun run, List<ScEventAction> actions, ScEventContext c)
        {
            foreach (ScEventAction a in actions)
            {
                if (a.Delay <= 0f) { a.Do(c); if (!a.OnlyShown) run.Changed = true; continue; }
                run.Put.Add(new EvRun.Later { At = Time.unscaledTime + a.Delay, Action = a, Player = c.Player != null ? c.Player.entityId : -1, Npc = c.Npc != null ? c.Npc.entityId : -1 });
                anyPut = true;
            }
        }

        /// <summary>Where somebody of the event is: each one of a group, a person or a crate (or where they were last); "": where the event is.</summary>
        private static List<Vector3> PlacesOf(EvRun run, string who)
        {
            var l = new List<Vector3>();
            Vector3 at;
            if (who.Length > 0) l.AddRange(People(run, who, null).Select(e => e.position));
            if (l.Count == 0) l.Add(who.Length > 0 && run.LastAt.TryGetValue(who, out at) ? at : run.Where);
            return l;
        }

        /// <summary>The hooks near: a player came within range= of who= (the first person; of a group, whoever is nearest). And whether somebody stood by them long enough to have met them.</summary>
        private static void Near(EvRun run)
        {
            bool fight = run.Fighting && !run.Won;
            EntityPlayer by = NearestPlayer(run, HeardRange);
            if (by != null && !run.Touched && (run.HeardFor += 1f) >= HeardSeconds) run.Touched = true;
            foreach (EvHook h in run.Def.Hooks)
            {
                if (h.On != "near" || (fight && !h.Fight) || (!h.Repeat && run.Fired.Contains(h))) continue;
                EntityPlayer p = null;
                if (run.Def.Group(h.Who) != null && People(run, h.Who, null).Count == 0) { Arrived(run, h, null); continue; }        // round EV3: nobody of them is here yet, or any more: nobody can be near them
                List<Vector3> at = PlacesOf(run, h.Who);
                float best = h.Range + (run.Inside.ContainsKey(h) ? 3f : 0f);
                foreach (EntityPlayer q in PlayersOf(run))
                {
                    float d = q != null && !q.IsDead() ? at.Min(a => Vector3.Distance(q.position, a)) : float.MaxValue;
                    if (d <= best) { best = d; p = q; }
                }
                Arrived(run, h, p);
            }
        }

        /// <summary>
        /// Somebody is there (or everybody has gone): the hook runs once its conditions hold, once each time - a companion may come up
        /// later, raiders may take a moment to get into position. A chance is rolled once each time, not every second.
        /// </summary>
        private static void Arrived(EvRun run, EvHook h, EntityPlayer p)
        {
            int time;
            bool there = run.Inside.TryGetValue(h, out time);
            if (p == null) { if (there) run.Inside.Remove(h); return; }
            if (!there) run.Inside[h] = time = ++run.Times;
            if (time == 0) return;
            using (Scope(run, p))
            {
                var c = new ScEventContext(run, p, null) { Asking = -time };
                if (!h.When.Holds(c)) return;
                run.Inside[h] = 0;
                run.Fired.Add(h);
                Do(run, h.Actions, c);
            }
        }

        /// <summary>
        /// The hooks away: no player is within range= any more of the person they had begun to talk to, nor of where they
        /// talked (it is the player who went, not somebody after a zombie). Asked every second.
        /// </summary>
        private static void Away(EvRun run)
        {
            Vector3 at = run.Talk.At;                                                    // a hook may start the talk over (the action Talk)
            foreach (EvHook h in run.Def.Hooks)
            {
                if (h.On != "away" || (!h.Repeat && run.Fired.Contains(h))) continue;
                bool there = PlayersNear(run, h.Range).Count > 0 || ScPlayers.All.Any(q => q != null && ScRunners.XZ(q.position, at) <= h.Range);
                Arrived(run, h, there ? null : NearestPlayer(run, AloneRange));
            }
        }

        /// <summary>
        /// One of the event's people was hit by a player (somebody friendly: after every warning), or somebody in hiding was: the hooks
        /// hit; where none runs, those they belong to and everybody in hiding turn on the player.
        /// </summary>
        internal static void OnHit(Band b, EntityAlive npc, EntityPlayer by)
        {
            EvRun run = b != null ? ById(b.EventId) : null;
            if (run == null || b.Loose || by == null) return;
            if (SameHit(run, b)) return;
            using (Scope(run, by))
            {
                Say(run, by.EntityName + " hit " + npc.EntityName + " of its " + b.Part);
                Struck(run, b, npc, by);
            }
        }

        /// <summary>Is this the hit answered a moment ago - another pellet, another one the blast reached, the one that killed, TickEvent's own look? Else it is noted.</summary>
        private static bool SameHit(EvRun run, Band b)
        {
            float last;
            if (run.HitAt.TryGetValue(b, out last) && Time.unscaledTime - last < SameHitSeconds) return true;
            run.HitAt[b] = Time.unscaledTime;
            return false;
        }

        private static void Struck(EvRun run, Band b, EntityAlive npc, EntityPlayer by)
        {
            run.Touched = true;
            if (Fire(run, "hit", by, npc, b.Part) > 0) return;
            var c = new ScEventContext(run, by, npc);
            Attack(c, b.Part);
            foreach (KeyValuePair<string, Band> kv in run.Bands.ToList()) if (kv.Value.Holding) Attack(c, kv.Key);
        }

        internal static void OnDied(Band b, BandPerson p, EntityPlayer by)
        {
            EvRun run = b != null ? ById(b.EventId) : null;
            if (run == null) return;
            using (Scope(run, by))
            {
                EntityAlive body = Body(p.LastEntityId);
                if (body != null) run.LastAt[b.Part] = body.position;
                Forget(p.LastEntityId);
                run.Dead++;
                if (run.Talk != null && run.Talk.Npc == p.LastEntityId) run.Talk.By = -1;
                Fire(run, "died", by, null, b.Part);
                if (by != null && !b.Loose && !SameHit(run, b)) Struck(run, b, null, by);        // killed by the first shot: the others hear that as well
            }
        }

        // ------------------------------------------------------------------ the actions' work ----

        /// <summary>near (round EV3): round one of the event's people or crates, min to max meters off, in cover from there where it can be.</summary>
        internal static void Gather(ScEventContext c, string group, int max, string near = "", float from = ScEventSpots.HiddenMin, float to = ScEventSpots.HiddenMax)
        {
            EvRun run = c.Run;
            EvGroup g = run.Def.Group(group);
            if (g == null || c.Player == null || max <= 0) return;
            if (g.Kind == EvGroup.Zombies) { Bring(c, group, "", ScEventSpots.HiddenMin, ScEventSpots.HiddenMax); return; }       // the dead do not wait
            Band b;
            if (run.Bands.TryGetValue(g.Name, out b)) return;                    // they are gathering already
            b = ScBands.NewEvent(run.Id, g.Name, g.Kind == EvGroup.Raiders ? Band.Raiders : Band.Drifters, c.Player.position);
            b.Rough = !g.Friendly;
            b.Holding = true;
            run.Bands[g.Name] = b;
            int n = CountOf(g, c.Player, max);
            EntityPlayer p = c.Player;
            EvGate gate = near == "gate" ? run.Gate : null;                         // round EV3: outside a home's walls
            run.Gathers.Add(new ScEventGather(b, n, p, (w, band, k, at, look) => MakeOne(w, band, g, p, at, look))
            {
                Round = gate != null ? gate.Outer : near.Length > 0 ? PlacesOf(run, near)[0] : (Vector3?)null, Min = from, Max = to, Gate = gate
            });
            Say(run, n + " of its " + g.Name + " gather out of sight round " + (near.Length > 0 ? "its " + near : p.EntityName));
        }

        /// <summary>A group comes now: out of sight where it can, else anywhere on that ring; round the player, or round one of the event's people (behind: on their side away from the player). rage: the dead run for so many seconds, as the game has them when they are hurt.</summary>
        internal static void Bring(ScEventContext c, string group, string near, float min, float max, bool behind = false, float rage = 0f)
        {
            EvRun run = c.Run;
            EvGroup g = run.Def.Group(group);
            World w = c.World;
            if (g == null || c.Player == null || w == null) return;
            EntityAlive round = near.Length > 0 ? People(run, near, c.Player).FirstOrDefault() : null;
            Vector3 center;
            if (round != null) center = round.position;
            else if (near.Length == 0 || !run.LastAt.TryGetValue(near, out center)) center = c.Player.position;       // round EV3: or round a crate
            int n = -1, made = 0;
            foreach (ScEventGather q in run.Gathers)
            {
                if (!string.Equals(q.Band.Part, g.Name, StringComparison.OrdinalIgnoreCase)) continue;
                // in hiding, or the attack has only begun: the ones still on their way come now, whoever fell is not replaced. Later: a new wave
                if (!q.Closed && (q.Band.Holding || !q.Done)) n = Math.Max(0, q.Want - ScBands.PeopleOf(q.Band).Count);
                q.Closed = true;
            }
            if (n < 0) n = CountOf(g, c.Player, 99) - People(run, group, c.Player).Count;
            var taken = new List<Vector3>();
            Vector3 side = behind && round != null ? center - c.Player.position : Vector3.zero;
            GameRandom r = w.GetGameRandom();
            Band b = null;
            if (g.Kind != EvGroup.Zombies && !run.Bands.TryGetValue(g.Name, out b))
            {
                run.Bands[g.Name] = b = ScBands.NewEvent(run.Id, g.Name, g.Kind == EvGroup.Raiders ? Band.Raiders : Band.Drifters, center);
                b.Rough = !g.Friendly;
            }
            string pool = g.Kind == EvGroup.Zombies && g.Classes.Length == 0 ? ScBaseAttack.GroupFor(c.Player.gameStage, r) : null;
            for (int k = 0; k < n; k++)
            {
                Vector3 at;
                if (!ScEventSpots.Round(w, center, taken, min, max, true, out at, false, side) && !ScEventSpots.Round(w, center, taken, min, max, false, out at, false, side)
                    && !(run.InSight && round != null && ScEventSpots.Round(w, center, taken, min, max, false, out at, true, side))) break;
                taken.Add(at);
                if (b != null) { if (MakeOne(w, b, g, c.Player, at, round != null && !b.Loose ? at + (run.Look - run.Place) : center) != null) made++; continue; }
                if (!AIDirector.CanSpawn() || !EntityFactory.EnemySpawnMode) break;
                int cls = pool != null ? ScBaseAttack.PickClass(pool, r) : EntityClass.FromString(g.Classes[r.RandomRange(0, g.Classes.Length)]);
                EntityAlive z = ScBaseAttack.SpawnHordeZombie(w, cls, at);
                if (z == null) continue;
                List<int> ids;
                if (!run.Zombies.TryGetValue(g.Name, out ids)) run.Zombies[g.Name] = ids = new List<int>();
                ids.Add(z.entityId);
                run.Prey[g.Name] = (round ?? c.Player).entityId;
                EntityHuman runs = rage > 0f ? z as EntityHuman : null;
                if (runs != null) runs.StartRage(1f, rage);
                z.SetAttackTarget(round != null ? round : c.Player, 1200);
                if (round == null) ScFightMarkers.Mark(z, ScRegistry.CurrentId);        // after one of the event's people: once they are close (Chase)
                made++;
            }
            if (n > 0) Say(run, made + " of " + n + " of its " + g.Name + " came");
            if (made == 0 || (b != null && !b.Loose)) return;
            run.Fighting = true;                                             // the dead, or more of those who fight already
            run.Won = false;
            Fire(run, "attack", c.Player, null, null);
        }

        /// <param name="through">Round EV3: whoever of them is outside the home comes in through its gate.</param>
        internal static void Attack(ScEventContext c, string who, bool through = false)
        {
            EvRun run = c.Run;
            EntityPlayer p = c.Player != null && !c.Player.IsDead() ? c.Player : NearestPlayer(run, 120f);
            World w = c.World;
            if (p == null || w == null) return;
            run.Touched = true;
            int n = 0;
            using (Scope(run, p))
                foreach (KeyValuePair<string, Band> kv in BandsOf(run, who))
                {
                    EndTalks(kv.Value);                                      // nobody is shot at with a talk before their eyes
                    if (through && run.Gate != null && !kv.Value.Guest && !kv.Value.Loose) kv.Value.Through = new[] { run.Gate.Outer, run.Gate.Inner };
                    n += ScBands.EventLoose(w, kv.Value, p);
                }
            bool late = false;                                               // round EV3: none of them is here yet, but they are on their way: the fight is on, and won once whoever comes has fallen
            foreach (ScEventGather g in run.Gathers)
            {
                if (!g.Band.Loose) continue;
                g.CloseAt = Math.Min(g.CloseAt, Time.unscaledTime + (n == 0 ? LateSeconds * 3f : LateSeconds));
                late |= !g.Done;
            }
            if (n == 0 && !late) return;
            run.Fighting = true;
            run.Won = false;
            Say(run, n + " attack " + p.EntityName + " (" + who + ")");
            Fire(run, "attack", p, null, null);
        }

        /// <summary>Whoever talks to one of them: their window closes.</summary>
        private static void EndTalks(Band b)
        {
            foreach (EntityAlive e in ScBands.EventBodies(b)) if (ScMilIntro.InTalk(e) && LockManager.Instance != null) LockManager.Instance.ForceUnlockLockTarget(e);
        }

        internal static void Thin(ScEventContext c, string group, float share)
        {
            foreach (KeyValuePair<string, Band> kv in BandsOf(c.Run, group))
            {
                List<EntityAlive> l = ScBands.EventBodies(kv.Value);
                int stay = Mathf.CeilToInt(l.Count * share);
                for (int i = l.Count - 1; i >= stay; i--) if (kv.Value.Holding && !ScEventSpots.Seen(c.World, l[i].position)) ScBands.EventDrop(kv.Value, l[i]);
                foreach (ScEventGather g in c.Run.Gathers) if (ReferenceEquals(g.Band, kv.Value)) g.Want = Math.Min(g.Want, ScBands.PeopleOf(kv.Value).Count);       // nobody more, by a Spawn neither
            }
        }

        internal static void Leave(ScEventContext c, string who, bool fast = false)
        {
            foreach (KeyValuePair<string, Band> kv in BandsOf(c.Run, who))
            {
                foreach (ScEventGather g in c.Run.Gathers) if (ReferenceEquals(g.Band, kv.Value)) g.Closed = true;
                kv.Value.Holding = false;
                if (LeavesByGate(c.Run, kv.Value, fast)) continue;                       // round EV3
                ScBands.EventLeave(kv.Value, c.Player != null ? c.Player.position : c.Run.Place, fast);
            }
        }

        /// <summary>Round EV2: they run to the player and stay with them, until the fight is over or somebody talks to them.</summary>
        internal static void RunTo(ScEventContext c, string who)
        {
            EntityPlayer p = c.Player != null && !c.Player.IsDead() ? c.Player : NearestPlayer(c.Run, AloneRange);
            if (p == null) return;
            foreach (KeyValuePair<string, Band> kv in BandsOf(c.Run, who)) if (ScBands.EventRunTo(kv.Value, p)) Say(c.Run, "its " + kv.Key + " runs to " + p.EntityName);
        }

        /// <summary>Round EV2: the talk begins again at a statement, the next time or, with somebody at it, now.</summary>
        internal static void TalkAt(ScEventContext c, string statement)
        {
            EvRun run = c.Run;
            if (run.Def.Story) return;                                                  // a story's talk is the survivor's own (CheckNames says so)
            if (run.Talk == null) { run.TalkFrom = statement; return; }
            EntityPlayer by = run.Talk.By >= 0 ? ScPlayers.ByEntity(run.Talk.By) : null;
            EntityAlive npc = Body(run.Talk.Npc);
            if (by == null || npc == null) { run.Talk = null; run.TalkFrom = statement; return; }
            if (over >= FiringMax) { ScLog.Once("event-talk-" + run.Def.Name, "event '" + run.Def.Name + "': its statement '" + statement + "' starts itself over, again and again - stopped"); return; }
            over++;
            try { using (Scope(run, by)) Enter(run, new ScEventContext(run, by, npc) { Asking = run.Talk.Seq }, statement); }
            finally { over--; }
            run.Changed = true;
        }
        private static int over;

        /// <summary>Round EV2: a hit on the vehicle an event is about, by one of the event's own people (a stray shot): the damage is none. The host.</summary>
        internal static bool Spares(EntityVehicle v, DamageSource src)
        {
            if (runs.Count == 0 || v == null || src == null) return false;
            foreach (EvRun run in runs) if (run.Vehicle == v.entityId) return IsEventBody(Body(src.getEntityId())) && !ScEventSpots.Ridden(v);      // whoever sits in it takes part of a hit
            return false;
        }

        /// <summary>Round EV2: the vehicle was driven away, taken or destroyed: the hooks moved, and without one everybody goes their way.</summary>
        private static void AtVehicle(World w, EvRun run, bool talking)
        {
            if (run.VehicleGone || talking || run.Fighting || NearestPlayer(run, 60f) == null) return;
            Entity car = w.GetEntity(run.Vehicle);
            if (car != null && !car.IsDead() && ScRunners.XZ(car.position, run.VehicleAt) < VehicleMoved) return;
            run.VehicleGone = true;
            EntityPlayer p = NearestPlayer(run, 60f);
            Say(run, "its vehicle is not there any more");
            if (Fire(run, "moved", p, null, null) == 0) using (Scope(run, p)) Leave(new ScEventContext(run, p, null), "all");
        }
        private const float VehicleMoved = 6f;

        /// <summary>
        /// One of the event's people becomes an ordinary survivor, known to the community from this talk on, and goes along to see its
        /// home when there is room (ScVisit.Start). The talk goes on as theirs: at the statement asked for, else at its beginning.
        /// </summary>
        internal static void Release(ScEventContext c, string who, string to)
        {
            EvRun run = c.Run;
            foreach (KeyValuePair<string, Band> kv in BandsOf(run, who.Length > 0 ? who : run.Def.Persons.Count > 0 ? run.Def.Persons[0].Name : ""))
                foreach (EntityAlive npc in ScBands.EventBodies(kv.Value))
                {
                    if (kv.Value.Loose || !ScBands.EventRelease(kv.Value, npc)) continue;
                    if (run.Talk != null && run.Talk.Npc == npc.entityId)
                    {
                        run.Talk.Goto = to.Length > 0 ? to : "start";
                        run.Talk.Over = true;
                    }
                    Prospect p = c.Player != null ? ScFavours.Ensure(npc, c.Player) : null;
                    bool full = false;
                    string why, refused = p != null && MayBring(c.Player, npc) && ScCommunity.CanRecruit(npc, c.Player, out why, false, true) ? ScVisit.Start(p, npc, c.Player, out full) : "";
                    if (refused != null || full) { if (run.Talk != null) run.Talk.Goto = "start"; }
                    // nobody takes them along: they go on with their day, as any stranger after a talk (the event had them on guard)
                    if (refused != null) npc.Buffs.AddBuff("buffOrderWander");
                    Say(run, npc.EntityName + " is an ordinary survivor now" + (p == null ? "" : refused == null && !full ? ", on the way to see the home" : ", known to the community"));
                }
        }

        /// <summary>May the player bring somebody new to see the home now: a home, room on the roster, for a guest and in the party.</summary>
        internal static bool MayBring(EntityPlayer p, EntityAlive npc)
        {
            return p != null && ScRegistry.Community.HasHome && !ScTalkContext.NoCommunity(p) && ScRegistry.Members.Count < ScConfig.MaxMembers
                   && ScVisit.GuestRoom(npc) && ScVisit.PartyRoom(npc, p);
        }

        internal static void DropGiven(ScEventContext c, string who)
        {
            EvRun run = c.Run;
            if (run.Given.Count == 0) return;
            Vector3 at;
            if (who.Length == 0 || !run.LastAt.TryGetValue(who, out at)) at = run.Where;
            if (ScCommunity.World.GetBlock(World.worldToBlockPos(at + Vector3.up * 0.5f)).Block.shape.IsTerrain()) at.y = Mathf.Max(at.y, ScCommunity.World.GetHeightAt(at.x, at.z));      // sunk in the ground; not in a cellar
            Patches_Npc.Patch_SetDead.DropBackpack(run.Given.ToList(), at + new Vector3(0.7f, 1.2f, 0f), "");       // beside the bag of whoever died there
            run.Given.Clear();
            State.Notes.RemoveAll(n => n.Run == run.Id);                                                                                              // round EV3: it is back - nothing to read about it in the morning
        }

        internal static void Say(EntityAlive who, string key, EntityPlayer to, bool shout)
        {
            string said;
            float seconds;
            ScBarks.SayTalk(who, new[] { key }, "event", to, out said, out seconds, shout);
        }

        internal static void Gesture(EntityAlive who, string[] clips)
        {
            float seconds;
            string why;
            if (who != null && clips.Length > 0) ScGestures.PlayNow(who, ScGestures.PoolEvent, clips, -1f, "event", out seconds, out why);
        }

        // ------------------------------------------------------------------ what somebody can tell ----

        private const int SawInfestation = 1, SawRaiders = 2, SawDen = 3, SawEnclave = 4;
        private static readonly string[] Tellable = { "infestation", "raiders", "den", "enclave" };

        /// <summary>What is wrong with a what=, or null.</summary>
        internal static string NotSeen(string[] what)
        {
            string bad = what.FirstOrDefault(q => !Tellable.Contains(q));
            return bad == null ? null : "what=\"" + bad + "\" is none of " + string.Join(", ", Tellable);
        }

        /// <summary>
        /// The nearest thing within range of the event the community does not know: an infestation, a band of raiders on the road, a
        /// raider den, an enclave (what: which of them; none named: the first three). mark: it is known, and on the map, from now.
        /// </summary>
        internal static int Unknown(ScEventContext c, string[] what, float range, bool mark, out string name, out Vector3 at)
        {
            name = null;
            at = Vector3.zero;
            if (what.Length == 0) what = new[] { "infestation", "raiders", "den" };
            Vector3 from = c.Position;
            float best = range;
            Infestation inf = null;
            Band raiders = null;
            Enclave enc = null;
            if (what.Contains("infestation"))
                foreach (Infestation x in ScInfestations.All)
                {
                    if (x == null || x.Known) continue;
                    var p = new Vector3(x.Poi.x + x.Size.x * 0.5f, x.Poi.y, x.Poi.z + x.Size.z * 0.5f);
                    if (ScRunners.XZ(from, p) < best) { best = ScRunners.XZ(from, p); inf = x; at = p; }
                }
            if (what.Contains("raiders"))
                foreach (Band x in ScRegistry.Bands)
                {
                    if (!x.IsRaiders || x.Holed || x.IsEvent || x.Arrived || x.Known) continue;
                    Vector3 p = ScBands.Where(x);
                    if (ScRunners.XZ(from, p) < best) { best = ScRunners.XZ(from, p); raiders = x; inf = null; at = p; }
                }
            foreach (Enclave x in ScEnclaves.All)
            {
                if (x == null || x.Lost || x.Known || !what.Contains(x.Hostile ? "den" : "enclave")) continue;
                if (ScRunners.XZ(from, x.Centre) < best) { best = ScRunners.XZ(from, x.Centre); enc = x; raiders = null; inf = null; at = x.Centre; }
            }
            if (enc != null)
            {
                name = enc.Name;
                if (mark) ScEnclaves.SetKnown(enc, true, c.Player);
                return enc.Hostile ? SawDen : SawEnclave;
            }
            if (raiders != null)
            {
                name = ScBands.DestText(raiders);
                if (mark) ScBands.MarkSeen(raiders);
                return SawRaiders;
            }
            if (inf == null) return 0;
            name = inf.PoiName;
            if (mark) ScInfestations.SetKnown(inf, true, c.Player);
            return SawInfestation;
        }

        internal static void Reveal(ScEventContext c, string[] what, float range)
        {
            string name;
            Vector3 at;
            int kind = Unknown(c, what, range, true, out name, out at);
            if (kind == 0) return;
            string key = kind == SawInfestation ? "scPatrolSawInfest" : kind == SawRaiders ? "scPatrolSawRaiders" : kind == SawDen ? "scEvSawDen" : "scPatrolSawEnclave";
            if (c.Run.Talk != null)
                c.Run.Talk.Notes.Add(new ScEncToken { Token = ScEventTalk.SawToken, Key = key, Text = (name ?? "").Replace("|", " ") + "|" + Mathf.RoundToInt(at.x).ToString(CultureInfo.InvariantCulture) + "|" + Mathf.RoundToInt(at.z).ToString(CultureInfo.InvariantCulture) });
            Say(c.Run, "told of " + name + " at " + World.worldToBlockPos(at));
        }

        // ------------------------------------------------------------------ the end ----

        /// <summary>It is over: whoever is left goes (nobody sees them, or they fight on as the wild's), and the community's clock runs again.</summary>
        internal static void Finish(EvRun run, string why)
        {
            if (!runs.Remove(run)) return;
            using (Scope(run, null))
            {
                foreach (ScEventGather g in run.Gathers) g.Closed = true;
                foreach (Band b in run.Bands.Values) { EndTalks(b); ScBands.EventEnd(b, why); }
                foreach (KeyValuePair<string, int> kv in run.Crates)                      // nobody opened it: it goes with them
                {
                    Entity e = run.Opened.Contains(kv.Key) || ScCommunity.World == null ? null : ScCommunity.World.GetEntity(kv.Value);
                    if (e != null) ScCommunity.World.RemoveEntity(e.entityId, EnumRemoveEntityReason.Despawned);
                }
                foreach (int id in run.Zombies.Values.SelectMany(q => q)) { EntityAlive z = Body(id); if (z != null && !z.IsDead()) ScBaseAttack.Unflag(z); }
                foreach (int id in fellows.Where(q => q.Value.Event == run.Id).Select(q => q.Key).ToList()) Forget(id);
                Say(run, "over: " + why + (run.Touched ? "" : " (nobody dealt with it: it does not count)"));
                NoteOver(run);
            }
        }
    }
}
#endif
