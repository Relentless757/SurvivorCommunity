#if SC_V34
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using System.Xml.Linq;
using UnityEngine;

namespace SurvivorCommunity
{
    // ------------------------------------------------------------------ what Config/sc_events.xml says ----

    /// <summary>One term of an if="...": a roll with one of some values (story=hurt|hungry), a flag (helped), or not (!helped, story!=hurt).</summary>
    internal sealed class EvTerm
    {
        public string Name = "";
        public string[] Values;
        public bool Not;

        public bool Holds(ScEventContext c)
        {
            bool yes = Values == null ? c.HasFlag(Name) : Array.IndexOf(Values, c.Roll(Name)) >= 0;
            return yes != Not;
        }
    }

    /// <summary>When something of an event counts: its if="..." and its requirements. On a choice, one with a why= grays it instead of hiding it.</summary>
    internal sealed class EvWhen
    {
        public bool OfChoice;
        public readonly List<EvTerm> If = new List<EvTerm>();
        public readonly List<ScEventRequirement> Needs = new List<ScEventRequirement>();

        public bool Holds(ScEventContext c)
        {
            for (int i = 0; i < If.Count; i++) if (!If[i].Holds(c)) return false;
            for (int i = 0; i < Needs.Count; i++) if (!(OfChoice && Needs[i].Why != null) && !Needs[i].Ask(c)) return false;
            return true;
        }

        /// <summary>A choice that shows: may it be picked? why: the reason's key when not.</summary>
        public bool Open(ScEventContext c, out string why)
        {
            why = "";
            for (int i = 0; i < Needs.Count; i++) if (Needs[i].Why != null && !Needs[i].Ask(c)) { why = Needs[i].Why; return false; }
            return true;
        }
    }

    /// <summary>What a choice hands over: any of some items, or anything with one of some tags, or anything of one of SC's resources.</summary>
    internal sealed class EvGive
    {
        public string Items = "", Tags = "", Resource = "", Except = "";
        public int Count = 1;
        private HashSet<string> names, notNames;
        private FastTags<TagGroup.Global> tags, not;
        private bool anyNot;
        private bool made;

        /// <summary>The talk package's form ("i:a,b" "t:x" "r:Food"; "|" and the tags it must not have).</summary>
        public string Spec { get { return (Items.Length > 0 ? "i:" + Items : Tags.Length > 0 ? "t:" + Tags : "r:" + Resource) + (Except.Length > 0 ? "|" + Except : ""); } }

        public static EvGive Of(string spec, int count)
        {
            var g = new EvGive { Count = Math.Max(1, count) };
            if (string.IsNullOrEmpty(spec) || spec.Length < 3) return g;
            string v = spec.Substring(2);
            int bar = v.IndexOf('|');
            if (bar >= 0) { g.Except = v.Substring(bar + 1); v = v.Substring(0, bar); }
            if (spec[0] == 'i') g.Items = v;
            else if (spec[0] == 't') g.Tags = v;
            else g.Resource = v;
            return g;
        }

        public bool Fits(ItemValue iv)
        {
            ItemClass ic = iv != null ? iv.ItemClass : null;
            if (ic == null) return false;
            if (!made)
            {
                made = true;
                names = new HashSet<string>(ScEventDefs.Words(Items), StringComparer.OrdinalIgnoreCase);
                tags = FastTags<TagGroup.Global>.Parse(Tags);
                // a word of except= is an item's name, or a tag
                notNames = new HashSet<string>(ScEventDefs.Words(Except).Where(q => ItemClass.GetItemClass(q, false) != null), StringComparer.OrdinalIgnoreCase);
                string[] left = ScEventDefs.Words(Except).Where(q => !notNames.Contains(q)).ToArray();
                anyNot = left.Length > 0;
                not = FastTags<TagGroup.Global>.Parse(string.Join(",", left));
            }
            if (notNames.Contains(ic.GetItemName()) || (anyNot && ic.HasAnyTags(not))) return false;
            if (names.Count > 0) return names.Contains(ic.GetItemName());
            if (Tags.Length > 0) return ic.HasAnyTags(tags);
            Resource r;
            return Enum.TryParse(Resource, true, out r) && ScEventDefs.IsResource(iv, r);
        }
    }

    internal sealed class EvChoice
    {
        public string Id = "", Text = "", Next = "";
        public EvWhen When = new EvWhen { OfChoice = true };
        public EvGive Give;
        /// <summary>Its actions run every time it is picked, not only the first; a closing answer that does something can be picked again.</summary>
        public bool Repeat;
        public readonly List<ScEventAction> Actions = new List<ScEventAction>();
        /// <summary>The talk goes on as an ordinary one (Recruit): where to, the server says with its answer.</summary>
        public bool HandsOver { get { return Actions.Exists(a => a is ScEventActionRecruit); } }
        /// <summary>The talk closes with it.</summary>
        public bool Ends { get { return Next.Length == 0 && !HandsOver; } }
    }

    internal sealed class EvNode
    {
        public string Id = "", Goto = "", Gesture = "", Source = "";
        /// <summary>Its actions run every time it is said, not only the first.</summary>
        public bool Repeat;
        public string[] Texts = new string[0];
        public EvWhen When = new EvWhen();
        public readonly List<ScEventAction> Actions = new List<ScEventAction>();
        public readonly List<EvChoice> Choices = new List<EvChoice>();
    }

    internal sealed class EvHook
    {
        public string On = "", Who = "", Source = "";
        public float Range = 25f;
        /// <summary>Round EV3: where to, for arrived ("": anywhere). For clock: the hour of the day, or so many hours after they came in (below 0: not given), and the hour from which it is too late.</summary>
        public string To = "";
        public float Hour = -1f, After = -1f, Until = -1f;
        /// <summary>Fight: a near that counts during a fight as well (round EV2).</summary>
        public bool Repeat, Fight;
        public EvWhen When = new EvWhen();
        public readonly List<ScEventAction> Actions = new List<ScEventAction>();
    }

    internal sealed class EvRoll
    {
        public string Name = "", Setting = "";
        public readonly List<KeyValuePair<string, float>> Values = new List<KeyValuePair<string, float>>();
    }

