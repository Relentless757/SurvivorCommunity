using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round TG1 (2026-12-15, the user's decision D4): a survivor says a goodbye when the player closes her talk window - by who
    /// she is to him, with a gesture:
    ///  - your member at home or away, by her greeting band (ScMorale.GreetBand): Steady (and Thriving) bye.member.up with a hand
    ///    wave, Uneasy and Breaking bye.member.low with a slow nod; your member following you, a hire or an escort with you
    ///    (ScVisit), an enlisted ally: bye.follower with a nod;
    ///  - a wild survivor (another community's member too): bye.stranger with a nod;
    ///  - a prospect, a guest at your home, one of a drifter band that trusts your community: bye.prospect with a nod or a wave;
    ///  - an enclave's person by its standing toward your community: Neutral bye.enclave.neutral with a nod, Friendly or Allied
    ///    bye.enclave.friendly with a wave; nobody else (a hostile group, a raider, a stand-in) says one.
    /// At most one per survivor a minute (GapSeconds), and never when she already answered as the talk closed - one line per
    /// close: a line said as the talk closed (ScVoice's parting lines: an order's answer, a join, a refusal), her talk line
    /// still playing, Voice Control asked to say something on her (an order's ack) within AnsweredSeconds, another of her talk
    /// windows open (trade, the crafting or equipment windows, her inventory) or the trader's, Voice Control speaking on her,
    /// or SC's line on her. Not while she is asleep or down.
    /// How: the talker's machine notes the close (XUiC_ScDialogLine.OnClose: OnTalkWindowClosed) and waits WaitSeconds for
    /// what the close did, checks its own side (LocalWhy), then the host decides and says it itself (Decide, Say) and a client
    /// asks the server with NetPackageScTalkContext kind 4 (TalkClosed) flagged ClosedGoodbye; the server checks its side
    /// (OnRemoteClose). The line goes the way of a line said as a talk closes (NetPackageScVoice kind 1, KindTalk: the
    /// talker's own machine plays it, its caption in that machine's language) - her clip where one of her voices has it,
    /// else its words alone (the lines ship as words until they are recorded). The gesture rides ScGestures (PoolGoodbye:
    /// FreeWhy's rules, the torch rule, never over a clip on her). TalkGoodbyes (default true) switches it off.
    /// </summary>
    public static class ScGoodbyes
    {
        /// <summary>At most one goodbye per survivor this often (real seconds).</summary>
        public const float GapSeconds = 60f;
        /// <summary>The talker's machine waits this long after the close (an order's answer, a window opened by the close).</summary>
        public const float WaitSeconds = 0.75f;
        /// <summary>A line she said (or Voice Control was asked to say) this recently is her answer: no goodbye after it.</summary>
        public const float AnsweredSeconds = 4f;
        /// <summary>The server's reach for a remote talker's goodbye (meters, 3D): he closed the talk a moment ago.</summary>
        private const float ReachMeters = 15f;
        /// <summary>The server's reach in time: his talk with her closed this recently (ScTalkContext.RemoteTalked).</summary>
        private const float TalkSeenSeconds = 15f;

        // the talker's machine: the close waiting its turn
        private static int pendingNpc = -1;
        private static float pendingAt;
        private static bool pendingLine;
        // the server: each survivor's last goodbye (unscaled time)
        private static readonly Dictionary<int, float> lastBye = new Dictionary<int, float>();
        private static readonly Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
        private static string lastNote = "";

        /// <summary>Per world (ScTalkContext.Reset): nothing carries over.</summary>
        public static void Reset()
        {
            pendingNpc = -1;
            pendingLine = false;
            lastBye.Clear();
            counts.Clear();
            lastNote = "";
        }

        // ------------------------------------------------------------------ the talker's machine ----

        /// <summary>
        /// XUiC_ScDialogLine.OnClose (the talker's machine): the talk window with this NPC closed - her goodbye is checked
        /// WaitSeconds from now (LocalTick). lineOn: SC's talk line was still playing on her as it closed (her answer).
        /// </summary>
        internal static void OnTalkWindowClosed(EntityAlive npc)
        {
            try
            {
                if (!ScConfig.TalkGoodbyes || npc == null || npc.IsDead() || !ScXnpc.IsSurvivorBody(npc) || ScXnpc.IsRaider(npc)) return;
                pendingNpc = npc.entityId;
                pendingAt = Time.unscaledTime;
                pendingLine = ScVoice.TalkLineOn(npc);
            }
            catch (Exception e)
            {
                ScLog.Once("goodbye-closed", e);
            }
        }

        /// <summary>
        /// ScBarks.Tick while the game is paused (the TG1 review's NIT): a close waiting its turn is dropped - its wait runs on real
        /// time, so a goodbye would otherwise come right after the pause, long after the talk.
        /// </summary>
        internal static void OnPaused()
        {
            if (pendingNpc < 0) return;
            pendingNpc = -1;
            pendingLine = false;
            Count("none: the game was paused");
        }

        /// <summary>ScBarks.Tick (every frame, not while paused): a close whose wait is over is checked and said (host) or asked for (client).</summary>
        internal static void LocalTick()
        {
            if (pendingNpc < 0) return;
            if (Time.unscaledTime - pendingAt < WaitSeconds) return;
            int id = pendingNpc;
            bool lineOn = pendingLine;
            pendingNpc = -1;
            pendingLine = false;
            try
            {
                World w = ScCommunity.World;
                EntityPlayerLocal lp = ScCommunity.LocalPlayer;
                EntityAlive npc = w != null ? w.GetEntity(id) as EntityAlive : null;
                if (npc == null || lp == null || npc.IsDead()) return;
                string why = lineOn ? "her talk line was playing as the talk closed (her answer)" : LocalWhy(npc, lp);
                if (why != null) { Skip(npc, why); return; }
                if (ScCommunity.IsHost)
                {
                    if (!ScRegistry.Loaded) return;
                    SayFor(lp, npc);
                    return;
                }
                if (!ScNet.IsClient || ScNet.Cm == null || !ScNet.ServerMatches || !ScNet.ServerKnows<NetPackageScTalkContext>()) { Skip(npc, "the server has no SC of this version"); return; }
                ScNet.Cm.SendToServer(NetPackageManager.GetPackage<NetPackageScTalkContext>().SetupTalkClosed(id, NetPackageScTalkContext.ClosedGoodbye));
                Count("asked the server");
            }
            catch (Exception e)
            {
                ScLog.Once("goodbye-local", e);
            }
        }

        /// <summary>
        /// The talker's machine's side: why no goodbye now (null: go on) - another of her talk windows or the trader's open, a
        /// line said as the talk closed here, Voice Control asked to speak on her or speaking.
        /// </summary>
        private static string LocalWhy(EntityAlive npc, EntityPlayerLocal lp)
        {
            if (!ScConfig.TalkGoodbyes) return "TalkGoodbyes is off";
            bool dialog;
            if (ScWork.TalkOpen(npc, out dialog)) return dialog ? "her talk window is open again" : "another of her talk windows is open";
            LocalPlayerUI ui = lp.PlayerUI;
            GUIWindowManager wm = ui != null ? ui.windowManager : null;
            if (wm != null && wm.IsWindowOpen("trader")) return "the trade window is open";
            return AnsweredWhy(npc);
        }

        /// <summary>Both machines: she already answered as the talk closed (null: not).</summary>
        private static string AnsweredWhy(EntityAlive npc)
        {
            if (ScVoice.PartedWithin(npc.entityId, AnsweredSeconds)) return "she said a line as the talk closed";
            if (ScBarks.SpokeWithin(npc.entityId, AnsweredSeconds)) return "she answered (Voice Control or SC said something on her)";
            if (ScVoice.VcBusy(npc)) return "Voice Control is speaking on her";
            if (ScVoice.Busy(npc)) return "a line of SC's is playing on her";
            return null;
        }

        // ------------------------------------------------------------------ the server ----

        /// <summary>
        /// Server (ScTalkContext.OnTalkClosed, a remote talker's TalkClosed flagged ClosedGoodbye): his talk window with this
        /// survivor closed and his machine found nothing against a goodbye - the server's side is checked, then it is said.
        /// </summary>
        internal static void OnRemoteClose(EntityPlayer talker, int npcId)
        {
            try
            {
                if (talker == null || !ScCommunity.IsHost || !ScRegistry.Loaded) return;
                World w = ScCommunity.World;
                EntityAlive npc = w != null ? ScNpc.As(w.GetEntity(npcId)) : null;
                if (npc == null || npc.IsDead()) return;
                if ((npc.position - talker.position).sqrMagnitude > ReachMeters * ReachMeters) { Skip(npc, "the talker is out of reach"); return; }
                // the TG1 review's NIT: only after a talk of his with her that the server saw open (his kind 0)
                if (!ScTalkContext.RemoteTalked(talker.entityId, npcId, TalkSeenSeconds)) { Skip(npc, "no talk of his with her open lately"); return; }
                SayFor(talker, npc);
            }
            catch (Exception e)
            {
                ScLog.Once("goodbye-remote", e);
            }
        }

        /// <summary>Server: the checks, who she is to him, then the line and the gesture.</summary>
        private static void SayFor(EntityPlayer player, EntityAlive npc)
        {
            if (!ScConfig.TalkGoodbyes) return;
            string why = ServerWhy(npc);
            if (why != null) { Skip(npc, why); return; }
            string[] clips;
            string family = Decide(npc, player, out clips, out why);
            if (family == null) { Skip(npc, why ?? "nobody who says goodbye"); return; }
            List<string> keys = ScBarks.KeysOf(family);
            if (keys.Count == 0) { Skip(npc, "no lines in " + family); return; }
            float now = Time.unscaledTime;
            if (lastBye.Count > 256) lastBye.Clear();
            lastBye[npc.entityId] = now;
            string how = Say(npc, player, keys);
            if (how == null) { Skip(npc, "nothing could be said"); return; }
            Count("said " + family);
#if SC_V34
            ScGestures.QueueGoodbye(npc, player, clips, 0.3f, "goodbye to " + Name(player));
#endif
            lastNote = ScCommunity.DisplayName(npc) + " to " + Name(player) + ": " + family + " (" + how + ")";
            if (ScConfig.Verbose || ScConfig.VoiceBarkDebug) ScLog.Out("goodbye: " + lastNote);
        }

        /// <summary>The server's side: why she says no goodbye now (null: she may).</summary>
        private static string ServerWhy(EntityAlive npc)
        {
            if (npc == null || npc.IsDead()) return "gone";
            if (!ScXnpc.IsSurvivorBody(npc) || ScXnpc.IsRaider(npc)) return "not a survivor";
#if SC_V34
            if (ScSleep.IsAsleep(npc)) return "asleep";
            if (ScDowned.IsDown(npc)) return "down";
#endif
            float at;
            if (lastBye.TryGetValue(npc.entityId, out at) && Time.unscaledTime - at < GapSeconds) return "she said one less than " + GapSeconds + " s ago";
            return AnsweredWhy(npc);
        }

        /// <summary>
        /// Server: her goodbye's family for this player (null: none, why), and its gesture's clips. Your member first (her
        /// greeting band, or following you), then an escort or a hire with you, then ScGreetings.Relation's word.
        /// </summary>
        internal static string Decide(EntityAlive npc, EntityPlayer player, out string[] clips, out string why)
        {
            clips = PlainNod;
            why = null;
            if (npc == null || player == null) { why = "nobody"; return null; }
            if (ScMilIntro.IsSoldierBody(npc)) { why = "the stranded soldier (his own goodbye: round MILi)"; return null; }
            if (ScMilPilot.IsPilotBody(npc)) { why = "a downed pilot (their answers are the goodbye: round MIL6b)"; return null; }
            using (ScRegistry.Use(player))
            {
                Member m = ScRegistry.GetMember(npc.entityId);
                if (m != null && !ScGates.IsForeignMember(npc, player))
                {
                    if (m.Status == MemberStatus.Following || m.Status == MemberStatus.PendingStation) return "bye.follower";
                    if (ScMorale.GreetBand(m) >= ScMorale.BandSteady)
                    {
                        clips = HandWaves;
                        return "bye.member.up";
                    }
                    clips = SlowNod;
                    return "bye.member.low";
                }
                if (m != null) return "bye.stranger";                       // another community's member: as any stranger
                if (ScVisit.EscortLeader(npc) == player.entityId || ScCommunity.HiredBy(npc) == player.entityId) return "bye.follower";
                if (ScMilitary.IsPatrolBody(npc))              // round MIL6: a GRANITE patrol's soldier, in the soldiers' words
                {
                    if (!ScTrust.IsHostileTo(npc, player)) return ScMilPatrol.Bye;
                    why = "a patrol against them";
                    return null;
                }
                if (ScBands.IsBandNpc(npc))
                {
                    BandPerson bp = ScBands.PersonOf(npc);
                    Band b = bp != null ? ScBands.ById(bp.BandId) : null;
                    if (b != null && b.Hostile) { why = "a hostile band"; return null; }
                }
                string rel = ScGreetings.Relation(npc, player);
                switch (rel)
                {
                    case null: why = "hostile, out of sight or a stand-in"; return null;
                    case "follower": return "bye.follower";
                    case "enclave":
                    {
                        string standing = ScGreetings.StandingOf(npc, player);
                        if (standing == "neutral") return "bye.enclave.neutral";
                        if (standing == "friendly" || standing == "allied")
                        {
                            clips = FriendlyWave;
                            return "bye.enclave.friendly";
                        }
                        why = "an enclave standing of " + (standing ?? "none");
                        return null;
                    }
                    case "recruit":
                    case ScGreetings.GuestRel:
                    case ScGreetings.BandRel:
                        clips = ProspectClips;
                        return "bye.prospect";
                    case "member":
                    case "away":                                              // ScGreetings' word for a member away from home
                        clips = HandWaves;
                        return "bye.member.up";
                }
                return "bye.stranger";                                        // a wild survivor, a visitor
            }
        }

        private static readonly string[] PlainNod = { "nod1" };
        private static readonly string[] SlowNod = { "nod_long" };
        private static readonly string[] HandWaves = { "handwave1", "handwave2" };
        private static readonly string[] ProspectClips = { "nod1", "handwave1" };
        private static readonly string[] FriendlyWave = { "handwave1" };

        /// <summary>
        /// Server: the line to the player who closed the talk, as a line said as a talk closes - the host's own here (her clip
        /// through ScVoice.SayAfterTalk with its words as the caption, or the words alone), a remote one on his machine
        /// (KindTalk with its caption, and the voice when it is recorded). Null when nothing was said, else how.
        /// </summary>
        private static string Say(EntityAlive npc, EntityPlayer player, List<string> keys)
        {
            if (ScVoicePause.Now) return null;
            ScBarks.Pick p = ScConfig.VoiceLines ? ScBarks.Resolve(npc, keys) : null;
            string key = p != null ? p.Key : keys[UnityEngine.Random.Range(0, keys.Count)];
            string words = p != null ? p.Words : ScBarks.WordsOf(key);
            if (string.IsNullOrEmpty(words)) return null;
            string family = ScBarks.FamilyOf(key);
            ScBarks.NoteSaid(family, key);
            string name = ScCommunity.DisplayName(npc);
            bool recorded = p != null && p.Path != null;
            if (player == null || player is EntityPlayerLocal)
            {
                if (!ScVoice.PlaysHere) return null;
                ScBarks.Face(npc, player);
                if (recorded && ScVoice.SayAfterTalk(npc, key, clip => ScBarks.RemoteCaption(npc, name, words, clip.length + 1f, false)))
                    return "recorded, " + p.Voice + ": " + key;
                ScVoice.NoteParted(npc.entityId);
                ScBarks.RemoteCaption(npc, name, words, ScVoice.WordsSeconds(words) + 1.5f, false);
                return "words only (not recorded yet): " + key;
            }
            string row = ScBarks.TalkRowOf(key), ck;
            byte cap = ScBarks.CaptionFor(p, row, out ck);      // round MILVO: the Overwatch soldier's goodbye in the soldiers' words
            bool sent = ScVoice.SendTo(player, new NetPackageScVoice.Line
            {
                Kind = NetPackageScVoice.KindTalk, Npc = npc.entityId, Key = key, Voice = recorded ? p.Voice ?? "" : "",
                Caption = cap, CaptionKey = ck,
                Name = name
            });
            if (!sent) return null;
            ScVoice.NoteParted(npc.entityId);
            ScVoice.NoteBusy(npc, recorded ? ScVoice.ClipSecondsOr(p.Path, ScVoice.WordsSeconds(words)) : ScVoice.WordsSeconds(words));
            ScBarks.Face(npc, player);
            return (recorded ? "recorded, " + p.Voice : "words only (not recorded yet)") + ", sent to " + player.PlayerDisplayName + ": " + key;
        }

        // ------------------------------------------------------------------ counters and the console ----

        private static void Skip(EntityAlive npc, string why)
        {
            Count("none: " + why);
            if (ScConfig.Verbose) ScLog.Verbose("goodbye: none from " + (npc != null ? ScCommunity.DisplayName(npc) + " (" + npc.entityId + ")" : "?") + " - " + why);
        }

        private static void Count(string what)
        {
            int n;
            counts.TryGetValue(what, out n);
            if (n == 0 && counts.Count > 64) return;
            counts[what] = n + 1;
        }

        private static string Name(EntityPlayer p)
        {
            return p == null ? "?" : p is EntityPlayerLocal ? "you" : p.PlayerDisplayName;
        }

        /// <summary>sc voice bye: the switch, this session's counts and the last goodbye.</summary>
        public static string Status()
        {
            var sb = new StringBuilder();
            sb.Append("goodbyes (round TG1): TalkGoodbyes=").Append(ScConfig.TalkGoodbyes).Append(", at most one per survivor every ").Append(GapSeconds).Append(" s");
            if (counts.Count == 0) sb.Append("; none this session");
            else
            {
                var keys = new List<string>(counts.Keys);
                keys.Sort(StringComparer.Ordinal);
                sb.Append("; this session: ");
                for (int i = 0; i < keys.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append(keys[i]).Append(' ').Append(counts[keys[i]]);
                }
            }
            if (lastNote.Length > 0) sb.Append("; last: ").Append(lastNote);
            return sb.ToString();
        }

        /// <summary>
        /// sc voice bye &lt;id|name&gt; (server): what her goodbye to you would be now and why not, without saying it; with "say",
        /// says it (the minute's gap and the answered rule left out).
        /// </summary>
        public static string Preview(EntityAlive npc, EntityPlayer player, bool say)
        {
            if (npc == null || player == null) return "no survivor or player";
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) return "the server decides goodbyes";
            string[] clips;
            string why;
            string family = Decide(npc, player, out clips, out why);
            string name = ScCommunity.DisplayName(npc) + " (" + npc.entityId + ")";
            if (family == null) return name + ": no goodbye to " + Name(player) + " - " + why;
            string busy = ServerWhy(npc);
            if (!say) return name + ": " + family + " to " + Name(player) + " (clips " + string.Join(",", clips) + ")" + (busy != null ? "; now: none - " + busy : "; now: free");
            string how = Say(npc, player, ScBarks.KeysOf(family));
#if SC_V34
            if (how != null) ScGestures.QueueGoodbye(npc, player, clips, 0.3f, "sc voice bye");
#endif
            return name + ": " + family + " - " + (how ?? "nothing could be said");
        }
    }
}
