# Generates SurvivorCommunity's raiders on 0-XNPCCore's player body (M10: scRaider{Male,Female}T{1,2,3}, hostile
# EntityAliveSDXV4 classes on XNPC's npcSdcsBase), their spawning and the spawning of the community's survivors -
# 0-XNPCCore's own npcSdcsSurvivor classes, which the SurvivorCommunity DLL takes over (XNPCCore migration; decisions
# D10 and D11: SC no longer defines survivor classes of its own) - plus the vanilla weapons the DLL arms both with.
# One table below is the single source of truth; rerunning is safe.
#
# Writes:
#   Config/entityclasses.xml   (whole file)   RAIDER_CLASSES: two templates + scRaider{Male,Female}T{1,2,3} (M10)
#                                             + XNPC_SURVIVOR_OPS: the hand-written ops that make 0-XNPCCore's own
#                                             survivors ours (XNPCCore migration M3), emitted after the classes
#                                             + xnpc_child_ops: what those take, given back to 0-XNPCCore's own classes
#                                             that extend the six (round X1, from its entityclasses.xml)
#                                             + bandit_block: with 0-XNPCCore's bandits (3.4.02), the same six raider
#                                             classes as thin children of them, and their weapon lists (round R1)
#                                             + ENCLAVE_DROP_CLASSES: E9's supply crates scEncDrop<Kind> (an ally's
#                                             radio drop), emitted last
#   Config/entitygroups.xml    (whole file)   our own survivor groups (0-XNPCCore's survivors by band) and raider
#                                             groups (SC's raider classes by band); and the pack NPCs swapped out of the
#                                             framework's groups (W0)
#   Config/spawning.xml        (whole file)   our own biome spawn entries that call those groups; and the
#                                             framework's own NPC biome spawns removed (W0, D10)
#   Config/items.xml           (strip only)   nothing generated any more: the NPC weapon items of the OLD raiders
#                                             (meleeNPCSC*/gunNPCSC*, for scRaider<Sex><Weapon>) went in M10 round 2; a
#                                             run removes their old marked block if a file still has it
#   Config/blocks.xml          (marked block) XnpcWeapons: the vanilla weapons the DLL arms survivors and raiders with
#                                             + three marked conditionals at the end: IZY Classic's guns, (round W1)
#                                             Weapons of the Apocalypse's melee weapons and (round E1) EFTX's guns, each
#                                             while that mod is installed
#   Config/Localization.csv    (managed rows) the raider class names (the old scSurvivor, scRaider<Sex><Weapon> and
#                                             NPCSC item rows are dropped)
#   Tools/raider_weapon_lists.txt  (R1)       the raider weapon lists as generated: a list may only grow at its end
#
# Facts this relies on (all checked in the 3.2 decompile or the installed XML):
#  * entity classes: effect groups inherit down the extends chain (MinEffectController); ItemsOnEnterGame is a class
#    block, merged per key; Tags are restated on every leaf (whether they inherit or not, that is right)
#  * a hostile EntityAliveSDXV4 is made by class properties alone (DESIGN_M10_RAIDERS.md 1.2): Faction bandits,
#    IsEnemyEntity true, Hirable false, and AI packages that can fire a vanilla gun (XNPC's SdcsNpcRangedAdvanced)
import io, os, re, sys, textwrap
from lxml import etree as ET

# Where it reads and writes (environment variables; no machine-specific defaults):
#   SC_GEN_GAME    the game install it reads (round X1): its vanilla Data\Config (VAN), its IZY Classic and Combat
#                  Sandbox packs and its 0-XNPCCore (unless SC_GEN_XNPC says otherwise). Without it, the install this
#                  repo sits in when checked out as <game>\Mods\SurvivorCommunity; anywhere else the script stops.
#   SC_GEN_CONFIG  the Config folder it writes, e.g. a staged COPY (items.xml, blocks.xml and Localization.csv are read
#                  back too). Without it, this repo's own Config. The output never follows SC_GEN_GAME.
#   SC_GEN_XNPC    the framework's Config, read from somewhere else (see below)
#       set SC_GEN_GAME=<7 Days To Die install> & python -I Tools/gen_arsenal.py
REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GAME = os.environ.get("SC_GEN_GAME")
if not GAME:
    GAME = os.path.dirname(os.path.dirname(REPO))
    if not os.path.isdir(os.path.join(GAME, "Data", "Config")):
        raise SystemExit("set SC_GEN_GAME to the game install to read (its Data\\Config, Mods\\0-XNPCCore, the packs): "
                         "this repo is not inside a game's Mods folder")
MOD = os.environ.get("SC_GEN_CONFIG") or os.path.join(REPO, "Config")
# SC_GEN_XNPC reads the framework's Config from somewhere else (e.g. a new 0-XNPCCore download before installing it)
XNPC = os.environ.get("SC_GEN_XNPC") or os.path.join(GAME, r"Mods\0-XNPCCore\Config")
VAN = os.path.join(GAME, r"Data\Config")

# ------------------------------------------------------------------------------------------------------------
# The table.  token: the weapon's short name (the console accepts it).  cat: the framework weapon it maps to.
# tier: 0 early (melee, and the primitive ranged weapons - pipe guns and the primitive bow - which everyone may
# carry from day 1), 1 middle (wooden bow, iron crossbow, double barrel), 2 late.  vanilla: the vanilla item, for a
# weapon the framework has no NPC version of; None when the framework's NPC item names it (its CompatibleWeapon).
# The community's 0-XNPCCore survivors and, since M10, SC's raiders carry that vanilla weapon itself with the token's
# kind, family and tier (XNPC_WEAPONS). The framework templates (cat) are still how a pack NPC's weapon is recognised
# for W0, and its tier picks the class W0 swaps in. (Until M10 round 2 a sixth column named the framework NPC item the
# old raiders' NPC copy of each vanilla weapon was cloned from; those NPCSC items are gone.)
# ------------------------------------------------------------------------------------------------------------
WEAPONS = [
    # token              cat           kind      tier  vanilla item
    ("EmptyHand",        "EmptyHand",  "melee",  0,    None),
    ("Club",             "Club",       "melee",  0,    None),   # legacy name
    ("Knife",            "Knife",      "melee",  0,    None),
    ("Bat",              "Bat",        "melee",  0,    None),
    ("Axe",              "Axe",        "melee",  0,    None),
    ("Spear",            "Spear",      "melee",  0,    None),
    ("Machete",          "Machete",    "melee",  0,    None),
    ("PipePistol",       "PipePistol", "ranged", 0,    None),
    ("PipeRifle",        "PipeRifle",  "ranged", 0,    None),
    ("PipeShotgun",      "PipeShotgun","ranged", 0,    None),
    ("PipeMG",           "PipeMG",     "ranged", 0,    None),
    ("LBow",             "LBow",       "ranged", 1,    None),
    ("XBow",             "XBow",       "ranged", 1,    None),
    ("Pistol",           "Pistol",     "ranged", 2,    None),
    ("DPistol",          "DPistol",    "ranged", 2,    None),
    ("SMG",              "SMG",        "ranged", 2,    None),
    ("Rifle",            "AK47",       "ranged", 2,    None),   # legacy name, an AK-47
    ("TRifle",           "TRifle",     "ranged", 2,    None),
    ("HRifle",           "HRifle",     "ranged", 2,    None),
    ("SRifle",           "SRifle",     "ranged", 2,    None),
    ("PShotgun",         "PShotgun",   "ranged", 2,    None),
    ("AShotgun",         "AShotgun",   "ranged", 2,    None),
    ("M60",              "M60",        "ranged", 2,    None),
    ("RocketL",          "RocketL",    "ranged", 2,    None),
    # vanilla weapons the framework has no NPC version of
    ("BoneKnife",        "Knife",      "melee",  0,    "meleeWpnBladeT0BoneKnife"),
    ("LeatherKnuckles",  "Knife",      "melee",  0,    "meleeWpnKnucklesT0LeatherKnuckles"),
    ("IronKnuckles",     "Knife",      "melee",  0,    "meleeWpnKnucklesT1IronKnuckles"),
    ("SteelKnuckles",    "Knife",      "melee",  2,    "meleeWpnKnucklesT3SteelKnuckles"),
    ("PipeBaton",        "Club",       "melee",  0,    "meleeWpnBatonT0PipeBaton"),
    ("StunBaton",        "Club",       "melee",  1,    "meleeWpnBatonT2StunBaton"),
    ("SteelClub",        "Club",       "melee",  2,    "meleeWpnClubT3SteelClub"),
    ("StoneSledge",      "Club",       "melee",  0,    "meleeWpnSledgeT0StoneSledgehammer"),
    ("IronSledge",       "Club",       "melee",  0,    "meleeWpnSledgeT1IronSledgehammer"),
    ("SteelSledge",      "Club",       "melee",  2,    "meleeWpnSledgeT3SteelSledgehammer"),
    ("StoneSpear",       "Spear",      "melee",  0,    "meleeWpnSpearT0StoneSpear"),
    ("SteelSpear",       "Spear",      "melee",  2,    "meleeWpnSpearT3SteelSpear"),
    ("SteelAxe",         "Axe",        "melee",  1,    "meleeToolAxeT2SteelAxe"),
    ("Magnum",           "Pistol",     "ranged", 2,    "gunHandgunT2Magnum44"),
    ("DoubleBarrel",     "PShotgun",   "ranged", 1,    "gunShotgunT1DoubleBarrel"),
    ("LeverAction",      "HRifle",     "ranged", 2,    "gunRifleT2LeverActionRifle"),
    ("PrimitiveBow",     "LBow",       "ranged", 0,    "gunBowT0PrimitiveBow"),
    ("CompoundBow",      "LBow",       "ranged", 2,    "gunBowT3CompoundBow"),
    ("CompoundCrossbow", "XBow",       "ranged", 2,    "gunBowT3CompoundCrossbow"),
]

# The family of a weapon (the blocks.xml XnpcWeapons value the DLL's roll reads): melee, bow (bows and crossbows) or
# firearm. Firearms are rare (the user's call, 2026-09-30): the ranged roll picks a bow or crossbow unless
# SurvivorFirearmChance (a survivor) or RaiderFirearmChance (a raider) comes up. EmptyHand and RocketL are never
# rolled (left out of XnpcWeapons below).
BOWS = {"PrimitiveBow", "LBow", "XBow", "CompoundBow", "CompoundCrossbow"}

def family(token, kind):
    if token == "EmptyHand": return "unarmed"
    if kind == "melee": return "melee"
    if token in BOWS: return "bow"
    if token == "RocketL": return "launcher"
    return "firearm"

# Name pools: ("s", male) for the community's survivors (written onto 0-XNPCCore's survivor classes below), ("r", male)
# for the raiders.
NAMES = {
    ("s", True):  "Alex,Ben,Carl,Dan,Eli,Frank,Gus,Hank,Ivan,Jack,Kyle,Leo,Mike,Nate,Owen,Pete,Ray,Sam,Tom,Vic,Walt,Zack,Abe,Bill,Cole,Dave,Ed,Fred,Glen,Hal,Ike,Joe,Ken,Luke,Max,Ned,Otis,Paul,Rob,Seth,Ty,Vern,Wes,Zeke",
    # round nc4 (Q8): 37 women's names (22 before), so a community's women seldom share one (SC also re-picks a taken name)
    ("s", False): "Amy,Beth,Cara,Dana,Erin,Faye,Gina,Holly,Iris,Jess,Kate,Lena,Mia,Nora,Opal,Pam,Rose,Sara,Tess,Val,Wren,Zoe,"
                  "Ann,Brooke,Claire,Donna,Ella,Grace,Jane,June,Kim,Lucy,Megan,Paige,Ruth,Tina,Vera",
    ("r", True):  "Rook,Scab,Vex,Dusty,Knox,Gutter,Rafe,Brick,Colt,Dregs,Hatch,Jax,Lash,Mace,Pike,Rust,Shiv,Slate,Stitch,Tank,Wolfe,Zane",
    ("r", False): "Ash,Blaze,Crow,Echo,Fang,Grit,Havoc,Jinx,Kestrel,Lynx,Mercy,Nyx,Raven,Riot,Sable,Scar,Siren,Spike,Thorn,Venom,Vixen,Wraith",
}
# Worn armor protects these NPCs as much as Config/blocks.xml says (round ar1): SurvivorArmorResist for SC's survivors,
# RaiderArmorResist for its raiders, which the DLL puts on each body as this cvar at every PostInit (ScLoadout
# .SetArmorResist; unset when 0). Each class's armor group is a perc_add of the cvar on PhysicalDamageResist, so the
# whole rating, the template's own 10 included, is scaled by 1 + the value (EffectManager sums every base first, then
# applies the percentages): unset or 0 = a player's protection (the default since ar1), -0.5 = half (SC's fixed value
# before ar1: an unarmored NPC at 5%, a full top set under 50%), -1 = none. A class that inherits the survivors' group
# without being SC's cancels it with a perc_subtract of the same cvar (xnpc_child_ops), so no class counts it twice.
ARMOR_CVAR = "sc_armorresist"
# Round CC1: beside it, flat, the bonus for people in the Classic Clothing System's garments (ScClassic.ResistCvar; the
# templates below write the name out).
CLASSIC_CVAR = "sc_classicresist"

# 0-XNPCCore 3.2's own player-body survivors that SurvivorCommunity takes over (XNPCCore migration M3, decisions D2
# and D7). Keep in step with ScXnpc.DefaultClasses in the DLL and XnpcSurvivorClasses in Config/blocks.xml.
XNPC_SURVIVORS = ["npcSdcsSurvivorMaleT1", "npcSdcsSurvivorMaleT2", "npcSdcsSurvivorMaleT3",
                  "npcSdcsSurvivorFemaleT1", "npcSdcsSurvivorFemaleT2", "npcSdcsSurvivorFemaleT3"]

# Hand-written patch ops for those six, emitted verbatim after the generated classes (this script rewrites the whole
# entityclasses.xml, and the game only reads Config/entityclasses.xml, so they live here). The %(...)s fields are
# filled from the tables in this file - the class selectors, the armor scale and the survivor name pools - so the
# XNPC survivors always get SurvivorCommunity's armor scale and names. XML comments may not contain two dashes.
XNPC_SURVIVOR_OPS = """
\t<!-- HAND-WRITTEN BLOCK, emitted verbatim by Tools/gen_arsenal.py (XNPC_SURVIVOR_OPS): edit it there, not here.

\t     0-XNPCCore 3.2's own survivors, npcSdcsSurvivor{Male,Female}T{1,2,3}, as SurvivorCommunity's survivors (XNPCCore
\t     migration M3; the user's decisions D2 and D7). The DLL owns the same six classes (ScXnpc, XnpcSurvivorClasses in
\t     blocks.xml) and dresses, names, heals and arms them; these ops take XNPC's own versions of that away. Their
\t     ItemsOnEnterGame is not edited here: the DLL rewrites each one's list to its own rolled pair of vanilla weapons
\t     in PostInit (ScLoadout, from the XnpcWeapons list in blocks.xml).

\t     XNPC's look applier (SdcsLookApplier) gives each of them a preset archetype, a whole vanilla armor set at full
\t     protection, a name from its pool and a rolled weapon with 60 rounds. Its only trigger is this effect group
\t     (onSelfFirstSpawn, which fires on every world entry), so without it the look is SurvivorCommunity's: the DLL
\t     builds the body from a rolled or remembered SC look (Patches_Xnpc, createModel). -->
\t<remove xpath="/entity_classes/entity_class[%(sel)s]/effect_group[@name='SDCS Look']"/>

\t<!-- Worn vanilla armor protects them as much as SurvivorArmorResist in Config/blocks.xml says: the DLL puts it on
\t     each body as the cvar %(armor_cvar)s (unset = 0 = a player's protection). The same group the scRaider templates
\t     above carry with RaiderArmorResist (merged with the inherited effect groups; a perc_add suppresses nothing). -->
\t<append xpath="/entity_classes/entity_class[%(sel)s]">
\t\t<effect_group name="SurvivorCommunity worn armor scale">
\t\t\t<passive_effect name="PhysicalDamageResist" operation="perc_add" value="%(armor)s"/>
\t\t\t<passive_effect name="PhysicalDamageResist" operation="base_add" value="@sc_classicresist"/>
\t\t</effect_group>
\t</append>

\t<!-- No preset weapons in the bag. The property itself stays: SCore's EntityAliveSDXV4 builds the NPC's bag only when
\t     the class has one (SetupBagItems), and SCore reloads an NPC's gun from its inventory window only when it has a
\t     bag (ItemActionRangedHarvestAmmo). "none" is no item, so the bag is built empty. -->
\t<set xpath="/entity_classes/entity_class[%(sel)s]/property[@name='BagItems']/@value">none</set>

\t<!-- No preset medical stock: what they carry is SurvivorCommunity's roll (ScMedic: a few first aid bandages, now and
\t     then a kit), which they use with the bandage animation. The starter torch stays, though: 0-XNPCCore 3.4.05 lights
\t     a torch in the dark from the harvest window (SdcsTorchFindTool reads the window, then the bag), and with a
\t     one-handed weapon it holds the torch in the left hand. "none" here switched both features off for the whole
\t     community - so the one item we keep is meleeToolTorch. -->
\t<set xpath="/entity_classes/entity_class[%(sel)s]/property[@name='HarvestItems']/@value">meleeToolTorch=1</set>

\t<!-- SurvivorCommunity's survivor name pools (gen_arsenal.py NAMES), one per sex. EntityAliveSDXV4 picks a
\t     random one when the entity is made; a known survivor's body then gets the registry name (ScSpawn). -->
\t<set xpath="/entity_classes/entity_class[%(male)s]/property[@name='Names']/@value">%(male_names)s</set>
\t<set xpath="/entity_classes/entity_class[%(female)s]/property[@name='Names']/@value">%(female_names)s</set>
"""

def xnpc_survivor_ops():
    sel = lambda names: " or ".join("@name='%s'" % n for n in names)
    male = [n for n in XNPC_SURVIVORS if "Female" not in n]
    female = [n for n in XNPC_SURVIVORS if "Female" in n]
    if not male or not female: raise SystemExit("XNPC_SURVIVORS needs both sexes")
    return XNPC_SURVIVOR_OPS % {"sel": sel(XNPC_SURVIVORS), "male": sel(male), "female": sel(female),
                                "armor": "@" + ARMOR_CVAR, "armor_cvar": ARMOR_CVAR,
                                "male_names": NAMES[("s", True)], "female_names": NAMES[("s", False)]}

# Round X1 (0-XNPCCore 3.4.02): entity classes inherit properties AND effect groups from the patched document down the
# extends chain (EntityClassesFromXml: CopyFrom the parent's properties; MinEffectController.ParseXml walks the parent
# elements' effect groups), so the ops above cascade onto every class that extends one of the six. 0-XNPCCore 3.4.02 has
# five such classes that are not SC's - its character-creator survivors, its bandits and its pickpocket - and the DLL leaves
# them to 0-XNPCCore (ScXnpc: the six exact classes), so they would spawn with no look, armour or weapon roll, an empty bag,
# no bandages and SC's names. These ops give each child of one of the six back what the ops above took from its parent, as
# 0-XNPCCore defines it (read from its entityclasses.xml now, so a regenerate follows a 0-XNPCCore update): the SDCS Look
# group, BagItems, HarvestItems and Names, each only where the child declares none of its own, and a group cancelling the
# worn armor group (a perc_subtract of the same cvar against its perc_add: EffectManager sums them before it multiplies,
# so they come to nothing whatever the cvar holds; SC's bandit raiders, children of 0-XNPCCore's bandits, add their own). Selected by @extends at load, so
# any child a mod loading before SurvivorCommunity adds is covered too; one added by a mod loading after it is not. Each op
# sits in an xpath() conditional on its own target, so one with nothing to do (no child of a T2 or T3 class today) is
# skipped quietly instead of logging "did not apply" on every start.
XNPC_CHILD_TAKEN = ["BagItems", "HarvestItems", "Names"]      # the properties the ops above set on the six
XNPC_LOOK_GROUP = "SDCS Look"                                 # the effect group they remove
ARMOR_UNDO_GROUP = "SurvivorCommunity worn armor scale undone"
XNPC_CHILD_HEAD = """
\t<!-- GENERATED by Tools/gen_arsenal.py (round X1, xnpc_child_ops) from 0-XNPCCore's own entityclasses.xml: edit it there.

\t     A class inherits its parent's properties and effect groups as this file leaves them, so what the block above takes
\t     from the six survivor classes cascades onto every class that extends one of them. 0-XNPCCore's own children of the
\t     six are not SurvivorCommunity's and keep 0-XNPCCore's ways, so each child of one of the six gets back its parent's
\t     look applier (SDCS Look), BagItems, HarvestItems and Names exactly as 0-XNPCCore defines them, each only where the
\t     child declares none of its own, and a group that cancels the worn armor group (a perc_subtract of %(armor)s
\t     against its perc_add: they add up to nothing, whatever the cvar holds). Each op only when its target exists
\t     (an xpath() conditional). The children when this
\t     was generated:
%(children)s -->
"""

def xnpc_child_ops():
    """The ops that give the children of the six back what XNPC_SURVIVOR_OPS takes from their parents (round X1)."""
    def ext(parents): return "(" + " or ".join("@extends='%s'" % p for p in parents) + ")"
    def ser(el, depth):
        """An element as this file writes it: tabs, one element a line, no comments."""
        el = ET.fromstring(ET.tostring(el))           # a copy, detached from 0-XNPCCore's tree
        for c in el.iter(ET.Comment): c.getparent().remove(c)
        def ind(e, d):
            kids = [k for k in e if isinstance(k.tag, str)]
            e.text = ("\n" + "\t" * (d + 1)) if kids else None
            for i, k in enumerate(kids):
                ind(k, d + 1)
                k.tail = "\n" + "\t" * (d + 1 if i < len(kids) - 1 else d)
        ind(el, depth)
        el.tail = None
        return "\t" * depth + ET.tostring(el, encoding="unicode")
    groups = {}                                       # (kind, guard, xml) -> [parents]: identical restores share one op
    for p in XNPC_SURVIVORS:
        c = cls(p)
        g = c.xpath("effect_group[@name=$n]", n=XNPC_LOOK_GROUP)
        if len(g) != 1: raise SystemExit("X1: 0-XNPCCore's %s has %d '%s' effect groups (1 expected) - check the child ops" % (p, len(g), XNPC_LOOK_GROUP))
        groups.setdefault(("look", "effect_group[@name='%s']" % XNPC_LOOK_GROUP, ser(g[0], 3)), []).append(p)
        for prop in XNPC_CHILD_TAKEN:
            v = c.xpath("property[@name=$n]", n=prop)
            if len(v) != 1 or v[0].get("value") is None:
                raise SystemExit("X1: 0-XNPCCore's %s declares %s %d times (1 expected) - SC's own set would miss it; check both" % (p, prop, len(v)))
            el = ET.Element("property", name=prop, value=v[0].get("value"))
            groups.setdefault((prop, "property[@name='%s']" % prop, ser(el, 3)), []).append(p)
    undo = ET.Element("effect_group", name=ARMOR_UNDO_GROUP)
    ET.SubElement(undo, "passive_effect", name="PhysicalDamageResist", operation="perc_subtract", value="@" + ARMOR_CVAR)
    ET.SubElement(undo, "passive_effect", name="PhysicalDamageResist", operation="base_subtract", value="@" + CLASSIC_CVAR)
    groups[("armor", "effect_group[@name='%s']" % ARMOR_UNDO_GROUP, ser(undo, 3))] = list(XNPC_SURVIVORS)
    children = [e.get("name") for e in xnpc_classes.iter("entity_class") if e.get("extends") in XNPC_SURVIVORS]
    listed = textwrap.wrap((", ".join(children) or "none") + ".", 110)
    out = [XNPC_CHILD_HEAD % {"children": "\n".join("\t     " + ln for ln in listed), "armor": "@" + ARMOR_CVAR}]
    order = ["look"] + XNPC_CHILD_TAKEN + ["armor"]
    for (kind, guard, xml), parents in sorted(groups.items(), key=lambda kv: (order.index(kv[0][0]), XNPC_SURVIVORS.index(kv[1][0]))):
        xp = "/entity_classes/entity_class[%s and not(%s)]" % (ext(parents), guard)
        if '"' in xp or "&" in xp: raise SystemExit("X1: an xpath with a double quote or ampersand: " + xp)
        out.append('\t<conditional><if cond="xpath(\'%s\') != null">\n\t\t<append xpath="%s">\n%s\n\t\t</append>\n\t</if></conditional>\n'
                   % (xp.replace("'", "&quot;"), xp, xml))
    return "".join(out), children

