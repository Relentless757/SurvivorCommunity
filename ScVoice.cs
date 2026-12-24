using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Networking;

namespace SurvivorCommunity
{
    /// <summary>
    /// Voiced dialogue (the voice test, 2026-10-16; Enclaves_Plan.md section 6, Q1): when one of the community's survivors
    /// says a dialog line, its recorded clip plays if the mod ships one for that line in that survivor's voice.
    ///
    /// Clips are Resources/Voices/&lt;male|female&gt;_&lt;Race&gt;_&lt;Name&gt;/&lt;key&gt;.ogg, mono Ogg Vorbis. V2: the voices are a
    /// table (ScConfig.Voices: two per race and sex, White, Black, Asian, Native; a folder may not exist yet). Every survivor
    /// on the player body (ScXnpc.IsSurvivorBody: recruits, radio contacts, members, stand-ins) and every raider
    /// (ScXnpc.IsRaider) speaks in one of the two voices of their race and sex - the body's own (EModelSDCS.Archetype: for
    /// SC's bodies the look SC applied), else SC's saved look (ScLooks.Get), else the class's sex - picked by a stable hash
    /// of their name (a raider's name and id), so they keep it while the table stays the same. While that voice has no clip
    /// for a line, the other voice of their race and sex says it, then any recorded voice of their sex, in an order stable
    /// for that person (Chain): survivors keep talking while a race's recordings don't exist yet. Round 31: with Vanity Vault
    /// a body's race is one of its skin tones (Espresso, Honey ...), which ScConfig.VoiceRaceBySkin maps to one of the four
    /// races (RaceFor); a tone not in the map gets no race, so any voice of the sex, as before. Round 32c: a tone's voice race
    /// is its FACE's (the variant: 1-4 White, 5-8 Native, 9-12 Black, 13-16 Asian; ScLooks.FaceRace), a White or Asian face
    /// with a dark tone of its sex (ScConfig.VoiceDarkTonesMale / Female) Black; VoiceRaceBySkin only when the variant is
    /// outside 1-16 (or ScConfig.VoiceRaceByFace is off). VoiceByRace=false deals
    /// among every recorded voice of the sex, as before V2. The key is the line's statement id: "&lt;dialog&gt;.&lt;statement&gt;" first, the dialog being
    /// the statement's own (SdcsNPC.start, 0-XNPCCore's greeting), then the bare statement id (SC's own lines, added to
    /// every dialog under the same ids). vo2: a line an enclave request picks at runtime ({reqask} and the like) is keyed by
    /// its Localization key (scEncAsk_gun_friendly), tried before the statement's. A line with no clip in that voice is not
    /// voiced. A .txt beside a clip holds the words it says, for whoever records it (a line with a name or a number in it
    /// says only the part without them: Tools/voice_lines.py).
    ///
    /// Playback goes through Voice Control (1-XNPCVoiceControl.dll, bound by name, no compile reference) when it has set
    /// up its NPCAudioPlayer on that NPC, as it does for survivors near the player: the clip plays from the AudioSource its
    /// face lip sync reads, at its own volume and range (modconfig TTS Volume, MinDistance, MaxDistance). V2: SC loads the
    /// clip itself (ScClipCache: compressed, least recently used dropped) and hands it to PlayClipFile through Voice
    /// Control's loader cache for that one call (PlayOnVc), so Voice Control never keeps SC's clips. SC never sets that player up
    /// itself: Voice Control's chat component carries a personality, billing and door rules it applies only to its own
    /// chat targets. Without the player (Voice Control's TTS off or not running, or not set up yet) SC loads the clip itself
    /// and plays it from its own AudioSource on a child of the NPC, with no lip sync. The child keeps it off the NPC's own
    /// GameObject, whose first AudioSource Voice Control's lip sync and voice relay take.
    ///
    /// One line plays at a time. A new line replaces whatever the NPC was saying, Voice Control's speech included (its
    /// player starts a clip by stopping what it plays). Stopping - the dialog closing (but not a line said as it closes:
    /// SayAfterTalk), an unvoiced line, sc voice stop - stops only SC's own clip: Voice Control's player is stopped only
    /// while its AudioSource still holds that clip. The
    /// same line from the same survivor is not spoken again within RepeatSeconds (it still shows), so returning to a
    /// talk's root or reopening the talk does not repeat the greeting. Main thread only (XUi, console).
    ///
    /// V1, the voice gate (Patches_VoiceControl, REPORT 1.5 B): while SC's talk is open on one of the community's survivors,
    /// or SC's line still plays on them, Voice Control keeps quiet on that NPC (HoldsVoice; MuteVcInTalk). Its greetings, say-
    /// lines and acks are skipped and every sentence it had queued is swallowed with its callback invoked, so its queue,
    /// greeting-busy flag and waiting state end as after a played line. When the player speaks to that NPC through Voice
    /// Control during the talk (push-to-talk, typed chat, the dialog's "What are you carrying?"), the NPC answers through
    /// Voice Control until SC's next line on them (the answer pass). Other NPCs, and these outside a talk, are untouched.
    ///
    /// V2, barks (ScBarks: greetings, chatter, raider taunts, XNPCCore's lines in SC's voices): PlayBark plays a clip on an
    /// NPC outside the talk's one-line slot - it never stops the talk's line, and the gate does not hold Voice Control for
    /// it. A survivor's bark goes through Voice Control's player when there is one (lip sync), a raider's always from SC's
    /// own source on a child. Holds(npc) - the talk open on them, or SC's talk line still playing on them - keeps barks off them.
    ///
    /// Round MP4 (multiplayer): the server says SC's lines and sends each to the players in earshot, or to the one it is for,
    /// with the voice it picked (NetPackageScVoice; "SC's lines on every machine" below). A talk's lines stay the talking
    /// player's own, as before.
    ///
    /// Round vo12 (the user, 2026-11-29: "distance/direction doesn't effect survivor dialogue"): every NPC line SC plays comes
    /// from where the speaker is, on every machine - SC's own source with SC's 3D voice, and Voice Control's player set to the
    /// same 3D voice while SC's clip plays on it, its own settings given back after ("round vo12: a voice comes from where the
    /// speaker is" below). The radio (ScRadioTalk) stays 2D.
    ///
    /// Round RV1: raiders have their own voices, Resources/RaiderVoices/&lt;male|female&gt;_&lt;Race&gt;_&lt;Name&gt;/ (one per race and
    /// sex; they hold the taunts), scanned apart from the residents' (RaiderVoices). A raider's chain is dealt from them alone
    /// - the raider voice of their race and sex (decided as above), then the other recorded raider voices of their sex - and a
    /// resident's from Resources/Voices alone, so neither ever speaks in the other's voice. The one exception is a raider
    /// enclave's radio line (RecordChain): recorded in the residents' voices only, it keeps the voice it had before RV1.
    ///
    /// Round MILv: GRANITE (the military unit on the radio, ScMilitary) has a voice of its own, designed for it:
    /// Resources/MilitaryVoices/male_White_Granite/ (GraniteVoice), scanned apart from both sets above (MilitaryVoices).
    /// GRANITE's lines (ScMilVoice) come from that folder alone (MilitaryClip), and no chain is ever dealt from it, so no
    /// resident or raider can speak in it.
    /// </summary>
    public static class ScVoice
    {
        public const string Folder = "Voices";
        /// <summary>
        /// Round RV1: the raiders' own voices, Resources/RaiderVoices/&lt;male|female&gt;_&lt;Race&gt;_&lt;Name&gt;/ (one per race and sex),
        /// apart from the residents' Resources/Voices so neither set ever speaks for the other (RaiderVoices, Chain).
        /// </summary>
        public const string RaiderFolder = "RaiderVoices";
        /// <summary>
        /// Round MILv: GRANITE's voice, Resources/MilitaryVoices/&lt;male|female&gt;_&lt;Race&gt;_&lt;Name&gt;/, apart from the residents' and
        /// the raiders' (MilitaryVoices). No chain is dealt from it: only ScMilVoice plays it (MilitaryClip).
        /// </summary>
        public const string MilitaryFolder = "MilitaryVoices";
        /// <summary>Round MILv: GRANITE's one voice (its folder in MilitaryFolder) - every GRANITE line, and nothing else.</summary>
        public const string GraniteVoice = "male_White_Granite";
        /// <summary>
        /// Round MILi: the stranded soldier's voice (ScMilIntro), a folder in MilitaryFolder named &lt;male|female&gt;_&lt;Word&gt;_&lt;Name&gt;
        /// (no race: a military voice is read without one) - his lines (mili.*), and nothing else; his body's only chain (Chain).
        /// </summary>
        public const string ScoutVoice = "male_Soldier_Scout";
        /// <summary>
        /// Round MILVO: the name a soldier's voice folder ends in (Resources/MilitaryVoices/&lt;male|female&gt;_&lt;Race&gt;_Soldier); a
        /// soldier's chain with no folder of their sex names one so (SoldierChain), so its lines still read as a soldier's.
        /// </summary>
        public const string SoldierVoiceName = "Soldier";
        /// <summary>The same line from the same survivor is not spoken again within this many seconds.</summary>
        public const float RepeatSeconds = 30f;
        private const int RecentMax = 256;
        private const string OwnChild = "ScVoice";
        // round vo12: the distances are settings now (VoiceMinDistance, VoiceMaxDistance, TauntMaxDistance: Apply3D); the volume stays Voice Control's default
        private const float OwnVolume = 0.8f;
        /// <summary>Round vo12: a voice line's AudioSource priority (Unity: 0 most important, 128 the default) - kept over ambience and footsteps in a fight.</summary>
        private const int VoicePriority = 48;

        /// <summary>The races the voice table knows (SDCSDataUtils' list: the only race= values in vanilla and XNPCCore archetypes).</summary>
        public static readonly string[] Races = { "White", "Black", "Asian", "Native" };

        internal sealed class Voice
        {
            /// <summary>The folder name: male_White_Vane.</summary>
            public string Name;
            public bool Male;
            /// <summary>One of Races, or "" for an old &lt;sex&gt;_&lt;Name&gt; folder (any race: only a fallback).</summary>
            public string Race = "";
            /// <summary>In the config's voice table (else a folder found on disk only).</summary>
            public bool Listed;
            public bool OnDisk;
            /// <summary>Round RV1: one of the raiders' voices (Resources/RaiderVoices), never a resident's.</summary>
            public bool Raider;
            /// <summary>Round MILv: GRANITE's voice (Resources/MilitaryVoices), never a resident's or a raider's.</summary>
            public bool Military;
            public readonly Dictionary<string, string> Lines = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public bool Recorded { get { return Lines.Count > 0; } }
        }

        private static List<Voice> voices;               // null until scanned
        /// <summary>Round RV1: the raider voices (Resources/RaiderVoices), null until scanned (RaiderVoices).</summary>
        private static List<Voice> raiderVoices;
        /// <summary>Round MILv: the military voices (Resources/MilitaryVoices), null until scanned (MilitaryVoices).</summary>
        private static List<Voice> militaryVoices;
        /// <summary>Round 31: the skin tones logged as missing from VoiceRaceBySkin this world (RaceAndSex), case-insensitive.</summary>
        private static readonly HashSet<string> unmappedSkins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>V2: each NPC's voice chain, by entity id, with the (sex|race|seed) it was built for.</summary>
        private static readonly Dictionary<int, KeyValuePair<string, List<Voice>>> chains = new Dictionary<int, KeyValuePair<string, List<Voice>>>();
        /// <summary>V2: when each NPC's bark ends (Time.unscaledTime), by entity id.</summary>
        private static readonly Dictionary<int, float> barkUntil = new Dictionary<int, float>();
        /// <summary>
        /// Round RV1 follow-up: each clip file's real length in seconds (FileSeconds; -1: the file could not be read), by path,
        /// case-insensitive. Cleared at world load and by sc voice rescan.
        /// </summary>
        private static readonly Dictionary<string, float> fileSeconds = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        /// <summary>
        /// Round RV1 follow-up: while a bark's clip loads, its NPC counts as speaking for the clip's length and this long more
        /// (PlayBark), so a slow load cannot let another line start before this one ends; the clip's real end replaces it as it
        /// starts, and a load that fails clears it. A cap, so a load that never returns cannot leave anyone busy for good.
        /// </summary>
        private const float LoadGraceSeconds = 10f;
        /// <summary>RV1 review: the longest length FileSeconds believes from a file (longer: -1, the words' estimate instead).</summary>
        private const double MaxClipSeconds = 60d;
        /// <summary>Round m1w (P6): the clip a bark of SC's last put on Voice Control's player, by entity id (VcBusy leaves it out).</summary>
        private static readonly Dictionary<int, AudioClip> barkOnVc = new Dictionary<int, AudioClip>();
        /// <summary>
        /// V2 review M1: a Voice Control callback SC took over (SubstituteSpeech's onComplete) whose clip still plays, by
        /// entity id. It runs once: at the clip's end (Voice Control's own call, or SC's timer at its length + 0.25 s when
        /// Voice Control's coroutine went stale), or at once when another SC clip starts on that NPC and would cut it.
        /// </summary>
        private static readonly Dictionary<int, OnceCallback> pendingDone = new Dictionary<int, OnceCallback>();

        /// <summary>
        /// V2 review M1: a callback that runs at most once, whoever calls it first. Round nc4 (Voice Control 3.4.07): it holds the
        /// caller's onDropped beside its onComplete and runs exactly one of them - onComplete when SC's clip ended (Run), onDropped
        /// when it was cut short (Drop; onComplete when the caller passed none, as before 3.4.07).
        /// </summary>
        private sealed class OnceCallback
        {
            private Action complete, dropped;
            private bool done;
            public readonly int Npc;
            /// <summary>Round nc4: what the counters call it (sc voice gate), or null for one of SC's own callbacks (not counted).</summary>
            public readonly string Sink;
            /// <summary>Round nc4: when SC's clip reaches its end (Time.unscaledTime); a cut before it is a drop. Not started yet: never.</summary>
            public float EndsAt = float.MaxValue;

            public OnceCallback(int npc, Action onComplete, Action onDropped = null, string sink = null)
            {
                Npc = npc;
                complete = onComplete;
                dropped = onDropped;
                Sink = sink;
            }

            /// <summary>Not run yet.</summary>
            public bool Pending { get { return !done; } }

            /// <summary>SC's clip ended: onComplete.</summary>
            public void Run() { Finish(false); }

            /// <summary>Round nc4: SC's clip was cut short (Voice Control said so, or it never started): onDropped, else onComplete.</summary>
            public void Drop() { Finish(true); }

            /// <summary>Round nc4: another SC clip takes the speaker - a drop while this clip still had time to play, a completion after.</summary>
            public void Cut() { Finish(Time.unscaledTime < EndsAt - 0.05f); }

            private void Finish(bool drop)
            {
                if (done) return;
                done = true;
                Action a = drop && dropped != null ? dropped : complete;
                bool hadDropped = dropped != null;
                complete = dropped = null;
                OnceCallback cur;
                if (pendingDone.TryGetValue(Npc, out cur) && ReferenceEquals(cur, this)) pendingDone.Remove(Npc);
                if (Sink != null) CountCallback(Sink + (drop ? (hadDropped ? " cut: onDropped" : " cut: onComplete (no onDropped)") : " ended: onComplete"));
                if (a == null) return;
                try { a(); }
                catch (Exception e) { ScLog.Once("voice-vc-callback", e); }
            }
        }

        /// <summary>
        /// V2 review M1: the Voice Control callback still waiting on this NPC's SC clip runs now - another SC clip is about
        /// to start on them (Voice Control's PlayClipFile stops what plays, and its coroutine would never call it). Round nc4:
        /// onDropped when that clip had not reached its end yet (OnceCallback.Cut).
        /// </summary>
        private static void FinishPending(int entityId)
        {
            OnceCallback pending;
            if (pendingDone.TryGetValue(entityId, out pending)) pending.Cut();
        }

        // ------------------------------------------------------------------ round nc4: Voice Control 3.4.07's onDropped ----

        /// <summary>Round nc4: which callback SC ran for which sink (sc voice gate), under gateLock.</summary>
        private static readonly Dictionary<string, int> callbackCounts = new Dictionary<string, int>(StringComparer.Ordinal);

        internal static void CountCallback(string key)
        {
            lock (gateLock)
            {
                int n;
                callbackCounts.TryGetValue(key, out n);
                callbackCounts[key] = n + 1;
            }
        }

        /// <summary>
        /// Round nc4 (V2 of the 3.4.07 signature audit): a Voice Control line SC silenced without saying it in its place - the
        /// voice gate's sinks, ScBarks' refused-order reply. Its caller hears it was dropped: onDropped when it passed one, else
        /// onComplete (Voice Control before 3.4.07, or a caller that passed none) - exactly one, never both. Counted per sink.
        /// </summary>
        public static void RunSilenced(EntityAlive npc, string sink, Action onComplete, Action onDropped)
        {
            if (onComplete == null && onDropped == null) return;
            Action a = onDropped ?? onComplete;
            CountCallback(sink + " silenced: " + (onDropped != null ? "onDropped" : "onComplete (no onDropped)"));
            ScLog.Verbose("voice gate: " + (npc != null ? ScCommunity.DisplayName(npc) + " (" + npc.entityId + ")" : "?") + " - a line silenced at " + sink
                          + ", its " + (onDropped != null ? "onDropped" : "onComplete") + " run");
            try { a(); }
            catch (Exception e) { ScLog.Once("vc-gate-callback-" + sink, e); }
        }

        /// <summary>
        /// Round nc4: one SC line handed to Voice Control's player through its 3.4.07 PlayClipFile, whose onDropped comes back here
        /// (Dropped). A drop signaled inside SC's own call (the line never started there) only marks it: PlayOnVc then plays the
        /// line from SC's own source instead.
        /// </summary>
        private sealed class VcLine
        {
            public int Npc, Serial, Token;
            public bool Talk, DroppedInCall;
            public OnceCallback Done;
            public Component Player;
            public AudioClip On;

            public void Dropped() { OnVcDropped(this); }
        }

        private static int lineSerial, callSerial;
        private static int vcCutTalk, vcCutBark, vcDroppedInCall;

        /// <summary>
        /// Round nc4: Voice Control cut SC's line (or stopped it): SC's hold on that NPC ends at once - the gate's "SC line
        /// playing" for a talk line, the bark's busy mark, the 3D voice on its source - and a Voice Control callback SC took
        /// over runs its dropped branch. SC's own Stop (the token moved on) and a newer line are left alone.
        /// </summary>
        private static void OnVcDropped(VcLine l)
        {
            try
            {
                if (SelfCall && l.Serial == callSerial)
                {
                    l.DroppedInCall = true;                   // inside SC's own call: it never started (PlayOnVc falls back)
                    return;
                }
                if (l.Talk)
                {
                    if (token != l.Token || playingEntity != l.Npc) return;   // SC's own Stop, or a newer line
                    playingEntity = -1;                       // the gate's hold ends: nothing of SC's plays on her now
                    vcCutTalk++;
                    ScLog.Verbose("voice: Voice Control cut SC's line on entity " + l.Npc + " - the voice gate's hold on it ends");
                }
                else
                {
                    AudioClip mine;
                    if (barkOnVc.TryGetValue(l.Npc, out mine) && (object)mine == (object)l.On)
                    {
                        barkOnVc.Remove(l.Npc);
                        barkUntil.Remove(l.Npc);
                    }
                    vcCutBark++;
                    ScLog.Verbose("voice: Voice Control cut SC's bark on entity " + l.Npc);
                }
                EndHeldSource(l.Player, l.On);
                if (l.Done != null) l.Done.Drop();
            }
            catch (Exception e)
            {
                ScLog.Once("voice-vc-dropped", e);
            }
        }

        // the line playing now
        private static int token;                         // bumped by every play and stop: a load that finishes late checks it
        private static string playingTag;                 // "<entity id>|<key>" of the clip playing, or null
        private static Component playingPlayer;           // Voice Control's NPCAudioPlayer, or null
        private static AudioSource playingOwn;            // SC's own source, or null
        private static AudioClip playingClip;
        private static float playingUntil;
        /// <summary>vo2: the clip playing (or loading) is a line said as the talk closes (SayAfterTalk): the close leaves it be.</summary>
        private static bool parting;
        /// <summary>
        /// Round TG1 (ScGoodbyes: one line per close): when a line said as a talk closes last started on each NPC here
        /// (SayAfterTalk, SayAfterTalkIn, a talk line's caption from the server) or was sent for one to its talker
        /// (SayAfterTalkFor), by entity id (unscaled time).
        /// </summary>
        private static readonly Dictionary<int, float> partedAt = new Dictionary<int, float>();
        /// <summary>When each "&lt;entity id&gt;|&lt;key&gt;" last started playing: the repeat rule.</summary>
        private static readonly Dictionary<string, float> recent = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

        // Voice Control, bound by name once
        private static bool vcBound;
        private static Type tPlayer, tEntry;
        private static MethodInfo mGetClip, mPlayClipFile, mStop;
        private static FieldInfo fPath, fSource;
        /// <summary>Round nc4: mPlayClipFile is Voice Control 3.4.07's three-argument shape (onDropped).</summary>
        private static bool vcTellsDrops;

        /// <summary>Every path SC has let Voice Control's loader load itself (only when its cache could not be seeded): it keeps them for the session (sc voice rescan).</summary>
        private static readonly HashSet<string> vcPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // V2: Voice Control's loader cache (VoiceClipLoader._cache / _lock), seeded for one PlayClipFile call (PlayOnVc)
        private static bool vcCacheBound;
        private static Dictionary<string, AudioClip> vcCache;
        private static object vcCacheLock;
        // V2: the player's busy state (NPCAudioPlayer._isPlaying / _draining): a bark never starts over Voice Control's speech
        private static FieldInfo fIsPlaying, fDraining;