    internal sealed class EvPerson
    {
        public string Name = "", Sex = "", Class = "", DisplayName = "", Voice = "", Armor = "", Gun = "", Melee = "";
        /// <summary>Round EV3, armor="soldiers": what GRANITE's patrols wear in this game.</summary>
        public const string Soldiers = "soldiers";
        /// <summary>0-2; -1: the player's game stage.</summary>
        public int TierLo = -1, TierHi = -1;
        /// <summary>0-100; -1: as rolled.</summary>
        public int Mood = -1;
        /// <summary>Round EV2: warns a player who hits them, as any friendly survivor.</summary>
        public bool Friendly = true;
    }

    internal sealed class EvGroup
    {
        public string Name = "", Kind = Raiders;
        public int Lo = 2, Hi = 4, TierLo = -1, TierHi = -1;
        public string[] Classes = new string[0];
        public bool Friendly = true;
        /// <summary>Round EV3: what they wear (as EvPerson.Armor).</summary>
        public string Armor = "";
        public const string Raiders = "raiders", Drifters = "drifters", Zombies = "zombies";
    }

    /// <summary>Round EV3: a crate that stands where the event takes place: its class (an EntityScCrate, or any entity with a bag) and what is in it (a loot list; "": the class's own).</summary>
    internal sealed class EvCrate
    {
        public string Name = "", Class = "scEventCrate", Loot = "";
    }

    /// <summary>A story's line in a place of the ordinary talk: a statement's own words replaced, a stop of the home tour, a remark as a member.</summary>
    internal sealed class EvLine
    {
        public string Place = "", Text = "", Else = "";
    }

    internal sealed class EvDef
    {
        public string Name = "", Mod = "", Place = "road", Once = "", Source = "";
        /// <summary>Round EV2, place="vehicle": beside a vehicle one of the players has parked.</summary>
        public bool AtVehicle { get { return Place == "vehicle"; } }
        /// <summary>Round EV3, place="gate": somebody comes to the gate of the community's home while a player is in.</summary>
        public bool AtGate { get { return Place == "gate"; } }
        public bool Story, Enabled = true, NeedsHome, OwnChance;
        public float Weight = 10f, Chance = 0.25f, WaitMinutes = 10f;
        public int MinDay = -1, MaxDay = int.MaxValue, Cooldown = 7, HourFrom = 6, HourTo = 21, MinStage, MaxStage = int.MaxValue, DistanceFrom = 80, DistanceTo = 200;
        /// <summary>A story's: whom it may fall to - "desperate" (somebody who takes any home), or "" anybody.</summary>
        public string Attitude = "";
        public EvWhen When = new EvWhen();
        public readonly List<EvRoll> Rolls = new List<EvRoll>();
        public readonly List<EvPerson> Persons = new List<EvPerson>();
        public readonly List<EvGroup> Groups = new List<EvGroup>();
        public readonly List<EvCrate> Crates = new List<EvCrate>();
        public readonly List<EvNode> Nodes = new List<EvNode>();
        public readonly List<EvHook> Hooks = new List<EvHook>();
        public readonly List<EvLine> Lines = new List<EvLine>(), Tour = new List<EvLine>(), Remarks = new List<EvLine>();

