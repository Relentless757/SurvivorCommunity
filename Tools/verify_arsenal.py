"""Replays the framework's and this mod's XML patches and checks what Tools/gen_arsenal.py generated.

    set SC_GEN_GAME=<7 Days To Die install> & python -I Tools/verify_arsenal.py

Environment variables (the same switches gen_arsenal.py reads; no machine-specific defaults):
    SC_GEN_GAME     the game install whose vanilla Config and packs are replayed (round R1). Without it, the install
                    this repo sits in when checked out as <game>\\Mods\\SurvivorCommunity; anywhere else it stops.
    SC_GEN_CONFIG   the SurvivorCommunity Config checked, e.g. a staged copy. Without it, this repo's own Config.
    SC_GEN_XNPC     another 0-XNPCCore Config to replay against.
    SC_VERIFY_MODS  the mods mod_loaded() sees (below).
"""
import io, os, csv, re, ast
from lxml import etree as ET
REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
G = os.environ.get("SC_GEN_GAME")
if not G:
    G = os.path.dirname(os.path.dirname(REPO))
    if not os.path.isdir(os.path.join(G, "Data", "Config")):
        raise SystemExit("set SC_GEN_GAME to the game install to replay: this repo is not inside a game's Mods folder")
SC = os.environ.get("SC_GEN_CONFIG") or os.path.join(REPO, "Config")
# SC_GEN_XNPC replays against another 0-XNPCCore Config (the same switch gen_arsenal.py reads)
XNPC = os.environ.get("SC_GEN_XNPC") or G + r"\Mods\0-XNPCCore\Config"
# Round R1: conditionals are evaluated as the game does - mod_loaded() against SC_VERIFY_MODS (comma-separated mod names;
# e.g. "IGP_Classic,Combat_Sandbox_FLTR" for the IZY Classic branch), xpath() against the document as patched so far -
# instead of every branch being applied (the R1 block replaces the old raiders only where 0-XNPCCore has its bandits)
LOADED_MODS = set(x.strip() for x in (os.environ.get("SC_VERIFY_MODS") or "").split(",") if x.strip()) | {"0-SCore", "0-XNPCCore", "SurvivorCommunity"}
# the game version a pack's game_version() conditions are read against: the game SC builds for (round E1)
GAME_VERSION = (3, 5, 0)
def load(p): return ET.parse(p)
def cond_true(doc, cond):
    """SC's conditional forms: terms joined by 'and' / 'or', with 'not' and brackets (round E1: EFTX_COND has one), read
    as the game's NCalc reads them ('not' before 'and' before 'or'); each term mod_loaded('X') [== / != true / false] or
    xpath('...') == / != null."""
    def term(t):
        t = t.strip()
        m = re.match(r"^mod_loaded\('([^']*)'\)$", t)
        if m: return m.group(1) in LOADED_MODS
        m = re.match(r"^mod_loaded\('([^']*)'\)\s*(==|!=)\s*(true|false)$", t, re.I)
        if m: return ((m.group(1) in LOADED_MODS) == (m.group(3).lower() == "true")) == (m.group(2) == "==")
        m = re.match(r"^game_version\(\)\s*(>=|<=|>|<|==|!=)\s*version\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*\)$", t)
        if m:                                 # round E1: EFTX's Z2 ammo options test the game version
            want = tuple(int(x) for x in m.group(2, 3, 4))
            return {">=": GAME_VERSION >= want, "<=": GAME_VERSION <= want, ">": GAME_VERSION > want, "<": GAME_VERSION < want,
                    "==": GAME_VERSION == want, "!=": GAME_VERSION != want}[m.group(1)]
        m = re.match(r"^xpath\('(.*)'\)\s*(==|!=)\s*null$", t)
        if m:
            hit = len(doc.xpath(m.group(1).replace("&quot;", '"'))) > 0
            return hit if m.group(2) == "!=" else not hit
        raise SystemExit("verify: a conditional form this script does not know: %r" % t)
    toks, i, s = [], 0, cond                  # brackets, and / or / not, and whole terms (an xpath() has its own words)
    while i < len(s):
        if s[i].isspace(): i += 1; continue
        if s[i] in "()": toks.append(s[i]); i += 1; continue
        m = re.match(r"(and|or|not)\b", s[i:])
        if m: toks.append(m.group(1)); i += m.end(); continue
        m = re.match(r"game_version\(\)\s*(>=|<=|>|<|==|!=)\s*version\([\d\s,]*\)", s[i:])
        if m: toks.append(("term", m.group(0))); i += m.end(); continue
        m = re.match(r"(mod_loaded|xpath)\(", s[i:])
        if not m: raise SystemExit("verify: a conditional form this script does not know: %r" % s[i:])
        j, q, depth = i + m.end(), False, 1
        while j < len(s) and depth:
            if s[j] == "'": q = not q
            elif not q and s[j] == "(": depth += 1
            elif not q and s[j] == ")": depth -= 1
            j += 1
        m = re.match(r"\s*(==|!=)\s*(true|false|null)\b", s[j:], re.I)
        if m: j += m.end()
        toks.append(("term", s[i:j])); i = j
    pos = [0]
    def peek(): return toks[pos[0]] if pos[0] < len(toks) else None
    def take():
        if pos[0] >= len(toks): raise SystemExit("verify: the condition %r ends too soon" % cond)
        pos[0] += 1; return toks[pos[0] - 1]
    def p_or():
        v = p_and()
        while peek() == "or": take(); r = p_and(); v = v or r
        return v
    def p_and():
        v = p_not()
        while peek() == "and": take(); r = p_not(); v = v and r
        return v
    def p_not():
        if peek() == "not": take(); return not p_not()
        t = take()
        if t == "(":
            v = p_or()
            if take() != ")": raise SystemExit("verify: unbalanced brackets in %r" % cond)
            return v
        if isinstance(t, tuple): return term(t[1])
        raise SystemExit("verify: cannot read the condition %r" % cond)
    v = p_or()
    if pos[0] != len(toks): raise SystemExit("verify: cannot read the condition %r" % cond)
    return v
def apply(doc, patchfile, label, full=False):
    """full (round E1, for EFTX's items.xml): also setattribute and removeattribute, and ops inside a wrapper element
    with no xpath (EFTX's <EFTX> blocks); SC's own replays keep the narrower set they were written against."""
    p = (ET.parse(patchfile, ET.XMLParser(remove_comments=True, huge_tree=True)) if full else ET.parse(patchfile)).getroot(); ok = miss = 0
    def walk(node):
        nonlocal ok, miss
        for op in node:
            if not isinstance(op.tag, str): continue
            if op.tag == "conditional":
                for br in op:
                    if not isinstance(br.tag, str): continue
                    if br.tag == "else" or (br.tag == "if" and cond_true(doc, br.get("cond") or "")):
                        walk(br); break
                continue
            xp = op.get("xpath")
            if not xp:
                if full: walk(op)
                continue
            if full and op.tag in ("setattribute", "removeattribute"):
                try: targets = doc.xpath(xp)
                except Exception: targets = []
                if not targets: miss += 1; continue
                ok += 1
                for t in targets:
                    if op.tag == "setattribute" and not isinstance(t, str): t.set(op.get("name"), op.text or "")
                    elif op.tag == "removeattribute" and getattr(t, "is_attribute", False): del t.getparent().attrib[t.attrname]
                continue
            try: targets = doc.xpath(xp)
            except Exception: targets = []
            if not targets: miss += 1; continue
            ok += 1
            kids = [c for c in op if isinstance(c.tag, str)]
            for t in targets:
                if not hasattr(t, "getparent"): continue
                if op.tag == "set":                   # attribute targets only: that is all SC's ops use
                    if isinstance(t, str) and getattr(t, "is_attribute", False): t.getparent().set(t.attrname, op.text or "")
                    continue
                if op.tag == "remove":
                    if isinstance(t, str):            # an attribute or text match: the game's RemoveByXPath throws
                        print("  !! %s: <remove> matches an attribute/text node: %s" % (label, xp)); continue
                    t.getparent().remove(t)
                elif op.tag == "append":
                    for c in kids: t.append(ET.fromstring(ET.tostring(c)))
                elif op.tag == "insertAfter":
                    i = t.getparent().index(t)
                    for k, c in enumerate(kids): t.getparent().insert(i + 1 + k, ET.fromstring(ET.tostring(c)))
                elif op.tag == "insertBefore":
                    i = t.getparent().index(t)
                    for k, c in enumerate(kids): t.getparent().insert(i + k, ET.fromstring(ET.tostring(c)))
    walk(p)
    print("  %-40s applied %d missed %d" % (label, ok, miss))

print("entity classes")
ec = load(G + r"\Data\Config\entityclasses.xml")
apply(ec, XNPC + r"\entityclasses.xml", "0-XNPCCore")
apply(ec, SC + r"\entityclasses.xml", "SurvivorCommunity")
names = {e.get("name"): e for e in ec.getroot().iter("entity_class")}
print("items")
it = load(G + r"\Data\Config\items.xml")
apply(it, XNPC + r"\items.xml", "0-XNPCCore")
apply(it, SC + r"\items.xml", "SurvivorCommunity")
items = set(e.get("name") for e in it.getroot().iter("item"))

errors = []
_gen_src = io.open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "gen_arsenal.py"), encoding="utf-8").read()
def _gen_const(name):
    """A literal table from gen_arsenal.py, read without running it (running it would regenerate the Config)."""
    m = re.search(r"^%s = (.*?)\n(?=[^\s}\])])" % name, _gen_src, flags=re.S | re.M)   # up to the next top-level line
    return ast.literal_eval(m.group(1).strip()) if m else None
gen_names = _gen_const("NAMES") or {}
raiders = _gen_const("RAIDERS") or []
# XNPCCore migration (decision D11): SurvivorCommunity defines raiders only; its survivors are 0-XNPCCore's own
# npcSdcsSurvivor classes (XNPC_SURVIVORS in gen_arsenal.py), checked further down. M10: the raiders are six classes on
# 0-XNPCCore's player body (RAIDERS), on two templates; the old per-weapon scRaider<Sex><Weapon> classes are gone.
bandit_parent = _gen_const("BANDIT_PARENT") or {}
bandit_template = _gen_const("BANDIT_TEMPLATE") or {}
leaves = [n for n in names if n.startswith("scRaider") and n in raiders]
templates = [n for n in names if n.startswith("scRaider") and n not in raiders]
# round R1: with 0-XNPCCore's bandits the six leaves are their children (gen_arsenal.py bandit_block), else the old ones
bandit_mode = bool(bandit_parent) and all(names.get(b) is not None for b in bandit_parent.values())
print("  raiders: %s" % ("children of 0-XNPCCore's bandits (round R1)" if bandit_mode else "the old templates (no 0-XNPCCore bandits here)"))
legacy = [n for n in names if n.startswith("scSurvivor")]
if legacy: errors.append("D11: %d scSurvivor classes still defined e.g. %s" % (len(legacy), legacy[0]))
if len(raiders) != 6: errors.append("gen_arsenal.py RAIDERS: %d classes, want 6" % len(raiders))
if sorted(leaves) != sorted(raiders): errors.append("raider leaves %s are not gen_arsenal.py's RAIDERS (an old scRaider<Sex><Weapon> class left?)" % sorted(set(leaves) ^ set(raiders))[:5])
want_templates = sorted((bandit_template if bandit_mode else (_gen_const("RAIDER_TEMPLATE") or {})).values())
if sorted(templates) != want_templates: errors.append("raider templates %s, want %s (one per sex)" % (sorted(templates), want_templates))
def chain(n):
    seen = []
    while n:
        if n in seen: errors.append("extends loop at " + n); break
        seen.append(n)
        e = names.get(n)
        if e is None: errors.append("unknown class in chain: " + n); break
        n = e.get("extends")
    return seen
def resolved(n, prop, klass=None):
    for c in chain(n):
        e = names[c]
        base = e if klass is None else (e.xpath("property[@class=$k]", k=klass) or [None])[0]
        if base is None: continue
        p = base.xpath("property[@name=$p]", p=prop)
        if p: return p[0].get("value")
    return None
def chain_groups(n, group):
    """Every effect_group of that name along the extends chain (effect groups inherit, MinEffectController)."""
    out = []
    for c in chain(n):
        out.extend(names[c].xpath("effect_group[@name=$g]", g=group))
    return out
from collections import Counter
cnt = Counter()
# what the leaves' class properties name must exist: AI packages (vanilla, SCore, 0-XNPCCore, SC replayed in load
# order), the archetype (vanilla), the npc_info (vanilla, SCore, 0-XNPCCore)
G_SCORE = G + r"\Mods\0-SCore\Config"
ua = load(G + r"\Data\Config\utilityai.xml")
for label, path in (("0-SCore", G_SCORE + r"\utilityai.xml"), ("0-XNPCCore", XNPC + r"\utilityai.xml"), ("SurvivorCommunity", SC + r"\utilityai.xml")):
    if os.path.exists(path): apply(ua, path, label + " utilityai")
packages = set(e.get("name") for e in ua.getroot().iter("ai_package"))
npcx = load(G + r"\Data\Config\npc.xml")
for label, path in (("0-SCore", G_SCORE + r"\npc.xml"), ("0-XNPCCore", XNPC + r"\npc.xml")):
    if os.path.exists(path): apply(npcx, path, label + " npc")
npc_ids = set(e.get("id") for e in npcx.getroot().iter("npc_info"))
archetypes = set(e.get("name") for e in load(G + r"\Data\Config\archetypes.xml").getroot().iter("archetype"))
# M10 round 3: the map markers (NavObject, registered by the DLL's X11) and the kill XP from the pair (the passive reads
# the cvar the DLL writes: gen_arsenal.py RAIDER_XP_CVAR must be ScLoadout.RaiderXpCvar, read from the source when the
# Tools folder sits in the mod's source tree)
nav_classes = set(e.get("name") for e in load(G + r"\Data\Config\nav_objects.xml").getroot().iter("nav_object_class"))
raider_nav = _gen_const("RAIDER_NAV_OBJECT")
raider_xp = _gen_const("RAIDER_XP_CVAR")
armor_cvar = _gen_const("ARMOR_CVAR")      # round ar1: worn armor protection, set on each body by ScLoadout.SetArmorResist
if not raider_nav: errors.append("gen_arsenal.py has no RAIDER_NAV_OBJECT")
if not raider_xp: errors.append("gen_arsenal.py has no RAIDER_XP_CVAR")
_loadout_cs = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "ScLoadout.cs")
if os.path.exists(_loadout_cs):
    m_ = re.search(r'public const string RaiderXpCvar = "([^"]*)";', io.open(_loadout_cs, encoding="utf-8").read())
    if not m_: errors.append("ScLoadout.cs has no RaiderXpCvar constant")
    elif m_.group(1) != raider_xp: errors.append("ScLoadout.RaiderXpCvar %r is not gen_arsenal.py's RAIDER_XP_CVAR %r" % (m_.group(1), raider_xp))
    else: print("  kill XP cvar %s matches ScLoadout.RaiderXpCvar" % raider_xp)
