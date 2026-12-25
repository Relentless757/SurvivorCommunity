"""SurvivorCommunity's voiced lines, and a check of the voice folders (Resources/Voices, round RV1's raider voices in
Resources/RaiderVoices: the taunt family lives there, and only there; and round MILv's GRANITE voice in
Resources/MilitaryVoices: the military family lives there, and only there).

Two sets of lines, each clip Resources/Voices/<male|female>_<Race>_<Name>/<key>.ogg, mono Ogg Vorbis, with a <key>.txt
beside it holding the words it says (for whoever records it):

1. The dialog lines (family "dialog"), something a survivor says in a talk:
   - SC's own statements (Config/dialogs.xml, their words from Config/Localization.csv), keyed by the statement id;
   - the 0-XNPCCore lines SC voices (EXTRA), keyed "<dialog>.<statement>" (ScVoice tries that form before the bare id);
   - the enclave requests' lines, which ScEncRequests picks at runtime by kind and standing (RUNTIME_FAMILIES: LineKey's
     stem_kind_band, stem_kind, stem_band and stem; and the replies' RUNTIME_FIXED lines), keyed by their Localization
     key, which ScVoice tries first of all. The statements that only hold them ({reqask} and the like: RUNTIME_STATEMENTS)
     have no clip of their own.
   A line with a name or a number in it ({tokens}) says only its token-free part (SPOKEN); SC's line panel shows the
   whole line.
   R2 (round 27): the radio lines (family "radio", RADIO), what a runner who carries a handheld radio says on it during a
   supply run (ScRadioTalk) - keyed scRadioRun<Moment>_<n> / scRadioRecallAck_1, their words (the caption) in
   Localization.csv's <key>Said row. They play through SC's radio source with the radio effect, never in a talk.
   vo4 (2026-11-14): the horde warnings (family "horde", HORDE), what a guard on watch or a resident says of a horde at the
   base (ScHordeVoice) - keyed scHorde<Gather|Spotted|Call|Arrived>_<side> (side one of SIDES) and
   scHorde<Clear|Held|Damaged|Overrun>_<n>, their words in Localization.csv's <key>Said row as the radio lines'. They play
   in person from the guard's body or on SC's radio source, beside the moment's own on-screen text.
   U3 (2026-11-16): the small talk (family "smalltalk"), the pairs two residents say to each other at home (ScSocial) -
   keyed scTalkOpen_<nn> / scTalkReply_<nn>, their words in Localization.csv's <key>Said rows. Their one source is
   Tools/smalltalk_lines.py (its gen writes those rows); this script reads them from Localization, as the horde lines.
   m1w (2026-11-17, the v9 voice inventory): SC's own lines that Voice Control speaks for it (family "own", OWN) - an order's
   answer SC hands Voice Control (a refused dismiss, hire or trade), the training line, and SC's refusals it now says
   aloud itself (a field job, the work kit, no room in the party) - keyed by their Localization key, their words that
   row's text with any *emote* left out (as ScBarks reads them; ScVoiceLines.Own is this list). V-b's enclave radio lines
   join RUNTIME_FIXED; until the round that wires them adds their Localization rows, PENDING's drafts stand in.
   vo10 (2026-11-28, the vo10 plan): the low-morale lines (family "morale", MORALE), what a member says while her
   mood is low (ScMoraleVoice) - keyed morale.<uneasy|breaking>.<n>, their words in this table and (the caption, in each
   machine's language) in Localization.csv's scMorale<Uneasy|Breaking>_<n>Said rows; check says when the two differ. Each
   carries tags saying where it may play (chatter, talk, drop, threat). A statement that says another statement's words
   (ALIASES) has no clip of its own: ScVoice plays the other one's.
   vo11 (2026-11-29): more greetings and the talk openers (family "hello", HELLO), by mood, for
   members, strangers, prospects and enclave people (ScGreetings, ScOpeners) - keyed greet.<member|stranger|recruit|
   enclave>.<n> (extending the V2 greet families) and opener.member.<n>, their words in this table and in Localization.csv's
   scGreet<Member|Stranger|Recruit|Enclave>_<n>Said / scOpenerMember_<n>Said rows (check says when the two differ). Each
   carries HELLO_TAGS saying who may say it and when; GREET_TAGS gives the V2 greet lines the same tags (no recording).
   vo13 (2026-12-03): the activity lines (family "activity", ACTIVITY), what a member says during an activity that lasts
   (ScActivityVoice): a gym session (start, during, end), an assigned range session (start, a string's good, OK or bad score,
   reloading, gathering arrows, end), and cleaning the latrines (start, during, end; round INT10) - keyed
   activity.<activity>.<phase>.<n>, their words in this table and in Localization.csv's scActivity<Activity><Phase>_<n>Said
   rows (check says when the two differ).
   TG1 (2026-12-15, every line approved by the user as drafted): the talk lines (family group "talk", TALK) - a quick
   return (opener.back: talked to again soon after), the base tour (tour.start, tour.<stop>.<good|bad>, tour.end) and the
   goodbyes when a talk window closes (bye.<who>) - keyed as their families, their words in this table and in
   Localization.csv's sc<Family>_<n>Said rows (scOpenerBack_1Said, scTourKitchenGood_1Said, scByeMemberUp_1Said; check
   says when the two differ). They ship as words only (a caption, no recording) until they are recorded.
   EV1 (2026-12-24, every line approved by the user): the random events' lines (family "event"), what the people of SC's own
   events and stories say. Their one source is Config/sc_events.xml with their words in Localization.csv; keyed by the text's
   key. Recorded in all 16 voices on 2026-12-24, and round EV2's 30 lines (the toll, your truck, chased, the impostor) as well. A text
   with a name in it ({community}) is said in the words SPOKEN has for it.
   MILv (2026-12-16, every line approved by the user): GRANITE's lines (family "military", MILITARY), what the military
   unit's radio operator says on the radio (ScMilVoice) - keyed mil.<moment>.<n> as recorded, their words in this table and
   in Localization.csv's scMil<Moment>_<n>Said rows (scMilDropAimed_1Said; check says when the two differ). They are
   recorded in GRANITE's voice alone, Resources/MilitaryVoices/male_White_Granite (MILITARY_TABLE), never a resident's or a
   raider's. Each carries the round that plays it: MIL1's moments play from round MILv, MIL2's (the contracts) from round
   MIL2, MIL3's (a weapon drop and a vehicle drop called) from round MIL3, MIL4's (recon and Overwatch) from round MIL4,
   MIL5's (the drone strike, 2026-12-21: mil.drone.*) from round MIL5; the mortar's lines (mil.mortar.*, round "MORTAR": the
   mortar is shelved until the mortar mod it builds on is updated for the game) are data (listed, captioned, recorded) until
   a later round hooks them. Round MILi adds GRANITE's intro call (mil.firstcontact.intro.1, round MILi: the
   first contact the military intro makes).
   MILi (2026-12-17, every line approved by the user): the stranded soldier's lines (family "scout", SCOUT), what the soldier
   of the military intro says on the radio (his distress calls) and in person (ScMilIntro) - keyed mili.<moment>.<n>, their
   words in this table and in Localization.csv's scMili<Moment>_<n>Said rows (check says when the two differ). They are
   recorded in his voice alone, Resources/MilitaryVoices/male_Soldier_Scout (SCOUT_TABLE), never a resident's, a raider's
   or GRANITE's. Three of his dialog statements say his lines' words (SCOUT_STATEMENTS): they play those clips (gencs
   writes them into ScVoiceLines.Aliases) and have no clip of their own.
   MILVO (2026-12-20, every line approved by the user): GRANITE's soldiers' own lines (family "soldier", SOLDIER), what the
   Overwatch soldier (and the patrols of round MIL6) says in person: Voice Control's order replies, its fixed lines,
   0-XNPCCore's say-lines and two of SC's refusals under the residents' keys (ack.*, vc.*, xn.*, scVoiceWalk,
   scVoiceNoHireStranger) but in the soldiers' words, his greeting and goodbye (greet.follower, bye.follower), Head back's
   question (the statement scMilOwHeadBackConfirm, a soldier's line now and no resident's), and the soldiers' own moments,
   sol.<moment>.<n> and opener.soldier.<n>, whose words are Localization.csv's scSol<Moment>_<n>Said and
   scOpenerSoldier_<n>Said rows too (check says when the two differ). They are recorded in the soldiers' voices alone,
   Resources/MilitaryVoices/<male|female>_<Race>_Soldier (SOLDIER_TABLE: one per race and sex), every row; the stranded
   soldier's voice records the rows marked IS or IS4 too. gencs writes the table into ScVoiceLines.Soldier: ScBarks takes a
   military voice's caption from there, never the residents' words.
2. The V2 lines ("new"), grouped in families so a recording round can run one family at a time (NEW, in this order):
   - greet    SC's own greetings, greet.<stranger|recruit|member|follower|enclave>.<n> (ScGreetings);
   - chatter  members at home talking to nobody in particular, chatter.<n> (ScGreetings);
   - taunt    raiders, taunt.<spot|search|lost|hit|killed|idle|dying|retreat>.<n> (ScTaunts); round RV1 (2026-12-10): the
              112 lines the user approved (RAIDER_TAUNTS), with seven new moments, taunt.<flank|cover|stagger|reload|
              allydown|hurt|truce>.<n>, recorded in the raider voices alone (RAIDER_TABLE);
   - xn       0-XNPCCore's say-lines, xn.<lineId> (xn.basekeep.need stands in for "I need <item> for that.");
   - ack      Voice Control's order acknowledgements, ack.<actiontype>[.<param>].<n>, the reduced set: the weapon-swap and
              formation replies are one generic family each (ack.swapweapon.<n>, ack.setformation.<n>);
   - vc       Voice Control's hard-coded lines, vc.<id>, without its billing lines.
   The xn, ack and vc words are Voice Control 3.4.01's English, exactly: ScBarks finds the clip for a line Voice Control
   is about to speak by its words. ScVoiceLines.cs is this list for the game (gencs writes it; check says when it is
   stale).

The voices are Config/blocks.xml's Voices list (two per race and sex), plus any other folder on disk. They say every
family but the raiders' (RAIDER_FAMILIES: taunt), GRANITE's (MILITARY_FAMILIES: military) and the stranded soldier's
(SCOUT_FAMILIES: scout) or GRANITE's soldiers' (SOLDIER_FAMILIES: soldier). Round RV1: the raider
voices are Resources/RaiderVoices' <male|female>_<Race>_<Name> folders (RAIDER_TABLE: one per race and sex), plus any other
folder there; they say the raiders' families alone. Round MILv: GRANITE's voice is Resources/MilitaryVoices/
male_White_Granite (MILITARY_TABLE); it says the military family alone, and nothing else says it. Round MILi: the stranded
soldier's voice is Resources/MilitaryVoices/male_Soldier_Scout (SCOUT_TABLE: a military voice, named without a race); it
says the scout family alone, and nothing else says it. Round MILVO: GRANITE's soldiers' voices are Resources/
MilitaryVoices' <male|female>_<Race>_<Name> folders but GRANITE's (SOLDIER_TABLE: one per race and sex); they say the
soldier family, the stranded soldier's voice its IS rows, and nothing else says it. The game never mixes the sets
(ScVoice.RaiderVoices, ScVoice.MilitaryVoices: GRANITE's lines from GRANITE's folder, the stranded soldier's from his, the
Overwatch soldier's from the soldier voice ScVoice.SoldierChain deals him by race and sex).

    python -I Tools/voice_lines.py list [--new] [--family F[,F]] [--voice FOLDER] [--tsv]
        every line's key and the words it says; --new only the V2 lines; --family only those families (dialog, radio,
        horde, smalltalk, own, morale, hello, activity, talk, military, scout, soldier, greet, chatter, taunt, xn, ack, vc);
        --voice only the lines that voice has no clip for yet (a raider voice: of the raiders' families; GRANITE's: the
        military family; the stranded soldier's: the scout family and the soldier family's IS rows; a soldier's: the
        soldier family);
        --tsv key<TAB>words
    python -I Tools/voice_lines.py check [--keys]
        the lines (a token with no spoken part, a key used twice), ScVoiceLines.cs, then per voice (the residents', then
        the raiders', then GRANITE's, the stranded soldier's and GRANITE's soldiers'): the lines not recorded yet, family by
        family (a soldier's grouped by where they play), and clips no line of that set uses - a
        raider line in a resident's voice is one, and the other way round, and any line of another set in GRANITE's or a
        military line outside it (--keys also lists the keys of a voice with no folder yet). A line not recorded yet is no
        failure (it plays once its clip is there; GRANITE's say which round plays them); a problem, a stale table or a stray
        clip is (exit code 1), and so is a raider voice of RAIDER_TABLE missing a line (round RV1: those are recorded in
        full)
    python -I Tools/voice_lines.py cost
        characters per voice (about one ElevenLabs credit each): per family, the new lines, the full set, and what each
        voice still lacks (a resident's of the residents' families, a raider voice's of the raiders', a soldier's of the
        soldier family)
    python -I Tools/voice_lines.py sidecars [--new] [--family F[,F]] [--voice FOLDER]
        write <key>.txt (the words it says) into every voice folder that exists, and GRANITE's and the soldier's
        (MILITARY_TABLE, SCOUT_TABLE, made if missing) (--voice: that one, made if missing) - the raiders' families into the
        raider voices only, the military family into GRANITE's only, the scout family into the soldier's only, the soldier
        family into GRANITE's soldiers' (a folder that exists, or --voice) and its IS rows into the stranded soldier's, every
        other family into the residents' only
    python -I Tools/voice_lines.py gencs
        write ScVoiceLines.cs from NEW, OWN, MORALE, HELLO, GREET_TAGS, ALIASES (and SCOUT_STATEMENTS), ACTIVITY, TALK,
        MILITARY, SCOUT and SOLDIER
"""
import xml.etree.ElementTree as ET
import csv
import io
import os
import re
import sys

MOD = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
VOICES = os.path.join(MOD, "Resources", "Voices")
# Round RV1: the raiders' own voices (ScVoice.RaiderFolder), apart from the residents'
RAIDER_VOICES = os.path.join(MOD, "Resources", "RaiderVoices")
# Round MILv: GRANITE's voice (ScVoice.MilitaryFolder), apart from both
MILITARY_VOICES = os.path.join(MOD, "Resources", "MilitaryVoices")
CS_TABLE = os.path.join(MOD, "ScVoiceLines.cs")

# The voice table when Config/blocks.xml has no Voices property (ScConfig's default is the same list).
DEFAULT_VOICES = [
    "male_White_Vane", "male_White_David", "female_White_Jessica", "female_White_Beth",
    "male_Black_Nate", "male_Black_Desmond", "female_Black_Tiffany", "female_Black_Rene",
    "male_Asian_Jasper", "male_Asian_Julian", "female_Asian_Layla", "female_Asian_Jess",
    "male_Native_NativeM1", "male_Native_NativeM2", "female_Native_NativeF1", "female_Native_NativeF2",
]
RACES = ("White", "Black", "Asian", "Native")
# Round RV1 (the casting, 2026-12-10): the raider voices, one per race and sex, Resources/RaiderVoices/<folder>; and the
# families only they say (a resident's voice never has a clip of these, a raider voice never has one of the others).
RAIDER_TABLE = [
    "male_White_Jacob", "female_White_Emma", "male_Black_Gravel", "female_Black_Zoe",
    "male_Asian_Rasp", "female_Asian_Sneer", "male_Native_Baritone", "female_Native_Smoke",
]
RAIDER_FAMILIES = ("taunt",)
# Round MILv (the user's pick, 2026-12-16: a voice designed for GRANITE, "SC GRANITE - Military Operator"): GRANITE's one
# voice, Resources/MilitaryVoices/<folder> (ScVoice.GraniteVoice), and the family only it says.
MILITARY_TABLE = ["male_White_Granite"]
MILITARY_FAMILIES = ("military",)
# Round MILi (2026-12-17): the stranded soldier's voice, Resources/MilitaryVoices/<folder> (ScVoice.ScoutVoice): a military
# voice named <male|female>_<Word>_<Name> (no race: the game deals no chain by race from that set), and the family only it says.
SCOUT_TABLE = ["male_Soldier_Scout"]
SCOUT_FAMILIES = ("scout",)
# Round MILVO (the casting, 2026-12-20): GRANITE's soldiers' voices, a man and a woman per race,
# Resources/MilitaryVoices/<folder> (ScVoice.SoldierChain deals the Overwatch soldier one by race and sex, the raiders' way),
# and the family only they say (SOLDIER, every line of it). The stranded soldier's voice (SCOUT_TABLE) says SOLDIER's rows
# marked IS too; no other voice says any of it.
SOLDIER_TABLE = [
    "male_White_Soldier", "female_White_Soldier", "male_Black_Soldier", "female_Black_Soldier",
    "male_Asian_Soldier", "female_Asian_Soldier", "male_Native_Soldier", "female_Native_Soldier",
]
SOLDIER_FAMILIES = ("soldier",)

# Lines of other mods that SC voices, keyed "<dialog>.<statement>": 0-XNPCCore's greeting, at the root of every talk
# (SdcsNPC_start in its Localization.csv).
EXTRA = {
    "SdcsNPC.start": "Hello friend, how can I help you?",
}

# What a voice says of a statement whose words carry tokens (generated names and numbers can't be voiced): the
# token-free part. The panel shows the whole line.
SPOKEN = {
    # EV2, the impostor: the community's name is shown, not said
    "scEvImpTalk": "Careful how you talk to me. I'm with the big group around here. We run things.",
    "scEncAboutReply": "It's not much, but it keeps the dead out and the rain off. These people are mine to look after.",
    "scEncWhereReply": "You'll want to talk to the one in charge, not me.",
    "scEncEnlisted": "Right behind you. Say the word when you want me to head back.",
    "scEncEnlistConfirm": "I could come along and watch your back for a while.",
    "scEncRecruitConfirm": "Leave my people? I've thought about it more than once. If you'll have me, I'm in.",
    # E12: the whole group's answer to "Would your people join ours?" ({joinfacts}: how many, what they bring, how they come)
    "scEncJoinConfirm": "All of us? We've talked about it more than once. If you'll have us, we're yours, and we'll bring what we have.",
    # E13a: a drifter band's answers - where they head ({bandwhere}: the place, how far, which way), and "Come to our place."
    # said yes to ({bandjoinfacts}: how many, and that they make their own way)
    "scBandWhereReply": "Somewhere with walls and a roof, if it's still standing.",
    "scBandComeConfirm": "You'd take in strangers off the road? All of us? Then we'll come, and gladly.",
}

# Statements that hold only a line picked at runtime ({reqask}, {reqwait}, {reqreply}, {reqnone}; E7's {giftreply}; round
# MIL6: a GRANITE patrol's {ptgreet}, {ptback}, {ptreply}, {ptwork}, the soldiers' own lines: SOLDIER's PT; round MIL6b: a
# downed pilot's {pltalk}: SOLDIER's PL): no clip of their own.
RUNTIME_STATEMENTS = {"scEncReqNothing", "scEncReqOffer", "scEncReqWaiting", "scEncReqReply", "scEncGiftReply",
                      "scPatrolSt", "scPatrolAgainSt", "scPatrolReplySt", "scPatrolWorkSt", "scMilPilotSt",
                      "scEventSt"}      # round EV1: {event}, the words of a random event (the family event)

# Round vo10 (2026-11-28): statements that say another statement's words, so they play that one's clip (ScVoice.ClipFor
# tries the alias after the statement's own keys; gencs writes this as ScVoiceLines.Aliases). An alias is no line of its
# own: it has no clip and no sidecar, and a clip of it in a voice folder is a stray clip (check fails), so a recording is
# never copied under its name. Round MP7's wild-survivor favor reuses the community favor's "It's on your map." line.
ALIASES = {
    "scMp7PoiMarkedSt": "scPoiMarked",
}
# ScEncRequests' runtime lines: every Localization key of these stems (the stem itself, or stem_...) whose row is a dialog
# statement (a UI key named alike is no line), and the fixed ones.
RUNTIME_FAMILIES = ["scEncAsk", "scEncWait", "scEncAccepted", "scEncFound", "scEncThanks", "scEncDeclined", "scEncThink",
                    "scEncCantDo"]
RUNTIME_FIXED = ["scEncReqNothingLine", "scEncReqGone", "scEncReqNotCleared", "scEncReqNotCarried",
                 "scEncGiftRefuseCap", "scEncGiftRefuseSoon",     # E7: a gift refused (the thanks are scEncThanks_gift_*)
                 # E9: an ally's answers on the radio and their fighter's hello - said outside a talk (ScEncCalls shows them
                 # as tells; since round m1v they are said aloud too: ScEncRadio - on the radio, the fighter in person)
                 "scEncCallFighterSaid", "scEncCallDropSaid", "scEncCallFailSaid", "scEncCallHello",
                 # E10: a raider enclave's words on the radio - its demand, paid, refused (ScEncRaids shows them as tells;
                 # since round m1v they are said aloud on the radio too: ScEncRadio)
                 "scEncRaidDemandSaid", "scEncRaidPaidSaid", "scEncRaidRefusedSaid",
                 # E11: a Friendly or Allied group's words on the radio as it moves - lost too many, the dead next door,
                 # the console's (ScEncMoves shows them as tells; since round m1v they are said aloud on the radio too: ScEncRadio)
                 "scEncMoveLostSaid", "scEncMoveNestSaid", "scEncMoveSaid",
                 # E12: a leader whose whole group joins you, after "Welcome to the community." - making their own way, or
                 # following you (ScEncJoin shows them as a tell as the talk closes; since round m1v the leader says them aloud,
                 # in person: ScEncRadio)
                 "scEncJoinSaid", "scEncJoinSaidFollow",
                 # E13a: drifters you helped fight off the dead, and a drifter band's answer as it joins you (ScBands shows them
                 # as tells; since round m1v they are said aloud too, in person or on the radio: ScEncRadio. The siege call and
                 # the request offer go through ScEncRadio as well, keyed scEncSiegeCallSaid_1..3 and scEncReqHeardSaid_<kind>,
                 # and the siege's call again at half time, scEncSiegeHurrySaid (its words: that Localization row); they join
                 # this list once round V-b records them)
                 "scBandThanksSaid", "scBandJoinSaid",
                 # C1: a resident's words on a work shift - "That's all for now." answered as the talk closes (ScVoice.SayAfterTalk
                 # plays it once recorded), and "Call to work" from the Community tab (a tell: text only, the voicing round wires
                 # its playback)
                 "scWorkEndSaid", "scWorkCallSaid",
                 # round FV4: an enclave leader's answer as you settle a survivor's debt ("So they sent you to pay up.
                 # Fine. Tell them we're square."), said in the request's reply statement (ScFavorDebt; scEncReqReply)
                 "scDebtLeader",
                 # round m1w (2026-11-17, the v9 voice inventory): V-b's enclave radio lines - the siege call (three) and its
                 # half-time hurry, and a request heard on the air (one per kind, ScEncRequests' kinds). Registered now so
                 # their recordings are expected; the round that wires them (ScEncSiege, ScEncRequests) adds their
                 # Localization rows - until then PENDING's draft words stand in
                 "scEncSiegeCallSaid_1", "scEncSiegeCallSaid_2", "scEncSiegeCallSaid_3", "scEncSiegeHurrySaid",
                 "scEncReqHeardSaid_resource", "scEncReqHeardSaid_generator", "scEncReqHeardSaid_gun",
                 "scEncReqHeardSaid_missing", "scEncReqHeardSaid_infestation"]

# Round m1w: the words of a RUNTIME_FIXED line whose Localization row does not exist yet (V-b's: the user may still reword
# them before they are recorded). A draft only - once the row exists, the row's words are used and this one is ignored.
PENDING = {
    "scEncSiegeCallSaid_1": "They're coming over the walls! Please, hurry!",
    "scEncSiegeCallSaid_2": "The dead are at our gates! We need you here, now!",
    "scEncSiegeCallSaid_3": "Can anyone hear me? They're breaking in! We can't hold them alone!",
    "scEncSiegeHurrySaid": "Where are you? We're losing the wall! Hurry!",
    "scEncReqHeardSaid_resource": "Come in, anyone. We're running short on supplies. If you can help, come talk to us.",
    "scEncReqHeardSaid_generator": "Come in, anyone. Our power's out and we need a generator. Come talk to us if you can help.",
    "scEncReqHeardSaid_gun": "Come in, anyone. Our watch is short on weapons. Come see us if you have a gun to spare.",
    "scEncReqHeardSaid_missing": "Come in, anyone. One of ours went out scavenging for supplies and hasn't come back. We could use help looking.",
    "scEncReqHeardSaid_infestation": "Come in, anyone. The dead have taken a place near us. We need help clearing it out.",
}