        // V1: the voice gate's state. The clip's end is kept on Environment.TickCount, not a Unity clock: HoldsVoice uses no Unity API.
        /// <summary>True only around SC's own PlayClipFile call (PlayOnVc): the gate lets that one through.</summary>
        public static bool SelfCall;
        private static int talkingTo = -1;               // the NPC SC's talk is open on (XUiC_ScDialogLine), or -1
        private static int playingEntity = -1;           // the NPC SC's clip plays on, until playingUntilMs; -1 after a Stop
        private static int playingUntilMs;
        private static int answerNpc = -1;               // the answer pass: the player spoke to this NPC through Voice Control
        private static readonly object gateLock = new object();
        private static readonly Dictionary<string, int> swallowedBy = new Dictionary<string, int>(StringComparer.Ordinal);
        private static int swallowedTotal, letThrough;
        private static bool subBound;
        private static PropertyInfo pSubInstance;
        private static MethodInfo mClearSub;

        // ------------------------------------------------------------------ voices ----

        /// <summary>
        /// Round NB1: the three voice tables, Voice Control's player and the game's voice group looked up while the loading screen is
        /// still up (OnGameStartDone). They were read as the first survivor, the first raider and the first soldier of a session said
        /// something - thousands of files each, and the first word anyone said stopped the game for 0.16 s.
        /// </summary>
        public static void Warm()
        {
            if (!PlaysHere || !ScConfig.VoiceLines) return;
            Voices();
            RaiderVoices();
            MilitaryVoices();
            GuestVoices();                  // round EV1
            BindVc();
            GameVoiceGroup();
        }

        /// <summary>
        /// The voice table (ScConfig.Voices, in its order; a voice whose folder doesn't exist yet has no lines), then any
        /// other folder on disk named &lt;male|female&gt;_&lt;Race&gt;_&lt;Name&gt; (or the old &lt;male|female&gt;_&lt;Name&gt;, raceless).
        /// Scanned once per world (and by sc voice rescan).
        /// </summary>
        private static List<Voice> Voices()
        {
            if (voices != null) return voices;
            var list = new List<Voice>();
            var byName = new Dictionary<string, Voice>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!ScConfig.Parsed && ThreadManager.IsMainThread()) ScConfig.EnsureParsed();
                foreach (string n in ScConfig.Voices)
                {
                    Voice v = ParseName(n);
                    if (v == null)
                    {
                        ScLog.Once("voice-table-" + n, "voice: Voices lists '" + n + "', which is not <male|female>_<Race>_<Name> with a race of " + string.Join("/", Races) + " - left out");
                        continue;
                    }
                    if (byName.ContainsKey(v.Name)) continue;
                    v.Listed = true;
                    list.Add(v);
                    byName[v.Name] = v;
                }
                Mod mod = ModManager.GetMod("SurvivorCommunity");
                string root = mod != null ? Path.Combine(Path.Combine(mod.Path, "Resources"), Folder) : null;
                var extra = new List<Voice>();
                if (root != null && Directory.Exists(root))
                {
                    foreach (string dir in Directory.GetDirectories(root))
                    {
                        string name = Path.GetFileName(dir);
                        Voice v;
                        if (!byName.TryGetValue(name, out v))
                        {
                            v = ParseName(name);
                            if (v == null)
                            {
                                ScLog.Once("voice-folder-" + name, "voice: Resources/Voices/" + name + " is not named <male|female>_<Race>_<Name> - skipped");
                                continue;
                            }
                            extra.Add(v);
                            byName[v.Name] = v;
                        }
                        v.OnDisk = true;
                        foreach (string f in Directory.GetFiles(dir, "*.ogg")) v.Lines[Path.GetFileNameWithoutExtension(f)] = f;
                    }
                }
                extra.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
                list.AddRange(extra);
                AddFromMods(list);                          // round EV1
            }
            catch (Exception e)
            {
                ScLog.Once("voice-scan", e);
            }
            voices = list;
            chains.Clear();
            ScLog.Out("voice: " + Describe());
            return voices;
        }

        // ------------------------------------------------------------------ round EV1: recordings from other mods ----

        /// <summary>Round EV1: where another mod keeps recordings for SC: Resources/SCVoices/&lt;voice&gt;/&lt;text key&gt;.ogg.</summary>
        internal const string GuestFolder = "SCVoices";
        private static List<Voice> guestVoices;

        /// <summary>Every folder Resources/SCVoices/&lt;voice&gt; of the loaded mods but SC, in load order: the voice's name and the folder.</summary>
        private static IEnumerable<KeyValuePair<string, string>> GuestFolders()
        {
            Mod own = ModManager.GetMod("SurvivorCommunity");
            foreach (Mod m in ModManager.GetLoadedMods())
            {
                if (m == null || ReferenceEquals(m, own)) continue;
                string root = Path.Combine(m.Path, "Resources", GuestFolder);
                if (!Directory.Exists(root)) continue;
                foreach (string dir in Directory.GetDirectories(root)) yield return new KeyValuePair<string, string>(Path.GetFileName(dir), dir);
            }
        }

        /// <summary>A folder named as one of these voices: its recordings are that voice's too. A line SC has recorded itself stays SC's.</summary>
        private static void AddFromMods(List<Voice> known)
        {
            foreach (KeyValuePair<string, string> f in GuestFolders())
            {
                Voice v = known.Find(q => string.Equals(q.Name, f.Key, StringComparison.OrdinalIgnoreCase));
                if (v == null) continue;
                foreach (string clip in Directory.GetFiles(f.Value, "*.ogg"))
                {
                    string key = Path.GetFileNameWithoutExtension(clip);
                    if (v.Lines.ContainsKey(key)) ScLog.Once("voice-guest-" + key, "voice: " + clip + " is not used - " + v.Name + " has a recording of '" + key + "' already");
                    else v.Lines[key] = clip;
                }
            }
        }

        /// <summary>
        /// Voices only another mod has. A set of its own, as the raiders': nobody is dealt one (that would change who speaks with which
        /// voice) - an event's person has it when the event says so (voice= in sc_events.xml), before their ordinary ones.
        /// </summary>
        private static List<Voice> GuestVoices()
        {
            if (guestVoices != null) return guestVoices;
            var list = new List<Voice>();
            try
            {
                var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (List<Voice> set in new[] { Voices(), RaiderVoices(), MilitaryVoices() }) foreach (Voice v in set) known.Add(v.Name);
                foreach (KeyValuePair<string, string> f in GuestFolders())
                {
                    if (known.Contains(f.Key)) continue;
                    Voice v = list.Find(q => string.Equals(q.Name, f.Key, StringComparison.OrdinalIgnoreCase));
                    if (v == null) list.Add(v = new Voice { Name = f.Key, OnDisk = true });
                    foreach (string clip in Directory.GetFiles(f.Value, "*.ogg")) v.Lines[Path.GetFileNameWithoutExtension(clip)] = clip;
                }
            }
            catch (Exception e) { ScLog.Once("voice-guest-scan", e); }
            guestVoices = list;
            if (list.Count > 0) ScLog.Out("voice: from other mods: " + string.Join(", ", list.ConvertAll(v => v.Name + " (" + v.Lines.Count + ")").ToArray()));
            return guestVoices;
        }

        /// <summary>The voice an event gives this person (any machine), or null.</summary>
        private static Voice EventVoice(EntityAlive npc)
        {
            if (!ScEvents.IsEventBody(npc)) return null;
            string name = ScEventTalk.VoiceNameOf(npc);
            if (string.IsNullOrEmpty(name)) return null;
            foreach (List<Voice> set in new[] { GuestVoices(), Voices(), RaiderVoices() })
                foreach (Voice v in set) if (string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase)) return v;
            ScLog.Once("voice-event-" + name, "voice: an event asks for the voice '" + name + "', which no mod has (Resources/" + GuestFolder + "/" + name + ")");
            return null;
        }

        /// <summary>
        /// Round RV1: the raider voices - every folder in Resources/RaiderVoices named &lt;male|female&gt;_&lt;Race&gt;_&lt;Name&gt;, by name.
        /// A separate set: the residents' scan (Voices) never reads this folder, and a raider's chain is built from this set
        /// alone (Chain), so a raider never speaks in a resident's voice nor a resident in a raider's. Every one counts as listed
        /// (its race and sex deal it). Scanned once per world (and by sc voice rescan), after the residents' (which reads the
        /// config first).
        /// </summary>
        private static List<Voice> RaiderVoices()
        {
            if (raiderVoices != null) return raiderVoices;
            Voices();                       // first: it parses the config when nothing has yet
            var list = new List<Voice>();
            try
            {
                Mod mod = ModManager.GetMod("SurvivorCommunity");
                string root = mod != null ? Path.Combine(Path.Combine(mod.Path, "Resources"), RaiderFolder) : null;
                if (root != null && Directory.Exists(root))
                {
                    foreach (string dir in Directory.GetDirectories(root))
                    {
                        string name = Path.GetFileName(dir);
                        Voice v = ParseName(name);
                        if (v == null || v.Race == "")
                        {
                            ScLog.Once("voice-raider-folder-" + name, "voice: Resources/" + RaiderFolder + "/" + name + " is not named <male|female>_<Race>_<Name> - skipped");
                            continue;
                        }
                        v.Listed = true;
                        v.OnDisk = true;
                        v.Raider = true;
                        foreach (string f in Directory.GetFiles(dir, "*.ogg")) v.Lines[Path.GetFileNameWithoutExtension(f)] = f;
                        list.Add(v);
                    }
                }
                list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception e)
            {
                ScLog.Once("voice-raider-scan", e);
            }
            raiderVoices = list;
            chains.Clear();
            ScLog.Out("voice: raider voices: " + DescribeRaiders());
            return raiderVoices;
        }

        /// <summary>
        /// Round MILv: the military voices - every folder in Resources/MilitaryVoices named &lt;male|female&gt;_&lt;Race&gt;_&lt;Name&gt;. A
        /// third set, as the raiders' (RaiderVoices): neither the residents' scan nor the raiders' reads this folder and no chain is
        /// built from it (Chain deals from Voices or RaiderVoices only), so a resident or a raider never speaks in GRANITE's voice;
        /// GRANITE's lines take their clips from GraniteVoice's folder alone (MilitaryClip). Scanned once per world (and by sc voice
        /// rescan). Round MILi: the stranded soldier's voice (ScoutVoice) is one of this set too, named without a race
        /// (ParseMilitaryName), and his body's chain is it alone (ScoutChain) - still never a resident's or a raider's.
        /// </summary>
        private static List<Voice> MilitaryVoices()
        {
            if (militaryVoices != null) return militaryVoices;
            var list = new List<Voice>();
            try
            {
                Mod mod = ModManager.GetMod("SurvivorCommunity");
                string root = mod != null ? Path.Combine(Path.Combine(mod.Path, "Resources"), MilitaryFolder) : null;
                if (root != null && Directory.Exists(root))
                {
                    foreach (string dir in Directory.GetDirectories(root))
                    {
                        string name = Path.GetFileName(dir);
                        Voice v = ParseMilitaryName(name);
                        if (v == null)
                        {
                            ScLog.Once("voice-military-folder-" + name, "voice: Resources/" + MilitaryFolder + "/" + name + " is not named <male|female>_<Word>_<Name> - skipped");
                            continue;
                        }
                        v.Listed = true;
                        v.OnDisk = true;
                        v.Military = true;
                        foreach (string f in Directory.GetFiles(dir, "*.ogg")) v.Lines[Path.GetFileNameWithoutExtension(f)] = f;
                        list.Add(v);
                    }
                }
                list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception e)
            {
                ScLog.Once("voice-military-scan", e);
            }
            militaryVoices = list;
            ScLog.Out("voice: military voices: " + DescribeMilitary());
            return militaryVoices;
        }

        /// <summary>Round MILv: this machine's clip of key in GRANITE's voice (GraniteVoice, Resources/MilitaryVoices); null with none.</summary>
        internal static string MilitaryClip(string key)
        {
            return MilitaryClip(key, GraniteVoice);
        }

        /// <summary>Round MILi: this machine's clip of key in one of the military voices (GRANITE's, the stranded soldier's: ScoutVoice); null with none.</summary>
        internal static string MilitaryClip(string key, string voice)
        {
            if (string.IsNullOrEmpty(key)) return null;
            string path;
            foreach (Voice v in MilitaryVoices())
                if (string.Equals(v.Name, voice, StringComparison.OrdinalIgnoreCase)) return v.Lines.TryGetValue(key, out path) ? path : null;
            return null;
        }

        /// <summary>
        /// Round MILi: a military voice's folder name - ParseName's &lt;male|female&gt;_&lt;Race&gt;_&lt;Name&gt; (GRANITE's), or
        /// &lt;male|female&gt;_&lt;Word&gt;_&lt;Name&gt; with any word in the race's place (the soldier's male_Soldier_Scout): no chain is
        /// dealt by race from this set, so the middle word is a label only. Null for anything else.
        /// </summary>
        private static Voice ParseMilitaryName(string name)
        {
            Voice v = ParseName(name);
            if (v != null && v.Race != "") return v;
            if (string.IsNullOrEmpty(name)) return null;
            string[] f = name.Trim().Split('_');
            if (f.Length < 3 || f[1].Length == 0 || f[2].Length == 0) return null;
            bool male;
            if (f[0].Equals("male", StringComparison.OrdinalIgnoreCase)) male = true;
            else if (f[0].Equals("female", StringComparison.OrdinalIgnoreCase)) male = false;
            else return null;
            return new Voice { Name = name.Trim(), Male = male, Race = "" };
        }

        /// <summary>Round MILi: the stranded soldier's chain - his voice alone (an empty one while its folder is missing), cached per scan.</summary>
        private static List<Voice> scoutChain;

        private static List<Voice> ScoutChain()
        {
            if (scoutChain != null) return scoutChain;
            Voice found = null;
            foreach (Voice v in MilitaryVoices())
                if (string.Equals(v.Name, ScoutVoice, StringComparison.OrdinalIgnoreCase)) { found = v; break; }
            scoutChain = new List<Voice> { found ?? new Voice { Name = ScoutVoice, Male = true, Military = true } };
            return scoutChain;
        }

        /// <summary>
        /// Round MILVO: GRANITE's soldiers' voices - every military voice named &lt;male|female&gt;_&lt;Race&gt;_&lt;Name&gt; with one of the
        /// four races but GRANITE's own (GraniteVoice); the stranded soldier's (ScoutVoice) has no race and is never one.
        /// Tools/voice_lines.py's SOLDIER_TABLE: one per race and sex, &lt;sex&gt;_&lt;Race&gt;_Soldier. Cached per scan.
        /// </summary>
        private static List<Voice> soldierVoices;

        private static List<Voice> SoldierVoices()
        {
            if (soldierVoices != null) return soldierVoices;
            var list = new List<Voice>();
            foreach (Voice v in MilitaryVoices())
                if (v.Race != "" && !string.Equals(v.Name, GraniteVoice, StringComparison.OrdinalIgnoreCase)) list.Add(v);
            soldierVoices = list;
            return soldierVoices;
        }

        /// <summary>Round MILVO: a voice of GRANITE's or its soldiers' (a military folder, the stranded soldier's or a soldier's placeholder) - by name, on any machine.</summary>
        internal static bool IsMilitaryVoice(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (string.Equals(name, ScoutVoice, StringComparison.OrdinalIgnoreCase) || string.Equals(name, GraniteVoice, StringComparison.OrdinalIgnoreCase)) return true;
            foreach (Voice v in MilitaryVoices()) if (string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase)) return true;
            Voice p = ParseName(name);
            return p != null && p.Race != "" && name.EndsWith("_" + SoldierVoiceName, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Round MILVO: the stranded soldier's voice (his chain, ScoutChain) - he says only the soldiers' lines marked IS.</summary>
        internal static bool IsScoutVoice(string name)
        {
            return string.Equals(name, ScoutVoice, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Round MILVO: the Overwatch soldier's chain (and the patrols' of a later round) - dealt from GRANITE's soldiers' voices
        /// alone (SoldierVoices) by race and sex, the raiders' way (ChainFor: the soldier voice of their race and sex, then the
        /// other recorded soldier voices of their sex, by their name), never a resident's, a raider's or GRANITE's. No soldier
        /// voice of their sex on disk: a placeholder of the name the folder would have (&lt;sex&gt;_&lt;Race&gt;_Soldier, no clips), so
        /// their lines stay a soldier's (no clip: Voice Control's own voice says its lines, SC's own moments wait for the
        /// recording) and their captions the soldiers' words (ScBarks.Resolve). Cached per entity, as Chain's.
        /// </summary>
        private static List<Voice> SoldierChain(EntityAlive npc)
        {
            string race, from, skin, rule;
            bool male;
            int variant;
            List<Voice> all = SoldierVoices();
            string seed = Seed(npc, false);
            RaceAndSex(npc, seed, out race, out male, out from, out skin, out variant, out rule);
            string sig = "S|" + (male ? "M" : "F") + "|" + (race ?? "") + "|" + seed + "|" + ScConfig.VoiceByRace + "|" + all.Count;
            KeyValuePair<string, List<Voice>> cached;
            if (chains.TryGetValue(npc.entityId, out cached) && cached.Key == sig) return cached.Value;
            List<Voice> chain = ChainFor(all, male, race, seed);
            if (chain.Count == 0)
                chain.Add(new Voice { Name = (male ? "male_" : "female_") + (race ?? "White") + "_" + SoldierVoiceName, Male = male, Race = race ?? "White", Military = true });
            if (chains.Count > 512) chains.Clear();
            chains[npc.entityId] = new KeyValuePair<string, List<Voice>>(sig, chain);
            return chain;
        }

        /// <summary>A voice from its folder name: &lt;male|female&gt;_&lt;Race&gt;_&lt;Name&gt;, or the old &lt;male|female&gt;_&lt;Name&gt; (raceless); null when it is neither.</summary>
        private static Voice ParseName(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            name = name.Trim();
            int us = name.IndexOf('_');
            if (us <= 0 || us == name.Length - 1) return null;
            string sex = name.Substring(0, us);
            bool male;
            if (sex.Equals("male", StringComparison.OrdinalIgnoreCase)) male = true;
            else if (sex.Equals("female", StringComparison.OrdinalIgnoreCase)) male = false;
            else return null;
            string rest = name.Substring(us + 1);
            int us2 = rest.IndexOf('_');
            string race = "";
            if (us2 > 0 && us2 < rest.Length - 1)
            {
                race = CanonRace(rest.Substring(0, us2));
                if (race == null) return null;             // a third part that is no race: a typo, not an old name
            }
            return new Voice { Name = name, Male = male, Race = race };
        }

        /// <summary>White, Black, Asian or Native (any case), as the table spells it; null for anything else.</summary>
        public static string CanonRace(string race)
        {
            if (string.IsNullOrEmpty(race)) return null;
            foreach (string r in Races) if (r.Equals(race.Trim(), StringComparison.OrdinalIgnoreCase)) return r;
            return null;
        }

        /// <summary>The voices found, for the log and the console: the recorded ones with their lines, and how many of the table have none yet.</summary>
        public static string Describe()
        {
            List<Voice> all = voices;
            if (all == null) return "not scanned yet";
            if (all.Count == 0) return "no voices (Voices is empty and Resources/" + Folder + " has none)";
            var sb = new StringBuilder();
            int silent = 0;
            foreach (Voice v in all)
            {
                if (!v.Recorded) { silent++; continue; }
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(v.Name).Append(" (").Append(v.Lines.Count).Append(v.Lines.Count == 1 ? " line" : " lines").Append(v.Listed ? ")" : ", not in Voices)");
            }
            if (sb.Length == 0) sb.Append("none recorded");
            if (silent > 0) sb.Append("; ").Append(silent).Append(silent == 1 ? " voice" : " voices").Append(" of the table with no recordings yet");
            return sb.ToString();
        }

        /// <summary>Round RV1: the raider voices found (Resources/RaiderVoices), with their lines, for the log and the console.</summary>
        public static string DescribeRaiders()
        {
            List<Voice> all = raiderVoices;
            if (all == null) return "not scanned yet";
            if (all.Count == 0) return "none (Resources/" + RaiderFolder + " has no voice folder) - raiders do not taunt";
            var sb = new StringBuilder();
            foreach (Voice v in all)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(v.Name).Append(" (").Append(v.Lines.Count).Append(v.Lines.Count == 1 ? " line)" : " lines)");
            }
            return sb.ToString();
        }

        /// <summary>Round MILv: the military voices found (Resources/MilitaryVoices), with their lines, for the log and the console.</summary>
        public static string DescribeMilitary()
        {
            List<Voice> all = militaryVoices;
            if (all == null) return "not scanned yet";
            if (all.Count == 0) return "none (Resources/" + MilitaryFolder + " has no voice folder) - GRANITE speaks in text only";
            var sb = new StringBuilder();
            foreach (Voice v in all)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(v.Name).Append(" (").Append(v.Lines.Count).Append(v.Lines.Count == 1 ? " line" : " lines")
                  .Append(string.Equals(v.Name, GraniteVoice, StringComparison.OrdinalIgnoreCase) ? ", GRANITE's)"
                          : string.Equals(v.Name, ScoutVoice, StringComparison.OrdinalIgnoreCase) ? ", the stranded soldier's)"
                          : v.Race != "" ? ", a soldier's: " + (v.Male ? "male " : "female ") + v.Race + ")"           // round MILVO
                          : ", unused)");
            }
            return sb.ToString();
        }

        /// <summary>
        /// Round 31: the voice race of a body's race or skin tone - one of Races as it is (White, Black, Asian, Native: never
        /// remapped; rule "race"), else the race ScConfig.VoiceRaceBySkin gives that tone (Vanity Vault's: "Espresso" -> Black;
        /// rule "skin"); a tone with several races picks one by a stable hash of seed, the NPC's race seed (RaceSeed), so they
        /// keep it. Null when it is neither (rule null): a tone not in the map speaks in any voice of its sex, as before.
        /// Round 32c: with VoiceRaceByFace a tone speaks in its face's race (variant 1-16: ScLooks.FaceRace; rule "face"), a
        /// White or Asian face with one of its sex's dark tones (VoiceDarkTonesMale / Female) in Black (rule "dark tone");
        /// VoiceRaceBySkin only for a variant outside 1-16. Pure: no logging.
        /// </summary>
        internal static string RaceFor(string raceOrSkin, int variant, bool male, string seed, out string rule)
        {
            rule = null;
            if (string.IsNullOrEmpty(raceOrSkin)) return null;
            string race = CanonRace(raceOrSkin);
            if (race != null) { rule = "race"; return race; }
            string tone = raceOrSkin.Trim();
            string face = ScConfig.VoiceRaceByFace ? ScLooks.FaceRace(variant) : null;
            if (face != null)
            {
                if ((face == "White" || face == "Asian") && ScConfig.Listed(male ? ScConfig.VoiceDarkTonesMale : ScConfig.VoiceDarkTonesFemale, tone))
                {
                    rule = "dark tone";
                    return "Black";
                }
                rule = "face";
                return face;
            }
            string[] to;
            if (!ScConfig.VoiceRaceBySkin.TryGetValue(tone, out to) || to == null || to.Length == 0) return null;
            rule = "skin";
            return to.Length == 1 ? to[0] : to[(int)(Fnv((seed ?? "") + "|race") % (uint)to.Length)];
        }

        /// <summary>
        /// V2: the race and sex a voice is picked for: the body's own archetype (for SC's bodies the look SC applied), else
        /// SC's saved look (a re-created body's, ScLooks.Get), else the class's sex with no race. from: model, look or class.
        /// Round 31: a race that is a skin tone (Vanity Vault's) goes through VoiceRaceBySkin (RaceFor, by seed - the NPC's
        /// race seed, RaceSeed); skin is that tone (null for one of the four races), mapped or not. A tone not in the map is
        /// logged once and gives no race (any voice of the sex). Round 32c: RaceFor asks the face first (the archetype's or the
        /// look's variant, out variant) and the sex; rule says what decided (RaceFor's: race, face, dark tone, skin or null).
        /// </summary>
        public static void RaceAndSex(EntityAlive npc, string seed, out string race, out bool male, out string from, out string skin, out int variant, out string rule)
        {
            race = null;
            male = true;
            from = "class";
            skin = null;
            variant = 0;
            rule = null;
            bool sexKnown = false;
            try
            {
                EModelSDCS m = npc != null ? npc.emodel as EModelSDCS : null;
                Archetype a = m != null ? m.Archetype : null;
                if (a != null)
                {
                    male = a.IsMale;
                    sexKnown = true;
                    from = "model";
                    variant = a.Variant;
                    race = RaceFor(a.Race, a.Variant, male, seed, out rule);
                    if (CanonRace(a.Race) == null && !string.IsNullOrEmpty(a.Race)) skin = a.Race.Trim();
                    if (race != null) return;
                }
                Look l = npc != null ? ScLooks.Get(npc) : null;
                if (l != null)
                {
                    if (!sexKnown) male = l.Male;
                    sexKnown = true;
                    string lrule;
                    string lrace = RaceFor(l.Race, l.Variant, male, seed, out lrule);
                    if (lrace != null)
                    {
                        race = lrace;
                        rule = lrule;
                        variant = l.Variant;
                        from = "look";
                        skin = CanonRace(l.Race) == null ? l.Race.Trim() : null;
                        return;
                    }
                    if (skin == null && !string.IsNullOrEmpty(l.Race)) { skin = l.Race.Trim(); variant = l.Variant; }
                }
                if (skin != null && ScConfig.VoiceByRace && unmappedSkins.Add(skin))   // once per tone per world (Chain runs often: no string built per call)
                    ScLog.Out("voice: skin tone '" + skin + "' is not in VoiceRaceBySkin - NPCs of this skin speak in any voice of their sex");
            }
            catch (Exception e)
            {
                ScLog.Once("voice-race", e);
            }
            if (!sexKnown) male = ScLooks.ClassIsMale(ScCommunity.ClassName(npc));
        }

        /// <summary>V2: the name a voice is dealt by: a survivor's name; a raider's name and entity id (raiders share names).</summary>
        private static string Seed(EntityAlive npc, bool raider)
        {
            return ScCommunity.DisplayName(npc) + (raider ? "#" + npc.entityId : "");
        }

        /// <summary>
        /// Round 32c (round 31 review L4): the seed a tone with several VoiceRaceBySkin races picks one by - a member's record
        /// name, the one MemberClip deals a runner's radio voice by while their body is away, so both pick the same race;
        /// everyone else's voice seed (Seed).
        /// </summary>
        private static string RaceSeed(EntityAlive npc, bool raider, string seed)
        {
            if (raider || npc == null) return seed;
            // round MP1: the real registry only - a client keeps choosing a voice as before until the voices travel (round MP4).
            // Round MP4: a client's copy too (ScRegistry.Ready), so the voice its own lines pick (a say-line SC says in Voice
            // Control's place there, its own talk) is the server's - the lines the server sends name their voice anyway
            Member m = ScRegistry.Ready ? ScRegistry.GetMember(npc.entityId) : null;
            return m != null && !string.IsNullOrEmpty(m.Name) ? m.Name : seed;
        }

        /// <summary>
        /// V2: the voices this NPC speaks in, first choice first (empty: none of their sex at all; null: not one of SC's
        /// survivors or raiders). By race (VoiceByRace and a race known): the two voices of their race and sex, the one
        /// their name picks first; then every other recorded voice of their sex, in an order their name sets (so one person
        /// borrows the same voice for every line). Otherwise every recorded voice of their sex, the one their name picks
        /// first (the pre-V2 deal). Cached per entity while their sex, race and name stay the same.
        /// Round RV1: a raider's chain is dealt the same way from the raider voices alone (RaiderVoices: one per race and sex) -
        /// the raider voice of their race and sex, then the other recorded raider voices of their sex - never a resident's.
        /// </summary>
        internal static List<Voice> Chain(EntityAlive npc)
        {
            return Chain(npc, false);
        }

        /// <summary>
        /// Round RV1: Chain; residentVoices: a raider's chain in the residents' voices as before RV1 (RecordChain only: a raider
        /// enclave's radio lines are recorded in the residents' voices alone), built afresh each time - never cached, so the
        /// raider's own chain stays in the cache.
        /// </summary>
        private static List<Voice> Chain(EntityAlive npc, bool residentVoices)
        {
            if (npc == null) return null;
            if (ScMilIntro.IsSoldierBody(npc)) return ScoutChain();      // round MILi: the stranded soldier speaks in his voice alone
            if (ScMilitary.SpeaksAsSoldier(npc)) return SoldierChain(npc);   // round MILVO: the Overwatch soldier, a soldier's voice of their race and sex; round MIL6: the patrols too
            Voice given = residentVoices ? null : EventVoice(npc);           // round EV1: an event's own voice first, then the ones dealt to them
            if (given != null)
            {
                var with = new List<Voice> { given };
                List<Voice> dealt = Chain(npc, true);
                if (dealt != null) foreach (Voice v in dealt) if (!ReferenceEquals(v, given)) with.Add(v);
                return with;
            }
            bool raider = ScXnpc.IsRaider(npc);
            if (!raider && !ScXnpc.IsSurvivorBody(npc)) return null;
            bool raiderSet = raider && !residentVoices;
            string race, from, skin, rule;
            bool male;
            int variant;
            // first: it parses the config when nothing has yet (round 31: VoiceRaceBySkin is read next); round RV1: a raider's
            // from the raider voices (RaiderVoices reads the residents' first, for the config)
            List<Voice> all = raiderSet ? RaiderVoices() : Voices();
            string seed = Seed(npc, raider);
            RaceAndSex(npc, RaceSeed(npc, raider, seed), out race, out male, out from, out skin, out variant, out rule);
            if (raider && residentVoices) return ChainFor(all, male, race, seed);
            // round 31: race is the voice race after VoiceRaceBySkin, so a body whose tone now maps to a race (an NPC met before
            // the map) gets a new signature and its chain is built again. Round 32c: RaceAndSex runs on every call and race is
            // its outcome - decided now by the face (the variant), the tone, the sex and the settings - so whatever changes the
            // race changes the signature; ChainFor reads nothing else but the sex, the race, the seed and VoiceByRace
            string sig = (raiderSet ? "R|" : "") + (male ? "M" : "F") + "|" + (race ?? "") + "|" + seed + "|" + ScConfig.VoiceByRace;
            KeyValuePair<string, List<Voice>> cached;
            if (chains.TryGetValue(npc.entityId, out cached) && cached.Key == sig) return cached.Value;
            List<Voice> chain = ChainFor(all, male, race, seed);
            if (chains.Count > 512) chains.Clear();
            chains[npc.entityId] = new KeyValuePair<string, List<Voice>>(sig, chain);
            return chain;
        }

        private static List<Voice> ChainFor(List<Voice> all, bool male, string race, string seed)
        {
            var chain = new List<Voice>();
            if (ScConfig.VoiceByRace && race != null)
            {
                var pool = new List<Voice>();
                foreach (Voice v in all) if (v.Listed && v.Male == male && v.Race == race) pool.Add(v);
                if (pool.Count > 0)
                {
                    int first = (int)(Fnv(seed) % (uint)pool.Count);
                    for (int i = 0; i < pool.Count; i++) chain.Add(pool[(first + i) % pool.Count]);
                }
            }
            var rest = new List<Voice>();
            foreach (Voice v in all) if (v.Male == male && v.Recorded && !chain.Contains(v)) rest.Add(v);
            if (chain.Count == 0)
            {
                // the pre-V2 deal: every recorded voice of the sex by name, the one the name picks first
                rest.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
                if (rest.Count == 0) return chain;
                int pick = (int)(Fnv(seed) % (uint)rest.Count);
                for (int i = 0; i < rest.Count; i++) chain.Add(rest[(pick + i) % rest.Count]);
                return chain;
            }
            rest.Sort((a, b) => Fnv(seed + "|" + a.Name).CompareTo(Fnv(seed + "|" + b.Name)));
            chain.AddRange(rest);
            return chain;
        }

        /// <summary>FNV-1a: a stable string hash (string.GetHashCode is not stable across runtimes). Round 31: ScLooks' hair color fix uses it too.</summary>
        internal static uint Fnv(string s)
        {
            uint h = 2166136261u;
            if (s != null) foreach (char c in s) { h ^= c; h *= 16777619u; }
            return h;
        }

        /// <summary>
        /// The clip for this line in this NPC's voices (the first voice of the chain that has it), the key it was found
        /// under and that voice; null when the line is not voiced. A line picked at runtime (vo2: lineKey, an enclave
        /// request's Localization key; vo10: a morale talk opener) is looked up by that key first, in every voice of the
        /// chain. Then the statement: the dialog in the key is the statement's own (a child dialog SCore opened has its own
        /// id), else the innermost open one.
        /// </summary>
        private static string ClipFor(List<Voice> chain, Dialog dialog, BaseStatement st, string lineKey, out string key, out Voice used)
        {
            key = null;
            used = null;
            if (chain == null || chain.Count == 0 || st == null || string.IsNullOrEmpty(st.ID)) return null;
            Dialog owner = st.OwnerDialog;
            if (owner == null && dialog != null)
            {
                owner = dialog;
                for (int depth = 0; owner.ChildDialog != null && depth < 8; depth++) owner = owner.ChildDialog;
            }
            string ownKey = owner != null && !string.IsNullOrEmpty(owner.ID) ? owner.ID + "." + st.ID : null;
            string alias = AliasOf(st.ID);      // round vo10: a statement that says another one's words plays its clip
            string path;
            // round vo10 (review): a line picked at runtime is looked up in the whole chain before the statement's own keys - the
            // morale opener's caption is its words, and the voice whose clip ScBarks.Resolve found must say them, not an earlier
            // voice's "Hello friend" (for a request line nothing changes: its statement has no clip of its own)
            if (!string.IsNullOrEmpty(lineKey))
                foreach (Voice v in chain)
                    if (v.Lines.TryGetValue(lineKey, out path)) { key = lineKey; used = v; return path; }
            foreach (Voice v in chain)
            {
                if (ownKey != null && v.Lines.TryGetValue(ownKey, out path)) { key = ownKey; used = v; return path; }
                if (v.Lines.TryGetValue(st.ID, out path)) { key = st.ID; used = v; return path; }
                if (alias != null && v.Lines.TryGetValue(alias, out path)) { key = alias; used = v; return path; }
            }
            return null;
        }

        /// <summary>Round vo10: ScVoiceLines.Aliases (Tools/voice_lines.py's ALIASES), by statement id.</summary>
        private static Dictionary<string, string> aliases;

        /// <summary>
        /// Round vo10: the line whose clip this statement plays because it says the same words (round MP7's
        /// scMp7PoiMarkedSt plays scPoiMarked's "It's on your map ..."), or null. Such a statement has no clip of its own.
        /// </summary>
        internal static string AliasOf(string statementId)
        {
            if (string.IsNullOrEmpty(statementId)) return null;
            if (aliases == null)
            {
                var a = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                string[] pairs = ScVoiceLines.Aliases;
                for (int i = 0; i + 1 < pairs.Length; i += 2) if (!string.IsNullOrEmpty(pairs[i])) a[pairs[i]] = pairs[i + 1];
                aliases = a;
            }
            string target;
            return aliases.TryGetValue(statementId, out target) ? target : null;
        }

