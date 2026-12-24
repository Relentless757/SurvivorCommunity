#if SC_V34
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round EV1 (the user's idea: the survivor who fled Valcron): a story is not an encounter of its own but something a survivor met
    /// in the wild carries with them (sc_story in Config/sc_events.xml). Asked to join, they tell it first, statement by statement
    /// (ScEventTalk), and then go on as anybody does; from then on some of SC's own lines are theirs: a statement of the talk (line),
    /// a stop of their tour of the home (tour), a remark now and then once they are a member (remark).
    ///  - Who: a stranger who becomes known to a community (ScFavours.Ensure) may get one, by its chance and conditions; one story that
    ///    comes once is spent when it is told - until then somebody else may still get it.
    ///  - The record: Prospect.Story, StoryTold; a member keeps it (Member.Story). A story no file knows any more is an ordinary survivor.
    /// The server decides; a client reads the lines from the talk's facts. Main thread.
    /// </summary>
    internal static class ScEventStories
    {
        /// <summary>How often a member's small talk is one of their story's remarks.</summary>
        private const float RemarkShare = 0.12f;
        private const float HomeHasSeconds = 600f;

        /// <summary>The stories begun, by body: one broken off starts again the next time, but does nothing twice.</summary>
        private static readonly Dictionary<int, EvRun> telling = new Dictionary<int, EvRun>();
        /// <summary>The words a story ended with this session, by body: the statement it handed the talk to, their key (LinesOf).</summary>
        private static readonly Dictionary<int, KeyValuePair<string, string>> ended = new Dictionary<int, KeyValuePair<string, string>>();
        private static readonly Dictionary<string, KeyValuePair<float, Vector3i>> homeHas = new Dictionary<string, KeyValuePair<float, Vector3i>>(StringComparer.OrdinalIgnoreCase);
        /// <summary>sc event story: the next survivor who becomes known gets this one, whatever its chance.</summary>
        internal static string Next = "";

        internal static void Reset()
        {
            telling.Clear();
            ended.Clear();
            homeHas.Clear();
            Next = "";
        }

        internal static EvDef Of(string name)
        {
            EvDef d;
            return !string.IsNullOrEmpty(name) && ScEventDefs.Stories.TryGetValue(name, out d) ? d : null;
        }

        // ------------------------------------------------------------------ who has one ----

        /// <summary>ScFavours.Ensure: somebody new is known to the community in scope.</summary>
        internal static void Meet(Prospect p, EntityAlive npc, EntityPlayer player)
        {
            try
            {
                if (p == null || p.Story.Length > 0 || p.EncPersonId > 0 || p.Stage != VisitStage.Met || !ScCommunity.IsHost) return;
                if (!ScEventDefs.Loaded) ScEventDefs.Load();
                if (ScEventDefs.Stories.Count == 0) return;
                World w = ScCommunity.World;
                GameRandom r = w.GetGameRandom();
                int day = GameUtils.WorldTimeToDays(w.worldTime);
                EvDef pick = Of(Next);
                if (pick == null && ScConfig.Events)
                    foreach (EvDef d in ScEventDefs.Stories.Values.OrderBy(q => r.RandomFloat))
                    {
                        if (ScEvents.SwitchedOff(d) || ScEvents.Spent(d) || day < d.MinDay || day > d.MaxDay) continue;
                        if ((d.Attitude == "desperate" && !p.Desperate) || (d.NeedsHome && !ScRegistry.Community.HasHome)) continue;
                        if (r.RandomFloat >= d.Chance || !d.When.Holds(new ScEventContext(new EvRun { Def = d, Cid = ScRegistry.CurrentId, Place = npc.position }, player, npc))) continue;
                        pick = d;
                        break;
                    }
                Next = "";
                if (pick == null) return;
                p.Story = pick.Name;
                if (pick.Attitude == "desperate") p.Desperate = true;
                ScLog.Out(p.Name + " has a story to tell: '" + pick.Name + "'");
            }
            catch (Exception e) { ScLog.Once("story-meet", e); }
        }

        /// <summary>The story this survivor has for the player's community and has not told, begun; null: none. The server.</summary>
        internal static EvRun RunOf(EntityAlive npc, EntityPlayer player)
        {
            if (npc == null || player == null || !ScCommunity.IsHost || !ScRegistry.Loaded) return null;
            Prospect p = ScRegistry.OwnProspect(npc.entityId);
            if (p == null || p.Story.Length == 0 || p.StoryTold) return null;
            EvDef d = Of(p.Story);
            if (d == null || d.Nodes.Count == 0 || !ScRegistry.Community.HasHome) return null;      // with no home they are asked another way, and it waits
            if (ScEvents.Spent(d)) { p.Story = ""; return null; }                                    // somebody else told it meanwhile
            EvRun run;
            if (telling.TryGetValue(npc.entityId, out run) && ReferenceEquals(run.Def, d) && run.Cid == ScRegistry.CurrentId)
            {
                if (run.Talk.Node == null && !run.Talk.Over) ScEvents.Enter(run, new ScEventContext(run, player, npc), "start");
                return run;
            }
            run = ScEvents.Tell(d, npc, player);
            telling[npc.entityId] = run;
            return run;
        }

        /// <summary>A player's talk window with them closed: a story broken off begins again the next time, unless somebody else still listens to it.</summary>
        internal static void Closed(int playerId, int npcId)
        {
            EvRun run;
            if (!telling.TryGetValue(npcId, out run)) return;
            World w = ScCommunity.World;
            EntityAlive npc = w != null ? ScNpc.As(ScNpc.Loaded(w, npcId)) : null;
            IReadOnlyCollection<int> who;
            LockManager lm = LockManager.Instance;
            if (npc != null && lm != null && lm.sharedLocks.TryGetByValue(new LockManager.LockEntry(npc, 0), out who) && who != null && who.Any(id => id != playerId)) return;
            run.Talk.Node = null;
            run.Talk.Over = false;
        }

        /// <summary>The story was told (its last statement handed the talk over): spent, and theirs for good.</summary>
        internal static void NoteTold(EvRun run)
        {
            if (run == null || !run.Def.Story) return;
            Prospect p = ScRegistry.OwnProspect(run.Talk.Npc);
            telling.Remove(run.Talk.Npc);
            if (p == null) return;
            p.StoryTold = true;
            if (run.Talk.Node != null && run.Talk.Node.Goto.Length > 0) ended[run.Talk.Npc] = new KeyValuePair<string, string>(run.Talk.Node.Goto, run.Talk.Text);
            ScEvents.State.Days[run.Def.Name] = ScCommunity.Today;
            if (run.Def.Once == "world") ScRegistry.WorldState.EventsOnce.Add(run.Def.Name);
            ScRegistry.SaveAtomic();
            ScLog.Out(p.Name + " told their story '" + run.Def.Name + "'");
        }

        // ------------------------------------------------------------------ their lines ----

        private static EvDef Told(EntityAlive npc)
        {
            Prospect p = npc != null && ScRegistry.Loaded ? ScRegistry.GetProspect(npc.entityId) : null;
            return p != null && p.StoryTold ? Of(p.Story) : null;
        }

        /// <summary>Their words for one of SC's statements: the statement the story leads into, or a line of its own. The server.</summary>
        internal static string LineFor(EntityAlive npc, string statement)
        {
            Dictionary<string, string> l = LinesOf(npc);
            string s;
            return l != null && l.TryGetValue(statement, out s) ? s : null;
        }

        /// <summary>All of them, for the talk's facts; null: none.</summary>
        internal static Dictionary<string, string> LinesOf(EntityAlive npc)
        {
            EvDef d = Told(npc);
            if (d == null) return null;
            var l = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (EvNode n in d.Nodes) if (n.Goto.Length > 0 && n.Texts.Length > 0) l[n.Goto] = n.Texts[0];
            KeyValuePair<string, string> last;
            if (ended.TryGetValue(npc.entityId, out last) && last.Value.Length > 0) l[last.Key] = last.Value;       // the words that were chosen, while this session knows
            foreach (EvLine q in d.Lines) l[q.Place] = ScEventDefs.Words(q.Text).FirstOrDefault() ?? "";
            return l;
        }

        /// <summary>
        /// Their tour of the home begins (ScTour): something of the home the story looks at (stop= the beginning of a block's name, such
        /// as trapSpikes). There is one: at, and the words said there. There is none: the words for the start of the tour (else=).
        /// </summary>
        internal static bool TourStop(EntityAlive npc, out Vector3 at, out string there, out string atStart)
        {
            at = Vector3.zero;
            there = atStart = null;
            EvDef d = Told(npc);
            if (d == null) return false;
            foreach (EvLine l in d.Tour)
            {
                Vector3i b;
                if (HomeHas(l.Place, out b))
                {
                    at = new Vector3(b.x + 0.5f, b.y, b.z + 0.5f);
                    there = l.Text;
                    return true;
                }
                if (l.Else.Length > 0) atStart = l.Else;
            }
            return false;
        }

        /// <summary>A member's small talk: now and then a remark of their story's (ScGreetings). True: it was said.</summary>
        internal static bool Remark(EntityAlive npc)
        {
            Member m = npc != null ? ScRegistry.GetMember(npc.entityId) : null;
            EvDef d = m != null ? Of(m.Story) : null;
            if (d == null || d.Remarks.Count == 0) return false;
            GameRandom r = ScCommunity.World.GetGameRandom();
            if (r.RandomFloat >= RemarkShare) return false;
            var keys = new List<string>();
            foreach (EvLine l in d.Remarks)
            {
                Vector3i b;
                if (l.Place.Length == 0 || HomeHas(l.Place, out b)) keys.AddRange(ScEventDefs.Words(l.Text));
            }
            if (keys.Count == 0) return false;
            string said;
            float seconds;
            return ScBarks.SayTalk(npc, keys, "a remark of their story", null, out said, out seconds) != null;
        }

        /// <summary>
        /// A block whose name begins so, in the home of the community in scope: the first found, looked for again every ten minutes. While
        /// the home is not loaded (everybody is far away): what was found the last time.
        /// </summary>
        internal static bool HomeHas(string prefix, out Vector3i at)
        {
            at = Vector3i.zero;
            World w = ScCommunity.World;
            if (w == null || string.IsNullOrEmpty(prefix) || !ScZone.HasHome) return false;
            string key = ScRegistry.CurrentId + ":" + prefix;
            KeyValuePair<float, Vector3i> known;
            if (!ScZone.HomeLoaded)
            {
                if (!homeHas.TryGetValue(key, out known)) return false;
                at = known.Value;
                return at != Vector3i.zero;
            }
            if (homeHas.TryGetValue(key, out known) && Time.unscaledTime - known.Key < HomeHasSeconds)
            {
                at = known.Value;
                if (at == Vector3i.zero) return false;
                Block now = w.GetBlock(at).Block;
                if (now != null && now.GetBlockName().StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return true;
            }
            at = Find(w, prefix);
            homeHas[key] = new KeyValuePair<float, Vector3i>(Time.unscaledTime, at);
            return at != Vector3i.zero;
        }

        private static Vector3i Find(World w, string prefix)
        {
            var ids = new HashSet<int>();
            foreach (Block b in Block.list) if (b != null && b.GetBlockName().StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) ids.Add(b.blockID);
            if (ids.Count == 0) return Vector3i.zero;
            int x0, x1, z0, z1;
            ScZone.Bounds(out x0, out x1, out z0, out z1);
            Vector3i home = ScZone.Home, best = Vector3i.zero;
            float near = float.MaxValue;
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    float d = (x - home.x) * (x - home.x) + (z - home.z) * (z - home.z);
                    if (d >= near) continue;
                    IChunk c = w.GetChunkFromWorldPos(x, 0, z);
                    if (c == null) continue;
                    int ground = w.GetTerrainHeight(x, z), cx = World.toBlockXZ(x), cz = World.toBlockXZ(z);
                    for (int y = Math.Max(1, ground - 4); y <= Math.Min(253, ground + 12); y++)
                        if (ids.Contains(c.GetBlock(cx, y, cz).type)) { best = new Vector3i(x, y, z); near = d; break; }
                }
            return best;
        }
    }

    internal static partial class ScEvents
    {
        /// <summary>A story begins to be told: a talk without an event around it.</summary>
        internal static EvRun Tell(EvDef d, EntityAlive npc, EntityPlayer p)
        {
            GameRandom r = ScCommunity.World.GetGameRandom();
            var run = new EvRun { Id = ++nextRun, Def = d, Cid = ScRegistry.CurrentId, Placed = true, Place = npc.position, ForPlayer = p.entityId, Talk = new EvTalk { Npc = npc.entityId } };
            foreach (EvRoll roll in d.Rolls) run.Rolls[roll.Name] = Draw(roll, r);
            Enter(run, new ScEventContext(run, p, npc), "start");
            return run;
        }
    }

    /// <summary>Round EV1: the community's home has a block whose name begins with block= (trapSpikes).</summary>
    public sealed class ScEventRequirementHomeHas : ScEventRequirement
    {
        protected override string[] Attributes { get { return new[] { "block" }; } }
        protected override string Init() { return Get("block").Length == 0 ? "block= is needed" : null; }
        public override bool IsMet(ScEventContext c) { Vector3i at; return ScEventStories.HomeHas(Get("block"), out at); }
    }
}
#endif