else: print("  note: no ScLoadout.cs next to Tools - RAIDER_XP_CVAR not compared with the DLL's constant")
if os.path.isfile(_loadout_cs):
    m_ = re.search(r'public const string ArmorResistCvar = "([^"]*)";', io.open(_loadout_cs, encoding="utf-8").read())
    if not m_: errors.append("ScLoadout.cs has no ArmorResistCvar constant")
    elif m_.group(1) != armor_cvar: errors.append("ScLoadout.ArmorResistCvar %r is not gen_arsenal.py's ARMOR_CVAR %r" % (m_.group(1), armor_cvar))
    else: print("  armor cvar %s matches ScLoadout.ArmorResistCvar" % armor_cvar)
def effective_groups(n):
    """Every effect group along the chain (MinEffectController walks the parents' elements): (owner, group element)."""
    return [(c, g_) for c in chain(n) for g_ in names[c].xpath("effect_group")]
def check_bandit_leaf(n):
    """Round R1: a raider leaf on 0-XNPCCore's bandit (gen_arsenal.py bandit_block); its weapon list is checked further down."""
    male = "Female" not in n
    ch = chain(n)
    if len(ch) < 3 or ch[1] != bandit_template.get(male) or ch[2] != bandit_parent.get(male):
        errors.append("%s: chain %s, want %s > %s" % (n, " > ".join(ch), bandit_template.get(male), bandit_parent.get(male))); return
    doc_order = {e.get("name"): i for i, e in enumerate(ec.getroot().iter("entity_class"))}
    if any(doc_order.get(c, -1) > doc_order[n] for c in ch[1:]): errors.append(n + ": a parent comes after it in the document (the game throws)")
    for k, want in (("Faction", "bandits"), ("IsEnemyEntity", "true"), ("Hirable", "false"), ("ScBanditRaider", "true"), ("SdcsLookArchetypes", ""),
                    ("BagItems", "none"), ("HarvestItems", "none"), ("Titles", "Raider"), ("IsQuestGiver", "false"), ("UserSpawnType", "Menu")):
        if resolved(n, k) != want: errors.append("%s: %s is %r, want %r" % (n, k, resolved(n, k), want))
    if "EntityAliveSDXV4" not in (resolved(n, "Class") or ""): errors.append("%s: Class %s, want EntityAliveSDXV4" % (n, resolved(n, "Class")))
    pk = [x.strip() for x in (resolved(n, "AIPackages") or "").split(",") if x.strip()]
    if "SdcsBanditCombat" not in pk: errors.append("%s: AIPackages %s lack SdcsBanditCombat" % (n, pk))
    for x in pk:
        if x not in packages: errors.append("%s: AI package %s is not defined (utilityai replay)" % (n, x))
    tags = set((resolved(n, "Tags") or "").split(","))
    for t in ("npc", "human", "bandit", "no_voice", "male" if male else "female"):
        if t not in tags: errors.append("%s: Tags lack %s" % (n, t))
    if (resolved(n, "IsMale") == "true") != male: errors.append(n + ": IsMale does not match the name")
    look = [c for c, g_ in effective_groups(n) if g_.get("name") == "SDCS Look"]
    if len(look) != 1: errors.append("%s: %d 'SDCS Look' groups along the chain (%s), want exactly 1 (from the bandit)" % (n, len(look), look))
    # round ar1: the armor cvar nets to +1 (inherited survivor group, the bandit's cancel, its own raider group), no fixed number
    pdr = [(pe.get("operation"), pe.get("value")) for c, g_ in effective_groups(n)
           for pe in g_.xpath("passive_effect[@name='PhysicalDamageResist' and (@operation='perc_add' or @operation='perc_subtract') and not(@tags)]")]
    net = sum(1 if op == "perc_add" else -1 for op, v in pdr if v == "@" + str(armor_cvar))
    if net != 1 or any(v != "@" + str(armor_cvar) for op, v in pdr):
        errors.append("%s: PhysicalDamageResist percentages along the chain %s: the armor cvar nets to %+d, want +1 and no fixed number" % (n, pdr, net))
    lm = [pe.get("value") for g_ in chain_groups(n, "SurvivorCommunity raider") for pe in g_.xpath("passive_effect[@name='LandMineImmunity']")]
    if lm != ["0"]: errors.append("%s: LandMineImmunity in the raider group is %s, want one base_set 0" % (n, lm))
    xpe = [(pe.get("operation"), pe.get("value")) for c, g_ in effective_groups(n) for pe in g_.xpath("passive_effect[@name='ExperienceGain']")]
    if xpe != [("perc_add", "@%s" % raider_xp)]: errors.append("%s: ExperienceGain passives %s, want only perc_add @%s" % (n, xpe, raider_xp))
    if resolved(n, "ExperienceGain") != "600": errors.append("%s: ExperienceGain %s, want 600" % (n, resolved(n, "ExperienceGain")))
    if resolved(n, "NavObject") != raider_nav: errors.append("%s: NavObject %r, want %r" % (n, resolved(n, "NavObject"), raider_nav))
    if resolved(n, "Archetype") not in archetypes: errors.append("%s: Archetype %s is not a vanilla archetype (EModelSdcsNpc builds no model)" % (n, resolved(n, "Archetype")))
    if resolved(n, "NPCID") not in npc_ids: errors.append("%s: NPCID %s has no npc_info" % (n, resolved(n, "NPCID")))
    if names[n].xpath("property[@name='Names']/@value") != [gen_names.get(("r", male))]: errors.append(n + ": Names is not SC's raider pool")
    m_ = re.search(r"T([123])$", n)
    tier = int(m_.group(1)) if m_ else 0
    if resolved(n, "SdcsArmorTier") != str(tier): errors.append("%s: SdcsArmorTier %s, want %d" % (n, resolved(n, "SdcsArmorTier"), tier))
    kit = (_gen_const("BANDIT_KIT") or {}).get(tier)
    for mode in ("GameModeSurvival", "GameModeSurvivalSP", "GameModeSurvivalMP"):
        if resolved(n, mode, "ItemsOnEnterGame") != kit: errors.append("%s: ItemsOnEnterGame %s is %s, want the kit %s" % (n, mode, resolved(n, mode, "ItemsOnEnterGame"), kit))
    bag = (_gen_const("BANDIT_LOOT_BAG") or {}).get(tier) or "EntityLootContainerRegular"
    if resolved(n, "LootDropEntityClass") != bag: errors.append("%s: LootDropEntityClass %s, want %s" % (n, resolved(n, "LootDropEntityClass"), bag))
    if resolved(n, "LootDropProb") != "1": errors.append("%s: LootDropProb %s, want 0-XNPCCore's 1" % (n, resolved(n, "LootDropProb")))
    cnt[("hostile-bandit", tier)] += 1
for n in (leaves if bandit_mode else []):
    check_bandit_leaf(n)
for n in (leaves if not bandit_mode else []):
    male = "Female" not in n
    cls = resolved(n, "Class") or ""
    if "EntityAliveSDXV4" not in cls: errors.append("%s: Class %s, want EntityAliveSDXV4 (0-XNPCCore's body)" % (n, cls))
    if (resolved(n, "ModelType") or "").split(",")[0].strip() != "SdcsNpc": errors.append("%s: ModelType %s, want 0-XNPCCore's SdcsNpc" % (n, resolved(n, "ModelType")))
    if resolved(n, "Faction") != "bandits": errors.append("%s: Faction %s, want bandits" % (n, resolved(n, "Faction")))
    if resolved(n, "IsEnemyEntity") != "true": errors.append(n + ": IsEnemyEntity is not true (enemy groups, EnemyCount)")
    if resolved(n, "Hirable") != "false": errors.append(n + ": hostile but Hirable is not false")
    tags = set((names[n].xpath("property[@name='Tags']/@value") or [""])[0].split(","))
    for t in ("npc", "human", "bandit", "no_voice", "male" if male else "female"):
        if t not in tags: errors.append("%s: its own Tags lack %s" % (n, t))
    for pk in [x.strip() for x in (resolved(n, "AIPackages") or "").split(",") if x.strip()]:
        if pk not in packages: errors.append("%s: AI package %s is not defined (utilityai replay)" % (n, pk))
    for prop in ("BagItems", "HarvestItems"):
        if resolved(n, prop) != "none": errors.append("%s: %s is %s, want none (the bag holds their things; no inventory window)" % (n, prop, resolved(n, prop)))
    if chain_groups(n, "SDCS Look"): errors.append(n + ": inherits XNPC's 'SDCS Look' applier")
    if len(chain_groups(n, "SurvivorCommunity worn armor scale")) != 1: errors.append(n + ": not exactly one 'SurvivorCommunity worn armor scale' group")
    lm = [pe.get("value") for g_ in chain_groups(n, "SurvivorCommunity raider") for pe in g_.xpath("passive_effect[@name='LandMineImmunity']")]
    if lm != ["0"]: errors.append("%s: LandMineImmunity in the raider group is %s, want one base_set 0" % (n, lm))
    # kill XP: base 600, and exactly one ExperienceGain passive along the chain, the raider group's perc_add of the cvar
    if resolved(n, "ExperienceGain") != "600": errors.append("%s: ExperienceGain %s, want 600 (the pair's bonus is on top)" % (n, resolved(n, "ExperienceGain")))
    xpe = [(pe.get("operation"), pe.get("value")) for c in chain(n) for g_ in names[c].xpath("effect_group") for pe in g_.xpath("passive_effect[@name='ExperienceGain']")]
    xpr = [(pe.get("operation"), pe.get("value")) for g_ in chain_groups(n, "SurvivorCommunity raider") for pe in g_.xpath("passive_effect[@name='ExperienceGain']")]
    if xpr != [("perc_add", "@%s" % raider_xp)] or len(xpe) != 1:
        errors.append("%s: ExperienceGain passives %s (raider group %s), want only one perc_add @%s" % (n, xpe, xpr, raider_xp))
    # map markers: the old raiders' NavObject, every class a vanilla nav_object_class (an unknown one is skipped silently)
    nav = resolved(n, "NavObject") or ""
    if nav != raider_nav: errors.append("%s: NavObject %r, want %r" % (n, nav, raider_nav))
    for nc in [x.strip() for x in nav.split(",") if x.strip()]:
        if nc not in nav_classes: errors.append("%s: NavObject class %s is not in vanilla nav_objects.xml" % (n, nc))
    if "clear_sleeper" not in nav.split(","): errors.append(n + ": NavObject lacks clear_sleeper (the clear-quest dot)")
    if resolved(n, "Archetype") not in archetypes: errors.append("%s: Archetype %s is not a vanilla archetype (EModelSdcsNpc builds no model)" % (n, resolved(n, "Archetype")))
    if resolved(n, "NPCID") not in npc_ids: errors.append("%s: NPCID %s has no npc_info" % (n, resolved(n, "NPCID")))
    if (resolved(n, "IsMale") == "true") != male: errors.append(n + ": IsMale does not match the name")
    if names[n].xpath("property[@name='Names']/@value") != [gen_names.get(("r", male))]: errors.append(n + ": Names is not SC's raider pool")
    if not re.search(r"T[123]$", n): errors.append(n + ": no T1-T3 tier in the name - the DLL's weapon tier cap reads it")
    loadout = resolved(n, "GameModeSurvival", "ItemsOnEnterGame") or ""
    for x in [t.strip() for t in loadout.split(",") if t.strip()]:
        if x not in items: errors.append("%s: ItemsOnEnterGame item %s does not exist" % (n, x))
    cnt[("hostile", resolved(n, "Archetype"))] += 1
print("  raider classes checked: %d leaves, %d templates (%d AI packages defined; NavObject %s; kill XP 600 + @%s)" % (
    len(leaves), len(templates), len(packages), raider_nav, raider_xp))
# XNPCCore migration M3: 0-XNPCCore's own survivors carry SC's look, armor scale, names and no preset bag or stock
# (gen_arsenal.py XNPC_SURVIVOR_OPS), every one of them, exactly once
xnpc_survivors = _gen_const("XNPC_SURVIVORS") or []
# the survivors' HarvestItems as gen_arsenal.py's XNPC_SURVIVOR_OPS sets it (the starter torch), and that it is a real item
_harvest = re.search(r"property\[@name='HarvestItems'\]/@value\">([^<]+)</set>", _gen_src)
survivor_harvest = _harvest.group(1).strip() if _harvest else None
if survivor_harvest:
    for part in survivor_harvest.split(","):
        item = part.split("=")[0].strip()
        if item not in items: errors.append("gen_arsenal.py's survivor HarvestItems names %s, which is not an item" % item)
if len(xnpc_survivors) != 6: errors.append("gen_arsenal.py XNPC_SURVIVORS: %d classes, want 6" % len(xnpc_survivors))
for n in xnpc_survivors:
    e = names.get(n)
    if e is None: errors.append("XNPC survivor %s does not exist after the replay" % n); continue
    if e.xpath("effect_group[@name='SDCS Look']"): errors.append(n + ": still has XNPC's 'SDCS Look' effect group")
    groups_ = e.xpath("effect_group[@name='SurvivorCommunity worn armor scale']")
    if len(groups_) != 1: errors.append("%s: %d 'SurvivorCommunity worn armor scale' groups, want 1" % (n, len(groups_)))
    v = e.xpath("property[@name='BagItems']/@value")
    if v != ["none"]: errors.append("%s: BagItems is %s, want none (the property must stay)" % (n, v))
    # the user's decision "the starter torch goes back": HarvestItems keeps the one item gen_arsenal.py's survivor ops set (0-XNPCCore
    # 3.4.05 lights a torch in the dark from the harvest window), exactly that and nothing more
    v = e.xpath("property[@name='HarvestItems']/@value")
    if not survivor_harvest: errors.append("gen_arsenal.py: no HarvestItems value in its survivor ops - cannot check %s" % n)
    elif v != [survivor_harvest]: errors.append("%s: HarvestItems is %s, want [%r] (gen_arsenal.py's starter torch; the property must stay)" % (n, v, survivor_harvest))
    want = gen_names.get(("s", "Female" not in n))
    if e.xpath("property[@name='Names']/@value") != [want]: errors.append(n + ": Names is not SC's survivor pool")
    if "EntityAliveSDXV4" not in (resolved(n, "Class") or ""): errors.append("%s: Class %s, want EntityAliveSDXV4" % (n, resolved(n, "Class")))
    if not re.search(r"T[123]$", n): errors.append(n + ": no T1-T3 tier in the name - the DLL's weapon tier cap reads it")
