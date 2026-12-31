using System;
using System.Collections.Generic;

namespace SurvivorCommunity
{
    /// <summary>
    /// Skills: four core skills (1-7 stars) and one specialty per survivor. XP thresholds are cumulative per
    /// star; the NPC cvars sc_cardio / sc_wits / sc_fighting / sc_shooting / sc_spec / sc_speclvl mirror the
    /// levels and sc_dmgmelee / sc_dmgranged / sc_speed / sc_hp carry the derived bonuses that buffSCSkills
    /// (Config/buffs.xml) reads through cvar-valued passive effects (value="@sc_dmgmelee" etc.).
    /// XP sources: kills (Fighting / Shooting), time spent following the player (Cardio), each day lived
    /// (Wits), doing the specialty's job (specialty).
    /// </summary>
    public static class ScSkills
    {
        /// <summary>Cumulative XP needed to REACH star index (1-based); star 1 is free.</summary>
        private static readonly int[] Thresholds = { 0, 0, 25, 60, 120, 220, 360, 550 };

        public const string BuffName = "buffSCSkills";
        public const string HungryBuff = "buffSCHungry";
        public const string ThirstyBuff = "buffSCThirsty";
        public const string InjuredBuff = "buffSCInjured";

        /// <summary>Cumulative XP to reach a specialty star (the plain table).</summary>
        public static int NeededFor(int star)
        {
            if (star <= 1) return 0;
            if (star >= Thresholds.Length) return Thresholds[Thresholds.Length - 1];
            return Thresholds[star];
        }

        /// <summary>
        /// Cumulative XP to reach a core skill's star: the table, times ShootingXpMult for Shooting (round fx1, 2026-11-19, the
        /// user's ask to triple it - kills give Shooting and Fighting the same 5 XP, and guns kill more).
        /// </summary>
        public static int NeededFor(Skill s, int star)
        {
            return NeededFor(star) * XpScale(s);
        }

        /// <summary>How many times the table a skill's thresholds are (and the scale its saved XP is in).</summary>
        public static int XpScale(Skill s)
        {
            return s == Skill.Shooting ? Math.Max(1, ScConfig.ShootingXpMult) : 1;
        }

        /// <summary>Adds XP, returns true when a star was gained.</summary>
        public static bool AddXp(Member m, Skill s, float amount)
        {
            if (m == null || amount <= 0f) return false;
            SkillState st = m.Skill(s);
            if (st.Level >= Member.MaxStars) return false;
            float mult = ScTraits.XpMult(m) * (ScRegistry.Community.Morale > ScConfig.HighMoraleThreshold ? 1.5f : 1f)
                         * ScLeadership.XpMult()                                        // SurvivorOrigins' Leadership (1 without it)
                         * ScEncAllies.XpMult(s);                                       // E6: an ally's club, Training and Advice (1 without)
            mult *= ScFacilityBonus.XpMult(m, s);           // round FB2: her community's Range and Gym (1 without)
            st.Xp += Math.Max(1, (int)Math.Round(amount * mult));
            bool gained = false;
            while (st.Level < Member.MaxStars && st.Xp >= NeededFor(s, st.Level + 1))
            {
                st.Level++;
                gained = true;
            }
            if (gained) ScLog.Out(m.Name + " gained a star in " + s + " (now " + st.Level + ")");
            return gained;
        }

        public static bool AddSpecialtyXp(Member m, float amount)
        {
            if (m == null || amount <= 0f || m.Specialty == Specialty.None) return false;
            if (m.SpecLevel >= Member.MaxStars) return false;
            m.SpecXp += Math.Max(1, (int)Math.Round(amount * ScTraits.XpMult(m) * ScLeadership.XpMult() * ScEncAllies.SpecXpMult()));   // E6: Training and Advice
            bool gained = false;
            while (m.SpecLevel < Member.MaxStars && m.SpecXp >= NeededFor(m.SpecLevel + 1))
            {
                m.SpecLevel++;
                gained = true;
            }
            if (gained) ScLog.Out(m.Name + " gained a star in " + m.Specialty + " (now " + m.SpecLevel + ")");
            return gained;
        }

