#if SC_V34
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>Round EV1: a community's random events, as saved ([community] events=).</summary>
    public sealed class EvState
    {
        /// <summary>The world time from which the next one may come (0: not drawn yet).</summary>
        public ulong DueAt;
        /// <summary>The day the last one took place, and which it was.</summary>
        public int LastDay = -1;
        public string LastName = "";
        /// <summary>The day each event (and story) last took place, by name.</summary>
        public readonly SortedDictionary<string, int> Days = new SortedDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Round EV3: messages that wait for their hour (the action Message, hour=).</summary>
        public readonly List<EvNote> Notes = new List<EvNote>();
        /// <summary>Which one is up next, once one is due: it waits for its hours and its place (session only).</summary>
        internal string Next = "";
        /// <summary>When its hours are over: not taken by then, another may be next.</summary>
        internal ulong NextUntil;

        /// <summary>Another record's events are this one's too (a merge, a community started again): the later day counts.</summary>
        internal void Take(EvState o)
        {
            if (o == null || ReferenceEquals(o, this)) return;
            if (o.LastDay > LastDay) { LastDay = o.LastDay; LastName = o.LastName; }
            foreach (KeyValuePair<string, int> kv in o.Days)
            {
                int d;
                if (!Days.TryGetValue(kv.Key, out d) || kv.Value > d) Days[kv.Key] = kv.Value;
            }
            if (DueAt == 0UL) DueAt = o.DueAt;
            Notes.AddRange(o.Notes);
        }
    }

    /// <summary>Round EV3: a message for a community at a certain hour - by then the event may be over, or the world closed and loaded again.</summary>
    public sealed class EvNote
    {
        public ulong At;
        /// <summary>The text's key, what {0} in it stands for, and a sound.</summary>
        public string Key = "", Sound = "";
        public int N;
        /// <summary>The event it is from (session only): what comes back takes its note back (DropGiven).</summary>
        internal int Run = -1;
    }

    /// <summary>
    /// Round EV1, when and where an event comes. Each community with a player online has its own clock (EvState): every day one is due
    /// with EventDailyChance, at some hour of the day, from EventMinDay on; one that is due waits for its moment - a player of the
    /// community under way, away from home, outside, in no fight, no blood moon coming - and then a place on the road ahead of them is
    /// chosen. At most one takes place a day. One nobody dealt with does not count: another may come some hours later.
    /// </summary>
    internal static partial class ScEvents
    {
        internal const float HomeMargin = 120f;
        private const float TravelSeconds = 15f, TravelMeters = 20f, RespawnSeconds = 120f, FightRange = 40f;
        /// <summary>Between two looks for a moment (seconds); after a place was looked for in vain; and after one nobody dealt with (world hours).</summary>
        private const float LookSeconds = 5f, NoPlaceSeconds = 12f;
        private const int FromHour = 7, ToHour = 20;
        private const ulong DayTicks = 24000UL;

        private sealed class Way { public readonly Queue<Vector3> Was = new Queue<Vector3>(); public float DiedAt = -1000f; }

        private static readonly Dictionary<int, Way> ways = new Dictionary<int, Way>();
        private static float nextCars;
        private static readonly Dictionary<int, float> lookAgain = new Dictionary<int, float>();
        /// <summary>Why nothing came at the last look, by community (sc event).</summary>
        private static readonly Dictionary<int, string> waitsFor = new Dictionary<int, string>();
        /// <summary>The world's day each community saw last: set back, everything planned for later is off.</summary>
        private static readonly Dictionary<int, int> seenDay = new Dictionary<int, int>();

        private static void ResetPlans()
        {
            ways.Clear();
            seenDay.Clear();
            lookAgain.Clear();
            gateAgain.Clear();
            waitsFor.Clear();
            ScEventSpots.ResetVehicles();
            ScEventGate.Reset();
        }

        internal static EvState State { get { return ScRegistry.Current.Events; } }

        private static int DayOf(ulong time) { return GameUtils.WorldTimeToDays(time); }

        // ------------------------------------------------------------------ the clock ----

        private static void TickPlan(World w, EntityPlayer anchor, float t)
        {
            int cid = ScRegistry.CurrentId;
            ScEventGate.Tick(w);                                                         // round EV3
            Deliver(State, w.worldTime);
            foreach (EntityPlayer p in ScPlayers.Community(cid)) Follow(p, t);
            if (ScConfig.Events && (t >= nextCars || nextCars > t + 60f)) { nextCars = t + LookSeconds; ScEventSpots.WatchVehicles(t); }
            if (!ScConfig.Events || ScRegistry.Current == null) return;
            EvState st = State;
            ulong now = w.worldTime;
            int day = DayOf(now);
            int seen;
            if (st.LastDay > day || (seenDay.TryGetValue(cid, out seen) && day < seen))       // the world's clock was set back
            {
                st.LastDay = Math.Min(st.LastDay, day - 1);
                if (st.DueAt != 1UL) st.DueAt = 0UL;
            }
            seenDay[cid] = day;
            if (ScConfig.EventDailyChance > 0f && OfCommunity(cid) == null) AtTheGate(w, cid, st, now, t);
            if (ScConfig.EventDailyChance <= 0f && st.DueAt != 1UL) { st.DueAt = 0UL; return; }       // none at all (1: sc event due); a day is drawn once there is a chance again
            if (st.DueAt == 0UL || st.DueAt > now + 90UL * DayTicks) { st.DueAt = NextDue(st, day, now, w.GetGameRandom()); ScRegistry.SaveAtomic(); }
            float again;
            if (now < st.DueAt || st.LastDay == day || OfCommunity(cid) != null || (lookAgain.TryGetValue(cid, out again) && t < again && t > again - 600f)) return;
            lookAgain[cid] = t + LookSeconds;
            if (!ScEventDefs.Loaded) ScEventDefs.Load();
            string why;
            EntityPlayer to;
            EvDef d;
            bool missed = st.Next.Length > 0 && now > st.NextUntil;                  // its hours went by with nobody on the road
            if (!missed && ScEventDefs.Events.TryGetValue(st.Next, out d) && d.AtVehicle && Unfit(d, w, anchor, st, day, false) == null)
            {
                AtTheirVehicle(d, w, cid, st, day, t);
                return;
            }
            to = Traveler(w, cid, out why);
            if (to == null || (why = NotNow(w, to)) != null) { waitsFor[cid] = why; return; }
            if (missed || !ScEventDefs.Events.TryGetValue(st.Next, out d) || Unfit(d, w, to, st, day, false) != null)
            {
                d = Choose(w, to, st, day, missed ? st.Next : "");
                st.NextUntil = d != null ? HoursEnd(now, d) : 0UL;
            }
            st.Next = d != null ? d.Name : "";
            if (d == null) { waitsFor[cid] = "no event fits now"; lookAgain[cid] = t + 60f; return; }
            if (d.AtVehicle) { st.NextUntil = Math.Min(st.NextUntil, now + VehicleWait); waitsFor[cid] = "'" + d.Name + "' waits for somebody to park"; return; }
            if (!HourWithin(now, d.HourFrom, d.HourTo)) { waitsFor[cid] = "'" + d.Name + "' waits for its hours (" + d.HourFrom + " to " + d.HourTo + ")"; lookAgain[cid] = t + 20f; return; }
            Vector3 at;
            if (!PlaceFor(d, w, to, out at)) { waitsFor[cid] = "no place for '" + d.Name + "' ahead of " + to.EntityName; lookAgain[cid] = t + NoPlaceSeconds; return; }
            waitsFor.Remove(cid);
            st.Next = "";
            Begin(d, to, at, to.position, null);
        }

        /// <summary>Round EV3: a message whose hour has come, one a second. The world's clock set back by days: now.</summary>
        private static void Deliver(EvState st, ulong now)
        {
            int i = st.Notes.Count > 0 ? st.Notes.FindIndex(q => now >= q.At || q.At > now + 2UL * DayTicks) : -1;
            if (i < 0) return;
            EvNote n = st.Notes[i];
            st.Notes.RemoveAt(i);
            ScPlayers.TellCommunityKey(n.Key, n.Sound, n.N);
            ScRegistry.SaveAtomic();
        }

        /// <summary>The action Message with hour=: to the community, the next time the clock shows it.</summary>
        internal static void Later(ScEventContext c, string key, string sound, float hour)
        {
            State.Notes.Add(new EvNote { At = NextHour(c.World.worldTime, hour), Key = key, Sound = sound, N = c.Run.Took, Run = c.Run.Id });
            ScRegistry.SaveAtomic();
        }

        /// <summary>Round EV2: one at a vehicle, up next: somebody has parked theirs away from home and is busy elsewhere. After VehicleWait another event is up.</summary>
        private static void AtTheirVehicle(EvDef d, World w, int cid, EvState st, int day, float t)
        {
            EntityPlayer to;
            EntityVehicle car;
            Vector3 at;
            string why;
            if (!ScEventSpots.Parked(w, ScPlayers.Community(cid).ToList(), t, out to, out car, out at, out why) || (why = NotNow(w, to) ?? Unfit(d, w, to, st, day)) != null)
            {
                waitsFor[cid] = "'" + d.Name + "' waits: " + why;
                return;
            }
            waitsFor.Remove(cid);
            st.Next = "";
            Begin(d, to, at, to.position, null, car);
        }
        private const ulong VehicleWait = 8000UL;

        // ------------------------------------------------------------------ round EV3: at the gate ----

        private static readonly Dictionary<int, float> gateAgain = new Dictionary<int, float>();

        /// <summary>
        /// place=gate: such an event has its own clock, apart from the road's. Each night (or whatever its hours are) it comes by its chance, at
        /// some time within them - drawn from the world's seed and the date, so that a world loaded again does not draw again - if a player
        /// of the community is at home then, and nothing else is going on there.
        /// </summary>
        private static void AtTheGate(World w, int cid, EvState st, ulong now, float t)
        {
            float again;
            if (gateAgain.TryGetValue(cid, out again) && t < again && t > again - 600f) return;
            gateAgain[cid] = t + LookSeconds;
            if (!ScRegistry.Community.HasHome) return;
            if (!ScEventDefs.Loaded) ScEventDefs.Load();
            foreach (EvDef d in ScEventDefs.Events.Values)
            {
                if (!d.AtGate || !HourWithin(now, d.HourFrom, d.HourTo)) continue;
                ulong began = HoursEnd(now, d) - (ulong)HoursOf(d) * 1000UL;                     // tonight's, after midnight as well
                GameRandom r = GameRandomManager.Instance.CreateGameRandom((d.Name + ":" + cid + ":" + began / 1000UL + ":" + w.Seed).GetStableHashCode());
                float chance = r.RandomFloat, when = r.RandomFloat;
                GameRandomManager.Instance.FreeGameRandom(r);
                if (chance >= d.Chance || now < began + (ulong)(when * 0.85f * HoursOf(d) * 1000f)) continue;
                EntityPlayer p = AtHome(cid);
                if (p == null || Unfit(d, w, p, st, DayOf(now)) != null || (NotNow(w, p) ?? HomeBusy(w)) != null) continue;
                EvGate g = ScEventGate.Known(GateFresh);
                if (g == null) { ScEventGate.Want(false, GateFresh); return; }                   // a few seconds' work
                gateAgain[cid] = t + (g.Found ? 60f : 300f);                                     // nothing came of it, or nobody can walk in: later
                if (!g.Found) return;
                Begin(d, p, ScZone.Home.ToVector3Center(), p.position, null);
                return;
            }
        }

        private static int HoursOf(EvDef d) { int n = (d.HourTo - d.HourFrom + 24) % 24; return n > 0 ? n : 24; }

        /// <summary>A living player of the community who is in its home; null: nobody.</summary>
        internal static EntityPlayer AtHome(int cid)
        {
            foreach (EntityPlayer p in ScPlayers.Community(cid)) if (p != null && !p.IsDead() && ScZone.DistanceOutside(p.position) <= HomeEdge) return p;
            return null;
        }
        private const float HomeEdge = 4f;

        /// <summary>Why nobody may come to the home of the community in scope now, or null: the dead are on their way or there, or it is fought over.</summary>
        internal static string HomeBusy(World w)
        {
            if (ScBaseAttack.Open) return "an attack on the home";
            if (ScOutpostRisk.AnyLiveNearPlayers()) return "an attack on an outpost";
            if (ScEncSiege.Live) return "an enclave's siege";
            return ScBaseAttack.BloodMoonWindow(w) ? "a blood moon is coming" : null;
        }

        /// <summary>When the next one is due: each day by its chance, at an hour of its daytime.</summary>
        internal static ulong NextDue(EvState st, int day, ulong now, GameRandom r)
        {
            int first = Math.Max(Math.Max(day, st.LastDay + 1), ScConfig.EventMinDay);
            for (int d = first; d < first + 60; d++)
            {
                if (r.RandomFloat >= ScConfig.EventDailyChance) continue;
                ulong at = (ulong)Math.Max(0, d - 1) * DayTicks + (ulong)(1000f * (FromHour + r.RandomFloat * (ToHour - FromHour)));
                if (at > now) return at;
                if (GameUtils.WorldTimeToHours(now) < ToHour - 1) return now + (ulong)r.RandomRange(200, 1500);      // today, and that hour is over: soon
            }
            return now + 60UL * DayTicks;                                       // the chance is 0, or as good as
        }

        /// <summary>An event of this community is over (Finish).</summary>
        private static void NoteOver(EvRun run)
        {
            CommunityState cs = ScCommunities.ById(run.Cid);
            World w = ScCommunity.World;
            if (cs == null || w == null) return;
            EvState st = cs.Events;
            int day = DayOf(w.worldTime);
            if (run.Touched) NoteTouched(st, run, day);
            else if (!run.Def.AtGate) st.DueAt = Math.Max(st.DueAt, w.worldTime + (ulong)w.GetGameRandom().RandomRange(1500, 3000));
            ScRegistry.SaveAtomic();
        }

        /// <summary>It has come: at its end, and (round EV3) as soon as somebody has dealt with it - a world closed in the middle of one does not bring it again the same day. One at the gate has a clock of its own.</summary>
        private static void NoteTouched(EvState st, EvRun run, int day)
        {
            st.Days[run.Def.Name] = day;
            if (run.Def.Once == "world") ScRegistry.WorldState.EventsOnce.Add(run.Def.Name);
            if (run.Def.AtGate) return;
            st.LastDay = day;
            st.LastName = run.Def.Name;
            st.DueAt = 0UL;
        }

        /// <summary>Once a second while one is on (TickRuns).</summary>
        private static void NoteNow(EvRun run)
        {
            CommunityState cs = run.Touched && !run.Noted ? ScCommunities.ById(run.Cid) : null;
            World w = ScCommunity.World;
            if (cs == null || w == null) return;
            run.Noted = true;
            NoteTouched(cs.Events, run, DayOf(w.worldTime));
            ScRegistry.SaveAtomic();
        }

        /// <summary>An event or a story that may come once (once=world or community) has come, for any community or for this one.</summary>
        internal static bool Spent(EvDef d)
        {
            if (d.Once.Length == 0) return false;
            if (d.Once == "community") return State.Days.ContainsKey(d.Name);
            return ScRegistry.WorldState.EventsOnce.Contains(d.Name);
        }

        internal static bool SwitchedOff(EvDef d) { return !d.Enabled || ScEventDefs.Words(ScConfig.EventsOff).Any(n => string.Equals(n, d.Name, StringComparison.OrdinalIgnoreCase)); }

        // ------------------------------------------------------------------ the moment ----

        /// <summary>Where a player was, second by second, and when they last died.</summary>
        private static void Follow(EntityPlayer p, float t)
        {
            if (p == null) return;
            Way y;
            if (!ways.TryGetValue(p.entityId, out y)) ways[p.entityId] = y = new Way();
            if (p.IsDead()) { y.DiedAt = t; y.Was.Clear(); return; }
            y.Was.Enqueue(p.position);
            while (y.Was.Count > TravelSeconds + 1) y.Was.Dequeue();
        }

        /// <summary>How they travel now: the way they went in the last seconds, in meters a second. Zero: they do not.</summary>
        private static Vector3 Travel(EntityPlayer p)
        {
            Way y;
            if (p == null || !ways.TryGetValue(p.entityId, out y) || y.Was.Count < TravelSeconds) return Vector3.zero;
            Vector3 d = p.position - y.Was.Peek();
            d.y = 0f;
            return d.magnitude < TravelMeters ? Vector3.zero : d / y.Was.Count;
        }

        private static EntityPlayer Traveler(World w, int cid, out string why)
        {
            why = "nobody is online";
            var l = new List<EntityPlayer>();
            foreach (EntityPlayer p in ScPlayers.Community(cid))
            {
                if (p == null) continue;
                if (p.IsDead()) { why = p.EntityName + " is dead"; continue; }
                if (Travel(p) == Vector3.zero) { why = p.EntityName + " is not under way"; continue; }
                if (ScEventSpots.NearAHome(p.position, HomeMargin) || ScZone.CommunityAt(p.position) >= 0) { why = p.EntityName + " is near a home"; continue; }
                if (w.GetPOIAtPosition(p.position) != null) { why = p.EntityName + " is in a building"; continue; }
                l.Add(p);
            }
            return l.Count == 0 ? null : l[l.Count == 1 ? 0 : w.GetGameRandom().RandomRange(0, l.Count)];
        }

        /// <summary>Why no event may come upon this player now, or null.</summary>
        private static string NotNow(World w, EntityPlayer p)
        {
            if (GameManager.Instance.IsPaused()) return "the game is paused";
            if (ScBaseAttack.BloodMoonWindow(w)) return "a blood moon is coming";
            if (ScBands.FightBy(w, p)) return "there is a fight near " + p.EntityName;
            Way y;
            if (ways.TryGetValue(p.entityId, out y) && Time.unscaledTime - y.DiedAt < RespawnSeconds) return p.EntityName + " died a moment ago";
            List<Entity> all = w.Entities.list;
            for (int i = 0; i < all.Count; i++)
            {
                EntityAlive a = all[i] as EntityAlive;
                if (a == null || a is EntityPlayer || a.IsDead() || !ReferenceEquals(a.GetAttackTarget(), p)) continue;
                if ((a.position - p.position).sqrMagnitude < FightRange * FightRange) return p.EntityName + " is fighting";
            }
            return null;
        }

        // ------------------------------------------------------------------ which one ----

        /// <summary>Why this event cannot come to this player now, or null.</summary>
        internal static string Unfit(EvDef d, World w, EntityPlayer p, EvState st, int day, bool hours = true)
        {
            int last;
            if (SwitchedOff(d)) return "switched off";
            if (d.Weight <= 0f) return "its weight is 0";
            if (day < Math.Max(d.MinDay, ScConfig.EventMinDay)) return "from day " + Math.Max(d.MinDay, ScConfig.EventMinDay);
            if (day > d.MaxDay) return "until day " + d.MaxDay;
            if (hours && !HourWithin(w.worldTime, d.HourFrom, d.HourTo)) return "from " + d.HourFrom + " to " + d.HourTo + " o'clock";
            if (Spent(d)) return "it has come, once";
            if (st.Days.TryGetValue(d.Name, out last) && last <= day && day - last < d.Cooldown) return "again from day " + (last + d.Cooldown);
            if ((d.NeedsHome || d.AtGate) && !ScRegistry.Community.HasHome) return "it needs a home";
            if (d.AtVehicle && !ScEventSpots.AnyVehicle(ScPlayers.Community(ScRegistry.CurrentId))) return "nobody has a vehicle with them";
            int gs = p != null ? p.gameStage : 0;
            if (gs < d.MinStage || gs > d.MaxStage) return "game stage " + gs;
            return d.When.Holds(new ScEventContext(new EvRun { Def = d, Cid = ScRegistry.CurrentId, Place = p != null ? p.position : Vector3.zero }, p, null)) ? null : "a requirement of its own";
        }

        /// <summary>When the hours of this event are over the next time.</summary>
        private static ulong HoursEnd(ulong now, EvDef d)
        {
            ulong end = now - now % DayTicks + (ulong)d.HourTo * 1000UL;
            return end > now ? end : end + DayTicks;
        }

        /// <summary>By weight, of all that could come but for the hour: one of the night is not passed over because the day is long.</summary>
        private static EvDef Choose(World w, EntityPlayer p, EvState st, int day, string not)
        {
            List<EvDef> l = ScEventDefs.Events.Values.Where(d => !d.AtGate && Unfit(d, w, p, st, day, false) == null).ToList();
            string drop = not.Length > 0 ? not : st.LastName;                    // the one just missed, else the last one that came: never both, somebody has to be left
            if (l.Count > 1) l.RemoveAll(d => string.Equals(d.Name, drop, StringComparison.OrdinalIgnoreCase));
            float total = l.Sum(d => d.Weight), x = w.GetGameRandom().RandomFloat * total;
            foreach (EvDef d in l) { x -= d.Weight; if (x < 0f) return d; }
            return l.Count > 0 ? l[l.Count - 1] : null;
        }

        /// <summary>A place for this event ahead of a player under way: beside the road, else (and for place=open) on open ground.</summary>
        internal static bool PlaceFor(EvDef d, World w, EntityPlayer p, out Vector3 at)
        {
            Vector3 v = Travel(p);
            if (v == Vector3.zero) { v = p.GetLookVector(); v.y = 0f; }
            if (v.sqrMagnitude < 0.01f) v = Vector3.forward;
            float from = Mathf.Max(d.DistanceFrom, Mathf.Min(v.magnitude * 8f, 300f)), to = Mathf.Max(d.DistanceTo, from + 60f);
            if (d.Place == "road" && ScEventSpots.Ahead(w, p.position, v.normalized, from, to, true, out at)) return true;
            return ScEventSpots.Ahead(w, p.position, v.normalized, from, to, false, out at);
        }

        // ------------------------------------------------------------------ the save ----

        /// <summary>"due:TIME,last:DAY:NAME,day:DAY:NAME,..." - with commas: the registry's text has no ; in a value. Names have neither.</summary>
        internal static string WriteState(EvState st)
        {
            var sb = new StringBuilder();
            sb.Append("due:").Append(st.DueAt.ToString(CultureInfo.InvariantCulture)).Append(",last:").Append(st.LastDay.ToString(CultureInfo.InvariantCulture)).Append(':').Append(st.LastName);
            foreach (KeyValuePair<string, int> kv in st.Days) sb.Append(",day:").Append(kv.Value.ToString(CultureInfo.InvariantCulture)).Append(':').Append(kv.Key);
            foreach (EvNote n in st.Notes) sb.Append(",note:").Append(n.At.ToString(CultureInfo.InvariantCulture)).Append(':').Append(n.N.ToString(CultureInfo.InvariantCulture)).Append('|').Append(n.Key).Append('|').Append(n.Sound);
            return sb.ToString();
        }

        internal static bool HasState(EvState st) { return st.DueAt > 0UL || st.LastDay >= 0 || st.Days.Count > 0 || st.Notes.Count > 0; }

        internal static void ReadState(EvState st, string s)
        {
            st.Days.Clear();
            st.Notes.Clear();
            foreach (string part in (s ?? "").Split(',', ';'))
            {
                string[] f = part.Split(new[] { ':' }, 3);
                int n;
                if (f.Length < 2) continue;
                if (f[0] == "due") { ulong u; if (ulong.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out u)) st.DueAt = u; continue; }
                if (f[0] == "note")                                                    // round EV3 (an older build skips it)
                {
                    ulong at;
                    string[] q = f.Length > 2 ? f[2].Split('|') : new string[0];
                    if (q.Length > 2 && q[1].Length > 0 && ulong.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out at) && int.TryParse(q[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) st.Notes.Add(new EvNote { At = at, N = n, Key = q[1], Sound = q[2] });
                    continue;
                }
                if (!int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) continue;
                if (f[0] == "last") { st.LastDay = n; st.LastName = f.Length > 2 ? f[2] : ""; }
                else if (f[0] == "day" && f.Length > 2 && f[2].Length > 0) st.Days[f[2]] = n;
            }
        }
    }
}
#endif