# R2 (round 27, research_radio_DESIGN_R2.md): a runner's words on the handheld radio (ScRadioTalk's moments: setting out,
# arriving, a good or a poor haul, trouble, heading home, almost home, a recall answered). The clip is <key>.ogg; the words
# are Localization.csv's <key>Said row (the caption). Family "radio", recorded in a round of its own (vo3).
RADIO = ["scRadioRunOut_1", "scRadioRunOut_2", "scRadioRunArrived_1", "scRadioRunArrived_2", "scRadioRunFound_1",
         "scRadioRunFound_2", "scRadioRunEmpty_1", "scRadioRunEmpty_2", "scRadioRunTrouble_1", "scRadioRunTrouble_2",
         "scRadioRunHome_1", "scRadioRunHome_2", "scRadioRunNear_1", "scRadioRecallAck_1",
         # round m1w (2026-11-17, the v9 voice inventory): the lines that were captions only - giving the run up hurt (round r2)
         # and a mining run's own arrival and poor haul (round 33c); ScRadioTalk already keys them, so they play once recorded
         "scRadioRunHurtHome_1", "scRadioRunMineArrived_1", "scRadioRunClayArrived_1", "scRadioRunDigEmpty_1"]

# vo4 (2026-11-14): the horde warnings (ScHordeVoice). At home a guard on watch: the horde gathering, first sighted, the
# all clear; away, on the radio from home: the call, the arrival, the result (held, damaged, overrun). The side words
# are ScBaseAttack.SideNames / ScHordeVoice.Sides, the American spelling with no hyphen. The clip is <key>.ogg; the words
# are Localization.csv's <key>Said row. Family "horde", recorded in a round of its own (vo4).
SIDES = ["north", "northeast", "east", "southeast", "south", "southwest", "west", "northwest"]
HORDE = (["scHordeGather_" + s for s in SIDES] + ["scHordeSpotted_" + s for s in SIDES]
         + ["scHordeClear_1", "scHordeClear_2"]
         + ["scHordeCall_" + s for s in SIDES] + ["scHordeArrived_" + s for s in SIDES]
         + ["scHordeHeld_1", "scHordeHeld_2", "scHordeDamaged_1", "scHordeDamaged_2", "scHordeOverrun_1", "scHordeOverrun_2"])

# U3 (2026-11-16): the small talk (ScSocial). Tools/smalltalk_lines.py is the pairs' one source and writes their words as
# Localization.csv's <key>Said rows, opener then answer, pair by pair; the keys are read back from there, in file order.
SMALLTALK_ROW = re.compile(r"^(scTalk(?:Open|Reply)_\d+)Said$")


def smalltalk_keys():
    """U3: every small-talk line's key (scTalkOpen_<nn>, scTalkReply_<nn>), in Localization.csv's order."""
    out = []
    for k in localization():
        m = SMALLTALK_ROW.match(k)
        if m:
            out.append(m.group(1))
    return out


# ---------------------------------------------------------------------------------------------------- the V2 lines ----
# No names or numbers, so every voice can say them. Drafts: the ideas-and-voices plan (2026-11-03).

GREET = [
    # a survivor you don't know (wild)
    ("greet.stranger.1", "Easy now. I'm not looking for trouble."),
    ("greet.stranger.2", "You're alive. That's something, these days."),
    ("greet.stranger.3", "Keep your hands where I can see them, friend."),
    ("greet.stranger.4", "Hey. You on your own out here?"),
    ("greet.stranger.5", "Don't see many people who can still talk."),
    ("greet.stranger.6", "Stay back a bit, okay? Just till I know you."),
    # someone who might join (a prospect)
    ("greet.recruit.1", "You again. Still thinking about that offer?"),
    ("greet.recruit.2", "Your people doing alright?"),
    ("greet.recruit.3", "I keep hearing good things about your place."),
    ("greet.recruit.4", "Come to talk about joining up?"),
    # one of the community at home
    ("greet.member.1", "Good to see you back in one piece."),
    ("greet.member.2", "Quiet day. I'll take it."),
    ("greet.member.3", "Walls are holding. Mostly."),
    ("greet.member.4", "There's coffee. Well, there's hot water."),
    ("greet.member.5", "Welcome home, boss."),
    ("greet.member.6", "Any luck out there?"),
    # one following you
    ("greet.follower.1", "Right with you."),
    ("greet.follower.2", "Where to next?"),
    ("greet.follower.3", "Say the word."),
    ("greet.follower.4", "I've got your back."),
    # one of an enclave's people
    ("greet.enclave.1", "You're on our ground. Mind your manners."),
    ("greet.enclave.2", "Leader's inside if you're here to talk."),
    ("greet.enclave.3", "Friend of ours? Then you're welcome."),
    ("greet.enclave.4", "Don't touch what isn't yours."),
]

CHATTER = [
    ("chatter.1", "Anyone else hear that last night?"),
    ("chatter.2", "I'd kill for a hot shower."),
    ("chatter.3", "We should reinforce the east wall."),
    ("chatter.4", "Remember pizza? Real pizza?"),
    ("chatter.5", "Running low on something. There's always something."),
    ("chatter.6", "I dreamt about the old days again."),
    ("chatter.7", "Those things never sleep, do they?"),
    ("chatter.8", "Somebody check the traps."),
    ("chatter.9", "It's too quiet. I don't like it."),
    ("chatter.10", "One more day. That's the job."),
    ("chatter.11", "I miss music. Real music."),
    ("chatter.12", "Watch the tree line."),
]

TAUNT = [
    # spots you / starts attacking you
    ("taunt.spot.1", "Well, well. Look what crawled out of its hole."),
    ("taunt.spot.2", "Fresh meat! Light 'em up!"),
    ("taunt.spot.3", "Drop your shit and walk away. Last chance."),
    ("taunt.spot.4", "Wrong fucking road, friend."),
    ("taunt.spot.5", "There you are, you little shit."),
    ("taunt.spot.6", "Everything you've got is ours now."),
    ("taunt.spot.7", "Get 'em! Get that fucker!"),
    ("taunt.spot.8", "Nowhere to run, asshole!"),
    ("taunt.spot.9", "This is our turf, and you're trespassing."),
    ("taunt.spot.10", "Oh, you just made my fucking day."),
    ("taunt.spot.11", "Light 'em up!"),
    ("taunt.spot.12", "I'm gonna wear your boots home."),
    # goes to look at a noise
    ("taunt.search.1", "Come out, come out, you little fuck."),
    ("taunt.search.2", "I can smell you, asshole."),
    ("taunt.search.3", "Check the corners. They're close."),
    ("taunt.search.4", "You can't hide forever, shithead."),
    ("taunt.search.5", "Make it easy on yourself. Come on out."),
    ("taunt.search.6", "Heard something over there. Go look."),
    ("taunt.search.7", "I know you're in here."),
    ("taunt.search.8", "Quit hiding. It's only gonna hurt more."),
    # loses you
    ("taunt.lost.1", "Where the fuck did they go?"),
    ("taunt.lost.2", "Lost 'em. Shit."),
    ("taunt.lost.3", "Run, then. We'll find you."),
    ("taunt.lost.4", "Fucking coward ran off."),
    ("taunt.lost.5", "Next time, asshole. Next time."),
    ("taunt.lost.6", "Keep your eyes open. They'll be back."),
    # hit by you
    ("taunt.hit.1", "Ah, fuck! You'll pay for that!"),
    ("taunt.hit.2", "Lucky shot, asshole!"),
    ("taunt.hit.3", "That all you got?"),
    ("taunt.hit.4", "Oh, now you're fucking dead!"),
    ("taunt.hit.5", "Shit! Shit!"),
    ("taunt.hit.6", "You're gonna regret that."),
    ("taunt.hit.7", "Is that a fucking joke?"),
    ("taunt.hit.8", "Bastard! I'm gonna gut you!"),
    ("taunt.hit.9", "That tickled, you prick."),
    ("taunt.hit.10", "Big mistake. Big fucking mistake."),
    # killed you
    ("taunt.killed.1", "Stay down."),
    ("taunt.killed.2", "Strip 'em. Take everything."),
    ("taunt.killed.3", "Told you. Our fucking turf."),
    ("taunt.killed.4", "Another one for the pile."),
    ("taunt.killed.5", "Shoulda walked away."),
    ("taunt.killed.6", "Dumb shit never stood a chance."),
    ("taunt.killed.7", "Check the pockets. Boots too."),
    ("taunt.killed.8", "That's what you get."),
    ("taunt.killed.9", "Somebody drag this piece of shit off the road."),
    ("taunt.killed.10", "Rest easy, asshole. We'll take it from here."),
    # nobody to fight
    ("taunt.idle.1", "Quiet out here. Too fucking quiet."),
    ("taunt.idle.2", "Who's on watch? Christ."),
    ("taunt.idle.3", "Should've hit that trader when we had the chance."),
    ("taunt.idle.4", "My boots are falling apart."),
    ("taunt.idle.5", "Boss better split it fair this time, or I swear to God."),
    ("taunt.idle.6", "Heard engines last night."),
    ("taunt.idle.7", "I'd kill for a real cigarette."),
    ("taunt.idle.8", "One more can of beans and I'm gonna shoot myself."),
    ("taunt.idle.9", "Stop looking at my share."),
    ("taunt.idle.10", "Those settlers are sitting fat behind their walls."),
    ("taunt.idle.11", "Smells like rain. And shit."),
    ("taunt.idle.12", "Keep it down. Dead heads hear everything."),
    ("taunt.idle.13", "Next place we hit, I get first pick."),
    ("taunt.idle.14", "Fuck this cold."),
    # dies
    ("taunt.dying.1", "No... not like this..."),
    ("taunt.dying.2", "Fuck... you..."),
    ("taunt.dying.3", "Somebody... help me..."),
    ("taunt.dying.4", "Shit... I can't feel my..."),
    ("taunt.dying.5", "You... motherfucker..."),
    ("taunt.dying.6", "Goddamn it..."),
    # badly hurt
    ("taunt.retreat.1", "Fall back! Fall back!"),
    ("taunt.retreat.2", "Pull out! This is fucked!"),
    ("taunt.retreat.3", "Not worth it! Move!"),
    ("taunt.retreat.4", "Screw this, I'm out!"),
    ("taunt.retreat.5", "Back off! Regroup!"),
    ("taunt.retreat.6", "They're chewing us up! Go!"),
    # round RV1: swings wide to come at your side (0-XNPCCore's flank move)
    ("taunt.flank.1", "Going wide! Keep 'em busy!"),
    ("taunt.flank.2", "I'll take the side. Pin 'em down!"),
    ("taunt.flank.3", "Circling around!"),
    ("taunt.flank.4", "Flank 'em! Go, go!"),
    ("taunt.flank.5", "Keep 'em looking at you. I've got the side."),
    ("taunt.flank.6", "Coming around behind you, asshole."),
    # round RV1: gets into cover and shoots (0-XNPCCore's take-cover move)
    ("taunt.cover.1", "Keep their heads down!"),
    ("taunt.cover.2", "Suppressing! Move up!"),
    ("taunt.cover.3", "Pin that fucker down!"),
    ("taunt.cover.4", "I've got cover! Push!"),
    ("taunt.cover.5", "Eat lead, asshole!"),
    ("taunt.cover.6", "Don't let 'em breathe!"),
    # round RV1: a big hit drops it to a knee or flat (0-XNPCCore's bandit stagger)
    ("taunt.stagger.1", "Fuck! Get off me!"),
    ("taunt.stagger.2", "Agh! Shit, shit!"),
    ("taunt.stagger.3", "That fucking hurt!"),
    ("taunt.stagger.4", "Ugh... bastard..."),
    ("taunt.stagger.5", "Get up, get up, get up!"),
    ("taunt.stagger.6", "Oh, you're dead for that."),
    # round RV1: its gun reloads in a fight
    ("taunt.reload.1", "Reloading!"),
    ("taunt.reload.2", "Cover me, I'm dry!"),
    ("taunt.reload.3", "Changing mags!"),
    ("taunt.reload.4", "Out! Fucking out!"),
    ("taunt.reload.5", "Gimme a second!"),
    # round RV1: another raider near it died
    ("taunt.allydown.1", "They got one of ours!"),
    ("taunt.allydown.2", "We've got one down! Kill that fucker!"),
    ("taunt.allydown.3", "You're gonna pay for that!"),
    ("taunt.allydown.4", "Shit! We lost one!"),
    ("taunt.allydown.5", "That was my friend, you piece of shit!"),
    ("taunt.allydown.6", "Somebody grab their gear!"),
    # round RV1: the player it fights is badly hurt
    ("taunt.hurt.1", "You're bleeding out, asshole!"),
    ("taunt.hurt.2", "Look at you. You're done."),
    ("taunt.hurt.3", "Finish 'em!"),
    ("taunt.hurt.4", "Crawl, you little shit. Crawl."),
    ("taunt.hurt.5", "One more and they're done!"),
    ("taunt.hurt.6", "Almost over now. Hold still."),
    # round RV1: walks off from where you died (0-XNPCCore's bag truce)
    ("taunt.truce.1", "Take your shit and get lost."),
    ("taunt.truce.2", "We're done here. Move out."),
    ("taunt.truce.3", "Lesson learned? Good."),
    ("taunt.truce.4", "Grab it and run. We won't ask twice."),
    ("taunt.truce.5", "Leave the body. Let the dead heads have it."),
]

# 0-XNPCCore's say-lines (Voice Control 3.4.01 SayLineTexts.Lines; the last one a stand-in for "I need <item> for that.")
XN = [
    ("xn.ammo.dry", "I'm out of ammo."),
    ("xn.loot.full", "My pack is full."),
    ("xn.loot.done", "Nothing left here."),
    ("xn.harvest.done", "No more trees here."),
    ("xn.harvest.notool", "I need an axe for that."),
    ("xn.harvest.broken", "My axe is broken."),
    ("xn.mine.done", "No more rocks here."),
    ("xn.mine.notool", "I need a pickaxe for that."),
    ("xn.mine.broken", "My pickaxe is broken."),
    ("xn.clay.done", "No more clay here."),
    ("xn.clay.notool", "I need a shovel for that."),
    ("xn.clay.broken", "My shovel is broken."),
    ("xn.pick.done", "Nothing left to pick here."),
    ("xn.butcher.done", "No more meat here."),
    ("xn.butcher.notool", "I need a knife for that."),
    ("xn.basekeep.notool", "I need a hammer for that."),
    ("xn.basekeep.nobase", "There's no base here to keep."),
    ("xn.basekeep.remembered", "Base remembered."),
    ("xn.medic.firstaid", "Applying first aid."),
    ("xn.vehicle.wait", "I'll get in when you do."),
    ("xn.vehicle.noroom", "No room."),
    ("xn.vehicle.far", "I'm too far away."),
    ("xn.basekeep.need", "I need more materials for that."),
    # Round m1w (2026-11-17, the v9 voice inventory): 0-XNPCCore 3.4.06's say-lines SC had not voiced. ScBarks finds a say-line by
    # its id first (P1: xn.<line id>; an argument line's id without its ":<argument>"), so the variants (.2, .3), the
    # argument lines (the last six) and xn.gift.thanks.1 (the user's wording, longer than Voice Control's "Thank you.") say
    # SC's own words, and the caption shows them; the others keep Voice Control 3.4.06's English, so their words match as
    # well. xn.craft.fuel's exact words also beat the basekeep.need stand-in.
    ("xn.gift.thanks.1", "Thank you. I won't forget this."),
    ("xn.gift.thanks.2", "Thanks. I'll put it to good use."),
    ("xn.gift.thanks.3", "That's good of you. Thank you."),
    ("xn.gift.full", "I can't carry any more of that."),
    ("xn.gift.notneeded", "I've no use for that."),
    ("xn.downed.down.1", "Argh... I'm down! Help me!"),
    ("xn.downed.down.2", "I'm hit! I can't get up!"),
    ("xn.downed.down.3", "I'm down! Somebody get to me!"),
    ("xn.craft.done", "I'm done crafting."),
    ("xn.craft.cant", "I can't make that."),
    ("xn.craft.noreach", "I can't get to it."),
    ("xn.craft.lost", "I forgot what I was making."),
    ("xn.craft.busy", "That station is busy."),
    ("xn.craft.fuel", "I need fuel for that."),
    ("xn.patrol.none", "I don't have a patrol route yet. Show me one first."),
    ("xn.patrol.far", "My patrol route is far from here. Show me a new one."),
    ("xn.ammo.switched", "Switching ammo."),
    ("xn.ammo.same", "I'm already using that."),
    ("xn.ammo.none", "I don't have any of that."),
    ("xn.ammo.nogun", "I'm not holding a gun."),
    ("xn.ammo.unknown", "My gun doesn't take that."),
    ("xn.give.atfeet", "I put it at your feet."),
    ("xn.book.later", "I'll read that one later."),
    ("xn.book.nothing", "I already know what that one teaches."),
    ("xn.book.notbook", "I can't learn anything from that."),
    ("xn.book.none", "I have nothing new to read."),
    ("xn.loot.resume", "Back to it."),
    ("xn.craft.noclaim", "I can only use that inside your land claim."),
    ("xn.craft.trader", "I can't use that in a trader's area."),
    ("xn.craft.inuse", "Someone's already using that."),
    ("xn.book.recipe", "Now I know how to make something new."),
    ("xn.book.read", "Read them all. I learned a few things."),
    ("xn.book.skill", "That one taught me something useful."),
    # Round N35p (2026-12-10): 0-XNPCCore's public 3.5.00 say-lines whose exact words are known (its Localization.csv,
    # the English of the line ids SdcsSayLine.Say is handed). ScBarks finds them by their id; the rest of that build's new
    # lines (drive.nofuel, drive.lowfuel, inv.gave.N, inv.took.N, craft.queuefull, the other mine.done.<ore> lines and the
    # lines only Voice Control words) wait for their words: TESTING.md's round N35p capture session logs them.
    ("xn.drive.handturn", "Sit tight while I turn the gyro round."),
    ("xn.drive.movegyro", "You need to move the gyro."),
    ("xn.drive.servicenothing", "It's full and in good shape."),
    ("xn.drive.servicenone", "I've got no gas cans or repair kits."),
    ("xn.mine.done.iron", "No more iron here."),
]