        /// <summary>
        /// The class tier a new survivor's skills roll at (0..2 = T1..T3): one of the community's own survivor bodies by its
        /// class name (npcSdcsSurvivorMaleT2 = 1, ScXnpc.TierOf); any other NPC (another mod's survivor) counts as T1.
        /// </summary>
        public static int RecruitTier(EntityAlive npc)
        {
            return npc != null && ScXnpc.IsBody(npc) && !ScXnpc.IsRaider(npc) ? Math.Max(0, Math.Min(2, ScXnpc.TierOf(ScCommunity.ClassName(npc)))) : 0;
        }

        /// <summary>
        /// Starting skills (a profile, or a recruit without one): every core skill at the tier's floor (SkillFloorByTier: T1 1,
        /// T2 2, T3 3 - round t3, the user's ask of 2026-10-15), one random skill one higher, trait bonuses (never below the
        /// floor), all at most StartSkillCap (4: the +2 skill traits on the T3 floor otherwise gave a third of T3 survivors a
        /// 5+ skill), then at StandoutSkillChance one random skill raised to a standout 5 (60%), 6 (30%) or 7 (10%) stars -
        /// the only way past the cap; specialty random or trait-preferred.
        /// </summary>
        public static void RollStart(Member m, GameRandom rnd, int tier = 0)
        {
            int t3 = Math.Max(0, Math.Min(2, tier));
            int floor = Math.Max(1, Math.Min(Member.MaxStars, ScConfig.SkillFloorByTier[t3]));
            for (int i = 0; i < Member.SkillCount; i++) { m.Skills[i].Level = floor; m.Skills[i].Xp = 0; }
            m.Skills[rnd.RandomRange(0, Member.SkillCount)].Level = Math.Min(Member.MaxStars, floor + 1);
            Specialty preferred = Specialty.None;
            for (int i = 0; i < m.Traits.Count; i++)
            {
                TraitDef t = ScTraits.Find(m.Traits[i]);
                if (t == null) continue;
                if (t.HasSkill) m.Skill(t.SkillBonus).Level = Math.Max(floor, Math.Min(Member.MaxStars, m.Skill(t.SkillBonus).Level + t.SkillBonusStars));
                if (t.PreferredSpecialty != Specialty.None) preferred = t.PreferredSpecialty;
            }
#if SC_V34
            // round m1t (T1): a squeamish survivor never takes the medic role - no trait or class preference for Medicine
            bool medic = ScTraitEffects.CanBeMedic(m);
            if (!medic && preferred == Specialty.Medicine) preferred = Specialty.None;
#else
            bool medic = true;
#endif
            int cap = Math.Max(floor, Math.Min(Member.MaxStars, ScConfig.StartSkillCap));
            for (int i = 0; i < Member.SkillCount; i++) if (m.Skills[i].Level > cap) m.Skills[i].Level = cap;
            if (rnd.RandomFloat < ScConfig.StandoutSkillChance[t3])
            {
                SkillState s = m.Skills[rnd.RandomRange(0, Member.SkillCount)];
                float r = rnd.RandomFloat;
                int standout = r < 0.6f ? 5 : (r < 0.9f ? 6 : 7);
                if (s.Level < standout) s.Level = Math.Min(Member.MaxStars, standout);
            }
            // class-name bias: a Nurse tends to Medicine, a Baker to Cooking
            string cls = (m.Class ?? "").ToLowerInvariant();
            if (medic && preferred == Specialty.None && cls.Contains("nurse") && rnd.RandomFloat < 0.7f) preferred = Specialty.Medicine;
            if (preferred == Specialty.None && cls.Contains("baker") && rnd.RandomFloat < 0.7f) preferred = Specialty.Cooking;
            if (preferred == Specialty.None)
            {
#if SC_V34
                preferred = ScLifeSkills.Roll(m, rnd);   // round m1t (T2): thirteen life skills by SpecialtyWeights (never Medicine if squeamish)
#else
                Specialty[] all = { Specialty.Medicine, Specialty.Cooking, Specialty.Mechanics, Specialty.Gardening, Specialty.Chemistry, Specialty.Craftsmanship };
                preferred = all[rnd.RandomRange(0, all.Length)];
#endif
            }
            m.Specialty = preferred;
            // round SP2 (the user, 2026-12-31): the specialty starts anywhere from 1 to 7 stars, whatever the tier
            m.SpecLevel = rnd.RandomRange(ScConfig.SpecialtyStartStars[0], ScConfig.SpecialtyStartStars[1] + 1);
            m.SpecXp = NeededFor(m.SpecLevel);
#if SC_V34
            // round MIL6 (the user, 2026-12-22): one of GRANITE's soldiers - at least 6 stars in everything, traits or not
            if (ScXnpc.IsSoldierClass(m.Class)) { ScMilSoldier.RollStars(m, rnd); return; }
#endif
            for (int i = 0; i < Member.SkillCount; i++) m.Skills[i].Xp = NeededFor((Skill)i, m.Skills[i].Level);
        }

