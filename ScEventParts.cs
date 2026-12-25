#if SC_V34
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace SurvivorCommunity
{
    // ------------------------------------------------------------------ what a mod's own actions and requirements extend ----

    /// <summary>
    /// An action or a requirement of a random event (Config/sc_events.xml, EVENTS.md). A mod's own: a public class with a
    /// parameterless constructor, ScEventActionDance : ScEventAction or ScEventRequirementRaining : ScEventRequirement, in any
    /// namespace of its DLL, written in the XML as class="Dance, MyMod". Everything runs on the server, on the main thread.
    /// </summary>
    public abstract class ScEventPart
    {
        private Dictionary<string, string> attributes = new Dictionary<string, string>();

        /// <summary>The mod and the line it is written in, for messages.</summary>
        public string Source { get; private set; }

        /// <summary>The attributes this part reads, for spotting typing mistakes; null (the default): anything goes.</summary>
        protected virtual string[] Attributes { get { return null; } }

        /// <summary>Once, when the file is read: look at the attributes here. Null when all is well, else what is wrong (the event is then left out).</summary>
        protected virtual string Init() { return null; }

        internal string Take(Dictionary<string, string> a, string source)
        {
            attributes = a;
            Source = source;
            string[] known = Attributes;
            if (known != null)
                foreach (string k in a.Keys)
                    if (!Shared(k) && Array.IndexOf(known, k) < 0) return "it does not know " + k + "=" + (known.Length > 0 ? " (it knows " + string.Join(", ", known) + ")" : "");
            return Init();
        }

        internal virtual bool Shared(string attribute) { return false; }

        /// <summary>An attribute's text, or def when it is not there.</summary>
        public string Get(string name, string def = "")
        {
            string v;
            return attributes.TryGetValue(name, out v) ? v : def;
        }

        /// <summary>An attribute's number, or def when it is not there or not a number.</summary>
        public float GetNumber(string name, float def)
        {
            string v;
            float f;
            return attributes.TryGetValue(name, out v) && ScEventDefs.TryNumber(v, out f) ? f : def;
        }

        /// <summary>An attribute's words, split at the commas.</summary>
        public string[] GetWords(string name) { return ScEventDefs.Words(Get(name)); }

        /// <summary>What is wrong with a number that has to be one, or null.</summary>
        protected string NotANumber(params string[] names)
        {
            foreach (string n in names)
            {
                string v;
                float f;
                if (attributes.TryGetValue(n, out v) && !ScEventDefs.TryNumber(v, out f)) return n + "=\"" + v + "\" is not a number";
            }
            return null;
        }

        /// <summary>What is wrong with a range, one number or from,to, or null.</summary>
        protected string NotARange(string name)
        {
            string[] w = GetWords(name);
            float f;
            return w.Length <= 2 && w.All(q => ScEventDefs.TryNumber(q, out f)) ? null : name + "= is from,to";
        }

        /// <summary>A range: from,to, or one number for both; left out: these.</summary>
        protected void GetRange(string name, float defFrom, float defTo, out float from, out float to)
        {
            from = defFrom;
            to = defTo;
            string[] w = GetWords(name);
            if (w.Length > 0 && ScEventDefs.TryNumber(w[0], out from)) to = from;
            float f;
            if (w.Length > 1 && ScEventDefs.TryNumber(w[1], out f)) to = Math.Max(from, f);
        }

        /// <summary>The texts it shows, for the check that they exist.</summary>
        internal virtual IEnumerable<string> Texts() { return new string[0]; }

        /// <summary>The event's people and groups it names (the attributes who, person and group, in SC's own near too), checked once the whole event is read.</summary>
        internal virtual string CheckNames(EvDef d)
        {
            foreach (string at in GetType().Assembly == typeof(ScEventPart).Assembly ? new[] { "who", "person", "group", "near" } : new[] { "who", "person", "group" })
                foreach (string n in GetWords(at))
                {
                    if (n == "all" || n == "follower" || n == "player" || n == "near" || n == "community" || n == "member") continue;
                    if (n == "gate" && at == "near")                                               // round EV3
                    {
                        if (this is ScEventActionAmbush && d.AtGate) continue;
                        return "near=\"gate\" is for the action Ambush in an event with place=\"gate\"";
                    }
                    if (d.Person(n) == null && d.Group(n) == null && (at != "near" || d.Crate(n) == null)) return at + "=\"" + n + "\" is nobody of the event";
                }
            return null;
        }
    }

    /// <summary>Something an event does. delay="2.5" in the XML does it that many seconds later.</summary>
    public abstract class ScEventAction : ScEventPart
    {
        internal readonly EvWhen When = new EvWhen();
        internal float Delay { get { return Math.Max(0f, GetNumber("delay", 0f)); } }
        internal override bool Shared(string attribute) { return attribute == "delay"; }
        /// <summary>Words or a gesture: no answer of a talk can be another one because of it (a refreshed window puts a gamepad back on the first answer).</summary>
        internal virtual bool OnlyShown { get { return false; } }

        public abstract void Perform(ScEventContext context);

        internal void Do(ScEventContext c)
        {
            try { if (When.Holds(c)) Perform(c); }
            catch (Exception e) { ScLog.Once("event-action-" + GetType().Name + "-" + c.EventName, e); }
        }
    }

    /// <summary>A condition. not="true" turns it round; on a response, why="a text's key" shows the response grayed instead of hiding it.</summary>
    public abstract class ScEventRequirement : ScEventPart
    {
        internal string Why { get { string w = Get("why", null); return string.IsNullOrEmpty(w) ? null : w; } }
        private bool Not { get { return Get("not").Equals("true", StringComparison.OrdinalIgnoreCase); } }
        internal override bool Shared(string attribute) { return attribute == "why" || attribute == "not"; }
        internal override IEnumerable<string> Texts() { return Why != null ? new[] { Why } : new string[0]; }

        public abstract bool IsMet(ScEventContext context);

        internal bool Ask(ScEventContext c)
        {
            try { return IsMet(c) != Not; }
            catch (Exception e) { ScLog.Once("event-requirement-" + GetType().Name + "-" + c.EventName, e); return false; }
        }
    }

    /// <summary>What an action or a requirement knows about the event it is in, and the usual things to do in one.</summary>
    public sealed class ScEventContext
    {
        internal readonly EvRun Run;
        internal ScEventContext(EvRun run, EntityPlayer player, EntityAlive npc) { Run = run; Player = player; Npc = npc; }

        /// <summary>What a chance is rolled once for: the words being said (above 0: EvTalk.Seq), somebody's coming near or going away (below 0); 0: this one question.</summary>
        internal int Asking;

        /// <summary>The player this is about: who talks, came near or hit somebody; else the nearest one. May be null.</summary>
        public EntityPlayer Player { get; internal set; }
        /// <summary>Whom they talk to, or null.</summary>
        public EntityAlive Npc { get; internal set; }
        public World World { get { return ScCommunity.World; } }
        public string EventName { get { return Run.Def.Name; } }
        /// <summary>The community this is done for: the player's, else the one the event came to.</summary>
        public int CommunityId { get { return ScRegistry.CurrentId; } }
        /// <summary>Where it takes place.</summary>
        public Vector3 Position { get { return Run.Where; } }
        /// <summary>The vehicle it takes place at (place=vehicle), or null.</summary>
        public EntityVehicle Vehicle { get { return Run.Vehicle >= 0 && World != null ? World.GetEntity(Run.Vehicle) as EntityVehicle : null; } }

        public bool HasFlag(string name) { return Run.Flags.Contains(name); }
        public void SetFlag(string name, bool on = true) { if (on) Run.Flags.Add(name); else Run.Flags.Remove(name); }
        /// <summary>What a roll came to, "" for one the event does not have.</summary>
        public string Roll(string name) { string v; return Run.Rolls.TryGetValue(name, out v) ? v : ""; }

        /// <summary>The living bodies of a person or a group of the event, by name; "all": everybody's; "follower": the player's companion nearest to them.</summary>
        public List<EntityAlive> People(string who) { return ScEvents.People(Run, who, Player); }
        /// <summary>The players within so many meters of the event.</summary>
        public List<EntityPlayer> PlayersNear(float range = 100f) { return ScEvents.PlayersNear(Run, range); }
        /// <summary>Somebody says a line aloud, to everybody in earshot: a text's key, and its recording where there is one.</summary>
        public void Say(EntityAlive who, string textKey) { ScEvents.Say(who, textKey, Player, false); }
        /// <summary>The same; shout: it carries twice as far.</summary>
        public void Say(EntityAlive who, string textKey, bool shout) { ScEvents.Say(who, textKey, Player, shout); }
        /// <summary>A message to the player, in their own language.</summary>
        public void Tell(string textKey, params object[] args) { ScCommunity.TellKey(Player, textKey, "", args); }
        /// <summary>An item for the player: into their bag, else at their feet.</summary>
        public void Give(ItemStack stack) { Run.Give(Player, stack); }
        /// <summary>A chance from 0 to 1 for a requirement, the same one for as long as the question is the same (Asking).</summary>
        internal float Chance(ScEventRequirement of)
        {
            KeyValuePair<int, float> had;
            if (Asking != 0 && Run.Chances.TryGetValue(of, out had) && had.Key == Asking) return had.Value;
            float f = World.GetGameRandom().RandomFloat;
            if (Asking != 0) Run.Chances[of] = new KeyValuePair<int, float>(Asking, f);
            return f;
        }

        /// <summary>More words behind the line being said, in parentheses: a text's key, then plain text.</summary>
        public void AddNote(string textKey, string text = "") { if (Run.Talk != null) Run.Talk.Notes.Add(new ScEncToken { Key = textKey ?? "", Text = text ?? "" }); }
    }

    // ------------------------------------------------------------------ SC's own requirements ----

    /// <summary>roll= came to one of value=.</summary>
    public sealed class ScEventRequirementRoll : ScEventRequirement
    {
        protected override string[] Attributes { get { return new[] { "roll", "value" }; } }
        protected override string Init() { return Get("roll").Length == 0 || Get("value").Length == 0 ? "roll= and value= are needed" : null; }
        internal override string CheckNames(EvDef d)
        {
            EvRoll roll = d.Rolls.Find(q => string.Equals(q.Name, Get("roll"), StringComparison.OrdinalIgnoreCase));
            if (roll == null) return "the event has no roll '" + Get("roll") + "'";
            string never = GetWords("value").FirstOrDefault(v => !roll.Values.Exists(q => string.Equals(q.Key, v, StringComparison.Ordinal)));
            return never == null ? null : "the roll '" + roll.Name + "' never comes to '" + never + "'";
        }
        public override bool IsMet(ScEventContext c) { return Array.IndexOf(GetWords("value"), c.Roll(Get("roll"))) >= 0; }
    }

    public sealed class ScEventRequirementFlag : ScEventRequirement
    {
        protected override string[] Attributes { get { return new[] { "flag" }; } }
        protected override string Init() { return Get("flag").Length == 0 ? "flag= is needed" : null; }
        public override bool IsMet(ScEventContext c) { return c.HasFlag(Get("flag")); }
    }

    /// <summary>chance= (0 to 1), rolled each time it is asked; on an answer once for each time the words are said, in near and away once for each coming and going.</summary>
    public sealed class ScEventRequirementRandom : ScEventRequirement
    {
        protected override string[] Attributes { get { return new[] { "chance" }; } }
        protected override string Init() { return Get("chance").Length == 0 ? "chance= is needed" : NotANumber("chance"); }
        public override bool IsMet(ScEventContext c) { return c.Chance(this) < GetNumber("chance", 1f); }
    }

    /// <summary>At least min= (1) of the player's companions within range= (20) meters of them; with skill=, of stars= (1) or more in it. players="true": other players there count as well.</summary>
    public sealed class ScEventRequirementFollower : ScEventRequirement
    {
        private Skill skill;
        private bool any = true;
        protected override string[] Attributes { get { return new[] { "min", "range", "skill", "stars", "players" }; } }
        protected override string Init()
        {
            string s = Get("skill");
            if (s.Length > 0) { any = false; if (!Enum.TryParse(s, true, out skill)) return "there is no skill '" + s + "': Cardio, Wits, Fighting or Shooting"; }
            return NotANumber("min", "range", "stars");
        }
        public override bool IsMet(ScEventContext c)
        {
            int n = 0;
            foreach (EntityAlive e in ScEvents.Companions(c.Player, GetNumber("range", 20f)))
                if (any || ScEvents.StarsOf(e, skill) >= GetNumber("stars", 1f)) n++;
            if (any && Get("players").Equals("true", StringComparison.OrdinalIgnoreCase)) n += ScEvents.PlayersBeside(c.Player, GetNumber("range", 20f));
            return n >= GetNumber("min", 1f);
        }
    }

    /// <summary>
    /// Round EV3: somebody of the community, up and free (or on watch), is within range= (20) meters of the player: with skill= and stars= one who is
    /// good enough at it. person="member" is then this one.
    /// </summary>
    public sealed class ScEventRequirementMember : ScEventRequirement
    {
        private Skill skill;
        private bool any = true;
        protected override string[] Attributes { get { return new[] { "range", "skill", "stars" }; } }
        protected override string Init()
        {
            string s = Get("skill");
            if (s.Length > 0) { any = false; if (!Enum.TryParse(s, true, out skill)) return "there is no skill '" + s + "': Cardio, Wits, Fighting or Shooting"; }
            return NotANumber("range", "stars");
        }
        public override bool IsMet(ScEventContext c)
        {
            if (c.Player == null) return false;
            EntityAlive one = ScEvents.Residents(c.Player.position, GetNumber("range", 20f)).Find(e => any || ScEvents.StarsOf(e, skill) >= GetNumber("stars", 1f));
            if (one != null) c.Run.Member = one.entityId;
            return one != null;
        }
    }

    /// <summary>
    /// Round EV3, place=gate: a player of the community is at home, and nothing goes on there - no attack, none called, no blood moon coming, no
    /// fight near the player. opens="true": and the gate can be opened by somebody inside (it is a door the community's people may open, or none at all).
    /// </summary>
    public sealed class ScEventRequirementHomeQuiet : ScEventRequirement
    {
        protected override string[] Attributes { get { return new[] { "opens" }; } }
        internal override string CheckNames(EvDef d) { return d.AtGate ? null : ScEvents.OnlyAtGate("the requirement HomeQuiet"); }
        public override bool IsMet(ScEventContext c) { return ScEvents.HomeQuiet(c, Get("opens").Equals("true", StringComparison.OrdinalIgnoreCase)); }
    }

    /// <summary>How many of a group (or a person) of the event are here and alive: min=, max=; with range=, no farther away than that from whom the player talks to (else from the event).</summary>
    public sealed class ScEventRequirementGroup : ScEventRequirement
    {
        protected override string[] Attributes { get { return new[] { "group", "min", "max", "range" }; } }
        protected override string Init() { return Get("group").Length == 0 ? "group= is needed" : NotANumber("min", "max", "range"); }
        public override bool IsMet(ScEventContext c)
        {
            float far = GetNumber("range", float.MaxValue);
            Vector3 at = c.Npc != null ? c.Npc.position : c.Position;
            int n = c.People(Get("group")).Count(e => far == float.MaxValue || ScRunners.XZ(e.position, at) <= far);
            return n >= GetNumber("min", Get("max").Length > 0 ? 0f : 1f) && n <= GetNumber("max", 1000f);
        }
    }

    /// <summary>The player's community has a home; named="true": and a name.</summary>
    public sealed class ScEventRequirementHasHome : ScEventRequirement
    {
        protected override string[] Attributes { get { return new[] { "named" }; } }
        public override bool IsMet(ScEventContext c)
        {
            Community h = ScRegistry.Community;
            return h != null && h.HasHome && (!Get("named").Equals("true", StringComparison.OrdinalIgnoreCase) || !string.IsNullOrEmpty(h.Name));
        }
    }

    /// <summary>Round EV2, place=vehicle: the vehicle the event takes place at is this player's own.</summary>
    public sealed class ScEventRequirementVehicleOwner : ScEventRequirement
    {
        protected override string[] Attributes { get { return new string[0]; } }
        public override bool IsMet(ScEventContext c) { return ScEventSpots.Owns(c.Vehicle, c.Player); }
    }

    /// <summary>Round EV2: how well person= is: a share of their full health from min= (0) to max= (1).</summary>
    public sealed class ScEventRequirementHealth : ScEventRequirement
    {
        protected override string[] Attributes { get { return new[] { "person", "min", "max" }; } }
        protected override string Init() { return Get("person").Length == 0 ? "person= is needed" : NotANumber("min", "max"); }
        public override bool IsMet(ScEventContext c)
        {
            EntityAlive e = c.People(Get("person")).FirstOrDefault();
            float f = e != null ? e.Health / Mathf.Max(1f, e.GetMaxHealth()) : -1f;
            return e != null && f >= GetNumber("min", 0f) && f <= GetNumber("max", 1f);
        }
    }

    /// <summary>Somebody new could come along to the community's home now: a home, room for one more guest and in the player's party.</summary>
    public sealed class ScEventRequirementCanRecruit : ScEventRequirement
    {
        protected override string[] Attributes { get { return new string[0]; } }
        public override bool IsMet(ScEventContext c) { return ScEvents.MayBring(c.Player, c.Npc); }
    }

    /// <summary>There is something to put on the map within range= (1500) meters: see the action Reveal.</summary>
    public sealed class ScEventRequirementCanReveal : ScEventRequirement
    {
        protected override string[] Attributes { get { return new[] { "what", "range" }; } }
        protected override string Init() { return ScEvents.NotSeen(GetWords("what")) ?? NotANumber("range"); }
        public override bool IsMet(ScEventContext c)
        {
            string name;
            Vector3 at;
            return ScEvents.Unknown(c, GetWords("what"), GetNumber("range", 1500f), false, out name, out at) != 0;
        }
    }

    /// <summary>The world's day: min=, max=.</summary>
    public sealed class ScEventRequirementDay : ScEventRequirement
    {
        protected override string[] Attributes { get { return new[] { "min", "max" }; } }
        protected override string Init() { return NotANumber("min", "max"); }
        public override bool IsMet(ScEventContext c) { int d = GameUtils.WorldTimeToDays(c.World.worldTime); return d >= GetNumber("min", 0f) && d <= GetNumber("max", float.MaxValue); }
    }

    /// <summary>The hour of the day: from=, to= (over midnight when from is later).</summary>
    public sealed class ScEventRequirementHour : ScEventRequirement
    {
        protected override string[] Attributes { get { return new[] { "from", "to" }; } }
        protected override string Init() { return NotANumber("from", "to"); }
        public override bool IsMet(ScEventContext c) { return ScEvents.HourWithin(c.World.worldTime, (int)GetNumber("from", 0f), (int)GetNumber("to", 24f)); }
    }

    /// <summary>The player's game stage: min=, max=.</summary>
    public sealed class ScEventRequirementGamestage : ScEventRequirement
    {
        protected override string[] Attributes { get { return new[] { "min", "max" }; } }
        protected override string Init() { return NotANumber("min", "max"); }
        public override bool IsMet(ScEventContext c) { int g = c.Player != null ? c.Player.gameStage : 0; return g >= GetNumber("min", 0f) && g <= GetNumber("max", float.MaxValue); }
    }

    /// <summary>The biome at the event: name=, any of several.</summary>
    public sealed class ScEventRequirementBiome : ScEventRequirement
    {
        protected override string[] Attributes { get { return new[] { "name" }; } }
        protected override string Init() { return Get("name").Length == 0 ? "name= is needed" : null; }
        public override bool IsMet(ScEventContext c)
        {
            BiomeDefinition b = c.World.GetBiome(Mathf.FloorToInt(c.Position.x), Mathf.FloorToInt(c.Position.z));
            return b != null && GetWords("name").Any(n => string.Equals(n, b.m_sBiomeName, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>The community's reputation with GRANITE is at least min= (once GRANITE has made contact).</summary>
    public sealed class ScEventRequirementReputation : ScEventRequirement
    {
        protected override string[] Attributes { get { return new[] { "min" }; } }
        protected override string Init() { return NotANumber("min"); }
        public override bool IsMet(ScEventContext c) { return ScConfig.Military && ScMilIntro.Contacted() && ScMilitary.Rep() >= GetNumber("min", 0f); }
    }

    /// <summary>A cvar of the player's (or of person=): cvar=, min=, max=.</summary>
    public sealed class ScEventRequirementCVar : ScEventRequirement
    {
        protected override string[] Attributes { get { return new[] { "cvar", "min", "max", "person" }; } }
        protected override string Init() { return Get("cvar").Length == 0 ? "cvar= is needed" : NotANumber("min", "max"); }
        public override bool IsMet(ScEventContext c)
        {
            EntityAlive e = Get("person").Length > 0 ? c.People(Get("person")).FirstOrDefault() : c.Player;
            if (e == null || e.Buffs == null) return false;
            float v = e.Buffs.GetCustomVar(Get("cvar"));
            return v >= GetNumber("min", Get("max").Length > 0 ? float.MinValue : 1f) && v <= GetNumber("max", float.MaxValue);
        }
    }

    // ------------------------------------------------------------------ SC's own actions ----

    /// <summary>person= (or "follower") says one of text= aloud, to everybody in earshot; shout="true": twice as far. gesture= goes with it.</summary>
    public sealed class ScEventActionSay : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "person", "text", "gesture", "shout" }; } }
        protected override string Init() { return Get("person").Length == 0 || Get("text").Length == 0 ? "person= and text= are needed" : null; }
        internal override bool OnlyShown { get { return true; } }
        internal override IEnumerable<string> Texts() { return GetWords("text"); }
        public override void Perform(ScEventContext c)
        {
            EntityAlive who = c.People(Get("person")).FirstOrDefault();
            string[] keys = GetWords("text");
            if (who == null || keys.Length == 0) return;
            c.Say(who, keys[c.World.GetGameRandom().RandomRange(0, keys.Length)], Get("shout").Equals("true", StringComparison.OrdinalIgnoreCase));
            if (Get("gesture").Length > 0) ScEvents.Gesture(who, GetWords("gesture"));
        }
    }

    /// <summary>
    /// A group gathers out of everybody's sight round the player, one a second, and holds its fire until an Attack: raiders waiting for
    /// a word. max= caps how many come. Nobody comes where there is no place to hide. near= (round EV3): round one of the event's people
    /// or crates instead, range= ("18,32") meters off, in cover from there where there is any.
    /// </summary>
    public sealed class ScEventActionAmbush : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "group", "max", "near", "range" }; } }
        protected override string Init() { return Get("group").Length == 0 ? "group= is needed" : NotARange("range") ?? NotANumber("max"); }
        public override void Perform(ScEventContext c)
        {
            float from, to;
            GetRange("range", ScEventSpots.HiddenMin, ScEventSpots.HiddenMax, out from, out to);
            ScEvents.Gather(c, Get("group"), (int)GetNumber("max", 99f), Get("near"), from, to);
        }
    }

    /// <summary>A group comes at once, range= ("18,30") meters round the player (or near=, one of the event's people; behind="true": behind them, seen from the player), out of sight where it can. rage="20": the dead run for so many seconds.</summary>
    public sealed class ScEventActionSpawn : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "group", "range", "near", "behind", "rage" }; } }
        protected override string Init() { return Get("group").Length == 0 ? "group= is needed" : NotARange("range") ?? NotANumber("rage"); }
        public override void Perform(ScEventContext c)
        {
            float from, to;
            GetRange("range", 18f, 30f, out from, out to);
            ScEvents.Bring(c, Get("group"), Get("near"), from, to, Get("behind").Equals("true", StringComparison.OrdinalIgnoreCase), GetNumber("rage", 0f));
        }
    }

    /// <summary>who= (all) turn on the player: no more truce, no more warnings. through="gate" (round EV3, place=gate): whoever is outside comes in by the gate first.</summary>
    public sealed class ScEventActionAttack : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "who", "through" }; } }
        protected override string Init() { return Get("through", "gate") != "gate" ? "through= is gate, or left out" : null; }
        internal override string CheckNames(EvDef d) { return base.CheckNames(d) ?? (Get("through").Length > 0 && !d.AtGate ? ScEvents.OnlyAtGate("through=\"gate\"") : null); }
        public override void Perform(ScEventContext c) { ScEvents.Attack(c, Get("who", "all"), Get("through").Length > 0); }
    }

    /// <summary>Round EV3, place=gate: person= walks to="inside" (a spot indoors, their place for the night), "door" (right behind the gate) or "gate" (before it, where they called from); fast="true": runs. Inside they are the community's guest: the gate and unlocked doors open for them, its traps spare them. There: the hook arrived.</summary>
    public sealed class ScEventActionGo : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "person", "to", "fast" }; } }
        protected override string Init() { string to = Get("to"); return Get("person").Length == 0 ? "person= is needed" : to != "inside" && to != "door" && to != "gate" ? "to= is inside, door or gate" : null; }
        internal override string CheckNames(EvDef d) { return !d.AtGate ? ScEvents.OnlyAtGate("the action Go") : GetWords("person").Any(n => d.Person(n) == null) ? "person=\"" + Get("person") + "\" is no <person> of the event" : null; }
        public override void Perform(ScEventContext c) { ScEvents.Go(c, Get("person"), Get("to"), Get("fast").Equals("true", StringComparison.OrdinalIgnoreCase)); }
    }

    /// <summary>Round EV3, place=gate: the gate swings open and stays open for seconds= (25), if it is a door the community's people may open.</summary>
    public sealed class ScEventActionOpenGate : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "seconds" }; } }
        protected override string Init() { return NotANumber("seconds"); }
        internal override string CheckNames(EvDef d) { return d.AtGate ? null : ScEvents.OnlyAtGate("the action OpenGate"); }
        public override void Perform(ScEventContext c) { ScEvents.OpenGate(c, Mathf.Clamp(GetNumber("seconds", 25f), 1f, 300f)); }
    }

    /// <summary>
    /// Round EV3, place=gate: once nobody looks, person= goes to a box of the home that has no lock on and takes up to food= pieces of food or up to
    /// money= dukes - one or the other, never anything with a quality. Sets the flags stolen (and took_food or took_money), caught (somebody of the
    /// community, or a player, saw them at it: nothing is gone) or nothing (there was nothing to take); then the hook theft. DropGiven drops what they took.
    /// </summary>
    public sealed class ScEventActionSteal : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "person", "food", "money" }; } }
        protected override string Init() { return NotANumber("food", "money") ?? (GetNumber("food", 0f) + GetNumber("money", 0f) < 1f ? "food= or money= is needed" : null); }
        internal override string CheckNames(EvDef d) { return base.CheckNames(d) ?? (d.AtGate ? null : ScEvents.OnlyAtGate("the action Steal")); }
        public override void Perform(ScEventContext c) { ScEvents.Steal(c, Get("person"), (int)GetNumber("food", 0f), (int)GetNumber("money", 0f)); }
    }

    /// <summary>Only share= (0.5) of a waiting group stays, rounded up; the others slip away unseen, and nobody more comes.</summary>
    public sealed class ScEventActionThin : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "group", "share" }; } }
        protected override string Init() { return Get("group").Length == 0 ? "group= is needed" : NotANumber("share"); }
        public override void Perform(ScEventContext c) { ScEvents.Thin(c, Get("group"), Mathf.Clamp01(GetNumber("share", 0.5f))); }
    }

    /// <summary>who= (all) walk away (fast="true": run), and are gone once nobody sees them.</summary>
    public sealed class ScEventActionLeave : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "who", "fast" }; } }
        public override void Perform(ScEventContext c) { ScEvents.Leave(c, Get("who", "all"), Get("fast").Equals("true", StringComparison.OrdinalIgnoreCase)); }
    }

    /// <summary>Round EV2: person= runs to the player and stays with them until the event's fight is over, whatever is behind them.</summary>
    public sealed class ScEventActionRunTo : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "person" }; } }
        protected override string Init() { return Get("person").Length == 0 ? "person= is needed" : null; }
        internal override string CheckNames(EvDef d) { return d.Person(Get("person")) != null ? null : "RunTo is for a <person> of the event; '" + Get("person") + "' is none"; }
        public override void Perform(ScEventContext c) { ScEvents.RunTo(c, Get("person")); }
    }

    /// <summary>Round EV2: the talk begins again at statement= (start): the next one, or the one under way.</summary>
    public sealed class ScEventActionTalk : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "statement" }; } }
        internal override string CheckNames(EvDef d) { return d.Story ? "Talk is for events: in a story an answer leads on by itself (nextstatementid)" : d.HasNode(Get("statement", "start")) ? null : "the event has no statement '" + Get("statement", "start") + "'"; }
        public override void Perform(ScEventContext c) { ScEvents.TalkAt(c, Get("statement", "start")); }
    }

    /// <summary>Round EV2: person= gets back share= (0.5) of their full health.</summary>
    public sealed class ScEventActionHeal : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "person", "share" }; } }
        protected override string Init() { return Get("person").Length == 0 ? "person= is needed" : NotANumber("share"); }
        public override void Perform(ScEventContext c) { foreach (EntityAlive e in c.People(Get("person"))) e.AddHealth(Mathf.CeilToInt(e.GetMaxHealth() * Mathf.Clamp01(GetNumber("share", 0.5f)))); }
    }

    /// <summary>
    /// person= becomes an ordinary survivor whom the player may take home, and the talk goes on as with anybody met in the wild: at
    /// the statement goto= (SC's own), else at its beginning.
    /// </summary>
    public sealed class ScEventActionRecruit : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "person", "goto" }; } }
        public override void Perform(ScEventContext c) { ScEvents.Release(c, Get("person"), Get("goto")); }
    }

    /// <summary>The player gets item= ("name", or "name:count" of several): all of them, or pick= many of them by chance. count=, quality= for those without a count of their own.</summary>
    public sealed class ScEventActionGiveItem : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "item", "count", "quality", "pick" }; } }
        protected override string Init()
        {
            if (Get("item").Length == 0) return "item= is needed";
            foreach (string w in GetWords("item")) if (ItemClass.GetItemClass(w.Split(':')[0], false) == null) return "there is no item '" + w.Split(':')[0] + "'";
            return NotANumber("count", "quality", "pick");
        }
        public override void Perform(ScEventContext c)
        {
            List<string> all = GetWords("item").ToList();
            int pick = (int)GetNumber("pick", 0f);
            GameRandom r = c.World.GetGameRandom();
            while (pick > 0 && all.Count > pick) all.RemoveAt(r.RandomRange(0, all.Count));
            foreach (string w in all)
            {
                string[] p = w.Split(':');
                float n;
                if (p.Length < 2 || !ScEventDefs.TryNumber(p[1], out n)) n = GetNumber("count", 1f);
                ItemClass ic = ItemClass.GetItemClass(p[0], false);
                if (ic == null) continue;
                int q = Mathf.Clamp((int)GetNumber("quality", 2f), 1, 6);
                var iv = ic.HasQuality ? new ItemValue(ic.Id, q, q, false, null, 1f) : new ItemValue(ic.Id, false);
                c.Give(new ItemStack(iv, Math.Max(1, (int)n)));
            }
        }
    }

    /// <summary>What the player handed over in this event falls to the ground where who= is, or was last seen.</summary>
    public sealed class ScEventActionDropGiven : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "who" }; } }
        public override void Perform(ScEventContext c) { ScEvents.DropGiven(c, Get("who")); }
    }

    /// <summary>amount= Influence for the player (who="near": every player near), with text= as its message ({0}: the amount).</summary>
    public sealed class ScEventActionInfluence : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "amount", "who", "text" }; } }
        protected override string Init() { return Get("amount").Length == 0 ? "amount= is needed" : NotANumber("amount"); }
        internal override IEnumerable<string> Texts() { return Get("text").Length > 0 ? new[] { Get("text") } : new string[0]; }
        public override void Perform(ScEventContext c)
        {
            int n = (int)GetNumber("amount", 0f);
            string why = "the event '" + c.EventName + "'", text = Get("text").Length > 0 ? Get("text") : null;
            if (n < 0) { if (c.Player != null) ScInfluence.Penalize(c.Player, -n, why); }
            else if (Get("who") == "near") ScInfluenceEarn.PayEach(c.PlayersNear(), n, why, text);
            else ScInfluenceEarn.Pay(c.Player, n, why, text);
        }
    }

    /// <summary>amount= reputation with GRANITE (below 0: lost), once GRANITE has made contact. text=: what the log of the radio window calls it.</summary>
    public sealed class ScEventActionReputation : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "amount", "text" }; } }
        protected override string Init() { return Get("amount").Length == 0 || Get("text").Length == 0 ? "amount= and text= are needed" : NotANumber("amount"); }
        internal override IEnumerable<string> Texts() { return new[] { Get("text") }; }
        public override void Perform(ScEventContext c)
        {
            if (ScConfig.Military && ScMilIntro.Contacted()) ScMilitary.AddRep((int)GetNumber("amount", 0f), Get("text"), "the event '" + c.EventName + "'");
        }
    }

    /// <summary>A message: text= to the player, or who="near" / who="community"; sound= with it.</summary>
    public sealed class ScEventActionMessage : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "text", "who", "sound", "hour" }; } }
        internal override bool OnlyShown { get { return true; } }
        protected override string Init() { return Get("text").Length == 0 ? "text= is needed" : NotANumber("hour"); }
        internal override IEnumerable<string> Texts() { return new[] { Get("text") }; }
        public override void Perform(ScEventContext c)
        {
            // round EV3: {0}, how many pieces the last Steal took; hour=: when the clock shows it next, for the community
            if (Get("hour").Length > 0) ScEvents.Later(c, Get("text"), Get("sound"), GetNumber("hour", 0f));
            else if (Get("who") == "community") ScPlayers.TellCommunityKey(Get("text"), Get("sound"), c.Run.Took);
            else if (Get("who") == "near") foreach (EntityPlayer p in c.PlayersNear()) ScCommunity.TellKey(p, Get("text"), Get("sound"), c.Run.Took);
            else ScCommunity.TellKey(c.Player, Get("text"), Get("sound"), c.Run.Took);
        }
    }

    /// <summary>
    /// Round EV3: GRANITE says something over the radio, once it has made contact: line= one of its lines (mil.event.crate). To the player, or
    /// who="near" / "community"; heard by whoever carries a handheld radio or stands by a powered station. With GRANITE's voice switched off: as a message.
    /// </summary>
    public sealed class ScEventActionRadio : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "line", "who" }; } }
        internal override bool OnlyShown { get { return true; } }
        protected override string Init() { return Get("line").Length == 0 ? "line= is needed" : ScMilVoice.Knows(Get("line")) ? null : "GRANITE has no line '" + Get("line") + "'"; }
        public override void Perform(ScEventContext c)
        {
            if (Get("who") == "community") ScMilVoice.Event(Get("line"), ScPlayers.Community(ScRegistry.CurrentId).ToArray());
            else ScMilVoice.Event(Get("line"), Get("who") == "near" ? c.PlayersNear().ToArray() : new[] { c.Player });
        }
    }

    /// <summary>The nearest thing the community does not know within range= (1500) meters goes on its map: what= infestation, raiders, den or enclave (the first three).</summary>
    public sealed class ScEventActionReveal : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "what", "range" }; } }
        protected override string Init() { return ScEvents.NotSeen(GetWords("what")) ?? NotANumber("range"); }
        public override void Perform(ScEventContext c) { ScEvents.Reveal(c, GetWords("what"), GetNumber("range", 1500f)); }
    }

    /// <summary>set= and clear= flags of this event.</summary>
    public sealed class ScEventActionFlag : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "set", "clear" }; } }
        protected override string Init() { return Get("set").Length + Get("clear").Length == 0 ? "set= or clear= is needed" : null; }
        public override void Perform(ScEventContext c)
        {
            foreach (string f in GetWords("set")) c.SetFlag(f);
            foreach (string f in GetWords("clear")) c.SetFlag(f, false);
        }
    }

    /// <summary>One of the game's own events (gameevents.xml), for the player or on person=: everything those can do.</summary>
    public sealed class ScEventActionGameEvent : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "name", "person" }; } }
        protected override string Init() { return Get("name").Length == 0 ? "name= is needed" : null; }
        public override void Perform(ScEventContext c)
        {
            Entity on = Get("person").Length > 0 ? c.People(Get("person")).FirstOrDefault() : (Entity)c.Player;
            if (on == null || GameEventManager.Current == null) return;
            if (!GameEventManager.Current.HandleAction(Get("name"), c.Player, on, false)) ScLog.Warn("event '" + c.EventName + "': the game event '" + Get("name") + "' did not start (" + Source + ")");
        }
    }

    /// <summary>buff= on the player, or on who=; remove="true" takes it off.</summary>
    public sealed class ScEventActionBuff : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "buff", "who", "remove" }; } }
        protected override string Init() { return Get("buff").Length == 0 ? "buff= is needed" : BuffManager.GetBuff(Get("buff")) == null ? "there is no buff '" + Get("buff") + "'" : null; }
        public override void Perform(ScEventContext c)
        {
            var to = new List<EntityAlive>();
            if (Get("who").Length > 0 && Get("who") != "player") to.AddRange(c.People(Get("who")));
            else if (c.Player != null) to.Add(c.Player);
            foreach (EntityAlive e in to)
            {
                if (Get("remove").Equals("true", StringComparison.OrdinalIgnoreCase)) e.Buffs.RemoveBuff(Get("buff"));
                else e.Buffs.AddBuff(Get("buff"));
            }
        }
    }

    /// <summary>person= makes one of clips= (0-XNPCCore's animation clips).</summary>
    public sealed class ScEventActionGesture : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "person", "clips" }; } }
        internal override bool OnlyShown { get { return true; } }
        protected override string Init() { return Get("person").Length == 0 || Get("clips").Length == 0 ? "person= and clips= are needed" : null; }
        public override void Perform(ScEventContext c) { foreach (EntityAlive e in c.People(Get("person"))) ScEvents.Gesture(e, GetWords("clips")); }
    }

    /// <summary>A line in the community's ledger.</summary>
    public sealed class ScEventActionLedger : ScEventAction
    {
        protected override string[] Attributes { get { return new[] { "text" }; } }
        internal override bool OnlyShown { get { return true; } }
        protected override string Init() { return Get("text").Length == 0 ? "text= is needed" : null; }
        internal override IEnumerable<string> Texts() { return new[] { Get("text") }; }
        public override void Perform(ScEventContext c) { ScOutposts.NoteLedger(Localization.Get(Get("text"))); }
    }

    /// <summary>The event is over: whoever is left and does not fight walks away.</summary>
    public sealed class ScEventActionEnd : ScEventAction
    {
        protected override string[] Attributes { get { return new string[0]; } }
        public override void Perform(ScEventContext c) { ScEvents.Leave(c, "all"); c.Run.Ending = true; }
    }
}
#endif
