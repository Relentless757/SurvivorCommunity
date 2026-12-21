#!/usr/bin/env python3
"""
Generates the radio window, windowScRadio, into Config/XUi_InGame/windows.xml between its GENERATED
markers. Run from anywhere:  python Tools/generate_radio_ui.py

Written by the AshfallUI session (2026-10-13, user: make the radio window look like Ashfall UI) on the
community window's rules (Tools/generate_community_ui.py) - same palette, plates and controls. Since round MIL0 it is
one column with five tabs:

    [radio] RADIO STATION                                                  [x]
            Powered - 2 of 3 contacts out there
    +- the alert strip: two slots (the siege call, the raiders' demand, ... ) -+
    | ! X is under attack! 1:12 left to reach them ...  [ON OUR WAY] [WE CAN'T] |
    | ! Raiders want 5 ammo + 3 food for Elm St.            [PAY]   [REFUSE]   |
    +--------------------------------------------------------------------------+
    [ STATION ][ OUR PEOPLE ][ ENCLAVES ][  ALLIES  ][ MILITARY ]
       2 heard       SOS        Siege      1 allied     ready
    +- one tab's sections ------------------------------------------------------+
    |  Station:    the call for survivors, survivors heard, on the air          |
    |  Our people: supply runs, outposts, scout, barter                         |
    |  Enclaves:   enclaves you know (11 rows), their requests (4), siege calls  |
    |  Allies:     the ally pick, Send a fighter / Supply drop, the ally barter  |
    |  Military:   GRANITE - reputation, drops (four categories), support        |
    +--------------------------------------------------------------------------+
    the last action's message (the footer, on every tab)

E6 (2026-10-17) added the right-hand column, the Enclaves section: the enclaves the player knows (standing in the
markers' colours, benefit - blue while it applies - and where), their open requests (what, and the day to answer by or
deliver by) and a
siege call with its countdown and two buttons (both only while it is called, before the fight). The left column is the
window as it was; the window grew from 760 to 1384 wide - still narrower than the community window (1500), so it fits
wherever that does.

E7 (2026-11-03, the ideas design) added the Allies panel between the requests and the siege
calls, as the design's layout plan says: the Enclaves list went from 15 rows to 10 and the requests from 4 to 3 to make
room, the siege section lost 8 units of slack, and its bottom stays level with the barter section's. The panel picks one
Allied enclave with a cycling button (nearest first) and shows what they do for you and where; under it the barter with
that ally - Give, Get (a scavengers' group only: theirs is fixed otherwise) and Trade - and a hint line. Its plates,
buttons and icons are the same scui_* names and vanilla symbols as the rest, so AshfallUI's premium art and brass icons
apply to it with no patch.

E9 (2026-11-03, the ideas design) added the radio commands' row to the Allies panel, between the pick
and the barter: Send a fighter (the run icon) and Supply drop (the air drop icon), each half the row, each greyed with
the reason in its label as the station's own calls are. The room came from the Enclaves list again (10 rows to 8, 44
units): the requests and the Allies panel moved up, the panel grew from 150 to 194, and the siege section is where it
was. Its icons are ui_game_symbol_run and _airdrop, already in this window (the siege's On our way, the air drop call),
so AshfallUI's brass twins apply here too.

R2 (2026-11-09, round 27, research_radio_DESIGN_R2.md): the handheld radio opens this window from anywhere ("remote", the
Radio tab), relayed through a powered station at home. The distress section became SUPPLY RUNS ON THE RADIO: a row with the
runner pick (a cycling button, by name; its arrow only while there is another), where they are (ScRuns.StatusLine) and Call
home (decision 6: a physical runner who carries a radio, not pinned down, not on the way home already - else the reason in
its label, grayed), {runnone} in the row's place while nobody is out, and under it the distress lines as before. The room
came from the slack under the calls' descriptions (140 to 124: three lines each) and the contacts' list (106 to 96: three
contacts, RadioMaxContacts' default); the outposts and everything under them are where they were. The demand's Pay /
Refuse and the siege's "We can't come" gained ready bindings ({demandready}, {siegecantready}), so the station's controls
all gray out alike while the window is remote with the home station offline. Its new icon spots reuse this window's
ui_game_symbol_run and _arrow_right, so AshfallUI's brass twins apply here too.

MIL0 (2026-12-16, the military design's section 2, the radio's tabs): the window became ONE column, 760 x 940 (the station's own
width before E6), with five tabs grouped by who the player talks to - Station, Our people, Enclaves, Allies, Military -
and an alert strip that shows on every tab. Bands from the top: the header (0-84, as before), the alert strip (84-188:
two slots, ALERT_*), the tab row (192-252: five buttons of TAB_W, the selected one under a scui_tab_selected plate, a
badge line under each name), one tab's content (260-876) and the footer (884-932: {message}, the reply to the last press,
on every tab). Every section keeps its controls and bindings; what moved:
  - Station: the call for survivors (one full-width button), the survivors heard (taller), and ON THE AIR ({airlog}: the
    last 8 radio lines this player heard, newest first - ScRadioLog);
  - Our people: Supply runs (the distress lines under the row, four of them now), the outposts (8 lines), scout, barter;
  - Enclaves: the enclaves you know (11 rows, columns re-spread over the 680-wide content), their requests (4 rows) and
    the siege calls (its words and a hint: its buttons moved to the strip);
  - Allies: the Allies panel as it was, a full column wide;
  - Military: the air drop (btnDrop, one full-width button; MIL1 adds the military's own sections).
The strip holds the raiders' demand and the siege call, so btnDemandPay, btnDemandRefuse, btnSiegeGo and btnSiegeCant
are RETIRED: their actions are the slots' generic buttons btnAlert1A / 1B / 2A / 2B (A the answer, B the danger one),
which XUiC_ScRadio maps to the alert the slot holds (siege called, demand, siege live, runner distress - highest first;
a third or later is "+N more", {alertmore}). With Enclaves off (ScConfig.Enclaves) the Enclaves and Allies tabs hide
({enclavestabvisible}) and the Military tab shows third, as btnTabMilitaryAlt ({enclavestaboff}), so the row has no gap.
Each tab's sections sit in ONE depth-0 rect the size of the window ({tab<name>}), and the Enclaves and Allies wrappers in a
second one ({enclavestabvisible}): every child keeps its window coordinates and its depth. New plates and icons: none -
the strip is scui_window with a scui_btn_danger plate behind a live slot, the tabs AshfallUI's scui_tab_selected (vanilla's
look maps all three already), and On the air uses ui_game_symbol_talk, already in this window.

MIL1 (2026-12-16, the military design's sections 3.2, 3.3 and 3.10): the Military tab is GRANITE's - three sections:
  - REPUTATION: the header band carries the band's word ({milband}, colored {milbandcolor}), the reputation ({milrep}: "34 /
    100") and a bar ({milrepfill}, the community window's bar: scui_bar_track, a filled scui_fill_skill, scui_bar_frame);
    under it {milnext} (two lines: the next band and what it opens, the freeze, or GRANITE switched off);
  - DROPS: four category buttons (btnMilCatStandard, btnMilCatSupplies, btnMilCatWeapons, btnMilCatVehicle; the selected one
    under a scui_tab_selected plate, {milcat<name>}), the pick row (btnMilPick: {milpickicon} and {milpick}, its arrow while
    {milpickready}; {milcost}; btnMilRequest: the air drop icon and {milreqlabel}, grayed by {milreqready}), {milwhen} (two
    lines in {milwhencolor}: what the drop is and when it lands, or why it can't be called now) and {milclocks} (three
    lines: the clocks, then the drops on their way);
  - SUPPORT: three locked plates (recon, Overwatch, the mortar: no buttons until their rounds) and a hint line (MIL4:
    btnMilRecon and btnMilOverwatch, grayed by {milreconready} / {milowready}; {milhint}: recon's line and Overwatch's; MIL5:
    the drone strike, btnMilDrone, grayed by {mildroneready}, in the mortar's place - the mortar waits for a later round - and
    its line, {milhint}'s third);
MIL0's btnDrop is RETIRED: the Standard category's Request is the air drop now (vanilla's plane while the community is
Unknown to GRANITE). New icons: none outside vanilla's atlas (ui_game_symbol_airdrop, _fork, _water, _medical, _shape_ammo,
_brick, _gas, _beer, _rifle, _4x4, _sight, _hard_target, _explosion; the pick's icon is bound). The room under SUPPORT
(708-876) is MIL2's contract section's.

MIL2 (2026-12-16, the military design's section 8): reputation levels replace the bands, and GRANITE's daily contracts:
  - REPUTATION: the header band carries the level line ({millevel}: "Level 2 - Recognized", colored {millevelcolor}; wider
    than MIL1's band word, so the bar is shorter), the points to the next level ({milrep}: "140 / 300") and the bar
    ({milrepfill}: to the next level); {milnext} under it as before (the next level and what it opens);
  - CONTRACTS (716-876, the room MIL1 left): the heading band carries {milkhead} (when the board renews, what a contract
    pays the taker); four rows, one per board slot, each shown by {milk<n>visible}: the High Priority star ({milk<n>hp}),
    what it asks ({milk<n>what}), the reputation it pays ({milk<n>reward}, gold), its state ({milk<n>state} in
    {milk<n>statecolor}: offered, taken by whom, the kill count, done, failed, abandoned, withdrawn) and its button
    (btnMilContract<n>, shown by {milk<n>btn}, grayed by {milk<n>btnready}, labeled {milk<n>btnlabel}: Accept on an offer,
    Abandon on the player's own); {milknone} in the first row's place while the board is empty (or why there is none).
New icons: none outside vanilla's atlas (ui_game_symbol_star for High Priority, ui_game_symbol_quest for the heading).

MIL3 (2026-12-18, the military design's sections 3.3.2-3.3.4): Weapons and Vehicle are on GRANITE's list. The pick row
splits in two rects over the same room (left of Request, which stays where it was in a rect of its own):
  - {milpickrow} (every category but Weapons): MIL1's pick and cost - Vehicle's pick cycles the vehicles the community's
    level opens ({milpick}: "Humvee (tier 3)"; btnMilPick forward, a right click back), {milcost} its price;
  - {milweaponsrow} (Weapons): three tier buttons (btnMilWeapon1, btnMilWeapon2, btnMilWeapon3; the selected one under a
    scui_tab_selected plate, {milw<n>sel}), each with two lines: {milw<n>label} ("Tier 1") and {milw<n>state} in
    {milw<n>color} (the level that opens it while locked, the weapons clock while it runs, else its cost).
New icons: none.

VS1 (2026-12-19, the user's ask: cycling through every vehicle was tedious): Vehicle's pick row is a rect of its own,
{milvehrow} ({milpickrow} is Standard and Supplies only now): btnMilVehSelect ("Select Vehicle", grayed by {milvehready}:
GRANITE on and in contact, a lineup known) and beside it the pick ({milvehpick}: "Humvee (tier 3)", or why none) over its
cost ({milcost}). btnMilVehSelect opens the Select Vehicle window over the whole radio (milVehSelect, a depth-30 rect shown by
{milvsopen}, last in the window so it draws over every tab):
  - a veil over the window and a catcher rect (milVehWheel: on_scroll and on_press, so the wheel pages from anywhere over
    the window and nothing under it takes a click), then the panel (84-876, the content band and the strip's room):
  - its heading band: the 4x4 icon, "SELECT VEHICLE" and btnMilVehClose (the x icon);
  - the tier's header row: {milvstier} ("Tier 2"), {milvscost} (gold) and {milvslock} in {milvslockcolor} at the right
    ("Opens at Level 4 - Honored" in red, else "Open" in green);
  - the cards, in one of three layouts over the same room, each shown by {milvslayout<k>}: VS_LAYOUTS - one big card
    (slot 1), two stacked (slots 2-3), or a grid of two columns and three rows (slots 4-9). A card is btnMilVeh<n>
    (on_drag: the turntable turns by hand; on_scroll: the wheel pages over it too), a scui_tab_selected plate while it is
    the pick ({milvs<n>sel}), the 3D preview (texture milVehTex<n>: the controller hands it a RenderTexture and an opaque
    material) over a stage-dark backing, the 4x4 symbol while there is no preview ({milvs<n>placeholder}: loading, not
    installed here, no prefab), a veil and a lock while the tier is locked ({milvs<n>locked}), and a line with the name
    ({milvs<n>name}) and its state at the right ({milvs<n>state} in {milvs<n>statecolor}: Selected, Not installed here,
    "Level 4"); each card's parts in a rect shown by {milvs<n>visible};
  - the pager: btnMilVehPrev and btnMilVehNext (arrows, grayed by {milvsprevready} / {milvsnextready}) around {milvspage}
    ("Tier 2 - 2 of 4"); {milvsrotate} (when the lineup changes) and the hint (scMilVehHint) under it.
Every button of the window carries on_scroll (NGUI sends the wheel to the hovered collider only).
New icons: none outside vanilla's atlas (ui_game_symbol_4x4, ui_game_symbol_arrow_left, ui_game_symbol_lock).

RULES THAT MATTER (the community window's, unchanged):
- Buttons are <button> views: XUiC_ScRadio hooks each control's own OnPress (GetChildById), which a
  simplebutton's clickable child never raises. Each is a scui_btn plate with a label (and icon) over it.
- Every plate is a scui_* sprite handed [white]; AshfallUI ships premium art under the same names.
  Icons are vanilla menu symbols (AshfallUI draws them as their brass twins).
- A control that cannot act now keeps its plate but loses its hover plate, and its label dims: the
  {dropready} / {callready} / {scoutready} / {barterready} bindings say which. The labels still carry
  the reason (the controller writes it into {droplabel} / {calllabel} / {scoutdesc} / {barterdesc}).
- Control names are the controller's (HOOKED below - each must be in each look exactly once): btnClose, btnCall,
  btnScout<Resource>, btnBarterGive, btnBarterGet, btnBarterTrade; E7's btnAllyPick, btnAllyGive, btnAllyGet,
  btnAllyTrade; E9's btnAllyFighter, btnAllyDrop; R2's btnRunPick, btnRunRecall; MIL0's btnAlert1A, btnAlert1B,
  btnAlert2A, btnAlert2B and btnTabStation, btnTabPeople, btnTabEnclaves, btnTabAllies, btnTabMilitary, btnTabMilitaryAlt;
  MIL1's btnMilCatStandard, btnMilCatSupplies, btnMilCatWeapons, btnMilCatVehicle, btnMilPick and btnMilRequest;
  MIL2's btnMilContract1, btnMilContract2, btnMilContract3 and btnMilContract4; MIL3's btnMilWeapon1, btnMilWeapon2 and
  btnMilWeapon3; VS1's btnMilVehSelect, btnMilVehClose, btnMilVehPrev, btnMilVehNext and btnMilVeh1 to btnMilVeh9; MIL4's
  btnMilRecon and btnMilOverwatch; MIL5's btnMilDrone. The texture views milVehTex1 to milVehTex9 and the catcher milVehWheel are the
  controller's too (GetChildById).
- E6's rows are bound by index: enc<1..ENC_ROWS><name|standing|standingcolor|benefit|benefitcolor|where|visible>
  and req<1..REQ_ROWS><enc|what|due|duecolor|visible> - XUiC_ScRadio's EncRows / ReqRows must equal ENC_ROWS /
  REQ_ROWS. Bound colours are numeric "r,g,b,a" strings.
- E7's Allies panel binds allyname, allystate, allypickready, allyvisible (the barter row), allynone (the words in its
  place while it is hidden), allygive, allyget, allygetready, allytradeready, allyhint and allyhintcolor.
- E9's commands row binds allycallvisible (the row), allycallnone (the words in its place while it is hidden: no ally yet,
  or the calls switched off), allyfighterready, allyfighterlabel, allydropready and allydroplabel.
- R2's Supply runs row binds runvisible (the row), runnone (the words in its place while it is hidden), runname,
  runpickready, runstate, runrecallready and runrecalllabel; its controls are btnRunPick and btnRunRecall.
- MIL0's tabs bind tab<name> (the selected plate; and the tab's content wrapper), badge<name> and badge<name>color
  (<name>: station, people, enclaves, allies, military), enclavestabvisible and enclavestaboff; the strip binds
  alert<n>visible, alert<n>text, alert<n>buttons, alert<n>wide (shown, no buttons: the text takes the whole slot),
  alert<n>alabel, alert<n>aready, alert<n>blabel, alert<n>bready (n = 1, 2), alertnone and alertmore; Station binds
  airlog.
- MIL1's Military tab binds milrep, milrepfill, milnext, milcatstandard, milcatsupplies, milcatweapons, milcatvehicle,
  milpick, milpickicon, milpickready, milcost, milreqready, milreqlabel, milwhen, milwhencolor and milclocks; MIL2 binds
  millevel and millevelcolor (in place of MIL1's milband and milbandcolor), milkhead, milknone and, per board slot n (1-4),
  milk<n>visible, milk<n>hp, milk<n>what, milk<n>reward, milk<n>state, milk<n>statecolor, milk<n>btn, milk<n>btnready
  and milk<n>btnlabel; MIL3 binds milpickrow, milweaponsrow and, per weapon tier n (1-3), milw<n>sel, milw<n>label,
  milw<n>state and milw<n>color; VS1 binds milvehrow, milvehready, milvehpick, milvsopen, milvslayout1-3, milvstier,
  milvscost, milvslock, milvslockcolor, milvspage, milvsprevready, milvsnextready, milvsrotate and, per card slot n (1-9),
  milvs<n>visible, milvs<n>sel, milvs<n>tex, milvs<n>placeholder, milvs<n>locked, milvs<n>name, milvs<n>state and
  milvs<n>statecolor; MIL4 binds milreconready, milowready and milhint (the Support section's lines); MIL5 mildroneready.
- Round 32b (U32): two looks in one <conditional> - the window above when AshfallUI is loaded, vanilla's look otherwise
  (Tools/vanilla_look.py: vanilla's message box for the window, a header bar under the title, [darkGrey] sections with
  black rims, vanilla's buttons - a control that cannot act keeps its rest color under the pointer - and white text).
"""

