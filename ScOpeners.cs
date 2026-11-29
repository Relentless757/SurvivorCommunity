using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round vo11 (2026-11-29, research\voices_v11\V11_PLAN.md section 2.5; the user's decisions 4, 5, 6 and 9 in its section 9):
    /// the talk's first line. XUiC_ScDialogLine asks TalkOpener for 0-XNPCCore's opener (SdcsNPC / start, "Hello friend, how
    /// can I help you?") once per talk; back at the root the same answer (the repeat rule keeps its clip from replaying). In order:
    ///  1. Your member (ScGates.IsOwnMember): vo10's morale opener first, unchanged and with its priority
    ///     (ScMoraleVoice.MoraleOpener: Uneasy 35%, Breaking 70%, the threatener always, the same member at most every 600 s).
    ///  2. The quiet re-talk: within OpenerQuietSeconds (120 s) of the last ordinary opener this survivor voiced on this machine,
    ///     a new talk shows that line again, unvoiced (ScVoice.OnLine's silent). A morale line is never reused this way: its own
    ///     600 s rule decides.
    ///  3. Your member: with MemberOpeners and MemberOpenerChance (1.0), an opener.member line by ScMorale.GreetBand - Steady
    ///     up + any, Uneasy low (GreetLowShare) else any, Breaking low. The cooldowns are not shared: while the morale opener is
    ///     held back, an Uneasy member still opens with one of hers, never the stock line.
    ///  4. Another community's member (ScGates.IsForeignMember): with ScGreetVisitors a stranger line tagged visitor and talk.
    ///  5. A wild survivor or a prospect (ScGreetings.Relation: stranger, recruit): with StrangerOpeners and StrangerOpenerChance
    ///     (0.75) a greet.stranger / greet.recruit line tagged talk.
    ///  Anyone else (a hire; an enclave's or a band's person, whose phases replace the opener anyway), a missed chance, or no
    ///  recording in any of her voices: the stock line, as before.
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

        /// <summary>The talk open now: its respondent (entity id), whether its opener was decided, the pick (null: the stock line), and whether it shows unvoiced.</summary>
        private static int talkNpc = -1;
        private static bool talkRolled, talkSilent;
        private static string talkKey, talkWords;

        /// <summary>The last ordinary opener a survivor voiced on this machine: when (real time) and which line.</summary>
        private sealed class Last
        {
            public float At;
            public string Key;
        }

        /// <summary>By person (PersonKey): the quiet re-talk's memory.</summary>
        private static readonly Dictionary<string, Last> last = new Dictionary<string, Last>(StringComparer.Ordinal);
        private static readonly List<string> stale = new List<string>();
        private static int nMember, nStranger, nRecruit, nVisitor, nQuiet, nStock, nNoClip;

        /// <summary>Per world (ScVoice.Reset): no talk, no quiet windows, the counters start over.</summary>
        public static void Reset()
        {
            last.Clear();
            TalkClosed();
            nMember = nStranger = nRecruit = nVisitor = nQuiet = nStock = nNoClip = 0;
        }

        /// <summary>The talk closed (XUiC_ScDialogLine.OnClose): the next talk decides its opener again (the quiet windows and cooldowns stay).</summary>
        internal static void TalkClosed()
        {
            talkNpc = -1;
            talkRolled = false;
            talkSilent = false;
            talkKey = talkWords = null;
        }

        /// <summary>Who the quiet window is about: a member by her member id, anyone else by entity id.</summary>
        private static string PersonKey(EntityAlive npc, Member m)
        {
            return m != null ? "m:" + m.Id : "e:" + npc.entityId;
        }

        // ------------------------------------------------------------------ the opener ----

        /// <summary>
        /// XUiC_ScDialogLine, a statement shown: true when the talk opens with another line than 0-XNPCCore's stock one - key (for
        /// the voice, tried first in every voice of her chain: ScVoice.OnLine), words (the panel's line and MothUI's card) and
        /// silent (show it, don't voice it: the quiet re-talk, or a debug pick with no recording). Decided once per talk.
        /// </summary>
        internal static bool TalkOpener(EntityAlive npc, Dialog dialog, BaseStatement st, out string key, out string words, out bool silent)
        {
            key = null;
            words = null;
            silent = false;
            if (npc == null || st == null || !ScMoraleVoice.IsGreeting(dialog, st)) return false;
            if (talkRolled && talkNpc == npc.entityId)
            {
                key = talkKey;
                words = talkWords;
                silent = talkSilent;
                return key != null;
            }
            talkNpc = npc.entityId;
            talkRolled = true;
            talkKey = talkWords = null;
            talkSilent = false;
            try
            {
                string k, w;
                bool s;
                if (!Decide(npc, out k, out w, out s) || string.IsNullOrEmpty(k) || string.IsNullOrEmpty(w)) return false;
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

        /// <summary>The steps of the class summary, once per talk. False: the stock line.</summary>
        private static bool Decide(EntityAlive npc, out string key, out string words, out bool silent)
        {
            key = null;
            words = null;
            silent = false;
            string mk, mw;
            bool recorded;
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
            EntityPlayer lp = ScCommunity.LocalPlayer;
            if (lp == null) return false;
            Member m = ScRegistry.GetMember(npc.entityId);
            bool own = m != null && ScGates.IsOwnMember(npc, lp);
            string person = PersonKey(npc, m);
            // 1. your member: vo10's morale opener keeps its priority (its own chance and 600 s cooldown; never reused below)
            if (own && ScMoraleVoice.MoraleOpener(npc, out mk, out mw, out recorded))
            {
                last.Remove(person);
                key = mk;
                words = mw;
                silent = !recorded;
                return true;
            }
            // 2. the quiet re-talk: the last ordinary opener she voiced here again, unvoiced
            if (Quiet(npc, person, out key, out words))
            {
                silent = true;
                return true;
            }
            // 3. your member's own opener by her greeting band
            if (own)
            {
                if (!ScConfig.MemberOpeners || rnd.NextDouble() >= ScConfig.MemberOpenerChance) return Stock("member");
                int band = ScMorale.GreetBand(m);
                string why = ScMoraleVoice.WordOf(band) + ", mood " + m.Mood + ", community " + ScMorale.CommunityMoraleOf(m);
                return Pick(npc, MemberKeys(npc, band, true), person, why, ref nMember, out key, out words, out silent);
            }
            // 4. another community's member: the visitor lines
            if (ScGates.IsForeignMember(npc, lp))
            {
                if (!ScConfig.ScGreetVisitors) return false;
                return Pick(npc, VisitorKeys(), person, "another community's member", ref nVisitor, out key, out words, out silent);
            }
            // 5. a wild survivor or a prospect, 3 talks in 4
            string rel = ScGreetings.Relation(npc, lp);
            if (rel != "stranger" && rel != "recruit") return false;
            if (!ScConfig.StrangerOpeners || rnd.NextDouble() >= ScConfig.StrangerOpenerChance) return Stock(rel);
            return rel == "recruit"
                ? Pick(npc, TalkKeys("greet.recruit"), person, "prospect", ref nRecruit, out key, out words, out silent)
                : Pick(npc, TalkKeys("greet.stranger"), person, "stranger", ref nStranger, out key, out words, out silent);
        }

        /// <summary>
        /// The quiet re-talk (the user's decision 6): within OpenerQuietSeconds of the last ordinary opener this survivor voiced on
        /// this machine, that line (key, words) shows again, unvoiced. Measured from the voiced one, so a run of quick talks
        /// does not keep her quiet for good.
        /// </summary>
        private static bool Quiet(EntityAlive npc, string person, out string key, out string words)
        {
            key = null;
            words = null;
            Last l;
            if (ScConfig.OpenerQuietSeconds <= 0f || !last.TryGetValue(person, out l) || Time.unscaledTime - l.At >= ScConfig.OpenerQuietSeconds) return false;
            string again = ScBarks.WordsOf(l.Key);
            if (string.IsNullOrEmpty(again)) return false;
            nQuiet++;
            ScBarks.Count("talk quiet");
            if (ScConfig.Verbose || ScConfig.VoiceBarkDebug)
                ScLog.Out("voice talk opener: " + Who(npc) + ": " + l.Key + " again, unvoiced (a re-talk within " + ScConfig.OpenerQuietSeconds.ToString("0")
                          + " s of her last opener: OpenerQuietSeconds)");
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
        /// unvoiced. A voiced pick opens her quiet window.
        /// </summary>
        private static bool Pick(EntityAlive npc, List<string> keys, string person, string why, ref int counter, out string key, out string words, out bool silent)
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
            if (p.Path != null)
            {
                if (last.Count > 64) Prune();
                last[person] = new Last { At = Time.unscaledTime, Key = p.Key };
            }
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
            var sb = new StringBuilder(who);
            Last l;
            string quiet = null;
            if (ScConfig.OpenerQuietSeconds > 0f && last.TryGetValue(PersonKey(npc, m), out l) && Time.unscaledTime - l.At < ScConfig.OpenerQuietSeconds)
                quiet = "a re-talk shows " + l.Key + " \"" + ScBarks.WordsOf(l.Key) + "\" again, unvoiced, for "
                        + (ScConfig.OpenerQuietSeconds - (Time.unscaledTime - l.At)).ToString("0") + " s more; after that ";
            List<string> keys;
            string chance;
            if (own)
            {
                int band = ScMorale.GreetBand(m);
                sb.Append(": your member - ").Append(ScMoraleVoice.MoralePreview(npc, m)).Append("; then ").Append(quiet ?? "")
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
                sb.Append(": another community's member - ").Append(quiet ?? "").Append("the visitor lines");
                keys = VisitorKeys();
                chance = ScConfig.ScGreetVisitors ? "1" : "off (ScGreetVisitors)";
            }
            else
            {
                string rel = ScGreetings.Relation(npc, lp);
                if (rel != "stranger" && rel != "recruit") return sb.Append(": ").Append(rel ?? "no one SC greets for").Append(" - the stock line (no opener of SC's)").ToString();
                sb.Append(": ").Append(rel == "recruit" ? "a prospect - " : "a wild survivor - ").Append(quiet ?? "")
                  .Append(rel == "recruit" ? "greet.recruit" : "greet.stranger").Append(" lines tagged talk");
                keys = TalkKeys(rel == "recruit" ? "greet.recruit" : "greet.stranger");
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