# Round MIL6: GRANITE's soldiers - every one of them (the patrols, the Overwatch soldier, the stranded soldier) - are classes
# of their own, one per sex, on the community's top-tier survivors. Emitted after the ops above on purpose: XNPC_SURVIVOR_OPS
# reach them through the extends chain (no preset look, an empty bag, SC's names and armor scale), while xnpc_child_ops, which
# give a child of the six 0-XNPCCore's own ways back, have run before these classes exist. Keep in step with
# ScXnpc.DefaultSoldierClasses in the DLL and XnpcSoldierClasses in Config/blocks.xml. A name must hold "Female" for a woman
# (ScLooks.ClassIsMale) and no T<n> (ScXnpc.TierOf: the top tier).
SOLDIERS = [("scSoldierMale", "npcSdcsSurvivorMaleT3"), ("scSoldierFemale", "npcSdcsSurvivorFemaleT3")]
SOLDIER_HEAD = """
\t<!-- HAND-WRITTEN BLOCK, emitted verbatim by Tools/gen_arsenal.py (SOLDIERS): edit it there, not here.

\t     Round MIL6: GRANITE's soldiers, one class per sex on SurvivorCommunity's top-tier survivors: the same body, names, armor
\t     scale and AI. The DLL gives them their stars (6 or 7 in every skill), their looks and their gear (ScMilSoldier), and
\t     only the DLL makes them: they are in no spawn group and on no spawn menu, and nothing of SurvivorCommunity's picks
\t     them as a survivor (ScXnpc.IsSoldierClass). LootDropProb 0: no loot bag of their own - a patrol soldier's backpack
\t     (some ammo and first aid) is the DLL's. These classes stand after the block above, so 0-XNPCCore's look applier and
\t     weapon rolls never come back on them. -->
\t<append xpath="/entity_classes">
"""
SOLDIER_XML = """\t\t<entity_class name="%(name)s" extends="%(base)s">
\t\t\t<property name="UserSpawnType" value="None"/>
\t\t\t<property name="LootDropProb" value="0"/>
\t\t</entity_class>
"""

def soldier_classes():
    out = [SOLDIER_HEAD]
    for name, base in SOLDIERS:
        if base not in XNPC_SURVIVORS: raise SystemExit("MIL6: %s is not one of the six survivor classes" % base)
        if ("Female" in name) != ("Female" in base): raise SystemExit("MIL6: %s on the other sex's %s" % (name, base))
        out.append(SOLDIER_XML % {"name": name, "base": base})
    out.append("\t</append>\n")
    return "".join(out)

# E9 (the ideas design, radio commands): the supply crate an Allied enclave drops when the player calls
# it on the radio, one class per kind of group (ScEnclaves.Kinds; ScEncCalls.CrateClass names them, Config/loot.xml holds
# their containers). Hand-written like XNPC_SURVIVOR_OPS: this script rewrites the whole entityclasses.xml, and the game
# reads entity classes only from Config/entityclasses.xml. Vanilla's air drop crate is the base (VANILLA_CRATE).
ENCLAVE_DROP_KINDS = ["Growers", "Medics", "Militia", "Builders", "Roadcrew", "General"]
VANILLA_CRATE = "sc_General"
ENCLAVE_DROP_HEAD = """
\t<!-- HAND-WRITTEN BLOCK, emitted verbatim by Tools/gen_arsenal.py (ENCLAVE_DROP_CLASSES): edit it there, not here.

\t     E9's supply crates (the ideas design, radio commands): an Allied enclave called on the radio
\t     drops one of these near the player, the class of its kind of group (ScEncCalls.CrateClass). Each is vanilla's air
\t     drop crate (%(base)s: EntitySupplyCrate, its parachute, smoke and supply_drop map marker) with its own LootList,
\t     the container of the same name in Config/loot.xml: what that kind makes and a medium bundle of their resource.
\t     The DLL spawns it and registers it with the air drop director as vanilla's own crates are. -->
\t<append xpath="/entity_classes">
"""
ENCLAVE_DROP_XML = """\t\t<entity_class name="%(name)s" extends="%(base)s">
\t\t\t<property name="LootList" value="%(name)s"/>
\t\t</entity_class>
"""


def enclave_drop_classes():
    out = [ENCLAVE_DROP_HEAD % {"base": VANILLA_CRATE}]
    for k in ENCLAVE_DROP_KINDS:
        out.append(ENCLAVE_DROP_XML % {"name": "scEncDrop" + k, "base": VANILLA_CRATE})
    out.append("\t</append>\n")
    return "".join(out)


# MIL1 (the military design, 3.3.1): GRANITE's aimed crates - the standard drop (vanilla's own airDrop loot) and the seven
# supply drops (ScMilDrops.CrateClass names them; Config/loot.xml holds the supply drops' containers: two Large bundles of
# the resource). Hand-written like E9's above, emitted after them. MIL3 (3.3.2-3.3.3): the weapon and vehicle crates -
# their containers in Config/loot.xml are empty: the DLL fills them at the spawn (a rolled gun and its ammo; a vehicle's
# placeable, gas and repair kits).
MILITARY_DROP_RESOURCES = ["Food", "Water", "Meds", "Ammo", "Materials", "Fuel", "Luxury"]
MILITARY_DROP_FILLED = ["Weapon", "Vehicle"]
MILITARY_DROP_HEAD = """
\t<!-- HAND-WRITTEN BLOCK, emitted verbatim by Tools/gen_arsenal.py (MILITARY_DROP_CLASSES): edit it there, not here.

\t     MIL1's crates (the military design, 3.3.1): GRANITE's aimed drops, called from the radio's Military tab, land by
\t     the player who called them (ScMilDrops.CrateClass). Each is vanilla's air drop crate again (%(base)s) with its own
\t     LootList: the standard drop vanilla's own airDrop loot; a supply drop the container of the same name in
\t     Config/loot.xml, two Large bundles of its resource. The DLL spawns and registers them as E9's crates (ScDropCrates).
\t     MIL3's weapon and vehicle crates have empty containers of their own: the DLL puts in what was called at the spawn
\t     (a weapon drop's gun and its ammo, a vehicle drop's placeable, gas and repair kits). -->
\t<append xpath="/entity_classes">
"""
MILITARY_DROP_XML = """\t\t<entity_class name="%(name)s" extends="%(base)s">
\t\t\t<property name="LootList" value="%(loot)s"/>
\t\t</entity_class>
"""


def military_drop_classes():
    out = [MILITARY_DROP_HEAD % {"base": VANILLA_CRATE}]
    out.append(MILITARY_DROP_XML % {"name": "scMilDropStandard", "base": VANILLA_CRATE, "loot": "airDrop"})
    for k in MILITARY_DROP_RESOURCES + MILITARY_DROP_FILLED:
        out.append(MILITARY_DROP_XML % {"name": "scMilDrop" + k, "base": VANILLA_CRATE, "loot": "scMilDrop" + k})
    out.append("\t</append>\n")
    return "".join(out)


# Round EV3: the crate of a random event (<crate> in Config/sc_events.xml): the DLL's own class, EntityScCrate - vanilla's crate, but
# already there: no parachute, smoke or map mark.
EVENT_CRATE_XML = """
	<!-- HAND-WRITTEN BLOCK, emitted verbatim by Tools/gen_arsenal.py (EVENT_CRATE_XML): edit it there, not here.

	     Round EV3's crate of a random event (a crate in Config/sc_events.xml): vanilla's air drop crate (%(base)s), but already there when
	     somebody finds it - no parachute, no smoke, no mark on the map (EntityScCrate). An event can put another loot list in it. -->
	<append xpath="/entity_classes">
		<entity_class name="scEventCrate" extends="%(base)s">
			<property name="Class" value="EntityScCrate, SurvivorCommunity"/>
		</entity_class>
	</append>
"""


# M10 (DESIGN_M10_RAIDERS.md 2.1): SurvivorCommunity's raiders, hostile EntityAliveSDXV4 classes on 0-XNPCCore's player
# body. Keep in step with ScXnpc.DefaultRaiderClasses in the DLL and XnpcRaiderClasses in Config/blocks.xml. The tier
# (T1..T3) is the band the class stands for: it caps the weapons the DLL rolls (with the gamestage) and picks the
# raider's chance of leading with its ranged weapon (RaiderRangedShare; every raider carries both).
RAIDERS = ["scRaiderMaleT1", "scRaiderMaleT2", "scRaiderMaleT3",
           "scRaiderFemaleT1", "scRaiderFemaleT2", "scRaiderFemaleT3"]
# The XNPC bases they extend (one per sex: the female base carries the female mass, tags and sound bank) and the vanilla
# archetype each leaf names: EModelSdcsNpc.Init builds no model when the class archetype is missing, and the DLL swaps
# it for SC's own look before the first build anyway (Patches_Xnpc X1).
RAIDER_BASE = {True: "npcSdcsBase", False: "npcSdcsBaseFemale"}
RAIDER_TEMPLATE = {True: "scRaiderTemplate", False: "scRaiderFemaleTemplate"}
RAIDER_ARCHETYPE = {True: "Clark", False: "Anne"}
# npc and human make SCore's IsHuman true (its door opener), bandit matches SCore's HumanTags / faction tags, sdcsnpc is
# XNPC's own body tag, and no_voice keeps Voice Control's chat component (barks, hiring, its door flag) off them.
RAIDER_TAGS = "entity,%s,npc,human,bandit,sdcsnpc,no_voice"
# M10 round 3: the old raiders' map markers (XNPC's npcBandit templates; vanilla's zombies carry the same three). The DLL
# registers them for a raider body (Patches_Xnpc X11): SCore's V4 only ever registers a companion's marker. clear_sleeper
# is the red dot a sleeper shows inside a clear quest's bounds. Every name must be a vanilla nav_object_class.
RAIDER_NAV_OBJECT = "twitch_spawn,twitch_spawn_other,clear_sleeper"
# M10 round 3 (DESIGN_M10_RAIDERS.md 2.9): kill XP from the pair. The class's ExperienceGain (600, the old melee raider's)
# is raised by this cvar, which the DLL writes from the raider's ranged weapon (ScLoadout.RaiderXpCvar, SetRaiderXp:
# bow +33/+67%, firearm +50/+100/+133% by tier); vanilla evaluates the passive on the killed raider (EntityPlayer.AddKillXP).
RAIDER_XP_CVAR = "sc_raiderXp"

# The template, emitted once per sex. XML comments may not contain two dashes. Speeds are LITERAL m/s on a V4 body;
# the chase (run) uses MoveSpeedPanic, and XNPC runs at x1.6 above 2.75 (DESIGN_M10_RAIDERS.md 2.11, probe P9).
RAIDER_TEMPLATE_XML = """
\t\t<entity_class name="%(name)s" extends="%(base)s">
\t\t\t<property name="UserSpawnType" value="None"/>
\t\t\t<property name="Faction" value="bandits"/>
\t\t\t<property name="IsEnemyEntity" value="true"/>
\t\t\t<property name="Hirable" value="false"/>
\t\t\t<property name="IsQuestGiver" value="false"/>
\t\t\t<property name="AIPackages" value="NPCModCoreNoChat, SdcsNpcRangedAdvanced, SCRaider"/>
\t\t\t<property name="MoveSpeed" value="1.6"/>
\t\t\t<property name="MoveSpeedAggro" value="2.9, 3.1"/>
\t\t\t<property name="MoveSpeedPanic" value="2.9"/>
\t\t\t<property name="BagItems" value="none"/>
\t\t\t<property name="HarvestItems" value="none"/>
\t\t\t<property name="ExperienceGain" value="600"/>
\t\t\t<property name="Titles" value="Raider"/>
\t\t\t<property name="NavObject" value="%(nav)s"/>
\t\t\t<property class="ItemsOnEnterGame">
\t\t\t\t<property name="GameModeSurvival" value="meleeWpnClubT0WoodenClub"/>
\t\t\t\t<property name="GameModeSurvivalSP" value="meleeWpnClubT0WoodenClub"/>
\t\t\t\t<property name="GameModeSurvivalMP" value="meleeWpnClubT0WoodenClub"/>
\t\t\t</property>
\t\t\t<effect_group name="SurvivorCommunity worn armor scale">
\t\t\t\t<passive_effect name="PhysicalDamageResist" operation="perc_add" value="%(armor)s"/>
\t\t\t\t<passive_effect name="PhysicalDamageResist" operation="base_add" value="@sc_classicresist"/>
\t\t\t</effect_group>
\t\t\t<effect_group name="SurvivorCommunity raider">
\t\t\t\t<passive_effect name="LandMineImmunity" operation="base_set" value="0"/>
\t\t\t\t<passive_effect name="ExperienceGain" operation="perc_add" value="@%(xp)s"/>
\t\t\t</effect_group>
\t\t</entity_class>
"""
RAIDER_LEAF_XML = """\t\t<entity_class name="%(name)s" extends="%(template)s">
\t\t\t<property name="UserSpawnType" value="Menu"/>
\t\t\t<property name="Archetype" value="%(archetype)s"/>
\t\t\t<property name="IsMale" value="%(male)s"/>
\t\t\t<property name="Tags" value="%(tags)s"/>
\t\t\t<property name="Names" value="%(names)s"/>
\t\t</entity_class>
"""

def raider(male, tier):
    n = "scRaider%sT%d" % ("Male" if male else "Female", tier)
    if n not in RAIDERS: raise SystemExit("no raider class %s in RAIDERS" % n)
    return n

# ------------------------------------------------------------------------------------------------------------
xnpc_classes = ET.parse(os.path.join(XNPC, "entityclasses.xml")).getroot()
xnpc_items = ET.parse(os.path.join(XNPC, "items.xml")).getroot()
van_items = ET.parse(os.path.join(VAN, "items.xml")).getroot()

def one(root, xp, **kw):
    r = root.xpath(xp, **kw)
    return r[0] if r else None

def cls(name): return one(xnpc_classes, "//entity_class[@name=$n]", n=name)
def xitem(name): return one(xnpc_items, "//item[@name=$n]", n=name)
def vitem(name): return one(van_items, "//item[@name=$n]", n=name)

def vprop(item, name, klass=None):
    """A vanilla item property, following vanilla Extends for the value."""
    seen = 0
    while item is not None and seen < 5:
        base = item if klass is None else one(item, "property[@class=$c]", c=klass)
        if base is not None:
            p = one(base, "property[@name=$n]", n=name)
            if p is not None: return p.get("value")
        ext = one(item, "property[@name='Extends']")
        item = vitem(ext.get("value")) if ext is not None else None
        seen += 1
    return None

def class_items_on_enter(template_name):
    """ItemsOnEnterGame of a framework template, walking extends."""
    c = cls(template_name); hops = 0
    while c is not None and hops < 8:
        b = one(c, "property[@class='ItemsOnEnterGame']/property[@name='GameModeSurvival']")
        if b is not None: return b.get("value")
        c = cls(c.get("extends")) if c.get("extends") else None; hops += 1
    return None

problems = []
for token, cat, kind, tier, van in WEAPONS:
    for t in ("npcAdvanced%sTemplate" % cat, "npc%sTemplate" % cat):
        if cls(t) is None: problems.append("missing framework template " + t)
    if van and vitem(van) is None: problems.append("missing vanilla item " + van)
if problems:
    print("\n".join(problems)); sys.exit(1)

# ------------------------------------------------------------------------------------------------------------
# entity classes (M10): two raider templates (one per sex) and the six leaves, then the survivor ops
# ------------------------------------------------------------------------------------------------------------
for male in (True, False):                        # the bases and archetypes the classes name must exist
    if cls(RAIDER_BASE[male]) is None: raise SystemExit("raider base %s is not in 0-XNPCCore's entityclasses.xml" % RAIDER_BASE[male])
van_arch = ET.parse(os.path.join(VAN, "archetypes.xml")).getroot()
for male in (True, False):
    if not van_arch.xpath("//archetype[@name=$n]", n=RAIDER_ARCHETYPE[male]):
        raise SystemExit("raider archetype %s is not in vanilla archetypes.xml" % RAIDER_ARCHETYPE[male])
van_nav = ET.parse(os.path.join(VAN, "nav_objects.xml")).getroot()
for nav in RAIDER_NAV_OBJECT.split(","):         # NavObject.SetupNavObjectClass skips an unknown name silently
    if not van_nav.xpath("//nav_object_class[@name=$n]", n=nav):
        raise SystemExit("raider NavObject %s is not a vanilla nav_object_class" % nav)

out = []
out.append('<?xml version="1.0" encoding="UTF-8" ?>\n<configs>\n')
out.append("""\t<!-- GENERATED by Tools/gen_arsenal.py - edit RAIDERS and RAIDER_TEMPLATE_XML there, not this file.

\t     SurvivorCommunity's raiders (M10, DESIGN_M10_RAIDERS.md): hostile classes on 0-XNPCCore's player body, the body
\t     the community's survivors use. Each sex has a template on XNPC's base (npcSdcsBase, npcSdcsBaseFemale: Class
\t     EntityAliveSDXV4, the player body, NPCID npcSdcsTest) holding everything but the leaf's name, archetype, sex,
\t     tags and names; the leaves scRaider{Male,Female}T{1,2,3} are what spawns. The tier is the band the class stands
\t     for (T1 early, T2 middle, T3 late), as for the survivors.
\t     Hostile by class properties alone: Faction bandits (they hate players, survivors and zombies, never each other),
\t     IsEnemyEntity true (enemy spawn rules, EnemyCount, headshot rules, killall), Hirable and IsQuestGiver false. AI:
\t     XNPC's NPCModCoreNoChat (idle, wander) and SdcsNpcRangedAdvanced (the package that fires a vanilla gun on action 0
\t     and melees on class 0), plus SC's SCRaider (Config/utilityai.xml: a ranged approach and investigating noise).
\t     The SurvivorCommunity DLL owns the rest (ScXnpc's raider set, XnpcRaiderClasses in blocks.xml): SC's looks with
\t     raider gear, a pair of vanilla weapons rolled per raider and which one it leads with, a finite stack of ammo in the bag, no
\t     XNPC kill levels, items only healing, and a backpack on death. Their ItemsOnEnterGame is a wooden club only so
\t     that nothing hands them XNPC's endlessly refilled 9 mm if the DLL cannot arm them; the DLL rewrites it.
\t     no_voice keeps Voice Control off them; npc and human give them SCore's door opener (unlocked doors).
\t     BagItems none builds an empty bag (their ammo and meds live there); HarvestItems none gives them no inventory
\t     window. LandMineImmunity 0 undoes npcSdcsBase's 1. Speeds are literal m/s on this body.
\t     NavObject: the old raiders' map markers (the red dot of a sleeper inside a clear quest); the DLL registers them
\t     for a raider body, which SCore's EntityAliveSDXV4 does only for a companion. Kill XP: ExperienceGain 600 (the old
\t     melee raider's), raised by the cvar %s the DLL writes from the pair's ranged weapon: a bow
\t     798 or 1002, a firearm 900, 1200 or 1398 by tier. -->
\t<append xpath="/entity_classes">
""" % RAIDER_XP_CVAR)
for male in (True, False):
    out.append(RAIDER_TEMPLATE_XML % {"name": RAIDER_TEMPLATE[male], "base": RAIDER_BASE[male], "armor": "@" + ARMOR_CVAR,
                                      "nav": RAIDER_NAV_OBJECT, "xp": RAIDER_XP_CVAR})
    for n in RAIDERS:
        if ("Female" not in n) != male: continue
        out.append(RAIDER_LEAF_XML % {"name": n, "template": RAIDER_TEMPLATE[male], "archetype": RAIDER_ARCHETYPE[male],
                                      "male": "true" if male else "false", "tags": RAIDER_TAGS % ("male" if male else "female"),
                                      "names": NAMES[("r", male)]})
out.append("\t</append>\n")
for n in XNPC_SURVIVORS:                          # the ops below would silently match nothing for a renamed class
    if cls(n) is None: raise SystemExit("XNPC survivor class %s is not in 0-XNPCCore's entityclasses.xml - update XNPC_SURVIVORS" % n)
out.append(xnpc_survivor_ops())
child_ops, xnpc_children = xnpc_child_ops()
out.append(child_ops)
out.append(soldier_classes())            # round MIL6: after the child ops (their comment)
if not ET.parse(os.path.join(VAN, "entityclasses.xml")).getroot().xpath("//entity_class[@name=$n]", n=VANILLA_CRATE):
    raise SystemExit("the vanilla supply crate %s is not in entityclasses.xml - update VANILLA_CRATE" % VANILLA_CRATE)
# round R1: the raider-bandit block (bandit_block, below) needs the weapon tables built further down, so the file is
# finished and written there, after them: the old raiders, the survivor ops, X1's child ops, R1's block, E9's crates
ec_out = out

# ------------------------------------------------------------------------------------------------------------
# entity groups + biome spawning: our own layer, which is what the framework's own guide asks add-ons to do
# ------------------------------------------------------------------------------------------------------------
# These two used to be one thing: our leaves were appended into the framework's own groups, sharing the 3 points
# of NPC against 97 points of "none" that its groups carry. That worked out at 0.4% per roll, which is roaming
# for an hour and meeting nobody. They now have their own groups and their own <spawn> entries - "layer on top,
# rather than replace", per the guide at the top of 0-XNPCCore/Config/spawning.xml - so the rate below is ours
# alone and does not move when NPC packs are installed or removed.
#
# What CHANCE actually is (SpawnManagerBiomes.SpawnUpdate + ChunkAreaBiomeSpawnData, 3.2 decompile): the world is
# diced into 80x80 m areas, and an area rolls one <spawn> entry at a time against its entity group. A "none" hit
# burns that entry for that area until respawndelay has passed (DecMaxCount), so each area gives one real roll
# per entry per respawndelay - and CHANCE is exactly the odds of that roll being one of ours. RESPAWN is in game
# days. For scale, the framework's own sample cast rolled about 1-4% per area (by band) before W0 removed its biome
# spawns, so these are now the only wild NPCs. SURVIVOR_CHANCE and its spawn entries are SC's tuned rates, and since
# the XNPCCore migration they spawn 0-XNPCCore's survivors (decision D10).
SURVIVOR_CHANCE, SURVIVOR_RESPAWN = 0.06, 0.5
RAIDER_CHANCE, RAIDER_RESPAWN = 0.04, 1.0
# The survivors' groups (D10): each band holds the 0-XNPCCore survivor class of its tier, both sexes alike - T1 early,
# T2 middle, T3 late. The class's tier caps the weapons the DLL rolls for it, together with the gamestage (ScLoadout
# TierCap), so the place and time of day still decide how well armed a survivor can be. The raiders' groups (M10) are
# the same shape with SC's raider classes: no weapon mix here any more - the DLL rolls each raider's full pair (its
# ranged weapon a firearm at RaiderFirearmChance, 12%) and its lead: the ranged weapon at RaiderRangedShare by class
# tier (the old bands' 30/40/50%), else the melee weapon (Config/blocks.xml).
BAND_TIER = {"GS01": 1, "GS50": 2, "GS100": 3}
SURVIVOR_BAND_TIER = BAND_TIER

