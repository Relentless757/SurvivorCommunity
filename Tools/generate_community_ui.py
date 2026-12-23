#!/usr/bin/env python3
"""
Generates the community window, windowScCommunity, into Config/XUi_InGame/windows.xml between its
GENERATED markers. Run from anywhere:  python Tools/generate_community_ui.py

Written by the AshfallUI session (2026-09-25) on the user's premium reference; XUiC_ScCommunity /
XUiC_ScMemberRow answer every binding and control here (the SurvivorCommunity session's work):

    [cabin] COMMUNITY                                  [OPEN STORAGE] [x]
            <community name>
    +- FOOD -+- WATER -+- MEDICAL -+- MATERIALS -+- AMMO -+- FUEL -+- LUXURIES -+
    +[MEMBERS][OUTPOSTS][FACILITIES][ENCLAVES]+ NAME -+ +- COMMUNITY MORALE -+
    | [search][filter]| | role . status          | |  68 / 100  STEADY  |
    | [pic] NAME  stat| | [portrait] health bar  | |  [=========      ] |
    |  ... 5 rows     | |            morale bar  | |  What is affecting |
    | [safe area]     | | SKILLS  5 rows         | |  HELPING  4 rows   |
    | Showing 5 of 8  | |                        | |                    |
    +-----------------+ | TRAITS  3 rows         | |  HURTING  4 rows   |
                        | ORDERS  3 buttons      | |  [beds callout]    |
                        | run picker / message   | +--------------------+
                        +------------------------+
    ESC Back | hint                                  SURVIVE . REBUILD . BELONG

RULES THAT MATTER:
- Buttons are <button> views, not simplebuttons: XUiC_ScCommunity hooks each control's own OnPress,
  which a simplebutton's clickable child never raises. Each is a scui_btn plate with a hover plate
  and a label over it.
- The search box must be the vanilla <textfield> template (the controller needs its text child).
- Portrait textures carry no texture= / textures= / autounload attribute: XUiV_Texture would null or
  destroy the picture the controller hands it.
- Page size is the number of XUiC_ScMemberRow rows (ROWS).
- Every plate is a scui_* sprite (Tools/import_ui_assets.py), handed [white]; AshfallUI ships
  premium art under the same names. Icons are vanilla menu symbols.
- Stamina is not drawn: NPCs have none ({selstaminavisible} is always False).
- The left panel has three tabs (btnTabMembers / btnTabOutposts / btnTabFacilities, {tabmembers} / {taboutposts} /
  {tabfacilities}): the Outposts tab swaps the member list for the outpost rows (XUiC_ScOutpostRow) and the survivor
  detail for the outpost detail and the network summary; the Facilities tab (round m1f, 2026-11-17; it replaced round
  wl's Activities tab) for the facility rows (btnFac1..8, plain buttons, paged by btnFacPrev / btnFacNext) and the
  selected facility's detail (four facts, a details text) with up to three action buttons (btnFacDo1..3; ScFacilityTab,
  XUiC_ScCommunityFacilities.cs); the morale panel stays. Wrappers that switch tabs are depth 0, so every depth inside
  them is what it was before the tabs existed (XUi depth is cumulative).
- C1 (round 22, 3.4): btnWorkMenu on the ORDERS heading opens the work-and-roles row in the run picker's place (the two never
  show together; {msgvisible} hides the message under either): btnRoleCook / Smith / Chemist / Crafter toggle 0-XNPCCore's
  crafting roles ({role0color}..{role3color} lit when on) and btnWork calls a resident to work or ends her shift
  ({worklabel}, {workcolor}). The 3.2 build answers the bindings and never shows the button.
- Round 32b (U32): two looks in one <conditional> - the window above when AshfallUI is loaded (it ships premium art under
  the scui_* names), vanilla's look otherwise (Tools/vanilla_look.py: vanilla's message box for the window, a header bar
  under the title, [darkGrey] panels with black rims, vanilla's buttons and rows, white text). The two morale bars
  (community and member) take their fill from the band of the word beside them: {moralefillsprite} / {selmoodfillsprite}
  pick scui_fill_good / _skill / _health for AshfallUI's art, {moralewordcolor} / {selmoodcolor} tint vanilla's flat fill
  (green from 50, amber from LowMoraleThreshold, red below it - XUiC_ScCommunity.BandColor).
- Round MP7 (part U, 2026-11-27): the community modes (XUiC_ScCommunityPlayers.cs answers these). A PLAYERS button in the header
  ({playersbtnvisible}, btnPlayers) swaps the morale panel's content ({showmorale}) for the players list ({showplayers}: PL_ROWS
  rows of name, role and an online dot, and Leave community, btnLeaveCommunity, {leavecommunityvisible}). A player with only their
  own relations sees the no-community page ({nocommunity}: how to start or join one, what they can do now, the enclaves they know,
  their favors and requests) in place of the three panels ({hascommunity}), and no Open storage ({storagevisible}). Ask to leave
  and Disband take their label colour from {leavetextcolor} / {opdisbandcolor} (grayed when the owner's orders are not the
  player's). Shared mode with one community answers every one of these as before, so the window looks the same there.
  Round MP7 (review U): the players list (PL_ROWS) and the no-community page's three lists page - Showing X of Y on the left
  ({plshowingtext}, {ncencshowing}, {ncfavshowing}, {ncreqshowing}) and a Prev / Next pager on the right (pager(): btnPlPrev /
  btnPlNext, btnNcEnc*, btnNcFav*, btnNcReq*, shown by their {...pagevisible}); the player's own role line has three lines.
- Round db1 (2026-11-28): Disband community (btnDisbandCommunity, {disbandcommunityvisible}, {disbandcommunitylabel}) for the owner
  of a founded community, in Leave community's place (an owner never has Leave); the first press's hint is {playersmessage}. The
  PLAYERS button and the players view also show for the owner in single player and in Shared with one community (XUiC_ScCommunity's
  View.PanelOn), where the list is otherwise off.
- Round en1 (2026-11-28): a fourth tab, ENCLAVES (btnTabEnclaves, {tabenclaves}, {enclavecount}); four to a row the tabs are 94
  wide, so each name sits over its count. The tab's left panel lists every enclave the player's record knows (ENC_ROWS rows of
  enc_row: btnEnc1..6, paged by btnEncPrev / btnEncNext; the name over the standing level, a bar toward the next level with its
  points - none for a hostile group, a line in its place - and the kind, size and distance with a request or favor badge); the
  detail panel shows the selected one (four facts, the standing bar, what the level means) with btnEncMark. A row clicked marks
  the enclave on the map (XUiC_ScCommunityEnclaves.cs, ScEnclaveList.cs). The no-community page's enclave list is the same rows
  (ncenc, btnNcEnc1..6; a marked row is lit), six to a page where it had eight plainer ones. Round en1 (review): the tab is hidden
  with Enclaves off ({enclavestabvisible}), and a row's kind, size and distance line is wider (ENC_BADGE_W for the badge).
- Round IN4 (2026-11-30, Influence): the header carries the player's own Influence left of the PLAYERS button (btnInfluence, {infvisible}:
  SC's Influence icon scui_influence, the balance {infbalance} over its word {infword}, a tooltip {inftip}). Pressing it swaps the morale
  panel's content for the Influence view ({showinfluence}, influence_view(): the balance and what it is, the last INF_ROWS changes with their
  reasons, the prices, how to earn one line each, and what tomorrow's stipend pays at today's morale) - the players view's swap; on the
  no-community page the same view takes the right panel's place ({ncfavview}), where the balance is held until a community starts or is
  joined. The title and the community name are clamped to NAME_W (a long name ends in "...", a long title shrinks), so they never run
  into the buttons on their right.
- Round gd1 (2026-11-30, the Community Guide): a GUIDE button right of the community name (btnGuide, {guidebtnlabel}) opens the guide as a
  full page over the window's body ({showguide}: the resources strip, the three panels and the no-community page hide - {resvisible},
  {hascommunity}, {nocommunity}): a topic list on the left (GUIDE_ROWS rows btnGuideTopic1.., a pager), the topic's title and its text on
  the right in a scroll view (vanilla's pattern: a rect on_scroll with a defaultscrollbar - its scrollbarthumb - and the scrollview,
  guideScroll, at a depth over the window's panel). Every word is Localization's (scGuide_<key>_title / _body, the order in scGuide_order:
  Tools/guide_import.py writes them). The header's layout: the title and the community name clamp to NAME_W (a long name ends in "..."), so
  GUIDE sits at a fixed x after them, then the Influence group, PLAYERS, OPEN STORAGE and X - none of them can overlap (main()'s asserts).
- Round HM1 (2026-12-02, the user's ask: the two HUD panels movable like the talk card): MOVE HUD PANELS in the footer (btnMoveHud,
  MOVE_X / MOVE_W, shown by {hudmovevisible}: hidden with MothUI's layout, whose Edit HUD moves the panels) closes this window and opens
  the Move HUD panels mode (XUiC_ScHudMove). The hint's box is HINT_W wide (it was 700; its line needs about 340), so the button sits
  between the hint and the motto, both where they were (main()'s asserts).
- Round UW1 (2026-12-08, the user's ask): the wheel turns the pages of the member list, the ENCLAVES tab's list, the no-community
  page's enclave list and the guide's topic list (XUiC_ScCommunityWheel.cs). NGUI sends the wheel to the hovered collider only and
  XUi passes it on only with on_scroll, so each list's rows and pager buttons (and the Members tab's safe area buttons between
  them) carry on_scroll="true" (WHEEL), and a catcher rect (wheel_catcher: on_scroll only) lies one depth under the rows over the
  list's area for the gaps. The guide's text keeps its own scroll view (guideText). main()'s asserts keep each catcher off the
  controls above its list.
- Round UW1, fix round 1 (the review's NIT 3): the other paged lists too - the Outposts tab (its rows and pager carry on_scroll,
  catcher opWheel), the PLAYERS list (plWheel), and the no-community page's favors (ncFavWheel) and enclave requests (ncReqWheel):
  their pagers carry on_scroll, and their rows draw no collider, so each catcher takes the wheel over them. The catchers stop at
  their pager's bottom (main()'s asserts: off Leave community, the requests' title and the favors' note).
- Round FB1 (2026-12-08): the guide's sub-tabs. Each of the GUIDE_ROWS rows is drawn as a topic ({guidetopic<k>top}: btnGuideTopic<k>,
  its title centered, or with sub-tabs ({guidetopic<k>tabbed}) a shorter title and vanilla's arrow GUIDE_ARROW_SPRITE at the right
  end, rotation {guidetopic<k>arrowrot}: 0 right, -90 down) or as a sub-tab of the open topic ({guidetopic<k>sub}: btnGuideSub<k>,
  indented GUIDE_SUB_IN, a smaller title). The row shown is lit (scui_row_selected, {guidetopic<k>selected}); a topic one of whose
  sub-tabs shows is marked with the hover plate ({guidetopic<k>marked}). Both buttons of a row carry on_scroll; one shows at a time,
  so a row is one stop for the gamepad, and the arrow is a sprite (no stop). XUiC_ScCommunityGuide.cs keeps the rows and pages.
- Round RD1 (2026-12-09, lending a vehicle to supply runs): a sixth network row, Lent cars ({netlent}), its plate's tooltip
  ({netlenttip}) one line per lent car: loaded or not and roughly where (ScVehicleLend). The six rows are 24 tall (were 28) so
  they still end above the outpost orders' heading (main()'s assert).
"""

import io
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import vanilla_look  # noqa: E402
MOD = os.path.dirname(HERE)
TARGET = os.path.join(MOD, "Config", "XUi_InGame", "windows.xml")

BEGIN = "\t<!-- GENERATED:BEGIN sccommunity (Tools/generate_community_ui.py) -->"
END = "\t<!-- GENERATED:END sccommunity -->"
# What this generator replaced the first time: the hand-authored window - its comment banner, the
# <append xpath="/windows"> that holds it, and that append's close. The generated block carries its
# own append, so the markers wrap all of it.
LEGACY = re.compile(r"\t<!-- The community window\..*?\t\t</window>\n\t</append>\n", re.S)

CONTROLLER = "SurvivorCommunity.ScCommunity, SurvivorCommunity"
ROW_CONTROLLER = "SurvivorCommunity.ScMemberRow, SurvivorCommunity"
OP_CONTROLLER = "SurvivorCommunity.ScOutpostRow, SurvivorCommunity"

# ---------------------------------------------------------------- geometry
WIN_W, WIN_H, DEPTH = 1500, 924, 20   # at 924 tall it reaches the toolbelt: depth 20, as SO's pages
M = 24
RES_Y, RES_H = 88, 88                 # the resources strip
DEP_CELL, DEP_BTN_W, DEP_BTN_H = 196, 172, 40     # round PK1: its eighth cell, DEPOSIT BUNDLES (the seven were 207 wide, now 179)
PAN_Y, PAN_H = 188, 696               # the three panels
FOOT_Y = 892
HINT_W = 560                          # round HM1: the footer's hint box (was 700; the line needs about 340)
MOVE_X, MOVE_W = M + 150 + HINT_W + 16, 210   # round HM1: MOVE HUD PANELS, between the hint and the motto
MOTTO_W = 420
MEM_X, MEM_W = M, 440
DET_X, DET_W = MEM_X + MEM_W + 12, 560
MOR_X = DET_X + DET_W + 12
MOR_W = WIN_W - M - MOR_X             # 428

ROWS, ROW_H, ROW_GAP, ROWS_TOP = 5, 80, 8, 112      # round SA1: 5 (was 6) - the safe area strip takes the sixth row's room
# round SA1: the Members tab's safe area strip under the rows - Everyone to the safe area, All clear, and the count line - and
# the pager where it always was (MEM_FOOT_Y: 6 rows' end); the member panel's own order button (btnSafeMember) on its ORDERS
# heading, left of btnWorkMenu (the heading's label is 196 wide since)
SAFE_Y, SAFE_H, SAFE_ALL_W, SAFE_COUNT_Y = 556, 40, 250, 602
MEM_FOOT_Y = 644
SAFE_MEMBER_X, SAFE_MEMBER_W = 228, 150
ORDERS_LABEL_W = 196
SKILL_TOP, SKILL_H, SKILL_GAP = 292, 28, 2
TRAIT_TOP, TRAIT_H, TRAIT_GAP = 480, 28, 2
ORDER_Y, ORDER_H = 606, 40
RUN_Y, RUN_H = 654, 34
FACTOR_H, FACTOR_GAP = 36, 2
OP_ROWS = 6
STAFF_TOP, STAFF_H, STAFF_GAP = 292, 28, 2      # the garrison: two posts and the level line
NET_TOP, NET_H, NET_GAP = 420, 24, 2      # round RD1: 24 tall (was 28) - six rows since the Lent cars row

# ---------------------------------------------------------------- palette (static attributes)
TITLE = "226,219,203,255"
BODY = "226,220,208,255"
DIM = "190,182,166,255"
GOLD = "206,178,120,255"
GOOD = "142,208,108,255"
BAD = "226,108,86,255"
DANGER_TEXT = "240,150,130,255"
RULE = "196,168,112,70"
THIN = (3, 3)                         # a bar's fill window inside its rim