# Voice Control's order acknowledgements: phrasetriggers.xml's English responses of the enabled triggers (0-XNPCCore
# 3.4.01), keyed ack.<ActionType lowercased>[.<ActionParam, non-alphanumerics as _>].<n> - except the weapon swap and the
# formations, which get one generic family each at the end.
ACK = [
    ("ack.followplayer.1", "On it. I'll stick close."),
    ("ack.followplayer.2", "Alright, let's move together."),
    ("ack.followplayer.3", "Right behind you."),
    ("ack.stopfollow.1", "Understood. I'll hold position."),
    ("ack.stopfollow.2", "I'll wait right here."),
    ("ack.stopfollow.3", "Got it, staying put."),
    ("ack.guardhere.1", "I've got this spot covered. Stay safe."),
    ("ack.guardhere.2", "Consider it done. I'll keep an eye out."),
    ("ack.guardhere.3", "I'll watch this area."),
    ("ack.guardreturn.1", "I'll patrol and come back to you."),
    ("ack.guardreturn.2", "I'll guard and return to you."),
    ("ack.guardreturn.3", "On it."),
    ("ack.wander.1", "I'll scout the area."),
    ("ack.wander.2", "On it, looking around."),
    ("ack.wander.3", "Recon mode."),
    ("ack.loot.1", "I'll scavenge what I can find."),
    ("ack.loot.2", "I'll look for supplies."),
    ("ack.loot.3", "On it."),
    ("ack.loothere.1", "I'll clear this place out."),
    ("ack.loothere.2", "I'll search this area."),
    ("ack.loothere.3", "On it, I'll loot here."),
    ("ack.harvesthere.1", "I'll chop some wood."),
    ("ack.harvesthere.2", "On it, cutting trees."),
    ("ack.harvesthere.3", "I'll gather wood here."),
    ("ack.minehere.1", "I'll mine some stone."),
    ("ack.minehere.2", "On it, breaking rocks."),
    ("ack.minehere.3", "I'll gather stone here."),
    ("ack.minehere.iron.1", "I'll mine some iron."),
    ("ack.minehere.iron.2", "On it, getting iron."),
    ("ack.minehere.coal.1", "I'll mine some coal."),
    ("ack.minehere.coal.2", "On it, getting coal."),
    ("ack.minehere.lead.1", "I'll mine some lead."),
    ("ack.minehere.lead.2", "On it, getting lead."),
    ("ack.minehere.shale.1", "I'll mine some shale."),
    ("ack.minehere.shale.2", "On it, getting shale."),
    ("ack.minehere.nitrate.1", "I'll mine some nitrate."),
    ("ack.minehere.nitrate.2", "On it, getting nitrate."),
    ("ack.digclayhere.1", "I'll dig some clay."),
    ("ack.digclayhere.2", "On it, digging for clay."),
    ("ack.digclayhere.3", "I'll gather clay here."),
    ("ack.pickhere.plants.1", "I'll pick some plants."),
    ("ack.pickhere.plants.2", "On it, gathering plants."),
    ("ack.pickhere.crops.1", "I'll harvest the crops."),
    ("ack.pickhere.crops.2", "On it, harvesting."),
    ("ack.butcherhere.1", "I'll butcher what's around here."),
    ("ack.butcherhere.2", "On it, skinning."),
    ("ack.butcherhere.3", "I'll process the carcasses here."),
    ("ack.repairhere.1", "I'll keep the base repaired."),
    ("ack.repairhere.2", "On it."),
    ("ack.repairhere.3", "Repairing the base."),
    ("ack.baserepairhere.1", "Base repair. Worst damage first."),
    ("ack.baserepairhere.2", "On it."),
    ("ack.baserepairhere.3", "Most damaged first."),
    ("ack.combatrepairhere.1", "Combat repair. I'll patch what they hit."),
    ("ack.combatrepairhere.2", "On it."),
    ("ack.combatrepairhere.3", "Under fire, I'll keep it up."),
    ("ack.rememberbase.1", "I'll remember the base."),
    ("ack.rememberbase.2", "On it, I'll take a snapshot."),
    ("ack.rememberbase.3", "Saving the base layout."),
    ("ack.medicon.1", "I'll look after everyone."),
    ("ack.medicon.2", "On it, I'll tend the whole party."),
    ("ack.medicon.3", "Medic duty, understood."),
    ("ack.medicoff.1", "Back to just looking after you."),
    ("ack.medicoff.2", "Understood, I'll stop."),
    ("ack.medicoff.3", "Medic duty off."),
    ("ack.vehicle.in.1", "Getting in."),
    ("ack.vehicle.in.2", "Coming."),
    ("ack.vehicle.out.1", "Getting out."),
    ("ack.vehicle.out.2", "Okay."),
    ("ack.minehere.rocks.1", "I'll break some rocks."),
    ("ack.minehere.rocks.2", "On it, gathering stone."),
    ("ack.jumpdown.1", "Jumping."),
    ("ack.jumpdown.2", "On it, finding an edge."),
    ("ack.setpatrolpoint.1", "I'll follow you and remember the route."),
    ("ack.setpatrolpoint.2", "Lead the way, I'm recording."),
    ("ack.setpatrolpoint.3", "On it, walking the path."),
    ("ack.patrol.1", "I'll patrol this route."),
    ("ack.patrol.2", "On it, starting the patrol."),
    ("ack.patrol.3", "Route locked in."),
    ("ack.cancelpatrolrecord.1", "Cancelled, clearing the path."),
    ("ack.cancelpatrolrecord.2", "Never mind, I'll stay here."),
    ("ack.cancelpatrolrecord.3", "Path recording aborted."),
    ("ack.setfollowdistance.1.1", "I'll stay close."),
    ("ack.setfollowdistance.1.2", "Right behind you."),
    ("ack.setfollowdistance.1.3", "Got it."),
    ("ack.setfollowdistance.5.1", "I'll give you room."),
    ("ack.setfollowdistance.5.2", "Backing up."),
    ("ack.setfollowdistance.5.3", "Got it."),
    ("ack.setfollowdistance.2_5.1", "Back to normal."),
    ("ack.setfollowdistance.2_5.2", "Got it."),
    ("ack.movetoposition.1", "On my way."),
    ("ack.movetoposition.2", "Moving there."),
    ("ack.setcrouch.1.1", "Down."),
    ("ack.setcrouch.1.2", "Taking cover."),
    ("ack.setcrouch.1.3", "Got it."),
    ("ack.setcrouch.2.1", "Up."),
    ("ack.setcrouch.2.2", "Rising."),
    ("ack.setcrouch.2.3", "Yes."),
    ("ack.setcrouch.0.1", "Copy."),
    ("ack.setcrouch.0.2", "On it."),
    ("ack.setcrouch.0.3", "As you say."),
    ("ack.settacticalmode.1.1", "Tactical mode on."),
    ("ack.settacticalmode.1.2", "Locked in."),
    ("ack.settacticalmode.1.3", "Command only."),
    ("ack.settacticalmode.0.1", "At ease."),
    ("ack.settacticalmode.0.2", "Normal mode."),
    ("ack.settacticalmode.0.3", "Relaxing."),
    ("ack.dismiss.1", "Good luck out there. Stay safe."),
    ("ack.dismiss.2", "Understood. I'll go my own way."),
    ("ack.dismiss.3", "Take care of yourself."),
    ("ack.pickup.1", "Alright, I'm on."),
    ("ack.pickup.2", "Got on. Let's move."),
    ("ack.hire.1", "Let's talk about it."),
    ("ack.hire.2", "Sure, let's see what we can work with."),
    ("ack.hire.3", "Alright, let's discuss terms."),
    ("ack.giveitem.foodCornMeal.1", "Here, eat up. You look like you could use it."),
    ("ack.giveitem.foodCornMeal.2", "Take this, you need it more than me."),
    ("ack.giveitem.drinkJarBoiledWater.1", "Thirsty? Take this \u2014 it's all I've got!"),
    ("ack.giveitem.drinkJarBoiledWater.2", "Here, drink up."),
    ("ack.giveitem.meleeToolRepairT0StoneAxe.1", "Take this. You'll need it out there."),
    ("ack.giveitem.meleeToolRepairT0StoneAxe.2", "Here, this axe is sturdy."),
    ("ack.giveitem.ammo9mmBulletBall.1", "Here. Keep it close \u2014 the dead don't stop coming."),
    ("ack.giveitem.ammo9mmBulletBall.2", "Take it, you'll need it."),
    ("ack.giveitem.gunHandgunT0PipePistol.1", "Be careful with it. Ammo's scarce."),
    ("ack.giveitem.gunHandgunT0PipePistol.2", "Here, stay sharp."),
    ("ack.giveitem.medicalFirstAidBandage.1", "Here, apply these. You'll be back on your feet soon."),
    ("ack.giveitem.medicalFirstAidBandage.2", "Take this, it'll help."),
    ("ack.opentraderinventory.1", "Take a look at my wares."),
    ("ack.opentraderinventory.2", "Here, have a look at what I've got."),
    ("ack.opentraderinventory.3", "Go ahead, take a look."),
    ("ack.opentraderinventory.4", "Let me show you what I've been carrying."),
    ("ack.opentraderinventory.5", "Sure, let's see what we can work with."),
    ("ack.opentraderinventory.6", "Of course, take your time."),
    ("ack.openinventory.1", "Take a look. Let me know if you need anything."),
    ("ack.openinventory.2", "Here, have a look at what I've got."),
    ("ack.openinventory.3", "Go ahead, take a look."),
    ("ack.openinventory.4", "Let me show you what I've been carrying."),
    ("ack.openinventory.5", "Sure, let's see what we can work with."),
    ("ack.openinventory.6", "Of course, take your time."),
    ("ack.setengage.1.1", "Weapons free."),
    ("ack.setengage.1.2", "Engaging."),
    ("ack.setengage.1.3", "On it."),
    ("ack.setengage.0.1", "Covering you."),
    ("ack.setengage.0.2", "Defensive only."),
    ("ack.setengage.0.3", "Understood."),
    ("ack.setengage.2.1", "Holding fire."),
    ("ack.setengage.2.2", "Your call."),
    ("ack.setengage.2.3", "Standing down."),
    ("ack.setengage.3.1", "Breaking off."),
    ("ack.setengage.3.2", "Falling back."),
    ("ack.setengage.3.3", "Coming back."),
    # one generic family for every weapon swap (Voice Control names the weapon: 100 lines verbatim)
    ("ack.swapweapon.1", "Switching."),
    ("ack.swapweapon.2", "Swapping weapons."),
    ("ack.swapweapon.3", "Got it, switching."),
    ("ack.swapweapon.4", "One sec."),
    ("ack.swapweapon.5", "Changing up."),
    ("ack.swapweapon.6", "On it."),
    # one generic family for every formation (Voice Control names the side: 38 lines verbatim)
    ("ack.setformation.1", "In position."),
    ("ack.setformation.2", "Taking my spot."),
    ("ack.setformation.3", "Got my side."),
    ("ack.setformation.4", "Moving into position."),
    ("ack.setformation.5", "Holding my sector."),
    ("ack.setformation.6", "Formation, got it."),
    # Round m1w (2026-11-17, the v9 voice inventory): 0-XNPCCore 3.4.06's role and emote replies (phrasetriggers.xml's English).
    # Spoken orders find them by their words; the order wheel's Roles and Emotes pages by the order (ScVoiceRoutes, P2).
    ("ack.roleon.cook.1", "I'll handle the cooking."),
    ("ack.roleon.cook.2", "Kitchen duty, got it."),
    ("ack.roleoff.cook.1", "No more cooking for me."),
    ("ack.roleoff.cook.2", "Understood, I'll stop cooking."),
    ("ack.roleon.blacksmith.1", "I'll run the forge."),
    ("ack.roleon.blacksmith.2", "Smithing, got it."),
    ("ack.roleoff.blacksmith.1", "No more smithing for me."),
    ("ack.roleoff.blacksmith.2", "Understood, I'll leave the forge."),
    ("ack.roleon.chemist.1", "I'll handle the chemistry."),
    ("ack.roleon.chemist.2", "Chemistry station, got it."),
    ("ack.roleoff.chemist.1", "No more chemistry for me."),
    ("ack.roleoff.chemist.2", "Understood, I'll stop mixing."),
    ("ack.roleon.crafter.1", "I'll work the bench."),
    ("ack.roleon.crafter.2", "Workbench duty, got it."),
    ("ack.roleoff.crafter.1", "No more bench work for me."),
    ("ack.roleoff.crafter.2", "Understood, I'll leave the workbench."),
    ("ack.emote.wave.1", "Hey there!"),
    ("ack.emote.wave.2", "Hi!"),
    ("ack.emote.salute.1", "Yes, sir!"),
    ("ack.emote.salute.2", "Reporting for duty."),
    ("ack.emote.fistbump.1", "Respect."),
    ("ack.emote.fistbump.2", "Nice one."),
    ("ack.emote.stretch.1", "Good idea, I'm stiff."),
    ("ack.emote.stretch.2", "Ahh, that's better."),
    ("ack.emote.warmup.1", "Limbering up."),
    ("ack.emote.warmup.2", "Getting the blood moving."),
    ("ack.emote.dance.1", "Watch this!"),
    ("ack.emote.dance.2", "Okay, just one dance."),
    ("ack.emote.flipoff.1", "Gladly."),
    ("ack.emote.flipoff.2", "Here's what I think."),
    ("ack.emote.insult.1", "Hey, ugly!"),
    ("ack.emote.insult.2", "Is that all you've got?"),
    ("ack.emote.loser.1", "Loser!"),
    ("ack.emote.loser.2", "Total loser."),
    ("ack.emote.threaten.1", "Come and try it."),
    ("ack.emote.threaten.2", "You don't want this."),
    # Round N35p (2026-12-10): 0-XNPCCore's public 3.5.00 order replies (phrasetriggers.xml's English) of the families SC had
    # no line in: the driving orders (the Driver role, who drives, hover, land, come get me, refuel, drive to), and the
    # replies of orders SC had not voiced yet. Spoken orders find them by family, the order wheel by ScVoiceRoutes.FamilyFor.
    ("ack.comehere.1", "Coming right back."),
    ("ack.comehere.2", "I'll be right there."),
    ("ack.driveron.1", "I'll keep the wheel then."),
    ("ack.driveron.2", "On it, driving duty."),
    ("ack.driveron.3", "While you are out, the wheel is mine."),
    ("ack.driveroff.1", "Wheel duty off then."),
    ("ack.driveroff.2", "Understood, I'll get out with you now."),
    ("ack.driveroff.3", "No more driving for me."),
    ("ack.vehicle.drive.1", "On it, I'm at the wheel."),
    ("ack.vehicle.drive.2", "Take your hands off."),
    ("ack.vehicle.illdrive.1", "Over to you then."),
    ("ack.vehicle.illdrive.2", "The wheel is yours."),
    ("ack.vehicle.hover.1", "Holding right here."),
    ("ack.vehicle.hover.2", "Circling over us."),
    ("ack.vehicle.land.1", "Setting down."),
    ("ack.vehicle.land.2", "Landing right now."),
    ("ack.comegetme.1", "On my way to get you."),
    ("ack.comegetme.2", "Coming to pick you up."),
    ("ack.vehicle.refuel.1", "Let me take a look at it."),
    ("ack.vehicle.refuel.2", "I'll see what it needs."),
    ("ack.driveto.1", "I'll take us there."),
    ("ack.driveto.2", "Hold on, we're rolling."),
    ("ack.stealthkill.1", "Going quiet."),
    ("ack.poiclear.1", "I'll clear it, room by room."),
    ("ack.poiclear.2", "On it - I'll show you the way."),
    ("ack.setammo.kind_ap.1", "Armor piercing."),
    ("ack.setammo.kind_ap.2", "Loading AP."),
    ("ack.setammo.kind_hp.1", "Hollow points."),
    ("ack.setammo.kind_hp.2", "Loading hollow points."),
    ("ack.setammo.kind_standard.1", "Standard rounds."),
    ("ack.setammo.kind_standard.2", "Back to standard."),
    ("ack.setammo.kind_slug.1", "Slugs."),
    ("ack.setammo.kind_slug.2", "Loading slugs."),
    ("ack.setammo.kind_breaching.1", "Breaching slugs."),
    ("ack.setammo.kind_breaching.2", "Loading breaching slugs."),
    ("ack.setammo.kind_flaming.1", "Flaming arrows."),
    ("ack.setammo.kind_flaming.2", "Loading flaming arrows."),
    ("ack.setammo.kind_exploding.1", "Exploding arrows."),
    ("ack.setammo.kind_exploding.2", "Loading explosives."),
    ("ack.readbooks.1", "Let me have a look."),
    ("ack.readbooks.2", "I'll read them."),
    ("ack.setengage.4.1", "Standard."),
    ("ack.setengage.4.2", "Back to standard."),
    ("ack.setengage.4.3", "Fighting as usual."),
    ("ack.setweaponpref.ranged.1", "Going ranged."),
    ("ack.setweaponpref.ranged.2", "On the gun."),
    ("ack.setweaponpref.ranged.3", "Switching to ranged."),
    ("ack.setweaponpref.melee.1", "Going melee."),
    ("ack.setweaponpref.melee.2", "On the blade."),
    ("ack.setweaponpref.melee.3", "Switching to melee."),
    ("ack.giftitem.1", "Really? That's too kind."),
    ("ack.giftitem.2", "You didn't have to, but I'll take it."),
]

# Voice Control's hard-coded spoken lines (1-XNPCVoiceControl.dll 3.4.01), its billing lines left out.
VC = [
    ("vc.leaderless.1", "I don't take orders from just anyone. Hire me first."),
    ("vc.leaderless.2", "We're not on those terms yet. Make me an offer."),
    ("vc.leaderless.3", "I work for myself until someone proves they're worth following."),
    ("vc.leaderless.4", "You'll need to earn my trust before I follow your commands."),
    ("vc.leaderless.5", "Not interested. Convince me to join you and we'll talk."),
    ("vc.leaderless.6", "I'm not hired yet, what have you got to offer?"),
    ("vc.nothingtoshow", "I've got nothing to show you right now."),
    ("vc.swap.cant", "Sorry, I can't switch weapons right now."),
    ("vc.swap.which", "Which weapon do you want me to use?"),
    ("vc.swap.error", "Something went wrong switching weapons."),
    ("vc.swap.notcarried", "I don't have that on me."),
    ("vc.swap.noneofcat", "I'm not carrying one."),
    ("vc.swap.unknown", "I don't know which weapon that is."),
    ("vc.swap.nothing", "I'm not carrying anything."),
    ("vc.confirm.ask", "Are you sure? Say yes to confirm or no to cancel."),
    ("vc.confirm.repeat", "Say yes to confirm, or no to cancel."),
    ("vc.confirm.cancel", "Understood."),
    ("vc.patrol.show", "Follow me and I'll show you the route."),
    ("vc.patrol.go", "I'll patrol this route."),
    ("vc.patrol.cancel", "Cancelled, clearing the path."),
    ("vc.gothere.floor", "Heading over there."),
    ("vc.gothere.go", "On my way."),
    ("vc.gothere.inway", "I'm in your way, point past me."),
    ("vc.gothere.far", "That's too far."),
    ("vc.radial.unknown", "I don't know how to do that."),
    ("vc.tactical.1", "Say again?"),
    ("vc.tactical.2", "Didn't catch that."),
    ("vc.tactical.3", "Repeat the order."),
    ("vc.tactical.4", "Come again?"),
    ("vc.fallback.placeholder", "Sorry, could you say that again?"),
    ("vc.fallback.llmerror", "Hmm? My mind wandered for a second there."),
    ("vc.fallback.story", "I've seen a lot of things out here... but I'd rather not talk about it."),
    ("vc.action.follow", "On it. I'll follow you."),
    ("vc.action.stay", "Understood. I'll stay here."),
    ("vc.action.guard", "I've got this spot covered."),
    ("vc.action.trade", "Take a look at what I've got."),
    ("vc.action.give", "Here, take this."),
    ("vc.action.heal", "Let me patch you up."),
    ("vc.action.refuse", "I can't do that."),
    ("vc.bag.empty", "I am not carrying any supplies."),
    # Round m1w (2026-11-17, the v9 voice inventory): Voice Control 3.4.06's craft page with nothing to make, and its go-there
    # refusals ("I'm in your way - point past me." is vc.gothere.inway: matched without its punctuation since round m1w)
    ("vc.craft.none", "I can't make anything with what's here."),
    ("vc.gothere.cantsee", "I can't see where you mean."),
    ("vc.gothere.noline", "I can't get a clear line to that."),
    ("vc.gothere.cantreach", "I can't get to that."),
    ("vc.gothere.cantclimb", "I can't get up there."),
    # Round N35p (the review's SF1): the quiet-kill order's refusal. Its reply pool is ordered, not random
    # (phrasetriggers.xml: stalk "Going quiet.", aware target "On it.", refusal), so the refusal is a vc line: ScBarks'
    # exact-words override says it instead of a yes from ack.stealthkill (which keeps the stalk line).
    ("vc.stealthkill.noaim", "Aim at someone first."),
]

# Round m1w (2026-11-17, the v9 voice inventory, P3 and P7): SC's own lines that Voice Control speaks for it - an order's answer
# SC hands it (a refused dismiss, pick-up, hire, follow or trade; a resident's "loot" refused), the training line after a
# magazine - and SC's refusals it now says aloud itself (ScVoiceRoutes.SayRefusal: a field job, the work kit, no room in the
# party). Keyed by their Localization key, each its own family; the words are that row's text with any *emote* left out, as
# Voice Control speaks it and as ScBarks reads it at runtime (ScVoiceLines.Own is this list). Family "own".
OWN = ["scBookPracticeSaid", "scKitToolNotWeaponSaid", "scJobResidentField", "scJobResidentFollowLoot", "scJobResidentMine",
       "scVoiceNoTradeMember", "scVoiceNoPackNow", "scVoiceGoingHome", "scVoiceStays", "scVoiceWalk", "scVoiceNoHire",
       "scVoiceCantFollow", "scTrustNoHire", "scEncVoiceNoHire", "scEncVoiceStays", "scEncVoiceGoingHome",
       "scVoiceNoTradeHostile", "scFollowFullSaid",
       "scVoiceNoHireStranger"]   # round N352: one of SC's strangers refuses a paid hire (HideXnpcHireOnStrangers)
EMOTE = re.compile(r"\*[^*]+\*")

# Round vo10 (2026-11-28, the vo10 plan): the low-morale lines (ScMoraleVoice). Uneasy: a mood from LowMoraleThreshold
# to 49; Breaking: below it (a member threatening to leave counts as Breaking). (key, Localization row, tags, words): the
# words are the caption and the sidecar; the row holds the same English for Localization (check says when they differ).
# Recorded with a tone tag in front ([tired], [bitter]), which never reaches the words. The tags say where a line plays:
#   chatter  in place of an ordinary chatter line at home, while her mood is in that band;
#   talk     her talk's first line instead of "Hello friend, how can I help you?";
#   drop     the moment community morale drops into that band (the nearest member says it);
#   threat   the member threatening to leave, as she threatens and as her talk's first line.
# morale.breaking.1 and .7 speak to "you", so they are talk lines only (the user's decision 6).
MORALE_TAGS = ("chatter", "talk", "drop", "threat")
MORALE = [
    ("morale.uneasy.1", "scMoraleUneasy_1Said", "chatter,talk",
     "We're stretched too thin. I'll keep going, but it's wearing on me."),
    ("morale.uneasy.2", "scMoraleUneasy_2Said", "chatter,talk,drop", "Every day feels longer than the one before."),
    ("morale.uneasy.3", "scMoraleUneasy_3Said", "chatter,talk,drop", "Is it just me, or is everyone on edge lately?"),
    ("morale.uneasy.4", "scMoraleUneasy_4Said", "chatter", "We make do with a little less every week."),
    ("morale.uneasy.5", "scMoraleUneasy_5Said", "chatter,talk", "I'll do my part. I just wish it felt like enough."),
    ("morale.uneasy.6", "scMoraleUneasy_6Said", "chatter,talk", "We're going to be okay, right?"),
    ("morale.uneasy.7", "scMoraleUneasy_7Said", "chatter", "Nobody's said a kind word around here in days."),
    ("morale.uneasy.8", "scMoraleUneasy_8Said", "chatter,drop", "We keep scraping by. One of these days, we won't."),
    ("morale.breaking.1", "scMoraleBreaking_1Said", "talk", "Do you even have a plan anymore?"),
    ("morale.breaking.2", "scMoraleBreaking_2Said", "threat", "If things don't change soon, I'm leaving."),
    ("morale.breaking.3", "scMoraleBreaking_3Said", "chatter,drop", "I didn't survive this long to die here like this."),
    ("morale.breaking.4", "scMoraleBreaking_4Said", "chatter,talk", "Why are we still here? Give me one good reason."),
    ("morale.breaking.5", "scMoraleBreaking_5Said", "chatter,talk,drop", "I can't keep doing this. Something has to give."),
    ("morale.breaking.6", "scMoraleBreaking_6Said", "chatter,drop", "I lie awake at night, waiting for them to get in."),
    ("morale.breaking.7", "scMoraleBreaking_7Said", "talk", "You keep asking more of us. What do we get back?"),
    ("morale.breaking.8", "scMoraleBreaking_8Said", "chatter,talk", "I used to believe in this place."),
]

# Round vo11 (2026-11-29): greetings and talk openers by mood (ScGreetings, ScOpeners). The tags say
# who may say a line and when (ScBarks.Build reads them; a line with no mood tag counts as "any"):
#   up       a member at Steady only (her mood and, with GreetBandByCommunity, community morale 50 or more);
#   any      a member at Steady or Uneasy (the default);
#   low      a member at Uneasy only (greetings); Uneasy and Breaking (openers);
#   home     only from a member at home (a member away from home never says it);
#   back     "you came back": implies home; with ScGreetBackRule only right after the player came home;
#   greet    a stranger's or prospect's line said as a greeting (an untagged one is a greeting too);
#   talk     a stranger's or prospect's line that may open a talk (instead of "Hello friend, how can I help you?");
#   visitor  also another community's member greeting an outsider;
#   band     also a drifter band that trusts the player;
#   neutral / friendly / allied   the enclave standings a line fits (none of them: every standing).
# Round FV3 (option H3, 2026-12-11): a guest waiting at your home (ScGreetings' "guest": a prospect who said yes, or
# no, and stays at your home) greets a player of her community with the prospect lines tagged guest - and only she
# says them:
#   guest    a guest's line (any guest at your home);
#   favor    also only while her favor is still open;
#   refused  also only from a refused guest (she may still be won over).
# Round TG1 (2026-12-15): a prospect line that speaks of an offer the player made - only said to someone who did make her
# one (ScMet: a join row picked):
#   offer    "Still thinking about that offer?", "Come to talk about joining up?" (GREET_TAGS).
# (key, Localization row, tags, words): the words are the caption and the sidecar; the row holds the same English (check
# says when they differ). Recorded with a tone tag in front, which never reaches the words.
HELLO_TAGS = ("up", "any", "low", "home", "back", "greet", "talk", "visitor", "band", "neutral", "friendly", "allied",
              "guest", "favor", "refused", "offer")
HELLO_MOODS = ("up", "any", "low")
HELLO = [
    # A. members, upbeat: Steady only
    ("greet.member.7", "scGreetMember_7Said", "up,home,back", "Look who's back! We were starting to wonder."),
    ("greet.member.8", "scGreetMember_8Said", "up,home,back", "Welcome back! We kept the place standing."),
    ("greet.member.9", "scGreetMember_9Said", "up,home,back", "Hey, you're home! Come sit a while."),
    ("greet.member.10", "scGreetMember_10Said", "up,home", "Things are going well around here, for once."),
    ("greet.member.11", "scGreetMember_11Said", "up", "There's the boss. Everything's running smoothly."),
    ("greet.member.12", "scGreetMember_12Said", "up,home", "Place feels better with you around."),
    ("greet.member.13", "scGreetMember_13Said", "up", "Spirits are up. Folks are almost smiling."),
    ("greet.member.14", "scGreetMember_14Said", "up", "Feels like we finally caught a break."),
    # B. members, neutral: Steady or Uneasy
    ("greet.member.15", "scGreetMember_15Said", "any", "All quiet on my end."),
    ("greet.member.16", "scGreetMember_16Said", "any,home,back", "Anything new out there I should know?"),
    ("greet.member.17", "scGreetMember_17Said", "any", "Still here. Still standing."),
    ("greet.member.18", "scGreetMember_18Said", "any", "Hey, chief. Need anything from me?"),
    ("greet.member.19", "scGreetMember_19Said", "any,home", "Take a load off while it's quiet."),
    ("greet.member.20", "scGreetMember_20Said", "any", "There you are. Thought I heard you."),
    ("greet.member.21", "scGreetMember_21Said", "any", "Keeping busy, same as always."),
    # C. members, subdued: Uneasy only
    ("greet.member.22", "scGreetMember_22Said", "low,home,back", "You made it back. Good. That's something."),
    ("greet.member.23", "scGreetMember_23Said", "low", "Not much to smile about lately."),
    ("greet.member.24", "scGreetMember_24Said", "low,home,back", "You're back. Tell me it went better out there."),
    ("greet.member.25", "scGreetMember_25Said", "low", "Hey, boss. Everyone's running on fumes."),
    ("greet.member.26", "scGreetMember_26Said", "low", "Glad you're here. People are getting jumpy."),
    ("greet.member.27", "scGreetMember_27Said", "low", "Holding up. Barely, but holding."),
    ("greet.member.28", "scGreetMember_28Said", "low", "Could use some good news, if you've got any."),
    # D. members' talk openers, instead of "Hello friend, how can I help you?"
    ("opener.member.1", "scOpenerMember_1Said", "up", "Good to see you. What can I do for you?"),
    ("opener.member.2", "scOpenerMember_2Said", "up", "Hey, good timing! What's the plan?"),
    ("opener.member.3", "scOpenerMember_3Said", "up", "Glad you came by. What's on the list?"),
    ("opener.member.4", "scOpenerMember_4Said", "any", "Hey. What do you need?"),
    ("opener.member.5", "scOpenerMember_5Said", "any", "Sure, I've got a minute. What's up?"),
    ("opener.member.6", "scOpenerMember_6Said", "any", "You need something, chief?"),
    ("opener.member.7", "scOpenerMember_7Said", "any", "Talk to me. What's on your mind?"),
    ("opener.member.8", "scOpenerMember_8Said", "low", "Yeah? What is it?"),
    ("opener.member.9", "scOpenerMember_9Said", "low", "Sorry, miles away. What did you need?"),
    ("opener.member.10", "scOpenerMember_10Said", "low", "Whatever it is, I'll manage. Go ahead."),
    # E. strangers (wild survivors) and prospects
    ("greet.stranger.7", "scGreetStranger_7Said", "talk", "Hold it there. What do you want?"),
    ("greet.stranger.8", "scGreetStranger_8Said", "greet,talk,visitor", "I don't know you. Let's keep it friendly."),
    ("greet.stranger.9", "scGreetStranger_9Said", "greet", "Slow down. Nobody needs to get hurt."),
    ("greet.stranger.10", "scGreetStranger_10Said", "greet,talk", "Easy. I've got nothing worth taking."),
    ("greet.stranger.11", "scGreetStranger_11Said", "talk", "You're not one of them. Good. Talk."),
    ("greet.stranger.12", "scGreetStranger_12Said", "greet,talk,visitor", "Didn't expect company. What brings you by?"),
    ("greet.recruit.5", "scGreetRecruit_5Said", "greet,band", "Oh, it's you. Come on over."),
    ("greet.recruit.6", "scGreetRecruit_6Said", "greet,talk,band", "Back again. I figured you'd turn up."),
    ("greet.recruit.7", "scGreetRecruit_7Said", "talk", "I remember you. What's the word?"),
    ("greet.recruit.8", "scGreetRecruit_8Said", "greet,talk,band", "Nice to see a face I recognize."),
    # round FV3 (option H3): a guest waiting at your home
    ("greet.recruit.9", "scGreetRecruit_9Said", "greet,guest", "Nice place you've got. I hope it stays that way."),
    ("greet.recruit.10", "scGreetRecruit_10Said", "greet,guest,favor", "Don't mind me. I'll stay out of the way until we're settled."),
    ("greet.recruit.11", "scGreetRecruit_11Said", "greet,guest,favor", "I haven't forgotten what I asked of you. I'll be right here when it's done."),
    ("greet.recruit.12", "scGreetRecruit_12Said", "greet,guest,refused", "I said no, I know. Doesn't mean I've stopped watching how you run this place."),
    ("greet.recruit.13", "scGreetRecruit_13Said", "greet,guest", "Your people look out for each other. You don't see that much anymore."),
    # F. enclave people, by standing
    ("greet.enclave.5", "scGreetEnclave_5Said", "friendly,allied", "There's our friend. Come on in."),
    ("greet.enclave.6", "scGreetEnclave_6Said", "allied", "Hey, friend. Stay as long as you like."),
    ("greet.enclave.7", "scGreetEnclave_7Said", "allied", "Our people still talk about what you did."),
    ("greet.enclave.8", "scGreetEnclave_8Said", "neutral", "We're keeping an eye on you."),
]