def xnpc_survivor(male, tier):
    n = "npcSdcsSurvivor%sT%d" % ("Male" if male else "Female", tier)
    if n not in XNPC_SURVIVORS: raise SystemExit("no 0-XNPCCore survivor class %s in XNPC_SURVIVORS" % n)
    return n

def survivor_band(band):
    """(class, weight) for a survivor band: its tier's two classes, one per sex, at equal weight."""
    return [(xnpc_survivor(True, BAND_TIER[band]), 0.5), (xnpc_survivor(False, BAND_TIER[band]), 0.5)]

def raider_band(band):
    """(class, weight) for a raider band: its tier's two raider classes, one per sex, at equal weight."""
    return [(raider(True, BAND_TIER[band]), 0.5), (raider(False, BAND_TIER[band]), 0.5)]

SIDES = (("s", "Survivor", SURVIVOR_CHANCE, SURVIVOR_RESPAWN),
         ("r", "Raider", RAIDER_CHANCE, RAIDER_RESPAWN))
BIOMES = ["pine_forest", "burnt_forest", "desert", "snow", "wasteland"]
# one <spawn> per place and time of day, same layout the framework uses: place, time, group, tags, notags. Round GE1
# (2026-12-03, the user: day spawns scale with the gamestage): Wild Day and Town Day call groups of their own, the GS01
# band's classes, so the DLL can tell a pick of theirs (ScLoadout.DayFloor raises it from T1 to T2 or T3 by the
# gamestage: TownDayT2Gamestage, ... in blocks.xml); GS01 itself stays for the bands and enclaves that call it by name.
DAY_GROUPS = {"GS01Wild": "GS01", "GS01Town": "GS01"}        # group -> the band whose classes it holds
PLACES = [("Wild", "Day",   "GS01Wild", None,                 "commercial,industrial,downtown"),
          ("Wild", "Night", "GS50",  None,                    "commercial,industrial,downtown"),
          ("Town", "Day",   "GS01Town", "commercial,industrial", "downtown"),
          ("Town", "Night", "GS100", "commercial,industrial", "downtown"),
          ("City", "Day",   "GS50",  "downtown",              None),
          ("City", "Night", "GS100", "downtown",              None)]

# ------------------------------------------------------------------------------------------------------------
# W0: no NEW pack NPCs while this mod is installed (the user's call, 2026-09-30). Existing ones stay and keep their
# behaviour; the class definitions are untouched, so saves holding them still load. The framework's sample cast
# (Nurse, Baker, Harley, the NPC fox - and any character pack that inserts next to them) spawns from:
#  * its own biome <spawn> entries (0-XNPCCore/Config/spawning.xml) - removed;
#  * the sleeper groups behind its S_-Group_NPC_* POI volumes (gamestages.xml spawners NPC*Horde). No installed
#    POI uses them today (only its own testonly prefabs), an NPC POI pack would.
# A group cannot just be emptied (EntityGroupsFromXml throws "Empty entity groups not allowed!") and "none" must
# never be entry 0 (see below), so in EVERY framework group (the now-uncalled biome ones too, in case a later mod
# calls them again) each human pack NPC becomes our player-body class with the same framework weapon and the
# group's side, at the same probability split over both sexes. All element children are replaced (<e> and the
# older <entity>), which also drops whatever a character pack inserted there. Groups whose other members are
# vanilla animals only lose the pack NPC. Rerun after a 0-XNPCCore update: the lists come from its files.
#
# 0-XNPCCore 3.2's own player-body survivors, npcSdcsSurvivor{Male,Female}T1-T3 (EntityAliveSDXV4, model
# EModelSdcsNpc), are the community's survivors since the XNPCCore migration (XNPC_SURVIVORS): ours, not pack NPCs.
# Its sleeper groups that list them keep them as they are. A human pack NPC becomes the class of the tier its framework
# weapon has (tier 0 -> T1, 1 -> T2, 2 -> T3), both sexes: in a friendly group the survivor class, in a hostile group
# SC's raider class (M10-D9; the raider's own weapons are then rolled by the DLL at that tier's cap). Its own biome
# spawns of them stay removed (D10): ours call them.
# Any other EntityAliveSDXV4 class in a group (none today) stops the generator, to be mapped by hand.
#
# Round X2 (0-XNPCCore 3.4.03): its own bandits (EntityAliveSDXV4 with the bandit tag: npcSdcsBandit{Melee,Ranged} at
# tier 1, npcSdcsBandit{Male,Female}T2/T3, the sentries) now fill the framework's bandit sleeper groups (npcBandits*,
# npcDuke*, npcWhisperers*, npcHarley*) by tier and roam the biomes through npcSdcsBanditGroupT1-T3. In a group W0
# swaps they become SC's raider of the same tier, both sexes, as a pack NPC does. Its own bandit groups stay as they
# are - npcSdcsBandit* (its biome tiers and their mates) and the sentry groups behind its POI guard spawn blocks - but
# their biome <spawn> entries are removed: SC's raiders stay the only roaming raiders (the user's call, 2026-11-09).
# ------------------------------------------------------------------------------------------------------------
CLASS_INDEX = {}                                  # name -> element; the framework's definition wins over vanilla's
for root in (xnpc_classes, ET.parse(os.path.join(VAN, "entityclasses.xml")).getroot()):
    for e in root.iter("entity_class"):
        CLASS_INDEX.setdefault(e.get("name"), e)

def any_class(name):
    return CLASS_INDEX.get(name)

def class_chain(name):
    out = []
    while name and len(out) < 40:
        out.append(name)
        e = any_class(name)
        if e is None: break
        name = e.get("extends")
    return out

def class_prop(name, prop):
    for n in class_chain(name):
        e = any_class(n)
        p = one(e, "property[@name=$p]", p=prop) if e is not None else None
        if p is not None: return p.get("value")
    return None

def is_ours(name):
    """One of the community's classes: our raiders, or the 0-XNPCCore survivors the community owns."""
    return bool(name) and (name in RAIDERS or name in XNPC_SURVIVORS)

def is_pack_npc(name):
    """A framework NPC (EntityAliveSDX / EntityAliveSDXV4 / EntityNPCBandit) that is not one of ours."""
    if not name or name == "none" or is_ours(name): return False
    c = class_prop(name, "Class") or ""
    return "EntityAliveSDX" in c or "EntityNPCBandit" in c

FRAMEWORK_CATS = set(cat for _, cat, _, _, van in WEAPONS if van is None)
BASE_TOKEN = dict((cat, tok) for tok, cat, _, _, van in WEAPONS if van is None)   # AK47 -> Rifle

def framework_cat(name):
    """The framework weapon a pack NPC carries, from its npc[Advanced|Bandit|BM]<Cat>Template ancestor, or None."""
    for n in class_chain(name):
        m = re.match(r"^npc(?:Advanced|Bandit|BM)?(\w+?)Template$", n)
        if m and m.group(1) in FRAMEWORK_CATS: return m.group(1)
    return None

TOKEN_TIER = dict((tok, tier) for tok, cat, kind, tier, van in WEAPONS)

def is_v4_npc(name):
    """An EntityAliveSDXV4 class of 0-XNPCCore that is not one of the six survivors we own (npcSdcsTest, npcSdcsMaleM60,
    ...). Our raiders are SC's classes, not in CLASS_INDEX, so they never answer here (and is_pack_npc skips them first)."""
    return (class_prop(name, "Class") or "").startswith("EntityAliveSDXV4")

def fmt_p(p):
    """A probability as plain decimals (the 0.001 sleeper weights split many ways would print as 1e-05 with %g)."""
    t = ("%.8f" % p).rstrip("0").rstrip(".")
    if t in ("", "0"): raise SystemExit("W0: probability %r rounds to 0" % p)
    return t

def is_pack_animal(name):
    """An NPC-framework animal (the NPC fox rides npcAnimalMeleeTemplate): dropped, never swapped."""
    return any(re.match(r"^npcAnimal", n) for n in class_chain(name))

def is_sdcs_bandit(name):
    """X2: one of 0-XNPCCore's own bandits (3.4.02+): an EntityAliveSDXV4 class with the bandit tag."""
    return is_v4_npc(name) and "bandit" in [t.strip() for t in (class_prop(name, "Tags") or "").split(",")]

def sdcs_bandit_tier(name):
    """X2: its tier from the class name (npcSdcsBandit*T2 / *T3); the tier-1 classes carry none."""
    m = re.search(r"T([23])$", name)
    return int(m.group(1)) if m else 1

def is_sdcs_bandit_group(gname, names):
    """X2: one of 0-XNPCCore's own bandit groups, left as they are: its biome tiers and their mates (npcSdcsBandit*)
    and the sentry groups its POI guard spawn blocks call (every member a sentry)."""
    if gname.startswith("npcSdcsBandit"): return True
    return bool(names) and all(is_sdcs_bandit(n) and "Sentry" in n for n in names)

def is_sdcs_survivor_child(name):
    """The nc4 review (m5): 0-XNPCCore's own child of one of the six survivors we own (3.4.07's friendly sentries,
    npcSdcsSurvivorSentry*): an EntityAliveSDXV4 class, not one of its bandits, whose chain reaches XNPC_SURVIVORS."""
    return is_v4_npc(name) and not is_sdcs_bandit(name) and any(c in XNPC_SURVIVORS for c in class_chain(name)[1:])

def is_sdcs_sentry_group(names):
    """The nc4 review (m5): one of 0-XNPCCore's friendly sentry groups (3.4.07, for its sleeper group
    S_-Group_NPC_Survivors_Sentry), left as it is like its bandit groups: every member but "none" is such a child with
    SdcsSentry true. Its sentries extend our survivor classes, so they wear SC's class changes and give back the parent's
    look, bag, harvest items and names through the child ops below."""
    real = [n for n in names if n and n != "none"]
    return bool(real) and all(is_sdcs_survivor_child(n) and (class_prop(n, "SdcsSentry") or "").strip().lower() == "true" for n in real)

def swap_kind(name):
    """'human' (swap for ours), 'animal' (drop), or stop: a human pack NPC with no known framework weapon, or an
    0-XNPCCore V4 class we do not own, would otherwise lose its share silently. X2: 0-XNPCCore's own bandits are human."""
    if is_sdcs_bandit(name): return "human"
    if is_v4_npc(name): raise SystemExit("W0: 0-XNPCCore class %s is in a spawn group and is not one of XNPC_SURVIVORS - map it by hand" % name)
    if framework_cat(name): return "human"
    if is_pack_animal(name): return "animal"
    raise SystemExit("W0: pack NPC %s has no framework weapon template (chain %s) - map it by hand" % (name, class_chain(name)))

def xpath_names(names):
    return " or ".join("@name='%s'" % n for n in names)

ours = set(RAIDERS) | set(XNPC_SURVIVORS)
xnpc_spawn_groups = set(e.get("entitygroup") for e in
                        ET.parse(os.path.join(XNPC, "spawning.xml")).getroot().iter("spawn") if e.get("entitygroup"))
w0_spawns, w0_swap, w0_drop = [], {}, {}
for grp in ET.parse(os.path.join(XNPC, "entitygroups.xml")).getroot().iter("entitygroup"):
    gname = grp.get("name")
    kids = [e for e in grp if isinstance(e.tag, str)]
    ents = [(e.get("n") or e.get("name"), float(e.get("p") or e.get("prob") or 1)) for e in kids]
    pack = [n for n, _ in ents if is_pack_npc(n)]
    # D10: the framework's own biome spawns of its survivors stay removed - ours call those classes now - while
    # the group itself is left as it is (nothing else spawns it)
    if gname in xnpc_spawn_groups and any(n in XNPC_SURVIVORS for n, _ in ents) and gname not in w0_spawns:
        w0_spawns.append(gname)
    # X2: the same for its own bandits' biome spawns; its own bandit groups stay as they are
    if gname in xnpc_spawn_groups and any(is_sdcs_bandit(n) for n, _ in ents) and gname not in w0_spawns:
        w0_spawns.append(gname)
    if is_sdcs_bandit_group(gname, [n for n, _ in ents]): continue
    if is_sdcs_sentry_group([n for n, _ in ents]): continue        # the nc4 review (m5): its friendly sentries stay too
    if not pack: continue
    if (grp.text or "").strip(): raise SystemExit("W0: %s holds flat-text entries - not handled" % gname)
    if any(e.tag != "e" for e in kids): raise SystemExit("W0: %s has non-<e> entries - not handled" % gname)
    humans = [n for n in pack if swap_kind(n) == "human"]
    if not humans:                                # only pack animals (the NPC fox) among other members
        rest = [n for n, _ in ents if n not in pack]
        if not rest or rest[0] == "none": raise SystemExit("W0: dropping %s would leave %s empty or 'none'-first" % (pack, gname))
        w0_drop[gname] = tuple(sorted(set(pack)))
        continue                                  # its spawn entries stay: they still bring the vanilla animals
    if gname in xnpc_spawn_groups and gname not in w0_spawns:   # its biome groups: the <spawn> entries go, and the group is swapped
        w0_spawns.append(gname)
    # the group's side, not each NPC's: the framework files its one friendly Harley (npcHarleyKnife, an
    # EntityAliveSDX) among the bandits, and a survivor has no place in a bandit camp
    bandits = sum(1 for n in humans if "EntityNPCBandit" in (class_prop(n, "Class") or "") or is_sdcs_bandit(n))
    hostile = bandits * 2 >= len(humans)
    if 0 < bandits < len(humans) and min(bandits, len(humans) - bandits) * 4 > len(humans):
        raise SystemExit("W0: %s mixes %d bandits with %d friendlies - pick its side by hand" % (gname, bandits, len(humans) - bandits))
    if hostile and any(n in XNPC_SURVIVORS for n, _ in ents):
        raise SystemExit("W0: 0-XNPCCore survivors in hostile group %s - pick its side by hand" % gname)
    new = []                                      # (name, p) in the framework's order, duplicates summed
    for n, p in ents:
        if not is_pack_npc(n):
            subs = [(n, p)]
        elif swap_kind(n) == "animal":
            subs = []                             # a pack animal inside a human group: dropped
        else:                                     # the class of its weapon's tier, the group's side (M10-D9)
            tier = sdcs_bandit_tier(n) if is_sdcs_bandit(n) else TOKEN_TIER[BASE_TOKEN[framework_cat(n)]] + 1
            subs = [((raider if hostile else xnpc_survivor)(male, tier), p / 2.0) for male in (True, False)]
        for sn, sp in subs:
            if sn != "none" and is_pack_npc(sn): raise SystemExit("W0: %s still holds pack NPC %s" % (gname, sn))
            if sn.startswith(("scSurvivor", "scRaider", "npcSdcsSurvivor")) and sn not in ours: raise SystemExit("W0: no class " + sn)
            for i, (en, ep) in enumerate(new):
                if en == sn: new[i] = (en, ep + sp); break
            else:
                new.append((sn, sp))
    if not new or new[0][0] == "none": raise SystemExit("W0: %s would be empty or 'none'-first" % gname)
    w0_swap[gname] = tuple(new)
if not w0_spawns or not w0_swap: raise SystemExit("W0: found no framework pack groups - did 0-XNPCCore change?")
# X2 (Fable review, finding 2): biome spawn groups an older 0-XNPCCore still spawns (3.4.02 and before: its sample cast's
# FriendlyCore and Harley groups) stay in the remove list, so the generated file is right on either version; a name the
# installed version no longer spawns costs nothing in the xpath
for gname in ("npcFriendlyCoreGroupGS01", "npcFriendlyCoreGroupGS50", "npcFriendlyCoreGroupGS100",
              "npcHarleyGroupGS01", "npcHarleyGroupGS50", "npcHarleyGroupGS100"):
    if gname not in w0_spawns: w0_spawns.append(gname)
w0_swap_sets = {}                                 # identical replacement lists share one remove + append
for gname in sorted(w0_swap): w0_swap_sets.setdefault(w0_swap[gname], []).append(gname)
w0_drop_sets = {}
for gname in sorted(w0_drop): w0_drop_sets.setdefault(w0_drop[gname], []).append(gname)

g = ['<?xml version="1.0" encoding="UTF-8" ?>\n<configs>\n']
g.append("""\t<!-- GENERATED by Tools/gen_arsenal.py - edit SURVIVOR_CHANCE and RAIDER_CHANCE there, not this file.

\t     Our own groups, called by our own spawn entries in spawning.xml, so our rate is independent of the NPC
\t     framework's and of whatever character packs are installed. Each group is one roll: "none" is the odds of
\t     that roll producing nobody, and the rest is split over the classes.
\t     Survivors are 0-XNPCCore's npcSdcsSurvivor classes (decision D10), both sexes, the tier of the band: T1 early,
\t     T2 middle, T3 late. They carry no weapon of their own: the SurvivorCommunity DLL rolls a melee weapon and a bow,
\t     crossbow or (at SurvivorFirearmChance) firearm for each, capped by the class's tier and the gamestage.
\t     Raiders are SurvivorCommunity's scRaider classes (M10), both sexes, the tier of the band, laid out the same
\t     way. They carry no weapon of their own either: the DLL rolls each one's pair (a firearm at RaiderFirearmChance,
\t     12%, capped by the class's tier and the gamestage) and its lead, the ranged weapon at RaiderRangedShare (by
\t     default 30% / 40% / 50% for T1 / T2 / T3), else the melee weapon. "none" must never be the first entry: EntityGroups.IsEnemyGroup reads
\t     entry 0 to decide whether the group is hostile, and a raider there makes the raider groups enemy groups. -->

\t<append xpath="/entitygroups">
""")
for side, tag, chance, _ in SIDES:
    for group in ("GS01", "GS50", "GS100") + tuple(sorted(DAY_GROUPS)):
        band = DAY_GROUPS.get(group, group)
        entries = survivor_band(band) if side == "s" else raider_band(band)
        rel = sum(w for _, w in entries)
        total = 100.0 * chance
        g.append('\n\t\t<!-- %d entries sharing %.2f in 100%s -->\n' % (len(entries), total,
                 "; %s Day's own (round GE1: the DLL raises its picks by the gamestage)" % ("Wild" if group.endswith("Wild") else "Town")
                 if group in DAY_GROUPS else ""))
        g.append('\t\t<entitygroup name="sc%sGroup%s">\n' % (tag, group))
        for n, w in entries:
            g.append('\t\t\t<e n="%s" p="%.5f"/>\n' % (n, total * w / rel))
        g.append('\t\t\t<e n="none" p="%.2f"/>\n' % (100.0 - total))
        g.append('\t\t</entitygroup>\n')
g.append("\t</append>\n")
g.append("""
\t<!-- W0: no new pack NPCs while SurvivorCommunity is installed (Nurse, Baker, Harley, the NPC fox, and whatever a
\t     character pack inserts next to them). These are the framework's own groups: the sleeper groups behind its
\t     S_-Group_NPC_* POI volumes, and its biome groups (their spawn entries are removed in spawning.xml). A group may
\t     not be empty (the game throws at load) and "none" must not come first, so each pack NPC becomes one of ours at
\t     the same probability split over both sexes, the class of its weapon's tier (T1 for a tier 0 weapon, T2 for
\t     tier 1, T3 for tier 2): in a friendly group the 0-XNPCCore survivor class, in a hostile group SurvivorCommunity's
\t     raider class. 0-XNPCCore's own survivors are ours and stay where its groups list them. Groups that also hold
\t     vanilla animals only lose the pack NPC. %d groups swapped, %d trimmed. -->
""" % (len(w0_swap), len(w0_drop)))
for entries, names in sorted(w0_swap_sets.items(), key=lambda kv: kv[1][0]):
    sel = "/entitygroups/entitygroup[%s]" % xpath_names(names)
    g.append('\n\t<remove xpath="%s/*"/>\n' % sel)            # <e> and the older <entity> rows alike
    g.append('\t<append xpath="%s">\n' % sel)
    for n, p in entries:
        g.append('\t\t<e n="%s" p="%s"/>\n' % (n, fmt_p(p)))
    g.append('\t</append>\n')
for packs, names in sorted(w0_drop_sets.items(), key=lambda kv: kv[1][0]):
    g.append('\n\t<remove xpath="/entitygroups/entitygroup[%s]/e[%s]"/>\n' % (
        xpath_names(names), " or ".join("@n='%s'" % n for n in packs)))
g.append("</configs>\n")
io.open(os.path.join(MOD, "entitygroups.xml"), "w", encoding="utf-8", newline="\n").write("".join(g))

s = ['<?xml version="1.0" encoding="UTF-8" ?>\n<configs>\n']
s.append("""\t<!-- GENERATED by Tools/gen_arsenal.py - edit SURVIVOR_RESPAWN, RAIDER_RESPAWN and PLACES there.

\t     Where our people turn up, mirroring the framework's own layout: wilderness carries the early band by day
\t     and the middle band at night, towns the early band by day and the late one at night, city centres the
\t     middle band by day and the late one at night. maxcount is 1 because two at a time visibly floods an area,
\t     and respawndelay is in game days. Every id must be unique within its biome - the game hashes it for the
\t     per-area spawn counter and throws on a collision. -->
""")
for biome in BIOMES:
    s.append('\n\t<append xpath="/spawning/biome[@name=\'%s\']">\n' % biome)
    for side, tag, _, delay in SIDES:
        for place, when, band, tags, notags in PLACES:
            a = 'id="sc%s%s%s" maxcount="1" respawndelay="%g" time="%s" entitygroup="sc%sGroup%s"' % (
                tag, place, when, delay, when, tag, band)
            if tags: a += ' tags="%s"' % tags
            if notags: a += ' notags="%s"' % notags
            s.append('\t\t<spawn %s/>\n' % a)
    s.append('\t</append>\n')
s.append("""
\t<!-- W0 and D10: no new pack NPCs while SurvivorCommunity is installed, and 0-XNPCCore's survivors spawn only at
\t     SurvivorCommunity's rates. The NPC framework's own biome spawns call these groups of its sample cast and of its
\t     survivors; removing the entries leaves our spawns above as the only wild NPCs. -->
\t<remove xpath="/spawning/biome/spawn[%s]"/>
""" % " or ".join("@entitygroup='%s'" % n for n in sorted(w0_spawns)))
s.append("</configs>\n")
io.open(os.path.join(MOD, "spawning.xml"), "w", encoding="utf-8", newline="\n").write("".join(s))

# ------------------------------------------------------------------------------------------------------------
# items.xml: nothing generated since M10 round 2. The old raiders' NPC weapon copies (meleeNPCSC*/gunNPCSC*) lived in a
# marked block; a file that still has it loses it here, markers included, and a second run finds nothing to change.
# ------------------------------------------------------------------------------------------------------------
BEGIN, END = "<!-- BEGIN GENERATED: NPC weapons (Tools/gen_arsenal.py) -->", "<!-- END GENERATED: NPC weapons -->"
ip = os.path.join(MOD, "items.xml")
src = io.open(ip, encoding="utf-8").read()
old_items_block = BEGIN in src
src = re.sub(r"\n?\t*" + re.escape(BEGIN) + r".*?" + re.escape(END) + r"\n?", "\n", src, flags=re.S)
if "NPCSC" in src: raise SystemExit("items.xml still names an NPCSC item outside the old marked block - remove it by hand")
io.open(ip, "w", encoding="utf-8", newline="\n").write(src)

