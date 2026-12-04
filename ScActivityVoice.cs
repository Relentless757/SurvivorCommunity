using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round VO13 (2026-12-03): what a member says during an activity that lasts. The user: "More dialogue lines for activities
    /// with a duration like gym training, shooting range training." The lines are the families
    /// activity.&lt;activity&gt;.&lt;phase&gt; (ScVoiceLines.Activity, from Tools/voice_lines.py's ACTIVITY), each a shuffle bag
    /// (ScBarks.IsBagged: no line comes again before the others have):
    ///  - gym: start (the first tick she works at her piece - not the Assign, which happens wherever she is), during (now and
    ///    then while she works), end;
    ///  - range (an assigned session, firearm or bow): start (at her spot for the session's first string), good / ok / bad (as
    ///    she reacts at the target after a string, by the emote's band), reload (a firearm reloaded during a string), arrows
    ///    (gathering them at the target), end;
    ///  - latrine: start (the first tick she works at her latrine - round FX10: her arrival, as the gym's, not the Assign:
    ///    ScLatrine.VoiceStart from VoiceTick), during (now and then while she cleans), end - round INT10 wired round LT1's
    ///    latrine job to them (ScLatrine's voice hooks and its job tick, VoiceTick).
    /// The end line comes when the session ends done, stopped by a player, or with nothing left to learn (EndSays) - never when
    /// she is hurt, sick, down, away, or the facility, her gun or her ammo went.
    /// Pacing, per member: her "now and then" lines (during, the reactions) only ActivityVoiceGapSeconds after her last activity
    /// line, each with the chance ActivityVoiceChance (a during line is due every one to one and a half gaps); her start and
    /// end lines always try, MinGapSeconds after her last one. A line that cannot be said at once waits (PendingFor: a reaction a
    /// few seconds, the rest longer) and is then dropped; a newer one replaces it.
    /// Gates: ActivityVoice; never while the game is paused (ScVoicePause), in danger (ScTraining.Paused: a fight on her, an
    /// enemy near, a base attack), right after another speaker (ScGreetings.QuietNow: chatter's one-speaker gap), nor when she
    /// cannot speak (ScGreetings.FreeToSpeak: asleep, down, in a talk or an exchange, already speaking, a foe near, no player of
    /// her community within ScChatterRange, or no recording of the family in any of her voices - then nothing is said, see
    /// below; VoiceBarkDebug shows the silent caption as for any bark). Said through ScGreetings.SayActivity: heard by
    /// everyone in earshot (relayed to the clients in multiplayer, positional there too), counted as the last line spoken.
    /// The gym's and the range's task side only marks a moment (Mark: no scope, no speech); the training tick (server, 1 Hz,
    /// her community in scope) says it. Round FX10 (review nit): the latrine task's clip rotation (ScLatrine.CleanStep, server)
    /// ticks her lines itself (ScLatrine.VoiceDuring -> Tick), beside the job's own 1 Hz tick (ScLatrine.VoiceTick). Game time
    /// (Time.time), as the sessions'. Main thread.
    /// Round VO13 review: a reload line (a firearm's, several a session) no longer crowds out the string's score line - it needs
    /// the gap since her last activity line of any kind and rolls at half the chance (ChanceFor), and it does not restart the
    /// clock her score, arrows and during lines wait on (LastPaced). A mark counts only for a session she has started, not
    /// while her start line waits, and only while fresh (MarkFreshSeconds); a score mark is not replaced by a reload's. A line
    /// with no recording in any of her voices is dropped at once and counted on its own (VoiceBarkDebug: never). A member not
    /// ticked for IdleStateSeconds is forgotten, so a caller that stops without SessionEnded leaves nothing behind. Tick may be
    /// called at any rate (the latrine job calls it at each clip and each second): the pacing is by game time.
    /// Round VO13 re-check: her start line is said once a session - a member forgotten that way and ticked again the same day
    /// in the same activity, without SessionEnded between, does not say it again (startedOf: kept over the forget).
    /// </summary>
    public static class ScActivityVoice
    {
        public const string Gym = "gym", Range = "range", Latrine = "latrine";
        public const string Start = "start", During = "during", End = "end";
        public const string Good = "good", Ok = "ok", Bad = "bad", Reload = "reload", Arrows = "arrows";
        /// <summary>Her start and end lines need only this long (game seconds) since her last activity line.</summary>
        public const float MinGapSeconds = 8f;
        /// <summary>
        /// A reaction (a string's score, a reload, the arrows) waits at most this long to be said; the others, PendingSeconds.
        /// </summary>
        public const float ReactionPendingSeconds = 6f, PendingSeconds = 20f;
        /// <summary>Round VO13 review: a task's mark older than this (game seconds) when the tick sees it is ignored.</summary>
        public const float MarkFreshSeconds = 3f;
        /// <summary>Round VO13 review: a reload line rolls at ActivityVoiceChance times this.</summary>
        public const float ReloadChanceFactor = 0.5f;
        /// <summary>Round VO13 review: a member's state not ticked for this long (game seconds) is forgotten.</summary>
        public const float IdleStateSeconds = 120f;

        /// <summary>
        /// One member's activity voice: the activity, her start said, her last line, the next during line, the line waiting.
        /// </summary>
        private sealed class State
        {
            public string Activity;
            public bool Started, Ended;
            public float LastSaid = -999f, NextDuring = -1f;
            public float LastPaced = -999f;        // round VO13 review: her last during, score or arrows line (Paced)
            public float LastTick;                 // round VO13 review: her last Tick (IdleStateSeconds)
            public string Pending;                 // the family waiting to be said (null: none)
            public float PendingUntil;
        }

        /// <summary>Round VO13 re-check: the session whose start line came - its activity and the world day it came on.</summary>
        private sealed class StartedAt
        {
            public string Activity;
            public int Day;
        }

        /// <summary>Round VO13 review: a task's mark and when it was made (game time).</summary>
        private struct MarkAt
        {
            public string Phase;
            public float At;
        }

        /// <summary>By member id (her entity id: unique in the world, whichever community she is in).</summary>
        private static readonly Dictionary<int, State> states = new Dictionary<int, State>();
        /// <summary>The task's marks (Mark), by member id: the latest moment not yet seen by the tick.</summary>
        private static readonly Dictionary<int, MarkAt> marks = new Dictionary<int, MarkAt>();
        /// <summary>
        /// Round VO13 re-check: by member id, the session whose start line came (Tick). Not dropped when her state is forgotten
        /// (IdleStateSeconds), so a state made again does not say it twice; gone at SessionEnded (any end) and Reset.
        /// </summary>
        private static readonly Dictionary<int, StartedAt> startedOf = new Dictionary<int, StartedAt>();
        private static readonly List<int> scratch = new List<int>();
        private static readonly System.Random rnd = new System.Random();
        private static readonly Dictionary<string, int> said = new Dictionary<string, int>(StringComparer.Ordinal);
        private static int dropped, rolledOff, marked, noRecording, staleMarks;

        /// <summary>Per world (ScTraining.Reset): no session is voiced, the counters start over.</summary>
        public static void Reset()
        {
            states.Clear();
            marks.Clear();
            startedOf.Clear();                     // round VO13 re-check
            said.Clear();
            dropped = rolledOff = marked = noRecording = staleMarks = 0;
        }

        // ------------------------------------------------------------------ the rules (pure) ----

        /// <summary>Pure: a phase's family, activity.&lt;activity&gt;.&lt;phase&gt;.</summary>
        public static string Family(string activity, string phase) { return ScBarks.ActivityPrefix + activity + "." + phase; }

        /// <summary>Pure: a string's score band (ScTraining.BandGood, BandOk, BandBad) as its phase.</summary>
        public static string BandPhase(int band) { return band == ScTraining.BandGood ? Good : band == ScTraining.BandOk ? Ok : Bad; }

        /// <summary>
        /// Pure: a session ending so (ScTraining.Finish's why) gets an end line - done, stopped by a player, nothing left to
        /// learn.
        /// </summary>
        public static bool EndSays(string why)
        {
            if (string.IsNullOrEmpty(why)) return false;
            return why == "done" || why == "maxed" || why.StartsWith("stopped", StringComparison.Ordinal);
        }

        /// <summary>Pure: a start or end line (always tried; only MinGapSeconds), not a "now and then" one.</summary>
        public static bool Always(string phase) { return phase == Start || phase == End; }

        /// <summary>
        /// Pure, round VO13 review: a line of this phase restarts the clock her paced lines wait on (LastPaced) - a during line,
        /// a string's score, her arrows; not a start or end line, nor a reload.
        /// </summary>
        public static bool Paced(string phase) { return !Always(phase) && phase != Reload; }

        /// <summary>
        /// Pure: may a line of this phase come now, her last activity line at lastSaid, her last paced one at lastPaced (gap:
        /// ActivityVoiceGapSeconds)? A start or end line: MinGapSeconds after her last line. Round VO13 review: a reload, the gap
        /// after her last line of any kind; a paced line, MinGapSeconds after her last line and the gap after her last paced one
        /// (a reload line in between does not hold back the string's score line).
        /// </summary>
        public static bool GapOk(string phase, float lastSaid, float lastPaced, float now, float gap)
        {
            if (now - lastSaid < MinGapSeconds) return false;
            if (Always(phase)) return true;
            float g = Math.Max(MinGapSeconds, gap);
            return phase == Reload ? now - lastSaid >= g : now - lastPaced >= g;
        }

        /// <summary>Pure, round VO13 review: the chance a due line of this phase is said (a reload's is lower).</summary>
        public static float ChanceFor(string phase, float chance)
        {
            return phase == Reload ? chance * ReloadChanceFactor : chance;
        }

        /// <summary>
        /// Pure, round VO13 review: a new mark replaces one not yet seen (both fresh) - unless the old one is a string's score or
        /// the arrows and the new one a reload.
        /// </summary>
        public static bool MarkReplaces(string oldPhase, string newPhase)
        {
            return oldPhase == null || newPhase != Reload || oldPhase == Reload;
        }

        /// <summary>
        /// Pure, round VO13 re-check: her start line came already this session - the start noted (savedActivity, on world day
        /// savedDay) is of this activity and today's (today: -1, no world - never).
        /// </summary>
        public static bool StartSaid(string savedActivity, int savedDay, string activity, int today)
        {
            return savedActivity != null && savedActivity == activity && today >= 0 && savedDay == today;
        }

        /// <summary>Pure: how long a line of this phase waits to be said (a reaction belongs to its moment).</summary>
        public static float PendingFor(string phase)
        {
            return phase == Good || phase == Ok || phase == Bad || phase == Reload || phase == Arrows ? ReactionPendingSeconds : PendingSeconds;
        }

        /// <summary>
        /// Pure: the next during line's time - one to one and a half gaps from now (roll in [0, 1)), so the gap itself allows it.
        /// </summary>
        public static float NextDuringAt(float now, float gap, double roll)
        {
            return now + Math.Max(MinGapSeconds, gap) * (1f + 0.5f * (float)Math.Max(0.0, Math.Min(1.0, roll)));
        }

        // ------------------------------------------------------------------ the task's side ----

        /// <summary>
        /// The task (any scope): a moment of hers on an assigned range string - a string's score (BandPhase), a reload, her arrows
        /// gathered. Only noted; the training tick says it (Tick). A later mark replaces one not yet seen (MarkReplaces). Round
        /// VO13 review: only for a session she has started (a state the tick made: in game) and not while her start line waits.
        /// </summary>
        public static void Mark(int memberId, string phase)
        {
            if (!ScConfig.ActivityVoice || string.IsNullOrEmpty(phase)) return;
            State st;
            if (!states.TryGetValue(memberId, out st) || st.Ended || !st.Started || StartWaits(st)) return;
            float now = Now();
            MarkAt old;
            if (marks.TryGetValue(memberId, out old) && now - old.At <= MarkFreshSeconds && !MarkReplaces(old.Phase, phase)) return;
            marks[memberId] = new MarkAt { Phase = phase, At = now };
            marked++;
        }

        /// <summary>Round VO13 review: her start line is waiting to be said.</summary>
        private static bool StartWaits(State st)
        {
            return st.Pending != null && st.Pending == Family(st.Activity, Start);
        }

        // ------------------------------------------------------------------ the tick's side ----

        /// <summary>
        /// The training tick (server, 1 Hz, her community in scope), each member in an activity: working - she is at it now (the
        /// gym: at her piece and not paused; the range: at her spot on a string); resumed - the session ran before (a world
        /// loaded mid-session: no start line). Her start line the first time she works, her during line when due, a mark of the
        /// task's, and any line waiting.
        /// </summary>
        public static void Tick(EntityAlive npc, int memberId, string activity, bool working, bool resumed)
        {
            if (!ScConfig.ActivityVoice) return;
            try
            {
                float now = Time.time;
                State st;
                if (!states.TryGetValue(memberId, out st) || st.Ended || st.Activity != activity)
                {
                    // round VO13 re-check: forgotten mid-session (IdleStateSeconds) - her start line is not said again
                    st = new State { Activity = activity, Started = resumed || StartedThisSession(memberId, activity) };
                    states[memberId] = st;
                }
                st.LastTick = now;
                string mark = null;
                MarkAt mk;
                if (marks.TryGetValue(memberId, out mk))
                {
                    marks.Remove(memberId);
                    if (now - mk.At <= MarkFreshSeconds) mark = mk.Phase;      // round VO13 review: a stale one is not spoken of
                    else staleMarks++;
                }
                if (working && !st.Started)
                {
                    st.Started = true;
                    Queue(st, Start, now);
                    startedOf[memberId] = new StartedAt { Activity = activity, Day = Day() };     // round VO13 re-check
                }
                else if (mark != null && st.Started && !StartWaits(st)) Roll(st, mark, now);
                else if (working && ScBarks.KeysOf(Family(activity, During)).Count > 0)
                {
                    if (st.NextDuring < 0f) st.NextDuring = NextDuringAt(now, ScConfig.ActivityVoiceGapSeconds, rnd.NextDouble());
                    else if (now >= st.NextDuring)
                    {
                        st.NextDuring = NextDuringAt(now, ScConfig.ActivityVoiceGapSeconds, rnd.NextDouble());
                        Roll(st, During, now);
                    }
                }
                TrySay(npc, memberId, st, now);
            }
            catch (Exception e)
            {
                ScLog.Once("activity-voice-tick", e);
            }
        }

        /// <summary>
        /// ScTraining.Finish (the latrine job's: ScLatrine.VoiceEnd): her session ends so (why). With an end line due (EndSays) it
        /// waits to be said (TickEnded); else her state goes.
        /// </summary>
        public static void SessionEnded(int memberId, string activity, string why)
        {
            marks.Remove(memberId);
            startedOf.Remove(memberId);            // round VO13 re-check: her next session says its start line
            State st;
            if (!ScConfig.ActivityVoice || !EndSays(why) || !states.TryGetValue(memberId, out st) || !st.Started || st.Activity != activity)
            {
                states.Remove(memberId);
                return;
            }
            st.Ended = true;
            st.Pending = null;
            Queue(st, End, Now());
        }

        /// <summary>
        /// Game time, in a method of its own (NoInlining): ScTraining.Finish calls SessionEnded, and the offline checks run Finish
        /// without Unity - Unity's clock is bound only when a voiced session really ends.
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static float Now() { return Time.time; }

        /// <summary>Round VO13 re-check: the world's day now (-1: no world).</summary>
        private static int Day()
        {
            World w = ScCommunity.World;
            return w != null ? GameUtils.WorldTimeToDays(w.worldTime) : -1;
        }

        /// <summary>
        /// Round VO13 re-check (Tick, making her state): her start line came already in this session of this activity
        /// (startedOf, StartSaid) - the world's day read only when one was noted.
        /// </summary>
        private static bool StartedThisSession(int memberId, string activity)
        {
            StartedAt at;
            return startedOf.TryGetValue(memberId, out at) && StartSaid(at.Activity, at.Day, activity, Day());
        }

        /// <summary>
        /// The training tick (her community in scope), before the sessions: the end lines waiting are said or dropped.
        /// </summary>
        public static void TickEnded()
        {
            if (states.Count == 0) return;
            try
            {
                float now = Time.time;
                scratch.Clear();
                foreach (KeyValuePair<int, State> kv in states) if (kv.Value.Ended) scratch.Add(kv.Key);
                foreach (int id in scratch)
                {
                    State st = states[id];
                    if (st.Pending != null && now <= st.PendingUntil)
                    {
                        if (ScRegistry.GetMember(id) == null) continue;       // another community's: its own pass
                        TrySay(ScCommunity.FindNpc(id), id, st, now);
                        if (st.Pending != null) continue;
                    }
                    else if (st.Pending != null)
                    {
                        dropped++;                                            // waited its time (in any scope: she may be gone)
                        ScLog.Verbose("activity voice (round vo13): member " + id + "'s " + st.Pending + " line dropped - she could not speak in time");
                    }
                    states.Remove(id);
                }
                scratch.Clear();
                // round VO13 review: a member no tick has seen for IdleStateSeconds (her caller stopped without SessionEnded)
                foreach (KeyValuePair<int, State> kv in states) if (!kv.Value.Ended && now - kv.Value.LastTick > IdleStateSeconds) scratch.Add(kv.Key);
                foreach (int id in scratch)
                {
                    states.Remove(id);
                    marks.Remove(id);
                    ScLog.Verbose("activity voice (round vo13): member " + id + " not in an activity for " + IdleStateSeconds + " s - forgotten");
                }
                scratch.Clear();
            }
            catch (Exception e)
            {
                ScLog.Once("activity-voice-ended", e);
            }
        }

        /// <summary>A "now and then" line (during, a reaction): due by the gap, then rolled (ActivityVoiceChance).</summary>
        private static void Roll(State st, string phase, float now)
        {
            if (!GapOk(phase, st.LastSaid, st.LastPaced, now, ScConfig.ActivityVoiceGapSeconds)) return;
            if (rnd.NextDouble() >= ChanceFor(phase, ScConfig.ActivityVoiceChance)) { rolledOff++; return; }
            Queue(st, phase, now);
        }

        private static void Queue(State st, string phase, float now)
        {
            st.Pending = Family(st.Activity, phase);
            st.PendingUntil = now + PendingFor(phase);
        }

        /// <summary>The line waiting, said now if she may speak; dropped once it waited its time (or she is gone).</summary>
        private static void TrySay(EntityAlive npc, int memberId, State st, float now)
        {
            if (st.Pending == null) return;
            if (now > st.PendingUntil || npc == null || npc.IsDead())
            {
                dropped++;
                ScLog.Verbose("activity voice (round vo13): " + (npc != null ? ScCommunity.DisplayName(npc) : "member " + memberId) + "'s " + st.Pending
                              + " line dropped - " + (npc == null || npc.IsDead() ? "no body" : "she could not speak in time"));
                st.Pending = null;
                return;
            }
            string phase = st.Pending.Substring(st.Pending.LastIndexOf('.') + 1);
            List<string> keys = ScBarks.KeysOf(st.Pending);
            // round VO13 review: no recording of it in any of her voices - dropped now, counted on its own (VoiceBarkDebug shows
            // the silent caption instead)
            if (!ScConfig.VoiceBarkDebug && !ScBarks.HasAnyClip(npc, keys))
            {
                noRecording++;
                ScLog.Verbose("activity voice (round vo13): " + ScCommunity.DisplayName(npc) + " has no recording of " + st.Pending + " - not said");
                st.Pending = null;
                return;
            }
            // it waits: her own last line too recent (an end line right after a reaction), paused, danger, another speaker
            if (!GapOk(phase, st.LastSaid, st.LastPaced, now, ScConfig.ActivityVoiceGapSeconds)) return;
            if (ScVoicePause.Now || ScTraining.Paused(npc) || !ScGreetings.QuietNow()) return;
            float sq;
            if (!ScGreetings.FreeToSpeak(npc, keys, out sq)) return;
            string where = st.Activity == Gym ? "at the gym" : st.Activity == Range ? "at the range" : st.Activity == Latrine ? "cleaning the latrines" : st.Activity;
            if (!ScGreetings.SayActivity(npc, st.Pending, where + " (" + phase + ")")) return;
            st.LastSaid = now;
            if (Paced(phase)) st.LastPaced = now;
            int n;
            said.TryGetValue(st.Pending, out n);
            said[st.Pending] = n + 1;
            ScLog.Out("activity voice (round vo13): " + ScCommunity.DisplayName(npc) + " (" + npc.entityId + ") " + where + ", " + phase + ": "
                      + (ScBarks.LastOf(st.Pending) ?? st.Pending));
            st.Pending = null;
        }

        // ------------------------------------------------------------------ console ----

        /// <summary>
        /// sc voice activity &lt;activity&gt; &lt;phase&gt;: a line of that family said now on this survivor (no gap, chance or
        /// quiet rule; a test aid).
        /// </summary>
        public static string ForceNow(string activity, string phase, EntityAlive npc)
        {
            if (npc == null) return "no survivor";
            string fam = Family(activity, phase);
            List<string> keys = ScBarks.KeysOf(fam);
            if (keys.Count == 0) return "no lines in " + fam;
            if (!ScBarks.HasAnyClip(npc, keys) && !ScConfig.VoiceBarkDebug)
                return ScCommunity.DisplayName(npc) + " has no recording of " + fam + " (VoiceBarkDebug shows the silent caption)";
            if (!ScGreetings.SayActivity(npc, fam, "console")) return ScCommunity.DisplayName(npc) + " says nothing now (paused, asleep, down or speaking?)";
            return ScCommunity.DisplayName(npc) + " said " + (ScBarks.LastOf(fam) ?? fam) + ": \"" + ScBarks.WordsOf(ScBarks.LastOf(fam)) + "\"";
        }

        /// <summary>sc voice activity: the settings, the members voiced now, what was said this session.</summary>
        public static string Status()
        {
            var parts = new List<string>();
            foreach (KeyValuePair<string, int> kv in said) parts.Add(kv.Key.Substring(ScBarks.ActivityPrefix.Length) + " " + kv.Value);
            parts.Sort(StringComparer.Ordinal);
            int waiting = 0;
            foreach (State st in states.Values) if (st.Pending != null) waiting++;
            return "activity lines (round vo13): " + (ScConfig.ActivityVoice
                       ? "on, gap " + ScConfig.ActivityVoiceGapSeconds.ToString("0", CultureInfo.InvariantCulture) + " s at "
                         + ScConfig.ActivityVoiceChance.ToString("0.##", CultureInfo.InvariantCulture)
                       : "off")
                   + "; " + states.Count + " member(s) in an activity, " + waiting + " line(s) waiting; " + marked + " moment(s) marked ("
                   + staleMarks + " too old when seen), " + rolledOff + " skipped by the chance, " + dropped + " dropped (no chance to speak), "
                   + noRecording + " not said (no recording); said: " + (parts.Count > 0 ? string.Join(", ", parts.ToArray()) : "none");
        }
    }
}
