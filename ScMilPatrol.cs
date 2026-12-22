#if SC_V34
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL6 (2026-12-22, the user's decisions): talking to a GRANITE patrol (ScBandsPatrol) - any of its soldiers, at peace with
    /// the player's community; the patrol halts while anybody talks to one of them. They answer in their recorded words
    /// (sol.patrolgreet as the talk opens, sol.pt.* for the answers, sol.patrolbye as it closes: ScGoodbyes). Four things to ask:
    ///  - "Got any work for us?": the community's contract board, one offer at a time (the High Priority one first, then the slots in
    ///    order; "Anything else?" the next). Taking one is ScMilContracts.Act with the radio's own limits and no radio needed.
    ///  - "What have you seen?": the nearest infestation, raider band or enclave within MilitaryPatrolSeenRange meters of them that
    ///    the community does not know goes on its map, once a patrol for each community; nothing to tell, or asked again: the road is
    ///    clear.
    ///  - "Can you spare some ammo / first aid?": from level MilitaryLevelPatrolSupplies (Trusted): MilitaryPatrolSuppliesAmmo rounds
    ///    for the gun the player holds, or MilitaryPatrolSuppliesBandages first aid bandages, one of the two, once a patrol for each
    ///    community.
    ///  - "Walk with us.": from level MilitaryLevelPatrolWalk (Honored): the patrol follows the player MilitaryPatrolWalkHours game
    ///    hours (ScBands.StartWalk), one walk every MilitaryClockPatrolWalk game days for a community (the clock "ptw", milclock=).
    ///    "Head back." ends it early.
    /// With the channel closed (a freeze) they give no contract, no supplies and no walk. A choice the community's level does not
    /// open is not offered. The server owns every answer: a request (ScActions) answered with a line's key and its facts, which each
    /// machine puts in its own language; the dialog's rows read the talk's facts on a client (ScTalkFacts.Patrol...).
    /// </summary>
    public static class ScMilPatrol
    {
        /// <summary>The walk's clock (ScMilState.Clocks, milclock=ptw:).</summary>
        internal const string WalkClock = "ptw";
        internal const string OpTake = "mil.pt.contract", OpSeen = "mil.pt.seen", OpSupply = "mil.pt.supply", OpWalk = "mil.pt.walk", OpBack = "mil.pt.back";
        /// <summary>Their lines' families (Tools/voice_lines.py SOLDIER, who PT).</summary>
        internal const string Greet = "sol.patrolgreet", Bye = "sol.patrolbye", Offer = "sol.pt.contract", NoOffer = "sol.pt.nocontract", Seen = "sol.pt.seen",
                              Clear = "sol.pt.clear", Supply = "sol.pt.supply", NoSupply = "sol.pt.nosupply", Walk = "sol.pt.walk", NoWalk = "sol.pt.nowalk", WalkEnd = "sol.pt.walkend";
        /// <summary>ScTalkFacts.Patrol: not a patrol at peace; at peace; walking with this player; walking with another.</summary>
        internal const int StateNone = 0, StatePeace = 1, StateWithYou = 2, StateWithOther = 3;
        /// <summary>OpSupply's second argument.</summary>
        internal const int SupplyAmmo = 1, SupplyAid = 2;
        /// <summary>An answer's hints: the line's family, what was seen (SeenInfest...) with its name and place, the hours to wait, stacks for the player.</summary>
        private const string HintLine = "pl", HintWhat = "pw", HintName = "pn", HintX = "px", HintZ = "pz", HintHours = "ph", HintGive = "give";
        private const int SeenInfest = 1, SeenRaiders = 2, SeenEnclave = 3;

        private static readonly System.Random rnd = new System.Random();
        private static readonly Dictionary<string, string> lastSaid = new Dictionary<string, string>(StringComparer.Ordinal);
        // this machine's open talk: the answer shown, the offer shown (its place on the list; its contract, 0: none)
        private static int talkNpc = -1, offerAt, offerId;
        private static bool pending, fresh;
        private static string replyKey, replyFacts = "";
        private static int asked, seenMarked, given, walked, taken;

        /// <summary>Every machine, per world.</summary>
        public static void Reset()
        {
            Closed();
            asked = seenMarked = given = walked = taken = 0;
        }

        /// <summary>The talk window closed (XUiC_ScDialogLine.OnClose): the next talk starts afresh.</summary>
        internal static void Closed()
        {
            talkNpc = -1;
            offerAt = offerId = 0;
            pending = fresh = false;
            replyKey = null;
            replyFacts = "";
        }

        private static string L(string key) { return Localization.Get(key); }

        // ------------------------------------------------------------------ the facts and the rows ----

        /// <summary>The facts of a patrol's soldier for this player (the server: ScBands.TalkFacts; the host's own rows ask it directly).</summary>
        internal static void TalkFacts(Band b, EntityPlayer player, ScTalkFacts f)
        {
            if (b == null || f == null || player == null || b.Trust < 0) return;
            f.Patrol = !b.Walking ? StatePeace : ScBands.WalksWith(b, player) ? StateWithYou : StateWithOther;
            CommunityState cs = ScRegistry.Current;
            bool open = cs != null && !cs.Personal && ScConfig.Military && ScMilIntro.Contacted(cs) && ScMilitary.FrozenHours() <= 0;
            int level = open ? ScMilitary.Level() : 0;
            f.PatrolSupplies = open && level >= ScConfig.MilitaryLevelPatrolSupplies;
            f.PatrolWalk = open && level >= ScConfig.MilitaryLevelPatrolWalk;
            f.PatrolWork = ScMilContracts.WhyNotHere() == null;
        }

        /// <summary>The facts for the rows of the talk with this NPC: the host's worked out now, a client's as the server sent them; null: not a patrol's soldier.</summary>
        private static ScTalkFacts Facts(EntityPlayer player, EntityNPC talkingTo)
        {
            if (!ScCommunity.IsHost) return ScTalkContext.FactsFor(player, talkingTo);
            EntityAlive npc = talkingTo != null ? (EntityAlive)talkingTo : ScFavours.CurrentNpc(player);
            Band b;
            BandPerson p;
            if (!ScMilitary.IsPatrolBody(npc) || !ScBands.Talking(npc, out b, out p) || !b.IsPatrol) return null;
            var f = new ScTalkFacts { Npc = npc.entityId };
            using (ScRegistry.Use(player)) TalkFacts(b, player, f);
            return f;
        }

        /// <summary>
        /// The dialog's requirement (ScPatrol): "peace" - one of a patrol at peace with the player (their phase; a client knows it from
        /// the body's synced marks, before the server's facts come); "free" - not walking with anybody; "withyou"; "ammo", "aid" - they
        /// may be asked for supplies (ammo: a gun in hand that takes rounds); "walk" - and may walk with the player; "offer" / "next" -
        /// there is a contract to take / more than one.
        /// </summary>
        internal static bool Check(string v, EntityPlayer player, EntityNPC talkingTo)
        {
            EntityAlive npc = talkingTo != null ? (EntityAlive)talkingTo : ScFavours.CurrentNpc(player);
            if (npc == null || player == null || npc.IsDead() || !ScMilitary.IsPatrolBody(npc) || ScTrust.IsHostileTo(npc, player)) return false;
            if (v == "peace" && !ScCommunity.IsHost) return true;
            if (npc.entityId != talkNpc) { Closed(); talkNpc = npc.entityId; }
            ScTalkFacts f = Facts(player, talkingTo);
            if (f == null || f.Patrol == StateNone) return false;
            switch (v)
            {
                case "peace": return true;
                case "free": return f.Patrol == StatePeace;
                case "withyou": return f.Patrol == StateWithYou;
                case "ammo": return f.PatrolSupplies && ScConfig.MilitaryPatrolSuppliesAmmo > 0 && AmmoForHeld(player) != null;
                case "aid": return f.PatrolSupplies && ScConfig.MilitaryPatrolSuppliesBandages > 0;
                case "walk": return f.PatrolWalk && f.Patrol == StatePeace;
                case "offer": case "next":
                    using (ScCommunity.IsHost ? ScRegistry.Use(player) : default(ScScope)) return Offers().Count > (v == "next" ? 1 : 0);
                default: return false;
            }
        }

        // ------------------------------------------------------------------ the contracts (each machine's copy of the board) ----

        /// <summary>
        /// The community's offers still to take, the High Priority one first, then by slot; none while GRANITE gives none here (the
        /// server's word on a client too: ScTalkFacts.PatrolWork - what it depends on is not all in the client's copy).
        /// </summary>
        private static List<MilContract> Offers()
        {
            var o = new List<MilContract>();
            if (!ScRegistry.Ready) return o;
            if (!ScCommunity.IsHost)
            {
                ScTalkFacts f = ScTalkContext.Facts(talkNpc);
                if (f == null || !f.PatrolWork) return o;
            }
            else if (ScMilContracts.WhyNotHere() != null) return o;
            foreach (MilContract k in ScMilContracts.Board()) if (k.State == MilContract.Offered) o.Add(k);
            o.Sort((a, b) => a.Hp != b.Hp ? (a.Hp ? -1 : 1) : a.Slot.CompareTo(b.Slot));
            return o;
        }

        /// <summary>The offer to show now (offerAt's place on the list as it stands), or null.</summary>
        private static MilContract OfferNow()
        {
            List<MilContract> o = Offers();
            return o.Count == 0 ? null : o[((offerAt % o.Count) + o.Count) % o.Count];
        }

        /// <summary>"Kill 27 zombies. (High Priority) +23 reputation, +20 Influence."</summary>
        private static string OfferText(MilContract k)
        {
            return string.Format(L(k.Hp ? "scPatrolOfferHigh" : "scPatrolOffer"), ScMilContracts.WhatText(k), k.Rep, ScConfig.MilitaryContractInfluence);
        }

        // ------------------------------------------------------------------ the line ----

        /// <summary>
        /// ScEncDialog.Fill for a patrol's soldier: {ptgreet} a greeting, {ptback} "Need something? Make it quick.", {ptwork} the offer
        /// shown (or that there is none), {ptreply} the answer to the last thing asked ("..." until it comes). voiceKey: the line's clip.
        /// </summary>
        internal static string Fill(string text, EntityAlive npc, out string voiceKey)
        {
            voiceKey = null;
            EntityPlayer lp = ScCommunity.LocalPlayer;
            if (npc != null && npc.entityId != talkNpc) { Closed(); talkNpc = npc.entityId; }
            using (ScCommunity.IsHost && lp != null ? ScRegistry.Use(lp) : default(ScScope)) return FillIn(text, out voiceKey);
        }

        private static string FillIn(string text, out string voiceKey)
        {
            voiceKey = null;
            if (text.IndexOf("{ptgreet}", StringComparison.Ordinal) >= 0) return text.Replace("{ptgreet}", Line(Greet, out voiceKey));
            if (text.IndexOf("{ptback}", StringComparison.Ordinal) >= 0)
            {
                voiceKey = AgainKey();
                return text.Replace("{ptback}", voiceKey != null ? ScBarks.WordsOf(voiceKey) : "");
            }
            if (text.IndexOf("{ptwork}", StringComparison.Ordinal) >= 0)
            {
                MilContract k = OfferNow();
                offerId = k != null ? k.Id : 0;
                string say = Line(k != null ? Offer : NoOffer, out voiceKey);
                return text.Replace("{ptwork}", (say + " " + (k != null ? OfferText(k) : "")).Trim());
            }
            if (text.IndexOf("{ptreply}", StringComparison.Ordinal) >= 0)
            {
                if (pending || replyKey == null) return text.Replace("{ptreply}", L("scEncReplyWait"));
                voiceKey = replyKey;
                return text.Replace("{ptreply}", (ScBarks.WordsOf(replyKey) + " " + replyFacts).Trim());
            }
            return text;
        }

        /// <summary>"Need something? Make it quick.": the last of the greetings, what they say when the choices come up again.</summary>
        private static string AgainKey()
        {
            List<string> g = ScBarks.KeysOf(Greet);
            return g.Count > 0 ? g[g.Count - 1] : null;
        }

        /// <summary>One of a family's lines at random, never the one said last when there is another (a voice does not repeat a clip at once): its words here, and its key.</summary>
        private static string Line(string family, out string key)
        {
            List<string> keys = ScBarks.KeysOf(family);
            key = keys.Count > 0 ? keys[rnd.Next(keys.Count)] : null;
            string last;
            if (keys.Count > 1 && lastSaid.TryGetValue(family, out last) && last == key) key = keys[(keys.IndexOf(key) + 1) % keys.Count];
            if (key != null) lastSaid[family] = key;
            return key != null ? ScBarks.WordsOf(key) ?? "" : "";
        }

        /// <summary>
        /// XUiC_ScDialogLine, every frame of a talk: true once when the statement shown says something new under the same statement (an
        /// answer asked for or come, the next offer) - the panel then fills and voices it again.
        /// </summary>
        internal static bool TakeFresh(EntityAlive npc, string text)
        {
            if (!fresh || npc == null || npc.entityId != talkNpc) return false;
            if (string.IsNullOrEmpty(text) || (text.IndexOf("{ptreply}", StringComparison.Ordinal) < 0 && text.IndexOf("{ptwork}", StringComparison.Ordinal) < 0)) return false;
            fresh = false;
            return true;
        }

        /// <summary>One of a patrol's soldiers says a line out of a talk (the walk's end), heard by whoever is near.</summary>
        internal static void Say(EntityAlive soldier, string family, EntityPlayer to)
        {
            try { ScBarks.Say(soldier, family, "GRANITE patrol (round MIL6)", true, false, to); }
            catch (Exception e) { ScLog.Once("patrol-say", e); }
        }

        // ------------------------------------------------------------------ asking (this machine) ----

        /// <summary>"Got any work for us?" (from the top) and "Anything else?" (the next offer).</summary>
        internal static void Work(EntityAlive npc, bool next)
        {
            if (npc == null) return;
            if (npc.entityId != talkNpc) { Closed(); talkNpc = npc.entityId; }
            if (!next) offerAt = 0;
            else
            {
                EntityPlayer lp = ScCommunity.LocalPlayer;
                List<MilContract> o;
                using (ScCommunity.IsHost && lp != null ? ScRegistry.Use(lp) : default(ScScope)) o = Offers();
                int at = o.FindIndex(k => k.Id == offerId);
                if (at >= 0) offerAt = at + 1;                     // the shown one is gone: the next has its place already
                else if (offerId == 0 && !ScConfig.DialogLine && !ScConfig.VoiceLines) offerAt++;     // no line is ever filled: just the next
            }
            fresh = next;
        }

        /// <summary>
        /// "We'll take it.": the contract the line named (offerId), taken by this player; its answer is a tell (the talk closes). False:
        /// it is no longer to take (another player took it, its day is over) - never another in its place: the line is filled again
        /// with what there is now, and the talk stays open (DialogActionScPatrol).
        /// </summary>
        internal static bool Take(EntityPlayer player, EntityAlive npc)
        {
            MilContract k;
            using (ScCommunity.IsHost ? ScRegistry.Use(player) : default(ScScope))
                k = npc.entityId != talkNpc ? null : offerId != 0 ? Offers().Find(x => x.Id == offerId)
                    : ScConfig.DialogLine || ScConfig.VoiceLines ? null : OfferNow();       // both off: no line is ever filled, so none was named (the recheck)
            if (k == null) { fresh = true; return false; }
            ScActions.Request(OpTake, r => ScTalkContext.Tell(player, r, false), npc.entityId, k.Slot, k.Id);
            return true;
        }

        /// <summary>
        /// Where "We'll take it." leads, set while its action runs: Dialog.SelectResponse reads the answer's next statement after its
        /// actions. None (dialogs.xml: the talk closes), or back to the contracts. The answer is looked up in the open dialog: the
        /// game gives an action read from the XML no Owner.
        /// </summary>
        internal static void TakeLeadsBack(EntityPlayer player, bool back)
        {
            EntityPlayerLocal lp = player as EntityPlayerLocal;
            XUi xui = lp != null && lp.PlayerUI != null ? lp.PlayerUI.xui : null;
            XUiC_DialogWindowGroup g = xui != null && xui.Dialog != null ? xui.Dialog.DialogWindowGroup : null;
            DialogResponse r = g != null && g.CurrentDialog != null ? g.CurrentDialog.GetResponse("scPatrolTake") : null;
            if (r != null) r.NextStatementID = back ? "scPatrolWorkSt" : null;
            else if (back) ScLog.Once("patrol-take-back", "the talk's answer scPatrolTake was not found - it closes instead of going back to the contracts");
        }

        /// <summary>One of the other questions: the answer's line under the reply statement, "..." until it comes.</summary>
        internal static void Ask(EntityPlayer player, EntityAlive npc, string op, int arg)
        {
            EntityPlayerLocal lp = player as EntityPlayerLocal;
            if (lp == null || npc == null) return;
            int id = npc.entityId;
            if (id != talkNpc) { Closed(); talkNpc = id; }
            pending = fresh = true;
            replyKey = null;
            replyFacts = "";
            asked++;
            ScActions.Request(op, r => Answer(lp, id, r), id, arg);
        }

        private static void Answer(EntityPlayerLocal lp, int npcId, ScActionReply r)
        {
            try
            {
                string give = r.HintStr(HintGive, null);
                if (!string.IsNullOrEmpty(give)) ScItemTx.GiveToLocal(lp, ScItemTx.HintToStacks(give));
                string family = r.HintStr(HintLine, null);
                if (family == null) ScTalkContext.Tell(lp, r, false);
                if (npcId != talkNpc) return;                                // the talk closed meanwhile
                pending = false;
                fresh = true;
                if (family != null) Line(family, out replyKey);
                else replyKey = AgainKey();                                  // refused with a tell (no gun in hand, the patrol gone): "Need something? Make it quick."
                replyFacts = family != null ? FactsOf(lp, r) : "";
            }
            catch (Exception e) { ScLog.Once("patrol-answer", e); }
        }

        /// <summary>What an answer tells beside its line, in this machine's language: "(An infestation: Crack-a-Book, 420 m north.)", the hours to wait.</summary>
        private static string FactsOf(EntityPlayerLocal lp, ScActionReply r)
        {
            int what = r.HintInt(HintWhat, 0), hours = r.HintInt(HintHours, 0);
            if (what > 0)
            {
                string where = ScEnclaves.Where(lp.position, new Vector3(r.HintInt(HintX), lp.position.y, r.HintInt(HintZ)));
                string key = what == SeenInfest ? "scPatrolSawInfest" : what == SeenRaiders ? "scPatrolSawRaiders" : "scPatrolSawEnclave";
                return string.Format(L(key), ScActionsRadio.Unesc(r.HintStr(HintName)), where);
            }
            return hours > 0 ? string.Format(L("scPatrolWalkWait"), hours) : "";
        }

        // ------------------------------------------------------------------ answering (the server) ----

        /// <summary>The patrol behind this NPC, at peace with the sender (in their community's scope) and in their talking reach; null: none.</summary>
        private static Band Patrol(EntityPlayer sender, ScActionArgs args, out EntityAlive npc)
        {
            npc = ScActionsMembers.TalkNpc(sender, args.Int(0, -1));
            Band b;
            BandPerson p;
            if (npc == null || npc.IsDead() || !ScBands.Talking(npc, out b, out p) || !b.IsPatrol || b.Trust < 0) return null;
            return b;
        }

        private static ScTalkFacts FactsFor(Band b, EntityPlayer sender)
        {
            var f = new ScTalkFacts();
            TalkFacts(b, sender, f);
            return f;
        }

        [ScAction(OpTake)]
        private static void OnTake(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            EntityAlive npc;
            Band b = Patrol(sender, args, out npc);
            if (b == null) { reply.Fail(""); return; }
            ScMilContracts.Act(sender, args.Int(1, 0), ScMilContracts.ActAccept, args.Int(2, 0), ScRegistry.CurrentId, reply, true);
            if (reply.Ok) taken++;
        }

        [ScAction(OpSeen)]
        private static void OnSeen(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            EntityAlive npc;
            Band b = Patrol(sender, args, out npc);
            if (b == null) { reply.Fail(""); return; }
            BandRel r = b.Rels.Get(ScRegistry.CurrentId);
            string name = null;
            Vector3 at = Vector3.zero;
            int what = r.Asked ? 0 : ScBands.TellSeen(b, npc.position, sender, out name, out at);
            bool first = !r.Asked;
            r.Asked = true;
            if (what > 0)
            {
                seenMarked++;
                reply.SetHint(HintWhat, what);
                reply.SetHint(HintName, ScActionsRadio.Esc(name ?? ""));
                reply.SetHint(HintX, Mathf.RoundToInt(at.x));
                reply.SetHint(HintZ, Mathf.RoundToInt(at.z));
            }
            reply.SetHint(HintLine, what > 0 ? Seen : Clear);
            ScRegistry.SaveAtomic();
            ScTalkContext.SendFactsAfter(sender, npc);
            ScLog.Out("patrol " + b.Id + ": " + sender.PlayerDisplayName + " asked what they've seen - " + (what > 0 ? "marked: " + name + " at " + World.worldToBlockPos(at)
                      : first ? "nothing unknown within " + ScConfig.MilitaryPatrolSeenRange + " m" : "asked before") + " (round MIL6)");
            reply.Done();
        }

        /// <summary>ScBands.TellSeen's kinds, for the hint.</summary>
        internal static int KindInfest { get { return SeenInfest; } }
        internal static int KindRaiders { get { return SeenRaiders; } }
        internal static int KindEnclave { get { return SeenEnclave; } }

        [ScAction(OpSupply)]
        private static void OnSupply(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            EntityAlive npc;
            Band b = Patrol(sender, args, out npc);
            if (b == null || !FactsFor(b, sender).PatrolSupplies) { ScTalkContext.SendFactsAfter(sender, npc); reply.Fail(""); return; }
            BandRel r = b.Rels.Get(ScRegistry.CurrentId);
            if (r.Spared) { reply.SetHint(HintLine, NoSupply); reply.Done(); return; }
            bool ammo = args.Int(1, 0) == SupplyAmmo;
            ItemValue what = ammo ? AmmoForHeld(sender) : ScMilSoldier.Bandage();
            int n = ammo ? ScConfig.MilitaryPatrolSuppliesAmmo : ScConfig.MilitaryPatrolSuppliesBandages;
            if (what == null || n <= 0) { reply.Fail(ammo ? "scPatrolNoGun" : ""); return; }
            r.Spared = true;
            ScRegistry.SaveAtomic();
            var give = new List<ItemStack> { new ItemStack(what, n) };
            string hint = ScItemTx.StacksToHint(give);
            if (hint != null) reply.SetHint(HintGive, hint);
            else foreach (ItemStack s in give) GameManager.Instance.ItemDropServer(s, sender.GetDropPosition(), Vector3.zero, -1, 60f);
            given++;
            reply.SetHint(HintLine, Supply);
            ScTalkContext.SendFactsAfter(sender, npc);
            ScLog.Out("patrol " + b.Id + " gave " + sender.PlayerDisplayName + " (" + ScRegistry.Current.Label + ") " + n + " " + (what.ItemClass != null ? what.ItemClass.GetItemName() : "?") + " (round MIL6)");
            reply.Done();
        }

        [ScAction(OpWalk)]
        private static void OnWalk(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            EntityAlive npc;
            Band b = Patrol(sender, args, out npc);
            if (b == null || b.Walking || !FactsFor(b, sender).PatrolWalk || sender.IsDead()) { ScTalkContext.SendFactsAfter(sender, npc); reply.Fail(""); return; }
            ulong now = ScMilitary.Now(), ready = ScMilitary.Clock(ScRegistry.Community, WalkClock);
            if (ready > now)
            {
                reply.SetHint(HintLine, NoWalk);
                reply.SetHint(HintHours, ScMilitary.HoursUntil(ready));
                reply.Done();
                return;
            }
            ScRegistry.Community.Mil.Clocks[WalkClock] = now + (ulong)Math.Max(1, ScConfig.MilitaryClockPatrolWalk) * 24000UL;
            ScBands.StartWalk(b, sender, "asked in the talk");
            walked++;
            reply.SetHint(HintLine, Walk);
            ScTalkContext.SendFactsAfter(sender, npc);
            reply.Done();
        }

        [ScAction(OpBack)]
        private static void OnBack(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            EntityAlive npc;
            Band b = Patrol(sender, args, out npc);
            if (b == null || !ScBands.WalksWith(b, sender)) { ScTalkContext.SendFactsAfter(sender, npc); reply.Fail(""); return; }
            ScBands.EndWalk(b, "sent back by " + sender.PlayerDisplayName, false);
            reply.SetHint(HintLine, WalkEnd);
            ScTalkContext.SendFactsAfter(sender, npc);
            reply.Done();
        }

        /// <summary>
        /// The first ammo of the gun this player holds, or null: no gun in hand, or one a patrol has no rounds for - a launcher, a bow
        /// or a crossbow (ItemActionLauncher) - or a tool the game builds as one: a chainsaw or an auger (its "rounds" are gas), a
        /// paint brush. Any machine (the server reads a remote player's held item).
        /// </summary>
        private static ItemValue AmmoForHeld(EntityPlayer player)
        {
            ItemClass gun = player != null && player.inventory != null ? player.inventory.holdingItem : null;
            ItemActionRanged r = ScAmmo.RangedAction(gun);
            if (r == null || r is ItemActionLauncher || gun.HasAnyTags(ToolTags)) return null;
            ItemValue ammo = ScMilSoldier.AmmoFor(gun);
            return ammo != null && ammo.ItemClass != null && ammo.ItemClass.HasAnyTags(GasTag) ? null : ammo;
        }

        private static readonly FastTags<TagGroup.Global> ToolTags = FastTags<TagGroup.Global>.Parse("tool,motorTool"), GasTag = FastTags<TagGroup.Global>.Parse("gasoline");

        internal static string Report()
        {
            return "patrol talk: " + asked + " asked here, " + taken + " contract(s) taken, " + seenMarked + " thing(s) marked, " + given + " given supplies, " + walked + " walk(s)";
        }
    }
}