# ------------------------------------------------------------------------------------------------------------
# blocks.xml: XnpcWeapons, the vanilla weapons the DLL arms the community's 0-XNPCCore survivors with (migration M7,
# decision D4). 0-XNPCCore's survivors use real player weapons, so each token of the table becomes the vanilla item
# behind it - its vanilla column, or the framework NPC item's CompatibleWeapon - with the token's kind, family and tier,
# so the survivors' tiers and firearm odds are the raiders'. EmptyHand and RocketL are left out (no fists as a weapon,
# no rocket launcher outside its own class). A marked block inside the config block, replaced on every run.
#
# The user's tier rule (2026-10-08, for every weapon since 2026-10-09: "T2 NPCs must not get T0 gear"), by the tier in
# the item's name (meleeWpnClubT0WoodenClub T0, gunMGT1AK47 T1; Combat Sandbox shows it as "(T1)"): T1 NPCs carry T0 and
# T1 weapons (T1 a little rarer), T2 NPCs T1 and T2 (T2 rarer), T3 NPCs T2, T3 and T4 (T4 rarer). An NPC's tier is its
# class's (T1 = band 0); the gamestage picks the class when it spawns (ScLoadout.ClassByGamestage). Each row's bands=
# gives the weapon's own weight at band 0/1/2 (round GE1, 2026-12-03, the user: weight per item, not per group - before
# it a group= split its tier's weight over the family's weapons of that tier, so a lone T0 bow weighed as much as two T1
# bows together; the DLL still reads a group= when a config has one). The tier field is the first band it turns up in
# (the console, and DLLs from before bands=).
# ------------------------------------------------------------------------------------------------------------
TIER_RARE, TIER_RARER = 0.65, 0.4
TIER_BANDS = {0: (1.0, 0.0, 0.0), 1: (TIER_RARE, 1.0, 0.0), 2: (0.0, TIER_RARE, 1.0), 3: (0.0, 0.0, 1.0), 4: (0.0, 0.0, TIER_RARER)}

def fmt_w(x):
    return ("%.2f" % x).rstrip("0").rstrip(".")

def name_tier(item):
    """The tier in a weapon's item name: IZYgunT3ARAKM 3, gunMGT1AK47 1, meleeToolAxeT1IronFireaxe 1, Tminus1 0."""
    m = re.search(r"[A-Za-z]T(minus1|\d)", item)
    if not m: raise SystemExit("weapon %s has no T<n> in its name" % item)
    return 0 if m.group(1) == "minus1" else int(m.group(1))

def tier_value(item, fam, alias):
    """family,tier,alias,bands=a/b/c for a weapon by the tier in its name (round GE1: its own weight, no group= split)."""
    t = name_tier(item)
    if t not in TIER_BANDS: raise SystemExit("weapon %s is T%d, which no band takes" % (item, t))
    bands = TIER_BANDS[t]
    tier = next(i for i, x in enumerate(bands) if x > 0)
    return "%s,%d,%s,bands=%s" % (fam, tier, alias, "/".join(fmt_w(x) for x in bands)), tier, t

XW_BEGIN, XW_END = "<!-- BEGIN GENERATED: XnpcWeapons (Tools/gen_arsenal.py) -->", "<!-- END GENERATED: XnpcWeapons -->"
XNPC_WEAPONS = []                                 # (vanilla item, family, tier, token), the table's order
for token, cat, kind, tier, van in WEAPONS:
    if token in ("EmptyHand", "RocketL"): continue
    item = van
    if not item:
        npc = (class_items_on_enter("npc%sTemplate" % cat) or "").split(",")[0].strip()
        cw = one(xitem(npc), "property[@name='CompatibleWeapon']") if xitem(npc) is not None else None
        item = cw.get("value") if cw is not None else None
    if not item or vitem(item) is None: raise SystemExit("XnpcWeapons: %s has no vanilla weapon (framework item %s)" % (token, item))
    fam = family(token, kind)
    if fam not in ("melee", "bow", "firearm"): raise SystemExit("XnpcWeapons: %s is a %s" % (token, fam))
    if fam != "melee" and not vprop(vitem(item), "Magazine_items", "Action0"):
        raise SystemExit("XnpcWeapons: %s (%s) has no Action0 Magazine_items - 0-XNPCCore could not reload it" % (item, token))
    if any(x[0] == item for x in XNPC_WEAPONS): raise SystemExit("XnpcWeapons: %s twice in the table" % item)
    XNPC_WEAPONS.append((item, fam, tier, token))
bp = os.path.join(MOD, "blocks.xml")
src = io.open(bp, encoding="utf-8").read()
if src.count(XW_BEGIN) > 1 or src.count(XW_END) > 1: raise SystemExit("blocks.xml holds the XnpcWeapons markers more than once - fix it by hand")
if XW_BEGIN in src:
    src = re.sub(r"\t*" + re.escape(XW_BEGIN) + r".*?" + re.escape(XW_END) + r"\n", "", src, flags=re.S)
# after XnpcModelY (the last of the body switches) when it exists, else after XnpcBodyColliderLayers as before: the
# block then stays where it was, and the hand-written raider keys that follow it are never pulled above it
anchor = re.search(r'\n(\t*)<property name="XnpcModelY"[^\n]*\n', src) or re.search(r'\n(\t*)<property name="XnpcBodyColliderLayers"[^\n]*\n', src)
if anchor is None: raise SystemExit("blocks.xml: no XnpcModelY or XnpcBodyColliderLayers property to put XnpcWeapons after")
ind = anchor.group(1)
xw = [ind + XW_BEGIN + "\n",
      ind + "<!-- The vanilla weapons the community's 0-XNPCCore survivors and SurvivorCommunity's raiders carry, one melee\n"
      + ind + "     and one ranged each (a raider leads with one of them; some carry only the melee one, SurvivorMeleeOnlyChance /\n"
      + ind + "     RaiderMeleeOnlyChance); a ranged one is a firearm at SurvivorFirearmChance (a raider's at RaiderFirearmChance),\n"
      + ind + "     else a bow or crossbow. By the tier in the item's name: T1 NPCs carry T0/T1 weapons (T1 a little rarer), T2 NPCs\n"
      + ind + "     T1/T2 (T2 rarer), T3 NPCs T2/T3/T4 (T4 rarer). value = family (melee, bow, firearm), the first tier it turns up\n"
      + ind + "     at, the short name the console accepts, bands = its own weight for T1/T2/T3 NPCs (a group = would split one\n"
      + ind + "     weight over its weapons; none since GE1). Written by Tools/gen_arsenal.py from its weapon table: edit it there. -->\n",
      ind + '<property class="XnpcWeapons">\n']
for item, fam, tier, token in XNPC_WEAPONS:
    xw.append(ind + '\t<property name="%s" value="%s" />\n' % (item, tier_value(item, fam, token)[0]))
xw.append(ind + "</property>\n")
xw.append(ind + XW_END + "\n")
src = src[:anchor.end()] + "".join(xw) + src[anchor.end():]
io.open(bp, "w", encoding="utf-8", newline="\n").write(src)

# ------------------------------------------------------------------------------------------------------------
# blocks.xml, optional: IZY Classic's guns (IGP_Classic, whose items only exist with Combat_Sandbox_FLTR) for any
# survivor or raider while that pack is installed. The user's rule (2026-10-08), by the tier in the gun's name (Tminus1
# counts as T0): T1 NPCs carry T0/T1 guns, T1 a little rarer; T2 NPCs T1/T2, T2 a little rarer; T3 NPCs T2/T3/T4, T4
# rarer - the rule every weapon row above follows (tier_value). Left out (the IZY weapons research of
# 2026-10-08): IZY's melee weapons (the user's call), the duals (HoldType 67: no aim or reload pose on
# a body), the grenade launchers, the M134, the flamethrower, the Broken AR-15 (no ranged tag), the nailgun (nail ammo)
# and Combat Sandbox's not-ready items. IZY's 13 vanilla replacers keep their rows above (with the pack installed those
# names are IZY's guns, which Combat Sandbox names "AK-47 Machine Gun (T1)"). A top-level conditional, so without the
# pack none of it exists and nothing is logged.
# ------------------------------------------------------------------------------------------------------------
IZ_BEGIN, IZ_END = "<!-- BEGIN GENERATED: XnpcWeapons IZY Classic (Tools/gen_arsenal.py) -->", "<!-- END GENERATED: XnpcWeapons IZY Classic -->"
IZY_COND = "mod_loaded('IGP_Classic') and mod_loaded('Combat_Sandbox_FLTR')"
IZY_BANDS = TIER_BANDS
IZY_WEAPONS = [   # (item, family, alias, display) - the pack tier is the T<n> in the item name (Tminus1 = T0)
    ("IZYgunTminus1MusketM1777Rifle", "firearm", "Musket", "Musket Model 1777 (TS)"),
    ("IZYgunT0PistolLiberatorImprovisedPistol", "firearm", "Liberator", "FP-45 Liberator Pistol (T0)"),
    ("IZYgunT0SMGPIPEsubmachinegun", "firearm", "PipeSMG", "Pipe SMG (T0)"),
    ("IZYgunT145TACSMGMAC10", "firearm", "MAC10", "MAC-10 SMG (T1)"),
    ("IZYgunT1ARCabineM608SurvivalRifle", "firearm", "M608", "Model 608 Survival Rifle (T1)"),
    ("IZYgunT1BattleRifleBARbrowningautomaticrifle", "firearm", "BAR", "Browning Automatic Rifle (T1)"),
    ("IZYgunT1Pistol45M1917", "firearm", "M1917", "M1917 Revolver (T1)"),
    ("IZYgunT1Pistol45Type17C96", "firearm", "Type17", "Shanxi Type 17 Pistol (T1)"),
    ("IZYgunT1Pistol9Makarov", "firearm", "Makarov", "Makarov Pistol (T1)"),
    ("IZYgunT1SMGTec9submachinegun", "firearm", "Tec9", "Tec-9 SMG (T1)"),
    ("IZYgunT1SNIPERRIFLE762Mosinnagant", "firearm", "Mosin", "Mosin Nagant Rifle (T1)"),
    ("IZYgunT1TACCompactshotgunSuperShortty", "firearm", "SuperShorty", "Super-Shorty Shotgun (T1)"),
    ("IZYgunT1TradshotgunDoubleBarrelOverUnder", "firearm", "OverUnder", "Over-Under Shotgun (T1)"),
    ("IZYgunT245SMGM3Greasegun", "firearm", "GreaseGun", "M3 Grease Gun SMG (T2)"),
    ("IZYgunT2ARCabineCAR15", "firearm", "CAR15", "CAR-15 Rifle (T2)"),
    ("IZYgunT2ARSTG44N", "firearm", "StG44", "StG 44 Rifle (T2)"),
    ("IZYgunT2BattleRifleFNFALRifle", "firearm", "FAL", "FNN FAL Rifle (T2)"),
    ("IZYgunT2LMGLMG36", "firearm", "LMG36", "MG36 Machine Gun (T2)"),
    ("IZYgunT2LMGlightmachinegunRPD", "firearm", "RPD", "RPD Machine Gun (T2)"),
    ("IZYgunT2MarksManRifle762M1garandNavyconverted", "firearm", "M1Garand", "M1N Reserve Rifle (T2)"),
    ("IZYgunT2Pistol45M1911A1", "firearm", "M1911", "M1911 Pistol (T2)"),
    ("IZYgunT2SMGUZIsubmachinegun", "firearm", "Uzi", "UZI SMG (T2)"),
    ("IZYgunT2TradshotgunLeveractionShotgunModel1887", "firearm", "Model1887", "Model 1887 Shotgun (T2)"),
    ("IZYgunT345SMGM1thompson", "firearm", "Thompson", "M1 Thompson SMG (T3)"),
    ("IZYgunT3ARAKM", "firearm", "AKM", "AKM Rifle (T3)"),
    ("IZYgunT3ARCabineM4Carbine", "firearm", "M4", "M4 Carbine (T3)"),
    ("IZYgunT3BULLPUPHellionVHS2", "firearm", "VHS2", "VHS-2 Assault Rifle (T3)"),
    ("IZYgunT3BattleRifleHKG3", "firearm", "G3", "G3 Rifle (T3)"),
    ("IZYgunT3LMGM249FNminimi", "firearm", "M249", "M249 Machine Gun (T3)"),
    ("IZYgunT3MarksManRifle556M16A2DMR", "firearm", "M16DMR", "M16A2 DMR (T3)"),
    ("IZYgunT3MarksManRifle762HKPSG1", "firearm", "PSG1", "PSG1 Rifle (T3)"),
    ("IZYgunT3MarksmanRifleMMRM1Carbine45", "firearm", "CampCarbine", "Camp Carbine 45 (T3)"),
    ("IZYgunT3Pistol45USP45", "firearm", "USP45", "USP45 Pistol (T3)"),
    ("IZYgunT3PistolMagnumAutomag44", "firearm", "AutoMag", ".44 AutoMag Heavy Pistol (T3)"),
    ("IZYgunT3SMGMP9submachinegun", "firearm", "MP9", "MP9 SMG (T3)"),
    ("IZYgunT3SNIPERRIFLE762LeeEnfieldRifle", "firearm", "Enfield", "Enfield Rifle (T3)"),
    ("IZYgunT3TACshotgunSPAS12G", "firearm", "SPAS12", "SPAS-12 Shotgun (T3)"),
    ("IZYgunT3TradshotgunTrenchGunM1897", "firearm", "TrenchGun", "Model 1897 Trench Gun (T3)"),
    ("IZYgunT445SMGM1928thompson", "firearm", "Thompson1928", "M1928 Thompson SMG (T4)"),
    ("IZYgunT445TACSMGKrissSuperV", "firearm", "Kriss", "KRISS Vector SMG (T4)"),
    ("IZYgunT4ARCabineHK416", "firearm", "HK416", "M416 Carbine (T4)"),
    ("IZYgunT4BULLPUPFNF2000", "firearm", "F2000", "FNN F2000 Assault Rifle (T4)"),
    ("IZYgunT4BattleRifleSCARH", "firearm", "SCARH", "SCAR-H Rifle (T4)"),
    ("IZYgunT4LMGlightmachinegunMG34R", "firearm", "MG34", "Antique Machine Gun (T4)"),
    ("IZYgunT4MarksManRifle762SVUprototypeRifle", "firearm", "SVU", "Prototype SVU Rifle (T4)"),
    ("IZYgunT4MarksManRifleM110SASS", "firearm", "M110", "M110 SASS Rifle (T4)"),
    ("IZYgunT4MarksmanRifle45MMRKrissVectorCarbine", "firearm", "VectorCarbine", "Vector Carbine (T4)"),
    ("IZYgunT4Pistol45STIEAGLE6", "firearm", "STIEagle", "STI Eagle 6 Pistol (T4)"),
    ("IZYgunT4SMGCZScorpionEVO3", "firearm", "Scorpion", "Scorpion EVO 3 SMG (T4)"),
    ("IZYgunT4SNIPERRIFLE762L96AWMRifle", "firearm", "L96", "L96 Rifle (T4)"),
    ("IZYgunT4TradshotgunBrowningAuto5", "firearm", "Auto5", "Browning Auto-5 Shotgun (T4)"),
    ("IZYgunT4BowVanhelsingAutomaticCrossbowVH", "bow", "VHCrossbow", "VH Automatic Crossbow (T4)"),
]


def izy_tier(item):
    if not re.match(r"IZYgunT(minus1|\d)", item): raise SystemExit("IZY_WEAPONS: %s has no T<n> in its name" % item)
    return name_tier(item)

IGP = os.path.join(GAME, r"Mods\IGP_Classic\Config\IZY26513")
CSB = os.path.join(GAME, r"Mods\zzzCombatSandboxFLTR\Config\items.xml")
izy_items = {}
if os.path.isdir(IGP):
    for sub in sorted(os.listdir(IGP)):
        p = os.path.join(IGP, sub, "items.xml")
        if os.path.isfile(p):
            for it in ET.parse(p).getroot().iter("item"):
                izy_items[it.get("name")] = it          # the last definition wins, as in game
    not_ready = set()                               # Combat Sandbox's live CreativeMode Dev appends (not ready, no loot)
    if os.path.isfile(CSB):
        for ap in ET.parse(CSB).getroot().iter("append"):
            if ap.xpath("property[@name='CreativeMode' and @value='Dev']"):
                not_ready.update(re.findall(r"@name='(IZY\w+)'", ap.get("xpath", "")))
tokens = {x[3].lower() for x in XNPC_WEAPONS}
izy_rows = []
for item, fam, alias, disp in IZY_WEAPONS:
    t = izy_tier(item)
    if t not in IZY_BANDS: raise SystemExit("IZY_WEAPONS: %s is T%d, which no band takes" % (item, t))
    if fam not in ("bow", "firearm"): raise SystemExit("IZY_WEAPONS: %s is a %s (guns and bows only)" % (item, fam))
    if alias.lower() in tokens: raise SystemExit("IZY_WEAPONS: alias %s is taken" % alias)
    tokens.add(alias.lower())
    if izy_items:
        it = izy_items.get(item)
        if it is None: raise SystemExit("IZY_WEAPONS: %s is not in IGP_Classic" % item)
        tags = {x.strip().lower() for x in (one(it, "property[@name='Tags']").get("value") if one(it, "property[@name='Tags']") is not None else "").split(",")}
        if "ranged" not in tags: raise SystemExit("IZY_WEAPONS: %s has no ranged tag - 0-XNPCCore would fight with it as melee" % item)
        if item in not_ready: raise SystemExit("IZY_WEAPONS: %s is on Combat Sandbox's not-ready list" % item)
    izy_rows.append((item, tier_value(item, fam, alias)[0], t))
bp = os.path.join(MOD, "blocks.xml")
src = io.open(bp, encoding="utf-8").read()
if src.count(IZ_BEGIN) > 1 or src.count(IZ_END) > 1: raise SystemExit("blocks.xml holds the IZY markers more than once - fix it by hand")
if IZ_BEGIN in src:
    src = re.sub(r"\t*" + re.escape(IZ_BEGIN) + r".*?" + re.escape(IZ_END) + r"\n", "", src, flags=re.S)
if src.count("</configs>") != 1: raise SystemExit("blocks.xml: expected one </configs>")
iz = ["\t" + IZ_BEGIN + "\n",
      "\t<!-- IZY Classic's guns for any survivor or raider, only while IZY Classic (with Combat Sandbox) is installed,\n"
      "\t     by the same tier rule as every weapon (XnpcWeapons): T1 NPCs carry T0/T1 guns (T1 a little rarer), T2 NPCs\n"
      "\t     T1/T2 (T2 rarer), T3 NPCs T2/T3/T4 (T4 rarer). Locked & Loaded arms them with its IZY Classic magazines.\n"
      "\t     Written by Tools/gen_arsenal.py (IZY_WEAPONS): edit it there. -->\n",
      "\t<conditional>\n", '\t\t<if cond="%s">\n' % IZY_COND,
      "\t\t\t<append xpath=\"/blocks/block[@name='ConfigSurvivorCommunity']/property[@class='XnpcWeapons']\">\n"]
for item, value, t in izy_rows:
    iz.append('\t\t\t\t<property name="%s" value="%s" />\n' % (item, value))
iz += ["\t\t\t</append>\n", "\t\t</if>\n", "\t</conditional>\n", "\t" + IZ_END + "\n"]
src = src.replace("</configs>", "".join(iz) + "</configs>")
io.open(bp, "w", encoding="utf-8", newline="\n").write(src)

