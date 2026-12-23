#!/usr/bin/env python3
"""
Generates the two strips SC hangs under vanilla's loot grid (windowLooting) into Config/XUi_InGame/windows.xml, between
its GENERATED markers at the top of the file. Run from anywhere:  python Tools/generate_strips_ui.py

    scPackingStrip (XUiC_ScPackingStrip, shown while the open box is a packing station) - round PK1's panel:
        ADD SUPPLIES
        1  Put supplies in the box above.
        2  [PACK ALL]  or just  [fork][water][medical][brick][ammo][gas][beer]
        3  [DEPOSIT 4 BUNDLES]  adds them to the stockpile
        -----------------------------------------------------------
        TAKE SUPPLIES                          You have 540 Influence
        Each press puts one small bundle in the box above.
        [fork]  FOOD      124 [TAKE * 30]    [ammo] AMMO      64 [TAKE * 45]
        [water] WATER      86 [TAKE * 30]    [gas]  FUEL      45 [TAKE * 30]
        [med]   MEDICAL    31 [TAKE * 45]    [beer] LUXURIES   2 [TAKE * 40]
        [brick] MATERIALS 210 [TAKE * 30]
        the last action's message                                                          (two lines)
    scLinkedStrip (XUiC_ScLinkedStrip, shown while the open box is the linked storage):
        12 boxes in the base - 340 stacks - 120 free slots (two lines)       [Refresh]
                              <  Page 2 of 6  >                           (round LP1: the pager)

Round 32b (U32, the user: "the packing station window needs a touch up"). Before it, the strip was laid out for a loot
window 603 wide (vanilla's 8 columns of 75): its fourteen 72-wide buttons ran past the right edge of RE Inventory's
grid (8 columns of 55, 443 wide) onto INSPECT, and the stock line ran off. Now:

- Its width is the grid's, whatever that is: the strip is anchored to the grid ("queue", whose size changes re-anchor it), and
  what is in it by relative anchors (#parent, a fraction of the width plus a fixed offset; NGUI re-anchors every frame), so it
  fits 443 (RE Inventory: the narrowest grid, its minCols 8 x 55) as well as 603 (vanilla) or any other.
- The last action's message has two lines of its own at the bottom.
- Three looks in one <conditional>:
    AshfallUI loaded: a plate of AshfallUI's own (scui_window, which it ships premium art under) as wide as the loot
        window's plate (AshfallUI's ashfallPlate stands 8 outside the window, the window 10 right of the grid's right
        edge and 6 left of its left edge: so -14 / +18) and below it (its plate ends 8 to 17 under the grid's last row:
        the strip starts 21 under it), scui_btn buttons, AshfallUI's text colors.
    MothUI loaded (round ui2, the MothUI compatibility audit): MothUI's loot window is a fixed 526-unit card with its
        key hints near the bottom (mui_loothints, -478..-510), which the strip under the grid covered. So the strip is a
        glass card of its own 8 under that card, as wide as it (MothUI's width binding), with MothUI's own plate and rim
        (mui_box, theme / rim fills that follow the player's Look settings) and its card buttons (mui_card).
    otherwise: vanilla's content box (windowLooting's own: menu_empty [darkGrey] with a menu_empty3px [black] rim),
        3 under the grid's box and exactly its width, vanilla's button (simplebutton's clickable: menu_empty
        [mediumGrey], ui_game_select_row under the pointer, a menu_empty2px [black] rim), white outlined labels.
- Control names are the controllers' (XUiC_ScPackingStrip / XUiC_ScLinkedStrip hook each <button>'s OnPress by name).
- Round IN4 (Influence): each Take button's tooltip is bound ({sctaketip<category>}: "Take one small food bundle from the stockpile: 10
  Influence", the plain words with Influence off).
- Round PK1 (2026-12-22, the user: "The Packing Station UI also needs to be changed to make it more clear on how to deposit and take
  bundles"): the packing strip was two rows of the same seven short words with every cost in a tooltip, and nothing said in which order
  to press. Now it is a panel of two halves. ADD SUPPLIES is three numbered steps; the step that comes next is lit ({scstep2on} while
  the box holds goods that make a bundle, {scstep3on} while it holds bundles and nothing more to pack: the selected plate over its
  button), and a kind's icon in step 2 is dimmed while the box has too little of it. TAKE SUPPLIES is one line a resource - its icon and
  name as in the community window, what the stockpile has, and a Take button with its price in Influence on it (the star) - dimmed when
  it can't be taken now (a press still says why). Every width is anchored (two columns of half the strip), so it fits 440 (RE
  Inventory's narrowest grid) as well as 603. It is 380 to 390 tall: with a four-row box (the station's and an outpost claim's both
  are) it ends above the health dial and the toolbelt.
"""

