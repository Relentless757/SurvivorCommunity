using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using HarmonyLib;

namespace SurvivorCommunity
{
    /// <summary>
    /// An NPC's two weapons, one ranged and one melee: vanilla item names, for one of the community's 0-XNPCCore survivors
    /// or one of SC's raiders on the same body. A raider also has a lead weapon (Lead).
    /// </summary>
    public class Loadout
    {
        /// <summary>Lead values (raiders only): not decided yet, the ranged weapon first, the melee weapon first.</summary>
        public const int LeadNone = 0, LeadRanged = 1, LeadMelee = 2;

        /// <summary>The ranged weapon's item; NoRanged for an NPC that carries only its melee weapon; null = not decided yet.</summary>
        public string Ranged;
        public string Melee;
        /// <summary>
        /// Ranged's value for an NPC that carries only a melee weapon (SurvivorMeleeOnlyChance / RaiderMeleeOnlyChance, or
        /// the console's melee-only): decided, so nothing re-rolls a ranged one. Kept in the record ("none,club") and in the
        /// ranged cvar (ScLoadout.NoRangedCvar). An older build reads it as unknown and rolls one.
        /// </summary>
        public const string NoRanged = "none";

        /// <summary>A real ranged weapon (not undecided, not NoRanged).</summary>
        public bool HasRanged { get { return Ranged != null && !IsNoRanged(Ranged); } }

        public static bool IsNoRanged(string token) { return string.Equals(token, NoRanged, StringComparison.OrdinalIgnoreCase); }
        /// <summary>
        /// Raiders only (M10-D1): which of its two weapons it relies on - LeadRanged (the gun or bow first, as a survivor
        /// fights) or LeadMelee (charges in with the melee weapon and takes the gun only for a target out of reach), rolled
        /// against RaiderRangedShare or fixed by the console. Saved with the entity (ScLoadout.LeadCvar); never part of a
        /// registry record (Encode).
        /// </summary>
        public int Lead;

        public Loadout() { }
        public Loadout(string ranged, string melee) { Ranged = ranged; Melee = melee; }

        public Loadout Clone() { return new Loadout(Ranged, Melee) { Lead = Lead }; }

        public string Of(bool ranged) { return ranged ? Ranged : Melee; }

        public void Set(bool ranged, string token) { if (ranged) Ranged = token; else Melee = token; }

        /// <summary>"ranged,melee" (either may be empty) - the registry form (loadout= in member, prospect and contact records).</summary>
        public string Encode() { return (Ranged ?? "") + "," + (Melee ?? ""); }

        public static Loadout Decode(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            string[] parts = s.Split(',');
            var l = new Loadout(parts[0].Trim(), parts.Length > 1 ? parts[1].Trim() : "");
            if (l.Ranged.Length == 0) l.Ranged = null;
            if (l.Melee.Length == 0) l.Melee = null;
            return l.Ranged == null && l.Melee == null ? null : l;
        }

        public override string ToString() { return (Ranged ?? "-") + " + " + (Melee ?? "-") + (Lead == LeadRanged ? " (ranged-lead)" : Lead == LeadMelee ? " (melee-lead)" : ""); }

        /// <summary>"ranged-lead", "melee-lead" or "-".</summary>
        public static string LeadName(int lead) { return lead == LeadRanged ? "ranged-lead" : lead == LeadMelee ? "melee-lead" : "-"; }
    }

    /// <summary>
    /// Two weapons, one ranged and one melee, for every NPC SC drives on 0-XNPCCore's player body: the community's
    /// survivors and SC's raiders (ScXnpc's managed classes). Both are made legal to hold by rewriting the entity's own
    /// itemsOnEnterGame list in a PostInit PREFIX - before SCore's EntityAlive.PostInit postfix copies it into the
    /// inventory slots, before SetupStartingItems and before PostInit re-equips the saved weapon. SCore's FindWeapon
    /// accepts anything on that list, so XNPC's weapon logic can swap between the two and a reload brings back whichever
    /// was held.
    ///
    /// They use XNPC's weapon system: real vanilla player weapons with finite ammo, the melee swap up close and the
    /// dry-gun failover. Their classes carry no weapon of ours, so both kinds are rolled from one catalogue, XnpcWeapons
    /// (Config/blocks.xml, written by Tools/gen_arsenal.py): a melee weapon, and a bow or crossbow - a firearm at
    /// SurvivorFirearmChance (RaiderFirearmChance for a raider; a T3 class carries a firearm at all at
    /// SurvivorFirearmChanceT3 / RaiderFirearmChanceT3, 85%, round t3, RollRanged) - each at or below the tier cap, which is the lower of the
    /// class's band (T1..T3) and the gamestage tier, so the primitive weapons are there from day 1 and better ones come
    /// with the gamestage. The list becomes [melee, ranged], weapons only: SCore's PostInit postfix refills every
    /// non-quality item on the list to a full stack on every load, so ammo on it would be endless.
    ///
    /// Survivors (migration M7, decision D4): their ammo is a finite stack of the gun's basic rounds put into the bag once,
    /// when a new survivor is first created (AfterPostInit); the stockpile tops it up only in the base or at an outpost
    /// (ScAmmo, decision D3).
    ///
    /// Raiders (M10, DESIGN_M10_RAIDERS.md 2.5/2.6, the user's M10-D1): the same catalogue and the same full pair - every
    /// raider carries both, its ranged weapon a firearm at RaiderFirearmChance - plus a lead: RaiderRangedShare per class
    /// tier (the old bands' mix, 30/40/50%) leads with the ranged weapon, the rest with the melee weapon (ScArms keeps a
    /// melee-lead raider on its melee weapon until the target stays out of reach). Their ammo is a finite starting stack of
    /// RaiderSpawnAmmo / RaiderSpawnArrows in the bag that is never resupplied (M10-D2).
    ///
    /// With Locked &amp; Loaded (M11), on both sides a gun that takes magazines starts with its class tier's loaded
    /// magazines (ScMags.Arm) instead of the loose stack; bows, crossbows and guns without magazines keep the stack.
    ///
    /// The pair resolves, in order: Pending (a console spawn, a radio contact, a respawn of a known survivor), the member
    /// or prospect record (loadout=; survivors only), the pair this entity already carries (two cvars, saved with it), a
    /// roll seeded by (entityId, WorldTimeBorn). The result goes into the cvars at once, so a later gamestage never changes
    /// a saved NPC's weapons. Wild NPCs that are never saved re-roll as new NPCs.
    /// </summary>
    public static class ScLoadout
    {
        /// <summary>The pair this entity carries, as item-name hashes (exact in a float; 0 = none). Saved with the entity.</summary>
        public const string RangedCvar = "sc_loadout_r";
        /// <summary>RangedCvar's value for a melee-only NPC (Loadout.NoRanged): never a hash, which is always above 0.</summary>
        public const float NoRangedCvar = -1f;
        public const string MeleeCvar = "sc_loadout_m";
        /// <summary>A raider's lead (Loadout.LeadRanged 1 / LeadMelee 2; never 0, which a save drops). Saved with the entity.</summary>
        public const string LeadCvar = "sc_raiderLead";
        /// <summary>Set once a body has been given its starting ammo (value 1: a cvar of 0 is not saved).</summary>
        public const string AmmoSeededCvar = "sc_ammoSeeded";
        /// <summary>
        /// A raider's kill XP bonus from its pair (design 2.9): read by the raider templates' passive
        /// "ExperienceGain perc_add @sc_raiderXp" (Config/entityclasses.xml, Tools/gen_arsenal.py RAIDER_XP_CVAR), which
        /// vanilla evaluates on the killed entity when it pays a kill (EntityPlayer.AddKillXP). Saved with the entity, and
        /// written again from the pair on every PostInit.
        /// </summary>
        public const string RaiderXpCvar = "sc_raiderXp";

        /// <summary>
        /// Round ar1: the cvar the worn armor groups read ("PhysicalDamageResist perc_add @sc_armorresist" in
        /// Config/entityclasses.xml, Tools/gen_arsenal.py ARMOR_CVAR): ScConfig.SurvivorArmorResist on a survivor's body,
        /// RaiderArmorResist on a raider's. Written on every PostInit (SetArmorResist) and removed when the value is 0: an
        /// unset cvar reads 0 (a player's protection). Vanilla adds it back at 0 the first time the effect is evaluated
        /// (PassiveEffect.ModifyValue), which costs nothing: a zero cvar is never saved (EntityBuffs.Write).
        /// </summary>
        public const string ArmorResistCvar = "sc_armorresist";

        /// <summary>Consumed by the next managed body that runs PostInit (set right before EntityFactory.CreateEntity).</summary>
        public static Loadout Pending;

        /// <summary>
        /// Round FX10 (review N1-N3): who the next managed body is made for, set with Pending right before
        /// EntityFactory.CreateEntity (ScSpawn.Create; ScRunners' snapshot) and taken by its PostInit (BeforePostInit,
        /// TakeRecord):
        /// PendingWho - the quality seed of the person or stand-in it is made for (QualityWho's, before Dress or the stand-in
        /// cvar tags the body); PendingMember - the member whose own body it is, made under a new entity id (until the re-key:
        /// ScRunners.Rekey, ScEncJoin's, ScMissing.Restore's). The setter always clears both again.
        /// </summary>
        public static int? PendingWho;
        public static Member PendingMember;
        /// <summary>Round FX10: the body whose PostInit took PendingWho or PendingMember, and what it took - kept until the next
        /// managed body's PostInit (an equip between PostInit and the Dress or the re-key reads them too).</summary>
        private static EntityAlive initBody;
        private static int? initWho;
        private static Member initMember;

        private class Weapon
        {
            public string Token;           // the vanilla item name
            public string Family;          // melee, bow, firearm
            public bool Ranged;
            public int Tier;
            public float Hash;
            public string Alias = "";      // the generator's short weapon token, for the console
            public float[] Bands;          // weight at band 0/1/2 (bands=, with IZY Classic); null = 1 from Tier up
            public string Pool = "";       // group=: the weapons of this family and pool split Bands
            public int[] PoolSize;         // per band, how many of them weigh anything there (BuildXnpc)
            public bool NoWarm;            // warm=no (round E1b): ScWeaponWarm leaves its model to its first use
            public string Pack = "";       // pack= (round E1): the weapon pack of its row, e.g. EFTX; "" = none
            public bool NoAmmo;            // round E1: its ammo cannot be had (MarkNoAmmo) - on the list, never rolled
            public string Item { get { return Token; } }
            /// <summary>How strong it counts as (the raider XP bonus, sc loadout sim): the band it is likeliest at, the
            /// higher one on a tie; its tier without bands.</summary>
            public int Level
            {
                get
                {
                    if (Bands == null) return Tier;
                    int best = Tier;
                    for (int b = 0; b < Bands.Length; b++) if (Bands[b] > 0f && Bands[b] >= Bands[best]) best = b;
                    return best;
                }
            }
            /// <summary>Its weight in a roll at this effective band - its share of its pool's when it has one; band -1
            /// = any band (the fallback), every weapon 1. A weapon whose ammo cannot be had (NoAmmo) weighs 0 at every
            /// band.</summary>
            public float Weight(int band)
            {
                if (NoAmmo) return 0f;
                if (band < 0) return 1f;
                if (Bands != null)
                {
                    int b = Math.Min(band, Bands.Length - 1);
                    return PoolSize != null && PoolSize[b] > 1 ? Bands[b] / PoolSize[b] : Bands[b];
                }
                return Tier <= band ? 1f : 0f;
            }
            /// <summary>The share it counts towards: melee, bow or firearm.</summary>
            public string Group { get { return Family; } }
        }

        // sorted by item name so a seeded roll is stable
        private static List<Weapon> xnpcWeapons;
        private static readonly Dictionary<int, string> sources = new Dictionary<int, string>();

        public static void Reset()
        {
            Pending = null;
            xnpcWeapons = null;
            sources.Clear();
#if SC_V34
            ScBandits.Reset();
#endif
        }

        // ---- catalogue ----

        private static List<Weapon> Catalogue()
        {
            if (xnpcWeapons == null) xnpcWeapons = BuildXnpc();
            return xnpcWeapons;
        }

        private static List<Weapon> Sorted(Dictionary<string, Weapon> byToken)
        {
            var list = new List<Weapon>(byToken.Values);
            list.Sort((a, b) => string.CompareOrdinal(a.Token, b.Token));
            for (int i = 0; i < list.Count; i++)
                for (int j = i + 1; j < list.Count; j++)
                    if (list[i].Hash == list[j].Hash) ScLog.Once("loadout-hash-" + list[i].Token, "weapon tokens " + list[i].Token + " and " + list[j].Token + " share a loadout hash - the cvar cannot tell them apart");
            return list;
        }