# ------------------------------------------------------------------------------------------------------------
# blocks.xml, optional (round W1; research wota_melee/STUDY.md, the user's decisions D1-D8 of 2026-12-11): Weapons of the
# Apocalypse's melee weapons for SC's survivors while that mod is installed. Every WotA weapon is a vanilla-style melee item
# (it Extends a vanilla club, bat, machete, sledge, knife, knuckles, baton or axe) on a hold type SC's survivors already
# swing with vanilla weapons, so this is data only: a top-level conditional appends WotA rows to XnpcWeapons, as the IZY
# block above does. Without WotA none of it exists and nothing is logged.
#  * The set (WOTA_WEAPONS, 79 rows): every WotA item but its five job tools (D1: new holds on a body, the claw hammer's RMB
#    is Repair) and its eleven one-of-a-kind weapons (D4: find-once rewards, up to 3x vanilla T3 damage; on a member they
#    would reach the player through the weapon swap). Its axes are in (D2: weapons in WotA's design, on weapon holds;
#    rows skip the tool check as vanilla's fire axe and steel axe do; 17 of its 18, the 18th, Double Trouble, being one of
#    the uniques), and so are its novelty items at its own rarity (D3).
#    WOTA_LEFT_OUT names the sixteen left out, so a WotA update that adds an item shows up here.
#  * The tier is WotA's own (its loot group, groupWeaponsT<n>_Melee / groupWeaponsT3_MeleeWotA / groupToolsT<n>; for a
#    craftable item also its first crafting level), on the same tier rule as every weapon (TIER_BANDS), except that WotA's
#    T3 takes the T4 rule (D7, WOTA_T3_RULE: 0/0/0.4): its T3 hits about 1.6x as hard as vanilla's.
#  * Rarity (D6): common 1, rare 0.25 (WOTA_RARITY). An item is common when its weight in its WotA loot group is at least
#    WOTA_RARE_BELOW of that group's heaviest WotA item.
#  * The share (D5): one scale factor per band brings the WotA rows together to WOTA_SHARE of all melee weight at that band:
#    K = share / (1 - share) x the vanilla melee rows' weight / the WotA rows' weight. The vanilla rows are not touched, so
#    their odds among themselves stay exactly as they are, and a vanilla row added or removed later moves K with it. IZY
#    Classic adds no melee, so the share holds with or without it.
#  * Weights are written with four significant digits (fmt_w's two decimals would round the smallest, about 0.02, badly);
#    the DLL reads any float (ScConfig.ParseWeights).
#  * Aliases: W plus WotA's own name, unique across every row (the console matches item, then alias, then a part), so
#    WotA's Hunting Knife never takes vanilla's Knife.
#  * Raiders (round W2, with E2): on 3.5 a raider is a child of 0-XNPCCore's bandits and rolls from its class's
#    SdcsWeapons list (R1, below), never from XnpcWeapons; those lists take these rows (wota_rows4) in the variants with
#    WotA (BANDIT_VARIANTS), at the same 40% of the melee weight. BANDIT_KIT stays vanilla.
# Checked against the pack only when it is installed (SC_GEN_GAME\Mods\WeaponsOfTheApocalypse), so the output is the same on
# any machine: the item, Action0 and Action1 DynamicMelee (the power attack), a hold type in WOTA_NPC_HOLDS, no light-tool
# property or trigger, the tier, the rarity, and no unique's loot weight.
# ------------------------------------------------------------------------------------------------------------
WO_BEGIN = "<!-- BEGIN GENERATED: XnpcWeapons Weapons of the Apocalypse (Tools/gen_arsenal.py) -->"
WO_END = "<!-- END GENERATED: XnpcWeapons Weapons of the Apocalypse -->"
WOTA_COND = "mod_loaded('WeaponsOfTheApocalypse')"              # its ModInfo Name
WOTA_SHARE = 0.4                                                 # D5: WotA's share of the melee rolls at every band
WOTA_RARITY = {"common": 1.0, "rare": 0.25}                      # D6
WOTA_RARE_BELOW = 0.3                                            # D6: rare = under 30% of its loot group's heaviest
WOTA_UNIQUE_BELOW = 0.0076                                       # D4: container loot: uniques <= 0.0073, rares 0.0079
WOTA_T3_RULE = 4                                                 # D7: WotA T3 on the T4 rule (TIER_BANDS[4], 0/0/0.4)
WOTA_NPC_HOLDS = {2, 17, 33, 36, 47, 61, 65, 80}                 # the holds SC's vanilla melee rows already put on a body
# round W1, then E2/W2: until the user approves the wording of the comment written into blocks.xml; "" once approved
WOTA_WORDING_MARKER = ""
WOTA_WEAPONS = [   # (item, alias, WotA tier, rarity, WotA's name)
    ("bwp1hbStkW", "WLongStick", 0, "common", "Long Stick"),
    ("bwpRustyPipe", "WRustyPipe", 0, "common", "Rusty Pipe"),
    ("bwp1hsKnifeR", "WCarvingKnife", 1, "common", "Carving Knife"),
    ("bwp15hbP", "WCoiledBar", 1, "common", "Coiled Bar"),
    ("bwp2hbV", "WConstructionSledgehammer", 1, "common", "Construction Sledgehammer"),
    ("bwpCrowbar", "WCrowbar", 1, "common", "Crowbar"),
    ("bwp2hb02", "WCrumbler", 1, "common", "Crumbler"),
    ("bwp15hs08", "WFiremanAxe", 1, "common", "Fireman Axe"),
    ("bwp15hbT", "WGarageHammer", 1, "common", "Garage Hammer"),
    ("bwp15hb05", "WHandler", 1, "common", "Handler"),
    ("bwp1hbStkS", "WHockeyStick", 1, "common", "Hockey Stick"),
    ("bwpImprovisedAxe", "WImprovisedAxe", 1, "common", "Improvised Axe"),
    ("bwpFrontierMachete", "WIronSickle", 1, "common", "Iron Sickle"),
    ("bwp2hsV", "WJawline", 1, "common", "Jawline"),
    ("bwp1hbMaceP", "WKillingPan", 1, "common", "Killing Pan"),
    ("bwp1hbHamC", "WPipe", 1, "common", "Pipe"),
    ("bwp1hsAxe03", "WReinforcedCampAxe", 1, "common", "Reinforced Camp Axe"),
    ("bwp1hbStkO", "WReinforcedStick", 1, "common", "Reinforced Stick"),
    ("bwp1hbStkK", "WScooterHandle", 1, "common", "Scooter Handle"),
    ("bwp2hsF", "WSlitter", 1, "common", "Slitter"),
    ("bwp1hbKnuckleDusterD", "WSmashers", 1, "common", "Smashers"),
    ("bwp2hb01", "WUntestedBasher", 1, "common", "Untested Basher"),
    ("bwp1hbMaceN", "WUrbanMorgenstern", 1, "common", "Urban Morgenstern"),
    ("bwp15hs09", "WWoodmansAxe", 1, "common", "Woodman's Axe"),
    ("bwp1hsAxe03Opportunity", "WCampAxe", 1, "rare", "Camp Axe"),
    ("bwp1hbMaceH", "WExtinguisher", 1, "rare", "Extinguisher"),
    ("bwp1hsAxe02Baron", "WOldHatchet", 1, "rare", "Old Hatchet"),
    ("bwp1hsMachBBaron", "WOldMilitaryMachete", 1, "rare", "Old Military Machete"),
    ("bwp1hsAxeZ", "WSanctuary", 1, "rare", "Sanctuary"),
    ("bwp1hbStkEBaron", "WTonfa", 1, "rare", "Tonfa"),
    ("bwp1hbMaceLBaron", "WWeldedMace", 1, "rare", "Welded Mace"),
    ("bwpCombatKnife", "WCombatKnife", 2, "common", "Combat Knife"),
    ("bwp2hbR", "WDemolisher", 2, "common", "Demolisher"),
    ("bwp2hsE", "WFireStationGreataxe", 2, "common", "Fire Station Greataxe"),
    ("bwp1hbHamS", "WForger", 2, "common", "Forger"),
    ("bwp15hbZ", "WMouthpiece", 2, "common", "Mouthpiece"),
    ("bwp15hsT", "WRangersAxe", 2, "common", "Ranger's Axe"),
    ("bwp2hsW", "WReaper", 2, "common", "Reaper"),
    ("bwpReforgedGreataxe", "WReforgedGreataxe", 2, "common", "Reforged Greataxe"),
    ("bwp1hbHamO", "WRivet", 2, "common", "Rivet"),
    ("bwpSimpleMachete", "WSimpleMachete", 2, "common", "Simple Machete"),
    ("bwp15hb01", "WSkullCracker", 2, "common", "Skull Cracker"),
    ("bwp15hbU", "WSteelBat", 2, "common", "Steel Bat"),
    ("bwp15hsA", "WStreetCleaver", 2, "common", "Street Cleaver"),
    ("bwp2hbG", "WTheGoose", 2, "common", "The Goose"),
    ("bwp1hsKnifeK", "WWilliamsKnife", 2, "common", "William's Knife"),
    ("bwp1hbKnuckleDusterA", "WBreakKnuckles", 2, "rare", "Break Knuckles"),
    ("bwp1hsAxe09", "WCiupaga", 2, "rare", "Ciupaga"),
    ("bwp1hsAxeCMilitary", "WHackerAxe", 2, "rare", "Hacker Axe"),
    ("bwp1hsKnifeN", "WHuntingKnife", 2, "rare", "Hunting Knife"),
    ("bwp2hbCBaron", "WLeatherHammer", 2, "rare", "Leather Hammer"),
    ("bwp1hbHamH", "WMedievalHammer", 2, "rare", "Medieval Hammer"),
    ("bwp1hsAxe04Baron", "WMilitaryAxe", 2, "rare", "Military Axe"),
    ("bwp15hs05Military", "WModernSaber", 2, "rare", "Modern Saber"),
    ("bwp1hbHamGBaron", "WMohawkHammer", 2, "rare", "Mohawk Hammer"),
    ("bwp1hbStkRMilitary", "WPoliceBaton", 2, "rare", "Police Baton"),
    ("bwp1hsMach16", "WReforgedKhanjar", 2, "rare", "Reforged Khanjar"),
    ("bwp1hsKnuckleDusterF", "WSlashers", 2, "rare", "Slashers"),
    ("bwp1hsMachXMilitary", "WTacticalTapanga", 2, "rare", "Tactical Tapanga"),
    ("bwp1hbMaceR", "WTennisRacket", 2, "rare", "Tennis Racket"),
    ("bwp1hsMach11", "WTheDuelist", 2, "rare", "The Duelist"),
    ("bwp15hsR", "WTheRust", 2, "rare", "The Rust"),
    ("bwp1hbHamR", "WWindowBreaker", 2, "rare", "Window Breaker"),
    ("bwp2hbS", "WWorkout", 2, "rare", "Workout"),
    ("bwp15hbV", "WZen", 2, "rare", "Zen"),
    ("bwp2hsEBaron", "WGrandAxe", 3, "common", "Grand Axe"),
    ("bwp1hsMach13", "WKukri", 3, "common", "Kukri"),
    ("bwp1hsMach15", "WReinforcedKopis", 3, "common", "Reinforced Kopis"),
    ("bwp15hbEventskillet", "WBattleRoyaleBat", 3, "rare", "Battle Royale Bat"),
    ("bwp2hsX", "WBurningWolfAxe", 3, "rare", "Burning Wolf Axe"),
    ("bwp2hbT", "WFiredevilHammer", 3, "rare", "Firedevil Hammer"),
    ("bwp15hb04", "WGoodNight", 3, "rare", "Good Night"),
    ("bwp1hsMach15Opportunity", "WKopis", 3, "rare", "Kopis"),
    ("bwp1hbMaceK", "WMedievalMace", 3, "rare", "Medieval Mace"),
    ("bwp1hsMachJMilitary", "WMilitaryCutlass", 3, "rare", "Military Cutlass"),
    ("bwp1hsMachBMilitary", "WMilitaryMachete", 3, "rare", "Military Machete"),
    ("bwp1hsKnuckleDusterC", "WSaberClaws", 3, "rare", "Saber Claws"),
    ("bwp1hsKnifeH", "WStiletto", 3, "rare", "Stiletto"),
    ("bwp2hsK", "WTheSeparator", 3, "rare", "The Separator"),
]
WOTA_LEFT_OUT = {   # item: why (WotA's name) - never on the roll list
    "bwp1hsAxe08": "job tool (Ice Axe)",
    "bwp1hbStkU": "job tool (Voltaic Wrench)",
    "bwp1hbHamT": "job tool (Handyman's Claw Hammer)",
    "bwp15hs10": "job tool (Miner's Pickaxe)",
    "bwp2hbU": "job tool (Shovel)",
    "bwp15hsExp": "unique (EXPcalibur II)",
    "bwp1hbStkZ": "unique (Kyle's Cane)",
    "bwp2hbX": "unique (The Maimer)",
    "bwp15hs01": "unique (Chainsword)",
    "bwp1hsMachZFt": "unique (Strauss&Broda Machete)",
    "bwp1hsMachCFt": "unique (The Breslau Blade)",
    "bwp15hs06": "unique (Steel Savior)",
    "bwp15hsS": "unique (Michonne's Katana)",
    "bwp1hsKnifeP": "unique (Harran Combat Knife)",
    "bwp15hs07": "unique (The Legacy)",
    "bwp2hsJ": "unique (Double Trouble)",
}
WOTA_RULE = {0: 0, 1: 1, 2: 2, 3: WOTA_T3_RULE}                 # WotA tier -> the TIER_BANDS row it weighs by

def fmt_w4(x):
    """A WotA row weight: four significant digits, never an exponent."""
    if x <= 0: return "0"
    s = "%.4g" % x
    if "e" in s or "E" in s: raise SystemExit("WOTA_WEAPONS: weight %r would be written with an exponent" % x)
    return s

def wota_tier_of_level(level, tool):
    """WotA's tier from an item's first crafting level: weapons 1/11/36/60, tools (axes) 1/11/26/61 = T0/T1/T2/T3."""
    steps = (11, 26, 61) if tool else (11, 36, 60)
    return sum(1 for s in steps if level >= s)

WOTA_CFG = os.path.join(GAME, r"Mods\WeaponsOfTheApocalypse\Config")
wota_items, wota_loot, wota_levels = {}, {}, {}
if os.path.isfile(os.path.join(WOTA_CFG, "items.xml")):
    for it in ET.parse(os.path.join(WOTA_CFG, "items.xml")).getroot().iter("item"):
        wota_items[it.get("name")] = it
    lroot = ET.parse(os.path.join(WOTA_CFG, "loot.xml")).getroot()
    def _wota_loot_add(group, it):
        n = it.get("name") or ""
        if n in wota_items and "Quest" not in group:            # its container pools; quest rewards weigh differently
            wota_loot.setdefault(n, []).append((group, float(it.get("prob") or 1)))
    for ap in lroot.iter("append"):
        m = re.search(r"@name='([^']+)'", ap.get("xpath") or "")
        if m:
            for it in ap.findall("item"): _wota_loot_add(m.group(1), it)
    for lg in lroot.iter("lootgroup"):
        for it in lg.findall("item"): _wota_loot_add(lg.get("name"), it)
    if os.path.isfile(os.path.join(WOTA_CFG, "progression.xml")):
        for de in ET.parse(os.path.join(WOTA_CFG, "progression.xml")).getroot().iter("display_entry"):
            if de.get("item") in wota_items: wota_levels[de.get("item")] = int(de.get("unlock_level").split(",")[0])
wota_group_top = {}
for n, pools in wota_loot.items():
    for grp, p in pools: wota_group_top[grp] = max(wota_group_top.get(grp, 0.0), p)

def wota_prop(name, prop, klass=None):
    """A WotA item property, following Extends into WotA's items, then vanilla's."""
    it = wota_items.get(name)
    if it is None: it = vitem(name)
    for _ in range(12):
        if it is None: return None
        base = it if klass is None else one(it, "property[@class=$c]", c=klass)
        if base is not None:
            p = one(base, "property[@name=$n]", n=prop)
            if p is not None: return p.get("value")
        ext = one(it, "property[@name='Extends']")
        nm = ext.get("value") if ext is not None else None
        it = (wota_items.get(nm) if nm in wota_items else vitem(nm)) if nm else None
    return None

def wota_check(item, tier, rarity):
    """Round W1: one WOTA_WEAPONS row against the installed pack; stops on anything that would put a wrong item on a body."""
    it = wota_items.get(item)
    if it is None: raise SystemExit("WOTA_WEAPONS: %s is not in Weapons of the Apocalypse" % item)
    for act in ("Action0", "Action1"):
        if wota_prop(item, "Class", act) != "DynamicMelee":
            raise SystemExit("WOTA_WEAPONS: %s's %s is %s, not DynamicMelee (an NPC swings action 0 and power-attacks with 1)" % (item, act, wota_prop(item, "Class", act)))
    hold = wota_prop(item, "HoldType")
    if not hold or int(hold) not in WOTA_NPC_HOLDS: raise SystemExit("WOTA_WEAPONS: %s has hold type %s, which no SC survivor swings (WOTA_NPC_HOLDS)" % (item, hold))
    if (wota_prop(item, "AlwaysActive") or "").strip().lower() == "true" or (wota_prop(item, "ActivateObject") or "").strip() \
            or "onSelfItemActivate" in ET.tostring(it, encoding="unicode"):
        raise SystemExit("WOTA_WEAPONS: %s has a light-tool property or trigger - 0-XNPCCore would not fight with it" % item)
    tags = [t.strip() for t in (wota_prop(item, "Tags") or "").split(",")]
    if "melee" not in tags: raise SystemExit("WOTA_WEAPONS: %s has no melee tag" % item)
    pools = wota_loot.get(item, [])
    tiers = set()
    for grp, p in pools:
        m = re.match(r"^group(?:Weapons|Tools)T(\d)", grp)
        if m: tiers.add(int(m.group(1)))
    if tiers != {tier}: raise SystemExit("WOTA_WEAPONS: %s is WotA T%d in the table, its loot groups say %s (%s)" % (item, tier, sorted(tiers), [g for g, _ in pools]))
    if item in wota_levels and wota_tier_of_level(wota_levels[item], "tool" in tags) != tier:
        raise SystemExit("WOTA_WEAPONS: %s is WotA T%d in the table, its first crafting level %d says T%d"
                         % (item, tier, wota_levels[item], wota_tier_of_level(wota_levels[item], "tool" in tags)))
    best = max(p for _, p in pools)
    if best < WOTA_UNIQUE_BELOW: raise SystemExit("WOTA_WEAPONS: %s weighs %g in WotA's loot, a one-of-a-kind weapon's weight (D4)" % (item, best))
    ratio = max(p / wota_group_top[grp] for grp, p in pools)
    if ("common" if ratio >= WOTA_RARE_BELOW else "rare") != rarity:
        raise SystemExit("WOTA_WEAPONS: %s is %s in the table, but weighs %.3f of its loot group's heaviest (%s below %g)"
                         % (item, rarity, ratio, "rare", WOTA_RARE_BELOW))

wota_seen = set()
for item, alias, t, rarity, disp in WOTA_WEAPONS:
    if item in wota_seen: raise SystemExit("WOTA_WEAPONS: %s twice" % item)
    wota_seen.add(item)
    if item in WOTA_LEFT_OUT: raise SystemExit("WOTA_WEAPONS: %s is also in WOTA_LEFT_OUT (%s)" % (item, WOTA_LEFT_OUT[item]))
    if t not in WOTA_RULE: raise SystemExit("WOTA_WEAPONS: %s is WotA T%d, which no band takes" % (item, t))
    if rarity not in WOTA_RARITY: raise SystemExit("WOTA_WEAPONS: %s has rarity %r" % (item, rarity))
    if not re.match(r"^W[A-Za-z0-9]+$", alias): raise SystemExit("WOTA_WEAPONS: alias %r is not W and letters" % alias)
    if alias.lower() in tokens: raise SystemExit("WOTA_WEAPONS: alias %s is taken" % alias)
    tokens.add(alias.lower())
    if wota_items: wota_check(item, t, rarity)
wota_names = {x[0].lower() for x in XNPC_WEAPONS} | {x[0].lower() for x in IZY_WEAPONS}
for item, alias, t, rarity, disp in WOTA_WEAPONS:     # the console matches an item name before an alias
    if alias.lower() in wota_names or item.lower() in wota_names: raise SystemExit("WOTA_WEAPONS: %s / %s is another row's item name" % (item, alias))
wota_new = sorted(n for n in wota_items if n not in wota_seen and n not in WOTA_LEFT_OUT)
wota_gone = sorted(n for n in WOTA_LEFT_OUT if wota_items and n not in wota_items)
# the weights: the rule's bands x rarity, then K per band brings the WotA rows to WOTA_SHARE of the melee weight there
van_melee = [0.0, 0.0, 0.0]
for item, fam, tier, token in XNPC_WEAPONS:
    if fam != "melee": continue
    bands = tier_value(item, fam, token)[0].split("bands=")[1].split("/")
    for b in range(3): van_melee[b] += float(bands[b])
wota_raw = [(item, alias, t, rarity, [TIER_BANDS[WOTA_RULE[t]][b] * WOTA_RARITY[rarity] for b in range(3)]) for item, alias, t, rarity, disp in WOTA_WEAPONS]
wota_tot = [sum(r[4][b] for r in wota_raw) for b in range(3)]
WOTA_K = [WOTA_SHARE / (1.0 - WOTA_SHARE) * van_melee[b] / wota_tot[b] if wota_tot[b] > 0 else 0.0 for b in range(3)]
wota_rows = []
for item, alias, t, rarity, raw in wota_raw:
    w = [fmt_w4(raw[b] * WOTA_K[b]) for b in range(3)]
    first = next(b for b in range(3) if float(w[b]) > 0)
    wota_rows.append((item, "melee,%d,%s,bands=%s" % (first, alias, "/".join(w)), t, rarity, [float(x) for x in w]))
wota_share = [sum(r[4][b] for r in wota_rows) / (van_melee[b] + sum(r[4][b] for r in wota_rows)) for b in range(3)]
for b in range(3):
    if wota_tot[b] > 0 and abs(wota_share[b] - WOTA_SHARE) > 0.005: raise SystemExit("WOTA_WEAPONS: the written weights give %.2f%% at band %d, not %g%%" % (100 * wota_share[b], b, 100 * WOTA_SHARE))
bp = os.path.join(MOD, "blocks.xml")
src = io.open(bp, encoding="utf-8").read()
if src.count(WO_BEGIN) > 1 or src.count(WO_END) > 1: raise SystemExit("blocks.xml holds the Weapons of the Apocalypse markers more than once - fix it by hand")
if WO_BEGIN in src:
    src = re.sub(r"\t*" + re.escape(WO_BEGIN) + r".*?" + re.escape(WO_END) + r"\n", "", src, flags=re.S)
if src.count("</configs>") != 1: raise SystemExit("blocks.xml: expected one </configs>")
wo = ["\t" + WO_BEGIN + "\n"]
if WOTA_WORDING_MARKER: wo.append("\t" + WOTA_WORDING_MARKER + "\n")
wo += ["\t<!-- Weapons of the Apocalypse's melee weapons for survivors, only while that mod is installed. Together they are\n"
       "\t     %d%% of the melee weight at every tier, so about %d in 10 survivors carry one; the vanilla weapons keep their odds\n"
       "\t     among themselves. By the mod's own tiers and the same tier rule as every weapon (XnpcWeapons): T1 survivors carry\n"
       "\t     its T0/T1 weapons, T2 survivors its T1/T2, T3 survivors its T2 and, rarer, its T3. Its rare weapons turn up a\n"
       "\t     quarter as often as its common ones. Left out: its job tools (the pickaxes, the shovel, the wrench and the claw\n"
       "\t     hammer) and its one-of-a-kind weapons. Raiders carry them too (their weapon lists are in entityclasses.xml)\n"
       "\t     and can drop them when killed.\n"
       "\t     Written by Tools/gen_arsenal.py (WOTA_WEAPONS): edit it there. -->\n" % (round(100 * WOTA_SHARE), round(10 * WOTA_SHARE)),
       "\t<conditional>\n", '\t\t<if cond="%s">\n' % WOTA_COND,
       "\t\t\t<append xpath=\"/blocks/block[@name='ConfigSurvivorCommunity']/property[@class='XnpcWeapons']\">\n"]
for item, value, t, rarity, w in wota_rows:
    wo.append('\t\t\t\t<property name="%s" value="%s" />\n' % (item, value))
wo += ["\t\t\t</append>\n", "\t\t</if>\n", "\t</conditional>\n", "\t" + WO_END + "\n"]
src = src.replace("</configs>", "".join(wo) + "</configs>")
io.open(bp, "w", encoding="utf-8", newline="\n").write(src)

# ------------------------------------------------------------------------------------------------------------
# blocks.xml, optional (round E1; research eftx_guns/STUDY.md, the user's go-ahead and ammo rule): EFTX's guns for SC's
# survivors while EFTX is installed with its guns and Stallionsden's NPC fix. An EFTX gun is an ordinary ranged weapon
# to the game (KFLib builds an ItemActionRanged subclass for it and drops its animation rig on an NPC), so this is data
# only: a top-level conditional appends rows to XnpcWeapons, as the IZY and WotA blocks above do. Without EFTX none of
# it exists and nothing is logged.
#  * The gate (EFTX_COND, decision 2): EFTX_Pack_Core, Stallionsdens_NpcCoreKfFixes (without it an NPC holding a KFLib
#    gun throws, per its description) and either of EFTX's gun editions, Z0_EFTX_Pack_Standard or
#    Z0_EFTX_Pack_Slow_Progress (ModInfo names). Both editions ship the same items.xml: one set of guns, one
#    TraderStageTemplate each, and edition branches that differ only in UnlockedBy (checked 2026-12-13), so one table
#    serves both. Z8_EFTX_Removed_Guns' guns sit in a nested conditional on that mod.
#  * The set (EFTX_WEAPONS, decision 3): every EFTX gun an NPC body can wield (ScLoadout.WieldableFamily), 108 with Z8:
#    not its launchers, nor its 13 rifles and shotguns with an underbarrel grenade launcher (their launcher tags; round
#    E3 may let those in). Written once from the installed XML and edited here by hand (decision 12): an EFTX update
#    shows up as a stop or a note below, never as a silent change.
#  * The tier (decision 4): EFTX names carry no T<n>, so the tier is EFTX's own trader tier (TraderStageTemplate
#    baseTier0-5), mapped by EFTX_TIER onto the name tiers TIER_BANDS weighs: baseTier0 as T0, 1 and 2 as T1, 3 as T2, 4
#    as T3, 5 as T4. Each gun weighs its own band weights, as every vanilla and IZY row does (decision 6: with IZY
#    Classic both packs' guns are rolled by plain weight).
#  * Aliases (decision 11): the item name without "gun", with "eft" in front where a vanilla, IZY or WotA row already
#    has that alias or item name (the console matches an item name, then an alias, then a part).
#  * warm=no (decision 10, round E1b): ScWeaponWarm leaves their models to load the first time an NPC holds one (EFTX's
#    guns sit in 6.6 GB of bundles). pack=EFTX: sc loadout sim counts them on their own, by EFTX's trader tier.
#  * Vanilla guns stay in at their normal weight (the user's ammo rule of 2026-12-11, which replaced decision 5). The
#    DLL leaves one out of the rolls only while Z5_EFTX_No_Vanilla_Ammo is loaded and none of its Magazine_items is EFTX
#    ammo (ScLoadout.MarkNoAmmo): that follows whichever EFTX ammo option is installed, which no conditional here could,
#    and a row with no weight is still on the list, so a member who carries that gun keeps it.
#  * No firearm-odds change (decision 7: EFTX guns mostly reach T3 survivors). Raiders roll from their own weapon lists
#    (R1, below); since round E2 those take the Z0 rows (eftx_rows4) in the variants with EFTX (BANDIT_VARIANTS),
#    weighted by the same bands, and never Z8's three.
# Checked against EFTX only when it is installed (SC_GEN_GAME\Mods: an edition, Z8_EFTX_Removed_Guns and the Z2 ammo
# options), so the output is the same on any machine. Each table gun must be defined there (a Z8 row in Z8), with a
# Ranged Action0 of finite ammo; under every value those files give them: Magazine_items, the "ranged" tag and no
# launcher tag, a hold type an NPC body has (not 67, the duals'), and not CreativeMode Dev, Test or None. A gun whose
# trader tier is no longer the table's, and an EFTX gun the table lacks, are printed as notes. The cond's names must be
# installed ModInfo names (a note when one is missing).
# ------------------------------------------------------------------------------------------------------------
EX_BEGIN = "<!-- BEGIN GENERATED: XnpcWeapons EFTX (Tools/gen_arsenal.py) -->"
EX_END = "<!-- END GENERATED: XnpcWeapons EFTX -->"
EFTX_COND = ("mod_loaded('EFTX_Pack_Core') and mod_loaded('Stallionsdens_NpcCoreKfFixes')"
             " and (mod_loaded('Z0_EFTX_Pack_Standard') or mod_loaded('Z0_EFTX_Pack_Slow_Progress'))")