import io
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))
MOD = os.path.dirname(HERE)
TARGET = os.path.join(MOD, "Config", "XUi_InGame", "windows.xml")
BEGIN = "\t<!-- GENERATED:BEGIN scstrips (Tools/generate_strips_ui.py) -->"
END = "\t<!-- GENERATED:END scstrips -->"
# the hand-written strips this replaced the first time (their comment banners, appends and closes)
LEGACY_PACKING = re.compile(r"\t<!-- The packing strip: .*?\t</append>\n", re.S)
LEGACY_LINKED = re.compile(r"\t<!-- The linked storage strip: .*?\t</append>\n\n?", re.S)

PACK_CONTROLLER = "SurvivorCommunity.ScPackingStrip, SurvivorCommunity"
LINK_CONTROLLER = "SurvivorCommunity.ScLinkedStrip, SurvivorCommunity"

NARROWEST = 440                  # RE Inventory's grid ("queue"): minCols 8 x 55

# round PK1: the packing panel. (button suffix, its icon, its name's key, the controller's binding suffix), in the community window's order
PACK_ROWS = (("Food", "ui_game_symbol_fork", "scRunFood", "food"), ("Water", "ui_game_symbol_water", "scRunWater", "water"),
             ("Meds", "ui_game_symbol_medical", "scRunMeds", "meds"), ("Materials", "ui_game_symbol_brick", "scRunMaterials", "materials"),
             ("Ammo", "ui_game_symbol_shape_ammo", "scRunAmmo", "ammo"), ("Fuel", "ui_game_symbol_gas", "scRunFuel", "fuel"),
             ("Luxury", "ui_game_symbol_beer", "scRunLuxury", "luxury"))
NUM_W = 20                       # the steps' numbers
ALL_W, STEP_H = 92, 33           # PACK ALL, and a step's button height
ORJUST_W = 50                    # "or just"
KIND_W, KIND_GAP = 34, 3         # step 2's seven icon buttons
DEPB_W = 196                     # DEPOSIT 4 BUNDLES
TAKE_ROWS, TAKE_H, TAKE_GAP = 4, 31, 4       # the Take list: two columns, four lines
COL_GAP = 10                     # between its columns
STOCK_W = 38                     # what the stockpile has
MSG_H = 34                       # the message: two lines
REF_W, REF_H = 100, 28           # the linked strip's Refresh
HEAD_H = 36                      # its header: two 14-point lines
PAGE_GAP, PAGE_H = 2, 28         # round LP1: the pager row under the header (Prev, "Page 2 of 6", Next)
PAGE_LBL_W = 150                 # its counter, centered on the strip, the arrows beside it

MOTH_W = "{% v2i_x(gridDimensions) * 70 + 38 }"   # MothUI's windowLooting width (its windows.xml)
MOTH_TOP = 534                                    # 8 under MothUI's 526-tall loot card

LOOKS = {
    "ash": dict(left=-14, right=18, top=21, pad_x=16, pad_y=14,
                text="226,220,208,255", dim="190,182,166,255", gold="206,178,120,255",
                btn=("scui_btn", "scui_btn_hover", "[white]", "[white]"), rim=None,
                font=14, upper=True, effect=False, lit=("scui_tab_selected", "[white]"), rule="196,168,112,70", off="130,124,112,255", take_w=88,
                head_font=22, step_font=18, note_font=16, name_font=17, num_font=19, btn_font=16),
    "van": dict(left=-3, right=0, top=6, pad_x=8, pad_y=8,
                text="255,255,255,255", dim="180,180,180,255", gold="222,206,163,255",
                btn=("menu_empty", "ui_game_select_row", "96,96,96,255", "255,255,255,255"), rim=("menu_empty2px", "0,0,0,255"),
                font=16, upper=False, effect=True, lit=("ui_game_select_row", "255,255,255,255"), rule="128,128,128,128", off="128,128,128,255", take_w=76,
                head_font=22, step_font=18, note_font=16, name_font=16, num_font=18, btn_font=16),
    "moth": dict(left=0, right=0, top=MOTH_TOP, pad_x=16, pad_y=14,
                 text="241,243,245,255", dim="163,169,175,255", gold="232,196,140,255",
                 btn=("mui_card", "mui_card", "255,255,255,10", "255,255,255,40"), rim=None,
                 font=16, upper=False, effect=False, lit=("mui_card", "232,196,140,70"), rule="255,255,255,24", off="112,118,124,255", take_w=88,
                 head_font=20, step_font=17, note_font=15, name_font=16, num_font=18, btn_font=16, fixed=True),
}