#if SC_V34
        /// <summary>
        /// R2 (ScRadioTalk): this line's clip in a member's voices, and the voice that has it; null when none of their voices
        /// has it (or VoiceLines is off). Their body's own chain while it is loaded; else one built from their record - the
        /// look's sex and race (the class's sex without one) and their name, as Chain deals it - so a runner far away keeps
        /// the voice they talk in at home.
        /// </summary>
        internal static string MemberClip(Member m, string key, out string voice)
        {
            voice = null;
            if (m == null || string.IsNullOrEmpty(key) || !ScConfig.VoiceLines) return null;
            try
            {
                EntityAlive npc = ScCommunity.FindNpc(m.Id);
                // round m1v: the chain is RecordChain's - the body's own while it is a survivor body, else the record's (as before)
                List<Voice> chain = RecordChain(m, npc != null && ScXnpc.IsSurvivorBody(npc) ? npc : null);
                if (chain == null) return null;
                foreach (Voice v in chain)
                {
                    string path;
                    if (v.Lines.TryGetValue(key, out path)) { voice = v.Name; return path; }
                }
            }
            catch (Exception e)
            {
                ScLog.Once("voice-member-clip", e);
            }
            return null;
        }

        // ---- round m1v: the voice of anyone with a record (RadioSpeaker: an enclave's person, a band's, a member) ----

        /// <summary>
        /// Round m1v: the voices someone with a record speaks in - their body's own chain while it is in the world (a survivor's
        /// or a raider's body: Chain, as their talk, greetings and taunts), else one built from the record as Chain deals it:
        /// the look's sex and race (round 31: a skin tone too; round 32c: its face first) and their name as the seed (Chain's
        /// RaceSeed for a member - review L4). body: theirs, checked by the caller (a recycled id is not theirs).
        /// Round RV1: a raider's body speaks here in the residents' voices of its race and sex, as before RV1 (Chain's
        /// residentVoices) - the raider voices hold the taunts only, and a raider enclave's radio lines are recorded in the
        /// residents' voices, so its leader sounds on the radio as before whether or not their body is out.
        /// </summary>
        internal static List<Voice> RecordChain(Member who, EntityAlive body)
        {
            if (body != null && ScXnpc.IsRaider(body)) return Chain(body, true);
            if (body != null && ScXnpc.IsSurvivorBody(body)) return Chain(body);
            if (who == null) return null;
            List<Voice> all = Voices();     // first: it parses the config when nothing has yet
            bool male = who.Look != null ? who.Look.Male : ScLooks.ClassIsMale(who.Class);
            string rule;
            string race = who.Look != null ? RaceFor(who.Look.Race, who.Look.Variant, male, who.Name ?? "", out rule) : null;
            return ChainFor(all, male, race, who.Name ?? "");
        }

        /// <summary>
        /// Round m1v (ROADMAP item 2): MemberClip for an enclave's person. Their record's Id is 0 - MemberClip's FindNpc(m.Id)
        /// could never find them - so the voice is their body's chain while it is out (ScEnclavePeople.OwnBody), else their
        /// record's (RecordChain): the leader sounds the same on the radio as in person.
        /// </summary>
        internal static string MemberClip(EncPerson p, string key, out string voice)
        {
            voice = null;
            if (p == null || string.IsNullOrEmpty(key)) return null;
            string used;
            return RecordClip(p.Who, ScEnclavePeople.OwnBody(p), new[] { key }, null, out used, out voice);
        }

        /// <summary>
        /// Round m1v: the clip of one of these keys in this record's voices (RecordChain): the first voice that has any of them,
        /// one of its keys at random (rnd null: the first). key: the one picked. Null when none has any, or VoiceLines is off.
        /// </summary>
        internal static string RecordClip(Member who, EntityAlive body, IList<string> keys, System.Random rnd, out string key, out string voice)
        {
            key = null;
            voice = null;
            if (who == null || keys == null || keys.Count == 0 || !ScConfig.VoiceLines) return null;
            try
            {
                List<Voice> chain = RecordChain(who, body);
                var found = new List<string>();
                Voice v = FirstWith(chain, keys, found);
                if (v == null || found.Count == 0) return null;
                string k = found[found.Count == 1 || rnd == null ? 0 : rnd.Next(found.Count)];
                string path;
                if (!v.Lines.TryGetValue(k, out path)) return null;
                key = k;
                voice = v.Name;
                return path;
            }
            catch (Exception e)
            {
                ScLog.Once("voice-record-clip", e);
                return null;
            }
        }