# Round vo11: the V2 greet lines' tags (the same vocabulary; no recording). A greet line not listed has none: a member line
# is then "any" and fits anywhere, a stranger's or prospect's line is a greeting and no opener, an enclave line fits every
# standing. "Welcome home, boss." and "There's coffee..." are Steady only (the user's decision 2).
GREET_TAGS = {
    "greet.member.1": "any,home,back",
    "greet.member.2": "any",
    "greet.member.3": "any,home",
    "greet.member.4": "up,home",
    "greet.member.5": "up,home,back",
    "greet.member.6": "any,home,back",
    "greet.stranger.1": "greet,talk",
    "greet.stranger.2": "greet",
    "greet.stranger.3": "greet",
    "greet.stranger.4": "greet,talk",
    "greet.stranger.5": "greet",
    "greet.stranger.6": "greet,talk",
    "greet.recruit.1": "greet,talk,offer",
    "greet.recruit.2": "greet,talk",
    "greet.recruit.4": "greet,talk,offer",
    "greet.enclave.1": "neutral",
    "greet.enclave.2": "neutral,friendly,allied",
    "greet.enclave.3": "friendly,allied",
    "greet.enclave.4": "neutral",
}

# Round vo13 (2026-12-03): the activity lines (ScActivityVoice), what a member says during an activity that lasts. Phases:
#   gym      start (she gets to her piece), during (now and then while she works), end (done, stopped, nothing left to learn);
#   range    start (at her spot for the first string), good / ok / bad (after a string, by its score), reload (a firearm
#            reloaded during a string), arrows (gathering her arrows at the target), end;
#   latrine  start (she takes the job on), during (now and then while she cleans), end (done, stopped) - round INT10.
# (key, Localization row, words): the words are the caption and the sidecar; the row holds the same English (check says when
# they differ). Each family activity.<activity>.<phase> is a shuffle bag: no line comes again before the others have.
ACTIVITY_PHASES = (("gym", ("start", "during", "end")),
                   ("range", ("start", "good", "ok", "bad", "reload", "arrows", "end")),
                   ("latrine", ("start", "during", "end")))


def activity_rows(activity, phase, words):
    """Round vo13: an activity phase's lines as (key, Localization row, words), numbered from 1."""
    return [("activity.%s.%s.%d" % (activity, phase, i + 1),
             "scActivity%s%s_%dSaid" % (activity.capitalize(), phase.capitalize(), i + 1), w) for i, w in enumerate(words)]


ACTIVITY = (
    activity_rows("gym", "start", [
        "Alright, time to put in some work.",
        "Let's get the blood pumping.",
        "Stretch first, then the real stuff.",
        "Okay, body. Don't quit on me today.",
        "Time to earn my dinner.",
        "Let's see what I've got today.",
        "Back at it. Slow and steady.",
        "No excuses. Let's go.",
    ])
    + activity_rows("gym", "during", [
        "Come on, just a few more.",
        "Keep breathing. Keep moving.",
        "This is harder than running from them.",
        "Every rep is one less way they catch me.",
        "Feel that burn. Means it's working.",
        "Stronger arms, steadier swing.",
        "Don't stop now. Don't stop now.",
        "Sweat now, bleed less later.",
        "My legs are going to hate me tomorrow.",
        "Halfway there. I think.",
    ])
    + activity_rows("gym", "end", [
        "Whew. That's enough for one day.",
        "Good session. I can feel it.",
        "Done. I need some water.",
        "That's it. Every muscle I own is complaining.",
        "Not bad. Not bad at all.",
        "I'll be sore, but I'll be stronger.",
        "Finished. Somebody save me a seat at dinner.",
        "That's a wrap. Same time tomorrow?",
    ])
    + activity_rows("range", "start", [
        "Alright, let's see if my aim's improved.",
        "Eyes on the target. Breathe. Steady.",
        "Time to put some holes in that target.",
        "Every shot here is one I won't miss out there.",
        "Let's make every shot count.",
        "Range is clear? Good. Let's begin.",
        "Steady hands today. Come on.",
        "Practice now, so it's easy later.",
    ])
    + activity_rows("range", "good", [
        "Now that's a tight group.",
        "Ha! Right where I wanted them.",
        "Look at that. I'm getting good at this.",
        "Dead center. Well, close enough.",
        "If that were a zombie, it'd be down.",
        "That's what practice gets you.",
        "Nice. Let's do that again.",
        "Somebody write that one down.",
    ])
    + activity_rows("range", "ok", [
        "Not bad. Could be tighter.",
        "Most of them hit. I'll take it.",
        "Decent. Still drifting a little left.",
        "Getting there. Let's go again.",
        "Good enough to scare them, anyway.",
        "Okay. Not my best, not my worst.",
    ])
    + activity_rows("range", "bad", [
        "Ugh. Where did those even go?",
        "Well, the dirt behind it is in trouble.",
        "I'm rushing it. Slow down.",
        "That was embarrassing. Again.",
        "Did the target move? Felt like it moved.",
        "Okay, nobody saw that.",
        "Breathe. Reset. Try again.",
        "Shooting like that gets you killed out there.",
    ])
    + activity_rows("range", "reload", [
        "Reloaded. Back to it.",
        "Fresh rounds in.",
        "Okay, loaded up again.",
        "Full again. Let's keep going.",
        "That's better. Where was I?",
        "Reloaded. Steady now.",
    ])
    + activity_rows("range", "arrows", [
        "Picking up my arrows.",
        "Can't afford to waste a single one.",
        "Where did that last one go?",
        "Got most of them back.",
        "Careful. These tips are sharp.",
        "Arrows aren't free. Gather them up.",
    ])
    + activity_rows("range", "end", [
        "That's all I've got. Good practice.",
        "Done for today. My eyes need a break.",
        "Range time's over. I feel sharper.",
        "That's it. Time to clean up.",
        "Finished. Next time I'm hitting every one.",
        "Good session. They'd better watch out.",
        "All done. Let's put this to use out there.",
        "Okay, I'm done. Who's next?",
    ])
    + activity_rows("latrine", "start", [
        "Somebody has to do it. Today it's me.",
        "Alright. Holding my breath.",
        "Gloves on. Let's get this over with.",
        "Of all the jobs in the apocalypse...",
        "Bucket, brush, and a strong stomach.",
        "Okay. Clean latrines keep us healthy.",
    ])
    + activity_rows("latrine", "during", [
        "Oh, that's foul.",
        "Who did this? Who?",
        "Breathe through the mouth. Through the mouth.",
        "I survived the dead for this?",
        "Scrub, rinse, try not to gag.",
        "Somebody owes me big for this.",
        "We need a sign about this. Seriously.",
        "Sickness starts in places like this. Keep going.",
    ])
    + activity_rows("latrine", "end", [
        "Done. I need to wash my hands. Twice.",
        "There. Clean enough to eat off. Don't.",
        "Finished. Nobody make a mess for a while.",
        "That's done. I'm burning these gloves.",
        "All clean. You're welcome, everyone.",
        "Done. At least nobody gets sick from it now.",
    ])
)

# Round TG1 (2026-12-15; research tg1 TG1_DRAFT.md - the user approved every line as drafted): the talk lines.
#   opener.back            a survivor met lately opens a talk with one of these instead of a stranger's or prospect's line
#                          (ScOpeners; a trusted band's person too, in place of its own opener statement);
#   tour.start, tour.end   the base tour's first and last line (ScTour);
#   tour.<stop>.good/bad   her reaction at a stop (TALK_STOPS); bad while community morale is below her verdict's bar (a
#                          desperate survivor: always good);
#   bye.member.up / low    your member's goodbye when you close her talk window (ScGoodbyes), by her greeting band: Steady
#                          and Thriving / Uneasy and Breaking;
#   bye.follower           someone following you; bye.stranger a wild survivor; bye.prospect a prospect, a guest at your
#                          home or a trusted band's person; bye.enclave.neutral / friendly an enclave's person by standing
#                          (friendly: allied too).
# (key, Localization row, words): the words are the caption and the sidecar; the row holds the same English (check says when
# they differ). Each family is a shuffle bag. Words only until recorded: the game shows the caption and plays nothing.
TALK_STOPS = ("kitchen", "infirmary", "gym", "range", "lounge", "latrine", "recreation", "crops", "beds", "storage", "guard")


def talk_rows(family, words):
    """Round TG1: a talk family's lines as (key, Localization row, words), numbered from 1 - the row sc<Family>_<n>Said with
    the family's parts capitalized (tour.kitchen.good: scTourKitchenGood_1Said)."""
    row = "sc" + "".join(part.capitalize() for part in family.split("."))
    return [("%s.%d" % (family, i + 1), "%s_%dSaid" % (row, i + 1), w) for i, w in enumerate(words)]


TALK = (
    talk_rows("opener.back", [
        "Something else?",
        "Still here. What is it?",
        "Forget something?",
        "Yeah? I'm listening.",
    ])
    + talk_rows("tour.start", [
        "Mind if I have a look around?",
        "Let me see how you live.",
    ])
    + talk_rows("tour.kitchen.good", ["A real kitchen. You actually cook here?"])
    + talk_rows("tour.kitchen.bad", ["The kitchen's fine. The people eating from it don't look it."])
    + talk_rows("tour.infirmary.good", ["A proper infirmary. That's rare these days."])
    + talk_rows("tour.infirmary.bad", ["Good to have a sickbay. Looks like it gets plenty of use."])
    + talk_rows("tour.gym.good", ["Somebody here keeps in shape. Good."])
    + talk_rows("tour.gym.bad", ["Gym's nice. Hard to train when you're this worn down."])
    + talk_rows("tour.range.good", ["A firing range. Everyone should know how to shoot."])
    + talk_rows("tour.range.bad", ["Shooting range. Hope they're practicing, not just letting off steam."])
    + talk_rows("tour.lounge.good", ["A place to sit and breathe. I like that."])
    + talk_rows("tour.lounge.bad", ["Nice chairs. Nobody looks rested, though."])
    + talk_rows("tour.latrine.good", ["An actual latrine. You don't know how much that matters."])
    + talk_rows("tour.latrine.bad", ["At least the latrine works."])
    + talk_rows("tour.recreation.good", ["Games? If you've got time for games, you're doing alright."])
    + talk_rows("tour.recreation.bad", ["Games, and nobody playing. That says something."])
    + talk_rows("tour.crops.good", ["Fresh crops. Real food, not just cans."])
    + talk_rows("tour.crops.bad", ["The plants look healthier than your people."])
    + talk_rows("tour.beds.good", ["Beds. Real beds, off the floor."])
    + talk_rows("tour.beds.bad", ["Plenty of beds. Doesn't look like anyone sleeps well."])
    + talk_rows("tour.storage.good", ["Well stocked. Somebody here plans ahead."])
    + talk_rows("tour.storage.bad", ["Lots of boxes. I hope there's something in them."])
    + talk_rows("tour.guard.good", ["Someone on watch. That's how you stay alive."])
    + talk_rows("tour.guard.bad", ["Your lookout looks dead on their feet."])
    + talk_rows("tour.end", [
        "Alright, I've seen enough.",
        "Okay. I've had my look.",
    ])
    + talk_rows("bye.member.up", [
        "See you around, boss.",
        "I'll be here.",
        "Take care out there.",
        "Back to it, then.",
    ])
    + talk_rows("bye.member.low", [
        "Yeah. Okay.",
        "Try to come back in one piece.",
        "I'll manage.",
    ])
    + talk_rows("bye.follower", [
        "Lead the way.",
        "Right behind you.",
    ])
    + talk_rows("bye.stranger", [
        "Watch yourself out there.",
        "Alright. Go on, then.",
        "Stay friendly and we'll get along.",
    ])
    + talk_rows("bye.prospect", [
        "I'll be around.",
        "Don't be a stranger.",
        "Let me know.",
    ])
    + talk_rows("bye.enclave.neutral", [
        "We're done here.",
        "Move along, then.",
    ])
    + talk_rows("bye.enclave.friendly", [
        "Safe travels, friend.",
        "Come by anytime.",
    ])
)

# Round MILv (2026-12-16, every line approved by the user, research/mil/GRANITE_VOICE_LINES.md): GRANITE's lines, family
# "military", as (key, Localization row, round, words). Spoken exactly as written; the words are the caption and the
# sidecar, and the row holds the same English (check says when they differ). Each moment is a shuffle bag (ScMilVoice).
# The round is the one that plays the moment: MIL1's (first contact, the drops called, landed and called off, the four
# refusals, reputation gained, the bands - levels since round MIL2, the clips keep their names - and the channel) play
# from round MILv on; MIL2's (the contracts: the board posted, taken, a hunt's target sighted, done, failed, abandoned)
# from round MIL2; MIL3's (a weapon drop and a vehicle drop called) from round MIL3; MIL4's (recon called and its result,
# the Overwatch soldier sent, his loan's end, the soldier lost) from round MIL4; MIL5's (the drone strike: accepted, danger
# close, weapon away, the impact, a refused target; the words approved by the user 2026-12-21) from round MIL5; the mortar's
# lines (round "MORTAR": the mortar was MIL5 until the user shelved it on 2026-12-21, waiting for the mortar mod it builds on
# to be updated) are data only - listed, captioned and recorded - until a later round hooks them. No names, numbers or places
# are spoken: those stay in the text message beside the line.
MILITARY_ROUNDS = ("MIL1", "MIL2", "MILi", "MIL3", "MIL4", "MIL5", "MIL6b", "EV3", "MORTAR")
# The moments round MILv plays (ScMilVoice): MIL1's families, each with a hook in the game.
MILITARY_MIL1 = ("firstcontact", "dropplane", "dropaimed", "dropsupplies", "landed", "calledoff", "refusewait", "refuseband",
                 "refuseclosed", "refuseinfluence", "repgain", "bandup.recognized", "bandup.trusted", "bandup.honored",
                 "banddown", "closed", "reopened")
# The moments round MIL2 plays (ScMilVoice: ScMilContracts' hooks), each with a hook in the game.
MILITARY_MIL2 = ("offer.infestation", "offer.kills", "offer.special", "accepted", "targetsighted", "done", "failed", "abandoned")
# The moment round MILi plays (ScMilIntro: GRANITE's intro call, the morning after the stranded soldier went home).
MILITARY_MILI = ("firstcontact.intro",)
# The moments round MIL3 plays (ScMilVoice: ScMilDrops.Request - a weapon drop and a vehicle drop called).
MILITARY_MIL3 = ("dropweapons", "dropvehicle")
# The moments round MIL4 plays (ScMilVoice: ScMilRecon and ScMilOverwatch - recon called and its first scan, the Overwatch
# soldier sent, his loan's end, the soldier lost).
MILITARY_MIL4 = ("recon", "reconresult", "overwatchsent", "overwatchend", "soldierlost")
# The moments round MIL5 plays (ScMilVoice: ScMilDrone - the strike accepted, danger close, the weapon away, the impact, a
# refused target).
MILITARY_MIL5 = ("drone.inbound", "drone.danger", "drone.away", "drone.impact", "drone.refuse")
# The moments round MIL6b plays (ScMilVoice: ScMilContracts and ScMilPilot - a downed pilot offered, the crash site marked, the
# pilot home, the pilot dead).
MILITARY_MIL6B = ("offer.pilot", "pilotsite", "pilothome", "pilotlost")
# The moments of random events, said by the action Radio in Config/sc_events.xml from round EV3 on (a bait crate seen from above, the
# trap beaten, people in stolen uniforms beaten).
MILITARY_EV3 = ("event.crate", "event.cratewon", "event.uniforms")


def mil_rows(moment, row, rnd, words):
    """Round MILv: a GRANITE moment's lines as (key, Localization row, round, words), numbered from 1 - the key
    mil.<moment>.<n>, the row scMil<Row>_<n>Said."""
    return [("mil.%s.%d" % (moment, i + 1), "scMil%s_%dSaid" % (row, i + 1), rnd, w) for i, w in enumerate(words)]


MILITARY = (
    # MIL1 - played from round MILv
    mil_rows("firstcontact", "FirstContact", "MIL1", [
        "Station on this channel, we read you. You're on our map now.",
        "Copy your signal, station. We've been watching your sector. Keep the channel clear.",
        "This is the airlift. We hear you down there. Keep doing good work and we'll keep flying.",
    ])
    + mil_rows("dropplane", "DropPlane", "MIL1", [
        "Copy. A crate's going out on the next run. We'll drop it in your area.",
        "Request logged. A bird's flying your way soon. Can't promise how close.",
    ])
    + mil_rows("dropaimed", "DropAimed", "MIL1", [
        "Copy. Package is airborne.",
        "Good copy, station. Crate's on the ramp, dropping on your position.",
        "Request approved. We've got your position. Watch the sky.",
    ])
    + mil_rows("dropsupplies", "DropSupplies", "MIL1", [
        "Supplies loaded. Watch for the chute.",
        "Copy. Pallet's on the ramp and headed your way.",
        "Supply run approved. Keep the drop zone clear.",
    ])
    + mil_rows("landed", "Landed", "MIL1", [
        "Chute's down. Follow the smoke.",
        "Package is on the ground near you. Get to it before something or someone else does.",
        "Crate's down. Pop it and stay sharp.",
    ])
    + mil_rows("calledoff", "CalledOff", "MIL1", [
        "No clear ground near you. We're scrubbing the drop.",
        "We lost you down there. Drop's called off.",
    ])
    + mil_rows("refusewait", "RefuseWait", "MIL1", [
        "Negative. Birds are still out. Try us later.",
        "Nothing to fly yet, station. Stand by.",
    ])
    + mil_rows("refuseband", "RefuseBand", "MIL1", [
        "Not for you. Not yet.",
        "That's above your clearance, station. Earn it.",
    ])
    + mil_rows("refuseclosed", "RefuseClosed", "MIL1", [
        "Channel's closed to you. Stand down.",
        "We're not taking your calls right now.",
    ])
    + mil_rows("refuseinfluence", "RefuseInfluence", "MIL1", [
        "You don't have the pull for that one, station.",
        "Can't justify the fuel on your account. Come back when you can.",
    ])
    + mil_rows("repgain", "RepGain", "MIL1", [
        "Saw what you did out there. It's on your record.",
        "Good work, station. Noted.",
        "That helps. We keep score.",
    ])
    + mil_rows("bandup.recognized", "BandUpRecognized", "MIL1", [
        "You're on our board now, station. We'll aim the drops your way, and the supply runs are open.",
    ])
    + mil_rows("bandup.trusted", "BandUpTrusted", "MIL1", ["You've earned our trust, station. We'll have more for you soon."])
    + mil_rows("bandup.honored", "BandUpHonored", "MIL1", ["Whatever you need, station. We've got your back."])
    + mil_rows("banddown", "BandDown", "MIL1", ["We've marked you down, station. Earn it back."])
    + mil_rows("closed", "Closed", "MIL1", ["That's it. This channel's closed to you for now."])
    + mil_rows("reopened", "Reopened", "MIL1", ["Channel's open again. Don't waste it."])
    # MIL2 - played from round MIL2 (the contracts)
    + mil_rows("offer.infestation", "OfferInfestation", "MIL2", [
        "We've got a nest in your sector. Clear it out and we'll remember.",
        "Infestation flagged near you. Burn it out, station.",
        "There's a hive we can't reach from the air. That's your job, if you want it.",
    ])
    + mil_rows("offer.kills", "OfferKills", "MIL2", [
        "We need the numbers down out there. Thin the dead and report back.",
        "Too many walkers in your area. Cut them down for us.",
        "Simple job, station. Put enough of them down and we'll call it square.",
    ])
    + mil_rows("offer.special", "OfferSpecial", "MIL2", [
        "We've been tracking something big in your area. Put it down.",
        "Got a priority target out there. It's not like the others. Hunt it.",
        "One of the bad ones is loose near you. Find it and end it.",
    ])
    + mil_rows("accepted", "Accepted", "MIL2", [
        "Good copy. Clock's running.",
        "Contract's yours. Don't keep us waiting.",
    ])
    + mil_rows("targetsighted", "TargetSighted", "MIL2", [
        "Target's been sighted. We marked where.",
        "We've got eyes on it. It's on your map.",
    ])
    + mil_rows("done", "Done", "MIL2", [
        "Confirmed. Nice work.",
        "That's a clean job, station. It goes on your record.",
        "Target's down. We owe you one.",
    ])
    + mil_rows("failed", "Failed", "MIL2", [
        "Time's up. We'll mark that one lost.",
        "Contract's expired. Better luck on the next one.",
    ])
    + mil_rows("abandoned", "Abandoned", "MIL2", [
        "Understood. Pulling it.",
        "Copy. Contract's off the board.",
    ])
    # MILi - played from round MILi (GRANITE's intro call: research/mil/MILi_WORDING.md, approved)
    + mil_rows("firstcontact.intro", "FirstContactIntro", "MILi", [
        "Station, this is GRANITE. One of our scouts made it back. Says you went in after them when nobody else would. That "
        "earns you a channel. Here's how this works. We can drop supplies, and we'll have work for you. Weapons, vehicles, our "
        "people in the field: those stay off the table until you prove you're reliable. Do the work, and we'll talk again. "
        "GRANITE out.",
    ])
    # MIL3 - a weapon drop and a vehicle drop called (ScMilDrops.Request), played from round MIL3
    + mil_rows("dropweapons", "DropWeapons", "MIL3", [
        "Hardware's on the way. Make it count.",
        "Weapons crate is airborne. Handle it with care.",
        "Copy. The armory's sending you something with teeth.",
    ])
    + mil_rows("dropvehicle", "DropVehicle", "MIL3", [
        "Vehicle's crated and airborne. Clear the field.",
        "We're slinging you a ride. Keep the landing zone open.",
        "Copy. Wheels are on their way down.",
    ])
    # MIL4 - recon and Overwatch (round MIL4)
    + mil_rows("recon", "Recon", "MIL4", [
        "Copy. Flyover inbound.",
        "Bird's going over your sector now.",
    ])
    + mil_rows("reconresult", "ReconResult", "MIL4", [
        "Flyover done. Marked what we saw.",
        "Nothing new out there.",
        "Flyover's back. Check your map.",
    ])
    + mil_rows("overwatchsent", "OverwatchSent", "MIL4", [
        "Sending you a shooter. Treat them right.",
        "One of ours is on the way. Keep them breathing.",
    ])
    + mil_rows("overwatchend", "OverwatchEnd", "MIL4", [
        "Recalling our shooter. Thanks for the loan.",
        "Time's up. We need our soldier back.",
    ])
    + mil_rows("soldierlost", "SoldierLost", "MIL4", [
        "We lost our soldier. We'll talk about this.",
        "Our soldier didn't make it. That goes on your record.",
    ])
    # MIL5 - the drone strike (round MIL5; the words approved by the user 2026-12-21)
    + mil_rows("drone.inbound", "DroneInbound", "MIL5", [
        "Copy. Drone is inbound to your marker.",
        "Bird's up and armed. Keep your heads down.",
    ])
    + mil_rows("drone.danger", "DroneDanger", "MIL5", [
        "Danger close. Your people are in the blast. Confirm again to release.",
        "That's on top of your own, station. Confirm and we send it.",
    ])
    + mil_rows("drone.away", "DroneAway", "MIL5", [
        "Weapon away.",
        "Missile's off the rail. Brace.",
    ])
    + mil_rows("drone.impact", "DroneImpact", "MIL5", [
        "Good hit. Nothing's walking away from that.",
        "Direct impact. Drone's heading home.",
    ])
    + mil_rows("drone.refuse", "DroneRefuse", "MIL5", [
        "Negative. We won't put a drone on that position.",
        "Can't clear that strike, station.",
    ])
    # MIL6b - played from round MIL6b (a downed pilot to bring home; the words approved by the user 2026-12-23)
    + mil_rows("offer.pilot", "OfferPilot", "MIL6b", [
        "One of our birds went down. The pilot's alive. Bring them in, and we'll remember it.",
        "We've got a pilot on the ground and nobody close enough to reach them. You are.",
        "Scout helicopter down. We still have a beacon and a voice. Go get our pilot, station.",
    ])
    + mil_rows("pilotsite", "PilotSite", "MIL6b", [
        "Crash site's on your map. Look for the smoke.",
        "Marking the beacon for you now. Move fast. The dead heard that crash too.",
    ])
    + mil_rows("pilothome", "PilotHome", "MIL6b", [
        "Our pilot just checked in from your place. Good work, station. We owe you.",
        "Copy, pilot's safe. We'll collect them in the morning.",
    ])
    + mil_rows("pilotlost", "PilotLost", "MIL6b", [
        "We lost the pilot's signal. They're gone, station.",
        "The pilot didn't make it. That one hurts.",
    ])
    # EV3 - random events, played from round EV3 (the words approved by the user 2026-12-24)
    + mil_rows("event.crate", "EventCrate", "EV3", [
        "GRANITE to the traveler on the road. That crate isn't one of ours. We count warm bodies lying all around it. Your call.",
    ])
    + mil_rows("event.cratewon", "EventCrateWon", "EV3", [
        "That's one less trap on that road. Keep whatever's in the crate.",
    ])
    + mil_rows("event.uniforms", "EventUniforms", "EV3", [
        "Nobody wears that uniform but us. We appreciate the cleanup.",
    ])
    # the mortar (shelved; was MIL5) - data only until a later round
    + mil_rows("mortar.danger", "MortarDanger", "MORTAR", [
        "Danger close. Confirm again to fire.",
        "That's right on top of you, station. Confirm again.",
    ])
    + mil_rows("mortar.shot", "MortarShot", "MORTAR", [
        "Shot, over.",
        "Rounds away.",
    ])
    + mil_rows("mortar.splash", "MortarSplash", "MORTAR", [
        "Splash.",
        "Splash, over.",
    ])
    + mil_rows("mortar.done", "MortarDone", "MORTAR", [
        "Rounds complete.",
        "Fire mission complete.",
    ])
    + mil_rows("mortar.refuse", "MortarRefuse", "MORTAR", [
        "Can't put rounds there.",
        "Negative on that target.",
    ])
)