print("  XNPC survivors checked: %d" % len(xnpc_survivors))
# Round MIL6: GRANITE's soldiers (gen_arsenal.py SOLDIERS) - one class per sex on a top-tier survivor, with SC's bag, look and
# names from it, never 0-XNPCCore's look applier back on them (xnpc_child_ops), no loot bag, off the spawn menu, in no spawn group
soldiers = _gen_const("SOLDIERS") or []
if sorted("Female" in n for n, b in soldiers) != [False, True]: errors.append("gen_arsenal.py SOLDIERS: %s, want one man's and one woman's class" % (soldiers,))
for n, base in soldiers:
    e = names.get(n)
    if e is None: errors.append("the soldier class %s does not exist after the replay" % n); continue
    if e.get("extends") != base or base not in xnpc_survivors or not base.endswith("T3"): errors.append("%s: extends %s, want a T3 survivor (%s)" % (n, e.get("extends"), base))
    if chain_groups(n, "SDCS Look"): errors.append(n + ": has XNPC's 'SDCS Look' applier")
    for k, want in (("BagItems", "none"), ("HarvestItems", survivor_harvest), ("Names", gen_names.get(("s", "Female" not in n))), ("LootDropProb", "0"), ("UserSpawnType", "None")):
        if resolved(n, k) != want: errors.append("%s: %s is %r, want %r" % (n, k, resolved(n, k), want))
    if (resolved(n, "IsMale") == "true") != ("Female" not in n): errors.append(n + ": IsMale does not match the name")
    if re.search(r"T\d+$", n): errors.append(n + ": a tier in the name - the DLL's class-by-gamestage swap would take it for a survivor's")
print("  GRANITE's soldier classes checked: %d" % len(soldiers))
# Round ar1: worn armor protection is the cvar ARMOR_CVAR (Config/blocks.xml SurvivorArmorResist / RaiderArmorResist, put
# on each body by the DLL). Along every class's extends chain, the PhysicalDamageResist perc_add / perc_subtract of the cvar
# in SC's effect groups must net to exactly +1 on SC's classes (the six survivors, the raider templates and leaves) and to 0
# on every other class (0-XNPCCore's own children of the six cancel what they inherit), and no SC group may still carry a
# fixed PhysicalDamageResist number.
if not armor_cvar: errors.append("gen_arsenal.py ARMOR_CVAR is missing")
sc_armor_classes = set(xnpc_survivors) | set(leaves) | set(want_templates) | set(n for n, b in soldiers)      # round MIL6
def _armor_chain(n):
    seen = []
    while n and n in names and n not in seen:
        seen.append(n); n = names[n].get("extends")
    return seen
armor_checked = 0
for n in sorted(k for k in names if k):
    net, touched = 0, False
    for c in _armor_chain(n):
        for g_ in names[c].xpath("effect_group[starts-with(@name, 'SurvivorCommunity')]"):
            for pe in g_.xpath("passive_effect[@name='PhysicalDamageResist']"):
                touched = True
                v, op = pe.get("value"), pe.get("operation")
                if v != "@" + str(armor_cvar):
                    errors.append("%s (via %s): SC group '%s' has PhysicalDamageResist %s %s, want the cvar @%s" % (n, c, g_.get("name"), op, v, armor_cvar))
                elif op == "perc_add": net += 1
                elif op == "perc_subtract": net -= 1
                else: errors.append("%s (via %s): SC group '%s' uses %s on the armor cvar" % (n, c, g_.get("name"), op))
    want = 1 if n in sc_armor_classes else 0
    if touched or want: armor_checked += 1
    if net != want: errors.append("%s: the armor cvar nets to %+d along its chain, want %+d (%s)" % (n, net, want, "SC's class" if want else "not SC's"))
print("  worn armor cvar checked on %d classes (SC's: %d)" % (armor_checked, len(sc_armor_classes)))
# duplicate definitions (a rerun of the generator must replace its block, never append a second)
for label, root, tag in (("item", it.getroot(), "item"), ("entity class", ec.getroot(), "entity_class")):
    c = Counter(e.get("name") for e in root.iter(tag))
    d = [k for k, v in c.items() if v > 1 and k and ("NPCSC" in k or k.startswith("scSurvivor") or k.startswith("scRaider"))]
    if d: errors.append("duplicate %s definitions: %s" % (label, d[:5]))
# M10 round 2: the old raiders' NPC weapon copies (meleeNPCSC*/gunNPCSC*) are gone - none defined after the replay, and
# nothing in SC's Config (loot, recipes, classes' ItemsOnEnterGame, W0 swaps...) names one any more
van_root = load(G + r"\Data\Config\items.xml").getroot()
npcsc = [e.get("name") for e in it.getroot().iter("item") if "NPCSC" in (e.get("name") or "")]
if npcsc: errors.append("M10 round 2: %d NPCSC items still defined e.g. %s" % (len(npcsc), npcsc[0]))
for dirpath, _, files in os.walk(SC):
    for f in files:
        if not f.endswith((".xml", ".csv")): continue
        with io.open(os.path.join(dirpath, f), encoding="utf-8") as fh:
            hits = [i + 1 for i, ln in enumerate(fh) if "NPCSC" in ln]
        if hits: errors.append("M10 round 2: %s still names an NPCSC item (line %s)" % (os.path.relpath(os.path.join(dirpath, f), SC), ", ".join(map(str, hits[:5]))))
print("  NPCSC items defined: %d (want 0)" % len(npcsc))

# XNPCCore migration M7: the survivors' weapons (blocks.xml XnpcWeapons). Their classes carry none: the DLL rolls a
# melee weapon and a ranged one per NPC, at or below a tier cap of 0, 1 or 2, a firearm at SurvivorFirearmChance. So
# every entry must be a real vanilla player weapon that 0-XNPCCore can use (its reload and dry-gun failover read
# Action0's Magazine_items), and every cap needs a melee, a bow and a firearm entry - an empty pool would make the
# roll fall back to the other family and drift off the configured firearm share.
print("survivor weapons (blocks.xml XnpcWeapons)")
def vitem(n):
    r = van_root.xpath("//item[@name=$n]", n=n); return r[0] if r else None
def vprop(item, name, klass=None):
    hops = 0
    while item is not None and hops < 6:
        base = item if klass is None else (item.xpath("property[@class=$c]", c=klass) or [None])[0]
        if base is not None:
            p = base.xpath("property[@name=$n]", n=name)
            if p: return p[0].get("value")
        ext = item.xpath("property[@name='Extends']")
        item = vitem(ext[0].get("value")) if ext else None
        hops += 1
    return None
blocks = load(os.path.join(SC, "blocks.xml")).getroot()
cfg = (blocks.xpath("//block[@name='ConfigSurvivorCommunity']") or [None])[0]
if cfg is None: errors.append("blocks.xml: no ConfigSurvivorCommunity block")
xw = cfg.xpath("property[@class='XnpcWeapons']/property") if cfg is not None else []
if not xw: errors.append("blocks.xml: no XnpcWeapons entries")
# The user's tier rule (2026-10-08; every weapon since 2026-10-09), by the tier in the item's name: T1 NPCs (band 0)
# T0/T1 with T1 rarer, T2 NPCs T1/T2 with T2 rarer, T3 NPCs T2/T3/T4 with T4 rarer, as each weapon's own weights (bands=;
# round GE1 - before it a group= split one weight over the weapons of one family and group, still read when present).
# Every row must parse, its tier must be its first band and a group the tier in its name.
RULE = {0: (0, 1), 1: (1, 2), 2: (2, 3, 4)}           # band -> the name tiers it may carry
def name_tier(item):
    m = re.search(r"[A-Za-z]T(minus1|\d)", item)
    return None if not m else (0 if m.group(1) == "minus1" else int(m.group(1)))
def parse_row(label, item, value):
    v = (value or "").split(",")
    b = [x for x in v[3:] if x.strip().startswith("bands=")]
    g = [x.strip()[6:] for x in v[3:] if x.strip().startswith("group=")]
    if len(v) < 4 or v[0] not in ("melee", "bow", "firearm") or not v[1].strip().isdigit() or len(b) != 1 or len(g) > 1:
        errors.append("%s %s: value %r, want family,tier,alias,bands=a/b/c[,group=Tn]" % (label, item, value)); return None
    nt = name_tier(item)
    if nt is None: errors.append("%s %s: no tier in its name" % (label, item)); return None
    if g and g[0] != "T%d" % nt: errors.append("%s %s: group %s is not the tier in its name" % (label, item, g[0]))
    if g: errors.append("%s %s: group= is set - since round GE1 each weapon weighs its own bands (gen_arsenal.py writes none)" % (label, item))
    try: w = [float(x) for x in b[0].strip()[6:].split("/")]
    except ValueError: w = []
    if len(w) != 3 or any(x < 0 for x in w) or not any(x > 0 for x in w):
        errors.append("%s %s: bands %r, want three weights of 0 or more, one above 0" % (label, item, b[0])); return None
    if int(v[1]) != next(i for i, x in enumerate(w) if x > 0):
        errors.append("%s %s: tier %s is not its first band (%s)" % (label, item, v[1], b[0]))
    for band, x in enumerate(w):
        if x > 0 and nt not in RULE[band]: errors.append("%s %s (T%d) weighs %g at band %d, which carries T%s only" % (label, item, nt, x, band, "/".join(map(str, RULE[band]))))
        if x == 0 and nt in RULE[band]: errors.append("%s %s (T%d) weighs 0 at band %d, which should carry it" % (label, item, nt, band))
    return (item, v[0], int(v[1]), v[2].strip(), w, nt)
def rule_report(label, rows):
    """Per band and family: one weight per name tier, the rarer tiers rarer, every family present; prints the shares."""
    for band in (0, 1, 2):
        parts = []
        for fam in ("melee", "bow", "firearm"):
            per = {}
            for r in rows:
                if r[1] == fam and r[4][band] > 0: per.setdefault(r[5], set()).add(r[4][band])
            if not per: errors.append("%s: no %s weapon for band %d - the roll would fall back to any" % (label, fam, band)); continue
            if any(len(v) > 1 for v in per.values()): errors.append("%s band %d %s: one name tier with several weights %s" % (label, band, fam, per))
            w = {k: min(v) for k, v in per.items()}
            lo, hi = RULE[band][0], RULE[band][-1]
            if band < 2 and lo in w and hi in w and not w[hi] < w[lo]: errors.append("%s band %d %s: T%d should be rarer than T%d (%s)" % (label, band, fam, hi, lo, w))
            if band == 2 and 4 in w and not w[4] < min(w.get(2, 9), w.get(3, 9)): errors.append("%s band 2 %s: T4 should be rarer than T2/T3 (%s)" % (label, fam, w))
            # round GE1: each weapon weighs its own band weight, so a tier's share is its weight times its weapons
            n = dict((k, sum(1 for r in rows if r[1] == fam and r[5] == k and r[4][band] > 0)) for k in w)
            tot = sum(w[k] * n[k] for k in w)
            parts.append("%s %s" % (fam, " ".join("T%d %.0f%%/%d" % (k, 100 * w[k] * n[k] / tot, n[k]) for k in sorted(w))))
        print("  %s band %d (T%d NPCs): %s" % (label, band, band + 1, "; ".join(parts)))

cat = []
base_rows = []
swap_tags = set()
base_tags = names.get("npcSdcsBase")
if base_tags is not None:
    swap_tags = set(t[len("sdcsSwap_"):] for t in (resolved("npcSdcsBase", "Tags") or "").split(",") if t.startswith("sdcsSwap_"))
for p in xw:
    item, val = p.get("name"), (p.get("value") or "").split(",")
    r = parse_row("XnpcWeapons", item, p.get("value"))
    if r is None: continue
    fam, tier = r[1], r[2]
    v = vitem(item)
    if v is None: errors.append("XnpcWeapons %s: not a vanilla item" % item); continue
    tags = set((vprop(v, "Tags") or "").split(","))
    if fam == "melee" and "melee" not in tags: errors.append("XnpcWeapons %s: family melee, but the item has no melee tag" % item)
    if fam != "melee":
        if not vprop(v, "Magazine_items", "Action0"): errors.append("XnpcWeapons %s: no Action0 Magazine_items - 0-XNPCCore could not reload it" % item)
        if fam == "bow" and not (tags & {"bow", "crossbow"}): errors.append("XnpcWeapons %s: family bow, but the item is no bow or crossbow" % item)
        if fam == "firearm" and "gun" not in tags: errors.append("XnpcWeapons %s: family firearm, but the item has no gun tag" % item)
    if swap_tags and item not in swap_tags: print("  note: %s has no sdcsSwap_ tag on npcSdcsBase - a voice 'use' refuses it" % item)
    cat.append((item, fam, tier))
    base_rows.append(r)
dups = [k for k, c in Counter(x[0] for x in cat).items() if c > 1]
if dups: errors.append("XnpcWeapons: listed twice: %s" % dups)
fc = None
try:
    bx = blocks.xpath("//property[@name='SurvivorFirearmChance']/@value")
    fc = float(bx[0]) if bx else None
except Exception as ex: errors.append("blocks.xml: " + str(ex))
if fc is None: errors.append("blocks.xml has no SurvivorFirearmChance")
rule_report("vanilla", base_rows)

# IZY Classic's guns (2026-10-08): a top-level conditional at the end of blocks.xml appends rows by the same rule. No
# alias may repeat, and with IZY installed each gun must exist there, carry the ranged tag (0-XNPCCore's weapon class)
# and an Action0 Magazine_items (its reload).
print("IZY Classic weapons (blocks.xml, conditional)")
IGPD = G + r"\Mods\IGP_Classic\Config\IZY26513"
izy = {}
if os.path.isdir(IGPD):
    for sub in sorted(os.listdir(IGPD)):
        pth = os.path.join(IGPD, sub, "items.xml")
        if not os.path.isfile(pth): continue
        for it in ET.parse(pth).getroot().iter("item"):
            izy[it.get("name")] = it
