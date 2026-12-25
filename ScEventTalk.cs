#if SC_V34
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>One choice of an event's talk, as the talk's facts carry it.</summary>
    public sealed class ScEventRow
    {
        /// <summary>Its number in the statement (the server's), its words' key, may it be picked, does the talk close with it.</summary>
        public byte Id;
        public string Key = "";
        public bool Open = true, Ends;
        /// <summary>What it hands over (EvGive.Spec, "": nothing) and how many: the player's own machine looks into the bag.</summary>
        public string Give = "";
        public int Count;
        public string Why = "";
    }

    /// <summary>
    /// Round EV1: the talk with an event's people, and with a survivor who has a story to tell. One phase, one statement and five
    /// answers in Config/dialogs.xml serve them all; the words, and which answers there are, come from the server with the talk's
    /// facts (ScTalkFacts.Event...), so a joined player needs nothing of the event but its Localization. A pick is a request
    /// (event.pick) that names the change it was made on (EventSeq): an answer to words that are gone is refused, and what the
    /// player handed over with it comes back. While the server's word is on its way the line shows "...". The first who talks has
    /// the talk; somebody else who opens it meanwhile reads along. The host fills the same facts from its own records.
    /// </summary>
    internal static class ScEventTalk
    {
        internal const int MaxRows = 5;
        internal const string Op = "event.pick", Statement = "scEventSt", RowPrefix = "scEventRow", Token = "{event}", SawToken = "saw";
        /// <summary>ScTalkFacts.EventState: their talk; somebody else's, listened to; the ordinary talk goes on (EventGoto).</summary>
        internal const int StateNone = 0, StateTalk = 1, StateListen = 2, StateOn = 4;
        private const string HintGive = "give", HintGoto = "goto";
        /// <summary>The closing answer stays away this long after a pick (seconds): the second half of a double click would hit it.</summary>
        private const float LeaveAfter = 2f;

        // this machine's open talk
        private static int talkNpc = -1, filled, picked;
        private static float pickedAt;
        private static bool fresh;
        // the host's own facts of this frame
        private static ScTalkFacts own;
        private static int ownFrame = -1, ownNpc = -1;
        /// <summary>The server: where the ordinary talk goes on for a player, by body and player, for the facts sent next.</summary>
        private static readonly Dictionary<long, KeyValuePair<string, float>> goesOn = new Dictionary<long, KeyValuePair<string, float>>();

        internal static void Reset()
        {
            Closed();
            goesOn.Clear();
            own = null;
            ownFrame = -1;
        }

        /// <summary>The talk window closed (XUiC_ScDialogLine.OnClose).</summary>
        internal static void Closed()
        {
            talkNpc = -1;
            filled = picked = 0;
            fresh = false;
        }

        private static void With(EntityAlive npc)
        {
            if (npc == null || npc.entityId == talkNpc) return;
            Closed();
            talkNpc = npc.entityId;
        }

        // ------------------------------------------------------------------ the facts ----

        /// <summary>The server: an event's (or a story's) part of the talk's facts for this player.</summary>
        internal static void Fill(ScTalkFacts f, EntityPlayer p, EntityAlive npc)
        {
            if (f == null || p == null || npc == null) return;
            KeyValuePair<string, float> on;
            long key = ((long)npc.entityId << 32) ^ (uint)p.entityId;
            if (goesOn.TryGetValue(key, out on))
            {
                if (Time.unscaledTime - on.Value < 5f) { f.EventState = StateOn; f.EventGoto = on.Key; }
                else goesOn.Remove(key);
            }
            f.EventLines = ScEventStories.LinesOf(npc);
            EvRun run = ScEvents.TalkOf(npc, p);
            if (run == null || run.Talk == null || run.Talk.Node == null)
            {
                if (ScEvents.IsEventBody(npc)) { f.EventState = StateListen; f.EventLeave = true; }       // nothing to say: the closing answer all the same
                return;
            }
            EvTalk k = run.Talk;
            f.EventId = run.Id;
            f.EventSeq = k.Seq;
            f.EventLine = k.Text;
            f.EventTokens = Names(run, p);
            f.EventTokens.AddRange(k.Notes);
            f.EventVoice = VoiceOf(run, npc);
            bool mine = (k.By < 0 || k.By == p.entityId) && !ScEvents.Turned(npc) && ScEvents.Answers(run, p);
            if (f.EventState != StateOn) f.EventState = mine ? StateTalk : StateListen;
            var rows = new List<ScEventRow>();
            if (mine)
                using (ScEvents.Scope(run, p))
                {
                    var c = new ScEventContext(run, p, npc) { Asking = k.Seq };
                    for (int i = 0; i < k.Node.Choices.Count && rows.Count < MaxRows; i++)
                    {
                        EvChoice q = k.Node.Choices[i];
                        if (run.Picked.Contains(q) || !q.When.Holds(c)) continue;
                        string why;
                        bool open = q.When.Open(c, out why);
                        bool pays = Pays(run, q);
                        rows.Add(new ScEventRow { Id = (byte)i, Key = q.Text, Open = open, Ends = q.Ends, Give = pays ? q.Give.Spec : "", Count = pays ? q.Give.Count : 0, Why = why });
                    }
                }
            f.EventRows = rows;
            f.EventLeave = !rows.Any(r => r.Ends && r.Open);
        }

        /// <summary>Does this answer ask for its item now? Once it was handed over (and nothing says repeat) never again: a story broken off is not paid for twice.</summary>
        private static bool Pays(EvRun run, EvChoice q) { return q.Give != null && (q.Repeat || !run.Answered.Contains(q)); }

        /// <summary>
        /// Round EV2: the names a text may hold ({community}, {player}, {vehicle}) for this player: tokens of that name, filled in on their
        /// machine. The community is theirs if it has a home and a name, else the one the event came to; a vehicle's name is its class's key.
        /// </summary>
        private static List<ScEncToken> Names(EvRun run, EntityPlayer p)
        {
            int cid;
            CommunityState cs = ScPlayers.TryCommunityOf(p, out cid) ? ScCommunities.ById(cid) : null;
            if (cs == null || !cs.Community.HasHome || string.IsNullOrEmpty(cs.Community.Name)) cs = ScCommunities.ById(run.Cid) ?? cs;
            var l = new List<ScEncToken>
            {
                new ScEncToken { Token = ScEventDefs.NameCommunity, Text = cs != null ? cs.Community.Name ?? "" : "" },
                new ScEncToken { Token = ScEventDefs.NamePlayer, Text = p.EntityName ?? "" }
            };
            if (run.VehicleClass.Length > 0) l.Add(new ScEncToken { Token = ScEventDefs.NameVehicle, Key = run.VehicleClass });
            return l;
        }

        private static string WithNames(string s, ScTalkFacts f)
        {
            if (f == null || s.IndexOf('{') < 0) return s;
            foreach (ScEncToken t in f.EventTokens) if (t.Token.Length > 0 && t.Token[0] == '{') s = s.Replace(t.Token, t.Render());
            return s;
        }

        private static string VoiceOf(EvRun run, EntityAlive npc)
        {
            foreach (KeyValuePair<string, Band> kv in run.Bands)
            {
                EvPerson who = run.Def.Person(kv.Key);
                if (who != null && who.Voice.Length > 0 && ScBands.EventBodies(kv.Value).Any(e => e.entityId == npc.entityId)) return who.Voice;
            }
            return "";
        }

        /// <summary>The voice the event gives one of its people, on any machine ("": none).</summary>
        internal static string VoiceNameOf(EntityAlive npc)
        {
            if (npc == null) return "";
            if (ScCommunity.IsHost) { EvRun run = ScEvents.RunOf(npc); return run != null ? VoiceOf(run, npc) : ""; }
            ScTalkFacts f = ScTalkContext.Facts(npc.entityId);
            return f != null ? f.EventVoice : "";
        }

        /// <summary>This machine's facts of the talk with this NPC: the host's worked out once a frame, a client's as they came. Null: none.</summary>
        internal static ScTalkFacts Facts(EntityAlive npc, EntityPlayer player)
        {
            if (npc == null || player == null) return null;
            if (!ScCommunity.IsHost) return ScTalkContext.Facts(npc.entityId);
            if (own != null && ownNpc == npc.entityId && ownFrame == Time.frameCount) return own;
            own = new ScTalkFacts { Npc = npc.entityId };
            Fill(own, player, npc);
            ownNpc = npc.entityId;
            ownFrame = Time.frameCount;
            return own;
        }

        private static bool Waiting(ScTalkFacts f) { return picked > 0 && (f == null || f.EventSeq <= picked); }

        // ------------------------------------------------------------------ the rows and the line (any machine) ----

        /// <summary>The dialog's requirement ScEvent: "talk" their phase, by the body's mark; "show N", "open N" the N-th answer; "leave" the closing one.</summary>
        internal static bool Check(string v, EntityPlayer player, EntityNPC talkingTo)
        {
            EntityAlive npc = talkingTo != null ? (EntityAlive)talkingTo : ScFavours.CurrentNpc(player);
            if (npc == null || player == null || npc.IsDead()) return false;
            if (v == "talk") return npc.Buffs != null && npc.Buffs.GetCustomVar(ScEvents.EventCvar) > 0f && !ScXnpc.IsRaider(npc) && !ScTrust.IsHostileTo(npc, player);
            With(npc);
            ScTalkFacts f = Facts(npc, player);
            bool waiting = Waiting(f);
            if (v == "leave")
            {
                if (f == null || waiting) return Time.unscaledTime - pickedAt > LeaveAfter;
                return f.EventLeave || f.EventState == StateListen;
            }
            ScEventRow row = Row(f, v[v.Length - 1] - '0');
            if (row == null || waiting) return false;
            if (v.StartsWith("show", StringComparison.Ordinal)) return true;
            return row.Open && (row.Give.Length == 0 || Pick(player as EntityPlayerLocal, row) != null);
        }

        private static ScEventRow Row(ScTalkFacts f, int n) { return f != null && f.EventState == StateTalk && n >= 0 && n < f.EventRows.Count ? f.EventRows[n] : null; }

        /// <summary>The words of the N-th answer.</summary>
        internal static string RowText(EntityPlayer player, int n)
        {
            ScTalkFacts f = Facts(ScFavours.CurrentNpc(player), player);
            ScEventRow row = Row(f, n);
            if (row == null) return "";
            string s = WithNames(Localization.Get(row.Key), f);
            return row.Open || string.IsNullOrEmpty(row.Why) ? s : s + " (" + Localization.Get(row.Why) + ")";
        }

        /// <summary>Of what an answer hands over, the kind the player carries most of (at least as many as it asks); null: they have too few.</summary>
        private static ItemValue Pick(EntityPlayerLocal p, ScEventRow row)
        {
            if (p == null) return null;
            EvGive g = EvGive.Of(row.Give, row.Count);
            var have = new Dictionary<int, int>();
            ItemValue best = null;
            int most = 0;
            foreach (ItemStack[] slots in new[] { p.bag != null ? p.bag.ItemGrid.items : null, p.inventory != null ? p.inventory.ItemGrid.items : null })
            {
                if (slots == null) continue;
                foreach (ItemStack s in slots)
                {
                    if (s == null || s.IsEmpty() || !g.Fits(s.itemValue)) continue;
                    int n;
                    have.TryGetValue(s.itemValue.type, out n);
                    have[s.itemValue.type] = n += s.count;
                    if (n >= g.Count && n > most) { most = n; best = s.itemValue; }
                }
            }
            return best;
        }

        /// <summary>ScEncDialog.Fill for {event}: the line, what was added behind it, "..." until it is here. voiceKey: its clip.</summary>
        internal static string FillLine(EntityAlive npc, EntityPlayer player, out string voiceKey)
        {
            voiceKey = null;
            With(npc);
            fresh = false;
            ScTalkFacts f = Facts(npc, player);
            if (f == null || f.EventLine.Length == 0 || Waiting(f)) return Localization.Get("scEncReplyWait");
            filled = f.EventSeq;
            voiceKey = f.EventLine.IndexOf(' ') < 0 ? f.EventLine : null;
            string s = WithNames(Localization.Get(f.EventLine), f);
            foreach (ScEncToken t in f.EventTokens)
            {
                if (t.Token.Length > 0 && t.Token[0] == '{') continue;               // a name, filled in
                string add = t.Token == SawToken ? SawText(t, player) : t.Render();
                if (add.Length > 0) s += " " + add;
            }
            return s;
        }

        /// <summary>"(An infestation: Crack-a-Book, 420 m north.)", from where this player stands.</summary>
        private static string SawText(ScEncToken t, EntityPlayer player)
        {
            string[] p = t.Text.Split('|');
            int x, z;
            if (p.Length < 3 || !int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out x) || !int.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out z)) return "";
            return string.Format(Localization.Get(t.Key), p[0], ScEnclaves.Where(player.position, new Vector3(x, player.position.y, z)));
        }

        /// <summary>The line panel, every frame of a talk: true once when the same statement says something new.</summary>
        internal static bool TakeFresh(EntityAlive npc, string text)
        {
            if (npc == null || npc.entityId != talkNpc || string.IsNullOrEmpty(text) || text.IndexOf(Token, StringComparison.Ordinal) < 0) return false;
            if (fresh) { fresh = false; return true; }
            if (filled == 0 && picked == 0 && ScCommunity.IsHost) return false;
            ScTalkFacts f = Facts(npc, ScCommunity.LocalPlayer);
            return f != null && f.EventLine.Length > 0 && !Waiting(f) && f.EventSeq != filled;
        }

        /// <summary>A story's own words for one of SC's fixed statements with this survivor (their key), or null.</summary>
        internal static string LineFor(EntityAlive npc, string statement)
        {
            if (npc == null || string.IsNullOrEmpty(statement)) return null;
            if (ScCommunity.IsHost) return ScEventStories.LineFor(npc, statement);
            ScTalkFacts f = ScTalkContext.Facts(npc.entityId);
            string s;
            return f != null && f.EventLines != null && f.EventLines.TryGetValue(statement, out s) ? s : null;
        }

        // ------------------------------------------------------------------ picking (this machine) ----

        /// <summary>The N-th answer: what it hands over leaves the bag, the server is asked. Runs inside the dialog's own choice.</summary>
        internal static void PickRow(EntityPlayer player, EntityAlive npc, int n)
        {
            EntityPlayerLocal lp = player as EntityPlayerLocal;
            With(npc);
            ScTalkFacts f = Facts(npc, player);
            ScEventRow row = Row(f, n);
            string id = RowPrefix + n;
            LeadsTo(lp, id, Statement);
            if (lp == null || row == null || !row.Open || Waiting(f)) return;
            var taken = new List<ItemStack>();
            if (row.Give.Length > 0)
            {
                ItemValue what = Pick(lp, row);
                int got = what != null ? ScItemTx.TakeFromLocal(lp, iv => iv != null && iv.type == what.type, row.Count, taken) : 0;
                if (got < row.Count) { ScItemTx.GiveToLocal(lp, taken); return; }
            }
            string[] strs = ScItemTx.EncodeAll(taken);
            if (strs == null) { ScItemTx.GiveToLocal(lp, taken); return; }
            picked = f.EventSeq;
            pickedAt = Time.unscaledTime;
            fresh = true;
            if (row.Ends) LeadsTo(lp, id, null);
            int npcId = npc.entityId;
            ScActions.Request(Op, new[] { npcId, f.EventId, f.EventSeq, row.Id }, strs, r => Answer(lp, npcId, id, taken, r));
        }

        /// <summary>Where an answer leads, set while its action runs (Dialog.SelectResponse reads it after its actions; the response is shared by every talk).</summary>
        internal static void LeadsTo(EntityPlayerLocal lp, string response, string statement)
        {
            XUi xui = lp != null && lp.PlayerUI != null ? lp.PlayerUI.xui : null;
            XUiC_DialogWindowGroup g = xui != null && xui.Dialog != null ? xui.Dialog.DialogWindowGroup : null;
            DialogResponse r = g != null && g.CurrentDialog != null ? g.CurrentDialog.GetResponse(response) : null;
            if (r != null) r.NextStatementID = statement;
        }

        private static void Answer(EntityPlayerLocal lp, int npcId, string response, List<ItemStack> taken, ScActionReply r)
        {
            try
            {
                own = null;                                                     // the host: what it read this frame is over
                if (!r.Ok && taken.Count > 0) ScItemTx.GiveToLocal(lp, taken);
                string give = r.HintStr(HintGive, null), to = r.HintStr(HintGoto, null);
                if (!string.IsNullOrEmpty(give)) ScItemTx.GiveToLocal(lp, ScItemTx.HintToStacks(give));
                if (npcId != talkNpc) return;
                if (!r.Ok) { picked = 0; fresh = true; }
                if (!string.IsNullOrEmpty(to)) LeadsTo(lp, response, to == "start" ? FirstStatement(lp) : to);      // the host, still inside the choice; a client goes there with the facts
                ScTalkContext.RefreshRows(npcId);
            }
            catch (Exception e) { ScLog.Once("event-answer", e); }
        }

        private static string FirstStatement(EntityPlayerLocal lp)
        {
            XUi xui = lp != null && lp.PlayerUI != null ? lp.PlayerUI.xui : null;
            XUiC_DialogWindowGroup g = xui != null && xui.Dialog != null ? xui.Dialog.DialogWindowGroup : null;
            DialogStatement st = g != null && g.CurrentDialog != null ? g.CurrentDialog.GetFirstStatment(lp) : null;
            return st != null ? st.ID : null;
        }

        /// <summary>A client's facts say the ordinary talk goes on: the open dialog moves from the event's statement to SC's own.</summary>
        internal static void OnFacts(ScTalkFacts f)
        {
            if (f == null || f.EventState != StateOn || f.EventGoto.Length == 0) return;
            EntityPlayerLocal lp = ScCommunity.LocalPlayer;
            XUi xui = lp != null && lp.PlayerUI != null ? lp.PlayerUI.xui : null;
            if (xui == null || xui.Dialog == null || xui.Dialog.Respondent == null || xui.Dialog.Respondent.entityId != f.Npc) return;
            XUiC_DialogWindowGroup g = xui.Dialog.DialogWindowGroup;
            Dialog d = g != null ? g.CurrentDialog : null;
            if (d == null || d.CurrentStatement == null || d.CurrentStatement.ID != Statement) return;
            DialogStatement st = f.EventGoto == "start" ? d.GetFirstStatment(lp) : d.GetStatement(f.EventGoto);
            if (st != null) d.CurrentStatement = st;
        }

        /// <summary>
        /// "I could use someone like you in my community." asked of a survivor with a story: the row leads into the story first, once;
        /// else to SC's own answer. Any machine (the row's third action, after its own two).
        /// </summary>
        internal static void StoryRow(EntityPlayer player, EntityAlive npc)
        {
            ScTalkFacts f = Facts(npc, player);
            bool tells = f != null && f.EventId > 0 && f.EventState == StateTalk && !ScEvents.IsEventBody(npc);
            LeadsTo(player as EntityPlayerLocal, "scVisitJoinAsk", tells ? Statement : "scVisitAsk");
        }

        // ------------------------------------------------------------------ the server's answer ----

        [ScAction(Op, ScActionAccess.Anyone)]
        private static void OnPick(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            EntityAlive npc = ScActionsMembers.TalkNpc(sender, args.Int(0, -1)) ?? ScEvents.TalksTo(sender, args.Int(0, -1));
            EvRun run = npc != null && !npc.IsDead() && !ScEvents.Turned(npc) ? ScEvents.TalkOf(npc, sender) : null;
            if (run != null && !ScEvents.Answers(run, sender)) run = null;      // round EV3: a home's gate, and somebody else's home
            EvTalk k = run != null ? run.Talk : null;
            int n = args.Int(3, -1);
            EvChoice q = k != null && k.Node != null && n >= 0 && n < k.Node.Choices.Count ? k.Node.Choices[n] : null;
            if (q == null || run.Id != args.Int(1) || k.Seq != args.Int(2) || (k.By >= 0 && k.By != sender.entityId) || run.Picked.Contains(q)) { ScTalkContext.SendFactsAfter(sender, npc); reply.Fail("", ""); return; }
            List<ItemStack> given = ScItemTx.DecodeAll(args.Strs);
            using (ScEvents.Scope(run, sender))
            {
                var c = new ScEventContext(run, sender, npc) { Asking = k.Seq };
                string why;
                bool ok = q.When.Holds(c) && q.When.Open(c, out why);
                if (ok) ok = !Pays(run, q) ? given.Count == 0 : given.TrueForAll(s => q.Give.Fits(s.itemValue)) && given.Sum(s => s.count) == q.Give.Count;
                if (!ok) { ScTalkContext.SendFactsAfter(sender, npc); reply.Fail("", ""); return; }
                // from here on it is answered: what was handed over is kept, whatever goes wrong
                if (!run.Def.Story) k.By = sender.entityId;                 // whoever listened so far, the first one gone
                run.AnswerTo = sender;
                run.Answer.Clear();
                try
                {
                    run.Given.AddRange(given);
                    ScEvents.Pick(run, c, q);
                }
                catch (Exception e) { ScLog.Once("event-pick-" + run.Def.Name, e); }
                finally { run.AnswerTo = null; }
                if (run.Answer.Count > 0)
                {
                    string give = ScItemTx.StacksToHint(run.Answer);
                    if (give != null) reply.SetHint(HintGive, give);
                    else foreach (ItemStack s in run.Answer) GameManager.Instance.ItemDropServer(s, sender.GetDropPosition(), Vector3.zero, -1, 60f);
                    run.Answer.Clear();
                }
                if (k.Goto.Length > 0)
                {
                    reply.SetHint(HintGoto, k.Goto);
                    goesOn[((long)npc.entityId << 32) ^ (uint)sender.entityId] = new KeyValuePair<string, float>(k.Goto, Time.unscaledTime);
                    k.Goto = "";
                }
            }
            run.Changed = false;
            Renew(npc, sender);
            ScTalkContext.SendFactsAfter(sender, npc);                          // before the answer: the channel keeps their order
            reply.Done();
        }

        /// <summary>The server: everybody whose talk window with them is open sees the answers anew, each in their own community; but for one of them.</summary>
        internal static void Renew(EntityAlive npc, EntityPlayer but)
        {
            if (npc == null) return;
            own = null;
            if (!(but is EntityPlayerLocal)) ScTalkContext.RefreshRows(npc.entityId);
            foreach (EntityPlayer p in Listeners(npc))
                if (!ReferenceEquals(p, but)) using (ScRegistry.Use(p)) ScTalkContext.SendFactsAfter(p, npc);
        }

        /// <summary>The remote players whose talk window with this NPC is open.</summary>
        internal static List<EntityPlayer> Listeners(EntityAlive npc)
        {
            var l = new List<EntityPlayer>();
            IReadOnlyCollection<int> who;
            LockManager lm = LockManager.Instance;
            if (npc == null || lm == null || !lm.sharedLocks.TryGetByValue(new LockManager.LockEntry(npc, 0), out who) || who == null) return l;
            foreach (int id in who) { EntityPlayer p = ScPlayers.ByEntity(id); if (p != null && !(p is EntityPlayerLocal)) l.Add(p); }
            return l;
        }
    }

    internal static partial class ScEvents
    {
        /// <summary>The event's talk with this body, or the story they have for this player's community; null: neither. The server.</summary>
        internal static EvRun TalkOf(EntityAlive npc, EntityPlayer p) { return RunOf(npc) ?? ScEventStories.RunOf(npc, p); }

        /// <summary>Which of the event's people this is, by their name in it; null: none.</summary>
        private static string PartOf(EntityAlive npc)
        {
            BandPerson p = ScBands.PersonOf(npc);
            Band b = p != null ? ScBands.ById(p.BandId) : null;
            return b != null && b.IsEvent ? b.Part : null;
        }

        /// <summary>Turned on the players: no talk with them any more, and no answer of theirs counts.</summary>
        internal static bool Turned(EntityAlive npc)
        {
            BandPerson p = ScBands.PersonOf(npc);
            Band b = p != null ? ScBands.ById(p.BandId) : null;
            return b != null && b.IsEvent && b.Loose;
        }

        /// <summary>
        /// The event's person this player has the talk with, wherever they are by now - a zombie may have drawn them away in the middle
        /// of it, and the answer still counts. Null: they have none with that body.
        /// </summary>
        internal static EntityAlive TalksTo(EntityPlayer p, int npcId)
        {
            EntityAlive npc = p != null ? Body(npcId) : null;
            EvRun run = RunOf(npc);
            return run != null && run.Talk != null && run.Talk.Npc == npcId && run.Talk.By == p.entityId ? npc : null;
        }

        /// <summary>
        /// The server: a player's talk window with one of an event's people opened. The first who talks has the talk; it begins at
        /// "start", and the hooks talk fire. The next time it goes on where it stopped (the same words, nothing done or given twice), or
        /// at "again" when the event has such a statement and there is something left to say.
        /// </summary>
        internal static void OnTalkOpened(EntityPlayer p, EntityAlive npc)
        {
            EvRun run = RunOf(npc);
            if (run == null || p == null || run.Def.Nodes.Count == 0 || Turned(npc) || !Answers(run, p)) return;
            using (Scope(run, p))
            {
                EvTalk k = run.Talk;
                if (k != null && k.By >= 0 && k.By != p.entityId && ScMilIntro.InTalk(npc)) return;
                bool first = k == null;
                if (first) run.Talk = k = new EvTalk();
                k.Npc = npc.entityId;
                k.By = p.entityId;
                k.At = npc.position;
                run.Touched = true;
                ScBands.EventStay(npc, p);
                var c = new ScEventContext(run, p, npc) { Asking = k.Seq };
                Fire(run, "talk", p, npc, PartOf(npc));
                if (first) { Enter(run, c, run.TalkFrom.Length > 0 ? run.TalkFrom : "start"); run.TalkFrom = ""; }
                else if (!k.Over && run.Def.Node("again", c) != null) Enter(run, c, "again");
                run.Changed = true;                                         // whoever reads along sees who talks now
            }
        }

        /// <summary>The server: that window closed (every way there is: a last answer, Esc, a player gone). The hooks closed.</summary>
        internal static void OnTalkClosed(int playerId, int npcId)
        {
            EvRun run = RunOf(Body(npcId));
            if (run == null || run.Talk == null || run.Talk.By != playerId || run.Talk.Npc != npcId) return;
            run.Talk.By = -1;
            EntityPlayer p = ScPlayers.ByEntity(playerId);
            using (Scope(run, p)) Fire(run, "closed", p, Body(npcId), PartOf(Body(npcId)));
            run.Changed = false;
            ScEventTalk.Renew(Body(npcId), p);                             // whoever read along may answer now
        }

        /// <summary>A statement is said: the first of that name whose conditions hold, one of its texts, its actions.</summary>
        internal static void Enter(EvRun run, ScEventContext c, string id)
        {
            EvTalk k = run.Talk;
            EvNode n = run.Def.Node(id, c);
            if (n == null)
            {
                ScLog.Warn("event '" + run.Def.Name + "': no statement '" + id + "' fits now (" + string.Join(", ", run.Rolls.Select(q => q.Key + "=" + q.Value)) + "; flags " + string.Join(", ", run.Flags) + ") - the talk ends");
                k.Node = null;
                k.Notes.Clear();
                k.Over = true;
                k.Seq++;
                return;
            }
            k.Node = n;
            k.Notes.Clear();
            k.Text = n.Texts.Length > 0 ? n.Texts[c.World.GetGameRandom().RandomRange(0, n.Texts.Length)] : "";
            k.Over = n.Choices.Count == 0;
            if (n.Goto.Length > 0) k.Goto = n.Goto;
            if (run.Said.Add(n) || n.Repeat) Do(run, n.Actions, c);          // said again, nothing is given or paid again
            if (n.Gesture.Length > 0) Gesture(c.Npc, ScEventDefs.Words(n.Gesture));
            k.Seq++;
            ScLog.Verbose("event " + run.Id + ": " + (c.Npc != null ? c.Npc.EntityName : "?") + " says " + n.Id + " (" + k.Text + ")");
        }

        /// <summary>The server: an answer was picked (ScEventTalk.OnPick checked it).</summary>
        internal static void Pick(EvRun run, ScEventContext c, EvChoice q)
        {
            if (q.Next.Length == 0 && !q.Repeat && (q.Give != null || q.Actions.Count > 0)) run.Picked.Add(q);       // an answer that does something and ends the talk: once
            if (run.Answered.Add(q) || q.Repeat) Do(run, q.Actions, c);
            if (run.Talk.Goto.Length > 0) { run.Talk.Seq++; ScEventStories.NoteTold(run); return; }      // an action handed the talk over
            if (q.Next.Length > 0) Enter(run, c, q.Next);
            else run.Talk.Seq++;
            if (run.Talk.Goto.Length > 0) ScEventStories.NoteTold(run);
        }
    }
}