#endif

        /// <summary>V2: the first voice of the chain with a clip for any of these keys, and those keys in it (null: none has one).</summary>
        internal static Voice FirstWith(List<Voice> chain, IList<string> keys, List<string> found)
        {
            found.Clear();
            if (chain == null || keys == null) return null;
            foreach (Voice v in chain)
            {
                foreach (string k in keys) if (v.Lines.ContainsKey(k)) found.Add(k);
                if (found.Count > 0) return v;
            }
            return null;
        }

        // ------------------------------------------------------------------ the dialog's hook ----

        /// <summary>
        /// A new line is on screen (XUiC_ScDialogLine); lineKey is the Localization key of a line picked at runtime (vo2:
        /// ScEncRequests' {req...} tokens), else null. Whatever SC was playing stops, unless this is that very line still
        /// being said; then this line plays when the survivor has a clip for it and has not started it in the last
        /// RepeatSeconds. Round vo11: silent - the line shows but is not voiced (ScOpeners: a quick re-talk shows her last
        /// opener again, a debug pick has no recording); whatever SC was playing still stops, and the statement's own clip
        /// (ClipFor's fallback, 0-XNPCCore's "Hello friend") does not play under the other line's words.
        /// </summary>
        public static void OnLine(EntityAlive npc, Dialog dialog, BaseStatement st, string lineKey, bool silent = false)
        {
            if (npc == null || st == null) return;
            if (silent)
            {
                Stop();
                return;
            }
            string key = null;
            Voice used;
            string path = ScConfig.VoiceLines ? ClipFor(TalkChain(npc), dialog, st, lineKey, out key, out used) : null;
            string tag = path != null ? npc.entityId + "|" + key : null;
            if (tag != null && tag == playingTag && Time.unscaledTime < playingUntil) return;   // still saying it
            Stop();
            if (tag == null) return;
            float at;
            if (recent.TryGetValue(tag, out at) && Time.unscaledTime - at < RepeatSeconds) return;
            Play(npc, tag, path);
        }

        /// <summary>
        /// vo2: a line said as the talk closes (an enclave leader's answer to "Let me think about it.", which comes as a
        /// tell): it plays as a dialog line does - in the survivor's voice, under the repeat rule - and the talk's close
        /// does not stop it (OnTalkClosed). Round m1v (the review's fix 3): true when a clip was found and is loading or
        /// playing (false: VoiceLines off, no recording in their talk voice, said within RepeatSeconds); started gets the clip
        /// once it really plays; failed (the m1v re-check's N3) runs instead when it never does - the clip did not load, the NPC
        /// died or went meanwhile, or another SC line took over first.
        /// </summary>
        public static bool SayAfterTalk(EntityAlive npc, string key, Action<AudioClip> started = null, Action failed = null)
        {
            if (npc == null || string.IsNullOrEmpty(key) || !ScConfig.VoiceLines) return false;
            var found = new List<string>();
            Voice v = FirstWith(TalkChain(npc), new[] { key }, found);
            string path;
            if (v == null || !v.Lines.TryGetValue(key, out path)) return false;
            string tag = npc.entityId + "|" + key;
            float at;
            if (recent.TryGetValue(tag, out at) && Time.unscaledTime - at < RepeatSeconds) return false;
            Play(npc, tag, path, started, failed);
            parting = true;   // after Play: its Stop clears the flag
            NoteParted(npc.entityId);       // round TG1
            return true;
        }

        /// <summary>Round TG1 (ScGoodbyes): a line said as a talk closes started on this NPC here, or was sent for her (now).</summary>
        internal static void NoteParted(int npcId)
        {
            if (partedAt.Count > 256) partedAt.Clear();
            partedAt[npcId] = Time.unscaledTime;
        }

        /// <summary>Round TG1 (ScGoodbyes): such a line started on this NPC (or was sent for her) within the last seconds.</summary>
        internal static bool PartedWithin(int npcId, float seconds)
        {
            float at;
            return partedAt.TryGetValue(npcId, out at) && Time.unscaledTime - at <= seconds;
        }

        /// <summary>Round TG1 (ScGoodbyes): SC's clip in a talk is playing on her now (her line as the talk closed).</summary>
        internal static bool TalkLineOn(EntityAlive npc)
        {
            return (object)npc != null && npc.entityId == playingEntity && ClipMsLeft() > 0;
        }

        /// <summary>Round EV1: is there a recording of this line in one of the voices a talk with them is said in?</summary>
        internal static bool Records(EntityAlive npc, string key)
        {
            List<Voice> chain = TalkChain(npc);
            return chain != null && !string.IsNullOrEmpty(key) && chain.Exists(v => v.Lines.ContainsKey(key));
        }

        /// <summary>The voices a talk's line is said in: one of the community's survivors only (a raider is never talked to).</summary>
        private static List<Voice> TalkChain(EntityAlive npc)
        {
            return npc != null && ScXnpc.IsSurvivorBody(npc) ? Chain(npc) : null;
        }

        /// <summary>
        /// The talk closed (XUiC_ScDialogLine): SC's clip stops, unless it is a line said as the talk closes (SayAfterTalk).
        /// V1: the gate lets go of the NPC, except while that parting line plays; the answer pass ends with the talk.
        /// </summary>
        public static void OnTalkClosed()
        {
            talkingTo = -1;
            answerNpc = -1;
            if (!parting) Stop();
        }

        // ------------------------------------------------------------------ V1: the voice gate ----

        /// <summary>
        /// V1: the talk is open on this NPC (XUiC_ScDialogLine.Update, every frame its Respondent is known). A new talk ends
        /// an earlier answer pass, and on one of the community's survivors hides Voice Control's HUD subtitle once.
        /// </summary>
        public static void TalkOn(EntityAlive npc)
        {
            int id = npc != null ? npc.entityId : -1;
            if (id == talkingTo) return;
            talkingTo = id;
            answerNpc = -1;
            if (id >= 0 && ScConfig.MuteVcInTalk && ScXnpc.IsSurvivorBody(npc)) ClearVcSubtitle();
        }

        /// <summary>Why SC holds this NPC's voice ("talk open", "SC line playing"), or null. Ignores the answer pass.</summary>
        private static string HeldWhy(EntityAlive npc)
        {
            if ((object)npc == null || !ScConfig.MuteVcInTalk) return null;
            int id = npc.entityId;
            string why = id == talkingTo ? "talk open" : id == playingEntity && ClipMsLeft() > 0 ? "SC line playing" : null;
            return why != null && ScXnpc.IsSurvivorBody(npc) ? why : null;
        }

        private static int ClipMsLeft()
        {
            return playingEntity < 0 ? 0 : unchecked(playingUntilMs - Environment.TickCount);
        }

        /// <summary>
        /// V1: Voice Control keeps quiet on this NPC: one of the community's survivors (on the player body), MuteVcInTalk on,
        /// and SC's talk open on them or SC's line still playing on them - unless the player spoke to them through Voice
        /// Control since SC's last line (the answer pass).
        /// </summary>
        public static bool HoldsVoice(EntityAlive npc)
        {
            return HeldWhy(npc) != null && npc.entityId != answerNpc;
        }

        /// <summary>A cheap first test on an entity id (the MP relay's prefix asks before it looks the entity up).</summary>
        public static bool MayHold(int entityId)
        {
            return entityId >= 0 && (entityId == talkingTo || entityId == playingEntity);
        }

        /// <summary>
        /// V1, the gate's question at each of Voice Control's sinks: true = swallow this call (counted, and one Verbose line
        /// naming the NPC and the sink). A call let through by the answer pass is counted too.
        /// </summary>
        public static bool Swallow(EntityAlive npc, string sink, string what)
        {
            // round vo13: no line starts while the game is paused - Voice Control's own neither, on any NPC (its caller hears it
            // dropped). Before the answer pass, which would let an answer through. Round VO13 review: an answer to the player is
            // held for the resume before this (DeferWhilePaused); what reaches here while paused is dropped
            bool paused = (object)npc != null && ScVoicePause.Now;
            string why = paused ? "the game is paused" : HeldWhy(npc);
            if (why == null) return false;
            if (paused) ScVoicePause.NoteRefused("Voice Control's " + what);
            int total;
            lock (gateLock)
            {
                if (!paused && npc.entityId == answerNpc)
                {
                    letThrough++;
                    return false;
                }
                int n;
                swallowedBy.TryGetValue(sink, out n);
                swallowedBy[sink] = n + 1;
                total = ++swallowedTotal;
            }
            ScLog.Verbose("voice gate: kept Voice Control quiet on " + ScCommunity.DisplayName(npc) + " (" + npc.entityId + "): " + what
                          + " at " + sink + " (" + why + "), " + total + " this session");
            return true;
        }

        /// <summary>
        /// Round VO13 review: the game is paused and this call of Voice Control's is an answer to the player - reply 1 (the call's
        /// isReply), or reply -1 (it cannot say) on the NPC the player spoke to (the answer pass's NPC) - so it is held, not
        /// swallowed: ScVoicePause makes the same call again at the resume (replay), and its callbacks wait with it. When the
        /// call's owner (Voice Control's player) is gone by then, its callbacks run as for a silenced line. Every other line of
        /// Voice Control's is swallowed while paused, on every NPC - the game is paused (Swallow). True: held.
        /// Round VO13 re-check: an answer also waits while others are held with the game resumed (ScVoicePause.HoldingCalls: the
        /// frame between the unpause and the resume's tick), behind them, so it never plays before them. Nothing after HoldCall
        /// may throw into Pass's catch - that would play the call now and again at the resume: the log line cannot.
        /// </summary>
        internal static bool DeferWhilePaused(EntityAlive npc, string sink, string what, int reply, object owner, Action replay, Action onComplete,
                                              Action onDropped)
        {
            if (replay == null || (object)npc == null) return false;
            bool paused = ScVoicePause.Now;
            if (!paused && !ScVoicePause.HoldingCalls) return false;
            if (!(reply > 0 || (reply < 0 && npc.entityId == answerNpc))) return false;
            int id = npc.entityId;
            string line = "voice gate: " + what + " answering the player on " + id + " at " + sink
                          + (paused ? " waits for the resume (the game is paused)" : " waits behind the answers held over the pause");
            if (!ScVoicePause.HoldCall("Voice Control's " + what, owner as UnityEngine.Object, replay, () => RunSilenced(npc, sink, onComplete, onDropped)))
                return false;
            // round VO13 re-check: held - a log error must not make Pass play it now as well
            try { ScLog.Verbose(line); }
            catch (Exception) { }
            return true;
        }

        /// <summary>
        /// V1: the player spoke to this NPC through Voice Control (NPCChatComponent.ProcessPlayerMessage: push-to-talk, typed
        /// chat): it answers through Voice Control until SC's next line on it, the talk's close, or a new talk.
        /// </summary>
        public static void PlayerSpoke(EntityAlive npc, string how)
        {
            if ((object)npc == null || !ScXnpc.IsSurvivorBody(npc)) return;   // another NPC never takes the pass from the one you talk to
            bool held = HeldWhy(npc) != null;
            answerNpc = npc.entityId;
            if (held) ScLog.Verbose("voice gate: " + ScCommunity.DisplayName(npc) + " (" + npc.entityId + ") answers through Voice Control until SC's next line (" + how + ")");
        }

        /// <summary>V1: the player asked Voice Control something from the open talk (a dialog row Voice Control answers): the pass for that talk's NPC.</summary>
        public static void PlayerAskedInTalk(string how)
        {
            if (talkingTo < 0) return;
            World w = ScCommunity.World;
            EntityAlive npc = w != null ? w.GetEntity(talkingTo) as EntityAlive : null;
            if (npc != null) PlayerSpoke(npc, how);
        }

        /// <summary>V1: hides Voice Control's HUD subtitle (SubtitleManager.Instance.ClearSubtitle(), bound by name).</summary>
        private static void ClearVcSubtitle()
        {
            try
            {
                if (!subBound)
                {
                    subBound = true;
                    Type t = ScTypes.Find("XNPCVoiceControl.UI.SubtitleManager");
                    pSubInstance = t != null ? t.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static) : null;
                    mClearSub = t != null ? t.GetMethod("ClearSubtitle", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null) : null;
                    if (t != null && (pSubInstance == null || mClearSub == null))
                        ScLog.Once("voice-gate-subtitle-bind", "voice gate: Voice Control's SubtitleManager.Instance / ClearSubtitle() not found - its HUD subtitle is not hidden as a talk opens (Voice Control update?)");
                }
                if (pSubInstance == null || mClearSub == null) return;
                object mgr = pSubInstance.GetValue(null, null);
                if (mgr != null) mClearSub.Invoke(mgr, null);
            }
            catch (Exception e)
            {
                ScLog.Once("voice-gate-subtitle", e);
            }
        }

        /// <summary>
        /// V1 test aid (sc voice sayline): after some seconds this survivor is given one of 0-XNPCCore's say-lines, the way
        /// XNPCCore gives it - its "XNPCCore.SayLine" hook, which Voice Control 3.4 installs - or, without the hook (Voice
        /// Control 3.2 has none), through SubtitleManager.AcknowledgeCommand with the line's words. So the gate can be watched
        /// with a talk open (run it, close the console, open the talk before it fires).
        /// </summary>
        public static string SayLineLater(EntityAlive npc, string line, float seconds)
        {
            GameManager gm = GameManager.Instance;
            if (npc == null || gm == null) return "no survivor";
            gm.StartCoroutine(SayLineAfter(npc, line, seconds));
            return ScCommunity.DisplayName(npc) + " (" + npc.entityId + ") is given the say-line " + line + " in "
                   + seconds.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " s";
        }

        private static IEnumerator SayLineAfter(EntityAlive npc, string line, float seconds)
        {
            if (seconds > 0f) yield return new WaitForSeconds(seconds);
            SayLineNow(npc, line);
        }

        private static void SayLineNow(EntityAlive npc, string line)
        {
            try
            {
                if (npc == null || npc.IsDead()) return;   // Unity null: gone meanwhile
                bool held = HoldsVoice(npc);
                string how;
                var hook = AppDomain.CurrentDomain.GetData("XNPCCore.SayLine") as Action<EntityAlive, string>;
                if (hook != null)
                {
                    how = "0-XNPCCore's say-line hook";
                    hook(npc, line);
                }
                else
                {
                    MethodBase ack = Patches_VoiceControl.AckTarget();
                    if (ack == null)
                    {
                        ScLog.Out("voice gate test: no say-line hook and no Voice Control - nothing said");
                        return;
                    }
                    how = "Voice Control's AcknowledgeCommand";
                    var args = new object[ack.GetParameters().Length];   // trigger, trace (and 3.4's subtitle) stay null
                    args[0] = npc;
                    args[2] = line == "ammo.dry" ? "I'm out of ammo." : line;
                    ack.Invoke(null, args);
                }
                ScLog.Out("voice gate test: " + ScCommunity.DisplayName(npc) + " (" + npc.entityId + ") was given the say-line " + line + " through " + how
                          + (held ? " - held: Voice Control stays quiet" : " - not held: Voice Control says it"));
            }
            catch (Exception e)
            {
                ScLog.Once("voice-gate-sayline", e);
            }
        }

        /// <summary>V1: per world (ModApi, GameStarting): no talk, no clip, no pass, counters at zero.</summary>
        public static void Reset()
        {
            SelfCall = false;
            talkingTo = -1;
            playingEntity = -1;
            answerNpc = -1;
            lock (gateLock)
            {
                swallowedBy.Clear();
                swallowedTotal = 0;
                letThrough = 0;
                callbackCounts.Clear();          // round nc4
            }
            vcCutTalk = vcCutBark = vcDroppedInCall = 0;
            callSerial = 0;
            // V2: the voice table is read again for the new world's config; barks, greetings and taunts start over
            voices = null;
            raiderVoices = null;             // round RV1
            militaryVoices = null;           // round MILv
            guestVoices = null;              // round EV1
            scoutChain = null;               // round MILi
            soldierVoices = null;            // round MILVO
            chains.Clear();
            unmappedSkins.Clear();   // round 31: the new world's config may map them
            barkUntil.Clear();
            partedAt.Clear();                // round TG1
            fileSeconds.Clear();             // round RV1 follow-up
            barkOnVc.Clear();                // round m1w
            ReleaseAllVcSources();           // round vo12: Voice Control's own settings back on every source still held
            ownSourceLogged = vcSourceLogged = false;
            pendingDone.Clear();
            ownSources.Clear();              // round vo13
            talkMsAtPause = 0;
            ScVoicePause.Reset();
            netSent = netHeard = netNoBody = netHeld = netNoClip = 0;   // round MP4
            ScBarks.Reset();
            ScGreetings.Reset();
            ScMoraleVoice.Reset();           // round vo10
            ScOpeners.Reset();               // round vo11: the talk openers' per-talk state and quiet windows
            ScTaunts.Reset();
        }

        private static string NameOf(int entityId)
        {
            World w = ScCommunity.World;
            EntityAlive e = w != null ? w.GetEntity(entityId) as EntityAlive : null;
            return (e != null ? ScCommunity.DisplayName(e) : "entity") + " (" + entityId + ")";
        }

        /// <summary>sc voice gate: the switch, the NPC held and why, the answer pass, and the session's counters.</summary>
        public static string GateStatus()
        {
            var sb = new StringBuilder();
            sb.Append("MuteVcInTalk=").Append(ScConfig.MuteVcInTalk).Append("; talk open on ");
            if (talkingTo < 0) sb.Append("nobody");
            else
            {
                World w = ScCommunity.World;
                Entity e = w != null ? w.GetEntity(talkingTo) : null;
                sb.Append(NameOf(talkingTo)).Append(e != null && ScXnpc.IsSurvivorBody(e) ? " (held)" : " (not one of the community's survivors: not held)");
            }
            int left = ClipMsLeft();
            sb.Append("; SC line playing on ").Append(left > 0 ? NameOf(playingEntity) + " for " + (left / 1000f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s more" : "nobody");
            sb.Append("; answer pass: ").Append(answerNpc >= 0 ? NameOf(answerNpc) : "nobody");
            lock (gateLock)
            {
                sb.Append("; swallowed this session: ").Append(swallowedTotal);
                if (swallowedBy.Count > 0)
                {
                    var keys = new List<string>(swallowedBy.Keys);
                    keys.Sort(StringComparer.Ordinal);
                    sb.Append(" (");
                    for (int i = 0; i < keys.Count; i++) sb.Append(i > 0 ? ", " : "").Append(keys[i]).Append('=').Append(swallowedBy[keys[i]]);
                    sb.Append(')');
                }
                sb.Append("; let through by the answer pass: ").Append(letThrough);
                // round nc4: which of Voice Control's callbacks SC ran for a line it silenced or said in its place, per sink
                sb.Append("; Voice Control callbacks run: ");
                if (callbackCounts.Count == 0) sb.Append("none yet");
                else
                {
                    var ck = new List<string>(callbackCounts.Keys);
                    ck.Sort(StringComparer.Ordinal);
                    for (int i = 0; i < ck.Count; i++) sb.Append(i > 0 ? ", " : "").Append(ck[i]).Append('=').Append(callbackCounts[ck[i]]);
                }
            }
            sb.Append("; SC lines cut by Voice Control (3.4.07 onDropped: ").Append(vcTellsDrops ? "bound" : "not bound").Append("): talk ").Append(vcCutTalk)
              .Append(", barks ").Append(vcCutBark).Append(", dropped as handed over ").Append(vcDroppedInCall);
            return sb.ToString();
        }

        // ------------------------------------------------------------------ playing ----

        private static void Play(EntityAlive npc, string tag, string path, Action<AudioClip> started = null, Action failed = null)
        {
            // round vo13: no line starts while the game is paused - asked first (round VO13 review), so a refused line does not
            // stop the one already held by the pause
            if (PausedNow("a talk line")) { PlayFailed(failed); return; }
            Stop();
            // V1: SC's new line on this NPC ends the answer pass - Voice Control's answer still queued is swallowed from here
            if (answerNpc == npc.entityId)
            {
                answerNpc = -1;
                ScLog.Verbose("voice gate: SC's line on " + ScCommunity.DisplayName(npc) + " (" + npc.entityId + ") ends the answer pass");
            }
            int id = npc.entityId;
            int my = token;
            // V2: SC loads the clip (ScClipCache, LRU) and then plays it through Voice Control's player where there is one -
            // decompressed for that player's lip sync, compressed for SC's own source
            bool forVc = VcPlayer(npc) != null;
            ScClipCache.Get(path, !forVc, clip =>
            {
                bool begun = false;                             // m1v N3: failed runs when this never starts the clip
                try
                {
                    if (my != token || clip == null) { PlayFailed(failed); return; }   // superseded meanwhile, or did not load (logged by the cache)
                    if (npc == null || npc.IsDead()) { PlayFailed(failed); return; }    // Unity null: gone while the clip loaded
                    if (PausedNow("a talk line")) { PlayFailed(failed); return; }       // round vo13: loaded while paused
                    FinishPending(id);                          // M1: a bark's taken-over callback, before this line cuts it
                    Component player = forVc ? VcPlayer(npc) : null;
                    // round nc4: the talk line's token goes with it - a cut Voice Control reports (3.4.07) ends the gate's hold
                    AudioClip on = player != null ? PlayOnVc(player, path, clip, new VcLine { Npc = id, Talk = true, Token = my }) : null;
                    if (on != null)
                    {
                        playingPlayer = player;
                        Started(id, tag, on);
                    }
                    else PlayOwn(npc, tag, clip);
                    begun = true;
                    ScClipCache.MarkPlaying(clip);
                    if (started != null)                        // round m1v (the review's fix 3): SayAfterTalk's caller learns it plays
                    {
                        try { started(on ?? clip); }
                        catch (Exception se) { ScLog.Once("voice-play-started", se); }
                    }
                }
                catch (Exception e)
                {
                    ScLog.Once("voice-play", e);
                    if (!begun) PlayFailed(failed);
                }
            });
        }

        /// <summary>The m1v re-check's N3: Play's failure path (its caller's callback, guarded).</summary>
        private static void PlayFailed(Action failed)
        {
            if (failed == null) return;
            try { failed(); }
            catch (Exception e) { ScLog.Once("voice-play-failed", e); }
        }

        /// <summary>A clip started: what Stop, the repeat rule and (V1) the voice gate read.</summary>
        private static void Started(int entityId, string tag, AudioClip clip)
        {
            playingTag = tag;
            playingClip = clip;
            playingUntil = Time.unscaledTime + clip.length;
            playingEntity = entityId;
            playingUntilMs = unchecked(Environment.TickCount + (int)(clip.length * 1000f) + 250);   // + a little for the start
            if (recent.Count >= RecentMax)
            {
                var old = new List<string>();
                foreach (KeyValuePair<string, float> kv in recent) if (Time.unscaledTime - kv.Value >= RepeatSeconds) old.Add(kv.Key);
                foreach (string k in old) recent.Remove(k);
                if (recent.Count >= RecentMax) recent.Clear();
            }
            recent[tag] = Time.unscaledTime;
        }

        /// <summary>Stops SC's own clip, if one is playing (never anything Voice Control started).</summary>
        public static void Stop()
        {
            token++;
            try
            {
                if (playingPlayer != null)   // Unity null: a destroyed NPC's player needs no stop
                {
                    bool ours;
                    AudioSource src = null;
                    if (fSource != null)
                    {
                        src = fSource.GetValue(playingPlayer) as AudioSource;
                        ours = src != null && src.isPlaying && (object)src.clip == (object)playingClip;
                    }
                    else ours = Time.unscaledTime < playingUntil;
                    if (ours)
                    {
                        mStop.Invoke(playingPlayer, null);
                        if (src != null) ReleaseVcSource(src);   // round vo12: Voice Control's own settings back at once
                    }
                }
                if (playingOwn != null && (object)playingOwn.clip == (object)playingClip)
                {
                    playingOwn.Stop();
                    ScVoicePause.Forget(playingOwn);     // round vo13: stopped while paused - not resumed after
                }
            }
            catch (Exception e)
            {
                ScLog.Once("voice-stop", e);
            }
            playingTag = null;
            playingPlayer = null;
            playingOwn = null;
            playingClip = null;
            playingEntity = -1;
            parting = false;
        }

        /// <summary>Voice Control's player on this NPC, when Voice Control has set one up; null otherwise.</summary>
        private static Component VcPlayer(EntityAlive npc)
        {
            if (!BindVc() || npc == null || npc.gameObject == null) return null;
            return npc.gameObject.GetComponent(tPlayer);
        }

        private static bool BindVc()
        {
            if (vcBound) return tPlayer != null;
            vcBound = true;
            try
            {
                tPlayer = ScTypes.Find("XNPCVoiceControl.TTS.NPCAudioPlayer");
                tEntry = ScTypes.Find("XNPCVoiceControl.Core.ClipEntry");
                Type tLoader = ScTypes.Find("XNPCVoiceControl.Core.VoiceClipLoader");
                if (tPlayer == null || tEntry == null || tLoader == null)
                {
                    tPlayer = null;
                    ScLog.Out("voice: Voice Control is not loaded - clips play from SC's own source (no lip sync)");
                    return false;
                }
                fPath = tEntry.GetField("AudioPath", BindingFlags.Public | BindingFlags.Instance);
                mGetClip = tLoader.GetMethod("GetClip", BindingFlags.Public | BindingFlags.Static, null, new[] { tEntry, typeof(Action<AudioClip>) }, null);
                // round nc4: Voice Control 3.4.07's (ClipEntry, Action onComplete, Action onDropped) first - it tells SC when it cuts
                // SC's line (OnVcDropped) - then the (ClipEntry, Action) before it
                mPlayClipFile = tPlayer.GetMethod("PlayClipFile", BindingFlags.Public | BindingFlags.Instance, null, new[] { tEntry, typeof(Action), typeof(Action) }, null);
                vcTellsDrops = mPlayClipFile != null;
                if (mPlayClipFile == null)
                    mPlayClipFile = tPlayer.GetMethod("PlayClipFile", BindingFlags.Public | BindingFlags.Instance, null, new[] { tEntry, typeof(Action) }, null);
                mStop = tPlayer.GetMethod("Stop", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
                fSource = tPlayer.GetField("_audioSource", BindingFlags.NonPublic | BindingFlags.Instance);
                if (fPath == null || mGetClip == null || mPlayClipFile == null || mStop == null)
                {
                    ScLog.Err("voice: Voice Control's player has changed (AudioPath " + (fPath != null) + ", GetClip " + (mGetClip != null)
                              + ", PlayClipFile " + (mPlayClipFile != null) + ", Stop " + (mStop != null) + ") - clips play from SC's own source (no lip sync)");
                    tPlayer = null;
                    return false;
                }
                // V2: its busy state (a bark never starts over Voice Control's speech) and its loader cache (PlayOnVc)
                FieldInfo f = tPlayer.GetField("_isPlaying", BindingFlags.NonPublic | BindingFlags.Instance);
                fIsPlaying = f != null && f.FieldType == typeof(bool) ? f : null;
                f = tPlayer.GetField("_draining", BindingFlags.NonPublic | BindingFlags.Instance);
                fDraining = f != null && f.FieldType == typeof(bool) ? f : null;
                if (fIsPlaying == null || fDraining == null)
                    ScLog.Warn("voice: Voice Control's NPCAudioPlayer._isPlaying / _draining not found (Voice Control update?) - SC's barks may start over its speech");
                ScLog.Out("voice: clips play through Voice Control's player where it has one (lip sync)"
                          + (vcTellsDrops ? "; it tells SC when it cuts SC's line (Voice Control 3.4.07's onDropped)" : "")
                          + (fSource == null ? "; its AudioSource is not readable, so a stop trusts the clip's length" : ""));
                return true;
            }
            catch (Exception e)
            {
                tPlayer = null;
                ScLog.Once("voice-bind", e);
                return false;
            }
        }

        /// <summary>V2: Voice Control's loader cache (VoiceClipLoader._cache, _lock), bound once; false when it has changed.</summary>
        private static bool BindVcCache()
        {
            if (vcCacheBound) return vcCache != null;
            vcCacheBound = true;
            try
            {
                Type tLoader = ScTypes.Find("XNPCVoiceControl.Core.VoiceClipLoader");
                FieldInfo fCache = tLoader != null ? tLoader.GetField("_cache", BindingFlags.NonPublic | BindingFlags.Static) : null;
                FieldInfo fLock = tLoader != null ? tLoader.GetField("_lock", BindingFlags.NonPublic | BindingFlags.Static) : null;
                vcCache = fCache != null ? fCache.GetValue(null) as Dictionary<string, AudioClip> : null;
                vcCacheLock = fLock != null ? fLock.GetValue(null) : null;
                if (vcCache == null || vcCacheLock == null)
                {
                    vcCache = null;
                    if (tLoader != null)
                        ScLog.Warn("voice: Voice Control's VoiceClipLoader._cache / _lock not found (Voice Control update?) - SC's clips played through its player stay in its cache for the session");
                }
            }
            catch (Exception e)
            {
                vcCache = null;
                ScLog.Once("voice-bind-cache", e);
            }
            return vcCache != null;
        }

        /// <summary>
        /// V2: plays a clip SC loaded on Voice Control's player (lip sync, its volume and range): the clip goes into Voice
        /// Control's loader cache under its path for the one PlayClipFile call - which then finds it and starts it at once,
        /// inside the call - and comes out again, so Voice Control never keeps SC's clips. Without that cache (a changed
        /// Voice Control) its loader loads the file itself and keeps it (vcPaths, sc voice rescan). V1: SelfCall lets the
        /// call through the gate. onComplete: Voice Control calls it when the clip ends (or at once when it cannot play).
        /// Returns the clip now on the player's source (the cache's own copy when Voice Control already had one), or null
        /// when nothing was handed over. Round vo12: the player's AudioSource is SC's 3D voice while the clip plays
        /// (HoldVcSource; reach: how far it carries), Voice Control's own settings given back after.
        /// Round nc4: line - the NPC, the talk line's token or the bark's taken-over callback (onComplete is its Run). On Voice
        /// Control 3.4.07 its onDropped is line.Dropped (OnVcDropped); a drop signaled inside this call means the line never
        /// started on the player: null comes back and the caller plays it from SC's own source.
        /// </summary>
        private static AudioClip PlayOnVc(Component player, string path, AudioClip clip, VcLine line, Reach reach = Reach.Talk)
        {
            if (player == null || clip == null || line == null || !BindVc()) return null;
            Action onComplete = line.Done != null ? (Action)line.Done.Run : null;
            line.Serial = ++lineSerial;
            line.Player = player;
            line.On = clip;
            object entry = Activator.CreateInstance(tEntry);
            fPath.SetValue(entry, path);
            bool seeded = false;
            AudioClip expected = clip;    // round vo12 (review): SC's line as it lands on the source - ours, or Voice Control's own cached copy
            if (BindVcCache())
            {
                lock (vcCacheLock)
                {
                    AudioClip have;
                    if (!vcCache.TryGetValue(path, out have))
                    {
                        vcCache[path] = clip;
                        seeded = true;
                    }
                    else if (have != null) expected = have;
                }
            }
            else vcPaths.Add(path);
            // round vo12 (re-check fix 1): the clip on the source before the call - a ByTime hold waits for a clip other than this one
            // (read after the call it would be SC's own line when Voice Control starts it at once from its own cache)
            AudioSource before = fSource != null ? fSource.GetValue(player) as AudioSource : null;
            AudioClip seen = before != null ? before.clip : null;
            SelfCall = true;              // V1: the gate's PlayClipFile prefix lets SC's own call through
            callSerial = line.Serial;     // round nc4: a drop of this line inside the call only marks it
            try { mPlayClipFile.Invoke(player, vcTellsDrops ? new object[] { entry, onComplete, (Action)line.Dropped } : new object[] { entry, onComplete }); }
            finally
            {
                SelfCall = false;
                callSerial = 0;
                if (seeded)
                {
                    lock (vcCacheLock)
                    {
                        AudioClip c;
                        if (vcCache.TryGetValue(path, out c) && (object)c == (object)clip) vcCache.Remove(path);
                    }
                }
            }
            if (line.DroppedInCall)
            {
                // round nc4: Voice Control 3.4.07 dropped it as it was handed over - it never started there and never will, so
                // SC's own source says it (no two voices: Voice Control has given it up)
                vcDroppedInCall++;
                ScLog.OnceOut("voice-vc-dropped-in-call", "voice (round nc4): Voice Control dropped one of SC's lines as it was handed over - SC plays such a line from its own source");
                return null;
            }
            // started inside the call from the cache (ours or Voice Control's own copy); without the cache its loader is still
            // loading the file, which plays as long as ours
            AudioSource src = fSource != null ? fSource.GetValue(player) as AudioSource : null;
            if (src == null)
                ScLog.OnceOut("voice-vc-source-none", "voice (round vo12): Voice Control's player has no readable AudioSource (_audioSource) - SC's lines on it play as Voice Control sets its source up (Voice Control update?)");
            if (!BindVcCache())
            {
                // round vo12: the clip on the source is not known yet (its loader loads the file itself): held by time, made 3D
                // only once a clip of SC's line's length lands on the source (WatchVcSource)
                if (src != null) HoldVcSource(src, clip, true, clip.length, reach, player.transform, seen, 1.5f);
                return clip;
            }
            // round vo12 (review fix 3): held only while SC's own clip is on the source. When PlayClipFile did not start it (queued
            // or refused), src.clip is Voice Control's previous clip: not made 3D now, and SC does not play its own source as well
            // (Voice Control may still play the line later: never two voices) - and the line counts as SC's clip, so a later Stop
            // or busy test never mistakes Voice Control's own speech for it. Re-check fix 2: a queued line is caught as it starts -
            // a ByTime hold (its length + 15 s) adopts the next clip of SC's line's length (Voice Control loads its own copy: the
            // seeded entry is gone) and ends at once on any other
            AudioClip on = src != null ? src.clip : null;
            if (on != null && ((object)on == (object)expected || (object)on == (object)clip))
            {
                HoldVcSource(src, on, false, on.length, reach, player.transform);
                line.On = on;                 // round nc4: the clip a drop refers to (Voice Control's own cached copy, maybe)
                return on;
            }
            if (src != null)
            {
                vcNotStarted++;
                ScLog.OnceOut("voice-vc-not-started", "voice (round vo12): Voice Control's player did not start SC's line at once (queued or refused) - made 3D only if it starts within its length and 15 s, so none of Voice Control's own speech is");
                HoldVcSource(src, clip, true, clip.length, reach, player.transform, on, 15f);
            }
            return clip;
        }

        /// <summary>V2: Voice Control is saying something on this player (a clip, a sentence, or a queue still draining).</summary>
        private static bool VcBusy(Component player)
        {
            try
            {
                if (player == null) return false;
                if (fIsPlaying != null && (bool)fIsPlaying.GetValue(player)) return true;
                if (fDraining != null && (bool)fDraining.GetValue(player)) return true;
            }
            catch (Exception e)
            {
                ScLog.Once("voice-busy", e);
            }
            return false;
        }

        // ------------------------------------------------------------------ SC's own source (no Voice Control player) ----

        /// <summary>
        /// SC's own AudioSource on a child of the NPC (Voice Control's lip sync and relay take the root's first one). Round vo12:
        /// SC's 3D voice on every play (Apply3D: the distances are settings, a taunt carries to TauntMaxDistance), the child
        /// moved to the mouth (the eye height, standing or crouched) each time.
        /// </summary>
        private static AudioSource OwnSource(EntityAlive npc, Reach reach)
        {
            Transform t = npc.transform.Find(OwnChild);
            GameObject go;
            if (t != null) go = t.gameObject;
            else
            {
                go = new GameObject(OwnChild);
                go.transform.SetParent(npc.transform, false);
            }
            // round vo12: at the mouth in world meters (a scaled body's root would scale a local offset)
            go.transform.position = npc.transform.position + new Vector3(0f, MouthHeight(npc), 0f);
            AudioSource src = go.GetComponent<AudioSource>();
            if (src == null)
            {
                src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.bypassEffects = true;
                src.bypassListenerEffects = true;
                src.bypassReverbZones = true;
            }
            if (!ownSources.Contains(src))      // round vo13: a pause finds it (OwnPlaying)
            {
                // round VO13 review: the ones gone with their NPC (Unity null) pruned here too, not only on a pause
                for (int i = ownSources.Count - 1; i >= 0; i--) if (ownSources[i] == null) ownSources.RemoveAt(i);
                ownSources.Add(src);
            }
            src.volume = OwnVolume;
            Apply3D(src, reach, true);   // round vo12
            if (!ownSourceLogged)
            {
                ownSourceLogged = true;
                ScLog.Out("voice (round vo12): SC's own source plays from the speaker's mouth: " + Settings(src, npc.transform));
            }
            return src;
        }

        /// <summary>Round vo12: about where the mouth is above the feet - the game's eye height (lower crouched), a little under it.</summary>
        private static float MouthHeight(EntityAlive npc)
        {
            float h = 1.6f;
            try { h = npc.GetEyeHeight() - 0.08f; }
            catch (Exception e) { ScLog.Once("voice-mouth", e); }
            return Mathf.Clamp(h, 0.1f, 2.6f);
        }

        private static void PlayOwn(EntityAlive npc, string tag, AudioClip clip)
        {
            if (npc == null || npc.IsDead()) return;   // Unity null: gone while the clip loaded
            AudioSource src = OwnSource(npc, Reach.Talk);
            src.clip = clip;
            src.Play();
            playingOwn = src;
            Started(npc.entityId, tag, clip);
        }

        // ------------------------------------------------------------------ round vo12: a voice comes from where the speaker is ----
        //
        // The user (2026-11-29): "distance/direction doesn't effect survivor dialogue. This has made it difficult to pinpoint where
        // raiders are." Every NPC line SC plays - a talk's line, a greeting, chatter, small talk, a refusal, a horde warning or an
        // enclave's line in person, 0-XNPCCore's and Voice Control's lines in SC's voices, a raider's taunt - goes through Play or
        // PlayBark, so through one of two sources, and both get SC's 3D voice (Apply3D):
        //  - full volume within VoiceMinDistance (3 m), then 1/distance (Unity's own logarithmic law) faded to silence over the
        //    last quarter of the range: silent from VoiceMaxDistance (40 m), a raider's taunt from TauntMaxMeters (vo12: 80 m;
        //    round vo13: the voice's own 40 m by default, so a raider carries as a survivor does). A custom
        //    curve, because Unity's Logarithmic mode never goes silent - past maxDistance it holds the level it had there, so the
        //    old 40 m was no edge at all, only where a far voice stopped getting quieter;
        //  - a point at the mouth (spread 0), priority 48 (kept over ambience and footsteps in a fight), no doppler on SC's own;
        //  - with VoiceGameMixer, the game's voice mixer group (vanilla AudioSource_VO's, the traders' voices): the underwater,
        //    stunned and deafened snapshots muffle SC's voices too. The game's Overall volume is AudioListener.volume and reached
        //    every source already (the game has no separate dialog slider); SC's own source had no group, so no snapshot reached it.
        // SC's own source (a child of the NPC) gets it on every play. Voice Control's player (lip sync) plays SC's clip from its own
        // AudioSource, whose settings are Voice Control's (they may be 2D: the log says, below): while SC's clip plays there the
        // source gets the same 3D voice (HoldVcSource), and Voice Control's own settings come back the moment SC's clip leaves it -
        // it ended, SC stopped it, or Voice Control's own speech replaced it - so Voice Control's own speech sounds as it always
        // did. The clip is still the one its player plays, so its lip sync (it reads the clip's samples) is unchanged. The first
        // time each world SC plays through it, the log prints what that source was set to ("Voice Control's player plays SC's
        // lines from an AudioSource set to ..."). SC reads and sets Unity properties of that AudioSource and nothing else of
        // Voice Control's. The radio (ScRadioTalk) keeps its own 2D source on purpose.

        /// <summary>Round vo12: one cached custom rolloff curve per range (by Reach: talk, a taunt, a shout).</summary>
        private sealed class RolloffCurve
        {
            public float Min = -1f, Max = -1f;
            public AnimationCurve Curve;
        }

        private static readonly RolloffCurve[] rolloffs = { new RolloffCurve(), new RolloffCurve(), new RolloffCurve() };      // by Reach

        /// <summary>
        /// How far a line carries. Talk: VoiceMinDistance and VoiceMaxDistance. Taunt, a raider's: its own settings (0: the voice's). Round
        /// EV1, Shout: ShoutTimes the talk's - somebody who calls out from the road at 40 m was silent there.
        /// </summary>
        internal enum Reach : byte { Talk, Taunt, Shout }
        private const float ShoutTimes = 2f;

        /// <summary>
        /// Round vo12: the meters a line carries - full volume within min, silent from max. A raider's taunt uses TauntMinMeters
        /// and TauntMaxMeters. Round vo13: those are the voice's own by default (TauntMinDistance and TauntMaxDistance 0) - the
        /// user (2026-12-03): "Raiders still sound like they're right next to me with no way to know which direction they're
        /// talking (raiders' voice should carry the same as a normal survivor)". vo12's 10 m / 80 m kept a taunt at full volume
        /// out to 10 m and at half at 20 m (a survivor: 15% at 20 m), so a raider 20 m off sounded beside you.
        /// </summary>
        internal static void Range3D(Reach reach, out float min, out float max)
        {
            bool taunt = reach == Reach.Taunt;
            float times = reach == Reach.Shout ? ShoutTimes : 1f;
            max = taunt ? ScConfig.TauntMaxMeters : ScConfig.VoiceMaxDistance * times;
            min = Mathf.Clamp(taunt ? ScConfig.TauntMinMeters : ScConfig.VoiceMinDistance * times, 0.5f, max * 0.5f);
        }

        /// <summary>
        /// Round vo12 (review): this machine's player is within the line's audible range of the speaker (3D), so its caption may
        /// show - a caption never shows for a line that cannot be heard here. True with no local player (nothing to measure).
        /// </summary>
        internal static bool InEarshot(EntityAlive npc, Reach reach = Reach.Talk)
        {
            EntityPlayerLocal p = ScCommunity.LocalPlayer;
            if (p == null || npc == null) return true;
            float min, max;
            Range3D(reach, out min, out max);
            return (p.position - npc.position).sqrMagnitude <= max * max;
        }

        /// <summary>
        /// Round vo12: SC's voice at d meters, as a share of full volume: 1 within min, min/d beyond (Unity's logarithmic law),
        /// that faded linearly to 0 over the last quarter of the range; 0 from max on.
        /// </summary>
        internal static float VoiceGain(float d, float min, float max)
        {
            if (max <= 0f || d >= max) return 0f;
            float g = d <= min ? 1f : min / d;
            float fadeFrom = max * 0.75f;
            if (d > fadeFrom) g *= (max - d) / (max - fadeFrom);
            return g;
        }

        /// <summary>
        /// Round vo12: VoiceGain as a Unity custom rolloff curve (its time is the distance over maxDistance, 0 to 1): straight
        /// pieces between distances spaced evenly on a log scale from min to the fade, then the fade, each piece's tangents its own
        /// slope, so the curve is exactly those pieces. Built again only when the range changes.
        /// </summary>
        private static AnimationCurve Rolloff(float min, float max, Reach reach)
        {
            RolloffCurve c = rolloffs[(int)reach];
            if (c.Curve != null && c.Min == min && c.Max == max) return c.Curve;
            const int steps = 14;
            float fadeFrom = max * 0.75f;
            var ds = new List<float> { 0f, min };
            float ratio = Mathf.Pow(fadeFrom / min, 1f / steps);
            for (int i = 1; i < steps; i++) ds.Add(min * Mathf.Pow(ratio, i));
            ds.Add(fadeFrom);
            ds.Add(max * 0.875f);
            ds.Add(max);
            int n = ds.Count;
            var t = new float[n];
            var v = new float[n];
            for (int i = 0; i < n; i++)
            {
                t[i] = ds[i] / max;
                v[i] = VoiceGain(ds[i], min, max);
            }
            var keys = new Keyframe[n];
            for (int i = 0; i < n; i++)
            {
                float inT = i > 0 ? (v[i] - v[i - 1]) / (t[i] - t[i - 1]) : 0f;
                float outT = i < n - 1 ? (v[i + 1] - v[i]) / (t[i + 1] - t[i]) : 0f;
                keys[i] = new Keyframe(t[i], v[i], inT, outT);
            }
            c.Curve = new AnimationCurve(keys);
            c.Min = min;
            c.Max = max;
            return c.Curve;
        }

        /// <summary>Round vo12: vanilla's voice-over AudioSource prefab (the traders' and announcers' lines): its mixer group is the game's voice group.</summary>
        private const string VanillaVoPrefab = "@:Sounds/Prefabs/AudioSource_VO.prefab";
        private static bool voGroupLooked;
        private static AudioMixerGroup voGroup;
        private static string voGroupNote = "not looked up yet";

        /// <summary>
        /// Round vo12: the game's voice mixer group - vanilla AudioSource_VO's outputAudioMixerGroup, read once from the prefab asset
        /// (DataLoader, as Audio.Manager loads it; nothing is instantiated) - or null: VoiceGameMixer off, a dedicated server, or the
        /// prefab or its group not found (logged once).
        /// </summary>
        private static AudioMixerGroup GameVoiceGroup()
        {
            if (!ScConfig.VoiceGameMixer || !PlaysHere) return null;
            if (voGroupLooked) return voGroup;
            voGroupLooked = true;
            try
            {
                GameObject go = DataLoader.LoadAsset<GameObject>(VanillaVoPrefab);
                AudioSource vo = go != null ? go.GetComponent<AudioSource>() : null;
                voGroup = vo != null ? vo.outputAudioMixerGroup : null;
                voGroupNote = vo == null ? "none (vanilla's AudioSource_VO was not found)"
                            : voGroup == null ? "none (vanilla's AudioSource_VO has no mixer group)"
                            : "'" + GroupName(voGroup) + "' (vanilla AudioSource_VO's)";
                ScLog.Out("voice (round vo12): SC's voices play through the game's mixer group " + voGroupNote
                          + (vo != null ? "; vanilla's AudioSource_VO itself: " + Settings(vo, null) : ""));
            }
            catch (Exception e)
            {
                voGroup = null;
                voGroupNote = "none (the lookup failed)";
                ScLog.Once("voice-mixer", e);
            }
            return voGroup;
        }

        private static string GroupName(AudioMixerGroup g)
        {
            if (g == null) return "none";
            return g.audioMixer != null ? g.audioMixer.name + "/" + g.name : g.name;
        }

        /// <summary>
        /// Round vo12: SC's 3D voice on a source - fully 3D, a point, VoiceGain's rolloff out to VoiceMaxDistance (a taunt:
        /// TauntMaxDistance; a shout: twice VoiceMaxDistance), priority 48, the game's voice mixer group (VoiceGameMixer). own: SC's own source - no doppler, and no
        /// mixer group when there is none to use; Voice Control's source keeps its doppler and, without a group to give, its own.
        /// </summary>
        private static void Apply3D(AudioSource src, Reach reach, bool own)
        {
            if (src == null) return;
            float min, max;
            Range3D(reach, out min, out max);
            src.spatialBlend = 1f;
            src.spread = 0f;
            src.rolloffMode = AudioRolloffMode.Custom;
            src.SetCustomCurve(AudioSourceCurveType.CustomRolloff, Rolloff(min, max, reach));
            if (src.minDistance > min) src.minDistance = min;   // never above the new max while the two change
            src.maxDistance = max;
            src.minDistance = min;                              // for the settings shown; a custom rolloff does not read it
            src.priority = VoicePriority;
            if (own) src.dopplerLevel = 0f;
            AudioMixerGroup g = GameVoiceGroup();
            if (g != null) src.outputAudioMixerGroup = g;
            else if (own) src.outputAudioMixerGroup = null;
        }

        /// <summary>Round vo12: a source's 3D settings, for the log and sc voice where; speaker: the NPC's root, to say where it sits.</summary>
        private static string Settings(AudioSource s, Transform speaker)
        {
            if (s == null) return "no source";
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append("spatialBlend ").Append(s.spatialBlend.ToString("0.##", ci))
              .Append(", rolloff ").Append(s.rolloffMode)
              .Append(", min ").Append(s.minDistance.ToString("0.#", ci)).Append(" m, max ").Append(s.maxDistance.ToString("0.#", ci)).Append(" m")
              .Append(", spread ").Append(s.spread.ToString("0", ci))
              .Append(", doppler ").Append(s.dopplerLevel.ToString("0.##", ci))
              .Append(", volume ").Append(s.volume.ToString("0.##", ci))
              .Append(", priority ").Append(s.priority)
              .Append(", mixer group ").Append(GroupName(s.outputAudioMixerGroup));
            try
            {
                sb.Append(", on '").Append(s.gameObject.name).Append('\'');
                if (speaker != null)
                {
                    if (s.transform == speaker) sb.Append(" (the NPC's root, at its feet)");
                    else sb.Append(" (").Append((s.transform.position.y - speaker.position.y).ToString("0.0#", ci)).Append(" m above its feet)");
                }
            }
            catch (Exception) { }   // a prefab asset's source (the mixer note): no place to say
            return sb.ToString();
        }

        /// <summary>Round vo12: Voice Control's AudioSource while SC's clip plays on it - and its own settings, given back after.</summary>
        private sealed class VcHold
        {
            public AudioSource Src;
            public AudioClip Clip;          // SC's clip on it (ByTime: not known yet)
            public bool ByTime;             // its loader loads the file itself: waiting for SC's clip to land, until Until
            public AudioClip Seen;          // ByTime: the clip on the source when the hold began
            public float ExpectLength;      // ByTime: SC's clip's length - a clip that lands with it is SC's line
            public float Until;             // Time.unscaledTime: the clip's end and a little more (ByTime: the wait for it)
            public Reach Reach;
            public bool Done;
            public int Fought;              // frames Voice Control set its source back while SC's clip played
            // Voice Control's own settings
            public AnimationCurve Blend, Spread, Rolloff;
            public float BlendValue, SpreadValue, Min, Max;
            public AudioRolloffMode Mode;
            public int Priority;
            public AudioMixerGroup Group;
            // review fix 2: what SC's 3D voice left on the source (read back after Apply3D); only a field still like this is given back
            public bool Applied;
            public AnimationCurve AppliedRolloff;
            public float AppliedMin, AppliedMax;
            public int AppliedPriority;
            public AudioMixerGroup AppliedGroup;
        }

        /// <summary>Round vo12: Voice Control's sources SC holds now, by instance id.</summary>
        private static readonly Dictionary<int, VcHold> vcHolds = new Dictionary<int, VcHold>();
        private static int vcHeldLines, vcGivenBack, vcFought, vcNotStarted, vcLeftAsSet;
        /// <summary>Round vo12: the settings of SC's own source and of Voice Control's were logged this world (Reset clears them).</summary>
        private static bool ownSourceLogged, vcSourceLogged;

        /// <summary>
        /// Round vo12: SC's clip now plays on Voice Control's AudioSource: its own settings are kept (once, while it is not held
        /// already) and it gets SC's 3D voice; a watcher gives them back when the clip leaves it (WatchVcSource). byTime: the clip
        /// on the source is not known yet (Voice Control's loader loads the file itself, or the line was queued): nothing is
        /// changed until a clip other than seen (the one on the source before the call), of SC's clip's length, lands on the source
        /// within its length and wait seconds (review nit: never whatever else plays meanwhile). The first hold each world logs
        /// Voice Control's own settings.
        /// </summary>
        private static void HoldVcSource(AudioSource src, AudioClip clip, bool byTime, float length, Reach reach, Transform speaker, AudioClip seen = null, float wait = 1.5f)
        {
            try
            {
                if (src == null || clip == null) return;
                GameManager gm = GameManager.Instance;
                if (gm == null) return;                       // nothing could give the settings back: leave them be
                int key = src.GetInstanceID();
                VcHold h;
                if (!vcHolds.TryGetValue(key, out h) || h.Done)
                {
                    if (!vcSourceLogged)
                    {
                        // the user's log settles what Voice Control's source is (2D, its range, its group) - once each world
                        vcSourceLogged = true;
                        ScLog.Out("voice (round vo12): Voice Control's player plays SC's lines from an AudioSource set to " + Settings(src, speaker)
                                  + " - SC makes it its 3D voice while its line plays and gives these settings back after");
                    }
                    h = new VcHold
                    {
                        Src = src,
                        Blend = src.GetCustomCurve(AudioSourceCurveType.SpatialBlend),
                        BlendValue = src.spatialBlend,
                        Spread = src.GetCustomCurve(AudioSourceCurveType.Spread),
                        SpreadValue = src.spread,
                        Rolloff = src.GetCustomCurve(AudioSourceCurveType.CustomRolloff),
                        Mode = src.rolloffMode,
                        Min = src.minDistance,
                        Max = src.maxDistance,
                        Priority = src.priority,
                        Group = src.outputAudioMixerGroup
                    };
                    vcHolds[key] = h;
                    gm.StartCoroutine(WatchVcSource(h, key));
                }
                h.Reach = reach;
                h.ByTime = byTime;
                if (byTime)
                {
                    h.Clip = null;
                    h.Seen = seen;                    // re-check fix 1: the clip on the source before the call (the caller's)
                    h.ExpectLength = length;
                    h.Until = Time.unscaledTime + length + wait;
                }
                else
                {
                    h.Clip = clip;
                    h.Until = Time.unscaledTime + length + 0.25f;
                    ApplyHeld(h);
                }
                vcHeldLines++;
            }
            catch (Exception e)
            {
                ScLog.Once("voice-vc-hold", e);
            }
        }

        /// <summary>
        /// Round nc4: Voice Control cut SC's clip on its player (3.4.07's onDropped): that clip's hold on the source ends now
        /// instead of at the clip's length - the watcher gives Voice Control its own settings back on its next frame unless the
        /// clip still plays there. A ByTime hold (the clip not known yet) is left to its own wait.
        /// </summary>
        private static void EndHeldSource(Component player, AudioClip clip)
        {
            if (player == null || clip == null || fSource == null) return;
            AudioSource src = fSource.GetValue(player) as AudioSource;
            if (src == null) return;
            VcHold h;
            if (vcHolds.TryGetValue(src.GetInstanceID(), out h) && !h.Done && !h.ByTime && (object)h.Clip == (object)clip) h.Until = 0f;
        }

        /// <summary>Round vo12: SC's 3D voice on a held source, and what it left there noted (review fix 2: GiveBack's test).</summary>
        private static void ApplyHeld(VcHold h)
        {
            AudioSource s = h.Src;
            if (s == null) return;
            Apply3D(s, h.Reach, false);
            h.Applied = true;
            h.AppliedRolloff = s.GetCustomCurve(AudioSourceCurveType.CustomRolloff);
            h.AppliedMin = s.minDistance;
            h.AppliedMax = s.maxDistance;
            h.AppliedPriority = s.priority;
            h.AppliedGroup = s.outputAudioMixerGroup;
        }

        /// <summary>
        /// Round vo12: once a frame while SC's clip is on Voice Control's source - the same clip, playing (or not yet past its
        /// end: a paused game) - it stays SC's 3D voice (set again should Voice Control set it back meanwhile); then Voice
        /// Control's own settings come back. ByTime: the first other clip on the source is SC's line when its length is SC's
        /// clip's (then held as above), else the source is Voice Control's again at once; none by Until ends the wait.
        /// </summary>
        private static IEnumerator WatchVcSource(VcHold h, int key)
        {
            while (!h.Done)
            {
                yield return null;
                if (h.Done) yield break;
                bool ours = false;
                try
                {
                    AudioSource s = h.Src;
                    if (s != null)                            // Unity null: the NPC is gone, nothing to give back
                    {
                        float now = Time.unscaledTime;
                        if (h.ByTime)
                        {
                            AudioClip c = s.clip;
                            if ((object)c == (object)h.Seen) ours = now < h.Until;
                            else if (c != null && Mathf.Abs(c.length - h.ExpectLength) < 0.05f)
                            {
                                // SC's line landed (Voice Control's loader finished): held by the clip from here
                                h.ByTime = false;
                                h.Clip = c;
                                h.Until = now + c.length + 0.25f;
                                ApplyHeld(h);
                                ours = true;
                            }
                            else ours = false;                // another clip took the source: Voice Control's, not SC's line
                        }
                        else
                        {
                            ours = (object)s.clip == (object)h.Clip && (s.isPlaying || now < h.Until);
                            float min, max;
                            Range3D(h.Reach, out min, out max);
                            if (ours && (s.spatialBlend < 0.999f || s.rolloffMode != AudioRolloffMode.Custom || Mathf.Abs(s.maxDistance - max) > 0.01f))
                            {
                                ApplyHeld(h);
                                vcFought++;
                                if (h.Fought++ == 0)
                                    ScLog.OnceOut("voice-vc-fight", "voice (round vo12): Voice Control set its AudioSource back while SC's line played on it - SC sets its 3D voice again each frame it does");
                            }
                        }
                    }
                }
                catch (Exception e)
                {
                    ScLog.Once("voice-vc-watch", e);
                    ours = false;
                }
                if (!ours)
                {
                    GiveBack(h, key);
                    yield break;
                }
            }
        }

        /// <summary>Round vo12 (review fix 2): two curves with the same keys (time and value).</summary>
        private static bool SameCurve(AnimationCurve a, AnimationCurve b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (a.length != b.length) return false;
            for (int i = 0; i < a.length; i++)
            {
                Keyframe x = a[i], y = b[i];
                if (Mathf.Abs(x.time - y.time) > 1e-4f || Mathf.Abs(x.value - y.value) > 1e-4f) return false;
            }
            return true;
        }

        /// <summary>
        /// Round vo12: Voice Control's own settings back on its source, and the hold ends. Review fix 2: only the fields that are
        /// still what SC's 3D voice set - one Voice Control changed since (its own speech took the source and set it up) stays as
        /// Voice Control set it (counted, and logged once).
        /// </summary>
        private static void GiveBack(VcHold h, int key)
        {
            if (h == null || h.Done) return;
            h.Done = true;
            VcHold cur;
            if (vcHolds.TryGetValue(key, out cur) && ReferenceEquals(cur, h)) vcHolds.Remove(key);
            AudioSource s = h.Src;
            if (s == null || !h.Applied) return;              // Unity null: gone with its NPC; or nothing was changed (ByTime)
            try
            {
                int left = 0;
                if (s.rolloffMode == AudioRolloffMode.Custom && SameCurve(s.GetCustomCurve(AudioSourceCurveType.CustomRolloff), h.AppliedRolloff))
                {
                    if (h.Mode == AudioRolloffMode.Custom && h.Rolloff != null && h.Rolloff.length > 0) s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, h.Rolloff);
                    s.rolloffMode = h.Mode;
                }
                else left++;
                bool minOurs = Mathf.Abs(s.minDistance - h.AppliedMin) < 1e-3f, maxOurs = Mathf.Abs(s.maxDistance - h.AppliedMax) < 1e-3f;
                if (minOurs && s.minDistance > h.Min) s.minDistance = h.Min;
                if (maxOurs) s.maxDistance = h.Max;
                else left++;
                if (minOurs) s.minDistance = h.Min;
                else left++;
                AnimationCurve blendNow = s.GetCustomCurve(AudioSourceCurveType.SpatialBlend);
                if ((blendNow == null || blendNow.length <= 1) && Mathf.Abs(s.spatialBlend - 1f) < 1e-3f)
                {
                    if (h.Blend != null && h.Blend.length > 1) s.SetCustomCurve(AudioSourceCurveType.SpatialBlend, h.Blend);
                    else s.spatialBlend = h.BlendValue;
                }
                else left++;
                AnimationCurve spreadNow = s.GetCustomCurve(AudioSourceCurveType.Spread);
                if ((spreadNow == null || spreadNow.length <= 1) && Mathf.Abs(s.spread) < 1e-3f)
                {
                    if (h.Spread != null && h.Spread.length > 1) s.SetCustomCurve(AudioSourceCurveType.Spread, h.Spread);
                    else s.spread = h.SpreadValue;
                }
                else left++;
                if (s.priority == h.AppliedPriority) s.priority = h.Priority;
                else left++;
                if (s.outputAudioMixerGroup == h.AppliedGroup) s.outputAudioMixerGroup = h.Group;
                else left++;
                vcGivenBack++;
                if (left > 0)
                {
                    vcLeftAsSet++;
                    ScLog.OnceOut("voice-vc-left", "voice (round vo12): Voice Control set " + left + " of its AudioSource's settings itself while SC's line was on it - those stay as Voice Control set them");
                }
            }
            catch (Exception e)
            {
                ScLog.Once("voice-vc-giveback", e);
            }
        }

        /// <summary>Round vo12: SC stopped its clip on this Voice Control source - its own settings back at once.</summary>
        private static void ReleaseVcSource(AudioSource src)
        {
            if (src == null) return;
            VcHold h;
            int key = src.GetInstanceID();
            if (vcHolds.TryGetValue(key, out h)) GiveBack(h, key);
        }

        /// <summary>Round vo12: every hold ends (a new world).</summary>
        private static void ReleaseAllVcSources()
        {
            if (vcHolds.Count == 0) return;
            var all = new List<KeyValuePair<int, VcHold>>(vcHolds);
            foreach (KeyValuePair<int, VcHold> kv in all) GiveBack(kv.Value, kv.Key);
            vcHolds.Clear();
        }

        /// <summary>Round vo12, sc voice and sc voice where: the 3D voice's ranges, the mixer group and the holds on Voice Control's sources.</summary>
        public static string Status3D()
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            float min, max, tmin, tmax, smin, smax;
            Range3D(Reach.Talk, out min, out max);
            Range3D(Reach.Taunt, out tmin, out tmax);
            Range3D(Reach.Shout, out smin, out smax);
            return "3D voice (round vo12): full volume within " + min.ToString("0.#", ci) + " m, silent from " + max.ToString("0.#", ci) + " m (raider taunts: within "
                   + tmin.ToString("0.#", ci) + " m, silent from " + tmax.ToString("0.#", ci) + " m; a shout: within " + smin.ToString("0.#", ci) + " m, silent from " + smax.ToString("0.#", ci) + " m); mixer group "
                   + (!ScConfig.VoiceGameMixer ? "off (VoiceGameMixer false)" : voGroupLooked ? voGroupNote : "looked up at the first line")
                   + "; Voice Control's source made 3D for " + vcHeldLines + " line(s) this session, its settings given back " + vcGivenBack + " time(s), "
                   + vcHolds.Count + " held now" + (vcFought > 0 ? ", set back by Voice Control mid-line " + vcFought + " time(s)" : "")
                   + (vcLeftAsSet > 0 ? ", " + vcLeftAsSet + " time(s) some left as Voice Control set them" : "")
                   + (vcNotStarted > 0 ? ", " + vcNotStarted + " line(s) its player did not start at once (made 3D only if it starts within 15 s)" : "");
        }

        private static readonly System.Random whereRnd = new System.Random();

        /// <summary>
        /// Round vo12, sc voice where [id|name]: this NPC says a line now - a raider a taunt, a survivor a greeting (else any line
        /// of theirs) - through the path SC uses for them (Voice Control's player with lip sync for a survivor it has set up and
        /// that is not speaking, else SC's own source), with no pacing or repeat rule. Says where they are from the listener and
        /// how far the line carries; the source's settings go to the log as the clip starts.
        /// </summary>
        public static string Where(EntityAlive npc, EntityPlayer listener)
        {
            if (npc == null) return "no NPC";
            if (!PlaysHere) return "this machine plays no sound (a dedicated server): type scl voice where in your own game";
            string who = ScCommunity.DisplayName(npc) + " (" + npc.entityId + ")";
            if (npc.IsDead()) return who + " is dead - nothing is said (sc voice where needs a living NPC)";   // review nit: PlayBark plays nothing on the dead
            bool raider = ScXnpc.IsRaider(npc);
            List<Voice> chain = Chain(npc);
            if (chain == null) return who + " is not one of the community's survivors or SC's raiders - SC gives them no voice";
            string key, path;
            Voice v = WhereLine(chain, raider ? "taunt." : "greet.", out key, out path);
            if (v == null) return who + " has no recorded line in any of their voices" + (chain.Count > 0 ? " (" + Names(chain, 4) + ")" : " (no voice of their sex)");
            bool lip = !raider && !VcBusy(npc);
            bool onVc = lip && VcPlayer(npc) != null;
            float min, max;
            Reach reach = raider ? Reach.Taunt : Reach.Talk;
            Range3D(reach, out min, out max);
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            float dist = listener != null ? Vector3.Distance(listener.position, npc.position) : -1f;
            int id = npc.entityId;
            string said = key;
            PlayBark(npc, path, lip, false, clip =>
            {
                try
                {
                    Component player = onVc ? VcPlayer(npc) : null;
                    bool vcNow = player != null && barkOnVc.ContainsKey(id);
                    AudioSource src = null;
                    if (vcNow) src = fSource != null ? fSource.GetValue(player) as AudioSource : null;
                    else
                    {
                        Transform t = npc.transform.Find(OwnChild);
                        src = t != null ? t.GetComponent<AudioSource>() : null;
                    }
                    float d = listener != null ? Vector3.Distance(listener.position, npc.position) : -1f;
                    ScLog.Out("voice where: " + who + " says " + said + " through " + (vcNow ? "Voice Control's player (lip sync)" : "SC's own source") + ": "
                              + Settings(src, npc.transform)
                              + (d >= 0f ? "; you are " + d.ToString("0.0", ci) + " m away: about " + Mathf.RoundToInt(100f * VoiceGain(d, min, max)) + "% of its full volume" : ""));
                }
                catch (Exception e)
                {
                    ScLog.Once("voice-where", e);
                }
            }, null, reach);
            return who + ", " + (raider ? "a raider" : "a survivor") + ", " + Bearing(listener, npc) + ": says " + key + " in " + v.Name + " through "
                   + (onVc ? "Voice Control's player (lip sync; its source is SC's 3D voice while the line plays)" : "SC's own source at the mouth")
                   + "; full volume within " + min.ToString("0.#", ci) + " m, silent from " + max.ToString("0.#", ci) + " m (" + (raider ? (ScConfig.TauntsAsVoice ? "a taunt carries as the voice: VoiceMaxDistance" : "TauntMaxDistance") : "VoiceMaxDistance") + ")"
                   + (dist >= 0f ? ", about " + Mathf.RoundToInt(100f * VoiceGain(dist, min, max)) + "% of full volume where you stand" : "")
                   + ". The source's settings follow in the log as the line starts.";
        }

        /// <summary>Round vo12: a line for sc voice where - one of the keys with this prefix in the first voice of the chain that has any, else any line of the first recorded voice.</summary>
        private static Voice WhereLine(List<Voice> chain, string prefix, out string key, out string path)
        {
            key = null;
            path = null;
            if (chain == null) return null;
            var keys = new List<string>();
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (Voice v in chain)
                {
                    if (!v.Recorded) continue;
                    keys.Clear();
                    foreach (string k in v.Lines.Keys) if (pass == 1 || k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) keys.Add(k);
                    if (keys.Count == 0) continue;
                    key = keys[whereRnd.Next(keys.Count)];
                    path = v.Lines[key];
                    return v;
                }
            }
            return null;
        }

        /// <summary>Round vo12: where an entity is from a player - "23.4 m north-east, to your left, 4 m above".</summary>
        private static string Bearing(EntityPlayer from, Entity to)
        {
            if (from == null || to == null) return "position unknown";
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            Vector3 d = to.position - from.position;
            float bearing = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;          // 0 north (+z), 90 east (+x)
            if (bearing < 0f) bearing += 360f;
            string[] compass = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };
            string dir = compass[Mathf.RoundToInt(bearing / 45f) % 8];
            float rel = Mathf.DeltaAngle(from.rotation.y, bearing);          // 0 ahead, + to the right
            string side = Mathf.Abs(rel) <= 30f ? "ahead of you" : Mathf.Abs(rel) >= 150f ? "behind you" : rel > 0f ? "to your right" : "to your left";
            string height = Mathf.Abs(d.y) < 2f ? "" : ", " + Mathf.Abs(d.y).ToString("0", ci) + " m " + (d.y > 0f ? "above" : "below");
            return d.magnitude.ToString("0.0", ci) + " m " + dir + ", " + side + height;
        }

        // ------------------------------------------------------------------ round vo13: the paused game ----
        //
        // The user (2026-12-03): "Even when the game is paused I hear dialogue sometimes." Single player's pause menu (vanilla
        // GameManager.updatePauseState) sets Time.timeScale to 0 and pauses the AudioSources Audio.Manager played
        // (PauseGameplayAudio; UnPauseGameplayAudio resumes them after). SC's own sources are not on that list, and SC's voice
        // ticks run on Time.unscaledTime (ModEvents.GameUpdate fires every frame while paused), so a line already playing went on
        // and new ones started. ScVoicePause watches the game's pause each frame, and here:
        //  - no SC line starts while paused: Play and PlayBark refuse it (their callers hear a dropped line), and a clip that
        //    finishes loading during the pause is not started (PausedNow);
        //  - SC's own sources (each speaker's ScVoice child; ScRadioTalk's radio) pause with the game and go on after it, as
        //    vanilla's do (OwnPlaying lists them for ScVoicePause);
        //  - an SC line on Voice Control's player is stopped through Voice Control's public Stop() when SC's clip is what its
        //    source plays (StopVcLinesForPause) - SC never pauses Voice Control's AudioSource, whose playback state is Voice
        //    Control's own business; Voice Control's own lines are refused at the voice gate while paused (Swallow);
        //  - the timers SC keeps on Time.unscaledTime (a bark's busy mark, the talk line's end, the voice gate's hold, a
        //    taken-over callback's end) move on by the time the game was paused (ShiftForPause).

        /// <summary>Round vo13: every own source SC made (each speaker's ScVoice child): a pause finds the ones playing.</summary>
        private static readonly List<AudioSource> ownSources = new List<AudioSource>();
        /// <summary>Round vo13: the talk line's gate hold left as the game paused (ms; 0 none), given back on resume.</summary>
        private static int talkMsAtPause;
        /// <summary>Round vo13: the game is paused now - a line is not started (counted).</summary>
        private static bool PausedNow(string what)
        {
            if (!ScVoicePause.Now) return false;
            ScVoicePause.NoteRefused(what);
            return true;
        }

        /// <summary>Round vo13: SC's own sources playing now (each speaker's ScVoice child), into the list.</summary>
        internal static void OwnPlaying(List<AudioSource> into)
        {
            for (int i = ownSources.Count - 1; i >= 0; i--)
            {
                AudioSource s = ownSources[i];
                if (s == null) { ownSources.RemoveAt(i); continue; }      // Unity null: gone with its NPC
                if (s.isPlaying) into.Add(s);
            }
        }

        /// <summary>
        /// Round vo13: the game paused - each SC line on Voice Control's player (the talk line, a bark) stops through Voice
        /// Control's public Stop() while SC's clip is what its source plays; Voice Control's own speech is never stopped. Its
        /// settings come back at once (ReleaseVcSource). How many stopped.
        /// </summary>
        internal static int StopVcLinesForPause()
        {
            talkMsAtPause = playingEntity >= 0 ? Math.Max(0, ClipMsLeft()) : 0;
            if (!vcBound || tPlayer == null || mStop == null) return 0;
            int n = 0;
            try
            {
                if (playingPlayer != null && playingClip != null && StopIfOurs(playingPlayer, playingClip, playingUntil))
                {
                    n++;
                    playingEntity = -1;           // the talk line is gone: the voice gate's hold ends with it
                    talkMsAtPause = 0;
                }
                World w = ScCommunity.World;
                if (barkOnVc.Count > 0 && w != null)
                {
                    var ids = new List<int>(barkOnVc.Keys);
                    foreach (int id in ids)
                    {
                        AudioClip mine;
                        if (!barkOnVc.TryGetValue(id, out mine) || mine == null) continue;
                        EntityAlive npc = w.GetEntity(id) as EntityAlive;
                        Component player = npc != null ? VcPlayer(npc) : null;
                        float until;
                        barkUntil.TryGetValue(id, out until);
                        if (player == null || !StopIfOurs(player, mine, until)) continue;
                        n++;
                        barkOnVc.Remove(id);
                        barkUntil.Remove(id);
                    }
                }
            }
            catch (Exception e)
            {
                ScLog.Once("voice-pause-vc", e);
            }
            return n;
        }

        /// <summary>Round vo13: Voice Control's player plays this SC clip now (its end, unreadable): stopped (true).</summary>
        private static bool StopIfOurs(Component player, AudioClip clip, float until)
        {
            AudioSource src = fSource != null ? fSource.GetValue(player) as AudioSource : null;
            bool ours = src != null ? src.isPlaying && (object)src.clip == (object)clip : Time.unscaledTime < until;
            if (!ours) return false;
            mStop.Invoke(player, null);
            if (src != null) ReleaseVcSource(src);
            return true;
        }

        /// <summary>
        /// Round vo13: the game resumed after seconds paused (from pausedAt, Time.unscaledTime): SC's real-time marks that were
        /// still ahead then move on by that time - a bark's busy mark, the talk line's end and its voice gate hold (what was left
        /// of it), a taken-over callback's end.
        /// </summary>
        internal static void ShiftForPause(float pausedAt, float seconds)
        {
            if (seconds <= 0f) return;
            try
            {
                if (barkUntil.Count > 0)
                {
                    var ids = new List<int>(barkUntil.Keys);
                    foreach (int id in ids) if (barkUntil[id] > pausedAt) barkUntil[id] += seconds;
                }
                if (playingUntil > pausedAt) playingUntil += seconds;
                if (talkMsAtPause > 0 && playingEntity >= 0) playingUntilMs = unchecked(Environment.TickCount + talkMsAtPause);
                talkMsAtPause = 0;
                foreach (OnceCallback c in pendingDone.Values) if (c.EndsAt > pausedAt && c.EndsAt < float.MaxValue) c.EndsAt += seconds;
            }
            catch (Exception e)
            {
                ScLog.Once("voice-pause-shift", e);
            }
        }

        // ------------------------------------------------------------------ V2: barks ----

        /// <summary>V2: the talk is open on this NPC, or SC's talk line still plays on them: no bark on them.</summary>
        public static bool Holds(EntityAlive npc)
        {
            if ((object)npc == null) return false;
            int id = npc.entityId;
            return id == talkingTo || (id == playingEntity && ClipMsLeft() > 0);
        }

        /// <summary>V2: SC's talk window is open (on anyone).</summary>
        public static bool TalkOpen { get { return talkingTo >= 0; } }

        /// <summary>V2: a bark of SC's is still playing on this NPC, or Voice Control is saying something on them.</summary>
        public static bool Busy(EntityAlive npc)
        {
            if ((object)npc == null) return false;
            float until;
            if (barkUntil.TryGetValue(npc.entityId, out until) && Time.unscaledTime < until) return true;
            return VcBusy(VcPlayer(npc));
        }

        /// <summary>
        /// V2: Voice Control is saying something on this NPC. Round m1w (P6): its own speech only - a bark of SC's playing on
        /// its player (which sets the player's busy flag too) is not Voice Control's, so a second SC line on her no longer
        /// defers to Voice Control's text-to-speech, which cut SC's clip. Busy (greetings, chatter) still waits for both.
        /// </summary>
        public static bool VcBusy(EntityAlive npc)
        {
            if ((object)npc == null) return false;
            Component player = VcPlayer(npc);
            return VcBusy(player) && !ScClipOn(player, npc.entityId);
        }

        /// <summary>
        /// Round GS1 (ScGestures' talk window, the talker's machine): Voice Control says something of its own on her - VcBusy,
        /// except
        /// while SC's own talk line plays on her (its player's busy flag is SC's line then, the one the gesture goes with).
        /// </summary>
        internal static bool VcSpeaksOwn(EntityAlive npc)
        {
            if ((object)npc == null) return false;
            if (npc.entityId == playingEntity && ClipMsLeft() > 0) return false;
            return VcBusy(npc);
        }

        /// <summary>Round m1w (P6): what Voice Control's player plays is SC's own bark (and no sentence of its own is queued).</summary>
        private static bool ScClipOn(Component player, int entityId)
        {
            try
            {
                if (player == null) return false;
                if (fDraining != null && (bool)fDraining.GetValue(player)) return false;   // its own queue is still speaking
                AudioClip mine;
                if (!barkOnVc.TryGetValue(entityId, out mine) || mine == null) return false;
                AudioSource src = fSource != null ? fSource.GetValue(player) as AudioSource : null;
                if (src != null) return src.isPlaying && (object)src.clip == (object)mine;
                float until;
                return barkUntil.TryGetValue(entityId, out until) && Time.unscaledTime < until;   // its source unreadable: SC's clip's length
            }
            catch (Exception e)
            {
                ScLog.Once("voice-busy-own", e);
                return false;
            }
        }

        /// <summary>
        /// V2: plays a bark's clip on an NPC: through Voice Control's player on it when lipSync and it has one (a survivor
        /// near the player), else from SC's own source on a child (a raider, or no player). allowDead: a dying raider's
        /// last words. started gets the clip once it plays; onComplete runs when it ends, or at once when it cannot play.
        /// Round vo12: 3D at the speaker either way; a raider's taunt carries to TauntMaxDistance, a shout to twice VoiceMaxDistance, the
        /// rest to VoiceMaxDistance (reach).
        /// Round nc4: onDropped (Voice Control 3.4.07's, from a line SC says in its place) runs instead of onComplete when SC's
        /// clip is cut short - Voice Control reports the cut, another SC clip starts on them before its end, or it never plays;
        /// exactly one of the two runs (OnceCallback). sink: what the counters call it (sc voice gate), null for SC's own callbacks.
        /// </summary>
        internal static void PlayBark(EntityAlive npc, string path, bool lipSync, bool allowDead, Action<AudioClip> started, Action onComplete, Reach reach = Reach.Talk,
                                      Action onDropped = null, string sink = null)
        {
            if (npc == null || string.IsNullOrEmpty(path))
            {
                Action a = onDropped ?? onComplete;          // round nc4: nothing was said
                if (a != null) a();
                return;
            }
            if (PausedNow("a bark"))
            {
                // round vo13: no line starts while the game is paused - nothing was said
                Action a = onDropped ?? onComplete;
                if (a != null) a();
                return;
            }
            int id = npc.entityId;
            // M1 (V2 review): a taken-over Voice Control callback runs exactly once - Voice Control's own call at the clip's
            // end, SC's timer at its length + 0.25 s when that call never comes (the clip cut: Voice Control's coroutine is
            // stale then), or FinishPending when another SC clip starts on this NPC first; and at once when nothing plays.
            // Round nc4: a cut (Voice Control's onDropped, FinishPending before the clip's end) or no play runs its dropped branch
            OnceCallback done = onComplete != null || onDropped != null ? new OnceCallback(id, onComplete, onDropped, sink) : null;
            FinishPending(id);                               // the one waiting on an earlier clip: this bark replaces it
            // while it loads: a second bark on them waits. Round RV1 follow-up: for the clip's real length (read from its file)
            // and LoadGraceSeconds more, not a second - a slow load let another line (an allydown) start before this one ended;
            // the clip's real end replaces it below as it starts, and a load that fails clears it
            barkUntil[id] = Time.unscaledTime + Mathf.Max(1f, FileSeconds(path)) + LoadGraceSeconds;
            bool forVc = lipSync && VcPlayer(npc) != null;   // decompressed for Voice Control's lip sync, else compressed
            ScClipCache.Get(path, !forVc, clip =>
            {
                bool handed = false, played = false;
                try
                {
                    if (clip == null || npc == null || (!allowDead && npc.IsDead()) || npc.transform == null)
                    {
                        barkUntil.Remove(id);
                        return;
                    }
                    if (PausedNow("a bark"))
                    {
                        barkUntil.Remove(id);                // round vo13: loaded while the game is paused - not started (a drop)
                        return;
                    }
                    FinishPending(id);                       // an earlier bark's callback, before this clip cuts it
                    Component player = forVc ? VcPlayer(npc) : null;
                    if (done != null) done.EndsAt = Time.unscaledTime + clip.length;   // round nc4: a cut before this is a drop
                    AudioClip on = player != null ? PlayOnVc(player, path, clip, new VcLine { Npc = id, Done = done }, reach) : null;
                    // round m1w (P6): what SC put on Voice Control's player is SC's, not Voice Control's speech (VcBusy)
                    if (barkOnVc.Count > 256) barkOnVc.Clear();
                    if (on != null) barkOnVc[id] = on;
                    else barkOnVc.Remove(id);
                    if (on == null)
                    {
                        AudioSource src = OwnSource(npc, reach);   // round vo12: SC's 3D voice, a taunt's farther
                        src.clip = clip;
                        src.Play();
                    }
                    played = true;
                    if (done != null)
                    {
                        GameManager gm = GameManager.Instance;
                        if (gm != null)
                        {
                            gm.StartCoroutine(After(clip.length + (on != null ? 0.25f : 0f), done.Run));
                            if (done.Pending) pendingDone[id] = done;    // Voice Control may have called it already (a dead NPC)
                            handed = true;
                        }
                    }
                    ScClipCache.MarkPlaying(clip);
                    barkUntil[id] = Time.unscaledTime + clip.length;
                    started?.Invoke(clip);
                }
                catch (Exception e)
                {
                    ScLog.Once("voice-bark-play", e);
                    // RV1 review: the loading mark (the clip's length and LoadGraceSeconds) must not outlive a line that failed -
                    // not started: not speaking; started: speaking for the clip's length
                    if (!played) barkUntil.Remove(id);
                    else if (clip != null) barkUntil[id] = Time.unscaledTime + clip.length;
                }
                finally
                {
                    // round nc4: a clip that never played is a dropped line (onDropped, else onComplete as before)
                    if (!handed && done != null)
                    {
                        if (played) done.Run();
                        else done.Drop();
                    }
                }
            });
        }

        private static IEnumerator After(float seconds, Action then)
        {
            yield return new WaitForSeconds(seconds);
            try { then(); }
            catch (Exception e) { ScLog.Once("voice-bark-after", e); }
        }

        // ------------------------------------------------------------------ round MP4: SC's lines on every machine ----
        //
        // Every SC line used to play on the host's own machine only (D_npc 4.9): its own AudioSource or Voice Control's player
        // are local, and the triggers asked for the host's own player. Now the server decides that a line is said, which one
        // and in which voice, and NetPackageScVoice carries the clip's key and the voice folder's name to every matched player
        // in earshot (EarshotRange of the speaker), or to the one player it is for (a greeting, a talk's line, a radio line).
        // The client plays it here with that voice (OnNetLine) - so every machine hears the same voice, whatever its own chain
        // would pick - and shows the caption in its own language where the caption is a key. The host's own player is never
        // sent one: the host plays its lines exactly as before. A dedicated server plays nothing itself (PlaysHere): it sends,
        // and counts the speaker busy for about the line's length (NoteBusy), so the next bark on them waits as on the host.
        // Round RV1 follow-up: for the clip's real length, read from its file (ClipSecondsOr: every machine has the mod's files,
        // a dedicated server too); about the words' length only when the file cannot be read.

        /// <summary>
        /// Round MP4: a remote player within this many meters (3D) of the speaker hears SC's line - where its 3D voice fades out.
        /// Round vo12: VoiceMaxDistance (was a fixed 40 m, Voice Control's default), where SC's 3D voice really goes silent now.
        /// </summary>
        public static float EarshotRange { get { return ScConfig.VoiceMaxDistance; } }
        /// <summary>Round EV1: a shout reaches this far, here and over the network.</summary>
        public static float ShoutEarshotRange { get { return ScConfig.VoiceMaxDistance * ShoutTimes; } }
        /// <summary>
        /// Round vo12: a raider's taunt reaches this far on this machine and over the network. Round vo13: TauntMaxMeters - the
        /// voice's VoiceMaxDistance by default, so a client hears a raider exactly as far as a survivor.
        /// </summary>
        public static float TauntEarshotRange { get { return ScConfig.TauntMaxMeters; } }
        /// <summary>Round MP4: Voice Control's own voice relay reaches the players this close to the NPC (NetPackageVCVoiceRelay.RelayFanoutDistance).</summary>
        public const float VcRelayRange = 32f;

        private static int netSent, netHeard, netNoBody, netHeld, netNoClip;

        /// <summary>Round MP4: this machine plays SC's voices itself (not a dedicated server: no listener, no audio).</summary>
        internal static bool PlaysHere { get { return !GameManager.IsDedicatedServer; } }

        /// <summary>
        /// Round MP4, server: the line to one remote player who speaks SC's protocol. False for the host's own player (it plays
        /// its lines itself), a player without SC, nobody, or on a client.
        /// </summary>
        internal static bool SendTo(EntityPlayer p, NetPackageScVoice.Line line)
        {
            try
            {
                if (p == null || line == null || p is EntityPlayerLocal || !ScCommunity.IsHost || !ScNet.ClientMatches(p)) return false;
                NetPackageScVoice.Line l = line.Copy();
                bool ok = ScNet.ToPlayer(p, () => NetPackageManager.GetPackage<NetPackageScVoice>().Setup(l), null);
                if (ok)
                {
                    netSent++;
                    if (ScConfig.Verbose) ScLog.Verbose("voice: sent " + l + " to " + p.PlayerDisplayName);
                }
                return ok;
            }
            catch (Exception e)
            {
                ScLog.Once("voice-net-send", e);
                return false;
            }
        }

        /// <summary>Round MP4, server: the line to every remote player within range meters (3D) of at, dead or alive (a dying player hears the raider who killed them). Returns how many got it.</summary>
        internal static int SendNear(Vector3 at, NetPackageScVoice.Line line, float range)
        {
            if (line == null || !ScCommunity.IsHost) return 0;
            List<EntityPlayer> all = ScPlayers.All;
            float sq = range * range;
            line.Range = range;
            int n = 0;
            for (int i = 0; i < all.Count; i++)
            {
                EntityPlayer p = all[i];
                if (p == null || p is EntityPlayerLocal || (p.position - at).sqrMagnitude > sq) continue;
                if (SendTo(p, line)) n++;
            }
            return n;
        }

        /// <summary>Round MP4, server: the line to every remote player of the community (Stage 1: everyone online) - a radio line, whose hearing each client decides. Returns how many got it.</summary>
        internal static int SendCommunity(NetPackageScVoice.Line line)
        {
            return SendCommunity(ScPlayers.CurrentCommunity, line);    // round MP6 (part N): the community in scope
        }

        /// <summary>
        /// Round MP6 (part N), server: SendCommunity to the given community's remote players (ScPlayers.CurrentCommunity: the one in
        /// scope) - a runner's radio line to her own community, whoever's scope the caller runs in.
        /// </summary>
        internal static int SendCommunity(int community, NetPackageScVoice.Line line)
        {
            if (line == null || !ScCommunity.IsHost) return 0;
            EntityPlayer[] to = ScPlayers.Community(community).ToArray();     // copied: Community() reuses its list
            int n = 0;
            for (int i = 0; i < to.Length; i++) if (SendTo(to[i], line)) n++;
            return n;
        }

        /// <summary>
        /// Round MP4, server: a line said on other machines only - this NPC counts as speaking that long here too (Busy), as after
        /// a bark played here. Round RV1 follow-up: the callers pass the clip's real length (ClipSecondsOr).
        /// </summary>
        internal static void NoteBusy(EntityAlive npc, float seconds)
        {
            if ((object)npc == null) return;
            float until = Time.unscaledTime + Mathf.Max(0.5f, seconds);
            float cur;
            if (!barkUntil.TryGetValue(npc.entityId, out cur) || cur < until) barkUntil[npc.entityId] = until;
        }

        /// <summary>
        /// Round RV1 (ScTaunts' allydown): when SC's bark on this entity ends (Time.unscaledTime; 0 with none) - by its id alone,
        /// so it can be asked of a dead raider whose body may be gone. Round RV1 follow-up: while the clip loads, the clip's real
        /// length and LoadGraceSeconds ahead (PlayBark); where it is said on other machines only, its real length (NoteBusy).
        /// </summary>
        internal static float BarkEnd(int entityId)
        {
            float until;
            return barkUntil.TryGetValue(entityId, out until) ? until : 0f;
        }

        /// <summary>
        /// Round MP4: about how long these words take to say. Round RV1 follow-up: only where the clip's file cannot be read
        /// (ClipSecondsOr) - it was well short of a slow line (a dying raider's halting last words: about 2 s for clips of 3 to 4 s).
        /// </summary>
        internal static float WordsSeconds(string words)
        {
            return Mathf.Clamp(1f + 0.07f * (words ?? "").Length, 1.5f, 10f);
        }

        /// <summary>
        /// Round RV1 follow-up: how long the clip at path lasts - its real length read from the file (FileSeconds), else
        /// fallback (the caller's estimate from the words). For NoteBusy where the line is said on other machines only.
        /// </summary>
        internal static float ClipSecondsOr(string path, float fallback)
        {
            float s = FileSeconds(path);
            return s > 0f ? s : fallback;
        }

        /// <summary>
        /// Round RV1 follow-up: a clip's real length in seconds, read from its Ogg Vorbis file with no audio loaded and no Unity
        /// audio call (a dedicated server too): the last page's granule position (the stream's samples) over the sample rate in
        /// Vorbis's identification header. Cached per path; -1 when the file cannot be read or is not a plain Ogg Vorbis stream.
        /// </summary>
        internal static float FileSeconds(string path)
        {
            if (string.IsNullOrEmpty(path)) return -1f;
            float s;
            if (fileSeconds.TryGetValue(path, out s)) return s;
            try { s = ReadOggSeconds(path); }
            catch (Exception e)
            {
                s = -1f;
                ScLog.Verbose("voice: could not read the length of " + Path.GetFileName(path) + " (" + e.GetType().Name + ") - its words' length stands in");
            }
            if (fileSeconds.Count > 8192) fileSeconds.Clear();
            fileSeconds[path] = s;
            return s;
        }

        /// <summary>
        /// Round RV1 follow-up: FileSeconds' reader. An Ogg page: "OggS", version 0, header type, granule position (int64 LE at
        /// 6), serial (uint32 LE at 14), sequence, CRC, segment count (at 26), the segment table, then its data. The first
        /// page's data is Vorbis's identification header: packet type 1, "vorbis", version, channels, sample rate (uint32 LE at
        /// 12). The last page is within the file's last 65,307 bytes (a page's most); scanned back from the end, the first page
        /// of the same stream with a granule position (not -1: no packet ends on it) holds the stream's length in samples.
        /// </summary>
        private static float ReadOggSeconds(string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                long size = fs.Length;
                byte[] head = new byte[27 + 255 + 16];
                int n = ReadFully(fs, head, head.Length);
                if (n < 28 || !OggPageAt(head, 0, n)) return -1f;
                int idAt = 27 + head[26];                    // the first page's data: the identification header
                if (n < idAt + 16 || head[idAt] != 1 || head[idAt + 1] != (byte)'v' || head[idAt + 2] != (byte)'o' || head[idAt + 3] != (byte)'r'
                    || head[idAt + 4] != (byte)'b' || head[idAt + 5] != (byte)'i' || head[idAt + 6] != (byte)'s') return -1f;
                uint rate = Le32(head, idAt + 12);
                uint serial = Le32(head, 14);
                if (rate == 0) return -1f;
                int tail = (int)Math.Min(size, 65307L + 27L);
                byte[] buf = new byte[tail];
                fs.Position = size - tail;
                int got = ReadFully(fs, buf, tail);
                for (int i = got - 27; i >= 0; i--)
                {
                    if (!OggPageAt(buf, i, got) || Le32(buf, i + 14) != serial) continue;
                    long granule = (long)Le32(buf, i + 6) | ((long)Le32(buf, i + 10) << 32);
                    if (granule <= 0) continue;              // -1: no packet ends on this page
                    double seconds = granule / (double)rate;
                    // RV1 review: no SC line is near a minute (the longest is about 10 s) - a longer length is a damaged or
                    // re-cut file's, and would keep the speaker busy that long: the words' estimate stands in
                    return seconds > 0d && seconds <= MaxClipSeconds ? (float)seconds : -1f;
                }
                return -1f;
            }
        }

        /// <summary>Round RV1 follow-up: an Ogg page header starts at i ("OggS", stream structure version 0, its 27 bytes within n).</summary>
        private static bool OggPageAt(byte[] b, int i, int n)
        {
            return i + 27 <= n && b[i] == (byte)'O' && b[i + 1] == (byte)'g' && b[i + 2] == (byte)'g' && b[i + 3] == (byte)'S' && b[i + 4] == 0;
        }

        private static uint Le32(byte[] b, int i)
        {
            return (uint)(b[i] | (b[i + 1] << 8) | (b[i + 2] << 16) | (b[i + 3] << 24));
        }

        /// <summary>Round RV1 follow-up: up to count bytes from the stream's position (fewer only at its end).</summary>
        private static int ReadFully(Stream s, byte[] buf, int count)
        {
            int total = 0;
            while (total < count)
            {
                int r = s.Read(buf, total, count - total);
                if (r <= 0) break;
                total += r;
            }
            return total;
        }

        /// <summary>
        /// Round MP4: this machine's clip of key in the voice named voice (its folder); null when this copy of the mod has none.
        /// Round RV1: a raider voice's folder too (a raider's taunt names it): the client plays the voice the server picked, from
        /// whichever set holds that folder - the residents' first, then the raiders' (no two folders share a name).
        /// Round MILv: then the military voices (a GRANITE line names GraniteVoice).
        /// </summary>
        internal static string PathIn(string voice, string key)
        {
            if (string.IsNullOrEmpty(voice) || string.IsNullOrEmpty(key)) return null;
            string path;
            foreach (Voice v in Voices())
                if (string.Equals(v.Name, voice, StringComparison.OrdinalIgnoreCase) && v.Lines.TryGetValue(key, out path)) return path;
            foreach (Voice v in RaiderVoices())
                if (string.Equals(v.Name, voice, StringComparison.OrdinalIgnoreCase) && v.Lines.TryGetValue(key, out path)) return path;
            foreach (Voice v in MilitaryVoices())        // round MILv
                if (string.Equals(v.Name, voice, StringComparison.OrdinalIgnoreCase) && v.Lines.TryGetValue(key, out path)) return path;
            foreach (Voice v in GuestVoices())           // round EV1
                if (string.Equals(v.Name, voice, StringComparison.OrdinalIgnoreCase) && v.Lines.TryGetValue(key, out path)) return path;
            return null;
        }

        /// <summary>
        /// Round MP4, server: a line said as a talk closes (SayAfterTalk) for the player who had the talk. The host's own player
        /// (or nobody named) here, exactly as before; a remote player on their own machine only - a talk's lines stay the
        /// talking player's (DEVELOPER.md) - in the voice the server picks, played there as their own talk's parting line. True
        /// when it plays here or was sent.
        /// </summary>
        public static bool SayAfterTalkFor(EntityPlayer player, EntityAlive npc, string key)
        {
            if (player == null || player is EntityPlayerLocal) return SayAfterTalk(npc, key);
            if (npc == null || string.IsNullOrEmpty(key) || !ScConfig.VoiceLines) return false;
            var found = new List<string>();
            Voice v = FirstWith(TalkChain(npc), new[] { key }, found);
            if (v == null || !v.Lines.ContainsKey(key)) return false;
            bool sent = SendTo(player, new NetPackageScVoice.Line
            {
                Kind = NetPackageScVoice.KindTalk, Npc = npc.entityId, Key = key, Voice = v.Name, Name = ScCommunity.DisplayName(npc)
            });
            if (sent) NoteParted(npc.entityId);       // round TG1: her answer as the talk closed - no goodbye after it
            return sent;
        }

        /// <summary>
        /// Round MP4, client: the server's talk line, in the server's voice, as SayAfterTalk says it (the repeat rule; the talk's
        /// close leaves it be). In this machine's own talk voice when its copy has no such clip in that voice.
        /// </summary>
        internal static bool SayAfterTalkIn(EntityAlive npc, string key, string voice, Action<AudioClip> started = null)
        {
            if (npc == null || string.IsNullOrEmpty(key) || !ScConfig.VoiceLines) return false;
            string path = PathIn(voice, key);
            if (path == null) return SayAfterTalk(npc, key, started);
            string tag = npc.entityId + "|" + key;
            float at;
            if (recent.TryGetValue(tag, out at) && Time.unscaledTime - at < RepeatSeconds) return false;
            Play(npc, tag, path, started);
            parting = true;   // after Play: its Stop clears the flag
            NoteParted(npc.entityId);       // round TG1
            return true;
        }

        /// <summary>Round MP4, client: a line's caption in this machine's language (NetPackageScVoice's caption modes), or null.</summary>
        internal static string CaptionOf(NetPackageScVoice.Line d)
        {
            if (d == null) return null;
            try
            {
                switch (d.Caption)
                {
                    case NetPackageScVoice.CaptionWords:
                        // round MILVO: a military voice's line in the soldiers' words (ScBarks.WordsFor), never the residents'
                        return ScBarks.WordsFor(string.IsNullOrEmpty(d.CaptionKey) ? d.Key : d.CaptionKey, d.Voice);
                    case NetPackageScVoice.CaptionText:
                        return string.IsNullOrEmpty(d.CaptionKey) ? null : d.CaptionKey;
                    case NetPackageScVoice.CaptionLoc:
                    {
                        string k = d.CaptionKey;
                        if (string.IsNullOrEmpty(k)) return null;
                        string s = Localization.Get(k);
                        if (string.IsNullOrEmpty(s) || s == k) return null;
                        if (d.Args != null && d.Args.Length > 0)
                        {
                            try { s = string.Format(s, d.Args); }
                            catch (FormatException) { }   // a row without the tokens: its words as they are
                        }
                        return s;
                    }
                }
            }
            catch (Exception e)
            {
                ScLog.Once("voice-net-caption", e);
            }
            return null;
        }

        /// <summary>
        /// Round MP4, client: a line the server sent (NetPackageScVoice), main thread. Radio lines go to this machine's own radio
        /// queue (ScRadioTalk.OnRemote: its own hearing rule); a talk's line plays as this talk's parting line; the rest on the
        /// speaker's body as the host plays them (PlayBark: through Voice Control's player with lip sync where there is one and it
        /// is not speaking, else SC's own source), in the server's voice, with the caption. Kept off a speaker this player's own
        /// talk is open on (Holds), as every SC bark; a greeting waits for no talk at all (as on the host). A speaker beyond this
        /// machine's 80 m, or a voice this copy of the mod has no clip of (its caption shows alone), is counted (sc voice barks).
        /// </summary>
        internal static void OnNetLine(NetPackageScVoice.Line d)
        {
            try
            {
                if (d == null || ScCommunity.IsHost) return;
                netHeard++;
                if (ScConfig.Verbose) ScLog.Verbose("voice: from the server: " + d);
                if (d.Kind == NetPackageScVoice.KindRadio || d.Kind == NetPackageScVoice.KindHorde)
                {
#if SC_V34
                    ScRadioTalk.OnRemote(d);
#endif
                    return;
                }
                World w = ScCommunity.World;
                EntityAlive npc = w != null && d.Npc >= 0 ? w.GetEntity(d.Npc) as EntityAlive : null;
                if (npc == null) { netNoBody++; return; }
                if (d.Kind == NetPackageScVoice.KindTalk)
                {
                    // round TG1: a talk line may carry its caption (a goodbye: CaptionLoc, in this machine's language), and no
                    // voice while it is not recorded - then the caption alone; a line with no caption plays as before
                    string tw = d.Caption != NetPackageScVoice.CaptionNone ? CaptionOf(d) : null;
                    string tn = string.IsNullOrEmpty(d.Name) ? ScCommunity.DisplayName(npc) : d.Name;
                    if (string.IsNullOrEmpty(d.Voice))
                    {
                        NoteParted(npc.entityId);
                        if (tw != null && InEarshot(npc)) ScBarks.RemoteCaption(npc, tn, tw, WordsSeconds(tw) + 1.5f, false);
                        return;
                    }
                    Action<AudioClip> shown = null;
                    if (tw != null) shown = clip => { if (InEarshot(npc)) ScBarks.RemoteCaption(npc, tn, tw, clip.length + 1f, false); };
                    if (!SayAfterTalkIn(npc, d.Key, d.Voice, shown))
                    {
                        netNoClip++;
                        if (tw != null && InEarshot(npc)) ScBarks.RemoteCaption(npc, tn, tw, WordsSeconds(tw) + 1.5f, false);   // round TG1: its words all the same
                    }
                    return;
                }
                if (Holds(npc) || (d.Kind == NetPackageScVoice.KindGreeting && TalkOpen)) { netHeld++; return; }
                // review m3: this machine's own Voice Control is speaking on her (its answer, its own ack) - the server could not know;
                // a bark, small talk, greeting or relayed Voice Control line waits for nothing and is dropped, as the host drops it
                // (Busy / VcBusy there). Taunts stay: the host plays those over anything
                if (d.Kind != NetPackageScVoice.KindTaunt && VcBusy(npc)) { netHeld++; return; }
                Reach reach = d.Kind == NetPackageScVoice.KindTaunt ? Reach.Taunt : d.Has(NetPackageScVoice.FlagShout) ? Reach.Shout : Reach.Talk;
                string words = CaptionOf(d);
                string name = string.IsNullOrEmpty(d.Name) ? ScCommunity.DisplayName(npc) : d.Name;
                bool vc = d.Kind == NetPackageScVoice.KindVc;
                string path = PathIn(d.Voice, d.Key);
                if (path == null)
                {
                    if (!string.IsNullOrEmpty(d.Voice)) netNoClip++;
                    if (words != null && InEarshot(npc, reach)) ScBarks.RemoteCaption(npc, name, words, WordsSeconds(words) + 1f, vc);
                    return;
                }
                bool lip = d.Has(NetPackageScVoice.FlagLipSync) && !VcBusy(npc);   // never over Voice Control's own speech on this machine
                // round vo12: from the speaker's body on this machine, 3D as on the host (a taunt to TauntMaxDistance); a speaker
                // this machine has not loaded plays nothing (netNoBody above), so no line is ever heard "in the head"
                // review nit: the caption only where the line can be heard (InEarshot: the same range as the 3D voice)
                PlayBark(npc, path, lip, d.Has(NetPackageScVoice.FlagAllowDead), clip => { if (InEarshot(npc, reach)) ScBarks.RemoteCaption(npc, name, words, clip.length + 1f, vc); }, null,
                         reach);
            }
            catch (Exception e)
            {
                ScLog.Once("voice-net-line", e);
            }
        }

        /// <summary>Round MP4, sc voice barks: the lines sent to other machines (server) and heard from the server (client) this session.</summary>
        public static string NetStatus()
        {
            return "network (round MP4): " + netSent + " line(s) sent to other players, " + netHeard + " heard from the server ("
                   + netNoBody + " with the speaker beyond this machine, " + netHeld + " held by a talk, " + netNoClip + " with no clip in that voice here)";
        }

        // ------------------------------------------------------------------ console ----

        /// <summary>sc voice: the switches, the player in use, the voices found and the clip cache.</summary>
        public static string Status()
        {
            Voices();
            RaiderVoices();                  // round RV1
            MilitaryVoices();                // round MILv
            bool vc = BindVc();
            return "DialogLine=" + ScConfig.DialogLine + " VoiceLines=" + ScConfig.VoiceLines + " VoiceByRace=" + ScConfig.VoiceByRace + "; player: "
                   + (vc ? "Voice Control's where it has one (lip sync), else SC's own" : "SC's own (no lip sync)") + "; voices: " + Describe()
                   + "; raider voices: " + DescribeRaiders()                         // round RV1
                   + "; military voices: " + DescribeMilitary()                      // round MILv
                   + "; clips: " + ScClipCache.Describe() + "; " + Status3D()   // round vo12
                   + "; " + ScVoicePause.Status();                                   // round vo13
        }

        /// <summary>
        /// sc voice rescan: read Resources/Voices again and forget loaded clips, so new or replaced files play without a restart.
        /// Round RV1: and Resources/RaiderVoices. Round MILv: and Resources/MilitaryVoices.
        /// </summary>
        public static string Rescan()
        {
            Stop();
            voices = null;
            raiderVoices = null;             // round RV1
            militaryVoices = null;           // round MILv
            guestVoices = null;              // round EV1
            scoutChain = null;               // round MILi
            soldierVoices = null;            // round MILVO
            chains.Clear();
            fileSeconds.Clear();             // round RV1 follow-up: a replaced file's length is read again
            int cleared = ScClipCache.Clear();
            recent.Clear();
            int dropped = 0;
            try
            {
                // Voice Control caches clips by path for the session: drop the ones its loader loaded for SC so a replaced file reloads
                if (BindVcCache())
                {
                    lock (vcCacheLock)
                    {
                        foreach (string k in vcPaths) if (vcCache.Remove(k)) dropped++;
                    }
                }
                vcPaths.Clear();
            }
            catch (Exception e)
            {
                ScLog.Once("voice-rescan", e);
            }
            Voices();
            RaiderVoices();                  // round RV1
            MilitaryVoices();                // round MILv
            return Describe() + "; raider voices: " + DescribeRaiders() + "; military voices: " + DescribeMilitary() + "; " + cleared + " loaded clip(s) forgotten"
                   + (dropped > 0 ? "; " + dropped + " cached clip(s) dropped from Voice Control" : "");
        }

        /// <summary>sc voice play: this survivor says this line now, repeat rule or not (the key is a clip's name), in the first voice of their chain that has it.</summary>
        public static string PlayLine(EntityAlive npc, string key)
        {
            if (npc == null) return "no survivor";
            List<Voice> chain = TalkChain(npc);
            if (chain == null || chain.Count == 0) return ScCommunity.DisplayName(npc) + " has no voice (not one of the community's survivors, or no voice of their sex)";
            var found = new List<string>();
            Voice v = FirstWith(chain, new[] { key }, found);
            if (v == null && AliasOf(key) != null)
            {
                key = AliasOf(key);              // round vo10: a statement with no clip of its own plays its alias's
                v = FirstWith(chain, new[] { key }, found);
            }
            string path;
            if (v == null || !v.Lines.TryGetValue(key, out path))
                return "none of " + ScCommunity.DisplayName(npc) + "'s voices (" + Names(chain, 4) + ") has a line " + key;
            Play(npc, npc.entityId + "|" + key, path);
            return ScCommunity.DisplayName(npc) + " says " + key + " in " + v.Name + (v == chain[0] ? "" : " (their own voice, " + chain[0].Name + ", has no clip for it)");
        }

        /// <summary>The nearest survivor with a voice within r metres of a point, for sc voice play without a name.</summary>
        public static EntityAlive Nearest(Vector3 at, float r)
        {
            World w = ScCommunity.World;
            if (w == null) return null;
            EntityAlive best = null;
            float bestSq = r * r;
            List<Entity> list = w.Entities.list;
            for (int i = 0; i < list.Count; i++)
            {
                EntityAlive e = list[i] as EntityAlive;
                if (e == null || e.IsDead() || !ScXnpc.IsSurvivorBody(e)) continue;
                float sq = (e.position - at).sqrMagnitude;
                if (sq >= bestSq) continue;
                List<Voice> chain = Chain(e);
                if (chain != null && chain.Count > 0) { best = e; bestSq = sq; }
            }
            return best;
        }

        private static string Names(List<Voice> chain, int max)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < chain.Count && i < max; i++) sb.Append(i > 0 ? ", " : "").Append(chain[i].Name);
            if (chain.Count > max) sb.Append(", ...");
            return sb.ToString();
        }

        /// <summary>V2, sc voice who: how this NPC's voice is chosen, the chain, and which bark families it can say.</summary>
        public static List<string> Who(EntityAlive npc)
        {
            var o = new List<string>();
            if (npc == null) { o.Add("no NPC"); return o; }
            bool raider = ScXnpc.IsRaider(npc);
            string who = ScCommunity.DisplayName(npc) + " (" + npc.entityId + ")";
            if (!raider && !ScXnpc.IsSurvivorBody(npc))
            {
                o.Add(who + " is not one of the community's survivors or SC's raiders - SC gives them no voice");
                return o;
            }
            string race, from, skin, rule;
            bool male;
            int variant;
            string seed = Seed(npc, raider);
            RaceAndSex(npc, RaceSeed(npc, raider, seed), out race, out male, out from, out skin, out variant, out rule);
            List<Voice> chain = Chain(npc);
            // round MILVO: GRANITE's soldiers - the stranded soldier's voice alone, the Overwatch soldier's from the soldiers' voices
            string kind = raider ? "raider" : ScMilOverwatch.IsSoldierBody(npc) ? "GRANITE's Overwatch soldier (the soldiers' voices only)"
                        : ScMilitary.SpeaksAsSoldier(npc) ? "a GRANITE patrol soldier (the soldiers' voices only)"      // round MIL6
                        : ScMilIntro.IsSoldierBody(npc) ? "the stranded soldier (his own voice only)" : "survivor";
            o.Add(who + ", " + kind + ": " + (race ?? "race unknown") + " " + (male ? "male" : "female") + " (from the "
                  + (from == "model" ? "body's archetype" : from == "look" ? "saved look" : "class name") + SkinNote(skin, variant, male, race, rule) + "), VoiceByRace "
                  + (ScConfig.VoiceByRace ? "on" : "off") + (raider ? ", dealt by name and id" : ", dealt by name"));
            if (chain == null || chain.Count == 0)
            {
                o.Add(raider ? "  no raider voice of their sex in Resources/" + RaiderFolder + " - silent" : "  no voice of their sex in the table or on disk");
                return o;
            }
            var sb = new StringBuilder(raider ? "  raider voice: " : "  voice: ");
            for (int i = 0; i < chain.Count; i++)
            {
                Voice v = chain[i];
                if (i == 1) sb.Append(" | then ");
                else if (i > 1) sb.Append(", ");
                sb.Append(v.Name).Append(" (").Append(v.Recorded ? v.Lines.Count + " clips" : v.OnDisk ? "no clips yet" : "no folder yet").Append(')');
            }
            o.Add(sb.ToString());
            Voice talk = null;
            foreach (Voice v in chain) if (v.Recorded) { talk = v; break; }
            o.Add("  " + (raider ? "taunts" : "talk lines") + " come from the first voice above with the line's clip"
                  + (talk == null ? ": none has any clip yet - silent" : talk == chain[0] ? "" : ": their own voice has none yet, so " + talk.Name + " speaks for now"));
            o.Add("  " + ScBarks.FamilyReport(npc, chain, raider));
            return o;
        }

        /// <summary>
        /// Round 31, sc voice who: "; skin Espresso -> Black (VoiceRaceBySkin)", "; skin Honey -> Asian (one of Asian/White by
        /// name, VoiceRaceBySkin)", or "; skin Foo is not in VoiceRaceBySkin: any voice of their sex"; "" for a vanilla race.
        /// Round 32c, the face and the rule: "; skin Porcelain, face 10 Black -> Black (VoiceRaceByFace)", "; skin Umber, face
        /// 3 White, a dark tone for a man -> Black (VoiceRaceByFace, VoiceDarkTonesMale)", "; skin Cobalt, face 20 (no face
        /// race) -> ... (VoiceRaceBySkin)", with "; VoiceRaceByFace off" when the tone alone decides.
        /// </summary>
        private static string SkinNote(string skin, int variant, bool male, string race, string rule)
        {
            if (string.IsNullOrEmpty(skin)) return "";
            string face = ScLooks.FaceRace(variant);
            string head = "; skin " + skin + (face != null ? ", face " + variant + " " + face : ", face " + variant + " (no face race)");
            if (rule == "face") return head + " -> " + race + " (VoiceRaceByFace)";
            if (rule == "dark tone") return head + ", a dark tone for a " + (male ? "man" : "woman") + " -> " + race + " (VoiceRaceByFace, VoiceDarkTones" + (male ? "Male" : "Female") + ")";
            string off = ScConfig.VoiceRaceByFace ? "" : "; VoiceRaceByFace off";
            string[] to;
            if (race == null || !ScConfig.VoiceRaceBySkin.TryGetValue(skin, out to) || to == null || to.Length == 0)
                return head + " is not in VoiceRaceBySkin: any voice of their sex" + off;
            return head + " -> " + race + (to.Length > 1 ? " (one of " + string.Join("/", to) + " by name, VoiceRaceBySkin" : " (VoiceRaceBySkin") + off + ")";
        }

        /// <summary>V2: the family report's lookups (ScBarks): does a voice have this clip, and its path.</summary>
        internal static bool HasClip(Voice v, string key, out string path)
        {
            path = null;
            return v != null && v.Lines.TryGetValue(key, out path);
        }
    }
}