def izy_prop(item, name, klass=None):
    hops = 0
    while item is not None and hops < 6:
        base = item if klass is None else (item.xpath("property[@class=$c]", c=klass) or [None])[0]
        if base is not None:
            pp = base.xpath("property[@name=$n]", n=name)
            if pp: return pp[0].get("value")
        ext = item.xpath("property[@name='Extends']")
        nm = ext[0].get("value") if ext else None
        item = izy.get(nm) if nm in izy else (vitem(nm) if nm else None)
        hops += 1
    return None
btxt = io.open(os.path.join(SC, "blocks.xml"), encoding="utf-8").read()
mb = re.search(r"<!-- BEGIN GENERATED: XnpcWeapons IZY Classic.*?<!-- END GENERATED: XnpcWeapons IZY Classic -->", btxt, re.S)
if not mb: errors.append("blocks.xml: no IZY Classic weapon block")
else:
    if btxt.find("</configs>") < mb.end(): errors.append("blocks.xml: the IZY block is not before </configs>")
    cond = (blocks.xpath("/configs/conditional[if[contains(@cond, \"mod_loaded('IGP_Classic')\")]]") or [None])[0]
    ifs = cond.xpath("if")[0] if cond is not None else None
    if ifs is None or "mod_loaded('Combat_Sandbox_FLTR')" not in ifs.get("cond", ""):
        errors.append("blocks.xml: the IZY block is not a top-level conditional on IGP_Classic and Combat_Sandbox_FLTR")
    else:
        aps = ifs.xpath("append[@xpath=\"/blocks/block[@name='ConfigSurvivorCommunity']/property[@class='XnpcWeapons']\"]")
        if len(aps) != 1: errors.append("blocks.xml: the IZY block needs one append into XnpcWeapons, found %d" % len(aps))
        if [c for c in ifs if isinstance(c.tag, str) and c.tag != "append"]: errors.append("blocks.xml: the IZY block holds more than its append")
        rows = []
        for pp in (aps[0].xpath("property") if aps else []):
            r = parse_row("IZY row", pp.get("name"), pp.get("value"))
            if r is None: continue
            if r[1] == "melee": errors.append("IZY row %s: no IZY melee weapons (the user's call)" % r[0])
            rows.append(r)
        base_alias = {r[3].lower() for r in base_rows}
        seen = Counter(r[3].lower() for r in rows)
        for a_, c in seen.items():
            if c > 1 or a_ in base_alias: errors.append("IZY rows: alias %s is not unique" % a_)
        for r in rows:
            if izy:
                it = izy.get(r[0])
                if it is None: errors.append("IZY %s: not in IGP_Classic" % r[0]); continue
                tg = set(x.strip() for x in (izy_prop(it, "Tags") or "").split(","))
                if "ranged" not in tg: errors.append("IZY %s: no ranged tag - 0-XNPCCore would fight with it as melee" % r[0])
                if not izy_prop(it, "Magazine_items", "Action0"): errors.append("IZY %s: no Action0 Magazine_items" % r[0])
        rule_report("with IZY", base_rows + rows)
        print("  %d IZY rows%s" % (len(rows), "" if izy else " (IGP_Classic not installed: not checked against it)"))
        # the Hunting Rifle's tags come back from items.xml (same condition, under Disable_VRP)
        itx = io.open(os.path.join(SC, "items.xml"), encoding="utf-8").read()
        if "gunRifleT1HuntingRifle']/property[@name='Tags']/@value\" delim=\",\" op=\"add\">T1,weapon,ranged</csv>" not in itx:
            errors.append("items.xml: the IZY Hunting Rifle tag fix is missing")

# Round W1: Weapons of the Apocalypse's melee weapons for the survivors (gen_arsenal.py WOTA_WEAPONS; research
# wota_melee/STUDY.md, the user's D1-D8). A top-level conditional at the end of blocks.xml appends melee rows by WotA's own
# tier (its T3 on WOTA_T3_RULE), common or rare, scaled per band to WOTA_SHARE of the melee weight. Checked here: the block's
# shape; every row melee, in the generator's table, never one of WOTA_LEFT_OUT (job tools and uniques), with a unique alias;
# the weights' structure (one K per band times the tier rule times the rarity); with the pack installed the same item checks
# as the generator; and blocks.xml replayed on vanilla's with and without WotA (and IZY Classic): without WotA the roll list
# is exactly the one without the block, with it WotA's share per band is within a point of WOTA_SHARE and the vanilla
# weapons' odds among themselves are unchanged.
print("Weapons of the Apocalypse melee weapons (blocks.xml, conditional; round W1)")
WOTA_MOD = "WeaponsOfTheApocalypse"
wota_cond = _gen_const("WOTA_COND")
wota_table = _gen_const("WOTA_WEAPONS") or []
wota_left = _gen_const("WOTA_LEFT_OUT") or {}
wota_share_want = _gen_const("WOTA_SHARE")
wota_rarity = _gen_const("WOTA_RARITY") or {}
wota_rare_below = _gen_const("WOTA_RARE_BELOW")
wota_unique_below = _gen_const("WOTA_UNIQUE_BELOW")
wota_holds = _gen_const("WOTA_NPC_HOLDS") or set()
wota_t3 = _gen_const("WOTA_T3_RULE")
_tr = re.search(r"^TIER_RARE, TIER_RARER = ([\d.]+), ([\d.]+)", _gen_src, re.M)
if not (wota_cond and wota_table and wota_left and wota_share_want and wota_rarity and wota_holds and wota_t3 is not None and _tr):
    errors.append("gen_arsenal.py: a WOTA_* table or TIER_RARE / TIER_RARER is missing - cannot check the WotA block")
else:
    _R, _RR = float(_tr.group(1)), float(_tr.group(2))
    tier_bands = {0: (1.0, 0.0, 0.0), 1: (_R, 1.0, 0.0), 2: (0.0, _R, 1.0), 3: (0.0, 0.0, 1.0), 4: (0.0, 0.0, _RR)}   # gen_arsenal.py TIER_BANDS
    wota_by_item = dict((x[0], x) for x in wota_table)
    if len(wota_by_item) != len(wota_table): errors.append("WOTA_WEAPONS: an item twice")
    both = set(wota_by_item) & set(wota_left)
    if both: errors.append("WOTA_WEAPONS and WOTA_LEFT_OUT share %s" % sorted(both))
    mw = re.search(r"<!-- BEGIN GENERATED: XnpcWeapons Weapons of the Apocalypse.*?<!-- END GENERATED: XnpcWeapons Weapons of the Apocalypse -->", btxt, re.S)
    wrows = []
    if not mw: errors.append("blocks.xml: no Weapons of the Apocalypse weapon block")
    else:
        if btxt.find("</configs>") < mw.end(): errors.append("blocks.xml: the WotA block is not before </configs>")
        wconds = [c for c in blocks.xpath("/configs/conditional") if c.xpath("if[@cond=$c]", c=wota_cond)]
        if len(wconds) != 1 or len(wconds[0].xpath("*")) != 1:
            errors.append("blocks.xml: want one top-level conditional with one if on %s, found %d" % (wota_cond, len(wconds)))
        else:
            wif = wconds[0].xpath("if")[0]
            aps = wif.xpath("append[@xpath=\"/blocks/block[@name='ConfigSurvivorCommunity']/property[@class='XnpcWeapons']\"]")
            if len(aps) != 1: errors.append("blocks.xml: the WotA block needs one append into XnpcWeapons, found %d" % len(aps))
            if [c for c in wif if isinstance(c.tag, str) and c.tag != "append"]: errors.append("blocks.xml: the WotA block holds more than its append")
            for pp in (aps[0].xpath("*") if aps else []):
                item, value = pp.get("name"), pp.get("value") or ""
                v = value.split(",")
                b = [x.strip()[6:] for x in v[3:] if x.strip().startswith("bands=")]
                try: w = [float(x) for x in b[0].split("/")] if len(b) == 1 else []
                except ValueError: w = []
                if pp.tag != "property" or len(v) < 4 or v[0] != "melee" or not v[1].strip().isdigit() or len(w) != 3 or any(x < 0 for x in w) \
                        or not any(x > 0 for x in w) or [x for x in v[3:] if not x.strip().startswith("bands=")]:
                    errors.append("WotA row %s: value %r, want melee,tier,alias,bands=a/b/c and nothing else" % (item, value)); continue
                if "e" in b[0].lower(): errors.append("WotA row %s: a weight with an exponent (%s)" % (item, b[0]))
                if int(v[1]) != next(i for i, x in enumerate(w) if x > 0): errors.append("WotA row %s: tier %s is not its first band (%s)" % (item, v[1], b[0]))
                wrows.append((item, v[2].strip(), w))
    _izy_rows = (globals().get("rows") or []) if mb else []    # the IZY section's rows (unset when its block is malformed)
    seen_alias = Counter(r[3].lower() for r in base_rows) + Counter(r[3].lower() for r in _izy_rows)
    item_names = set(r[0].lower() for r in base_rows) | set(r[0].lower() for r in _izy_rows)
    for item, alias, w in wrows:
        seen_alias[alias.lower()] += 1
        if item.lower() in item_names: errors.append("WotA row %s: an item another row already names" % item)
        if alias.lower() in item_names: errors.append("WotA row %s: alias %s is another row's item name (the console matches the item first)" % (item, alias))
        if item in wota_left: errors.append("WotA row %s: on the roll list, but %s (D1/D4: never on an NPC)" % (item, wota_left[item]))
        if item not in wota_by_item: errors.append("WotA row %s: not in gen_arsenal.py's WOTA_WEAPONS" % item)
        elif wota_by_item[item][1] != alias: errors.append("WotA row %s: alias %s, the table's is %s" % (item, alias, wota_by_item[item][1]))
    for a_, c in seen_alias.items():
        if c > 1: errors.append("XnpcWeapons: alias %s is not unique across the vanilla, IZY and WotA rows" % a_)
    if mw and sorted(r[0] for r in wrows) != sorted(wota_by_item): errors.append("blocks.xml: the WotA rows are not gen_arsenal.py's WOTA_WEAPONS (%d rows, %d in the table) - regenerate" % (len(wrows), len(wota_by_item)))
    # the weights' structure: bands = K[band] x the tier rule's bands x the rarity, one K per band for every row
    wota_k = [None, None, None]
    for item, alias, w in wrows:
        if item not in wota_by_item: continue
        _, _, t, rarity, _ = wota_by_item[item]
        rule = tier_bands[{0: 0, 1: 1, 2: 2, 3: wota_t3}[t]]
        for band in range(3):
            unit = rule[band] * wota_rarity.get(rarity, 0)
            if unit == 0:
                if w[band] != 0: errors.append("WotA row %s (WotA T%d) weighs %g at band %d, which its tier rule leaves out" % (item, t, w[band], band))
                continue
            if w[band] <= 0: errors.append("WotA row %s (WotA T%d) weighs 0 at band %d, which its tier rule takes" % (item, t, band)); continue
            k = w[band] / unit
            if wota_k[band] is None: wota_k[band] = k
            elif abs(k / wota_k[band] - 1) > 0.002: errors.append("WotA row %s: weight %g at band %d is not K x rule x rarity (K %.5f, this row %.5f)" % (item, w[band], band, wota_k[band], k))
    # with the pack installed: the generator's item checks (gen_arsenal.py wota_check), from its own files
    WCFG = os.path.join(G, "Mods", WOTA_MOD, "Config")
    witems, wloot, wlevels = {}, {}, {}
    if os.path.isfile(os.path.join(WCFG, "items.xml")):
        for it_ in ET.parse(os.path.join(WCFG, "items.xml")).getroot().iter("item"): witems[it_.get("name")] = it_
        lroot = ET.parse(os.path.join(WCFG, "loot.xml")).getroot()
        def _wl(group, it_):
            n = it_.get("name") or ""
            if n in witems and "Quest" not in group: wloot.setdefault(n, []).append((group, float(it_.get("prob") or 1)))
        for ap in lroot.iter("append"):
            m_ = re.search(r"@name='([^']+)'", ap.get("xpath") or "")
            if m_:
                for it_ in ap.findall("item"): _wl(m_.group(1), it_)
        for lg in lroot.iter("lootgroup"):
            for it_ in lg.findall("item"): _wl(lg.get("name"), it_)
        pth = os.path.join(WCFG, "progression.xml")
        if os.path.isfile(pth):
            for de in ET.parse(pth).getroot().iter("display_entry"):
                if de.get("item") in witems: wlevels[de.get("item")] = int(de.get("unlock_level").split(",")[0])
    wtop = {}
    for n_, pools in wloot.items():
        for grp, p in pools: wtop[grp] = max(wtop.get(grp, 0.0), p)
    def wprop(name, prop, klass=None):
        it_ = witems.get(name)
        if it_ is None: it_ = vitem(name)
        for _ in range(12):
            if it_ is None: return None
            base = it_ if klass is None else (it_.xpath("property[@class=$c]", c=klass) or [None])[0]
            if base is not None:
                pp = base.xpath("property[@name=$n]", n=prop)
                if pp: return pp[0].get("value")
            ext = it_.xpath("property[@name='Extends']")
            nm = ext[0].get("value") if ext else None
            it_ = (witems.get(nm) if nm in witems else vitem(nm)) if nm else None
        return None
    if witems:
        for item, alias, t, rarity, disp in wota_table:
            it_ = witems.get(item)
            if it_ is None: errors.append("WotA %s: not in %s" % (item, WOTA_MOD)); continue
            for act in ("Action0", "Action1"):
                if wprop(item, "Class", act) != "DynamicMelee": errors.append("WotA %s: %s is %s, not DynamicMelee" % (item, act, wprop(item, "Class", act)))
            hold = wprop(item, "HoldType")
            if not hold or int(hold) not in wota_holds: errors.append("WotA %s: hold type %s is not one SC's survivors swing (WOTA_NPC_HOLDS)" % (item, hold))
            if (wprop(item, "AlwaysActive") or "").strip().lower() == "true" or (wprop(item, "ActivateObject") or "").strip() \
                    or "onSelfItemActivate" in ET.tostring(it_, encoding="unicode"):
                errors.append("WotA %s: a light-tool property or trigger" % item)
            tg = [x.strip() for x in (wprop(item, "Tags") or "").split(",")]
            if "melee" not in tg: errors.append("WotA %s: no melee tag" % item)
            pools = wloot.get(item, [])
            tiers = set(int(m_.group(1)) for m_ in (re.match(r"^group(?:Weapons|Tools)T(\d)", g_) for g_, _ in pools) if m_)
            if tiers != {t}: errors.append("WotA %s: WotA T%d in the table, its loot groups say %s" % (item, t, sorted(tiers)))
            if item in wlevels:
                lt = sum(1 for s in ((11, 26, 61) if "tool" in tg else (11, 36, 60)) if wlevels[item] >= s)
                if lt != t: errors.append("WotA %s: WotA T%d in the table, its first crafting level %d says T%d" % (item, t, wlevels[item], lt))
            if pools:
                if max(p for _, p in pools) < wota_unique_below: errors.append("WotA %s: weighs a one-of-a-kind weapon's loot weight (D4)" % item)
                ratio = max(p / wtop[g_] for g_, p in pools)
                if ("common" if ratio >= wota_rare_below else "rare") != rarity: errors.append("WotA %s: %s in the table, %.3f of its loot group's heaviest" % (item, rarity, ratio))
        new = sorted(n_ for n_ in witems if n_ not in wota_by_item and n_ not in wota_left)
        if new: print("  note: %s items in neither WOTA_WEAPONS nor WOTA_LEFT_OUT (not rolled): %s" % (WOTA_MOD, ", ".join(new)))
        for n_ in sorted(wota_left):
            if n_ not in witems: print("  note: WOTA_LEFT_OUT's %s is not in %s any more" % (n_, WOTA_MOD))
    print("  SC_VERIFY_MODS %s %s; the replays below load blocks.xml both ways" % ("loads" if WOTA_MOD in LOADED_MODS else "does not load", WOTA_MOD))
    print("  %d WotA rows, %d left out (%d job tools, %d uniques)%s" % (len(wrows), len(wota_left), sum(1 for v in wota_left.values() if v.startswith("job tool")),
          sum(1 for v in wota_left.values() if v.startswith("unique")), " - %s installed: checked against it (%d items)" % (WOTA_MOD, len(witems)) if witems
          else " (%s not installed: not checked against it)" % WOTA_MOD))
    # blocks.xml replayed on vanilla's as the game loads it, by which mods are loaded: the roll list ScConfig reads
    # (XnpcWeapons' properties, a dictionary: a name twice would keep one), and each band's melee odds (ScLoadout.Pick:
    # each weapon's own band weight over the family's)
    def _loadout_hash(token):                   # ScLoadout.Hash: FNV-1a of the lower-cased token, 23 bits plus one
        h_ = 2166136261
        for ch in token.lower(): h_ = ((h_ ^ ord(ch)) * 16777619) & 0xFFFFFFFF
        return (h_ & 0x7FFFFF) + 1
    def replay_xnpc(mods):
        global LOADED_MODS
        keep = LOADED_MODS
        LOADED_MODS = set(mods) | {"0-SCore", "0-XNPCCore", "SurvivorCommunity"}
        try:
            doc = load(G + r"\Data\Config\blocks.xml")
            apply(doc, os.path.join(SC, "blocks.xml"), "SurvivorCommunity blocks (%s)" % (", ".join(sorted(mods)) or "no optional mods"))
        finally:
            LOADED_MODS = keep
        out = []
        for pp in doc.xpath("/blocks/block[@name='ConfigSurvivorCommunity']/property[@class='XnpcWeapons']/property"):
            v = (pp.get("value") or "").split(",")
            b = [x.strip()[6:] for x in v[3:] if x.strip().startswith("bands=")]
            out.append((pp.get("name"), v[0], [float(x) for x in b[0].split("/")] if b else None))
        return out
    IZY_MODS = ("IGP_Classic", "Combat_Sandbox_FLTR")
    scen = {}
    for label, mods in (("vanilla", ()), ("IZY", IZY_MODS), ("WotA", (WOTA_MOD,)), ("IZY+WotA", IZY_MODS + (WOTA_MOD,))):
        scen[label] = replay_xnpc(mods)
    for label, lst in scen.items():
        names_ = [x[0] for x in lst]
        d_ = [k for k, c in Counter(names_).items() if c > 1]
        if d_: errors.append("replay %s: XnpcWeapons names %s twice (ScConfig would keep one)" % (label, d_[:5]))
        hs = Counter(_loadout_hash(n_) for n_ in names_)
        clash = [n_ for n_ in names_ if hs[_loadout_hash(n_)] > 1]
        if clash: errors.append("replay %s: weapons sharing a loadout hash (the cvar cannot tell them apart): %s" % (label, clash[:6]))
        bad = [n_ for n_ in names_ if n_ in wota_left]
        if bad: errors.append("replay %s: job tools or uniques on the roll list: %s" % (label, bad))
        has_w = [n_ for n_ in names_ if n_ in wota_by_item or n_.startswith("bwp")]
        if ("WotA" in label) != bool(has_w): errors.append("replay %s: %d WotA rows" % (label, len(has_w)))
    if [x[0] for x in scen["vanilla"]] != [r[0] for r in base_rows]: errors.append("replay vanilla: the roll list is not the generated vanilla rows")
    if [x for x in scen["WotA"] if not x[0].startswith("bwp")] != scen["vanilla"]: errors.append("replay WotA: the vanilla rows are not exactly the ones without WotA")
    if [x for x in scen["IZY+WotA"] if not x[0].startswith("bwp")] != scen["IZY"]: errors.append("replay IZY+WotA: the other rows are not exactly the ones without WotA")
    def melee_odds(lst, band):
        tot = sum(x[2][band] for x in lst if x[1] == "melee" and x[2])
        return dict((x[0], x[2][band] / tot) for x in lst if x[1] == "melee" and x[2] and x[2][band] > 0) if tot > 0 else {}
    for without, with_ in (("vanilla", "WotA"), ("IZY", "IZY+WotA")):
        for band in range(3):
            p0, p1 = melee_odds(scen[without], band), melee_odds(scen[with_], band)
            wsh = sum(p for n_, p in p1.items() if n_.startswith("bwp"))
            vsh = 1.0 - wsh
            drift = max(abs(p1[n_] / vsh - p0[n_]) for n_ in p0) if p0 and vsh > 0 else 1.0
            if abs(wsh - wota_share_want) > 0.01: errors.append("replay %s band %d: WotA is %.2f%% of the melee odds, want %g%% within a point" % (with_, band, 100 * wsh, 100 * wota_share_want))
            if drift > 1e-9: errors.append("replay %s band %d: the vanilla melee odds among themselves moved by %.2g" % (with_, band, drift))
            wp = dict((n_, p) for n_, p in p1.items() if n_.startswith("bwp"))
            com = [p for n_, p in wp.items() if wota_by_item.get(n_, (0, 0, 0, ""))[3] == "common"]
            rar = [p for n_, p in wp.items() if wota_by_item.get(n_, (0, 0, 0, ""))[3] == "rare"]
            byt = Counter(wota_by_item[n_][2] for n_ in wp if n_ in wota_by_item)
            w0 = sum(x[2][band] for x in scen[without] if x[1] == "melee" and x[2])
            w1 = sum(x[2][band] for x in scen[with_] if x[1] == "melee" and x[2])
            print("  %-8s band %d (T%d NPCs): WotA %.1f%% of melee (%d items: %d common %.2f-%.2f%% each, %d rare %.2f-%.2f%% each; by WotA tier %s);"
                  " vanilla %.1f%% (%d items; a weight-1 one %.1f%%, %.1f%% without WotA; their odds among themselves unchanged: drift %.1g)" % (
                  with_, band, band + 1, 100 * wsh, len(wp), len(com), 100 * min(com or [0]), 100 * max(com or [0]), len(rar), 100 * min(rar or [0]),
                  100 * max(rar or [0]), " ".join("T%d %d" % kv for kv in sorted(byt.items())), 100 * vsh, len(p0), 100 / w1, 100 / w0, drift))
    print("  K per band (from the rows): %s; left out and never on the roll list in any replay: %s" % (
          "/".join("%.4f" % k if k else "-" for k in wota_k), ", ".join(sorted(wota_left))))