import csv
import io
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import vanilla_look  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
MOD = os.path.dirname(HERE)
TARGET = os.path.join(MOD, "Config", "XUi_InGame", "windows.xml")
LOCALIZATION = os.path.join(MOD, "Config", "Localization.csv")

BEGIN = "\t<!-- GENERATED:BEGIN scradio (Tools/generate_radio_ui.py) -->"
END = "\t<!-- GENERATED:END scradio -->"
# What this generator replaced the first time: the hand-authored radio window - its comment banner, the
# <append xpath="/windows"> that holds it, and that append's close.
LEGACY = re.compile(r"\t<!-- The radio window \(.*?\t\t</window>\n\t</append>\n", re.S)

CONTROLLER = "SurvivorCommunity.ScRadio, SurvivorCommunity"

# MIL0: every control XUiC_ScRadio hooks (its Init) - each must be in each look exactly once, and no other button may be
HOOKED = ("btnClose", "btnCall",
          "btnScoutFood", "btnScoutMeds", "btnScoutAmmo", "btnScoutMaterials", "btnScoutFuel",
          "btnBarterGive", "btnBarterGet", "btnBarterTrade",
          "btnAllyPick", "btnAllyGive", "btnAllyGet", "btnAllyTrade", "btnAllyFighter", "btnAllyDrop",
          "btnRunPick", "btnRunRecall",
          "btnAlert1A", "btnAlert1B", "btnAlert2A", "btnAlert2B",
          "btnTabStation", "btnTabPeople", "btnTabEnclaves", "btnTabAllies", "btnTabMilitary", "btnTabMilitaryAlt",
          "btnMilCatStandard", "btnMilCatSupplies", "btnMilCatWeapons", "btnMilCatVehicle", "btnMilPick", "btnMilRequest",
          "btnMilContract1", "btnMilContract2", "btnMilContract3", "btnMilContract4",
          "btnMilWeapon1", "btnMilWeapon2", "btnMilWeapon3",
          "btnMilVehSelect", "btnMilVehClose", "btnMilVehPrev", "btnMilVehNext",
          "btnMilRecon", "btnMilOverwatch", "btnMilDrone") + tuple("btnMilVeh%d" % n for n in range(1, 10))
# MIL0: retired into the alert strip's btnAlert<n>A / B - none may come back. MIL1: btnDrop, into the Military tab's btnMilRequest
RETIRED = ("btnDemandPay", "btnDemandRefuse", "btnSiegeGo", "btnSiegeCant", "btnDrop")

# ---------------------------------------------------------------- geometry
WIN_W, WIN_H = 760, 940               # MIL0: one column, the station's own width before E6; 940 tall (the community window 924)
COMMUNITY_W = 1500                    # the community window's width: it fits the game's resolutions, so <= it does too
M = 24
PW = WIN_W - 2 * M                    # a section plate's width (712)
PAD = 16                              # a section's content inset
CW = PW - 2 * PAD                     # a section's content width (680)
HEAD_H = 38                           # a section's heading band: icon, title, rule
LINE = 16                             # a 14-point text line
CLOSE_X, CLOSE_W = WIN_W - M - 56, 56
# MIL0: the bands from the top - the header (0-84), the alert strip, the tab row, one tab's content, the footer
ALERT_Y, ALERT_H = 84, 104            # the strip's plate
SLOT_Y, SLOT_H = (92, 140), 44        # its two slots' tops and height
SLOT_X, SLOT_W = M + 8, PW - 16       # a slot's danger plate, inside the strip's
SLOT_PAD = 12                         # a slot's text inset
ALERT_BW, ALERT_GAP = 150, 8          # a slot's two buttons and the gap between them
MORE_W = 80                           # slot 2's "+N more", right-aligned at the end of its text
TABS_Y, TABS_H = 192, 60
TAB_W, TAB_H, TAB_GAP = 136, 44, 8    # five tabs and four gaps: PW
TAB_TOP = TABS_Y + (TABS_H - TAB_H) // 2
CONTENT_Y, CONTENT_END = 260, 876
MSG_Y, MSG_H = 884, 48                # the footer: {message}, two lines at 15 points
# Station
CALLS_Y, CALLS_H = 260, 124           # the call for survivors (R2: three lines of description)
CONTACTS_Y, CONTACTS_H = 392, 150     # survivors heard on the radio
AIR_Y, AIR_H = 550, 326               # on the air: the last 8 lines heard
# Our people
DISTRESS_Y, DISTRESS_H = 260, 150     # R2: Supply runs on the radio (MIL0: four distress lines under the row)
OUTPOSTS_Y, OUTPOSTS_H = 418, 190     # MIL0: 8 outposts listed (6 before)
SCOUT_Y, SCOUT_H = 616, 104
BARTER_Y, BARTER_H = 728, 104
# Enclaves (E6 - MIL0: a full column wide; the rows grew back from E9's 8 and 3)
ROW_H = 22                            # one enclave or request row
COL_H = 20                            # the column-heading row
ENC_Y, ENC_H, ENC_ROWS = 260, 324, 11
REQ_Y, REQ_H, REQ_ROWS = 592, 170, 4
SIEGE_Y, SIEGE_H = 770, 106           # its words and a hint (its buttons are the strip's)
# (binding field, key of its heading, x within the row, width); the row's labels are 14-point, ellipsis past the width
ENC_COLS = (("name", "scRadioEncColName", 0, 220), ("standing", "scRadioEncColStanding", 224, 90),
            ("benefit", "scRadioEncColBenefit", 318, 200), ("where", "scRadioEncColWhere", 522, 158))
