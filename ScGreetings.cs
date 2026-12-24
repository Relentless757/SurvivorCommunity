using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// V2: SC's own greetings and the members' chatter (the voice research report, option (b), and the ideas-and-voices
    /// plan). A tick for the local player (ModEvents.GameUpdate, twice a second), host / single player, outside SC's talk.
    ///
    /// Greetings (ScGreetings), on the community's survivors (ScXnpc.IsSurvivorBody), by how they stand with you
    /// (Relation): greet.stranger (a wild survivor), greet.recruit (a prospect), greet.member (a resident at home),
    /// greet.follower (a member, an enlisted enclave person or a hire following you), greet.enclave (one of an enclave's
    /// people). Nobody hostile to you greets (a grudge, a hostile enclave), nor an outpost stand-in, a runner or a missing
    /// enclave person (Voice Control's greeting stays theirs).
    ///  - "Meet": the first time each in-game day a survivor within ScGreetMeetRange (12 m) is in your line of sight.
    ///  - "Walk-up": within ScGreetWalkUpRange (3 m) while you look at them and see them, at most every
    ///    ScGreetWalkUpSeconds (120 s).
    ///  - Both remembered by person (PersonKey: a member's name, an enclave person's id, else the entity id), so a member
    ///    re-created the same day (back from a run, sc restore) doesn't meet-greet you again.
    ///  - Never while they or you are in a fight (a live foe of theirs within 30 m), while a talk is open, while they are
    ///    already saying something; one greeting at a time, ScGreetGapSeconds (6 s) apart, the nearest first.
    ///  - Only where their voice has a clip of that greeting (VoiceBarkDebug: a silent one is shown and logged). The
    ///    survivor turns to you (Voice Control's FaceEntity).
    /// Where SC greets, Voice Control doesn't: Patches_VoiceControl's prefix on NPCChatComponent.TriggerProactiveGreeting
    /// asks OwnsGreeting - one of the community's survivors whose voice has a clip of their greeting - and skips Voice
    /// Control's greeting (canned or LLM) for them. Without a clip Voice Control greets them as before.
    /// Round m1w (P4, ScGreetingsOwnAll): SC owns the greetings of SC's people it means to keep silent - an outpost stand-in,
    /// someone hostile to you, a missing enclave person, and a member away from home when no member line fits away (GreetKeys:
    /// none of the home-only ones, HomeOnly) - so Voice Control greets none of them; a member away (a runner met on the road,
    /// one on the way to the base) greets with the member lines that fit anywhere. Review of adee167, fix 4: where SC has a
    /// greeting for someone but no recording of it, Voice Control greets them as before. Re-check fix 1: a body out of sight
    /// (SCore's onMission - a member posted to an outpost or on a hidden run, parked at home) greets no one.
    ///
    /// Chatter (ScChatter): every ScChatterSeconds (90 s, a quarter either way), with ScChatterChance (0.5), one resident at
    /// home within ScChatterRange (15 m) of you, not fighting, not talking, says a chatter line - only one with a clip.
    /// Round vo10: while her mood is low the line is now and then one of the low-morale lines instead (ScMoraleVoice), and a
    /// member at home at Breaking greets no one; the drop line and the threat are said through SayMorale.
    ///
    /// Round MP4 (multiplayer): the server greets every player for themselves - the same rules, each player's own memory of
    /// who met them today and when (PlayerKey), one greeting at a time per player - and a remote player's greeting is said on
    /// their machine only (ScBarks.SayFrom's to, NetPackageScVoice). Chatter comes from a resident near any player and is
    /// heard by everyone in earshot. On a client, OwnsGreeting answers from server-synced facts (the copy of the registry,
    /// the synced cvars), the same facts the server greets that player by - so a client hears SC's greeting or Voice
    /// Control's, never neither.
    ///
    /// Round vo11 (2026-11-29, the user's decisions of that day; GreetMoodLines): the greeting lines carry tags
    /// (ScVoiceLines.Hello / GreetTags, ScBarks.TagsOf) and each greeting draws from a pool (Pool, GreetKeys, SayKeys):
    ///  - your member at home or away by ScMorale.GreetBand (the worse of her mood and community morale): Steady up + any;
    ///    Uneasy any + low, GreetLowShare (0.5) of them from the low lines; away from home none of the home or back lines;
    ///    the "you came back" (back) lines only within ScGreetBackSeconds of the player coming home (the homecoming tracker,
    ///    TrackHome: back into the home zone after ScGreetAwaySeconds outside it, or just joined);
    ///  - strangers and prospects: their lines tagged greet (an opener-only line is never a greeting); a drifter band that
    ///    trusts the player (band): the prospect lines tagged band; another community's member to an outsider (visitor): the
    ///    two stranger lines tagged visitor (before, she said member lines, "Welcome home, boss." included);
    ///  - an enclave's people by the standing toward the player's community (neutral, friendly, allied);
    ///  - your member following you at Breaking is silent too (ScGreetColdFollowers).
    /// Every greeting family is a shuffle bag. Multiplayer: the server picks from the real registry and relays the key as
    /// before (nothing new travels); a client's OwnsGreeting asks with every line it could not rule out (the homecoming
    /// window, an enclave's standing, a band's trust are the server's), so Voice Control greets only where SC has nothing.
    /// </summary>
    public static class ScGreetings
    {
        private const float Interval = 0.5f;
        private const float FightRange = 30f;
        /// <summary>Looking at a survivor: within about 25 degrees of the look direction.</summary>
        private const float LookDot = 0.9f;

        private static float nextTick, nextChatter = -1f, lastSpoke = -999f;
        /// <summary>Round MP4: when the last chatter line was said (real time) - a greeting keeps its gap after it, for every player.</summary>
        private static float lastChatter = -999f;
        /// <summary>Round MP4: when someone last greeted each player (real time), by entity id: one greeting at a time, per player.</summary>
        private static readonly Dictionary<int, float> greetedPlayer = new Dictionary<int, float>();
        /// <summary>The world day each survivor last greeted you on a "meet", by player and person (PlayerKey + PersonKey).</summary>
        private static readonly Dictionary<string, int> metDay = new Dictionary<string, int>(StringComparer.Ordinal);
        /// <summary>When each survivor last greeted you (real time), by player and person (PlayerKey + PersonKey).</summary>
        private static readonly Dictionary<string, float> greetedAt = new Dictionary<string, float>(StringComparer.Ordinal);
        private static readonly System.Random rnd = new System.Random();
        private static readonly List<EntityAlive> pool = new List<EntityAlive>();
        private static int greetings, chatters;
        /// <summary>
        /// Round PT1: the synced cvar a new member carries for her join's quiet window - the world time (ticks) it ends at; a
        /// client's OwnsGreeting reads it against its own world clock (JoinQuiet), so it ends there even without the clear.
        /// </summary>
        internal const string JoinQuietCvar = "sc_joinquiet";
        /// <summary>
        /// Round PT1 (host): the bodies in a join's quiet window -> when it ends (real time, shifted for a pause); the host's own
        /// word, its cvar cleared once it ran out. A cvar saved before a load is taken up again or cleared (SweepJoinQuiet).
        /// </summary>
        private static readonly Dictionary<int, float> quietUntil = new Dictionary<int, float>();
        private static float nextQuietTick, nextQuietSweep;

        public static void Reset()
        {
            nextTick = 0f;
            nextChatter = -1f;
            lastSpoke = -999f;
            lastChatter = -999f;                                       // round MP4
            greetedPlayer.Clear();                                     // round MP4
            metDay.Clear();
            greetedAt.Clear();
#if SC_V34
            strangerGreets.Clear();                                    // round U3
#endif
            homes.Clear();                                             // round vo11: the homecoming tracker
            quietUntil.Clear();                                        // round PT1
            nextQuietTick = nextQuietSweep = 0f;
            greetings = 0;
            chatters = 0;
#if SC_V34
            ScGestures.Reset();                                        // round GS1: the gestures' homecomings, bodies, counters
#endif
        }

        /// <summary>
        /// Round VO13 review (ScVoicePause, at the resume): the real-time marks greetings and chatter keep move on by the time the
        /// game was paused (seconds), so a pause neither uses up a gap nor counts as time away from home - the one-speaker gap
        /// (lastSpoke), chatter's (lastChatter, nextChatter), each player's and each person's greeting gaps, and the homecoming
        /// tracker (OutSince, BackAt). Greetings do not tick while paused (ScBarks.Tick).
        /// </summary>
        internal static void ShiftForPause(float seconds)
        {
            if (seconds <= 0f) return;
            try
            {
                if (lastSpoke > -900f) lastSpoke += seconds;
                if (lastChatter > -900f) lastChatter += seconds;
                if (nextChatter > 0f) nextChatter += seconds;
                if (greetedPlayer.Count > 0) foreach (int k in new List<int>(greetedPlayer.Keys)) greetedPlayer[k] += seconds;
                if (greetedAt.Count > 0) foreach (string k in new List<string>(greetedAt.Keys)) greetedAt[k] += seconds;
                if (quietUntil.Count > 0) foreach (int k in new List<int>(quietUntil.Keys)) quietUntil[k] += seconds;   // round PT1
                foreach (HomeTrack t in homes.Values)
                {
                    if (t.OutSince >= 0f) t.OutSince += seconds;
                    if (t.BackAt > -900000f) t.BackAt += seconds;
                    // round GS1 (Returns, not the time, tells one homecoming from the next)
                    if (t.ReturnAt > -900000f) t.ReturnAt += seconds;
                }
            }
            catch (Exception e)
            {
                ScLog.Once("voice-greetings-pause-shift", e);
            }
        }

        public static void Tick()
        {
            SweepJoinQuiet();                                          // round PT1 (review L5): cvars from before a load
            if (quietUntil.Count > 0) TickJoinQuiet();                 // round PT1: the join quiet windows that ran out
            if (!ScConfig.ScGreetings && !ScConfig.ScChatter) return;
            float now = Time.unscaledTime;
            if (now < nextTick) return;
            nextTick = now + Interval;
            try
            {
                if (!ScCommunity.IsHost || !ScRegistry.Loaded) return;
                World w = ScCommunity.World;
                if (w == null) return;
                // round MP4: every player on the server is greeted for themselves (a remote one on their own machine); the talk
                // gate is the host's own (a client drops a greeting that lands during its own talk: ScVoice.OnNetLine)
                if (ScConfig.ScGreetings)
                {
                    List<EntityPlayer> all = ScPlayers.All;
                    for (int i = 0; i < all.Count; i++)
                    {
                        EntityPlayer p = all[i];
                        if (!Listens(p)) continue;
                        TrackHome(p, now);                             // round vo11: the homecoming window, in a talk too
                        if (p is EntityPlayerLocal && ScVoice.TalkOpen) continue;
                        TickGreetings(w, p, now);
                    }
                }
                // review m2: the host's own open talk keeps chatter away from the host only (was: from every player)
                if (ScConfig.ScChatter) TickChatter(w, now, ScVoice.TalkOpen);
            }
            catch (Exception e)
            {
                ScLog.Once("voice-greetings", e);
            }
        }

        /// <summary>
        /// Round PT1 (the play-test: a recruit said "How's it going?" the moment she joined). The greeting memory is keyed by who
        /// she is to each player (PersonKey), and a member's key ("m:&lt;Name&gt;") is new at the join, so she counted as not met
        /// today; Voice Control's walk-up greeting fired as well. ScVisit.OnJoined (host): every player in the game has met her
        /// today and been greeted by her now under her new key, and for GreetJoinQuietSeconds (real seconds, turned into world
        /// time by the day's length) she greets nobody - SC's greetings skip her and OwnsGreeting answers owned-silent, so Voice
        /// Control's greeting is skipped too - on every machine (JoinQuietCvar). 0: no quiet window (the memory still moves).
        /// </summary>
        internal static void OnJoined(EntityAlive npc)
        {
            if (npc == null) return;
            try
            {
                string person = PersonKey(npc);
                int day = ScCommunity.Today;
                float now = Time.unscaledTime;
                List<EntityPlayer> all = ScPlayers.All;
                for (int i = 0; i < all.Count; i++)
                {
                    EntityPlayer p = all[i];
                    if (p == null) continue;
                    string k = PlayerKey(p) + person;
                    metDay[k] = day;
                    greetedAt[k] = now;
                }
                World w = ScCommunity.World;
                float quiet = ScConfig.GreetJoinQuietSeconds;
                if (quiet <= 0f || w == null) return;
                float ticks = Mathf.Max(1f, quiet * 24000f / (DayMinutes() * 60f));
                ScCommunity.SetSynced(npc, JoinQuietCvar, (float)w.worldTime + ticks);
                quietUntil[npc.entityId] = now + quiet;
                ScLog.Verbose("greetings: " + ScCommunity.DisplayName(npc) + " joined - met and greeted under her member key for every player, and quiet for "
                              + quiet.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " s (Voice Control's greeting too; round PT1)");
            }
            catch (Exception e)
            {
                ScLog.Once("greet-joined", e);
            }
        }

        /// <summary>
        /// Round PT1: her join's quiet window is open. The host: its own record (quietUntil, real time). A client: her synced
        /// JoinQuietCvar against its own world clock (the host clears it when the window ends).
        /// </summary>
        internal static bool JoinQuiet(EntityAlive npc)
        {
            if (npc == null) return false;
            if (!ScNet.IsClient)
            {
                float end;
                return quietUntil.TryGetValue(npc.entityId, out end) && Time.unscaledTime < end;
            }
            if (npc.Buffs == null || !npc.Buffs.HasCustomVar(JoinQuietCvar)) return false;
            float until = npc.Buffs.GetCustomVar(JoinQuietCvar);
            World w = npc.world;
            return until > 0f && w != null && (float)w.worldTime < until;
        }

        /// <summary>Round PT1 (host, every 5 s while any is open): a window that ran out - its cvar cleared (clients get the 0).</summary>
        private static void TickJoinQuiet()
        {
            float now = Time.unscaledTime;
            if (now < nextQuietTick) return;
            nextQuietTick = now + 5f;
            try
            {
                if (!ScCommunity.IsHost) { quietUntil.Clear(); return; }
                World w = ScCommunity.World;
                if (w == null) return;
                List<int> done = null;
                foreach (var kv in quietUntil)
                {
                    if (now < kv.Value) continue;
                    EntityAlive npc = w.GetEntity(kv.Key) as EntityAlive;
                    if (npc != null) ScCommunity.ClearSynced(npc, JoinQuietCvar);
                    (done ?? (done = new List<int>())).Add(kv.Key);
                }
                if (done != null) foreach (int id in done) quietUntil.Remove(id);
            }
            catch (Exception e)
            {
                ScLog.Once("greet-join-quiet", e);
            }
        }

        /// <summary>
        /// Round PT1 (the review's L5; host, every 10 s): a body carrying JoinQuietCvar the host has no record of - saved with
        /// it before a load. Its end passed (or GreetJoinQuietSeconds is 0): the cvar cleared. Still open: the host takes the
        /// window up again for what is left of it, at most GreetJoinQuietSeconds (a time set back cannot stretch it).
        /// </summary>
        private static void SweepJoinQuiet()
        {
            float now = Time.unscaledTime;
            if (now < nextQuietSweep) return;
            nextQuietSweep = now + 10f;
            try
            {
                if (!ScCommunity.IsHost) return;
                World w = ScCommunity.World;
                if (w == null) return;
                float wt = (float)w.worldTime;
                float quiet = ScConfig.GreetJoinQuietSeconds;
                List<Entity> list = w.Entities.list;
                for (int i = 0; i < list.Count; i++)
                {
                    EntityAlive npc = list[i] as EntityAlive;
                    if (npc == null || npc.Buffs == null || quietUntil.ContainsKey(npc.entityId) || !npc.Buffs.HasCustomVar(JoinQuietCvar)) continue;
                    float until = npc.Buffs.GetCustomVar(JoinQuietCvar);
                    if (quiet <= 0f || until <= wt) { ScCommunity.ClearSynced(npc, JoinQuietCvar); continue; }
                    quietUntil[npc.entityId] = now + Mathf.Min(quiet, (until - wt) * DayMinutes() * 60f / 24000f);
                }
            }
            catch (Exception e)
            {
                ScLog.Once("greet-join-quiet-sweep", e);
            }
        }

        /// <summary>The game's day length in real minutes (GameStats; 60 when it cannot be read).</summary>
        private static int DayMinutes()
        {
            try
            {
                int d = GameStats.GetInt(EnumGameStats.DayNightLength);
                return d > 0 ? d : 60;
            }
            catch (Exception)
            {
                return 60;
            }
        }

        /// <summary>Round MP4: a living player who hears SC's lines - the host's own, or a remote one who speaks SC's protocol.</summary>
        private static bool Listens(EntityPlayer p)
        {
            return p != null && !p.IsDead() && (p is EntityPlayerLocal || ScNet.ClientMatches(p));
        }

        /// <summary>Round MP4: a player's part of the greeting memory's keys (entity ids hold for the session the memory lives in).</summary>
        private static string PlayerKey(EntityPlayer p)
        {
            return p != null ? p.entityId + "/" : "";
        }

        // ------------------------------------------------------------------ greetings ----

        /// <summary>
        /// How this survivor stands with the player, as the greeting family's middle part: stranger, recruit, member,
        /// follower, enclave; round m1w: "away" for a member away from home (a runner, at an outpost, arriving), with
        /// ScGreetingsOwnAll (GreetKeys: the member lines that fit anywhere); null for nobody SC greets for (hostile, a
        /// stand-in, a missing enclave person; a member away without ScGreetingsOwnAll). Round vo11 (GreetMoodLines): "visitor"
        /// for another community's member (ScGreetVisitors; else null), "band" for one of a drifter band that trusts this
        /// player's community (server only), and null for your member following you at Breaking (ScGreetColdFollowers).
        /// </summary>
        public static string Relation(EntityAlive npc, EntityPlayer player)
        {
            if (npc == null || player == null) return null;
            // round m1w, re-check fix 1: a body out of sight - a member posted to an outpost or on a hidden run, parked at home
            // (SCore's onMission, as ScRuns.Park hides her) - greets no one, and Voice Control does not greet her either
            if (ScNpc.IsOnMission(npc) || !npc.enabled) return null;
            // round MP6 (part relations): an enclave hostile to this player's community (its own cvar)
            if (ScTrust.IsHostileTo(npc, player) || ScEnclavePeople.IsHostileBodyTo(npc, player)) return null;
            if (npc.Buffs != null && npc.Buffs.HasCustomVar(ScRadio.StandInCvar)) return null;
            if (ScMilIntro.IsSoldierBody(npc)) return null;          // round MILi: the stranded soldier says his own lines only
            if (ScEvents.IsEventBody(npc)) return null;              // round EV1: an event's people say the event's lines only
            if (ScMilPilot.IsPilotBody(npc)) return null;            // round MIL6b: a downed pilot too (ScMilPilot)
            if (ScMilOverwatch.IsSoldierBody(npc)) return ScCommunity.HiredBy(npc) == player.entityId ? "follower" : null;   // round MIL4: his leader's
            if (ScMilitary.IsPatrolBody(npc)) return ScCommunity.HiredBy(npc) == player.entityId ? "follower" : PatrolRel;   // round MIL6: a patrol's soldier, their own greetings (any machine)
            // round vo11 (the user's decision 9): another community's member greeting an outsider - Relation never compared
            // communities and ScRegistry.GetMember answers across all of them, so she said member lines ("Welcome home, boss.")
            // to someone who isn't hers. Now the visitor lines (ScGreetVisitors), else nothing; with GreetMoodLines off nothing
            // too (the fix stays). Any machine: the server's record or the synced sc_member cvar against the player's community.
            if (ScGates.IsForeignMember(npc, player)) return ScConfig.GreetMoodLines && ScConfig.ScGreetVisitors ? Visitor : null;
            // round MP1: the real registry only - on a client (TriggerProactiveGreeting runs there) a copy's answer would change
            // which of Voice Control's greetings plays, which stays as before until the voices travel (round MP4).
            // Round MP4: the client's copy too (ScRegistry.Ready) - the server now greets that client by these same facts, so
            // the client's OwnsGreeting must answer from them (never "stranger" for a member)
            Member m = ScRegistry.Ready ? ScRegistry.GetMember(npc.entityId) : null;
            if (m != null)
            {
                // round vo11 (the user's decision 8): your member following you at Breaking is silent too, as at home
                // (ScGreetColdFollowers; with ScGreetingsOwnAll Voice Control stays silent as well). A hire or an enlisted ally is
                // no member and keeps greeting (below).
                if (m.Status == MemberStatus.Following || m.Status == MemberStatus.PendingStation)
                    return ScConfig.GreetMoodLines && ScConfig.ScGreetColdFollowers && ScMoraleVoice.Cold(m) ? null : "follower";
                // round vo10 (the user's decision 5): a member at home whose mood is Breaking (or who threatens to leave) no
                // longer greets you - with ScGreetingsOwnAll Voice Control stays silent too, and the silence reads as cold
                if (m.Status == MemberStatus.Resident) return ScMoraleVoice.Cold(m) ? null : "member";
                // round m1w (P4): a runner on the road, one arriving - one of yours all the same, but away from home: none of the
                // home-only lines (GreetKeys). One posted to an outpost or on a hidden run is out of sight (above).
                return ScConfig.ScGreetingsOwnAll ? Away : null;
            }
            if (ScEnclavePeople.IsEnclaveNpc(npc))
            {
                if (ScEnclaveDeals.IsEnlistedBody(npc)) return "follower";
                // round MP4: a client has no enclave people (the copy leaves them out): one of theirs by the synced cvars - not
                // hostile (above: IsHostileBody), not enlisted - as the server sees them (a missing person's body is not out)
                if (!ScRegistry.Loaded) return "enclave";
                EncPerson p = ScEnclavePeople.PersonOf(npc);
                Enclave e = ScEnclavePeople.EnclaveOf(p);
                bool hostile;
                using (ScRegistry.Use(player)) hostile = e != null && e.IsHostile;      // round MP6 (part relations): toward this player's community
                if (p == null || e == null || hostile || p.Missing) return null;
                return "enclave";
            }
            if (ScCommunity.HiredBy(npc) == player.entityId) return "follower";
            // round vo11 (the user's decision 13): one of a drifter band that trusts this player's community greets with the
            // friendly prospect lines tagged band. Server only: a client keeps no band records, so it asks as for a stranger -
            // and the server says the stranger greetings while none of the band lines is recorded in her voices (SayKeys)
            if (ScConfig.GreetMoodLines && TrustedBand(npc, player)) return BandRel;
            if (ScRegistry.Ready)
            {
                // round MP1: as above (round MP4: the copy too). Round FV3 (option H3): a guest waiting at your home
                // greets you with a guest's lines
                Prospect pr = ScRegistry.GetProspect(npc.entityId);
                if (pr != null) return WaitsAtHome(pr, npc, player) ? GuestRel : "recruit";
            }
            return "stranger";
        }

        /// <summary>Round FV3 (option H3): Relation's middle part for a guest waiting at the player's home.</summary>
        internal const string GuestRel = "guest";
        /// <summary>
        /// Round FV3 (option H3): GuestKeys' stages - her favor still open, a refused guest (else GuestRel: any guest).
        /// </summary>
        private const string GuestFavor = "favor", GuestRefused = "refused";

        /// <summary>
        /// Round FV3 (option H3): a guest (her yes, or a refused one who stays) waits at this player's home - not one
        /// coming along with a player or hired, standing inside the home's claim of this player's community (the
        /// server: hers, never another community's player). A client reads its copy (its own community's prospects
        /// only).
        /// </summary>
        private static bool WaitsAtHome(Prospect p, EntityAlive npc, EntityPlayer player)
        {
            if (p.Stage != VisitStage.Guest && p.Stage != VisitStage.Refused) return false;
            if (ScVisit.IsEscortBody(npc) || ScCommunity.HiredBy(npc) > 0) return false;
            try
            {
                if (ScRegistry.Loaded && p.CommunityId != ScPlayers.CommunityOf(player)) return false;
                using (ScRegistry.Use(player)) return ScZone.HasHome && ScZone.Contains(npc.GetBlockPosition());
            }
            catch (Exception e)
            {
                ScLog.Once("greet-guest-home", e);
                return false;
            }
        }

        /// <summary>
        /// Round FV3 (option H3): which of a guest's lines fit her now - her favor open, refused, or any guest.
        /// </summary>
        private static string GuestStage(EntityAlive npc)
        {
            Prospect p = npc != null && ScRegistry.Ready ? ScRegistry.GetProspect(npc.entityId) : null;
            if (p == null) return GuestRel;
            if (p.Stage == VisitStage.Refused) return GuestRefused;
            return p.Favour != FavourKind.None && !p.Done ? GuestFavor : GuestRel;
        }

        /// <summary>
        /// Round FV3 (option H3): a guest's own lines (greet.recruit tagged guest) for her stage - a line tagged favor
        /// only while her favor is open, one tagged refused only from a refused guest. Cached per stage; never change
        /// the list.
        /// </summary>
        private static List<string> GuestKeys(string stage)
        {
            PoolKey q = new PoolKey("greet.recruit", GuestOwn, false, true, MomentGreet, GuestRel, stage);
            List<string> list;
            if (TryCached(q, out list)) return list;
            list = new List<string>();
            foreach (string k in Pool("greet.recruit", MoodAll, false, true, MomentGreet, GuestRel, null))
            {
                if (ScBarks.HasTag(k, GuestFavor) && stage != GuestFavor) continue;
                if (ScBarks.HasTag(k, GuestRefused) && stage != GuestRefused) continue;
                list.Add(k);
            }
            pools[q] = list;
            return list;
        }

        /// <summary>
        /// Round FV3 (option H3): a guest's every possible greeting - her own and the prospect greetings (the checks
        /// only).
        /// </summary>
        private static List<string> GuestAndRecruitGreets(string stage)
        {
            PoolKey q = new PoolKey(GuestRel, GuestUnion, false, true, MomentGreet, null, stage);
            List<string> list;
            if (TryCached(q, out list)) return list;
            list = new List<string>(GuestKeys(stage));
            list.AddRange(Pool("greet.recruit", MoodAll, false, true, MomentGreet, null, null));
            pools[q] = list;
            return list;
        }

        /// <summary>Round vo11: Relation's middle part for another community's member greeting an outsider (the visitor lines).</summary>
        internal const string Visitor = "visitor";
        /// <summary>Round vo11: Relation's middle part for one of a drifter band that trusts the player's community.</summary>
        internal const string BandRel = "band";
        /// <summary>Round MIL6: Relation's middle part for one of a GRANITE patrol's soldiers (sol.patrolgreet: one greets for the patrol).</summary>
        internal const string PatrolRel = "patrol";

        /// <summary>
        /// Round vo11: one of a drifter band (alive, not raiders) whose trust toward this player's community is won (ScBands'
        /// "trusted": its Trust above 0, read in the player's scope). Server only (false on a client: no band records).
        /// </summary>
        private static bool TrustedBand(EntityAlive npc, EntityPlayer player)
        {
            if (!ScRegistry.Loaded || !ScBands.IsBandNpc(npc)) return false;
            BandPerson p = ScBands.PersonOf(npc);
            Band b = p != null && p.Alive ? ScBands.ById(p.BandId) : null;
            if (b == null || b.IsRaiders) return false;
            using (ScRegistry.Use(player)) return b.Trust > 0;
        }

        /// <summary>Round vo11 (U3's rule): the relations whose "meet" greeting one stranger says for a group - strangers and a band.</summary>
        private static bool GroupRel(string rel)
        {
            return rel == "stranger" || rel == BandRel || rel == PatrolRel;      // round MIL6
        }

        /// <summary>
        /// Patches_VoiceControl's TriggerProactiveGreeting prefix: SC greets this survivor itself (they are one of the
        /// community's, SC greets for their relation and their voice has a clip of it), so Voice Control's greeting is skipped.
        /// Round m1w (P4): with ScGreetingsOwnAll, also the deliberate silences - someone SC greets for nobody (Relation null: a
        /// stand-in, someone hostile to you, a missing enclave person) and a member away with no line that fits away. Review fix
        /// 4: a greeting SC has but has no recording of is Voice Control's, as before.
        /// </summary>
        public static bool OwnsGreeting(EntityAlive npc, EntityPlayer player)
        {
            if (npc == null || !ScXnpc.IsSurvivorBody(npc)) return false;
            // round PT1: a member who joined lately greets nobody - Voice Control neither (with ScGreetings off too: the misplaced
            // hello right after "Join us" is the same)
            if (JoinQuiet(npc)) return true;
            if (!ScConfig.ScGreetings) return false;
            // round MP4: on a client SC greets only through the server - a server without SC (or another protocol) never does,
            // so Voice Control greets as before; with it, the server greets this player by the facts Relation reads here
            if (ScNet.IsClient && (!ScNet.ServerMatches || !ScRegistry.Ready)) return false;
            string rel = Relation(npc, player);
            // round TG1: someone who met this player lately says nothing as they come near - Voice Control's greeting stays
            // quiet too (it would be the same misplaced hello)
            bool offered;
            if (MetOf(rel, npc, player, out offered) == ScMet.Recent) return true;
            if (ScConfig.ScGreetingsOwnAll)
            {
                // round m1w (P4): deliberate silence (with the switch off Relation is null for these too, and Voice Control greets)
                if (rel == null) return true;
                List<string> keys = GreetKeys(rel, npc, player);     // round vo11: the same pool the greeting is said from
                if (keys.Count == 0) return true;              // a member away: no member line fits away from home
                return ScBarks.HasAnyClip(npc, keys);
            }
            return rel != null && ScBarks.HasAnyClip(npc, GreetKeys(rel, npc, player));
        }

        /// <summary>Round m1w: Relation's middle part for a member away from home (ScGreetingsOwnAll).</summary>
        private const string Away = "away";

        /// <summary>
        /// Round m1w (the user's call on the m1w review): the member greetings that only make sense at home - "Good to see you
        /// back in one piece.", "Walls are holding. Mostly.", "There's coffee. Well, there's hot water.", "Welcome home,
        /// boss.", "Any luck out there?". A member away from home never says them; a new greet.member line is taken to fit
        /// anywhere until it is listed here.
        /// </summary>
        private static readonly HashSet<string> HomeOnly = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "greet.member.1", "greet.member.3", "greet.member.4", "greet.member.5", "greet.member.6"
        };

        /// <summary>The greeting family a relation draws from (a member away draws from the members'; round vo11: a visitor from the strangers', a band from the prospects').</summary>
        private static string GreetFamily(string rel)
        {
            if (rel == PatrolRel) return ScMilPatrol.Greet;           // round MIL6
            if (rel == Visitor) return "greet.stranger";
            if (rel == BandRel || rel == GuestRel) return "greet.recruit";     // round FV3 (option H3): a guest's too
            return "greet." + (rel == Away ? "member" : rel);
        }

        /// <summary>
        /// The greeting lines a relation may say: its family's; round m1w: for a member away from home, the member lines that
        /// fit anywhere (HomeOnly left out) - empty when none is left, and then they say nothing. Round vo11: vo10's rule, used
        /// with GreetMoodLines off (and for followers); GreetKeys(rel, npc, player) is the round's.
        /// </summary>
        internal static List<string> GreetKeys(string rel)
        {
            // round vo11 (review): never this round's lines (ScBarks.IsHello: they joined the greet families), so GreetMoodLines
            // off really is vo10's greetings; cached per relation (Legacy) like the round's pools
            if (rel == null) return NoKeys;
            PoolKey q = new PoolKey(GreetFamily(rel), Legacy, rel == Away, false, null, null, null);
            List<string> keys;
            if (TryCached(q, out keys)) return keys;
            keys = new List<string>();
            foreach (string k in ScBarks.KeysOf(q.Family))
                if (!Retired.Contains(k) && !ScBarks.IsHello(k) && (rel != Away || !HomeOnly.Contains(k))) keys.Add(k);
            pools[q] = keys;
            return keys;
        }

        /// <summary>
        /// Round fx1 (2026-11-19, the user's call): greetings that stay recorded (in all 16 voices, so the clip check still
        /// passes) but are never said. "I keep hearing good things about your place." (greet.recruit.3): a prospect has no
        /// way to have heard of the place, and it played at any morale.
        /// </summary>
        private static readonly HashSet<string> Retired = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "greet.recruit.3"
        };

        // round vo11 (review): HasRetired went with the cached vo10 rule (GreetKeys(rel) filters Retired itself)

        // ------------------------------------------------------------------ round vo11: the pools ----

        /// <summary>Round vo11: Pool's mood masks - the mood tags that pass (a line with no mood tag is "any").</summary>
        internal const int MoodUp = 1, MoodAny = 2, MoodLow = 4, MoodAll = 7;
        /// <summary>Round vo11: Pool's moments for the families that tell them apart (stranger, prospect): a greeting or a talk opener.</summary>
        internal const string MomentGreet = "greet", MomentTalk = "talk";

        private static readonly List<string> NoKeys = new List<string>();

        /// <summary>Round vo11: a line's mood (ScBarks.TagsOf): up, low, else any.</summary>
        private static int MoodOf(string key)
        {
            if (ScBarks.HasTag(key, "up")) return MoodUp;
            if (ScBarks.HasTag(key, "low")) return MoodLow;
            return MoodAny;
        }

        /// <summary>Round vo11: the mood mask of a member's greetings at this band (ScMorale.GreetBand): Steady up + any; Uneasy (and Breaking, away from home) any + low.</summary>
        private static int GreetMoods(int band)
        {
            return band == ScMorale.BandSteady ? MoodUp | MoodAny : MoodAny | MoodLow;
        }

        /// <summary>
        /// Round vo11: the lines of a family that fit, in order, cached per query (never change
        /// the list). moods: the mood tags that pass (MoodUp | MoodAny | MoodLow). away: none of the home or back lines. back:
        /// the back lines may play. moment: MomentGreet (tagged greet, or neither greet nor talk) or MomentTalk (tagged talk) for
        /// the stranger and prospect families, null for any. need: a tag every line must carry (visitor, band), or null.
        /// standing: an enclave standing - a line tagged with standings must name it - or null for every standing. A retired
        /// line never.
        /// </summary>
        internal static List<string> Pool(string family, int moods, bool away, bool back, string moment, string need, string standing)
        {
            // round vo11 (review): a struct key - no string is built per call (TickGreetings asks twice a second per candidate)
            PoolKey q = new PoolKey(family, moods, away, back, moment, need, standing);
            List<string> list;
            if (TryCached(q, out list)) return list;
            list = new List<string>();
            foreach (string k in ScBarks.KeysOf(family))
            {
                if (Retired.Contains(k) || (MoodOf(k) & moods) == 0) continue;
                bool isBack = ScBarks.HasTag(k, "back"), isHome = isBack || ScBarks.HasTag(k, "home");   // back implies home
                if ((away && isHome) || (!back && isBack)) continue;
                if (moment != null)
                {
                    bool g = ScBarks.HasTag(k, MomentGreet), t = ScBarks.HasTag(k, MomentTalk);
                    if (moment == MomentTalk ? !t : !(g || !t)) continue;
                }
                if (need != null && !ScBarks.HasTag(k, need)) continue;
                if (need != GuestRel && ScBarks.HasTag(k, GuestRel)) continue;     // round FV3 (option H3): a guest's lines are hers alone
                if (standing != null && (ScBarks.HasTag(k, "neutral") || ScBarks.HasTag(k, "friendly") || ScBarks.HasTag(k, "allied"))
                    && !ScBarks.HasTag(k, standing)) continue;
                list.Add(k);
            }
            pools[q] = list;
            return list;
        }

        /// <summary>Round vo11 (review): Pool's moods value for the vo10 rule's lists (GreetKeys(rel)).</summary>
        private const int Legacy = -1;
        /// <summary>Round vo11 (review): BandAndStrangerGreets' moods value.</summary>
        private const int BandUnion = -2;
        /// <summary>Round FV3 (option H3): GuestKeys' and GuestAndRecruitGreets' moods values.</summary>
        private const int GuestOwn = -3, GuestUnion = -4;

        /// <summary>Round vo11 (review): a pool's query, as a dictionary key (no string built per call).</summary>
        private struct PoolKey : IEquatable<PoolKey>
        {
            public readonly string Family, Moment, Need, Standing;
            public readonly int Moods;
            public readonly bool Away, Back;

            public PoolKey(string family, int moods, bool away, bool back, string moment, string need, string standing)
            {
                Family = family;
                Moods = moods;
                Away = away;
                Back = back;
                Moment = moment;
                Need = need;
                Standing = standing;
            }

            public bool Equals(PoolKey o)
            {
                return Moods == o.Moods && Away == o.Away && Back == o.Back && string.Equals(Family, o.Family, StringComparison.Ordinal)
                       && string.Equals(Moment, o.Moment, StringComparison.Ordinal) && string.Equals(Need, o.Need, StringComparison.Ordinal)
                       && string.Equals(Standing, o.Standing, StringComparison.Ordinal);
            }

            public override bool Equals(object obj) { return obj is PoolKey && Equals((PoolKey)obj); }

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = Family != null ? StringComparer.Ordinal.GetHashCode(Family) : 0;
                    h = h * 31 + Moods;
                    h = h * 31 + (Away ? 1 : 0) + (Back ? 2 : 0);
                    h = h * 31 + (Moment != null ? StringComparer.Ordinal.GetHashCode(Moment) : 0);
                    h = h * 31 + (Need != null ? StringComparer.Ordinal.GetHashCode(Need) : 0);
                    h = h * 31 + (Standing != null ? StringComparer.Ordinal.GetHashCode(Standing) : 0);
                    return h;
                }
            }
        }

        /// <summary>Round vo11 (review): the pools built so far, by query; started over when ScBarks builds its lines again (Generation).</summary>
        private static readonly Dictionary<PoolKey, List<string>> pools = new Dictionary<PoolKey, List<string>>();
        private static int poolsGeneration = -1;

        /// <summary>Round vo11 (review): a pool built before for this query since the lines were last built.</summary>
        private static bool TryCached(PoolKey q, out List<string> list)
        {
            ScBarks.EnsureBuilt();
            if (poolsGeneration != ScBarks.Generation)
            {
                pools.Clear();
                poolsGeneration = ScBarks.Generation;
            }
            return pools.TryGetValue(q, out list);
        }

        /// <summary>
        /// Round vo11: the greeting lines this survivor may greet this player with - every line the greeting could be said from
        /// (the checks: TickGreetings, OwnsGreeting, sc voice greet; SayKeys narrows it). GreetMoodLines off: vo10's GreetKeys.
        ///  - member / away: by GreetBand (Steady up + any; Uneasy, and Breaking away from home, any + low); away leaves out the
        ///    home and back lines; at home the back lines only while the player's homecoming window is open (BackOpen);
        ///  - stranger / recruit: their greetings (MomentGreet); visitor: the stranger greetings tagged visitor; band: the
        ///    prospect greetings tagged band and the stranger greetings (said while none of hers is recorded); round
        ///    FV3 (option H3) guest: her guest lines for her stage and the prospect greetings (said while none of hers
        ///    is recorded);
        ///  - enclave: by the standing toward this player's community (a client: every standing - the server's to know);
        ///  - follower: all of greet.follower.
        /// Round TG1: a stranger, a prospect and a trusted band by ScMet's gate (MetOf) - never met: the stranger greetings;
        /// met lately: none (empty: she says nothing, and OwnsGreeting keeps Voice Control quiet too); met and apart
        /// ScMetAwayHours or more: a stranger's or prospect's Known lines, a band's own lines as before.
        /// band: the member's GreetBand (-1 for anyone else).
        /// </summary>
        internal static List<string> GreetKeys(string rel, EntityAlive npc, EntityPlayer player)
        {
            int band;
            return GreetKeys(rel, npc, player, out band);
        }

        private static List<string> GreetKeys(string rel, EntityAlive npc, EntityPlayer player, out int band)
        {
            band = -1;
            if (rel == null) return NoKeys;
            if (!ScConfig.GreetMoodLines) return GreetKeys(rel);
            switch (rel)
            {
                case "member":
                case Away:
                {
                    Member m = npc != null && ScRegistry.Ready ? ScRegistry.GetMember(npc.entityId) : null;
                    band = ScMorale.GreetBand(m);
                    bool away = rel == Away;
                    return Pool("greet.member", GreetMoods(band), away, !away && BackOpen(player), null, null, null);
                }
                case "stranger":
                case "recruit":
                {
                    // round TG1 (the bug): a prospect is someone met, not someone greeted as known - never met: the stranger
                    // greetings; met lately: none (she just saw you); met and apart ScMetAwayHours or more: the "you again"
                    // lines (Known), the offer's two only after an offer. Off (ScMetAwayHours 0): as before
                    bool offered;
                    int met = MetOf(rel, npc, player, out offered);
                    if (met == ScMet.Recent) return NoKeys;
                    if (met == ScMet.Back) return Known(MomentGreet, offered);
                    if (met == ScMet.Never || rel == "stranger") return Pool("greet.stranger", MoodAll, false, true, MomentGreet, null, null);
                    return Pool("greet.recruit", MoodAll, false, true, MomentGreet, null, null);
                }
                case Visitor: return Pool("greet.stranger", MoodAll, false, true, MomentGreet, Visitor, null);
                case BandRel:
                {
                    // round TG1: a trusted band's person by the same gate, met counted per band (ScMet)
                    bool offered;
                    int met = MetOf(rel, npc, player, out offered);
                    if (met == ScMet.Recent) return NoKeys;
                    if (met == ScMet.Never) return Pool("greet.stranger", MoodAll, false, true, MomentGreet, null, null);
                    return BandAndStrangerGreets();
                }
                case GuestRel: return GuestAndRecruitGreets(GuestStage(npc));      // round FV3 (option H3)
                case "enclave": return Pool("greet.enclave", MoodAll, false, true, null, null, StandingOf(npc, player));
            }
            return GreetKeys(rel);
        }

        /// <summary>
        /// Round vo11: the lines this greeting is said from - GreetKeys', except that a member at Uneasy (or Breaking, away)
        /// greets GreetLowShare of the time from the low lines and otherwise from the any lines (Half), and a trusted band
        /// from its own lines while one of them is recorded in her voices, else the stranger greetings.
        /// </summary>
        private static List<string> SayKeys(string rel, EntityAlive npc, EntityPlayer player, out int band)
        {
            List<string> all = GreetKeys(rel, npc, player, out band);
            if (!ScConfig.GreetMoodLines || all.Count == 0) return all;
            bool offeredBand;
            if (rel == BandRel && MetOf(rel, npc, player, out offeredBand) == ScMet.Never) return all;     // round TG1: the stranger greetings
            if (rel == BandRel)
            {
                List<string> own = Pool("greet.recruit", MoodAll, false, true, MomentGreet, BandRel, null);
                List<string> strangers = Pool("greet.stranger", MoodAll, false, true, MomentGreet, null, null);
                if (ScBarks.HasAnyClip(npc, own) || !ScBarks.HasAnyClip(npc, strangers)) return own;
                return strangers;
            }
            if (rel == GuestRel)
            {
                // round FV3 (option H3): a guest's own lines while one is recorded in her voices (VoiceBarkDebug:
                // always, so the captions show before the recordings), else the prospect greetings as before
                List<string> own = GuestKeys(GuestStage(npc));
                List<string> prospect = Pool("greet.recruit", MoodAll, false, true, MomentGreet, null, null);
                if (own.Count > 0 && (ScConfig.VoiceBarkDebug || ScBarks.HasAnyClip(npc, own) || !ScBarks.HasAnyClip(npc, prospect))) return own;
                return prospect;
            }
            if ((rel == "member" || rel == Away) && band != ScMorale.BandSteady)
            {
                bool away = rel == Away, back = !away && BackOpen(player);
                return Half(npc, Pool("greet.member", MoodLow, away, back, null, null, null), Pool("greet.member", MoodAny, away, back, null, null, null));
            }
            return all;
        }

        /// <summary>
        /// Round vo11 (the user's decision 3): the subdued half with GreetLowShare, else the other; the half rolled with no
        /// recording in any of her voices gives way to the other (with neither recorded, the rolled one: VoiceBarkDebug shows
        /// a silent line, else nothing is said). Greetings and ScOpeners' openers.
        /// </summary>
        internal static List<string> Half(EntityAlive npc, List<string> low, List<string> any)
        {
            bool lowFirst = rnd.NextDouble() < ScConfig.GreetLowShare;
            List<string> first = lowFirst ? low : any, second = lowFirst ? any : low;
            if (first.Count == 0) return second;
            if (second.Count == 0 || ScBarks.HasAnyClip(npc, first)) return first;
            return ScBarks.HasAnyClip(npc, second) ? second : first;
        }

        /// <summary>Round vo11: a trusted band's every possible greeting - its own (prospect lines tagged band) and the stranger greetings (the checks only).</summary>
        private static List<string> BandAndStrangerGreets()
        {
            PoolKey q = new PoolKey(BandRel, BandUnion, false, true, MomentGreet, null, null);
            List<string> list;
            if (TryCached(q, out list)) return list;
            list = new List<string>(Pool("greet.recruit", MoodAll, false, true, MomentGreet, BandRel, null));
            list.AddRange(Pool("greet.stranger", MoodAll, false, true, MomentGreet, null, null));
            pools[q] = list;
            return list;
        }

        // ------------------------------------------------------------------ round TG1: met or not ----

        /// <summary>Round TG1: Known's moods values (Pool's cache keys).</summary>
        private const int KnownPlain = -5, KnownOffer = -6;
        /// <summary>Round TG1: the tag of the prospect lines that speak of an offer ("Still thinking about that offer?", "Come to talk about joining up?").</summary>
        internal const string OfferTag = "offer";

        /// <summary>
        /// Round TG1: ScMet's gate for a stranger, a prospect (not a guest waiting at the home: GuestRel keeps its lines) or a
        /// trusted band's person - ScMet.Off for anyone else, with GreetMoodLines off, or where it cannot tell.
        /// </summary>
        internal static int MetOf(string rel, EntityAlive npc, EntityPlayer player, out bool offered)
        {
            offered = false;
            if (!ScConfig.GreetMoodLines || (rel != "stranger" && rel != "recruit" && rel != BandRel)) return ScMet.Off;
            return ScMet.State(npc, player, out offered);
        }

        /// <summary>
        /// Round TG1: the prospect lines of someone met before and back after a while (moment: MomentGreet or MomentTalk) - the
        /// lines tagged offer only when the player made her an offer once (offered). Guests' lines never (Pool).
        /// </summary>
        internal static List<string> Known(string moment, bool offered)
        {
            PoolKey q = new PoolKey("greet.recruit", offered ? KnownOffer : KnownPlain, false, true, moment, null, null);
            List<string> list;
            if (TryCached(q, out list)) return list;
            list = new List<string>();
            foreach (string k in Pool("greet.recruit", MoodAll, false, true, moment, null, null))
                if (offered || !ScBarks.HasTag(k, OfferTag)) list.Add(k);
            pools[q] = list;
            return list;
        }

        /// <summary>
        /// Round vo11 (the user's decision 11): the standing of this enclave person's group toward the player's community
        /// (neutral, friendly, allied), or null - on a client, which keeps no enclave people (every standing: the server
        /// greets by it), or for someone whose group is gone.
        /// </summary>
        internal static string StandingOf(EntityAlive npc, EntityPlayer player)
        {
            if (!ScRegistry.Loaded || npc == null) return null;
            Enclave e = ScEnclavePeople.EnclaveOf(ScEnclavePeople.PersonOf(npc));
            if (e == null) return null;
            using (ScRegistry.Use(player)) return ScEnclaves.StandingKey(e);
        }

        // ------------------------------------------------------------------ round vo11: the homecoming window ----

        /// <summary>Round vo11: one player's homecoming tracker - inside their home zone at the last look, since when outside, and when they came home.</summary>
        private sealed class HomeTrack
        {
            public bool Inside;
            public float OutSince = -1f, BackAt;
            /// <summary>Round GS1: when they last came home after ScGreetAwaySeconds away - never set by a fresh join (the
            /// gestures' homecoming).</summary>
            public float ReturnAt = -999999f;
            /// <summary>Round GS1: the count of those homecomings - ScGestures tells one from the next by it (a pause shifts
            /// ReturnAt).</summary>
            public int Returns;
        }

        /// <summary>Round vo11: the homecoming trackers, by player entity id (server; per session).</summary>
        private static readonly Dictionary<int, HomeTrack> homes = new Dictionary<int, HomeTrack>();

        /// <summary>
        /// Round vo11 (the user's decision 7), server, every greeting tick for every listening player:
        /// "came home" is back inside their own community's home zone (ScZone.Contains under ScRegistry.Use(player), as the
        /// Facilities tab's PlayerAtHome) after at least ScGreetAwaySeconds outside it, or the first look at a player who just
        /// joined. The back lines play only within ScGreetBackSeconds of that (BackOpen).
        /// </summary>
        private static void TrackHome(EntityPlayer p, float now)
        {
            // round GS1: the gestures' too
            if (p == null || !((ScConfig.GreetMoodLines && ScConfig.ScGreetBackRule) || GesturesTrackHome)) return;
            bool inside;
            using (ScRegistry.Use(p)) inside = ScZone.HasHome && ScZone.Contains(p.GetBlockPosition());
            HomeTrack t;
            if (!homes.TryGetValue(p.entityId, out t))
            {
                homes[p.entityId] = new HomeTrack { Inside = inside, OutSince = inside ? -1f : now, BackAt = now };   // just joined
                return;
            }
            if (inside == t.Inside) return;
            t.Inside = inside;
            if (!inside)
            {
                t.OutSince = now;
                return;
            }
            if (t.OutSince >= 0f && now - t.OutSince >= ScConfig.ScGreetAwaySeconds)
            {
                t.BackAt = now;
                t.ReturnAt = now;                                    // round GS1: a real homecoming (a fresh join is not one)
                t.Returns++;
                // round GS1 (review NIT): it runs for the back lines, the gestures' homecoming, or both - the line says which
                bool lines = ScConfig.GreetMoodLines && ScConfig.ScGreetBackRule;
                ScLog.Verbose("greetings: " + (p is EntityPlayerLocal ? "you" : p.PlayerDisplayName) + " came home after " + (now - t.OutSince).ToString("0")
                              + " s away - " + (lines ? "the \"you came back\" lines" : "") + (lines && GesturesTrackHome ? " and " : "")
                              + (GesturesTrackHome ? "the homecoming gestures" : "") + " for " + ScConfig.ScGreetBackSeconds.ToString("0") + " s");
            }
        }

        /// <summary>
        /// Round vo11: the "you came back" lines may play for this player now - their homecoming window is open, the rule is off,
        /// or this is a client (the window is the server's: OwnsGreeting asks with every line).
        /// </summary>
        internal static bool BackOpen(EntityPlayer p)
        {
            if (!ScConfig.GreetMoodLines || !ScConfig.ScGreetBackRule || ScNet.IsClient) return true;
            HomeTrack t;
            if (p == null || !homes.TryGetValue(p.entityId, out t)) return true;     // not looked at yet: as just joined
            return Time.unscaledTime - t.BackAt < ScConfig.ScGreetBackSeconds;
        }

        /// <summary>
        /// Round GS1 (ScGestures, server): this player came home - back after ScGreetAwaySeconds or more away, not a fresh join
        /// - within ScGreetBackSeconds (real seconds). returnNo: which homecoming (it tells one from the next; a pause shifts the
        /// time, not the number).
        /// </summary>
        internal static bool Homecoming(EntityPlayer p, out int returnNo)
        {
            returnNo = 0;
            HomeTrack t;
            if (p == null || !homes.TryGetValue(p.entityId, out t) || t.ReturnAt <= -900000f) return false;
            returnNo = t.Returns;
            return Time.unscaledTime - t.ReturnAt < ScConfig.ScGreetBackSeconds;
        }

        /// <summary>Round GS1: the gestures' homecoming needs the tracker (ScGestures.TracksHome; false on the 3.2
        /// build).</summary>
        private static bool GesturesTrackHome
        {
#if SC_V34
            get { return ScGestures.TracksHome; }
#else
            get { return false; }
#endif
        }

        /// <summary>Round vo11: the homecoming window's state for sc voice hello / greet - open with N s left, closed, or off.</summary>
        private static string BackWord(EntityPlayer p)
        {
            if (!ScConfig.GreetMoodLines || !ScConfig.ScGreetBackRule) return "the homecoming rule is off";
            if (ScNet.IsClient) return "the homecoming window is the server's";
            HomeTrack t;
            if (p == null || !homes.TryGetValue(p.entityId, out t)) return "homecoming window open (not looked at yet)";
            float left = ScConfig.ScGreetBackSeconds - (Time.unscaledTime - t.BackAt);
            return left > 0f ? "homecoming window open, " + left.ToString("0") + " s left" : "homecoming window closed (" + (t.Inside ? "at home" : "away from home") + ")";
        }

        /// <summary>Round vo11 (review): a player left (ModEvents.PlayerDisconnected): their homecoming tracker goes; a rejoin counts as a fresh join.</summary>
        internal static void ForgetPlayer(int entityId)
        {
            homes.Remove(entityId);
#if SC_V34
            ScGestures.ForgetPlayer(entityId);                         // round GS1
#endif
        }

        /// <summary>Round vo11: sc voice hello back on|off (a test aid): the player just came home, or their window closes now.</summary>
        internal static string SetBack(EntityPlayer p, bool open)
        {
            if (p == null) return "no player";
            if (!ScCommunity.IsHost) return "the homecoming window is the server's";
            HomeTrack t;
            if (!homes.TryGetValue(p.entityId, out t)) homes[p.entityId] = t = new HomeTrack();
            t.BackAt = open ? Time.unscaledTime : -999999f;
            t.ReturnAt = t.BackAt;                                       // round GS1: a homecoming for the gestures too
            if (open) t.Returns++;
            return BackWord(p);
        }

        private static void TickGreetings(World w, EntityPlayer lp, float now)     // round MP4: any player (was the host's own)
        {
            // round MP4: one greeting at a time per player, and the gap after a chatter line for everyone (the old shared
            // lastSpoke: in single player the later of the two is the same moment)
            float greeted;
            if (!greetedPlayer.TryGetValue(lp.entityId, out greeted)) greeted = -999f;
            if (now - Math.Max(greeted, lastChatter) < ScConfig.ScGreetGapSeconds) return;
            string pk = PlayerKey(lp);
            int day = ScCommunity.Today;
            float meet2 = ScConfig.ScGreetMeetRange * ScConfig.ScGreetMeetRange;
            float walk2 = ScConfig.ScGreetWalkUpRange * ScConfig.ScGreetWalkUpRange;
            EntityAlive best = null;
            string bestRel = null, bestHow = null;
            float bestSq = float.MaxValue;
            List<Entity> list = w.Entities.list;
            for (int i = 0; i < list.Count; i++)
            {
                EntityAlive npc = list[i] as EntityAliveSDXV4;
                if (npc == null) continue;
                float sq = (npc.position - lp.position).sqrMagnitude;
                if (sq > meet2 || npc.IsDead() || !ScXnpc.IsSurvivorBody(npc)) continue;
                if (JoinQuiet(npc)) continue;                         // round PT1: she joined lately - quiet for GreetJoinQuietSeconds
#if SC_V34
                if (ScDowned.IsDown(npc)) continue;     // round U2: no greeting from a downed member
#endif
                // round N35 (P9, the audit's X4): nobody greets mid-trip - not while she or you sit in a vehicle (Voice Control
                // 3.5.00 stops its own greetings for a riding hire). A walk-up and a meet alike: the day's meet simply waits for
                // the ride to end
                if (npc.AttachedToEntity != null || lp.AttachedToEntity != null) continue;
                // the cheap tests first: a walk-up (close, looked at, not greeted lately) or a meet still due today
                float at;
                int d;
                string who = pk + PersonKey(npc);                    // round MP4: this player's memory
                bool walkUp = sq <= walk2 && (!greetedAt.TryGetValue(who, out at) || now - at >= ScConfig.ScGreetWalkUpSeconds) && LooksAt(lp, npc);
                bool meetDue = !walkUp && (!metDay.TryGetValue(who, out d) || d != day);
                if (!walkUp && !meetDue) continue;
                // a walk-up wins over a meet; then the nearest
                if (best != null && bestHow == "walk-up" && !walkUp) continue;
                if (best != null && (bestHow == "walk-up") == walkUp && sq >= bestSq) continue;
                string rel = Relation(npc, lp);
                if (rel == null || ScVoice.Holds(npc) || ScVoice.Busy(npc) || ScCommunity.LiveFoe(npc, FightRange) != null) continue;
#if SC_V34
                if (!walkUp && GroupRel(rel) && StrangerGroupQuiet(npc, lp, now)) continue;   // round U3: one stranger greets a group (round vo11: a band too)
#endif
                List<string> pool = GreetKeys(rel, npc, lp);
                if (pool.Count == 0) continue;                        // round TG1: met lately (ScMet) - nothing to say
                if (!ScConfig.VoiceBarkDebug && !ScBarks.HasAnyClip(npc, pool)) continue;   // round vo11: her pool
                if (!Sees(w, lp, npc)) continue;                      // the raycast last (a walk-up too: N4, not through a wall)
                string how = walkUp ? "walk-up" : "meet";
                best = npc;
                bestRel = rel;
                bestHow = how;
                bestSq = sq;
            }
            if (best == null) return;
            if (Greet(best, lp, bestRel, bestHow))
            {
                metDay[pk + PersonKey(best)] = day;                  // round MP4: this player's memory
#if SC_V34
                if (GroupRel(bestRel) && bestHow == "meet") MetWithGroup(w, best, lp, day, now);   // round U3 (round vo11: a band too)
#endif
            }
        }