# Round E1: EFTX's guns for the survivors (gen_arsenal.py EFTX_WEAPONS; research eftx_guns/STUDY.md). A top-level
# conditional at the end of blocks.xml appends a row per gun on EFTX_COND (EFTX, Stallionsden's NPC fix and either gun
# edition), Z8_EFTX_Removed_Guns' guns in a conditional nested on that mod. Checked here: the block's shape and conds;
# every row a firearm on its EFTX_TIER band row with warm=no and pack=EFTX and nothing else, in the generator's table (a
# Z8 row in the nested block only), no T<n> in its name, its alias unique across every block; with an EFTX gun edition
# installed, every table gun in vanilla's items.xml replayed with the installed EFTX family's (by the mods installed):
# an NPC body can carry it (ScLoadout.WieldableFamily's rule) and its trader tier is the table's (a note if not), and an
# EFTX gun that could be carried but is not in the table is a note; and blocks.xml replayed with and without EFTX (and
# IZY Classic, WotA): no EFTX row without all of EFTX_COND's mods, exactly the table's rows with them (Z8's only with
# Z8), and every other row exactly as without EFTX.
print("EFTX guns (blocks.xml, conditional; round E1)")
eftx_cond, eftx_z8_cond = _gen_const("EFTX_COND"), _gen_const("EFTX_Z8_COND")
eftx_table = _gen_const("EFTX_WEAPONS") or []
eftx_tier = _gen_const("EFTX_TIER") or {}
eftx_flags = _gen_const("EFTX_ROW_FLAGS")
eftx_editions = _gen_const("EFTX_EDITIONS") or ()
eftx_refused = _gen_const("EFTX_REFUSED_TAGS") or set()
_tr = re.search(r"^TIER_RARE, TIER_RARER = ([\d.]+), ([\d.]+)", _gen_src, re.M)
XW_XPATH = "/blocks/block[@name='ConfigSurvivorCommunity']/property[@class='XnpcWeapons']"
if not (eftx_cond and eftx_z8_cond and eftx_table and eftx_tier and eftx_flags and eftx_editions and eftx_refused and _tr):
    errors.append("gen_arsenal.py: an EFTX_* table or TIER_RARE / TIER_RARER is missing - cannot check the EFTX block")