EFTX_Z8_COND = "mod_loaded('Z8_EFTX_Removed_Guns')"
EFTX_EDITIONS = ("Z0_EFTX_Pack_Standard", "Z0_EFTX_Pack_Slow_Progress")   # folder and ModInfo names
EFTX_Z8 = "Z8_EFTX_Removed_Guns"
EFTX_TIER = {0: 0, 1: 1, 2: 1, 3: 2, 4: 3, 5: 4}    # decision 4: EFTX trader tier (baseTier<n>) -> SC name tier
EFTX_REFUSED_TAGS = {"launcher", "perkDemolitionsExpert"}   # ScLoadout.ExplosiveTags
EFTX_DUAL_HOLD = 67                                 # ScLoadout.DualHoldType
EFTX_ROW_FLAGS = "warm=no,pack=EFTX"                # decision 10 (round E1b) and the sim's own count
# round E1, then E2/W2: until the user approves the wording of the comment written into blocks.xml; "" once approved
EFTX_WORDING_MARKER = ""
# (item, family, alias, EFTX trader tier, Z0 or Z8, kind and hold type) - the kind from EFTX's category tags
EFTX_WEAPONS = [
    ("gunstar15", "firearm", "star15", 0, "Z8", "rifle, hold 77"),
    ("gunAA12gen1", "firearm", "AA12gen1", 1, "Z0", "shotgun, hold 48"),
    ("gunauga1", "firearm", "auga1", 1, "Z0", "assault rifle/MG, hold 71"),
    ("gundeserteagle", "firearm", "deserteagle", 1, "Z0", "pistol, hold 1"),
    ("gunfiveseven", "firearm", "fiveseven", 1, "Z0", "pistol, hold 1"),
    ("gunglock17", "firearm", "glock17", 1, "Z0", "pistol, hold 1"),
    ("gunglock18c", "firearm", "glock18c", 1, "Z0", "pistol, hold 1"),
    ("gunm1911", "firearm", "eftm1911", 1, "Z0", "pistol, hold 1"),
    ("gunm45", "firearm", "m45", 1, "Z0", "pistol, hold 1"),
    ("gunm9a3", "firearm", "m9a3", 1, "Z0", "pistol, hold 1"),
    ("gunmp18", "firearm", "mp18", 1, "Z0", "bolt-action, hold 5"),
    ("gunmp43", "firearm", "mp43", 1, "Z0", "shotgun, hold 5"),
    ("gunmp43sawedoff", "firearm", "mp43sawedoff", 1, "Z0", "shotgun, hold 5"),
    ("gunmp5k", "firearm", "mp5k", 1, "Z0", "SMG, hold 6"),
    ("gunmts255", "firearm", "mts255", 1, "Z0", "shotgun, hold 5"),
    ("gunp226", "firearm", "p226", 1, "Z0", "pistol, hold 1"),
    ("gunpb", "firearm", "pb", 1, "Z0", "pistol, hold 1"),
    ("gunpm", "firearm", "pm", 1, "Z0", "pistol, hold 1"),
    ("gunpmalphadog", "firearm", "pmalphadog", 1, "Z0", "pistol, hold 1"),
    ("gunpp19bizon", "firearm", "pp19bizon", 1, "Z8", "SMG, hold 6"),
    ("gunpp9klin", "firearm", "pp9klin", 1, "Z0", "SMG, hold 6"),
    ("gunppsh41", "firearm", "ppsh41", 1, "Z0", "SMG, hold 6"),
    ("gunrsh12", "firearm", "rsh12", 1, "Z0", "pistol, hold 1"),
    ("gunsagak545", "firearm", "sagak545", 1, "Z0", "assault rifle/MG, hold 71"),
    ("gunsaiga12semi", "firearm", "saiga12semi", 1, "Z0", "shotgun, hold 48"),
    ("gunserbusupershorty", "firearm", "serbusupershorty", 1, "Z0", "shotgun, hold 5"),
    ("gunsr1mp", "firearm", "sr1mp", 1, "Z0", "pistol, hold 1"),
    ("gunstechkin", "firearm", "stechkin", 1, "Z0", "pistol, hold 1"),
    ("gunstriker12", "firearm", "striker12", 1, "Z0", "shotgun, hold 48"),
    ("guntokarevgold", "firearm", "tokarevgold", 1, "Z0", "pistol, hold 1"),
    ("guntokarevmachine", "firearm", "tokarevmachine", 1, "Z8", "pistol, hold 6"),
    ("guntokarevtt", "firearm", "tokarevtt", 1, "Z0", "pistol, hold 1"),
    ("gunucp", "firearm", "ucp", 1, "Z0", "pistol, hold 1"),
    ("gunusp45match", "firearm", "usp45match", 1, "Z0", "pistol, hold 1"),
    ("gunusp45tac", "firearm", "usp45tac", 1, "Z0", "pistol, hold 1"),
    ("gun9a91", "firearm", "9a91", 2, "Z0", "assault rifle/MG, hold 71"),
    ("gunadar", "firearm", "adar", 2, "Z0", "DMR, hold 77"),
    ("gunak300velociraptor", "firearm", "ak300velociraptor", 2, "Z0", "assault rifle/MG, hold 71"),
    ("gunksg12", "firearm", "ksg12", 2, "Z0", "shotgun, hold 5"),
    ("gunm590", "firearm", "m590", 2, "Z0", "shotgun, hold 5"),
    ("gunm700", "firearm", "m700", 2, "Z0", "bolt-action, hold 77"),
    ("gunm870", "firearm", "m870", 2, "Z0", "shotgun, hold 5"),
    ("gunmosin", "firearm", "eftmosin", 2, "Z0", "bolt-action, hold 5"),
    ("gunmp133", "firearm", "mp133", 2, "Z0", "shotgun, hold 5"),
    ("gunmp5", "firearm", "mp5", 2, "Z0", "SMG, hold 6"),
    ("gunmxlr", "firearm", "mxlr", 2, "Z0", "DMR, hold 5"),
    ("gunnl545", "firearm", "nl545", 2, "Z0", "assault rifle/MG, hold 71"),
    ("gunpp19vityaz", "firearm", "pp19vityaz", 2, "Z0", "SMG, hold 6"),
    ("gunsks", "firearm", "sks", 2, "Z0", "DMR, hold 77"),
    ("gunump45", "firearm", "ump45", 2, "Z0", "SMG, hold 6"),
    ("gunuzi", "firearm", "eftuzi", 2, "Z0", "SMG, hold 6"),
    ("gunauga3", "firearm", "auga3", 3, "Z0", "assault rifle/MG, hold 71"),
    ("gundvl10", "firearm", "dvl10", 3, "Z0", "bolt-action, hold 77"),
    ("gunFALsa58br", "firearm", "FALsa58br", 3, "Z0", "assault rifle/MG, hold 71"),
    ("gunFALsa58dmr", "firearm", "FALsa58dmr", 3, "Z0", "DMR, hold 77"),
    ("gunfamas", "firearm", "famas", 3, "Z0", "assault rifle/MG, hold 71"),
    ("gung36kv2", "firearm", "g36kv2", 3, "Z0", "assault rifle/MG, hold 71"),
    ("gunhoneybadger", "firearm", "honeybadger", 3, "Z0", "assault rifle/MG, hold 71"),
    ("gunks23", "firearm", "ks23", 3, "Z0", "shotgun, hold 5"),
    ("gunm1aEBR", "firearm", "m1aEBR", 3, "Z0", "DMR, hold 71"),
    ("gunm3benelli", "firearm", "m3benelli", 3, "Z0", "shotgun, hold 5"),
    ("gunmdr762", "firearm", "mdr762", 3, "Z0", "assault rifle/MG, hold 71"),
    ("gunmk12spr", "firearm", "mk12spr", 3, "Z0", "DMR, hold 71"),
    ("gunmp153", "firearm", "mp153", 3, "Z0", "shotgun, hold 5"),
    ("gunmp5sd", "firearm", "mp5sd", 3, "Z0", "SMG, hold 6"),
    ("gunmp7", "firearm", "mp7", 3, "Z0", "SMG, hold 6"),
    ("gunmp9", "firearm", "eftmp9", 3, "Z0", "SMG, hold 6"),
    ("gunp90", "firearm", "p90", 3, "Z0", "SMG, hold 6"),
    ("gunrfb", "firearm", "rfb", 3, "Z0", "DMR, hold 77"),
    ("gunsr2mveresk", "firearm", "sr2mveresk", 3, "Z0", "SMG, hold 6"),
    ("gunsv98", "firearm", "sv98", 3, "Z0", "bolt-action, hold 77"),
    ("gunsvd", "firearm", "svd", 3, "Z0", "DMR, hold 77"),
    ("gunsvt", "firearm", "svt", 3, "Z0", "rifle, hold 77"),
    ("gunt5000", "firearm", "t5000", 3, "Z0", "bolt-action, hold 77"),
    ("gunthompson", "firearm", "eftthompson", 3, "Z0", "SMG, hold 6"),
    ("guntoz106", "firearm", "toz106", 3, "Z0", "shotgun, hold 5"),
    ("gunuziprosmg", "firearm", "uziprosmg", 3, "Z0", "SMG, hold 6"),
    ("gunvss", "firearm", "vss", 3, "Z0", "DMR, hold 77"),
    ("gunAA12", "firearm", "AA12", 4, "Z0", "shotgun, hold 48"),
    ("gunash12", "firearm", "ash12", 4, "Z0", "assault rifle/MG, hold 71"),
    ("gunasval", "firearm", "asval", 4, "Z0", "assault rifle/MG, hold 77"),
    ("gunaxmc", "firearm", "axmc", 4, "Z0", "bolt-action, hold 77"),
    ("gunhk416", "firearm", "efthk416", 4, "Z0", "assault rifle/MG, hold 71"),
    ("gunhk417", "firearm", "hk417", 4, "Z0", "assault rifle/MG, hold 71"),
    ("gunhkg28", "firearm", "hkg28", 4, "Z0", "DMR, hold 71"),
    ("gunIWIcarmel", "firearm", "IWIcarmel", 4, "Z0", "assault rifle/MG, hold 71"),
    ("gunIWItavorx95", "firearm", "IWItavorx95", 4, "Z0", "assault rifle/MG, hold 71"),
    ("gunm110sass", "firearm", "m110sass", 4, "Z0", "DMR, hold 77"),
    ("gunmcx", "firearm", "mcx", 4, "Z0", "assault rifle/MG, hold 71"),
    ("gunmdr556", "firearm", "mdr556", 4, "Z0", "assault rifle/MG, hold 71"),
    ("gunmk47", "firearm", "mk47", 4, "Z0", "assault rifle/MG, hold 71"),
    ("gunmpx", "firearm", "mpx", 4, "Z0", "SMG, hold 6"),
    ("gunrd704", "firearm", "rd704", 4, "Z0", "assault rifle/MG, hold 71"),
    ("gunrpd", "firearm", "eftrpd", 4, "Z0", "assault rifle/MG, hold 71"),
    ("gunrpk16", "firearm", "rpk16", 4, "Z0", "assault rifle/MG, hold 71"),
    ("gunrsass", "firearm", "rsass", 4, "Z0", "DMR, hold 77"),
    ("gunscarh", "firearm", "eftscarh", 4, "Z0", "assault rifle/MG, hold 71"),
    ("gunsr25", "firearm", "sr25", 4, "Z0", "DMR, hold 77"),
    ("gunstm9", "firearm", "stm9", 4, "Z0", "SMG, hold 6"),
    ("gunvector45", "firearm", "vector45", 4, "Z0", "SMG, hold 6"),
    ("gunvector9", "firearm", "vector9", 4, "Z0", "SMG, hold 6"),
    ("gunfnminimi", "firearm", "fnminimi", 5, "Z0", "assault rifle/MG, hold 71"),
    ("gunm14sass", "firearm", "m14sass", 5, "Z0", "assault rifle/MG, hold 71"),
    ("gunm60e6", "firearm", "m60e6", 5, "Z0", "assault rifle/MG, hold 71"),
    ("gunmcxspear", "firearm", "mcxspear", 5, "Z0", "assault rifle/MG, hold 71"),
    ("gunpkp", "firearm", "pkp", 5, "Z0", "assault rifle/MG, hold 71"),
    ("gunswordmk18", "firearm", "swordmk18", 5, "Z0", "DMR, hold 77"),
    ("gunTheAKGuyAK50", "firearm", "TheAKGuyAK50", 5, "Z0", "DMR, hold 77"),
]

EFTX_MODS = os.path.join(GAME, "Mods")
eftx_installed = {}                                 # ModInfo name -> folder, for the EFTX family and the NPC fix
if os.path.isdir(EFTX_MODS):
    for d in sorted(os.listdir(EFTX_MODS)):
        mi = os.path.join(EFTX_MODS, d, "ModInfo.xml")
        if (d.startswith(("EFTX_", "Z0_EFTX_", "Z2_EFTX_", "Z8_EFTX_")) or d == "Stallionsdens_NpcCoreKfFixes") and os.path.isfile(mi):
            nm = one(ET.parse(mi).getroot(), "//Name")
            if nm is not None: eftx_installed[nm.get("value")] = d
eftx_edition = next((e for e in EFTX_EDITIONS if os.path.isfile(os.path.join(EFTX_MODS, e, "Config", "items.xml"))), None)
# item -> its element; item -> Z0 or Z8; (item, prop, class) -> the values set
eftx_items, eftx_src, eftx_sets = {}, {}, {}
if eftx_edition:
    if eftx_installed.get(eftx_edition) != eftx_edition:
        raise SystemExit("EFTX: the folder %s has another ModInfo name - EFTX_COND names the edition by it" % eftx_edition)
    eftx_files = [(os.path.join(EFTX_MODS, eftx_edition, "Config", "items.xml"), "Z0")]
    if os.path.isfile(os.path.join(EFTX_MODS, EFTX_Z8, "Config", "items.xml")):
        eftx_files.append((os.path.join(EFTX_MODS, EFTX_Z8, "Config", "items.xml"), "Z8"))
    for d in sorted(os.listdir(EFTX_MODS)):         # every Z2 ammo option installed: each sets Magazine_items
        if d.startswith("Z2_EFTX_") and os.path.isfile(os.path.join(EFTX_MODS, d, "Config", "items.xml")):
            eftx_files.append((os.path.join(EFTX_MODS, d, "Config", "items.xml"), "Z2"))
    for path, src_ in eftx_files:
        root = ET.parse(path, ET.XMLParser(remove_comments=True, huge_tree=True)).getroot()
        for it in root.iter("item"):
            if it.get("name"):
                eftx_items[it.get("name")] = it             # the last definition wins, as in game
                eftx_src[it.get("name")] = src_
        for op in root.iter("setattribute", "set"):
            m = re.match(r"^/items/item\[@name='([^']+)'\](?:/property\[@class='(\w+)'\])?/property\[@name='(\w+)'\](/@value)?$", op.get("xpath") or "")
            if not m or (op.tag == "setattribute") == bool(m.group(4)): continue
            if op.tag == "setattribute" and op.get("name") != "value": continue
            eftx_sets.setdefault((m.group(1), m.group(3), m.group(2)), []).append((op.text or "").strip())

def eftx_prop(name, prop, klass=None):
    """An EFTX item property as defined, following Extends into EFTX's items, then vanilla's."""
    it = eftx_items.get(name)
    if it is None: it = vitem(name)
    for _ in range(12):
        if it is None: return None
        base = it if klass is None else one(it, "property[@class=$c]", c=klass)
        if base is not None:
            p = one(base, "property[@name=$n]", n=prop)
            if p is not None: return p.get("value")
        ext = one(it, "property[@name='Extends']")
        nm = ext.get("value") if ext is not None else None
        it = (eftx_items.get(nm) if nm in eftx_items else vitem(nm)) if nm else None
    return None

def eftx_values(name, prop, klass=None):
    """Every value the installed EFTX files can give a property: each value an op of theirs sets (in any branch: Z8
    defines its guns with Tags "stuff" and sets the real ones per edition), or the defined value when none sets it."""
    return eftx_sets.get((name, prop, klass)) or [eftx_prop(name, prop, klass)]

def eftx_unfit(name):
    """Why an NPC body could not carry this EFTX item under some installed option (ScLoadout.WieldableFamily), or
    None."""
    cls_ = eftx_prop(name, "Class", "Action0") or ""
    if "Ranged" not in cls_ or "Launcher" in cls_: return "Action0 is %r, not a Ranged action" % cls_
    if (eftx_prop(name, "Infinite_ammo", "Action0") or "").strip().lower() == "true": return "infinite ammo"
    if not all(eftx_values(name, "Magazine_items", "Action0")): return "no Magazine_items under some option"
    for v in eftx_values(name, "Tags"):
        tags = {t.strip() for t in (v or "").split(",")}
        if "ranged" not in tags: return "no ranged tag under some option (0-XNPCCore would not treat it as a gun)"
        if tags & EFTX_REFUSED_TAGS: return "a launcher tag (%s) under some option" % ", ".join(sorted(tags & EFTX_REFUSED_TAGS))
    for v in eftx_values(name, "HoldType"):
        if not (v or "").strip().isdigit() or int(v) >= 100 or int(v) == EFTX_DUAL_HOLD: return "hold type %s" % v
    for v in eftx_values(name, "CreativeMode"):
        if (v or "").strip() in ("Dev", "Test", "None"): return "CreativeMode %s" % v
    return None

eftx_tokens = {x[0].lower() for x in XNPC_WEAPONS} | {x[0].lower() for x in IZY_WEAPONS} | {x[0].lower() for x in WOTA_WEAPONS}
eftx_tokens |= {x[0].lower() for x in EFTX_WEAPONS}
eftx_seen, eftx_retiered = set(), []
eftx_rows = []                                      # (item, value, SC tier, Z0 or Z8)
for item, fam, alias, bt, pack, note in EFTX_WEAPONS:
    if item in eftx_seen: raise SystemExit("EFTX_WEAPONS: %s twice" % item)
    eftx_seen.add(item)
    if fam != "firearm": raise SystemExit("EFTX_WEAPONS: %s is a %s (guns only)" % (item, fam))
    if bt not in EFTX_TIER: raise SystemExit("EFTX_WEAPONS: %s has trader tier %r, which EFTX_TIER does not map" % (item, bt))
    if pack not in ("Z0", "Z8"): raise SystemExit("EFTX_WEAPONS: %s comes from %r (want Z0 or Z8)" % (item, pack))
    if re.search(r"[A-Za-z]T(minus1|\d)", item): raise SystemExit("EFTX_WEAPONS: %s has a T<n> SC would read as its tier" % item)
    if not re.match(r"^[A-Za-z0-9]+$", alias): raise SystemExit("EFTX_WEAPONS: alias %r is not letters and digits" % alias)
    if alias.lower() in tokens: raise SystemExit("EFTX_WEAPONS: alias %s is taken" % alias)
    tokens.add(alias.lower())
    if alias.lower() in eftx_tokens: raise SystemExit("EFTX_WEAPONS: alias %s is another row's item name" % alias)
    if item.lower() in {x[0].lower() for x in XNPC_WEAPONS + IZY_WEAPONS + WOTA_WEAPONS}:
        raise SystemExit("EFTX_WEAPONS: %s is already another block's row" % item)
    if eftx_items:
        if item not in eftx_items: raise SystemExit("EFTX_WEAPONS: %s is not in %s%s" % (item, eftx_edition, " or " + EFTX_Z8 if pack == "Z8" else ""))
        if eftx_src[item] != pack: raise SystemExit("EFTX_WEAPONS: %s is %s's, the table says %s" % (item, eftx_src[item], pack))
        why = eftx_unfit(item)
        if why: raise SystemExit("EFTX_WEAPONS: %s: %s - an NPC body cannot carry it" % (item, why))
        tst = sorted(set(v for v in eftx_values(item, "TraderStageTemplate") if v))
        if tst != ["baseTier%d" % bt]: eftx_retiered.append("%s (table baseTier%d, EFTX %s)" % (item, bt, "/".join(tst) or "none"))
    t = EFTX_TIER[bt]
    bands = TIER_BANDS[t]
    first = next(i for i, x in enumerate(bands) if x > 0)
    eftx_rows.append((item, "firearm,%d,%s,bands=%s,%s" % (first, alias, "/".join(fmt_w(x) for x in bands), EFTX_ROW_FLAGS), t, pack))
eftx_new = sorted(n for n, s in eftx_src.items() if s in ("Z0", "Z8") and n not in eftx_seen and not eftx_unfit(n)) if eftx_items else []
eftx_missing_mods = [n for n in re.findall(r"mod_loaded\('([^']+)'\)", EFTX_COND + EFTX_Z8_COND) if n not in eftx_installed and n not in EFTX_EDITIONS]
bp = os.path.join(MOD, "blocks.xml")
src = io.open(bp, encoding="utf-8").read()
if src.count(EX_BEGIN) > 1 or src.count(EX_END) > 1: raise SystemExit("blocks.xml holds the EFTX markers more than once - fix it by hand")
if EX_BEGIN in src:
    src = re.sub(r"\t*" + re.escape(EX_BEGIN) + r".*?" + re.escape(EX_END) + r"\n", "", src, flags=re.S)
if src.count("</configs>") != 1: raise SystemExit("blocks.xml: expected one </configs>")
XW_APPEND = "<append xpath=\"/blocks/block[@name='ConfigSurvivorCommunity']/property[@class='XnpcWeapons']\">\n"
ex = ["\t" + EX_BEGIN + "\n"]
if EFTX_WORDING_MARKER: ex.append("\t" + EFTX_WORDING_MARKER + "\n")
ex += ["\t<!-- EFTX's guns for survivors, only while EFTX is installed with its guns (the Standard or the Slow Progress\n"
       "\t     edition) and Stallionsden's NPC fix (Stallionsdens_NpcCoreKfFixes). By EFTX's own trader tier and the same tier\n"
       "\t     rule as every weapon (XnpcWeapons): T1 survivors carry its tier 0-2 guns (1 and 2 a little rarer), T2 survivors\n"
       "\t     its tier 1-3 (3 rarer), T3 survivors its tier 3-5 (5 rarer). The vanilla guns stay in the rolls, unless\n"
       "\t     Z5_EFTX_No_Vanilla_Ammo takes their ammo (the DLL leaves those out). Left out: its launchers and its guns with an\n"
       "\t     underbarrel grenade launcher. Raiders carry them too (their weapon lists are in entityclasses.xml), all but\n"
       "\t     the guns of Z8_EFTX_Removed_Guns, and can drop them when killed. warm=no: their models load the first time an\n"
       "\t     NPC holds one, not ahead. The guns of Z8_EFTX_Removed_Guns are in only with that mod. Written by\n"
       "\t     Tools/gen_arsenal.py (EFTX_WEAPONS): edit it there. -->\n",
       "\t<conditional>\n", '\t\t<if cond="%s">\n' % EFTX_COND, "\t\t\t" + XW_APPEND]
