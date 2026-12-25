#if SC_V34
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round EV1, for players who test and for modders (EVENTS.md):
    ///  sc event                       what is under way, when the next one is due, what it waits for
    ///  sc event list                  every event and story: its mod, and why it could not come now
    ///  sc event start &lt;name&gt; [here] [roll=value ...]   an event on the road ahead of you, or a few steps from you
    ///  sc event story &lt;name&gt;           a survivor with that story appears near you
    ///  sc event gate [again]          where a stranger would come to your home (round EV3)
    ///  sc event stop                  ends what is under way
    ///  sc event due                   the next one is due now
    ///  sc event reset [name]          forgets when it (or everything) last came
    ///  sc event reload | check        reads sc_events.xml again; what is wrong with it
    /// </summary>
    internal static partial class ScEvents
    {
        internal static void Command(List<string> p, List<string> into, EntityPlayer me)
        {
            World w = ScCommunity.World;
            if (w == null || !ScRegistry.Loaded) { into.Add("no world"); return; }
            if (!ScEventDefs.Loaded) ScEventDefs.Load();
            string what = p.Count > 1 ? p[1].ToLowerInvariant() : "", name = p.Count > 2 ? p[2] : "";
            EvState st = State;
            int day = DayOf(w.worldTime);
            switch (what)
            {
                case "":
                    into.Add(ScConfig.EventsLine());
                    into.Add(ScEventDefs.Events.Count + " event(s) and " + ScEventDefs.Stories.Count + " story(ies) known" + (ScEventDefs.Problems.Count > 0 ? ", " + ScEventDefs.Problems.Count + " problem(s): sc event check" : ""));
                    if (st.Next.Length > 0) into.Add("up next: '" + st.Next + "'");
                    if (st.LastDay >= 0) into.Add("the last one for " + ScRegistry.Current.Label + ": '" + st.LastName + "' on day " + st.LastDay);
                    into.Add(st.DueAt == 0UL ? "the next one is not drawn yet" : st.DueAt <= w.worldTime ? "the next one is due" : "the next one is due on day " + DayOf(st.DueAt) + " at " + GameUtils.WorldTimeToHours(st.DueAt) + " o'clock");
                    string wait;
                    if (waitsFor.TryGetValue(ScRegistry.CurrentId, out wait)) into.Add("it waited at the last look: " + wait);
                    foreach (EvRun run in runs) into.AddRange(Describe(run, me));
                    return;
                case "list":
                    foreach (EvDef d in ScEventDefs.Events.Values.Concat(ScEventDefs.Stories.Values))
                    {
                        int last;
                        string why = !d.Story ? Unfit(d, w, me, st, day) : SwitchedOff(d) ? "switched off" : Spent(d) ? "it was told, once" : day < d.MinDay ? "from day " + d.MinDay
                                     : day > d.MaxDay ? "until day " + d.MaxDay : d.NeedsHome && !ScRegistry.Community.HasHome ? "it needs a home" : null;
                        into.Add((d.Story ? "story " : "event ") + d.Name + " (" + d.Source + ")" + (st.Days.TryGetValue(d.Name, out last) ? ", last on day " + last : "")
                                 + (why == null ? (d.Story ? ", " + Mathf.RoundToInt(d.Chance * 100f) + "% of the " + (d.Attitude.Length > 0 ? d.Attitude + " " : "") + "survivors met" : ", could come now") : ", not now: " + why));
                    }
                    return;
                case "start":
                {
                    EvDef d;
                    if (me == null) { into.Add("sc event start needs a player in the world"); return; }
                    if (ScEventDefs.Stories.ContainsKey(name)) { StartStory(w, name, into, me); return; }
                    if (!ScEventDefs.Events.TryGetValue(name, out d)) { into.Add("no event '" + name + "': " + string.Join(", ", ScEventDefs.Events.Keys)); return; }
                    EvRun old = OfCommunity(ScRegistry.CurrentId);
                    if (old != null) Finish(old, "the console starts another");
                    var set = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    bool here = false;
                    for (int i = 3; i < p.Count; i++)
                    {
                        int eq = p[i].IndexOf('=');
                        if (eq > 0) set[p[i].Substring(0, eq)] = p[i].Substring(eq + 1);
                        else if (p[i].Equals("here", StringComparison.OrdinalIgnoreCase)) here = true;
                    }
                    Vector3 at;
                    EntityVehicle car = null;
                    if (d.AtGate)
                    {
                        if (!ScZone.HasHome) { into.Add("it comes to a home, and there is none"); return; }
                        if (AtHome(ScRegistry.CurrentId) == null) { into.Add("it comes while somebody is in: go home first"); return; }
                        EvGate known = ScEventGate.Known(GateFresh);
                        if (known != null && !known.Found) { into.Add("nobody can come to your gate: " + known.Why + ". 'sc event gate again' looks once more"); return; }
                        EvRun knock = Begin(d, me, ScZone.Home.ToVector3Center(), me.position, set);
                        knock.InSight = here;
                        into.Add(known != null ? "they are on their way to your gate" : "looking for your gate; they come in a few seconds");
                        return;
                    }
                    if (d.AtVehicle)
                    {
                        car = ScEventSpots.NearestOwn(me, 200f);
                        if (car == null) { into.Add("no vehicle of yours is near you"); return; }
                        if (!ScEventSpots.Beside(w, car, me.position, !here, out at)) { into.Add("no spot beside your " + ScDriveTest.CarName(car) + (here ? "" : " that nobody sees: walk away from it, or add 'here'")); return; }
                    }
                    else if (here)
                    {
                        Vector3 v = me.GetLookVector();
                        v.y = 0f;
                        if (!Ground(w, me.position + (v.sqrMagnitude > 0.01f ? v.normalized : Vector3.forward) * 8f, out at)) { into.Add("no ground to stand on before you"); return; }
                    }
                    else if (!PlaceFor(d, w, me, out at)) { into.Add("no place for it ahead of you: walk on, or add 'here'"); return; }
                    EvRun run = Begin(d, me, at, me.position, set, car);
                    run.InSight = here;
                    if (here) Put(w, run);
                    into.AddRange(Describe(run, me));
                    return;
                }
                case "story":
                    StartStory(w, name, into, me);
                    return;
                case "gate":
                {
                    if (!ScZone.HasHome) { into.Add("there is no home"); return; }
                    EvGate g = ScEventGate.Known();
                    if (g == null || name.Equals("again", StringComparison.OrdinalIgnoreCase)) { ScEventGate.Want(true); into.Add("looking for it, a few seconds; then: sc event gate"); return; }
                    into.Add("the gate: " + ScEventGate.Text(g) + (g.Found && g.HasDoor && !ScEventGate.Opens(g) ? " - its door is locked now" : ""));
                    return;
                }
                case "stop":
                {
                    int n = 0;
                    foreach (EvRun run in runs.ToList()) if (run.Cid == ScRegistry.CurrentId) { Finish(run, "the console"); n++; }
                    into.Add(n + " event(s) ended");
                    return;
                }
                case "due":
                    st.DueAt = 1UL;
                    if (st.LastDay == day) st.LastDay = day - 1;
                    lookAgain.Remove(ScRegistry.CurrentId);
                    into.Add("the next event is due: it comes once you are under way, away from home and in no fight");
                    return;
                case "reset":
                    if (name.Length > 0) into.Add(st.Days.Remove(name) | ScRegistry.WorldState.EventsOnce.Remove(name) ? "'" + name + "' may come again" : "'" + name + "' has not come yet");
                    else { st.Days.Clear(); ScRegistry.WorldState.EventsOnce.Clear(); st.LastDay = -1; st.LastName = ""; st.Next = ""; st.DueAt = 0UL; into.Add("every event may come again"); }
                    ScRegistry.SaveAtomic();
                    return;
                case "reload":
                    foreach (EvRun run in runs.ToList()) Finish(run, "the file is read again");
                    ScEventDefs.Load();
                    into.Add(ScEventDefs.Events.Count + " event(s) and " + ScEventDefs.Stories.Count + " story(ies) read");
                    into.AddRange(ScEventDefs.Problems);
                    return;
                case "check":
                    into.Add(ScEventDefs.Problems.Count == 0 ? "nothing is wrong with sc_events.xml" : ScEventDefs.Problems.Count + " problem(s):");
                    into.AddRange(ScEventDefs.Problems);
                    into.Add("actions: " + string.Join(", ", ScEventDefs.BuiltIn("ScEventAction")));
                    into.Add("requirements: " + string.Join(", ", ScEventDefs.BuiltIn("ScEventRequirement")));
                    List<string> more = ScEventDefs.OfMods("ScEventAction").Concat(ScEventDefs.OfMods("ScEventRequirement")).ToList();
                    if (more.Count > 0) into.Add("from other mods: " + string.Join("; ", more));
                    return;
                default:
                    into.Add("usage: sc event [list | start <name> [here] [roll=value ...] | story <name> | gate [again] | stop | due | reset [name] | reload | check]");
                    return;
            }
        }

        /// <summary>A desperate survivor with this story, made near the player as any stranger of the wild.</summary>
        private static void StartStory(World w, string name, List<string> into, EntityPlayer me)
        {
            EvDef d = ScEventStories.Of(name);
            if (d == null) { into.Add("no story '" + name + "': " + string.Join(", ", ScEventDefs.Stories.Keys)); return; }
            if (me == null) { into.Add("sc event story needs a player in the world"); return; }
            State.Days.Remove(d.Name);
            ScRegistry.WorldState.EventsOnce.Remove(d.Name);
            ScEventStories.Next = d.Name;
            Vector3 v = me.GetLookVector(), at;
            v.y = 0f;
            string cls = ScXnpc.ClassFor(w.GetGameRandom().RandomFloat < 0.5f, 0);
            if (cls == null || !Ground(w, me.position + (v.sqrMagnitude > 0.01f ? v.normalized : Vector3.forward) * 5f, out at)) { into.Add("the next survivor you ask to join has the story '" + d.Name + "'"); return; }
            EntityAlive npc = ScSpawn.Create(EntityClass.FromString(cls), at, new Vector3(0f, me.rotation.y + 180f, 0f), null, null, null, "story");
            if (npc == null) { into.Add("no body could be made"); return; }
            w.SpawnEntityInWorld(npc);
            into.Add(npc.EntityName + " has the story '" + d.Name + "': ask them to join (you need a community with a home)");
        }

        private static IEnumerable<string> Describe(EvRun run, EntityPlayer me)
        {
            yield return "event " + run.Id + " '" + run.Def.Name + "' " + (run.Placed ? "at " : "planned at ") + World.worldToBlockPos(run.Placed ? run.Where : run.Place)
                         + (me != null ? ", " + Mathf.RoundToInt(ScRunners.XZ(me.position, run.Placed ? run.Where : run.Place)) + " m from you" : "")
                         + (run.Rolls.Count > 0 ? "; " + string.Join(", ", run.Rolls.Select(q => q.Key + "=" + q.Value)) : "") + (run.Flags.Count > 0 ? "; flags " + string.Join(", ", run.Flags) : "")
                         + (run.Touched ? "; it counts" : "") + (run.Fighting ? run.Won ? "; won" : "; a fight" : "");
            foreach (KeyValuePair<string, Band> kv in run.Bands)
                yield return "  " + kv.Key + ": " + string.Join(", ", ScBands.EventBodies(kv.Value).Select(e => e.EntityName + " (" + e.entityId + (me != null ? ", " + Mathf.RoundToInt(Vector3.Distance(e.position, me.position)) + " m" : "") + ")"))
                             + (kv.Value.GoesFor.Length > 0 ? " - on the way (" + kv.Value.GoesFor + ")" : kv.Value.Guest ? " - your guest" : kv.Value.Holding ? " - in hiding" : kv.Value.Loose ? " - attacking" : kv.Value.LeavingSince >= 0f ? " - leaving" : "");
            foreach (ScEventGather g in run.Gathers) yield return "  gathering: " + g.Made + " of " + g.Want + (g.Done ? "" : ", more to come") + " (no spot " + g.Refused + ", no way " + g.NoWay + ", seen " + g.Lost + ")";
            if (run.Talk != null && run.Talk.Node != null) yield return "  talk: " + run.Talk.Node.Id + " (" + run.Talk.Text + ")" + (run.Talk.By >= 0 ? " with player " + run.Talk.By : "") + (run.Talk.Over ? ", nothing more to say" : "");
        }
    }
}
#endif