        public EvPerson Person(string name) { return Persons.Find(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)); }
        public EvGroup Group(string name) { return Groups.Find(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase)); }
        public EvCrate Crate(string name) { return Crates.Find(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase)); }
        /// <summary>The first statement of that name whose conditions hold.</summary>
        public EvNode Node(string id, ScEventContext c)
        {
            foreach (EvNode n in Nodes) if (string.Equals(n.Id, id, StringComparison.OrdinalIgnoreCase) && n.When.Holds(c)) return n;
            return null;
        }
        public bool HasNode(string id) { return Nodes.Exists(n => string.Equals(n.Id, id, StringComparison.OrdinalIgnoreCase)); }
    }

    /// <summary>
    /// Round EV1: Config/sc_events.xml, read by the server at the start of a world (and by sc event reload). It is a file like the
    /// game's own: any other mod's Config/sc_events.xml is applied to it as a patch, in load order, with the game's own patcher -
    /// append, set, remove, conditional. Without SurvivorCommunity nobody reads such a file. A mistake leaves out the one event it
    /// is in and is logged with the mod it came from and its line there (every element is stamped with both before it is patched in).
    /// The format is described in EVENTS.md.
    /// </summary>
    internal static class ScEventDefs
    {
        internal const string FileName = "sc_events.xml";
        private const string Stamp = "_from";
        private static readonly char[] Comma = { ',' };

        internal static readonly Dictionary<string, EvDef> Events = new Dictionary<string, EvDef>(StringComparer.OrdinalIgnoreCase);
        internal static readonly Dictionary<string, EvDef> Stories = new Dictionary<string, EvDef>(StringComparer.OrdinalIgnoreCase);
        /// <summary>What was wrong with the files, for sc event check.</summary>
        internal static readonly List<string> Problems = new List<string>();
        internal static bool Loaded { get; private set; }

        private sealed class Mistake : Exception
        {
            public readonly XElement At;
            public Mistake(XElement at, string what) : base(what) { At = at; }
        }

        internal static void Reset()
        {
            Events.Clear();
            Stories.Clear();
            Problems.Clear();
            textsTold.Clear();
            Loaded = false;
        }

        // ------------------------------------------------------------------ the files ----

        /// <summary>Reads everything again. How many events and stories there are now.</summary>
        internal static int Load()
        {
            Reset();
            Loaded = true;
            var took = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                Mod sc = ModManager.GetMod("SurvivorCommunity");
                string dir = sc != null ? Path.Combine(sc.Path, "Config") : null, path = dir != null ? Path.Combine(dir, FileName) : null;
                XmlFile xml = path != null && File.Exists(path) ? new XmlFile(File.ReadAllText(path), dir, FileName, true)
                              : new XmlFile("<sc_events />", dir ?? "", FileName, true);
                Mark(xml.XmlDoc.Root, "SurvivorCommunity");
                foreach (Mod m in ModManager.GetLoadedMods())
                {
                    if (m == null || ReferenceEquals(m, sc)) continue;
                    string f = Path.Combine(m.Path, "Config", FileName);
                    if (!File.Exists(f)) continue;
                    try
                    {
                        XmlFile patch = XmlPatcher.ReadPatchXmlWithFixedModFolders(m, f);       // a file that is no XML is logged there
                        if (patch == null || patch.XmlDoc.Root == null) { Problem("error", null, m.Name + "'s " + FileName + " could not be read (see the log above)"); continue; }
                        Mark(patch.XmlDoc.Root, m.Name);
                        if (!XmlPatcher.PatchXml(xml, patch.XmlDoc.Root, patch, m)) Problem("warning", null, "a patch of " + m.Name + "'s " + FileName + " did not apply (see the log above)");
                    }
                    catch (Exception e) { Problem("error", null, m.Name + "'s " + FileName + ": " + e.Message); }
                }
                for (XElement c; (c = xml.XmlDoc.Root.Elements("conditional").FirstOrDefault()) != null;)       // round whole events
                {
                    try { Branch(xml, c); }
                    catch (Exception ex) { Problem("error", c, "left out: a <conditional> cannot be read: " + Short(ex)); c.Remove(); }
                }
                foreach (XElement e in xml.XmlDoc.Root.Elements().ToList()) if (Decide(xml, e)) Read(e);
            }
            catch (Exception e)
            {
                Problem("error", null, FileName + " could not be read: " + e.Message);
            }
            ScLog.Out("events: " + Events.Count + " event(s) and " + Stories.Count + " story(ies) read from " + FileName + " in " + took.ElapsedMilliseconds + " ms"
                      + (Problems.Count > 0 ? ", " + Problems.Count + " problem(s): sc event check" : ""));
            return Events.Count + Stories.Count;
        }

        /// <summary>
        /// The conditional blocks in an event, the outer ones first, once every patch is in. Not by the game's own round through the file:
        /// its evaluator throws at a mistake in one, and that must cost nothing but the event it is in. False: this one is left out.
        /// </summary>
        private static bool Decide(XmlFile xml, XElement e)
        {
            try
            {
                for (XElement c; (c = e.Descendants("conditional").FirstOrDefault()) != null;) Branch(xml, c);
                return true;
            }
            catch (Exception ex)
            {
                string name = (string)e.Attribute("name");
                Problem("error", e, (name != null ? "'" + name + "' is left out: " : "left out: ") + "a <conditional> in it cannot be read: " + Short(ex));
                return false;
            }
        }

        /// <summary>A conditional block gives way to what is in its first branch that holds. It is asked about the whole file, as anywhere in the game (xpath()).</summary>
        private static void Branch(XmlFile xml, XElement c)
        {
            XElement b = XmlPatchConditionEvaluator.FindActiveConditionalBranchElement(xml, c);
            if (b != null) c.AddAfterSelf(b.Nodes());
            c.Remove();
        }

        /// <summary>The game's message without the place it names: that is one in the patched text, nobody's file.</summary>
        private static string Short(Exception e)
        {
            int n = e.Message.StartsWith("XML.", StringComparison.Ordinal) ? e.Message.IndexOf("): ", StringComparison.Ordinal) : -1;
            return n > 0 ? e.Message.Substring(n + 3) : e.Message;
        }

        /// <summary>Every element says which mod and line it is from; patches keep it.</summary>
        private static void Mark(XElement root, string mod)
        {
            if (root == null) return;
            foreach (XElement e in root.DescendantsAndSelf())
            {
                IXmlLineInfo li = e;
                e.SetAttributeValue(Stamp, mod + ", line " + (li.HasLineInfo() ? li.LineNumber.ToString(CultureInfo.InvariantCulture) : "?"));
            }
        }

        private static string From(XElement e)
        {
            for (XElement x = e; x != null; x = x.Parent)
            {
                XAttribute a = x.Attribute(Stamp);
                if (a != null) return a.Value;
            }
            return "?";
        }

        private static void Problem(string kind, XElement at, string what)
        {
            string from = at != null ? " (" + From(at) + ")" : "";
            string line = kind + ": " + what + (what.EndsWith(from, StringComparison.Ordinal) ? "" : from);
            Problems.Add(line);
            if (kind == "error") ScLog.Err("events: " + line);
            else ScLog.Warn("events: " + line);
        }

        // ------------------------------------------------------------------ one event ----

        private static void Read(XElement e)
        {
            string kind = e.Name.LocalName;
            string name = (string)e.Attribute("name") ?? "";
            try
            {
                if (kind != "sc_event" && kind != "sc_story") throw new Mistake(e, "<" + kind + "> is neither sc_event nor sc_story");
                if (name.Length == 0) throw new Mistake(e, "a " + kind + " without a name");
                foreach (char ch in name) if (!char.IsLetterOrDigit(ch) && ch != '_' && ch != '-' && ch != '.') throw new Mistake(e, "a name has letters, digits, _ - and . only");
                bool story = kind == "sc_story";
                if (Events.ContainsKey(name) || Stories.ContainsKey(name)) throw new Mistake(e, "there is another '" + name + "' already");
                var d = new EvDef { Name = name, Story = story, Source = From(e) };
                int c = d.Source.IndexOf(", line", StringComparison.Ordinal);
                d.Mod = c > 0 ? d.Source.Substring(0, c) : d.Source;
                var responses = new Dictionary<string, EvChoice>(StringComparer.OrdinalIgnoreCase);        // one answer, wherever it is named
                foreach (XElement r in e.Elements("response"))
                {
                    if (responses.ContainsKey(Need(r, "id"))) throw new Mistake(r, "there are two responses '" + Need(r, "id") + "'");
                    responses[Need(r, "id")] = Choice(r);
                }
                foreach (XElement x in e.Elements())
                {
                    switch (x.Name.LocalName)
                    {
                        case "property": Property(d, x); break;
                        case "roll": d.Rolls.Add(Roll(x)); break;
                        case "person": d.Persons.Add(Person(x)); break;
                        case "group": d.Groups.Add(Group(x)); break;
                        case "crate": d.Crates.Add(Crate(x)); break;
                        case "statement": d.Nodes.Add(Node(d, x, responses)); break;
                        case "response": break;
                        case "on": d.Hooks.Add(Hook(x)); break;
                        case "requirement": d.When.Needs.Add(Part<ScEventRequirement>(x, "ScEventRequirement")); break;
                        case "line": d.Lines.Add(Line(x, "statement")); break;
                        case "tour": d.Tour.Add(Line(x, "stop")); break;
                        case "remark": d.Remarks.Add(Line(x, null)); break;
                        default: throw new Mistake(x, "<" + x.Name.LocalName + "> is not known in an event");
                    }
                }
                Check(d, e);
                (story ? Stories : Events)[name] = d;
            }
            catch (Mistake m)
            {
                Problem("error", m.At, (name.Length > 0 ? "'" + name + "' is left out: " : "") + m.Message);
            }
            catch (Exception ex)
            {
                Problem("error", e, "'" + name + "' is left out: " + ex.Message);
            }
        }

        /// <summary>What only shows once the whole event is there: every way leads somewhere, every name is somebody, every text exists.</summary>
        private static void Check(EvDef d, XElement e)
        {
            Only(e, "name");
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string n in d.Persons.Select(q => q.Name).Concat(d.Groups.Select(q => q.Name)).Concat(d.Crates.Select(q => q.Name)))
            {
                if (Reserved.Contains(n)) throw new Mistake(e, "nobody of an event can be called '" + n + "': who=\"" + n + "\" means something else");
                if (!names.Add(n)) throw new Mistake(e, "two of its people, groups or crates are called '" + n + "'");
            }
            if (d.Story)
            {
                if (d.Persons.Count + d.Groups.Count + d.Crates.Count + d.Hooks.Count > 0) throw new Mistake(e, "a story has no <person>, <group>, <crate> or <on>: a survivor the player meets tells it, and that is all there is to it");
                if (!d.Nodes.Exists(n => n.Goto.Length > 0)) throw new Mistake(e, "its last statement needs goto=\"scVisitAsk\": without it nobody could ask this survivor to join any more");
            }
            else if (d.Persons.Count == 0 && d.Groups.Count == 0 && d.Crates.Count == 0) throw new Mistake(e, "nobody is in it: it needs a <person>, a <group> or a <crate>");
            if (d.Nodes.Count > 0 && !d.HasNode("start")) throw new Mistake(e, "its talk has no statement with the id 'start'");
            if (d.HourFrom == d.HourTo) throw new Mistake(e, "hours is from,to: from " + d.HourFrom + " to " + d.HourTo + " there is no hour");
            if (d.AtGate && d.Persons.Count == 0) throw new Mistake(e, "somebody has to come to the gate: place=\"gate\" needs a <person>");
            if (!d.Story && !d.AtGate && d.OwnChance) Problem("warning", e, "chance does something in a story and with place=\"gate\" only");
            var flags = new HashSet<string>(Parts(d).OfType<ScEventActionFlag>().SelectMany(a => a.GetWords("set")).Concat(Parts(d).OfType<ScEventActionSteal>().Any() ? EvTheft.Flags : new string[0]), StringComparer.OrdinalIgnoreCase);
            bool theirs = Parts(d).Any(p => p.GetType().Assembly != typeof(ScEventDefs).Assembly);        // a mod's own class may set flags as well
            foreach (EvWhen w in Whens(d))
            {
                foreach (EvTerm t in w.If)
                {
                    EvRoll roll = d.Rolls.Find(q => string.Equals(q.Name, t.Name, StringComparison.OrdinalIgnoreCase));
                    if (roll == null && t.Values != null) throw new Mistake(e, "if= asks for the roll '" + t.Name + "', which the event does not have");
                    if (roll != null && t.Values == null) Problem("warning", e, "if= asks for the flag '" + t.Name + "', but that is a roll: write " + t.Name + "=" + roll.Values[0].Key);
                    if (roll == null && !flags.Contains(t.Name) && !theirs) Problem("warning", e, "if= asks for the flag '" + t.Name + "', which no Flag action of the event sets");
                    if (roll != null && t.Values != null) foreach (string v in t.Values) if (!roll.Values.Exists(q => string.Equals(q.Key, v, StringComparison.Ordinal))) Problem("warning", e, "if= asks for " + t.Name + "=" + v + ", which the roll never comes to");
                }
                if (!w.OfChoice) foreach (ScEventRequirement r in w.Needs) if (r.Why != null) Problem("warning", e, "why= only does something in a response (" + r.Source + ")");
                if (w.OfChoice) foreach (ScEventRequirement r in w.Needs) if (r.Why != null) Text(e, r.Why, 40);
            }
            if (!theirs)
                foreach (ScEventRequirementFlag r in Parts(d).OfType<ScEventRequirementFlag>())
                    if (!flags.Contains(r.Get("flag"))) Problem("warning", e, "a requirement asks for the flag '" + r.Get("flag") + "', which no Flag action of the event sets");
            if (!d.Story && d.Lines.Count + d.Tour.Count + d.Remarks.Count > 0) Problem("warning", e, "<line>, <tour> and <remark> only do something in a story");
            foreach (string to in d.Nodes.Select(n => n.Goto).Concat(Parts(d).OfType<ScEventActionRecruit>().Select(a => a.Get("goto"))).Concat(d.Lines.Select(l => l.Place)))
                if (to.Length > 0 && !Statement(to)) Problem("warning", e, "SurvivorCommunity's talk has no statement '" + to + "' (Config/dialogs.xml)");
            foreach (string set in d.Persons.Select(q => q.Armor).Concat(d.Groups.Select(q => q.Armor)))
                if (set.Length > 0 && set != EvPerson.Soldiers && ScArmorSets.Choices(set).Count == 0) Problem("warning", e, "there is no armor set '" + set + "' in this game");
            foreach (EvNode n in d.Nodes)
            {
                foreach (EvChoice c in n.Choices)
                    if (c.Next.Length > 0 && !d.HasNode(c.Next)) throw new Mistake(e, "a response leads to the statement '" + c.Next + "', which does not exist (" + n.Source + ")");
                int always = n.Choices.Count(q => q.When.If.Count == 0 && q.When.Needs.TrueForAll(r => r.Why != null));        // round EV2: more than five are fine when some have conditions
                if (always > ScEventTalk.MaxRows) throw new Mistake(e, "the statement '" + n.Id + "' has " + always + " responses that always show; " + ScEventTalk.MaxRows + " at most (" + n.Source + ")");
                foreach (string t in n.Texts) { NamesIn(d, e, t); Text(e, t, 250); }
                foreach (EvChoice c in n.Choices) { NamesIn(d, e, c.Text); Text(e, c.Text, 60); }
            }
            foreach (EvLine l in d.Lines.Concat(d.Tour).Concat(d.Remarks)) foreach (string t in Words(l.Text).Concat(Words(l.Else))) Plain(e, t, From(e));
            foreach (EvHook h in d.Hooks)
                if (h.Who.Length > 0 && d.Person(h.Who) == null && d.Group(h.Who) == null && d.Crate(h.Who) == null) throw new Mistake(e, "<on who=\"" + h.Who + "\"> names nobody of the event (" + h.Source + ")");
            foreach (ScEventPart p in Parts(d))
            {
                string bad = p.CheckNames(d);
                if (bad != null) throw new Mistake(e, bad + " (" + p.Source + ")");
                foreach (string t in p.Texts()) Plain(e, t, p.Source);
                ScEventAction act = p as ScEventAction;
                if (d.Story && act != null && act.Delay > 0f) throw new Mistake(e, "a story does nothing later: delay= (" + p.Source + ")");
            }
        }

        private static readonly HashSet<string> Reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "all", "follower", "player", "near", "community", "member", "gate" };

        /// <summary>One of SC's own statements (true too while the game's dialogs are not there to ask).</summary>
        private static bool Statement(string id)
        {
            Dialog dialog;
            if (id == "start" || !Dialog.DialogList.TryGetValue("SdcsNPC", out dialog) || dialog == null) return true;
            return dialog.Statements.Exists(q => q.ID == id);
        }

        private static IEnumerable<EvWhen> Whens(EvDef d)
        {
            yield return d.When;
            foreach (EvNode n in d.Nodes)
            {
                yield return n.When;
                foreach (ScEventAction a in n.Actions) yield return a.When;
                foreach (EvChoice c in n.Choices) { yield return c.When; foreach (ScEventAction a in c.Actions) yield return a.When; }
            }
            foreach (EvHook h in d.Hooks) { yield return h.When; foreach (ScEventAction a in h.Actions) yield return a.When; }
        }

        private static IEnumerable<ScEventPart> Parts(EvDef d)
        {
            foreach (ScEventRequirement r in d.When.Needs) yield return r;
            foreach (EvNode n in d.Nodes)
            {
                foreach (ScEventRequirement r in n.When.Needs) yield return r;
                foreach (ScEventAction a in n.Actions) { yield return a; foreach (ScEventRequirement r in a.When.Needs) yield return r; }
                foreach (EvChoice c in n.Choices)
                {
                    foreach (ScEventRequirement r in c.When.Needs) yield return r;
                    foreach (ScEventAction a in c.Actions) { yield return a; foreach (ScEventRequirement r in a.When.Needs) yield return r; }
                }
            }
            foreach (EvHook h in d.Hooks)
            {
                foreach (ScEventRequirement r in h.When.Needs) yield return r;
                foreach (ScEventAction a in h.Actions) { yield return a; foreach (ScEventRequirement r in a.When.Needs) yield return r; }
            }
        }

        /// <summary>Round EV2: the names a talk's text may hold, filled in on each player's machine (ScEventTalk.Names).</summary>
        internal const string NameCommunity = "{community}", NamePlayer = "{player}", NameVehicle = "{vehicle}";
        private static readonly string[] Filled = { NameCommunity, NamePlayer, NameVehicle };

        /// <summary>A name in a text that nobody fills in: a warning.</summary>
        private static void NamesIn(EvDef d, XElement at, string key)
        {
            if (string.IsNullOrEmpty(key) || !Localization.Exists(key) || !textsTold.Add(d.Name + " " + key)) return;        // an answer may stand in several statements
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(Localization.Get(key), "\\{[^}]*\\}"))
            {
                if (Array.IndexOf(Filled, m.Value) < 0) Problem("warning", at, "the text '" + key + "' has " + m.Value + "; there are " + string.Join(", ", Filled));
                else if (m.Value == NameVehicle && !d.AtVehicle) Problem("warning", at, "the text '" + key + "' has " + m.Value + ", but the event is at no vehicle (place)");
            }
        }

        /// <summary>A text outside a talk: no name is filled in there.</summary>
        private static void Plain(XElement at, string key, string source)
        {
            if (Filled.Any(q => Localization.Get(key).Contains(q))) Problem("warning", at, "the text '" + key + "' has a name to fill in; that works in a talk's texts only (" + source + ")");
            Text(at, key, 250);
        }

        private static readonly HashSet<string> textsTold = new HashSet<string>();

        /// <summary>A text's key without words anywhere, or words too long for their place: a warning, once each.</summary>
        private static void Text(XElement at, string key, int longest)
        {
            if (string.IsNullOrEmpty(key) || key.IndexOf(' ') >= 0 || !textsTold.Add(key)) return;
            if (!Localization.Exists(key)) { Problem("warning", at, "no text for '" + key + "' in any Localization"); return; }
            int n = Localization.Get(key).Length;
            if (n > longest) Problem("warning", at, "the text '" + key + "' has " + n + " characters; more than " + longest + " get small letters");
        }

        // ------------------------------------------------------------------ the pieces ----

        private static readonly string[] OfEvents = { "place", "weight", "cooldown_days", "min_gamestage", "max_gamestage", "wait_minutes", "hours", "distance" }, OfStories = { "attitude" };

        private static void Property(EvDef d, XElement x)
        {
            string n = Need(x, "name"), v = ((string)x.Attribute("value") ?? "").Trim();
            int lo, hi;
            if (Array.IndexOf(d.Story ? OfEvents : OfStories, n.ToLowerInvariant()) >= 0) Problem("warning", x, "'" + n + "' does nothing in " + (d.Story ? "a story" : "an event"));
            switch (n.ToLowerInvariant())
            {
                case "enabled": d.Enabled = Bool(x, v); return;
                case "place":
                    d.Place = v.ToLowerInvariant();
                    if (d.Place != "road" && d.Place != "open" && !d.AtVehicle && !d.AtGate) throw new Mistake(x, "place is road, open, vehicle or gate, not '" + v + "'");
                    return;
                case "weight": d.Weight = Number(x, v); return;
                case "chance": d.Chance = Number(x, v); d.OwnChance = true; return;
                case "min_day": d.MinDay = Whole(x, v); return;
                case "max_day": d.MaxDay = Whole(x, v); return;
                case "cooldown_days": d.Cooldown = Whole(x, v); return;
                case "min_gamestage": d.MinStage = Whole(x, v); return;
                case "max_gamestage": d.MaxStage = Whole(x, v); return;
                case "wait_minutes": d.WaitMinutes = Number(x, v); return;
                case "needs_home": d.NeedsHome = Bool(x, v); return;
                case "hours": Pair(x, v, out d.HourFrom, out d.HourTo); return;
                case "distance":
                    Pair(x, v, out lo, out hi);
                    d.DistanceFrom = Mathf.Clamp(lo, 40, 400);
                    d.DistanceTo = Mathf.Clamp(hi, d.DistanceFrom, 400);
                    return;
                case "attitude":
                    d.Attitude = v.ToLowerInvariant();
                    if (d.Attitude != "" && d.Attitude != "desperate") throw new Mistake(x, "attitude is desperate, or left out for anybody");
                    return;
                case "once":
                    d.Once = v.ToLowerInvariant();
                    if (d.Once == "false") d.Once = "";
                    if (d.Once == "true") d.Once = "world";
                    if (d.Once != "" && d.Once != "world" && d.Once != "community") throw new Mistake(x, "once is world or community, not '" + v + "'");
                    return;
                default: throw new Mistake(x, "there is no property '" + n + "'");
            }
        }

        private static EvRoll Roll(XElement x)
        {
            Only(x, "name", "values", "setting");
            var r = new EvRoll { Name = Need(x, "name"), Setting = (string)x.Attribute("setting") ?? "" };
            foreach (string w in Words(Need(x, "values")))
            {
                int c = w.IndexOf(':');
                float f = c < 0 ? 1f : Number(x, w.Substring(c + 1));
                r.Values.Add(new KeyValuePair<string, float>(c < 0 ? w : w.Substring(0, c), Math.Max(0f, f)));
            }
            if (r.Values.Count == 0) throw new Mistake(x, "a roll needs values");
            if (r.Setting.Length > 0 && !string.Equals(r.Setting, "EventFakeChance", StringComparison.OrdinalIgnoreCase)) throw new Mistake(x, "the setting a roll can follow is EventFakeChance");
            return r;
        }

        private static EvPerson Person(XElement x)
        {
            Only(x, "name", "tier", "sex", "class", "display_name", "voice", "armor", "gun", "melee", "mood", "friendly");
            var p = new EvPerson
            {
                Name = Need(x, "name"), Sex = ((string)x.Attribute("sex") ?? "").ToLowerInvariant(), Class = (string)x.Attribute("class") ?? "",
                DisplayName = (string)x.Attribute("display_name") ?? "", Voice = (string)x.Attribute("voice") ?? "", Armor = (string)x.Attribute("armor") ?? "",
                Gun = (string)x.Attribute("gun") ?? "", Melee = (string)x.Attribute("melee") ?? ""
            };
            if (p.Sex != "" && p.Sex != "male" && p.Sex != "female" && p.Sex != "any") throw new Mistake(x, "sex is male, female or any");
            if (p.Sex == "any") p.Sex = "";
            if (x.Attribute("friendly") != null) p.Friendly = Bool(x, (string)x.Attribute("friendly"));
            if (x.Attribute("mood") != null) p.Mood = Mathf.Clamp(Whole(x, (string)x.Attribute("mood")), 0, 100);
            Tier(x, out p.TierLo, out p.TierHi);
            if (p.Class.Length > 0) ClassId(x, p.Class);
            foreach (string item in new[] { p.Gun, p.Melee }) if (item.Length > 0) Item(x, item);
            return p;
        }

        private static EvGroup Group(XElement x)
        {
            Only(x, "name", "kind", "count", "tier", "class", "friendly", "armor");
            var g = new EvGroup { Armor = (string)x.Attribute("armor") ?? "", Name = Need(x, "name"), Kind = ((string)x.Attribute("kind") ?? EvGroup.Raiders).ToLowerInvariant(), Classes = Words((string)x.Attribute("class")) };
            if (g.Kind != EvGroup.Raiders && g.Kind != EvGroup.Drifters && g.Kind != EvGroup.Zombies) throw new Mistake(x, "kind is raiders, drifters or zombies");
            if (x.Attribute("count") != null) Pair(x, (string)x.Attribute("count"), out g.Lo, out g.Hi);
            if (x.Attribute("friendly") != null) g.Friendly = Bool(x, (string)x.Attribute("friendly"));
            if (g.Lo < 1 || g.Hi < g.Lo || g.Hi > 12) throw new Mistake(x, "count is one number or from,to, 1 to 12");
            Tier(x, out g.TierLo, out g.TierHi);
            foreach (string c in g.Classes) ClassId(x, c);
            return g;
        }

        private static EvCrate Crate(XElement x)
        {
            Only(x, "name", "class", "loot");
            var c = new EvCrate { Name = Need(x, "name"), Loot = (string)x.Attribute("loot") ?? "" };
            if (x.Attribute("class") != null) c.Class = (string)x.Attribute("class");
            EntityClass of = EntityClass.list[ClassId(x, c.Class)];
            if (string.IsNullOrEmpty(of.Properties.GetString(EntityClass.PropLootList))) throw new Mistake(x, "nothing can be in a '" + c.Class + "': it has no LootList");
            if (c.Loot.Length > 0 && !typeof(EntityScCrate).IsAssignableFrom(of.classname)) throw new Mistake(x, "loot= works with a class that extends scEventCrate; '" + c.Class + "' has its own LootList");
            if (c.Loot.Length > 0 && LootContainer.GetLootContainer(c.Loot, false) == null) throw new Mistake(x, "there is no loot container '" + c.Loot + "'");
            return c;
        }

        private static EvNode Node(EvDef d, XElement x, Dictionary<string, EvChoice> responses)
        {
            Only(x, "id", "text", "if", "goto", "gesture", "repeat");
            var n = new EvNode
            {
                Id = Need(x, "id"), Texts = Words((string)x.Attribute("text")), Goto = (string)x.Attribute("goto") ?? "", Gesture = (string)x.Attribute("gesture") ?? "", Source = From(x)
            };
            if (n.Texts.Length == 0 && n.Goto.Length == 0) throw new Mistake(x, "a statement needs a text");
            if (x.Attribute("repeat") != null) n.Repeat = Bool(x, (string)x.Attribute("repeat"));
            If(x, n.When);
            foreach (XElement c in x.Elements())
            {
                switch (c.Name.LocalName)
                {
                    case "requirement": n.When.Needs.Add(Part<ScEventRequirement>(c, "ScEventRequirement")); break;
                    case "action": n.Actions.Add(Act(c)); break;
                    case "response": n.Choices.Add(Choice(c)); break;
                    case "response_entry":
                        EvChoice r;
                        string id = Need(c, "id");
                        if (!responses.TryGetValue(id, out r)) throw new Mistake(c, "there is no response '" + id + "'");
                        n.Choices.Add(r);
                        break;
                    default: throw new Mistake(c, "<" + c.Name.LocalName + "> is not known in a statement");
                }
            }
            return n;
        }

        private static EvChoice Choice(XElement x)
        {
            Only(x, "id", "text", "nextstatementid", "if", "repeat");
            var c = new EvChoice { Id = (string)x.Attribute("id") ?? "", Text = Need(x, "text"), Next = (string)x.Attribute("nextstatementid") ?? "" };
            if (x.Attribute("repeat") != null) c.Repeat = Bool(x, (string)x.Attribute("repeat"));
            If(x, c.When);
            foreach (XElement y in x.Elements())
            {
                switch (y.Name.LocalName)
                {
                    case "requirement": c.When.Needs.Add(Part<ScEventRequirement>(y, "ScEventRequirement")); break;
                    case "action": c.Actions.Add(Act(y)); break;
                    case "give":
                        Only(y, "item", "tags", "resource", "except", "count");
                        c.Give = new EvGive { Items = (string)y.Attribute("item") ?? "", Tags = (string)y.Attribute("tags") ?? "", Resource = (string)y.Attribute("resource") ?? "", Except = (string)y.Attribute("except") ?? "" };
                        if (y.Attribute("count") != null) c.Give.Count = Math.Max(1, Whole(y, (string)y.Attribute("count")));
                        if (c.Give.Items.Length + c.Give.Tags.Length + c.Give.Resource.Length == 0) throw new Mistake(y, "give needs an item, tags or a resource");
                        foreach (string i in Words(c.Give.Items)) Item(y, i);
                        Resource r;
                        if (c.Give.Resource.Length > 0 && !Enum.TryParse(c.Give.Resource, true, out r)) throw new Mistake(y, "there is no resource '" + c.Give.Resource + "'");
                        break;
                    default: throw new Mistake(y, "<" + y.Name.LocalName + "> is not known in a response");
                }
            }
            return c;
        }

        private static readonly string[] HookNames = { "placed", "arrived", "near", "talk", "closed", "away", "opened", "clock", "theft", "hit", "attack", "died", "won", "moved", "left" };

        private static EvHook Hook(XElement x)
        {
            Only(x, "event", "who", "range", "if", "repeat", "fight", "to", "hour", "after", "until");
            var h = new EvHook { On = Need(x, "event").ToLowerInvariant(), Who = (string)x.Attribute("who") ?? "", Source = From(x) };
            if (Array.IndexOf(HookNames, h.On) < 0) throw new Mistake(x, "on event= is one of " + string.Join(", ", HookNames) + ", not '" + h.On + "'");
            if (x.Attribute("range") != null) h.Range = Number(x, (string)x.Attribute("range"));
            if (x.Attribute("repeat") != null) h.Repeat = Bool(x, (string)x.Attribute("repeat"));
            if (x.Attribute("fight") != null) h.Fight = Bool(x, (string)x.Attribute("fight"));
            if (h.Fight && h.On != "near") Problem("warning", x, "fight= only does something in <on event=\"near\">");
            h.To = ((string)x.Attribute("to") ?? "").ToLowerInvariant();
            if (x.Attribute("hour") != null) h.Hour = Hour(x, "hour");
            if (x.Attribute("after") != null) h.After = Mathf.Max(0f, Number(x, (string)x.Attribute("after")));
            if (x.Attribute("until") != null) h.Until = Hour(x, "until");
            if (h.To.Length > 0 && h.On != "arrived") Problem("warning", x, "to= only does something in <on event=\"arrived\">");
            if (h.On == "clock" ? (h.Hour >= 0f) == (h.After >= 0f) : h.Hour >= 0f || h.After >= 0f || h.Until >= 0f) throw new Mistake(x, "<on event=\"clock\"> needs hour= or after=, one of them; no other hook has them, or until=");
            If(x, h.When);
            foreach (XElement y in x.Elements())
            {
                switch (y.Name.LocalName)
                {
                    case "requirement": h.When.Needs.Add(Part<ScEventRequirement>(y, "ScEventRequirement")); break;
                    case "action": h.Actions.Add(Act(y)); break;
                    default: throw new Mistake(y, "<" + y.Name.LocalName + "> is not known here: requirement or action");
                }
            }
            return h;
        }

        /// <summary>An hour of the day, 0 to 24.</summary>
        private static float Hour(XElement x, string attribute)
        {
            float h = Number(x, (string)x.Attribute(attribute));
            if (h < 0f || h > 24f) throw new Mistake(x, attribute + "= is an hour, 0 to 24");
            return h == 24f ? 0f : h;
        }

        private static EvLine Line(XElement x, string place)
        {
            if (place != null) Only(x, place, "text", "else"); else Only(x, "text", "home_has");
            return new EvLine { Place = place != null ? Need(x, place) : (string)x.Attribute("home_has") ?? "", Text = Need(x, "text"), Else = (string)x.Attribute("else") ?? "" };
        }

        private static ScEventAction Act(XElement x)
        {
            ScEventAction a = Part<ScEventAction>(x, "ScEventAction");
            float later;
            if (a.Get("delay").Length > 0 && !TryNumber(a.Get("delay"), out later)) throw new Mistake(x, "delay=\"" + a.Get("delay") + "\" is not a number");
            If(x, a.When);
            foreach (XElement y in x.Elements())
            {
                if (y.Name.LocalName != "requirement") throw new Mistake(y, "<" + y.Name.LocalName + "> is not known in an action");
                a.When.Needs.Add(Part<ScEventRequirement>(y, "ScEventRequirement"));
            }
            return a;
        }

        /// <summary>if="truth=fake,!helped": every term must hold.</summary>
        private static void If(XElement x, EvWhen w)
        {
            string s = (string)x.Attribute("if");
            if (string.IsNullOrEmpty(s)) return;
            foreach (string raw in Words(s))
            {
                string t = raw;
                var term = new EvTerm();
                int eq = t.IndexOf('=');
                if (eq > 0)
                {
                    term.Values = t.Substring(eq + 1).Split('|').Select(q => q.Trim()).ToArray();
                    t = t.Substring(0, eq);
                    if (t.EndsWith("!", StringComparison.Ordinal)) { term.Not = true; t = t.Substring(0, t.Length - 1); }
                }
                if (t.StartsWith("!", StringComparison.Ordinal)) { term.Not = !term.Not; t = t.Substring(1); }
                term.Name = t.Trim();
                if (term.Name.Length == 0) throw new Mistake(x, "if=\"" + s + "\" cannot be read");
                w.If.Add(term);
            }
        }

        // ------------------------------------------------------------------ actions and requirements by name ----

        /// <summary>class="GiveItem": SC's own ScEventActionGiveItem; class="Dance, MyMod": ScEventActionDance in that mod's DLL.</summary>
        private static T Part<T>(XElement x, string prefix) where T : ScEventPart
        {
            string cls = Need(x, "class");
            int c = cls.IndexOf(',');
            string name = (c < 0 ? cls : cls.Substring(0, c)).Trim(), dll = c < 0 ? null : cls.Substring(c + 1).Trim();
            Type t = Find(prefix + name, dll);
            if (t == null || !typeof(T).IsAssignableFrom(t) || t.IsAbstract)
                throw new Mistake(x, "there is no " + x.Name.LocalName + " '" + cls + "'" + (dll == null ? "; built in: " + string.Join(", ", BuiltIn(prefix)) : " (a public class " + prefix + name + " in " + dll + ".dll)"));
            if (typeof(T) == typeof(ScEventRequirement) && x.Attribute("if") != null) Problem("warning", x, "a requirement does not know if=: write it on what the requirement belongs to");
            var p = (T)Activator.CreateInstance(t);
            var a = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (XAttribute q in x.Attributes()) if (q.Name.LocalName != Stamp && q.Name.LocalName != "class" && q.Name.LocalName != "if") a[q.Name.LocalName] = q.Value;
            string bad = p.Take(a, From(x));
            if (bad != null) throw new Mistake(x, name + ": " + bad);
            return p;
        }

        private static Type Find(string type, string dll)
        {
            if (dll == null)
            {
                Type own = typeof(ScEventDefs).Assembly.GetTypes().FirstOrDefault(t => t.Name == type);
                if (own != null) return own;
            }
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (dll != null ? !string.Equals(a.GetName().Name, dll, StringComparison.OrdinalIgnoreCase) : !a.GetReferencedAssemblies().Any(r => r.Name == "SurvivorCommunity")) continue;
                Type[] types;
                try { types = a.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types; }
                foreach (Type t in types) if (t != null && t.Name == type) return t;
            }
            return null;
        }

        internal static List<string> BuiltIn(string prefix)
        {
            return typeof(ScEventDefs).Assembly.GetTypes().Where(t => !t.IsAbstract && t.Name.StartsWith(prefix, StringComparison.Ordinal) && typeof(ScEventPart).IsAssignableFrom(t))
                   .Select(t => t.Name.Substring(prefix.Length)).OrderBy(s => s, StringComparer.Ordinal).ToList();
        }

        /// <summary>The ones other mods bring, as they are written in the XML: "Dance, MyMod".</summary>
        internal static List<string> OfMods(string prefix)
        {
            var l = new List<string>();
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (!a.GetReferencedAssemblies().Any(r => r.Name == "SurvivorCommunity")) continue;
                Type[] types;
                try { types = a.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types; }
                foreach (Type t in types)
                    if (t != null && !t.IsAbstract && t.Name.StartsWith(prefix, StringComparison.Ordinal) && typeof(ScEventPart).IsAssignableFrom(t)) l.Add(t.Name.Substring(prefix.Length) + ", " + a.GetName().Name);
            }
            return l;
        }

        // ------------------------------------------------------------------ reading values ----

        internal static string[] Words(string s)
        {
            return string.IsNullOrEmpty(s) ? new string[0] : s.Split(Comma, StringSplitOptions.RemoveEmptyEntries).Select(q => q.Trim()).Where(q => q.Length > 0).ToArray();
        }

        private static string Need(XElement x, string attribute)
        {
            string v = (string)x.Attribute(attribute);
            if (string.IsNullOrEmpty(v)) throw new Mistake(x, "<" + x.Name.LocalName + "> needs " + attribute + "=");
            return v.Trim();
        }

        /// <summary>An attribute nobody reads is a typing mistake: a warning.</summary>
        private static void Only(XElement x, params string[] names)
        {
            foreach (XAttribute a in x.Attributes())
                if (a.Name.LocalName != Stamp && Array.IndexOf(names, a.Name.LocalName) < 0)
                    Problem("warning", x, "<" + x.Name.LocalName + "> does not know " + a.Name.LocalName + "= (it knows " + string.Join(", ", names) + ")");
        }

        private static float Number(XElement x, string s)
        {
            float f;
            if (!TryNumber(s, out f)) throw new Mistake(x, "'" + s + "' is not a number");
            return f;
        }

        internal static bool TryNumber(string s, out float f) { return float.TryParse((s ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out f); }

        private static int Whole(XElement x, string s) { return Mathf.RoundToInt(Number(x, s)); }

        private static bool Bool(XElement x, string s)
        {
            bool b;
            if (!bool.TryParse((s ?? "").Trim(), out b)) throw new Mistake(x, "'" + s + "' is not true or false");
            return b;
        }

        private static void Pair(XElement x, string s, out int lo, out int hi)
        {
            string[] w = Words(s);
            if (w.Length < 1 || w.Length > 2) throw new Mistake(x, "'" + s + "' is not one number or from,to");
            lo = Whole(x, w[0]);
            hi = w.Length > 1 ? Whole(x, w[1]) : lo;
        }

        private static void Tier(XElement x, out int lo, out int hi)
        {
            lo = hi = -1;
            string s = (string)x.Attribute("tier");
            if (string.IsNullOrEmpty(s) || s.Trim().Equals("gamestage", StringComparison.OrdinalIgnoreCase)) return;
            Pair(x, s, out lo, out hi);
            if (lo < 0 || hi > 2 || hi < lo) throw new Mistake(x, "tier is 0 to 2, from,to, or gamestage");
        }

        private static int ClassId(XElement x, string name)
        {
            int id = EntityClass.FromString(name);
            if (!ScCommunity.ClassExists(id)) throw new Mistake(x, "there is no entity class '" + name + "'");
            return id;
        }

        private static void Item(XElement x, string name)
        {
            if (ItemClass.GetItemClass(name, false) == null) throw new Mistake(x, "there is no item '" + name + "'");
        }

        /// <summary>Is this item one of SC's resources (as the stockpile and a guest's supplies favor count them)?</summary>
        internal static bool IsResource(ItemValue iv, Resource r) { return iv != null && iv.ItemClass != null && ScCategories.Is(iv.ItemClass, r); }
    }
}
#endif