        /// <summary>
        /// The catalogue both sides roll from: the config's XnpcWeapons (vanilla item, family, tier). Without that block -
        /// an old blocks.xml - the survivor classes' own SdcsWeapons lists stand in, each item at the tier of the lowest
        /// class that lists it (T1 = 0), so the bodies are still armed, if by XNPC's tiering rather than SC's.
        /// </summary>
        private static List<Weapon> BuildXnpc()
        {
            var byToken = new Dictionary<string, Weapon>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!ScConfig.Parsed) ScConfig.EnsureParsed();
                if (ScConfig.XnpcWeapons.Count > 0)
                {
                    foreach (XnpcWeaponDef d in ScConfig.XnpcWeapons)
                    {
                        Weapon w = AddXnpc(byToken, d.Item, d.Family, d.Tier, d.Alias, d.Bands, d.Pool);
                        if (w == null) continue;
                        w.NoWarm = d.NoWarm;
                        w.Pack = d.Pack ?? "";
                    }
                }
                else
                {
                    ScLog.Once("loadout-xnpc-fallback", "config has no XnpcWeapons block - arming 0-XNPCCore's survivors from their classes' SdcsWeapons lists");
                    foreach (string c in ScConfig.XnpcSurvivorClasses)
                    {
                        EntityClass ec;
                        string list;
                        if (!EntityClass.list.TryGetValue(EntityClass.FromString(c), out ec) || ec == null || ec.Properties == null
                            || !ec.Properties.Values.TryGetValue("SdcsWeapons", out list) || string.IsNullOrEmpty(list)) continue;
                        int tier = ScXnpc.TierOf(c);
                        foreach (string part in list.Split(','))
                        {
                            string item = part.Trim();
                            if (item.Length == 0) continue;
                            Weapon have;
                            if (byToken.TryGetValue(item, out have)) { have.Tier = Math.Min(have.Tier, tier); continue; }
                            AddXnpc(byToken, item, FamilyOfItem(item), tier, "", null, "");
                        }
                    }
                }
            }
            catch (Exception e) { ScLog.Once("loadout-xnpc-catalogue", e); }
            List<Weapon> sorted = Sorted(byToken);
            try { MarkNoAmmo(sorted); }
            catch (Exception e) { ScLog.Once("loadout-xnpc-noammo", e); }
            // group=: the loaded weapons of one family and pool split its bands, so a pool's share does not grow with its size
            foreach (Weapon w in sorted)
            {
                if (w.Pool.Length == 0) continue;
                w.PoolSize = new int[w.Bands.Length];
                foreach (Weapon o in sorted)
                    if (o.Family == w.Family && string.Equals(o.Pool, w.Pool, StringComparison.OrdinalIgnoreCase) && o.Bands != null && !o.NoAmmo)
                        for (int b = 0; b < w.Bands.Length && b < o.Bands.Length; b++) if (o.Bands[b] > 0f) w.PoolSize[b]++;
            }
            if (sorted.Count == 0) ScLog.Once("loadout-xnpc-empty", "no weapons for 0-XNPCCore's survivors and SC's raiders - they keep their class items (XnpcWeapons in Config/blocks.xml)");
            return sorted;
        }

        /// <summary>One catalogue entry, when the item exists and a ranged one names its ammo (XNPC reloads and fails
        /// over by it); the entry made, or null.</summary>
        private static Weapon AddXnpc(Dictionary<string, Weapon> byToken, string item, string family, int tier, string alias, float[] bands, string pool)
        {
            if (string.IsNullOrEmpty(item) || string.IsNullOrEmpty(family) || byToken.ContainsKey(item)) return null;
            ItemClass ic = ItemClass.GetItemClass(item, true);
            if (ic == null) { ScLog.Once("loadout-xnpc-item-" + item, "XnpcWeapons: no item " + item + " - left out"); return null; }
            bool ranged = family != "melee";
            if (ranged && AmmoOf(ic) == null) { ScLog.Once("loadout-xnpc-ammo-" + item, "XnpcWeapons: " + item + " has no ranged action with ammo - left out"); return null; }
            string name = ic.GetItemName();
            var w = new Weapon { Token = name, Family = family, Ranged = ranged, Tier = tier, Hash = Hash(name), Alias = alias ?? "", Bands = bands, Pool = bands != null ? pool ?? "" : "" };
            byToken[name] = w;
            return w;
        }

        /// <summary>
        /// EFTX's "no vanilla ammo" option (its ModInfo name): it takes vanilla's bullets and shells out of loot,
        /// recipes and traders.
        /// </summary>
        private const string NoVanillaAmmoMod = "Z5_EFTX_No_Vanilla_Ammo";

        /// <summary>
        /// Round E1, the user's ammo rule (2026-12-11): a gun is left out of the rolls only when its ammo cannot be had
        /// - Z5_EFTX_No_Vanilla_Ammo is loaded and none of its Magazine_items is EFTX ammo (ammoEft...). It stays on
        /// the list with no weight at any band (Weapon.NoAmmo), so a member who carries it keeps it (Find, Knows,
        /// LevelOf) and it never comes up in a roll, the any-band fallback included. Read from the loaded items, so it
        /// follows whichever EFTX ammo option is installed (Both, EFT only, vanilla only), which no conditional in
        /// blocks.xml could. IZY Classic's guns are left as they are (decision 6): several take IZY's own .45 and 5.56
        /// rounds, which that option leaves alone. Bows and crossbows are not touched: the option keeps arrows and
        /// bolts. One log line with the count.
        /// </summary>
        private static void MarkNoAmmo(List<Weapon> list)
        {
            if (!ModManager.ModLoaded(NoVanillaAmmoMod)) return;
            var left = new List<string>();
            foreach (Weapon w in list)
            {
                if (w.Family != "firearm" || w.Token.StartsWith("IZY", StringComparison.OrdinalIgnoreCase)) continue;
                if (TakesEftxAmmo(ItemClass.GetItemClass(w.Token, true))) continue;
                w.NoAmmo = true;
                left.Add(w.Token);
            }
            ScLog.Out(NoVanillaAmmoMod + " is loaded: " + left.Count + " gun(s) none of whose ammo is EFTX's are left out of NPC weapon rolls"
                      + " (members who carry one keep it)" + (left.Count > 0 ? ": " + string.Join(", ", left.ToArray()) : ""));
        }

        /// <summary>
        /// Does any of the item's ranged actions take an EFTX round (a Magazine_items entry starting ammoEft)?
        /// </summary>
        private static bool TakesEftxAmmo(ItemClass ic)
        {
            if (ic == null || ic.Actions == null) return false;
            foreach (ItemAction a in ic.Actions)
            {
                ItemActionRanged r = a as ItemActionRanged;
                if (r == null || r.MagazineItemNames == null) continue;
                foreach (string m in r.MagazineItemNames)
                    if (m != null && m.StartsWith("ammoEft", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>melee, bow (bows and crossbows) or firearm, from the item's own tags (the SdcsWeapons fallback only).</summary>
        private static string FamilyOfItem(string item)
        {
            ItemClass ic = ItemClass.GetItemClass(item, true);
            if (ic == null) return null;
            if (ic.HasAnyTags(FastTags<TagGroup.Global>.Parse("melee"))) return "melee";
            if (ic.HasAnyTags(FastTags<TagGroup.Global>.Parse("bow,crossbow"))) return "bow";
            return AmmoOf(ic) != null ? "firearm" : null;
        }

        /// <summary>The basic ammo of a vanilla gun or bow: its first ranged action's first magazine item (XNPC reads Actions[0]).</summary>
        private static string AmmoOf(ItemClass ic)
        {
            if (ic == null || ic.Actions == null) return null;
            foreach (ItemAction a in ic.Actions)
            {
                ItemActionRanged r = a as ItemActionRanged;
                if (r != null && r.MagazineItemNames != null && r.MagazineItemNames.Length > 0 && !string.IsNullOrEmpty(r.MagazineItemNames[0])) return r.MagazineItemNames[0];
            }
            return null;
        }

        /// <summary>The item name of an ItemsOnEnterGame entry ("name" or "name=count").</summary>
        private static string StackName(string entry)
        {
            int i = entry.IndexOf('=');
            return (i >= 0 ? entry.Substring(0, i) : entry).Trim();
        }

        /// <summary>A token's cvar value: FNV-1a, 23 bits plus one, so it is never 0 (unset) and is exact in a float.</summary>
        private static float Hash(string token)
        {
            uint h = 2166136261;
            foreach (char ch in token.ToLowerInvariant()) { h ^= ch; h *= 16777619; }
            return (h & 0x7FFFFF) + 1;
        }

        private static Weapon Find(string token)
        {
            if (string.IsNullOrEmpty(token)) return null;
            foreach (Weapon w in Catalogue()) if (string.Equals(w.Token, token, StringComparison.OrdinalIgnoreCase)) return w;
            return Extra(token);
        }

        private static Weapon FromHash(float hash)
        {
            if (hash <= 0f) return null;
            foreach (Weapon w in Catalogue()) if (w.Hash == hash) return w;
            foreach (Weapon w in extras.Values) if (w.Hash == hash) return w;
            // a body's cvars naming a weapon outside the roll list that nothing has looked up by name yet this session
            if (extraByHash == null)
            {
                extraByHash = new Dictionary<float, string>();
                foreach (ItemClass ic in ItemClass.list)
                    if (ic != null && WieldableFamily(ic, true) != null) extraByHash[Hash(ic.GetItemName())] = ic.GetItemName();
            }
            string name;
            return extraByHash.TryGetValue(hash, out name) ? Extra(name) : null;
        }

        /// <summary>
        /// Round n08 (play test 2026-11-14: "IZY weapons aren't being recognized as usable weapons, possibly any mod added
        /// weapons"): weapons OUTSIDE the roll list that a survivor can still carry in her pair - what a player hands over.
        /// The roll list (XnpcWeapons) stays what NPCs SPAWN with (tiers, bands, the curated IZY Classic set); a weapon the
        /// player chooses only has to be one an NPC body can wield (WieldableFamily). Built on first use from the item itself,
        /// so a record naming one (registry loadout=) resolves on every load; never part of a roll (Catalogue).
        /// </summary>
        private static readonly Dictionary<string, Weapon> extras = new Dictionary<string, Weapon>(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<float, string> extraByHash;

        private static Weapon Extra(string token)
        {
            Weapon w;
            if (extras.TryGetValue(token, out w)) return w;
            ItemClass ic = ItemClass.GetItemClass(token, true);
            string family = WieldableFamily(ic, true);      // round MILi: a record or body naming the intro's gun resolves (the soldier's)
            if (family == null) return null;
            string name = ic.GetItemName();
            w = new Weapon { Token = name, Family = family, Ranged = family != "melee", Tier = Math.Max(0, NameTier(name)), Hash = Hash(name) };
            extras[name] = w;
            return w;
        }

        private static readonly FastTags<TagGroup.Global> BowTags = FastTags<TagGroup.Global>.Parse("bow,crossbow");
        private static readonly FastTags<TagGroup.Global> RangedTag = FastTags<TagGroup.Global>.Parse("ranged");
        private static readonly FastTags<TagGroup.Global> ToolTag = FastTags<TagGroup.Global>.Parse("tool");
        private static readonly FastTags<TagGroup.Global> ExplosiveTags = FastTags<TagGroup.Global>.Parse("launcher,perkDemolitionsExpert");
        /// <summary>Dual pistols (IZY's duals): an NPC body has no aim or reload pose for this hold type.</summary>
        private const int DualHoldType = 67;

        /// <summary>
        /// melee, bow or firearm when an NPC body can wield this item, else null. 0-XNPCCore's own rule for "any weapon"
        /// (AnyWeaponRules.Classify via SdcsWeaponKind): not a light tool, a hold type 0..99, and the first action either
        /// ranged with finite ammo and at least one ammo type, or a melee swing. A gun or bow must also carry the "ranged"
        /// tag: 0-XNPCCore's own gun handling (its re-arm, its last-held step, SdcsWeaponKind.HasRangedTag) keys on it, so
        /// a gun without it (IZY's Broken AR-15) would be held but never treated as a gun. Two more refusals of SC's own:
        /// launchers and anything of the Demolitions perk (rockets and grenades fired next to the base and the player), and
        /// the dual pistols' hold type (no aim or reload pose on a body - the IZY research behind the roll list). And no
        /// tool: a melee item tagged "tool" (pickaxe, shovel, wrench...) is a job's, not a pair's. Items a mod marks as not
        /// ready are refused where a weapon is TAKEN (TakesHanded), not here: this also resolves saved records, and a member
        /// who already carries one must keep it rather than have her pair re-rolled on the next load.
        /// </summary>
        internal static string WieldableFamily(ItemClass ic) { return WieldableFamily(ic, false); }

        /// <summary>
        /// Round MILi (the review's M2): introGun lets the military intro's own gun (MilitaryIntroGun: EFTX's M4A1 carries an
        /// underbarrel launcher, so the launcher and Demolitions tags) through the launcher refusal - only where a weapon is
        /// RESOLVED (Extra, FromHash: the stranded soldier's loadout, made by ScMilIntro.Make, and his body's cvars after a load).
        /// Every way a weapon is GIVEN to someone else refuses it (IntroOnly: TakesHanded, WieldRefusal, Set), and no roll list
        /// carries it, so he is the only body that ever holds it.
        /// </summary>
        private static string WieldableFamily(ItemClass ic, bool introGun)
        {
            if (ic == null || ic.Actions == null || ic.Actions.Length == 0 || ic.Actions[0] == null || ic.HoldType == null) return null;
            int hold = ic.HoldType.Value;
            if (hold < 0 || hold >= 100 || hold == DualHoldType || ScXnpc.IsLightTool(ic)) return null;
            ItemActionRanged r = ic.Actions[0] as ItemActionRanged;
            if (r != null)
            {
                if (r.InfiniteAmmo || r.MagazineItemNames == null || r.MagazineItemNames.Length == 0) return null;
                // round MILi: the military intro's gun (MilitaryIntroGun) may carry a launcher where introGun - EFTX's M4A1 has an
                // underbarrel one; the soldier's body fires its first action only, the rifle
                if (!ic.HasAnyTags(RangedTag) || (ic.HasAnyTags(ExplosiveTags) && !(introGun && ScMilIntro.IsIntroGun(ic)))) return null;
                return ic.HasAnyTags(BowTags) ? "bow" : "firearm";
            }
            // a tool (pickaxe, shovel, wrench, claw hammer, stone axe: every vanilla melee item tagged "tool") is for jobs:
            // handed over it stays in her window, as before. The roll list's own tools (the fire axe) are on Catalogue.
            return ic.Actions[0] is ItemActionDynamicMelee && !ic.HasAnyTags(ToolTag) ? "melee" : null;
        }

        /// <summary>
        /// Round MILi (the review's M2): the item resolves as a weapon only through the military intro's exception (its gun carries
        /// a launcher) - no member, companion, raider or console loadout may take it; only the stranded soldier's own loadout.
        /// </summary>
        internal static bool IntroOnly(ItemClass ic)
        {
            return ic != null && ScMilIntro.IsIntroGun(ic) && WieldableFamily(ic, false) == null && WieldableFamily(ic, true) != null;
        }

        private static bool IntroOnlyToken(string token)
        {
            return !string.IsNullOrEmpty(token) && !Loadout.IsNoRanged(token) && IntroOnly(ItemClass.GetItemClass(token, true));
        }

        /// <summary>Does the catalogue carry the weapon (so it can be one of a pair)?</summary>
        public static bool Knows(string token) { return Find(token) != null; }

        /// <summary>
        /// Round MIL4: the Overwatch soldier's rifles - the roll list's firearms (XnpcWeapons: an NPC body wields them, their
        /// ammo can be had) that carry the tag (MilitaryOverwatchGunTag; EFTX tags its bolt-action rifles eftBoltAction) and whose
        /// trader stage is at least the tier (MilitaryOverwatchGunTier: the item's TraderStageTemplate, "baseTier3" and up).
        /// Read from the items' config, so it follows whatever the installed weapon pack offers; empty when none qualifies.
        /// </summary>
        internal static List<string> TaggedFirearms(string tag, int minTier)
        {
            var o = new List<string>();
            if (string.IsNullOrEmpty(tag)) return o;
            FastTags<TagGroup.Global> want = FastTags<TagGroup.Global>.Parse(tag);
            foreach (Weapon w in Catalogue())
            {
                if (w.Family != "firearm" || w.NoAmmo) continue;
                ItemClass ic = ItemClass.GetItemClass(w.Token, true);
                if (ic == null || !ic.HasAnyTags(want) || WieldableFamily(ic) == null || IntroOnly(ic)) continue;
                if (StageTier(ic) >= minTier) o.Add(w.Token);
            }
            return o;
        }

        /// <summary>
        /// Round MIL6: the patrol soldiers' guns - the roll list's firearms (as TaggedFirearms: an NPC body wields them, their ammo
        /// can be had) with any of the tags whose tier is at least minTier, and those also names whatever their tier or tags,
        /// without exclude's. The tier: the trader stage's (EFTX's baseTierN) or the T&lt;n&gt; in the item's name (the game's own),
        /// the higher. Names and tags separated by commas; read from the items' config, so it follows the installed weapon packs.
        /// </summary>
        internal static List<string> MilitaryFirearms(string tags, int minTier, string also, string exclude)
        {
            var o = new List<string>();
            bool tagged = !string.IsNullOrEmpty(tags);
            FastTags<TagGroup.Global> want = tagged ? FastTags<TagGroup.Global>.Parse(tags) : FastTags<TagGroup.Global>.none;
            HashSet<string> yes = NameSet(also), no = NameSet(exclude);
            foreach (Weapon w in Catalogue())
            {
                if (w.Family != "firearm" || w.NoAmmo || no.Contains(w.Token) || o.Contains(w.Token)) continue;
                ItemClass ic = ItemClass.GetItemClass(w.Token, true);
                if (ic == null || WieldableFamily(ic) == null || IntroOnly(ic)) continue;
                if (yes.Contains(w.Token)) { o.Add(w.Token); continue; }
                if (tagged && ic.HasAnyTags(want) && Math.Max(StageTier(ic), NameTier(w.Token)) >= minTier) o.Add(w.Token);
            }
            return o;
        }

        /// <summary>Round MIL6: the patrol soldiers' melee weapons - the roll list's with any of the tags, of the game's tier minTier or above (ScEncRequests.TierOf, as RandomMelee).</summary>
        internal static List<string> TaggedMelee(string tags, int minTier)
        {
            var o = new List<string>();
            if (string.IsNullOrEmpty(tags)) return o;
            FastTags<TagGroup.Global> want = FastTags<TagGroup.Global>.Parse(tags);
            foreach (Weapon w in Catalogue())
            {
                if (w.Family != "melee" || w.NoAmmo || o.Contains(w.Token)) continue;
                ItemClass ic = ItemClass.GetItemClass(w.Token, true);
                if (ic == null || IntroOnly(ic) || !ic.HasAnyTags(want)) continue;
                if (ScEncRequests.TierOf(ic) >= minTier) o.Add(w.Token);
            }
            return o;
        }

        private static HashSet<string> NameSet(string list)
        {
            var s = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string part in (list ?? "").Split(',')) { string n = part.Trim(); if (n.Length > 0) s.Add(n); }
            return s;
        }

        /// <summary>Round MIL4: an item's trader-stage tier (its TraderStageTemplate "baseTierN"), -1 without one.</summary>
        internal static int StageTier(ItemClass ic)
        {
            string t = ic != null ? ic.TraderStageTemplate : null;
            const string Prefix = "baseTier";
            int n;
            if (string.IsNullOrEmpty(t) || !t.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) return -1;
            return int.TryParse(t.Substring(Prefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : -1;
        }

        /// <summary>
        /// Round MIL4: the Overwatch soldier's melee weapon - one of the roll list's melee weapons of the game's tier 1 or above
        /// (ScEncRequests.TierOf: T1 and up), at random; any of the roll list's melee weapons when none is; null with none at all.
        /// </summary>
        internal static string RandomMelee(GameRandom rnd, int minTier)
        {
            var ok = new List<string>();
            var any = new List<string>();
            foreach (Weapon w in Catalogue())
            {
                if (w.Family != "melee" || w.NoAmmo) continue;
                ItemClass ic = ItemClass.GetItemClass(w.Token, true);
                if (ic == null || IntroOnly(ic)) continue;
                any.Add(w.Token);
                if (ScEncRequests.TierOf(ic) >= minTier) ok.Add(w.Token);
            }
            List<string> from = ok.Count > 0 ? ok : any;
            if (from.Count == 0) return null;
            return from[rnd != null ? rnd.RandomRange(0, from.Count) : 0];
        }

        /// <summary>
        /// Round n09: may a handed weapon JOIN a pair? Knows, and not an item a mod marks as not ready - CreativeMode Dev or
        /// Test: Combat Sandbox (zzzCombatSandboxFLTR, with Izayo_WeaponFixes) marks IZY Classic's unfinished guns Dev (the
        /// MP5K, the SG552, the AA-12 and more). Only at intake (ScArms.OnSwap, the member panel's slots): a record that already names
        /// one still resolves (Knows), so nobody loses a gun she was given before this round.
        /// </summary>
        public static bool TakesHanded(string token)
        {
            if (!Knows(token)) return false;
            ItemClass ic = ItemClass.GetItemClass(token, true);
            if (IntroOnly(ic)) return false;                // round MILi: the intro's launcher gun is the soldier's alone
            return ic == null || (ic.CreativeMode != EnumCreativeMode.Dev && ic.CreativeMode != EnumCreativeMode.Test);
        }

        /// <summary>
        /// Round n12: why this item cannot join a pair (TakesHanded false), as the localization key of the member inventory
        /// panel's refusal: scInvRefuseDev (a weapon a mod marks not ready), scInvRefuseLauncher (launchers, the Demolitions
        /// perk's), scInvRefuseDual (dual pistols), scInvRefuseTool (a tool: a job's, not a pair's) or scInvRefuseNotWeapon
        /// (anything else: no swing or finite-ammo shot, no "ranged" tag on a gun). The same tests as WieldableFamily, in its
        /// order. Null when it can join one.
        /// </summary>
        public static string WieldRefusal(ItemClass ic)
        {
            if (ic == null) return "scInvRefuseNotWeapon";
            string token = ic.GetItemName();
            if (TakesHanded(token)) return null;
            if (IntroOnly(ic)) return "scInvRefuseLauncher";       // round MILi: the intro's gun, a launcher for anyone but the soldier
            if (Knows(token)) return "scInvRefuseDev";
            if (ic.Actions == null || ic.Actions.Length == 0 || ic.Actions[0] == null || ic.HoldType == null) return "scInvRefuseNotWeapon";
            int hold = ic.HoldType.Value;
            if (hold == DualHoldType) return "scInvRefuseDual";
            if (ScXnpc.IsLightTool(ic)) return "scInvRefuseTool";
            ItemActionRanged r = ic.Actions[0] as ItemActionRanged;
            if (r != null) return ic.HasAnyTags(ExplosiveTags) ? "scInvRefuseLauncher" : "scInvRefuseNotWeapon";
            if (ic.Actions[0] is ItemActionDynamicMelee && ic.HasAnyTags(ToolTag)) return "scInvRefuseTool";
            return "scInvRefuseNotWeapon";
        }

        /// <summary>
        /// The catalogue's weapons an NPC can be given at this gamestage tier: a weight above 0 at some band up to it
        /// (an NPC's band is capped at the gamestage tier - TierCap and ClassByGamestage). ScWeaponWarm loads their
        /// models ahead (those not marked warm=no, WarmsAhead). A weapon whose ammo cannot be had (NoAmmo) weighs
        /// nothing, so it is not among them.
        /// </summary>
        public static List<string> RollableNow(int gsTier)
        {
            var list = new List<string>();
            foreach (Weapon w in Catalogue())
            {
                for (int b = 0; b <= gsTier; b++)
                {
                    if (w.Weight(b) > 0f) { list.Add(w.Token); break; }
                }
            }
            return list;
        }

        /// <summary>
        /// Round E1b: may ScWeaponWarm load this weapon's model ahead? False for a roll-list row marked warm=no (EFTX's
        /// guns: 6.6 GB of bundles, so each loads the first time an NPC holds it); true for any other weapon.
        /// </summary>
        public static bool WarmsAhead(string token)
        {
            if (string.IsNullOrEmpty(token)) return false;
            foreach (Weapon w in Catalogue()) if (string.Equals(w.Token, token, StringComparison.OrdinalIgnoreCase)) return !w.NoWarm;
            return true;
        }

        /// <summary>
        /// A weapon's strength band (Weapon.Level: the band it is likeliest at), or -1 when it is not on the roll list. The
        /// roll list ONLY: an enclave values a gun by this (ScEncRequests.TierOf) and falls back to the item's economic value
        /// for -1 - a weapon outside the list (round n08's extras) must keep that fallback, not read as tier 0.
        /// </summary>
        public static int LevelOf(string token)
        {
            if (string.IsNullOrEmpty(token)) return -1;
            foreach (Weapon w in Catalogue()) if (string.Equals(w.Token, token, StringComparison.OrdinalIgnoreCase)) return w.Level;
            return -1;
        }

        /// <summary>
        /// Round W1 (the review's S2): a Weapons of the Apocalypse roll-list weapon's tier on SC's scale, or -1 for any other
        /// item. ScEncRequests.TierOf reads it before the T tags, which WotA's items inherit from the vanilla weapon they
        /// extend. The score follows the tier rule each weapon rolls on: its T0-T2 roll on the T0-T2 rules; its T3 sits
        /// above vanilla's steel and rolls on the T4 rule (D7, gen_arsenal.py WOTA_T3_RULE), so it scores as T4 (WotaT3Tier). Its weapons off
        /// the roll list (job tools, one-of-a-kind ones) keep the T tags.
        /// Round E1: an EFTX roll-list gun (pack=EFTX) scores by the SC tier it rolls on, its trader tier through
        /// EftxScTier (the generator's EFTX_TIER). Without this its tier would come from ScEncRequests.TierOf's
        /// catalogue fallback (LevelOf + 1), which scores its T1 as 2 and its T3 and T4 as 3. An EFTX gun off the roll
        /// list keeps the fallbacks.
        /// </summary>
        public static int PackTierOf(string token)
        {
            if (string.IsNullOrEmpty(token)) return -1;
            foreach (Weapon w in Catalogue())
            {
                if (!string.Equals(w.Token, token, StringComparison.OrdinalIgnoreCase)) continue;
                if (IsEftx(w))
                {
                    int k = EftxTier(w);
                    return k < EftxScTier.Length ? EftxScTier[k] : -1;
                }
                int t = WotaTier(w);
                return t == 3 ? WotaT3Tier : t;
            }
            return -1;
        }

        /// <summary>SC's tier for WotA's T3: the T4 rule it rolls on (D7, gen_arsenal.py WOTA_T3_RULE = 4).</summary>
        private const int WotaT3Tier = 4;

        /// <summary>
        /// Round E1: SC's tier for each EFTX trader tier 0-5 (its TraderStageTemplate baseTier0..baseTier5), the same
        /// map as gen_arsenal.py's EFTX_TIER (verify_arsenal.py compares the two).
        /// </summary>
        private static readonly int[] EftxScTier = { 0, 1, 1, 2, 3, 4 };

        /// <summary>Is the weapon ranged?</summary>
        public static bool IsRangedToken(string token)
        {
            Weapon w = Find(token);
            return w != null && w.Ranged;
        }

        // ---- resolution ----

        /// <summary>A class whose NPCs carry a pair: ScXnpc's managed classes, survivors and raiders.</summary>
        public static bool IsBodyClass(string cls) { return ScXnpc.IsManagedClass(cls); }

        /// <summary>
        /// PostInit PREFIX for the framework classes: resolves the pair of one of the community's 0-XNPCCore survivors or
        /// one of SC's raiders and rewrites itemsOnEnterGame to it. Idempotent.
        /// </summary>
        public static void BeforePostInit(EntityAlive e)
        {
            if (e == null || e is EntityPlayer) return;
            string cls = ScCommunity.ClassName(e);
            if (!IsBodyClass(cls)) return;
            Loadout pending = Pending;
            Pending = null;                                       // one entity only, used or not
            TakeRecord(e);                                        // round FX10 (N1-N3): whose body, before anything tiers it
            // a known survivor's ammo record travels with the pair (ScSpawn) and is acted on in the postfix (AfterPostInit);
            // a raider has no record, so whatever is pending is dropped here
            ScAmmo.TakePending(e, ScXnpc.IsSurvivorClass(cls) && ScNpc.IsV4(e));
            if (!ScConfig.Parsed) ScConfig.EnsureParsed();
            // not behind any switch: the class's own list (XNPC's pipe pistol, and a full 9 mm stack refilled on every
            // load) has to go
            if (!ScNpc.IsV4(e)) return;
#if SC_V34
            // round R1: a bandit raider carries no pair - 0-XNPCCore rolls its one weapon (ScBandits), its class kit stays
            if (ScXnpc.IsBanditRaiderClass(e.entityClass)) { ScBandits.BeforePostInit(e, pending); return; }
#endif
            Loadout x = ResolveXnpc(e, cls, pending, ScXnpc.IsRaiderClass(cls));
            if (x != null) Rewrite(e, cls, XnpcOrder(x));
        }

        /// <summary>Round FX10 (review N1-N3): this body's PostInit takes PendingWho and PendingMember (one entity
        /// only).</summary>
        private static void TakeRecord(EntityAlive e)
        {
            initBody = PendingWho != null || PendingMember != null ? e : null;
            initWho = PendingWho;
            initMember = PendingMember;
            PendingWho = null;
            PendingMember = null;
        }

        /// <summary>
        /// Round FX10 (review N3): the member this body is - by its entity id, else the member its PostInit was made for
        /// (PendingMember: her own body under a new entity id, before the re-key, while she is still a member under her old
        /// key), so StableQuality treats it as hers, never as a stranger's.
        /// </summary>
        private static Member MemberOf(EntityAlive e)
        {
            Member m = ScRegistry.GetMember(e.entityId);
            if (m != null) return m;
            if (initMember == null || !ReferenceEquals(e, initBody)) return null;
            return ReferenceEquals(ScRegistry.GetMember(initMember.Id), initMember) ? initMember : null;
        }

        /// <summary>
        /// Round FX10 (review N1, N2): a member's quality seed from now on, set once - the id her copies were seeded by so far
        /// (her record's: her body's entity id) - before a body is made for her under a new id (ScSpawn.Create, ScRunners'
        /// snapshot), so the re-key that follows keeps her attachments. A join sets it first (ScCommunity.Admit, the
        /// enclave and band joins: what her body showed).
        /// </summary>
        internal static void KeepSeed(Member m)
        {
            if (m != null && m.QualitySeed == null) m.QualitySeed = m.Id;
        }

        /// <summary>
        /// A body's pair: whatever of it the sources above give, and the missing kind(s) rolled at the class's tier cap.
        /// A raider also gets its lead (RaiderRangedShare by class tier), from the same seeded stream after the pair. Null
        /// (the class list stays) only when the catalogue has no weapon of a kind at all.
        /// </summary>
        private static Loadout ResolveXnpc(EntityAlive e, string cls, Loadout pending, bool raider)
        {
            Loadout l = null;
            string src = null;
            if (pending != null) { l = pending.Clone(); src = "spawn"; }
            if (l == null && !raider) { l = FromRecord(e, cls); if (l != null) src = "record"; }   // raiders have no record
            if (l == null) { l = FromCvars(e); if (l != null) src = "saved"; }
            if (l == null) l = new Loadout();
            Validate(l, raider);
            Random rnd = null;
            if (l.Ranged == null || l.Melee == null)
            {
                // one seeded stream: the same entity rolls the same pair on every attempt. Ranged then melee (unchanged
                // since M7 for the survivors); a raider then draws its lead from the same stream
                rnd = Seeded(e);
                int cap = TierCap(cls);
                if (l.Ranged == null) l.Ranged = RollRanged(raider, ScXnpc.TierOf(cls), cap, rnd);   // a T3 class: a firearm at 85% (round t3)
                if (l.Melee == null) l.Melee = Roll(raider, false, cap, rnd);
                src = src == null ? "rolled" : src + "+rolled";
            }
            if (raider && !l.HasRanged) l.Lead = Loadout.LeadMelee;          // nothing else to lead with
            if (raider && l.Lead == Loadout.LeadNone)
            {
                if (rnd == null) rnd = Seeded(e);
                l.Lead = rnd.NextDouble() < ScConfig.RaiderRangedShareFor(ScXnpc.TierOf(cls)) ? Loadout.LeadRanged : Loadout.LeadMelee;
            }
            if (l.Ranged == null || l.Melee == null)
            {
                ScLog.Once("loadout-xnpc-nopair", "no " + (l.Melee == null ? "melee" : "ranged") + " weapon in XnpcWeapons - " + cls + " keeps its class items");
                return null;
            }
            WriteCvars(e, l);
            sources[e.entityId] = src;
            return l;
        }

        /// <summary>
        /// The tier band a body of this class rolls its weapons and clothes at: its class's own (T1 = 0, T2 = 1, T3 = 2 - the
        /// place and time of day its spawn group stands for), so a T2 NPC never carries T0 gear (the user, 2026-10-09).
        /// Until then it was capped by the gamestage tier too; decision D4 (tiers by gamestage) now picks the class instead:
        /// a spawn group's class above the gamestage tier comes in as the same side and sex at that tier
        /// (Patch_ClassByGamestage), and the radio and outpost raids pick their class by gamestage already.
        /// </summary>
        public static int TierCap(string cls)
        {
            return ScXnpc.TierOf(cls);
        }

        /// <summary>The gamestage tier now: 0 below gamestage 50, 1 below 100, else 2 (the highest player's gamestage).</summary>
        public static int GamestageTier()
        {
            return ScLooks.MaxTierFor(GameStageNow());
        }

        private static int classDowngrades;

        /// <summary>How many group picks of ours came in at a lower tier this session (sc loadout sim prints it).</summary>
        public static int ClassDowngrades { get { return classDowngrades; } }

        private static string ClassNameOf(int classId)
        {
            EntityClass ec;
            return EntityClass.list.TryGetValue(classId, out ec) && ec != null ? ec.entityClassName : classId.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Decision D4 at spawn time: one of our tiered survivor or raider classes picked above the gamestage tier becomes
        /// the same side and sex's class of that tier (false: keep the pick - not ours, at or below the tier, switched off,
        /// or no class of that tier loaded).
        /// </summary>
        public static bool ClassByGamestage(int classId, out int to)
        {
            to = classId;
            if (!ScConfig.XnpcClassByGamestage || !ScXnpc.IsManagedClass(classId)) return false;
            EntityClass ec;
            if (!EntityClass.list.TryGetValue(classId, out ec) || ec == null || string.IsNullOrEmpty(ec.entityClassName)) return false;
            string name = ec.entityClassName;
            // only a tiered class (...T1..T3): one without a tier in its name (TierOf's 2) is no T3 to bring down
            int ti = name.LastIndexOf('T'), parsed;
            if (ti < 0 || !int.TryParse(name.Substring(ti + 1), out parsed)) return false;
            int tier = ScXnpc.TierOf(name), gs = GamestageTier();
            if (tier <= gs) return false;
            bool male = ScLooks.ClassIsMale(name);
            string want = ScXnpc.IsRaiderClass(classId) ? ScXnpc.RaiderClassFor(male, gs) : ScXnpc.ClassFor(male, gs);
            if (want == null || ScXnpc.TierOf(want) != gs) return false;      // the pickers fall back to any tier
            int id = EntityClass.FromString(want);
            if (id == classId || !ScCommunity.ClassExists(id)) return false;
            to = id;
            return true;
        }

        private static int dayRaises;

        /// <summary>
        /// Round GE1: Town Day or Wild Day group picks that came in at a higher tier this session (sc loadout sim). Picks, not
        /// spawns: vanilla's biome spawner can pick up to three times for one spawn.
        /// </summary>
        public static int DayRaises { get { return dayRaises; } }

        /// <summary>
        /// Round GE1: SC's Town Day and Wild Day spawn groups (Tools/gen_arsenal.py: scSurvivorGroupGS01Town, ...GS01Wild and
        /// the scRaiderGroup pair) - the GS01 band's classes, a group of their own per place so a pick can tell where it is.
        /// </summary>
        public const string TownDayGroup = "GS01Town", WildDayGroup = "GS01Wild";

        /// <summary>
        /// Round GE1 (the user, 2026-12-03: day spawns scale with the gamestage): the tier a Town Day (town) or Wild Day spawn
        /// comes in at, at least, at this gamestage (DayGameStage's) - T3 (2) from TownDayT3Gamestage / WildDayT3Gamestage,
        /// T2 (1) from the T2 key, else T1 (0). By default town 50 / 100, wild 60 / 120.
        /// </summary>
        public static int DayFloorTier(int gamestage, bool town)
        {
            int t2 = town ? ScConfig.TownDayT2Gamestage : ScConfig.WildDayT2Gamestage;
            int t3 = town ? ScConfig.TownDayT3Gamestage : ScConfig.WildDayT3Gamestage;
            return gamestage >= t3 ? 2 : gamestage >= t2 ? 1 : 0;
        }

        /// <summary>Round GE1: 2 when this group list is a Town Day group of ours, 1 a Wild Day one, else 0.</summary>
        private static int DayPlace(List<SEntityClassAndProb> list)
        {
            if (list == null || EntityGroups.list == null) return 0;
            List<SEntityClassAndProb> g;
            foreach (string side in new[] { "scSurvivorGroup", "scRaiderGroup" })
            {
                if (EntityGroups.list.TryGetValue(side + TownDayGroup, out g) && ReferenceEquals(g, list)) return 2;
                if (EntityGroups.list.TryGetValue(side + WildDayGroup, out g) && ReferenceEquals(g, list)) return 1;
            }
            return 0;
        }

        /// <summary>
        /// Round GE1: a pick of one of our tiered classes from a Town Day or Wild Day group, below that place's floor tier for the
        /// gamestage (DayFloorTier), becomes the same side and sex's class of the floor tier - before its loadout and look
        /// are rolled, which both follow the class's tier. False: not such a pick, switched off (DaySpawnsByGamestage), at or
        /// above the floor, or no class of that tier loaded.
        /// </summary>
        public static bool DayFloor(List<SEntityClassAndProb> list, int classId, out int to, out string where)
        {
            to = classId;
            where = null;
            if (!ScConfig.DaySpawnsByGamestage || !ScXnpc.IsManagedClass(classId)) return false;
            int place = DayPlace(list);
            if (place == 0) return false;
            EntityClass ec;
            if (!EntityClass.list.TryGetValue(classId, out ec) || ec == null || string.IsNullOrEmpty(ec.entityClassName)) return false;
            string name = ec.entityClassName;
            int ti = name.LastIndexOf('T'), parsed;
            if (ti < 0 || !int.TryParse(name.Substring(ti + 1), out parsed)) return false;
            int gs = DayGameStage();                  // round FX10 (review N4): once - the log line reads it from where
            int tier = ScXnpc.TierOf(name), floor = DayFloorTier(gs, place == 2);
            if (tier >= floor) return false;
            bool male = ScLooks.ClassIsMale(name);
            string want = ScXnpc.IsRaiderClass(classId) ? ScXnpc.RaiderClassFor(male, floor) : ScXnpc.ClassFor(male, floor);
            if (want == null || ScXnpc.TierOf(want) != floor) return false;
            int id = EntityClass.FromString(want);
            if (id == classId || !ScCommunity.ClassExists(id)) return false;
            to = id;
            where = (place == 2 ? "Town Day" : "Wild Day") + " at gamestage " + gs;
            return true;
        }

        /// <summary>
        /// Every entity-group pick (biome spawns, sleeper volumes, SC's own group rolls) ends in
        /// EntityGroups.GetRandomFromGroupList: a pick of one of our tiered classes above the gamestage tier is swapped for
        /// its tier's class there (ClassByGamestage). Zombies and everything else pass through untouched (one set lookup).
        /// First, though, an infested room's pick may come feral (ScInfestations.FeralShare, I1): the check is one static
        /// read, null for every pick outside an infested room's spawn step. Then a biome spawn's NPC at a spot on an
        /// enclave's grounds is refused (E2, ScEnclavePeople.FilterWild): one static read outside a biome spawn.
        /// Round GE1: a Town Day or Wild Day pick below its place's floor tier for the gamestage is raised first (DayFloor);
        /// a raised pick skips the gamestage cap - the floor's thresholds are the config's own word for those spawns.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_ClassByGamestage
        {
            public static MethodBase Target()
            {
                return AccessTools.DeclaredMethod(typeof(EntityGroups), "GetRandomFromGroupList", new[] { typeof(List<SEntityClassAndProb>), typeof(GameRandom) });
            }

            [HarmonyPrepare]
            public static bool Prepare()
            {
                try
                {
                    if (Target() != null) return true;
                    ScLog.Err("EntityGroups.GetRandomFromGroupList(List<SEntityClassAndProb>, GameRandom) not found (game update?) - survivors and raiders spawn at their class tier whatever the gamestage");
                }
                catch (Exception e) { ScLog.Once("loadout-bind-groups", e); }
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return Target(); }

            [HarmonyPostfix]
            public static void Postfix(ref int __result, List<SEntityClassAndProb> grpList, GameRandom random)
            {
                try
                {
                    if (ScInfestations.CurrentVolume != null) ScInfestations.FeralShare(ref __result, random);
                    // E2: a biome spawn's NPC on an enclave's grounds comes as "none" (one static read outside a biome spawn)
                    if (ScEnclavePeople.WildSpotNoted) ScEnclavePeople.FilterWild(ref __result);
                    int to;
                    string where;
                    if (DayFloor(grpList, __result, out to, out where))
                    {
                        dayRaises++;
                        // round FX10 (review N4): where names the gamestage (DayFloor read it once)
                        ScLog.Verbose("spawn: " + ClassNameOf(__result) + " comes in as " + ClassNameOf(to) + " (" + where + ")");
                        __result = to;
                        return;
                    }
                    if (!ClassByGamestage(__result, out to)) return;
                    classDowngrades++;
                    ScLog.Verbose("spawn: " + ClassNameOf(__result) + " comes in as " + ClassNameOf(to) + " (gamestage tier " + GamestageTier() + ")");
                    __result = to;
                }
                catch (Exception e)
                {
                    ScLog.Once("loadout-class-by-gamestage", e);
                }
            }
        }

        /// <summary>[melee, ranged]: XNPC's own weapon logic picks which of the two is in the hand (it re-arms a loaded gun
        /// on world entry, swaps to the melee one up close and when the gun runs dry), so the order only decides SCore's
        /// fallback weapon (the first entry, the one a new body holds) - and the melee weapon is the one fallback that can
        /// never be an empty gun. A melee-lead raider keeps it: ScArms holds off XNPC's re-arm for it.</summary>
        private static List<Weapon> XnpcOrder(Loadout l)
        {
            var order = new List<Weapon> { Find(l.Melee) };
            if (l.HasRanged) order.Add(Find(l.Ranged));                 // a melee-only NPC's list is its melee weapon alone
            return order;
        }

        /// <summary>The member or prospect record's pair: the registry is the truth for the community's own people.</summary>
        private static Loadout FromRecord(EntityAlive e, string cls)
        {
            // round MP1: the real registry only - PostInit runs on a client for its copy of every body, and the server's records
            // there are a copy; a client keeps choosing the pair as before (its cvars or a seeded roll)
            if (!ScRegistry.Loaded) return null;
            Member m = ScRegistry.GetMember(e.entityId);
            if (m != null && m.Loadout != null && SameClass(m.Class, cls)) return m.Loadout.Clone();
            Prospect p = ScRegistry.GetProspect(e.entityId);
            if (p != null && p.Loadout != null && SameClass(p.Class, cls)) return p.Loadout.Clone();
            return null;
        }

        /// <summary>A record of no class, or of this one (an entity id can be reused by a stranger of another class).</summary>
        private static bool SameClass(string recorded, string cls)
        {
            return string.IsNullOrEmpty(recorded) || string.Equals(recorded, cls, StringComparison.OrdinalIgnoreCase);
        }

        private static Loadout FromCvars(EntityAlive e)
        {
            if (e.Buffs == null) return null;
            float rv = e.Buffs.GetCustomVar(RangedCvar);
            Weapon r = FromHash(rv);
            Weapon m = FromHash(e.Buffs.GetCustomVar(MeleeCvar));
            int lead = (int)e.Buffs.GetCustomVar(LeadCvar);
            string ranged = rv == NoRangedCvar ? Loadout.NoRanged : r != null ? r.Token : null;
            if (ranged == null && m == null) return null;
            return new Loadout(ranged, m != null ? m.Token : null) { Lead = lead == Loadout.LeadRanged || lead == Loadout.LeadMelee ? lead : Loadout.LeadNone };
        }

        /// <summary>Drops a token that is unknown or in the wrong slot (a removed weapon, a typo in a record). Only a raider has a lead.</summary>
        private static void Validate(Loadout l, bool raider)
        {
            if (!raider || (l.Lead != Loadout.LeadRanged && l.Lead != Loadout.LeadMelee)) l.Lead = Loadout.LeadNone;
            Weapon r = Find(l.Ranged), m = Find(l.Melee);
            l.Ranged = Loadout.IsNoRanged(l.Ranged) ? Loadout.NoRanged : r != null && r.Ranged ? r.Token : null;
            l.Melee = m != null && !m.Ranged ? m.Token : null;
        }

        private static void WriteCvars(EntityAlive e, Loadout l)
        {
            if (e.Buffs == null) return;
            Weapon r = Find(l.Ranged), m = Find(l.Melee);
            e.Buffs.SetCustomVar(RangedCvar, r != null ? r.Hash : Loadout.IsNoRanged(l.Ranged) ? NoRangedCvar : 0f, false);
            e.Buffs.SetCustomVar(MeleeCvar, m != null ? m.Hash : 0f, false);
            if (l.Lead != Loadout.LeadNone) e.Buffs.SetCustomVar(LeadCvar, l.Lead, false);
        }

        /// <summary>A raider that leads with its melee weapon (its lead cvar; false for everyone else).</summary>
        public static bool IsMeleeLead(EntityAlive e)
        {
            return e != null && e.Buffs != null && e.Buffs.GetCustomVar(LeadCvar) == Loadout.LeadMelee && ScXnpc.IsRaider(e);
        }

        /// <summary>The same numbers for the same entity on every load: its id and the world time it was created at.</summary>
        private static Random Seeded(EntityAlive e)
        {
            unchecked
            {
                ulong h = 14695981039346656037UL;
                h = (h ^ (uint)e.entityId) * 1099511628211UL;
                h = (h ^ e.WorldTimeBorn) * 1099511628211UL;
                return new Random((int)(h ^ (h >> 32)));
            }
        }

        /// <summary>
        /// Round GE1 (review M2): the gamestage a Town Day or Wild Day spawn is raised by (DayFloor) - the player nearest the
        /// spot the biome spawn chose (ScEnclavePeople.TryNotedSpot: vanilla's biome spawns come in around a player), else the
        /// highest among all players. The same on a listen host, a dedicated server and in single player: the host's own
        /// gamestage no longer decides for a friend across the map. (GameStageNow, the gamestage cap's, is unchanged.)
        /// </summary>
        internal static int DayGameStage()
        {
            try
            {
                World w = ScCommunity.World;
                if (w == null || w.Players == null) return 0;
                UnityEngine.Vector3 at;
                bool spot = ScEnclavePeople.TryNotedSpot(out at);
                var pos = new List<UnityEngine.Vector3>();
                var gs = new List<int>();
                foreach (EntityPlayer ep in w.Players.list)
                {
                    if (ep == null) continue;
                    pos.Add(ep.position);
                    gs.Add(ep.gameStage);
                }
                return PickGameStage(pos, gs, spot, at);
            }
            catch (Exception) { return 0; }
        }

        /// <summary>
        /// Round GE1 (review M2): DayGameStage's pick over the players' positions and gamestages - with a spot, the nearest
        /// player's gamestage (the first of equals); without one, the highest. 0 with no players.
        /// </summary>
        internal static int PickGameStage(List<UnityEngine.Vector3> pos, List<int> gs, bool haveSpot, UnityEngine.Vector3 spot)
        {
            int best = 0, near = -1;
            float nearD = float.MaxValue;
            for (int i = 0; i < gs.Count && i < pos.Count; i++)
            {
                if (gs[i] > best) best = gs[i];
                if (!haveSpot) continue;
                UnityEngine.Vector3 d = pos[i] - spot;
                float dd = d.x * d.x + d.y * d.y + d.z * d.z;
                if (dd < nearD) { nearD = dd; near = i; }
            }
            return near >= 0 ? gs[near] : best;
        }

        /// <summary>The highest gamestage among the players (the host's own when there is one).</summary>
        internal static int GameStageNow()
        {
            try
            {
                EntityPlayerLocal p = ScCommunity.LocalPlayer;
                if (p != null) return p.gameStage;
                World w = ScCommunity.World;
                int best = 0;
                if (w != null && w.Players != null) foreach (EntityPlayer ep in w.Players.list) if (ep != null && ep.gameStage > best) best = ep.gameStage;
                return best;
            }
            catch (Exception) { return 0; }
        }

        /// <summary>The odds a rolled ranged weapon is a firearm: RaiderFirearmChance for a raider, SurvivorFirearmChance for a survivor.</summary>
        private static float FirearmChance(bool raider) { return raider ? ScConfig.RaiderFirearmChance : ScConfig.SurvivorFirearmChance; }

        /// <summary>The odds a new NPC carries only a melee weapon: RaiderMeleeOnlyChance for a raider, SurvivorMeleeOnlyChance for a survivor.</summary>
        private static float MeleeOnlyChance(bool raider) { return raider ? ScConfig.RaiderMeleeOnlyChance : ScConfig.SurvivorMeleeOnlyChance; }

        /// <summary>A T3 class's odds of carrying a firearm at all (round t3), -1 below T3 (classTier 0..2, ScXnpc.TierOf).</summary>
        private static float FirearmChanceT3(bool raider, int classTier)
        {
            if (classTier < 2) return -1f;
            return raider ? ScConfig.RaiderFirearmChanceT3 : ScConfig.SurvivorFirearmChanceT3;
        }

        /// <summary>
        /// The ranged weapon of a new NPC of this class tier, or Loadout.NoRanged (melee only). Below T3 as before: melee-only
        /// at MeleeOnlyChance, else a bow/crossbow or, at FirearmChance, a firearm. A T3 class (round t3, the user's ask
        /// of 2026-10-15: at gamestage 100 most of them carried bows) carries a firearm at FirearmChanceT3; the rest are
        /// melee-only or carry a bow or crossbow in the proportion the two chances give them (2.5% / 12.5% at the defaults).
        /// </summary>
        private static string RollRanged(bool raider, int classTier, int cap, Random rnd)
        {
            float t3 = FirearmChanceT3(raider, classTier);
            if (t3 < 0f) return rnd.NextDouble() < MeleeOnlyChance(raider) ? Loadout.NoRanged : Roll(raider, true, cap, rnd);
            if (rnd.NextDouble() < t3) return RollFamily("firearm", cap, rnd);
            float meleeOnly = MeleeOnlyChance(raider), bow = (1f - meleeOnly) * (1f - FirearmChance(raider));
            if (meleeOnly + bow <= 0f) return RollFamily("firearm", cap, rnd);   // configured: every ranged weapon a firearm
            return rnd.NextDouble() * (meleeOnly + bow) < meleeOnly ? Loadout.NoRanged : RollFamily("bow", cap, rnd);
        }

        /// <summary>
        /// A weapon of one kind for an NPC of this effective band (the tier cap): a melee weapon, or a bow/crossbow - a
        /// firearm when the side's firearm chance comes up. Picked by weight (Weapon.Weight: 1 at its tier and above, or
        /// its bands= weights), so IZY Classic's guns follow their own tier rule. When nothing of that kind weighs
        /// anything at this band, any of that kind; then the other ranged kind. Null if none is loaded.
        /// </summary>
        private static string Roll(bool raider, bool ranged, int cap, Random rnd)
        {
            string want = !ranged ? "melee" : (rnd.NextDouble() < FirearmChance(raider) ? "firearm" : "bow");
            return RollFamily(want, cap, rnd);
        }

        /// <summary>A weapon of this family (melee, bow, firearm) at the tier cap, as Roll; a ranged family falls back to the other.</summary>
        private static string RollFamily(string want, int cap, Random rnd)
        {
            string other = want == "melee" ? null : (want == "firearm" ? "bow" : "firearm");
            Weapon w = Pick(want, cap, rnd) ?? Pick(want, -1, rnd);
            if (w == null && other != null) w = Pick(other, cap, rnd) ?? Pick(other, -1, rnd);
            return w != null ? w.Token : null;
        }

        /// <summary>One weapon of this family by weight at this band (-1: any, all alike); null when none weighs anything.</summary>
        private static Weapon Pick(string family, int band, Random rnd)
        {
            List<Weapon> all = Catalogue();
            float total = 0f;
            foreach (Weapon w in all) if (w.Family == family) total += w.Weight(band);
            if (total <= 0f) return null;
            double r = rnd.NextDouble() * total;
            Weapon last = null;
            foreach (Weapon w in all)
            {
                if (w.Family != family) continue;
                float x = w.Weight(band);
                if (x <= 0f) continue;
                last = w;
                if (r < x) return w;
                r -= x;
            }
            return last;                // rounding at the very end
        }

        /// <summary>
        /// A 0-XNPCCore survivor's pair rolled before there is an entity (a radio contact, shown on the radio and handed
        /// to the body as Pending): what is fixed stays, the rest is rolled at this class's tier cap.
        /// </summary>
        public static Loadout RollXnpc(string cls, Loadout fix, GameRandom rnd)
        {
            var l = fix != null ? fix.Clone() : new Loadout();
            Validate(l, false);
            var r = new Random(rnd != null ? rnd.RandomInt : Environment.TickCount);
            int cap = TierCap(cls);
            if (l.Ranged == null) l.Ranged = RollRanged(false, ScXnpc.TierOf(cls), cap, r);
            if (l.Melee == null) l.Melee = Roll(false, false, cap, r);
            return l.HasRanged || l.Melee != null ? l : null;
        }

        /// <summary>
        /// Rewrites itemsOnEnterGame to the weapons' items, in order. Unchanged when it already is. Round 29a (J29, 3.4): a
        /// member's work kit follows the pair (WorkKitFor), so the pair keeps the first places (SCore's fallback weapon is
        /// the first entry, X6's melee fallback the pair's melee) and a body that is no member loses a kit it had.
        /// Round U1 (the tool-quality bug): an item the list already has keeps its entry - its quality, which ScLoadout.Arm
        /// clones into her hand - and only a new one is made (ItemStack.FromString rolls quality 1-6, as vanilla's GetItem).
        /// </summary>
        private static bool Rewrite(EntityAlive e, string cls, List<Weapon> order)
        {
            if (order == null || order.Exists(x => x == null)) return false;
            var want = new List<string>();
            foreach (Weapon w in order)
                if (!want.Exists(x => string.Equals(StackName(x), StackName(w.Item), StringComparison.OrdinalIgnoreCase))) want.Add(w.Item);
#if SC_V34
            foreach (string k in WorkKitFor(e, cls))
                if (!want.Exists(x => string.Equals(StackName(x), k, StringComparison.OrdinalIgnoreCase))) want.Add(k);
#endif
            List<ItemStack> have = e.itemsOnEnterGame;
            if (have == null) return false;
            if (have.Count == want.Count)
            {
                bool same = true;
                for (int i = 0; i < want.Count && same; i++)
                    same = have[i] != null && have[i].itemValue != null && have[i].itemValue.ItemClass != null
                           && string.Equals(have[i].itemValue.ItemClass.GetItemName(), StackName(want[i]), StringComparison.OrdinalIgnoreCase);
                if (same) return false;
            }
            var stacks = new List<ItemStack>();
            foreach (string item in want)
            {
                string name = StackName(item);
                ItemStack st = have.Find(h => h != null && h.itemValue != null && h.itemValue.ItemClass != null
                                              && string.Equals(h.itemValue.ItemClass.GetItemName(), name, StringComparison.OrdinalIgnoreCase));
                if (st == null) st = ItemStack.FromString(item);
                if (st == null || st.itemValue == null || st.itemValue.IsEmpty())
                {
                    ScLog.Once("loadout-item-" + item, "loadout: item " + item + " not found - " + cls + " keeps its class items");
                    return false;
                }
                stacks.Add(st);
            }
            have.Clear();
            have.AddRange(stacks);
            return true;
        }
#if SC_V34

        // ---- the members' work kit (round 29a, J29: the user's decision 1, 2026-11-11) ----
        //
        // "Give the work kit": a member carries 0-XNPCCore's own work tools beside the weapon pair (MemberWorkKit, by default
        // its survivors' spawn kit - stone axe, stone shovel, bone knife), so its jobs find a tool. 0-XNPCCore reads the kit
        // through itemsOnEnterGame (SdcsStores' Kit segment) and looks in her bag, loot container and inventory window first,
        // so a better tool the player hands over is used before the kit. SCore copies the list into her toolbelt and its
        // FindWeapon accepts anything on it, which lets 0-XNPCCore equip a kit tool for a job. A kit tool is never a fighting
        // weapon: every place that could put one in her hand for a fight asks IsKitOnly (ScJobs' thrust, block-breaker and
        // carried-weapons guards, ScArms.OnSwap for the dialog's, the voice's and AnyWeapon's swaps, KitOutOfHand at load, and
        // ScJobs.KitFightTick for a tool a job kept in her hand when a fight comes - round 29 review M2).
        // Members only (SC's survivors, never raiders, strangers or prospects); a body gets it at its PostInit (Rewrite) or,
        // for one that became a member since or was re-created under a new id, from ScJobs' once-per-body check (EnsureWorkKit).

        private static readonly List<string> noKit = new List<string>();

        /// <summary>
        /// The work kit items this body should carry after its pair: MemberWorkKit's items that exist, for one of the community's
        /// 0-XNPCCore survivors (a survivor class, never a raider) who is a member; empty for everyone else.
        /// </summary>
        private static List<string> WorkKitFor(EntityAlive e, string cls)
        {
            if (e == null || ScConfig.MemberWorkKit.Count == 0 || !ScXnpc.IsSurvivorClass(cls) || ScXnpc.IsRaiderClass(cls)) return noKit;
            if (!ScRegistry.Loaded || ScRegistry.GetMember(e.entityId) == null) return noKit;
            var list = new List<string>();
            foreach (string item in ScConfig.MemberWorkKit)
            {
                ItemClass ic = ItemClass.GetItemClass(item, true);
                if (ic == null) { ScLog.Once("loadout-kit-item-" + item, "MemberWorkKit: no item " + item + " - left out of the members' work kit"); continue; }
                string name = ic.GetItemName();
                if (!list.Exists(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase))) list.Add(name);
            }
            return list;
        }

        /// <summary>Is this item one of MemberWorkKit's (by name)?</summary>
        public static bool IsWorkKitItem(string item)
        {
            if (string.IsNullOrEmpty(item)) return false;
            foreach (string k in ScConfig.MemberWorkKit) if (string.Equals(k, item, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>
        /// A work-kit tool this body carries only as its kit: one of MemberWorkKit, on its item list, not the pair's melee or
        /// ranged weapon (a member whose rolled melee is the bone knife fights with it), and no copy of it in her inventory
        /// window or bag (a tool the player handed over is hers to use as she likes). Never a fighting weapon.
        /// </summary>
        public static bool IsKitOnly(EntityAlive e, string item)
        {
            if (e == null || e.itemsOnEnterGame == null || !IsWorkKitItem(item)) return false;
            bool listed = false;
            foreach (ItemStack st in e.itemsOnEnterGame)
                if (st != null && st.itemValue != null && st.itemValue.ItemClass != null && string.Equals(st.itemValue.ItemClass.GetItemName(), item, StringComparison.OrdinalIgnoreCase)) { listed = true; break; }
            if (!listed) return false;
            Loadout l = Current(e);
            if (l != null && (string.Equals(l.Melee, item, StringComparison.OrdinalIgnoreCase) || string.Equals(l.Ranged, item, StringComparison.OrdinalIgnoreCase))) return false;
            ItemClass ic = ItemClass.GetItemClass(item, true);
            return ic != null && !Handed(e, ic.Id);
        }

        /// <summary>A copy of this item in her inventory window or bag (what the player handed over).</summary>
        private static bool Handed(EntityAlive e, int type)
        {
            if (HarvestManager.Has(e.entityId))
            {
                ItemStack[] w = HarvestManager.GetOrCreate(e.entityId).items;
                if (w != null) foreach (ItemStack s in w) if (s != null && !s.IsEmpty() && s.itemValue != null && s.itemValue.type == type) return true;
            }
            ItemStack[] b = e.bag != null ? e.bag.ItemGrid.items : null;
            if (b != null) foreach (ItemStack s in b) if (s != null && !s.IsEmpty() && s.itemValue != null && s.itemValue.type == type) return true;
            return false;
        }

        /// <summary>
        /// ScJobs' once-per-body check: the item list of a member's body carries exactly the pair and the work kit (a body that
        /// became a member after its PostInit, or one re-created under a new id, gets the kit now; one that is no member any
        /// more loses it), the toolbelt refilled as SCore's PostInit fills it. True when it changed. done (round 29 review L2):
        /// false while the body cannot be checked yet - not set up, bandaging (ScMedic), its pair not resolved - so ScJobs asks
        /// again later (round 33a: less and less often, ScJobs.KitTick's back-off); true once it was checked, or it never takes
        /// a kit (no V4 body, not a body class, a bandit raider).
        /// </summary>
        public static bool EnsureWorkKit(EntityAlive e, out bool done)
        {
            done = false;
            if (e == null || e.itemsOnEnterGame == null || e.inventory == null || ScMedic.IsUsing(e.entityId)) return false;
            done = true;
            if (!ScNpc.IsV4(e)) return false;
            string cls = ScCommunity.ClassName(e);
            if (!IsBodyClass(cls) || ScXnpc.IsBanditRaiderClass(e.entityClass)) return false;
            Loadout l = Current(e);
            List<Weapon> order = l != null && l.Melee != null ? XnpcOrder(l) : null;
            if (order == null || order.Exists(x => x == null)) { done = false; return false; }
            int before = e.itemsOnEnterGame.Count;
            if (!Rewrite(e, cls, order)) return false;
            Refill(e, before);
            ScLog.Verbose(ScCommunity.DisplayName(e) + " (id " + e.entityId + "): work kit " + (e.itemsOnEnterGame.Count > before ? "given" : "taken off")
                          + " - item list now " + ItemListText(e));
            return true;
        }

        private static string ItemListText(EntityAlive e)
        {
            var names = new List<string>();
            foreach (ItemStack st in e.itemsOnEnterGame) names.Add(st != null && st.itemValue != null && st.itemValue.ItemClass != null ? st.itemValue.ItemClass.GetItemName() : "?");
            return string.Join(", ", names.ToArray());
        }

        /// <summary>
        /// AfterPostInit: a body saved holding a kit tool (a job in progress) comes back holding it - SCore's load re-equips the
        /// saved hand item by name, which the kit on its item list makes legal. The pair's melee weapon goes in the hand instead
        /// (0-XNPCCore's world-entry re-arm then draws the gun by its own rules; a job that goes on takes its tool again).
        /// </summary>
        private static void KitOutOfHand(EntityAlive e)
        {
            ItemValue held = e.inventory != null ? e.inventory.holdingItemItemValue : null;
            string inHand = held != null && !held.IsEmpty() && held.ItemClass != null ? held.ItemClass.GetItemName() : null;
            if (inHand == null || !IsKitOnly(e, inHand)) return;
            string why;
            if (Arm(e, false, out why)) ScLog.Verbose(ScCommunity.DisplayName(e) + " (id " + e.entityId + ") loaded holding the work kit's " + inHand + " - the pair's melee weapon back in hand");
            else ScLog.Warn(ScCommunity.DisplayName(e) + " (id " + e.entityId + ") loaded holding the work kit's " + inHand + " and could not be re-armed: " + why);
        }
#endif

        // ---- ammo (survivors: decision D3; raiders: M10-D2) ----

        /// <summary>
        /// PostInit POSTFIX: a body's starting ammo, once per body. Its gun's basic rounds go into the bag (ScAmmo.AddRounds:
        /// the store vanilla makes a bow's arrow from; V4 saves it with the NPC). The cvar is saved with the entity, so a
        /// reload never refills.
        /// A survivor gets XnpcSpawnAmmo (XnpcSpawnArrows for a bow or crossbow), but only a genuinely new one (a wild spawn,
        /// a radio contact's or a console spawn's body): a body the community re-creates for somebody it knows (ScSpawn - a
        /// call-back, a stand-in, a runner's fresh body) gets the rounds their record says they carry instead
        /// (ScAmmo.RestoreRecorded; the round 2 review's P1), so re-creating a member never makes ammo; the stockpile tops
        /// members up later (ScAmmo).
        /// A raider gets RaiderSpawnAmmo / RaiderSpawnArrows and nothing ever again (M10-D2): ScAmmo's resupply only walks
        /// members. Server only: the bag is the server's. A raider's kill XP bonus is written here too (SetRaiderXp).
        /// With Locked &amp; Loaded (M11, ArmMagazines) a gun that takes magazines gets its class tier's loaded magazines
        /// instead of either loose stack; and every body - new, re-created or loaded from the save - then has the loose
        /// rounds of its gun's ammo in its bag loaded into its magazines (ScAmmo.LoadLoose).
        /// </summary>
        public static void AfterPostInit(EntityAlive e)
        {
            try
            {
                if (e == null || !ScXnpc.IsBody(e) || !ScCommunity.IsHost || e.Buffs == null) return;
                // round ar1 (review): the worn armor share first, in its own try, so nothing below can skip it
                try { SetArmorResist(e, ScXnpc.IsRaider(e)); }
                catch (Exception ex) { ScLog.Once("loadout-armor", ex); }
                // a runner coming back from its snapshot: ScRunners puts the snapshot's bag back right after this, so what
                // would go into the bag here waits for AfterRunnerRestore (the re-check's R1)
                bool runnerRestore = ScRunners.Restoring;
                // saved while bandaging: the item back into its inventory, the weapon back into the hand (re-check)
                ScMedic.FixLoadedHand(e);
#if SC_V34
                KitOutOfHand(e);                         // round 29a (J29): saved mid-job holding a work-kit tool: the pair's melee instead
#endif
                // the gun it held when it was saved (review F1, X13): before the window move and the arming, so their
                // guards see the real gun (each unloads a loose-loaded gun before magazines arrive)
                ScAmmo.RestoreHeldGun(e, runnerRestore);
                // X18: a survivor saved before the magazine fix still carries 0-XNPCCore's banked rounds for her gun, and
                // that entry would be re-injected as a phantom magazine on her next weapon change. Drop it once per body
                // while Locked & Loaded owns her magazines.
                // BOTH weapons of the pair, not just the one in her hand: the table is keyed per weapon type, and a body
                // very often loads holding its MELEE weapon (KitOutOfHand, ScMedic.FixLoadedHand, the overwhelmed rule),
                // which would leave the gun's stale entry in place - the one case that matters.
                if (ScMags.Active && e.Buffs != null && e.Buffs.GetCustomVar(X18CleanedCvar) < 0.5f)
                {
                    // ONCE per body, marked by a saved cvar. Running it on every load wiped the very entries X18 now
                    // deliberately leaves with 0-XNPCCore (a gun's rounds that Locked & Loaded has not seated, which
                    // nobody else would bank) - turning the ammo-loss fix back into a slower ammo loss.
                    ClearStaleMagTables(e);
                    e.Buffs.SetCustomVar(X18CleanedCvar, 1f);
                }
#if SC_V34
                ScArms.SyncOrderPref(e);                 // round nc1 (D4): an older weapon order of SC's gets 0-XNPCCore's preference too
#endif
                ApplyWeaponMods(e);                      // rounds n05/n08: attachments on the pair, after SCore's toolbelt fill
                for (int i = 0; e.inventory != null && i < e.inventory.SlotCount; i++) ScDress.WantWeapon(e.inventory.GetItem(i).itemValue);      // round NB1: the model of the one in her hand; the pair's other one is asked for as it is drawn
                bool raider = ScXnpc.IsRaider(e);
                if (raider) SetRaiderXp(e);              // every PostInit, before the seeded raider returns below
                if (runnerRestore) return;               // the rest: AfterRunnerRestore, on the bag the runner keeps
                ScAmmo.MoveWindowAmmoToBag(e);           // a no-op without a window (raiders never have one)
#if SC_V34
                // round R1: a bandit raider's ammo is 0-XNPCCore's spawn grant (ScBandits seeds a weapon SC set itself)
                if (raider && ScXnpc.IsBanditRaiderClass(e.entityClass)) { ScBandits.AfterPostInit(e); ScAmmo.LoadLoose(e); return; }
#endif
                SeedAmmo(e, raider);
                ScAmmo.LoadLoose(e);                     // once at load (M11): loose rounds of a magazine gun into its magazines
            }
            catch (Exception ex)
            {
                ScLog.Once("loadout-seed-ammo", ex);
            }
        }

        /// <summary>
        /// ScRunners, right after it has put a re-created runner's snapshot bag back (the re-check's R1): the part of
        /// AfterPostInit that works on the bag runs now, on the bag the runner keeps - the saved gun's loose fallback, the
        /// window move (ammo and magazines), the starting ammo (a snapshot's body is seeded already) and the loose rounds
        /// into magazines. Nothing went into the bag that was thrown away, so nothing is lost or done twice.
        /// </summary>
        public static void AfterRunnerRestore(EntityAlive e)
        {
            try
            {
                if (e == null || !ScXnpc.IsBody(e) || !ScCommunity.IsHost || e.Buffs == null) return;
                ScAmmo.FlushDeferredLoose(e);
                ScAmmo.MoveWindowAmmoToBag(e);
#if SC_V34
                if (!ScXnpc.IsBanditRaider(e))           // round R1: never a starting stack of SC's for a bandit raider
#endif
                SeedAmmo(e, ScXnpc.IsRaider(e));
                ScAmmo.LoadLoose(e);
            }
            catch (Exception ex)
            {
                ScLog.Once("loadout-runner-restore", ex);
            }
        }

        /// <summary>AfterPostInit's starting ammo: the record for a re-created survivor, else once per body its magazines or its loose stack.</summary>
        private static void SeedAmmo(EntityAlive e, bool raider)
        {
            if (!raider && ScAmmo.RestoreRecorded(e)) return;
            if (e.Buffs.GetCustomVar(AmmoSeededCvar) > 0f) return;
            Loadout l = Current(e);
            Weapon r = l != null ? Find(l.Ranged) : null;
            if (r == null) return;
            ItemClass gun = ItemClass.GetItemClass(r.Item, true);
            if (ScMags.Active && ArmMagazines(e, gun, raider)) return;
            string ammo = AmmoOf(gun);
            bool bow = r.Family == "bow";
            int n = raider ? (bow ? ScConfig.RaiderSpawnArrows : ScConfig.RaiderSpawnAmmo) : (bow ? ScConfig.XnpcSpawnArrows : ScConfig.XnpcSpawnAmmo);
            if (ammo == null || n <= 0) return;
            ItemValue iv = ItemClass.GetItem(ammo, true);
            if (iv == null || iv.IsEmpty()) return;
            // marked only now: a body that had nothing to seed yet (no ranged weapon) is not marked for life
            e.Buffs.SetCustomVar(AmmoSeededCvar, 1f);
            ScAmmo.AddRounds(e, iv, n);    // the bag: the store a bow can shoot from (see ScAmmo.AddRounds)
            ScAmmo.NoteSeeded(raider);
            ScLog.Verbose("starting ammo for " + (raider ? "raider " : "") + ScCommunity.DisplayName(e) + " (id " + e.entityId + "): " + n + " " + ammo + " for " + r.Token);
        }

        /// <summary>
        /// M11, the user's decision 1: with Locked &amp; Loaded a new survivor's or raider's gun that takes magazines gets the
        /// tier's loaded magazines of its basic ammo (NpcMagazines.Arm; tier = the class's T1..T3) and no loose stack. False
        /// - the loose stack then - when L&amp;L hands out nothing: a bow or crossbow, a gun it has no magazines for, one with
        /// only twin magazines. Marked with the same AmmoSeededCvar as the stack, so a saved body is never armed again; a
        /// body that already reloads the gun by magazine is marked and gets nothing more.
        /// Runs here, inside PostInit, which is before 0-XNPCCore's first reload of the gun: that is its controller's
        /// preload ([SDCS-READY] event=preload), a tick of AvatarSdcsNpcController.Update once the body is in the world,
        /// and a body's PostInit runs inside EntityFactory before it is spawned. A gun that already holds rounds would be
        /// taken by L&amp;L for a found gun with a seated magazine - one magazine more than the tier - so its rounds go back
        /// to the bag first (ScAmmo.UnloadHeld; LoadLoose loads them afterwards). A guard rather than a path seen today: a
        /// new body holds its melee weapon here, SCore's copies of the gun are fresh items with no rounds, a body loaded from
        /// the save (its held gun put back by RestoreHeldGun) is marked already, and sc loadout's re-arm puts a fresh gun in
        /// the hand before it gets here.
        /// </summary>
        private static bool ArmMagazines(EntityAlive e, ItemClass gun, bool raider)
        {
            if (gun == null) return false;
            // the review's F3: a body that already reloads this gun by magazine (sc loadout setting the same gun again,
            // magazines handed over) is armed - no second tier set made from nothing
            if (ScMags.Carries(e, ScMags.GunValue(e, gun)))
            {
                e.Buffs.SetCustomVar(AmmoSeededCvar, 1f);
                return true;
            }
            ScAmmo.UnloadHeld(e, gun, "armed with magazines");
            int tier = ScMags.TierOf(e);
            int given = ScMags.Arm(e, gun.GetItemName(), tier);
            if (given <= 0) return false;
            e.Buffs.SetCustomVar(AmmoSeededCvar, 1f);
            ScAmmo.NoteArmed(raider, given);
            ScLog.Verbose("starting magazines for " + (raider ? "raider " : "") + ScCommunity.DisplayName(e) + " (id " + e.entityId + "): tier " + tier
                          + ", " + given + " round(s) for " + gun.GetItemName() + " (Locked & Loaded)");
            return true;
        }

        // ---- kill XP (raiders, design 2.9) ----

        /// <summary>
        /// The kill XP bonus a raider's pair earns (design 2.9), as the perc_add on its class's ExperienceGain (600): the
        /// old raiders paid 600 for a melee weapon and 800-1400 for a gun, so the ranged weapon decides it - a bow or
        /// crossbow +33% at tier 0, +67% above; a firearm +50% / +100% / +133% at tier 0 / 1 / 2 (900, 1200, 1398 XP; an IZY
        /// gun with bands= at the band it is likeliest at, Weapon.Level); no
        /// ranged weapon 0. The lead does not count: a melee-lead raider still takes its gun for a target out of reach.
        /// Fixed by the pair, which is fixed per raider (seeded, saved), so the same raider is always worth the same.
        /// </summary>
        private static float RaiderXpBonus(Weapon ranged)
        {
            if (ranged == null || !ranged.Ranged) return 0f;
            int level = ranged.Level;  // a banded IZY gun counts at the band it is likeliest at
            if (ranged.Family == "bow") return level <= 0 ? 0.33f : 0.67f;
            if (ranged.Family == "firearm") return level <= 0 ? 0.5f : level == 1 ? 1f : 1.33f;
            return 0f;
        }

        /// <summary>Round ar1: the body's worn armor share (ArmorResistCvar) from the config; removed when 0.</summary>
        public static void SetArmorResist(EntityAlive e, bool raider)
        {
            if (e == null || e.Buffs == null) return;
            float v = raider ? ScConfig.RaiderArmorResist : ScConfig.SurvivorArmorResist;
            if (v != 0f)
            {
                if (e.Buffs.GetCustomVar(ArmorResistCvar) != v) e.Buffs.SetCustomVar(ArmorResistCvar, v);
            }
            else if (e.Buffs.HasCustomVar(ArmorResistCvar)) e.Buffs.RemoveCustomVar(ArmorResistCvar);
            ScClassic.SetResist(e, ScLooks.Get(e));              // round CC1: garments protect less, a bonus makes up for it
        }

        /// <summary>
        /// Writes a raider's kill XP bonus from its current pair (RaiderXpCvar; removed when it is 0). Host: the cvar is
        /// saved with the entity, and a client's copy gets it with the entity's spawn data (EntityAliveSDXV4.Write carries
        /// its buffs and cvars), which is what a bleed-out kill paid on that client reads.
        /// </summary>
        public static void SetRaiderXp(EntityAlive e)
        {
            if (e == null || e.Buffs == null) return;
            Loadout l = Current(e);
            float bonus = RaiderXpBonus(l != null ? Find(l.Ranged) : null);
            if (bonus > 0f) e.Buffs.SetCustomVar(RaiderXpCvar, bonus, false);
            else if (e.Buffs.HasCustomVar(RaiderXpCvar)) e.Buffs.RemoveCustomVar(RaiderXpCvar);
        }

        /// <summary>
        /// What killing this NPC pays the killer before party and difficulty scaling: its class's ExperienceGain through
        /// the ExperienceGain passive evaluated on it - exactly EntityPlayer.AddKillXP's first two lines. For sc raiders.
        /// </summary>
        public static int KillXp(EntityAlive e)
        {
            EntityClass ec;
            if (e == null || !EntityClass.list.TryGetValue(e.entityClass, out ec) || ec == null) return 0;
            ItemValue held = e.inventory != null ? e.inventory.holdingItemItemValue : null;
            return (int)EffectManager.GetValue(PassiveEffects.ExperienceGain, held, ec.ExperienceValue, e);
        }

        // ---- live NPCs (console; XNPC's melee choice) ----

        /// <summary>The pair a live NPC carries (null for anything that is not one of the managed survivor or raider classes).</summary>
        public static Loadout Current(EntityAlive e)
        {
            if (e == null) return null;
            string cls = ScCommunity.ClassName(e);
            if (!IsBodyClass(cls)) return null;
#if SC_V34
            // round R1: a bandit raider's one weapon (rolled, or about to be: ScBandits.Weapon) as a pair - a gun or bow with
            // the kit melee beside it, or a melee weapon alone
            if (ScXnpc.IsBanditRaiderClass(e.entityClass))
            {
                Loadout b = ScBandits.Current(e);
                if (b == null) return null;
                Validate(b, true);
                return b.Ranged != null || b.Melee != null ? b : null;
            }
#endif
            Loadout l = FromCvars(e);
            if (l == null) return null;
            Validate(l, ScXnpc.IsRaiderClass(cls));
            return l;
        }
#if SC_V34

        /// <summary>Round R1: SC's item hash (the loadout cvars' and ScBandits' index guard).</summary>
        internal static float HashOf(string token) { return Hash(token); }

        /// <summary>Round R1: melee, bow or firearm - the catalogue's family, else from the item itself; null for no weapon.</summary>
        internal static string FamilyOf(string item)
        {
            Weapon w = Find(item);
            return w != null ? w.Family : FamilyOfItem(item);
        }

        /// <summary>
        /// Round E2 + W2: the optional pack a catalog weapon comes from, for sc loadout sim's raider list count:
        /// "EFTX" (a pack=EFTX row), "WotA" (a Weapons of the Apocalypse row, WotaTier), else null (IZY Classic's guns
        /// are counted by their IZY prefix).
        /// </summary>
        internal static string PackOf(string item)
        {
            Weapon w = Find(item);
            if (IsEftx(w)) return "EFTX";
            return WotaTier(w) >= 0 ? "WotA" : null;
        }
#endif

        /// <summary>
        /// The melee weapon of a managed body's pair while it can still hold it (SCore's FindWeapon: it is on its item
        /// list), else null. XNPC's own melee choice (X6) asks this, so its close-range swap and dry-gun failover always
        /// reach for the pair's melee weapon.
        /// </summary>
        public static string XnpcMelee(EntityAlive e)
        {
            EntityAliveSDXV4 v = e as EntityAliveSDXV4;
            if (v == null || !ScXnpc.IsBody(e)) return null;
#if SC_V34
            if (ScXnpc.IsBanditRaider(e)) return null;     // round R1: 0-XNPCCore's own choice, the first melee item it carries (the kit)
#endif
            Loadout l = Current(e);
            if (l == null || l.Melee == null) return null;
            return v.FindWeapon(l.Melee) ? l.Melee : null;
        }

        /// <summary>
        /// Gives a live NPC a new pair (either half may be null: kept; a raider's change may carry a new Lead, which then
        /// puts that weapon in its hand). Refills its slots and re-equips the same kind. freshAmmo: a body given a new gun
        /// also gets a new starting stack - or its tier's magazines (M11) - for it (the console's sc loadout; a raider gets
        /// the raider amounts); false for a weapon the player handed over (ScArms: its ammo is what the player gives, or a
        /// resupply at home).
        /// </summary>
        public static bool Set(EntityAlive e, Loadout change, out string why, bool freshAmmo = true)
        {
            why = null;
            string cls = ScCommunity.ClassName(e);
            if (!IsBodyClass(cls)) { why = "not one of the community's 0-XNPCCore survivors or SC's raiders"; return false; }
            if (ScMedic.IsUsing(e.entityId)) { why = "busy using a medical item"; return false; }
            if (!ScNpc.IsV4(e)) { why = cls + " is not an EntityAliveSDXV4"; return false; }
            // round MILi (the review's M2): the intro's launcher gun goes to the stranded soldier alone
            if (!ScMilIntro.IsSoldierBody(e) && (IntroOnlyToken(change.Ranged) || IntroOnlyToken(change.Melee)))
            {
                why = (IntroOnlyToken(change.Ranged) ? change.Ranged : change.Melee) + " carries a launcher: only the military intro's soldier carries it";
                return false;
            }
#if SC_V34
            // round R1: a bandit raider carries one weapon from its class's list, no pair and no lead
            if (ScXnpc.IsBanditRaiderClass(e.entityClass))
            {
                if (change.Lead != Loadout.LeadNone) { why = "a raider on 0-XNPCCore's bandits has no lead weapon: it carries one weapon (and its kit melee)"; return false; }
                string item = change.HasRanged ? change.Ranged : change.Melee;
                if (item == null) { why = "name one weapon from its class's list"; return false; }
                sources[e.entityId] = "console";
                return ScBandits.SetWeapon(e, item, freshAmmo, out why);
            }
#endif
            bool raider = ScXnpc.IsRaiderClass(cls);
            Loadout l = Current(e) ?? ResolveXnpc(e, cls, null, raider);
            if (l == null) { why = "no weapons loaded for " + cls; return false; }
            Loadout was = l.Clone();
            l = l.Clone();
            if (change.Ranged != null) l.Ranged = change.Ranged;
            if (change.Melee != null) l.Melee = change.Melee;
            if (raider && change.Lead != Loadout.LeadNone) l.Lead = change.Lead;
            Validate(l, raider);
            if (l.Ranged == null || l.Melee == null) { why = "a pair needs a melee weapon and a ranged one (or none: melee-only)"; return false; }
            if (raider && !l.HasRanged)
            {
                if (change.Lead == Loadout.LeadRanged) { why = "a melee-only raider has nothing to lead with but its melee weapon"; return false; }
                l.Lead = Loadout.LeadMelee;
            }
            List<Weapon> order = XnpcOrder(l);
            // a new lead is put in the hand at once (a test from the console); otherwise the same kind as before. Round mt1 (review
            // fix G-M1): the kind in her selected slot while her hand is holstered (Voice Control's stow holds for the whole member
            // panel now) - the bare hand there read as melee, and a panel swap flipped a gun holder to her melee weapon
            bool heldRanged = l.HasRanged && (raider && change.Lead != Loadout.LeadNone ? change.Lead == Loadout.LeadRanged : ScSkills.HoldsRangedOrStowed(e));
            int before = e.itemsOnEnterGame.Count;
            WriteCvars(e, l);
            Remember(e, l, was);
            if (raider) SetRaiderXp(e);                          // a new ranged weapon changes what it is worth
            sources[e.entityId] = "console";
            if (Rewrite(e, cls, order)) Refill(e, before);
            Arm(e, heldRanged, out why);
            if (freshAmmo && change.HasRanged && ScXnpc.IsBody(e))
            {
                e.Buffs.RemoveCustomVar(AmmoSeededCvar);
                AfterPostInit(e);
            }
            return true;
        }

        /// <summary>
        /// A member's or prospect's new pair goes into its record too: the record outranks the cvars when the body is next
        /// built (FromRecord), and every body the community re-creates for them is armed from it (ScSpawn). Nothing for a
        /// raider or a stranger: neither has a record.
        /// </summary>
        private static void Remember(EntityAlive e, Loadout l, Loadout was)
        {
            bool changed = false;
            Member m = ScRegistry.GetMember(e.entityId);
            if (m != null) { m.Loadout = l.Clone(); changed = true; }
#if SC_V34
            // round GE1: a new weapon of hers gets her tier quality on record (at most 5) rather than the old seeded 1-6 - only
            // the half this change brings (NewHalves; review M3: the other half, a pre-wq1 member's seeded weapon included,
            // keeps whatever she has for it)
            if (m != null) RecordMissing(m, NewHalves(l, was), null);
#endif
            Prospect p = ScRegistry.GetProspect(e.entityId);
            if (p != null) { p.Loadout = l.Clone(); changed = true; }
            if (changed && ScRegistry.Loaded) ScRegistry.SaveAtomic();
        }

        /// <summary>
        /// Round GE1 (review M3): the halves of pair l that are new against was - each one that is the same (or was is null:
        /// all new) left out as null, so RecordMissing records a quality for a weapon the change brought, and nothing else.
        /// </summary>
        internal static Loadout NewHalves(Loadout l, Loadout was)
        {
            if (l == null || was == null) return l;
            return new Loadout(string.Equals(l.Ranged, was.Ranged, StringComparison.OrdinalIgnoreCase) ? null : l.Ranged,
                               string.Equals(l.Melee, was.Melee, StringComparison.OrdinalIgnoreCase) ? null : l.Melee);
        }

        /// <summary>X18's one-shot cleanup marker: set once the stale-table sweep has run for this body (a saved cvar).</summary>
        public const string X18CleanedCvar = "sc_x18_cleaned";

        /// <summary>
        /// Round n05/n08: the pair's weapons carry their attachment mods.
        ///
        /// WHY THIS IS NOT A ONE-TIME ROLL AT LOAD (round n08). Two engine facts defeat that:
        ///  - The weapon she holds is rebuilt from its NAME far more often than it is loaded. 0-XNPCCore's equip
        ///    (SdcsEquipByName) finds no gun copy in an SC survivor's window and calls SCore's UpdateWeapon(string),
        ///    which is literally ItemClass.GetItem(name) - a FRESH gun with no mods. Every close-range melee exit back
        ///    to the gun, every dry failover and the world-entry re-arm at each load does this. So mods put on at load
        ///    were gone on her first weapon swap, usually seconds into a fight.
        ///  - Every such fresh gun (and every itemsOnEnterGame entry) gets a random quality from the clock, and the
        ///    number of mod slots is Quality - 1. A roll made on one copy therefore did not fit the next.
        ///
        /// So the mods are a CANONICAL ordered list per (her record, the weapon type): rolled once onto a scratch copy
        /// at the highest quality, with the seed below, and cached. Any copy is then given as much of the front of that
        /// list as its own slots hold - here at load, and again after every 0-XNPCCore equip (Patches_Xnpc X16). The
        /// game fills slots front to back, and sideAttachment (the flashlight) is first in WeaponModTags, so whenever
        /// she rolled a flashlight it is in the first slot and survives on every copy with at least one slot.
        ///
        /// It only ever FILLS a copy that carries no mods. A copy that already has mods - the gun she was saved holding,
        /// or one the player modded and handed her - is left exactly as it is. (The round-n05 version copied a fresh,
        /// randomly-sized roll over every copy and could strip mods off the gun in her hand.)
        /// A quality-1 copy has no slots at all and stays bare; that is the engine, not this code.
        ///
        /// Round n12: none of this applies to a weapon she was HANDED (ScHanded). The random quality and the canonical roll
        /// would hand the player back a different item than the one given, so every copy of it - these, and the hand after
        /// every 0-XNPCCore equip (ModsAfterEquip) - is made that exact item instead (FillMods, ScHanded.Imprint).
        /// </summary>
        /// <param name="reconcile">Rebuild the held model when the hand changed - for a body already in the world (a loadout
        /// change, Refill). Not from PostInit: the body is still being set up there, and Arm puts the hand item in after.</param>
        public static void ApplyWeaponMods(EntityAlive e, bool reconcile = false)
        {
            try
            {
                if (e == null || e.inventory == null || e.itemsOnEnterGame == null) return;
                Loadout pair = Current(e);
                if (pair == null)
                {
                    if (CapCopies(e, false) && reconcile) ShowHand(e);      // round GE1 (review L5): no pair, still never a 6
                    return;
                }
                List<ItemStack> list = e.itemsOnEnterGame;
                for (int i = 0; i < list.Count; i++)
                {
                    ItemStack src = list[i];
                    if (src == null) continue;
                    StableQuality(e, pair, src.itemValue, false);             // round U1: her one quality for it, before the mods
                    FillMods(e, pair, src.itemValue);                         // what Arm clones into her hand
                    ScAmmoChoice.Apply(e, pair, src.itemValue);               // round U1: the ammo type the player chose
                }
                bool hand = false;
                ItemValue held = e.inventory.holdingItemItemValue;
                for (int s = 0; s < e.inventory.SlotCount; s++)
                {
                    ItemStack slot = e.inventory.GetItem(s);
                    if (slot == null) continue;
                    // the toolbelt copies (the death drop); the hand is one of them when she holds a toolbelt item
                    bool isHeld = ReferenceEquals(slot.itemValue, held);
                    bool changed = StableQuality(e, pair, slot.itemValue, isHeld) | FillMods(e, pair, slot.itemValue);
                    ScAmmoChoice.Apply(e, pair, slot.itemValue);
                    if (changed && isHeld) hand = true;
                }
                if (StableQuality(e, pair, held, true) | FillMods(e, pair, held)) hand = true;   // and the hand, if it is not a toolbelt slot
                ScAmmoChoice.Apply(e, pair, held);
                if (hand && reconcile) ShowHand(e);
            }
            catch (Exception ex) { ScLog.Once("weapon-mods-apply", ex); }
        }

        /// <summary>
        /// The hand's mods were changed in place: rebuild the held model (3.4 does so once the item value no longer matches
        /// the one it was built from, ItemInventoryData.NeedsRebuild - mid-switch Reconcile returns at once and the switch's
        /// own rebuild picks them up), then send the held item to clients, which built a bare gun from SCore's by-name
        /// broadcast. ForceHoldingWeaponUpdate is a no-op unless this is a server with a connection - the same pair of
        /// calls 0-XNPCCore makes after changing a held gun's mods.
        /// </summary>
        private static void ShowHand(EntityAlive e)
        {
            e.inventory.ReconcileHeldItem();
            e.ForceHoldingWeaponUpdate();
        }

        /// <summary>
        /// After 0-XNPCCore put a weapon in her hand (Patches_Xnpc X16's finalizer): that gun was rebuilt from its name
        /// with no mods, so give it its canonical ones again. A no-op for anything that is not one of her pair.
        /// Round U1: a work-kit tool a job put in her hand, and a pair weapon SC rolled for her (both rebuilt from their name,
        /// at a random quality), get her one quality for them (StableQuality, before the mods), so what she holds is what the
        /// member panel shows; and her gun the ammo type the player chose (ScAmmoChoice), while it is empty.
        /// </summary>
        public static void ModsAfterEquip(EntityAlive e)
        {
            try
            {
                if (e == null || e.inventory == null || !ScXnpc.IsBody(e)) return;
                Loadout pair = Current(e);
                if (pair == null)
                {
                    if (CapCopies(e, true)) ShowHand(e);                       // round GE1 (review L5): no pair, still never a 6
                    return;
                }
                ItemValue held = e.inventory.holdingItemItemValue;
                if (StableQuality(e, pair, held, true) | FillMods(e, pair, held)) ShowHand(e);
                ScAmmoChoice.Apply(e, pair, held);
            }
            catch (Exception ex) { ScLog.Once("weapon-mods-equip", ex); }
        }

        /// <summary>
        /// Round WW1 (the user's report, 2026-12-31: a guard's bow broke after some 200 arrows, they never fired again, and the
        /// "needs repair" sound played in the player's ears): the weapons of SC's people never wear out. Nobody can repair one for
        /// them, and what they carry is only a copy: an item a player handed over is kept apart as it was given (ScHanded) and comes
        /// back so. So every weapon in the hand or on the toolbelt is as new again once a second, a worn one from an older save too.
        /// Called for every body of SC's in place of 0-XNPCCore's wear tick (Patches_Xnpc X3, X4): its no-wear buff would stop
        /// work tools (a trait's wear=) as well, and those do wear: an axe, a pick, a shovel or a repair tool that is none of her pair is
        /// left as it is on the toolbelt, and in the hand while she is on a job with it. Without a job she fights with it
        /// (0-XNPCCore's AnyWeapon draws one from her pack), and it stays as new too. Armor: ScLooks.KeepArmorWear. Returns how many were worn.
        /// </summary>
        internal static int KeepWeaponsNew(EntityAlive e)
        {
            int n = 0;
            try
            {
                if (e == null || e.inventory == null) return 0;
                Loadout pair = null;
                if (Renew(e, e.inventory.holdingItemItemValue, true, ref pair)) n++;
                for (int s = 0; s < e.inventory.SlotCount; s++)
                {
                    ItemStack slot = e.inventory.GetItem(s);
                    if (slot != null && Renew(e, slot.itemValue, false, ref pair)) n++;
                }
            }
            catch (Exception ex) { ScLog.Once("weapons-as-new", ex); }
            return n;
        }

        /// <summary>One copy for KeepWeaponsNew; the pair is only looked up once something is worn.</summary>
        private static bool Renew(EntityAlive e, ItemValue iv, bool inHand, ref Loadout pair)
        {
            if (iv == null || iv.IsEmpty() || iv.UseTimes <= 0f) return false;
            ItemClass ic = iv.ItemClass;
            if (ic == null) return false;
            if (pair == null) pair = Current(e);
            if (!IsPairWeapon(pair, ic))
            {
                if (!QualityWeapon(iv)) return false;
                bool job = !inHand || UAI.UAITaskHarvestSdcs.HoldsJobTool(e.entityId) || UAI.UAITaskHarvestSdcs.HasActiveRun(e.entityId);
                if (job && ScMemberGear.IsWorkTool(ic, iv, e)) return false;
            }
            iv.UseTimes = 0f;
            return true;
        }

        /// <summary>Round U1: the stable quality per (her record, the item, kit or pair), rolled once per session (StableQualityOf).</summary>
        private static readonly Dictionary<long, int> stableQuality = new Dictionary<long, int>();
        /// <summary>Round U1: the seeds' salts - the kit's, and (the Fable review, finding 7) her rolled pair weapons'.</summary>
        private const int KitSalt = 0x4B17, PairSalt = 0x5041;

        /// <summary>
        /// Round U1 (the tool-quality bug: "whenever I take/swap a member's ranged weapon or melee weapon, every tool's quality
        /// gets re-rolled"): one copy of a MEMBER's work-kit tool or ROLLED pair weapon gets her one quality for that item,
        /// StableQualityOf - the same every time and every session. SCore never saves the toolbelt and rebuilds every copy at a
        /// random quality (its PostInit after every load, an equip by name), so without this the kit changed whenever her pair
        /// did or the game was loaded, and so did a pair weapon SC rolled for her (the Fable review of U1, finding 7).
        ///  - The kit: one of MemberWorkKit that is not one of her pair's weapons. The copy in her HAND only while it is the
        ///    kit's (IsKitOnly: finding 3) - a better tool you handed her, which a job put in her hand, keeps its own quality.
        ///  - A pair weapon: one SC rolled for her - never one she was handed (ScHanded: FillMods makes every copy that exact
        ///    item) or one in her inventory window (WindowHolds: the player's, as handed). Its mod slots are then Quality - 1 and
        ///    hold the front of her canonical list (Canonical, round n08), as FillMods would give a bare copy of that quality.
        /// Members here; anyone else: the tier quality (round GE1, TierQuality). Runs BEFORE FillMods on every copy (FillMods
        /// leaves a copy with mods alone, so its slots must be right first). Done in place. True when it changed.
        /// Round wq1: the quality is her recorded one for the item when there is one (Member.WeaponQuality: what the weapon
        /// really had when she joined, or a weapon handed to her since) - before wq1 a recruit's Q6 weapon came back at her
        /// seeded quality at the first load as a member. A member with none recorded keeps the seeded quality (StableQualityOf).
        /// Round GE1: everyone else SC arms (TierQuality) - prospects, strangers, enclave and band people, radio stand-ins,
        /// raiders - gets the tier quality now; a member's work-kit tool is capped at 5 (ScGearQuality.Cap).
        /// </summary>
        private static bool StableQuality(EntityAlive e, Loadout pair, ItemValue iv, bool held)
        {
#if SC_V34
            if (iv == null || iv.IsEmpty() || e == null) return false;
            ItemClass ic = iv.ItemClass;
            if (ic == null || !ic.HasQuality || ic is ItemClassModifier || ic.MaxCount > 1) return false;
            // round GE1 (review L4): no registry yet (a client's copy, the host before the load), nothing - as before GE1; a
            // member must never be taken for a stranger
            if (!ScRegistry.Loaded) return false;
            Member member = MemberOf(e);              // round FX10 (review N3): her own body under a new id too, before the re-key
            if (member == null) return TierQuality(e, pair, iv, ic);
            string name = ic.GetItemName();
            bool pairWeapon = IsPairWeapon(pair, ic);
            if (pairWeapon)
            {
                if (ScHanded.ForCopy(e, pair, iv.type) != null || WindowHolds(e, iv.type)) return false;
            }
            else if (!IsWorkKitItem(name) || (held && !IsKitOnly(e, name))) return false;
            // round wq1: the quality she really had for it (recorded when she joined, or handed since) before the seeded one.
            // Round wq1 (review, WQ1-m2): pair weapons only - a work-kit tool keeps the kit's seeded quality
            int q = pairWeapon ? RecordedQuality(member, name) : 0;
            if (q <= 0) q = StableQualityOf(e, iv.type, pairWeapon);
            return SetQuality(e, iv, ic, q, pairWeapon);
#else
            return false;
#endif
        }

        /// <summary>
        /// One copy to quality q, in place; its mod slots are then Quality - 1: a pair weapon's hold the front of the canonical
        /// list (Canonical), as FillMods would give a bare copy of that quality; anything else keeps its own mods as far as they
        /// fit. True when it changed.
        /// </summary>
        private static bool SetQuality(EntityAlive e, ItemValue iv, ItemClass ic, int q, bool pairWeapon)
        {
            if (iv.Quality == q) return false;
            iv.Quality = (ushort)q;
            int n = iv.CalcModSlotCount();
            ItemValue[] mods = iv.modifications;
            ItemValue[] to = n > 0 ? new ItemValue[n] : null;
            if (to != null)
            {
                ItemValue[] canon = pairWeapon ? Canonical(e, iv.type, ic) : null;
                if (pairWeapon)
                {
                    // her canonical attachments, as many as this quality has slots for (none rolled: bare)
                    for (int j = 0; canon != null && j < n && j < canon.Length; j++) to[j] = canon[j].Clone();
                }
                else if (mods != null) Array.Copy(mods, to, Math.Min(n, mods.Length));   // a kit tool's own mods, as far as they fit
            }
            iv.modifications = to;
            return true;
        }

        /// <summary>
        /// Round GE1 (the user, 2026-12-03: weapon quality follows the tier, as armor does; no NPC spawns with a quality 6 item):
        /// a copy of a quality item on any body SC arms that is not a member - a prospect, a stranger, an enclave or band person,
        /// a radio stand-in, a raider of any kind - gets the tier quality for it (TierQualityOf: WeaponQualityByTier by the
        /// class's tier, T1 1-2, T2 2-4, T3 3-5, never above 5), seeded from who carries it (QualityWho) and the item, so a body
        /// re-created for a prospect, an enclave or a band person, and a raider loaded from the save, keep theirs. Before GE1
        /// these copies came at vanilla's random 1-6, a new one at every rebuild. A copy in the inventory window (WindowHolds: the
        /// player gave it) is left alone, and so is a weapon handed to a member's stand-in (ScHanded.ForCopy: FillMods makes the
        /// copy that exact item). Then its attachments above 5 come in at 5 (CapAttachments: a copy from before GE1 whose
        /// quality already matched kept its old ones). Host only. True when it changed.
        /// </summary>
        private static bool TierQuality(EntityAlive e, Loadout pair, ItemValue iv, ItemClass ic)
        {
#if SC_V34
            if (!ScCommunity.IsHost || !ScXnpc.IsBody(e) || WindowHolds(e, iv.type)) return false;
            if (ScHanded.ForCopy(e, pair, iv.type) != null) return false;
            bool changed = SetQuality(e, iv, ic, TierQualityOf(e, iv.type), IsPairWeapon(pair, ic));
            return CapAttachments(iv, ScCommunity.ClassName(e) + " " + e.entityId) | changed;
#else
            return false;
#endif
        }

        /// <summary>
        /// Round GE1: this body's tier quality for an item type (ScGearQuality.Weapon, the class's tier). A member's stand-in
        /// (review L6) carries the member's recorded quality for it where there is one, as the member's own body does.
        /// </summary>
        internal static int TierQualityOf(EntityAlive e, int type)
        {
#if SC_V34
            Member si = StandInMember(e);
            ItemClass ic = si != null ? ItemClass.GetForId(type) : null;
            int rq = ic != null ? RecordedQuality(si, ic.GetItemName()) : 0;
            if (rq > 0) return rq;
#endif
            string cls = ScCommunity.ClassName(e);
            return ScGearQuality.Weapon(QualityWho(e), type, TierCap(cls), cls + " " + e.entityId);
        }

        /// <summary>Round GE1 (review L6): a radio or garrison stand-in's member (its sc_standin cvar), else null.</summary>
        private static Member StandInMember(EntityAlive e)
        {
            if (e == null || e.Buffs == null || !ScRegistry.Loaded || !e.Buffs.HasCustomVar(ScRadio.StandInCvar)) return null;
            return ScRegistry.GetMember((int)e.Buffs.GetCustomVar(ScRadio.StandInCvar));
        }

        /// <summary>
        /// Round GE1: who a body's tier quality and attachments belong to - ModWho's member or prospect record; a member's
        /// stand-in: that member (review L6); else an enclave or a band person's own record (enclave and band bodies are made
        /// again with a new entity id at each visit and load, so the entity id would give them a new quality each time;
        /// EnclaveWho, BandWho - known from their Dress on, which tiers the body again, TierAsPerson); else the body's entity id
        /// (a stranger or raider the world saves keeps it).
        /// Round FX10 (review N1-N3): a member's is her join's seed when she has one (Member.QualitySeed: what her body showed
        /// when she joined - an enclave or band person's EnclaveWho or BandWho - so a recruit keeps the attachments the player
        /// saw, and keeps them over a re-key; KeepSeed), else her body's id (her record's: a member is keyed by it); her own
        /// body under a new id is hers already at PostInit (MemberOf). A person's or a stand-in's body is theirs from its
        /// PostInit too (PendingWho, before the Dress or the cvar), so the copies PostInit fills carry the same list as every
        /// later visit. The prospect comes after the person now: a prospect's id is her body's entity id (DialogOps,
        /// ScEnclaveDeals), so an enclave person on a favor kept the entity id's list until FX10, not the person's.
        /// </summary>
        internal static int QualityWho(EntityAlive e)
        {
            Member m = MemberOf(e);
            if (m != null) return m.QualitySeed ?? e.entityId;
#if SC_V34
            Member si = StandInMember(e);
            if (si != null) return MemberWho(si);
            EncPerson ep = ScEnclavePeople.PersonOf(e);
            if (ep != null) return EnclaveWho(ep);
            BandPerson bp = ScBands.PersonOf(e);
            if (bp != null) return BandWho(bp);
#endif
            if (initWho != null && ReferenceEquals(e, initBody)) return initWho.Value;   // round FX10 (review N1)
            Prospect p = ScRegistry.GetProspect(e.entityId);
            if (p != null) return p.Id;
            return e.entityId;
        }

        /// <summary>Round FX10 (review N2): a member's quality seed - her join's (Member.QualitySeed), else her id.</summary>
        internal static int MemberWho(Member m)
        {
            return m.QualitySeed ?? m.Id;
        }
#if SC_V34

        /// <summary>Round GE1: an enclave person's quality seed (QualityWho): their enclave's and own id, with a salt.</summary>
        internal static int EnclaveWho(EncPerson p) { return EnclaveWho(p.EnclaveId, p.Id); }

        /// <summary>Round FX10: EnclaveWho by the ids (a first body's, made before its person's record:
        /// ScEnclavePeople).</summary>
        internal static int EnclaveWho(int enclaveId, int personId)
        {
            unchecked { return (int)ScGearQuality.Seed(enclaveId, personId, 0x454E4350u); }
        }

        /// <summary>Round GE1: a band person's quality seed (QualityWho): their band's and their own id, with a salt.</summary>
        internal static int BandWho(BandPerson p) { return BandWho(p.BandId, p.Id); }

        /// <summary>Round FX10: BandWho by the ids (a first body's, made before its person's record: ScBands).</summary>
        internal static int BandWho(int bandId, int personId)
        {
            unchecked { return (int)ScGearQuality.Seed(bandId, personId, 0x42414E44u); }
        }
#endif

        /// <summary>
        /// Round U1: her quality for this item, 1 to 6: 1 + a RandomRange(0, 6) seeded from ModSeed (her record's id and the
        /// item's type, so a body SC re-creates for her gets the same) and a salt of its own - the kit's, or the pair's (neither
        /// the weapon mods' roll). Cached for the session; ResetModCache drops it with the canonical mods.
        /// </summary>
        private static int StableQualityOf(EntityAlive e, int type, bool pairWeapon)
        {
            long key = ((long)ModWho(e) << 32) | (uint)((type & 0x3FFFFFFF) << 1) | (pairWeapon ? 1u : 0u);
            int q;
            if (stableQuality.TryGetValue(key, out q)) return q;
            GameRandom rnd = null;
            q = 1;
            try
            {
                unchecked { rnd = GameRandomManager.Instance.CreateGameRandom(ModSeed(ModWho(e), type) * 7919 + (pairWeapon ? PairSalt : KitSalt)); }
                q = 1 + rnd.RandomRange(0, 6);
            }
            catch (Exception ex) { ScLog.Once("stable-quality", ex); }
            finally { if (rnd != null) GameRandomManager.Instance.FreeGameRandom(rnd); }
            q = Math.Max(1, Math.Min(6, q));
            // round GE1: a work-kit tool never comes in at 6 (the kit is not stored: only the seeded 6s become 5s); a pair
            // weapon's seeded quality is left as it was - only a member from before wq1 with nothing recorded still reads it
            if (!pairWeapon) q = ScGearQuality.Cap(q, "work-kit tool", "member " + ModWho(e));
            stableQuality[key] = q;
            return q;
        }
#if SC_V34

        // ------------------------------------------------------------------ round wq1: the quality a member really has ----

        /// <summary>
        /// Round wq1 (2026-11-28, the user: a hire's Q6 crossbow came back Q1 at the first load after he joined): her recorded
        /// quality for this item (Member.WeaponQuality), 1 to 6, or 0 when none is recorded - then StableQuality keeps the seeded
        /// one (StableQualityOf), as every member from before wq1 does.
        /// </summary>
        internal static int RecordedQuality(Member m, string item)
        {
            int q;
            if (m == null || m.WeaponQuality == null || string.IsNullOrEmpty(item) || !m.WeaponQuality.TryGetValue(item, out q)) return 0;
            return q >= 1 && q <= 6 ? q : 0;
        }

        /// <summary>Round wq1: one item's quality into her record (1 to 6; anything else is ignored). True when it changed.</summary>
        internal static bool RecordQuality(Member m, string item, int quality)
        {
            if (m == null || string.IsNullOrEmpty(item) || quality < 1 || quality > 6) return false;
            // round wq1 (review, WQ1-n2): case-insensitive, as IsPairWeapon and ScArms compare a pair token with an item name
            if (m.WeaponQuality == null) m.WeaponQuality = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int was;
            if (m.WeaponQuality.TryGetValue(item, out was) && was == quality) return false;
            m.WeaponQuality[item] = quality;
            return true;
        }

        /// <summary>A weapon whose quality is one item's own: a quality item, one to a stack, not a mod.</summary>
        private static bool QualityWeapon(ItemValue iv)
        {
            ItemClass ic = iv != null && !iv.IsEmpty() ? iv.ItemClass : null;
            return ic != null && ic.HasQuality && !(ic is ItemClassModifier) && ic.MaxCount <= 1;
        }

        /// <summary>
        /// Round wq1: the copy of this weapon that says what quality she has for it - the one in her hand, else the one in her
        /// inventory window (0-XNPCCore equips by cloning it), else the first in her toolbelt, else in her bag; null when she
        /// carries none.
        /// </summary>
        internal static ItemValue CopyOf(EntityAlive e, string item, ItemValue held)      // round IN3: internal (ScInfluenceGear reads her pair weapon's quality)
        {
            if (string.IsNullOrEmpty(item)) return null;
            ItemClass ic = ItemClass.GetItemClass(item, true);
            if (ic == null) return null;
            int type = ic.Id;
            if (held != null && !held.IsEmpty() && held.type == type) return held;
            if (HarvestManager.Has(e.entityId))
            {
                ItemStack[] window = HarvestManager.GetOrCreate(e.entityId).items;
                if (window != null)
                    foreach (ItemStack s in window)
                        if (s != null && !s.IsEmpty() && s.itemValue != null && s.itemValue.type == type) return s.itemValue;
            }
            for (int i = 0; e.inventory != null && i < e.inventory.SlotCount; i++)
            {
                ItemStack s = e.inventory.GetItem(i);
                if (s != null && !s.IsEmpty() && s.itemValue != null && s.itemValue.type == type) return s.itemValue;
            }
            ItemStack[] bag = e.bag != null ? e.bag.ItemGrid.items : null;      // 3.4: the bag's grid (read only)
            if (bag != null)
                foreach (ItemStack s in bag)
                    if (s != null && !s.IsEmpty() && s.itemValue != null && s.itemValue.type == type) return s.itemValue;
            return null;
        }

        /// <summary>
        /// Round wq1, ScCommunity.Admit (a body becoming a member - a recruit, a hire who joins, an enclave person recruited or
        /// joining with their group) and, round wq1 (review, WQ1-m1), the group joins that walk a live body off as a husk
        /// (ScEncJoin.JoinArriving, the band join in ScBands): the quality of each of her pair weapons (CopyOf) and of the weapon
        /// in her hand into her record, so the copies SCore rebuilds after a load keep it (StableQuality) rather than taking the
        /// seeded one. A weapon she was handed as a member later records its own (ScHanded.RecordWeaponQuality). Needs no
        /// registry entry. Logged with DebugLogging. Host only.
        /// Round GE1 (the user: no NPC spawns with a quality 6 item; new joins at 5 at most): a copy SC gave her that reads 6 (a
        /// body from before GE1) is recorded as 5 and her copies follow; one in her inventory window (the player's) keeps its
        /// own. A pair weapon with no copy to read - no body (ScEncJoin.OnTheWay, a group's people on the way) or none carried -
        /// gets the tier quality of her class (RecordMissing), so no new member falls back to the old seeded 1-6.
        /// Qualities members already have recorded never change.
        /// </summary>
        public static void RecordQualities(Member m, EntityAlive e, int? who = null)
        {
            try
            {
                if (m == null || !ScRegistry.Loaded) return;
                Loadout pair = m.Loadout;
                var said = new List<string>();
                bool capped = false;
                if (e != null && e.inventory != null)
                {
                    ItemValue held = e.inventory.holdingItemItemValue;
                    pair = Current(e) ?? m.Loadout;
                    if (pair != null)
                        foreach (string item in new[] { pair.HasRanged ? pair.Ranged : null, pair.Melee })
                        {
                            ItemValue copy = CopyOf(e, item, held);
                            if (!QualityWeapon(copy)) continue;
                            string own = copy.ItemClass.GetItemName();      // round wq1 (review, WQ1-n2): the item's own name, as StableQuality looks it up
                            int q = JoinQuality(e, pair, copy, m);
                            if (q != copy.Quality) capped = true;
                            RecordQuality(m, own, q);
                            said.Add(own + " Q" + q);
                        }
                    // round wq1 (review, WQ1-m2): the weapon in her hand, but never a work-kit tool that is not one of her pair
                    // (the kit keeps its seeded quality)
                    if (QualityWeapon(held) && (IsPairWeapon(pair, held.ItemClass) || !IsWorkKitItem(held.ItemClass.GetItemName())))
                    {
                        string name = held.ItemClass.GetItemName();
                        int q = JoinQuality(e, pair, held, m);
                        if (q != held.Quality) capped = true;
                        if (RecordQuality(m, name, q)) said.Add(name + " Q" + q + " (in hand)");
                    }
                }
                RecordMissing(m, pair, said, who);
                if (said.Count > 0) ScLog.Verbose(m.Name + " (id " + m.Id + "): weapon qualities kept - " + string.Join(", ", said.ToArray()));
                if (capped) ApplyWeaponMods(e, true);      // round GE1: her copies to the capped record at once
            }
            catch (Exception ex) { ScLog.Once("weapon-quality-record", ex); }
        }

        /// <summary>
        /// Round GE1: the quality a joiner's copy is recorded at - its own when the player gave it (her inventory window, or a
        /// handed weapon), else at most 5 (ScGearQuality.Cap).
        /// </summary>
        private static int JoinQuality(EntityAlive e, Loadout pair, ItemValue copy, Member m)
        {
            if (WindowHolds(e, copy.type) || ScHanded.ForCopy(e, pair, copy.type) != null) return copy.Quality;
            return ScGearQuality.Cap(copy.Quality, "weapon at a join", m.Name);
        }

        /// <summary>
        /// Round GE1: each of the pair's weapons with no recorded quality yet gets her class's tier quality
        /// (ScGearQuality.Weapon, seeded from who: her record's id, or - review L2 - the seed her enclave or band body showed,
        /// EnclaveWho or BandWho, so a join without a body brings what the player saw), at most 5. Recorded ones are never
        /// touched; a half the pair leaves out (null) neither.
        /// </summary>
        internal static void RecordMissing(Member m, Loadout pair, List<string> said, int? who = null)
        {
            if (m == null || pair == null) return;
            int band = TierCap(m.Class);
            foreach (string item in new[] { pair.HasRanged ? pair.Ranged : null, pair.Melee })
            {
                ItemClass ic = string.IsNullOrEmpty(item) ? null : ItemClass.GetItemClass(item, true);
                if (ic == null || !ic.HasQuality || ic is ItemClassModifier || ic.MaxCount > 1) continue;
                string own = ic.GetItemName();
                if (RecordedQuality(m, own) > 0) continue;
                int q = ScGearQuality.Weapon(who ?? m.Id, ic.Id, band, m.Name);
                if (RecordQuality(m, own, q) && said != null) said.Add(own + " Q" + q + " (tier " + (band + 1) + ")");
            }
        }

        /// <summary>
        /// Round GE1: a bandit raider's bag copies (0-XNPCCore's gear-only applier, SC's seeding and sc loadout put its weapon
        /// there at vanilla's random 1-6, and SCore can draw the hand from them): each quality weapon gets the raider's tier
        /// quality and its attachments (TierQuality, FillMods), as the hand does after every equip (ModsAfterEquip). Host only.
        /// </summary>
        public static void TierBag(EntityAlive e)
        {
            try
            {
                if (e == null || e.bag == null || !ScCommunity.IsHost) return;
                Loadout pair = Current(e);
                ItemStack[] bag = e.bag.ItemGrid.items;          // 3.4: the bag's grid, its stacks changed in place
                for (int i = 0; bag != null && i < bag.Length; i++)
                {
                    ItemValue iv = bag[i] != null && !bag[i].IsEmpty() ? bag[i].itemValue : null;
                    if (!QualityWeapon(iv)) continue;
                    TierQuality(e, pair, iv, iv.ItemClass);
                    FillMods(e, pair, iv);
                }
            }
            catch (Exception ex) { ScLog.Once("ge1-bag-quality", ex); }
        }

        /// <summary>
        /// Round GE1: a body just tied to the record it is made for - an enclave or band person (ScEnclavePeople.Dress,
        /// ScBands.Dress), a member's body re-keyed to her (ScRunners.Rekey, ScEncJoin.Rekey; review M1), a member's radio or
        /// garrison stand-in once its sc_standin cvar is set (review L6). PostInit gave its copies a quality before that record
        /// was known, by the entity id (QualityWho, StableQuality): the record's now - the item list, the toolbelt, the hand
        /// (its model rebuilt if it changed) and a bandit raider's bag. Host only.
        /// </summary>
        public static void TierAsPerson(EntityAlive e)
        {
            if (e == null || !ScCommunity.IsHost || !ScXnpc.IsBody(e)) return;
            ApplyWeaponMods(e, true);
            if (ScXnpc.IsRaider(e) && ScXnpc.IsBanditRaiderClass(e.entityClass)) TierBag(e);
        }

        /// <summary>
        /// Round GE1 (review L5): each attachment on this copy above MaxSpawnQuality comes in at 5 (ScGearQuality.Cap) - a copy
        /// from before GE1 whose own quality already matched kept the ones it had. True when one changed.
        /// </summary>
        private static bool CapAttachments(ItemValue iv, string who)
        {
            ItemValue[] mods = iv != null ? iv.modifications : null;
            if (mods == null) return false;
            bool changed = false;
            for (int j = 0; j < mods.Length; j++)
            {
                ItemValue mod = mods[j];
                if (mod == null || mod.IsEmpty() || mod.Quality <= ScGearQuality.MaxSpawnQuality) continue;
                mod.Quality = (ushort)ScGearQuality.Cap(mod.Quality, "weapon attachment", who);
                changed = true;
            }
            return changed;
        }

        /// <summary>
        /// Round GE1 (review L5): a body SC arms with no pair to go by (Current is null) still never carries a 6: each quality
        /// weapon copy above 5 - in its hand, and unless handOnly on its item list and toolbelt - comes in at 5, and so do the
        /// attachments on them. A member's copies and the inventory window's (the player's) are left alone. Host only. True
        /// when the hand changed.
        /// </summary>
        private static bool CapCopies(EntityAlive e, bool handOnly)
        {
#if SC_V34
            if (e == null || e.inventory == null || !ScCommunity.IsHost || !ScXnpc.IsBody(e) || !ScRegistry.Loaded
                || ScRegistry.GetMember(e.entityId) != null) return false;
            string who = ScCommunity.ClassName(e) + " " + e.entityId;
            ItemValue held = e.inventory.holdingItemItemValue;
            bool hand = CapCopy(e, held, who);
            if (handOnly) return hand;
            if (e.itemsOnEnterGame != null)
                foreach (ItemStack src in e.itemsOnEnterGame)
                    if (src != null) CapCopy(e, src.itemValue, who);
            for (int i = 0; i < e.inventory.SlotCount; i++)
            {
                ItemStack slot = e.inventory.GetItem(i);
                if (slot != null && CapCopy(e, slot.itemValue, who) && ReferenceEquals(slot.itemValue, held)) hand = true;
            }
            return hand;
#else
            return false;
#endif
        }

        /// <summary>Round GE1 (review L5): one copy for CapCopies - its quality, then its attachments. True if changed.</summary>
        private static bool CapCopy(EntityAlive e, ItemValue iv, string who)
        {
            if (!QualityWeapon(iv) || WindowHolds(e, iv.type)) return false;
            bool changed = iv.Quality > ScGearQuality.MaxSpawnQuality
                           && SetQuality(e, iv, iv.ItemClass, ScGearQuality.Cap(iv.Quality, "weapon", who), false);
            return CapAttachments(iv, who) | changed;
        }

        /// <summary>
        /// Round GE1 (review L3): the quality a fresh copy of this item gets on this body, as its own copies come: a member's
        /// recorded quality for a pair weapon (as recorded), else her seeded one (StableQualityOf; a work-kit tool at most 5);
        /// anyone else SC arms, the tier quality (TierQualityOf). 0 when none applies (no registry, not the host, not a body SC
        /// arms). ScArms.CarriedCopy's fallback when her toolbelt holds no copy (it was vanilla's random 1-6).
        /// </summary>
        internal static int CopyQuality(EntityAlive e, ItemClass ic)
        {
#if SC_V34
            if (e == null || ic == null || !ic.HasQuality || !ScRegistry.Loaded || !ScCommunity.IsHost) return 0;
            Member m = ScRegistry.GetMember(e.entityId);
            if (m == null) return ScXnpc.IsBody(e) ? TierQualityOf(e, ic.Id) : 0;
            bool pairWeapon = IsPairWeapon(Current(e), ic);
            int q = pairWeapon ? RecordedQuality(m, ic.GetItemName()) : 0;
            return q > 0 ? q : StableQualityOf(e, ic.Id, pairWeapon);
#else
            return 0;
#endif
        }

        /// <summary>Round wq1: Member.WeaponQuality as the save writes it - "name:q,name:q" by name - or null when there is none.</summary>
        public static string EncodeQualities(Member m)
        {
            if (m == null || m.WeaponQuality == null || m.WeaponQuality.Count == 0) return null;
            var names = new List<string>(m.WeaponQuality.Keys);
            names.Sort(StringComparer.Ordinal);
            var sb = new StringBuilder();
            foreach (string n in names)
            {
                int q = m.WeaponQuality[n];
                if (q < 1 || q > 6 || n.IndexOf(',') >= 0 || n.IndexOf(':') >= 0) continue;
                if (sb.Length > 0) sb.Append(',');
                sb.Append(n).Append(':').Append(q.ToString(CultureInfo.InvariantCulture));
            }
            return sb.Length > 0 ? sb.ToString() : null;
        }

        /// <summary>Round wq1: a wq= line into Member.WeaponQuality (a pair that does not read is skipped).</summary>
        public static void ReadQualities(Member m, string val)
        {
            if (m == null || string.IsNullOrEmpty(val)) return;
            foreach (string part in val.Split(','))
            {
                int c = part.LastIndexOf(':');
                if (c <= 0) continue;
                int q;
                if (!int.TryParse(part.Substring(c + 1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out q)) continue;
                RecordQuality(m, part.Substring(0, c).Trim(), q);
            }
        }
#endif

        /// <summary>
        /// Gives one copy the front of the canonical list, if it is a pair weapon with free slots and no mods yet.
        /// True when it installed something.
        /// Round n12: a pair weapon she was HANDED (ScHanded: through the member inventory panel or the weapon menu) is not
        /// rolled at all - every copy is made that exact item (its quality, seed, mods and cosmetic mods; never its wear (round
        /// WW1) or its Meta, the copy's own rounds), whatever it carried before, as long as her window holds no copy of it (WindowHolds, below:
        /// 0-XNPCCore equips that window copy itself). True when what the model is built from changed.
        /// </summary>
        private static bool FillMods(EntityAlive e, Loadout pair, ItemValue iv)
        {
            if (iv == null || iv.IsEmpty()) return false;
#if SC_V34
            ItemValue exact = ScHanded.ForCopy(e, pair, iv.type);
            if (exact != null) return !WindowHolds(e, iv.type) && ScHanded.Imprint(iv, exact);
#endif
            if (iv.modifications == null || iv.ModificationCount <= 0) return false;
            ItemClass ic = iv.ItemClass;
            if (ic == null || ic is ItemClassModifier || ic.MaxCount > 1 || !IsPairWeapon(pair, ic)) return false;
            if (WindowHolds(e, iv.type)) return false;
            for (int j = 0; j < iv.modifications.Length; j++)                          // already carries mods: leave it be
                if (iv.modifications[j] != null && !iv.modifications[j].IsEmpty()) return false;
            ItemValue[] canon = Canonical(e, iv.type, ic);
            if (canon == null || canon.Length == 0) return false;
            int n = Math.Min(canon.Length, iv.modifications.Length);
            for (int j = 0; j < n; j++) iv.modifications[j] = canon[j].Clone();
            return n > 0;
        }

        /// <summary>
        /// Does her inventory window hold a copy of this weapon? Then the weapon is the player's, as handed, and is left
        /// alone - modded or bare. It also has to be: with a copy in the window, 0-XNPCCore equips by cloning THAT copy,
        /// and its SdcsGivenModsTick compares the hand's mods with the window copy's and re-equips on a mismatch - so
        /// filling the hand would cost a second equip on every draw and still never let the player keep it bare.
        /// (A MEMBER never keeps a handed gun in her window: ScArms.Keep moves it into her pair - since round n12 as the exact
        /// item, mods and all, ScHanded.)
        /// </summary>
        private static bool WindowHolds(EntityAlive e, int type)
        {
            // HarvestManager's container directly, as Handed reads it: it is the one 0-XNPCCore's SdcsStores.WindowContainer
            // returns, whereas ScNpc.Items answers the BAG for a body that does not use the window (SC's raiders).
            if (!HarvestManager.Has(e.entityId)) return false;
            ItemStack[] items = HarvestManager.GetOrCreate(e.entityId).items;
            if (items == null) return false;
            foreach (ItemStack s in items)
                if (s != null && !s.IsEmpty() && s.itemValue != null && s.itemValue.type == type) return true;
            return false;
        }

        /// <summary>The canonical mods per (person, weapon), cached for the session. An empty array is a valid answer: she rolled none.</summary>
        private static readonly Dictionary<long, ItemValue[]> canonical = new Dictionary<long, ItemValue[]>();

        /// <summary>
        /// The ordered mods this body's copy of this weapon carries: rolled once onto a scratch copy at the HIGHEST
        /// quality (so the list is as long as any copy could use), with vanilla's own ItemValue.createDefaultModItems as
        /// LootContainer does it, seeded from her record so it is the same list every session.
        /// The tags are item_modifiers.xml's modifier_tags (ScConfig.WeaponModTags); the game filters each by the
        /// weapon's own installable_tags and blocked_tags, so a gun from a weapon pack picks up whatever fits it.
        /// The seed is her RECORD's id, not WorldTimeBorn: a body SC re-creates gets a brand-new WorldTimeBorn.
        /// Round GE1: each attachment with a quality gets its slot's tier quality (ScGearQuality.Attachment, the body's class
        /// tier, never above 5) - the pick of mods itself is the same roll as before, now by QualityWho (review L1: the same as
        /// ModWho, except that an enclave or band person's and a stand-in's are their own, the same at every visit).
        /// </summary>
        private static ItemValue[] Canonical(EntityAlive e, int type, ItemClass ic)
        {
            bool raider = ScXnpc.IsRaider(e);
            float chance = raider ? ScConfig.RaiderWeaponModChance : ScConfig.SurvivorWeaponModChance;
            string[] tags = ScConfig.WeaponModTagList;
            if (chance <= 0f || tags.Length == 0) return null;
            int who = QualityWho(e);              // round GE1 (review L1): an enclave or band person's own, as their quality
            int seed = ModSeed(who, type);
            // Keyed on the person and the weapon separately, never on the seed: who * 31 + type collides (member 5 with
            // type T and member 6 with type T - 31), and a shared entry would put one weapon's mods on another - a
            // pistol's scope on a club - since FillMods installs the cached list without re-checking the tags.
            long key = ((long)who << 32) | ((long)(type & 0x7FFFFFFF) << 1) | (raider ? 1L : 0L);
            ItemValue[] hit;
            if (canonical.TryGetValue(key, out hit)) return hit;
            GameRandom rnd = null;
            ItemValue[] result = new ItemValue[0];
            try
            {
                var scratch = new ItemValue(type, 6, 6, false, null, 1f);          // the most slots this weapon can have
                if (scratch.modifications != null && scratch.ModificationCount > 0)
                {
                    rnd = GameRandomManager.Instance.CreateGameRandom(seed);
                    scratch.createDefaultModItems(ic, rnd, tags, chance);
                    var got = new List<ItemValue>();
                    string cls = ScCommunity.ClassName(e);
                    int band = TierCap(cls);
                    foreach (ItemValue m in scratch.modifications)
                    {
                        if (m == null || m.IsEmpty()) continue;
                        ItemValue c = m.Clone();
                        // round GE1: an attachment with a quality (37 of 3.4's mods have one, most change with it) came at
                        // vanilla's random 1-6, a new one each session; now its slot's tier quality, never above 5
                        ItemClass mc = c.ItemClass;
                        if (mc != null && mc.HasQuality) c.Quality = (ushort)ScGearQuality.Attachment(who, type, got.Count, c.type, band, cls + " " + e.entityId);
                        got.Add(c);
                    }
                    result = got.ToArray();
                }
            }
            catch (Exception ex) { ScLog.Once("weapon-mods", "weapon mods: " + ex.GetType().Name + ": " + ex.Message); result = null; }
            finally { if (rnd != null) GameRandomManager.Instance.FreeGameRandom(rnd); }
            if (result != null) canonical[key] = result;
            return result;
        }

        /// <summary>Drops the cached canonical lists (a new world, or the mod settings changed).</summary>
        public static void ResetModCache() { canonical.Clear(); stableQuality.Clear(); }

        /// <summary>
        /// X18's one-shot cleanup: drops 0-XNPCCore's banked rounds for BOTH of the pair's weapons, so a survivor saved
        /// before the fix cannot leak one more magazine from a stale table entry on her next weapon change.
        /// Only the ones Locked &amp; Loaded manages are touched; for anything else 0-XNPCCore's table is still the record
        /// of her rounds and dropping it would destroy them.
        /// </summary>
        private static void ClearStaleMagTables(EntityAlive e)
        {
            try
            {
                Loadout l = Current(e);
                if (l == null) return;
                for (int k = 0; k < 2; k++)
                {
                    Weapon w = Find(l.Of(k == 1));
                    if (w == null) continue;
                    ItemClass ic = ItemClass.GetItemClass(StackName(w.Item), true);
                    if (ic == null) continue;
                    var iv = new ItemValue { type = ic.Id };
                    if (ScMags.Carries(e, iv)) Patches_Xnpc.ClearMagTable(e, ic.Id);
                }
            }
            catch (Exception ex) { ScLog.Once("mag-table-cleanup", ex); }
        }

        /// <summary>Is this item one of the pair's two weapons? Keeps the mod roll off the work kit's tools and medical stock.</summary>
        private static bool IsPairWeapon(Loadout pair, ItemClass ic)
        {
            if (pair == null || ic == null) return false;
            string name = ic.GetItemName();
            for (int k = 0; k < 2; k++)
            {
                Weapon w = Find(pair.Of(k == 1));
                if (w != null && string.Equals(StackName(w.Item), name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>
        /// A seed that survives re-creation, from who (her record's id where there is one: ModWho, or QualityWho for the
        /// attachments) and the item type.
        /// </summary>
        private static int ModSeed(int who, int type)
        {
            unchecked { return who * 31 + type; }
        }

        /// <summary>Who the mods belong to: her record's id where there is one, else this body's entity id.</summary>
        private static int ModWho(EntityAlive e)
        {
            Member m = ScRegistry.GetMember(e.entityId);
            if (m != null) return m.Id;
            Prospect p = ScRegistry.GetProspect(e.entityId);
            return p != null ? p.Id : e.entityId;
        }

        /// <summary>
        /// SCore's EntityAlive.PostInit fill again (slots = itemsOnEnterGame), and empties the slots the old list used beyond it.
        /// Round U1 (the tool-quality bug: "whenever I take/swap a member's ranged weapon or melee weapon, every tool's quality
        /// gets re-rolled"): every copy the toolbelt already carries comes over by its TYPE - its quality, wear, mods and any
        /// rounds a stowed gun holds - into the slot its item now has (the list is [melee, ranged, kit...], and a melee-only
        /// member has no ranged entry, so the places shift). Only an item the toolbelt did not carry gets a new copy: its list
        /// entry's (the quality ScLoadout.Arm puts in her hand), not a new roll. The hand slot is left out both ways, as before.
        /// </summary>
        private static void Refill(EntityAlive e, int oldCount)
        {
            List<ItemStack> list = e.itemsOnEnterGame;
            var had = new Dictionary<int, ItemValue>();
            int hand = e.inventory.holdingItemIdx;
            for (int i = 0; i < e.inventory.SlotCount; i++)
            {
                if (i == hand) continue;
                ItemStack s = e.inventory.GetItem(i);
                if (s != null && !s.IsEmpty() && s.itemValue != null && !had.ContainsKey(s.itemValue.type)) had[s.itemValue.type] = s.itemValue.Clone();
            }
            for (int i = 0; i < list.Count; i++)
            {
                if (i == hand) continue;                                       // Arm puts the hand item back
                ItemStack st = list[i].Clone();
                ItemClass ic = ItemClass.GetForId(st.itemValue.type);
                if (ic == null) continue;
                ItemValue kept;
                if (ic.HasQuality) { if (had.TryGetValue(st.itemValue.type, out kept)) st.itemValue = kept; }
                else st.count = ic.Stacknumber.Value;
                e.inventory.SetItem(i, st);
            }
            for (int i = list.Count; i < oldCount; i++)
                if (i != e.inventory.holdingItemIdx) e.inventory.SetItem(i, ItemStack.Empty.Clone());
            ApplyWeaponMods(e, true);                  // round n08: the refilled copies are bare - a loadout change, the work kit
        }

        /// <summary>
        /// Puts the ranged or melee weapon of the pair in the hand, through SCore's own UpdateWeapon(ItemValue) (it records
        /// the weapon for the save, and skips the network broadcast of the string overload). On an XNPC body - every managed
        /// body - CurrentWeaponClass is left alone: XNPC's controller writes it (0 melee, 1 ranged) on every change of the
        /// held item. The SetWeaponClass fallback is for a managed class configured onto some other body.
        /// </summary>
        public static bool Arm(EntityAlive e, bool ranged, out string why)
        {
            why = null;
            if (e == null || e.inventory == null) { why = "no inventory"; return false; }
            if (ScMedic.IsUsing(e.entityId)) { why = "busy using a medical item"; return false; }
            Loadout l = Current(e);
            Weapon w = l != null ? Find(l.Of(ranged)) : null;
            if (w == null) { why = "no " + (ranged ? "ranged" : "melee") + " weapon in the pair"; return false; }
            ItemValue iv = null;
            foreach (ItemStack st in e.itemsOnEnterGame)
                if (st != null && st.itemValue != null && st.itemValue.ItemClass != null
                    && string.Equals(st.itemValue.ItemClass.GetItemName(), StackName(w.Item), StringComparison.OrdinalIgnoreCase)) { iv = st.itemValue.Clone(); break; }
#if SC_V34
            if (iv == null && ScXnpc.IsBanditRaider(e)) iv = ScBandits.Carried(e, w.Item);   // round R1: its rolled weapon is in the bag
#endif
            if (iv == null) { why = w.Item + " is not on the NPC's item list"; return false; }
            if (!ScNpc.UpdateWeapon(e, iv, true)) ScMedic.Hold(e, e.inventory.holdingItemIdx, iv, 1);
            if (!ScXnpc.IsBody(e)) SetWeaponClass(e);
            return true;
        }

        /// <summary>XNPCCore's WeaponUser2 buff, done now: 0 melee, 1 shortRange, 2 medRange, 3 longRange (the last tag wins).</summary>
        private static void SetWeaponClass(EntityAlive e)
        {
            ItemValue iv = e.inventory.holdingItemItemValue;
            ItemClass ic = iv != null && !iv.IsEmpty() ? iv.ItemClass : null;
            if (ic == null || e.Buffs == null) return;
            int v = -1;
            if (ic.HasAnyTags(FastTags<TagGroup.Global>.Parse("melee"))) v = 0;
            if (ic.HasAnyTags(FastTags<TagGroup.Global>.Parse("shortRange"))) v = 1;
            if (ic.HasAnyTags(FastTags<TagGroup.Global>.Parse("medRange"))) v = 2;
            if (ic.HasAnyTags(FastTags<TagGroup.Global>.Parse("longRange"))) v = 3;
            if (v >= 0) e.Buffs.SetCustomVar("CurrentWeaponClass", v, false);
        }

        /// <summary>Is this token a firearm (a gun, not a bow)?</summary>
        public static bool IsFirearm(string token)
        {
            Weapon w = Find(token);
            return w != null && w.Group == "firearm";
        }

        /// <summary>
        /// The pair's weapons as the body carries them (the toolbelt copies SCore made from itemsOnEnterGame at PostInit,
        /// quality 1-6; the hand slot's live copy), for the death drop (M10-D6). Empty when there is no pair.
        /// </summary>
        public static List<ItemValue> CarriedPair(EntityAlive e)
        {
            var list = new List<ItemValue>();
            Loadout l = Current(e);
            if (l == null || e.inventory == null) return list;
            foreach (string token in new[] { l.Melee, l.Ranged })
            {
                Weapon w = Find(token);
                if (w == null) continue;
                ItemClass ic = ItemClass.GetItemClass(w.Item, true);
                if (ic == null) continue;
                ItemValue found = null;
#if SC_V34
                ItemStack[] slots = e.inventory.ItemGrid.items;      // 3.4: the toolbelt's grid (read only; 10 slots on our bodies, Patches_Npc)
#else
                ItemStack[] slots = e.inventory.GetSlots();
#endif
                for (int i = 0; slots != null && i < slots.Length && found == null; i++)
                    if (slots[i] != null && !slots[i].IsEmpty() && slots[i].itemValue.type == ic.Id) found = slots[i].itemValue.Clone();
                if (found != null) list.Add(found);
            }
            return list;
        }

        // ---- console names ----

        /// <summary>The catalogue for the console: each vanilla item with its short name.</summary>
        public static List<string> Tokens()
        {
            var list = new List<string>();
            foreach (Weapon w in Catalogue()) list.Add(w.Alias.Length > 0 ? w.Token + " (" + w.Alias + ")" : w.Token);
            return list;
        }

        /// <summary>
        /// A weapon by what the console was given: the item ("meleeWpnClubT0WoodenClub"), its short name ("Club"), a family
        /// word (melee, bow, firearm), or a part of a name. Several matches are picked from at random when rnd is given, else
        /// refused as ambiguous.
        /// </summary>
        public static string MatchToken(string text, GameRandom rnd, out string why)
        {
            why = null;
            if (string.IsNullOrEmpty(text)) { why = "no weapon given"; return null; }
            string a = text.Trim();
            List<Weapon> cat = Catalogue();
            foreach (Weapon w in cat) if (string.Equals(w.Token, a, StringComparison.OrdinalIgnoreCase)) return w.Token;
            foreach (Weapon w in cat) if (w.Alias.Length > 0 && string.Equals(w.Alias, a, StringComparison.OrdinalIgnoreCase)) return w.Token;
            var hits = new List<Weapon>();
            string fam = a.ToLowerInvariant() == "gun" ? "firearm" : a.ToLowerInvariant();
            if (fam == "melee" || fam == "bow" || fam == "firearm")
            {
                foreach (Weapon w in cat) if (w.Family == fam) hits.Add(w);
            }
            else
            {
                foreach (Weapon w in cat)
                    if (w.Token.IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0 || (w.Alias.Length > 0 && w.Alias.IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0)) hits.Add(w);
            }
            if (hits.Count == 0) { why = "no weapon '" + text + "' (sc weapons lists them)"; return null; }
            if (hits.Count == 1) return hits[0].Token;
            if (rnd != null) return hits[rnd.RandomRange(0, hits.Count)].Token;
            var names = new List<string>();
            foreach (Weapon w in hits) names.Add(w.Token);
            why = "'" + text + "' matches " + string.Join(", ", names.ToArray());
            return null;
        }

        // ---- diagnostics ----

        public static string Describe(EntityAlive e)
        {
            var sb = new StringBuilder();
            string cls = ScCommunity.ClassName(e);
            bool raider = ScXnpc.IsRaiderClass(cls);
            sb.Append("[SC] ").Append(ScCommunity.DisplayName(e)).Append(" id ").Append(e.entityId).Append(" (").Append(cls)
              .Append(IsBodyClass(cls) ? (raider ? ", raider" : ", survivor") : "").Append(")");
            Loadout l = Current(e);
            if (l == null)
                sb.Append(" carries no pair").Append(!IsBodyClass(cls) ? " (not one of the community's 0-XNPCCore survivors or SC's raiders)" : " (not resolved yet)");
            else
            {
                string src;
                sources.TryGetValue(e.entityId, out src);
                sb.Append(": ranged ").Append(Label(l.Ranged)).Append(", melee ").Append(Label(l.Melee))
                  .Append(" [").Append(src ?? "loaded").Append("]");
                if (raider) sb.Append(" lead ").Append(Loadout.LeadName(l.Lead));
                sb.Append(" tier ").Append(TierCap(cls)).Append(", starting ammo given ").Append(e.Buffs != null && e.Buffs.GetCustomVar(AmmoSeededCvar) > 0f);
            }
#if SC_V34
            if (ScXnpc.IsBanditRaider(e)) sb.Append("\n[SC]    ").Append(ScBandits.Describe(e));
#endif
            ItemValue held = e.inventory != null ? e.inventory.holdingItemItemValue : null;
            sb.Append("\n[SC]    holding ").Append(held != null && !held.IsEmpty() && held.ItemClass != null ? held.ItemClass.GetItemName() : "nothing")
              .Append(" (slot ").Append(e.inventory != null ? e.inventory.holdingItemIdx : -1).Append(") CurrentWeaponClass=")
              .Append(e.Buffs != null ? e.Buffs.GetCustomVar("CurrentWeaponClass").ToString() : "?");
            if (ScNpc.IsFramework(e)) sb.Append(" saved weapon '").Append(ScNpc.CurrentWeapon(e)).Append("'");
            if (held != null && !held.IsEmpty() && held.ItemClass != null && !(held.ItemClass is ItemClassModifier) && held.ItemClass.MaxCount <= 1)
                sb.Append("\n[SC]    in hand: quality ").Append(held.Quality).Append(", attachments: ").Append(ModNames(held.modifications));
            if (l != null) sb.Append("\n[SC]    rolled attachments (a copy carries as many as its quality gives slots, quality - 1): ")
                             .Append(RolledText(e, l));
#if SC_V34
            // round n12: the exact items she was handed (the member inventory panel, the weapon menu) - in force or stale
            if (ScXnpc.IsBody(e) && !ScXnpc.IsRaider(e)) sb.Append("\n[SC]    ").Append(ScHanded.Describe(ScHanded.MemberOf(e), e));
#endif
            sb.Append("\n[SC]    item list:");
            foreach (ItemStack st in e.itemsOnEnterGame) sb.Append(' ').Append(WithQuality(st));
            // round U1 (the tool-quality bug): the toolbelt's copies and their quality - a kit tool's is the same every time
            if (e.inventory != null)
            {
                sb.Append("\n[SC]    toolbelt:");
                for (int i = 0; i < e.inventory.SlotCount; i++)
                {
                    ItemStack st = e.inventory.GetItem(i);
                    if (st != null && !st.IsEmpty()) sb.Append(' ').Append(i).Append('=').Append(WithQuality(st));
                }
            }
            return sb.ToString();
        }

        /// <summary>"stoneAxe(q3)" - an item and its quality, for sc loadout; "?" for nothing.</summary>
        private static string WithQuality(ItemStack st)
        {
            if (st == null || st.itemValue == null || st.itemValue.ItemClass == null) return "?";
            string name = st.itemValue.ItemClass.GetItemName();
            return st.itemValue.HasQuality ? name + "(q" + st.itemValue.Quality + ")" : name;
        }

        /// <summary>The installed mods' names, "none" for empty slots only, "no slots" when the copy has none.</summary>
        private static string ModNames(ItemValue[] mods)
        {
            if (mods == null || mods.Length == 0) return "no slots";
            var names = new List<string>();
            foreach (ItemValue m in mods)
                if (m != null && !m.IsEmpty() && m.ItemClass != null) names.Add(m.ItemClass.GetItemName());
            return names.Count == 0 ? "none (" + mods.Length + " slot(s))" : string.Join(", ", names.ToArray());
        }

        /// <summary>Each pair weapon's canonical attachment list (round n08), for sc loadout.</summary>
        private static string RolledText(EntityAlive e, Loadout l)
        {
            var parts = new List<string>();
            for (int k = 0; k < 2; k++)
            {
                Weapon w = Find(l.Of(k == 1));
                if (w == null) continue;
                ItemClass ic = ItemClass.GetItemClass(StackName(w.Item), true);
                if (ic == null || ic is ItemClassModifier || ic.MaxCount > 1) continue;
                ItemValue[] canon = Canonical(e, ic.Id, ic);
                parts.Add(ic.GetItemName() + ": " + (canon == null ? "off (chance 0 or no tags)" : canon.Length == 0 ? "none"
                          : ModNames(canon)));
            }
            return parts.Count == 0 ? "-" : string.Join("; ", parts.ToArray());
        }

        private static string Label(string token)
        {
            Weapon w = Find(token);
            if (w == null) return token ?? "-";
            return w.Token + " (" + w.Family + ", tier " + w.Tier
                   + (w.Bands != null ? ", weights " + string.Join("/", Array.ConvertAll(w.Bands, x => x.ToString("0.##", CultureInfo.InvariantCulture)))
                                        + (w.Pool.Length > 0 ? " for group " + w.Pool : "") : "") + ")";
        }

        /// <summary>
        /// sc loadout sim: n rolls without making anyone, as the spawns would roll them now. Without a class tier: survivors
        /// as a T3 class spawned now (the gamestage picks the class: Patch_ClassByGamestage), raiders spread evenly over
        /// T1..T3 and each brought down to the gamestage tier the same way; anyStage ignores the gamestage. classTier 0..2
        /// (T1..T3) rolls that class as it is (a console spawn of it). Prints the melee-only share, the firearm share of
        /// the ranged weapons, a raider's lead, and each family's weapons by the tier in their item name (T0..T4); with
        /// Weapons of the Apocalypse's rows on the list, also its melee weapons by its own tier (round W1b, WotaTier);
        /// with EFTX's rows on it (pack=EFTX), also its guns by EFTX's trader tier (round E1, EftxTier) and, while
        /// Z5_EFTX_No_Vanilla_Ammo leaves guns out (MarkNoAmmo), how many.
        /// </summary>
        public static string Simulate(int n, bool raider, int classTier = -1, bool anyStage = false)
        {
            var rnd = new Random(Environment.TickCount);
            int gs = anyStage ? 2 : GamestageTier(), fire = 0, noPair = 0, armed = 0, meleeOnly = 0, ranged = 0, izy = 0;
            var byName = new Dictionary<string, int[]> { { "melee", new int[5] }, { "bow", new int[5] }, { "firearm", new int[5] } };
            var rangedLead = new int[3];
            var perTier = new int[3];
            var wota = new int[4];          // round W1b: the melee weapons rolled from Weapons of the Apocalypse, by its own tier
            var eftx = new int[7];          // round E1: EFTX's guns rolled, by its trader tier 0-5; [6] = none
            if (Catalogue().Count == 0) return "[SC] no weapons in XnpcWeapons (Config/blocks.xml)";
#if SC_V34
            if (raider && ScXnpc.BanditRaidersLoaded()) return ScBandits.Simulate();   // round R1: their class lists, counted
#endif
            for (int i = 0; i < n; i++)
            {
                int t = classTier >= 0 ? classTier : raider ? i % 3 : 2;
                int band = classTier >= 0 ? classTier : Math.Min(t, gs);
                // the class the spawn ends up as is the band (Patch_ClassByGamestage brings a T3 down to it), so the T3 rule follows it
                string rolled = RollRanged(raider, band, band, rnd);
                bool noGun = rolled == Loadout.NoRanged;
                Weapon rw = noGun ? null : Find(rolled);
                Weapon mw = Find(Roll(raider, false, band, rnd));
                if (mw == null || (!noGun && rw == null)) { noPair++; continue; }
                armed++;
                if (raider)
                {
                    perTier[band]++;
                    if (!noGun && rnd.NextDouble() < ScConfig.RaiderRangedShareFor(band)) rangedLead[band]++;
                }
                Count(byName, mw);
                int wt = WotaTier(mw);
                if (wt >= 0) wota[wt]++;
                if (noGun) { meleeOnly++; continue; }
                ranged++;
                Count(byName, rw);
                if (rw.Group == "firearm") fire++;
                if (rw.Token.StartsWith("IZY", StringComparison.Ordinal)) izy++;
                if (IsEftx(rw)) eftx[EftxTier(rw)]++;
            }
            var sb = new StringBuilder();
            sb.Append("[SC] ").Append(n).Append(raider ? " raider" : " 0-XNPCCore survivor").Append(" spawns (")
              .Append(classTier >= 0 ? "class T" + (classTier + 1) : (anyStage ? "any gamestage" : "gamestage tier " + gs)).Append("): ")
              .Append(meleeOnly).Append(" melee-only (").Append((100.0 * meleeOnly / Math.Max(1, armed)).ToString("0.0")).Append("%, configured ")
              .Append((100f * MeleeOnlyChance(raider)).ToString("0.0")).Append("%), ")
              .Append(fire).Append(" of ").Append(ranged).Append(" ranged weapons are firearms (").Append((100.0 * fire / Math.Max(1, ranged)).ToString("0.0"))
              .Append("%, configured ").Append((100f * FirearmChance(raider)).ToString("0.0")).Append("% below T3; a T3 class carries one at ")
              .Append((100f * (raider ? ScConfig.RaiderFirearmChanceT3 : ScConfig.SurvivorFirearmChanceT3)).ToString("0")).Append("% all told); ")
              .Append((100.0 * fire / Math.Max(1, armed)).ToString("0.0")).Append("% of all of them carry a firearm");
            if (raider)
            {
                sb.Append(", ranged-lead T1/T2/T3: ");
                for (int k = 0; k < 3; k++)
                    sb.Append(k > 0 ? "/" : "").Append(perTier[k] > 0 ? (100.0 * rangedLead[k] / perTier[k]).ToString("0") + "%" : "-");
                sb.Append(" (configured ");
                for (int k = 0; k < 3; k++) sb.Append(k > 0 ? "/" : "").Append((100f * ScConfig.RaiderRangedShareFor(k)).ToString("0")).Append('%');
                sb.Append(" of those with a ranged weapon; the rest melee-lead)");
            }
            sb.Append(". By the tier in the name, T0/T1/T2/T3/T4:");
            foreach (var kv in byName)
            {
                sb.Append(' ').Append(kv.Key).Append(' ');
                for (int k = 0; k < 5; k++) sb.Append(k > 0 ? "/" : "").Append(kv.Value[k]);
                sb.Append(';');
            }
            sb.Append(" IZY's own ").Append(izy);
            // round W1b: Weapons of the Apocalypse's names carry no tier (bwp...), so its weapons are counted here by its own,
            // only while its rows are on the roll list (the conditional block in Config/blocks.xml)
            if (Catalogue().Exists(c => WotaTier(c) >= 0))
            {
                int all = wota[0] + wota[1] + wota[2] + wota[3];
                sb.Append("; Weapons of the Apocalypse melee ").Append(all).Append(" (").Append((100.0 * all / Math.Max(1, armed)).ToString("0.0"))
                  .Append("% of the melee weapons), by its own tier T0/T1/T2/T3: ");
                for (int k = 0; k < 4; k++) sb.Append(k > 0 ? "/" : "").Append(wota[k]);
            }
            // round E1: EFTX's names carry no tier either, so its guns are counted by EFTX's own trader tier, only
            // while its rows are on the roll list (the conditional block in Config/blocks.xml). The user approved
            // these console words, and the left-out count below, on 2026-12-13.
            if (Catalogue().Exists(IsEftx))
            {
                int all = 0;
                for (int k = 0; k < eftx.Length; k++) all += eftx[k];
                sb.Append("; EFTX guns ").Append(all).Append(" (").Append((100.0 * all / Math.Max(1, fire)).ToString("0.0"))
                  .Append("% of the firearms), by EFTX's trader tier 0/1/2/3/4/5: ");
                for (int k = 0; k < 6; k++) sb.Append(k > 0 ? "/" : "").Append(eftx[k]);
                if (eftx[6] > 0) sb.Append(" and ").Append(eftx[6]).Append(" with no trader tier");
            }
            if (noPair > 0) sb.Append(", ").Append(noPair).Append(" without a pair");
            int noAmmo = 0;
            foreach (Weapon w in Catalogue()) if (w.NoAmmo) noAmmo++;
            if (noAmmo > 0) sb.Append("; ").Append(noAmmo).Append(" gun(s) left out of the rolls: ").Append(NoVanillaAmmoMod).Append(" takes their ammo");
            if (ClassDowngrades > 0) sb.Append(". This session ").Append(ClassDowngrades).Append(" spawn(s) came in at the gamestage tier");
            // round GE1: the day spawns raised to their floor tier, and the 6s made 5s
            if (DayRaises > 0) sb.Append(". This session ").Append(DayRaises).Append(" Town/Wild Day pick(s) came in at a higher tier (picks, not spawns: vanilla can pick up to 3 times for one)");
            sb.Append(". Q6 capped this session: ").Append(ScGearQuality.Capped);
            return sb.ToString();
        }

        private static void Count(Dictionary<string, int[]> byName, Weapon w)
        {
            int[] row;
            int nt = NameTier(w.Token);
            if (nt >= 0 && byName.TryGetValue(w.Family, out row)) row[Math.Min(4, nt)]++;
        }

        /// <summary>
        /// Round W1b: a Weapons of the Apocalypse roll-list weapon's tier in that mod, or -1 for any other weapon. Its item
        /// names (bwp...) carry no tier, and the generator (Tools/gen_arsenal.py, WOTA_WEAPONS) gives each of its tiers its
        /// own band pattern: its T0 weighs at band 0 only, its T1 at bands 0 and 1, its T2 at bands 1 and 2, its T3 at band 2 only.
        /// </summary>
        private static int WotaTier(Weapon w)
        {
            if (w == null || w.Family != "melee" || w.Bands == null || w.Bands.Length < 3
                || !w.Token.StartsWith("bwp", StringComparison.OrdinalIgnoreCase)) return -1;
            bool b0 = w.Bands[0] > 0f, b1 = w.Bands[1] > 0f, b2 = w.Bands[2] > 0f;
            if (b0) return b2 ? -1 : b1 ? 1 : 0;
            if (b1) return b2 ? 2 : -1;
            return b2 ? 3 : -1;
        }

        /// <summary>Round E1: a roll-list row from EFTX's block (pack=EFTX)?</summary>
        private static bool IsEftx(Weapon w)
        {
            return w != null && string.Equals(w.Pack, "EFTX", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Round E1: an EFTX gun's trader tier 0-5, its TraderStageTemplate (baseTier0..baseTier5) - the tier the
        /// generator's EFTX_TIER maps onto SC's (Tools/gen_arsenal.py) - or 6 when it has none.
        /// </summary>
        private static int EftxTier(Weapon w)
        {
            ItemClass ic = w != null ? ItemClass.GetItemClass(w.Token, true) : null;
            string t = ic != null ? ic.TraderStageTemplate : null;
            if (string.IsNullOrEmpty(t) || !t.StartsWith("baseTier", StringComparison.OrdinalIgnoreCase)) return 6;
            int k;
            return int.TryParse(t.Substring(8), NumberStyles.Integer, CultureInfo.InvariantCulture, out k) && k >= 0 && k <= 5 ? k : 6;
        }

        /// <summary>The tier in a weapon's item name - "IZYgunT3ARAKM" 3, "gunMGT1AK47" 1, "IZYgunTminus1..." 0 - or -1.</summary>
        private static int NameTier(string item)
        {
            if (string.IsNullOrEmpty(item)) return -1;
            for (int i = 1; i + 1 < item.Length; i++)
            {
                if (item[i] != 'T' || !char.IsLetter(item[i - 1])) continue;
                if (char.IsDigit(item[i + 1])) return item[i + 1] - '0';
                if (string.CompareOrdinal(item, i + 1, "minus1", 0, 6) == 0) return 0;
            }
            return -1;
        }
    }
}