else:
    _R, _RR = float(_tr.group(1)), float(_tr.group(2))
    tier_bands_e = {0: (1.0, 0.0, 0.0), 1: (_R, 1.0, 0.0), 2: (0.0, _R, 1.0), 3: (0.0, 0.0, 1.0), 4: (0.0, 0.0, _RR)}
    eftx_by_item = dict((x[0], x) for x in eftx_table)
    if len(eftx_by_item) != len(eftx_table): errors.append("EFTX_WEAPONS: an item twice")
    # the Influence and enclave score (ScLoadout.PackTierOf) maps the trader tiers the same way
    if os.path.isfile(_loadout_cs):
        m_ = re.search(r"int\[\] EftxScTier = \{([\d,\s]*)\};", io.open(_loadout_cs, encoding="utf-8").read())
        want_ = [eftx_tier.get(k) for k in range(6)]
        if not m_: errors.append("ScLoadout.cs has no EftxScTier array")
        elif [int(x) for x in m_.group(1).split(",")] != want_:
            errors.append("ScLoadout.EftxScTier {%s} is not gen_arsenal.py's EFTX_TIER %r" % (m_.group(1).strip(), eftx_tier))
        else: print("  EFTX trader tier -> SC tier %s matches ScLoadout.EftxScTier" % want_)
    me = re.search(r"<!-- BEGIN GENERATED: XnpcWeapons EFTX .*?<!-- END GENERATED: XnpcWeapons EFTX -->", btxt, re.S)
    erows = []                                  # (item, alias, weights, nested)
    if not me: errors.append("blocks.xml: no EFTX weapon block")
    else:
        if btxt.find("</configs>") < me.end(): errors.append("blocks.xml: the EFTX block is not before </configs>")
        econds = [c for c in blocks.xpath("/configs/conditional") if c.xpath("if[@cond=$c]", c=eftx_cond)]
        if len(econds) != 1 or len(econds[0].xpath("*")) != 1:
            errors.append("blocks.xml: want one top-level conditional with one if on EFTX_COND, found %d" % len(econds))
        else:
            eif = econds[0].xpath("if")[0]
            aps = eif.xpath("append[@xpath=$x]", x=XW_XPATH)
            nest = eif.xpath("conditional")
            if len(aps) != 1: errors.append("blocks.xml: the EFTX block needs one append into XnpcWeapons, found %d" % len(aps))
            if [c for c in eif if isinstance(c.tag, str) and c.tag not in ("append", "conditional")] or len(eif.xpath("*")) != 2:
                errors.append("blocks.xml: the EFTX block holds more than its append and the Z8 conditional")
            zaps = []
            if len(nest) != 1 or len(nest[0].xpath("*")) != 1 or not nest[0].xpath("if[@cond=$c]", c=eftx_z8_cond):
                errors.append("blocks.xml: the EFTX block needs one nested conditional with one if on EFTX_Z8_COND")
            else:
                zif = nest[0].xpath("if")[0]
                zaps = zif.xpath("append[@xpath=$x]", x=XW_XPATH)
                if len(zaps) != 1 or len(zif.xpath("*")) != 1: errors.append("blocks.xml: the Z8 conditional needs one append into XnpcWeapons and nothing else")
            for nested, ap in [(False, a) for a in aps[:1]] + [(True, a) for a in zaps[:1]]:
                for pp in ap.xpath("*"):
                    item, value = pp.get("name"), pp.get("value") or ""
                    v = [x.strip() for x in value.split(",")]
                    b = [x[6:] for x in v[3:] if x.startswith("bands=")]
                    try: w = [float(x) for x in b[0].split("/")] if len(b) == 1 else []
                    except ValueError: w = []
                    rest = sorted(x for x in v[3:] if not x.startswith("bands="))
                    if pp.tag != "property" or len(v) < 4 or v[0] != "firearm" or not v[1].isdigit() or len(w) != 3 \
                            or rest != sorted(eftx_flags.split(",")):
                        errors.append("EFTX row %s: value %r, want firearm,tier,alias,bands=a/b/c,%s" % (item, value, eftx_flags)); continue
                    if int(v[1]) != next((i for i, x in enumerate(w) if x > 0), -1): errors.append("EFTX row %s: tier %s is not its first band" % (item, v[1]))
                    erows.append((item, v[2], w, nested))
    _wrows = (globals().get("wrows") or []) if globals().get("mw") else []      # the WotA section's rows
    _izy = (globals().get("rows") or []) if mb else []                         # the IZY section's rows
    other_alias = Counter(r[3].lower() for r in base_rows) + Counter(r[3].lower() for r in _izy) + Counter(r[1].lower() for r in _wrows)
    other_items = set(r[0].lower() for r in base_rows) | set(r[0].lower() for r in _izy) | set(r[0].lower() for r in _wrows)
    eftx_alias = Counter(r[1].lower() for r in erows)
    all_items = other_items | set(r[0].lower() for r in erows)
    for item, alias, w, nested in erows:
        if item.lower() in other_items: errors.append("EFTX row %s: an item another block's row already names" % item)
        if alias.lower() in all_items: errors.append("EFTX row %s: alias %s is a row's item name (the console matches the item first)" % (item, alias))
        if other_alias[alias.lower()] or eftx_alias[alias.lower()] > 1: errors.append("EFTX row %s: alias %s is not unique across the blocks" % (item, alias))
        if re.search(r"[A-Za-z]T(minus1|\d)", item): errors.append("EFTX row %s: a T<n> in its name (NameTier would read it as its tier)" % item)
        x = eftx_by_item.get(item)
        if x is None: errors.append("EFTX row %s: not in gen_arsenal.py's EFTX_WEAPONS" % item); continue
        if x[2] != alias: errors.append("EFTX row %s: alias %s, the table's is %s" % (item, alias, x[2]))
        if (x[4] == "Z8") != nested: errors.append("EFTX row %s: %s in the table, %s the Z8 conditional" % (item, x[4], "inside" if nested else "outside"))
        if x[3] not in eftx_tier: errors.append("EFTX row %s: trader tier %r is not in EFTX_TIER" % (item, x[3])); continue
        want = list(tier_bands_e[eftx_tier[x[3]]])
        if any(abs(a - c) > 1e-9 for a, c in zip(w, want)): errors.append("EFTX row %s: bands %s, its trader tier %d wants %s" % (item, w, x[3], want))
    if me and sorted(r[0] for r in erows) != sorted(eftx_by_item): errors.append("blocks.xml: the EFTX rows are not gen_arsenal.py's EFTX_WEAPONS (%d rows, %d in the table) - regenerate" % (len(erows), len(eftx_by_item)))
    # with an EFTX gun edition installed: vanilla's items.xml with the installed EFTX family's replayed in the game's
    # folder order, each conditional by the mods installed, and every table gun checked as ScLoadout.WieldableFamily
    # would
    MODS_DIR = os.path.join(G, "Mods")
    e_fold = [d for d in (sorted(os.listdir(MODS_DIR)) if os.path.isdir(MODS_DIR) else [])
              if re.match(r"^(EFTX_|Z\d|ZZZ_Stallionsdens_EFTX|Stallionsdens_)", d) and os.path.isfile(os.path.join(MODS_DIR, d, "ModInfo.xml"))]
    # Array.Sort's order, near enough
    e_fold.sort(key=lambda s: [(0 if c == "_" else 1 if c.isdigit() else 2, c.lower()) for c in s])
    e_names = {}
    for d in e_fold:
        nm = ET.parse(os.path.join(MODS_DIR, d, "ModInfo.xml")).getroot().xpath("//Name/@value")
        if nm: e_names[d] = nm[0]
    e_edition = next((d for d in e_fold if e_names.get(d) in eftx_editions), None)
    if e_edition:
        keep_mods = LOADED_MODS
        LOADED_MODS = set(e_names.values()) | {"0-SCore", "0-XNPCCore", "SurvivorCommunity"}
        try:
            eit = load(G + r"\Data\Config\items.xml")
            for d in e_fold:
                pth = os.path.join(MODS_DIR, d, "Config", "items.xml")
                if os.path.isfile(pth): apply(eit, pth, "EFTX family: " + d, full=True)
        finally:
            LOADED_MODS = keep_mods
        eitems = dict((e.get("name"), e) for e in eit.getroot().iter("item"))
        def eprop(name, prop, klass=None):
            it_ = eitems.get(name)
            for _ in range(12):
                if it_ is None: return None
                base = it_ if klass is None else (it_.xpath("property[@class=$c]", c=klass) or [None])[0]
                if base is not None:
                    pp = base.xpath("property[@name=$n]", n=prop)
                    if pp: return pp[0].get("value")
                ext = it_.xpath("property[@name='Extends']")
                it_ = eitems.get(ext[0].get("value")) if ext else None
            return None
        def eunfit(name):
            if name not in eitems: return "not defined"
            cls_ = eprop(name, "Class", "Action0") or ""
            if "Ranged" not in cls_ or "Launcher" in cls_: return "Action0 is %r" % cls_
            if (eprop(name, "Infinite_ammo", "Action0") or "").strip().lower() == "true": return "infinite ammo"
            if not (eprop(name, "Magazine_items", "Action0") or "").strip(): return "no Magazine_items"
            tg = set(t.strip() for t in (eprop(name, "Tags") or "").split(","))
            if "ranged" not in tg: return "no ranged tag"
            if tg & eftx_refused: return "launcher tags %s" % sorted(tg & eftx_refused)
            h = (eprop(name, "HoldType") or "").strip()
            if not h.isdigit() or int(h) >= 100 or int(h) == 67: return "hold type %s" % h
            if (eprop(name, "CreativeMode") or "").strip() in ("Dev", "Test", "None"): return "CreativeMode %s" % eprop(name, "CreativeMode")
            return None
        e_retier = []
        for item, fam, alias, bt, pack, note in eftx_table:
            why = eunfit(item)
            if why: errors.append("EFTX %s: %s with the installed EFTX - an NPC body cannot carry it" % (item, why)); continue
            if (eprop(item, "TraderStageTemplate") or "") != "baseTier%d" % bt: e_retier.append("%s (table %d, EFTX %s)" % (item, bt, eprop(item, "TraderStageTemplate")))
        van_names = set(e.get("name") for e in van_root.iter("item"))
        e_new = sorted(n_ for n_ in eitems if n_ not in van_names and n_ not in eftx_by_item and eprop(n_, "Meshfile") and not eunfit(n_))
        firsts = Counter((eprop(x[0], "Magazine_items", "Action0") or "").split(",")[0][:7] == "ammoEft" for x in eftx_table)
        print("  installed: %s; replayed %d EFTX family folders: %d table guns checked, first ammo EFTX's for %d, vanilla's for %d"
              % (e_names[e_edition], len(e_fold), len(eftx_table), firsts[True], firsts[False]))
        if e_retier: print("  note: trader tier not the table's: %s" % ", ".join(e_retier))
        if e_new: print("  note: EFTX guns an NPC could carry that EFTX_WEAPONS lacks (not rolled): %s" % ", ".join(e_new))
        # the user's ammo rule (ScLoadout.MarkNoAmmo, in the DLL): which rows Z5_EFTX_No_Vanilla_Ammo would leave out
        # with the ammo options installed here - the firearms none of whose Magazine_items is EFTX ammo (IZY's are not
        # touched)
        def _no_eft(n_): return not any(m_.strip().startswith("ammoEft") for m_ in (eprop(n_, "Magazine_items", "Action0") or "").split(","))
        z5_van = [r[0] for r in base_rows if r[1] == "firearm" and _no_eft(r[0])]
        z5_eftx = [x[0] for x in eftx_table if _no_eft(x[0])]
        print("  ammo rule: with Z5_EFTX_No_Vanilla_Ammo and the ammo options installed here, %d of %d vanilla firearm rows weigh 0 (%s);"
              " EFTX rows without an EFTX round: %d" % (len(z5_van), sum(1 for r in base_rows if r[1] == "firearm"), ", ".join(z5_van), len(z5_eftx)))
        if z5_eftx: errors.append("EFTX rows whose ammo has no EFTX round with the installed options (Z5 would leave them out): %s" % z5_eftx)
        miss_mods = [n_ for n_ in re.findall(r"mod_loaded\('([^']+)'\)", eftx_cond + eftx_z8_cond) if n_ not in e_names.values() and n_ not in eftx_editions]
        if miss_mods: print("  note: EFTX_COND names mods not installed here: %s" % ", ".join(miss_mods))
    else:
        print("  no EFTX gun edition installed under %s: not checked against EFTX" % MODS_DIR)
    # blocks.xml replayed as the game loads it, by which mods are loaded: the roll list ScConfig reads
    def _e_hash(token):                         # ScLoadout.Hash: FNV-1a of the lower-cased token, 23 bits plus one
        h_ = 2166136261
        for ch in token.lower(): h_ = ((h_ ^ ord(ch)) * 16777619) & 0xFFFFFFFF
        return (h_ & 0x7FFFFF) + 1
    def replay_rows(mods):
        global LOADED_MODS
        keep = LOADED_MODS
        LOADED_MODS = set(mods) | {"0-SCore", "0-XNPCCore", "SurvivorCommunity"}
        try:
            doc = load(G + r"\Data\Config\blocks.xml")
            apply(doc, os.path.join(SC, "blocks.xml"), "SurvivorCommunity blocks (%s)" % (", ".join(sorted(mods)) or "no optional mods"))
        finally:
            LOADED_MODS = keep
        out = []
        for pp in doc.xpath(XW_XPATH + "/property"):
            v = [x.strip() for x in (pp.get("value") or "").split(",")]
            b = [x[6:] for x in v[3:] if x.startswith("bands=")]
            out.append((pp.get("name"), v[0], [float(x) for x in b[0].split("/")] if b else None, "pack=EFTX" in v))
        return out
    E_BASE = ("EFTX_Pack_Core", "Stallionsdens_NpcCoreKfFixes")
    E_STD, E_SLOW = eftx_editions[0], eftx_editions[1]
    E_Z8 = re.search(r"mod_loaded\('([^']+)'\)", eftx_z8_cond).group(1)
    IZY_M, WOTA_M = ("IGP_Classic", "Combat_Sandbox_FLTR"), ("WeaponsOfTheApocalypse",)
    z0 = sorted(x[0] for x in eftx_table if x[4] == "Z0")
    scen = [   # label, mods, the scenario without EFTX it must equal outside EFTX's rows, EFTX rows wanted
        ("none", (), None, []),
        ("EFTX Standard", E_BASE + (E_STD,), "none", z0),
        ("EFTX Slow_Progress", E_BASE + (E_SLOW,), "none", z0),
        ("EFTX Standard+Z8", E_BASE + (E_STD, E_Z8), "none", sorted(eftx_by_item)),
        ("EFTX without the NPC fix", ("EFTX_Pack_Core", E_STD, E_Z8), "none", []),
        ("EFTX without an edition", E_BASE + (E_Z8,), "none", []),
        ("IZY", IZY_M, None, []),
        ("IZY+EFTX+Z8", IZY_M + E_BASE + (E_STD, E_Z8), "IZY", sorted(eftx_by_item)),
        ("IZY+WotA", IZY_M + WOTA_M, None, []),
        ("IZY+WotA+EFTX+Z8", IZY_M + WOTA_M + E_BASE + (E_STD, E_Z8), "IZY+WotA", sorted(eftx_by_item)),
    ]
    _given = tuple(sorted(LOADED_MODS - {"0-SCore", "0-XNPCCore", "SurvivorCommunity"}))
    if _given:                                  # SC_VERIFY_MODS as given: the gate's own reading of it
        _on = set(E_BASE) <= LOADED_MODS and (E_STD in LOADED_MODS or E_SLOW in LOADED_MODS)
        scen.append(("SC_VERIFY_MODS", _given, None, (sorted(eftx_by_item) if E_Z8 in LOADED_MODS else z0) if _on else []))
    print("  SC_VERIFY_MODS %s: the replays below load blocks.xml with and without EFTX" % (", ".join(_given) or "(none)"))
    got = {}
    for label, mods, base_label, want in scen:
        lst = replay_rows(mods)
        got[label] = lst
        names_ = [x[0] for x in lst]
        d_ = [k for k, c in Counter(names_).items() if c > 1]
        if d_: errors.append("replay %s: XnpcWeapons names %s twice (ScConfig would keep one)" % (label, d_[:5]))
        hs = Counter(_e_hash(n_) for n_ in names_)
        clash = [n_ for n_ in names_ if hs[_e_hash(n_)] > 1]
        if clash: errors.append("replay %s: weapons sharing a loadout hash (the cvar cannot tell them apart): %s" % (label, clash[:6]))
        e_ = sorted(x[0] for x in lst if x[3])
        if e_ != want: errors.append("replay %s: %d EFTX rows, want %d" % (label, len(e_), len(want)))
        if base_label and [x for x in lst if not x[3]] != got[base_label]:
            errors.append("replay %s: the other rows are not exactly the ones of %s" % (label, base_label))
        if want:
            parts = []
            for band in range(3):
                fw = [(x[0], x[2][band]) for x in lst if x[1] == "firearm" and x[2]]
                tot = sum(w_ for _, w_ in fw) or 1.0
                ew = sum(w_ for n_, w_ in fw if n_ in eftx_by_item)
                iw = sum(w_ for n_, w_ in fw if n_.startswith("IZY"))
                parts.append("T%d NPCs %.0f%% EFTX (%d guns)%s, vanilla %.0f%%" % (band + 1, 100 * ew / tot, sum(1 for n_, w_ in fw if n_ in eftx_by_item and w_ > 0),
                             ", IZY %.0f%%" % (100 * iw / tot) if iw else "", 100 * (tot - ew - iw) / tot))
            print("  %-26s firearm weight: %s" % (label, "; ".join(parts)))
    byt = Counter(eftx_tier.get(x[3]) for x in eftx_table)
    print("  %d EFTX rows (%d nested on %s); by SC tier %s; aliases renamed with eft: %s" % (len(erows), sum(1 for r in erows if r[3]), E_Z8,
          ", ".join("T%d %d" % kv for kv in sorted(byt.items())), ", ".join(sorted(r[1] for r in erows if r[1].lower().startswith("eft"))) or "none"))