REQ_COLS = (("enc", "scRadioReqColEnclave", 0, 220), ("what", "scRadioReqColWhat", 224, 300), ("due", "scRadioReqColDue", 528, 152))
# Allies (E7, E9)
ALLY_Y, ALLY_H = 260, 194
ALLY_PICK_W = 300                     # E7: the ally pick button
ALLY_GIVE_W, ALLY_GET_W, ALLY_GAP = 200, 170, 10    # E7: the barter row's Give and Get, and the gap between its buttons
ALLY_ROW = 36                         # E7: a row of the panel
ALLY_CALL_W = (CW - ALLY_GAP) // 2    # E9: each command button (Send a fighter, Supply drop): half the row
RUN_PICK_W, RUN_CALL_W, RUN_ROW = 200, 190, 36   # R2: the Supply runs row - the runner pick, Call home, the row's height
# Military (MIL1: GRANITE's reputation, drops and support; MIL0's lone air drop button retired)
MILREP_Y, MILREP_H = 260, 88          # the header band carries the level line, the points and the bar; {milnext} under it
MILLEVEL_W, MILREP_W = 230, 100       # MIL2: the level line ("Level 2 - Recognized", 16 points) and the points ("140 / 300")
MILBAR_W, MILBAR_H = 150, 14          # the reputation bar, at the header band's right end (MIL2: 150, MIL1's 180 less the level line's room)
MILDROP_Y, MILDROP_H = 356, 220       # the categories, the pick row, {milwhen} (2 lines), {milclocks} (3 lines)
MILSUP_Y, MILSUP_H = 584, 136         # recon and Overwatch (MIL4) and the drone strike (MIL5: its third line, 12 units more), a line for each under them
MILCON_Y, MILCON_H = 726, 150         # MIL2: the contracts - the heading band ({milkhead} on it) and four rows (MIL5: 160 less Support's third line)
MILK_ROWS, MILK_ROW = 4, 27           # MIL2: one row per board slot (XUiC_ScRadio's ScMilContracts.MaxSlots)
# MIL2: a contract row's parts left to right - the High Priority star, what it asks, the reputation, the state, the button
MILK_STAR_W, MILK_WHAT_W, MILK_REWARD_W, MILK_STATE_W, MILK_BTN_W = 22, 292, 56, 178, 112
MILK_GAP = 6
MIL_ROW = 36                          # a row of the Military tab (the categories, the pick, the support plates)
MIL_GAP = 8
MIL_CAT_W = (CW - 3 * MIL_GAP) // 4   # four categories over the content's width (164)
MIL_PICK_W, MIL_COST_W, MIL_REQ_W = 300, 150, 200
MIL_WPN_TIERS = 3                     # MIL3: the weapon tiers (ScMilDrops.WeaponTiers)
MIL_WPN_W = (MIL_PICK_W + 12 + MIL_COST_W - (MIL_WPN_TIERS - 1) * MIL_GAP) // MIL_WPN_TIERS   # their buttons in the pick and cost's room (148)
MIL_SUP_W = (CW - 2 * 10) // 3        # three support plates (220)
MIL_VEH_W = 210                       # VS1: Select Vehicle, in the pick's place; the pick and its cost beside it
# VS1: the Select Vehicle window - its panel over the strip and the content band; its bands from the top
VS_Y, VS_H = ALERT_Y, CONTENT_END - ALERT_Y          # 84-876
VS_HEAD_Y = VS_Y + HEAD_H + 6                         # the tier's header row (128)
VS_HEAD_H = 36
VS_CARDS_Y = VS_HEAD_Y + VS_HEAD_H + 10               # the cards (174)
VS_CARDS_H = 600
VS_PAGER_Y = VS_CARDS_Y + VS_CARDS_H + 8              # the pager row (782)
VS_PAGER_H = 36
VS_ROT_Y = VS_PAGER_Y + VS_PAGER_H + 4                # {milvsrotate} (822)
VS_HINT_Y = VS_ROT_Y + 20                             # the hint (842)
VS_ARROW_W = 44
VS_CLOSE_W = 44
VS_GAP = 8                                            # between cards
VS_INSET = 8                                          # a card's preview inside its plate
VS_NAME_H = 32                                        # a card's name line under the preview
VS_DEPTH = 30                                         # the window over everything (XUi depth is cumulative)
# VS1: (first slot, columns, rows) - one card, two stacked, a grid of six (XUiC_ScRadioVehicles.VehLayouts)
VS_LAYOUTS = ((1, 1, 1), (2, 1, 2), (4, 2, 3))
VS_SLOTS = 9
# (button, its selected binding, label key)
MIL_CATS = (("btnMilCatStandard", "milcatstandard", "scMilCatStandard"),
            ("btnMilCatSupplies", "milcatsupplies", "scMilCatSupplies"),
            ("btnMilCatWeapons", "milcatweapons", "scMilCatWeapons"),
            ("btnMilCatVehicle", "milcatvehicle", "scMilCatVehicle"))
# (icon, label key, button, its ready binding) - MIL4: recon and Overwatch; MIL5: the drone strike, in the mortar's place
MIL_SUPPORT = (("ui_game_symbol_sight", "scMilSupportRecon", "btnMilRecon", "milreconready"),
               ("ui_game_symbol_hard_target", "scMilSupportOverwatch", "btnMilOverwatch", "milowready"),
               ("ui_game_symbol_explosion", "scMilSupportDrone", "btnMilDrone", "mildroneready"))

# ---------------------------------------------------------------- palette (the community window's)
TITLE = "226,219,203,255"
BODY = "226,220,208,255"
DIM = "190,182,166,255"
OFF = "130,124,112,255"               # a control that cannot act now
GOLD = "206,178,120,255"
DANGER_TEXT = "240,150,130,255"

SCOUTS = (("btnScoutFood", "ui_game_symbol_fork", "scRunFood"),
          ("btnScoutMeds", "ui_game_symbol_medical", "scRunMeds"),
          ("btnScoutAmmo", "ui_game_symbol_shape_ammo", "scRunAmmo"),
          ("btnScoutMaterials", "ui_game_symbol_brick", "scRunMaterials"),
          ("btnScoutFuel", "ui_game_symbol_gas", "scRunFuel"))

# MIL0: (button, label key, badge binding, active binding, shown binding or None, slot in the row). With Enclaves off the
# Enclaves and Allies tabs hide and the Military tab shows in the third slot (btnTabMilitaryAlt), so the row has no gap.
TABS = (("btnTabStation", "scRadioTabStation", "badgestation", "tabstation", None, 0),
        ("btnTabPeople", "scRadioTabPeople", "badgepeople", "tabpeople", None, 1),
        ("btnTabEnclaves", "scRadioTabEnclaves", "badgeenclaves", "tabenclaves", "enclavestabvisible", 2),
        ("btnTabAllies", "scRadioTabAllies", "badgeallies", "taballies", "enclavestabvisible", 3),
        ("btnTabMilitary", "scRadioTabMilitary", "badgemilitary", "tabmilitary", "enclavestabvisible", 4),
        ("btnTabMilitaryAlt", "scRadioTabMilitary", "badgemilitary", "tabmilitary", "enclavestaboff", 2))


def plate(sprite, x, y, w, h, depth=0, extra=""):
    return ('<sprite depth="%d" sprite="%s" type="sliced" color="[white]" pos="%d,%d" width="%d" height="%d"%s/>'
            % (depth, sprite, x, y, w, h, (" " + extra) if extra else ""))


def icon(sprite, cx, cy, size, depth=3, extra=""):
    return ('<sprite depth="%d" sprite="%s" pos="%d,%d" width="%d" height="%d" pivot="center" color="[white]"%s/>'
            % (depth, sprite, cx, cy, size, size, (" " + extra) if extra else ""))


def label(x, y, w, h, size, color, text=None, key=None, extra=""):
    t = ('text="%s"' % text) if text is not None else ('text_key="%s"' % key)
    return ('<label depth="4" pos="%d,%d" width="%d" height="%d" font_size="%d" %s color="%s"%s/>'
            % (x, y, w, h, size, t, color, (" " + extra) if extra else ""))


