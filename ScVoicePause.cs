using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round VO13 (2026-12-03): SC's voices and the paused game. The user: "Even when the game is paused I hear dialogue
    /// sometimes." Single player's pause menu (vanilla GameManager.updatePauseState) sets Time.timeScale to 0 and pauses every
    /// AudioSource Audio.Manager played (PauseGameplayAudio), resuming them after (UnPauseGameplayAudio). SC's own sources were
    /// never on that list, and SC's voice ticks run on Time.unscaledTime (ModEvents.GameUpdate fires every frame while paused),
    /// so a line already playing went on and new ones started. Multiplayer never pauses (vanilla forces it off), so this is
    /// single player only. Each frame (ScBarks.Tick) this class:
    ///  - sees the pause begin: SC's own sources playing (each speaker's ScVoice child, the radio's) pause, as vanilla's do, and
    ///    their clips are pinned in ScClipCache; SC's lines on Voice Control's player stop (ScVoice.StopVcLinesForPause:
    ///    Voice Control's public Stop(), never its AudioSource's playback);
    ///  - while paused: no SC line starts (Now: ScVoice.Play and PlayBark refuse, the barks, chatter, greetings, taunts, small
    ///    talk and activity lines with them; ScRadioTalk's queue waits; Voice Control's own lines are refused at the voice gate),
    ///    and a source that started anyway is paused too;
    ///  - sees it end: the sources it paused go on from where they were, their clips kept for the time they have left, and the
    ///    real-time marks SC keeps (a bark's busy mark, the talk line's end, the radio queue's waits) move on by the time paused.
    /// One log line when a pause stopped or held something, and one at the resume when lines were not started meanwhile.
    /// Round VO13 review:
    ///  - an answer of Voice Control's to the player that arrives while paused (ScVoice.DeferWhilePaused) is held here, not
    ///    dropped, and the same call made again at the resume, in order (HoldCall; at most MaxHeldCalls);
    ///  - the clips it pinned are unpinned when their source goes on, is stopped by SC, is gone, or the world ends (pinned);
    ///  - the resume also moves greetings' and chatter's real-time marks on (ScGreetings.ShiftForPause).
    /// Round VO13 re-check:
    ///  - while answers are held (HoldingCalls), a new one waits behind them even with the game resumed (the frame between the
    ///    unpause and this tick), so they are made in the order they came;
    ///  - quitting to the main menu from the pause menu unpauses the game with the world already gone (GameManager.Disconnect,
    ///    StopServers, SaveAndCleanupWorld): the held answers are then dropped, not made, their callbacks not run (WorldGone);
    ///  - the replay has its own try in Tick, so a throw earlier in the resume never strands the held answers.
    /// </summary>
    public static class ScVoicePause
    {
        private static bool paused;
        private static float pausedAt;
        /// <summary>The sources this pause paused (resumed when it ends).</summary>
        private static readonly List<AudioSource> held = new List<AudioSource>();
        private static readonly List<AudioSource> scratch = new List<AudioSource>();
        /// <summary>Round VO13 review: the clips this pause pinned in ScClipCache (unpinned at resume, Forget, Reset).</summary>
        private static readonly List<AudioClip> pinned = new List<AudioClip>();

        /// <summary>Round VO13 review: a call of Voice Control's held for the resume - an answer to the player.</summary>
        private sealed class HeldCall
        {
            public string What;
            public UnityEngine.Object Owner;     // Voice Control's player: gone by the resume - its callbacks run instead
            public bool HasOwner;
            public Action Replay, GiveUp;
        }

        /// <summary>Round VO13 review: the answers held (under refusedLock: Voice Control may call from anywhere).</summary>
        private static readonly List<HeldCall> heldCalls = new List<HeldCall>();
        /// <summary>Round VO13 review: more answers than this in one pause are dropped (a runaway caller).</summary>
        public const int MaxHeldCalls = 32;
        private static int callsHeld, callsReplayed, callsGone, callsDropped;
        /// <summary>Lines not started during this pause, by what they were (the resume's log line).</summary>
        private static readonly Dictionary<string, int> refusedNow = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly object refusedLock = new object();
        private static int pauses, sourcesPaused, sourcesResumed, vcStopped, refused;
        private static float pausedTotal;

        /// <summary>
        /// The game is paused now (GameManager.IsPaused: single player's pause menu, a bug report, the options). A plain field
        /// read - no Unity object test - so the voice gate may ask it from wherever Voice Control calls.
        /// </summary>
        public static bool Now
        {
            get
            {
                GameManager gm = GameManager.Instance;
                return (object)gm != null && gm.IsPaused();
            }
        }

        /// <summary>Per world (ScVoice.Reset): nothing held, the counters start over.</summary>
        public static void Reset()
        {
            paused = false;
            held.Clear();
            for (int i = 0; i < pinned.Count; i++) ScClipCache.Unpin(pinned[i]);    // round VO13 review
            pinned.Clear();
            lock (refusedLock)
            {
                refusedNow.Clear();
                heldCalls.Clear();               // round VO13 review: the world ended - nothing of it is replayed
            }
            pauses = sourcesPaused = sourcesResumed = vcStopped = refused = 0;
            callsHeld = callsReplayed = callsGone = callsDropped = 0;
            pausedTotal = 0f;
        }

        /// <summary>
        /// Round VO13 review (ScVoice.DeferWhilePaused, from wherever Voice Control calls): an answer to the player held for the
        /// resume - replay makes the same call again then; giveUp runs its callbacks instead when its owner is gone. False when
        /// MaxHeldCalls are held already (then it is dropped as any other line).
        /// </summary>
        internal static bool HoldCall(string what, UnityEngine.Object owner, Action replay, Action giveUp)
        {
            if (replay == null) return false;
            lock (refusedLock)
            {
                if (heldCalls.Count >= MaxHeldCalls) return false;
                heldCalls.Add(new HeldCall { What = what, Owner = owner, HasOwner = (object)owner != null, Replay = replay, GiveUp = giveUp });
                callsHeld++;
            }
            return true;
        }

        /// <summary>
        /// Round VO13 re-check: answers of Voice Control's are held now (paused, or resumed and not yet made again). A new answer
        /// waits behind them (ScVoice.DeferWhilePaused, Patches_VoiceControl.Replay), so none overtakes them at the resume.
        /// </summary>
        public static bool HoldingCalls
        {
            get { lock (refusedLock) return heldCalls.Count > 0; }
        }

        /// <summary>A line was not started because the game is paused (what: "a bark", "a talk line", ...).</summary>
        public static void NoteRefused(string what)
        {
            string k = what ?? "a line";
            lock (refusedLock)             // the voice gate's sinks may ask from wherever Voice Control calls them
            {
                refused++;
                int n;
                refusedNow.TryGetValue(k, out n);
                refusedNow[k] = n + 1;
            }
        }

        /// <summary>
        /// SC stopped this source itself while the game was paused (ScVoice.Stop): it is not resumed. Round VO13 review: its clip
        /// is unpinned.
        /// </summary>
        public static void Forget(AudioSource s)
        {
            if ((object)s == null || held.Count == 0) return;
            bool was = false;
            for (int i = held.Count - 1; i >= 0; i--) if ((object)held[i] == (object)s) { held.RemoveAt(i); was = true; }
            AudioClip c = was && s != null ? s.clip : null;
            if (c == null) return;
            for (int i = pinned.Count - 1; i >= 0; i--) if ((object)pinned[i] == (object)c) pinned.RemoveAt(i);
            ScClipCache.Unpin(c);
        }

        /// <summary>This source is one the paused game holds (paused here, not ended): ScRadioTalk's line waits for it.</summary>
        public static bool Holds(AudioSource s)
        {
            if (!paused || (object)s == null) return false;
            for (int i = 0; i < held.Count; i++) if ((object)held[i] == (object)s) return true;
            return false;
        }

        /// <summary>
        /// Every frame (ScBarks.Tick, ModEvents.GameUpdate): the pause began or ended, or (while paused) a source of SC's started
        /// anyway is paused too. True while the game is paused.
        /// </summary>
        public static bool Tick()
        {
            bool p;
            try { p = Now; }
            catch (Exception e)
            {
                ScLog.Once("voice-pause-state", e);
                return false;
            }
            try
            {
                if (p != paused)
                {
                    paused = p;
                    if (p) Begin();
                    else End();
                }
                else if (p) PauseSources();
            }
            catch (Exception e)
            {
                ScLog.Once("voice-pause", e);
            }
            // round VO13 re-check: its own try - answers still held with the game running (End threw before making them, or a
            // pause began and ended between two ticks) are made now; a bool test a frame while none is held
            if (!p)
            {
                try { ReplayLeft(); }
                catch (Exception e) { ScLog.Once("voice-pause-replay-left", e); }
            }
            return p;
        }

        /// <summary>Round VO13 re-check (Tick, game running): answers still held are made now (End's work left over).</summary>
        private static void ReplayLeft()
        {
            if (!HoldingCalls) return;
            int replayed, gone, dropped;
            ReplayHeld(out replayed, out gone, out dropped);
            if (replayed > 0 || gone > 0 || dropped > 0)
                ScLog.Out("voice (round vo13): Voice Control's answer(s) held over a pause: " + replayed + " made now"
                          + (gone > 0 ? ", " + gone + " gone (their speaker left)" : "") + (dropped > 0 ? ", " + dropped + " dropped (the world ended)" : ""));
        }

        private static void Begin()
        {
            pauses++;
            pausedAt = Time.unscaledTime;
            lock (refusedLock) refusedNow.Clear();
            int own = PauseSources();
            int vc = ScVoice.StopVcLinesForPause();
            vcStopped += vc;
            if (own > 0 || vc > 0)
                ScLog.Out("voice (round vo13): the game is paused - " + own + " of SC's line(s) paused (they go on when it resumes)"
                          + (vc > 0 ? ", " + vc + " of SC's line(s) on Voice Control's player stopped" : "") + "; no SC line starts until then");
        }

        /// <summary>SC's own sources playing now (each speaker's ScVoice child, the radio's) paused and held; how many.</summary>
        private static int PauseSources()
        {
            scratch.Clear();
            ScVoice.OwnPlaying(scratch);
            ScWorldSound.Playing(scratch);         // round MIL5: SC's sounds in the world (the drone strike's missile)
#if SC_V34
            AudioSource radio = ScRadioTalk.PlayingSource();
            if (radio != null) scratch.Add(radio);
#endif
            int n = 0;
            for (int i = 0; i < scratch.Count; i++)
            {
                AudioSource s = scratch[i];
                if (s == null || !s.isPlaying || Holds(s)) continue;
                s.Pause();
                held.Add(s);
                if (s.clip != null)
                {
                    ScClipCache.Keep(s.clip, 1e9f);   // pinned: the cache never drops a paused clip
                    pinned.Add(s.clip);               // round VO13 review: unpinned at the resume
                }
                n++;
            }
            scratch.Clear();
            sourcesPaused += n;
            return n;
        }

        private static void End()
        {
            float secs = Mathf.Max(0f, Time.unscaledTime - pausedAt);
            pausedTotal += secs;
            // round VO13 review: every clip this pause pinned is unpinned (a source gone meanwhile left its clip pinned for good);
            // the ones that go on are kept for their time left below
            for (int i = 0; i < pinned.Count; i++) ScClipCache.Unpin(pinned[i]);
            pinned.Clear();
            int back = 0;
            for (int i = 0; i < held.Count; i++)
            {
                AudioSource s = held[i];
                if (s == null || s.clip == null || s.isPlaying) continue;    // Unity null: gone with its NPC meanwhile
                s.UnPause();
                ScClipCache.Keep(s.clip, Mathf.Max(0f, s.clip.length - s.time) + 1f);
                back++;
            }
            held.Clear();
            sourcesResumed += back;
            ScVoice.ShiftForPause(pausedAt, secs);
#if SC_V34
            ScRadioTalk.ShiftForPause(pausedAt, secs);
#endif
            ScGreetings.ShiftForPause(secs);             // round VO13 review: greetings' and chatter's gaps, the home tracker
            int replayed, gone, dropped;
            ReplayHeld(out replayed, out gone, out dropped);
            var parts = new List<string>();
            lock (refusedLock)
            {
                foreach (KeyValuePair<string, int> kv in refusedNow) parts.Add(kv.Value + " x " + kv.Key);
                refusedNow.Clear();
            }
            parts.Sort(StringComparer.Ordinal);
            if (back > 0 || parts.Count > 0 || replayed > 0 || gone > 0 || dropped > 0)
            {
                ScLog.Out("voice (round vo13): the game resumed after " + secs.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " s - "
                          + back + " of SC's line(s) go on"
                          + (replayed > 0 || gone > 0 || dropped > 0 ? "; Voice Control's answer(s) held: " + replayed + " made now" + (gone > 0 ? ", " + gone + " gone (their speaker left)" : "")
                             + (dropped > 0 ? ", " + dropped + " dropped (the world ended)" : "") : "")
                          + (parts.Count > 0 ? "; not started while paused: " + string.Join(", ", parts.ToArray()) : ""));
            }
        }

        /// <summary>
        /// Round VO13 re-check: the world is gone (GameManager's World null: quit to the main menu, SaveAndCleanupWorld). A plain
        /// field read, no Unity object test.
        /// </summary>
        private static bool WorldGone()
        {
            GameManager gm = GameManager.Instance;
            return (object)gm == null || gm.World == null;
        }

        /// <summary>The resume (End, ReplayLeft): held answers made again, or dropped, the world gone (ReplayHeldIn).</summary>
        private static void ReplayHeld(out int replayed, out int gone, out int dropped)
        {
            ReplayHeldIn(WorldGone(), out replayed, out gone, out dropped);
        }

        /// <summary>
        /// Round VO13 review: at the resume, Voice Control's answers held during the pause are made again, in the order they came
        /// (each through its target, so the voice gate asks again - the game is no longer paused); one whose owner is gone runs
        /// its callbacks instead, as a silenced line. A call that throws is logged once; its callbacks are not run a second time.
        /// The list is emptied before the first is made, so a call made again is not held a second time (HoldingCalls).
        /// Round VO13 re-check: with the world gone (worldGone: quit to the main menu from the pause menu) they are all dropped as
        /// Reset drops them - none made, no callback run (their NPCs and Voice Control's players are being torn down).
        /// </summary>
        internal static void ReplayHeldIn(bool worldGone, out int replayed, out int gone, out int dropped)
        {
            replayed = gone = dropped = 0;
            List<HeldCall> calls;
            lock (refusedLock)
            {
                if (heldCalls.Count == 0) return;
                if (worldGone)
                {
                    dropped = heldCalls.Count;
                    heldCalls.Clear();
                    callsDropped += dropped;
                    return;
                }
                calls = new List<HeldCall>(heldCalls);
                heldCalls.Clear();
            }
            for (int i = 0; i < calls.Count; i++)
            {
                HeldCall c = calls[i];
                try
                {
                    if (c.HasOwner && c.Owner == null)          // Unity null: Voice Control's player went with its NPC
                    {
                        gone++;
                        if (c.GiveUp != null) c.GiveUp();
                        continue;
                    }
                    c.Replay();
                    replayed++;
                }
                catch (Exception e)
                {
                    ScLog.Once("voice-pause-replay", e);
                }
            }
            callsReplayed += replayed;
            callsGone += gone;
        }

        /// <summary>sc voice: this session's pauses.</summary>
        public static string Status()
        {
            return "paused game (round vo13): " + (paused ? "paused now, " + held.Count + " line(s) held" : "not paused") + "; " + pauses + " pause(s) this session ("
                   + pausedTotal.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " s), " + sourcesPaused + " of SC's line(s) paused and "
                   + sourcesResumed + " resumed, " + vcStopped + " on Voice Control's player stopped, " + refused + " line(s) not started while paused; "
                   + callsHeld + " answer(s) of Voice Control's held for the resume (" + callsReplayed + " made then, " + callsGone + " gone"
                   + (callsDropped > 0 ? ", " + callsDropped + " dropped as the world ended" : "") + ")";
        }
    }
}