#if SC_V34
        // ---- round U3: one stranger greets a group (Voice Control 3.4.06's "one greeting per group", for SC's own greetings) ----

        /// <summary>Round MP4: where and when a stranger last greeted a player on a "meet", and which player (entity id).</summary>
        private struct StrangerGreet
        {
            public Vector3 At;
            public float When;
            public int Player;
        }

        /// <summary>Where and when a stranger last greeted you on a "meet" (real time): the group's quiet window. Round MP4: per player.</summary>
        private static readonly List<StrangerGreet> strangerGreets = new List<StrangerGreet>();
        /// <summary>Voice Control's GreetGroupQuietSeconds: a stranger who comes along later greets once this has passed.</summary>
        private const float GroupQuietSeconds = 120f;

        /// <summary>
        /// A stranger's "meet" greeting is held while another stranger greeted you within ScGreetGroupRange of them in the last
        /// GroupQuietSeconds (ScGreetOnePerGroup). A walk-up greeting (you look at them up close) is never held. Round MP4: you -
        /// the player this greeting would be for.
        /// </summary>
        private static bool StrangerGroupQuiet(EntityAlive npc, EntityPlayer lp, float now)
        {
            if (!ScConfig.ScGreetOnePerGroup || strangerGreets.Count == 0) return false;
            float r2 = ScConfig.ScGreetGroupRange * ScConfig.ScGreetGroupRange;
            for (int i = strangerGreets.Count - 1; i >= 0; i--)
            {
                if (now - strangerGreets[i].When >= GroupQuietSeconds) { strangerGreets.RemoveAt(i); continue; }
                if (strangerGreets[i].Player == lp.entityId && (strangerGreets[i].At - npc.position).sqrMagnitude <= r2) return true;
            }
            return false;
        }

        /// <summary>
        /// A stranger greeted you on a "meet": every other stranger of the group (a survivor body within ScGreetGroupRange of
        /// them, a stranger to you) counts as met today too, so they do not greet you one after another. Round MP4: you - the
        /// player greeted (their own memory).
        /// </summary>
        private static void MetWithGroup(World w, EntityAlive greeter, EntityPlayer lp, int day, float now)
        {
            if (!ScConfig.ScGreetOnePerGroup) return;
            strangerGreets.Add(new StrangerGreet { At = greeter.position, When = now, Player = lp.entityId });
            float r2 = ScConfig.ScGreetGroupRange * ScConfig.ScGreetGroupRange;
            List<Entity> list = w.Entities.list;
            string pk = PlayerKey(lp);
            int n = 0;
            for (int i = 0; i < list.Count; i++)
            {
                EntityAlive e = list[i] as EntityAliveSDXV4;
                if (e == null || e == greeter || e.IsDead() || (e.position - greeter.position).sqrMagnitude > r2 || !ScXnpc.IsSurvivorBody(e)) continue;
                if (!GroupRel(Relation(e, lp))) continue;             // round vo11: a trusted band's people too
                metDay[pk + PersonKey(e)] = day;
                n++;
            }
            if (n > 0) ScLog.Verbose("greetings: " + ScCommunity.DisplayName(greeter) + " greeted " + (lp is EntityPlayerLocal ? "you" : lp.PlayerDisplayName) + " for a group of " + (n + 1) + " strangers");
        }