def centred(x, py, w, ph, size, color, text=None, key=None, extra=""):
    """A label centred in a box whose top is py (negative) and height ph."""
    return label(x, py - (ph - size) // 2, w, size + 6, size, color, text=text, key=key, extra=extra)


def button(name, x, y, w, h, ready=None, sprite="scui_btn", hover="scui_btn_hover", extra=""):
    """A <button> plate. With `ready` (a binding) it loses its hover plate while that is false. VS1: extra attributes (on_scroll ...)."""
    if ready:
        hover = "{# %s ? '%s' : '%s' }" % (ready, hover, sprite)
    return ('<button depth="2" name="%s" pos="%d,%d" width="%d" height="%d" sprite="%s" hoversprite="%s" '
            'defaultcolor="[white]" hovercolor="[white]" type="sliced" hoverscale="1.0" sound="[paging_click]"%s/>'
            % (name, x, y, w, h, sprite, hover, (" " + extra) if extra else ""))


def tone(ready):
    """A control label's colour: body text when it can act, dimmed when it cannot."""
    return "{# %s ? '%s' : '%s' }" % (ready, BODY, OFF)


def danger_tone(ready):
    """R2: a danger control's label color: its red when it can act, dimmed when it cannot."""
    return "{# %s ? '%s' : '%s' }" % (ready, DANGER_TEXT, OFF)


def wrap(binding, lines, name=None):
    """MIL0: lines in a depth-0 rect the size of the window, shown by {binding}: every child keeps its window coordinates
    and its depth (XUi depth is cumulative), and a hidden wrapper hides its buttons' colliders too."""
    named = ' name="%s"' % name if name else ""
    return (['<rect depth="0"%s pos="0,0" width="%d" height="%d" visible="{%s}">' % (named, WIN_W, WIN_H, binding)]
            + ["\t" + line for line in lines] + ["</rect>"])


def section(y, h, sprite, key, x=M, w=PW):
    """A section plate with its heading band: icon, upper-case title, a rule under them."""
    return [plate("scui_window", x, -y, w, h),
            icon(sprite, x + PAD + 11, -(y + 19), 22),
            label(x + PAD + 30, -(y + 9), w - 2 * PAD - 30, 24, 18, TITLE, key=key, extra='upper_case="true"'),
            plate("scui_divider", x + PAD, -(y + HEAD_H - 4), w - 2 * PAD, 3, depth=1)]


def body(y, h, binding, extra=""):
    """A section's text under its heading."""
    return label(M + PAD, -(y + HEAD_H + 2), CW, h - HEAD_H - 6, 14, BODY, text="{%s}" % binding, extra=extra)


ELLIPSIS = 'overflow="ClampContent" overflow_ellipsis="true"'


def table(y, prefix, cols, rows, none_binding, more_binding):
    """E6: a section's rows under a heading row - one <rect> per row, shown by {<prefix><n>visible}, a 14-point label per
    column bound {<prefix><n><field>} (a field with a colour binds {<prefix><n><field>color}); the empty text at the first
    row, the "+N more" line under the last."""
    x0 = M + PAD
    top = y + HEAD_H + 2
    o = [label(x0 + cx, -top, cw, COL_H, 13, DIM, key=key, extra=ELLIPSIS) for (_f, key, cx, cw) in cols]
    first = top + COL_H
    for n in range(1, rows + 1):
        ry = first + (n - 1) * ROW_H
        o.append('<rect depth="1" pos="%d,%d" width="%d" height="%d" visible="{%s%dvisible}">' % (x0, -ry, CW, ROW_H, prefix, n))
        for (f, _key, cx, cw) in cols:
            colour = "{%s%d%scolor}" % (prefix, n, f) if f in COLOURED[prefix] else (DIM if f == "where" else BODY)
            o.append("\t" + label(cx, 0, cw, ROW_H - 2, 14, colour, text="{%s%d%s}" % (prefix, n, f), extra=ELLIPSIS))
        o.append("</rect>")
    o.append(label(x0, -first, CW, ROW_H - 2, 14, DIM, text="{%s}" % none_binding))
    o.append(label(x0, -(first + rows * ROW_H), CW, ROW_H - 2, 13, DIM, text="{%s}" % more_binding, extra=ELLIPSIS))
    return o


# which row fields carry a colour binding ({<prefix><n><field>color})
COLOURED = {"enc": ("standing", "benefit"), "req": ("due",)}


def enclaves():
    o = section(ENC_Y, ENC_H, "ui_game_symbol_allies", "scRadioEnclavesHeader")
    return o + table(ENC_Y, "enc", ENC_COLS, ENC_ROWS, "encnone", "encmore")


def requests():
    o = section(REQ_Y, REQ_H, "ui_game_symbol_quest", "scRadioRequestsHeader")
    return o + table(REQ_Y, "req", REQ_COLS, REQ_ROWS, "reqnone", "reqmore")


def siege():
    """E6: the siege call - its words and countdown, and a hint line. MIL0: its two buttons ("On our way", "We can't come")
    are the alert strip's now, on every tab; {siegehint} points there while the call is on."""
    x0 = M + PAD
    ty = SIEGE_Y + HEAD_H + 2
    o = section(SIEGE_Y, SIEGE_H, "ui_game_symbol_defense", "scRadioSiegeHeader")
    o += [label(x0, -ty, CW, 3 * LINE, 14, "{siegecolor}", text="{siegetext}"),
          label(x0, -(ty + 3 * LINE), CW, SIEGE_Y + SIEGE_H - (ty + 3 * LINE), 13, GOLD, text="{siegehint}", extra=ELLIPSIS)]
    return o


def allies():
    """E7: the Allies panel - the ally pick (a cycling button, nearest first; its arrow only while there is another to
    cycle to) with what they do for you and where; under it the barter with them (Give, Get, Trade: shown while an ally is
    picked and the barter is on - else {allynone} says why there) and a hint line (why not, how it works, or the last
    trade). E9 adds the radio commands' row between the pick and the barter: Send a fighter and Supply drop, shown while an
    ally is picked and the calls are on - else {allycallnone} says why there (no ally yet: how to get one) - each label
    the command or why it can't be made now; the hint line also tells of the call that is on."""
    x0 = M + PAD
    py = ALLY_Y + HEAD_H + 2              # the pick row
    cy = py + ALLY_ROW + 6                # E9: the commands row
    by = cy + ALLY_ROW + 6                # the barter row
    hy = by + ALLY_ROW + 4                # the hint line
    drop_x = ALLY_CALL_W + ALLY_GAP
    get_x = ALLY_GIVE_W + ALLY_GAP
    trade_x = get_x + ALLY_GET_W + ALLY_GAP
    trade_w = CW - trade_x
    o = section(ALLY_Y, ALLY_H, "ui_game_symbol_map_trader", "scRadioAlliesHeader")
    o += [button("btnAllyPick", x0, -py, ALLY_PICK_W, ALLY_ROW, ready="allypickready"),
          centred(x0 + 10, -py, ALLY_PICK_W - 44, ALLY_ROW, 15, BODY, text="{allyname}", extra='justify="center" ' + ELLIPSIS),
          icon("ui_game_symbol_arrow_right", x0 + ALLY_PICK_W - 20, -(py + ALLY_ROW // 2), 18, depth=4, extra='visible="{allypickready}"'),
          centred(x0 + ALLY_PICK_W + 12, -py, CW - ALLY_PICK_W - 12, ALLY_ROW, 14, DIM, text="{allystate}", extra=ELLIPSIS),
          '<rect depth="1" pos="%d,%d" width="%d" height="%d" visible="{allycallvisible}">' % (x0, -cy, CW, ALLY_ROW),
          "\t" + button("btnAllyFighter", 0, 0, ALLY_CALL_W, ALLY_ROW, ready="allyfighterready"),
          "\t" + icon("ui_game_symbol_run", 22, -(ALLY_ROW // 2), 20, depth=4),
          "\t" + centred(36, 0, ALLY_CALL_W - 44, ALLY_ROW, 15, tone("allyfighterready"), text="{allyfighterlabel}",
                         extra='justify="center" upper_case="true" ' + ELLIPSIS),
          "\t" + button("btnAllyDrop", drop_x, 0, ALLY_CALL_W, ALLY_ROW, ready="allydropready"),
          "\t" + icon("ui_game_symbol_airdrop", drop_x + 22, -(ALLY_ROW // 2), 20, depth=4),
          "\t" + centred(drop_x + 36, 0, ALLY_CALL_W - 44, ALLY_ROW, 15, tone("allydropready"), text="{allydroplabel}",
                         extra='justify="center" upper_case="true" ' + ELLIPSIS),
          "</rect>",
          label(x0, -cy, CW, 40, 14, DIM, text="{allycallnone}"),
          '<rect depth="1" pos="%d,%d" width="%d" height="%d" visible="{allyvisible}">' % (x0, -by, CW, ALLY_ROW),
          "\t" + button("btnAllyGive", 0, 0, ALLY_GIVE_W, ALLY_ROW),
          "\t" + centred(0, 0, ALLY_GIVE_W, ALLY_ROW, 15, BODY, text="{allygive}", extra='justify="center" ' + ELLIPSIS),
          "\t" + button("btnAllyGet", get_x, 0, ALLY_GET_W, ALLY_ROW, ready="allygetready"),
          "\t" + centred(get_x, 0, ALLY_GET_W, ALLY_ROW, 15, BODY, text="{allyget}", extra='justify="center" ' + ELLIPSIS),
          "\t" + button("btnAllyTrade", trade_x, 0, trade_w, ALLY_ROW, ready="allytradeready"),
          "\t" + icon("ui_game_symbol_coin", trade_x + 22, -(ALLY_ROW // 2), 20, depth=4),
          "\t" + centred(trade_x + 36, 0, trade_w - 44, ALLY_ROW, 15, tone("allytradeready"), key="scRadioBarterTrade",
                         extra='justify="center" upper_case="true"'),
          "</rect>",
          label(x0, -by, CW, 40, 14, DIM, text="{allynone}"),
          label(x0, -hy, CW, 20, 13, "{allyhintcolor}", text="{allyhint}", extra=ELLIPSIS)]
    return o


def header():
    """The icon, the title, the status line (MIL0: it shrinks rather than wrap in the narrower window) and Close."""
    text_w = CLOSE_X - 8 - 94
    return [icon("ui_game_symbol_talk", 52, -40, 56),
            label(92, -8, text_w + 2, 44, 40, TITLE, text="{title}", extra='upper_case="true" ' + ELLIPSIS + ' max_line_count="1"'),
            label(94, -52, text_w, 24, 17, GOLD, text="{status}", extra='overflow="ShrinkContent" max_line_count="1"'),
            button("btnClose", CLOSE_X, -18, CLOSE_W, 48),
            icon("ui_game_symbol_x", CLOSE_X + CLOSE_W // 2, -42, 24, depth=4)]


def call(y, h, name, sprite, lab, desc, ready):
    """MIL0: one call a full section wide (the call for survivors, the air drop) - a big button with its icon, the reason
    it cannot go yet in its label, and what it does underneath (the two calls sat side by side before)."""
    x = M + PAD
    by = y + 14
    return [plate("scui_window", M, -y, PW, h),
            button(name, x, -by, CW, 46, ready=ready),
            icon(sprite, x + 28, -(by + 23), 28, depth=4),
            centred(x + 50, -by, CW - 100, 46, 17, tone(ready), text="{%s}" % lab, extra='justify="center" upper_case="true" ' + ELLIPSIS),
            label(x + 2, -(by + 56), CW - 4, h - 14 - 56 - 6, 14, DIM, text="{%s}" % desc)]


def runs():
    """R2: SUPPLY RUNS ON THE RADIO (the distress section before) - a row: the runner pick (a cycling button, by name; its arrow
    only while there is another), where they are, Call home (its label the command or why not, grayed by {runrecallready});
    {runnone} in the row's place while nobody is out; under it the distress lines, as the section had them."""
    x0 = M + PAD
    ry = DISTRESS_Y + HEAD_H + 2            # the row
    call_x = CW - RUN_CALL_W
    state_x = RUN_PICK_W + 10
    state_w = call_x - 10 - state_x
    ty = ry + RUN_ROW + 4                   # the distress lines
    o = section(DISTRESS_Y, DISTRESS_H, "ui_game_symbol_map_waypoint_set", "scRadioRunsHeader")
    o += ['<rect depth="1" pos="%d,%d" width="%d" height="%d" visible="{runvisible}">' % (x0, -ry, CW, RUN_ROW),
          "\t" + button("btnRunPick", 0, 0, RUN_PICK_W, RUN_ROW, ready="runpickready"),
          "\t" + centred(10, 0, RUN_PICK_W - 44, RUN_ROW, 15, BODY, text="{runname}", extra='justify="center" ' + ELLIPSIS),
          "\t" + icon("ui_game_symbol_arrow_right", RUN_PICK_W - 20, -(RUN_ROW // 2), 18, depth=4, extra='visible="{runpickready}"'),
          "\t" + centred(state_x, 0, state_w, RUN_ROW, 14, DIM, text="{runstate}", extra=ELLIPSIS),
          "\t" + button("btnRunRecall", call_x, 0, RUN_CALL_W, RUN_ROW, ready="runrecallready"),
          "\t" + icon("ui_game_symbol_run", call_x + 22, -(RUN_ROW // 2), 20, depth=4),
          "\t" + centred(call_x + 36, 0, RUN_CALL_W - 44, RUN_ROW, 15, tone("runrecallready"), text="{runrecalllabel}",
                         extra='justify="center" upper_case="true" ' + ELLIPSIS),
          "</rect>",
          label(x0, -ry, CW, 40, 14, DIM, text="{runnone}"),
          label(x0, -ty, CW, DISTRESS_Y + DISTRESS_H - 4 - ty, 14, BODY, text="{distress}")]
    return o


def scout():
    n = len(SCOUTS)
    gap = 10
    bw = (CW - (n - 1) * gap) // n
    by = SCOUT_Y + HEAD_H + 4
    o = section(SCOUT_Y, SCOUT_H, "ui_game_symbol_search", "scRadioScoutHeader")
    for i, (name, sprite, key) in enumerate(SCOUTS):
        x = M + PAD + i * (bw + gap)
        o += [button(name, x, -by, bw, 36, ready="scoutready"),
              icon(sprite, x + 20, -(by + 18), 20, depth=4),
              centred(x + 34, -by, bw - 40, 36, 15, tone("scoutready"), key=key, extra='upper_case="true"')]
    o.append(label(M + PAD, -(by + 40), CW, 20, 13, DIM, text="{scoutdesc}"))
    return o


def barter():
    by = BARTER_Y + HEAD_H + 4
    x0 = M + PAD
    give_w, get_w, gap = 250, 210, 10
    trade_x = x0 + give_w + gap + get_w + gap
    trade_w = M + PW - PAD - trade_x
    o = section(BARTER_Y, BARTER_H, "ui_game_symbol_barter", "scRadioBarterHeader")
    o += [button("btnBarterGive", x0, -by, give_w, 36),
          centred(x0, -by, give_w, 36, 15, BODY, text="{bartergive}", extra='justify="center"'),
          button("btnBarterGet", x0 + give_w + gap, -by, get_w, 36),
          centred(x0 + give_w + gap, -by, get_w, 36, 15, BODY, text="{barterget}", extra='justify="center"'),
          button("btnBarterTrade", trade_x, -by, trade_w, 36, ready="barterready"),
          icon("ui_game_symbol_coin", trade_x + 22, -(by + 18), 20, depth=4),
          centred(trade_x + 36, -by, trade_w - 44, 36, 15, tone("barterready"), key="scRadioBarterTrade",
                  extra='justify="center" upper_case="true"'),
          label(x0, -(by + 40), CW, 20, 13, DIM, text="{barterdesc}")]
    return o


# ---------------------------------------------------------------- MIL0: the alert strip, the tabs, the footer

def slot_geometry():
    """A slot's columns: the text's left, its width with the buttons and without, buttons A and B's left."""
    bx = SLOT_X + SLOT_W - SLOT_PAD - ALERT_BW
    ax = bx - ALERT_GAP - ALERT_BW
    tx = SLOT_X + SLOT_PAD
    return tx, ax - 12 - tx, SLOT_W - 2 * SLOT_PAD, ax, bx


def alerts():
    """MIL0: the alert strip under the header, on every tab - two slots, the highest alert in slot 1 (XUiC_ScRadio.BuildAlerts:
    a siege called, a raiders' demand, a siege on, a runner in distress). A live slot is a scui_btn_danger plate with the
    alert's words (two lines at most, clamped) and, for an alert with an answer, buttons A (its answer) and B (the danger
    one) on the right; without buttons the words take the whole slot ({alert<n>wide}). A third or later alert is
    {alertmore} at the end of slot 2's words. With none, slot 1 says so ({alertnone}); the strip keeps its height."""
    tx, narrow, wide, ax, bx = slot_geometry()
    bh = SLOT_H - 8
    o = [plate("scui_window", M, -ALERT_Y, PW, ALERT_H),
         label(tx, -(SLOT_Y[0] + 12), wide, 20, 14, DIM, text="{alertnone}", extra=ELLIPSIS)]
    for n, y in enumerate(SLOT_Y, 1):
        more = MORE_W + 4 if n == 2 else 0
        slot = [plate("scui_btn_danger", SLOT_X, -y, SLOT_W, SLOT_H, depth=1),
                label(tx, -(y + 5), narrow - more, SLOT_H - 10, 14, DANGER_TEXT, text="{alert%dtext}" % n,
                      extra='visible="{alert%dbuttons}" %s' % (n, ELLIPSIS)),
                label(tx, -(y + 5), wide - more, SLOT_H - 10, 14, DANGER_TEXT, text="{alert%dtext}" % n,
                      extra='visible="{alert%dwide}" %s' % (n, ELLIPSIS))]
        if n == 2:
            slot += [label(tx + narrow - MORE_W, -(y + 14), MORE_W, 18, 13, GOLD, text="{alertmore}",
                           extra='justify="right" visible="{alert2buttons}"'),
                     label(tx + wide - MORE_W, -(y + 14), MORE_W, 18, 13, GOLD, text="{alertmore}",
                           extra='justify="right" visible="{alert2wide}"')]
        slot += wrap("alert%dbuttons" % n, [
            button("btnAlert%dA" % n, ax, -(y + 4), ALERT_BW, bh, ready="alert%daready" % n),
            centred(ax + 4, -(y + 4), ALERT_BW - 8, bh, 15, tone("alert%daready" % n), text="{alert%dalabel}" % n,
                    extra='justify="center" upper_case="true" ' + ELLIPSIS),
            button("btnAlert%dB" % n, bx, -(y + 4), ALERT_BW, bh, ready="alert%dbready" % n, sprite="scui_btn_danger"),
            centred(bx + 4, -(y + 4), ALERT_BW - 8, bh, 15, danger_tone("alert%dbready" % n), text="{alert%dblabel}" % n,
                    extra='justify="center" upper_case="true" ' + ELLIPSIS)])
        o += wrap("alert%dvisible" % n, slot)
    return o


def tab_x(slot):
    return M + slot * (TAB_W + TAB_GAP)


def tabs():
    """MIL0: the tab row, the community window's tab pattern (generate_community_ui.py tabs()): a button per tab, the selected
    one under a scui_tab_selected plate (depth 3, in a depth-0 rect shown by its tab<name> binding), its upper-case name over
    a badge line (badge<name>, colored by badge<name>color: gold, or the danger red while the tab owns an alert)."""
    o = []
    for name, key, badge, active, shown, slot in TABS:
        x = tab_x(slot)
        t = [button(name, x, -TAB_TOP, TAB_W, TAB_H),
             '<rect depth="0" pos="0,0" width="%d" height="%d" visible="{%s}">' % (WIN_W, WIN_H, active),
             "\t" + plate("scui_tab_selected", x, -TAB_TOP, TAB_W, TAB_H, depth=3),
             "</rect>",
             label(x + 4, -(TAB_TOP + 3), TAB_W - 8, 20, 15, TITLE, key=key, extra='justify="center" upper_case="true"'),
             label(x + 4, -(TAB_TOP + 23), TAB_W - 8, 18, 14, "{%scolor}" % badge, text="{%s}" % badge,
                   extra='justify="center" ' + ELLIPSIS)]
        o += wrap(shown, t) if shown else t
    return o


def station():
    o = call(CALLS_Y, CALLS_H, "btnCall", "ui_game_symbol_players", "calllabel", "calldesc", "callready")
    o += section(CONTACTS_Y, CONTACTS_H, "ui_game_symbol_talk", "scRadioContactsHeader")
    o.append(body(CONTACTS_Y, CONTACTS_H, "contacts"))
    o += section(AIR_Y, AIR_H, "ui_game_symbol_talk", "scRadioOnAirHeader")
    o.append(body(AIR_Y, AIR_H, "airlog", extra=ELLIPSIS))      # newest first: a clamp loses the oldest
    return o


def people():
    o = runs()                          # R2: Supply runs on the radio (the distress lines under its row)
    o += section(OUTPOSTS_Y, OUTPOSTS_H, "ui_game_symbol_map_town", "scRadioOutpostsHeader")
    o.append(body(OUTPOSTS_Y, OUTPOSTS_H, "outposts"))
    o += scout()
    o += barter()
    return o


def mil_reputation():
    """MIL1: REPUTATION - its header band also carries the standing, the reputation and the bar (the community window's bar);
    {milnext} under it: the next level and what it opens, the freeze, or GRANITE switched off. MIL2: the standing is the
    level line ({millevel}: "Level 2 - Recognized"), the points run to the next level ({milrep}: "140 / 300")."""
    x0, y = M + PAD, MILREP_Y
    bar_x = x0 + CW - MILBAR_W
    rep_x = bar_x - 12 - MILREP_W
    band_x = rep_x - 8 - MILLEVEL_W
    ix, iy = 3, 3                         # the bar's fill inside its rim (the community window's THIN)
    by = y + 13
    return [plate("scui_window", M, -y, PW, MILREP_H),
            icon("ui_game_symbol_map_fortress", x0 + 11, -(y + 19), 22),
            label(x0 + 30, -(y + 9), band_x - 8 - (x0 + 30), 24, 18, TITLE, key="scMilRepHeader", extra='upper_case="true" ' + ELLIPSIS),
            label(band_x, -(y + 12), MILLEVEL_W, 22, 16, "{millevelcolor}", text="{millevel}", extra='justify="right" upper_case="true" ' + ELLIPSIS),
            label(rep_x, -(y + 12), MILREP_W, 20, 15, BODY, text="{milrep}", extra='justify="center"'),
            plate("scui_bar_track", bar_x, -by, MILBAR_W, MILBAR_H, depth=2),
            '<sprite depth="3" sprite="scui_fill_skill" type="filled" fill="{milrepfill}" color="[white]" pos="%d,%d" width="%d" height="%d"/>'
            % (bar_x + ix, -(by + iy), MILBAR_W - 2 * ix, MILBAR_H - 2 * iy),
            plate("scui_bar_frame", bar_x, -by, MILBAR_W, MILBAR_H, depth=4, extra='fillcenter="false"'),
            plate("scui_divider", x0, -(y + HEAD_H - 4), CW, 3, depth=1),
            label(x0, -(y + HEAD_H + 2), CW, MILREP_H - HEAD_H - 8, 14, BODY, text="{milnext}", extra=ELLIPSIS)]


def mil_drops():
    """MIL1: DROPS - the four categories (the selected one under a scui_tab_selected plate), the pick row (btnMilPick cycles
    inside the category: its arrow while there is another; the cost; btnMilRequest, grayed with the reason in {milwhen}),
    {milwhen} (what the drop is and when it lands, or why not) and {milclocks} (the clocks, the drops on their way).
    MIL3: the pick and the cost in a rect shown by {milpickrow}; Weapons' three tier buttons in a rect over the same room
    shown by {milweaponsrow} (a hidden rect hides its buttons' colliders); Request in a rect of its own, always there.
    VS1: Vehicle's own rect over the same room ({milvehrow}): Select Vehicle, and beside it the pick over its cost."""
    x0 = M + PAD
    cy = MILDROP_Y + HEAD_H + 4           # the categories
    py = cy + MIL_ROW + MIL_GAP           # the pick row
    wy = py + MIL_ROW + 6                 # {milwhen}
    ky = wy + 2 * LINE + 4                # {milclocks}
    cost_x = MIL_PICK_W + 12
    req_x = CW - MIL_REQ_W
    o = section(MILDROP_Y, MILDROP_H, "ui_game_symbol_airdrop", "scMilDropsHeader")
    for i, (name, selected, key) in enumerate(MIL_CATS):
        x = x0 + i * (MIL_CAT_W + MIL_GAP)
        o += [button(name, x, -cy, MIL_CAT_W, MIL_ROW),
              '<rect depth="0" pos="0,0" width="%d" height="%d" visible="{%s}">' % (WIN_W, WIN_H, selected),
              "	" + plate("scui_tab_selected", x, -cy, MIL_CAT_W, MIL_ROW, depth=3),
              "</rect>",
              centred(x + 4, -cy, MIL_CAT_W - 8, MIL_ROW, 15, TITLE, key=key, extra='justify="center" upper_case="true"')]
    o += ['<rect depth="1" pos="%d,%d" width="%d" height="%d" visible="{milpickrow}">' % (x0, -py, req_x, MIL_ROW),
          "	" + button("btnMilPick", 0, 0, MIL_PICK_W, MIL_ROW, ready="milpickready"),
          "	" + icon("{milpickicon}", 22, -(MIL_ROW // 2), 20, depth=4),
          "	" + centred(38, 0, MIL_PICK_W - 38 - 30, MIL_ROW, 15, BODY, text="{milpick}", extra=ELLIPSIS),
          "	" + icon("ui_game_symbol_arrow_right", MIL_PICK_W - 20, -(MIL_ROW // 2), 18, depth=4, extra='visible="{milpickready}"'),
          "	" + centred(cost_x, 0, MIL_COST_W, MIL_ROW, 15, GOLD, text="{milcost}", extra=ELLIPSIS),
          "</rect>",
          '<rect depth="1" pos="%d,%d" width="%d" height="%d" visible="{milvehrow}">' % (x0, -py, req_x, MIL_ROW),   # VS1
          "	" + button("btnMilVehSelect", 0, 0, MIL_VEH_W, MIL_ROW, ready="milvehready"),
          "	" + icon("ui_game_symbol_4x4", 22, -(MIL_ROW // 2), 20, depth=4),
          "	" + centred(38, 0, MIL_VEH_W - 44, MIL_ROW, 15, tone("milvehready"), key="scMilVehSelect",
                         extra='justify="center" upper_case="true" ' + ELLIPSIS),
          "	" + label(MIL_VEH_W + 12, -1, req_x - MIL_VEH_W - 20, 19, 15, BODY, text="{milvehpick}", extra=ELLIPSIS),
          "	" + label(MIL_VEH_W + 12, -19, req_x - MIL_VEH_W - 20, 17, 13, GOLD, text="{milcost}", extra=ELLIPSIS),
          "</rect>",
          '<rect depth="1" pos="%d,%d" width="%d" height="%d" visible="{milweaponsrow}">' % (x0, -py, req_x, MIL_ROW)]
    for n in range(1, MIL_WPN_TIERS + 1):                 # MIL3: the weapon tiers - "Tier 1" and its state under it
        x = (n - 1) * (MIL_WPN_W + MIL_GAP)
        o += ["	" + button("btnMilWeapon%d" % n, x, 0, MIL_WPN_W, MIL_ROW),
              '	<rect depth="0" pos="0,0" width="%d" height="%d" visible="{milw%dsel}">' % (req_x, MIL_ROW, n),
              "		" + plate("scui_tab_selected", x, 0, MIL_WPN_W, MIL_ROW, depth=3),
              "	</rect>",
              "	" + label(x + 4, -1, MIL_WPN_W - 8, 18, 14, TITLE, text="{milw%dlabel}" % n, extra='justify="center" upper_case="true" ' + ELLIPSIS),
              "	" + label(x + 4, -18, MIL_WPN_W - 8, 17, 13, "{milw%dcolor}" % n, text="{milw%dstate}" % n, extra='justify="center" ' + ELLIPSIS)]
    o += ["</rect>",
          '<rect depth="1" pos="%d,%d" width="%d" height="%d">' % (x0, -py, CW, MIL_ROW),
          "	" + button("btnMilRequest", req_x, 0, MIL_REQ_W, MIL_ROW, ready="milreqready"),
          "	" + icon("ui_game_symbol_airdrop", req_x + 22, -(MIL_ROW // 2), 20, depth=4),
          "	" + centred(req_x + 36, 0, MIL_REQ_W - 44, MIL_ROW, 15, tone("milreqready"), text="{milreqlabel}",
                         extra='justify="center" upper_case="true" ' + ELLIPSIS),
          "</rect>",
          label(x0, -wy, CW, 2 * LINE + 2, 14, "{milwhencolor}", text="{milwhen}", extra=ELLIPSIS),
          label(x0, -ky, CW, MILDROP_Y + MILDROP_H - 6 - ky, 13, DIM, text="{milclocks}", extra=ELLIPSIS)]
    return o


def mil_support():
    """MIL1: SUPPORT - recon, Overwatch and the mortar as locked plates and a hint line saying when each opens. MIL4: recon
    (btnMilRecon) and Overwatch (btnMilOverwatch) are buttons, grayed by {milreconready} / {milowready}; MIL5: the drone strike
    (btnMilDrone, {mildroneready}) in the mortar's place; {milhint} under them is a line for each (on, why not, or the offer). An
    entry with no button is a locked plate (none now)."""
    x0 = M + PAD
    ry = MILSUP_Y + HEAD_H + 4
    o = section(MILSUP_Y, MILSUP_H, "ui_game_symbol_hard_target", "scMilSupportHeader")
    for i, (sprite, key, btn, ready) in enumerate(MIL_SUPPORT):
        x = x0 + i * (MIL_SUP_W + 10)
        if btn:
            o += [button(btn, x, -ry, MIL_SUP_W, MIL_ROW, ready=ready),
                  icon(sprite, x + 22, -(ry + MIL_ROW // 2), 20, depth=4),
                  centred(x + 38, -ry, MIL_SUP_W - 44, MIL_ROW, 15, tone(ready), key=key, extra='upper_case="true" ' + ELLIPSIS)]
        else:
            o += [plate("scui_btn", x, -ry, MIL_SUP_W, MIL_ROW, depth=2),
                  icon(sprite, x + 22, -(ry + MIL_ROW // 2), 20, depth=4),
                  centred(x + 38, -ry, MIL_SUP_W - 44, MIL_ROW, 15, OFF, key=key, extra='upper_case="true" ' + ELLIPSIS)]
    o.append(label(x0, -(ry + MIL_ROW + 6), CW, len(MIL_SUPPORT) * LINE + 2, 13, DIM, text="{milhint}", extra=ELLIPSIS))
    return o


def mil_contracts():
    """MIL2: CONTRACTS - the heading band with {milkhead} at its right; four rows, one per board slot (each shown by
    {milk<n>visible}): the High Priority star, what it asks, the reputation it pays, its state, and btnMilContract<n> (Accept or
    Abandon) in a rect of its own shown by {milk<n>btn} (a hidden button hides its collider); {milknone} in the first row's
    place while there is no board."""
    x0, y = M + PAD, MILCON_Y
    o = section(y, MILCON_H, "ui_game_symbol_quest", "scMilContractsHeader")
    o.append(label(x0 + 200, -(y + 12), CW - 200, 20, 14, DIM, text="{milkhead}", extra='justify="right" ' + ELLIPSIS))
    top = y + HEAD_H + 4
    o.append(label(x0, -(top + 5), CW, 20, 14, DIM, text="{milknone}", extra=ELLIPSIS))
    what_x = MILK_STAR_W
    reward_x = what_x + MILK_WHAT_W + MILK_GAP
    state_x = reward_x + MILK_REWARD_W + MILK_GAP
    btn_x = CW - MILK_BTN_W
    for n in range(1, MILK_ROWS + 1):
        ry = top + (n - 1) * MILK_ROW
        k = "milk%d" % n
        o += ['<rect depth="1" pos="%d,%d" width="%d" height="%d" visible="{%svisible}">' % (x0, -ry, CW, MILK_ROW, k),
              "	" + icon("ui_game_symbol_star", 10, -(MILK_ROW // 2), 18, depth=4, extra='visible="{%shp}" color="%s"' % (k, GOLD)).replace(' color="[white]"', "", 1),
              "	" + centred(what_x, 0, MILK_WHAT_W, MILK_ROW, 14, BODY, text="{%swhat}" % k, extra=ELLIPSIS),
              "	" + centred(reward_x, 0, MILK_REWARD_W, MILK_ROW, 14, GOLD, text="{%sreward}" % k, extra='justify="center" ' + ELLIPSIS),
              "	" + centred(state_x, 0, MILK_STATE_W, MILK_ROW, 14, "{%sstatecolor}" % k, text="{%sstate}" % k, extra=ELLIPSIS),
              '	<rect depth="0" pos="0,0" width="%d" height="%d" visible="{%sbtn}">' % (CW, MILK_ROW, k),
              "		" + button("btnMilContract%d" % n, btn_x, -2, MILK_BTN_W, MILK_ROW - 4, ready="%sbtnready" % k),
              "		" + centred(btn_x + 4, -2, MILK_BTN_W - 8, MILK_ROW - 4, 14, tone("%sbtnready" % k), text="{%sbtnlabel}" % k,
                             extra='justify="center" upper_case="true" ' + ELLIPSIS),
              "	</rect>",
              "</rect>"]
    return o


def military():
    return mil_reputation() + mil_drops() + mil_support() + mil_contracts()


# MIL0: each tab's name, its wrapper's binding and its sections' (y, h), in order
TAB_CONTENT = (("Station", "tabstation", station, [(CALLS_Y, CALLS_H), (CONTACTS_Y, CONTACTS_H), (AIR_Y, AIR_H)]),
               ("People", "tabpeople", people, [(DISTRESS_Y, DISTRESS_H), (OUTPOSTS_Y, OUTPOSTS_H), (SCOUT_Y, SCOUT_H),
                                                (BARTER_Y, BARTER_H)]),
               ("Enclaves", "tabenclaves", lambda: enclaves() + requests() + siege(),
                [(ENC_Y, ENC_H), (REQ_Y, REQ_H), (SIEGE_Y, SIEGE_H)]),
               ("Allies", "taballies", allies, [(ALLY_Y, ALLY_H)]),
               ("Military", "tabmilitary", military, [(MILREP_Y, MILREP_H), (MILDROP_Y, MILDROP_H), (MILSUP_Y, MILSUP_H),
                                                      (MILCON_Y, MILCON_H)]))


def content():
    """MIL0: each tab's sections in its own depth-0 wrapper; Enclaves' and Allies' inside a second one (Enclaves on)."""
    w = {name: wrap(binding, make(), name="tab" + name) for (name, binding, make, _s) in TAB_CONTENT}
    return (w["Station"] + w["People"]
            + wrap("enclavestabvisible", w["Enclaves"] + w["Allies"], name="enclaveTabs")
            + w["Military"])


def footer():
    """MIL0: the reply to the last press, under every tab, over a rule."""
    return [plate("scui_divider", M + PAD, -(MSG_Y - 6), CW, 3, depth=1),
            label(M + 4, -MSG_Y, PW - 8, MSG_H, 15, GOLD, text="{message}", extra=ELLIPSIS)]


def vs_cards(first, cols, rows):
    """VS1: a layout's card boxes (slot, x, y, w, h) inside the content's width, the cards' band."""
    w = (CW - (cols - 1) * VS_GAP) // cols
    h = (VS_CARDS_H - (rows - 1) * VS_GAP) // rows
    o = []
    for r in range(rows):
        for c in range(cols):
            o.append((first + r * cols + c, M + PAD + c * (w + VS_GAP), VS_CARDS_Y + r * (h + VS_GAP), w, h))
    return o


def vs_card(slot, x, y, w, h):
    """VS1: one card - its button (drag turns the preview, the wheel pages), the pick's plate, the preview over a stage-dark
    backing, the symbol while there is no preview, the lock's veil, the name and the state."""
    k = "milvs%d" % slot
    tx, ty, tw, th = x + VS_INSET, y + VS_INSET, w - 2 * VS_INSET, h - VS_INSET - VS_NAME_H
    big = h >= 260
    ph = 96 if big else 56
    o = ['<rect depth="0" pos="0,0" width="%d" height="%d" visible="{%svisible}">' % (WIN_W, WIN_H, k),
         "	" + button("btnMilVeh%d" % slot, x, -y, w, h, sprite="scui_row", hover="scui_row_hover", extra='on_drag="true" on_scroll="true"'),
         '	<rect depth="0" pos="0,0" width="%d" height="%d" visible="{%ssel}">' % (WIN_W, WIN_H, k),
         "		" + plate("scui_tab_selected", x, -y, w, h, depth=3),
         "	</rect>",
         '	<sprite depth="4" sprite="menu_empty" type="sliced" color="12,11,10,255" pos="%d,%d" width="%d" height="%d"/>' % (tx, -ty, tw, th),
         '	<texture depth="5" name="milVehTex%d" pos="%d,%d" width="%d" height="%d" material="Materials/Transparent Colored" globalopacitymod="0" visible="{%stex}"/>'
         % (slot, tx, -ty, tw, th, k),
         "	" + icon("ui_game_symbol_4x4", tx + tw // 2, -(ty + th // 2), ph, depth=6, extra='visible="{%splaceholder}"' % k).replace('color="[white]"', 'color="%s"' % OFF, 1),
         '	<sprite depth="7" sprite="menu_empty" type="sliced" color="0,0,0,150" pos="%d,%d" width="%d" height="%d" visible="{%slocked}"/>' % (tx, -ty, tw, th, k),
         "	" + icon("ui_game_symbol_lock", tx + tw - 22, -(ty + 22), 24, depth=8, extra='visible="{%slocked}"' % k),
         "	" + centred(x + 12, -(y + h - VS_NAME_H), w - 24 - 150, VS_NAME_H, 16 if big else 15, BODY, text="{%sname}" % k, extra=ELLIPSIS),
         "	" + centred(x + w - 12 - 146, -(y + h - VS_NAME_H), 146, VS_NAME_H, 13, "{%sstatecolor}" % k, text="{%sstate}" % k,
                       extra='justify="right" ' + ELLIPSIS),
         "</rect>"]
    return o


def mil_vehicles():
    """VS1: the Select Vehicle window over the radio - see the module's VS1 paragraph."""
    x0 = M + PAD
    top = '<rect depth="%d" name="milVehSelect" pos="0,0" width="%d" height="%d" visible="{milvsopen}">' % (VS_DEPTH, WIN_W, WIN_H)
    o = ['<sprite depth="0" sprite="menu_empty" type="sliced" color="0,0,0,170" pos="0,0" width="%d" height="%d"/>' % (WIN_W, WIN_H),
         '<rect depth="1" name="milVehWheel" pos="0,0" width="%d" height="%d" on_scroll="true" on_press="true" gamepad_selectable="false"/>' % (WIN_W, WIN_H)]
    p = [plate("scui_window", M, -VS_Y, PW, VS_H),
         icon("ui_game_symbol_4x4", x0 + 11, -(VS_Y + 19), 22),
         label(x0 + 30, -(VS_Y + 9), CW - 30 - VS_CLOSE_W - 8, 24, 18, TITLE, key="scMilVehSelect", extra='upper_case="true"'),
         button("btnMilVehClose", x0 + CW - VS_CLOSE_W, -(VS_Y + 3), VS_CLOSE_W, HEAD_H - 10, extra='on_scroll="true"'),
         icon("ui_game_symbol_x", x0 + CW - VS_CLOSE_W // 2, -(VS_Y + 3 + (HEAD_H - 10) // 2), 18, depth=4),
         plate("scui_divider", x0, -(VS_Y + HEAD_H - 4), CW, 3, depth=1),
         centred(x0, -VS_HEAD_Y, 220, VS_HEAD_H, 20, TITLE, text="{milvstier}", extra='upper_case="true" ' + ELLIPSIS),
         centred(x0 + 230, -VS_HEAD_Y, 170, VS_HEAD_H, 16, GOLD, text="{milvscost}", extra=ELLIPSIS),
         centred(x0 + CW - 270, -VS_HEAD_Y, 270, VS_HEAD_H, 16, "{milvslockcolor}", text="{milvslock}", extra='justify="right" ' + ELLIPSIS),
         plate("scui_divider", x0, -(VS_HEAD_Y + VS_HEAD_H + 2), CW, 3, depth=1)]
    for n, (first, cols, rows) in enumerate(VS_LAYOUTS, 1):
        cards = []
        for (slot, x, y, w, h) in vs_cards(first, cols, rows):
            cards += vs_card(slot, x, y, w, h)
        p += ['<rect depth="0" pos="0,0" width="%d" height="%d" visible="{milvslayout%d}">' % (WIN_W, WIN_H, n)] + ["	" + c for c in cards] + ["</rect>"]
    ay = -(VS_PAGER_Y + VS_PAGER_H // 2)
    p += [button("btnMilVehPrev", x0, -VS_PAGER_Y, VS_ARROW_W, VS_PAGER_H, ready="milvsprevready", extra='on_scroll="true"'),
          icon("ui_game_symbol_arrow_left", x0 + VS_ARROW_W // 2, ay, 18, depth=4, extra='visible="{milvsprevready}"'),
          centred(x0 + VS_ARROW_W + 8, -VS_PAGER_Y, CW - 2 * VS_ARROW_W - 16, VS_PAGER_H, 16, TITLE, text="{milvspage}",
                  extra='justify="center" ' + ELLIPSIS),
          button("btnMilVehNext", x0 + CW - VS_ARROW_W, -VS_PAGER_Y, VS_ARROW_W, VS_PAGER_H, ready="milvsnextready", extra='on_scroll="true"'),
          icon("ui_game_symbol_arrow_right", x0 + CW - VS_ARROW_W // 2, ay, 18, depth=4, extra='visible="{milvsnextready}"'),
          label(x0, -VS_ROT_Y, CW, 18, 14, DIM, text="{milvsrotate}", extra='justify="center" ' + ELLIPSIS),
          label(x0, -VS_HINT_Y, CW, 18, 13, DIM, key="scMilVehHint", extra='justify="center" ' + ELLIPSIS)]
    o.append('<rect depth="2" pos="0,0" width="%d" height="%d">' % (WIN_W, WIN_H))
    o += ["	" + line for line in p]
    o.append("</rect>")
    return [top] + ["	" + line for line in o] + ["</rect>"]


HEADER_H = ALERT_Y - 10               # the vanilla look's header bar: the title, the status line and Close on it


def window():
    """The window's append as it always was (AshfallUI's look), one line per element at the block's indent."""
    o = ['\t<append xpath="/windows">',
         '\t\t<window name="windowScRadio" anchor="Center" pos="%d,%d" width="%d" height="%d" depth="20" '
         'controller="%s" cursor_area="true">' % (-WIN_W // 2, WIN_H // 2, WIN_W, WIN_H, CONTROLLER)]
    inner = [plate("scui_window", 0, 0, WIN_W, WIN_H)]
    inner += header()
    inner += alerts()                   # MIL0: on every tab
    inner += tabs()
    inner += content()
    inner += footer()                   # MIL0: on every tab
    inner += mil_vehicles()             # VS1: the Select Vehicle window, over everything while it shows
    o += ["\t\t\t" + line for line in inner]
    o += ["\t\t</window>", "\t</append>"]
    return "\n".join(o).split("\n")


def looks():
    ash = window()
    main = "\t\t\t" + plate("scui_window", 0, 0, WIN_W, WIN_H)
    van = vanilla_look.vanilla(ash, overrides={main: vanilla_look.window_plate("\t\t\t", WIN_W, WIN_H)
                                               + vanilla_look.header_bar("\t\t\t", WIN_W, HEADER_H)})
    return ash, van


def build():
    ash, van = looks()
    o = ['\t<!-- The radio window, GENERATED by Tools/generate_radio_ui.py - edit that, not this. Two looks (round 32b):',
         '\t     AshfallUI\'s scui_* plates when it is loaded, vanilla\'s otherwise (Tools/vanilla_look.py). -->']
    o += vanilla_look.conditional(ash, van)
    return "\n".join(o) + "\n"


def english():
    """Localization.csv's English text by key (for the width checks below)."""
    with io.open(LOCALIZATION, "r", encoding="utf-8-sig", newline="") as f:
        rows = csv.reader(f)
        head = next(rows)
        col = head.index("english")
        return {r[0]: r[col] for r in rows if len(r) > col}


def names(lines):
    return re.findall(r'\sname="([^"]+)"', "\n".join(lines))


def check():
    """Every section fits its band and none overlaps the next; every control the controller hooks is in each look once."""
    # the bands
    assert 3 + HEADER_H <= ALERT_Y - 4, "the vanilla header bar runs into the alert strip"
    assert ALERT_Y + ALERT_H <= TABS_Y and TABS_Y + TABS_H <= CONTENT_Y, "the strip, the tab row and the content overlap"
    assert CONTENT_END <= MSG_Y - 8 and MSG_Y + MSG_H <= WIN_H - 8, "the footer runs into the content or past the window"
    assert MSG_H >= 2 * 19, "the footer loses its second line"
    assert WIN_W <= COMMUNITY_W and WIN_H <= 940, "the window is larger than the community window's room"
    # the strip: two slots inside its plate, a slot's words, two buttons and the gaps inside its width
    for y in SLOT_Y:
        assert ALERT_Y < y and y + SLOT_H <= ALERT_Y + ALERT_H, "a slot at %d runs past the strip" % y
    assert SLOT_Y[0] + SLOT_H <= SLOT_Y[1], "the slots overlap"
    tx, narrow, wide, ax, bx = slot_geometry()
    assert narrow + 12 + 2 * ALERT_BW + ALERT_GAP + 2 * SLOT_PAD == SLOT_W <= PW - 2 * PAD + 2 * SLOT_PAD, "a slot's parts do not add up"
    assert narrow - MORE_W - 4 >= 240, "slot 2's words leave too little room beside its buttons and +N more"
    assert SLOT_H - 10 >= 2 * LINE, "a slot loses its second line"
    # the tabs: five and four gaps are the plate's width; every name fits its tab (about 10 units a letter at 15 points)
    assert 5 * TAB_W + 4 * TAB_GAP == PW, "five tabs and four gaps are not the plate's width"
    assert TAB_TOP >= TABS_Y and TAB_TOP + TAB_H <= TABS_Y + TABS_H, "a tab runs past its row"
    loc = english()
    for _n, key, _b, _a, _s, _slot in TABS:
        assert key in loc, "no Localization row %s" % key
        assert len(loc[key]) * 10 <= TAB_W - 8, "the tab name %r does not fit" % loc[key]
    for key in ("scRadioSiegeGo", "scRadioAlertGoDone", "scRadioSiegeCant", "scRadioDemandPay", "scRadioDemandRefuse"):
        assert key in loc, "no Localization row %s" % key
        assert len(loc[key]) * 10 <= ALERT_BW - 8, "the alert button label %r does not fit" % loc[key]
    for key in ("scRadioOnAirHeader", "scRadioAlertsNone", "scRadioAlertsMore", "scRadioSiegeAnswerAbove"):
        assert key in loc, "no Localization row %s" % key
    # each tab's sections lie inside the content band, in order, none overlapping the next
    for name, _b, _m, stack in TAB_CONTENT:
        for y, h in stack:
            assert CONTENT_Y <= y and y + h <= CONTENT_END, "a %s section at %d runs out of the content band" % (name, y)
        for (y0, h0), (y1, _) in zip(stack, stack[1:]):
            assert y0 + h0 <= y1, "a %s section at %d runs into the next at %d" % (name, y0, y1)
    # inside the sections
    assert CALLS_H - 14 - 56 - 6 >= 3 * LINE, "a call's description loses its third line"
    # MIL1: the Military tab - the reputation's header parts and its two lines; the drops' rows and lines; the support plates
    assert MILLEVEL_W + 8 + MILREP_W + 12 + MILBAR_W + 30 + 140 <= CW, "the reputation's header band leaves too little room for its title"
    assert MILREP_H - HEAD_H - 8 >= 2 * LINE, "the reputation loses its second line"
    cy = MILDROP_Y + HEAD_H + 4
    ky = cy + MIL_ROW + MIL_GAP + MIL_ROW + 6 + 2 * LINE + 4
    assert MILDROP_Y + MILDROP_H - 6 - ky >= 3 * LINE, "the drops' clocks lose their third line"
    assert 4 * MIL_CAT_W + 3 * MIL_GAP <= CW, "the four categories run past the plate"
    assert MIL_PICK_W + 12 + MIL_COST_W + 8 + MIL_REQ_W <= CW, "the pick row's parts run past the plate"
    # MIL3: the weapon tiers fill the pick and cost's room, short of Request; "Tier 9" (14 points, upper case: about 10 units a
    # letter) and the longest state (13 points: about 9) fit a button; two lines fit its height
    assert MIL_WPN_TIERS * MIL_WPN_W + (MIL_WPN_TIERS - 1) * MIL_GAP <= MIL_PICK_W + 12 + MIL_COST_W, "the weapon tiers run into Request"
    assert 18 + 17 <= MIL_ROW, "a weapon tier's two lines run past its button"
    for key in ("scMilTier", "scMilTierLevel", "scMilCost", "scMilCostFree", "scMilInHours", "scMilPickVehicle",
                "scMilPickVehicleLocked", "scMilPickVehicleNone", "scMilWhenWeapons", "scMilWhenVehicle"):
        assert key in loc, "no Localization row %s" % key
    assert len(loc["scMilTier"].replace("{0}", "9")) * 10 <= MIL_WPN_W - 8, "the weapon tier %r does not fit" % loc["scMilTier"]
    for key in ("scMilTierLevel", "scMilCost", "scMilInHours"):
        assert len(loc[key].replace("{0}", "9999")) * 9 <= MIL_WPN_W - 8, "the weapon tier state %r does not fit" % loc[key]
    assert 3 * MIL_SUP_W + 2 * 10 <= CW, "the support plates run past the plate"
    # VS1: Select Vehicle fits its button (15 points, upper case: about 10 units a letter) and leaves the pick and its cost
    # 200 or more beside it, short of Request; the pick's two lines fit the row
    for key in ("scMilVehSelect", "scMilPickVehicleEmpty", "scMilVehicleNoPick", "scMilVehicleRotated", "scMilVehOpensAt",
                "scMilVehOpen", "scMilVehNotInstalled", "scMilVehSelected", "scMilVehPage", "scMilVehRotate", "scMilVehHint"):
        assert key in loc, "no Localization row %s" % key
    assert len(loc["scMilVehSelect"]) * 10 <= MIL_VEH_W - 44, "Select Vehicle %r does not fit its button" % loc["scMilVehSelect"]
    assert (CW - MIL_REQ_W) - MIL_VEH_W - 20 >= 200, "the vehicle pick leaves too little room beside Select Vehicle"
    assert 19 + 17 <= MIL_ROW, "the vehicle pick's two lines run past the row"
    # VS1: the Select Vehicle window - its panel in the strip's and the content's room, its bands in order inside it; every
    # layout's cards inside the cards' band and the content's width, none overlapping; a card's name and state fit beside
    # each other (the longest state, 13 points: about 8 units a letter), its preview keeps some height
    assert ALERT_Y <= VS_Y and VS_Y + VS_H <= CONTENT_END, "the Select Vehicle window runs past the strip and the content band"
    assert VS_Y + HEAD_H <= VS_HEAD_Y and VS_HEAD_Y + VS_HEAD_H + 2 + 3 <= VS_CARDS_Y, "the tier's header row runs into the heading or the cards"
    assert VS_CARDS_Y + VS_CARDS_H <= VS_PAGER_Y and VS_PAGER_Y + VS_PAGER_H <= VS_ROT_Y, "the cards run into the pager"
    assert VS_ROT_Y + 18 <= VS_HINT_Y and VS_HINT_Y + 18 <= VS_Y + VS_H - 6, "the rotation line or the hint runs past the panel"
    slots = []
    for first, cols, rows in VS_LAYOUTS:
        cards = vs_cards(first, cols, rows)
        assert len(cards) == cols * rows and [c[0] for c in cards] == list(range(first, first + cols * rows)), "a layout's slots are off"
        for (slot, x, y, w, h) in cards:
            assert M + PAD <= x and x + w <= M + PAD + CW, "card %d runs past the content's width" % slot
            assert VS_CARDS_Y <= y and y + h <= VS_CARDS_Y + VS_CARDS_H, "card %d runs past the cards' band" % slot
            assert h - VS_INSET - VS_NAME_H >= 120, "card %d's preview is too low" % slot
            assert w - 24 - 150 >= 150, "card %d's name has too little room" % slot
        for a in cards:
            for b in cards:
                if a[0] < b[0]:
                    assert a[1] + a[3] <= b[1] or b[1] + b[3] <= a[1] or a[2] + a[4] <= b[2] or b[2] + b[4] <= a[2], "cards %d and %d overlap" % (a[0], b[0])
        slots += [c[0] for c in cards]
    assert slots == list(range(1, VS_SLOTS + 1)), "the layouts do not use slots 1-%d once each" % VS_SLOTS
    assert max(cols * rows for _f, cols, rows in VS_LAYOUTS) == 6, "the grid is not MilitaryVehicleLineup's top (6)"
    for key in ("scMilVehSelected", "scMilVehNotInstalled", "scMilTierLevel"):
        assert len(loc[key].replace("{0}", "9")) * 8 <= 146, "the card state %r does not fit" % loc[key]
    assert len(loc["scMilVehOpensAt"].replace("{0}", "Level 4 - Honored")) * 10 <= 270, "the lock line %r does not fit" % loc["scMilVehOpensAt"]
    assert HEAD_H + 4 + MIL_ROW + 6 + len(MIL_SUPPORT) * LINE + 2 <= MILSUP_H, "the support's hint runs past its plate"
    for _b, _s, key in MIL_CATS:
        assert key in loc, "no Localization row %s" % key
        assert len(loc[key]) * 10 <= MIL_CAT_W - 8, "the category %r does not fit" % loc[key]
    for _i, key, _b, _r in MIL_SUPPORT:
        assert key in loc, "no Localization row %s" % key
        assert len(loc[key]) * 10 <= MIL_SUP_W - 44, "the support label %r does not fit" % loc[key]
    for key in ("scMilRepHeader", "scMilDropsHeader", "scMilSupportHeader"):
        assert key in loc, "no Localization row %s" % key
    # MIL4: the Support lines ({milhint}: one per button, 13 points - about 7 units a letter) - each of the offers and the lines
    # under way fits one line of the content's width with its numbers filled in
    for key, args in (("scMilReconOffer", ("75 Influence", "150", "10")), ("scMilReconActive", ("Somebody Long", "10:00")),
                      ("scMilOwOffer", ("150 Influence", "24")), ("scMilOwOnWay", ("Somebody Long",)),
                      ("scMilOwWith", ("Bartholomew", "Somebody Long", "24")), ("scMilOwDownLine", ("Bartholomew", "3:00")),
                      ("scMilOwLeaving", ("Bartholomew",)),
                      ("scMilDroneOffer", ("800 Influence", "1000")), ("scMilDroneActive", ("Somebody Long", "14")),      # MIL5
                      ("scMilSupportWhy", (loc["scMilSupportDrone"], loc["scActionDenied"])),
                      ("scMilSupportWhy", (loc["scMilSupportDrone"], loc["scMilNeedLevel"].replace("{0}", "Level 4 - Honored").replace("{1}", "500")))):
        assert key in loc, "no Localization row %s" % key
        text = loc[key]
        for i, a in enumerate(args):
            text = text.replace("{%d}" % i, a)
        assert len(text) * 7 <= CW, "the Support line %r does not fit" % text
    # MIL2: the level line fits (16 points, upper case: about 11 units a character); the contracts' rows and parts
    for key in ("scMilLevel1", "scMilLevel2", "scMilLevel3", "scMilLevel4"):
        assert key in loc, "no Localization row %s" % key
        assert len(loc["scMilLevelLine"].replace("{0}", "9").replace("{1}", loc[key])) * 11 <= MILLEVEL_W, "the level line for %r does not fit" % loc[key]
    assert HEAD_H + 4 + MILK_ROWS * MILK_ROW <= MILCON_H, "the contracts' rows run past their plate"
    assert MILK_STAR_W + MILK_WHAT_W + MILK_GAP + MILK_REWARD_W + MILK_GAP + MILK_STATE_W + 8 + MILK_BTN_W <= CW, "a contract row's parts run past the plate"
    for key in ("scMilContractAccept", "scMilContractAbandon"):
        assert key in loc, "no Localization row %s" % key
        assert len(loc[key]) * 10 <= MILK_BTN_W - 8, "the contract button label %r does not fit" % loc[key]
    for key in ("scMilContractsHeader", "scMilContractsHead", "scMilContractsNone", "scMilContractsOff"):
        assert key in loc, "no Localization row %s" % key
    assert CONTACTS_H - HEAD_H - 6 >= 6 * LINE, "the contacts lose their sixth line"
    assert AIR_H - HEAD_H - 6 >= 16 * LINE, "on the air loses lines (8 lines of two each)"
    assert HEAD_H + 2 + RUN_ROW + 4 + 4 * LINE + 4 <= DISTRESS_H, "the Supply runs row and four distress lines run past the plate"
    assert RUN_PICK_W + 10 + 160 + 10 + RUN_CALL_W <= CW, "the Supply runs row leaves too little room for where they are"
    assert HEAD_H + 9 * LINE <= OUTPOSTS_H, "the outposts' header line and eight lines run past their plate"
    for y, h, rows in [(ENC_Y, ENC_H, ENC_ROWS), (REQ_Y, REQ_H, REQ_ROWS)]:
        assert HEAD_H + 2 + COL_H + (rows + 1) * ROW_H <= h, "the rows of the section at %d (and its +N line) run past their plate" % y
    for cols in (ENC_COLS, REQ_COLS):
        for (_f, _k, cx, cw) in cols: assert cx + cw <= CW, "a column (%s) runs past the plate" % _f
        for (a, b) in zip(cols, cols[1:]): assert a[2] + a[3] <= b[2], "columns %s and %s overlap" % (a[0], b[0])
    assert SIEGE_H - HEAD_H - 2 - 3 * LINE >= 16, "the siege hint runs past its plate"
    assert HEAD_H + 2 + 3 * ALLY_ROW + 2 * 6 + 4 + 20 <= ALLY_H, "the Allies panel's rows run past its plate"
    assert ALLY_PICK_W + 12 < CW and ALLY_GIVE_W + ALLY_GET_W + 2 * ALLY_GAP + 120 <= CW, "the Allies panel's buttons run past the column"
    assert 2 * ALLY_CALL_W + ALLY_GAP <= CW, "the Allies panel's command buttons run past the column"
    # the controls: every hooked id exactly once in each look, no other button, no retired id, every name unique; no id in two tabs
    for look, lines in zip(("AshfallUI", "vanilla"), looks()):
        found = names(lines)
        for n in HOOKED:
            assert found.count(n) == 1, "%s look: %s appears %d times" % (look, n, found.count(n))
        for n in RETIRED:
            assert n not in found, "%s look: the retired %s is back" % (look, n)
        buttons = re.findall(r'<button [^>]*\sname="([^"]+)"', "\n".join(lines))
        assert set(buttons) <= set(HOOKED), "%s look: buttons nobody hooks: %s" % (look, sorted(set(buttons) - set(HOOKED)))
        dup = sorted(set(n for n in found if found.count(n) > 1))
        assert not dup, "%s look: names used twice: %s" % (look, dup)
    for look, lines in zip(("AshfallUI", "vanilla"), looks()):         # VS1: the controller's views by name
        found = names(lines)
        for n in ["milVehSelect", "milVehWheel"] + ["milVehTex%d" % k for k in range(1, VS_SLOTS + 1)]:
            assert found.count(n) == 1, "%s look: %s appears %d times" % (look, n, found.count(n))
    per_tab = [set(names(make())) for (_n, _b, make, _s) in TAB_CONTENT]
    for i in range(len(per_tab)):
        for j in range(i + 1, len(per_tab)):
            assert not (per_tab[i] & per_tab[j]), "ids in two tabs: %s" % sorted(per_tab[i] & per_tab[j])


def main():
    check()
    with io.open(TARGET, "r", encoding="utf-8", newline="") as f:
        text = f.read()
    if "\r\n" in text:
        raise SystemExit("REFUSING: %s has CRLF lines; this generator writes LF like the rest of the file." % TARGET)
    block = BEGIN + "\n" + build() + END + "\n"
    if BEGIN in text and END in text:
        rest = text.split(END)[1]
        if rest.startswith("\n"): rest = rest[1:]     # the END line's own newline (the block brings it): what follows is kept as it is
        text = text.split(BEGIN)[0] + block + rest
    else:
        found = LEGACY.findall(text)
        if len(found) != 1:
            raise SystemExit("REFUSING: no GENERATED markers and %d hand-authored radio window(s) in %s."
                             % (len(found), TARGET))
        text = LEGACY.sub(lambda _m: block, text)
    with io.open(TARGET, "w", encoding="utf-8", newline="") as f:
        f.write(text)
    print("generate_radio_ui: wrote windowScRadio %dx%d - five tabs (Station, Our people, Enclaves: %d enclave rows and %d "
          "request rows, Allies, Military: reputation, drops, support, contracts), the alert strip (two slots), the footer, "
          "the Select Vehicle window (%d card slots)" % (WIN_W, WIN_H, ENC_ROWS, REQ_ROWS, VS_SLOTS))


if __name__ == "__main__":
    main()