def frac(n, d):
    if n == 0:
        return "0"
    if n == d:
        return "1"
    return ("%.6f" % (n / float(d))).rstrip("0")


def anchors(l_rel, l_abs, r_rel, r_abs, top, bottom):
    """NGUI anchors on the strip (#parent): x from its left edge at l_rel of its width, y down from its top."""
    return ('anchor_left="#parent,%s,%d" anchor_right="#parent,%s,%d" anchor_top="#parent,1,%d" anchor_bottom="#parent,1,%d"'
            % (l_rel, l_abs, r_rel, r_abs, -top, -bottom))


# round PK1 (review, 2): the plate catches clicks, as vanilla's own panels do. Without it a stack on the cursor that is clicked onto the
# panel's bare part goes through to the world: XUi_FallThrough throws it on the ground.
CATCH = 'on_press="true" snap="false" gamepad_selectable="false"'


def plate(look, h):
    fill = 'anchor_left="#parent,0,0" anchor_right="#parent,1,0" anchor_top="#parent,1,0" anchor_bottom="#parent,0,0" ' + CATCH
    if look is LOOKS["moth"]:
        # mui_box takes sizes, not anchors (MothUI's own windowLooting sizes it by the same binding)
        return ['<rect depth="0" name="catch" width="%s" height="%d" %s/>' % (MOTH_W, h, CATCH),
                '<mui_box depth="0" name="mui_glass" width="%s" height="%d" radius="12" fill="theme:9,11,13,158"/>' % (MOTH_W, h),
                '<mui_box depth="1" name="mui_rim" width="%s" height="%d" radius="12" fill="none" stroke="1" '
                'stroke_color="rim:255,255,255,24" top_light="true"/>' % (MOTH_W, h)]
    if look is LOOKS["ash"]:
        return ['<sprite depth="0" name="bg" sprite="scui_window" type="sliced" color="[white]" %s/>' % fill]
    return ['<sprite depth="0" name="bg" sprite="menu_empty" type="sliced" color="64,64,64,255" globalopacitymod="0" %s/>' % fill,
            '<sprite depth="1" name="rim" sprite="menu_empty3px" type="sliced" fillcenter="false" color="0,0,0,255" '
            'globalopacitymod="0" %s/>' % fill.replace(" " + CATCH, "")]


def button(look, name, where, key, tip=None, font=None, tipbind=None):
    """A <button> on anchors `where`, its rim (vanilla) and its label centered on it. tip: a tooltip's localization key; tipbind (round
    IN4): a bound tooltip ({binding}) instead."""
    sprite, hover, color, hcolor = look["btn"]
    tip = (' tooltip="{%s}"' % tipbind) if tipbind else (' tooltip_key="%s"' % tip) if tip else ""
    o = ['<button depth="2" name="%s" sprite="%s" hoversprite="%s" defaultcolor="%s" hovercolor="%s" type="sliced" '
         'hoverscale="1.0" sound="[default_click]"%s %s/>' % (name, sprite, hover, color, hcolor, tip, where)]
    if look["rim"]:
        o.append('<sprite depth="3" sprite="%s" type="sliced" fillcenter="false" color="%s" %s/>' % (look["rim"] + (where,)))
    extra = (' upper_case="true"' if look["upper"] else "") + (' effect="outline"' if look["effect"] else "")
    inset = re.sub(r'(anchor_left="#parent,[^,]+,)(-?\d+)', lambda m: m.group(1) + str(int(m.group(2)) + 2), where)
    inset = re.sub(r'(anchor_right="#parent,[^,]+,)(-?\d+)', lambda m: m.group(1) + str(int(m.group(2)) - 2), inset)
    o.append('<label depth="4" font_size="%d" justify="center" pivot="center" text_key="%s" color="%s"%s %s/>'
             % (font or look["font"], key, look["text"], extra, inset))
    return o


