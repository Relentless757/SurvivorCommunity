using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MILv (the user, 2026-12-16: "A new voice exclusively used by GRANITE"; the lines in ScVoiceLines.Military, approved
    /// the same day): GRANITE speaks on the radio at round MIL1's moments, in a voice of its own (ScVoice.GraniteVoice,
    /// Resources/MilitaryVoices - no resident or raider is ever dealt it, and GRANITE uses no other), beside the moment's text
    /// message, which stays as it was.
    ///
    /// The moments (each a family mil.&lt;moment&gt;.&lt;n&gt;, a shuffle bag; the mortar's families, mil.mortar.*, are data only until its
    /// round):
    ///  - to the player who called (ToCaller): an air drop called by plane (dropplane), an aimed air drop (dropaimed) or a supply
    ///    drop (dropsupplies) called, its crate down (landed) or called off (calledoff), a request refused because of the wait
    ///    (refusewait), the level (refuseband: its clips keep MIL1's name), the closed channel (refuseclosed) or the Influence
    ///    (refuseinfluence); round MIL2: a contract taken (accepted), a hunt's spot marked (targetsighted), a contract abandoned
    ///    (abandoned); round MIL3: a weapon drop (dropweapons) or a vehicle drop (dropvehicle) called; round MIL4: the recon
    ///    flyover called (recon) and its first scan (reconresult: .1 and .3 when it marked any, .2 when not - ToCaller's
    ///    numbers), the Overwatch soldier sent (overwatchsent) and his loan's end (overwatchend); round MIL5: the drone strike
    ///    called (drone.inbound), asked about because the caller's own people are in the blast (drone.danger), its weapon away
    ///    (drone.away) and its blast (drone.impact), or refused for its target (drone.refuse: a refusal like the ones above);
    ///  - to the community's players online (ToCommunity, the same audience as the text): reputation gained within a level
    ///    (repgain), a level reached (levels 2-4: bandup.recognized, .trusted, .honored - round MIL2 keeps MIL1's clip names; a
    ///    level past them has no line) or lost (banddown), the channel closed (closed) or open again (reopened); round MIL2: the
    ///    day's board (the High Priority contract's kind: offer.infestation, offer.kills, offer.special), a contract done (done)
    ///    or failed at the day's start (failed); round MIL4: the Overwatch soldier counted lost (soldierlost).
    /// First contact (firstcontact): the first time GRANITE speaks to a community, one of its lines goes first, before that
    /// moment's own; then never again for that community (ScMilState.Contact, the save key milcontact=1: an older build ignores
    /// it). It is spent once the line went to somebody (queued for the host's own player, or sent to a client); a moment that
    /// nobody could get (no recording, nobody hears) leaves it for the next one.
    ///
    /// Each line is picked once, on the server (a bag per community and moment: none comes back before the others of its bag,
    /// and a refill never starts with the one said last), and goes to each player it is for: the host's own player hears it
    /// by the radio's rule (ScRadioSpeaker.Hears: a handheld radio, or a powered SC station within 30 m) through
    /// ScRadioTalk's queue (QueueMilitary: SC's radio source, its effect and volume, RunnerRadioEffect and RunnerRadioVolume,
    /// a caption as the clip starts); a client gets it as a NetPackageScVoice radio line (tag "mil", no body, the caption's
    /// Localization row) and judges the same rule on its own machine (ScRadioTalk.OnRemote). A moment whose line already waits
    /// in a queue is not queued again there; a refusal to the same player is voiced at most once per RefuseGapSeconds.
    /// No recording of the moment (nothing placed yet), VoiceLines, Military or MilitaryVoice off: nothing plays - the text
    /// shows as always. The caption ("GRANITE on the radio: ...") folds into the moment's own tell in the Station tab's On the
    /// air (ScRadioLog.Voiced), so the list never holds both. Host decides; main thread.
    /// </summary>
    public static class ScMilVoice
    {
        /// <summary>The radio queue's and NetPackageScVoice's tag for GRANITE's lines (the counters' word).</summary>
        public const string Tag = "mil";

        // ---- round MIL1's moments (the families' stems) ----
        public const string FirstContact = "mil.firstcontact";
        public const string DropPlane = "mil.dropplane";
        public const string DropAimed = "mil.dropaimed";
        public const string DropSupplies = "mil.dropsupplies";
        public const string Landed = "mil.landed";
        public const string CalledOff = "mil.calledoff";
        public const string RefuseWait = "mil.refusewait";
        public const string RefuseBand = "mil.refuseband";
        public const string RefuseClosed = "mil.refuseclosed";
        public const string RefuseInfluence = "mil.refuseinfluence";
        public const string RepGain = "mil.repgain";
        public const string BandDown = "mil.banddown";
        public const string Closed = "mil.closed";
        public const string Reopened = "mil.reopened";

        // ---- round MIL2's moments: the contracts ----
        public const string OfferInfestation = "mil.offer.infestation";
        public const string OfferKills = "mil.offer.kills";
        public const string OfferSpecial = "mil.offer.special";
        public const string Accepted = "mil.accepted";
        public const string TargetSighted = "mil.targetsighted";
        public const string Done = "mil.done";
        public const string Failed = "mil.failed";
        public const string Abandoned = "mil.abandoned";

        // ---- round MILi's moment: GRANITE's intro call, the morning after the stranded soldier went home (ScMilIntro) - first contact ----
        public const string FirstContactIntro = "mil.firstcontact.intro";

        // ---- round MIL3's moments: a weapon drop and a vehicle drop called (ScMilDrops.Request) ----
        public const string DropWeapons = "mil.dropweapons";
        public const string DropVehicle = "mil.dropvehicle";

        // ---- round MIL4's moments: recon and Overwatch (ScMilRecon, ScMilOverwatch) ----
        public const string Recon = "mil.recon";
        public const string ReconResult = "mil.reconresult";
        public const string OverwatchSent = "mil.overwatchsent";
        public const string OverwatchEnd = "mil.overwatchend";
        public const string SoldierLost = "mil.soldierlost";

        // ---- round MIL5's moments: the drone strike (ScMilDrone) ----
        public const string DroneInbound = "mil.drone.inbound";
        public const string DroneDanger = "mil.drone.danger";
        public const string DroneAway = "mil.drone.away";
        public const string DroneImpact = "mil.drone.impact";
        public const string DroneRefuse = "mil.drone.refuse";

        // ---- round MIL6b's moments: a downed pilot (ScMilContracts, ScMilPilot) ----
        public const string OfferPilot = "mil.offer.pilot";
        public const string PilotSite = "mil.pilotsite";
        public const string PilotHome = "mil.pilothome";
        public const string PilotLost = "mil.pilotlost";

        /// <summary>A refusal to the same player is voiced at most once in this many real seconds (Request pressed again and again).</summary>
        public const float RefuseGapSeconds = 10f;

        /// <summary>
        /// Round MIL2: the level-up moment of a level - level 2 mil.bandup.recognized, 3 .trusted, 4 .honored (MIL1's recorded clips,
        /// by the level's number); level 1 and a level past 4 (added in MilitaryLevels) have none: their text alone.
        /// </summary>
        public static string LevelUp(int level)
        {
            switch (level)
            {
                case ScMilitary.LevelRecognized: return "mil.bandup.recognized";
                case ScMilitary.LevelTrusted: return "mil.bandup.trusted";
                case ScMilitary.LevelHonored: return "mil.bandup.honored";
                default: return null;
            }
        }

        /// <summary>Every moment hooked in the game (MIL1's to MIL5's), for the console (sc mil voice say) and its status.</summary>
        private static readonly string[] Moments =
        {
            FirstContact, DropPlane, DropAimed, DropSupplies, Landed, CalledOff, RefuseWait, RefuseBand, RefuseClosed, RefuseInfluence,
            RepGain, "mil.bandup.recognized", "mil.bandup.trusted", "mil.bandup.honored", BandDown, Closed, Reopened,
            OfferInfestation, OfferKills, OfferSpecial, Accepted, TargetSighted, Done, Failed, Abandoned,         // round MIL2
            FirstContactIntro,                                                                                   // round MILi
            DropWeapons, DropVehicle,                                                                            // round MIL3
            Recon, ReconResult, OverwatchSent, OverwatchEnd, SoldierLost,                                        // round MIL4
            DroneInbound, DroneDanger, DroneAway, DroneImpact, DroneRefuse,                                      // round MIL5
            OfferPilot, PilotSite, PilotHome, PilotLost,                                                         // round MIL6b
            "mil.event.crate", "mil.event.cratewon", "mil.event.uniforms"                                         // round EV3: the events' Radio actions
        };

        /// <summary>
        /// The tells each moment's line goes beside (their keys): On the air keeps the tell and folds the line's caption into it
        /// (ScRadioLog.Voiced). A moment not listed has no tell (first contact, the refusals): its caption is an entry of its own.
        /// </summary>
        private static readonly Dictionary<string, string[]> Beside = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            { DropPlane, new[] { "scRadioDropSent" } },
            { DropAimed, new[] { "scMilDropCalled", "scMilDropCalledFree" } },
            { DropSupplies, new[] { "scMilDropCalled", "scMilDropCalledFree" } },
            { DropWeapons, new[] { "scMilDropCalled", "scMilDropCalledFree" } },                                   // round MIL3
            { DropVehicle, new[] { "scMilDropCalledVehicle", "scMilDropCalledVehicleFree" } },
            { Landed, new[] { "scMilDropLanded" } },
            { CalledOff, new[] { "scMilDropRefund", "scMilDropFailed" } },
            { RepGain, new[] { "scMilRepUp" } },
            { "mil.bandup.recognized", new[] { "scMilLevelUp2" } },        // round MIL2: the levels' tells
            { "mil.bandup.trusted", new[] { "scMilLevelUp3" } },
            { "mil.bandup.honored", new[] { "scMilLevelUp4" } },
            { BandDown, new[] { "scMilLevelDown" } },
            { Closed, new[] { "scMilFrozen" } },
            { Reopened, new[] { "scMilUnfrozen" } },
            // round MIL2: the contracts
            { OfferInfestation, new[] { "scMilBoardRolled", "scMilBoardRolledOne" } },
            { OfferKills, new[] { "scMilBoardRolled", "scMilBoardRolledOne" } },
            { OfferSpecial, new[] { "scMilBoardRolled", "scMilBoardRolledOne" } },
            { Accepted, new[] { "scMilTakenKills", "scMilTakenInfest", "scMilTakenHunt", "scMilTakenPilot" } },
            { OfferPilot, new[] { "scMilBoardRolled", "scMilBoardRolledOne" } },                                   // round MIL6b
            { PilotSite, new[] { "scMilTakenPilot" } },
            { PilotHome, new[] { "scMilDonePilot" } },
            { PilotLost, new[] { "scMilPilotDied" } },
            { TargetSighted, new[] { "scMilContractSighted" } },
            { Done, new[] { "scMilDoneKills", "scMilDoneInfest", "scMilDoneHunt" } },
            { Failed, new[] { "scMilContractFailed" } },
            { Abandoned, new[] { "scMilContractAbandoned" } },
            // round MILi: GRANITE's intro call, and the stranded soldier's calls (ScMilIntro: his voice, on this queue as GRANITE's)
            { FirstContactIntro, new[] { "scMiliGranite" } },
            { "mili.distress", new[] { "scMiliDistress" } },
            { "mili.distress.repeat", new[] { "scMiliRepeat" } },
            // round MIL4: recon and Overwatch
            { Recon, new[] { "scMilReconCalled", "scMilReconCalledFree" } },
            { ReconResult, new[] { "scMilReconMarked", "scMilReconNone" } },
            { OverwatchSent, new[] { "scMilOwSent", "scMilOwSentFree" } },
            { OverwatchEnd, new[] { "scMilOwEnd" } },
            { SoldierLost, new[] { "scMilOwLost" } },
            { DroneInbound, new[] { "scMilDroneCalled", "scMilDroneCalledFree" } },                                // round MIL5 (its other lines have no tell)
        };

        /// <summary>ScVoiceLines.Military read once: each key's Localization row, round and English, and each moment's keys in order.</summary>
        private static Dictionary<string, string[]> lines;
        private static Dictionary<string, List<string>> byStem;

        /// <summary>Session: each bag's lines said since its refill, and its last line, by "community|moment".</summary>
        private static readonly Dictionary<string, HashSet<string>> used = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> lastSaid = new Dictionary<string, string>(StringComparer.Ordinal);
        /// <summary>Session: when each player (entity id) was last refused aloud (real time).</summary>
        private static readonly Dictionary<int, float> refusedAt = new Dictionary<int, float>();
        private static readonly System.Random rnd = new System.Random();
        private static int said, unheard, noClip, skipped;

        /// <summary>Per world (ModApi): the bags and the counters start over.</summary>
        public static void Reset()
        {
            used.Clear();
            lastSaid.Clear();
            refusedAt.Clear();
            said = unheard = noClip = skipped = 0;
        }

        /// <summary>GRANITE speaks (the server's settings): VoiceLines, Military and MilitaryVoice all on. Host only.</summary>
        public static bool On { get { return ScCommunity.IsHost && ScConfig.VoiceLines && ScConfig.Military && ScConfig.MilitaryVoice; } }

        // ------------------------------------------------------------------ the lines ----

        private static void EnsureLines()
        {
            if (lines != null) return;
            var l = new Dictionary<string, string[]>(StringComparer.Ordinal);
            var s = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            string[] t = ScVoiceLines.Military;
            for (int i = 0; i + 3 < t.Length; i += 4)
            {
                l[t[i]] = new[] { t[i + 1], t[i + 2], t[i + 3] };
                string stem = StemOf(t[i]);
                List<string> keys;
                if (!s.TryGetValue(stem, out keys)) s[stem] = keys = new List<string>();
                keys.Add(t[i]);
            }
            byStem = s;
            lines = l;
        }

        /// <summary>A line's moment: its key without the number (mil.landed.2: mil.landed).</summary>
        public static string StemOf(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            int dot = key.LastIndexOf('.');
            return dot > 0 ? key.Substring(0, dot) : key;
        }

        /// <summary>A line's caption row (scMilLanded_2Said), or null for a key that is none of GRANITE's.</summary>
        internal static string RowOf(string key)
        {
            EnsureLines();
            string[] v;
            return key != null && lines.TryGetValue(key, out v) ? v[0] : null;
        }

        /// <summary>A line's words in this machine's language: its row, else the table's English, else the key.</summary>
        internal static string WordsOf(string key)
        {
            EnsureLines();
            string[] v;
            if (key == null || !lines.TryGetValue(key, out v)) return key ?? "";
            string row = v[0];
            if (Localization.Exists(row))
            {
                string s = Localization.Get(row);
                if (!string.IsNullOrEmpty(s) && s != row) return s;
            }
            return v[2];
        }

        /// <summary>The moment's keys GRANITE's voice has a clip of on this machine, in order (none: nothing plays).</summary>
        private static List<string> Recorded(string stem)
        {
            EnsureLines();
            var o = new List<string>();
            List<string> keys;
            if (stem == null || !byStem.TryGetValue(stem, out keys)) return o;
            foreach (string k in keys) if (ScVoice.MilitaryClip(k) != null) o.Add(k);
            return o;
        }

        /// <summary>
        /// A line of the moment from its bag (by community): one not said since the bag's refill; all said, they go back in - all
        /// but the last one said, so a refill never starts with a repeat. Marked said by Note once it went out.
        /// </summary>
        private static string FromBag(int cid, string stem, List<string> keys)
        {
            if (keys == null || keys.Count == 0) return null;
            string bag = cid.ToString(CultureInfo.InvariantCulture) + "|" + stem;
            HashSet<string> u;
            if (!used.TryGetValue(bag, out u)) used[bag] = u = new HashSet<string>(StringComparer.Ordinal);
            var left = new List<string>();
            foreach (string k in keys) if (!u.Contains(k)) left.Add(k);
            if (left.Count == 0)
            {
                // a new round: every line but the last one said (the bag is emptied by Note when a line of the new round goes
                // out - the MILv review's L2: emptied here, a refill nobody heard could start with the last line again)
                string last;
                lastSaid.TryGetValue(bag, out last);
                foreach (string k in keys) if (k != last) left.Add(k);
                if (left.Count == 0) return keys[0];
            }
            return left[rnd.Next(left.Count)];
        }

        private static void Note(int cid, string stem, string key)
        {
            string bag = cid.ToString(CultureInfo.InvariantCulture) + "|" + stem;
            HashSet<string> u;
            if (!used.TryGetValue(bag, out u)) used[bag] = u = new HashSet<string>(StringComparer.Ordinal);
            if (!u.Add(key)) { u.Clear(); u.Add(key); }   // the key came again: a new round starts with it
            lastSaid[bag] = key;
        }

        // ------------------------------------------------------------------ saying (the server) ----

        /// <summary>
        /// A moment for the player who made the call (the drops called, landed or called off, the refusals), in the scope's
        /// community. A refusal to the same player is voiced at most once per RefuseGapSeconds. Never throws. Round MIL4: only -
        /// the moment's lines by their numbers (mil.reconresult: 1 and 3, or 2); none given: every line of the moment.
        /// </summary>
        public static void ToCaller(EntityPlayer caller, string stem, params int[] only)
        {
            try
            {
                if (caller == null || !On) return;
                if (stem.StartsWith("mil.refuse", StringComparison.Ordinal) || stem == DroneRefuse)      // round MIL5: a target refused
                {
                    float now = Time.unscaledTime, at;
                    if (refusedAt.TryGetValue(caller.entityId, out at) && now - at < RefuseGapSeconds)
                    {
                        skipped++;
                        ScLog.Verbose("GRANITE's " + stem + " to " + caller.PlayerDisplayName + " not said: refused aloud " + (now - at).ToString("0", CultureInfo.InvariantCulture) + " s ago");
                        return;
                    }
                    if (Say(stem, new[] { caller }, false) > 0) refusedAt[caller.entityId] = now;
                    return;
                }
                Say(stem, new[] { caller }, false, only);
            }
            catch (Exception e)
            {
                ScLog.Once("mil-voice-caller", e);
            }
        }

        /// <summary>A moment for the scope's community: every one of its players online (as ScPlayers.TellCommunityKey tells them). Never throws.</summary>
        public static void ToCommunity(string stem)
        {
            try
            {
                if (stem == null || !On) return;
                Say(stem, ScPlayers.Community(ScPlayers.CurrentCommunity).ToArray(), false);
            }
            catch (Exception e)
            {
                ScLog.Once("mil-voice-community", e);
            }
        }

        /// <summary>Round EV3: has GRANITE lines for this moment? (A random event's action Radio names one.)</summary>
        internal static bool Knows(string stem)
        {
            EnsureLines();
            return stem != null && byStem.ContainsKey(stem);
        }

        /// <summary>
        /// Round EV3: a moment of a random event (the action Radio) to these players, once GRANITE has made contact with the scope's
        /// community. Heard by the radio's rule, as any line. With nothing to say it with - GRANITE's voice switched off, no recording -
        /// its words as a message. Never throws.
        /// </summary>
        internal static void Event(string stem, EntityPlayer[] to)
        {
            try
            {
                if (to == null || !Knows(stem) || !ScCommunity.IsHost || !ScConfig.Military || !ScMilIntro.Contacted()) return;
                if (On && Recorded(stem).Count > 0) { Say(stem, to, false); return; }
                string key = byStem[stem][0], how;
                foreach (EntityPlayer p in to)
                {
                    EntityPlayerLocal lp = p as EntityPlayerLocal;
                    if (p == null || (lp != null && !ScRadioSpeaker.Hears(lp, out how))) continue;
                    ScCommunity.TellKey(p, "scRadioRunTalk", "", ScMilitary.CallSign, ScCommunity.LocArg(RowOf(key)));
                }
            }
            catch (Exception e)
            {
                ScLog.Once("mil-voice-event", e);
            }
        }

        /// <summary>
        /// The moment's line (first contact first, once per community) to each of these players: the host's own player into this
        /// machine's queue when they hear the radio (forced: whether they do or not), a client as a package. Returns how many
        /// players got the moment's line; the bag moves on only when somebody did. Round MIL4: only - the lines by number (ToCaller).
        /// </summary>
        private static int Say(string stem, EntityPlayer[] to, bool force, int[] only = null)
        {
            if (!ScRegistry.Loaded || to == null || to.Length == 0) return 0;
            if (!force && !ScMilIntro.Contacted())
            {
                // round MILi: GRANITE does not answer before its contact (the intro's call) - vanilla's plane and its refusals go unvoiced
                skipped++;
                ScLog.Verbose("GRANITE's " + stem + " not said: no contact yet (round MILi)");
                return 0;
            }
            Community c = ScRegistry.Community;
            int cid = ScRegistry.CurrentId;
            List<string> keys = Recorded(stem);
            if (only != null && only.Length > 0) keys = Numbered(keys, only);       // round MIL4
            if (keys.Count == 0)
            {
                noClip++;
                ScHandheld.Count(Tag + " unsaid: no recording");
                ScLog.Verbose("GRANITE's " + stem + ": no recording in " + ScVoice.GraniteVoice + " yet - the text alone");
                return 0;
            }
            string key = FromBag(cid, stem, keys);
            string contact = null;
            if (c != null && !c.Mil.Contact && stem != FirstContact) contact = FromBag(cid, FirstContact, Recorded(FirstContact));
            int got = 0, gotContact = 0;
            foreach (EntityPlayer p in to)
            {
                if (p == null) continue;
                if (contact != null && Deliver(p, contact, force)) gotContact++;
                if (Deliver(p, key, force)) got++;
            }
            if (gotContact > 0)
            {
                Note(cid, FirstContact, contact);
                c.Mil.Contact = true;
                ScRegistry.SaveAtomic();
                ScLog.Out("military: GRANITE's first contact with " + ScRegistry.Current.Label + " (" + contact + ")");
            }
            if (got > 0)
            {
                Note(cid, stem, key);
                said++;
            }
            ScLog.Out("military: GRANITE says " + key + (contact != null ? " after " + contact : "") + " - " + got + " of " + to.Length + " player(s)"
                      + (got < to.Length ? " (the host's own player does not hear the radio, has this moment waiting already or a full queue, or a client plays no SC of this protocol)" : ""));
            return got;
        }

        /// <summary>Round MIL4: the keys whose number (after the last dot) is one of these.</summary>
        private static List<string> Numbered(List<string> keys, int[] only)
        {
            var o = new List<string>();
            foreach (string k in keys)
            {
                int dot = k.LastIndexOf('.'), n;
                if (dot > 0 && int.TryParse(k.Substring(dot + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) && Array.IndexOf(only, n) >= 0) o.Add(k);
            }
            return o;
        }

        /// <summary>One line to one player: the host's own into this machine's queue (the radio's hearing rule unless forced), a client as a package.</summary>
        private static bool Deliver(EntityPlayer p, string key, bool force)
        {
            EntityPlayerLocal lp = p as EntityPlayerLocal;
            if (lp == null)
            {
                return ScVoice.SendTo(p, new NetPackageScVoice.Line
                {
                    Kind = NetPackageScVoice.KindRadio, Npc = -1, Key = key, Voice = ScVoice.GraniteVoice,
                    Caption = NetPackageScVoice.CaptionLoc, CaptionKey = RowOf(key) ?? "", Name = ScMilitary.CallSign,
                    Priority = (byte)RadioPriority.Runner, Tag = Tag, Flags = force ? NetPackageScVoice.FlagForced : (byte)0
                });
                // counted as got once sent: the client decides by its own hearing rule, and the server cannot read a remote bag
                // (ScHandheld, round MP5) - its copy is the one loaded at join, so asking ScRadioSpeaker.Hears here would count a
                // radio taken since as missing and say first contact before every line (the MILv delta review's blocker)
            }
            string how;
            if (!ScRadioSpeaker.Hears(lp, out how) && !force)
            {
                unheard++;
                ScHandheld.Count(Tag + " unheard");
                ScLog.Verbose("GRANITE on the radio, " + key + ", went unheard: " + how);
                return false;
            }
            string path = ScVoice.MilitaryClip(key);
            if (path == null) return false;
            return ScRadioTalk.QueueMilitary(ScMilitary.CallSign, key, WordsOf(key), path, ScVoice.GraniteVoice, false, lp);
        }

        // ------------------------------------------------------------------ the caption (every machine) ----

        /// <summary>
        /// The line's caption as its clip starts (ScRadioTalk.PlayRadio): "GRANITE on the radio: "..."" as a runner's shows, and On
        /// the air folds it into the moment's own tell (ScRadioLog.Voiced) - or lists it, for a moment with no tell.
        /// </summary>
        internal static void ShowCaption(EntityPlayerLocal player, string name, string words, string key)
        {
            if (player == null) return;
            try
            {
                string text;
                try { text = string.Format(Localization.Get("scRadioRunTalk"), string.IsNullOrEmpty(name) ? ScMilitary.CallSign : name, words); }
                catch (FormatException) { text = (string.IsNullOrEmpty(name) ? ScMilitary.CallSign : name) + ": " + words; }
                string[] beside;
                Beside.TryGetValue(StemOf(key), out beside);
                ScRadioLog.Voiced(text, beside);
                ScCommunity.Tell(player, text, "");
            }
            catch (Exception e)
            {
                ScLog.Once("mil-voice-caption", e);
            }
        }

        // ------------------------------------------------------------------ the console ----

        /// <summary>
        /// sc mil voice [say &lt;moment&gt; [force] | contact reset]: the switches, GRANITE's clips, first contact and the counters; say a
        /// moment to me now (its bag, first contact first when not made yet; force: heard whatever the radio rule, and with
        /// MilitaryVoice off); forget first contact for the console community. Host.
        /// </summary>
        public static void ConsoleCmd(List<string> p, Action<string> output, EntityPlayer me)
        {
            string sub = p.Count > 2 ? p[2].ToLowerInvariant() : "";
            Community c = ScRegistry.Community;
            if (sub == "" || sub == "status")
            {
                foreach (string line in StatusLines(c)) output("[SC] " + line);
                return;
            }
            if (sub == "contact")
            {
                if (p.Count < 4 || p[3].ToLowerInvariant() != "reset") { output("[SC] usage: sc mil voice contact reset"); return; }
                c.Mil.Contact = false;
                ScRegistry.SaveAtomic();
                output("[SC] GRANITE's first contact with " + ScRegistry.Current.Label + " is forgotten: the next line it says starts with it");
                return;
            }
            if (sub == "say")
            {
                string m = p.Count > 3 ? p[3].ToLowerInvariant() : "";
                bool force = p.Count > 4 && p[4].ToLowerInvariant() == "force";
                string stem = m.StartsWith("mil.", StringComparison.Ordinal) ? m : "mil." + m;
                if (Array.IndexOf(Moments, stem) < 0)
                {
                    output("[SC] usage: sc mil voice say <moment> [force] - moments: " + MomentList());
                    return;
                }
                if (me == null) { output("[SC] sc mil voice say needs a player in the world (it is said to you)"); return; }
                if (!force && !On) { output("[SC] GRANITE does not speak: VoiceLines " + ScConfig.VoiceLines + ", Military " + ScConfig.Military + ", MilitaryVoice " + ScConfig.MilitaryVoice + " (add force)"); return; }
                int got = Say(stem, new[] { me }, force);
                output("[SC] GRANITE's " + stem + (got > 0 ? ": said to you" : ": not said (no recording of it, or you do not hear the radio - see the log; force skips the radio rule)"));
                return;
            }
            output("[SC] usage: sc mil voice [say <moment> [force] | contact reset]");
        }

        private static string MomentList()
        {
            var sb = new StringBuilder();
            foreach (string m in Moments) sb.Append(sb.Length > 0 ? ", " : "").Append(m.Substring(4));
            return sb.ToString();
        }

        /// <summary>sc mil voice's answer: the switches, the clips of each moment hooked (MIL1's and MIL2's), first contact, this session's counters.</summary>
        private static List<string> StatusLines(Community c)
        {
            var o = new List<string>();
            o.Add("GRANITE's voice: " + (On ? "on" : "OFF") + " (VoiceLines " + ScConfig.VoiceLines + ", Military " + ScConfig.Military + ", MilitaryVoice "
                  + ScConfig.MilitaryVoice + "); RunnerRadioVolume " + ScConfig.RunnerRadioVolume.ToString("0.##", CultureInfo.InvariantCulture)
                  + ", RunnerRadioEffect " + ScConfig.RunnerRadioEffect);
            EnsureLines();
            Recorded(FirstContact);   // the MILv review's N1: scans the folder first, so the line below never says "not scanned yet"
            o.Add("voice folder: Resources/" + ScVoice.MilitaryFolder + "/" + ScVoice.GraniteVoice + " - " + ScVoice.DescribeMilitary());
            var sb = new StringBuilder();
            int have = 0, all = 0;
            foreach (string m in Moments)
            {
                List<string> keys;
                int n = byStem.TryGetValue(m, out keys) ? keys.Count : 0;
                int r = Recorded(m).Count;
                have += r;
                all += n;
                sb.Append(sb.Length > 0 ? ", " : "").Append(m.Substring(4)).Append(' ').Append(r).Append('/').Append(n);
            }
            o.Add("moments hooked (MIL1 to EV3): " + Moments.Length + ", recorded " + have + " of " + all + " lines (" + sb + ")");
            o.Add("first contact with " + ScRegistry.Current.Label + ": " + (c != null && c.Mil.Contact ? "made" : "not yet"));
            o.Add("this session: " + said + " moment(s) said, " + unheard + " line(s) unheard here, " + noClip + " with no recording, " + skipped + " refusal(s) not repeated");
            return o;
        }
    }
}