/// <summary>Round EV1: ScEventTalk.Check's word (value): the phase of an event's people, its answers and the closing one. Any machine.</summary>
public class DialogRequirementScEvent : BaseDialogRequirement
{
    public override bool CheckRequirement(EntityPlayer player, EntityNPC talkingTo)
    {
        try { return SurvivorCommunity.ScEventTalk.Check((Value ?? "").Trim(), player, talkingTo); }
        catch (Exception e) { SurvivorCommunity.ScLog.Once("req-event", e); return false; }
    }

    /// <summary>A grayed answer keeps its own words.</summary>
    public override string GetRequiredDescription(EntityPlayer player)
    {
        try { string v = (Value ?? "").Trim(); return v.Length > 5 ? SurvivorCommunity.ScEventTalk.RowText(player, v[v.Length - 1] - '0') : ""; }
        catch (Exception e) { SurvivorCommunity.ScLog.Once("req-event-text", e); return ""; }
    }
}

/// <summary>Round EV1: the N-th answer of an event's talk is picked (value).</summary>
public class DialogActionScEventPick : BaseDialogAction
{
    public override void PerformAction(EntityPlayer player)
    {
        try
        {
            EntityAlive npc = SurvivorCommunity.ScFavours.CurrentNpc(player);
            string v = (Value ?? "").Trim();
            if (npc != null && v.Length == 1) SurvivorCommunity.ScEventTalk.PickRow(player, npc, v[0] - '0');
        }
        catch (Exception e) { SurvivorCommunity.ScLog.Once("act-event-pick", e); }
    }
}

/// <summary>Round EV1: the join row's third action - a survivor with a story tells it first (ScEventTalk.StoryRow).</summary>
public class DialogActionScEventStory : BaseDialogAction
{
    public override void PerformAction(EntityPlayer player)
    {
        try { SurvivorCommunity.ScEventTalk.StoryRow(player, SurvivorCommunity.ScFavours.CurrentNpc(player)); }
        catch (Exception e) { SurvivorCommunity.ScLog.Once("act-event-story", e); }
    }
}
#endif