# Round R1: the bandit raiders' weapon lists (0-XNPCCore rolls one entry, uniformly; duplicates are the weights). Each must be
# the generated list in Tools/raider_weapon_lists.txt (a saved raider keeps its entry's index: lists only grow at the end,
# which gen_arsenal.py enforces against that file), hold only items that exist and that 0-XNPCCore's spawn-ammo table knows
# (IZY's guns excepted: the DLL grants theirs), carry the kit melee, and come within a point of SC's family shares.
# Round E2 + W2: one list per mix of IZY Classic, EFTX and WotA (gen_arsenal.py BANDIT_VARIANTS), set by one conditional
# after the classes whose branches each name all three gates. Checked here: that conditional's shape; for each of the
# 128 mixes of the gates' seven mods exactly the one branch the mix wants is true (none without a pack), the mix read
# here on its own from the gates' mods, not from the conds; every variant's lists in the XML are its snapshot lines; for
# every variant, whatever SC_VERIFY_MODS loads, each list's items are rows of that variant at that tier (never a Z8 gun
# or a WotA job tool or unique), with the kit, every weapon at least once, the family shares, each pack's share and each
# weapon's share within tolerance (EFTX's and WotA's weapons exempt from 0-XNPCCore's ammo table and melee set, as IZY's
# are); and the replay as SC_VERIFY_MODS loads it gives each class its variant's list.
if bandit_mode:
    snap_path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "raider_weapon_lists.txt")
    snap = {}
    if os.path.isfile(snap_path):
        for ln in io.open(snap_path, encoding="utf-8").read().splitlines():
            parts = ln.split("\t")
            if len(parts) == 3 and not ln.startswith("#"): snap[(parts[0], parts[1])] = parts[2].split(",")
    else: errors.append("no Tools/raider_weapon_lists.txt (gen_arsenal.py writes it)")
    npc_ammo = _gen_const("NPCCORE_WEAPON_AMMO") or {}
    npc_melee = set(_gen_const("NPCCORE_MELEE") or [])
    ranged_share = _gen_const("BANDIT_RANGED_SHARE") or ()
    fire_share = _gen_const("BANDIT_FIREARM_SHARE") or ()
    kits = _gen_const("BANDIT_KIT") or {}
    size = _gen_const("BANDIT_LIST_SIZE") or 200
    tol = _gen_const("BANDIT_ITEM_TOLERANCE")
    variants = _gen_const("BANDIT_VARIANTS") or ()
    # the three gates, read here from the mods (E1's EFTX gate, W1's WotA gate, IZY Classic's), not from the conds
    G_IZY = ("IGP_Classic", "Combat_Sandbox_FLTR")
    G_EFTX, G_EDITIONS = ("EFTX_Pack_Core", "Stallionsdens_NpcCoreKfFixes"), ("Z0_EFTX_Pack_Standard", "Z0_EFTX_Pack_Slow_Progress")
    G_WOTA = "WeaponsOfTheApocalypse"
    GATE_MODS = G_IZY + G_EFTX + G_EDITIONS + (G_WOTA,)
    def mix_of(mods):
        return (set(G_IZY) <= mods, set(G_EFTX) <= mods and bool(set(G_EDITIONS) & mods), G_WOTA in mods)
    var_of = dict(((v[1], v[2], v[3]), v[0]) for v in variants)
    if len(variants) != 8 or len(var_of) != 8: errors.append("gen_arsenal.py BANDIT_VARIANTS: want the 8 mixes of IZY, EFTX and WotA, got %d" % len(variants))
    # each pack's rows as the XML gives them: (item, family, band weights)
    van_r = [(r[0], r[1], r[4]) for r in base_rows]
    izy_r = [(r[0], r[1], r[4]) for r in ((globals().get("rows") or []) if mb else [])]
    eftx_r = [(r[0], "firearm", r[2]) for r in (globals().get("erows") or []) if not r[3]]
    wota_r = [(r[0], "melee", r[2]) for r in (globals().get("wrows") or [])]
    z8_items = set(x[0] for x in (globals().get("eftx_table") or []) if x[4] == "Z8")
    wota_out = dict(globals().get("wota_left") or {})
    if not (izy_r and eftx_r and wota_r and z8_items and wota_out): errors.append("raider lists: a pack's rows are missing (IZY %d, EFTX %d, WotA %d, Z8 %d, WotA left out %d)" % (len(izy_r), len(eftx_r), len(wota_r), len(z8_items), len(wota_out)))
    pack_items = {"IZY": set(r[0] for r in izy_r), "EFTX": set(r[0] for r in eftx_r), "WotA": set(r[0] for r in wota_r)}
    _eitems, _witems = globals().get("eitems") or {}, globals().get("witems") or {}
    # the conditional as written (SC's own entityclasses.xml, not replayed)
    sc_ec = ET.parse(os.path.join(SC, "entityclasses.xml")).getroot()
    outer = [c for c in sc_ec.xpath("/*/conditional") if c.xpath("if/remove[contains(@xpath, 'scRaider')]")]
    branch_var, xml_lists = {}, {}
    if len(outer) != 1: errors.append("entityclasses.xml: want one conditional with the raider classes, found %d" % len(outer))
    else:
        oif = outer[0].xpath("if")[0]
        for n in raiders:
            pv = oif.xpath("append/entity_class[@name=$n]/property[@name='SdcsWeapons']/@value", n=n)
            if len(pv) != 1: errors.append("entityclasses.xml: %s has %d SdcsWeapons in the raider block" % (n, len(pv)))
            else: xml_lists[(n, "vanilla")] = pv[0].split(",")
        inner = oif.xpath("conditional")
        if len(inner) != 1: errors.append("entityclasses.xml: want one conditional of raider lists after the classes, found %d" % len(inner))
        else:
            kids = [c for c in inner[0] if isinstance(c.tag, str)]
            if [c.tag for c in kids] != ["if"] * (len(variants) - 1):
                errors.append("entityclasses.xml: the raider list conditional holds %s, want %d <if> and no <else>" % ([c.tag for c in kids], len(variants) - 1))
            brs = [c for c in kids if c.tag == "if"]
            keep = LOADED_MODS
            try:
                hits = Counter()
                for k in range(1 << len(GATE_MODS)):
                    mods = set(m for i, m in enumerate(GATE_MODS) if k >> i & 1)
                    LOADED_MODS = mods | {"0-SCore", "0-XNPCCore", "SurvivorCommunity"}
                    want = var_of.get(mix_of(mods))
                    true_ = [i for i, br in enumerate(brs) if cond_true(sc_ec, br.get("cond") or "")]
                    if len(true_) > 1: errors.append("raider lists: with %s %d branches are true (want at most one)" % (sorted(mods) or "no pack", len(true_)))
                    for i in true_:
                        if branch_var.setdefault(i, want) != want: errors.append("raider lists: branch %d is true for the %s and the %s mixes" % (i + 1, branch_var[i], want))
                    if want == "vanilla" and true_: errors.append("raider lists: with %s (no pack) branch %d is true" % (sorted(mods) or "no mods", true_[0] + 1))
                    if want != "vanilla" and not true_: errors.append("raider lists: with %s no branch is true (want %s)" % (sorted(mods), want))
                    hits[want] += 1
            finally:
                LOADED_MODS = keep
            if sorted(branch_var.values()) != sorted(v[0] for v in variants if v[0] != "vanilla"):
                errors.append("raider lists: the branches serve %s, want each of %s once" % (sorted(branch_var.values()), [v[0] for v in variants if v[0] != "vanilla"]))
            for i, br in enumerate(brs):
                v_ = branch_var.get(i)
                sets = br.xpath("set")
                if len(sets) != len(raiders) or len([c for c in br if isinstance(c.tag, str)]) != len(raiders):
                    errors.append("raider lists: branch %d (%s) holds %d sets, want one per raider class" % (i + 1, v_, len(sets)))
                for st in sets:
                    m_ = re.match(r"^/entity_classes/entity_class\[@name='([^']+)'\]/property\[@name='SdcsWeapons'\]/@value$", st.get("xpath") or "")
                    if not m_ or m_.group(1) not in raiders: errors.append("raider lists: branch %d sets %s" % (i + 1, st.get("xpath"))); continue
                    if v_: xml_lists[(m_.group(1), v_)] = (st.text or "").split(",")
            print("  raider list conditional: %d branches; over the %d mixes of %s exactly the wanted one is true (%s)" % (
                  len(brs), 1 << len(GATE_MODS), ", ".join(GATE_MODS), ", ".join("%s %d" % (v[0], hits[v[0]]) for v in variants)))
    # every variant: the XML's lists are the snapshot's, and each list keeps SC's odds for that variant
    for v_, has_izy, has_eftx, has_wota in variants:
        vrows = van_r + (izy_r if has_izy else []) + (eftx_r if has_eftx else []) + (wota_r if has_wota else [])
        packs = [nm for nm, on in (("IZY", has_izy), ("EFTX", has_eftx), ("WotA", has_wota)) if on]
        famr = dict((r[0], r[1]) for r in vrows)
        for tier in (1, 2, 3):
            b = tier - 1
            first = None
            for n in raiders:
                if int(n[-1]) != tier: continue
                lst, want = xml_lists.get((n, v_)), snap.get((n, v_))
                if want is None: errors.append("%s: no %s list in raider_weapon_lists.txt" % (n, v_)); continue
                if lst is None: errors.append("%s: no %s list in entityclasses.xml" % (n, v_)); continue
                if lst != want: errors.append("%s: its %s list in entityclasses.xml is not its line in raider_weapon_lists.txt - regenerate" % (n, v_))
                if first is None: first = lst
                elif lst != first: errors.append("T%d %s: the two sexes' lists differ (they share one)" % (tier, v_))
                # round GE1: the two lists grow on their own since GE1 and share R1's first BANDIT_LIST_SIZE entries
                if v_ == "izy" and snap.get((n, "vanilla")) and lst[:size] != snap[(n, "vanilla")][:size]:
                    errors.append("%s: the IZY list does not start with the vanilla list's first %d entries (an IZY Classic install or removal would move every saved raider's weapon)" % (n, size))
            if first is None: continue
            lst = first
            if kits.get(tier) not in lst: errors.append("T%d %s: its kit melee %s is not in its list" % (tier, v_, kits.get(tier)))
            cnt = Counter(lst)
            fams = Counter()
            for x in cnt:
                f = famr.get(x)
                if x in z8_items: errors.append("T%d %s: %s is a Z8_EFTX_Removed_Guns gun (raiders never carry those)" % (tier, v_, x))
                if x in wota_out: errors.append("T%d %s: %s is %s (never on an NPC)" % (tier, v_, x, wota_out[x]))
                if f is None: errors.append("T%d %s: list item %s is no row of this variant" % (tier, v_, x)); continue
                fams[f] += cnt[x]
                if x in pack_items["IZY"]:
                    if izy and x not in izy: errors.append("T%d %s: %s is not in IGP_Classic" % (tier, v_, x))
                elif x in pack_items["EFTX"]:
                    if _eitems and x not in _eitems: errors.append("T%d %s: %s is not in the installed EFTX" % (tier, v_, x))
                elif x in pack_items["WotA"]:
                    if _witems and x not in _witems: errors.append("T%d %s: %s is not in %s" % (tier, v_, x, G_WOTA))
                else:
                    if x not in items: errors.append("T%d %s: list item %s does not exist" % (tier, v_, x))
                    if f == "melee" and x not in npc_melee: errors.append("T%d %s: melee item %s is not in 0-XNPCCore's melee set" % (tier, v_, x))
                    if f != "melee" and x not in npc_ammo: errors.append("T%d %s: %s is not in 0-XNPCCore's ammo table - it would spawn with no ammo" % (tier, v_, x))
            if not ranged_share: continue
            target = {"melee": 1 - ranged_share[b], "bow": ranged_share[b] * (1 - fire_share[b]), "firearm": ranged_share[b] * fire_share[b]}
            got = {f: fams[f] / float(max(1, len(lst))) for f in ("melee", "bow", "firearm")}
            off = max(abs(got[f] - target[f]) for f in target)
            if off > 0.0105: errors.append("T%d %s: family shares %s are more than a point off SC's odds %s" % (tier, v_, got, target))
            # round GE1: each weapon's share within BANDIT_ITEM_TOLERANCE of its odds (its family's share times its own
            # band weight over the family's at that band - ScLoadout's per-item weights); round E2 + W2: each pack's
            # share too
            wsum = Counter()
            for r in vrows: wsum[r[1]] += r[2][b]
            prob = dict((r[0], target[r[1]] * r[2][b] / wsum[r[1]]) for r in vrows if r[2][b] > 0)
            for x in cnt:
                if x in famr and x not in prob: errors.append("T%d %s: %s weighs nothing at T%d but is on the list" % (tier, v_, x, tier))
            missing = sorted(x for x in prob if x not in cnt)
            if missing: errors.append("T%d %s: %d weapons SC could roll at T%d are not on the list, e.g. %s" % (tier, v_, len(missing), tier, missing[:3]))
            worst = max(abs(cnt.get(x, 0) / float(len(lst)) - p_) for x, p_ in prob.items())
            if tol and worst > tol + 0.0005: errors.append("T%d %s: a weapon's share is %.2f points off its odds (want within %.1f)" % (tier, v_, 100 * worst, 100 * tol))
            pk = []
            for nm in packs:
                pt = sum(p_ for x, p_ in prob.items() if x in pack_items[nm])
                pg = sum(c_ for x, c_ in cnt.items() if x in pack_items[nm]) / float(len(lst))
                if abs(pg - pt) > 0.0105: errors.append("T%d %s: %s takes %.1f%% of the list, its odds %.1f%%" % (tier, v_, nm, 100 * pg, 100 * pt))
                pk.append("%s %.1f%% (odds %.1f%%; %d of %d)" % (nm, 100 * pg, 100 * pt, len([x for x in cnt if x in pack_items[nm]]),
                                                                   len([x for x in prob if x in pack_items[nm]])))
            print("  T%d %-12s %4d entries: %s (SC's odds %s); weapon off %.2f%s" % (tier, v_, len(lst), " ".join("%s %.1f%%" % (f, 100 * got[f]) for f in ("melee", "bow", "firearm")),
                  "/".join("%.1f%%" % (100 * target[f]) for f in ("melee", "bow", "firearm")), 100 * worst, ("; " + ", ".join(pk)) if pk else ""))
    # the replay as SC_VERIFY_MODS loads it: each class has its variant's list
    _mods = LOADED_MODS - {"0-SCore", "0-XNPCCore", "SurvivorCommunity"}
    variant = var_of.get(mix_of(LOADED_MODS), "vanilla")
    print("raider weapon lists as SC_VERIFY_MODS loads them (%s): the %s lists" % (", ".join(sorted(_mods)) or "no mods", variant))
    for n in leaves:
        lst = [x.strip() for x in (resolved(n, "SdcsWeapons") or "").split(",") if x.strip()]
        want = snap.get((n, variant))
        if want is None: errors.append("%s: no %s list in raider_weapon_lists.txt" % (n, variant))
        elif lst[:len(want)] != want: errors.append("%s: its SdcsWeapons does not start with its generated %s list (raider_weapon_lists.txt)" % (n, variant))
        elif lst != want: errors.append("%s: its SdcsWeapons is longer than its generated %s list - regenerate" % (n, variant))
        else: print("  %-18s %4d entries: the %s list" % (n, len(lst), variant))