        /// <summary>
        /// sc skills sim: n new survivors of a class tier rolled as a profile would be (their traits too), without making
        /// anyone - each skill's average, the share at the floor and with a standout (5+), and how many stars, 1..7.
        /// </summary>
        public static string SimulateStart(int tier, int n)
        {
            World w = ScCommunity.World;
            GameRandom rnd = w != null ? w.GetGameRandom() : null;
            if (rnd == null) return "[SC] no world";
            int t3 = Math.Max(0, Math.Min(2, tier));
            int floor = Math.Max(1, Math.Min(Member.MaxStars, ScConfig.SkillFloorByTier[t3]));
            var sum = new int[Member.SkillCount];
            var hist = new int[Member.MaxStars + 1];
            int standout = 0, belowFloor = 0;
            var spec = new int[Member.MaxStars + 1];
            for (int i = 0; i < n; i++)
            {
                var m = new Member();
                m.Traits.AddRange(ScTraits.Roll(ScConfig.TraitsPerRecruit, rnd));
                RollStart(m, rnd, t3);
                bool any5 = false;
                for (int k = 0; k < Member.SkillCount; k++)
                {
                    int lv = m.Skills[k].Level;
                    sum[k] += lv;
                    hist[Math.Max(0, Math.Min(Member.MaxStars, lv))]++;
                    if (lv >= 5) any5 = true;
                    if (lv < floor) belowFloor++;
                }
                if (any5) standout++;
                spec[Math.Max(0, Math.Min(Member.MaxStars, m.SpecLevel))]++;
            }
            var sb = new System.Text.StringBuilder();
            sb.Append("[SC] ").Append(n).Append(" new T").Append(t3 + 1).Append(" survivors (floor ").Append(floor).Append(", standout chance ")
              .Append((100f * ScConfig.StandoutSkillChance[t3]).ToString("0.#")).Append("%): average");
            for (int k = 0; k < Member.SkillCount; k++)
                sb.Append(' ').Append(ScNames.SkillKeys[k]).Append(' ').Append(((float)sum[k] / Math.Max(1, n)).ToString("0.00"));
            sb.Append("; with a 5+ skill ").Append((100.0 * standout / Math.Max(1, n)).ToString("0.0")).Append("%; skills below the floor ").Append(belowFloor)
              .Append("; stars 1..7:");
            for (int s = 1; s <= Member.MaxStars; s++) sb.Append(' ').Append(s).Append('=').Append((100.0 * hist[s] / Math.Max(1, n * Member.SkillCount)).ToString("0.0")).Append('%');
            sb.Append("; specialty stars 1..7:");
            for (int s = 1; s <= Member.MaxStars; s++) sb.Append(' ').Append(s).Append('=').Append((100.0 * spec[s] / Math.Max(1, n)).ToString("0.0")).Append('%');
            return sb.ToString();
        }

        // ---- derived bonuses (fractions; star 1 = no bonus) ----