def words(look, where, size, color, key=None, bind=None, raw=None, justify="left", upper=None, extra=""):
    """A label on anchors `where`: a localization key, a binding or raw text."""
    text = ('text="%s"' % raw) if raw else ('text="{%s}"' % bind) if bind else ('text_key="%s"' % key)
    up = look["upper"] if upper is None else (upper and look["upper"])
    return ('<label depth="4" font_size="%d" pivot="%s" justify="%s" %s color="%s"%s%s%s %s/>'
            % (size, "center" if justify == "center" else justify, justify, text, color, ' upper_case="true"' if up else "",
               ' effect="outline"' if look["effect"] else "", extra, where))


def either(ok, yes, no):
    """A color by a true / false binding of the controller's (each look brings its own two)."""
    return "{# %s ? '%s' : '%s' }" % (ok, yes, no)


def picture(sprite, where, color, depth=4, extra=""):
    return '<sprite depth="%d" sprite="%s" color="%s"%s %s/>' % (depth, sprite, color, extra, where)


def lit(look, bind, where):
    """The plate that lights a step's button while it is the next thing to press ({bind}): over the button (2), under its words (4)."""
    sprite, color = look["lit"]
    return '<sprite depth="3" sprite="%s" type="sliced" color="%s" visible="{%s}" %s/>' % (sprite, color, bind, where)


def bare_button(look, name, where, tip=None, tipbind=None):
    """button() without its label (an icon or bound words go over it)."""
    return button(look, name, where, "scDeposit", tip=tip, tipbind=tipbind)[:2 if look["rim"] else 1]


def place(look, top, h):
    """The strip's own rect placement: anchored under the grid ("queue"), or (MothUI) a fixed place under the card."""
    if look.get("fixed"):
        return 'pos="0,%d" width="%s" height="%d"' % (-top, MOTH_W, h)
    return ('anchor_left="queue,0,%d" anchor_right="queue,1,%d" anchor_top="queue,0,%d" anchor_bottom="queue,0,%d"'
            % (look["left"], look["right"], -top, -(top + h)))