# (icon, label key, value binding, extra line binding or None); the green per-day delta is "op" + the binding minus "res"
RESOURCES = (("ui_game_symbol_fork", "scRunFood", "resfood", "fooddays"),
             ("ui_game_symbol_water", "scRunWater", "reswater", "waterdays"),
             ("ui_game_symbol_medical", "scRunMeds", "resmeds", None),
             ("ui_game_symbol_brick", "scRunMaterials", "resmats", None),
             ("ui_game_symbol_shape_ammo", "scRunAmmo", "resammo", None),
             ("ui_game_symbol_gas", "scRunFuel", "resfuel", None),
             ("ui_game_symbol_beer", "scRunLuxury", "resluxury", None))
SKILLS = (("ui_game_symbol_cardio", "scSkillCardio", "skcardio"),
          ("ui_game_symbol_intellect", "scSkillWits", "skwits"),
          ("ui_game_symbol_melee", "scSkillFighting", "skfighting"),
          ("ui_game_symbol_rifle", "scSkillShooting", "skshooting"))
# (button, label key, width weight: about the English label's letters + 2 - round 33c's eight kinds share the row by it)
RUNS = (("btnRunFood", "scRunFood", 6), ("btnRunWater", "scRunWater", 7), ("btnRunMeds", "scRunMeds", 9), ("btnRunAmmo", "scRunAmmo", 6),
        ("btnRunMaterials", "scRunMaterials", 11), ("btnRunFuel", "scRunFuel", 6),
        # round 33c (M33, 3.4): mining runs - Mine and Dig clay (XUiC_ScCommunity.OnRunJob)
        ("btnRunMine", "scUiRunMine", 6), ("btnRunClay", "scUiRunClay", 10))
RUN_GAP = 4
# the outposts network summary: icon, label key, value binding, color binding (None = body text), tooltip binding (None = none)
NETS = (("ui_game_symbol_map_town", "scUiNetSlots", "netslots", None, None),
        ("ui_game_symbol_talk", "scUiNetRadio", "netradio", "netradiocolor", None),
        ("ui_game_symbol_loot_sack", "scUiNetDeliveries", "netyield", None, None),
        ("ui_game_symbol_brick", "scUiNetCosts", "netcosts", None, None),
        ("ui_game_symbol_wrench", "scUiNetStatus", "netstate", "netstatecolor", None),
        # round RD1: the community's lent cars (ScVehicleLend) - the count or the one car, each car in the tooltip
        ("ui_game_symbol_4x4", "scUiNetLent", "netlent", None, "netlenttip"))
HOW = ("scUiOpHow1", "scUiOpHow2", "scUiOpHow3")
# C1 (round 22): the work-and-roles row - 0-XNPCCore's four crafting roles (button, label key, colour binding: lit when on)
# and the shift's Call to work / End work; a small button on the ORDERS heading (btnWorkMenu) opens it in the run picker's place
ROLE_BUTTONS = (("btnRoleCook", "scUiRoleCook", "role0color"), ("btnRoleSmith", "scUiRoleSmith", "role1color"),
                ("btnRoleChemist", "scUiRoleChemist", "role2color"), ("btnRoleCrafter", "scUiRoleCrafter", "role3color"))
ROLE_W = 80                           # each role toggle; btnWork takes the rest of the row
WORK_MENU_W, WORK_MENU_Y, WORK_MENU_H = 150, 578, 24
# round m1f: the Facilities tab - rows (XUiC_ScCommunity.FacilitySlots), facts (FacilityFactSlots), actions (FacilityActionSlots)
FAC_ROWS, FAC_ROW_H, FAC_ROW_GAP = 8, 60, 6
FAC_FACTS, FAC_ACTIONS = 4, 3
FAC_ABOUT_Y, FAC_ABOUT_H = 326, 240
# round BX1: Edit area - the boxed facilities' area editor, a small button on the ORDERS heading's right (the Infirmary's and the
# Kitchen's three action slots are all taken), shown by {facareavisible}; like the Members tab's btnWorkMenu
FAC_AREA_W, FAC_AREA_Y, FAC_AREA_H = 150, 578, 24
# round MP7 (part U): Disband's label colour is bound ({opdisbandcolor}: grayed when the owner's orders are not the player's)
OP_ACTIONS = (("btnOpTrack", "optracklabel", BODY, False), ("btnOpAssign", "opassignlabel", BODY, False),
              ("btnOpUpgrade", "opupgradelabel", "{opupgradecolor}", False), ("btnOpDisband", "opdisbandlabel", "{opdisbandcolor}", True))
# round MP7 (part U): the players list (XUiC_ScCommunity.PlayerSlots) in the morale panel, Leave community under it, the header's
# PLAYERS button, and the no-community page's rows (NcEnclaveSlots, NcFavourSlots, NcRequestSlots)
# round MP7 (review U): n3 - the player's own role line gets three lines, so 9 rows from 122 (was 10 from 104); m1 - and a pager
PL_ROWS, PL_ROW_H, PL_ROW_GAP, PL_TOP = 9, 40, 4, 122
PL_YOU_H = 64
PAGER_W = 100                         # a pager's two buttons at a list's right edge, and the gap before them
LEAVE_Y, LEAVE_H = 590, 48
PL_BTN_W = 210
NC_ROW_H, NC_ROW_GAP = 56, 6
NC_ENC_TOP = 90                       # round en1: its rows are the ENCLAVES tab's (ENC_ROWS of enc_row)
NC_FAV_ROWS, NC_FAV_TOP = 5, 56
NC_REQ_ROWS, NC_REQ_TOP = 3, 436
# round en1: the ENCLAVES tab's rows (XUiC_ScCommunity.EnclaveSlots) and the no-community page's, the bar in them, the detail's facts
ENC_ROWS, ENC_ROW_H, ENC_ROW_GAP, ENC_BAR_H = 6, 76, 6, 14
ENC_BADGE_W = 130                     # round en1 (review): "Request taken" at 15 px, the longest badge
ENC_FACTS = 4
ENC_ABOUT_Y, ENC_ABOUT_H = 392, 180
ENC_MARK_W = 240
# what a player with no community can do now: (icon, label key)
NC_NOW = (("ui_game_symbol_talk", "scUiNcTalk"), ("ui_game_symbol_quest", "scUiNcFavors"), ("ui_game_symbol_map", "scUiNcMarkers"))

# round IN4 / gd1: the header, right to left - X, OPEN STORAGE, PLAYERS, the Influence group, GUIDE - and the title and community name
# clamped to the room left of GUIDE (a long name ends in "..."), so nothing can run into anything at any name length
CLOSE_W = 56
CLOSE_X = WIN_W - M - CLOSE_W                 # 1420
STORE_W = 250
STORE_X = CLOSE_X - 12 - STORE_W              # 1158
PL_X = STORE_X - 12 - PL_BTN_W                # 936
INF_W = 196                                   # round IN4: the icon, the balance over the word INFLUENCE
INF_X = PL_X - 12 - INF_W                     # 728
GUIDE_W = 170                                 # round gd1: "GUIDE" / "CLOSE GUIDE" at 18 px beside the book icon
GUIDE_X = INF_X - 12 - GUIDE_W                # 546
GUIDE_ICON_X, GUIDE_ICON, GUIDE_LABEL_X = 24, 24, 42      # the book icon's center and the label's left, from GUIDE_X
NAME_X = 106
NAME_W = GUIDE_X - 16 - NAME_X                # 424: the community name (and the title above it) end 16 before GUIDE
NAME_CLAMP = 'overflow="ClampContent" overflow_ellipsis="true" max_line_count="1"'
# round IN4: the Influence view (in the morale panel, and in the no-community page's right panel)
INF_ROWS, INF_ROW_TOP, INF_ROW_H = 8, 180, 21
INF_PRICE_TOP, INF_PRICES = 354, 3
INF_EARN_TOP, INF_EARNS = 446, 8              # round IN5: an eighth line, special kills (XUiC_ScCommunity.InfluenceEarns)
INF_LINE_H = 19
INF_STIPEND_Y = 633                           # round IN5: one line lower (was 614) for the eighth earn line
# round gd1: the guide page over the window's body (from the resources strip to the panels' foot)
GUIDE_TOP = RES_Y
GUIDE_H = PAN_Y + PAN_H - RES_Y               # 796
GL_W = 360                                    # the topic list
GC_X = M + GL_W + 12
GC_W = WIN_W - M - GC_X                       # 1080: the topic's text
GUIDE_ROWS, GUIDE_ROW_TOP, GUIDE_ROW_H, GUIDE_ROW_GAP = 16, 76, 38, 4      # round UW1: 19 topics since - two pages
# round FB1: sub-tabs - a sub-tab's row is indented GUIDE_SUB_IN; a topic with sub-tabs draws vanilla's arrow (right while
# closed, turned -90 to point down while open, as vanilla's own collapsible sections do) GUIDE_ARROW wide at its right end,
# and its title stops GUIDE_ARROW_ROOM short of it
GUIDE_SUB_IN, GUIDE_ARROW, GUIDE_ARROW_ROOM = 24, 18, 26
GUIDE_ARROW_SPRITE = "ui_game_symbol_arrow_right"
GUIDE_TEXT_TOP = 76
GUIDE_TEXT_H = GUIDE_H - GUIDE_TEXT_TOP - 16  # 704
GUIDE_BAR_W = 16
# round UW1: the wheel catchers' tops - a row gap above each list's first row, under whatever sits above the list
MEM_WHEEL_TOP = ROWS_TOP - ROW_GAP                    # 104: the search field and the filter end at 100
ENC_WHEEL_TOP = ROWS_TOP - ENC_ROW_GAP                # 106: the summary line ends at 94
NC_ENC_WHEEL_TOP = NC_ENC_TOP - ENC_ROW_GAP           # 84: the summary line ends at 76
GUIDE_WHEEL_TOP = GUIDE_ROW_TOP - GUIDE_ROW_GAP       # 72: the hint line ends at 72
# fix round 1: the outposts (the summary line ends at 94), the players (the player's own role line ends at 118), the favors (the
# title ends at 48) and the requests (their divider ends at 429); the last three end at their pager's bottom
OP_WHEEL_TOP = ROWS_TOP - ROW_GAP                     # 104
PL_WHEEL_TOP = PL_TOP - PL_ROW_GAP                    # 118
PL_WHEEL_BOTTOM = PL_TOP + PL_ROWS * (PL_ROW_H + PL_ROW_GAP) + 4 + 34      # 556
NC_FAV_WHEEL_TOP = NC_FAV_TOP - NC_ROW_GAP            # 50
NC_FAV_WHEEL_BOTTOM = NC_FAV_TOP + NC_FAV_ROWS * (NC_ROW_H + NC_ROW_GAP) + 28     # 394
NC_REQ_WHEEL_TOP = NC_REQ_TOP - NC_ROW_GAP            # 430
NC_REQ_WHEEL_BOTTOM = NC_REQ_TOP + NC_REQ_ROWS * (NC_ROW_H + NC_ROW_GAP) + 26     # 648


WHEEL = 'on_scroll="true"'     # round UW1: a row or pager button that passes the wheel to its list