xsc = (cfg.xpath("property[@name='XnpcSurvivorClasses']/@value") if cfg is not None else []) or [""]
if [x.strip() for x in xsc[0].split(",") if x.strip()] != list(xnpc_survivors):
    errors.append("blocks.xml XnpcSurvivorClasses %s is not gen_arsenal.py's XNPC_SURVIVORS" % xsc[0])
xso = (cfg.xpath("property[@name='XnpcSoldierClasses']/@value") if cfg is not None else []) or [""]        # round MIL6
if [x.strip() for x in xso[0].split(",") if x.strip()] != [n for n, b in soldiers]:
    errors.append("blocks.xml XnpcSoldierClasses %s is not gen_arsenal.py's SOLDIERS" % xso[0])
xrc = (cfg.xpath("property[@name='XnpcRaiderClasses']/@value") if cfg is not None else []) or [""]
if [x.strip() for x in xrc[0].split(",") if x.strip()] != list(raiders):
    errors.append("blocks.xml XnpcRaiderClasses %s is not gen_arsenal.py's RAIDERS" % xrc[0])
rs = (cfg.xpath("property[@name='RaiderRangedShare']/@value") if cfg is not None else []) or [""]
try:
    shares = [float(x) for x in rs[0].split(",")]
    if len(shares) != 3 or any(x < 0 or x > 1 for x in shares): errors.append("blocks.xml RaiderRangedShare %s: want three shares in 0..1" % rs[0])
    else: print("  raiders: ranged-lead share T1/T2/T3 %s (every raider carries both)" % "/".join("%g" % x for x in shares))
except ValueError: errors.append("blocks.xml RaiderRangedShare %s unreadable" % rs[0])

print("entity groups")
eg = load(G + r"\Data\Config\entitygroups.xml")
apply(eg, XNPC + r"\entitygroups.xml", "0-XNPCCore")
apply(eg, SC + r"\entitygroups.xml", "SurvivorCommunity")
for n, base in soldiers:                    # round MIL6: GRANITE's soldiers are in no spawn group
    in_groups = eg.getroot().xpath("//entitygroup[e[@n=$n]]/@name", n=n)
    if in_groups: errors.append("%s: in the spawn group(s) %s - only the DLL makes soldiers" % (n, ", ".join(in_groups[:5])))
def is_ours(n):
    return bool(n) and (n in raiders or n in xnpc_survivors)
for grp in eg.getroot().iter("entitygroup"):
    for e in grp.findall("e"):
        n = e.get("n")
        if n and (n.startswith(("scSurvivor", "scRaider")) or n in xnpc_survivors) and n not in names:
            errors.append("group %s: unknown class %s" % (grp.get("name"), n))
groups = {g.get("name"): g for g in eg.getroot().iter("entitygroup")}
placed = set()
for tag in ("Survivor", "Raider"):
    # round GE1: Wild Day and Town Day call groups of their own (the GS01 band's classes; the DLL raises their picks)
    for gband in ("GS01", "GS50", "GS100", "GS01Wild", "GS01Town"):
        band = gband[:4] if gband.startswith("GS01") else gband
        gn = "sc%sGroup%s" % (tag, gband)
        grp = groups.get(gn)
        if grp is None: errors.append("missing group " + gn); continue
        es = grp.findall("e")
        if es and es[0].get("n") == "none": errors.append(gn + ": 'none' is entry 0, IsEnemyGroup reads that one")
        nones = [e for e in es if e.get("n") == "none"]
        if len(nones) != 1: errors.append("%s: %d 'none' entries, want exactly 1" % (gn, len(nones)))
        # D10 / M10: SC's tuned rates spawn its own classes only - 0-XNPCCore's survivors, or SC's raiders - both sexes,
        # the band's tier, none last
        own = xnpc_survivors if tag == "Survivor" else raiders
        members = [e.get("n") for e in es if e.get("n") != "none"]
        if es and es[-1].get("n") != "none": errors.append(gn + ": 'none' is not the last entry")
        stray = [n for n in members if n not in own]
        if stray: errors.append("%s: holds %s - want only %s" % (gn, stray, "0-XNPCCore's survivor classes" if tag == "Survivor" else "SC's raider classes"))
        want_t = {"GS01": "T1", "GS50": "T2", "GS100": "T3"}[band]
        if any(not n.endswith(want_t) for n in members): errors.append("%s: a class of another tier than %s" % (gn, want_t))
        if not any("Female" in n for n in members) or not any("Female" not in n for n in members): errors.append(gn + ": not both sexes")
        # EntityGroups.IsEnemyGroup reads entry 0's IsEnemyEntity: a raider group must read hostile, a survivor group not
        if es and es[0].get("n") in names:
            hostile0 = resolved(es[0].get("n"), "IsEnemyEntity") == "true"
            if hostile0 != (tag == "Raider"): errors.append("%s: entry 0 %s makes IsEnemyGroup %s" % (gn, es[0].get("n"), hostile0))
        hit = sum(float(e.get("p")) for e in es if e.get("n") != "none")
        tot = hit + sum(float(e.get("p")) for e in nones)
        print("  %-22s %3d entries  %4.1f%% per roll" % (gn, len(es) - len(nones), 100.0 * hit / tot))
        placed.update(e.get("n") for e in es if e.get("n") != "none")
# M10: no weapon mix in the raider groups any more (the old per-weapon classes and gen_arsenal's FIREARM_SHARE / MIX are
# gone): the DLL rolls each raider's pair at RaiderRangedShare / RaiderFirearmChance, simulated by sc loadout sim hostile.
missing_leaf = [n for n in leaves + list(xnpc_survivors) if n not in placed]
if missing_leaf: errors.append("%d classes are in none of our groups e.g. %s" % (len(missing_leaf), missing_leaf[:3]))

print("biome spawning")
sp = load(G + r"\Data\Config\spawning.xml")
apply(sp, XNPC + r"\spawning.xml", "0-XNPCCore")
apply(sp, SC + r"\spawning.xml", "SurvivorCommunity")
covered = set()
for biome in sp.getroot().iter("biome"):
    bn = biome.get("name")
    ids = [s.get("id") for s in biome.findall("spawn")]
    for s in biome.findall("spawn"):
        gn = s.get("entitygroup")
        if gn not in groups: errors.append("%s: spawn %s calls unknown group %s" % (bn, s.get("id"), gn))
        elif gn.startswith(("scSurvivorGroup", "scRaiderGroup")): covered.add(bn)
    if not all(ids): errors.append(bn + ": a spawn has no id (the game hashes it and would collide)")
    dup = [i for i, c in Counter(ids).items() if c > 1]
    if dup: errors.append("%s: duplicate spawn ids %s - the game throws on this" % (bn, dup[:3]))
bare = [b.get("name") for b in sp.getroot().iter("biome") if b.get("name") not in covered]
if bare: errors.append("no spawns of ours in biomes: %s" % bare)
print("  our spawn entries in %d biomes, %d total" % (
    len(covered), len(sp.getroot().xpath("//spawn[starts-with(@entitygroup,'scSurvivorGroup') or starts-with(@entitygroup,'scRaiderGroup')]"))))
biome_groups = set(s.get("entitygroup") for s in sp.getroot().iter("spawn"))
# biome rate: ours only through our own groups (one rate knob; installing packs must not dilute us, and D10: XNPC's
# own survivor spawn entries stay removed). The framework's SLEEPER groups do carry ours since W0, by design - they
# feed POI volumes, not the biome rate.
for gn in sorted(biome_groups):
    if gn.startswith(("scSurvivorGroup", "scRaiderGroup")) or gn not in groups: continue
    stray = [e.get("n") for e in groups[gn].findall("e") if is_ours(e.get("n"))]
    if stray: errors.append("biome group %s carries %d of ours e.g. %s" % (gn, len(stray), stray[0]))

# W0: no NEW pack NPCs (framework NPC classes that are not ours) from any spawner while this mod is installed
# Any group can be called by something - a biome <spawn>, a gamestage spawner (sleeper volumes, hordes), a sleeper
# block's SpawnGroup, an <entityspawner>, an SCore spawn block - so after W0 NO group may hold a pack NPC. Since the
# XNPCCore migration 0-XNPCCore's six survivor classes are ours; its other EntityAliveSDXV4 classes still count as pack.
print("W0: pack NPCs in entity groups")
def is_pack(n):
    if not n or n == "none" or is_ours(n) or "Template" in n or n not in names: return False
    c = resolved(n, "Class") or ""
    return "EntityAliveSDX" in c or "EntityNPCBandit" in c
# The generator's W0 leaves some of 0-XNPCCore's own groups as they are (gen_arsenal.py is_sdcs_bandit_group and, since the nc4
# review, is_sdcs_sentry_group): its bandit groups and bandit sentry groups (X2), and its friendly survivor sentry groups (3.4.07:
# children of the six survivors SC owns, SdcsSentry true). The same rules here, from the replayed classes; those groups are
# exempt from the pack rule only (every other group check still runs on them), any other group with a pack NPC still fails.
def is_v4(n):
    return bool(n) and n != "none" and n in names and (resolved(n, "Class") or "").startswith("EntityAliveSDXV4")
def is_sdcs_bandit(n):
    return is_v4(n) and "bandit" in [t.strip() for t in (resolved(n, "Tags") or "").split(",")]
def is_sdcs_bandit_group(gname, ns):
    if gname.startswith("npcSdcsBandit"): return True
    return bool(ns) and all(is_sdcs_bandit(n) and "Sentry" in n for n in ns)
def is_sdcs_survivor_child(n):
    return is_v4(n) and not is_sdcs_bandit(n) and any(c in xnpc_survivors for c in chain(n)[1:])
def is_sdcs_sentry_group(ns):
    real = [n for n in ns if n and n != "none"]
    return bool(real) and all(is_sdcs_survivor_child(n) and (resolved(n, "SdcsSentry") or "").strip().lower() == "true" for n in real)
pack_classes = sorted(n for n in names if is_pack(n))
holding, swapped, mixed, left = [], [], [], []
for gn, grp in groups.items():
    es = [e for e in grp if isinstance(e.tag, str) and e.tag in ("e", "entity")]
    if not es and not (grp.text or "").strip(): errors.append("group %s is empty - the game throws at load" % gn)
    ns = [e.get("n") or e.get("name") for e in es]
    for n in ns:
        if n != "none" and n not in names: errors.append("group %s: unknown class %s - the game throws at load" % (gn, n))
    if gn.startswith(("npc", "sc")) and ns and ns[0] == "none":
        errors.append("%s: 'none' is entry 0, IsEnemyGroup reads that one" % gn)
    packs = [n for n in ns if is_pack(n)]
    if packs and (is_sdcs_bandit_group(gn, ns) or is_sdcs_sentry_group(ns)): left.append(gn)      # the generator leaves these as they are
    elif packs: holding.append(gn); errors.append("group %s still holds %d pack NPC(s) e.g. %s" % (gn, len(packs), packs[0]))
    sides = set("survivor" if n in xnpc_survivors else "raider" for n in ns if is_ours(n))
    if gn.startswith("npc") and sides:
        swapped.append(gn)
        if len(sides) > 1: mixed.append(gn)
if mixed: errors.append("framework groups mixing survivors and raiders: %s" % mixed[:5])
w0_raiders = Counter()
for gn, grp in groups.items():
    if not gn.startswith("npc"): continue
    for e in grp:
        if not isinstance(e.tag, str): continue
        n = e.get("n") or e.get("name")
        if n and n.startswith("scRaider"):
            if n not in raiders: errors.append("W0: group %s swaps in %s, not one of the six raider classes" % (gn, n))
            w0_raiders[n] += 1
print("  W0 raider swaps by class: %s" % ", ".join("%s %d" % kv for kv in sorted(w0_raiders.items())))
print("  %d pack NPC classes; %d framework groups now carry ours; %d groups still hold pack NPCs; %d of 0-XNPCCore's own"
      " bandit and sentry groups left as they are (the generator's W0 exemptions)" % (len(pack_classes), len(swapped), len(holding), len(left)))
# localization
with io.open(SC + r"\Localization.csv", encoding="utf-8") as f:
    rows = list(csv.reader(f))
keys = [r[0] for r in rows if r]
dups = [k for k, c in Counter(keys).items() if c > 1]
if dups: errors.append("duplicate localization keys: %s" % dups[:5])
missing_loc = [n for n in leaves if n not in keys]
if missing_loc: errors.append("no localization for %d leaves e.g. %s" % (len(missing_loc), missing_loc[:3]))
stale_loc = [k for k in keys if re.match(r"^scSurvivor(Male|Female)", k)]
if stale_loc: errors.append("D11: %d localization rows of removed scSurvivor classes e.g. %s" % (len(stale_loc), stale_loc[0]))
stale_raider = [k for k in keys if re.match(r"^scRaider(Male|Female)\w+$", k) and k not in raiders]
if stale_raider: errors.append("M10: %d localization rows of the old per-weapon raider classes e.g. %s" % (len(stale_raider), stale_raider[0]))
stale_item = [k for k in keys if re.match(r"^(melee|gun)NPCSC\w+$", k)]
if stale_item: errors.append("M10 round 2: %d localization rows of the removed NPCSC items e.g. %s" % (len(stale_item), stale_item[0]))
print()
print("raider leaves:", len(leaves), " survivor classes (0-XNPCCore):", len(xnpc_survivors), " weapons (both sides):", len(cat))
print("ERRORS: %d" % len(errors))
for e in errors[:30]: print("  " + e)