# Round MILi (2026-12-17, every line approved by the user, research/mil/MILi_WORDING.md): the stranded soldier's lines, family
# "scout", as (key, Localization row, round, words) - his distress call and its morning repeat (on the radio), then what he
# says in person: on meeting the player, going down, revived, the fight won, the thanks and the goodbye (ScMilIntro). One
# line per moment, spoken exactly as written; recorded in his voice alone (SCOUT_TABLE). No names, numbers or places.
def scout_rows(moment, row, words):
    """Round MILi: a moment of the stranded soldier's as (key, Localization row, round, words) - mili.<moment>.<n>, the row
    scMili<Row>_<n>Said."""
    return [("mili.%s.%d" % (moment, i + 1), "scMili%s_%dSaid" % (row, i + 1), "MILi", w) for i, w in enumerate(words)]


SCOUT = (
    scout_rows("distress", "Distress", [
        "Any station, I'm in a bit of a situation. Raiders hit my team on the road. I'm the only one left. I'm holed up in a "
        "building and the dead are all around me. I'm almost out of ammo. If anyone can hear this, please. I can't hold them "
        "off much longer.",
    ])
    + scout_rows("distress.repeat", "DistressRepeat", [
        "Any station, any station. Still holed up, still breathing. Not for much longer. Somebody, please answer.",
    ])
    + scout_rows("arrive", "Arrive", [
        "Hey! Over here! They're coming, a lot of them. Stay close and watch the windows!",
    ])
    + scout_rows("down", "Down", [
        "I'm hit! I'm down! Get me up!",
    ])
    + scout_rows("revived", "Revived", [
        "Thanks. I'm good, I'm good. Keep shooting!",
    ])
    + scout_rows("cleared", "Cleared", [
        "That's the last of them. I think we're clear.",
    ])
    + scout_rows("thanks", "Thanks", [
        "You didn't have to come for me. Most wouldn't have. My team is gone. I was the only one who made it out. I won't "
        "forget what you did today. When I get back, I'll put in a good word for you.",
    ])
    + scout_rows("goodbye", "Goodbye", [
        "Long walk home. I know the way. Stay safe out here. You'll hear from us soon.",
    ])
)
# The moments ScMilIntro plays, each with a hook in the game.
SCOUT_MOMENTS = ("distress", "distress.repeat", "arrive", "down", "revived", "cleared", "thanks", "goodbye")
# Round MILi: the soldier's dialog statements (Config/dialogs.xml), each saying one of his lines' words - no clip of their own:
# they play that line's clip (gencs writes them into ScVoiceLines.Aliases), so lines() leaves them out.
SCOUT_STATEMENTS = {
    "scMiliFightSt": "mili.arrive.1",
    "scMiliThanksSt": "mili.thanks.1",
    "scMiliGoodbyeSt": "mili.goodbye.1",
}

# Round MILVO (2026-12-20, every line approved by the user in the round's line sheet): GRANITE's soldiers' own lines,
# family "soldier", as (key, Localization row, who, delivery, words). Recorded in the soldiers' voices (SOLDIER_TABLE: every
# row) and, the rows whose who names IS or IS4, in the stranded soldier's (SCOUT_TABLE). Most keys are the residents' own
# (ack.*, vc.*, xn.*, greet.follower, bye.follower, scVoiceWalk, scVoiceNoHireStranger, the statement
# scMilOwHeadBackConfirm): ScBarks still finds them by Voice Control's trigger, line id or words, and only the clip and the
# caption are the soldier's - these words (ScVoiceLines.Soldier), never the residents'. A few keys are the soldiers' alone
# (SOLDIER_EXTRA, and the families sol.* and opener.soldier: the new moments, captioned from Localization.csv's
# scSol<Moment>_<n>Said / scOpenerSoldier_<n>Said rows; check says when a row and the table differ). Who: OW the Overwatch
# soldier, IS the stranded soldier, IS4 the stranded soldier's line kept off while the intro runs (the user's question 4: his
# mili.* lines say those moments), PT the patrols of round MIL6 (sol.patrolgreet, sol.patrolbye and the sol.pt.<moment> family
# are theirs alone: ScMilPatrol, ScGreetings, ScGoodbyes), PL a downed pilot of round MIL6b (sol.pl.<moment>: ScMilPilot). The delivery is the recording's direction (an audio tag), not part of the words.
SOLDIER_WHO = ("OW", "IS", "IS4", "PT", "PL")
# The keys of the residents' families that no resident voice has: the soldiers' more variants (ScBarks gives them only to a
# soldier's chain).
SOLDIER_EXTRA = ("ack.stealthkill.2", "xn.ammo.dry.2", "xn.medic.firstaid.2", "xn.downed.down.4", "greet.follower.5",
                 "greet.follower.6", "bye.follower.3", "bye.follower.4")
# The soldiers' dialog statements (Config/dialogs.xml), each its own clip in a soldier's voice (ScVoice plays a statement's
# clip by its id), and so no line of the residents' (lines() leaves them out).
SOLDIER_STATEMENTS = ("scMilOwHeadBackConfirm",)


def sol_rows(family, who, lines, row=None, keys=None):
    """Round MILVO: a family's lines as (key, Localization row, who, delivery, words) - keyed <family>.<n> from 1 unless keys
    names them; row: the caption rows' stem (sc<Row>_<n>Said) or a list of rows, none ("") for a line whose caption is its
    words here."""
    keys = keys or ["%s.%d" % (family, i + 1) for i in range(len(lines))]
    if isinstance(row, (list, tuple)):
        rows = list(row)
    elif row:
        rows = ["%s_%dSaid" % (row, i + 1) for i in range(len(lines))]
    else:
        rows = [""] * len(lines)
    if len(keys) != len(lines) or len(rows) != len(lines):
        raise ValueError("sol_rows %s: %d keys, %d rows, %d lines" % (family, len(keys), len(rows), len(lines)))
    return [(k, r, who, t, w) for k, r, (w, t) in zip(keys, rows, lines)]


SOLDIER = (
    # 3.1 orders: Voice Control's order replies (ack)
    sol_rows("ack.followplayer", "OW IS PT", [
        ("Copy. On your six.", "calm"),
        ("Moving with you.", "calm"),
        ("Roger. Lead the way.", "calm"),
    ])
    + sol_rows("ack.stopfollow", "OW IS PT", [
        ("Holding here.", "calm"),
        ("Copy. Holding position.", "calm"),
        ("Roger. I'll stay put.", "calm"),
    ])
    + sol_rows("ack.guardhere", "OW IS PT", [
        ("Copy. I've got this sector.", "calm"),
        ("Setting up here. Nothing gets past.", "firm"),
        ("Overwatch set. I'll keep eyes out.", "calm"),
    ])
    + sol_rows("ack.guardreturn", "OW IS", [
        ("Copy. I'll sweep and come back to you.", "calm"),
        ("Roger. Short patrol, then back on you.", "calm"),
    ])
    + sol_rows("ack.wander", "OW IS", [
        ("Copy. Scouting the area.", "calm"),
        ("Roger. Taking a look around.", "calm"),
    ])
    + sol_rows("ack.comehere", "OW IS", [
        ("Coming to you.", "clipped"),
        ("Copy. On my way.", "clipped"),
    ])
    + sol_rows("ack.setfollowdistance.1", "OW IS", [
        ("Copy. Tight on you.", "clipped"),
        ("Closing up.", "clipped"),
    ])
    + sol_rows("ack.setfollowdistance.5", "OW IS", [
        ("Copy. Giving you room.", "clipped"),
        ("Opening the gap.", "clipped"),
    ])
    + sol_rows("ack.setfollowdistance.2_5", "OW IS", [
        ("Back to normal spacing.", "clipped"),
        ("Copy. Standard distance.", "clipped"),
    ])
    + sol_rows("ack.setcrouch.1", "OW IS", [
        ("Getting low.", "low"),
        ("Copy. Staying down.", "low"),
    ])
    + sol_rows("ack.setcrouch.2", "OW IS", [
        ("Standing up.", "clipped"),
        ("Copy. On my feet.", "clipped"),
    ])
    + sol_rows("ack.setcrouch.0", "OW IS", [
        ("Copy.", "clipped"),
        ("Roger that.", "clipped"),
    ])
    + sol_rows("ack.settacticalmode.1", "OW IS", [
        ("Tactical. I move on your word only.", "firm"),
        ("Copy. Orders only.", "clipped"),
    ])
    + sol_rows("ack.settacticalmode.0", "OW IS", [
        ("At ease. Copy.", "calm"),
        ("Roger. Back to normal.", "calm"),
    ])
    + sol_rows("ack.setengage.1", "OW IS", [
        ("Weapons free.", "firm"),
        ("Copy. Engaging at will.", "firm"),
    ])
    + sol_rows("ack.setengage.0", "OW IS", [
        ("Copy. Covering you.", "calm"),
        ("Defensive. I'll shoot what comes at us.", "calm"),
    ])
    + sol_rows("ack.setengage.2", "OW IS", [
        ("Holding fire.", "calm"),
        ("Copy. I won't shoot unless you say.", "calm"),
    ])
    + sol_rows("ack.setengage.3", "OW IS", [
        ("Breaking contact.", "urgent"),
        ("Copy. Falling back to you.", "urgent"),
    ])
    + sol_rows("ack.setengage.4", "OW IS", [
        ("Back to standard.", "calm"),
        ("Copy. Normal rules.", "calm"),
    ])
    + sol_rows("ack.setformation", "OW IS", [
        ("In position.", "clipped"),
        ("Copy. Taking my spot.", "clipped"),
        ("Set.", "clipped"),
    ])
    + sol_rows("ack.swapweapon", "OW IS", [
        ("Switching.", "clipped"),
        ("Copy. Changing weapons.", "clipped"),
        ("Swapping.", "clipped"),
    ])
    + sol_rows("ack.setweaponpref.ranged", "OW IS", [
        ("On the rifle.", "clipped"),
        ("Copy. Ranged.", "clipped"),
    ])
    + sol_rows("ack.setweaponpref.melee", "OW IS", [
        ("Going hand to hand.", "firm"),
        ("Copy. Close quarters.", "firm"),
    ])
    + sol_rows("ack.setammo.kind_standard", "OW IS", [
        ("Standard rounds.", "clipped"),
        ("Copy. Back to standard.", "clipped"),
    ])
    + sol_rows("ack.setammo.kind_ap", "OW IS", [
        ("Loading AP.", "clipped"),
        ("Copy. Armor piercing.", "clipped"),
    ])
    + sol_rows("ack.setammo.kind_hp", "OW IS", [
        ("Loading hollow points.", "clipped"),
        ("Copy. Hollow points.", "clipped"),
    ])
    + sol_rows("ack.setammo.kind_slug", "OW IS", [
        ("Loading slugs.", "clipped"),
    ])
    + sol_rows("ack.setammo.kind_breaching", "OW IS", [
        ("Breaching rounds, copy.", "clipped"),
    ])
    + sol_rows("ack.movetoposition", "OW IS", [
        ("Moving.", "clipped"),
        ("Copy. Moving there.", "clipped"),
    ])
    + sol_rows("ack.jumpdown", "OW IS", [
        ("Going down.", "clipped"),
        ("Copy. Dropping down.", "clipped"),
    ])
    + sol_rows("ack.setpatrolpoint", "OW IS", [
        ("Copy. Walk the route, I'll learn it.", "calm"),
        ("Lead on. I'm memorizing the path.", "calm"),
    ])
    + sol_rows("ack.patrol", "OW IS", [
        ("Starting the patrol.", "calm"),
        ("Copy. Walking the route.", "calm"),
    ])
    + sol_rows("ack.cancelpatrolrecord", "OW IS", [
        ("Route scrapped.", "clipped"),
        ("Copy. Scratch that path.", "clipped"),
    ])
    + sol_rows("ack.stealthkill", "OW IS", [
        ("Going quiet.", "low"),
        ("Copy. Silent approach.", "low"),
    ])
    + sol_rows("ack.poiclear", "OW IS", [
        ("Copy. Clearing it room by room.", "firm"),
        ("Roger. Follow me in.", "firm"),
    ])
    + sol_rows("ack.vehicle.in", "OW IS", [
        ("Mounting up.", "clipped"),
        ("Getting in.", "clipped"),
    ])
    + sol_rows("ack.vehicle.out", "OW IS", [
        ("Dismounting.", "clipped"),
        ("Getting out.", "clipped"),
    ])
    + sol_rows("ack.vehicle.drive", "OW IS", [
        ("I've got the wheel.", "calm"),
        ("Copy. I'm driving.", "calm"),
    ])
    + sol_rows("ack.vehicle.illdrive", "OW IS", [
        ("Your wheel.", "calm"),
        ("Copy. You drive.", "calm"),
    ])
    + sol_rows("ack.vehicle.hover", "OW IS", [
        ("Holding the hover.", "calm"),
    ])
    + sol_rows("ack.vehicle.land", "OW IS", [
        ("Setting down.", "calm"),
    ])
    + sol_rows("ack.vehicle.refuel", "OW IS", [
        ("Checking the vehicle.", "calm"),
    ])
    + sol_rows("ack.driveron", "OW IS", [
        ("Copy. I'll keep the wheel.", "calm"),
        ("Driving duty. Got it.", "calm"),
    ])
    + sol_rows("ack.driveroff", "OW IS", [
        ("Off the wheel.", "calm"),
        ("Copy. I'll ride with you.", "calm"),
    ])
    + sol_rows("ack.comegetme", "OW IS", [
        ("Copy. Coming to get you.", "calm"),
        ("On my way for pickup.", "calm"),
    ])
    + sol_rows("ack.driveto", "OW IS", [
        ("Copy. Rolling out.", "calm"),
        ("Hold on. Moving.", "calm"),
    ])
    + sol_rows("ack.medicon", "OW IS", [
        ("Copy. I'll keep everyone patched up.", "calm"),
        ("Medic duty. Got it.", "calm"),
    ])
    + sol_rows("ack.medicoff", "OW IS", [
        ("Medic duty off.", "calm"),
        ("Copy. Back to shooting.", "dry"),
    ])
    + sol_rows("ack.emote.wave", "OW IS", [
        ("Hey.", "warm"),
        ("Good to see you.", "warm"),
    ])
    + sol_rows("ack.emote.salute", "OW IS", [
        ("Ready.", "firm"),
        ("Standing by for orders.", "firm"),
    ])
    + sol_rows("ack.emote.fistbump", "OW IS", [
        ("Good work.", "warm"),
        ("Nice.", "warm"),
    ])
    + sol_rows("ack.emote.stretch", "OW IS", [
        ("Needed that.", "relieved"),
    ])
    + sol_rows("ack.emote.warmup", "OW IS", [
        ("Staying loose.", "calm"),
    ])
    + sol_rows("ack.emote.dance", "OW IS", [
        ("Not in the manual, but okay.", "dry"),
        ("Don't tell anyone about this.", "dry"),
    ])
    + sol_rows("ack.emote.flipoff", "OW IS", [
        ("With pleasure.", "dry"),
    ])
    + sol_rows("ack.emote.insult", "OW IS", [
        ("Is that the best you've got?", "taunting"),
        ("Come on, then. Try me.", "taunting"),
    ])
    + sol_rows("ack.emote.loser", "OW IS", [
        ("Sorry. Not even close.", "dry"),
    ])
    + sol_rows("ack.emote.threaten", "OW IS", [
        ("Back off. Now.", "firm"),
        ("You don't want this.", "low"),
    ])
    # 3.2 status: Voice Control's fixed lines (vc), 0-XNPCCore's say-lines (xn), SC's refusals (own) and the new refusals
    + sol_rows("vc.leaderless", "OW IS", [
        ("Negative. I take orders from the one I'm assigned to.", "firm"),
        ("Not my call. Talk to the one I'm with.", "calm"),
        ("Sorry. You're not in my chain of command.", "dry"),
    ])
    + sol_rows("vc.nothingtoshow", "OW IS", [
        ("Nothing to show you right now.", "calm"),
    ], keys=["vc.nothingtoshow"])
    + sol_rows("vc.swap", "OW IS", [
        ("Can't switch right now.", "clipped"),
        ("Which weapon?", "clipped"),
        ("Weapon swap failed. Try again.", "clipped"),
        ("Don't have that one on me.", "clipped"),
        ("I'm not carrying one of those.", "clipped"),
        ("Say again? Which weapon is that?", "clipped"),
        ("I've got nothing to switch to.", "clipped"),
    ], keys=["vc.swap.cant", "vc.swap.which", "vc.swap.error", "vc.swap.notcarried", "vc.swap.noneofcat", "vc.swap.unknown", "vc.swap.nothing"])
    + sol_rows("vc.confirm", "OW IS", [
        ("Confirm? Say yes or no.", "clipped"),
        ("Need a yes or a no.", "clipped"),
        ("Copy. Scratch that.", "clipped"),
    ], keys=["vc.confirm.ask", "vc.confirm.repeat", "vc.confirm.cancel"])
    + sol_rows("vc.patrol", "OW IS", [
        ("Follow me. I'll show you the route.", "calm"),
        ("Patrol route, copy.", "calm"),
        ("Patrol's off. Clearing the route.", "calm"),
    ], keys=["vc.patrol.show", "vc.patrol.go", "vc.patrol.cancel"])
    + sol_rows("vc.gothere", "OW IS", [
        ("Moving over there.", "clipped"),
        ("On my way.", "clipped"),
        ("I'm in your way. Point past me.", "clipped"),
        ("Too far. Pick a closer spot.", "clipped"),
        ("Can't see where you mean.", "clipped"),
        ("No clear line to that spot.", "clipped"),
        ("Can't reach that.", "clipped"),
        ("Can't get up there.", "clipped"),
    ], keys=["vc.gothere.floor", "vc.gothere.go", "vc.gothere.inway", "vc.gothere.far", "vc.gothere.cantsee", "vc.gothere.noline", "vc.gothere.cantreach", "vc.gothere.cantclimb"])
    + sol_rows("vc.radial.unknown", "OW IS", [
        ("Not trained for that one.", "dry"),
    ], keys=["vc.radial.unknown"])
    + sol_rows("vc.tactical", "OW IS", [
        ("Say again?", "clipped"),
        ("Didn't copy that.", "clipped"),
        ("Repeat the order.", "clipped"),
        ("Come again?", "clipped"),
    ])
    + sol_rows("vc.fallback", "OW IS", [
        ("Say again? You broke up there.", "calm"),
        ("Sorry. Lost my train of thought.", "calm"),
        ("I've seen things out here. Let's keep moving.", "low"),
    ], keys=["vc.fallback.placeholder", "vc.fallback.llmerror", "vc.fallback.story"])
    + sol_rows("vc.action", "OW IS", [
        ("Copy. Following you.", "calm"),
        ("Copy. Holding here.", "calm"),
        ("This spot's covered.", "calm"),
        ("Hold still. Patching you up.", "calm"),
        ("Negative. Can't do that.", "firm"),
    ], keys=["vc.action.follow", "vc.action.stay", "vc.action.guard", "vc.action.heal", "vc.action.refuse"])
    + sol_rows("vc.stealthkill.noaim", "OW IS", [
        ("Point out a target first.", "low"),
    ], keys=["vc.stealthkill.noaim"])
    + sol_rows("xn.ammo.dry", "OW IS", [
        ("I'm dry. Out of ammo.", "urgent"),
        ("Out of rounds!", "urgent"),
    ], keys=["xn.ammo.dry", "xn.ammo.dry.2"])
    + sol_rows("xn.ammo", "OW IS", [
        ("Switching ammo.", "clipped"),
        ("Already loaded with that.", "clipped"),
        ("Don't have any of that.", "clipped"),
        ("I'm not holding a gun.", "clipped"),
        ("Wrong caliber for my weapon.", "clipped"),
    ], keys=["xn.ammo.switched", "xn.ammo.same", "xn.ammo.none", "xn.ammo.nogun", "xn.ammo.unknown"])
    + sol_rows("xn.medic.firstaid", "OW IS", [
        ("Applying first aid.", "calm"),
        ("Hold on. Treating wounds.", "calm"),
    ], keys=["xn.medic.firstaid", "xn.medic.firstaid.2"])
    + sol_rows("xn.vehicle", "OW IS", [
        ("I'll mount up when you do.", "calm"),
        ("No room for me.", "calm"),
        ("Too far from the vehicle.", "calm"),
    ], keys=["xn.vehicle.wait", "xn.vehicle.noroom", "xn.vehicle.far"])
    + sol_rows("xn.patrol", "OW IS", [
        ("No patrol route yet. Walk me one first.", "calm"),
        ("My route's too far from here. Show me a new one.", "calm"),
    ], keys=["xn.patrol.none", "xn.patrol.far"])
    + sol_rows("xn.drive", "OW IS", [
        ("Hold tight. Turning the gyro around.", "calm"),
        ("You'll need to move the gyro.", "calm"),
        ("Vehicle's fueled and in good shape.", "calm"),
        ("No gas cans or repair kits on me.", "calm"),
    ], keys=["xn.drive.handturn", "xn.drive.movegyro", "xn.drive.servicenothing", "xn.drive.servicenone"])
    + sol_rows("own", "OW IS", [
        ("I'll walk. I'm not cargo.", "dry"),
        ("Keep your money. My unit pays me.", "dry"),
    ], keys=["scVoiceWalk", "scVoiceNoHireStranger"])
    + sol_rows("sol.gearstays", "OW IS", [
        ("My gear stays with me. Unit's orders.", "firm"),
        ("Hands off the kit. It's signed out to me.", "dry"),
    ], row="scSolGearStays")
    + sol_rows("sol.notyours", "OW", [
        ("Only the one who called me in can send me back.", "firm"),
    ], row="scSolNotYours")
    + sol_rows("sol.nodismiss", "OW", [
        ("Negative. I'm on the clock until I'm called back.", "firm"),
        ("Can't just walk off. If you want me gone, tell me to head back.", "calm"),
    ], row="scSolNoDismiss")
    # 3.3 combat callouts (ScTaunts' soldier branch) and the downed / revived / clear moments
    + sol_rows("sol.spot", "OW IS PT", [
        ("Contact!", "shouting"),
        ("Eyes on. Hostile.", "focused"),
        ("Got movement. Engaging.", "focused"),
        ("Target spotted. Taking the shot.", "calm"),
        ("Contact! Hostiles inbound!", "shouting"),
        ("I see them. Weapons up.", "urgent"),
    ], row="scSolSpot")
    + sol_rows("sol.targetdown", "OW IS PT", [
        ("Target down.", "calm"),
        ("Hostile down.", "calm"),
        ("Got one.", "focused"),
        ("Scratch one.", "dry"),
        ("That one's done.", "flat"),
        ("Confirmed kill.", "calm"),
    ], row="scSolTargetDown")
    + sol_rows("sol.reload", "OW IS PT", [
        ("Reloading!", "shouting"),
        ("Changing mags!", "shouting"),
        ("Cover me, I'm reloading!", "urgent"),
        ("Mag's empty. Reloading!", "urgent"),
        ("Damn, dry. Reloading!", "frustrated"),
    ], row="scSolReload")
    + sol_rows("sol.cover", "OW IS PT", [
        ("Moving to cover!", "urgent"),
        ("In cover. Covering you!", "shouting"),
        ("Taking cover!", "urgent"),
        ("Covering fire! Go!", "shouting"),
    ], row="scSolCover")
    + sol_rows("sol.flank", "OW IS PT", [
        ("Going around. Keep them busy!", "urgent"),
        ("Flanking! Cover me!", "shouting"),
        ("Moving to their side.", "low"),
        ("Swinging wide. Hold them there.", "urgent"),
    ], row="scSolFlank")
    + sol_rows("sol.hit", "OW IS PT", [
        ("Taking hits!", "pained"),
        ("Agh! I'm hit!", "pained"),
        ("I'm hit. Still in it.", "gritted"),
        ("Shit! That hurt.", "pained"),
        ("Just a scratch. Keep firing.", "gritted"),
    ], row="scSolHit")
    + sol_rows("sol.stagger", "OW IS PT", [
        ("I'm knocked down!", "breathless"),
        ("Get off me!", "shouting"),
        ("Ugh... I'm okay!", "breathless"),
        ("Damn it! I'm up, I'm up!", "breathless"),
    ], row="scSolStagger")
    + sol_rows("sol.wounded", "OW IS PT", [
        ("I'm hurt bad. Need a patch soon.", "strained"),
        ("Bleeding here. Still fighting.", "strained"),
        ("Not looking good. I need a medic.", "strained"),
        ("I'm hit hard. Watch my side.", "strained"),
    ], row="scSolWounded")
    + sol_rows("sol.leaderhurt", "OW IS", [
        ("You're hit! Get patched up, I'll cover.", "urgent"),
        ("You're bleeding. Fall back, I've got this.", "urgent"),
        ("Get behind me and heal up!", "shouting"),
        ("You're hurt. Take a second, I'll hold them.", "urgent"),
        ("Stay with me! Patch up, now!", "urgent"),
    ], row="scSolLeaderHurt")
    + sol_rows("sol.allydown", "OW IS PT", [
        ("We've got one down!", "shouting"),
        ("Friendly down! Cover them!", "shouting"),
        ("One of ours is hit! Someone get to them!", "urgent"),
        ("Ally down! Covering!", "shouting"),
    ], row="scSolAllyDown")
    + sol_rows("xn.downed.down", "OW IS4", [
        ("I'm down! Need a revive!", "pained, shouting"),
        ("Hit bad, can't get up! Get to me!", "pained"),
        ("Down! I'm down! Help me up!", "pained, shouting"),
        ("Shit, I'm down! Patch me up!", "pained"),
    ])
    + sol_rows("sol.revived", "OW IS4", [
        ("Thanks. Back in the fight.", "breathless"),
        ("I'm good. Let's go.", "breathless"),
        ("Owe you one. Weapons up.", "breathless"),
        ("Back on my feet. Thanks.", "relieved"),
    ], row="scSolRevived")
    + sol_rows("sol.clear", "OW IS4 PT", [
        ("Area's clear.", "calm"),
        ("Clear. Stay sharp.", "calm"),
        ("That's the last of them.", "relieved"),
        ("All quiet. Reloading while we can.", "calm"),
        ("Looks clear. Check yourself for bites.", "dry"),
    ], row="scSolClear")
    # 3.4 greetings, the talk's opener and goodbye, the loan's moments, Head back's question, the idle lines
    + sol_rows("greet.follower", "OW", [
        ("With you.", "calm"),
        ("Ready when you are.", "calm"),
        ("Standing by.", "calm"),
        ("Got your six.", "calm"),
        ("Where to next?", "calm"),
        ("All good here. Your call.", "calm"),
    ])
    + sol_rows("opener.soldier", "OW", [
        ("Go ahead.", "calm"),
        ("What do you need?", "calm"),
        ("Listening. Make it quick.", "dry"),
        ("Yeah? What's the plan?", "calm"),
    ], row="scOpenerSoldier")
    + sol_rows("bye.follower", "OW", [
        ("Copy. Back to it.", "calm"),
        ("I'll be right behind you.", "calm"),
        ("Roger. Eyes open.", "calm"),
        ("Lead on.", "calm"),
    ])
    + sol_rows("sol.arrive", "OW", [
        ("Reporting in. I'm with you now.", "calm"),
        ("Your shooter's here. Point me at the trouble.", "dry"),
        ("Command sent me. Where do you want me?", "calm"),
        ("Made it. I've got your back from here.", "calm"),
    ], row="scSolArrive")
    + sol_rows("sol.depart", "OW", [
        ("That's my time. Heading back. Stay alive out here.", "warm"),
        ("Recall's in. Good working with you.", "warm"),
        ("They're pulling me out. Keep your guard up.", "calm"),
    ], row="scSolDepart")
    + sol_rows("sol.headback", "OW", [
        ("Copy. Heading back.", "calm"),
        ("Your call. I'm out. Good luck.", "calm"),
    ], row="scSolHeadBack")
    + sol_rows("dialog", "OW", [
        ("You want me to leave now? I'm still on the clock, but it's your call.", "calm"),
    ], row=["scMilOwHeadBackConfirm_text"], keys=["scMilOwHeadBackConfirm"])
    + sol_rows("sol.idle", "OW", [
        ("Quiet. I don't trust quiet.", "low"),
        ("Keep your spacing. Groups draw them in.", "low"),
        ("Check your corners.", "low"),
        ("Drink some water when you can.", "calm"),
        ("Mind the time. Nights out here are worse.", "low"),
        ("Tree line's clear. For now.", "low"),
        ("Wind's picking up. Harder to hear them coming.", "low"),
        ("Don't bunch up near doors.", "low"),
        ("I could use a hot meal. Any meal.", "dry"),
        ("Rifle's clean. Head's clear. We're good.", "calm"),
        ("Haven't slept right in weeks. Doesn't matter.", "dry"),
        ("Keep moving. Standing still gets you found.", "low"),
        ("Count your rounds. Always count your rounds.", "low"),
        ("Used to complain about long marches. Not anymore.", "dry"),
        ("Eyes up. Rooftops too.", "low"),
        ("Nice to work with someone who listens.", "warm"),
    ], row="scSolIdle")
    # 3.5 questions 2 and 3: the spoken job refusal and the patrols' greeting and goodbye (said from round MIL6 on)
    + sol_rows("sol.nojob", "OW", [
        ("Negative. I'm here to shoot, not to scavenge.", "dry"),
        ("Not my job. I've got your back, that's it.", "calm"),
    ], row="scSolNoJob")
    + sol_rows("sol.patrolgreet", "PT", [
        ("Friendly. Keep moving.", "calm"),
        ("Road's clear behind us. Mostly.", "dry"),
        ("Stay safe out here.", "calm"),
        ("Need something? Make it quick.", "clipped"),
    ], row="scSolPatrolGreet")
    + sol_rows("sol.patrolbye", "PT", [
        ("Move along.", "clipped"),
        ("Watch the roads.", "calm"),
    ], row="scSolPatrolBye")
    # round MIL6 (the user approved the words and the recording, 2026-12-22): what a patrol's soldier says to the four things a
    # player can ask (ScMilPatrol): a contract, what they've seen, supplies, walking along
    + sol_rows("sol.pt.contract", "PT", [
        ("Command's got a job for you. Here's the brief.", "calm"),
        ("Something needs doing. You in?", "calm"),
    ], row="scSolPtContract")
    + sol_rows("sol.pt.nocontract", "PT", [
        ("Nothing for you right now.", "calm"),
    ], row="scSolPtNoContract")
    + sol_rows("sol.pt.seen", "PT", [
        ("We passed something. Marking your map.", "calm"),
        ("Trouble out that way. Stay sharp.", "low"),
    ], row="scSolPtSeen")
    + sol_rows("sol.pt.clear", "PT", [
        ("Nothing new. Road's quiet.", "calm"),
    ], row="scSolPtClear")
    + sol_rows("sol.pt.supply", "PT", [
        ("Take it. Make it count.", "calm"),
    ], row="scSolPtSupply")
    + sol_rows("sol.pt.nosupply", "PT", [
        ("That's all we can spare.", "calm"),
    ], row="scSolPtNoSupply")
    + sol_rows("sol.pt.walk", "PT", [
        ("All right. We'll walk with you a while.", "calm"),
        ("On you. Lead the way.", "calm"),
    ], row="scSolPtWalk")
    + sol_rows("sol.pt.nowalk", "PT", [
        ("Negative. We've got a route to keep.", "firm"),
    ], row="scSolPtNoWalk")
    + sol_rows("sol.pt.walkend", "PT", [
        ("This is where we split off. Good luck.", "calm"),
    ], row="scSolPtWalkEnd")
    # round MIL6b (the words and the recording approved by the user 2026-12-23): a downed pilot (ScMilPilot) - calling the rescuers over, the fight won, "Come
    # with me." and "Wait here." answered, talked to at the wreck, on the way and at home, home at last, leaving, left behind
    + sol_rows("sol.pl.hail", "PL", [
        ("Over here! By the wreck!", "shouting"),
        ("Hey! I'm hit, but I'm breathing. Over here!", "strained, loud"),
        ("Friendly! I'm with GRANITE! Don't shoot!", "shouting"),
    ], row="scSolPlHail")
    + sol_rows("sol.pl.clear", "PL", [
        ("That's the last of them. Get me out of here.", "out of breath, relieved"),
        ("Clear. I can walk. Lead the way.", "out of breath"),
        ("That's all of them. Let's move before more show up.", "tense"),
    ], row="scSolPlClear")
    + sol_rows("sol.pl.follow", "PL", [
        ("Right behind you.", "tired, calm"),
        ("Okay. Let's go.", "relieved"),
    ], row="scSolPlFollow")
    + sol_rows("sol.pl.wait", "PL", [
        ("Fine. Don't be long.", "tense"),
        ("I'll stay put. Don't forget about me.", "tired, wry"),
    ], row="scSolPlWait")
    + sol_rows("sol.pl.talkfight", "PL", [
        ("The bird's done. I'm not. Keep them off me.", "strained"),
        ("Engine quit on me at four hundred feet. I walked away. Mostly.", "strained, dry"),
        ("Radio's dead, my leg's bad, and they heard me come down. How's your day going?", "dry"),
    ], row="scSolPlTalkFight")
    + sol_rows("sol.pl.talkway", "PL", [
        ("Keep going. I'll keep up.", "tired"),
        ("How far is it? No, don't tell me. Let's just go.", "tired, wry"),
        ("First round's on me when this is over.", "tired, warm"),
    ], row="scSolPlTalkWay")
    + sol_rows("sol.pl.home", "PL", [
        ("Walls. Actual walls. I owe you one.", "relieved"),
        ("I've never been this happy to see a fence.", "relieved"),
        ("You got me out. GRANITE won't forget it.", "sincere"),
    ], row="scSolPlHome")
    + sol_rows("sol.pl.talkhome", "PL", [
        ("My people pick me up in the morning. Thanks for the roof.", "calm, warm"),
        ("It's quiet here. You have no idea how good that sounds.", "calm, tired"),
    ], row="scSolPlTalkHome")
    + sol_rows("sol.pl.leave", "PL", [
        ("That's my ride. Take care of this place.", "warm"),
        ("Time to go. I'll put in a good word for you.", "warm"),
    ], row="scSolPlLeave")
    + sol_rows("sol.pl.dropped", "PL", [
        ("So that's it? Fine. I'll find my own way.", "disappointed"),
    ], row="scSolPlDropped")
)