#endif

        /// <summary>
        /// Who the greeting memory is about (the V2 review's N1): a member by name (a re-created member's body has a new
        /// entity id), one of an enclave's people by their person id, anyone else by entity id.
        /// </summary>
        private static string PersonKey(EntityAlive npc)
        {
            Member m = ScRegistry.GetMember(npc.entityId);
            if (m != null && !string.IsNullOrEmpty(m.Name)) return "m:" + m.Name;
            if (ScEnclavePeople.IsEnclaveNpc(npc))
            {
                EncPerson p = ScEnclavePeople.PersonOf(npc);
                if (p != null) return "enc:" + p.Id;
            }
            if (ScMilitary.IsPatrolBody(npc))             // round MIL6: a patrol's soldier by the person, whichever body
            {
                BandPerson bp = ScBands.PersonOf(npc);
                if (bp != null) return "pt:" + bp.Id;
            }
            return "e:" + npc.entityId;
        }

        /// <summary>Round MP4: lp - the player greeted, any player; the line is said for them alone (a remote one's on their machine).</summary>
        private static bool Greet(EntityAlive npc, EntityPlayer lp, string rel, string how)
        {
            // round vo11: said from her pool (SayKeys: the Uneasy half rolled, a band's own lines while recorded); the log names
            // the band a member greets from - "walk-up greeting (member, uneasy): greet.member.26 in <voice>"
            int band;
            List<string> keys = SayKeys(rel, npc, lp, out band);
            string fam = keys.Count > 0 ? ScBarks.FamilyOf(keys[0]) : GreetFamily(rel);
            string why = how + " greeting (" + rel + (band >= 0 ? ", " + ScMoraleVoice.WordOf(band) : "") + ")" + (lp is EntityPlayerLocal ? "" : " to " + lp.PlayerDisplayName);
            bool said = ScBarks.SayFrom(npc, fam, keys, why, true, false, lp, lp);
            if (!said) return false;
            lastGreetFamily = fam;                                       // round vo11
            float now = Time.unscaledTime;
            greetedAt[PlayerKey(lp) + PersonKey(npc)] = now;             // round MP4: this player's memory
            greetedPlayer[lp.entityId] = now;
            lastSpoke = now;
            greetings++;
#if SC_V34
            // round GS1: her gesture with the line - by its band at a homecoming, an enclave's people by their standing
            ScGestures.OnGreeted(npc, lp, rel, band);
#endif
            return true;
        }

        /// <summary>The player looks at the survivor (about 25 degrees either way of their chest). Round MP4: any player (a remote one's look, as the server has it).</summary>
        private static bool LooksAt(EntityPlayer lp, EntityAlive npc)
        {
            Vector3 to = npc.getChestPosition() - lp.getHeadPosition();
            if (to.sqrMagnitude < 0.01f) return true;
            return Vector3.Dot(lp.GetLookVector().normalized, to.normalized) >= LookDot;
        }

        /// <summary>A clear line between the player's head and the survivor's: no block in the way. Round GS1: internal (the
        /// silent wavers).</summary>
        internal static bool Sees(World w, EntityPlayer lp, EntityAlive npc)
        {
            Vector3 from = lp.getHeadPosition(), to = npc.getHeadPosition();
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 1f) return true;
            d /= len;
            // start and stop short of both heads, so neither body is the hit
            var ray = new Ray(from + d * 0.4f, d);
            return !Voxel.Raycast(w, ray, len - 0.8f, false, false);
        }

        // ------------------------------------------------------------------ chatter ----

        private static void TickChatter(World w, float now, bool hostTalk)   // round MP4: near any player (was the host's own)
        {
            // round MP4: nobody alive to hear it (the old early return). Review m2: hostTalk - the host's own talk is open: only
            // remote players count, and nobody near the host speaks (single player: no listener, so no tick, as before)
            if (!AnyListener(hostTalk)) return;
            if (nextChatter < 0f)
            {
                nextChatter = now + ScConfig.ScChatterSeconds * (0.5f + (float)rnd.NextDouble() * 0.5f);   // not right at load
                return;
            }
            if (now < nextChatter) return;
            nextChatter = now + ScConfig.ScChatterSeconds * (0.75f + (float)rnd.NextDouble() * 0.5f);
            if (rnd.NextDouble() > ScConfig.ScChatterChance) return;
            if (now - lastSpoke < Math.Max(4f, ScConfig.ScGreetGapSeconds)) return;   // one speaker at a time
            Candidates(w, null, hostTalk);
            if (pool.Count == 0) return;
            EntityAlive npc = pool[rnd.Next(pool.Count)];
            Chatter(npc);
        }

        /// <summary>Round MP4: a living player who hears SC's lines is on the server (the host's own, or a remote one with SC).</summary>
        private static bool AnyListener(bool remoteOnly)
        {
            List<EntityPlayer> all = ScPlayers.All;
            for (int i = 0; i < all.Count; i++) if (Listens(all[i]) && !(remoteOnly && all[i] is EntityPlayerLocal)) return true;
            return false;
        }

        /// <summary>Round MP4: within ScChatterRange (squared: r2) of near, or with near null of any living player who hears SC's lines.</summary>
        private static bool Near(Vector3 pos, EntityPlayer near, float r2, bool hostTalk = false)
        {
            if (near != null) return (pos - near.position).sqrMagnitude <= r2;
            List<EntityPlayer> all = ScPlayers.All;
            bool any = false;
            for (int i = 0; i < all.Count; i++)
            {
                EntityPlayer p = all[i];
                if (!Listens(p) || (pos - p.position).sqrMagnitude > r2) continue;
                if (hostTalk && p is EntityPlayerLocal) return false;     // review m2: not within earshot of the host's open talk
                any = true;
            }
            return any;
        }

        /// <summary>
        /// Residents at home within ScChatterRange of the player who could say a chatter line now. Round MP4: lp null - of any
        /// living player (the line is heard by everyone in earshot); else of that one (the console's sender).
        /// </summary>
        private static void Candidates(World w, EntityPlayer lp, bool hostTalk = false)
        {
            pool.Clear();
            float r2 = ScConfig.ScChatterRange * ScConfig.ScChatterRange;
            foreach (Member m in ScRegistry.Members.Values)
            {
                if (m.Status != MemberStatus.Resident) continue;
                EntityAlive npc = ScCommunity.FindNpc(m.Id);
                if (npc == null || npc.IsDead() || !Near(npc.position, lp, r2, hostTalk) || !ScXnpc.IsSurvivorBody(npc)) continue;
#if SC_V34
                if (ScDowned.IsDown(npc)) continue;     // round U2: no chatter from a downed member
#endif
                if (ScVoice.Holds(npc) || ScVoice.Busy(npc) || ScCommunity.LiveFoe(npc, FightRange) != null) continue;
#if SC_V34
                if (ScSocial.InExchange(npc)) continue;                 // round U3: talking with a neighbor, not to nobody
#endif
                if (!ScConfig.VoiceBarkDebug && !ScBarks.HasClip(npc, "chatter")) continue;
                pool.Add(npc);
            }
        }

        private static bool Chatter(EntityAlive npc)
        {
            string family;
            return Chatter(npc, out family);
        }

        /// <summary>
        /// A chatter line on this resident. Round vo10: while her mood is low, now and then one of the low-morale lines instead
        /// (ScMoraleVoice.ChatterPick: her band, the share, the community's gap; only one she has a recording of) - the same tick,
        /// so the chatter's pace is unchanged. family: the family said (chatter, morale.uneasy, morale.breaking).
        /// </summary>
        private static bool Chatter(EntityAlive npc, out string family)
        {
            List<string> keys;
            string why;
            bool morale = ScMoraleVoice.ChatterPick(npc, out family, out keys, out why);
#if SC_V34
            if (!morale && ScEventStories.Remark(npc))       // round EV1: now and then a remark of their story's
            {
                family = "chatter";
                lastSpoke = lastChatter = Time.unscaledTime;
                chatters++;
                return true;
            }
#endif
            if (!morale) family = "chatter";
            bool said = morale
                ? ScBarks.SayFrom(npc, family, keys, why, true, false, null)          // round vo10: heard by everyone in earshot
                : ScBarks.Say(npc, "chatter", "chatter at home", true, false, null);  // round MP4: heard by everyone in earshot
            if (!said) return false;
            lastSpoke = Time.unscaledTime;
            lastChatter = lastSpoke;                                   // round MP4: every player's greetings keep their gap after it
            chatters++;
#if SC_V34
            // round GS1: 0-XNPCCore's talk gesture (not on a low-morale line)
            if (!morale) ScGestures.OnChatter(npc);
#endif
            if (morale) ScMoraleVoice.NoteLine(npc, ScMoraleVoice.TagChatter);   // round vo10: the community's gap, the counters
            return true;
        }

        // ------------------------------------------------------------------ round vo10: the low-morale lines ----

        /// <summary>
        /// Round vo10: nobody has spoken a greeting or chatter line within the one-speaker gap (max(4 s, ScGreetGapSeconds)), so
        /// a drop line said now does not talk over another speaker (ScMoraleVoice waits for it).
        /// </summary>
        internal static bool QuietNow()
        {
            return Time.unscaledTime - lastSpoke >= Math.Max(4f, ScConfig.ScGreetGapSeconds);
        }

        /// <summary>
        /// Round vo10: a morale line (the drop line, the threat) on this member, heard by everyone in earshot. It counts as the last
        /// line spoken, so no chatter or greeting follows right after it. tag: what it was, for ScMoraleVoice's counters.
        /// </summary>
        internal static bool SayMorale(EntityAlive npc, string family, IList<string> keys, string why, string tag)
        {
            if (npc == null || keys == null || keys.Count == 0) return false;
            if (!ScBarks.SayFrom(npc, family, keys, why, true, false, null)) return false;
            lastSpoke = Time.unscaledTime;
            lastChatter = lastSpoke;
            ScMoraleVoice.NoteLine(npc, tag);
            return true;
        }

        /// <summary>
        /// Round vo13: an activity line (ScActivityVoice: the gym, the range, the latrines) on this member, heard by everyone in
        /// earshot. It counts as the last line spoken, as a morale line does, so no chatter or greeting follows right after it.
        /// </summary>
        internal static bool SayActivity(EntityAlive npc, string family, string why)
        {
            if (npc == null || string.IsNullOrEmpty(family)) return false;
            if (!ScBarks.SayFrom(npc, family, ScBarks.KeysOf(family), why, true, false, null)) return false;
            lastSpoke = Time.unscaledTime;
            lastChatter = lastSpoke;
            return true;
        }

        /// <summary>
        /// Round vo10: this member's body may say one of these keys now - alive, awake, not down, not held by a talk, not already
        /// speaking, not fighting, not in an exchange with a neighbor, with a recording of one of them (VoiceBarkDebug: any) -
        /// and within ScChatterRange of a living player of her community who hears SC's lines (not near the host while the host's
        /// talk is open). sq: the squared distance to the nearest such player.
        /// </summary>
        internal static bool FreeToSpeak(EntityAlive npc, IList<string> keys, out float sq)
        {
            sq = float.MaxValue;
            if (npc == null || npc.IsDead() || !ScXnpc.IsSurvivorBody(npc) || keys == null || keys.Count == 0) return false;
#if SC_V34
            // round vo10 (review): these three compile for game 3.4 only, as in Candidates
            if (ScSleep.IsAsleep(npc) || ScDowned.IsDown(npc) || ScSocial.InExchange(npc)) return false;
#endif
            if (ScVoice.Holds(npc) || ScVoice.Busy(npc) || ScCommunity.LiveFoe(npc, FightRange) != null) return false;
            float r2 = ScConfig.ScChatterRange * ScConfig.ScChatterRange;
            bool hostTalk = ScVoice.TalkOpen;
            // round vo10 (review): only a player of her own community counts as her listener (PerPlayer/PerParty: another
            // community's player must not use up her community's drop line); everyone in earshot still hears it
            int cid = ScGates.MemberCommunityOf(npc);
            List<EntityPlayer> all = ScPlayers.All;
            for (int i = 0; i < all.Count; i++)
            {
                EntityPlayer p = all[i];
                if (!Listens(p)) continue;
                float d = (npc.position - p.position).sqrMagnitude;
                if (d > r2) continue;
                if (hostTalk && p is EntityPlayerLocal) return false;     // not within earshot of the host's open talk (as chatter)
                if (cid >= 0 && ScPlayers.CommunityOf(p) != cid) continue;
                if (d < sq) sq = d;
            }
            if (sq > r2) return false;
            return ScConfig.VoiceBarkDebug || ScBarks.HasAnyClip(npc, keys);
        }

        /// <summary>
        /// Round vo10: the drop line's speaker - of the community in scope's members at home or following, the one nearest a
        /// listening player who is free to say one of these keys (FreeToSpeak), or null.
        /// </summary>
        internal static EntityAlive NearestFree(IList<string> keys)
        {
            EntityAlive best = null;
            float bestSq = float.MaxValue;
            foreach (Member m in ScRegistry.Members.Values)
            {
                if (m.Status != MemberStatus.Resident && m.Status != MemberStatus.Following && m.Status != MemberStatus.PendingStation) continue;
                EntityAlive npc = ScCommunity.FindNpc(m.Id);
                float sq;
                if (npc == null || ScNpc.IsOnMission(npc) || !npc.enabled || !FreeToSpeak(npc, keys, out sq) || sq >= bestSq) continue;
                best = npc;
                bestSq = sq;
            }
            return best;
        }

        // ------------------------------------------------------------------ console ----

        /// <summary>
        /// sc voice greet: this survivor greets the player now (no range, gap or cooldown); what was said, or why not. Round MP4:
        /// lp - the console's sender, any player (a remote one hears it on their own machine).
        /// </summary>
        public static string GreetNow(EntityAlive npc, EntityPlayer lp)
        {
            if (npc == null || lp == null) return "no survivor";
            string who = ScCommunity.DisplayName(npc) + " (" + npc.entityId + ")";
            if (!ScXnpc.IsSurvivorBody(npc)) return who + " is not one of the community's survivors - SC greets only those";
            string rel = Relation(npc, lp);
            if (rel == null) return who + " is no one SC greets for (out of sight on a posting or a hidden run, hostile to you, an outpost stand-in, a missing enclave person, "
                                    + "a member at home at Breaking morale"                                         // round vo10
                                    + (ScConfig.GreetMoodLines ? ", a member following you at Breaking (ScGreetColdFollowers), another community's member (ScGreetVisitors off)" : "")   // round vo11
                                    + (ScConfig.ScGreetingsOwnAll ? ") - they say nothing: SC owns their greeting (ScGreetingsOwnAll)" : ", or a member away) - Voice Control's greeting stays theirs");
            // round vo11: the pool her greeting is drawn from - the band, its size, the homecoming window
            int band;
            List<string> pool = GreetKeys(rel, npc, lp, out band);
            ScBarks.Pick p = ScBarks.Resolve(npc, pool);
            string what = who + " (" + rel + PoolNote(rel, npc, lp, band, pool) + ")";
            if (pool.Count == 0 && rel != Away) return what + ": met you lately - says nothing as you come near (round TG1; sc met <id|name> away <hours> to test the back lines)";
            if (p == null) return what + (rel == Away ? ": no member greeting that fits away from home - silent" : " has no voice");
            if (p.Path == null && !ScConfig.VoiceBarkDebug)
                return what + ": " + GreetFamily(rel) + " has no recording in " + (p.Voice ?? "any voice")
                       + " - silent, and Voice Control greets them as before (VoiceBarkDebug shows a silent one)";
            if (!Greet(npc, lp, rel, "console")) return what + " said nothing (asleep or down?)";
            // round vo11: what was said (SayKeys may draw from one half of the pool, a band from the strangers') - that family's last line
            string key = (lastGreetFamily != null ? ScBarks.LastOf(lastGreetFamily) : null) ?? p.Key;
            ScBarks.Pick said = ScBarks.Resolve(npc, new[] { key });
            return what + " says " + key + (said != null && said.Path != null ? " in " + said.Voice : " (silent: no recording, VoiceBarkDebug)") + ": \"" + ScBarks.WordsOf(key) + "\"";
        }

        /// <summary>Round vo11: the family of the last greeting said (sc voice greet's and hello's answer).</summary>
        private static string lastGreetFamily;

        /// <summary>Round vo11: sc voice greet / hello's note on a pool - a member's band (her mood, community morale), its size, the homecoming window, an enclave's standing.</summary>
        private static string PoolNote(string rel, EntityAlive npc, EntityPlayer lp, int band, List<string> pool)
        {
            if (!ScConfig.GreetMoodLines) return "";
            string s = "";
            if (band >= 0)
            {
                Member m = ScRegistry.GetMember(npc.entityId);
                s += ", " + ScMoraleVoice.WordOf(band) + (m != null ? " - her mood " + m.Mood + ", community morale " + ScMorale.CommunityMoraleOf(m) : "");
                if (rel == "member") s += ", " + BackWord(lp);
            }
            if (rel == "enclave") s += ", " + (StandingOf(npc, lp) ?? "every standing");
            bool offered;
            int met = MetOf(rel, npc, lp, out offered);                          // round TG1
            if (met != ScMet.Off) s += ", " + ScMet.Word(met) + (offered ? " (an offer made)" : "");
            return s + ", " + pool.Count + " line(s) in the pool";
        }

        /// <summary>
        /// Round vo11: sc voice hello (a status): the switches, the sender's homecoming window, each pool's size, and each member's
        /// greeting band (her mood, community morale). lp: the console's sender.
        /// </summary>
        public static string HelloStatus(EntityPlayer lp)
        {
            var sb = new StringBuilder();
            sb.Append("greetings by mood ").Append(ScConfig.GreetMoodLines ? "on" : "off (vo10's greetings and openers)");
            if (!ScConfig.GreetMoodLines) return sb.ToString();
            sb.Append(" (band by community ").Append(ScConfig.GreetBandByCommunity ? "on" : "off").Append(", low share ").Append(ScConfig.GreetLowShare.ToString("0.##"))
              .Append(", visitors ").Append(ScConfig.ScGreetVisitors ? "on" : "off").Append(", cold followers ").Append(ScConfig.ScGreetColdFollowers ? "on" : "off").Append(')');
            sb.Append("; ").Append(BackWord(lp)).Append(lp == null || lp is EntityPlayerLocal ? "" : " for " + lp.PlayerDisplayName);
            sb.Append("; pools: member steady ").Append(Pool("greet.member", MoodUp | MoodAny, false, true, null, null, null).Count)
              .Append(" (").Append(Pool("greet.member", MoodUp | MoodAny, false, false, null, null, null).Count).Append(" outside the window), uneasy low ")
              .Append(Pool("greet.member", MoodLow, false, true, null, null, null).Count).Append(" + any ").Append(Pool("greet.member", MoodAny, false, true, null, null, null).Count)
              .Append(", away steady ").Append(Pool("greet.member", MoodUp | MoodAny, true, false, null, null, null).Count).Append(" / uneasy ")
              .Append(Pool("greet.member", MoodAny | MoodLow, true, false, null, null, null).Count)
              .Append(", stranger ").Append(Pool("greet.stranger", MoodAll, false, true, MomentGreet, null, null).Count)
              .Append(", prospect ").Append(Pool("greet.recruit", MoodAll, false, true, MomentGreet, null, null).Count)
              .Append(", known ").Append(Known(MomentGreet, false).Count).Append('/').Append(Known(MomentGreet, true).Count).Append(" (round TG1: no offer / an offer made)")
              .Append(", visitor ").Append(Pool("greet.stranger", MoodAll, false, true, MomentGreet, Visitor, null).Count)
              .Append(", band ").Append(Pool("greet.recruit", MoodAll, false, true, MomentGreet, BandRel, null).Count)
              .Append(", guest/favor/refused ").Append(GuestKeys(GuestRel).Count).Append('/').Append(GuestKeys(GuestFavor).Count).Append('/')
              .Append(GuestKeys(GuestRefused).Count)
              .Append(", enclave neutral/friendly/allied ").Append(Pool("greet.enclave", MoodAll, false, true, null, null, "neutral").Count).Append('/')
              .Append(Pool("greet.enclave", MoodAll, false, true, null, null, "friendly").Count).Append('/')
              .Append(Pool("greet.enclave", MoodAll, false, true, null, null, "allied").Count);
            int n = 0;
            foreach (Member m in ScRegistry.Members.Values)
            {
                if (n++ >= 16) { sb.Append(", ..."); break; }
                int band = ScMorale.GreetBand(m);
                sb.Append(n == 1 ? "; members (greeting band): " : ", ").Append(m.Name).Append(' ').Append(ScMoraleVoice.WordOf(band))
                  .Append(" (mood ").Append(m.Mood).Append(", community ").Append(ScMorale.CommunityMoraleOf(m)).Append(')');
            }
            return sb.ToString();
        }

        /// <summary>Round vo11: sc voice hello's pools by name (ForceNow), in its usage's order.</summary>
        public static readonly string[] HelloPools = { "steady", "uneasy", "away", "opener", "stranger", "recruit", "known", "visitor", "band", "guest", "neutral", "friendly", "allied" };

        /// <summary>
        /// Round vo11: sc voice hello &lt;pool&gt; [id|name] (a test aid): a line of that pool on this survivor now, said to the
        /// sender as a greeting - her relation, the pacing and the homecoming window aside (steady and uneasy: the member lines
        /// at home, back lines included; uneasy rolls its half; away: her band's lines away from home; opener: her band's
        /// openers; neutral, friendly, allied: an enclave standing's). A recording is still needed (VoiceBarkDebug: a silent one
        /// shows). Null for an unknown pool.
        /// Round FV3 (option H3): guest - a guest's lines for her stage now (her favor open, refused, or any guest).
        /// Round TG1: known - the prospect lines of someone met before and back after a while, the offer's two included.
        /// </summary>
        public static string ForceNow(string what, EntityAlive npc, EntityPlayer lp)
        {
            if (Array.IndexOf(HelloPools, what) < 0) return null;
            if (npc == null || lp == null) return "no survivor";
            string who = ScCommunity.DisplayName(npc) + " (" + npc.entityId + ")";
            if (!ScXnpc.IsSurvivorBody(npc)) return who + " is not one of the community's survivors - SC greets only those";
            Member m = ScRegistry.Ready ? ScRegistry.GetMember(npc.entityId) : null;
            int band = m != null ? ScMorale.GreetBand(m) : ScMorale.BandSteady;
            List<string> keys;
            switch (what)
            {
                case "steady": keys = Pool("greet.member", MoodUp | MoodAny, false, true, null, null, null); break;
                case "uneasy": keys = Half(npc, Pool("greet.member", MoodLow, false, true, null, null, null), Pool("greet.member", MoodAny, false, true, null, null, null)); break;
                case "away": keys = Pool("greet.member", GreetMoods(band), true, false, null, null, null); break;
                case "opener": keys = ScOpeners.MemberKeys(npc, band, true); break;
                case "stranger": keys = Pool("greet.stranger", MoodAll, false, true, MomentGreet, null, null); break;
                case "recruit": keys = Pool("greet.recruit", MoodAll, false, true, MomentGreet, null, null); break;
                case "known": keys = Known(MomentGreet, true); break;          // round TG1: met before, back after a while (an offer made)
                case "visitor": keys = Pool("greet.stranger", MoodAll, false, true, MomentGreet, Visitor, null); break;
                case "band": keys = Pool("greet.recruit", MoodAll, false, true, MomentGreet, BandRel, null); break;
                case "guest": keys = GuestKeys(GuestStage(npc)); break;      // round FV3 (option H3)
                default: keys = Pool("greet.enclave", MoodAll, false, true, null, null, what); break;
            }
            if (keys.Count == 0) return "no line in the " + what + " pool";
            if (!ScConfig.VoiceBarkDebug && !ScBarks.HasAnyClip(npc, keys))
                return who + ": none of her voices has a line of the " + what + " pool recorded yet - silent (VoiceBarkDebug shows a silent one)";
            string fam = ScBarks.FamilyOf(keys[0]);
            if (!ScBarks.SayFrom(npc, fam, keys, "console (hello " + what + (what == "away" || what == "opener" ? ", " + ScMoraleVoice.WordOf(band) : "") + ")", true, false, lp, lp))
                return who + " said nothing (asleep or down?)";
            string key = ScBarks.LastOf(fam);
            ScBarks.Pick said = ScBarks.Resolve(npc, new[] { key });
            return who + " says " + key + (said != null && said.Path != null ? " in " + said.Voice : " (silent: no recording, VoiceBarkDebug)") + ": \"" + ScBarks.WordsOf(key) + "\"";
        }

        /// <summary>
        /// sc voice chatter: this member (or one at home near you) says a chatter line now. Round MP4: near - the console's
        /// sender (the host's own player when none is given); the line is heard by everyone in earshot.
        /// </summary>
        public static string ChatterNow(EntityAlive npc, EntityPlayer near = null)
        {
            if (npc == null)
            {
                World w = ScCommunity.World;
                EntityPlayer lp = near ?? ScCommunity.LocalPlayer;
                if (w == null || lp == null) return "no world";
                Candidates(w, lp);
                if (pool.Count == 0) return "no resident at home within " + ScConfig.ScChatterRange + " m who could chat now (fighting, talking, or no chatter recording"
                                            + (ScConfig.VoiceBarkDebug ? "" : "; VoiceBarkDebug lets silent ones through") + ")";
                npc = pool[rnd.Next(pool.Count)];
            }
            ScBarks.Pick p = ScBarks.Resolve(npc, ScBarks.KeysOf("chatter"));
            string who = ScCommunity.DisplayName(npc) + " (" + npc.entityId + ")";
            if (p == null) return who + " has no voice (not one of the community's survivors)";
            string family;
            if (!Chatter(npc, out family)) return who + ": no chatter recording in " + (p.Voice ?? "any voice") + " - silent (VoiceBarkDebug shows a silent one)";
            // round vo10: what was said - a low-morale line in place of the chatter line, now and then, while her mood is low
            string key = ScBarks.LastOf(family) ?? p.Key;
            ScBarks.Pick said = ScBarks.Resolve(npc, new[] { key });
            return who + " says " + key + (said != null && said.Path != null ? " in " + said.Voice : " (silent: no recording)") + ": \"" + ScBarks.WordsOf(key) + "\"";
        }

        /// <summary>sc voice barks: the greeting and chatter counts this session.</summary>
        public static string Status()
        {
            return "greetings " + (ScConfig.ScGreetings ? "on" : "off") + " (" + greetings + " this session, " + metDay.Count + " met), chatter "
                   + (ScConfig.ScChatter ? "on" : "off") + " (" + chatters + " this session"
                   + (nextChatter > 0f ? ", next try in " + Mathf.Max(0f, nextChatter - Time.unscaledTime).ToString("0") + " s" : "") + ")";
        }
    }
}