def packing(look):
    """Round PK1: ADD SUPPLIES (three steps), TAKE SUPPLIES (a line a resource), the last action's message."""
    pad, y = look["pad_x"], look["pad_y"]
    text, dim, gold = look["text"], look["dim"], look["gold"]
    full = lambda top, bottom, l=0, r=0: anchors("0", pad + l, "1", -(pad + r), top, bottom)
    left = lambda x, w, top, bottom: anchors("0", pad + x, "0", pad + x + w, top, bottom)
    b = [words(look, full(y, y + 24), look["head_font"], gold, key="scPkAdd")]
    y += 27
    # 1: put supplies in
    b += [words(look, left(0, NUM_W, y, y + 22), look["step_font"], gold, raw="1"),
          words(look, full(y, y + 22, NUM_W), look["step_font"], text, key="scPkStep1", upper=False)]
    y += 27
    # 2: pack - everything, or one kind
    mid = (STEP_H - 22) // 2
    where = left(NUM_W, ALL_W, y, y + STEP_H)
    b += [words(look, left(0, NUM_W, y + mid, y + mid + 22), look["step_font"], gold, raw="2")]
    b += bare_button(look, "btnPackAll", where, tip="scPkPackAllTip") + [lit(look, "scstep2on", where)]
    b += [words(look, left(NUM_W + 4, ALL_W - 8, y + mid + 2, y + mid + 20), look["btn_font"], either("scpackallok", text, look["off"]), key="scPkPackAll", justify="center"),
          words(look, left(NUM_W + ALL_W + 2, ORJUST_W, y + mid + 2, y + mid + 20), look["note_font"], dim, key="scPkOrJust", justify="center", upper=False)]
    x = NUM_W + ALL_W + ORJUST_W + 4
    for suffix, sprite, _name, res in PACK_ROWS:
        where = left(x, KIND_W, y, y + STEP_H)
        b += bare_button(look, "btnPack" + suffix, where, tip="scPack" + suffix)
        m = (KIND_W - 20) // 2
        b += [picture(sprite, left(x + m, 20, y + (STEP_H - 20) // 2, y + (STEP_H + 20) // 2), either("scpackok" + res, "255,255,255,255", "255,255,255,115"))]
        x += KIND_W + KIND_GAP
    y += STEP_H + 5
    # 3: deposit
    where = left(NUM_W, DEPB_W, y, y + STEP_H)
    b += [words(look, left(0, NUM_W, y + mid, y + mid + 22), look["step_font"], gold, raw="3")]
    b += bare_button(look, "btnDeposit", where, tip="scDepositTip") + [lit(look, "scstep3on", where)]
    b += [words(look, left(NUM_W + 4, DEPB_W - 8, y + mid + 2, y + mid + 20), look["btn_font"], either("scdepositok", text, look["off"]), bind="scdepositlabel", justify="center"),
          words(look, full(y + mid + 2, y + mid + 20, NUM_W + DEPB_W + 8), look["note_font"], dim, key="scPkDepositNote", upper=False)]
    y += STEP_H + 10
    b += [picture("menu_empty", full(y, y + 2), look["rule"], depth=2)]
    y += 9
    # take
    b += [words(look, full(y, y + 24, 0, 150), look["head_font"], gold, key="scPkTake"),
          words(look, anchors("1", -(pad + 200), "1", -pad, y + 4, y + 22), look["note_font"], text, bind="scinfluence", justify="right", upper=False)]
    y += 25
    b += [words(look, full(y, y + 18), look["note_font"], dim, bind="sctakenote", upper=False)]
    y += 23
    top = y
    tw = look["take_w"]
    for i, (suffix, sprite, name, res) in enumerate(PACK_ROWS):
        col, row = i // TAKE_ROWS, i % TAKE_ROWS
        ry = top + row * (TAKE_H + TAKE_GAP)
        l, la = ("0", pad) if col == 0 else ("0.5", COL_GAP // 2)
        r, ra = ("0.5", -(COL_GAP // 2)) if col == 0 else ("1", -pad)
        at = lambda dl, dr, t, bt, l=l, la=la, r=r, ra=ra: anchors(l, la + dl, r, ra - dr, t, bt)      # from the column's edges
        rr = lambda dl, dr, t, bt, r=r, ra=ra: anchors(r, ra - dl, r, ra - dr, t, bt)                  # both from its right edge
        ll = lambda dl, dr, t, bt, l=l, la=la: anchors(l, la + dl, l, la + dr, t, bt)                  # both from its left edge
        t0 = ry + (TAKE_H - 18) // 2
        b += [picture(sprite, ll(0, 22, ry + 4, ry + 26), "255,255,255,255"),
              words(look, at(28, tw + STOCK_W + 6, t0, t0 + 18), look["name_font"], text, key=name),
              words(look, rr(tw + 6 + STOCK_W, tw + 6, t0, t0 + 18), look["num_font"], either("scstockok" + res, text, look["off"]), bind="scstock" + res, justify="right", upper=False)]
        b += bare_button(look, "btnTake" + suffix, rr(tw, 0, ry, ry + TAKE_H), tipbind="sctaketip" + res)
        color, star = either("sctakeok" + res, text, look["off"]), either("sctakeok" + res, "255,255,255,255", "255,255,255,90")
        # the price on the button: Take, the star, the number - or, with Influence off, the word alone
        b += [words(look, rr(tw - 7, 42, t0, t0 + 18), look["btn_font"], color, key="scPkTakeBtn", extra=' visible="{scpriced}"'),
              picture("scui_influence", rr(41, 25, ry + 7, ry + 23), star, extra=' visible="{scpriced}"'),
              words(look, rr(23, 4, t0, t0 + 18), look["btn_font"], color, bind="sccost" + res, upper=False, extra=' visible="{scpriced}"'),
              words(look, rr(tw - 4, 4, t0, t0 + 18), look["btn_font"], color, key="scPkTakeBtn", justify="center", extra=' visible="{scunpriced}"')]
    y = top + TAKE_ROWS * (TAKE_H + TAKE_GAP) + 2
    b += ['<label depth="4" font_size="%d" pivot="left" justify="left" text="{scmessage}" color="%s"%s %s/>'
          % (look["note_font"], gold, ' effect="outline"' if look["effect"] else "", full(y, y + MSG_H))]
    h = y + MSG_H + look["pad_y"] - 4
    o = ['<rect name="scPackingStrip" depth="14" controller="%s" visible="{scvisible}" %s>'
         % (PACK_CONTROLLER, place(look, look["top"], h))]
    return o + ["\t" + line for line in plate(look, h) + b] + ["</rect>"], h


LOW_MAX = 166                    # what fits under MothUI's card on a 21:9 screen (DEVELOPER.md, Strips)


def packing_low(look, show=None):
    """The same panel for MothUI, whose fixed 526-tall loot card leaves about 180 units under it at 16:9 and 21:9 (round PK1's review, 1:
    the tall one had its Take list below the screen's edge): the three steps in a line and a half, the seven resources side by side,
    each with what the stockpile has over its Take button. Same controller, names and bindings. show: another look's plate, to see
    this layout without MothUI."""
    pad, y = look["pad_x"], 5
    text, dim, gold, off = look["text"], look["dim"], look["gold"], look["off"]
    full = lambda top, bottom, l=0, r=0: anchors("0", pad + l, "1", -(pad + r), top, bottom)
    left = lambda x, w, top, bottom: anchors("0", pad + x, "0", pad + x + w, top, bottom)
    note, btn, num, h_btn = 15, 15, 16, 29
    b = [words(look, left(0, 14, y, y + 19), 16, gold, raw="1"),
         words(look, full(y, y + 19, 16, 175), 16, text, key="scPkStep1", upper=False),
         words(look, anchors("1", -(pad + 175), "1", -pad, y + 1, y + 18), note, text, bind="scinfluence", justify="right", upper=False)]
    y += 22
    # 2 and 3: pack all or one kind, then deposit (at the right edge)
    t0, x = y + (h_btn - 18) // 2, 16
    all_w, kind, kgap, dep_w = 74, 28, 2, 142
    where = left(x, all_w, y, y + h_btn)
    b += [words(look, left(0, 14, t0, t0 + 18), 16, gold, raw="2")] + bare_button(look, "btnPackAll", where, tip="scPkPackAllTip") + [lit(look, "scstep2on", where)]
    b += [words(look, left(x + 2, all_w - 4, t0, t0 + 18), btn, either("scpackallok", text, off), key="scPkPackAll", justify="center")]
    x += all_w + 6
    for suffix, sprite, _name, res in PACK_ROWS:
        where = left(x, kind, y, y + h_btn)
        b += bare_button(look, "btnPack" + suffix, where, tip="scPack" + suffix)
        b += [picture(sprite, left(x + 5, 18, y + 5, y + 23), either("scpackok" + res, "255,255,255,255", "255,255,255,115"))]
        x += kind + kgap
    low_step = x + 8 + 14 + dep_w
    where = anchors("1", -(pad + dep_w), "1", -pad, y, y + h_btn)
    b += [words(look, anchors("1", -(pad + dep_w + 14), "1", -(pad + dep_w), t0, t0 + 18), 16, gold, raw="3")] + bare_button(look, "btnDeposit", where, tip="scDepositTip")
    b += [lit(look, "scstep3on", where),
          words(look, anchors("1", -(pad + dep_w - 3), "1", -(pad + 3), t0, t0 + 18), btn, either("scdepositok", text, off), bind="scdepositlabel", justify="center")]
    y += h_btn + 5
    b += [picture("menu_empty", full(y, y + 1), look["rule"], depth=2)]
    y += 3
    # take: a name, the note, then a column a resource
    b += [words(look, left(0, 112, y, y + 18), 16, gold, key="scPkTake"), words(look, full(y + 1, y + 17, 116), 14, dim, bind="sctakenote", upper=False)]
    y += 20
    n = len(PACK_ROWS)
    for i, (suffix, sprite, _name, res) in enumerate(PACK_ROWS):
        # the columns share the width; each one's edges by fractions of it, the padding spread over them
        l, r = frac(i, n), frac(i + 1, n)
        la, ra = pad - int(round(2.0 * pad * i / n)), pad - int(round(2.0 * pad * (i + 1) / n)) - (4 if i < n - 1 else 0)
        at = lambda dl, dr, t, bt, l=l, la=la, r=r, ra=ra: anchors(l, la + dl, r, ra - dr, t, bt)
        ll = lambda dl, dr, t, bt, l=l, la=la: anchors(l, la + dl, l, la + dr, t, bt)
        rr = lambda dl, dr, t, bt, r=r, ra=ra: anchors(r, ra - dl, r, ra - dr, t, bt)
        b += [picture(sprite, ll(2, 20, y, y + 18), "255,255,255,255"),
              words(look, at(24, 2, y, y + 18), num, either("scstockok" + res, text, off), bind="scstock" + res, upper=False)]
        by = y + 20
        b += bare_button(look, "btnTake" + suffix, at(0, 0, by, by + 26), tipbind="sctaketip" + res)
        color, star = either("sctakeok" + res, text, off), either("sctakeok" + res, "255,255,255,255", "255,255,255,90")
        b += [words(look, at(4, 34, by + 4, by + 22), 14, color, key="scPkTakeBtn", extra=' visible="{scpriced}"'),
              picture("scui_influence", rr(34, 21, by + 6, by + 19), star, extra=' visible="{scpriced}"'),
              words(look, rr(20, 2, by + 4, by + 22), 14, color, bind="sccost" + res, upper=False, extra=' visible="{scpriced}"'),
              words(look, at(2, 2, by + 4, by + 22), 14, color, key="scPkTakeBtn", justify="center", extra=' visible="{scunpriced}"')]
    y += 20 + 26 + 3
    b += ['<label depth="4" font_size="14" pivot="left" justify="left" text="{scmessage}" color="%s"%s %s/>' % (gold, ' effect="outline"' if look["effect"] else "", full(y, y + 30))]
    h = y + 30 + 3
    assert h <= LOW_MAX, "MothUI's packing panel is %d tall, %d fit" % (h, LOW_MAX)
    assert low_step <= 7 * 70 + 38 - 2 * pad, "MothUI's packing panel: its steps are %d wide" % low_step
    o = ['<rect name="scPackingStrip" depth="14" controller="%s" visible="{scvisible}" %s>' % (PACK_CONTROLLER, place(show or look, (show or look)["top"], h))]
    return o + ["\t" + line for line in plate(show or look, h) + b] + ["</rect>"], h


def arrow(look, name, where, back, tip, bind):
    """Round LP1: a pager arrow - vanilla's pager button (its ui3_symbol_arrow, flipped for back, [paging_click], light gray
    while it cannot go: enabled by the controller's binding), on anchors `where`. Selectable with a controller (vanilla's
    loot windows have no page keys)."""
    return ('<button depth="4" name="%s" sprite="ui3_symbol_arrow"%s defaultcolor="%s" hovercolor="%s" disabledcolor="[lightGrey]" '
            'enabled="{%s}" sound="[paging_click]" tooltip_key="%s" %s/>'
            % (name, ' flip="Horizontally"' if back else "", look["text"], look["gold"], bind, tip, where))


def pager(look, y):
    """Round LP1: the linked strip's pager row from y down: Prev, the counter (lblLinkedPage, {sclpage}: "Page 2 of 6")
    and Next, centered on the strip (XUiC_ScLinkedStrip hooks btnLinkedPrev / btnLinkedNext; sclprev / sclnext: whether
    each can go)."""
    half = PAGE_LBL_W // 2
    extra = ' effect="outline"' if look["effect"] else ""
    return [arrow(look, "btnLinkedPrev", anchors("0.5", -(half + 4 + PAGE_H), "0.5", -(half + 4), y, y + PAGE_H), True,
                  "scStoragePrev", "sclprev"),
            '<label depth="4" name="lblLinkedPage" font_size="%d" justify="center" pivot="center" text="{sclpage}" color="%s"%s %s/>'
            % (look["font"], look["text"], extra, anchors("0.5", -half, "0.5", half, y, y + PAGE_H)),
            arrow(look, "btnLinkedNext", anchors("0.5", half + 4, "0.5", half + 4 + PAGE_H, y, y + PAGE_H), False,
                  "scStorageNext", "sclnext")]


def linked(look):
    pad, pt = look["pad_x"], look["pad_y"]
    py = pt + HEAD_H + PAGE_GAP                      # round LP1: the pager row under the header
    h = py + PAGE_H + pt
    top = look["top"]
    o = ['<rect name="scLinkedStrip" depth="14" controller="%s" visible="{sclvisible}" %s>'
         % (LINK_CONTROLLER, place(look, top, h))]
    body = plate(look, h)
    body += ['<label depth="4" font_size="14" pivot="left" justify="left" text="{sclheader}" color="%s" %s/>'
             % (look["text"], anchors("0", pad, "1", -(pad + REF_W + 8), pt, pt + HEAD_H))]
    ry = pt + (HEAD_H - REF_H) // 2
    body += button(look, "btnLinkedRefresh", anchors("1", -(pad + REF_W), "1", -pad, ry, ry + REF_H), "scStorageRefresh",
                   font=look["font"])
    body += pager(look, py)
    return o + ["\t" + b for b in body] + ["</rect>"], h


def appends(look):
    p, ph = packing_low(look) if look.get("fixed") else packing(look)
    l, lh = linked(look)
    o = ['<append xpath="/windows/window[@name=\'windowLooting\']">'] + ["\t" + x for x in p] + ["</append>",
         '<append xpath="/windows/window[@name=\'windowLooting\']">'] + ["\t" + x for x in l] + ["</append>"]
    return o, ph, lh


def build():
    ash, ph_a, lh_a = appends(LOOKS["ash"])
    moth, ph_m, lh_m = appends(LOOKS["moth"])
    van, ph_v, lh_v = appends(LOOKS["van"])
    o = ["\t<!-- The packing strip and the linked storage strip under vanilla's loot grid, GENERATED by",
         "\t     Tools/generate_strips_ui.py - edit that, not this. Each controller shows its strip only while the open box",
         "\t     is its own (a packing station / the linked storage), so every other crate is untouched. Both fit any grid",
         "\t     width (anchored to the grid, the category buttons by fractions of it), in AshfallUI's look when it is",
         "\t     loaded and vanilla's otherwise (round 32b); with MothUI each is a glass card under its loot card (round ui2). -->",
         "\t<conditional>",
         "\t\t<if cond=\"mod_loaded('zzzzz_AshfallUI')\">"]
    o += ["\t\t\t" + x for x in ash]
    o += ["\t\t</if>", "\t\t<if cond=\"mod_loaded('iiMothMan_MothUI')\">"]
    o += ["\t\t\t" + x for x in moth]
    o += ["\t\t</if>", "\t\t<else>"]
    o += ["\t\t\t" + x for x in van]
    o += ["\t\t</else>", "\t</conditional>"]
    return "\n".join(o) + "\n", (ph_a, ph_v, lh_a, lh_v)


def main():
    with io.open(TARGET, "r", encoding="utf-8", newline="") as f:
        text = f.read()
    if "\r\n" in text:
        raise SystemExit("REFUSING: %s has CRLF lines; this generator writes LF like the rest of the file." % TARGET)
    out, heights = build()
    block = BEGIN + "\n" + out + END + "\n"
    if BEGIN in text and END in text:
        text = text.split(BEGIN)[0] + block + text.split(END)[1].lstrip("\n")
    else:
        if len(LEGACY_PACKING.findall(text)) != 1 or len(LEGACY_LINKED.findall(text)) != 1:
            raise SystemExit("REFUSING: no GENERATED markers and not exactly one hand-written packing and linked strip in %s."
                             % TARGET)
        text = LEGACY_LINKED.sub("", text)
        text = LEGACY_PACKING.sub(lambda _m: block, text)
    with io.open(TARGET, "w", encoding="utf-8", newline="") as f:
        f.write(text)
    # round PK1: the packing panel's fixed row (step 2) and a Take column's name fit the narrowest grid
    for name, look in LOOKS.items():
        # (MothUI's card is 70 a column + 38: an outpost claim's box has the fewest, 7)
        width = 7 * 70 + 38 if look.get("fixed") else NARROWEST + look["right"] - look["left"]
        inner = width - 2 * look["pad_x"]
        step2 = NUM_W + ALL_W + ORJUST_W + 4 + len(PACK_ROWS) * (KIND_W + KIND_GAP) - KIND_GAP
        assert step2 <= inner, "%s: step 2 is %d wide, the narrowest strip has %d" % (name, step2, inner)
        column = (inner - COL_GAP) // 2
        assert column - 28 - look["take_w"] - STOCK_W - 6 >= 54, "%s: a Take line's name has %d" % (name, column - 28 - look["take_w"] - STOCK_W - 6)
        assert inner - NUM_W - DEPB_W - 8 >= 170, "%s: no room for the words beside Deposit" % name
        # round LP1: the pager (two arrows and the counter, centered) fits the narrowest grid inside the strip's padding
        assert 2 * (PAGE_H + 4) + PAGE_LBL_W <= width - 2 * look["pad_x"], "%s: the pager does not fit the narrowest grid" % name
    print("generate_strips_ui: wrote scPackingStrip (%d tall with AshfallUI, %d without) and scLinkedStrip (%d / %d)"
          % heights)


if __name__ == "__main__":
    main()
