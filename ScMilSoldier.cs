#if SC_V34
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL6 (2026-12-22, the user's decisions): what makes a body one of GRANITE's soldiers - every one of them: the patrols
    /// (ScBandsPatrol), the Overwatch soldier (ScMilOverwatch) and the stranded soldier (ScMilIntro).
    ///  - Class: their own, one per sex, on the community's top-tier survivors (ScXnpc.IsSoldierClass, Tools/gen_arsenal.py
    ///    SOLDIERS). A game without them (a changed class list) falls back to the top-tier survivor class, as before MIL6.
    ///  - Stars: every core skill and the specialty MilitarySoldierStars (6) or one more, never above 7 (RollStars, called by
    ///    ScSkills.RollStart for a soldier's class), and the same bonuses a member's stars give (Stamp: ScSkills.StampCvars).
    ///    A soldier of the old class (a loan or the intro running in a save from before MIL6) keeps what he was made with.
    ///  - Gear: a patrol soldier's armor (Armor: MilitarySoldierArmor, Ghillie by its chance and once per patrol), gun (Gun: a pool
    ///    of military firearms of tier 3 and up; the Ghillie wearer the Overwatch soldier's rifles) and melee weapon (Melee). The
    ///    Overwatch and the stranded soldier keep their own settings.
    ///  - Rounds: KeepRounds, round MIL4a's rule, shared with the Overwatch soldier.
    ///  - Death: DropPack - everything a patrol soldier carries is emptied and one backpack falls with some ammo for their gun and
    ///    bandages, whoever killed them (the user). The gun, the armor and what they carried never leave the body.
    /// Server only, main thread (the class questions any machine).
    /// </summary>
    public static class ScMilSoldier
    {
        /// <summary>The armor's quality, as the Overwatch soldier's.</summary>
        internal const int ArmorQuality = 3;
        /// <summary>The armor set whose wearer is the patrol's marksman.</summary>
        public const string GhillieSet = "Ghillie";
        /// <summary>Rounds are looked at this often (seconds of play).</summary>
        private const float RoundsSeconds = 3f;
        private const int RefillAsk = 100000;
        private const string BandageItem = "medicalFirstAidBandage";

        /// <summary>A soldier's rounds (KeepRounds): the next look, the body looked at, the most rounds seen in their magazines on it.</summary>
        internal sealed class Rounds
        {
            public float Next;
            public int Body = -1, MagMax;
        }

        private static readonly HashSet<int> dropped = new HashSet<int>();
        private static int packs, refills, refillRounds;

        /// <summary>Per world (ModApi).</summary>
        public static void Reset()
        {
            dropped.Clear();
            packs = refills = refillRounds = 0;
        }

        // ------------------------------------------------------------------ class and stars ----

        /// <summary>The soldier class of a sex; the top-tier survivor class when this game has none (as before MIL6); null: neither.</summary>
        public static string ClassFor(bool male)
        {
            string c = ScXnpc.SoldierClassFor(male);
            if (c != null) return c;
            ScLog.Once("mil-soldier-class", "no GRANITE soldier class (XnpcSoldierClasses) for a " + (male ? "man" : "woman")
                       + " in this game - the top-tier survivor class is used, with that class's stars");
            return ScXnpc.ClassFor(male, 2);
        }

        /// <summary>
        /// ScSkills.RollStart, a soldier's class: every core skill and the specialty at MilitarySoldierStars or one more (even odds,
        /// each on its own), 7 at most. After the traits' own changes, so no trait takes a star away.
        /// </summary>
        internal static void RollStars(Member m, GameRandom rnd)
        {
            for (int i = 0; i < Member.SkillCount; i++)
            {
                m.Skills[i].Level = Star(rnd);
                m.Skills[i].Xp = ScSkills.NeededFor((Skill)i, m.Skills[i].Level);
            }
            m.SpecLevel = Star(rnd);
            m.SpecXp = 0;
        }

        private static int Star(GameRandom rnd)
        {
            int lo = Math.Max(1, Math.Min(Member.MaxStars, ScConfig.MilitarySoldierStars));
            int hi = Math.Min(Member.MaxStars, lo + 1);
            return hi <= lo || rnd == null ? lo : rnd.RandomRange(lo, hi + 1);
        }

        /// <summary>
        /// The bonuses of a soldier's stars on the body (damage, speed, health, stamina, perks): ScSkills.StampCvars from their
        /// profile, as a member's are. After the spawn, and again on a body taken up after a load. Nothing for a body that is not of
        /// the soldiers' class - the old class's soldier keeps what he had - or has no profile.
        /// </summary>
        internal static void Stamp(EntityAlive npc)
        {
            if (npc == null || npc.isEntityRemote || !ScXnpc.IsSoldier(npc)) return;
            try
            {
                ScProfile.Ensure(npc);
                Member m = ScProfile.Read(npc);
                if (m == null) return;
                bool fresh = !npc.Buffs.HasCustomVar("sc_hp");
                ScSkills.StampCvars(m, npc);
                if (fresh && !npc.IsDead() && !ScMilPilot.IsPilotBody(npc)) npc.Health = ScSkills.MaxHealth(npc);       // a new body starts with the health its Cardio gives (round MIL6b: a downed pilot is found hurt)
            }
            catch (Exception e) { ScLog.Once("mil-soldier-stamp", e); }
        }

        /// <summary>"6/7/6/6, Medicine 7" - the stars of a soldier's profile, for the log and the console.</summary>
        internal static string StarsText(Member m)
        {
            if (m == null) return "no profile";
            var sb = new StringBuilder();
            for (int i = 0; i < Member.SkillCount; i++) sb.Append(i > 0 ? "/" : "").Append(m.Stars((Skill)i));
            return sb.Append(", ").Append(m.Specialty).Append(' ').Append(m.SpecLevel).ToString();
        }

        // ------------------------------------------------------------------ gear ----

        /// <summary>
        /// A patrol soldier's armor by MilitarySoldierArmor: its first tier with a set installed, Ghillie when ghillie is asked and
        /// installed there, else one of that tier's other sets; with nothing but Ghillie installed in it, the next tier's (never a
        /// second Ghillie in a patrol). Null (set null): none of the setting's sets is installed - the look keeps its rolled gear.
        /// </summary>
        public static string[] Armor(GameRandom rnd, bool ghillie, out string set)
        {
            set = null;
            foreach (List<string> tier in ScArmorSets.Tiers(ScConfig.MilitarySoldierArmor))
            {
                var ok = new List<string>();
                bool g = false;
                foreach (string s in tier)
                {
                    if (!ScArmorSets.Installed(s)) continue;
                    if (string.Equals(s, GhillieSet, StringComparison.OrdinalIgnoreCase)) g = true;
                    else ok.Add(s);
                }
                if (ghillie && g) return ScArmorSets.Pick(GhillieSet, rnd, out set);
                if (ok.Count > 0) return ScArmorSets.Pick(string.Join(",", ok.ToArray()), rnd, out set);
            }
            return null;
        }

        /// <summary>Can a patrol have its marksman in this game (Ghillie in the armor setting's first installed tier)?</summary>
        public static bool GhillieInstalled()
        {
            foreach (string s in ScArmorSets.Choices(ScConfig.MilitarySoldierArmor))
                if (string.Equals(s, GhillieSet, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>A patrol soldier's gun: the marksman's from the Overwatch soldier's rifles, else one of Guns(); null: none in this game (a rolled one).</summary>
        public static string Gun(GameRandom rnd, bool marksman)
        {
            if (marksman) return ScMilOverwatch.Gun(rnd);
            List<string> pool = Guns();
            return pool.Count > 0 ? pool[rnd != null ? rnd.RandomRange(0, pool.Count) : 0] : null;
        }

        /// <summary>
        /// The patrols' pool: the NPC weapons list's firearms with any of MilitarySoldierGunTags at MilitarySoldierGunTier or above,
        /// and those MilitarySoldierGuns names whatever their tier, without MilitarySoldierGunExclude's (ScLoadout.MilitaryFirearms).
        /// </summary>
        public static List<string> Guns()
        {
            return ScLoadout.MilitaryFirearms(ScConfig.MilitarySoldierGunTags, ScConfig.MilitarySoldierGunTier, ScConfig.MilitarySoldierGuns, ScConfig.MilitarySoldierGunExclude);
        }

        /// <summary>A blade or baton of MilitarySoldierMeleeTier or above; any melee weapon of that tier when none qualifies.</summary>
        public static string Melee(GameRandom rnd)
        {
            List<string> pool = Melees();
            if (pool.Count > 0) return pool[rnd != null ? rnd.RandomRange(0, pool.Count) : 0];
            return ScLoadout.RandomMelee(rnd, Math.Max(0, ScConfig.MilitarySoldierMeleeTier));
        }

        public static List<string> Melees() { return ScLoadout.TaggedMelee(ScConfig.MilitarySoldierMeleeTags, ScConfig.MilitarySoldierMeleeTier); }

        /// <summary>
        /// A patrol soldier's look and pair: a rolled face of the sex, the armor, the gun and the melee weapon. ghillie: asked for (and
        /// given when the set is installed: the out value says). what: the gear in words, for the log.
        /// </summary>
        internal static void Gear(GameRandom rnd, bool male, ref bool ghillie, out Look look, out Loadout loadout, out string what)
        {
            look = ScLooks.Roll(male, rnd, true);
            string set;
            string[] armor = Armor(rnd, ghillie, out set);
            ghillie = armor != null && string.Equals(set, GhillieSet, StringComparison.OrdinalIgnoreCase);
            Dress(look, armor);
            string gun = Gun(rnd, ghillie), melee = Melee(rnd);
            loadout = gun != null || melee != null ? new Loadout(gun, melee) : null;
            what = (armor != null ? set + " (" + string.Join(", ", armor) + ")" : "the rolled gear") + ", " + (gun ?? "a rolled gun") + " and " + (melee ?? "a rolled melee weapon");
        }

        internal static void Dress(Look look, string[] armor)
        {
            if (armor == null) return;
            for (int i = 0; i < ScArmorSets.Slots; i++)
            {
                look.Gear[i] = armor[i];
                look.Quality[i] = ArmorQuality;
            }
        }

        // ------------------------------------------------------------------ rounds (MIL4a's rule) ----

        /// <summary>
        /// Round MIL4a's rule, shared by the Overwatch soldier and the patrols, every RoundsSeconds: with Locked and Loaded's
        /// magazines for the gun, those the soldier has are refilled when below half of the most seen (or no loaded spare is left);
        /// else the loose rounds for the gun are kept at keep. Returns the rounds put in (0: nothing to do); gun, how: for the log.
        /// </summary>
        internal static int KeepRounds(EntityAlive npc, Rounds run, int keep, float now, out string gunName, out string how)
        {
            gunName = how = null;
            if (npc == null || npc.IsDead() || now < run.Next) return 0;
            run.Next = now + RoundsSeconds;
            ItemClass gun = ScAmmo.PairGun(npc);
            ItemActionRanged r = ScAmmo.RangedAction(gun);
            if (r == null) return 0;
            if (run.Body != npc.entityId) { run.Body = npc.entityId; run.MagMax = 0; }
            gunName = gun.GetItemName();
            int added = 0;
            if (ScMags.Active && ScMags.Carries(npc, ScMags.GunValue(npc, gun)))
            {
                int have;
                if (!ScMags.TryRounds(npc, gunName, out have)) return 0;
                if (have > run.MagMax) run.MagMax = have;
                // Below half of the most seen, or no loaded spare left (the rounds outside the gun they hold): after a
                // load the most seen starts at what they have, so a low start would otherwise wait for 0 (MIL4a's review, L2).
                ItemValue held = ScMags.GunValue(npc, gun);
                int spare = have - (held != null ? held.Meta : 0);
                if (have * 2 >= Math.Max(1, run.MagMax) && spare > 0) return 0;
                foreach (string ammo in r.MagazineItemNames) added += ScMags.Refill(npc, gunName, ammo, RefillAsk);
                int after;
                if (added > 0 && ScMags.TryRounds(npc, gunName, out after) && after > run.MagMax) run.MagMax = after;
                how = "their Locked and Loaded magazines refilled, " + have + " -> " + (have + added) + " round(s)";
            }
            else
            {
                int have = 0;
                ItemValue first = null;
                foreach (string name in r.MagazineItemNames)
                {
                    ItemValue iv = ItemClass.GetItem(name, true);
                    if (iv == null || iv.IsEmpty()) continue;
                    if (first == null) first = iv;
                    have += ScAmmo.InStores(npc, iv.type);
                }
                if (first == null || have >= keep) return 0;
                added = ScAmmo.AddRounds(npc, first, keep - have);
                how = "their loose rounds kept at " + keep + ", " + have + " -> " + (have + added);
            }
            return Math.Max(0, added);
        }

        /// <summary>A patrol soldier's rounds (ScBandsPatrol's tick while the body is out).</summary>
        internal static void KeepPatrolRounds(EntityAlive npc, Rounds run, float now)
        {
            if (!ScConfig.MilitarySoldierInfiniteAmmo) return;
            try
            {
                string gun, how;
                int n = KeepRounds(npc, run, Math.Max(0, ScConfig.MilitarySoldierAmmo), now, out gun, out how);
                if (n <= 0) return;
                refills++;
                refillRounds += n;
            }
            catch (Exception e) { ScLog.Once("mil-patrol-rounds", e); }
        }

        // ------------------------------------------------------------------ death ----

        /// <summary>0-SCore drops a hired NPC's loot container when its leader is the local player: kept empty while they walk with one.</summary>
        internal static void ClearLoot(EntityAlive npc)
        {
            EntityAliveSDXV4 v4 = npc as EntityAliveSDXV4;
            if (v4 != null && v4.lootContainer != null && !v4.lootContainer.IsEmpty()) v4.lootContainer.SetEmpty();
        }

        /// <summary>
        /// Patches_Npc's SetDead postfix (which runs again for every hit on the body), a patrol soldier: everything carried emptied -
        /// loot container, bag, harvest window - and, once, a backpack with MilitarySoldierDropAmmo rounds for their gun and
        /// MilitarySoldierDropBandages first aid bandages. The rounds are the gun's first ammo; no gun, no rounds.
        /// </summary>
        internal static void DropPack(EntityAlive e)
        {
            try
            {
                ItemClass gun = ScAmmo.PairGun(e);
                ClearLoot(e);
                if (e.bag != null) e.bag.Clear();
                if (HarvestManager.Has(e.entityId))
                {
                    SCoreLootContainer window = HarvestManager.GetOrCreate(e.entityId);
                    if (window != null && !window.IsEmpty()) window.SetEmpty();
                    HarvestManager.Remove(e.entityId);
                }
                if (!dropped.Add(e.entityId)) return;
                var drop = new List<ItemStack>();
                ItemValue ammo = AmmoFor(gun);
                if (ammo != null && ScConfig.MilitarySoldierDropAmmo > 0) drop.Add(new ItemStack(ammo, ScConfig.MilitarySoldierDropAmmo));
                ItemValue aid = ItemClass.GetItem(BandageItem, true);
                if (aid != null && !aid.IsEmpty() && ScConfig.MilitarySoldierDropBandages > 0) drop.Add(new ItemStack(aid, ScConfig.MilitarySoldierDropBandages));
                if (drop.Count == 0) return;
                Patches_Npc.Patch_SetDead.DropBackpack(drop, e.position + e.transform.up, Localization.Get(e.EntityName));
                packs++;
                ScLog.Verbose("military: the patrol soldier " + ScCommunity.DisplayName(e) + " (entity " + e.entityId + ") dropped a backpack with " + Words(drop) + " (round MIL6)");
            }
            catch (Exception ex) { ScLog.Once("mil-soldier-drop", ex); }
        }

        private static string Words(List<ItemStack> list)
        {
            var sb = new StringBuilder();
            foreach (ItemStack s in list) sb.Append(sb.Length > 0 ? ", " : "").Append(s.count).Append(' ').Append(s.itemValue.ItemClass != null ? s.itemValue.ItemClass.GetItemName() : "?");
            return sb.ToString();
        }

        /// <summary>A gun's first ammo as an item, or null (no gun, a gun with none).</summary>
        internal static ItemValue AmmoFor(ItemClass gun)
        {
            ItemActionRanged r = ScAmmo.RangedAction(gun);
            if (r == null || r.MagazineItemNames == null) return null;
            foreach (string name in r.MagazineItemNames)
            {
                ItemValue iv = ItemClass.GetItem(name, true);
                if (iv != null && !iv.IsEmpty()) return iv;
            }
            return null;
        }

        internal static ItemValue Bandage()
        {
            ItemValue iv = ItemClass.GetItem(BandageItem, true);
            return iv != null && !iv.IsEmpty() ? iv : null;
        }

        // ------------------------------------------------------------------ the console ----

        /// <summary>sc mil patrol gear: the pools this game gives - the guns by kind, the marksman's rifles, the melee weapons, the armor.</summary>
        internal static List<string> Describe()
        {
            var o = new List<string>();
            List<string> guns = Guns();
            var kinds = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (string g in guns)
            {
                string k = KindOf(ItemClass.GetItemClass(g, true));
                List<string> l;
                if (!kinds.TryGetValue(k, out l)) kinds[k] = l = new List<string>();
                l.Add(g);
            }
            o.Add("soldiers' guns: " + guns.Count + (guns.Count == 0 ? " - a rolled gun is used" : ""));
            foreach (KeyValuePair<string, List<string>> kv in kinds) o.Add("  " + kv.Key + " (" + kv.Value.Count + "): " + string.Join(", ", kv.Value.ToArray()));
            List<string> rifles = ScMilOverwatch.Guns();
            o.Add("the Ghillie wearer's rifles: " + (rifles.Count > 0 ? rifles.Count + ": " + string.Join(", ", rifles.ToArray()) : "none by the tag - " + ScConfig.MilitaryOverwatchGun));
            List<string> melee = Melees();
            o.Add("melee weapons: " + melee.Count + (melee.Count > 0 ? ": " + string.Join(", ", melee.ToArray()) : " - any of the tier is used"));
            o.Add("armor: " + string.Join(" or ", ScArmorSets.Choices(ScConfig.MilitarySoldierArmor).ToArray()) + (GhillieInstalled()
                  ? " (Ghillie " + (100f * ScConfig.MilitarySoldierGhillieChance).ToString("0.#", CultureInfo.InvariantCulture) + "% of patrols, one soldier)" : " (no Ghillie set installed: no marksman)"));
            return o;
        }

        private static readonly string[,] Kinds = { { "perkBoomstick", "shotguns" }, { "9mmGun", "submachine guns" }, { "perkMachineGunner", "rifles and machine guns" } };

        private static string KindOf(ItemClass ic)
        {
            if (ic != null)
                for (int i = 0; i < Kinds.GetLength(0); i++)
                    if (ic.HasAnyTags(FastTags<TagGroup.Global>.Parse(Kinds[i, 0]))) return Kinds[i, 1];
            return "other";
        }

        internal static string Counters()
        {
            return packs + " backpack(s) dropped, " + refills + " refill(s) (" + refillRounds + " round(s))";
        }
    }
}
#endif