        public static float MeleeBonus(Member m) { return ScConfig.MeleePerStar * (m.Stars(Skill.Fighting) - 1); }
        public static float RangedBonus(Member m) { return ScConfig.RangedPerStar * (m.Stars(Skill.Shooting) - 1); }
        public static float SpeedBonus(Member m) { return ScConfig.SpeedPerStar * (m.Stars(Skill.Cardio) - 1); }
        public static float HealthBonus(Member m) { return ScConfig.HealthPerStar * (m.Stars(Skill.Cardio) - 1); }

        /// <summary>Best star count among stationed members with a specialty (0 when nobody has it).</summary>
        public static int BestSpecialist(Specialty s, out Member who)
        {
            who = null;
            int best = 0;
            foreach (var m in ScRegistry.Members.Values)
            {
                if (m.Specialty != s || !m.IsHome || m.Status == MemberStatus.OnRun) continue;
#if SC_V34
                if (s == Specialty.Medicine && !ScTraitEffects.CanBeMedic(m)) continue;   // round m1t: Squeamish is never the medic
#endif
                if (m.SpecLevel > best) { best = m.SpecLevel; who = m; }
            }
            return best;
        }

        /// <summary>Sum of stars of every stationed member with a specialty.</summary>
        public static int SpecialistStars(Specialty s)
        {
            int sum = 0;
            foreach (var m in ScRegistry.Members.Values)
            {
#if SC_V34
                if (s == Specialty.Medicine && !ScTraitEffects.CanBeMedic(m)) continue;   // round m1t: Squeamish is never the medic
#endif
                if (m.Specialty == s && m.IsHome && m.Status != MemberStatus.OnRun) sum += m.SpecLevel;
            }
            return sum;
        }

        /// <summary>Writes the skill mirror cvars and the derived bonus cvars onto the NPC (levels are never 0: a 0 cvar is not saved).</summary>
        public static void StampCvars(Member m, EntityAlive npc)
        {
            if (npc == null || npc.Buffs == null) return;
            for (int i = 0; i < Member.SkillCount; i++) npc.Buffs.SetCustomVar("sc_" + ScNames.SkillKeys[i], m.Skills[i].Level);
            npc.Buffs.SetCustomVar("sc_spec", (int)m.Specialty > 0 ? (int)m.Specialty : -1);
            npc.Buffs.SetCustomVar("sc_speclvl", m.SpecLevel);
            // bonuses: buffSCSkills reads them as passive-effect values; 0 is fine here (re-stamped every relink)
            npc.Buffs.SetCustomVar("sc_dmgmelee", MeleeBonus(m));
            npc.Buffs.SetCustomVar("sc_dmgranged", RangedBonus(m));
            npc.Buffs.SetCustomVar("sc_speed", SpeedBonus(m));
            npc.Buffs.SetCustomVar("sc_hp", HealthBonus(m));
            ScFacilityBonus.StampMember(m, npc);     // round FB2: sc_fachp, the Gym's max health (0 without; after sc_hp's scale)
            if (BuffManager.GetBuff(BuffName) != null && !npc.Buffs.HasBuff(BuffName)) npc.Buffs.AddBuff(BuffName);
#if SC_V34
            ScCraft.Apply(m, npc);   // C1: crafting skills from the specialty stars, 0-XNPCCore's roles stamped once
            ScPerks.Apply(m, npc);   // round U5 (D10): 0-XNPCCore's weapon-class perks from her Shooting / Fighting stars
            ScLifeSkills.Apply(m, npc);   // round m1t (T2): Construction's repair tier from her stars, its XP from her repairs
#endif
            // round N352: Cardio's max stamina and Fighting's swing cost cut (0-XNPCCore 3.5.02's melee stamina), after the perks
            // above, whose ranks the cut tops up; the stat's max with it (where the NPC runs)
            ScStamina.StampMember(m, npc);
        }

