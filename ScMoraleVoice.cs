using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round vo10 (2026-11-28, research\voices_v10\V10_PLAN.md): members speak when morale is low. Sixteen recorded lines
    /// (ScVoiceLines.Morale, written by Tools/voice_lines.py: the families morale.uneasy and morale.breaking, 8 each), each
    /// tagged with where it may play, said at four moments - the user's decisions of 2026-11-28 (the plan's section 8):
    ///  - Chatter (ScGreetings.Chatter, ChatterPick): when the chatter tick has picked a resident whose band is low, the line is
    ///    a "chatter" one of hers with the share MoraleChatterUneasy (0.4) or MoraleChatterBreaking (0.6; Breaking and Uneasy
    ///    lines 3 to 1), else ordinary chatter - the same tick, so no extra lines. After any morale line the community's
    ///    chatter is ordinary for MoraleChatterGapSeconds (300 s). Each family is a shuffle bag (ScBarks.FromBag).
    ///  - The talk opener (XUiC_ScDialogLine, TalkOpener): a talk with one of the talking player's own members opens with a
    ///    "talk" line of her band instead of 0-XNPCCore's "Hello friend, how can I help you?" (SdcsNPC / start), with the chance
    ///    MoraleTalkUneasy (0.35) or MoraleTalkBreaking (0.7); the member threatening to leave always, with her "threat" line;
    ///    the same member at most every MoraleTalkSeconds (600 s). One pick per talk: back at the root the same line shows (the
    ///    repeat rule keeps its clip from replaying). The menu is unchanged. Round vo11: this is the first step of
    ///    ScOpeners.TalkOpener (MoraleOpener), which keeps the per-talk state; when it gives way an ordinary opener follows.
    ///  - The drop line (ScMorale.Recompute, TrackBand): when community morale drops into Uneasy or Breaking and stays there
    ///    MoraleDropHoldSeconds (60 s), the nearest free member at home or following, within ScChatterRange of a player, says a
    ///    "drop" line of that band - once per band per in-game day for the community; nobody near, no line (not queued).
    ///  - The threat (ScMorale.Daily, OnThreat): the member who threatens to leave at the rollover says her "threat" line
    ///    (morale.breaking.2) right after the tell, when she is free to speak within ScChatterRange of a player and nobody
    ///    else has just spoken (ScGreetings.QuietNow).
    /// And a member at home at Breaking greets no one (ScGreetings.Relation, Cold).
    /// Whose band: chatter, the talk opener and the greeting rule read the speaker's own (ScMorale.SpeakerBand: her mood; the
    /// threatener is Breaking), the drop line community morale (ScMorale.Band of Community.Morale) - one number, one speaker.
    /// Every line is clip-only, as every bark: with no recording in any of her voices nothing changes (ordinary chatter, the
    /// usual greeting, no drop line) - except with VoiceBarkDebug, which shows the words of a silent one. MoraleVoiceLines
    /// turns all of it off.
    /// Multiplayer: chatter, the drop line and the threat are said on the server and relayed as any bark (NetPackageScVoice
    /// already carries the key and the voice; each client captions from its own Localization: ScBarks.WordsOf) - no new field,
    /// so the protocol is unchanged. The talk opener is the talking player's own machine's, read from its copy of the registry
    /// (the moods every 5 s, the threat with the snapshot), as the community window reads them.
    /// </summary>
    public static class ScMoraleVoice
    {
        public const string Uneasy = "morale.uneasy", Breaking = "morale.breaking";
        public const string TagChatter = "chatter", TagTalk = "talk", TagDrop = "drop", TagThreat = "threat";
        /// <summary>A Breaking speaker's chatter says a Breaking line this often, else an Uneasy one (3 to 1: five Breaking lines don't wear out).</summary>
        private const double BreakingShare = 0.75;
        /// <summary>0-XNPCCore's talk opener: the statement start of its dialog SdcsNPC ("Hello friend, how can I help you?").</summary>
        private const string GreetingDialog = "SdcsNPC", GreetingStatement = "start";

        private static readonly System.Random rnd = new System.Random();
        /// <summary>When each community last heard a morale line (real time), by community id: the chatter's gap.</summary>
        private static readonly Dictionary<int, float> lastLine = new Dictionary<int, float>();
        /// <summary>When each member last opened a talk with a morale line (real time), on this machine, by person (PersonKey).</summary>
        private static readonly Dictionary<string, float> talkAt = new Dictionary<string, float>(StringComparer.Ordinal);
        // round vo11: the talk open now (its respondent, whether its opener was rolled, the pick) moved to ScOpeners, which asks
        // MoraleOpener first; this file keeps the morale opener's own cooldown (talkAt)

        /// <summary>The drop line's band tracker, one per community (ScHomeState, as the HUD's timers).</summary>
        private sealed class BandState
        {
            /// <summary>The band morale has settled in (ScMorale.Band; -1: not looked at yet this session).</summary>
            public int Settled = -1;
            /// <summary>A worse band morale is in but has not held MoraleDropHoldSeconds yet (-1: none), and since when (real time).</summary>
            public int Pending = -1;
            public float Since;
            /// <summary>The in-game day each band's drop line was last said.</summary>
            public int UneasyDay = -1, BreakingDay = -1;
        }

        private static readonly ScHomeState<BandState> bands = new ScHomeState<BandState>();
        private static int nChatter, nTalk, nDrop, nThreat, nDropNobody, nDropToday, nThreatAway, nTalkWait;

        /// <summary>Per world (ScVoice.Reset): no gaps, no cooldowns, no talk, the trackers and the counters start over.</summary>
        public static void Reset()
        {
            lastLine.Clear();
            talkAt.Clear();
            bands.Reset();                 // round vo11: the talk's own state is ScOpeners' (ScOpeners.Reset)
            nChatter = nTalk = nDrop = nThreat = nDropNobody = nDropToday = nThreatAway = nTalkWait = 0;
        }

        internal static string WordOf(int band)        // round vo11: internal (ScGreetings, ScOpeners)
        {
            return band == ScMorale.BandBreaking ? "breaking" : band == ScMorale.BandUneasy ? "uneasy" : "steady";
        }

        private static string FamilyFor(int band)
        {
            return band == ScMorale.BandBreaking ? Breaking : Uneasy;
        }

        /// <summary>Who the talk cooldown is about: the member, by her member id (round vo10 review: two members may share a name).</summary>
        private static string PersonKey(Member m)
        {
            return "m:" + m.Id;
        }

        // ------------------------------------------------------------------ the greeting rule ----

        /// <summary>
        /// The user's decision 5: this member is at Breaking (her mood, or she threatens to leave), so she does not greet the player
        /// at home (ScGreetings.Relation). False with MoraleVoiceLines off.
        /// </summary>
        public static bool Cold(Member m)
        {
            return ScConfig.MoraleVoiceLines && m != null && ScMorale.SpeakerBand(m) == ScMorale.BandBreaking;
        }

        // ------------------------------------------------------------------ chatter ----

        /// <summary>
        /// ScGreetings.Chatter, the resident the chatter tick picked: true when she says a morale line instead of ordinary chatter -
        /// her band is low, the community's gap has passed, the share's roll hit, and one of her voices has a recording of the
        /// chosen family's "chatter" lines (VoiceBarkDebug: any). family, keys and why: what to say (why for the log).
        /// </summary>
        internal static bool ChatterPick(EntityAlive npc, out string family, out List<string> keys, out string why)
        {
            family = null;
            keys = null;
            why = null;
            if (!ScConfig.MoraleVoiceLines || npc == null) return false;
            Member m = ScRegistry.GetMember(npc.entityId);
            if (m == null) return false;
            int band = ScMorale.SpeakerBand(m);
            if (band == ScMorale.BandSteady || !GapPassed(m.CommunityId)) return false;
            double share = band == ScMorale.BandBreaking ? ScConfig.MoraleChatterBreaking : ScConfig.MoraleChatterUneasy;
            if (rnd.NextDouble() >= share) return false;
            string fam = band == ScMorale.BandBreaking && rnd.NextDouble() < BreakingShare ? Breaking : Uneasy;
            List<string> k = ScBarks.KeysTagged(fam, TagChatter);
            if (k.Count == 0 || (!ScConfig.VoiceBarkDebug && !ScBarks.HasAnyClip(npc, k))) return false;
            family = fam;
            keys = k;
            why = "chatter at home (" + WordOf(band) + ")";
            return true;
        }

        /// <summary>The community's chatter gap after a morale line has passed (MoraleChatterGapSeconds).</summary>
        private static bool GapPassed(int cid)
        {
            float at;
            return !lastLine.TryGetValue(cid, out at) || Time.unscaledTime - at >= ScConfig.MoraleChatterGapSeconds;
        }

        /// <summary>A morale line was said on this member (ScGreetings): her community's gap starts, and the counters count it.</summary>
        internal static void NoteLine(EntityAlive npc, string tag)
        {
            Member m = npc != null ? ScRegistry.GetMember(npc.entityId) : null;
            lastLine[m != null ? m.CommunityId : ScRegistry.CurrentId] = Time.unscaledTime;
            if (tag == TagChatter) nChatter++;
            else if (tag == TagDrop) nDrop++;
            else if (tag == TagThreat) nThreat++;
        }

        // ------------------------------------------------------------------ the talk opener ----

        /// <summary>The statement is 0-XNPCCore's talk opener: start in its dialog SdcsNPC (the dialog found as ScVoice.ClipFor finds it). Round vo11: internal (ScOpeners).</summary>
        internal static bool IsGreeting(Dialog dialog, BaseStatement st)
        {
            if (st == null || !string.Equals(st.ID, GreetingStatement, StringComparison.OrdinalIgnoreCase)) return false;
            Dialog owner = st.OwnerDialog;
            if (owner == null && dialog != null)
            {
                owner = dialog;
                for (int depth = 0; owner.ChildDialog != null && depth < 8; depth++) owner = owner.ChildDialog;
            }
            return owner != null && string.Equals(owner.ID, GreetingDialog, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// The morale step of a talk's opener (round vo11: ScOpeners.TalkOpener asks it first, once per talk; it keeps the
        /// per-talk state): true when the talk opens with a morale line instead - key (for the voice, tried first as a request
        /// line's: ScVoice.OnLine), words (the panel's line and MothUI's card) and whether one of her voices has it (recorded;
        /// false only with VoiceBarkDebug). Only for one of the talking player's own members (another community's member is
        /// talk-only). Clip-only: with no recording in any of her voices it gives way (VoiceBarkDebug: the words of a silent one).
        /// Any machine: the talking player's own.
        /// </summary>
        internal static bool MoraleOpener(EntityAlive npc, out string key, out string words, out bool recorded)
        {
            key = null;
            words = null;
            recorded = false;
            if (npc == null) return false;
            if (!ScConfig.MoraleVoiceLines || !(ScConfig.VoiceLines || ScConfig.VoiceBarkDebug) || !ScRegistry.Ready) return false;
            try
            {
                Member m = ScRegistry.GetMember(npc.entityId);
                EntityPlayer lp = ScCommunity.LocalPlayer;
                if (m == null || lp == null || !ScGates.IsOwnMember(npc, lp)) return false;
                bool threat = ScMorale.Threatens(m);
                int band = ScMorale.SpeakerBand(m);
                if (band == ScMorale.BandSteady) return false;
                string person = PersonKey(m);
                float at;
                if (talkAt.TryGetValue(person, out at) && Time.unscaledTime - at < ScConfig.MoraleTalkSeconds)
                {
                    nTalkWait++;
                    return false;
                }
                double chance = threat ? 1.0 : band == ScMorale.BandBreaking ? ScConfig.MoraleTalkBreaking : ScConfig.MoraleTalkUneasy;
                if (rnd.NextDouble() >= chance) return false;
                string fam = FamilyFor(band);
                ScBarks.Pick p = ScBarks.Resolve(npc, ScBarks.KeysTagged(fam, threat ? TagThreat : TagTalk));
                if (p == null || string.IsNullOrEmpty(p.Words)) return false;
                if (p.Path == null && !ScConfig.VoiceBarkDebug)
                {
                    ScBarks.Count("talk silent " + fam);
                    return false;
                }
                ScBarks.NoteSaid(fam, p.Key);
                ScBarks.Count("talk " + fam);
                talkAt[person] = Time.unscaledTime;
                // round vo10 (review): on the host an opener counts for the community's chatter gap too, so no morale chatter
                // follows it seconds later (a client's own talk is its own: the server never hears of it)
                if (ScCommunity.IsHost) lastLine[m.CommunityId] = Time.unscaledTime;
                nTalk++;
                if (ScConfig.Verbose || ScConfig.VoiceBarkDebug)
                    ScLog.Out("voice talk opener: " + ScCommunity.DisplayName(npc) + " (" + npc.entityId + ") (" + (threat ? "threatens to leave" : WordOf(band))
                              + ", mood " + m.Mood + "): " + p.Key + (p.Path != null ? " in " + p.Voice : " (silent, no recording)"));
                key = p.Key;
                words = p.Words;
                recorded = p.Path != null;
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("morale-voice-talk", e);
                return false;
            }
        }

        /// <summary>
        /// Round vo11: sc voice opener's preview of the morale step for this member - whether it could open her next talk and at
        /// what chance, or why not (null: not one of the talking player's own members). Nothing is rolled or noted.
        /// </summary>
        internal static string MoralePreview(EntityAlive npc, Member m)
        {
            if (npc == null || m == null) return null;
            if (!ScConfig.MoraleVoiceLines) return "morale opener off (MoraleVoiceLines)";
            bool threat = ScMorale.Threatens(m);
            int band = ScMorale.SpeakerBand(m);
            if (band == ScMorale.BandSteady) return "no morale opener (her own mood " + m.Mood + " is steady)";
            float at;
            if (talkAt.TryGetValue(PersonKey(m), out at) && Time.unscaledTime - at < ScConfig.MoraleTalkSeconds)
                return "morale opener held for " + (ScConfig.MoraleTalkSeconds - (Time.unscaledTime - at)).ToString("0") + " s (MoraleTalkSeconds)";
            double chance = threat ? 1.0 : band == ScMorale.BandBreaking ? ScConfig.MoraleTalkBreaking : ScConfig.MoraleTalkUneasy;
            List<string> keys = ScBarks.KeysTagged(FamilyFor(band), threat ? TagThreat : TagTalk);
            return "morale opener first, at " + chance.ToString("0.##") + " (" + (threat ? "threatens to leave" : WordOf(band)) + ", " + keys.Count + " line(s), "
                   + (ScBarks.HasAnyClip(npc, keys) ? "recorded" : "no recording") + ")";
        }

        // ------------------------------------------------------------------ the drop line ----

        /// <summary>
        /// ScMorale.Recompute (server, every 5 s and after every change; the community in scope): follows community morale's band.
        /// A rise settles at once and ends a pending drop; a drop must hold MoraleDropHoldSeconds (a round of drinks ending, or
        /// morale moving one point around 50, sets nothing off), and waits while someone else is speaking; then the drop line is
        /// said once per band per in-game day. The first look this session only notes the band (no line for where it stands).
        /// </summary>
        internal static void TrackBand(Community c)
        {
            if (c == null || !ScRegistry.Loaded) return;
            BandState s = bands.Current;
            if (ScRegistry.Members.Count == 0)
            {
                s.Settled = s.Pending = -1;
                return;
            }
            int band = ScMorale.Band(c.Morale);
            float now = Time.unscaledTime;
            if (s.Settled < 0 || band >= s.Settled)
            {
                s.Settled = band;
                s.Pending = -1;
                return;
            }
            if (band != s.Pending)
            {
                s.Pending = band;
                s.Since = now;
                return;
            }
            if (now - s.Since < ScConfig.MoraleDropHoldSeconds) return;
            bool speak = ScConfig.MoraleVoiceLines && ScConfig.MoraleDropLine;
            if (speak && !ScGreetings.QuietNow()) return;          // another line is being said: the next look tries again
            s.Settled = band;
            s.Pending = -1;
            if (!speak) return;
            int today = ScCommunity.Today;
            if ((band == ScMorale.BandBreaking ? s.BreakingDay : s.UneasyDay) == today)
            {
                nDropToday++;
                ScLog.Verbose("morale voice: community morale " + c.Morale + " dropped into " + WordOf(band) + " again today - its line was said already");
                return;
            }
            bool said;
            try { said = SayDrop(band, c.Morale); }
            catch (Exception e)
            {
                ScLog.Once("morale-voice-drop", e);         // its own key: ScMorale.Recompute's catch would hide later morale faults
                return;
            }
            if (!said) return;
            if (band == ScMorale.BandBreaking) s.BreakingDay = today;
            else s.UneasyDay = today;
        }

        /// <summary>The drop line of this band on the nearest free member at home or following (ScGreetings.NearestFree).</summary>
        private static bool SayDrop(int band, int morale)
        {
            string fam = FamilyFor(band);
            List<string> keys = ScBarks.KeysTagged(fam, TagDrop);
            EntityAlive npc = ScGreetings.NearestFree(keys);
            if (npc == null)
            {
                nDropNobody++;
                ScLog.Verbose("morale voice: community morale " + morale + " dropped into " + WordOf(band) + " - no member free to say it near a player (not queued)");
                return false;
            }
            return ScGreetings.SayMorale(npc, fam, keys, "morale drop (" + WordOf(band) + ", community morale " + morale + ")", TagDrop);
        }

        // ------------------------------------------------------------------ the threat ----

        /// <summary>
        /// ScMorale.Daily, right after the scThreatens tell (server, the community in scope): the member who threatens to leave
        /// says her threat line, when her body is free to speak within ScChatterRange of a player (ScGreetings.FreeToSpeak: awake,
        /// not down, not busy, not fighting, not in a talk) and nobody has just spoken (ScGreetings.QuietNow: no overlap with
        /// a drop line or chatter). Otherwise the tell alone, as before.
        /// </summary>
        internal static void OnThreat(Member worst)
        {
            try
            {
                if (!ScConfig.MoraleVoiceLines || !ScConfig.MoraleThreatLine || worst == null || !ScCommunity.IsHost) return;
                EntityAlive npc = ScCommunity.FindNpc(worst.Id);
                List<string> keys = ScBarks.KeysTagged(Breaking, TagThreat);
                float sq;
                if (npc == null || !ScGreetings.FreeToSpeak(npc, keys, out sq))
                {
                    nThreatAway++;
                    ScLog.Verbose("morale voice: " + worst.Name + " threatens to leave - not free to say it near a player (asleep, away, busy or no recording): the tell alone");
                    return;
                }
                float justAt;
                if (lastLine.TryGetValue(worst.CommunityId, out justAt) && Time.unscaledTime - justAt < 4f)
                {
                    // round vo10 (review): her own community's low-morale line has just been said (a drop line at the same rollover) -
                    // not over it. (delta check m2: only that community's line - the host-wide QuietNow would let any player's
                    // greeting or another community's chatter drop this one-shot line on a busy server)
                    nThreatAway++;
                    ScLog.Verbose("morale voice: " + worst.Name + " threatens to leave - another line was just said: the tell alone");
                    return;
                }
                ScGreetings.SayMorale(npc, Breaking, keys, "threatens to leave", TagThreat);
            }
            catch (Exception e)
            {
                ScLog.Once("morale-voice-threat", e);
            }
        }

        // ------------------------------------------------------------------ console ----

        /// <summary>
        /// sc voice morale &lt;uneasy|breaking|drop|threat&gt; [id|name] (a test aid): a line now on that member (a community member's
        /// body only), or the nearest member
        /// free to say it (the chatter's rules: near a player, awake, not busy) - uneasy / breaking a chatter line of that family,
        /// drop the drop line of community morale's band (Uneasy while it is Steady), threat the threat line. The share, the
        /// gap, the hold and the day are ignored; a recording is still needed (VoiceBarkDebug: a silent one shows).
        /// </summary>
        public static string ForceNow(string what, EntityAlive npc)
        {
            string fam, tag;
            int morale = ScRegistry.Community.Morale;
            switch (what)
            {
                case "uneasy": fam = Uneasy; tag = TagChatter; break;
                case "breaking": fam = Breaking; tag = TagChatter; break;
                case "drop":
                {
                    int band = ScMorale.Band(morale);
                    fam = FamilyFor(band == ScMorale.BandSteady ? ScMorale.BandUneasy : band);
                    tag = TagDrop;
                    break;
                }
                case "threat": fam = Breaking; tag = TagThreat; break;
                default: return null;
            }
            List<string> keys = ScBarks.KeysTagged(fam, tag);
            if (keys.Count == 0) return "no " + fam + " line is tagged " + tag;
            // round vo10 (review): only a community member's body speaks these lines
            if (npc != null && ScRegistry.GetMember(npc.entityId) == null)
                return ScCommunity.DisplayName(npc) + " (" + npc.entityId + ") is not a community member - only members say the low-morale lines";
            if (npc == null && tag == TagThreat)
            {
                Member t = ScRegistry.GetMember(ScRegistry.Community.ThreatMemberId);
                if (t != null) npc = ScCommunity.FindNpc(t.Id);
            }
            if (npc == null) npc = ScGreetings.NearestFree(keys);
            if (npc == null)
                return "no member at home or following within " + ScConfig.ScChatterRange + " m of a player who could say a " + fam + " " + tag + " line now (asleep, busy, fighting, or no recording"
                       + (ScConfig.VoiceBarkDebug ? "" : "; VoiceBarkDebug lets silent ones through") + ")";
            string who = ScCommunity.DisplayName(npc) + " (" + npc.entityId + ")";
            if (!ScConfig.VoiceBarkDebug && !ScBarks.HasAnyClip(npc, keys)) return who + ": none of her voices has a " + fam + " " + tag + " recording - silent (VoiceBarkDebug shows a silent one)";
            if (!ScGreetings.SayMorale(npc, fam, keys, "console (" + what + ")", tag)) return who + " said nothing (asleep or down?)";
            string key = ScBarks.LastOf(fam);
            return who + " says " + key + ": \"" + ScBarks.WordsOf(key) + "\"";
        }

        /// <summary>sc voice morale / sc voice barks: the switches, this session's counts, the drop tracker, the gap and each member's band.</summary>
        public static string Status(bool members)
        {
            var sb = new StringBuilder();
            sb.Append("morale lines ").Append(ScConfig.MoraleVoiceLines ? "on" : "off").Append(" (").Append(nChatter).Append(" chatter, ").Append(nTalk)
              .Append(" talk openers here (").Append(nTalkWait).Append(" held by MoraleTalkSeconds), ").Append(nDrop).Append(" drop lines (")
              .Append(nDropNobody).Append(" with nobody near, ").Append(nDropToday).Append(" said already that day), ").Append(nThreat).Append(" threats (")
              .Append(nThreatAway).Append(" not near a player) this session)");
            if (!members) return sb.ToString();
            Community c = ScRegistry.Community;
            sb.Append("; community morale ").Append(c.Morale).Append(" (").Append(WordOf(ScMorale.Band(c.Morale))).Append(')');
            BandState s;
            if (bands.TryGet(ScRegistry.CurrentId, out s) && s.Settled >= 0)
            {
                sb.Append(", settled ").Append(WordOf(s.Settled));
                if (s.Pending >= 0) sb.Append(", dropping to ").Append(WordOf(s.Pending)).Append(" for ").Append((Time.unscaledTime - s.Since).ToString("0")).Append(" s");
                int today = ScCommunity.Today;
                if (s.UneasyDay == today) sb.Append(", uneasy line said today");
                if (s.BreakingDay == today) sb.Append(", breaking line said today");
            }
            float at;
            if (lastLine.TryGetValue(ScRegistry.CurrentId, out at) && Time.unscaledTime - at < ScConfig.MoraleChatterGapSeconds)
                sb.Append("; chatter gap ").Append((ScConfig.MoraleChatterGapSeconds - (Time.unscaledTime - at)).ToString("0")).Append(" s left");
            int n = 0;
            foreach (Member m in ScRegistry.Members.Values)
            {
                if (n++ >= 16) { sb.Append(", ..."); break; }
                sb.Append(n == 1 ? "; members: " : ", ").Append(m.Name).Append(' ').Append(m.Mood).Append(' ').Append(WordOf(ScMorale.SpeakerBand(m)));
                if (ScMorale.Threatens(m)) sb.Append(" (threatens to leave)");
                float t;
                if (talkAt.TryGetValue(PersonKey(m), out t) && Time.unscaledTime - t < ScConfig.MoraleTalkSeconds)
                    sb.Append(" (talk opener in ").Append((ScConfig.MoraleTalkSeconds - (Time.unscaledTime - t)).ToString("0")).Append(" s)");
            }
            return sb.ToString();
        }
    }
}
