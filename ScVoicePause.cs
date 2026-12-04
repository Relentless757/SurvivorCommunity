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
    /// </summary>
    public static class ScVoicePause
    {
        private static bool paused;
        private static float pausedAt;
        /// <summary>The sources this pause paused (resumed when it ends).</summary>
        private static readonly List<AudioSource> held = new List<AudioSource>();
        private static readonly List<AudioSource> scratch = new List<AudioSource>();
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
            lock (refusedLock) refusedNow.Clear();
            pauses = sourcesPaused = sourcesResumed = vcStopped = refused = 0;
            pausedTotal = 0f;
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

        /// <summary>SC stopped this source itself while the game was paused (ScVoice.Stop): it is not resumed.</summary>
        public static void Forget(AudioSource s)
        {
            if ((object)s == null || held.Count == 0) return;
            for (int i = held.Count - 1; i >= 0; i--) if ((object)held[i] == (object)s) held.RemoveAt(i);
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
            return p;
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
                if (s.clip != null) ScClipCache.Keep(s.clip, 1e9f);   // pinned: the cache never drops a paused clip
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
            var parts = new List<string>();
            lock (refusedLock)
            {
                foreach (KeyValuePair<string, int> kv in refusedNow) parts.Add(kv.Value + " x " + kv.Key);
                refusedNow.Clear();
            }
            parts.Sort(StringComparer.Ordinal);
            if (back > 0 || parts.Count > 0)
            {
                ScLog.Out("voice (round vo13): the game resumed after " + secs.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " s - "
                          + back + " of SC's line(s) go on" + (parts.Count > 0 ? "; not started while paused: " + string.Join(", ", parts.ToArray()) : ""));
            }
        }

        /// <summary>sc voice: this session's pauses.</summary>
        public static string Status()
        {
            return "paused game (round vo13): " + (paused ? "paused now, " + held.Count + " line(s) held" : "not paused") + "; " + pauses + " pause(s) this session ("
                   + pausedTotal.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " s), " + sourcesPaused + " of SC's line(s) paused and "
                   + sourcesResumed + " resumed, " + vcStopped + " on Voice Control's player stopped, " + refused + " line(s) not started while paused";
        }
    }
}
