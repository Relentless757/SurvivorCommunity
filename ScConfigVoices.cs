using System;
using System.Collections.Generic;
using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// V2 (voices by race and sex, SC's greetings and chatter, XNPCCore's lines in SC's voices, raider taunts): the config
    /// keys, kept apart from ScConfig.cs's long lists. Config/blocks.xml, block ConfigSurvivorCommunity, after
    /// VoiceEnclaveContext; each key is commented there.
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>The voice table when the config has no Voices list: two voices per race and sex (the user's picks, 2026-11-03).</summary>
        public static readonly string[] DefaultVoices =
        {
            "male_White_Vane", "male_White_David", "female_White_Jessica", "female_White_Beth",
            "male_Black_Nate", "male_Black_Desmond", "female_Black_Tiffany", "female_Black_Rene",
            "male_Asian_Jasper", "male_Asian_Julian", "female_Asian_Layla", "female_Asian_Jess",
            "male_Native_NativeM1", "male_Native_NativeM2", "female_Native_NativeF1", "female_Native_NativeF2"
        };

        /// <summary>Each survivor and raider speaks in one of the two voices of their race and sex (false: any voice of their sex, as before V2).</summary>
        public static bool VoiceByRace = true;
        /// <summary>The voice table: Resources/Voices folder names, &lt;male|female&gt;_&lt;Race&gt;_&lt;Name&gt;; a folder may not exist yet.</summary>
        public static readonly List<string> Voices = new List<string>(DefaultVoices);

        /// <summary>SC's own greetings on the community's survivors (ScGreetings), where their voice has a recording; Voice Control's greeting is skipped for them.</summary>
        public static bool ScGreetings = true;
        /// <summary>"Meet": a survivor greets you the first time each in-game day they see you this close.</summary>
        public static float ScGreetMeetRange = 12f;
        /// <summary>"Walk-up": a survivor you look at this close greets you ...</summary>
        public static float ScGreetWalkUpRange = 3f;
        /// <summary>... at most this often (real seconds, per survivor).</summary>
        public static float ScGreetWalkUpSeconds = 120f;
        /// <summary>At most one SC greeting this often (real seconds), so a crowd greets one by one.</summary>
        public static float ScGreetGapSeconds = 6f;
        /// <summary>Round PT1: a new member greets nobody this long after joining (real seconds; Voice Control's greeting is skipped too; 0: off).</summary>
        public static float GreetJoinQuietSeconds = 600f;

        /// <summary>Members at home say a line now and then when you are near (ScGreetings), only lines with a recording.</summary>
        public static bool ScChatter = true;
        /// <summary>A chatter line is tried this often (real seconds) ...</summary>
        public static float ScChatterSeconds = 90f;
        /// <summary>... and said with this chance ...</summary>
        public static float ScChatterChance = 0.5f;
        /// <summary>... by a member at home within this many metres of you.</summary>
        public static float ScChatterRange = 15f;

        // round vo10: the low-morale voice lines (ScMoraleVoice; the vo10 plan)
        /// <summary>Round vo10: members speak the low-morale lines (chatter, the talk opener, the drop line, the threat) and stop greeting you at Breaking.</summary>
        public static bool MoraleVoiceLines = true;
        /// <summary>Round vo10: the share of chatter lines that are morale lines for a speaker at Uneasy ...</summary>
        public static float MoraleChatterUneasy = 0.4f;
        /// <summary>... and at Breaking (then Breaking and Uneasy lines 3 to 1).</summary>
        public static float MoraleChatterBreaking = 0.6f;
        /// <summary>Round vo10: after any morale line the community's chatter is ordinary for this many real seconds.</summary>
        public static float MoraleChatterGapSeconds = 300f;
        /// <summary>Round vo10: the chance a talk with a member at Uneasy opens with a morale line ...</summary>
        public static float MoraleTalkUneasy = 0.35f;
        /// <summary>... and at Breaking (the member threatening to leave: always, with her own line).</summary>
        public static float MoraleTalkBreaking = 0.7f;
        /// <summary>Round vo10: a member opens a talk with a morale line at most this often (real seconds).</summary>
        public static float MoraleTalkSeconds = 600f;
        /// <summary>Round vo10: the nearest member says a line when community morale drops into Uneasy or Breaking ...</summary>
        public static bool MoraleDropLine = true;
        /// <summary>... once morale has stayed in that band this many real seconds.</summary>
        public static float MoraleDropHoldSeconds = 60f;
        /// <summary>Round vo10: the member threatening to leave says so aloud when she is near a player.</summary>
        public static bool MoraleThreatLine = true;

        // round vo11: greetings and talk openers by mood (ScGreetings, ScOpeners; the user's decisions of 2026-11-29)
        /// <summary>Round vo11: the master switch - the mood and standing pools, the homecoming rule, the new openers, the visitors' and trusted bands' lines (false: the greetings and openers of vo10).</summary>
        public static bool GreetMoodLines = true;
        /// <summary>Round vo11: the worse of her own mood and community morale picks a member's greeting pool (never Breaking from community morale alone).</summary>
        public static bool GreetBandByCommunity = true;
        /// <summary>Round vo11: at Uneasy, the share of a member's greetings and openers taken from the subdued lines.</summary>
        public static float GreetLowShare = 0.5f;
        /// <summary>Round vo11: "you came back" lines only right after the player came home ...</summary>
        public static bool ScGreetBackRule = true;
        /// <summary>... after at least this long outside the home zone (real seconds) ...</summary>
        public static float ScGreetAwaySeconds = 300f;
        /// <summary>... for this long (real seconds; also the first this long after the player joined).</summary>
        public static float ScGreetBackSeconds = 300f;
        /// <summary>
        /// Round TG1 (D1): a wild survivor, a prospect or a trusted band's person you met greets you as someone she knows ("Oh,
        /// it's you.") only after this many game hours apart; sooner she says nothing as you come near and opens a talk with a
        /// quick-return line ("Something else?"); never met, the stranger lines (ScMet). 0: off - as before round TG1.
        /// </summary>
        public static float ScMetAwayHours = 3f;
        /// <summary>Round TG1 (D4): a survivor says a goodbye when you close her talk window (ScGoodbyes).</summary>
        public static bool TalkGoodbyes = true;
        /// <summary>Round vo11: your members open a talk with one of their own lines instead of "Hello friend, how can I help you?" ...</summary>
        public static bool MemberOpeners = true;
        /// <summary>... with this chance (the stock line stays only where none of her voices has the clip).</summary>
        public static float MemberOpenerChance = 1f;
        /// <summary>Round vo11: wild survivors and prospects open a talk with a wary or friendly line ...</summary>
        public static bool StrangerOpeners = true;
        /// <summary>... with this chance (the rest keep the stock line).</summary>
        public static float StrangerOpenerChance = 0.75f;
        /// <summary>Round vo11: a new talk with the same survivor within this many real seconds of her last voiced opener shows that line again, unvoiced (0: off).</summary>
        public static float OpenerQuietSeconds = 120f;
        /// <summary>Round vo11: another community's members greet an outsider with the visitor lines (false: they say nothing).</summary>
        public static bool ScGreetVisitors = true;
        /// <summary>Round vo11: your member following you does not greet you at Breaking, as at home (hires and enlisted allies still do).</summary>
        public static bool ScGreetColdFollowers = true;

        // round vo13: the activity lines (ScActivityVoice: the gym, the range, the latrine cleaning - round INT10)
        /// <summary>Round vo13: members speak during an activity that lasts - start, now and then, end (false: silent).</summary>
        public static bool ActivityVoice = true;
        /// <summary>Round vo13: a member's "now and then" lines at least this many game seconds apart (start, end: 8 s).</summary>
        public static float ActivityVoiceGapSeconds = 150f;
        /// <summary>Round vo13: the chance of a "now and then" line when one is due (start and end always try).</summary>
        public static float ActivityVoiceChance = 0.5f;

        /// <summary>0-XNPCCore's say-lines, Voice Control's order acks and its fixed lines play SC's recording in the survivor's voice when SC has one.</summary>
        public static bool ScBarks = true;

        /// <summary>
        /// Raiders taunt (ScTaunts): spotting you, searching, losing you, hit, killing you, idle, dying, badly hurt - only lines
        /// with a recording. Round RV1: flanking, taking cover, knocked down, reloading, another raider dying, you badly hurt, the
        /// truce after your death; in the raiders' own voices (Resources/RaiderVoices).
        /// </summary>
        public static bool RaiderTaunts = true;
        /// <summary>One raider taunts at most this often (real seconds; dying and a kill are let through).</summary>
        public static float RaiderTauntCooldown = 15f;
        /// <summary>Any two raider taunts at least this far apart (real seconds), so a band doesn't all shout at once.</summary>
        public static float RaiderTauntGlobalCooldown = 3f;
        /// <summary>A raider with nobody to fight mutters about this often (real seconds, randomised).</summary>
        public static float RaiderTauntIdleSeconds = 60f;
        /// <summary>The chance a hit draws a taunt.</summary>
        public static float RaiderTauntHitChance = 0.4f;
        /// <summary>Raiders taunt only within this many metres of you.</summary>
        public static float RaiderTauntRange = 40f;
        /// <summary>Below this share of its health a hit makes a raider call the retreat (once).</summary>
        public static float RaiderTauntRetreatHealth = 0.3f;
        /// <summary>Round RV1: the chance a raider's flank move (0-XNPCCore's) draws a taunt.</summary>
        public static float RaiderTauntFlankChance = 0.6f;
        /// <summary>Round RV1: the chance a raider taking cover (0-XNPCCore's) draws a taunt.</summary>
        public static float RaiderTauntCoverChance = 0.4f;
        /// <summary>Round RV1: the chance a raider's reload in a fight draws a taunt.</summary>
        public static float RaiderTauntReloadChance = 0.5f;
        /// <summary>Round RV1: below this share of their health, the player a raider is fighting hears it (once a fight).</summary>
        public static float RaiderTauntHurtHealth = 0.3f;

        /// <summary>
        /// Round MILVO: GRANITE's soldiers call out the fight in their own voices (ScTaunts' soldier branch, sol.*): contact, a
        /// target down, reloading, cover, flanking, a hit, knocked down, badly hurt, the player they follow hurt, a follower down
        /// or the player they follow dead, the fight over, and (the Overwatch soldier) now and then a quiet word - only lines
        /// with a recording. Off: none of it (their order replies and the loan's moments stay).
        /// </summary>
        public static bool SoldierCallouts = true;
        /// <summary>One soldier calls out at most this often (real seconds; a follower down passes it).</summary>
        public static float SoldierCalloutCooldown = 12f;
        /// <summary>Any two soldier callouts at least this far apart (real seconds).</summary>
        public static float SoldierCalloutGlobalCooldown = 3f;
        /// <summary>The chances an enemy's hit, a flank move, a new cover spot, a reload in a fight and a kill draw a callout.</summary>
        public static float SoldierCalloutHitChance = 0.4f, SoldierCalloutFlankChance = 0.6f, SoldierCalloutCoverChance = 0.4f,
                            SoldierCalloutReloadChance = 0.5f, SoldierCalloutKillChance = 0.5f;
        /// <summary>A hit leaving a soldier under this share of their health: "hurt bad" (once a fight).</summary>
        public static float SoldierCalloutWoundedHealth = 0.3f;
        /// <summary>The player a soldier follows dropping under this share of their health in a fight: "you're hit" (once a fight).</summary>
        public static float SoldierCalloutLeaderHurtHealth = 0.3f;
        /// <summary>The Overwatch soldier's quiet word while following with nothing to fight: every this many minutes (real time), at random between the two.</summary>
        public static float SoldierIdleMinMinutes = 5f, SoldierIdleMaxMinutes = 8f;

        // round vo12: a voice comes from where the speaker is (ScVoice's 3D voice, "round vo12: a voice comes from where the speaker is")
        /// <summary>Round vo12: SC's voice lines are at full volume within this many meters of the speaker, then fall off with distance.</summary>
        public static float VoiceMinDistance = 3f;
        /// <summary>Round vo12: ... and are silent beyond this many meters (survivors, members, enclave and band people); also how far the server sends a line to other players.</summary>
        public static float VoiceMaxDistance = 40f;
        /// <summary>
        /// Round vo12 (review fix 1): a raider's taunt is at full volume within this many meters. Round vo13: 0 (the default) is
        /// the voice's own VoiceMinDistance - the user: "raiders' voice should carry the same as a normal survivor"
        /// (TauntMinMeters).
        /// </summary>
        public static float TauntMinDistance = 0f;
        /// <summary>
        /// Round vo12: a raider's taunt is silent from this many meters; also its network earshot. Round vo13: 0 (the default) is
        /// the voice's own VoiceMaxDistance, so a raider carries exactly as a survivor does (TauntMaxMeters).
        /// </summary>
        public static float TauntMaxDistance = 0f;

        /// <summary>Round vo13: a taunt's full-volume meters - TauntMinDistance, or with 0 the voice's VoiceMinDistance.</summary>
        public static float TauntMinMeters { get { return TauntMinDistance > 0f ? TauntMinDistance : VoiceMinDistance; } }
        /// <summary>Round vo13: a taunt is silent from this - TauntMaxDistance, or with 0 the voice's VoiceMaxDistance.</summary>
        public static float TauntMaxMeters { get { return TauntMaxDistance > 0f ? TauntMaxDistance : VoiceMaxDistance; } }
        /// <summary>Round vo13: a taunt carries as a survivor's voice does (both taunt distances 0, the default).</summary>
        public static bool TauntsAsVoice { get { return TauntMinDistance <= 0f && TauntMaxDistance <= 0f; } }
        /// <summary>
        /// Round VO13 review: a raider taunts only with a player this close - RaiderTauntRange, but never beyond three quarters of
        /// the taunt's range (TauntMaxMeters), where SC's 3D voice starts fading to silence (30 m with the defaults): a taunt from
        /// farther would be all but unheard and still spend the raider's cooldowns.
        /// </summary>
        public static float TauntGateMeters { get { return Math.Min(RaiderTauntRange, 0.75f * TauntMaxMeters); } }
        /// <summary>Round vo12: SC's voice lines play through the game's voice mixer group (vanilla AudioSource_VO's): underwater, stunned and deafened muffle them as they do the traders.</summary>
        public static bool VoiceGameMixer = true;

        /// <summary>SC's greetings, chatter and taunts show their words in Voice Control's subtitle bar.</summary>
        public static bool VoiceBarkSubtitles = true;
        /// <summary>Test aid: a greeting, chatter line or taunt with no recording still shows its words and logs a line.</summary>
        public static bool VoiceBarkDebug = false;
        /// <summary>SC's clips kept loaded (compressed, or decompressed for Voice Control's lip sync), least recently used dropped first.</summary>
        public static int VoiceClipCache = 48;
        /// <summary>Round m1p: and at most this many megabytes of them (ScClipCache's estimate), least recently used dropped first.</summary>
        public static int VoiceClipCacheMB = 24;
        /// <summary>Round m1p: a clip nobody has asked for in this many real minutes is dropped (0: only the two bounds above).</summary>
        public static float VoiceClipIdleMinutes = 10f;

        private static void ResetVoices()
        {
            VoiceByRace = true;
            Voices.Clear();
            Voices.AddRange(DefaultVoices);
            ScGreetings = true;
            ScGreetMeetRange = 12f;
            ScGreetWalkUpRange = 3f;
            ScGreetWalkUpSeconds = 120f;
            ScGreetGapSeconds = 6f;
            GreetJoinQuietSeconds = 600f;                          // round PT1
            ScChatter = true;
            ScChatterSeconds = 90f;
            ScChatterChance = 0.5f;
            ScChatterRange = 15f;
            MoraleVoiceLines = true;        // round vo10
            MoraleChatterUneasy = 0.4f;
            MoraleChatterBreaking = 0.6f;
            MoraleChatterGapSeconds = 300f;
            MoraleTalkUneasy = 0.35f;
            MoraleTalkBreaking = 0.7f;
            MoraleTalkSeconds = 600f;
            MoraleDropLine = true;
            MoraleDropHoldSeconds = 60f;
            MoraleThreatLine = true;
            GreetMoodLines = true;          // round vo11
            GreetBandByCommunity = true;
            GreetLowShare = 0.5f;
            ScGreetBackRule = true;
            ScGreetAwaySeconds = 300f;
            ScGreetBackSeconds = 300f;
            ScMetAwayHours = 3f;            // round TG1
            TalkGoodbyes = true;
            MemberOpeners = true;
            MemberOpenerChance = 1f;
            StrangerOpeners = true;
            StrangerOpenerChance = 0.75f;
            OpenerQuietSeconds = 120f;
            ScGreetVisitors = true;
            ScGreetColdFollowers = true;
            ActivityVoice = true;           // round vo13
            ActivityVoiceGapSeconds = 150f;
            ActivityVoiceChance = 0.5f;
            ScBarks = true;
            RaiderTaunts = true;
            RaiderTauntCooldown = 15f;
            RaiderTauntGlobalCooldown = 3f;
            RaiderTauntIdleSeconds = 60f;
            RaiderTauntHitChance = 0.4f;
            RaiderTauntRange = 40f;
            RaiderTauntRetreatHealth = 0.3f;
            RaiderTauntFlankChance = 0.6f;  // round RV1
            RaiderTauntCoverChance = 0.4f;
            RaiderTauntReloadChance = 0.5f;
            RaiderTauntHurtHealth = 0.3f;
            SoldierCallouts = true;         // round MILVO
            SoldierCalloutCooldown = 12f;
            SoldierCalloutGlobalCooldown = 3f;
            SoldierCalloutHitChance = 0.4f;
            SoldierCalloutFlankChance = 0.6f;
            SoldierCalloutCoverChance = 0.4f;
            SoldierCalloutReloadChance = 0.5f;
            SoldierCalloutKillChance = 0.5f;
            SoldierCalloutWoundedHealth = 0.3f;
            SoldierCalloutLeaderHurtHealth = 0.3f;
            SoldierIdleMinMinutes = 5f;
            SoldierIdleMaxMinutes = 8f;
            VoiceMinDistance = 3f;          // round vo12
            VoiceMaxDistance = 40f;
            TauntMinDistance = 0f;          // round vo13: 0 = the voice's own (a raider carries as a survivor does)
            TauntMaxDistance = 0f;
            VoiceGameMixer = true;
            VoiceBarkSubtitles = true;
            VoiceBarkDebug = false;
            VoiceClipCache = 48;
            VoiceClipCacheMB = 24;          // round m1p
            VoiceClipIdleMinutes = 10f;
            ResetVoiceRoutes();             // round m1w (ScConfigVoiceRoutes.cs)
        }

        private static void ParseBoolKey(DynamicProperties p, string key, ref bool v)
        {
            if (!p.Values.ContainsKey(key)) return;
            bool tmp = v;
            p.ParseBool(key, ref tmp);
            v = tmp;
        }

        private static void ParseVoices(DynamicProperties p)
        {
            ParseBoolKey(p, "VoiceByRace", ref VoiceByRace);
            ParseList(p, "Voices", Voices);
            ParseBoolKey(p, "ScGreetings", ref ScGreetings);
            ParseFloat(p, "ScGreetMeetRange", ref ScGreetMeetRange, 3f, 30f);
            ParseFloat(p, "ScGreetWalkUpRange", ref ScGreetWalkUpRange, 1f, 8f);
            ParseFloat(p, "ScGreetWalkUpSeconds", ref ScGreetWalkUpSeconds, 10f, 3600f);
            ParseFloat(p, "ScGreetGapSeconds", ref ScGreetGapSeconds, 0f, 60f);
            ParseFloat(p, "GreetJoinQuietSeconds", ref GreetJoinQuietSeconds, 0f, 7200f);     // round PT1
            ParseBoolKey(p, "ScChatter", ref ScChatter);
            ParseFloat(p, "ScChatterSeconds", ref ScChatterSeconds, 15f, 3600f);
            ParseFloat(p, "ScChatterChance", ref ScChatterChance, 0f, 1f);
            ParseFloat(p, "ScChatterRange", ref ScChatterRange, 3f, 40f);
            ParseBoolKey(p, "MoraleVoiceLines", ref MoraleVoiceLines);                      // round vo10
            ParseFloat(p, "MoraleChatterUneasy", ref MoraleChatterUneasy, 0f, 1f);
            ParseFloat(p, "MoraleChatterBreaking", ref MoraleChatterBreaking, 0f, 1f);
            ParseFloat(p, "MoraleChatterGapSeconds", ref MoraleChatterGapSeconds, 0f, 7200f);
            ParseFloat(p, "MoraleTalkUneasy", ref MoraleTalkUneasy, 0f, 1f);
            ParseFloat(p, "MoraleTalkBreaking", ref MoraleTalkBreaking, 0f, 1f);
            ParseFloat(p, "MoraleTalkSeconds", ref MoraleTalkSeconds, 0f, 7200f);
            ParseBoolKey(p, "MoraleDropLine", ref MoraleDropLine);
            ParseFloat(p, "MoraleDropHoldSeconds", ref MoraleDropHoldSeconds, 0f, 600f);
            ParseBoolKey(p, "MoraleThreatLine", ref MoraleThreatLine);
            ParseBoolKey(p, "GreetMoodLines", ref GreetMoodLines);                          // round vo11
            ParseBoolKey(p, "GreetBandByCommunity", ref GreetBandByCommunity);
            ParseFloat(p, "GreetLowShare", ref GreetLowShare, 0f, 1f);
            ParseBoolKey(p, "ScGreetBackRule", ref ScGreetBackRule);
            ParseFloat(p, "ScGreetAwaySeconds", ref ScGreetAwaySeconds, 0f, 7200f);
            ParseFloat(p, "ScGreetBackSeconds", ref ScGreetBackSeconds, 10f, 7200f);
            ParseFloat(p, "ScMetAwayHours", ref ScMetAwayHours, 0f, 240f);                  // round TG1
            ParseBoolKey(p, "TalkGoodbyes", ref TalkGoodbyes);
            ParseBoolKey(p, "MemberOpeners", ref MemberOpeners);
            ParseFloat(p, "MemberOpenerChance", ref MemberOpenerChance, 0f, 1f);
            ParseBoolKey(p, "StrangerOpeners", ref StrangerOpeners);
            ParseFloat(p, "StrangerOpenerChance", ref StrangerOpenerChance, 0f, 1f);
            ParseFloat(p, "OpenerQuietSeconds", ref OpenerQuietSeconds, 0f, 3600f);
            ParseBoolKey(p, "ScGreetVisitors", ref ScGreetVisitors);
            ParseBoolKey(p, "ScGreetColdFollowers", ref ScGreetColdFollowers);
            ParseBoolKey(p, "ActivityVoice", ref ActivityVoice);                            // round vo13
            ParseFloat(p, "ActivityVoiceGapSeconds", ref ActivityVoiceGapSeconds, 20f, 3600f);
            ParseFloat(p, "ActivityVoiceChance", ref ActivityVoiceChance, 0f, 1f);
            ParseBoolKey(p, "ScBarks", ref ScBarks);
            ParseBoolKey(p, "RaiderTaunts", ref RaiderTaunts);
            ParseFloat(p, "RaiderTauntCooldown", ref RaiderTauntCooldown, 2f, 300f);
            ParseFloat(p, "RaiderTauntGlobalCooldown", ref RaiderTauntGlobalCooldown, 0f, 60f);
            ParseFloat(p, "RaiderTauntIdleSeconds", ref RaiderTauntIdleSeconds, 10f, 3600f);
            ParseFloat(p, "RaiderTauntHitChance", ref RaiderTauntHitChance, 0f, 1f);
            ParseFloat(p, "RaiderTauntRange", ref RaiderTauntRange, 5f, 100f);
            ParseFloat(p, "RaiderTauntRetreatHealth", ref RaiderTauntRetreatHealth, 0f, 0.9f);
            ParseFloat(p, "RaiderTauntFlankChance", ref RaiderTauntFlankChance, 0f, 1f);     // round RV1
            ParseFloat(p, "RaiderTauntCoverChance", ref RaiderTauntCoverChance, 0f, 1f);
            ParseFloat(p, "RaiderTauntReloadChance", ref RaiderTauntReloadChance, 0f, 1f);
            ParseFloat(p, "RaiderTauntHurtHealth", ref RaiderTauntHurtHealth, 0f, 0.9f);
            ParseBoolKey(p, "SoldierCallouts", ref SoldierCallouts);                       // round MILVO
            ParseFloat(p, "SoldierCalloutCooldown", ref SoldierCalloutCooldown, 2f, 300f);
            ParseFloat(p, "SoldierCalloutGlobalCooldown", ref SoldierCalloutGlobalCooldown, 0f, 60f);
            ParseFloat(p, "SoldierCalloutHitChance", ref SoldierCalloutHitChance, 0f, 1f);
            ParseFloat(p, "SoldierCalloutFlankChance", ref SoldierCalloutFlankChance, 0f, 1f);
            ParseFloat(p, "SoldierCalloutCoverChance", ref SoldierCalloutCoverChance, 0f, 1f);
            ParseFloat(p, "SoldierCalloutReloadChance", ref SoldierCalloutReloadChance, 0f, 1f);
            ParseFloat(p, "SoldierCalloutKillChance", ref SoldierCalloutKillChance, 0f, 1f);
            ParseFloat(p, "SoldierCalloutWoundedHealth", ref SoldierCalloutWoundedHealth, 0f, 0.9f);
            ParseFloat(p, "SoldierCalloutLeaderHurtHealth", ref SoldierCalloutLeaderHurtHealth, 0f, 0.9f);
            ParseFloat(p, "SoldierIdleMinMinutes", ref SoldierIdleMinMinutes, 1f, 120f);
            ParseFloat(p, "SoldierIdleMaxMinutes", ref SoldierIdleMaxMinutes, 1f, 120f);
            if (SoldierIdleMaxMinutes < SoldierIdleMinMinutes) SoldierIdleMaxMinutes = SoldierIdleMinMinutes;
            // round vo12: the 3D voice. VoiceMaxDistance at least 40, well above ScRadioTalk.InPersonRange (30 m): a line handed to
            // the voice in person within that range must be heard (the review); each min is kept under half its max where it is
            // used (ScVoice.Range3D)
            ParseFloat(p, "VoiceMinDistance", ref VoiceMinDistance, 0.5f, 15f);
            ParseFloat(p, "VoiceMaxDistance", ref VoiceMaxDistance, 40f, 200f);
            // round vo13: 0 (the default) is the voice's own distance - a raider carries as a survivor does; a farther taunt is
            // still a setting (TauntMinDistance 1 to 40, TauntMaxDistance 20 to 300)
            ParseFloat(p, "TauntMinDistance", ref TauntMinDistance, 0f, 40f);
            ParseFloat(p, "TauntMaxDistance", ref TauntMaxDistance, 0f, 300f);
            if (TauntMinDistance > 0f && TauntMinDistance < 1f)
            {
                ScLog.Warn("config TauntMinDistance=" + TauntMinDistance + " is below 1 - using 0 (the voice's own VoiceMinDistance)");
                TauntMinDistance = 0f;
            }
            if (TauntMaxDistance > 0f && TauntMaxDistance < 20f)
            {
                ScLog.Warn("config TauntMaxDistance=" + TauntMaxDistance + " is below 20 - using 0 (the voice's own VoiceMaxDistance)");
                TauntMaxDistance = 0f;
            }
            ParseBoolKey(p, "VoiceGameMixer", ref VoiceGameMixer);
            ParseBoolKey(p, "VoiceBarkSubtitles", ref VoiceBarkSubtitles);
            ParseBoolKey(p, "VoiceBarkDebug", ref VoiceBarkDebug);
            ParseInt(p, "VoiceClipCache", ref VoiceClipCache, 8, 512);
            ParseInt(p, "VoiceClipCacheMB", ref VoiceClipCacheMB, 4, 1024);                 // round m1p
            ParseFloat(p, "VoiceClipIdleMinutes", ref VoiceClipIdleMinutes, 0f, 600f);
            ParseVoiceRoutes(p);            // round m1w (ScConfigVoiceRoutes.cs)
        }

        /// <summary>The second config line (V2).</summary>
        private static string VoicesLine()
        {
            Func<float, string> f = x => x.ToString("0.##", CultureInfo.InvariantCulture);
            float tauntMin, tauntMax;
            ScVoice.Range3D(ScVoice.Reach.Taunt, out tauntMin, out tauntMax);    // round VO13 review: the values the 3D voice uses (clamped)
            return "voiceByRace=" + VoiceByRace + " voices=" + Voices.Count
                   + " greetings=" + (ScGreetings ? "meet " + f(ScGreetMeetRange) + "m, walk-up " + f(ScGreetWalkUpRange) + "m every " + f(ScGreetWalkUpSeconds)
                                                    + "s, gap " + f(ScGreetGapSeconds) + "s" : "off")
                   + " joinQuiet=" + (GreetJoinQuietSeconds > 0f ? f(GreetJoinQuietSeconds) + "s" : "off")   // round PT1
                   + " chatter=" + (ScChatter ? "every " + f(ScChatterSeconds) + "s at " + f(ScChatterChance) + " within " + f(ScChatterRange) + "m" : "off")
                   // round vo10: the low-morale lines
                   + " morale=" + (MoraleVoiceLines ? "chatter " + f(MoraleChatterUneasy) + "/" + f(MoraleChatterBreaking) + " gap " + f(MoraleChatterGapSeconds)
                                                      + "s, talk " + f(MoraleTalkUneasy) + "/" + f(MoraleTalkBreaking) + " every " + f(MoraleTalkSeconds)
                                                      + "s, drop " + (MoraleDropLine ? "after " + f(MoraleDropHoldSeconds) + "s" : "off")
                                                      + ", threat " + (MoraleThreatLine ? "on" : "off") : "off")
                   // round vo11: greetings and talk openers by mood
                   + " hello=" + (GreetMoodLines ? "byCommunity " + GreetBandByCommunity + ", low " + f(GreetLowShare)
                                                    + ", back " + (ScGreetBackRule ? f(ScGreetBackSeconds) + "s after " + f(ScGreetAwaySeconds) + "s away" : "off")
                                                    + ", openers member " + (MemberOpeners ? f(MemberOpenerChance) : "off")
                                                    + " stranger " + (StrangerOpeners ? f(StrangerOpenerChance) : "off")
                                                    + " quiet " + f(OpenerQuietSeconds) + "s, visitors " + ScGreetVisitors
                                                    + ", coldFollowers " + ScGreetColdFollowers
                                                    + ", met away " + (ScMetAwayHours > 0f ? f(ScMetAwayHours) + " h" : "off") : "off")   // round TG1
                   + " goodbyes=" + TalkGoodbyes                                                                                   // round TG1
                   // round vo13: the activity lines
                   + " activity=" + (ActivityVoice ? "gap " + f(ActivityVoiceGapSeconds) + "s at " + f(ActivityVoiceChance) : "off")
                   + " barks=" + ScBarks
                   + " taunts=" + (RaiderTaunts ? "cooldown " + f(RaiderTauntCooldown) + "s/" + f(RaiderTauntGlobalCooldown) + "s, idle ~" + f(RaiderTauntIdleSeconds)
                                                  + "s, hit " + f(RaiderTauntHitChance) + ", retreat below " + f(RaiderTauntRetreatHealth)
                                                  // round RV1: the new moments' settings
                                                  + ", flank " + f(RaiderTauntFlankChance) + ", cover " + f(RaiderTauntCoverChance) + ", reload "
                                                  + f(RaiderTauntReloadChance) + ", hurt below " + f(RaiderTauntHurtHealth) + ", within "
                                                  + f(TauntGateMeters) + "m" + (TauntGateMeters < RaiderTauntRange ? " (RaiderTauntRange " + f(RaiderTauntRange)
                                                  + "m, at most 3/4 of the taunt's range)" : "") : "off")   // round VO13 review
                   // round MILVO: GRANITE's soldiers' callouts
                   + " soldiers=" + (SoldierCallouts ? "cooldown " + f(SoldierCalloutCooldown) + "s/" + f(SoldierCalloutGlobalCooldown) + "s, hit "
                                                       + f(SoldierCalloutHitChance) + ", flank " + f(SoldierCalloutFlankChance) + ", cover "
                                                       + f(SoldierCalloutCoverChance) + ", reload " + f(SoldierCalloutReloadChance) + ", kill "
                                                       + f(SoldierCalloutKillChance) + ", wounded below " + f(SoldierCalloutWoundedHealth)
                                                       + ", leader hurt below " + f(SoldierCalloutLeaderHurtHealth) + ", idle "
                                                       + f(SoldierIdleMinMinutes) + "-" + f(SoldierIdleMaxMinutes) + " min" : "off")
                   // round vo12: the 3D voice
                   + " voice3d=full within " + f(VoiceMinDistance) + "m, silent beyond " + f(VoiceMaxDistance) + "m (taunts "
                   + (TauntsAsVoice ? "as the voice" : f(tauntMin) + "m/" + f(tauntMax) + "m") + "), gameMixer " + VoiceGameMixer
                   + " subtitles=" + VoiceBarkSubtitles + " debug=" + VoiceBarkDebug + " clipCache=" + VoiceClipCache
                   + " clips/" + VoiceClipCacheMB + " MB, idle " + f(VoiceClipIdleMinutes) + " min"   // round m1p
                   + " " + VoiceRoutesLine();                                                          // round m1w
        }
    }
}