        /// <summary>
        /// A body's max health as its buffs and stars make it now (round MIL6, the review's M1). GetMaxHealth is the stat's own copy,
        /// which the game works out again only twice a second (Stat.Tick): right after StampCvars it is still the class's bare
        /// one, and a health set then is cut down to that. So the stat's max is brought up to date first, by Stat.Tick's own formula
        /// (as ScStamina.Refresh does for the stamina). Read this - never GetMaxHealth - wherever a body is given its health
        /// or a share of it is recorded: the bands' people, an enclave's, GRANITE's soldiers. The health itself is not touched.
        /// </summary>
        public static int MaxHealth(EntityAlive npc)
        {
            if (npc == null) return 0;
            try
            {
                Stat st = npc.Stats != null ? npc.Stats.Health : null;
                if (st != null && st.MaxPassive != PassiveEffects.None && !npc.isEntityRemote && !npc.IsDead())
                    st.BaseMax = EffectManager.GetValue(st.MaxPassive, null, st.OriginalMax, npc);
            }
            catch (Exception e) { ScLog.Once("max-health", e); }
            return npc.GetMaxHealth();
        }

        /// <summary>Hungry / injured status buffs follow the registry (both are defined in buffs.xml with real penalties).</summary>
        public static void SyncStatusBuffs(Member m, EntityAlive npc)
        {
            if (npc == null || npc.Buffs == null) return;
            Toggle(npc, HungryBuff, ScRegistry.Community.Hungry);
            Toggle(npc, ThirstyBuff, ScRegistry.Community.Thirsty);
            Toggle(npc, InjuredBuff, m.Injured);
        }

        private static readonly Dictionary<string, bool> buffKnown = new Dictionary<string, bool>();

        private static void Toggle(EntityAlive npc, string buff, bool on)
        {
            bool known;
            if (!buffKnown.TryGetValue(buff, out known)) { known = BuffManager.GetBuff(buff) != null; buffKnown[buff] = known; }
            if (!known) return;
            bool has = npc.Buffs.HasBuff(buff);
            if (on && !has) npc.Buffs.AddBuff(buff);
            else if (!on && has) npc.Buffs.RemoveBuff(buff);
        }

        public static void Reset() { buffKnown.Clear(); }

        public static void ClearCvars(EntityAlive npc)
        {
            if (npc == null || npc.Buffs == null) return;
            for (int i = 0; i < Member.SkillCount; i++) npc.Buffs.RemoveCustomVar("sc_" + ScNames.SkillKeys[i]);
            npc.Buffs.RemoveCustomVar("sc_spec");
            npc.Buffs.RemoveCustomVar("sc_speclvl");
            npc.Buffs.RemoveCustomVar("sc_dmgmelee");
            npc.Buffs.RemoveCustomVar("sc_dmgranged");
            npc.Buffs.RemoveCustomVar("sc_speed");
            npc.Buffs.RemoveCustomVar("sc_hp");
            npc.Buffs.RemoveCustomVar(ScFacilityBonus.MemberHealthCvar);    // round FB2
            if (npc.Buffs.HasBuff(BuffName)) npc.Buffs.RemoveBuff(BuffName);
            if (npc.Buffs.HasBuff(HungryBuff)) npc.Buffs.RemoveBuff(HungryBuff);
            if (npc.Buffs.HasBuff(ThirstyBuff)) npc.Buffs.RemoveBuff(ThirstyBuff);
            if (npc.Buffs.HasBuff(InjuredBuff)) npc.Buffs.RemoveBuff(InjuredBuff);
            ScActivities.ClearBuffs(npc);                // round fd1: the feast's and rationing's max stamina
            ScStamina.Clear(npc);                        // round N352: the stamina skills (and the stat's max back)
        }

        /// <summary>Does the NPC hold a ranged weapon? (XNPCCore hand items carry the melee / ranged tags.)</summary>
        public static bool HoldsRanged(EntityAlive npc)
        {
            try
            {
                if (npc == null || npc.inventory == null) return false;
                return IsRangedValue(npc.inventory.holdingItemItemValue);     // round mt1 (review fix G-M1): the test shared with HoldsRangedOrStowed
            }
            catch (Exception) { return false; }
        }