def wheel_catcher(name, x, y, w, h):
    """Round UW1: a list's wheel catcher - a rect that takes only the wheel (no press, no hover, no tooltip: XUi gives it a
    collider for on_scroll alone), depth 1 in the list's own rect, under its rows (2 and up), over its gaps and background."""
    return ('<rect depth="1" name="%s" pos="%d,-%d" width="%d" height="%d" on_scroll="true" gamepad_selectable="false"/>'
            % (name, x, y, w, h))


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
    """A label centred in a box whose top is py (negative) and height ph: a label draws its line
    from the top of its own box, so it goes at the middle less half its font size."""
    return label(x, py - (ph - size) // 2, w, size + 6, size, color, text=text, key=key, extra=extra)


def rule(x, y, w, h=2):
    return '<sprite depth="2" pos="%d,%d" width="%d" height="%d" color="%s"/>' % (x, y, w, h, RULE)


def button(name, x, y, w, h, sprite="scui_btn", hover="scui_btn_hover", extra=""):
    return ('<button depth="2" name="%s" pos="%d,%d" width="%d" height="%d" sprite="%s" hoversprite="%s" '
            'defaultcolor="[white]" hovercolor="[white]" type="sliced" hoverscale="1.0" sound="[paging_click]"%s/>'
            % (name, x, y, w, h, sprite, hover, (" " + extra) if extra else ""))


def bar(x, y, w, h, fill, value, depth=2):
    ix, iy = THIN
    return [plate("scui_bar_track", x, y, w, h, depth=depth),
            '<sprite depth="%d" sprite="%s" type="filled" fill="{%s}" color="[white]" pos="%d,%d" width="%d" height="%d"/>'
            % (depth + 1, fill, value, x + ix, y - iy, w - 2 * ix, h - 2 * iy),
            plate("scui_bar_frame", x, y, w, h, depth=depth + 2, extra='fillcenter="false"')]


def header():
    sx = STORE_X
    px = PL_X
    return [icon("ui_game_symbol_map_cabin", 60, -44, 64),
            # round gd1: the title and the community name end 16 before GUIDE (a long name is cut with "...", a long title shrinks)
            label(NAME_X - 2, -6, NAME_W + 2, 52, 48, TITLE, key="scUiTitle", extra='upper_case="true"'),
            label(NAME_X, -56, NAME_W, 26, 22, GOLD, text="{communityname}", extra='upper_case="true" ' + NAME_CLAMP),
            # round gd1: GUIDE, right of the name - the Community Guide's full page (lit while it shows); on every page, no community too
            button("btnGuide", GUIDE_X, -18, GUIDE_W, 48),
            '<rect depth="0" pos="0,0" width="%d" height="%d" visible="{showguide}">' % (WIN_W, RES_Y),
            "\t" + plate("scui_tab_selected", GUIDE_X, -18, GUIDE_W, 48, depth=3),
            "</rect>",
            icon("ui_game_symbol_book", GUIDE_X + GUIDE_ICON_X, -42, GUIDE_ICON, depth=4),
            centred(GUIDE_X + GUIDE_LABEL_X, -18, GUIDE_W - GUIDE_LABEL_X - 6, 48, 18, BODY, text="{guidebtnlabel}", extra='justify="center" upper_case="true"'),
            # round IN4: the player's own Influence - the icon, the balance over its word; pressed, the Influence view (lit while it shows)
            '<rect depth="0" pos="0,0" width="%d" height="%d" visible="{infvisible}">' % (WIN_W, RES_Y),
            "\t" + button("btnInfluence", INF_X, -18, INF_W, 48, extra='tooltip="{inftip}"'),
            '\t<rect depth="0" pos="0,0" width="%d" height="%d" visible="{showinfluence}">' % (WIN_W, RES_Y),
            "\t\t" + plate("scui_tab_selected", INF_X, -18, INF_W, 48, depth=3),
            "\t</rect>",
            "\t" + icon("scui_influence", INF_X + 28, -42, 30, depth=4),
            "\t" + label(INF_X + 52, -20, INF_W - 60, 26, 24, GOLD, text="{infbalance}", extra=NAME_CLAMP),
            "\t" + label(INF_X + 52, -45, INF_W - 60, 18, 13, DIM, text="{infword}", extra='upper_case="true" ' + NAME_CLAMP),
            "</rect>",
            # round MP7 (part U): no Open storage for a player with only their own relations (no community: no linked storage)
            '<rect depth="0" pos="0,0" width="%d" height="%d" visible="{storagevisible}">' % (WIN_W, RES_Y),
            "\t" + button("btnStorage", sx, -18, STORE_W, 48),
            "\t" + icon("ui_game_symbol_store_all_up", sx + 34, -42, 30, depth=4),
            "\t" + centred(sx + 56, -18, 180, 48, 20, BODY, key="scUiOpenStorage", extra='justify="center" upper_case="true"'),
            "</rect>",
            # round MP7 (part U): the players list's button (PerPlayer/PerParty, or two or more communities; never in single player).
            # round db1: and for the owner of a founded community anywhere (their Disband community)
            '<rect depth="0" pos="0,0" width="%d" height="%d" visible="{playersbtnvisible}">' % (WIN_W, RES_Y),
            "\t" + button("btnPlayers", px, -18, PL_BTN_W, 48),
            "\t" + icon("ui_game_symbol_players", px + 30, -42, 28, depth=4),
            "\t" + centred(px + 50, -18, PL_BTN_W - 60, 48, 18, BODY, text="{playersbtnlabel}", extra='justify="center" upper_case="true"'),
            "</rect>",
            button("btnClose", CLOSE_X, -18, CLOSE_W, 48),
            icon("ui_game_symbol_x", CLOSE_X + CLOSE_W // 2, -42, 24, depth=4)]


def resources():
    """Seven cells of (1500 - 48 - DEP_CELL) / 7 = 179: the icon on the left, label / number / delta / extra line beside it; round
    PK1: and an eighth with DEPOSIT BUNDLES (btnDepositAll, {depallnote} under it: XUiC_ScCommunityDeposit), hidden with no community."""
    gw = (WIN_W - 2 * M - DEP_CELL) // len(RESOURCES)
    # round gd1: in a wrapper the guide's page hides ({resvisible}); depth 0, so every depth inside is as before
    o = ['<rect depth="0" name="resourceStrip" pos="0,0" width="%d" height="%d" visible="{resvisible}">' % (WIN_W, WIN_H),
         plate("scui_window", M, -RES_Y, WIN_W - 2 * M, RES_H)]
    for i, (sprite, key, binding, extra) in enumerate(RESOURCES):
        x0 = M + i * gw
        if i:
            o.append(rule(x0, -(RES_Y + 14), 2, RES_H - 28))
        o.append(icon(sprite, x0 + 38, -(RES_Y + RES_H // 2), 36))
        o.append(label(x0 + 66, -(RES_Y + 10), gw - 72, 20, 15, DIM, key=key, extra='upper_case="true"'))
        o.append(label(x0 + 66, -(RES_Y + 30), 80, 34, 30, TITLE, text="{%s}" % binding))
        # round fd2: the day's net (+N green / -N red / a dim +-0), colored by its own binding
        o.append(label(x0 + 120, -(RES_Y + 39), gw - 128, 22, 17, "{op%scolor}" % binding[3:], text="{op%s}" % binding[3:], extra='justify="right"'))
        if extra:
            o.append(label(x0 + 66, -(RES_Y + 66), gw - 72, 18, 13, DIM, text="{%s}" % extra))
    x0 = WIN_W - M - DEP_CELL
    bx = x0 + (DEP_CELL - DEP_BTN_W) // 2
    o += ['<rect depth="0" name="depositCell" pos="0,0" width="%d" height="%d" visible="{storagevisible}">' % (WIN_W, WIN_H),
          "\t" + rule(x0, -(RES_Y + 14), 2, RES_H - 28),
          "\t" + button("btnDepositAll", bx, -(RES_Y + 13), DEP_BTN_W, DEP_BTN_H, extra='tooltip_key="scDepAllTip"'),
          "\t" + icon("ui_game_symbol_store_all_down", bx + 22, -(RES_Y + 13 + DEP_BTN_H // 2), 24, depth=4),
          "\t" + centred(bx + 38, -(RES_Y + 13), DEP_BTN_W - 44, DEP_BTN_H, 16, BODY, key="scDepAll", extra='justify="center" upper_case="true"'),
          "\t" + label(x0 + 6, -(RES_Y + 59), DEP_CELL - 12, 20, 15, "{depallcolor}", text="{depallnote}", extra='justify="center"'),
          "</rect>"]
    return [o[0]] + ["\t" + line for line in o[1:]] + ["</rect>"]


def member_row(i):
    y = -(ROWS_TOP + i * (ROW_H + ROW_GAP))
    w = MEM_W - 40
    st = ("{# rowselected ? 'scui_row_selected' : (rowhovered ? 'scui_row_hover' : 'scui_row') }")
    return "\n".join([
        '<rect depth="2" name="memberRow%d" pos="20,%d" width="%d" height="%d" controller="%s" style="press, hover" '
        'sound="[recipe_click]" sound_play_on_hover="[default_hover]" visible="{rowvisible}" %s>'
        % (i, y, w, ROW_H, ROW_CONTROLLER, WHEEL),
        "\t" + plate(st, 0, 0, w, ROW_H),
        "\t" + plate("scui_portrait", 6, -6, 68, 68, depth=1),
        "\t" + icon("ui_game_symbol_player", 40, -40, 40, extra='visible="{rownoportrait}"'),
        '\t<texture depth="3" name="rowPortrait" pos="10,-10" width="60" height="60" visible="{rowhasportrait}"/>',
        "\t" + label(86, -12, w - 100, 26, 22, TITLE, text="{rowname}", extra='upper_case="true"'),
        "\t" + icon("{rowroleicon}", 98, -56, 22),
        "\t" + label(114, -45, 140, 22, 18, DIM, text="{rowrole}"),
        "\t" + label(w - 180, -45, 166, 22, 16, BODY, text="{rowstatus}", extra='justify="right"'),
        "</rect>"])


# (button, label key, count binding, active binding, shown binding or None)
TABS = (("btnTabMembers", "scUiMembers", "membercount", "tabmembers", None),
        ("btnTabOutposts", "scUiOutposts", "outpostcount", "taboutposts", None),
        ("btnTabFacilities", "scUiFacilities", "facilitycount", "tabfacilities", None),
        # round en1; round en1 (review): EN1-n7 - not shown with Enclaves off in the config
        ("btnTabEnclaves", "scUiEnclaves", "enclavecount", "tabenclaves", "enclavestabvisible"))


def tabs():
    """MEMBERS n | OUTPOSTS held/slots | FACILITIES entries | ENCLAVES known: the active tab gets the selected plate over its
    button - scui_tab_selected, its own name since 2026-10-13: the member rows' scui_row_selected is cut for 80-unit rows and
    read too heavy at 44 (user); AshfallUI ships the nav bar's selected plate under it.
    Round en1: four to a row they are 94 wide, so the name (15 px) is centered on top and its count (14 px) under it - three
    to a row they were 128 wide with the count in the last 34 beside the name."""
    w = (MEM_W - 40 - 8 * (len(TABS) - 1)) // len(TABS)
    o = []
    for i, (name, key, count, active, shown) in enumerate(TABS):
        x = 20 + i * (w + 8)
        tab = [button(name, x, -12, w, 44),
               '<rect depth="0" pos="0,0" width="%d" height="%d" visible="{%s}">' % (MEM_W, 60, active),
               "\t" + plate("scui_tab_selected", x, -12, w, 44, depth=3),
               "</rect>",
               label(x + 4, -15, w - 8, 20, 15, TITLE, key=key, extra='justify="center" upper_case="true"'),
               label(x + 4, -35, w - 8, 18, 14, GOLD, text="{%s}" % count, extra='justify="center"')]
        if shown:      # round en1 (review): EN1-n7 - a tab that can be off; its wrapper is depth 0, so its depths are as before
            tab = (['<rect depth="0" pos="0,0" width="%d" height="%d" visible="{%s}">' % (MEM_W, 60, shown)]
                   + ["\t" + line for line in tab] + ["</rect>"])
        o += tab
    return o


def member_list():
    o = [plate("scui_row_thin", 20, -60, 250, 40, depth=1),
         icon("ui_game_symbol_search", 40, -80, 24),
         '<textfield depth="5" name="searchInput" pos="58,-64" width="204" height="32" search_field="true" '
         'close_group_on_tab="true" clear_button="true" backgroundcolor="0,0,0,0"/>',
         button("btnFilter", 280, -60, MEM_W - 300, 40),
         centred(284, -60, MEM_W - 340, 40, 17, BODY, text="{filterlabel}", extra='justify="center"'),
         icon("ui_game_symbol_sort", MEM_W - 36, -80, 20, depth=4),
         wheel_catcher("memberWheel", 0, MEM_WHEEL_TOP, MEM_W, PAN_H - MEM_WHEEL_TOP)]     # round UW1
    for i in range(ROWS):
        o.append(member_row(i))
    # round SA1: the safe area order for everyone at home, All clear, and how many are under it (XUiC_ScCommunitySafe.cs);
    # {safeallcolor} / {safeclearcolor} gray a button that would be refused, its tip says why
    cw = MEM_W - 20 - (20 + SAFE_ALL_W + 8)
    o += [button("btnSafeAll", 20, -SAFE_Y, SAFE_ALL_W, SAFE_H, extra='tooltip="{safealltip}" ' + WHEEL),
          centred(20, -SAFE_Y, SAFE_ALL_W, SAFE_H, 14, "{safeallcolor}", key="scUiSafeEveryone",
                  extra='justify="center" upper_case="true"'),
          button("btnSafeClear", 20 + SAFE_ALL_W + 8, -SAFE_Y, cw, SAFE_H, extra='tooltip="{safecleartip}" ' + WHEEL),
          centred(20 + SAFE_ALL_W + 8, -SAFE_Y, cw, SAFE_H, 14, "{safeclearcolor}", key="scUiSafeAllClear",
                  extra='justify="center" upper_case="true"'),
          label(20, -SAFE_COUNT_Y, MEM_W - 40, 22, 17, "{safecountcolor}", text="{safecount}")]
    fy = MEM_FOOT_Y
    o += [label(20, -(fy + 6), 260, 22, 17, DIM, text="{showingtext}"),
          '<rect depth="2" pos="0,0" width="%d" height="%d" visible="{pagevisible}">' % (MEM_W, PAN_H),
          "\t" + button("btnPrev", MEM_W - 104, -fy, 38, 34, extra=WHEEL),
          "\t" + icon("ui_game_symbol_arrow_left", MEM_W - 85, -(fy + 17), 18, depth=4),
          "\t" + button("btnNext", MEM_W - 58, -fy, 38, 34, extra=WHEEL),
          "\t" + icon("ui_game_symbol_arrow_right", MEM_W - 39, -(fy + 17), 18, depth=4),
          "</rect>"]
    return o


def outpost_row(i):
    y = -(ROWS_TOP + i * (ROW_H + ROW_GAP))
    w = MEM_W - 40
    st = ("{# oprowselected ? 'scui_row_selected' : (oprowhovered ? 'scui_row_hover' : 'scui_row') }")
    return "\n".join([
        '<rect depth="2" name="outpostRow%d" pos="20,%d" width="%d" height="%d" controller="%s" style="press, hover" '
        'sound="[recipe_click]" sound_play_on_hover="[default_hover]" visible="{oprowvisible}" %s>'
        % (i, y, w, ROW_H, OP_CONTROLLER, WHEEL),                                       # fix round 1: the wheel
        "\t" + plate(st, 0, 0, w, ROW_H),
        "\t" + plate("scui_portrait", 6, -6, 68, 68, depth=1),
        "\t" + icon("{oprowicon}", 40, -40, 40),
        "\t" + label(86, -12, w - 100, 26, 22, TITLE, text="{oprowname}", extra='upper_case="true"'),
        "\t" + label(86, -45, 150, 22, 17, DIM, text="{oprowtype}"),
        "\t" + label(w - 196, -45, 182, 22, 16, "{oprowstatuscolor}", text="{oprowstatus}", extra='justify="right"'),
        "</rect>"])


def outpost_list():
    o = [label(20, -70, MEM_W - 40, 24, 17, DIM, text="{opsummary}"),
         wheel_catcher("opWheel", 0, OP_WHEEL_TOP, MEM_W, PAN_H - OP_WHEEL_TOP)]     # round UW1, fix round 1
    for i in range(OP_ROWS):
        o.append(outpost_row(i))
    fy = ROWS_TOP + OP_ROWS * (ROW_H + ROW_GAP) + 4
    o += ['<rect depth="1" pos="20,-%d" width="%d" height="%d" visible="{opempty}">' % (ROWS_TOP, MEM_W - 40, 220),
          "\t" + label(0, -12, MEM_W - 40, 30, 24, TITLE, key="scUiOpNone", extra='upper_case="true"'),
          "\t" + label(0, -52, MEM_W - 40, 150, 18, BODY, key="scUiOpNoneHint"),
          "</rect>",
          label(20, -(fy + 6), 260, 22, 17, DIM, text="{opshowingtext}"),
          '<rect depth="2" pos="0,0" width="%d" height="%d" visible="{oppagevisible}">' % (MEM_W, PAN_H),
          "\t" + button("btnOpPrev", MEM_W - 104, -fy, 38, 34, extra=WHEEL),
          "\t" + icon("ui_game_symbol_arrow_left", MEM_W - 85, -(fy + 17), 18, depth=4),
          "\t" + button("btnOpNext", MEM_W - 58, -fy, 38, 34, extra=WHEEL),
          "\t" + icon("ui_game_symbol_arrow_right", MEM_W - 39, -(fy + 17), 18, depth=4),
          "</rect>"]
    return o


def facility_list():
    """The Facilities tab's left panel (round m1f): a summary line, then a page of FAC_ROWS rows (plain buttons) - the
    registry's entries in order (ScFacilityTab.All), the water sources one by one at the end - and the pager."""
    w = MEM_W - 40
    o = [label(20, -70, w, 24, 17, DIM, text="{facsummary}")]
    for i in range(1, FAC_ROWS + 1):
        y = ROWS_TOP + (i - 1) * (FAC_ROW_H + FAC_ROW_GAP)
        o += ['<rect depth="1" pos="0,0" width="%d" height="%d" visible="{fac%dvisible}">' % (MEM_W, PAN_H, i),
              "\t" + button("btnFac%d" % i, 20, -y, w, FAC_ROW_H, sprite="scui_row", hover="scui_row_hover", extra='on_scroll="true"'),   # fd2: the wheel
              '\t<rect depth="0" pos="0,0" width="%d" height="%d" visible="{fac%dselected}">' % (MEM_W, PAN_H, i),
              "\t\t" + plate("scui_row_selected", 20, -y, w, FAC_ROW_H, depth=3),
              "\t</rect>",
              "\t" + plate("scui_portrait", 26, -(y + 6), 48, 48, depth=4),
              "\t" + icon("{fac%dicon}" % i, 50, -(y + 30), 30, depth=5),
              "\t" + label(86, -(y + 8), w - 100, 24, 20, TITLE, text="{fac%dname}" % i, extra='upper_case="true"'),
              "\t" + label(86, -(y + 35), w - 100, 20, 15, "{fac%dstatuscolor}" % i, text="{fac%dstatus}" % i),
              "</rect>"]
    fy = ROWS_TOP + FAC_ROWS * (FAC_ROW_H + FAC_ROW_GAP) + 4
    o += [label(20, -(fy + 6), 260, 22, 17, DIM, text="{facshowingtext}"),
          '<rect depth="2" pos="0,0" width="%d" height="%d" visible="{facpagevisible}">' % (MEM_W, PAN_H),
          "\t" + button("btnFacPrev", MEM_W - 104, -fy, 38, 34),
          "\t" + icon("ui_game_symbol_arrow_left", MEM_W - 85, -(fy + 17), 18, depth=4),
          "\t" + button("btnFacNext", MEM_W - 58, -fy, 38, 34),
          "\t" + icon("ui_game_symbol_arrow_right", MEM_W - 39, -(fy + 17), 18, depth=4),
          "</rect>"]
    return o


def enc_row(prefix, btn, k, x, y, w, panel_w, bar_w):
    """Round en1: one enclave row - the ENCLAVES tab's (encrow, btnEnc) and the no-community page's (ncenc, btnNcEnc): a button the
    row's size (a click marks the enclave on the map, or takes the mark away), its selected plate (the tab: the one selected; the
    no-community page: the marked ones), the name over the standing level (right, in its color), the bar toward the next level and
    its points (a hostile group: a line in their place), and the kind, size and distance under them with a request or favor badge on
    the right."""
    p = "%s%d" % (prefix, k)
    bx = x + 12
    o = ['<rect depth="1" pos="0,0" width="%d" height="%d" visible="{%svisible}">' % (panel_w, PAN_H, p),
         "\t" + button("btn%s%d" % (btn, k), x, -y, w, ENC_ROW_H, sprite="scui_row", hover="scui_row_hover", extra=WHEEL),
         '\t<rect depth="0" pos="0,0" width="%d" height="%d" visible="{%sselected}">' % (panel_w, PAN_H, p),
         "\t\t" + plate("scui_row_selected", x, -y, w, ENC_ROW_H, depth=3),
         "\t</rect>",
         "\t" + label(bx, -(y + 6), w - 200, 24, 20, TITLE, text="{%sname}" % p, extra='upper_case="true"'),
         "\t" + label(x + w - 176, -(y + 8), 164, 22, 17, "{%slevelcolor}" % p, text="{%slevel}" % p, extra='justify="right"'),
         '\t<rect depth="0" pos="0,0" width="%d" height="%d" visible="{%sbarvisible}">' % (panel_w, PAN_H, p)]
    o += ["\t\t" + line for line in bar(bx, -(y + 32), bar_w, ENC_BAR_H, "scui_fill_skill", p + "fill", depth=4)]
    o += ["\t\t" + label(bx + bar_w + 10, -(y + 29), w - bar_w - 34, 20, 15, BODY, text="{%spoints}" % p),
          "\t</rect>",
          '\t<rect depth="0" pos="0,0" width="%d" height="%d" visible="{%snobarvisible}">' % (panel_w, PAN_H, p),
          "\t\t" + label(bx, -(y + 29), w - 24, 20, 15, DANGER_TEXT, text="{%snobar}" % p),
          "\t</rect>",
          # round en1 (review): EN1-n7 - the kind, size and distance get the width the badge does not need (it was 190 short)
          "\t" + label(bx, -(y + 52), w - 24 - ENC_BADGE_W - 8, 20, 15, DIM, text="{%sinfo}" % p),
          "\t" + label(x + w - 12 - ENC_BADGE_W, -(y + 52), ENC_BADGE_W, 20, 15, "{%sbadgecolor}" % p, text="{%sbadge}" % p, extra='justify="right"'),
          "</rect>"]
    return o


def enclave_list():
    """Round en1: the ENCLAVES tab's left panel - a summary line (how many, and that a click marks one), a page of ENC_ROWS rows
    (enc_row; best level and standing first, then the nearest), the empty state and the pager."""
    w = MEM_W - 40
    o = [label(20, -70, w, 24, 17, DIM, text="{encsummary}"),
         wheel_catcher("encWheel", 0, ENC_WHEEL_TOP, MEM_W, PAN_H - ENC_WHEEL_TOP)]      # round UW1
    for k in range(1, ENC_ROWS + 1):
        y = ROWS_TOP + (k - 1) * (ENC_ROW_H + ENC_ROW_GAP)
        o += enc_row("encrow", "Enc", k, 20, y, w, MEM_W, 160)
    fy = ROWS_TOP + ENC_ROWS * (ENC_ROW_H + ENC_ROW_GAP) + 4
    o += ['<rect depth="1" pos="20,-%d" width="%d" height="%d" visible="{encempty}">' % (ROWS_TOP, w, 220),
          "\t" + label(0, -12, w, 30, 24, TITLE, key="scUiEncNone", extra='upper_case="true"'),
          "\t" + label(0, -52, w, 150, 18, BODY, key="scUiNcEncNone"),
          "</rect>",
          label(20, -(fy + 6), 260, 22, 17, DIM, text="{encshowingtext}"),
          '<rect depth="2" pos="0,0" width="%d" height="%d" visible="{encpagevisible}">' % (MEM_W, PAN_H),
          "\t" + button("btnEncPrev", MEM_W - 104, -fy, 38, 34, extra=WHEEL),
          "\t" + icon("ui_game_symbol_arrow_left", MEM_W - 85, -(fy + 17), 18, depth=4),
          "\t" + button("btnEncNext", MEM_W - 58, -fy, 38, 34, extra=WHEEL),
          "\t" + icon("ui_game_symbol_arrow_right", MEM_W - 39, -(fy + 17), 18, depth=4),
          "</rect>"]
    return o


def members():
    o = ['<rect depth="1" name="membersPanel" pos="%d,-%d" width="%d" height="%d" visible="{hascommunity}">' % (MEM_X, PAN_Y, MEM_W, PAN_H),
         "\t" + plate("scui_window", 0, 0, MEM_W, PAN_H)]
    o += ["\t" + t.replace("\n", "\n\t") for t in tabs()]
    o.append('\t<rect depth="0" name="memberList" pos="0,0" width="%d" height="%d" visible="{tabmembers}">' % (MEM_W, PAN_H))
    o += ["\t\t" + t.replace("\n", "\n\t\t") for t in member_list()]
    o.append("\t</rect>")
    o.append('\t<rect depth="0" name="outpostList" pos="0,0" width="%d" height="%d" visible="{taboutposts}">' % (MEM_W, PAN_H))
    o += ["\t\t" + t.replace("\n", "\n\t\t") for t in outpost_list()]
    o.append("\t</rect>")
    o.append('\t<rect depth="0" name="facilityList" pos="0,0" width="%d" height="%d" visible="{tabfacilities}">' % (MEM_W, PAN_H))
    o += ["\t\t" + t.replace("\n", "\n\t\t") for t in facility_list()]
    o.append("\t</rect>")
    o.append('\t<rect depth="0" name="enclaveList" pos="0,0" width="%d" height="%d" visible="{tabenclaves}">' % (MEM_W, PAN_H))   # round en1
    o += ["\t\t" + t for t in enclave_list()]
    o += ["\t</rect>", "</rect>"]
    return o


def stat(y, sprite, key, value, maxtext, fill, fillsprite, extra_lines=()):
    x = 248
    return ([icon(sprite, 228, -(y + 14), 24),
             label(x, -(y + 4), 170, 20, 16, DIM, key=key, extra='upper_case="true"'),
             label(x + 160, -(y + 2), 128, 22, 18, BODY, text="{%s} / %s" % (value, maxtext), extra='justify="right"')]
            + bar(x, -(y + 28), 288, 16, fillsprite, fill) + list(extra_lines))


def member_detail():
    tw = DET_W - 48
    o = ['\t<rect depth="1" name="noSelection" visible="{# selvisible ? \'false\' : \'true\' }">',
         "\t\t" + label(24, -16, tw, 44, 38, TITLE, text="{selname}", extra='upper_case="true"'),
         "\t\t" + label(24, -70, tw, 90, 20, DIM, key="scWinSelectHint"),
         "\t</rect>",
         '\t<rect depth="1" name="selection" visible="{selvisible}">',
         "\t\t" + label(24, -12, tw, 46, 40, TITLE, text="{selname}", extra='upper_case="true"'),
         "\t\t" + icon("{selroleicon}", 36, -72, 24),
         "\t\t" + label(54, -61, 170, 24, 20, GOLD, text="{selrole}"),
         "\t\t" + label(222, -61, 16, 24, 20, DIM, text="-"),
         "\t\t" + label(240, -61, tw - 216, 24, 20, BODY, text="{selstatus}"),
         "\t\t" + plate("scui_portrait", 24, -92, 176, 176, depth=1),
         "\t\t" + icon("ui_game_symbol_player", 112, -180, 96, extra='visible="{selnoportrait}"'),
         '\t\t<texture depth="3" name="selPortrait" pos="32,-100" width="160" height="160" visible="{selhasportrait}"/>']
    for line in (stat(96, "ui_game_symbol_add", "scUiHealth", "selhealth", "{selhealthmax}", "selhealthfill",
                      "scui_fill_health")
                 + stat(150, "ui_game_symbol_player", "scUiMood", "selmoodvalue", "100", "selmoodfill", "{selmoodfillsprite}",
                        [label(248, -198, 288, 22, 17, GOLD, text="{selmoodword}")])):
        o.append("\t\t" + line)
    o.append("\t\t" + label(248, -224, 288, 44, 16, "{selflagscolor}", text="{selflags}"))

    # skills
    o += ["\t\t" + label(24, -262, 240, 24, 22, TITLE, key="scUiSkills", extra='upper_case="true"'),
          "\t\t" + plate("scui_divider", 24, -287, tw, 3, depth=1)]
    rows = [(s, k, b, None) for s, k, b in SKILLS] + [("{skspecicon}", None, "skspec", "{skspecvisible}")]
    for i, (sprite, key, binding, vis) in enumerate(rows):
        y = SKILL_TOP + i * (SKILL_H + SKILL_GAP)
        name = (label(62, -(y + 4), 150, 22, 17, BODY, key=key) if key
                else label(62, -(y + 4), 150, 22, 17, BODY, text="{skspecname}"))
        # round m1t: the specialty row's plate takes the pointer and shows what her life skill does ({skspecdesc})
        tip = 'on_hover="true" tooltip="{skspecdesc}"' if vis else ""
        body = [plate("scui_row_thin", 24, -y, tw, SKILL_H, depth=1, extra=tip),
                icon(sprite, 44, -(y + SKILL_H // 2), 20),
                name] + bar(216, -(y + 8), 240, 12, "scui_fill_skill", binding + "fill") + [
                label(462, -(y + 4), tw - 438, 22, 16, BODY, text="{%s}" % binding, extra='justify="right"')]
        if vis:
            o.append('\t\t<rect depth="1" visible="%s">' % vis)
            o += ["\t\t\t" + b for b in body]
            o.append("\t\t</rect>")
        else:
            o += ["\t\t" + b for b in body]

    # traits
    o += ["\t\t" + label(24, -450, 240, 24, 22, TITLE, key="scUiTraits", extra='upper_case="true"'),
          "\t\t" + plate("scui_divider", 24, -475, tw, 3, depth=1)]
    for j in range(1, 4):
        y = TRAIT_TOP + (j - 1) * (TRAIT_H + TRAIT_GAP)
        o += ['\t\t<rect depth="1" visible="{trait%dvisible}">' % j,
              "\t\t\t" + plate("scui_row_thin", 24, -y, tw, TRAIT_H, depth=1),
              "\t\t\t" + icon("{trait%dicon}" % j, 44, -(y + TRAIT_H // 2), 22),
              "\t\t\t" + label(62, -(y + 4), 150, 22, 17, BODY, text="{trait%dname}" % j),
              "\t\t\t" + label(216, -(y + 5), tw - 206, 20, 15, DIM, text="{trait%ddesc}" % j),
              "\t\t</rect>"]

    # orders
    bw = (tw - 16) // 3
    o += ["\t\t" + label(24, -580, ORDERS_LABEL_W, 24, 22, TITLE, key="scUiOrders", extra='upper_case="true"'),
          "\t\t" + label(264, -583, tw - 240, 20, 15, DIM, text="{runheader}", extra='justify="right" visible="{runpicking}"'),
          # C1: opens the work-and-roles row (hidden while the run picker is open: its heading sits here)
          "\t\t" + button("btnWorkMenu", 24 + tw - WORK_MENU_W, -WORK_MENU_Y, WORK_MENU_W, WORK_MENU_H, extra='visible="{workmenuvisible}"'),
          "\t\t" + centred(24 + tw - WORK_MENU_W, -WORK_MENU_Y, WORK_MENU_W, WORK_MENU_H, 13, BODY, text="{workmenulabel}",
                           extra='justify="center" upper_case="true" visible="{workmenuvisible}"'),
          # round SA1: her own safe area order (To the safe area / All clear), hidden while the run picker's heading is here
          "\t\t" + button("btnSafeMember", SAFE_MEMBER_X, -WORK_MENU_Y, SAFE_MEMBER_W, WORK_MENU_H,
                           extra='visible="{safemembervisible}" tooltip="{safemembertip}"'),
          "\t\t" + centred(SAFE_MEMBER_X, -WORK_MENU_Y, SAFE_MEMBER_W, WORK_MENU_H, 13, "{safemembercolor}",
                           text="{safememberlabel}", extra='justify="center" upper_case="true" visible="{safemembervisible}"'),
          "\t\t" + button("btnFollow", 24, -ORDER_Y, bw, ORDER_H),
          "\t\t" + centred(24, -ORDER_Y, bw, ORDER_H, 18, BODY, text="{followlabel}", extra='justify="center" upper_case="true"'),
          "\t\t" + button("btnRun", 32 + bw, -ORDER_Y, bw, ORDER_H),
          "\t\t" + centred(32 + bw, -ORDER_Y, bw, ORDER_H, 18,
                           "{# runvisible ? '226,220,208,255' : '140,134,124,255' }",
                           text="{runlabel}", extra='justify="center" upper_case="true"'),
          "\t\t" + button("btnLeave", 40 + 2 * bw, -ORDER_Y, bw, ORDER_H, sprite="scui_btn_danger", hover="scui_btn_danger"),
          # round MP7 (part U): grayed when the owner's orders are not the player's ({leavetextcolor})
          "\t\t" + centred(40 + 2 * bw, -ORDER_Y, bw, ORDER_H, 18, "{leavetextcolor}", text="{leavelabel}",
                           extra='justify="center" upper_case="true"'),
          # btnHome is still hooked by the controller; "Follow me" already turns into "Go home".
          "\t\t" + button("btnHome", 24, -ORDER_Y, bw, ORDER_H, extra='visible="false"')]
    # six run kinds since round wl (water), eight since round 33c (Mine, Dig clay): each as wide as its label needs (RUNS'
    # weights), 13 px labels ("MATERIALS" gets 87)
    o.append('\t\t<rect depth="1" visible="{runpicking}">')
    for name, key, x, rw in run_cells(tw):
        o += ["\t\t\t" + button(name, x, -RUN_Y, rw, RUN_H),
              "\t\t\t" + centred(x, -RUN_Y, rw, RUN_H, 13, BODY, key=key, extra='justify="center" upper_case="true"')]
    o.append("\t\t</rect>")
    # C1: the work-and-roles row in the run picker's place: four role toggles (lit when on) and Call to work / End work
    o.append('\t\t<rect depth="1" visible="{workpicking}">')
    for k, (name, key, binding) in enumerate(ROLE_BUTTONS):
        x = 24 + k * (ROLE_W + 6)
        o += ["\t\t\t" + button(name, x, -RUN_Y, ROLE_W, RUN_H),
              "\t\t\t" + centred(x, -RUN_Y, ROLE_W, RUN_H, 13, "{%s}" % binding, key=key, extra='justify="center" upper_case="true"')]
    wx = 24 + len(ROLE_BUTTONS) * (ROLE_W + 6)
    ww = tw - len(ROLE_BUTTONS) * (ROLE_W + 6)
    o += ["\t\t\t" + button("btnWork", wx, -RUN_Y, ww, RUN_H),
          "\t\t\t" + centred(wx, -RUN_Y, ww, RUN_H, 13, "{workcolor}", text="{worklabel}", extra='justify="center" upper_case="true"'),
          "\t\t</rect>",
          "\t\t" + label(24, -(RUN_Y + 2), tw, 32, 15, BODY, text="{message}", extra='visible="{msgvisible}"'),
          "\t</rect>"]
    return o


def run_cells(tw):
    """The run picker's buttons across tw: (name, key, x, width) by RUNS' weights, RUN_GAP apart, the last one to the edge."""
    avail = tw - (len(RUNS) - 1) * RUN_GAP
    total = sum(wt for _n, _k, wt in RUNS)
    cells, x = [], 24
    for k, (name, key, wt) in enumerate(RUNS):
        w = (24 + tw - x) if k == len(RUNS) - 1 else int(round(avail * wt / float(total)))
        cells.append((name, key, x, w))
        x += w + RUN_GAP
    return cells


def outpost_detail():
    tw = DET_W - 48
    o = ['<rect depth="1" visible="{# opselvisible ? \'false\' : \'true\' }">',
         "\t" + label(24, -16, tw, 44, 38, TITLE, key="scUiOutposts", extra='upper_case="true"'),
         "\t" + label(24, -70, tw, 70, 20, DIM, key="scUiOpSelectHint")]
    for j, key in enumerate(HOW):
        o.append("\t" + label(24, -(150 + j * 30), tw, 24, 16, BODY, key=key))
    o += ["\t" + label(24, -262, tw, 24, 22, TITLE, key="scUiPerks", extra='upper_case="true"'),
          "\t" + plate("scui_divider", 24, -287, tw, 3, depth=1),
          "\t" + label(24, -298, tw, 84, 16, GOOD, text="{opperks}"),
          "</rect>",
          '<rect depth="1" visible="{opselvisible}">',
          "\t" + label(24, -12, tw, 46, 40, TITLE, text="{opname}", extra='upper_case="true"'),
          "\t" + icon("{opicon}", 36, -72, 24),
          "\t" + label(54, -61, tw - 40, 24, 20, GOLD, text="{opsub}"),
          "\t" + plate("scui_portrait", 24, -92, 176, 176, depth=1),
          "\t" + icon("{opicon}", 112, -180, 96)]
    facts = (("scUiOpState", "opstate", "{opstatecolor}"), ("scUiOpProduces", "opyield", BODY),
             ("scUiOpDistance", "opdist", BODY), ("scUiOpWaiting", "opwaiting", BODY))
    for k, (key, binding, color) in enumerate(facts):
        y = 96 + k * 42
        w = tw - 200 - (132 if k == 0 else 0)          # the first fact shares its row with the mode button
        o += ["\t" + label(224, -y, w, 18, 15, DIM, key=key, extra='upper_case="true"'),
              "\t" + label(224, -(y + 18), w, 22, 18, color, text="{%s}" % binding)]
    o += ["\t" + button("btnOpMode", 24 + tw - 124, -94, 124, 38),
          "\t" + centred(24 + tw - 124, -94, 124, 38, 15, BODY, text="{opmodelabel}", extra='justify="center" upper_case="true"')]
    # the garrison: two posts (a member, an empty post, or the post level 2 unlocks) and the level line
    o += ["\t" + label(24, -262, tw, 24, 22, TITLE, key="scUiGarrison", extra='upper_case="true"'),
          "\t" + plate("scui_divider", 24, -287, tw, 3, depth=1)]
    for n in (1, 2):
        y = STAFF_TOP + (n - 1) * (STAFF_H + STAFF_GAP)
        o += ["\t" + plate("scui_row_thin", 24, -y, tw, STAFF_H, depth=1),
              "\t" + icon("{st%dicon}" % n, 44, -(y + STAFF_H // 2), 20),
              "\t" + label(62, -(y + 4), 200, 22, 17, "{st%dnamecolor}" % n, text="{st%dname}" % n),
              "\t" + label(262, -(y + 5), tw - 290, 20, 16, GOOD, text="{st%dbonus}" % n, extra='justify="right"'),
              '\t<rect depth="1" visible="{st%drecallvisible}">' % n,
              "\t\t" + button("btnStaff%dRecall" % n, 24 + tw - 30, -(y + 2), 26, 24),
              "\t\t" + icon("ui_game_symbol_x", 24 + tw - 17, -(y + 14), 14, depth=4),
              "\t</rect>"]
    y = STAFF_TOP + 2 * (STAFF_H + STAFF_GAP)
    o += ["\t" + plate("scui_row_thin", 24, -y, tw, STAFF_H, depth=1),
          "\t" + icon("ui_game_symbol_hammer", 44, -(y + STAFF_H // 2), 20),
          "\t" + label(62, -(y + 4), 200, 22, 17, BODY, text="{oplevel}"),
          "\t" + label(262, -(y + 5), tw - 250, 20, 16, DIM, text="{opnext}", extra='justify="right"'),
          "</rect>"]
    # the network: every outpost together, shown with or without a selection
    o += [label(24, -(NET_TOP - 30), 240, 24, 22, TITLE, key="scUiNetwork", extra='upper_case="true"'),
          plate("scui_divider", 24, -(NET_TOP - 5), tw, 3, depth=1)]
    # round RD1: the label and value lines sit centered in the row whatever NET_H is (at 28 they were at +4 and +5, as before)
    name_dy, value_dy = (NET_H - 22) // 2 + 1, (NET_H - 20) // 2 + 1
    for i, (sprite, key, binding, color, tip) in enumerate(NETS):
        y = NET_TOP + i * (NET_H + NET_GAP)
        # round RD1: a row with a tooltip binding takes the pointer on its plate (as the specialty row's, round m1t)
        o += [plate("scui_row_thin", 24, -y, tw, NET_H, depth=1, extra=('on_hover="true" tooltip="{%s}"' % tip) if tip else ""),
              icon(sprite, 44, -(y + NET_H // 2), 20),
              label(62, -(y + name_dy), 130, 22, 17, BODY, key=key),
              label(196, -(y + value_dy), tw - 180, 20, 16, ("{%s}" % color) if color else BODY, text="{%s}" % binding,
                    extra='justify="right"')]
    bw = (tw - 3 * 8) // 4
    o += ['<rect depth="1" visible="{opselvisible}">',
          "\t" + label(24, -580, 240, 24, 22, TITLE, key="scUiOrders", extra='upper_case="true"')]
    for k, (name, binding, color, danger) in enumerate(OP_ACTIONS):
        x = 24 + k * (bw + 8)
        o += ["\t" + (button(name, x, -ORDER_Y, bw, ORDER_H, sprite="scui_btn_danger", hover="scui_btn_danger") if danger
                      else button(name, x, -ORDER_Y, bw, ORDER_H)),
              "\t" + centred(x, -ORDER_Y, bw, ORDER_H, 17, color, text="{%s}" % binding, extra='justify="center" upper_case="true"')]
    o += ["</rect>",
          label(24, -(RUN_Y + 2), tw, 32, 15, BODY, text="{opmessage}")]
    return o


def facility_detail():
    """The selected facility (round m1f): its name, a line under it, the icon plate, four facts (caption and colored value),
    the details text, and up to three action buttons with the outcome under them. An empty fact or action slot stays
    hidden by its own {...visible}."""
    tw = DET_W - 48
    o = [label(24, -12, tw, 46, 40, TITLE, text="{facname}", extra='upper_case="true"'),
         icon("{facicon}", 36, -72, 24),
         label(54, -61, tw - 40, 24, 20, GOLD, text="{facsub}"),
         plate("scui_portrait", 24, -92, 176, 176, depth=1),
         icon("{facicon}", 112, -180, 96)]
    for k in range(1, FAC_FACTS + 1):
        y = 96 + (k - 1) * 42
        o += ['<rect depth="1" pos="0,0" width="%d" height="%d" visible="{facfact%dvisible}">' % (DET_W, PAN_H, k),
              "\t" + label(224, -y, tw - 200, 18, 15, DIM, text="{facfact%dlabel}" % k, extra='upper_case="true"'),
              "\t" + label(224, -(y + 18), tw - 200, 22, 18, "{facfact%dcolor}" % k, text="{facfact%d}" % k),
              "</rect>"]
    o += [label(24, -290, tw, 24, 22, TITLE, key="scUiFacDetails", extra='upper_case="true"'),
          plate("scui_divider", 24, -315, tw, 3, depth=1),
          label(24, -FAC_ABOUT_Y, tw, FAC_ABOUT_H, 16, BODY, text="{facabout}"),
          '<rect depth="1" pos="0,0" width="%d" height="%d" visible="{facactionsvisible}">' % (DET_W, PAN_H),
          "\t" + label(24, -580, 240, 24, 22, TITLE, key="scUiOrders", extra='upper_case="true"'),
          "</rect>",
          # round BX1: Edit area (XUiC_ScCommunity.OnFacilityArea opens XUiC_ScFacilityArea)
          '<rect depth="1" pos="0,0" width="%d" height="%d" visible="{facareavisible}">' % (DET_W, PAN_H),
          "\t" + button("btnFacArea", 24 + tw - FAC_AREA_W, -FAC_AREA_Y, FAC_AREA_W, FAC_AREA_H, extra='tooltip="{facareatip}"'),
          # review fix 11: dim without Owner access (facareacolor), as the Owner-access actions' facdo<k>color
          "\t" + centred(24 + tw - FAC_AREA_W, -FAC_AREA_Y, FAC_AREA_W, FAC_AREA_H, 13, "{facareacolor}", key="scUiFacEditArea",
                         extra='justify="center" upper_case="true"'),
          "</rect>"]
    bw = (tw - 8 * (FAC_ACTIONS - 1)) // FAC_ACTIONS
    for k in range(1, FAC_ACTIONS + 1):
        x = 24 + (k - 1) * (bw + 8)
        o += ['<rect depth="1" pos="0,0" width="%d" height="%d" visible="{facdo%dvisible}">' % (DET_W, PAN_H, k),
              "\t" + button("btnFacDo%d" % k, x, -ORDER_Y, bw, ORDER_H),
              "\t" + centred(x, -ORDER_Y, bw, ORDER_H, 17, "{facdo%dcolor}" % k, text="{facdo%dlabel}" % k,
                             extra='justify="center" upper_case="true"'),
              "</rect>"]
    o.append(label(24, -(RUN_Y + 2), tw, 32, 15, BODY, text="{facmessage}"))
    return o


def enclave_detail():
    """Round en1: the selected enclave - its name, its kind and size under it, the icon plate, four facts (standing, the next level,
    where, a request or favor), the standing bar with its points (a hostile group: a line instead), what the level means and their
    benefit, and Mark on map / Remove map mark (btnEncMark) with its outcome under it. With none known: the name is the tab's and the
    text says what will show."""
    tw = DET_W - 48
    o = [label(24, -12, tw, 46, 40, TITLE, text="{encselname}", extra='upper_case="true"'),
         icon("{encselicon}", 36, -72, 24),
         label(54, -61, tw - 40, 24, 20, GOLD, text="{encselsub}"),
         plate("scui_portrait", 24, -92, 176, 176, depth=1),
         icon("{encselicon}", 112, -180, 96)]
    for k in range(1, ENC_FACTS + 1):
        y = 96 + (k - 1) * 42
        o += ['<rect depth="1" pos="0,0" width="%d" height="%d" visible="{encselvisible}">' % (DET_W, PAN_H),
              "\t" + label(224, -y, tw - 200, 18, 15, DIM, text="{encselfact%dlabel}" % k, extra='upper_case="true"'),
              "\t" + label(224, -(y + 18), tw - 200, 22, 18, "{encselfact%dcolor}" % k, text="{encselfact%d}" % k),
              "</rect>"]
    o += [label(24, -290, tw, 24, 22, TITLE, key="scUiEncStandingHead", extra='upper_case="true"'),
          plate("scui_divider", 24, -315, tw, 3, depth=1),
          '<rect depth="1" pos="0,0" width="%d" height="%d" visible="{encselbarvisible}">' % (DET_W, PAN_H)]
    o += ["\t" + line for line in bar(24, -330, tw, 20, "scui_fill_skill", "encselfill")]
    o += ["\t" + label(24, -356, tw, 24, 18, BODY, text="{encselpoints}"),
          "</rect>",
          '<rect depth="1" pos="0,0" width="%d" height="%d" visible="{encselnobarvisible}">' % (DET_W, PAN_H),
          "\t" + label(24, -334, tw, 44, 18, DANGER_TEXT, text="{encselnobar}"),
          "</rect>",
          label(24, -ENC_ABOUT_Y, tw, ENC_ABOUT_H, 16, BODY, text="{encselabout}"),
          '<rect depth="1" pos="0,0" width="%d" height="%d" visible="{encselvisible}">' % (DET_W, PAN_H),
          "\t" + label(24, -580, 240, 24, 22, TITLE, key="scUiOrders", extra='upper_case="true"'),
          "\t" + button("btnEncMark", 24, -ORDER_Y, ENC_MARK_W, ORDER_H),
          "\t" + centred(24, -ORDER_Y, ENC_MARK_W, ORDER_H, 17, BODY, text="{encmarklabel}", extra='justify="center" upper_case="true"'),
          "</rect>",
          label(24, -(RUN_Y + 2), tw, 32, 15, BODY, text="{encmessage}")]
    return o


def detail():
    o = ['<rect depth="1" name="detailPanel" pos="%d,-%d" width="%d" height="%d" visible="{hascommunity}">' % (DET_X, PAN_Y, DET_W, PAN_H),
         "\t" + plate("scui_window", 0, 0, DET_W, PAN_H),
         '\t<rect depth="0" name="memberDetail" pos="0,0" width="%d" height="%d" visible="{tabmembers}">' % (DET_W, PAN_H)]
    o += ["\t" + line for line in member_detail()]
    o += ["\t</rect>",
          '\t<rect depth="0" name="outpostDetail" pos="0,0" width="%d" height="%d" visible="{taboutposts}">' % (DET_W, PAN_H)]
    o += ["\t\t" + line.replace("\n", "\n\t\t") for line in outpost_detail()]
    o += ["\t</rect>",
          '\t<rect depth="0" name="facilityDetail" pos="0,0" width="%d" height="%d" visible="{tabfacilities}">' % (DET_W, PAN_H)]
    o += ["\t\t" + line.replace("\n", "\n\t\t") for line in facility_detail()]
    o += ["\t</rect>",
          '\t<rect depth="0" name="enclaveDetail" pos="0,0" width="%d" height="%d" visible="{tabenclaves}">' % (DET_W, PAN_H)]   # round en1
    o += ["\t\t" + line for line in enclave_detail()]
    o += ["\t</rect>", "</rect>"]
    return o


def factors(kind, top, color):
    o = []
    for k in range(1, 5):
        y = top + (k - 1) * (FACTOR_H + FACTOR_GAP)
        o += ['\t<rect depth="1" visible="{%s%dvisible}">' % (kind, k),
              "\t\t" + label(20, -(y + 3), 70, 30, 26, color, text="{%s%dvalue}" % (kind, k)),
              "\t\t" + icon("{%s%dicon}" % (kind, k), 108, -(y + FACTOR_H // 2), 26),
              "\t\t" + label(130, -(y + 7), MOR_W - 150, 24, 19, BODY, text="{%s%dlabel}" % (kind, k)),
              "\t</rect>"]
    return o


def morale():
    """The morale panel. Round MP7 (part U): its content is a view ({showmorale}) the players list ({showplayers}) swaps with."""
    w = MOR_W - 40
    o = ['<rect depth="1" name="moralePanel" pos="%d,-%d" width="%d" height="%d" visible="{hascommunity}">' % (MOR_X, PAN_Y, MOR_W, PAN_H),
         "\t" + plate("scui_window", 0, 0, MOR_W, PAN_H),
         '\t<rect depth="0" name="moraleView" pos="0,0" width="%d" height="%d" visible="{showmorale}">' % (MOR_W, PAN_H),
         "\t" + label(20, -14, w, 34, 28, TITLE, key="scUiMorale", extra='upper_case="true"'),
         "\t" + label(20, -56, 136, 76, 72, TITLE, text="{morale}", extra='justify="right"'),
         "\t" + label(162, -86, 90, 36, 30, DIM, text="/ 100"),
         "\t" + label(MOR_W - 228, -76, 208, 44, 36, "{moralewordcolor}", text="{moraleword}", extra='justify="right"')]
    o += ["\t" + b for b in bar(20, -146, w, 22, "{moralefillsprite}", "moralefill")]
    o += ["\t" + label(20, -184, w, 24, 19, DIM, key="scUiAffecting"),
          "\t" + plate("scui_divider", 20, -210, w, 3, depth=1),
          "\t" + label(20, -222, w, 26, 22, GOOD, key="scUiHelping", extra='upper_case="true"')]
    o += factors("help", 252, GOOD)
    o.append("\t" + label(20, -414, w, 26, 22, BAD, key="scUiHurting", extra='upper_case="true"'))
    o += factors("hurt", 444, BAD)
    o += ['\t<rect depth="1" visible="{bedscallvisible}">',
          "\t\t" + plate("scui_btn_danger", 20, -606, w, 78, depth=1),
          "\t\t" + icon("ui_game_symbol_map_bed", 58, -645, 40),
          "\t\t" + label(92, -618, w - 90, 26, 21, DANGER_TEXT, text="{bedscalltitle}"),
          "\t\t" + label(92, -648, w - 90, 22, 16, BODY, text="{bedscallhint}"),
          "\t</rect>"]
    # round MP7 (part U): the morale view's lines one tab in (its rect opened above), then the players view; round IN4: and the Influence view
    o = (o[:3] + ["\t" + line for line in o[3:]] + ["\t</rect>"] + ["\t" + line for line in players()]
         + ["\t" + line for line in influence_view()] + ["</rect>"])
    return o


def influence_view(name="influenceView"):
    """Round IN4: the Influence view - the morale panel's content while {showinfluence} (and the no-community page's right panel): the
    title and SC's Influence icon, the balance and what it is ({infnote}: yours / the shared pool / held until a community), the last
    INF_ROWS changes newest first (the amount in its color, the reason), the prices, how to earn (one line each) and tomorrow's stipend.
    Every line is one label that clamps (a long translation ends in "..." rather than shrinking). name: the morale panel's copy is
    influenceView, the no-community page's influenceViewNc (round IN4 review: one name per element in the window)."""
    w = MOR_W - 40
    o = ['<rect depth="0" name="%s" pos="0,0" width="%d" height="%d" visible="{showinfluence}">' % (name, MOR_W, PAN_H),
         "\t" + label(20, -14, w - 50, 34, 28, TITLE, key="scIn4Title", extra='upper_case="true"'),
         "\t" + icon("scui_influence", MOR_W - 40, -31, 30),
         "\t" + icon("scui_influence", 44, -82, 44),
         "\t" + label(78, -56, w - 58, 56, 48, GOLD, text="{infbalance}", extra=NAME_CLAMP),
         "\t" + label(20, -110, w, 38, 15, BODY, text="{infnote}"),
         "\t" + label(20, -(INF_ROW_TOP - 28), w - 150, 20, 17, TITLE, key="scIn4Recent", extra='upper_case="true"'),
         "\t" + label(20 + w - 150, -(INF_ROW_TOP - 26), 150, 18, 13, DIM, key="scIn4Session", extra='justify="right"'),
         "\t" + plate("scui_divider", 20, -(INF_ROW_TOP - 6), w, 2, depth=1),
         "\t" + label(20, -INF_ROW_TOP, w, 40, 15, DIM, text="{infnorows}")]
    for k in range(1, INF_ROWS + 1):
        y = INF_ROW_TOP + (k - 1) * INF_ROW_H
        o += ['\t<rect depth="0" pos="0,0" width="%d" height="%d" visible="{infrow%dvisible}">' % (MOR_W, PAN_H, k),
              "\t\t" + label(20, -y, 56, 20, 15, "{infrow%dcolor}" % k, text="{infrow%ddelta}" % k, extra='justify="right"'),
              "\t\t" + label(86, -y, w - 66, 20, 15, BODY, text="{infrow%dtext}" % k, extra=NAME_CLAMP),
              "\t</rect>"]
    o += ["\t" + label(20, -INF_PRICE_TOP, w, 20, 17, TITLE, key="scIn4Prices", extra='upper_case="true"'),
          "\t" + plate("scui_divider", 20, -(INF_PRICE_TOP + 22), w, 2, depth=1)]
    for k in range(1, INF_PRICES + 1):
        o.append("\t" + label(20, -(INF_PRICE_TOP + 28 + (k - 1) * INF_LINE_H), w, 18, 14, BODY, text="{infprice%d}" % k, extra=NAME_CLAMP))
    o += ["\t" + label(20, -INF_EARN_TOP, w, 20, 17, TITLE, key="scIn4Earn", extra='upper_case="true"'),
          "\t" + plate("scui_divider", 20, -(INF_EARN_TOP + 22), w, 2, depth=1)]
    for k in range(1, INF_EARNS + 1):
        o.append("\t" + label(20, -(INF_EARN_TOP + 28 + (k - 1) * INF_LINE_H), w, 18, 14, "{infearn%dcolor}" % k, text="{infearn%d}" % k,
                               extra=NAME_CLAMP))
    o += ["\t" + label(20, -INF_STIPEND_Y, w, 40, 15, GOLD, text="{infstipend}"),
          "</rect>"]
    return o


def players():
    """Round MP7 (part U): the players list in the morale panel - the count, the player's own role, PL_ROWS rows (an online dot,
    the name, the role and offline), how many more, and Leave community (two presses) with the answer under it. Round MP7 (review
    U): m1 - Showing X of Y and a pager (btnPlPrev / btnPlNext) in place of "+N more"."""
    w = MOR_W - 40
    o = ['<rect depth="0" name="playersView" pos="0,0" width="%d" height="%d" visible="{showplayers}">' % (MOR_W, PAN_H),
         "\t" + label(20, -14, w - 70, 34, 28, TITLE, key="scUiPlTitle", extra='upper_case="true"'),
         "\t" + label(MOR_W - 90, -18, 70, 30, 26, GOLD, text="{playercount}", extra='justify="right"'),
         "\t" + label(20, -54, w, PL_YOU_H, 16, GOLD, text="{playersyou}"),
         "\t" + wheel_catcher("plWheel", 0, PL_WHEEL_TOP, MOR_W, PL_WHEEL_BOTTOM - PL_WHEEL_TOP)]     # round UW1, fix round 1
    for k in range(1, PL_ROWS + 1):
        y = PL_TOP + (k - 1) * (PL_ROW_H + PL_ROW_GAP)
        o += ['\t<rect depth="0" pos="0,0" width="%d" height="%d" visible="{pl%dvisible}">' % (MOR_W, PAN_H, k),
              "\t\t" + plate("scui_row_thin", 20, -y, w, PL_ROW_H, depth=1),
              '\t\t<sprite depth="3" sprite="ui_game_symbol_player" pos="%d,%d" width="20" height="20" pivot="center" color="{pl%ddotcolor}"/>'
              % (40, -(y + PL_ROW_H // 2), k),
              "\t\t" + label(60, -(y + 8), w - 210, 24, 19, "{pl%dnamecolor}" % k, text="{pl%dname}" % k),
              "\t\t" + label(20 + w - 160, -(y + 10), 148, 22, 15, DIM, text="{pl%drole}" % k, extra='justify="right"'),
              "\t</rect>"]
    fy = PL_TOP + PL_ROWS * (PL_ROW_H + PL_ROW_GAP) + 4
    o += ["\t" + label(20, -(fy + 6), w - PAGER_W, 22, 16, DIM, text="{plshowingtext}")]
    o += ["\t" + line for line in pager("Pl", 20 + w, fy, 34, MOR_W, "plpagevisible", wheel=True)]
    o += ['\t<rect depth="0" pos="0,0" width="%d" height="%d" visible="{leavecommunityvisible}">' % (MOR_W, PAN_H),
          "\t\t" + button("btnLeaveCommunity", 20, -LEAVE_Y, w, LEAVE_H, sprite="scui_btn_danger", hover="scui_btn_danger"),
          "\t\t" + centred(20, -LEAVE_Y, w, LEAVE_H, 18, DANGER_TEXT, text="{leavecommunitylabel}", extra='justify="center" upper_case="true"'),
          "\t</rect>",
          # round db1: Disband community, the owner's, in Leave's place (an owner never has Leave); its hint is {playersmessage}
          '\t<rect depth="0" pos="0,0" width="%d" height="%d" visible="{disbandcommunityvisible}">' % (MOR_W, PAN_H),
          "\t\t" + button("btnDisbandCommunity", 20, -LEAVE_Y, w, LEAVE_H, sprite="scui_btn_danger", hover="scui_btn_danger"),
          "\t\t" + centred(20, -LEAVE_Y, w, LEAVE_H, 18, DANGER_TEXT, text="{disbandcommunitylabel}", extra='justify="center" upper_case="true"'),
          "\t</rect>",
          "\t" + label(20, -(LEAVE_Y + LEAVE_H + 8), w, 44, 15, BODY, text="{playersmessage}"),
          "</rect>"]
    return o


def pager(name, right, y, h, panel_w, visible, wheel=False):
    """Round MP7 (review U): m1, m2 - Prev / Next at a list's right edge (the member list's pager: 38 wide, 8 apart), shown while the
    list has more than one page. Round UW1: wheel - the buttons pass the wheel to their list (on_scroll)."""
    extra = WHEEL if wheel else ""
    return ['<rect depth="2" pos="0,0" width="%d" height="%d" visible="{%s}">' % (panel_w, PAN_H, visible),
            "\t" + button("btn%sPrev" % name, right - 84, -y, 38, h, extra=extra),
            "\t" + icon("ui_game_symbol_arrow_left", right - 65, -(y + h // 2), 18, depth=4),
            "\t" + button("btn%sNext" % name, right - 38, -y, 38, h, extra=extra),
            "\t" + icon("ui_game_symbol_arrow_right", right - 19, -(y + h // 2), 18, depth=4),
            "</rect>"]


def nc_row(prefix, k, x, y, w, panel_w):
    """Round MP7 (part U): one row of the no-community page - a over b (right, in its colour) and c under them."""
    return ['<rect depth="0" pos="0,0" width="%d" height="%d" visible="{%s%dvisible}">' % (panel_w, PAN_H, prefix, k),
            "\t" + plate("scui_row_thin", x, -y, w, NC_ROW_H, depth=1),
            "\t" + label(x + 12, -(y + 6), w - 190, 24, 20, TITLE, text="{%s%da}" % (prefix, k)),
            "\t" + label(x + w - 176, -(y + 8), 164, 22, 17, "{%s%dcolor}" % (prefix, k), text="{%s%db}" % (prefix, k), extra='justify="right"'),
            "\t" + label(x + 12, -(y + 32), w - 24, 20, 15, DIM, text="{%s%dc}" % (prefix, k)),
            "</rect>"]


def nocommunity():
    """Round MP7 (part U): the no-community page in place of the three panels, for a player with only their own relations
    (PerPlayer/PerParty): how to start one and how to join one in this mode, what they can do now and that it carries over; the
    enclaves they know with their standing; their favors and enclave requests."""
    w = MEM_W - 40
    o = ['<rect depth="0" name="noCommunityPage" pos="0,0" width="%d" height="%d" visible="{nocommunity}">' % (WIN_W, WIN_H),
         '\t<rect depth="1" name="ncInfoPanel" pos="%d,-%d" width="%d" height="%d">' % (MEM_X, PAN_Y, MEM_W, PAN_H),
         "\t\t" + plate("scui_window", 0, 0, MEM_W, PAN_H),
         "\t\t" + icon("ui_game_symbol_players", 38, -32, 30),
         "\t\t" + label(64, -14, w - 44, 34, 28, TITLE, key="scUiNcTitle", extra='upper_case="true"'),
         "\t\t" + label(20, -60, w, 66, 17, BODY, key="scUiNcWhy"),
         "\t\t" + plate("scui_divider", 20, -134, w, 3, depth=1),
         "\t\t" + icon("ui_game_symbol_map_cabin", 38, -164, 26),
         "\t\t" + label(64, -150, w - 44, 26, 21, GOLD, key="scUiNcStartTitle", extra='upper_case="true"'),
         "\t\t" + label(64, -180, w - 44, 66, 16, BODY, key="scUiNcStart"),
         "\t\t" + icon("{ncjoinicon}", 38, -264, 26),      # allies (PerPlayer) or a party (PerParty)
         "\t\t" + label(64, -250, w - 44, 26, 21, GOLD, key="scUiNcJoinTitle", extra='upper_case="true"'),
         "\t\t" + label(64, -280, w - 44, 66, 16, BODY, text="{ncjoin}"),
         "\t\t" + plate("scui_divider", 20, -356, w, 3, depth=1),
         "\t\t" + label(20, -368, w, 26, 21, TITLE, key="scUiNcNow", extra='upper_case="true"')]
    for k, (sprite, key) in enumerate(NC_NOW):
        y = 404 + k * 48
        o += ["\t\t" + icon(sprite, 38, -(y + 14), 24),
              "\t\t" + label(64, -y, w - 44, 44, 16, BODY, key=key)]
    o += ["\t\t" + label(20, -(404 + len(NC_NOW) * 48 + 6), w, 120, 16, GOLD, key="scUiNcKeep"),
          "\t</rect>"]
    tw = DET_W - 48
    o += ['\t<rect depth="1" name="ncEnclavePanel" pos="%d,-%d" width="%d" height="%d">' % (DET_X, PAN_Y, DET_W, PAN_H),
          "\t\t" + plate("scui_window", 0, 0, DET_W, PAN_H),
          "\t\t" + label(24, -14, tw, 34, 28, TITLE, key="scUiNcEnclaves", extra='upper_case="true"'),
          "\t\t" + label(24, -54, tw, 22, 17, DIM, text="{ncencsummary}"),
          "\t\t" + wheel_catcher("ncEncWheel", 0, NC_ENC_WHEEL_TOP, DET_W, PAN_H - NC_ENC_WHEEL_TOP)]     # round UW1
    # round en1: the ENCLAVES tab's rows (bar, kind and size, badge; a click marks the enclave on the map), six to a page
    for k in range(1, ENC_ROWS + 1):
        y = NC_ENC_TOP + (k - 1) * (ENC_ROW_H + ENC_ROW_GAP)
        o += ["\t\t" + line for line in enc_row("ncenc", "NcEnc", k, 24, y, tw, DET_W, 220)]
    ey = NC_ENC_TOP + ENC_ROWS * (ENC_ROW_H + ENC_ROW_GAP)
    o += ['\t\t<rect depth="0" pos="0,0" width="%d" height="%d" visible="{ncencempty}">' % (DET_W, PAN_H),
          "\t\t\t" + label(24, -(NC_ENC_TOP + 6), tw, 120, 18, BODY, key="scUiNcEncNone"),
          "\t\t</rect>",
          # round MP7 (review U): m2 - Showing X of Y and a pager in place of "+N more"
          "\t\t" + label(24, -(ey + 4), tw - PAGER_W, 22, 17, DIM, text="{ncencshowing}")]
    o += ["\t\t" + line for line in pager("NcEnc", 24 + tw, ey, 30, DET_W, "ncencpagevisible", wheel=True)]
    o += ["\t\t" + label(24, -(ey + 36), tw, 60, 16, DIM, key="scUiNcEncNote"),
          "\t</rect>"]
    w = MOR_W - 40
    o += ['\t<rect depth="1" name="ncFavourPanel" pos="%d,-%d" width="%d" height="%d">' % (MOR_X, PAN_Y, MOR_W, PAN_H),
          "\t\t" + plate("scui_window", 0, 0, MOR_W, PAN_H)]
    o += ["\t\t" + line for line in influence_view("influenceViewNc")]   # round IN4: the Influence view in the favors' place ({showinfluence})
    fav_at = len(o)
    o += ["\t\t" + label(20, -14, w, 34, 28, TITLE, key="scUiNcFavours", extra='upper_case="true"'),
          # round UW1, fix round 1: the favors' and the requests' catchers
          "\t\t" + wheel_catcher("ncFavWheel", 0, NC_FAV_WHEEL_TOP, MOR_W, NC_FAV_WHEEL_BOTTOM - NC_FAV_WHEEL_TOP),
          "\t\t" + wheel_catcher("ncReqWheel", 0, NC_REQ_WHEEL_TOP, MOR_W, NC_REQ_WHEEL_BOTTOM - NC_REQ_WHEEL_TOP)]
    for k in range(1, NC_FAV_ROWS + 1):
        y = NC_FAV_TOP + (k - 1) * (NC_ROW_H + NC_ROW_GAP)
        o += ["\t\t" + line for line in nc_row("ncfav", k, 20, y, w, MOR_W)]
    fy = NC_FAV_TOP + NC_FAV_ROWS * (NC_ROW_H + NC_ROW_GAP)
    o += ['\t\t<rect depth="0" pos="0,0" width="%d" height="%d" visible="{ncfavempty}">' % (MOR_W, PAN_H),
          "\t\t\t" + label(20, -(NC_FAV_TOP + 6), w, 90, 17, BODY, key="scUiNcFavNone"),
          "\t\t</rect>",
          "\t\t" + label(20, -(fy + 3), w - PAGER_W, 22, 16, DIM, text="{ncfavshowing}")]
    o += ["\t\t" + line for line in pager("NcFav", 20 + w, fy, 28, MOR_W, "ncfavpagevisible", wheel=True)]
    o += ["\t\t" + label(20, -(NC_REQ_TOP - 38), w, 26, 22, TITLE, key="scUiNcRequests", extra='upper_case="true"'),
          "\t\t" + plate("scui_divider", 20, -(NC_REQ_TOP - 10), w, 3, depth=1)]
    for k in range(1, NC_REQ_ROWS + 1):
        y = NC_REQ_TOP + (k - 1) * (NC_ROW_H + NC_ROW_GAP)
        o += ["\t\t" + line for line in nc_row("ncreq", k, 20, y, w, MOR_W)]
    ry = NC_REQ_TOP + NC_REQ_ROWS * (NC_ROW_H + NC_ROW_GAP)
    o += ['\t\t<rect depth="0" pos="0,0" width="%d" height="%d" visible="{ncreqempty}">' % (MOR_W, PAN_H),
          "\t\t\t" + label(20, -(NC_REQ_TOP + 6), w, 60, 17, BODY, key="scUiNcReqNone"),
          "\t\t</rect>",
          "\t\t" + label(20, -(ry + 2), w - PAGER_W, 22, 16, DIM, text="{ncreqshowing}")]
    o += ["\t\t" + line for line in pager("NcReq", 20 + w, ry, 26, MOR_W, "ncreqpagevisible", wheel=True)]
    o += ["\t\t" + label(20, -(ry + 30), w, 40, 15, DIM, key="scUiNcFavNote")]
    # round IN4: the favors and requests in a wrapper the Influence view hides ({ncfavview}); depth 0, so every depth inside is as before
    o = (o[:fav_at] + ['\t\t<rect depth="0" name="ncFavourView" pos="0,0" width="%d" height="%d" visible="{ncfavview}">' % (MOR_W, PAN_H)]
         + ["\t" + line for line in o[fav_at:]] + ["\t\t</rect>", "\t</rect>", "</rect>"])
    return o


def guide_scrollbar():
    """Round gd1: the guide text's scroll bar (AshfallUI's narrow inset one; vanilla_bar below for vanilla's look)."""
    return ('<defaultscrollbar pos="%d,0" barheight="%d" thumbheight="%d" ash_narrow="true" ash_inset="true" ash_track_idle="0,0,0,0"/>'
            % (GC_W - 48 - GUIDE_BAR_W, GUIDE_TEXT_H, GUIDE_TEXT_H - 8))


def guide_scrollbar_vanilla():
    return ('<defaultscrollbar pos="%d,0" barheight="%d" thumbheight="%d" thumb_color_hover="[hoverColor]" thumb_color_active="[white]" '
            'thumb_color_inactive="[darkGrey]" border_color_active="[black]" border_color_inactive="[black]" '
            'background_color_active="[mediumGrey]" background_color_inactive="[mediumGrey]"/>' % (GC_W - 48 - GUIDE_BAR_W, GUIDE_TEXT_H, GUIDE_TEXT_H - 8))


def guide_page():
    """Round gd1: the Community Guide's page over the window's body ({showguide}) - the topics on the left (GUIDE_ROWS rows, a pager), the
    selected topic's title and text on the right. The text is one label (overflow resizeheight) in vanilla's scroll pattern: the rect takes
    the wheel (on_scroll), its defaultscrollbar is found by the scrollview as a sibling (its scrollbarthumb sprite: without one 3.3+'s
    in-game UI never loads), and the scrollview's depth (8, inside rects at 1) puts its panel over the window's own."""
    tw = GL_W - 40
    o = ['<rect depth="0" name="guidePage" pos="0,0" width="%d" height="%d" visible="{showguide}">' % (WIN_W, WIN_H),
         '\t<rect depth="1" name="guideTopics" pos="%d,-%d" width="%d" height="%d">' % (M, GUIDE_TOP, GL_W, GUIDE_H),
         "\t\t" + plate("scui_window", 0, 0, GL_W, GUIDE_H),
         "\t\t" + icon("ui_game_symbol_book", 38, -31, 28),
         "\t\t" + label(64, -14, tw - 44, 34, 28, TITLE, key="scUiGuideTitle", extra='upper_case="true" ' + NAME_CLAMP),
         "\t\t" + label(20, -52, tw, 20, 15, DIM, key="scUiGuideHint", extra=NAME_CLAMP),
         "\t\t" + wheel_catcher("guideTopicWheel", 0, GUIDE_WHEEL_TOP, GL_W, GUIDE_H - GUIDE_WHEEL_TOP)]     # round UW1
    sx, sw = 20 + GUIDE_SUB_IN, tw - GUIDE_SUB_IN                 # round FB1: a sub-tab's row, indented
    for k in range(1, GUIDE_ROWS + 1):
        y = GUIDE_ROW_TOP + (k - 1) * (GUIDE_ROW_H + GUIDE_ROW_GAP)
        o += ['\t\t<rect depth="0" pos="0,0" width="%d" height="%d" visible="{guidetopic%dvisible}">' % (GL_W, GUIDE_H, k),
              # round FB1: the row as a topic (a topic with sub-tabs draws the arrow and its title stops short of it) ...
              '\t\t\t<rect depth="0" pos="0,0" width="%d" height="%d" visible="{guidetopic%dtop}">' % (GL_W, GUIDE_H, k),
              "\t\t\t\t" + button("btnGuideTopic%d" % k, 20, -y, tw, GUIDE_ROW_H, sprite="scui_row", hover="scui_row_hover",
                                     extra=WHEEL),
              '\t\t\t\t<rect depth="0" pos="0,0" width="%d" height="%d" visible="{guidetopic%dselected}">' % (GL_W, GUIDE_H, k),
              "\t\t\t\t\t" + plate("scui_row_selected", 20, -y, tw, GUIDE_ROW_H, depth=3),
              "\t\t\t\t</rect>",
              '\t\t\t\t<rect depth="0" pos="0,0" width="%d" height="%d" visible="{guidetopic%dmarked}">' % (GL_W, GUIDE_H, k),
              "\t\t\t\t\t" + plate("scui_row_hover", 20, -y, tw, GUIDE_ROW_H, depth=3),
              "\t\t\t\t</rect>",
              '\t\t\t\t<rect depth="0" pos="0,0" width="%d" height="%d" visible="{guidetopic%dplain}">' % (GL_W, GUIDE_H, k),
              "\t\t\t\t\t" + centred(34, -y, tw - 28, GUIDE_ROW_H, 18, TITLE, text="{guidetopic%d}" % k, extra=NAME_CLAMP),
              "\t\t\t\t</rect>",
              '\t\t\t\t<rect depth="0" pos="0,0" width="%d" height="%d" visible="{guidetopic%dtabbed}">' % (GL_W, GUIDE_H, k),
              "\t\t\t\t\t" + centred(34, -y, tw - 28 - GUIDE_ARROW_ROOM, GUIDE_ROW_H, 18, TITLE, text="{guidetopic%d}" % k,
                                      extra=NAME_CLAMP),
              "\t\t\t\t\t" + icon(GUIDE_ARROW_SPRITE, 20 + tw - GUIDE_ARROW_ROOM // 2 - 4, -(y + GUIDE_ROW_H // 2), GUIDE_ARROW,
                                   depth=4, extra='rotation="{guidetopic%darrowrot}"' % k),
              "\t\t\t\t</rect>",
              "\t\t\t</rect>",
              # ... or as a sub-tab of the open topic, right under it
              '\t\t\t<rect depth="0" pos="0,0" width="%d" height="%d" visible="{guidetopic%dsub}">' % (GL_W, GUIDE_H, k),
              "\t\t\t\t" + button("btnGuideSub%d" % k, sx, -y, sw, GUIDE_ROW_H, sprite="scui_row", hover="scui_row_hover",
                                     extra=WHEEL),
              '\t\t\t\t<rect depth="0" pos="0,0" width="%d" height="%d" visible="{guidetopic%dselected}">' % (GL_W, GUIDE_H, k),
              "\t\t\t\t\t" + plate("scui_row_selected", sx, -y, sw, GUIDE_ROW_H, depth=3),
              "\t\t\t\t</rect>",
              "\t\t\t\t" + centred(sx + 14, -y, sw - 28, GUIDE_ROW_H, 17, BODY, text="{guidetopic%d}" % k, extra=NAME_CLAMP),
              "\t\t\t</rect>",
              "\t\t</rect>"]
    fy = GUIDE_ROW_TOP + GUIDE_ROWS * (GUIDE_ROW_H + GUIDE_ROW_GAP)
    o += ["\t\t" + label(20, -(fy + 6), tw - PAGER_W, 22, 16, DIM, text="{guideshowing}")]
    o += ["\t\t" + line for line in pager("Guide", 20 + tw, fy, 30, GL_W, "guidepagevisible", wheel=True)]
    o += ["\t</rect>"]
    cw = GC_W - 48
    o += ['\t<rect depth="1" name="guideContent" pos="%d,-%d" width="%d" height="%d">' % (GC_X, GUIDE_TOP, GC_W, GUIDE_H),
          "\t\t" + plate("scui_window", 0, 0, GC_W, GUIDE_H),
          "\t\t" + label(24, -16, cw, 42, 34, TITLE, text="{guidetopictitle}", extra='upper_case="true" ' + NAME_CLAMP),
          "\t\t" + plate("scui_divider", 24, -(GUIDE_TEXT_TOP - 10), cw, 3, depth=1),
          '\t\t<rect depth="1" name="guideText" pos="24,-%d" width="%d" height="%d" on_scroll="true" on_press="true" snap="false" '
          'gamepad_selectable="false">' % (GUIDE_TEXT_TOP, cw, GUIDE_TEXT_H),
          "\t\t\t" + guide_scrollbar(),
          '\t\t\t<scrollview name="guideScroll" pos="0,0" width="%d" height="%d" depth="8" clippingsoftness="0,10">'
          % (cw - GUIDE_BAR_W - 4, GUIDE_TEXT_H),
          '\t\t\t\t<label depth="1" name="guideBody" pos="0,0" width="%d" height="40" font_size="19" color="%s" text="{guidebody}" '
          'overflow="resizeheight" pivot="topleft" justify="left"/>' % (cw - GUIDE_BAR_W - 16, BODY),
          "\t\t\t</scrollview>",
          "\t\t</rect>",
          "\t</rect>",
          "</rect>"]
    return o


def footer():
    return [plate("scui_row_thin", M, -FOOT_Y, 58, 28, depth=1),
            centred(M, -FOOT_Y, 58, 28, 16, BODY, text="ESC", extra='justify="center"'),
            label(M + 68, -(FOOT_Y + 3), 80, 22, 19, BODY, key="scUiBack"),
            rule(M + 136, -(FOOT_Y + 2), 2, 24),
            label(M + 150, -(FOOT_Y + 3), HINT_W, 22, 17, DIM, key="scUiHint"),
            # round HM1: MOVE HUD PANELS - the Move HUD panels mode (XUiC_ScHudMove); hidden under MothUI's layout ({hudmovevisible})
            '<rect depth="0" pos="0,0" width="%d" height="%d" visible="{hudmovevisible}">' % (WIN_W, WIN_H),
            "	" + button("btnMoveHud", MOVE_X, -FOOT_Y, MOVE_W, 28, extra='tooltip_key="scUiMoveHudTip"'),
            "	" + icon("ui_game_symbol_hand", MOVE_X + 18, -(FOOT_Y + 14), 18, depth=4),
            "	" + centred(MOVE_X + 32, -FOOT_Y, MOVE_W - 38, 28, 15, BODY, key="scUiMoveHud", extra='justify="center" upper_case="true"'),
            "</rect>",
            label(WIN_W - M - MOTTO_W, -(FOOT_Y + 4), MOTTO_W, 22, 16, GOLD, key="scUiMotto", extra='justify="right" upper_case="true"')]


HEADER_H = RES_Y - 10                   # the vanilla look's header bar: the title, the name and the two buttons on it


def window():
    """The window's append as it always was (AshfallUI's look), one line per element at the block's indent."""
    o = ['\t<append xpath="/windows">',
         '\t\t<window name="windowScCommunity" anchor="Center" pos="-%d,%d" width="%d" height="%d" depth="%d" '
         'controller="%s" cursor_area="true">' % (WIN_W // 2, WIN_H // 2, WIN_W, WIN_H, DEPTH, CONTROLLER),
         "\t\t\t" + plate("scui_window", 0, 0, WIN_W, WIN_H)]
    for line in header() + resources() + members() + detail() + morale() + nocommunity() + guide_page() + footer():
        o.append("\t\t\t" + line.replace("\n", "\n\t\t\t"))
    o += ["\t\t</window>", "\t</append>"]
    return "\n".join(o).split("\n")


def build():
    ash = window()
    main = "\t\t\t" + plate("scui_window", 0, 0, WIN_W, WIN_H)
    overrides = {main: vanilla_look.window_plate("\t\t\t", WIN_W, WIN_H) + vanilla_look.header_bar("\t\t\t", WIN_W, HEADER_H)}
    for line in ash:                                        # round gd1: the guide's scroll bar in vanilla's colors
        body = line.lstrip("\t")
        if body == guide_scrollbar():
            overrides[line] = [line[:len(line) - len(body)] + guide_scrollbar_vanilla()]
    van = vanilla_look.vanilla(ash, overrides=overrides)
    o = ['\t<!-- The community window, GENERATED by Tools/generate_community_ui.py - edit that, not this. Opened by',
         '\t     ScCommunity.OpenWindow (ESC menu entry, land claim radial, member dialog). anchor="Center" still',
         '\t     needs pos="-width/2,+height/2": the anchor only sets the pivot. Two looks (round 32b): AshfallUI\'s',
         '\t     scui_* plates when it is loaded, vanilla\'s otherwise (Tools/vanilla_look.py). -->']
    o += vanilla_look.conditional(ash, van)
    return "\n".join(o) + "\n"


def main():
    with io.open(TARGET, "r", encoding="utf-8", newline="") as f:
        text = f.read()
    if "\r\n" in text:
        raise SystemExit("REFUSING: %s has CRLF lines; this generator writes LF like the rest of the file." % TARGET)
    block = BEGIN + "\n" + build() + END + "\n"
    if BEGIN in text and END in text:
        text = text.split(BEGIN)[0] + block + text.split(END)[1].lstrip("\n")
    else:
        found = LEGACY.findall(text)
        if len(found) != 1:
            raise SystemExit("REFUSING: no GENERATED markers and %d hand-authored community window(s) in %s."
                             % (len(found), TARGET))
        text = LEGACY.sub(lambda _m: block, text)
    with io.open(TARGET, "w", encoding="utf-8", newline="") as f:
        f.write(text)
    print("generate_community_ui: wrote windowScCommunity %dx%d, %d member rows, %d outpost rows, %d facility rows, %d enclave rows, %d resources"
          % (WIN_W, WIN_H, ROWS, OP_ROWS, FAC_ROWS, ENC_ROWS, len(RESOURCES)))
    assert ROWS_TOP + ROWS * (ROW_H + ROW_GAP) + 40 <= PAN_H, "member rows run past the panel"
    # round SA1: the safe area strip sits between the last member row and the pager; its button between ORDERS and Work
    assert ROWS_TOP + (ROWS - 1) * (ROW_H + ROW_GAP) + ROW_H + 8 <= SAFE_Y, "the member rows run into the safe area strip"
    assert SAFE_Y + SAFE_H + 4 <= SAFE_COUNT_Y and SAFE_COUNT_Y + 22 + 8 <= MEM_FOOT_Y, "the safe area strip runs into the pager"
    assert MEM_FOOT_Y + 34 <= PAN_H - 4, "the member pager runs past the panel"
    assert MEM_W - 20 - (20 + SAFE_ALL_W + 8) >= 120, "All clear is too narrow for its label"
    assert 24 + ORDERS_LABEL_W + 8 <= SAFE_MEMBER_X, "the member's safe area button overlaps the ORDERS heading"
    assert SAFE_MEMBER_X + SAFE_MEMBER_W + 8 <= 24 + (DET_W - 48) - WORK_MENU_W, "the member's safe area button overlaps Work"
    assert ROWS_TOP + OP_ROWS * (ROW_H + ROW_GAP) + 40 <= PAN_H, "outpost rows run past the panel"
    assert ROWS_TOP + FAC_ROWS * (FAC_ROW_H + FAC_ROW_GAP) + 40 <= PAN_H, "facility rows and their pager run past the panel"
    assert 96 + (FAC_FACTS - 1) * 42 + 40 <= 290, "the facility facts run into the details heading"
    assert FAC_ABOUT_Y + FAC_ABOUT_H <= 580 - 4, "the facility details run into the actions heading"
    # round BX1: Edit area sits on the ORDERS heading's right, above the order buttons and clear of the heading's label (240 wide)
    assert FAC_AREA_Y + FAC_AREA_H <= ORDER_Y - 2, "Edit area runs into the facility order buttons"
    assert FAC_ABOUT_Y + FAC_ABOUT_H <= FAC_AREA_Y - 2, "the facility details run into Edit area"
    assert 24 + 240 + 8 <= 24 + (DET_W - 48) - FAC_AREA_W, "Edit area overlaps the ORDERS heading"
    assert (DET_W - 48 - 8 * (FAC_ACTIONS - 1)) // FAC_ACTIONS >= 140, "a facility action button is too narrow for its label"
    assert STAFF_TOP + 3 * (STAFF_H + STAFF_GAP) <= NET_TOP - 36, "the garrison runs into the network heading"
    assert NET_TOP + len(NETS) * (NET_H + NET_GAP) <= 578, "the network rows run into the orders (heading at 580)"
    assert RUN_Y + RUN_H <= PAN_H - 4, "the orders run past the detail panel"
    assert WORK_MENU_Y + WORK_MENU_H <= ORDER_Y - 2, "the work button runs into the order buttons"
    assert TRAIT_TOP + 3 * (TRAIT_H + TRAIT_GAP) <= WORK_MENU_Y, "the traits run into the work button"
    assert len(ROLE_BUTTONS) * (ROLE_W + 6) + 120 <= DET_W - 48, "no room left for the work button"
    cells = run_cells(DET_W - 48)
    assert cells[-1][2] + cells[-1][3] == 24 + DET_W - 48, "the run picker does not end at the panel's text edge"
    assert min(c[3] for c in cells) >= 44, "a run button is too narrow for a 4-letter label at 13 px"
    assert FOOT_Y + 28 <= WIN_H, "the footer runs past the window"
    # round HM1: MOVE HUD PANELS clears the hint's box and the motto's
    assert M + 150 + HINT_W + 16 <= MOVE_X and MOVE_X + MOVE_W + 16 <= WIN_W - M - MOTTO_W, "MOVE HUD PANELS overlaps the hint or the motto"
    assert HINT_W >= 400, "the footer's hint has under 400 units (its line needs about 340 at 17 px)"
    assert 3 + HEADER_H <= RES_Y - 4, "the vanilla header bar runs into the resources"
    # round MP7 (part U); round IN4 / gd1: the header's row, right to left, never overlaps (the name and title are clamped to NAME_W)
    assert NAME_X + NAME_W + 16 <= GUIDE_X, "the community name runs into GUIDE"
    assert GUIDE_X + GUIDE_W + 12 <= INF_X, "GUIDE runs into the Influence group"
    assert INF_X + INF_W + 12 <= PL_X, "the Influence group runs into the PLAYERS button"
    assert PL_X + PL_BTN_W + 12 <= STORE_X and STORE_X + STORE_W + 12 <= CLOSE_X, "PLAYERS, OPEN STORAGE and X overlap"
    assert NAME_W >= 420, "the community name has under 420 units (THE TJ MORALES RESIDENCE needs about 360 at 22 px)"
    assert GUIDE_W - GUIDE_LABEL_X - 6 >= 120 and INF_W >= 180, "GUIDE (CLOSE GUIDE at 18 px) or the Influence group is too narrow for its words"
    assert GUIDE_ICON_X + GUIDE_ICON // 2 + 4 <= GUIDE_LABEL_X, "GUIDE's label runs into its book icon"
    # round IN4: the Influence view fits its panel
    assert INF_ROW_TOP + INF_ROWS * INF_ROW_H <= INF_PRICE_TOP - 4, "the Influence changes run into the prices"
    assert INF_PRICE_TOP + 28 + INF_PRICES * INF_LINE_H <= INF_EARN_TOP - 4, "the prices run into how to earn"
    assert INF_EARN_TOP + 28 + INF_EARNS * INF_LINE_H <= INF_STIPEND_Y - 4, "how to earn runs into the stipend line"
    assert INF_STIPEND_Y + 40 <= PAN_H - 2, "the stipend line runs past the panel"
    # round gd1: the guide's page
    assert GUIDE_ROW_TOP + GUIDE_ROWS * (GUIDE_ROW_H + GUIDE_ROW_GAP) + 30 <= GUIDE_H - 4, "the guide's topics and their pager run past the panel"
    # round FB1: the arrow sits inside its row, right of the shortened title; a sub-tab's row keeps room for its title
    arrow_cx = 20 + (GL_W - 40) - GUIDE_ARROW_ROOM // 2 - 4
    assert 34 + (GL_W - 40) - 28 - GUIDE_ARROW_ROOM <= arrow_cx - GUIDE_ARROW // 2, "a topic's title runs into its arrow"
    assert arrow_cx + GUIDE_ARROW // 2 <= 20 + (GL_W - 40) - 4, "the arrow runs past its row"
    assert (GL_W - 40) - GUIDE_SUB_IN - 28 >= 200, "a sub-tab's row is too narrow for its title"
    # round UW1: each wheel catcher starts under what sits above its list (the search field and the filter; a summary or hint line)
    assert 60 + 40 <= MEM_WHEEL_TOP < ROWS_TOP, "the member list's wheel catcher runs over the search field or the filter"
    assert 70 + 24 <= ENC_WHEEL_TOP < ROWS_TOP, "the enclave list's wheel catcher runs over its summary"
    assert 54 + 22 <= NC_ENC_WHEEL_TOP < NC_ENC_TOP, "the no-community enclave list's wheel catcher runs over its summary"
    assert 52 + 20 <= GUIDE_WHEEL_TOP < GUIDE_ROW_TOP, "the guide's wheel catcher runs over its hint"
    # fix round 1: the outposts', players', favors' and requests' catchers
    assert 70 + 24 <= OP_WHEEL_TOP < ROWS_TOP, "the outpost list's wheel catcher runs over its summary"
    assert 54 + PL_YOU_H <= PL_WHEEL_TOP < PL_TOP, "the players list's wheel catcher runs over the player's own role line"
    assert PL_WHEEL_BOTTOM <= LEAVE_Y, "the players list's wheel catcher runs over Leave community"
    assert 14 + 34 <= NC_FAV_WHEEL_TOP < NC_FAV_TOP, "the favors' wheel catcher runs over their title"
    assert NC_FAV_WHEEL_BOTTOM <= NC_REQ_TOP - 38, "the favors' wheel catcher runs over the requests' title"
    assert NC_REQ_TOP - 10 + 3 <= NC_REQ_WHEEL_TOP < NC_REQ_TOP, "the requests' wheel catcher runs over their divider"
    assert NC_REQ_WHEEL_BOTTOM <= NC_REQ_TOP + NC_REQ_ROWS * (NC_ROW_H + NC_ROW_GAP) + 30, \
        "the requests' catcher runs over the note"
    assert GUIDE_TEXT_TOP + GUIDE_TEXT_H <= GUIDE_H - 4, "the guide's text runs past its panel"
    assert GC_X + GC_W == WIN_W - M and GUIDE_TOP + GUIDE_H == PAN_Y + PAN_H, "the guide's page is not the window's body"
    # round MP7 (review U): the pagers and the taller role line
    assert 54 + PL_YOU_H <= PL_TOP - 4, "the player's own role line runs into the players rows"
    assert PL_TOP + PL_ROWS * (PL_ROW_H + PL_ROW_GAP) + 4 + 34 <= LEAVE_Y - 4, "the players rows and their pager run into Leave community"
    assert LEAVE_Y + LEAVE_H + 8 + 44 <= PAN_H, "Leave community's answer runs past the panel"
    assert NC_ENC_TOP + ENC_ROWS * (ENC_ROW_H + ENC_ROW_GAP) + 36 + 60 <= PAN_H, "the enclave rows and their pager run past the panel"
    assert NC_FAV_TOP + NC_FAV_ROWS * (NC_ROW_H + NC_ROW_GAP) + 28 <= NC_REQ_TOP - 38 - 2, "the favor rows and their pager run into the requests heading"
    assert NC_REQ_TOP + NC_REQ_ROWS * (NC_ROW_H + NC_ROW_GAP) + 30 + 40 <= PAN_H, "the request rows and their pager run past the panel"
    assert 404 + len(NC_NOW) * 48 + 6 + 120 <= PAN_H, "the no-community notes run past the panel"
    # round en1: the ENCLAVES tab
    assert ROWS_TOP + ENC_ROWS * (ENC_ROW_H + ENC_ROW_GAP) + 40 <= PAN_H, "the enclave rows and their pager run past the panel"
    assert 52 + 20 <= ENC_ROW_H - 2, "an enclave row's last line runs out of its row"
    assert (MEM_W - 40 - 8 * (len(TABS) - 1)) // len(TABS) >= 90, "a tab is too narrow for FACILITIES at 15 px"
    assert 96 + (ENC_FACTS - 1) * 42 + 40 <= 290, "the enclave facts run into the standing heading"
    assert 356 + 24 <= ENC_ABOUT_Y - 4, "the standing points run into the enclave's details"
    assert ENC_ABOUT_Y + ENC_ABOUT_H <= 580 - 4, "the enclave's details run into the orders heading"


if __name__ == "__main__":
    main()