for item, value, t, pack in eftx_rows:
    if pack == "Z0": ex.append('\t\t\t\t<property name="%s" value="%s" />\n' % (item, value))
ex += ["\t\t\t</append>\n", "\t\t\t<conditional>\n", '\t\t\t\t<if cond="%s">\n' % EFTX_Z8_COND, "\t\t\t\t\t" + XW_APPEND]
for item, value, t, pack in eftx_rows:
    if pack == "Z8": ex.append('\t\t\t\t\t\t<property name="%s" value="%s" />\n' % (item, value))
ex += ["\t\t\t\t\t</append>\n", "\t\t\t\t</if>\n", "\t\t\t</conditional>\n", "\t\t</if>\n", "\t</conditional>\n", "\t" + EX_END + "\n"]
src = src.replace("</configs>", "".join(ex) + "</configs>")
io.open(bp, "w", encoding="utf-8", newline="\n").write(src)

# ------------------------------------------------------------------------------------------------------------
# Round R1 (0-XNPCCore 3.4.02; research DESIGN_R1_BANDITS.md, the user's answers: every recommendation): SC's raiders as
# thin children of 0-XNPCCore's bandits, inside a conditional on those bandits, so the 3.2 game and an 0-XNPCCore without
# them keep the old raiders above. Per sex a template on the bandit of that sex (npcSdcsBanditMelee is male,
# npcSdcsBanditRanged female: the body, sound bank, mass and sex tag are the class's) and the same six leaf names. From
# the bandit, unredeclared so 0-XNPCCore's updates flow through: Class, model, controller, Faction, Hirable,
# IsEnemyEntity, AIPackages (SdcsNpcCore, SdcsBanditCombat), Tags (bandit, no_voice, the sex), ExperienceGain,
# SdcsSpawnAmmo / SdcsSpawnAmmoCount (60 rounds, Q5), SdcsCustomCharacters false, LootDropProb, the T1 loot bag,
# SdcsKeepTarget, npcSdcsBase's player-damage and bandit-aim groups, and its look trigger (SDCS Look, which X1's child ops
# above give back to the bandits; the leaves inherit it, so it is never declared twice). SC's on the templates: the marker
# the DLL gates on (BANDIT_MARKER, ScXnpc.IsBanditRaider), an empty look pool (the fail-safe: 0-XNPCCore's full look
# applier stops at its empty-pool check before it touches the name, archetype or armour should the DLL's re-route to its
# gear-only half not bind), the raider title, map markers, no bag stock, no inventory window, SC's chase speeds (Q4), SC's
# worn armor scale and the raider group (no landmine immunity, the kill XP bonus by weapon, Q2). On the leaves: SC's
# raider names, the tier's armor tier (0-XNPCCore's bandit spread reads it; SC skips that spread, X19), the tier's weapon
# list (below), the tier's kit melee (Q14) and loot bag colour (Q3).
#
# The weapon list (SdcsWeapons): 0-XNPCCore rolls one entry per raider, uniformly (WeaponRollRules.PickWeaponIndex: 1 +
# Mix(entity id, 31806) % length), and keeps the 1-based index in the SdcsWeapon cvar, saved with the raider. Weights are
# duplicate entries: SC's raider odds when R1 was made (Q1(a), BANDIT_*_SHARE), each weapon of a family by ScLoadout's
# own weights (round GE1: its own band weight, as XnpcWeapons' bands= now give it; R1 split a group's weight over the
# family's weapons of that group), every weapon SC could roll at that tier at least once, BANDIT_LIST_SIZE entries. With
# IZY Classic (and Combat Sandbox) a nested conditional sets a list of its own: R1's was the same list plus a suffix, the
# smallest one that brings every family's share and the IZY guns' share within one point of SC's odds with that pack (an
# IZY gun whose odds round to no entry at a tier is in the next tier's list). Because the index is saved, a list may
# only ever grow at its end: BANDIT_SNAPSHOT holds the lists as they were generated, and a regenerated list that does not
# start with its snapshot stops this script (the DLL's sc_rWeapon guard re-finds a saved raider's weapon anyway, but the
# guard is the second line). Round GE1 (new odds: more guns at T1 and T2, per-item weights) grows each list from its
# snapshot (bandit_grow): the shortest extension that brings every family's share, every weapon's share
# (BANDIT_ITEM_TOLERANCE) and, with IZY Classic, the IZY guns' share within one point of the new odds. The vanilla and the
# IZY list each grow on their own, so since GE1 an IZY list starts with R1's vanilla list only (its first
# BANDIT_LIST_SIZE entries), not with the whole vanilla list; a raider whose index lies past that switches through the
# sc_rWeapon guard when IZY Classic comes or goes. 0-XNPCCore grants its spawn ammo only for the guns its own table names
# (NPCCORE_WEAPON_AMMO): every vanilla list item must be in it or be melee; IZY's guns are not, and the DLL grants theirs
# (Q7).
# ------------------------------------------------------------------------------------------------------------
BANDIT_PARENT = {True: "npcSdcsBanditMelee", False: "npcSdcsBanditRanged"}
BANDIT_TEMPLATE = {True: "scRaiderBanditMale", False: "scRaiderBanditFemale"}
BANDIT_MARKER = "ScBanditRaider"                     # ScXnpc.BanditMarker in the DLL
BANDIT_KIT = {1: "meleeWpnClubT0WoodenClub", 2: "meleeWpnClubT1BaseballBat", 3: "meleeWpnBladeT3Machete"}   # Q14
BANDIT_LOOT_BAG = {1: None, 2: "EntityLootContainerStrong", 3: "EntityLootContainerBoss"}                   # Q3 (T1: the bandit's own)
# X2 (0-XNPCCore 3.4.03): a dead bandit's bag holds its weapon or the weapon's parts half the time, a whole weapon at
# SdcsDropQuality - 1-2 on the tier-1 bandits SC's templates extend, 2-3 and 3-4 on 0-XNPCCore's own tier 2 and 3 bandits
DROP_QUALITY = {1: None, 2: "2-3", 3: "3-4"}
# Q1(a): blocks.xml's RaiderRangedShare 0.3,0.4,0.5, RaiderFirearmChance 0.12 and RaiderFirearmChanceT3 0.85 when R1 was
# made - a ranged weapon at 30/40/50% by tier, of those a firearm at 12/12/85% (else a bow or crossbow), the rest melee.
# Round GE1 (the user, 2026-12-03: more raider guns early): a firearm for 10% of T1 raiders and 15% of T2 raiders (they
# were 4.6% and 5.7%), so of the ranged ones 1/3 at T1 and 37.5% at T2; T3 unchanged (85% of half, 42.5%).
BANDIT_RANGED_SHARE = (0.3, 0.4, 0.5)
BANDIT_FIREARM_SHARE = (0.3333333333333333, 0.375, 0.85)        # a literal: verify_arsenal.py reads it with ast.literal_eval
BANDIT_LIST_SIZE = 200
BANDIT_ITEM_TOLERANCE = 0.01       # GE1: each weapon's share of a grown list within one point of its odds
BANDIT_SNAPSHOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "raider_weapon_lists.txt")
# Round E2 + W2 (the user: "build them together, with raiders firing EFTX automatics in bursts like survivors"): one
# list per mix of the three optional packs - IZY Classic (IZY_COND), EFTX (EFTX_COND, Z8's guns left out) and Weapons of
# the Apocalypse (WOTA_COND) - set by conditions that exclude each other (bandit_variant_cond). Each entry is
# (variant, IZY, EFTX, WotA):
BANDIT_VARIANTS = (("vanilla", False, False, False), ("izy", True, False, False), ("eftx", False, True, False),
                   ("izyeftx", True, True, False), ("wota", False, False, True), ("izywota", True, False, True),
                   ("eftxwota", False, True, True), ("izyeftxwota", True, True, True))
BANDIT_VARIANT_MAX = 1000          # a new variant's list longer than this stops the run (the round's brief: curate first)
BANDIT_ARMOR_GROUP = "SurvivorCommunity raider worn armor scale"
# 0-XNPCCore 3.4.02's own weapon table (NPCSdcsCharacters.Pure.WeaponRollRules..cctor, read from its IL: s_ammoByWeapon and
# s_meleeWeapons). A gun it names gets SdcsSpawnAmmoCount rounds of that ammo when it is rolled; a melee weapon needs none.
NPCCORE_WEAPON_AMMO = {
    "gunHandgunT0PipePistol": "ammo9mmBulletBall", "gunShotgunT0PipeShotgun": "ammoShotgunShell",
    "gunRifleT0PipeRifle": "ammo762mmBulletBall", "gunMGT0PipeMachineGun": "ammo762mmBulletBall",
    "gunHandgunT1Pistol": "ammo9mmBulletBall", "gunBowT0PrimitiveBow": "ammoArrowStone", "gunBowT1WoodenBow": "ammoArrowStone",
    "gunBowT1IronCrossbow": "ammoCrossbowBoltStone", "gunMGT1AK47": "ammo762mmBulletBall", "gunRifleT1HuntingRifle": "ammo762mmBulletBall",
    "gunShotgunT1DoubleBarrel": "ammoShotgunShell", "gunHandgunT2Magnum44": "ammo44MagnumBulletBall",
    "gunRifleT2LeverActionRifle": "ammo762mmBulletBall", "gunShotgunT2PumpShotgun": "ammoShotgunShell",
    "gunMGT2TacticalAR": "ammo762mmBulletBall", "gunHandgunT3SMG5": "ammo9mmBulletBall", "gunHandgunT3DesertVulture": "ammo44MagnumBulletBall",
    "gunRifleT3SniperRifle": "ammo762mmBulletBall", "gunShotgunT3AutoShotgun": "ammoShotgunShell", "gunMGT3M60": "ammo762mmBulletBall",
    "gunBowT3CompoundBow": "ammoArrowStone", "gunBowT3CompoundCrossbow": "ammoCrossbowBoltStone",
}
NPCCORE_MELEE = ["meleeWpnClubT0WoodenClub", "meleeWpnBladeT0BoneKnife", "meleeWpnSpearT0StoneSpear", "meleeWpnSledgeT0StoneSledgehammer",
                 "meleeWpnKnucklesT0LeatherKnuckles", "meleeWpnBatonT0PipeBaton", "meleeWpnBladeT1HuntingKnife", "meleeWpnClubT1BaseballBat",
                 "meleeWpnSpearT1IronSpear", "meleeWpnKnucklesT1IronKnuckles", "meleeWpnSledgeT1IronSledgehammer", "meleeToolAxeT1IronFireaxe",
                 "meleeWpnBatonT2StunBaton", "meleeToolAxeT2SteelAxe", "meleeWpnBladeT3Machete", "meleeWpnClubT3SteelClub",
                 "meleeWpnKnucklesT3SteelKnuckles", "meleeWpnSledgeT3SteelSledgehammer", "meleeWpnSpearT3SteelSpear"]
BANDIT_FAMILIES = ("melee", "bow", "firearm")

def bandit_shares(band):
    r, f = BANDIT_RANGED_SHARE[band], BANDIT_FIREARM_SHARE[band]
    return {"melee": 1.0 - r, "bow": r * (1.0 - f), "firearm": r * f}

def bandit_probs(rows, band):
    """rows: (item, family, bands, group), the table's order. Each weapon's odds at this band: its family's share times its
    weight in the family, ScLoadout.Weapon.Weight's: its own band weight (round GE1; R1 split the group's weight over the
    family's weapons of that group that weigh anything at the band)."""
    w = {}
    for item, fam, bands, grp in rows:
        if bands[band] <= 0: continue
        w[item] = (fam, bands[band])
    sh, p = bandit_shares(band), {}
    for fam in BANDIT_FAMILIES:
        tot = sum(x for f, x in w.values() if f == fam)
        if tot <= 0: raise SystemExit("R1: no %s weapon at band %d for the raider lists" % (fam, band))
        for item, (f, x) in w.items():
            if f == fam: p[item] = sh[fam] * x / tot
    return p

def bandit_counts(p, total, start=None):
    """Entries per weapon for a list of this length: start's counts kept (the list it extends), every weapon of p at least
    one when there is no start, the rest by the largest shortfall against p (the table's order breaks a tie)."""
    c = dict(start) if start else {k: max(1, int(p[k] * total)) for k in p}
    for k in p: c.setdefault(k, 0)
    if sum(c.values()) > total: raise SystemExit("R1: %d entries do not fit a list of %d" % (sum(c.values()), total))
    while sum(c.values()) < total:
        k = max(p, key=lambda x: p[x] * total - c[x])
        c[k] += 1
    return c

def bandit_family_error(c, fam_of, band):
    tot = float(sum(c.values()))
    sh = bandit_shares(band)
    return max(abs(sum(v for k, v in c.items() if fam_of[k] == f) / tot - sh[f]) for f in BANDIT_FAMILIES)

def bandit_item_error(c, p):
    tot = float(sum(c.values()))
    return max(abs(c.get(k, 0) / tot - p[k]) for k in p)

def bandit_pack_error(c, packs):
    """Round E2 + W2: the largest gap between a pack's share of the list and its odds; packs: (its items, its odds)."""
    tot = float(sum(c.values()))
    return max([abs(sum(v for k, v in c.items() if k in items) / tot - t) for items, t in packs] or [0.0])

def bandit_meets(c, p, band, packs):
    """GE1's rules for a list's counts (round E2 + W2: with packs, each pack's share within one point too)."""
    if min(c[k] for k in p) < 1: return False                # every weapon SC could roll at that tier at least once
    if bandit_family_error(c, fam_of, band) > 0.01 or bandit_item_error(c, p) > BANDIT_ITEM_TOLERANCE: return False
    return not packs or bandit_pack_error(c, packs) <= 0.01

def bandit_grow(p, start, band, izy_target=None, limit=None, packs=None):
    """Round GE1: the shortest list that keeps start (a snapshot list: its entries, in order) and brings every family's
    share, every weapon's share (BANDIT_ITEM_TOLERANCE) and, given izy_target, the IZY guns' share within one point of p;
    counts by weapon. A weapon start holds that p no longer weighs keeps its entries (it can never be taken out).
    Round E2 + W2: packs, (items, odds) pairs, holds each of those packs' share within one point the same way."""
    s = {}
    for k in start: s[k] = s.get(k, 0) + 1
    for k in s:
        if k not in p: raise SystemExit("GE1: %s is in a raider list snapshot but no longer weighs anything at T%d" % (k, band + 1))
    for m_ in range(len(start), limit or 12 * max(len(start), BANDIT_LIST_SIZE)):
        c = bandit_counts(p, m_, s)
        if not bandit_meets(c, p, band, packs): continue
        if izy_target is not None and abs(sum(v for k, v in c.items() if k.startswith("IZY")) / float(m_) - izy_target) > 0.01: continue
        return c, s
    raise SystemExit("GE1: no raider list up to %d entries meets the odds at T%d" % (limit or 12 * max(len(start), BANDIT_LIST_SIZE), band + 1))

def bandit_fresh(p, band, packs):
    """Round E2 + W2: the first list of a variant with no snapshot line yet: R1's way (every weapon at least once, the
    rest by the largest shortfall), the shortest of at least BANDIT_LIST_SIZE entries that meets bandit_grow's rules,
    so the next run's bandit_grow keeps it exactly as it is."""
    for m_ in range(BANDIT_LIST_SIZE, 12 * BANDIT_LIST_SIZE):
        if sum(max(1, int(p[k] * m_)) for k in p) > m_: continue
        c = bandit_counts(p, m_)
        if bandit_meets(c, p, band, packs): return c
    raise SystemExit("E2/W2: no new raider list up to %d entries meets the odds at T%d" % (12 * BANDIT_LIST_SIZE, band + 1))

def bandit_entries(c, order, minus=None):
    out = []
    for k in order:
        out += [k] * (c.get(k, 0) - (minus.get(k, 0) if minus else 0))
    return out

van_rows = [(item, fam, list(TIER_BANDS[name_tier(item)]), "T%d" % name_tier(item)) for item, fam, tier, token in XNPC_WEAPONS]
izy_fam = dict((x[0], x[1]) for x in IZY_WEAPONS)
izy_rows4 = [(item, izy_fam[item], list(IZY_BANDS[t]), "T%d" % t) for item, value, t in izy_rows]
# round E2 + W2: E1's EFTX rows from the edition only (Z8_EFTX_Removed_Guns' three stay off raider lists, so Z8 does not
# double the variants), each on its EFTX_TIER band row; W1's WotA rows with the weights the WotA block writes (40% of
# the melee weight at every band; never a unique)
eftx_rows4 = [(item, "firearm", list(TIER_BANDS[t]), "T%d" % t) for item, value, t, pack in eftx_rows if pack == "Z0"]
wota_rows4 = [(item, "melee", list(w), "W%d" % t) for item, value, t, rarity, w in wota_rows]
fam_of = dict((r[0], r[1]) for r in van_rows + izy_rows4 + eftx_rows4 + wota_rows4)
# 0-XNPCCore grants spawn ammo by its own table (Q5): every vanilla list item must be in it or be melee. Round E2 + W2:
# the EFTX and WotA rows are exempt, as IZY's are (0-XNPCCore 3.5 grants a gun it does not know its first Magazine_items
# entry; a WotA melee weapon needs none, and 0-XNPCCore logs once a session that it "would be a club" - harmless: the
# weapon is still given, only no ammo with it)
for item, fam, bands, grp in van_rows:
    if fam == "melee" and item not in NPCCORE_MELEE: raise SystemExit("R1: melee weapon %s is not in 0-XNPCCore's melee set" % item)
    if fam != "melee" and item not in NPCCORE_WEAPON_AMMO: raise SystemExit("R1: %s is not in 0-XNPCCore's ammo table - it would roll with no ammo" % item)
    if fam != "melee" and NPCCORE_WEAPON_AMMO[item] != (vprop(vitem(item), "Magazine_items", "Action0") or "").split(",")[0].strip():
        raise SystemExit("R1: 0-XNPCCore's ammo for %s (%s) is not its first magazine item" % (item, NPCCORE_WEAPON_AMMO[item]))
def bandit_snapshot_lists():
    """BANDIT_SNAPSHOT's lists by (class, variant), or {} when there is none yet."""
    old = {}
    if os.path.isfile(BANDIT_SNAPSHOT):
        for ln in io.open(BANDIT_SNAPSHOT, encoding="utf-8").read().splitlines():
            if not ln.strip() or ln.startswith("#"): continue
            parts = ln.split("\t")
            if len(parts) != 3: raise SystemExit("R1: %s: unreadable line %r" % (BANDIT_SNAPSHOT, ln[:80]))
            old[(parts[0], parts[1])] = parts[2].split(",")
    return old

bandit_lists, bandit_stats = {}, {}
bandit_old = bandit_snapshot_lists()
for tier in (1, 2, 3):
    band = tier - 1
    pv = bandit_probs(van_rows, band)
    pa = bandit_probs(van_rows + izy_rows4, band)
    izy_target = sum(v for k, v in pa.items() if k.startswith("IZY"))
    van_order, all_order = [r[0] for r in van_rows], [r[0] for r in van_rows + izy_rows4]
    old_v, old_i = bandit_old.get((raider(True, tier), "vanilla")), bandit_old.get((raider(True, tier), "izy"))
    for male in (False,):
        if bandit_old.get((raider(male, tier), "vanilla")) != old_v or bandit_old.get((raider(male, tier), "izy")) != old_i:
            raise SystemExit("GE1: the T%d raider lists differ by sex in %s - both sexes share one list" % (tier, BANDIT_SNAPSHOT))
    if old_v and old_i:
        # GE1: each list grows from its snapshot to the new odds (bandit_grow)
        cv, sv = bandit_grow(pv, old_v, band)
        vlist = old_v + bandit_entries(cv, van_order, sv)
        ca, sa = bandit_grow(pa, old_i, band, izy_target)
        ilist = old_i + bandit_entries(ca, all_order, sa)
    else:
        cv = bandit_counts(pv, BANDIT_LIST_SIZE)
        vlist = bandit_entries(cv, van_order)
        for m_ in range(BANDIT_LIST_SIZE, 12 * BANDIT_LIST_SIZE):
            ca = bandit_counts(pa, m_, cv)
            izy_got = sum(v for k, v in ca.items() if k.startswith("IZY")) / float(m_)
            if bandit_family_error(ca, fam_of, band) <= 0.01 and abs(izy_got - izy_target) <= 0.01: break
        else:
            raise SystemExit("R1: no IZY suffix up to %d entries meets the shares at T%d" % (12 * BANDIT_LIST_SIZE, tier))
        ilist = vlist + bandit_entries(ca, all_order, cv)
    if BANDIT_KIT[tier] not in vlist: raise SystemExit("R1: the T%d kit %s is not in the T%d list" % (tier, BANDIT_KIT[tier], tier))
    bandit_stats[tier] = (cv, ca, izy_target, pv, pa)
    for male in (True, False):
        n = raider(male, tier)
        bandit_lists[(n, "vanilla")] = vlist
        bandit_lists[(n, "izy")] = ilist

# Round E2 + W2: the other six variants, one per mix of IZY Classic, EFTX and WotA (BANDIT_VARIANTS). Each is its own
# list: vanilla's rows plus those of its packs, by bandit_probs, each pack's share within one point of its odds (its
# share of its family: EFTX of the firearms, WotA of the melee weapons, IZY of the firearms and bows). A variant with a
# snapshot line grows from it (bandit_grow, as GE1's two); one without gets a fresh list (bandit_fresh), not the vanilla
# list plus a suffix: EFTX takes about 85% of the firearm odds, so a list that kept vanilla's entries in front would
# have to run past 1000 entries to bring the vanilla guns down to their share (IZY's T3 list, 1216 entries, is that
# effect). A saved raider whose variant switches keeps its weapon through the DLL's sc_rWeapon guard
# (ScBandits.FixIndex) whenever that weapon is on the new list - every vanilla weapon is on all eight - and 0-XNPCCore
# rolls again otherwise.
izy_items_set = set(r[0] for r in izy_rows4)
eftx_items_set = set(r[0] for r in eftx_rows4)
wota_items_set = set(r[0] for r in wota_rows4)
bandit_variant_stats = {}
for tier in (1, 2, 3):
    band = tier - 1
    for variant, has_izy, has_eftx, has_wota in BANDIT_VARIANTS:
        if variant in ("vanilla", "izy"): continue           # R1 and GE1's two, above
        rows = van_rows + (izy_rows4 if has_izy else []) + (eftx_rows4 if has_eftx else []) + (wota_rows4 if has_wota else [])
        p = bandit_probs(rows, band)
        packs = [(items, sum(v for k, v in p.items() if k in items)) for on, items in
                 ((has_izy, izy_items_set), (has_eftx, eftx_items_set), (has_wota, wota_items_set)) if on]
        old = bandit_old.get((raider(True, tier), variant))
        if bandit_old.get((raider(False, tier), variant)) != old:
            raise SystemExit("E2/W2: the T%d %s raider lists differ by sex in %s - both sexes share one list" % (tier, variant, BANDIT_SNAPSHOT))
        order = [r[0] for r in rows]
        if old:
            c, s = bandit_grow(p, old, band, packs=packs)
            lst = old + bandit_entries(c, order, s)
        else:
            c = bandit_fresh(p, band, packs)
            lst = bandit_entries(c, order)
        if BANDIT_KIT[tier] not in lst: raise SystemExit("E2/W2: the T%d kit %s is not in the T%d %s list" % (tier, BANDIT_KIT[tier], tier, variant))
        if len(lst) > BANDIT_VARIANT_MAX:
            raise SystemExit("E2/W2: the T%d %s raider list would have %d entries, over BANDIT_VARIANT_MAX %d - curate before raising it"
                             % (tier, variant, len(lst), BANDIT_VARIANT_MAX))
        bandit_variant_stats[(tier, variant)] = (c, p, packs)
        for male in (True, False):
            bandit_lists[(raider(male, tier), variant)] = lst

