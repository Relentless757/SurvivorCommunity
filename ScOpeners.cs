using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round vo11 (2026-11-29; the user's decisions 4, 5, 6 and 9 of that day): the talk's first line. XUiC_ScDialogLine asks
    /// TalkOpener for 0-XNPCCore's opener (SdcsNPC / start, "Hello friend, how can I help you?") once per talk; back at the
    /// root the same answer (the repeat rule keeps its clip from replaying). Only for your members, another community's members,
    /// wild survivors and prospects; anyone else (a hire; an enclave's or a drifter band's person, whose phases replace the
    /// opener: the synced cvars say so on any machine) keeps the stock line, as before. In order:
    ///  1. The quiet re-talk (round vo11 review: whatever the last opener was): within OpenerQuietSeconds (120 s) of the last
    ///     opener this survivor voiced on this machine - a morale line, one of the lines below, or the stock line - a new talk
    ///     shows that same line again, unvoiced (ScVoice.OnLine's silent). Measured from the voiced one.
    ///  2. Your member (ScGates.IsOwnMember): vo10's morale opener, unchanged and first among the fresh picks
    ///     (ScMoraleVoice.MoraleOpener: Uneasy 35%, Breaking 70%, the threatener always, the same member at most every 600 s).
    ///  3. Your member: with MemberOpeners and MemberOpenerChance (1.0), an opener.member line by ScMorale.GreetBand - Steady
    ///     up + any, Uneasy low (GreetLowShare) else any, Breaking low. The cooldowns are not shared: while the morale opener is
    ///     held back, an Uneasy member still opens with one of hers, never the stock line.
    ///  4. Another community's member (ScGates.IsForeignMember): with ScGreetVisitors a stranger line tagged visitor and talk.
    ///  5. A wild survivor or a prospect (ScGreetings.Relation: stranger, recruit): with StrangerOpeners and StrangerOpenerChance
    ///     (0.75) a greet.stranger / greet.recruit line tagged talk.
    ///     Round TG1 (the bug, D1, D2): by ScMet's gate (ScMet.TalkState: the state before this talk counted) - never met: a
    ///     stranger line, prospect or not; met lately (apart less than ScMetAwayHours): a quick-return line (opener.back,
    ///     "Something else?"), shown in words while it has no recording (QuickPick); met and apart that long or more: the
    ///     prospect lines tagged talk (ScGreetings.Known), the two about an offer only after an offer. A guest waiting at the
    ///     home keeps the prospect lines; ScMetAwayHours 0: as before.
    ///  6. Round TG1: a trusted band's own opener (the statement scBandGreetTrusted, "You again. We owe you..."): met lately,
    ///     a quick-return line in its place (BandOpener, once per talk); otherwise the statement as it is.
    ///  0. Round MILVO: GRANITE's Overwatch soldier opens every talk with an opener.soldier line in a soldier's voice, shown in
    ///     its words while it has no recording (QuickPick) - before any step above, never the stock line.
    ///  A missed chance, or no recording in any of her voices: the stock line.
    /// Clip-only, as every bark: a pick with no recording in her chain falls through (VoiceBarkDebug: the silent pick shows,
    /// unvoiced). The pools are ScGreetings.Pool's; each family is a shuffle bag (ScBarks.IsBagged). GreetMoodLines false: the
    /// morale step alone, as vo10. Any machine: the talking player's own (its copy of the registry and the prospects, the synced
    /// cvars); nothing travels, so the protocol is unchanged.
    /// </summary>
    public static class ScOpeners
    {
        /// <summary>The members' talk openers (ScVoiceLines.Hello, opener.member.1-10).</summary>
        public const string MemberFamily = "opener.member";

        private static readonly System.Random rnd = new System.Random();

        /// <summary>
        /// The talk open now: its respondent (entity id), whether its opener was decided, whether SC handles it (false: the stock
        /// line, voiced as before), the pick (key null: the stock line's own text) and whether it shows unvoiced.
        /// </summary>
        private static int talkNpc = -1;
        private static bool talkRolled, talkHandled, talkSilent;
        private static string talkKey, talkWords;
        /// <summary>Round TG1: the quick-return lines (ScVoiceLines.Talk, opener.back.1-4).</summary>
        public const string BackFamily = "opener.back";
        /// <summary>Round MILVO: the Overwatch soldier's talk openers (ScVoiceLines.Soldier, opener.soldier.1-4), in a soldier's voice.</summary>
        public const string SoldierFamily = "opener.soldier";
        /// <summary>Round TG1: a trusted band's opener statement (dialogs.xml, phase scBandTrusted).</summary>
        internal const string BandTrustedStatement = "scBandGreetTrusted";
        /// <summary>Round TG1: the band opener's own once-per-talk memory (on a client 0-XNPCCore's start shows first and rolls the other).</summary>
        private static int bandNpc = -1;
        private static bool bandRolled, bandHandled, bandSilent;
        private static string bandKey, bandWords;
        /// <summary>Round TG1: the last fresh pick was a line shown in words with no recording (QuickPick) - remembered for the quiet re-talk.</summary>
        private static bool pickedText;

        /// <summary>The last opener a survivor voiced on this machine: when (real time) and which line (null: the stock line).</summary>
        private sealed class Last
        {
            public float At;
            public string Key;
        }

        /// <summary>By person (PersonKey): the quiet re-talk's memory.</summary>
        private static readonly Dictionary<string, Last> last = new Dictionary<string, Last>(StringComparer.Ordinal);
        private static readonly List<string> stale = new List<string>();
        private static int nMember, nStranger, nRecruit, nVisitor, nQuiet, nStock, nNoClip, nBack, nKnown, nBand, nSoldier;

        /// <summary>Per world (ScVoice.Reset): no talk, no quiet windows, the counters start over.</summary>
        public static void Reset()
        {
            last.Clear();
            TalkClosed();
            nMember = nStranger = nRecruit = nVisitor = nQuiet = nStock = nNoClip = nBack = nKnown = nBand = nSoldier = 0;
        }

        /// <summary>The talk closed (XUiC_ScDialogLine.OnClose): the next talk decides its opener again (the quiet windows and cooldowns stay).</summary>
        internal static void TalkClosed()
        {
            talkNpc = -1;
            talkRolled = false;
            talkHandled = false;
            talkSilent = false;
            talkKey = talkWords = null;
            bandNpc = -1;                  // round TG1
            bandRolled = bandHandled = bandSilent = false;
            bandKey = bandWords = null;
        }

        /// <summary>Who the quiet window is about: a member by her member id, anyone else by entity id.</summary>
        private static string PersonKey(EntityAlive npc, Member m)
        {
            return m != null ? "m:" + m.Id : "e:" + npc.entityId;
        }

        // ------------------------------------------------------------------ the opener ----

        /// <summary>
        /// XUiC_ScDialogLine, a statement shown: true when SC decides the talk's first line - key (for the voice, tried first in
        /// every voice of her chain: ScVoice.OnLine) and words (the panel's line and MothUI's card), or both null for the stock
        /// line's own text; silent: show it, don't voice it (the quiet re-talk, or a debug pick with no recording). False: the
        /// stock line, voiced as before. Decided once per talk.
        /// </summary>
        internal static bool TalkOpener(EntityAlive npc, Dialog dialog, BaseStatement st, out string key, out string words, out bool silent)
        {
            key = null;
            words = null;
            silent = false;
            if (npc != null && st != null && string.Equals(st.ID, BandTrustedStatement, StringComparison.OrdinalIgnoreCase))
                return BandOpener(npc, out key, out words, out silent);      // round TG1
            if (npc == null || st == null || !ScMoraleVoice.IsGreeting(dialog, st)) return false;
            if (talkRolled && talkNpc == npc.entityId)
            {
                key = talkKey;
                words = talkWords;
                silent = talkSilent;
                return talkHandled;
            }
            talkNpc = npc.entityId;
            talkRolled = true;
            talkHandled = talkSilent = false;
            talkKey = talkWords = null;
            try
            {
                string k, w;
                bool s;
                if (!Decide(npc, out k, out w, out s)) return false;
                if (k != null && string.IsNullOrEmpty(w)) return false;      // a line with no words: the stock line
                if (k == null && !s) return false;                           // the stock line, voiced: as before
                talkHandled = true;
                talkKey = key = k;
                talkWords = words = w;
                talkSilent = silent = s;
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("voice-opener", e);
                return false;
            }
        }

        /// <summary>
        /// The steps of the class summary, once per talk. False: the stock line, voiced. True with key null and silent: the stock
        /// line's own text, unvoiced (a quiet re-talk after a stock opener).
        /// </summary>
        private static bool Decide(EntityAlive npc, out string key, out string words, out bool silent)
        {
            key = null;
            words = null;
            silent = false;
            string mk, mw;
            bool recorded;
            // round MILVO: GRANITE's Overwatch soldier opens a talk with a soldier's line (opener.soldier) - in a soldier's voice
            // once recorded, shown in its words until then (QuickPick) - never with the stock "Hello friend, how can I help you?"
            if (ScMilOverwatch.IsSoldierBody(npc))
            {
                if (!(ScConfig.VoiceLines || ScConfig.VoiceBarkDebug)) return false;
                return QuickPick(npc, ScBarks.KeysOf(SoldierFamily), "GRANITE's Overwatch soldier", ref nSoldier, out key, out words, out silent);
            }
            if (!ScConfig.GreetMoodLines)
            {
                // GreetMoodLines off: vo10's morale opener alone
                if (!ScMoraleVoice.MoraleOpener(npc, out mk, out mw, out recorded)) return false;
                key = mk;
                words = mw;
                silent = !recorded;
                return true;
            }
            if (!(ScConfig.VoiceLines || ScConfig.VoiceBarkDebug) || !ScRegistry.Ready || !ScXnpc.IsSurvivorBody(npc)) return false;
            // round vo11 (review): an enclave's or a drifter band's person - their phases replace the opener, but on a client
            // 0-XNPCCore's start shows before the phase lands (a band person reads as a stranger there: no band records), so a
            // stranger line would start and be cut. The synced cvars tell on any machine.
            EntityPlayer lp = ScCommunity.LocalPlayer;
            if (lp == null) return false;
            Member m = ScRegistry.GetMember(npc.entityId);
            bool own = m != null && ScGates.IsOwnMember(npc, lp);
            bool foreign = !own && ScGates.IsForeignMember(npc, lp);
            // round vo11 (delta check m1): only for someone who is no community's member - LeaveEnclave sends clients a 0 for
            // %sc_enc but its removal never reaches them, so a member recruited from an enclave still HAS the cvar there
            if (!own && !foreign && (ScBands.IsBandNpc(npc) || ScEnclavePeople.IsEnclaveNpc(npc))) return false;
            string rel = own || foreign ? null : ScGreetings.Relation(npc, lp);
            bool guest = rel == ScGreetings.GuestRel;
            if (guest) rel = "recruit";     // round FV3 (option H3): a guest at your home opens a talk as any prospect
            if (!own && !foreign && rel != "stranger" && rel != "recruit") return false;     // a hire and the like: as before
            // round TG1: met or not (the state before this talk counted); a guest at the home keeps the prospect lines
            bool offered = false;
            int met = own || foreign || guest ? ScMet.Off : ScMet.TalkState(npc, lp, out offered);
            string person = PersonKey(npc, m);
            // 1. the quiet re-talk: whatever she voiced last here, again, unvoiced - except that a member who has begun to threaten
            // to leave since then says her threat line (round vo11, delta check m2: vo10's "always" for the threatener)
            bool newThreat = own && m != null && ScMorale.Threatens(m) && !LastWasThreat(person);
            if (!newThreat && Quiet(npc, person, out key, out words))
            {
                silent = true;
                return true;
            }
            // 2-5. a fresh pick; what was voiced (its line, or the stock line) opens her quiet window. Round TG1: a quick-return
            // line shown in words (no recording yet) too
            pickedText = false;
            bool handled = Fresh(npc, m, own, foreign, rel, met, offered, out key, out words, out silent);
            if (!handled) Remember(person, null);
            else if (!silent || pickedText) Remember(person, key);
            return handled;
        }

        /// <summary>Steps 2-5 of the class summary. False: the stock line. Round TG1: met and offered - ScMet's gate for step 5.</summary>
        private static bool Fresh(EntityAlive npc, Member m, bool own, bool foreign, string rel, int met, bool offered, out string key, out string words, out bool silent)
        {
            key = null;
            words = null;
            silent = false;
            string mk, mw;
            bool recorded;
            // 2. your member: vo10's morale opener first among the fresh picks (its own chance and 600 s cooldown)
            if (own && ScMoraleVoice.MoraleOpener(npc, out mk, out mw, out recorded))
            {
                key = mk;
                words = mw;
                silent = !recorded;
                return true;
            }
            // 3. your member's own opener by her greeting band
            if (own)
            {
                if (!ScConfig.MemberOpeners || rnd.NextDouble() >= ScConfig.MemberOpenerChance) return Stock("member");
                int band = ScMorale.GreetBand(m);
                string why = ScMoraleVoice.WordOf(band) + ", mood " + m.Mood + ", community " + ScMorale.CommunityMoraleOf(m);
                return Pick(npc, MemberKeys(npc, band, true), why, ref nMember, out key, out words, out silent);
            }
            // 4. another community's member: the visitor lines
            if (foreign)
            {
                if (!ScConfig.ScGreetVisitors) return false;
                return Pick(npc, VisitorKeys(), "another community's member", ref nVisitor, out key, out words, out silent);
            }
            // 5. a wild survivor or a prospect, 3 talks in 4
            if (!ScConfig.StrangerOpeners || rnd.NextDouble() >= ScConfig.StrangerOpenerChance) return Stock(rel);
            // round TG1: met or not (ScMet) - never: a stranger line; lately: a quick-return line; back after a while: Known
            if (met == ScMet.Recent) return QuickPick(npc, "met lately", ref nBack, out key, out words, out silent);
            if (met == ScMet.Back)
                return Pick(npc, ScGreetings.Known(ScGreetings.MomentTalk, offered), "met before, back after a while" + (offered ? ", an offer made" : ""), ref nKnown,
                            out key, out words, out silent);
            if (met == ScMet.Never) return Pick(npc, TalkKeys("greet.stranger"), rel == "recruit" ? "a prospect never met" : "stranger", ref nStranger, out key, out words, out silent);
            return rel == "recruit"
                ? Pick(npc, TalkKeys("greet.recruit"), "prospect", ref nRecruit, out key, out words, out silent)
                : Pick(npc, TalkKeys("greet.stranger"), "stranger", ref nStranger, out key, out words, out silent);
        }

        /// <summary>
        /// Round TG1: a quick-return line (opener.back) - voiced where one of her voices has it, else shown in its words and
        /// not voiced (the lines ship text-only until they are recorded). False with no line or no words.
        /// </summary>
        private static bool QuickPick(EntityAlive npc, string why, ref int counter, out string key, out string words, out bool silent)
        {
            return QuickPick(npc, BackKeys(), why, ref counter, out key, out words, out silent);
        }

        /// <summary>Round MILVO: QuickPick from these keys (the Overwatch soldier's openers).</summary>
        private static bool QuickPick(EntityAlive npc, List<string> keys, string why, ref int counter, out string key, out string words, out bool silent)
        {
            key = null;
            words = null;
            silent = false;
            if (keys == null || keys.Count == 0) return false;
            ScBarks.Pick p = ScBarks.Resolve(npc, keys);
            string k = p != null ? p.Key : keys[rnd.Next(keys.Count)];
            string w = p != null ? p.Words : ScBarks.WordsOf(k);
            if (string.IsNullOrEmpty(w)) return false;
            string fam = ScBarks.FamilyOf(k);
            ScBarks.NoteSaid(fam, k);
            ScBarks.Count("talk " + fam + (p != null && p.Path != null ? "" : " (words only)"));
            counter++;
            bool voiced = p != null && p.Path != null;
            pickedText = !voiced;
            if (ScConfig.Verbose || ScConfig.VoiceBarkDebug)
                ScLog.Out("voice talk opener: " + Who(npc) + " (" + why + "): " + k + (voiced ? " in " + p.Voice : " (words only: no recording yet)"));
            key = k;
            words = w;
            silent = !voiced;
            return true;
        }

        /// <summary>Round TG1: the quick-return lines, in order (never change the list).</summary>
        internal static List<string> BackKeys()
        {
            return ScBarks.KeysOf(BackFamily);
        }

        /// <summary>
        /// Round TG1: a trusted band's opener statement (BandTrustedStatement) - met lately (ScMet.TalkState, counted per band),
        /// a quick-return line in its place; otherwise false (the statement's own line). Decided once per talk.
        /// </summary>
        private static bool BandOpener(EntityAlive npc, out string key, out string words, out bool silent)
        {
            key = null;
            words = null;
            silent = false;
            if (bandRolled && bandNpc == npc.entityId)
            {
                key = bandKey;
                words = bandWords;
                silent = bandSilent;
                return bandHandled;
            }
            bandNpc = npc.entityId;
            bandRolled = true;
            bandHandled = bandSilent = false;
            bandKey = bandWords = null;
            try
            {
                if (!ScConfig.GreetMoodLines || !(ScConfig.VoiceLines || ScConfig.VoiceBarkDebug) || !ScXnpc.IsSurvivorBody(npc)) return false;
                EntityPlayer lp = ScCommunity.LocalPlayer;
                bool offered;
                if (lp == null || ScMet.TalkState(npc, lp, out offered) != ScMet.Recent) return false;
                string k, w;
                bool s;
                if (!QuickPick(npc, "a trusted band, met lately", ref nBand, out k, out w, out s)) return false;
                bandHandled = true;
                bandKey = key = k;
                bandWords = words = w;
                bandSilent = silent = s;
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("voice-opener-band", e);
                return false;
            }
        }

        /// <summary>The opener this survivor just voiced (key null: the stock line) opens her quiet window.</summary>
        private static void Remember(string person, string key)
        {
            if (ScConfig.OpenerQuietSeconds <= 0f) return;
            if (last.Count > 64) Prune();
            last[person] = new Last { At = Time.unscaledTime, Key = key };
        }

        /// <summary>
        /// The quiet re-talk (the user's decision 6; round vo11 review: whatever the last opener was): within OpenerQuietSeconds
        /// of the last opener this survivor voiced on this machine, that line shows again, unvoiced - key and words, or both null
        /// for the stock line's own text. Measured from the voiced one, so a run of quick talks does not keep her quiet for good.
        /// </summary>
        /// <summary>Round vo11 (delta check m2): her last remembered opener was a threat line.</summary>
        private static bool LastWasThreat(string person)
        {
            Last l;
            return person != null && last.TryGetValue(person, out l) && l.Key != null && ScBarks.HasTag(l.Key, ScMoraleVoice.TagThreat);
        }

        private static bool Quiet(EntityAlive npc, string person, out string key, out string words)
        {
            key = null;
            words = null;
            Last l;
            if (ScConfig.OpenerQuietSeconds <= 0f || !last.TryGetValue(person, out l) || Time.unscaledTime - l.At >= ScConfig.OpenerQuietSeconds) return false;
            string again = l.Key != null ? ScBarks.WordsOf(l.Key) : null;
            if (l.Key != null && string.IsNullOrEmpty(again)) return false;
            nQuiet++;
            ScBarks.Count("talk quiet");
            if (ScConfig.Verbose || ScConfig.VoiceBarkDebug)
                ScLog.Out("voice talk opener: " + Who(npc) + ": " + (l.Key ?? "the stock line") + " again, unvoiced (a re-talk within "
                          + ScConfig.OpenerQuietSeconds.ToString("0") + " s of her last opener: OpenerQuietSeconds)");
            key = l.Key;
            words = again;
            return true;
        }

        /// <summary>A chance kept the stock line (counted).</summary>
        private static bool Stock(string who)
        {
            nStock++;
            ScBarks.Count("talk stock " + who);
            return false;
        }

        /// <summary>
        /// A line of these keys in her voices (ScBarks.Resolve: the first voice of her chain with any of them, the family's bag).
        /// With no recording in any of her voices: false - the stock line - except with VoiceBarkDebug, which shows the words
        /// unvoiced.
        /// </summary>
        private static bool Pick(EntityAlive npc, List<string> keys, string why, ref int counter, out string key, out string words, out bool silent)
        {
            key = null;
            words = null;
            silent = false;
            if (keys == null || keys.Count == 0) return false;
            ScBarks.Pick p = ScBarks.Resolve(npc, keys);
            if (p == null || string.IsNullOrEmpty(p.Words)) return false;
            string fam = ScBarks.FamilyOf(p.Key);
            if (p.Path == null)
            {
                nNoClip++;
                ScBarks.Count("talk silent " + fam);
                if (!ScConfig.VoiceBarkDebug) return false;
            }
            ScBarks.NoteSaid(fam, p.Key);
            ScBarks.Count("talk " + fam);
            counter++;
            if (ScConfig.Verbose || ScConfig.VoiceBarkDebug)
                ScLog.Out("voice talk opener: " + Who(npc) + " (" + why + "): " + p.Key + (p.Path != null ? " in " + p.Voice : " (silent, no recording)"));
            key = p.Key;
            words = p.Words;
            silent = p.Path == null;
            return true;
        }

        /// <summary>The quiet windows that have run out leave the memory.</summary>
        private static void Prune()
        {
            float now = Time.unscaledTime;
            stale.Clear();
            foreach (KeyValuePair<string, Last> kv in last) if (now - kv.Value.At >= ScConfig.OpenerQuietSeconds) stale.Add(kv.Key);
            for (int i = 0; i < stale.Count; i++) last.Remove(stale[i]);
        }

        private static string Who(EntityAlive npc)
        {
            return ScCommunity.DisplayName(npc) + " (" + npc.entityId + ")";
        }

        // ------------------------------------------------------------------ the pools ----

        /// <summary>
        /// A member's openers at this greeting band: Steady up + any; Uneasy low with GreetLowShare, else any (roll; false: both
        /// halves, for a check); Breaking low.
        /// </summary>
        internal static List<string> MemberKeys(EntityAlive npc, int band, bool roll)
        {
            if (band == ScMorale.BandSteady) return ScGreetings.Pool(MemberFamily, ScGreetings.MoodUp | ScGreetings.MoodAny, false, true, null, null, null);
            List<string> low = ScGreetings.Pool(MemberFamily, ScGreetings.MoodLow, false, true, null, null, null);
            if (band == ScMorale.BandBreaking) return low;
            if (!roll) return ScGreetings.Pool(MemberFamily, ScGreetings.MoodLow | ScGreetings.MoodAny, false, true, null, null, null);
            return ScGreetings.Half(npc, low, ScGreetings.Pool(MemberFamily, ScGreetings.MoodAny, false, true, null, null, null));
        }

        /// <summary>A stranger's or prospect's lines that may open a talk (tagged talk).</summary>
        private static List<string> TalkKeys(string family)
        {
            return ScGreetings.Pool(family, ScGreetings.MoodAll, false, true, ScGreetings.MomentTalk, null, null);
        }

        /// <summary>Another community's member's: the stranger lines tagged visitor and talk.</summary>
        private static List<string> VisitorKeys()
        {
            return ScGreetings.Pool("greet.stranger", ScGreetings.MoodAll, false, true, ScGreetings.MomentTalk, ScGreetings.Visitor, null);
        }

        // ------------------------------------------------------------------ console ----

        /// <summary>sc voice hello / barks: the switches and this session's counts on this machine.</summary>
        public static string Status()
        {
            if (!ScConfig.GreetMoodLines) return "talk openers: vo10's morale opener only (GreetMoodLines off)";
            return "talk openers here: " + nMember + " member, " + nStranger + " stranger, " + nRecruit + " prospect, " + nVisitor + " visitor, "
                   + nBack + " quick return, " + nKnown + " back after a while, " + nBand + " band quick return (round TG1), "
                   + nSoldier + " GRANITE soldier (round MILVO), "
                   + nQuiet + " quiet re-talks, " + nStock + " kept the stock line by chance, " + nNoClip + " with no recording (member "
                   + (ScConfig.MemberOpeners ? ScConfig.MemberOpenerChance.ToString("0.##") : "off") + ", stranger "
                   + (ScConfig.StrangerOpeners ? ScConfig.StrangerOpenerChance.ToString("0.##") : "off") + ", quiet " + ScConfig.OpenerQuietSeconds.ToString("0") + " s)";
        }

        /// <summary>
        /// sc voice opener [id|name]: what this survivor's next talk would open with, for lp - the quiet window, the morale step,
        /// the pool with its size and recordings, the chance, and a sample line - without playing, rolling or noting anything.
        /// </summary>
        public static string Preview(EntityAlive npc, EntityPlayer lp)
        {
            if (npc == null || lp == null) return "no survivor";
            string who = Who(npc);
            if (!ScXnpc.IsSurvivorBody(npc)) return who + " is not one of the community's survivors - 0-XNPCCore's own opener";
            if (!ScRegistry.Ready) return "the registry is not ready";
            Member m = ScRegistry.GetMember(npc.entityId);
            bool own = m != null && ScGates.IsOwnMember(npc, lp);
            if (!ScConfig.GreetMoodLines)
            {
                string mp = own ? ScMoraleVoice.MoralePreview(npc, m) : null;
                return who + ": GreetMoodLines off - " + (mp != null ? mp + "; else " : "") + "the stock line";
            }
            if (!own && !ScGates.IsForeignMember(npc, lp) && (ScBands.IsBandNpc(npc) || ScEnclavePeople.IsEnclaveNpc(npc)))   // round vo11 (delta check m1)
                return who + ": an enclave's or a drifter band's person - the stock line (their phases replace it)";   // round vo11 (review)
            var sb = new StringBuilder(who);
            Last l;
            // round vo11 (review): the quiet re-talk comes first, whatever the last opener was (the stock line too)
            if (ScConfig.OpenerQuietSeconds > 0f && last.TryGetValue(PersonKey(npc, m), out l) && Time.unscaledTime - l.At < ScConfig.OpenerQuietSeconds)
                sb.Append(": a re-talk shows ").Append(l.Key != null ? l.Key + " \"" + ScBarks.WordsOf(l.Key) + "\"" : "the stock line").Append(" again, unvoiced, for ")
                  .Append((ScConfig.OpenerQuietSeconds - (Time.unscaledTime - l.At)).ToString("0")).Append(" s more; after that");
            List<string> keys;
            string chance;
            if (own)
            {
                int band = ScMorale.GreetBand(m);
                sb.Append(": your member - ").Append(ScMoraleVoice.MoralePreview(npc, m)).Append("; then ")
                  .Append("opener.member (").Append(ScMoraleVoice.WordOf(band))
                  .Append(", mood ").Append(m.Mood).Append(", community ").Append(ScMorale.CommunityMoraleOf(m)).Append(')');
                if (band == ScMorale.BandUneasy)
                    sb.Append(", ").Append(ScConfig.GreetLowShare.ToString("0.##")).Append(" from the ")
                      .Append(ScGreetings.Pool(MemberFamily, ScGreetings.MoodLow, false, true, null, null, null).Count).Append(" low lines, else the ")
                      .Append(ScGreetings.Pool(MemberFamily, ScGreetings.MoodAny, false, true, null, null, null).Count).Append(" any lines");
                keys = MemberKeys(npc, band, false);
                chance = ScConfig.MemberOpeners ? ScConfig.MemberOpenerChance.ToString("0.##") : "off (MemberOpeners)";
            }
            else if (ScGates.IsForeignMember(npc, lp))
            {
                sb.Append(": another community's member - the visitor lines");
                keys = VisitorKeys();
                chance = ScConfig.ScGreetVisitors ? "1" : "off (ScGreetVisitors)";
            }
            else
            {
                string rel = ScGreetings.Relation(npc, lp);
                bool guest = rel == ScGreetings.GuestRel;
                if (guest) rel = "recruit";     // round FV3 (option H3): as Decide
                if (rel != "stranger" && rel != "recruit") return sb.Append(": ").Append(rel ?? "no one SC greets for").Append(" - the stock line (no opener of SC's)").ToString();
                // round TG1: met or not, as Decide (a preview reads the state now: a talk open now counted already)
                bool offered = false;
                int met = guest ? ScMet.Off : ScMet.State(npc, lp, out offered);
                if (met == ScMet.Recent)
                {
                    sb.Append(": ").Append(ScMet.Word(met)).Append(" - a quick-return line (opener.back, shown in words while not recorded)");
                    keys = BackKeys();
                }
                else if (met == ScMet.Back)
                {
                    sb.Append(": ").Append(ScMet.Word(met)).Append(offered ? " (an offer made)" : " (no offer made)").Append(" - greet.recruit lines tagged talk");
                    keys = ScGreetings.Known(ScGreetings.MomentTalk, offered);
                }
                else if (met == ScMet.Never)
                {
                    sb.Append(": ").Append(rel == "recruit" ? "a prospect never met" : "a wild survivor never met").Append(" - greet.stranger lines tagged talk");
                    keys = TalkKeys("greet.stranger");
                }
                else
                {
                    sb.Append(": ").Append(rel == "recruit" ? "a prospect - greet.recruit" : "a wild survivor - greet.stranger").Append(" lines tagged talk");
                    keys = TalkKeys(rel == "recruit" ? "greet.recruit" : "greet.stranger");
                }
                chance = ScConfig.StrangerOpeners ? ScConfig.StrangerOpenerChance.ToString("0.##") : "off (StrangerOpeners)";
            }
            var found = new List<string>();
            ScVoice.Voice v = ScVoice.FirstWith(ScVoice.Chain(npc), keys, found);
            sb.Append(", chance ").Append(chance).Append(", ").Append(keys.Count).Append(" line(s), ")
              .Append(v != null ? found.Count + " recorded in " + v.Name : "none recorded in her voices - the stock line" + (ScConfig.VoiceBarkDebug ? " (VoiceBarkDebug: a silent one shows)" : ""));
            if (v != null && found.Count > 0)
            {
                string k = found[rnd.Next(found.Count)];
                sb.Append("; for example ").Append(k).Append(" \"").Append(ScBarks.WordsOf(k)).Append('"');
            }
            return sb.ToString();
        }
    }
}