/// <summary>Round MIL6: ScMilPatrol.Check's word (value) for the soldier talked to: the patrol's phase and its rows. Host and client.</summary>
public class DialogRequirementScPatrol : BaseDialogRequirement
{
    public override bool CheckRequirement(EntityPlayer player, EntityNPC talkingTo)
    {
        try { return SurvivorCommunity.ScMilPatrol.Check((Value ?? "").Trim().ToLowerInvariant(), player, talkingTo); }
        catch (Exception e) { SurvivorCommunity.ScLog.Once("req-patrol", e); return false; }
    }
}

/// <summary>
/// Round MIL6: a row of a patrol's talk (value): "work" the contracts from the first, "next" the next one, "take" the one shown;
/// "seen", "ammo", "aid", "walk", "back" ask the server (ScMilPatrol). Host and client. The answer of "take" has no next statement in
/// dialogs.xml, so the talk closes; with the contract gone it leads back to the contracts instead (TakeLeadsBack).
/// </summary>
public class DialogActionScPatrol : BaseDialogAction
{
    public override void PerformAction(EntityPlayer player)
    {
        try
        {
            if (!(player is EntityPlayerLocal)) return;
            EntityAlive npc = SurvivorCommunity.ScFavours.CurrentNpc(player);
            if (npc == null || !SurvivorCommunity.ScMilitary.IsPatrolBody(npc)) return;
            switch ((Value ?? "").Trim().ToLowerInvariant())
            {
                case "work": SurvivorCommunity.ScMilPatrol.Work(npc, false); break;
                case "next": SurvivorCommunity.ScMilPatrol.Work(npc, true); break;
                case "take": SurvivorCommunity.ScMilPatrol.TakeLeadsBack(player, !SurvivorCommunity.ScMilPatrol.Take(player, npc)); break;
                case "seen": SurvivorCommunity.ScMilPatrol.Ask(player, npc, SurvivorCommunity.ScMilPatrol.OpSeen, 0); break;
                case "ammo": SurvivorCommunity.ScMilPatrol.Ask(player, npc, SurvivorCommunity.ScMilPatrol.OpSupply, SurvivorCommunity.ScMilPatrol.SupplyAmmo); break;
                case "aid": SurvivorCommunity.ScMilPatrol.Ask(player, npc, SurvivorCommunity.ScMilPatrol.OpSupply, SurvivorCommunity.ScMilPatrol.SupplyAid); break;
                case "walk": SurvivorCommunity.ScMilPatrol.Ask(player, npc, SurvivorCommunity.ScMilPatrol.OpWalk, 0); break;
                case "back": SurvivorCommunity.ScMilPatrol.Ask(player, npc, SurvivorCommunity.ScMilPatrol.OpBack, 0); break;
            }
        }
        catch (Exception e) { SurvivorCommunity.ScLog.Once("act-patrol", e); }
    }
}
#endif