def bandit_snapshot(lists):
    """The append-only rule against BANDIT_SNAPSHOT (class, variant, list per line); writes the file when a list is new or longer."""
    old = {}
    if os.path.isfile(BANDIT_SNAPSHOT):
        for ln in io.open(BANDIT_SNAPSHOT, encoding="utf-8").read().splitlines():
            if not ln.strip() or ln.startswith("#"): continue
            parts = ln.split("\t")
            if len(parts) != 3: raise SystemExit("R1: %s: unreadable line %r" % (BANDIT_SNAPSHOT, ln[:80]))
            old[(parts[0], parts[1])] = parts[2].split(",")
    for key, o in old.items():
        new = lists.get(key)
        if new is None: raise SystemExit("R1: %s %s list is in %s but no longer generated - saved raiders index it" % (key[0], key[1], BANDIT_SNAPSHOT))
        if new[:len(o)] != o:
            bad = next((i for i in range(min(len(o), len(new))) if new[i] != o[i]), min(len(o), len(new)))
            raise SystemExit("R1: the %s %s weapon list no longer starts with the generated one in %s (entry %d: %s, was %s) - saved raiders "
                             "keep the index of their weapon (SdcsWeapon), so a list may only grow at its end"
                             % (key[0], key[1], os.path.basename(BANDIT_SNAPSHOT), bad + 1, new[bad] if bad < len(new) else "(none)", o[bad] if bad < len(o) else "(none)"))
    if any(old.get(k) != v for k, v in lists.items()):
        head = ("# Tools/gen_arsenal.py (round R1): the raiders' SdcsWeapons lists as generated. A saved raider keeps the 1-based index\n"
                "# of its weapon in its class's list (0-XNPCCore's SdcsWeapon cvar), so these lists may only grow at their end: the\n"
                "# generator stops when a list it makes does not start with the one here. class, variant (vanilla; izy = with IZY\n"
                "# Classic; round E2 + W2: eftx = with EFTX, wota = with Weapons of the Apocalypse, and their mixes izyeftx,\n"
                "# izywota, eftxwota, izyeftxwota), entries; tab-separated.\n")
        io.open(BANDIT_SNAPSHOT, "w", encoding="utf-8", newline="\n").write(
            head + "".join("%s\t%s\t%s\n" % (k[0], k[1], ",".join(v)) for k, v in sorted(lists.items())))
        return "written"
    return "unchanged"
for tier in (1, 2, 3):
    for male in (True, False):
        n = raider(male, tier)
        # GE1: the two lists grow on their own since GE1 - they share R1's first BANDIT_LIST_SIZE entries
        if bandit_lists[(n, "izy")][:BANDIT_LIST_SIZE] != bandit_lists[(n, "vanilla")][:BANDIT_LIST_SIZE]:
            raise SystemExit("R1: %s's IZY list does not start with its vanilla list's first %d entries" % (n, BANDIT_LIST_SIZE))
bandit_snap = bandit_snapshot(bandit_lists)

# the classes the block names must exist where the game will look for them
for male in (True, False):
    b = cls(BANDIT_PARENT[male])
    if b is None: raise SystemExit("R1: 0-XNPCCore has no %s - update BANDIT_PARENT" % BANDIT_PARENT[male])
    if b.get("extends") not in XNPC_SURVIVORS: raise SystemExit("R1: %s no longer extends one of the six survivor classes (X1's child ops give it its look trigger)" % BANDIT_PARENT[male])
    if (class_prop(BANDIT_PARENT[male], "IsMale") or "true").lower() != ("true" if male else "false"):
        raise SystemExit("R1: %s is not %s - BANDIT_PARENT pairs the sexes wrong" % (BANDIT_PARENT[male], "male" if male else "female"))
van_classes = ET.parse(os.path.join(VAN, "entityclasses.xml")).getroot()
for bag in BANDIT_LOOT_BAG.values():
    if bag and not van_classes.xpath("//entity_class[@name=$n]", n=bag): raise SystemExit("R1: loot bag class %s is not vanilla" % bag)
for kit in BANDIT_KIT.values():
    if vitem(kit) is None: raise SystemExit("R1: kit melee %s is not a vanilla item" % kit)

BANDIT_HEAD = """
%(wmark)s\t<!-- GENERATED by Tools/gen_arsenal.py (round R1, bandit_block): edit it there, not here.

\t     With 0-XNPCCore's bandits (3.4.02 and later; never on game 3.2), SurvivorCommunity's raiders are thin children of
\t     them: the six raider classes above go and come back with the same names on a template per sex,
\t       %(tm)s on %(pm)s (male),
\t       %(tf)s on %(pf)s (female).
\t     The bandit gives the body, faction, AI, tags, kill XP, spawn ammo (60 rounds), loot bag and its look trigger
\t     (SDCS Look, which the block above gives back to the bandits): the DLL routes that trigger to 0-XNPCCore's
\t     gear-only half (the weapon roll, the ammo, the weapon in the bag, the hand) and keeps SC's look, name and Shooting
\t     stars (%(marker)s marks these classes). The empty look pool is the fail-safe: should that re-route not
\t     bind, 0-XNPCCore's applier stops there, before the name, archetype and armour. SC's: the raider title, map
\t     markers, no bag stock, no inventory window, SC's chase speeds, worn armor at RaiderArmorResist, no landmine
\t     immunity, kill XP raised by weapon (the cvar %(xp)s).
\t     Per tier: SC's raider names, the armor tier, the loot bag (T1 plain, T2 blue, T3 red), the kit melee
\t       %(kits)s,
\t     and the weapon list 0-XNPCCore rolls one entry of. Duplicates are the weights: SC's raider odds, ranged
\t     %(ranged)s by tier, of those firearms %(fire)s, else bows and crossbows, the rest melee (the lists' own
\t     shares in whole entries; they aim at ranged %(ranged_aim)s, firearms %(fire_aim)s). A saved raider keeps
\t     its entry's index, so these lists only ever grow at their end (Tools/raider_weapon_lists.txt). With IZY Classic,
\t     EFTX or Weapons of the Apocalypse installed, each class takes the list made for that mix of them instead (the
\t     conditional after the classes). -->
\t<conditional>
\t\t<if cond="%(cond)s">
\t\t\t<remove xpath="/entity_classes/entity_class[%(old)s]"/>
\t\t\t<append xpath="/entity_classes">
"""
# round E2 + W2: until the user approves the words of the changed and new comments of the raider lists; "" once
# approved. The first goes above BANDIT_HEAD's comment, the second above BANDIT_VARIANTS_HEAD.
BANDIT_WORDING_MARKER = ""
BANDIT_VARIANTS_MARKER = ""
BANDIT_VARIANTS_HEAD = """\t\t\t<!-- With IZY Classic, EFTX (its Standard or Slow Progress edition, with Stallionsden's NPC Core + KF Fixes)
\t\t\t     or Weapons of the Apocalypse installed: one list per mix of them, made like the lists above. Next to the
\t\t\t     vanilla weapons it holds IZY Classic's guns, EFTX's guns (not the three of its Removed Guns add-on) and
\t\t\t     Weapons of the Apocalypse's melee weapons (not its job tools or one-of-a-kind ones), each weighted by tier
\t\t\t     as for survivors. Each condition names all three mods, so exactly one list applies. A raider drops its
\t\t\t     weapon, or parts of it, as 0-XNPCCore's bandits do. -->
"""
BANDIT_VARIANT_NOTE = {"izy": "with IZY Classic", "eftx": "with EFTX", "izyeftx": "with IZY Classic and EFTX",
                       "wota": "with Weapons of the Apocalypse", "izywota": "with IZY Classic and Weapons of the Apocalypse",
                       "eftxwota": "with EFTX and Weapons of the Apocalypse", "izyeftxwota": "with all three"}
BANDIT_TEMPLATE_XML = """\t\t\t\t<entity_class name="%(name)s" extends="%(base)s">
\t\t\t\t\t<property name="UserSpawnType" value="None"/>
\t\t\t\t\t<property name="%(marker)s" value="true"/>
\t\t\t\t\t<property name="SdcsLookArchetypes" value=""/>
\t\t\t\t\t<property name="IsQuestGiver" value="false"/>
\t\t\t\t\t<property name="Titles" value="Raider"/>
\t\t\t\t\t<property name="NavObject" value="%(nav)s"/>
\t\t\t\t\t<property name="BagItems" value="none"/>
\t\t\t\t\t<property name="HarvestItems" value="none"/>
\t\t\t\t\t<property name="MoveSpeed" value="1.6"/>
\t\t\t\t\t<property name="MoveSpeedAggro" value="2.9, 3.1"/>
\t\t\t\t\t<property name="MoveSpeedPanic" value="2.9"/>
\t\t\t\t\t<effect_group name="%(armor_group)s">
\t\t\t\t\t\t<passive_effect name="PhysicalDamageResist" operation="perc_add" value="%(armor)s"/>
\t\t\t\t\t\t<passive_effect name="PhysicalDamageResist" operation="base_add" value="@sc_classicresist"/>
\t\t\t\t\t</effect_group>
\t\t\t\t\t<effect_group name="SurvivorCommunity raider">
\t\t\t\t\t\t<passive_effect name="LandMineImmunity" operation="base_set" value="0"/>
\t\t\t\t\t\t<passive_effect name="ExperienceGain" operation="perc_add" value="@%(xp)s"/>
\t\t\t\t\t</effect_group>
\t\t\t\t</entity_class>
"""
BANDIT_LEAF_XML = """\t\t\t\t<entity_class name="%(name)s" extends="%(template)s">
\t\t\t\t\t<property name="UserSpawnType" value="Menu"/>
\t\t\t\t\t<property name="Names" value="%(names)s"/>
\t\t\t\t\t<property name="SdcsArmorTier" value="%(tier)d"/>
\t\t\t\t\t<property class="ItemsOnEnterGame">
\t\t\t\t\t\t<property name="GameModeSurvival" value="%(kit)s"/>
\t\t\t\t\t\t<property name="GameModeSurvivalSP" value="%(kit)s"/>
\t\t\t\t\t\t<property name="GameModeSurvivalMP" value="%(kit)s"/>
\t\t\t\t\t</property>
%(loot)s%(drop)s\t\t\t\t\t<property name="SdcsWeapons" value="%(weapons)s"/>
\t\t\t\t</entity_class>
"""

def bandit_list_shares(tier):
    """Round GE1 (review): a T-tier vanilla raider list's own shares - ranged entries of all, firearms of the ranged ones -
    as its whole entries give them (each family within one point of its aim, so the firearms' share of the ranged ones
    is further off: 31/36/86% for the aims 1/3, 3/8, 85%)."""
    l = bandit_lists[(raider(True, tier), "vanilla")]
    rng = [k for k in l if fam_of[k] != "melee"]
    return len(rng) / float(len(l)), sum(1 for k in rng if fam_of[k] == "firearm") / float(len(rng))

def bandit_block():
    def q(x): return x.replace("'", "&quot;")
    xp_m = "/entity_classes/entity_class[@name='%s']/@name" % BANDIT_PARENT[True]
    xp_f = "/entity_classes/entity_class[@name='%s']/@name" % BANDIT_PARENT[False]
    old = " or ".join("@name='%s'" % n for n in [RAIDER_TEMPLATE[True], RAIDER_TEMPLATE[False]] + RAIDERS)
    out = [BANDIT_HEAD % {"tm": BANDIT_TEMPLATE[True], "pm": BANDIT_PARENT[True], "tf": BANDIT_TEMPLATE[False], "pf": BANDIT_PARENT[False],
                          "marker": BANDIT_MARKER, "xp": RAIDER_XP_CVAR, "old": old,
                          "kits": ", ".join(BANDIT_KIT[t] for t in (1, 2, 3)),
                          "ranged": "/".join("%.0f%%" % (100 * bandit_list_shares(t)[0]) for t in (1, 2, 3)),
                          "fire": "/".join("%.0f%%" % (100 * bandit_list_shares(t)[1]) for t in (1, 2, 3)),
                          "ranged_aim": "/".join("%g%%" % (100 * x) for x in BANDIT_RANGED_SHARE),
                          "fire_aim": "/".join("%.3g%%" % (100 * x) for x in BANDIT_FIREARM_SHARE),
                          "cond": "xpath('%s') != null and xpath('%s') != null" % (q(xp_m), q(xp_f)),
                          "wmark": "\t" + BANDIT_WORDING_MARKER + "\n" if BANDIT_WORDING_MARKER else ""}]
    for male in (True, False):
        out.append(BANDIT_TEMPLATE_XML % {"name": BANDIT_TEMPLATE[male], "base": BANDIT_PARENT[male], "marker": BANDIT_MARKER,
                                          "nav": RAIDER_NAV_OBJECT, "armor_group": BANDIT_ARMOR_GROUP,
                                          "armor": "@" + ARMOR_CVAR, "xp": RAIDER_XP_CVAR})
        for tier in (1, 2, 3):
            n = raider(male, tier)
            bag = BANDIT_LOOT_BAG[tier]
            out.append(BANDIT_LEAF_XML % {"name": n, "template": BANDIT_TEMPLATE[male], "names": NAMES[("r", male)], "tier": tier,
                                          "kit": BANDIT_KIT[tier], "weapons": ",".join(bandit_lists[(n, "vanilla")]),
                                          "loot": ('\t\t\t\t\t<property name="LootDropEntityClass" value="%s"/>\n' % bag) if bag else "",
                                          "drop": ('\t\t\t\t\t<property name="SdcsDropQuality" value="%s"/>\n' % DROP_QUALITY[tier]) if DROP_QUALITY[tier] else ""})
    out.append("\t\t\t</append>\n")
    if BANDIT_VARIANTS_MARKER: out.append("\t\t\t" + BANDIT_VARIANTS_MARKER + "\n")
    out.append(BANDIT_VARIANTS_HEAD)
    out.append("\t\t\t<conditional>\n")
    for variant, has_izy, has_eftx, has_wota in BANDIT_VARIANTS:
        if variant == "vanilla": continue                    # the lists above
        out.append("\t\t\t\t<!-- %s -->\n" % BANDIT_VARIANT_NOTE[variant])
        out.append('\t\t\t\t<if cond="%s">\n' % bandit_variant_cond(has_izy, has_eftx, has_wota))
        for male in (True, False):
            for tier in (1, 2, 3):
                n = raider(male, tier)
                out.append("\t\t\t\t\t<set xpath=\"/entity_classes/entity_class[@name='%s']/property[@name='SdcsWeapons']/@value\">%s</set>\n"
                           % (n, ",".join(bandit_lists[(n, variant)])))
        out.append("\t\t\t\t</if>\n")
    out.append("\t\t\t</conditional>\n\t\t</if>\n\t</conditional>\n")
    return "".join(out)

def bandit_variant_cond(has_izy, has_eftx, has_wota):
    """Round E2 + W2: a variant's condition - every pack gate, each as it is or negated, so no two variants' conditions
    can both be true (verify_arsenal.py checks it for every mix of the gates' mods). Brackets around each gate: EFTX's
    has an 'or' inside."""
    return " and ".join(("(%s)" if on else "not (%s)") % cond for on, cond in ((has_izy, IZY_COND), (has_eftx, EFTX_COND), (has_wota, WOTA_COND)))

ec_out.append(bandit_block())
ec_out.append(enclave_drop_classes())
ec_out.append(military_drop_classes())     # MIL1: GRANITE's crates
ec_out.append(EVENT_CRATE_XML % {"base": VANILLA_CRATE})     # round EV3: a random event's crate
ec_out.append("</configs>\n")
io.open(os.path.join(MOD, "entityclasses.xml"), "w", encoding="utf-8", newline="\n").write("".join(ec_out))

# ------------------------------------------------------------------------------------------------------------
# Localization.csv: a row for every leaf class, managed by key
# ------------------------------------------------------------------------------------------------------------
lp = os.path.join(MOD, "Localization.csv")
raw = io.open(lp, encoding="utf-8").read()
nl = "\r\n" if "\r\n" in raw else "\n"
lines = raw.split(nl)
managed = set(RAIDERS) | set(n for n, _ in SOLDIERS)      # round MIL6: GRANITE's soldiers
# the rows of SC's old survivor classes go too (no longer generated, D11), those of the old per-weapon raider classes
# scRaider<Sex><Weapon> (M10: only the six T1-T3 classes are left), and those of the old raiders' NPC weapon copies
# meleeNPCSC*/gunNPCSC* (gone in M10 round 2)
def stale(key):
    return (bool(re.match(r"^scSurvivor(Male|Female)", key))
            or (bool(re.match(r"^scRaider(Male|Female)\w+$", key)) and key not in RAIDERS)
            or bool(re.match(r"^(melee|gun)NPCSC\w+$", key)))
kept = [ln for ln in lines if ln.split(",", 1)[0] not in managed and not stale(ln.split(",", 1)[0])]
while kept and kept[-1] == "": kept.pop()
rows = []
for n in RAIDERS:
    rows.append("%s,entityclasses,Entity,,,,Raider" % n)
for n, _ in SOLDIERS:
    rows.append("%s,entityclasses,Entity,,,,GRANITE Soldier" % n)
io.open(lp, "w", encoding="utf-8", newline="").write(nl.join(kept + rows) + nl)

print("classes: %d raider leaves + %d templates (M10, on 0-XNPCCore's body)" % (len(RAIDERS), len(RAIDER_TEMPLATE)))
print("X1: 0-XNPCCore's children of the six survivor classes given back their parents' look, bag, meds and names: %d (%s)"
      % (len(xnpc_children), ", ".join(xnpc_children) or "none"))
for tier in (1, 2, 3):
    cv, ca, izy_target, pv, pa = bandit_stats[tier]
    def fam_pct(c):
        tot = float(sum(c.values()))
        return " ".join("%s %.1f%%" % (f, 100.0 * sum(v for k, v in c.items() if fam_of[k] == f) / tot) for f in BANDIT_FAMILIES)
    sh = bandit_shares(tier - 1)
    print("R1: T%d raider list %d entries (%s; SC's odds %s), with IZY Classic %d (%s; IZY %.1f%%, SC's %.1f%%; %d of %d IZY guns)"
          % (tier, sum(cv.values()), fam_pct(cv), " ".join("%s %.1f%%" % (f, 100 * sh[f]) for f in BANDIT_FAMILIES), sum(ca.values()), fam_pct(ca),
             100.0 * sum(v for k, v in ca.items() if k.startswith("IZY")) / sum(ca.values()), 100 * izy_target,
             sum(1 for k, v in ca.items() if k.startswith("IZY") and v > 0), sum(1 for k in ca if k.startswith("IZY"))))
print("R1: weapon list snapshot (Tools/%s) %s" % (os.path.basename(BANDIT_SNAPSHOT), bandit_snap))
for tier in (1, 2, 3):
    cv, ca, izy_target, pv, pa = bandit_stats[tier]
    print("GE1: T%d raider lists, largest weapon share off its odds: %.2f points (vanilla), %.2f (with IZY Classic)"
          % (tier, 100 * bandit_item_error(cv, pv), 100 * bandit_item_error(ca, pa)))
for tier in (1, 2, 3):
    parts = []
    for variant, has_izy, has_eftx, has_wota in BANDIT_VARIANTS:
        if (tier, variant) not in bandit_variant_stats: continue
        c, p, packs = bandit_variant_stats[(tier, variant)]
        tot = float(sum(c.values()))
        parts.append("%s %d (%s; weapon off %.2f)" % (variant, sum(c.values()), ", ".join(
            "%s %.1f%% of %.1f%%" % (nm, 100 * sum(v for k, v in c.items() if k in items) / tot, 100 * t)
            for nm, (items, t) in zip([n for n, on in (("IZY", has_izy), ("EFTX", has_eftx), ("WotA", has_wota)) if on], packs)),
            100 * bandit_item_error(c, p)))
    print("E2/W2: T%d raider lists: %s" % (tier, "; ".join(parts)))
print("survivor weapons (XnpcWeapons): %d (%s)" % (len(XNPC_WEAPONS), ", ".join(
    "%s %d" % (f, sum(1 for x in XNPC_WEAPONS if x[1] == f)) for f in ("melee", "bow", "firearm"))))
print("IZY Classic weapons (optional block): %d (%s)%s" % (len(izy_rows), ", ".join("T%d %d" % (k, sum(1 for r in izy_rows if r[2] == k)) for k in sorted(IZY_BANDS)),
      "" if izy_items else " - IGP_Classic not found, not checked against the pack"))
print("Weapons of the Apocalypse melee weapons (optional block, round W1): %d (%s; %s); its share of the melee weight T1/T2/T3 NPCs %s "
      "(K %s; vanilla melee %s)%s" % (
      len(wota_rows), ", ".join("T%d %d" % (k, sum(1 for r in wota_rows if r[2] == k)) for k in sorted(WOTA_RULE)),
      ", ".join("%s %d" % (k, sum(1 for r in wota_rows if r[3] == k)) for k in sorted(WOTA_RARITY)),
      "/".join("%.1f%%" % (100 * x) for x in wota_share), "/".join("%.4f" % k for k in WOTA_K), "/".join("%g" % x for x in van_melee),
      (" - checked against the pack (%d items: %d rows, %d left out)" % (len(wota_items), len(wota_seen), len(WOTA_LEFT_OUT))) if wota_items
      else " - WeaponsOfTheApocalypse not found, not checked against the pack"))
if wota_new: print("  note: Weapons of the Apocalypse items in neither WOTA_WEAPONS nor WOTA_LEFT_OUT (not rolled): %s" % ", ".join(wota_new))
if wota_gone: print("  note: WOTA_LEFT_OUT names items the pack no longer has: %s" % ", ".join(wota_gone))
print("EFTX guns (optional block, round E1): %d (%d with Z8_EFTX_Removed_Guns; by SC tier %s)%s" % (
      len(eftx_rows), sum(1 for r in eftx_rows if r[3] == "Z8"), ", ".join("T%d %d" % (k, sum(1 for r in eftx_rows if r[2] == k))
      for k in sorted(set(EFTX_TIER.values()))), (" - checked against %s (%d items)" % (eftx_edition, len(eftx_items))) if eftx_items
      else " - no EFTX gun edition found, not checked against the pack"))
if eftx_retiered: print("  note: EFTX guns whose trader tier is not the table's (the table decides): %s" % ", ".join(eftx_retiered))
if eftx_new: print("  note: EFTX guns an NPC could carry that EFTX_WEAPONS lacks (not rolled): %s" % ", ".join(eftx_new))
if eftx_items and eftx_missing_mods: print("  note: EFTX_COND names mods not installed here: %s" % ", ".join(eftx_missing_mods))
print("W0: %d groups swapped, %d trimmed, %d framework spawn groups removed" % (len(w0_swap), len(w0_drop), len(w0_spawns)))
print("items.xml: %s" % ("the old raiders' NPC weapon block removed (M10 round 2)" if old_items_block else "no generated block (none since M10 round 2)"))