NEW = [("greet", GREET), ("chatter", CHATTER), ("taunt", TAUNT), ("xn", XN), ("ack", ACK), ("vc", VC)]
# round vo10: morale; vo11: hello; vo13: activity; round TG1: talk; round MILv: military; round MILi: scout; round MILVO: soldier
# (its keys are mostly the residents' own, so its lines are apart from every_line's: soldier_lines, voice_rows)
FAMILIES = ["dialog", "radio", "horde", "smalltalk", "own", "morale", "hello", "activity", "talk", "event", "military", "scout", "soldier"] + [f for f, _ in NEW]
NOT_V2 = ("dialog", "radio", "horde", "smalltalk", "own", "morale", "hello", "activity", "talk", "event", "military", "scout", "soldier")   # left out of --new and cost's "new (V2)"


# ------------------------------------------------------------------------------------------------------- the lines ----

def localization():
    """SC's Localization.csv: key -> (file, type, English text), in file order."""
    out = {}
    with io.open(os.path.join(MOD, "Config", "Localization.csv"), "r", encoding="utf-8", newline="") as f:
        rows = csv.reader(f)
        header = next(rows)
        col, fcol, tcol = header.index("english"), header.index("File"), header.index("Type")
        for r in rows:
            if r and len(r) > col:
                out[r[0]] = (r[fcol], r[tcol], r[col])
    return out


def english():
    """SC's Localization.csv: key -> English text, in file order."""
    return {k: v[2] for k, v in localization().items()}


def lines(problems):
    """key -> the words said, for every dialog line: XNPCCore's, the dialog file's statements in order, then the runtime
    lines. What can't be voiced goes to problems."""
    loc = localization()
    words = {k: v[2] for k, v in loc.items()}
    with io.open(os.path.join(MOD, "Config", "dialogs.xml"), "r", encoding="utf-8") as f:
        xml = re.sub(r"<!--.*?-->", "", f.read(), flags=re.S)
    out = dict(EXTRA)

    def add(key, said):
        if "{" in said:
            problems.append("%s has a token and no spoken part (SPOKEN): %s" % (key, said))
        elif key in out:
            problems.append("%s is two lines" % key)
        else:
            out[key] = said

    aliased = {}
    scout_said = {}
    soldier_said = {}
    for m in re.finditer(r"<statement\b([^>]*)>", xml):
        attrs = dict(re.findall(r'(\w+)\s*=\s*"([^"]*)"', m.group(1)))
        sid, key = attrs.get("id"), attrs.get("text")
        if sid and key and sid in ALIASES:
            aliased[sid] = key           # round vo10: it plays its alias's clip (checked below)
        elif sid and key and sid in SCOUT_STATEMENTS:
            scout_said[sid] = words.get(key, key)     # round MILi: it plays the soldier's line's clip (checked below)
        elif sid and key and sid in SOLDIER_STATEMENTS:
            soldier_said[sid] = words.get(key, key)   # round MILVO: a soldier's line, in the soldiers' voices (checked below)
        elif sid and key and sid not in RUNTIME_STATEMENTS:
            add(sid, SPOKEN.get(sid, words.get(key, key)))
    # round vo10: an alias must name a dialog line that says the same words
    for sid, target in sorted(ALIASES.items()):
        if sid not in aliased:
            problems.append("the alias %s is no statement in dialogs.xml" % sid)
        elif target not in out:
            problems.append("the alias %s names %s, which is no dialog line" % (sid, target))
        elif SPOKEN.get(sid, words.get(aliased[sid], aliased[sid])) != out[target]:
            problems.append("the alias %s does not say the same words as %s" % (sid, target))
    # round MILi: each of the soldier's statements must say its line's words
    scout = {k: said for k, _, _, said in SCOUT}
    for sid, target in sorted(SCOUT_STATEMENTS.items()):
        if sid not in scout_said:
            problems.append("the soldier's statement %s is no statement in dialogs.xml" % sid)
        elif target not in scout:
            problems.append("the soldier's statement %s names %s, which is none of his lines (SCOUT)" % (sid, target))
        elif scout_said[sid] != scout[target]:
            problems.append("the soldier's statement %s does not say the same words as %s" % (sid, target))
    # round MILVO: each of GRANITE's soldiers' statements must say its SOLDIER row's words
    soldier = {k: said for k, _, _, _, said in SOLDIER}
    for sid in SOLDIER_STATEMENTS:
        if sid not in soldier_said:
            problems.append("GRANITE's soldiers' statement %s is no statement in dialogs.xml" % sid)
        elif sid not in soldier:
            problems.append("GRANITE's soldiers' statement %s is none of their lines (SOLDIER)" % sid)
        elif soldier_said[sid] != soldier[sid]:
            problems.append("GRANITE's soldiers' statement %s does not say its SOLDIER row's words" % sid)
    for stem in RUNTIME_FAMILIES:
        for k in sorted(words):
            if (k == stem or k.startswith(stem + "_")) and loc[k][:2] == ("Dialog", "Statement"):
                add(k, words[k])
    for k in RUNTIME_FIXED:
        if k in words:
            add(k, words[k])
        elif k in PENDING:
            add(k, PENDING[k])           # round m1w: no row yet (V-b's) - the draft stands in
        else:
            problems.append("no Localization row for " + k)
    return out


def radio_lines(problems, keys=None, what="radio"):
    """R2: key -> the words said, for every radio line (RADIO), from Localization.csv's <key>Said rows. vo4: the same for
    the horde warnings (keys=HORDE, what="horde")."""
    words = english()
    out = {}
    for k in (RADIO if keys is None else keys):
        said = words.get(k + "Said")
        if said is None:
            problems.append("no Localization row %sSaid for the %s line %s" % (k, what, k))
        elif "{" in said:
            problems.append("%sSaid has a token: %s" % (k, said))
        elif k in out:
            problems.append("%s is two lines" % k)
        else:
            out[k] = said
    return out


def own_lines(problems):
    """m1w: key -> the words said, for SC's own lines Voice Control speaks (OWN): the Localization row, *emotes* left out."""
    words = english()
    out = {}
    for k in OWN:
        said = words.get(k)
        if said is None:
            problems.append("no Localization row for the own line " + k)
            continue
        said = re.sub(r"\s+", " ", EMOTE.sub("", said)).strip()
        if not said or "{" in said:
            problems.append("%s has no words to say, or a token: %s" % (k, words[k]))
        elif k in out:
            problems.append("%s is two lines" % k)
        else:
            out[k] = said
    return out


def morale_lines(problems):
    """Round vo10: key -> the words said, for every low-morale line (MORALE). A row missing from Localization.csv, or with
    other words than the table's, an unknown tag, a token, or a key outside morale.<uneasy|breaking>.<n> goes to problems."""
    words = english()
    out = {}
    for k, row, tags, said in MORALE:
        if not re.match(r"^morale\.(uneasy|breaking)\.\d+$", k):
            problems.append("%s is not morale.<uneasy|breaking>.<n>" % k)
        elif k in out:
            problems.append("%s is two lines" % k)
        elif "{" in said:
            problems.append("%s has a token: %s" % (k, said))
        else:
            out[k] = said
        bad = [t for t in tags.split(",") if t not in MORALE_TAGS]
        if bad or not tags:
            problems.append("%s has an unknown tag: %s (tags are %s)" % (k, tags, ", ".join(MORALE_TAGS)))
        loc = words.get(row)
        if loc is None:
            problems.append("no Localization row %s for the morale line %s" % (row, k))
        elif loc != said:
            problems.append("%s's words differ from its Localization row %s: \"%s\" / \"%s\"" % (k, row, said, loc))
    return out


def tag_problems(k, tags, problems):
    """Round vo11: a HELLO or GREET_TAGS entry's tags - each one of HELLO_TAGS, at most one mood tag."""
    ts = [t for t in tags.split(",") if t] if tags else []
    bad = [t for t in ts if t not in HELLO_TAGS]
    if bad:
        problems.append("%s has an unknown tag: %s (tags are %s)" % (k, ", ".join(bad), ", ".join(HELLO_TAGS)))
    if len([t for t in ts if t in HELLO_MOODS]) > 1:
        problems.append("%s has more than one mood tag: %s" % (k, tags))
    if len(set(ts)) != len(ts):
        problems.append("%s has a tag twice: %s" % (k, tags))


def hello_lines(problems):
    """Round vo11: key -> the words said, for every greeting and talk opener of HELLO. A key outside greet.<member|stranger|
    recruit|enclave>.<n> / opener.member.<n>, one that is also a V2 greet line, an unknown tag, a token, or a Localization
    row missing or with other words than the table's goes to problems; so does a GREET_TAGS key that is no V2 greet line."""
    words = english()
    greet = {k for k, _ in GREET}
    out = {}
    for k, row, tags, said in HELLO:
        if not re.match(r"^(greet\.(member|stranger|recruit|enclave)|opener\.member)\.\d+$", k):
            problems.append("%s is not greet.<member|stranger|recruit|enclave>.<n> or opener.member.<n>" % k)
        elif k in greet:
            problems.append("%s is both a hello line and a V2 greet line" % k)
        elif k in out:
            problems.append("%s is two lines" % k)
        elif "{" in said:
            problems.append("%s has a token: %s" % (k, said))
        else:
            out[k] = said
        tag_problems(k, tags, problems)
        loc = words.get(row)
        if loc is None:
            problems.append("no Localization row %s for the hello line %s" % (row, k))
        elif loc != said:
            problems.append("%s's words differ from its Localization row %s: \"%s\" / \"%s\"" % (k, row, said, loc))
    for k, tags in sorted(GREET_TAGS.items()):
        if k not in greet:
            problems.append("GREET_TAGS names %s, which is no V2 greet line" % k)
        tag_problems(k, tags, problems)
    return out


def activity_lines(problems):
    """Round vo13: key -> the words said, for every activity line (ACTIVITY). A key outside activity.<activity>.<phase>.<n> (the
    activities and phases of ACTIVITY_PHASES), a key used twice, a token, or a Localization row missing or with other words than
    the table's goes to problems."""
    words = english()
    phases = dict(ACTIVITY_PHASES)
    out = {}
    for k, row, said in ACTIVITY:
        m = re.match(r"^activity\.([a-z]+)\.([a-z]+)\.\d+$", k)
        if not m or m.group(1) not in phases or m.group(2) not in phases[m.group(1)]:
            problems.append("%s is not activity.<activity>.<phase>.<n> of ACTIVITY_PHASES" % k)
        elif k in out:
            problems.append("%s is two lines" % k)
        elif "{" in said:
            problems.append("%s has a token: %s" % (k, said))
        else:
            out[k] = said
        loc = words.get(row)
        if loc is None:
            problems.append("no Localization row %s for the activity line %s" % (row, k))
        elif loc != said:
            problems.append("%s's words differ from its Localization row %s: \"%s\" / \"%s\"" % (k, row, said, loc))
    for act, ps in ACTIVITY_PHASES:
        for ph in ps:
            if not any(k.startswith("activity.%s.%s." % (act, ph)) for k, _, _ in ACTIVITY):
                problems.append("the activity phase %s.%s has no line" % (act, ph))
    return out


def talk_lines(problems):
    """Round TG1: key -> the words said, for every talk line (TALK). A key outside opener.back.<n>, tour.start.<n>, tour.end.<n>,
    tour.<stop>.<good|bad>.<n> (the stops of TALK_STOPS), bye.<member.up|member.low|follower|stranger|prospect|enclave.neutral|
    enclave.friendly>.<n>, a key used twice, a token, or a Localization row missing or with other words than the table's goes to
    problems; so does a stop with no good or no bad line."""
    words = english()
    stops = "|".join(TALK_STOPS)
    pat = re.compile(r"^(opener\.back|tour\.(start|end|(" + stops + r")\.(good|bad))|bye\.(member\.up|member\.low|follower|stranger|prospect|"
                     r"enclave\.neutral|enclave\.friendly))\.\d+$")
    out = {}
    for k, row, said in TALK:
        if not pat.match(k):
            problems.append("%s is not a talk line's key (opener.back, tour.start, tour.end, tour.<stop>.<good|bad>, bye.<who>)" % k)
        elif k in out:
            problems.append("%s is two lines" % k)
        elif "{" in said:
            problems.append("%s has a token: %s" % (k, said))
        else:
            out[k] = said
        loc = words.get(row)
        if loc is None:
            problems.append("no Localization row %s for the talk line %s" % (row, k))
        elif loc != said:
            problems.append("%s's words differ from its Localization row %s: \"%s\" / \"%s\"" % (k, row, said, loc))
    for stop in TALK_STOPS:
        for how in ("good", "bad"):
            if not any(k.startswith("tour.%s.%s." % (stop, how)) for k, _, _ in TALK):
                problems.append("the tour stop %s has no %s line" % (stop, how))
    return out