        /// <summary>Round mt1 (review fix G-M1): HoldsRanged's test of one item (the ranged / melee tags first, then its first action).</summary>
        private static bool IsRangedValue(ItemValue iv)
        {
            if (iv == null || iv.IsEmpty() || iv.ItemClass == null) return false;
            ItemClass ic = iv.ItemClass;
            if (ic.HasAnyTags(FastTags<TagGroup.Global>.Parse("ranged"))) return true;
            if (ic.HasAnyTags(FastTags<TagGroup.Global>.Parse("melee"))) return false;
            return ic.Actions != null && ic.Actions.Length > 0 && ic.Actions[0] is ItemActionRanged;
        }

        /// <summary>
        /// Round mt1 (review fix G-M1): the item in her hand - or, while the hand is holstered (Hand in Bare mode: Voice Control's
        /// chat stow during a talk and, since round mt1's hold, the whole member panel; 0-XNPCCore's own stow), the item in her
        /// selected toolbelt slot, which is what she draws again. holdingItemItemValue is the bare hand while she is stowed, so a
        /// pair change made on the panel read "she holds melee", armed her melee weapon and told 0-XNPCCore the bare hand was
        /// ordered. Null for none (also a stowed hand over an empty slot).
        /// </summary>
        public static ItemValue HeldOrStowed(EntityAlive npc)
        {
            if (npc == null || npc.inventory == null) return null;
            Hand hand = npc.Hand;
            if (hand != null && hand.IsHolstered)
            {
                ItemStack s = npc.inventory.GetItem(npc.inventory.holdingItemIdx);
                return s != null && !s.IsEmpty() ? s.itemValue : null;
            }
            return npc.inventory.holdingItemItemValue;
        }

        /// <summary>Round mt1 (review fix G-M1): HoldsRanged by HeldOrStowed - the kind she holds, or draws again once she is no longer stowed.</summary>
        public static bool HoldsRangedOrStowed(EntityAlive npc)
        {
            try { return IsRangedValue(HeldOrStowed(npc)); }
            catch (Exception) { return false; }
        }

        /// <summary>ModEvents.EntityKilled: a member's kill feeds Fighting or Shooting.</summary>
        public static void OnEntityKilled(Entity killed, Entity killer)
        {
            try
            {
                if (killer == null || killed == null) return;
                Member m = ScRegistry.GetMember(killer.entityId);
                if (m == null) return;
                EntityAlive npc = killer as EntityAlive;
                if (!(killed is EntityAlive) || killed is EntityPlayer) return;
                bool ranged = HoldsRanged(npc);
                m.Ranged = ranged;
#if SC_V34
                // round H2: her first kill of a zombie, a raider or a hostile NPC (never an animal; the review) reveals a revealon=fight trait (Crack Shot)
                if (ScHidden.IsFightFoe(npc, (EntityAlive)killed)) ScHidden.OnFight(m);
                ScSiteClear.NoteKill(m, killed);            // round RC1: a kill while she clears her site is progress
#endif
                Skill s = ranged ? Skill.Shooting : Skill.Fighting;
                if (AddXp(m, s, 5f))
                {
                    StampCvars(m, npc);
                    ScRegistry.SaveAtomic();
                }
            }
            catch (Exception e)
            {
                ScLog.Once("skills-kill", e);
            }
        }

        /// <summary>Called once a second for a following member: Cardio XP for the road (1 XP per FollowXpSeconds).</summary>
        public static void OnFollowTick(Member m, EntityAlive npc)
        {
            if (m == null) return;
            m.FollowSeconds++;
            if (m.FollowSeconds < Math.Max(5, ScConfig.FollowXpSeconds)) return;
            m.FollowSeconds = 0;
            if (AddXp(m, Skill.Cardio, 1f)) { StampCvars(m, npc); ScRegistry.SaveAtomic(); }
        }

        public static string Stars(int n)
        {
            n = Math.Max(0, Math.Min(Member.MaxStars, n));
            return new string('★', n) + new string('☆', Member.MaxStars - n);
        }
    }
}