EVENTS_FILE = os.path.join(MOD, "Config", "sc_events.xml")


def event_lines(problems):
    """Round EV1 (2026-12-24): key -> the words said, for every line of SC's random events and stories. Their one source is
    Config/sc_events.xml: the texts of its statements, of its Say actions, and of a story's line, tour (else= too) and remark, in
    the file's order. A clip is keyed by its Localization key. A text without a row, or with a token, goes to problems."""
    words, out = english(), {}
    for el in ET.parse(EVENTS_FILE).getroot().iter():
        if el.tag in ("statement", "line", "tour", "remark"):
            said = [el.get("text"), el.get("else")]
        elif el.tag == "action" and el.get("class") == "Say":
            said = [el.get("text")]
        else:
            continue
        for k in [w.strip() for t in said if t for w in t.split(",")]:
            if k in out:
                continue
            if k not in words:
                problems.append("no Localization row %s for a line of the events" % k)
            elif "{" in words[k] and k in SPOKEN:
                out[k] = SPOKEN[k]
            elif "{" in words[k]:
                problems.append("%s has a token: %s" % (k, words[k]))
            else:
                out[k] = words[k]
    return out


def military_lines(problems):
    """Round MILv: key -> the words said, for every GRANITE line (MILITARY). A key outside mil.<moment>.<n>, a key used twice, a
    token, a round outside MILITARY_ROUNDS, a Localization row missing or with other words than the table's goes to problems;
    so do MIL1's, MIL2's, MIL3's, MIL4's, MIL5's and MIL6b's moments when they are not exactly MILITARY_MIL1, MILITARY_MIL2,
    MILITARY_MIL3, MILITARY_MIL4, MILITARY_MIL5 and MILITARY_MIL6B (each has a hook in ScMilVoice), and EV3's when an event of
    Config/sc_events.xml names none of them, or one that is not there (the action Radio)."""
    words = english()
    pat = re.compile(r"^mil\.([a-z]+(?:\.[a-z]+)?)\.(\d+)$")
    out = {}
    mil1 = []
    mil2 = []
    mili = []
    mil3 = []
    mil4 = []
    mil5 = []
    mil6b = []
    ev3 = []
    for k, row, rnd, said in MILITARY:
        m = pat.match(k)
        if not m:
            problems.append("%s is not a GRANITE line's key (mil.<moment>.<n>)" % k)
        elif k in out:
            problems.append("%s is two lines" % k)
        elif "{" in said:
            problems.append("%s has a token: %s" % (k, said))
        else:
            out[k] = said
            if rnd == "MIL1" and m.group(1) not in mil1:
                mil1.append(m.group(1))
            if rnd == "MIL2" and m.group(1) not in mil2:
                mil2.append(m.group(1))
            if rnd == "MILi" and m.group(1) not in mili:
                mili.append(m.group(1))
            if rnd == "MIL3" and m.group(1) not in mil3:
                mil3.append(m.group(1))
            if rnd == "MIL4" and m.group(1) not in mil4:
                mil4.append(m.group(1))
            if rnd == "MIL5" and m.group(1) not in mil5:
                mil5.append(m.group(1))
            if rnd == "MIL6b" and m.group(1) not in mil6b:
                mil6b.append(m.group(1))
            if rnd == "EV3" and m.group(1) not in ev3:
                ev3.append(m.group(1))
        if rnd not in MILITARY_ROUNDS:
            problems.append("%s's round %s is none of %s" % (k, rnd, "/".join(MILITARY_ROUNDS)))
        loc = words.get(row)
        if loc is None:
            problems.append("no Localization row %s for the GRANITE line %s" % (row, k))
        elif loc != said:
            problems.append("%s's words differ from its Localization row %s: \"%s\" / \"%s\"" % (k, row, said, loc))
    if tuple(mil1) != MILITARY_MIL1:
        problems.append("MIL1's GRANITE moments are %s, not the ones ScMilVoice hooks (%s)" % (", ".join(mil1), ", ".join(MILITARY_MIL1)))
    if tuple(mil2) != MILITARY_MIL2:
        problems.append("MIL2's GRANITE moments are %s, not the ones ScMilVoice hooks (%s)" % (", ".join(mil2), ", ".join(MILITARY_MIL2)))
    if tuple(mili) != MILITARY_MILI:
        problems.append("MILi's GRANITE moments are %s, not the ones ScMilIntro hooks (%s)" % (", ".join(mili), ", ".join(MILITARY_MILI)))
    if tuple(mil3) != MILITARY_MIL3:
        problems.append("MIL3's GRANITE moments are %s, not the ones ScMilVoice hooks (%s)" % (", ".join(mil3), ", ".join(MILITARY_MIL3)))
    if tuple(mil4) != MILITARY_MIL4:
        problems.append("MIL4's GRANITE moments are %s, not the ones ScMilVoice hooks (%s)" % (", ".join(mil4), ", ".join(MILITARY_MIL4)))
    if tuple(mil5) != MILITARY_MIL5:
        problems.append("MIL5's GRANITE moments are %s, not the ones ScMilVoice hooks (%s)" % (", ".join(mil5), ", ".join(MILITARY_MIL5)))
    if tuple(mil6b) != MILITARY_MIL6B:
        problems.append("MIL6b's GRANITE moments are %s, not the ones ScMilVoice hooks (%s)" % (", ".join(mil6b), ", ".join(MILITARY_MIL6B)))
    if tuple(ev3) != MILITARY_EV3:
        problems.append("EV3's GRANITE moments are %s, not the ones of MILITARY_EV3 (%s)" % (", ".join(ev3), ", ".join(MILITARY_EV3)))
    said = set(el.get("line") for el in ET.parse(EVENTS_FILE).getroot().iter("action") if el.get("class") == "Radio")
    if said != set("mil." + s for s in MILITARY_EV3):
        problems.append("the events' Radio actions say %s, GRANITE's table has %s" % (", ".join(sorted(said)), ", ".join("mil." + s for s in MILITARY_EV3)))
    return out


def scout_lines(problems):
    """Round MILi: key -> the words said, for every line of the stranded soldier's (SCOUT). A key outside mili.<moment>.<n>,
    a key used twice, a token, a round other than MILi, a Localization row missing or with other words than the table's goes
    to problems; so do the moments when they are not exactly SCOUT_MOMENTS (each has a hook in ScMilIntro)."""
    words = english()
    pat = re.compile(r"^mili\.([a-z]+(?:\.[a-z]+)?)\.(\d+)$")
    out = {}
    moments = []
    for k, row, rnd, said in SCOUT:
        m = pat.match(k)
        if not m:
            problems.append("%s is not a soldier's line's key (mili.<moment>.<n>)" % k)
        elif k in out:
            problems.append("%s is two lines" % k)
        elif "{" in said:
            problems.append("%s has a token: %s" % (k, said))
        else:
            out[k] = said
            if m.group(1) not in moments:
                moments.append(m.group(1))
        if rnd != "MILi":
            problems.append("%s's round %s is not MILi" % (k, rnd))
        loc = words.get(row)
        if loc is None:
            problems.append("no Localization row %s for the soldier's line %s" % (row, k))
        elif loc != said:
            problems.append("%s's words differ from its Localization row %s: \"%s\" / \"%s\"" % (k, row, said, loc))
    if tuple(moments) != SCOUT_MOMENTS:
        problems.append("the soldier's moments are %s, not the ones ScMilIntro hooks (%s)" % (", ".join(moments), ", ".join(SCOUT_MOMENTS)))
    return out


def soldier_lines(problems, every):
    """Round MILVO: key -> (who, words), for every line of GRANITE's soldiers (SOLDIER), in order. A key used twice, a token, a
    who outside SOLDIER_WHO, a key that is neither the residents' (every) nor the soldiers' alone (SOLDIER_EXTRA,
    sol.<moment>.<n>, opener.soldier.<n>), one of the soldiers' alone that the residents have too, a new moment's line with no
    caption row, and a Localization row missing or with other words than the table's go to problems. SOLDIER_STATEMENTS are
    the soldiers' alone too (lines() leaves them out of the residents' set)."""
    words = english()
    alone_pat = re.compile(r"^(sol\.(?:pt\.|pl\.)?[a-z]+|opener\.soldier)\.\d+$")
    out = {}
    for k, row, who, tag, said in SOLDIER:
        if k in out:
            problems.append("%s is two soldier lines" % k)
            continue
        if "{" in said:
            problems.append("%s has a token: %s" % (k, said))
            continue
        parts = who.split()
        if not parts or any(w not in SOLDIER_WHO for w in parts):
            problems.append("%s's who \"%s\" is not made of %s" % (k, who, "/".join(SOLDIER_WHO)))
        alone = bool(alone_pat.match(k)) or k in SOLDIER_EXTRA or k in SOLDIER_STATEMENTS
        if alone and k in every:
            problems.append("%s is the soldiers' alone (SOLDIER_EXTRA, sol.*, opener.soldier.*), but the residents have it too" % k)
        elif not alone and k not in every:
            problems.append("%s is no residents' line and not the soldiers' alone (SOLDIER_EXTRA) - a typo?" % k)
        if alone_pat.match(k) and not row:
            problems.append("%s has no caption row (sc<Moment>_<n>Said)" % k)
        if row:
            loc = words.get(row)
            if loc is None:
                problems.append("no Localization row %s for the soldiers' line %s" % (row, k))
            elif loc != said:
                problems.append("%s's words differ from its Localization row %s: \"%s\" / \"%s\"" % (k, row, said, loc))
        out[k] = (who, said)
    for k in SOLDIER_EXTRA:
        if k not in out:
            problems.append("SOLDIER_EXTRA names %s, which is no soldier line" % k)
    return out


def new_lines(problems):
    """key -> (family, words) for every V2 line, in family order. A key used twice, or with a token, goes to problems."""
    out = {}
    for fam, rows in NEW:
        for k, t in rows:
            if k in out:
                problems.append("%s is two lines" % k)
            elif "{" in t:
                problems.append("%s has a token: %s" % (k, t))
            elif not k.startswith(fam + "."):
                problems.append("%s is not in its family %s" % (k, fam))
            else:
                out[k] = (fam, t)
    return out


def every_line(problems):
    """key -> (family, words): the dialog lines, the radio lines (R2), the horde warnings (vo4), the small talk (U3), SC's
    own lines (m1w), the low-morale lines (vo10), the greetings and openers (vo11), the activity lines (vo13), the talk lines
    (TG1), the random events' (EV1), GRANITE's lines (MILv), the stranded soldier's (MILi), then the V2 lines."""
    out = {k: ("dialog", v) for k, v in lines(problems).items()}
    for k, v in radio_lines(problems).items():
        if k in out:
            problems.append("%s is both a dialog line and a radio line" % k)
        else:
            out[k] = ("radio", v)
    for k, v in radio_lines(problems, HORDE, "horde").items():
        if k in out:
            problems.append("%s is both a horde warning and a dialog or radio line" % k)
        else:
            out[k] = ("horde", v)
    for k, v in radio_lines(problems, smalltalk_keys(), "smalltalk").items():   # U3
        if k in out:
            problems.append("%s is both a small-talk line and another line" % k)
        else:
            out[k] = ("smalltalk", v)
    for k, v in own_lines(problems).items():   # round m1w
        if k in out:
            problems.append("%s is both an own line and another line" % k)
        else:
            out[k] = ("own", v)
    for k, v in morale_lines(problems).items():   # round vo10
        if k in out:
            problems.append("%s is both a morale line and another line" % k)
        else:
            out[k] = ("morale", v)
    for k, v in hello_lines(problems).items():    # round vo11
        if k in out:
            problems.append("%s is both a hello line and another line" % k)
        else:
            out[k] = ("hello", v)
    for k, v in activity_lines(problems).items():   # round vo13
        if k in out:
            problems.append("%s is both an activity line and another line" % k)
        else:
            out[k] = ("activity", v)
    for k, v in talk_lines(problems).items():       # round TG1
        if k in out:
            problems.append("%s is both a talk line and another line" % k)
        else:
            out[k] = ("talk", v)
    for k, v in event_lines(problems).items():      # round EV1
        if k in out:
            problems.append("%s is both an event's line and another line" % k)
        else:
            out[k] = ("event", v)
    for k, v in military_lines(problems).items():   # round MILv
        if k in out:
            problems.append("%s is both a GRANITE line and another line" % k)
        else:
            out[k] = ("military", v)
    for k, v in scout_lines(problems).items():      # round MILi
        if k in out:
            problems.append("%s is both a soldier's line and another line" % k)
        else:
            out[k] = ("scout", v)
    for k, v in new_lines(problems).items():
        if k in out:
            problems.append("%s is both a dialog line and a V2 line" % k)
        else:
            out[k] = v
    return out


# ------------------------------------------------------------------------------------------------------ the voices ----

def voice_table():
    """Config/blocks.xml's Voices list (comments stripped), else DEFAULT_VOICES."""
    try:
        with io.open(os.path.join(MOD, "Config", "blocks.xml"), "r", encoding="utf-8") as f:
            xml = re.sub(r"<!--.*?-->", "", f.read(), flags=re.S)
        m = re.search(r'<property\s+name="Voices"\s+value="([^"]*)"', xml)
        if m:
            return [v.strip() for v in m.group(1).split(",") if v.strip()]
    except (IOError, OSError):
        pass
    return list(DEFAULT_VOICES)


def voices_on_disk(root=VOICES):
    if not os.path.isdir(root):
        return []
    return sorted(d for d in os.listdir(root) if os.path.isdir(os.path.join(root, d)))


def every_voice():
    """The table's voices in its order, then any other folder on disk."""
    table = voice_table()
    seen = {v.lower() for v in table}
    return table + [d for d in voices_on_disk() if d.lower() not in seen]


def every_raider_voice():
    """Round RV1: the raider voices - RAIDER_TABLE in its order, then any other folder in Resources/RaiderVoices."""
    seen = {v.lower() for v in RAIDER_TABLE}
    return list(RAIDER_TABLE) + [d for d in voices_on_disk(RAIDER_VOICES) if d.lower() not in seen]


def every_military_voice():
    """Round MILv: GRANITE's voice (MILITARY_TABLE), round MILi's soldier's (SCOUT_TABLE), round MILVO's soldiers' (SOLDIER_TABLE),
    then any other folder in Resources/MilitaryVoices (the game plays one named as a soldier's: is_soldier_voice)."""
    table = list(MILITARY_TABLE) + list(SCOUT_TABLE) + list(SOLDIER_TABLE)
    seen = {v.lower() for v in table}
    return table + [d for d in voices_on_disk(MILITARY_VOICES) if d.lower() not in seen]


def is_raider_voice(d):
    """Round RV1: a raider voice's folder name (RAIDER_TABLE, or a folder in Resources/RaiderVoices)."""
    return d.lower() in {v.lower() for v in RAIDER_TABLE} or os.path.isdir(os.path.join(RAIDER_VOICES, d))


def is_military_voice(d):
    """Round MILv: a military voice's folder name (MILITARY_TABLE, round MILi's SCOUT_TABLE, or a folder in
    Resources/MilitaryVoices)."""
    return d.lower() in {v.lower() for v in MILITARY_TABLE + SCOUT_TABLE + SOLDIER_TABLE} or os.path.isdir(os.path.join(MILITARY_VOICES, d))


def is_scout_voice(d):
    """Round MILi: the stranded soldier's voice (SCOUT_TABLE)."""
    return d.lower() in {v.lower() for v in SCOUT_TABLE}


def is_soldier_voice(d):
    """Round MILVO: one of GRANITE's soldiers' voices - SOLDIER_TABLE, or any other folder in Resources/MilitaryVoices named
    <male|female>_<Race>_<Name> with Race one of RACES that is not GRANITE's (ScVoice.SoldierVoices takes those)."""
    low = d.lower()
    if low in {v.lower() for v in SOLDIER_TABLE}:
        return True
    if low in {v.lower() for v in MILITARY_TABLE + SCOUT_TABLE}:
        return False
    m = re.match(r"(?i)^(male|female)_([^_]+)_(.+)$", d)
    return bool(m) and m.group(2) in RACES and os.path.isdir(os.path.join(MILITARY_VOICES, d))


def root_of(d):
    """Round RV1: the folder a voice lives in - Resources/RaiderVoices for a raider voice, round MILv's
    Resources/MilitaryVoices for GRANITE's, else Resources/Voices."""
    if is_military_voice(d):
        return MILITARY_VOICES
    return RAIDER_VOICES if is_raider_voice(d) else VOICES


def says(d, fam):
    """Round RV1: whether voice d records family fam - a raider voice the raiders' families, a resident's every other. Round
    MILv: GRANITE's voice the military family alone, and no other voice any of it. Round MILi: the soldier's voice the scout
    family alone, and no other voice any of it. Round MILVO: a soldier's voice the soldier family alone; the stranded
    soldier's voice its rows marked IS or IS4 too (voice_rows picks them); no other voice any of it."""
    if is_soldier_voice(d):
        return fam in SOLDIER_FAMILIES
    if is_scout_voice(d):
        return fam in SCOUT_FAMILIES or fam in SOLDIER_FAMILIES
    if fam in SCOUT_FAMILIES or fam in SOLDIER_FAMILIES:
        return False
    if is_military_voice(d):
        return fam in MILITARY_FAMILIES
    if fam in MILITARY_FAMILIES:
        return False
    return (fam in RAIDER_FAMILIES) == is_raider_voice(d)


def voice_rows(d, every, sold):
    """Round MILVO: key -> (family, words), the lines voice d records, in order - a soldier's voice every SOLDIER row (family
    soldier), the stranded soldier's his scout family and the SOLDIER rows marked IS or IS4, any other voice the families it
    says (says). sold: soldier_lines'."""
    if is_soldier_voice(d):
        return {k: ("soldier", w) for k, (who, w) in sold.items()}
    out = {k: v for k, v in every.items() if v[0] not in SOLDIER_FAMILIES and says(d, v[0])}
    if is_scout_voice(d):
        for k, (who, w) in sold.items():
            if set(who.split()) & {"IS", "IS4"}:
                out[k] = ("soldier", w)
    return out


def name_ok(d):
    """<male|female>_<Race>_<Name>, Race one of RACES (an old <sex>_<Name> folder still plays, raceless). Round MILi: a
    military voice <male|female>_<Word>_<Name>, any word (ScVoice.ParseMilitaryName: no chain is dealt by race there)."""
    m = re.match(r"(?i)^(male|female)_([^_]+)(?:_(.+))?$", d)
    if not m:
        return False
    if is_military_voice(d):
        return m.group(3) is not None
    return m.group(3) is None or m.group(2) in RACES


def clips(d):
    path = os.path.join(root_of(d), d)
    if not os.path.isdir(path):
        return None
    return {os.path.splitext(f)[0] for f in os.listdir(path) if f.lower().endswith(".ogg")}


# ---------------------------------------------------------------------------------------------------- ScVoiceLines ----

def cs_string(s):
    out = []
    for ch in s:
        if ch == "\\":
            out.append("\\\\")
        elif ch == '"':
            out.append('\\"')
        elif ord(ch) < 32 or ord(ch) > 126:
            out.append("\\u%04x" % ord(ch))
        else:
            out.append(ch)
    return '"' + "".join(out) + '"'


def cs_table():
    """ScVoiceLines.cs as gencs writes it."""
    o = []
    o.append("// <auto-generated>")
    o.append("// Written by Tools/voice_lines.py gencs from its V2 families, OWN, MORALE, HELLO, GREET_TAGS, ALIASES, SCOUT_STATEMENTS,")
    o.append("// ACTIVITY, TALK, MILITARY, SCOUT and SOLDIER.")
    o.append("// Edit the lines there and run it again;")
    o.append("// \"python -I Tools/voice_lines.py check\" says when this file is stale.")
    o.append("// </auto-generated>")
    o.append("namespace SurvivorCommunity")
    o.append("{")
    o.append("    /// <summary>")
    o.append("    /// V2: SC's own voiced lines outside a talk (greetings, chatter, raider taunts) and the XNPCCore / Voice Control lines")
    o.append("    /// SC voices, as key, words, key, words, ... in family order. A clip is &lt;key&gt;.ogg in a voice's folder; the words")
    o.append("    /// are the caption, and for the xn, ack and vc families Voice Control's own English, which ScBarks matches.")
    o.append("    /// </summary>")
    o.append("    public static class ScVoiceLines")
    o.append("    {")
    o.append("        /// <summary>The families, in recording order.</summary>")
    o.append("        public static readonly string[] Families = { " + ", ".join(cs_string(f) for f, _ in NEW) + " };")
    o.append("")
    o.append("        /// <summary>")
    o.append("        /// Round m1w (P3): SC's own lines Voice Control speaks for it, and SC's spoken refusals - Localization keys, each")
    o.append("        /// its own clip; ScBarks reads their words from Localization (an *emote* left out).")
    o.append("        /// </summary>")
    o.append("        public static readonly string[] Own =")
    o.append("        {")
    for k in OWN:
        o.append("            %s," % cs_string(k))
    o.append("        };")
    o.append("")
    # round vo10: the low-morale lines and the statement aliases
    o.append("        /// <summary>")
    o.append("        /// Round vo10: the low-morale lines (ScMoraleVoice), as key, Localization row, tags, English, ... - the families")
    o.append("        /// morale.uneasy and morale.breaking. ScBarks captions them from the row (each machine in its own language), the")
    o.append("        /// English when the row is missing. Tags: chatter, talk, drop, threat (where a line may play).")
    o.append("        /// </summary>")
    o.append("        public static readonly string[] Morale =")
    o.append("        {")
    for k, row, tags, said in MORALE:
        o.append("            %s, %s, %s, %s," % (cs_string(k), cs_string(row), cs_string(tags), cs_string(said)))
    o.append("        };")
    o.append("")
    # round vo11: the greetings and talk openers by mood, and the V2 greet lines' tags
    o.append("        /// <summary>")
    o.append("        /// Round vo11: the greetings and talk openers by mood (ScGreetings, ScOpeners), as key, Localization row, tags,")
    o.append("        /// English, ... - more lines of the families greet.member, greet.stranger, greet.recruit and greet.enclave, and the")
    o.append("        /// family opener.member. ScBarks captions them from the row (each machine in its own language), the English when")
    o.append("        /// the row is missing. Tags: up, any, low, home, back, greet, talk, visitor, band, neutral, friendly,")
    o.append("        /// allied; round FV3 (option H3): guest, favor, refused (a guest waiting at your home); round TG1: offer (said only")
    o.append("        /// after the player made her an offer).")
    o.append("        /// </summary>")
    o.append("        public static readonly string[] Hello =")
    o.append("        {")
    for k, row, tags, said in HELLO:
        o.append("            %s, %s, %s, %s," % (cs_string(k), cs_string(row), cs_string(tags), cs_string(said)))
    o.append("        };")
    o.append("")
    o.append("        /// <summary>Round vo11: the V2 greet lines' tags (the same vocabulary as Hello's), as key, tags, ...</summary>")
    o.append("        public static readonly string[] GreetTags =")
    o.append("        {")
    for k, _ in GREET:
        if k in GREET_TAGS:
            o.append("            %s, %s," % (cs_string(k), cs_string(GREET_TAGS[k])))
    o.append("        };")
    o.append("")
    o.append("        /// <summary>")
    o.append("        /// Round vo10: statements that say another statement's words, as statement, the line whose clip it plays, ... - no")
    o.append("        /// clip of their own (ScVoice.ClipFor). Round MILi: and the stranded soldier's statements, each saying one of his")
    o.append("        /// lines (Scout).")
    o.append("        /// </summary>")
    o.append("        public static readonly string[] Aliases =")
    o.append("        {")
    for k in sorted(ALIASES):
        o.append("            %s, %s," % (cs_string(k), cs_string(ALIASES[k])))
    for k in sorted(SCOUT_STATEMENTS):
        o.append("            %s, %s," % (cs_string(k), cs_string(SCOUT_STATEMENTS[k])))
    o.append("        };")
    o.append("")
    # round vo13: the activity lines
    o.append("        /// <summary>")
    o.append("        /// Round vo13: the activity lines (ScActivityVoice), as key, Localization row, English, ... - the families")
    o.append("        /// activity.&lt;gym|range|latrine&gt;.&lt;phase&gt;. ScBarks captions them from the row (each machine in its own")
    o.append("        /// language), the English when the row is missing.")
    o.append("        /// </summary>")
    o.append("        public static readonly string[] Activity =")
    o.append("        {")
    for k, row, said in ACTIVITY:
        o.append("            %s, %s, %s," % (cs_string(k), cs_string(row), cs_string(said)))
    o.append("        };")
    o.append("")
    # round TG1: the talk lines
    o.append("        /// <summary>")
    o.append("        /// Round TG1: the talk lines (ScOpeners, ScTour, ScGoodbyes), as key, Localization row, English, ... - the families")
    o.append("        /// opener.back, tour.start, tour.&lt;stop&gt;.&lt;good|bad&gt;, tour.end and bye.&lt;who&gt;. ScBarks captions them from")
    o.append("        /// the row (each machine in its own language), the English when the row is missing. Words only until recorded.")
    o.append("        /// </summary>")
    o.append("        public static readonly string[] Talk =")
    o.append("        {")
    for k, row, said in TALK:
        o.append("            %s, %s, %s," % (cs_string(k), cs_string(row), cs_string(said)))
    o.append("        };")
    o.append("")
    # round MILv: GRANITE's lines
    o.append("        /// <summary>")
    o.append("        /// Round MILv: GRANITE's lines (ScMilVoice), as key, Localization row, round, English, ... - the families")
    o.append("        /// mil.&lt;moment&gt;, recorded in GRANITE's voice alone (Resources/MilitaryVoices/male_White_Granite). The round is")
    o.append("        /// the one that plays them: MIL1's moments play from round MILv, MIL2's from round MIL2, MIL3's from round MIL3,")
    o.append("        /// MIL4's from round MIL4, MIL5's (the drone strike) from round MIL5, MIL6b's (a downed pilot) from round MIL6b, EV3's (random events) from round EV3; the")
    o.append("        /// mortar's (round MORTAR) are data until a later")
    o.append("        /// round hooks them. ScMilVoice captions them from the row (each machine")
    o.append("        /// in its own language), the English when the row is missing.")
    o.append("        /// </summary>")
    o.append("        public static readonly string[] Military =")
    o.append("        {")
    for k, row, rnd, said in MILITARY:
        o.append("            %s, %s, %s, %s," % (cs_string(k), cs_string(row), cs_string(rnd), cs_string(said)))
    o.append("        };")
    o.append("")
    # round MILi: the stranded soldier's lines
    o.append("        /// <summary>")
    o.append("        /// Round MILi: the stranded soldier's lines (ScMilIntro), as key, Localization row, round, English, ... - the families")
    o.append("        /// mili.&lt;moment&gt;, recorded in his voice alone (Resources/MilitaryVoices/male_Soldier_Scout). His distress calls")
    o.append("        /// play on the radio, the rest in person. ScMilIntro captions them from the row (each machine in its own language),")
    o.append("        /// the English when the row is missing.")
    o.append("        /// </summary>")
    o.append("        public static readonly string[] Scout =")
    o.append("        {")
    for k, row, rnd, said in SCOUT:
        o.append("            %s, %s, %s, %s," % (cs_string(k), cs_string(row), cs_string(rnd), cs_string(said)))
    o.append("        };")
    o.append("")
    # round MILVO: GRANITE's soldiers' lines
    o.append("        /// <summary>")
    o.append("        /// Round MILVO: GRANITE's soldiers' lines, as key, Localization row, who, English, ... - what a soldier says in the")
    o.append("        /// soldiers' voices (Resources/MilitaryVoices/&lt;male|female&gt;_&lt;Race&gt;_Soldier; the stranded soldier's voice the")
    o.append("        /// rows whose who names IS or IS4). Most keys are the residents' own (ack, vc, xn, greet.follower, bye.follower, two of")
    o.append("        /// SC's refusals, Head back's question): ScBarks finds them as ever and takes these words for the caption when the")
    o.append("        /// voice is a military one. The families sol.&lt;moment&gt; and opener.soldier and a few more variants are the soldiers'")
    o.append("        /// alone; their row (sc&lt;Moment&gt;_&lt;n&gt;Said) captions them in each machine's language, the English when the row is")
    o.append("        /// missing or empty. Who: OW the Overwatch soldier, IS the stranded soldier, IS4 his line kept off while the intro")
    o.append("        /// runs, PT GRANITE's patrols (round MIL6; sol.patrolgreet, sol.patrolbye and sol.pt.* are theirs alone), PL a downed")
    o.append("        /// pilot (round MIL6b; sol.pl.*).")
    o.append("        /// </summary>")
    o.append("        public static readonly string[] Soldier =")
    o.append("        {")
    for k, row, who, tag, said in SOLDIER:
        o.append("            %s, %s, %s, %s," % (cs_string(k), cs_string(row), cs_string(who), cs_string(said)))
    o.append("        };")
    o.append("")
    o.append("        public static readonly string[] Lines =")
    o.append("        {")
    for fam, rows in NEW:
        o.append("            // %s (%d)" % (fam, len(rows)))
        for k, t in rows:
            o.append("            %s, %s," % (cs_string(k), cs_string(t)))
    o.append("        };")
    o.append("    }")
    o.append("}")
    return "\n".join(o) + "\n"


def cs_state():
    """'in step', 'missing' or 'stale'."""
    if not os.path.isfile(CS_TABLE):
        return "missing"
    with io.open(CS_TABLE, "r", encoding="utf-8", newline="") as f:
        return "in step" if f.read() == cs_table() else "stale"


# ------------------------------------------------------------------------------------------------------- commands ----

def flag(args, name):
    if name in args:
        args.remove(name)
        return True
    return False


def option(args, name):
    if name in args:
        i = args.index(name)
        if i + 1 < len(args):
            v = args[i + 1]
            del args[i:i + 2]
            return v
        del args[i]
    return None


def wrap(prefix, items, width=118):
    out, cur = [], prefix
    for i, it in enumerate(items):
        piece = it + (", " if i < len(items) - 1 else "")
        if len(cur) + len(piece) > width and cur.strip():
            out.append(cur.rstrip())
            cur = " " * len(prefix)
        cur += piece
    out.append(cur.rstrip())
    return out


def pick(every, args, sold):
    """The lines --new / --family / --voice select, in order. Round MILVO: then GRANITE's soldiers' lines (family soldier; most
    of their keys are the residents' too)."""
    new_only = flag(args, "--new")
    fams = option(args, "--family")
    voice = option(args, "--voice")
    fams = [f.strip() for f in fams.split(",")] if fams else None
    have = mine = None
    if voice is not None:
        have = clips(voice) or set()
        mine = voice_rows(voice, every, sold)       # round RV1: the families that voice says; round MILVO: its rows
    rows = [(k, fam, t) for k, (fam, t) in every.items()] + [(k, "soldier", w) for k, (who, w) in sold.items()]
    out = []
    for k, fam, t in rows:
        if new_only and fam in NOT_V2:
            continue
        if fams and fam not in fams:
            continue
        if mine is not None and (k in have or k not in mine or mine[k][0] != fam):
            continue
        out.append((k, fam, t))
    return out, fams


def cmd_list(every, problems, args, sold):
    tsv = flag(args, "--tsv")
    rows, fams = pick(every, args, sold)
    if fams:
        for f in fams:
            if f not in FAMILIES:
                problems.append("no family " + f + " (" + ", ".join(FAMILIES) + ")")
    for k, fam, t in rows:
        print(("%s\t%s" % (k, t)) if tsv else ("%-34s %s" % (k, t)))
    if not tsv:
        print("%d lines, %d characters" % (len(rows), sum(len(t) for _, _, t in rows)))
    for p in problems:
        print("PROBLEM " + p)


def cmd_check(every, problems, args, sold):
    keys = flag(args, "--keys")
    bad = len(problems)
    for p in problems:
        print("PROBLEM " + p)
    pending = [k for k in RUNTIME_FIXED if k in PENDING and k not in english()]   # round m1w
    if pending:
        print("note: %d line(s) have no Localization row yet (the round that wires them adds it); their draft words stand in:"
              % len(pending))
        for line in wrap("  ", pending):
            print(line)
    state = cs_state()
    new_count = sum(len(r) for _, r in NEW)
    print("ScVoiceLines.cs: %s (%d V2 lines)%s" % (state, new_count, "" if state == "in step" else " - run gencs"))
    if state != "in step":
        bad += 1
    table = voice_table()
    print("voice table (Config/blocks.xml Voices): %d voices" % len(table))
    for r in RACES:
        for sex in ("male", "female"):
            n = sum(1 for v in table if v.lower().startswith(sex + "_" + r.lower() + "_"))
            if n != 2:
                print("  %s %s: %d voices in the table (the plan is two)" % (r, sex, n))
    by_fam = {}
    for k, (fam, _) in every.items():
        by_fam.setdefault(fam, []).append(k)
    for d in every_voice():
        bad += check_voice(d, "" if d in table else " (not in the table)", every, sold, keys)
    # round RV1: the raider voices - the raiders' families only, one voice per race and sex
    raider_fams = [f for f in FAMILIES if f in RAIDER_FAMILIES]
    raider_total = sum(len(by_fam.get(f, [])) for f in raider_fams)
    print("raider voices (Resources/RaiderVoices): %d in the table, %s; they say %s (%d lines), the residents' voices none of it"
          % (len(RAIDER_TABLE), "%d folders on disk" % len(voices_on_disk(RAIDER_VOICES)), "/".join(raider_fams), raider_total))
    for r in RACES:
        for sex in ("male", "female"):
            n = sum(1 for v in RAIDER_TABLE if v.lower().startswith(sex + "_" + r.lower() + "_"))
            if n != 1:
                print("  %s %s: %d raider voices in the table (the plan is one)" % (r, sex, n))
    complete = 0
    for d in every_raider_voice():
        listed = "" if d in RAIDER_TABLE else " (not in the raider table)"
        bad += check_voice(d, listed, every, sold, keys)
        have = clips(d)
        if have is not None and all(k in have for f in raider_fams for k in by_fam.get(f, [])):
            complete += 1
        elif d in RAIDER_TABLE:
            # round RV1: the raider table is recorded in full - a raider voice of it missing a line (or its folder) fails
            print("  %s: the raider table's voices are complete (round RV1) - a missing line here is a failure" % d)
            bad += 1
    print("raider voices complete: %d of %d (%d x %d taunt clips)" % (complete, len(every_raider_voice()), complete, raider_total))
    # round MILv: GRANITE's voice - the military family only; a line not recorded yet is no failure (it plays once its clip is there)
    mil_fams = [f for f in FAMILIES if f in MILITARY_FAMILIES]
    mil_total = sum(len(by_fam.get(f, [])) for f in mil_fams)
    mil1 = sum(1 for _, _, rnd, _ in MILITARY if rnd == "MIL1")
    mil2 = sum(1 for _, _, rnd, _ in MILITARY if rnd == "MIL2")
    mili = sum(1 for _, _, rnd, _ in MILITARY if rnd == "MILi")
    mil3 = sum(1 for _, _, rnd, _ in MILITARY if rnd == "MIL3")
    mil4 = sum(1 for _, _, rnd, _ in MILITARY if rnd == "MIL4")
    mil5 = sum(1 for _, _, rnd, _ in MILITARY if rnd == "MIL5")
    mil6b = sum(1 for _, _, rnd, _ in MILITARY if rnd == "MIL6b")
    ev3 = sum(1 for _, _, rnd, _ in MILITARY if rnd == "EV3")
    print("military voices (Resources/MilitaryVoices): GRANITE's %s, %d folder(s) on disk; it says %s (%d lines: %d played from round"
          " MILv, %d from round MIL2, %d from round MILi, %d from round MIL3, %d from round MIL4, %d from round MIL5, %d from round MIL6b, %d from round EV3, %d data only until"
          " the mortar's round), no other voice any of it"
          % ("/".join(MILITARY_TABLE), len(voices_on_disk(MILITARY_VOICES)), "/".join(mil_fams), mil_total, mil1, mil2, mili, mil3, mil4,
             mil5, mil6b, ev3, mil_total - mil1 - mil2 - mili - mil3 - mil4 - mil5 - mil6b - ev3))
    scout_fams = [f for f in FAMILIES if f in SCOUT_FAMILIES]
    print("  the stranded soldier's %s (round MILi) says %s (%d lines, %d dialog statements playing them), no other voice any of it"
          % ("/".join(SCOUT_TABLE), "/".join(scout_fams), sum(len(by_fam.get(f, [])) for f in scout_fams), len(SCOUT_STATEMENTS)))
    scout_sol = sum(1 for who, _ in sold.values() if set(who.split()) & {"IS", "IS4"})
    print("    and %d of GRANITE's soldiers' lines (round MILVO: the rows marked IS or IS4; IS4's stay off while the intro runs)" % scout_sol)
    # round MILVO: GRANITE's soldiers' voices - the soldier family; a line not recorded yet is no failure (Voice Control's own
    # voice says an order's reply until then, and SC's own moments wait for the clip)
    patrol = sum(1 for who, _ in sold.values() if who.split() == ["PT"])
    pilot = sum(1 for who, _ in sold.values() if who.split() == ["PL"])
    alone = sum(1 for k in sold if k not in every)
    print("  GRANITE's soldiers' voices (round MILVO): %d in the table, one man and one woman per race; they say the soldier family"
          " (%d lines: %d the residents' keys in the soldiers' words, %d the soldiers' alone; %d the patrols', %d a downed"
          " pilot's), no other voice any of it" % (len(SOLDIER_TABLE), len(sold), len(sold) - alone, alone, patrol, pilot))
    for r in RACES:
        for sex in ("male", "female"):
            n = sum(1 for v in SOLDIER_TABLE if v.lower().startswith(sex + "_" + r.lower() + "_"))
            if n != 1:
                print("  %s %s: %d soldier voices in the table (the plan is one)" % (r, sex, n))
    soldiers_done = 0
    for d in every_military_voice():
        if d in MILITARY_TABLE or d in SCOUT_TABLE or d in SOLDIER_TABLE:
            listed = ""
        elif is_soldier_voice(d):
            listed = " (not in the soldiers' table, a soldier's voice all the same)"
        else:
            listed = " (neither GRANITE's nor a soldier's: the game never plays it)"
        bad += check_voice(d, listed, every, sold, keys)
        have = clips(d)
        if is_soldier_voice(d) and have is not None and all(k in have for k in sold):
            soldiers_done += 1
    print("soldiers' voices complete: %d of %d (%d lines each)" % (soldiers_done, sum(1 for d in every_military_voice() if is_soldier_voice(d)), len(sold)))
    sys.exit(1 if bad else 0)


def check_voice(d, listed, every, sold, keys):
    """check, one voice: its lines (voice_rows: the families it says; round MILVO: a soldier's voice the SOLDIER rows, the
    stranded soldier's his scout family and SOLDIER's IS rows) recorded and not yet, and its stray clips; how many failures."""
    if not name_ok(d):
        if is_military_voice(d):     # round MILi
            print("%s%s: not named <male|female>_<Word>_<Name> - the game skips it" % (d, listed))
        else:
            print("%s%s: not named <male|female>_<Race>_<Name> with Race one of %s - the game skips it" % (d, listed, "/".join(RACES)))
        return 1
    rows = voice_rows(d, every, sold)
    fams = [f for f in FAMILIES if says(d, f)]
    by_fam = {}
    for k, (fam, _) in rows.items():
        by_fam.setdefault(fam, []).append(k)
    total = len(rows)
    have = clips(d)
    if have is None:
        print("%s%s: no folder yet - all %d lines not recorded yet" % (d, listed, total))
        if keys:
            for fam in fams:
                for line in wrap("  %s: " % fam, by_fam.get(fam, [])):
                    print(line)
        return 0
    missing = [k for k in rows if k not in have]
    unknown = sorted(k for k in have if k not in every and k not in sold)
    # round RV1: a line of the other set's families (a taunt in a resident's voice, a talk line in a raider voice) is stray;
    # round MILVO: a soldier's line in a resident's voice (sol.spot.1), a resident's line no soldier says in a soldier's
    other = sorted(k for k in have if (k in every or k in sold) and k not in rows)
    parts = []
    for fam in fams:
        ks = by_fam.get(fam, [])
        parts.append("%s %d/%d" % (fam, sum(1 for k in ks if k in have), len(ks)))
    print("%s%s: %d of %d lines (%s)" % (d, listed, total - len(missing), total, ", ".join(parts)))
    for fam in fams:
        ks = [k for k in by_fam.get(fam, []) if k not in have]
        if ks and fam in MILITARY_FAMILIES:
            # round MILv: by the round that plays them
            rounds = {k: rnd for k, _, rnd, _ in MILITARY}
            for rnd in MILITARY_ROUNDS:
                part = [k for k in ks if rounds.get(k) == rnd]
                if part:
                    what = {"MIL1": "plays from round MILv", "MIL2": "plays from round MIL2", "MILi": "plays from round MILi",
                            "MIL3": "plays from round MIL3", "MIL4": "plays from round MIL4", "MIL5": "plays from round MIL5",
                            "MIL6b": "plays from round MIL6b", "EV3": "plays from round EV3",
                            "MORTAR": "data until the mortar's round"}.get(rnd, "data until " + rnd)
                    for line in wrap("  not recorded yet, %s %s (%s): " % (fam, rnd, what), part):
                        print(line)
        elif ks and fam in SOLDIER_FAMILIES:
            # round MILVO: by where they play - the order replies, Voice Control's and 0-XNPCCore's lines, SC's refusals and
            # moments, the patrols' data - so a voice's gaps read at a glance
            groups = {}
            for k in ks:
                if sold.get(k, ("", ""))[0].split() == ["PT"]:
                    g = "patrols"
                elif sold.get(k, ("", ""))[0].split() == ["PL"]:
                    g = "a downed pilot"
                elif "." in k:
                    g = k.split(".")[0]
                else:
                    g = "dialog" if k in SOLDIER_STATEMENTS else "own"
                groups.setdefault(g, []).append(k)
            for g, part in groups.items():
                for line in wrap("  not recorded yet, soldier %s (%d): " % (g, len(part)), part):
                    print(line)
        elif ks:
            for line in wrap("  not recorded yet, %s: " % fam, ks):
                print(line)
    bad = 0
    if unknown:
        for line in wrap("  no such line: ", unknown):
            print(line)
        # round vo10: a copy of an alias's clip - ScVoice already plays the line it names
        for k in unknown:
            if k in ALIASES:
                print("  %s is an alias of %s (ALIASES): it plays that clip - remove %s.ogg" % (k, ALIASES[k], k))
        bad += len(unknown)
    if other:
        if is_soldier_voice(d):      # round MILVO
            what = "a soldier's voice says only %s" % "/".join(SOLDIER_FAMILIES)
        elif is_scout_voice(d):        # round MILi
            what = "the soldier's voice says only %s and the %s lines marked IS" % ("/".join(SCOUT_FAMILIES), "/".join(SOLDIER_FAMILIES))
        elif is_military_voice(d):     # round MILv
            what = "GRANITE's voice says only %s" % "/".join(MILITARY_FAMILIES)
        elif is_raider_voice(d):
            what = "a raider voice says only %s" % "/".join(RAIDER_FAMILIES)
        else:
            what = "%s: the raider voices' alone; %s: GRANITE's alone; %s: the soldier's alone; %s: GRANITE's soldiers' alone" % (
                "/".join(RAIDER_FAMILIES), "/".join(MILITARY_FAMILIES), "/".join(SCOUT_FAMILIES), "/".join(SOLDIER_FAMILIES))
        for line in wrap("  not this voice's (%s): " % what, other):
            print(line)
        bad += len(other)
    return bad


def cmd_cost(every, problems, sold):
    for p in problems:
        print("PROBLEM " + p)
    print("Characters per voice (about one ElevenLabs credit each):")
    print("  %-10s %6s %7s   %s" % ("family", "lines", "chars", "unique words (lines/chars)"))
    tot_lines = tot_chars = 0
    rows = []
    for fam in FAMILIES:
        ts = [t for k, (f, t) in every.items() if f == fam]
        if fam in SOLDIER_FAMILIES:
            ts = [w for who, w in sold.values()]          # round MILVO: apart from every_line's
        uniq = sorted(set(ts))
        rows.append((fam, len(ts), sum(len(t) for t in ts), len(uniq), sum(len(t) for t in uniq)))
    for fam, n, c, un, uc in rows:
        print("  %-10s %6d %7d   %d/%d" % (fam, n, c, un, uc))
    new_n = sum(r[1] for r in rows if r[0] not in NOT_V2)
    new_c = sum(r[2] for r in rows if r[0] not in NOT_V2)
    print("  %-10s %6d %7d" % ("new (V2)", new_n, new_c))
    print("  %-10s %6d %7d" % ("full set", sum(r[1] for r in rows), sum(r[2] for r in rows)))
    print("Still to record, per voice (from the folders; round RV1: the raider voices the raiders' families only; round MILv:"
          " GRANITE's the military family only; round MILi: the soldier's the scout family only (round MILVO: and the soldier"
          " family's IS lines); round MILVO: GRANITE's soldiers' the soldier family only; the residents' every other):")
    all_c = 0
    for d in every_voice() + every_raider_voice() + every_military_voice():
        have = clips(d) or set()
        miss = [(k, f, t) for k, (f, t) in voice_rows(d, every, sold).items() if k not in have]
        mn = sum(1 for _, f, _ in miss if f not in NOT_V2)
        mc = sum(len(t) for _, f, t in miss if f not in NOT_V2)
        dn = sum(1 for _, f, _ in miss if f in NOT_V2)
        dc = sum(len(t) for _, f, t in miss if f in NOT_V2)
        all_c += mc + dc
        print("  %-26s new %3d lines %6d chars, dialog+radio+horde+... %3d lines %6d chars, total %6d%s"
              % (d, mn, mc, dn, dc, mc + dc, "" if clips(d) is not None else "  (no folder yet)"))
    print("All voices together: %d characters" % all_c)


def cmd_sidecars(every, problems, args, sold):
    voice = option(args, "--voice")
    rows, _ = pick(every, args, sold)    # --new / --family only: every key, clip or not
    # round RV1: the raider voices too, each set given only the families it says; round MILv: and GRANITE's (made if missing);
    # round MILi: and the soldier's (every_military_voice)
    targets = [voice] if voice else voices_on_disk() + voices_on_disk(RAIDER_VOICES) + every_military_voice()
    for d in targets:
        if not name_ok(d):
            print("%s: not a voice folder name - skipped" % d)
            continue
        path = os.path.join(root_of(d), d)
        vr = voice_rows(d, every, sold)  # round MILVO: a soldier's voice its SOLDIER rows, the stranded soldier's the IS ones too
        mine = [(k, t) for k, fam, t in rows if k in vr and vr[k][0] == fam]
        if not os.path.isdir(path):
            if not mine and not voice:
                continue                 # round MILv: no folder made for nothing (GRANITE's or the soldier's, with --family of another set)
            if not voice and is_soldier_voice(d):
                continue                 # round MILVO: a soldier's folder is made by its clips (or --voice), never by a plain run
            os.makedirs(path)
        for k, t in mine:
            with io.open(os.path.join(path, k + ".txt"), "w", encoding="utf-8", newline="\n") as f:
                f.write(t + "\n")
        print("%s: %d sidecars" % (d, len(mine)))
    for p in problems:
        print("PROBLEM " + p)


def main():
    args = sys.argv[1:]
    cmd = args.pop(0) if args else "list"
    problems = []
    every = every_line(problems)
    sold = soldier_lines(problems, every)     # round MILVO
    if cmd == "list":
        cmd_list(every, problems, args, sold)
    elif cmd == "check":
        cmd_check(every, problems, args, sold)
    elif cmd == "cost":
        cmd_cost(every, problems, sold)
    elif cmd == "sidecars":
        cmd_sidecars(every, problems, args, sold)
    elif cmd == "gencs":
        with io.open(CS_TABLE, "w", encoding="utf-8", newline="\n") as f:
            f.write(cs_table())
        print("ScVoiceLines.cs: %d V2 lines in %d families, %d own lines, %d morale lines, %d hello lines, %d greet tags, %d aliases, "
              "%d activity lines, %d talk lines, %d GRANITE lines, %d soldier's lines, %d GRANITE soldiers' lines" % (
                  sum(len(r) for _, r in NEW), len(NEW), len(OWN), len(MORALE), len(HELLO), len(GREET_TAGS),
                  len(ALIASES) + len(SCOUT_STATEMENTS), len(ACTIVITY), len(TALK), len(MILITARY), len(SCOUT), len(SOLDIER)))
        for p in problems:
            print("PROBLEM " + p)
    else:
        print(__doc__)
        sys.exit(2)


if __name__ == "__main__":
    main()
