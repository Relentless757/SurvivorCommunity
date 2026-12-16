using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round N352 (2026-12-16; the user's answers Q1-Q4): Cardio and Fighting on stamina. 0-XNPCCore 3.5.02 makes its NPCs'
    /// melee swings cost stamina (its SdcsMeleeStamina: a prefix on EntityAlive.UseHoldingItem for action 0, on the host, that
    /// refuses a swing she has no breath for and plays a winded grunt; regeneration CombatMeleeStaminaRegenPerSecond, 10/s, up to
    /// the stat's ModifiedMax). SCore gives its NPCs a stamina stat (EntityStatsInit: StaminaMax from a base of 100, read once
    /// when the stats are made). This class gives everyone SC owns the skills' share of it:
    ///   - Cardio: max stamina +StaminaMaxPerStar (10) for each star above the first - 100 at 1 star, 160 at 7. Regeneration is
    ///     0-XNPCCore's own (Q4: Cardio leaves it alone).
    ///   - Fighting: a swing costs MeleeStaminaCutPerStar (5%) less for each star above the first, up to MeleeStaminaCutMax (30%)
    ///     in all. Q3: it TOPS UP the cut a weapon class perk on her already gives (vanilla's six melee class perks: -8, -15, -20,
    ///     -25, -25% at ranks 1-5, PerkCutByRank), so the whole cut is the larger of the two, never both stacked.
    /// Who (Q1): members and stand-ins (ScSkills.StampCvars, every relink second for a loaded member), an enclave's and a band's
    /// people (the same, from their record), SC's strangers (StampProfile: their profile's stars, at PostInit and when a member
    /// leaves), and raiders (sc_rfight / sc_rcardio, rolled by tier at PostInit from RaiderFightingStars / RaiderCardioStars,
    /// or a band's or an enclave's record).
    /// How: the hidden buff buffSCStamina (Config/buffs.xml) reads the cvars sc_stammax (StaminaMax base_add) and sc_stamcut /
    /// sc_stamcut_&lt;class&gt; / sc_stamcut2_&lt;class&gt; (StaminaLoss perc_add, negative; the passives test the item as vanilla's perks
    /// do; 0-XNPCCore asks with the action's own tags, so the class top-ups are tags="primary" for the normal swing and
    /// tags="secondary" for the power swing, whose perk cut is larger - review L1). The game never re-reads an NPC's stamina max
    /// (EntityStats ticks only health for NPCs), so Refresh sets the stat's BaseMax from StaminaMax over SCore's base of 100 -
    /// SCore's own formula - after each stamp and when the feast or rationing changes (ScActivities.KeepBuffs), where the NPC
    /// runs only (stamina is the host's: never saved for an NPC, never sent). A full bar stays full; regeneration is never
    /// touched. Nothing is saved but the cvars on the body; no package.
    /// </summary>
    public static class ScStamina
    {
        public const string BuffName = "buffSCStamina";
        public const string MaxCvar = "sc_stammax";
        public const string CutCvar = "sc_stamcut";
        /// <summary>A raider's Fighting and Cardio stars, rolled at spawn from its tier (never 0, so they are saved with it).</summary>
        public const string RaiderFightingVar = "sc_rfight", RaiderCardioVar = "sc_rcardio";
        /// <summary>SCore's EntityStatsInit: an NPC's stamina max is StaminaMax read over this base.</summary>
        private const float SCoreBase = 100f;
        /// <summary>The Fighting level ScSkills.StampCvars writes: a body that carries it is stamped from its record there.</summary>
        private static readonly string StampedFightingVar = "sc_" + ScNames.SkillKeys[(int)Skill.Fighting];
        private static readonly string StampedCardioVar = "sc_" + ScNames.SkillKeys[(int)Skill.Cardio];

        /// <summary>Vanilla's six melee class perks (0-XNPCCore's melee classes: blades, clubs, sledgehammers, knuckles, spears, batons).</summary>
        internal static readonly string[] Perks = { "perkDeepCuts", "perkPummelPete", "perkSkullCrusher", "perkBrawler", "perkJavelinMaster", "perkElectrocutioner" };
        /// <summary>The top-up cvar for a weapon of that perk (buffSCStamina names the same, in the same order).</summary>
        internal static readonly string[] PerkCvars = { "sc_stamcut_blades", "sc_stamcut_clubs", "sc_stamcut_sledge", "sc_stamcut_knuckles", "sc_stamcut_spears", "sc_stamcut_batons" };
        /// <summary>Vanilla progression.xml: the StaminaLoss cut each of those perks gives at ranks 0-5 (all six alike).</summary>
        internal static readonly float[] PerkCutByRank = { 0f, 0.08f, 0.15f, 0.2f, 0.25f, 0.25f };
        /// <summary>
        /// Review fix L1: the same perks cut a power swing (the secondary action, which 0-XNPCCore charges with "secondary") a
        /// second time - vanilla's tags="secondary" line, -7, -15, -20, -25, -25% - on top of the untagged cut. The power swing's
        /// top-up therefore counts both (TopUpPower), in its own cvar (buffSCStamina's tags="secondary" passives).
        /// </summary>
        internal static readonly float[] PerkPowerCutByRank = { 0f, 0.07f, 0.15f, 0.2f, 0.25f, 0.25f };
        internal static readonly string[] PerkPowerCvars = { "sc_stamcut2_blades", "sc_stamcut2_clubs", "sc_stamcut2_sledge", "sc_stamcut2_knuckles", "sc_stamcut2_spears", "sc_stamcut2_batons" };

        private static int stamps, refreshes, raidersRolled, windedWaits;

        public static void Reset()
        {
            stamps = refreshes = raidersRolled = windedWaits = 0;
        }

        private static int Clamp(int stars) { return Math.Max(1, Math.Min(Member.MaxStars, stars)); }

        /// <summary>Max stamina Cardio adds: StaminaMaxPerStar for each star above the first.</summary>
        public static float MaxBonus(int cardio) { return ScConfig.StaminaMaxPerStar * (Clamp(cardio) - 1); }

        /// <summary>The whole cut Fighting asks for (a fraction): MeleeStaminaCutPerStar a star above the first, at most MeleeStaminaCutMax.</summary>
        public static float TargetCut(int fighting)
        {
            return Mathf.Clamp(ScConfig.MeleeStaminaCutPerStar * (Clamp(fighting) - 1), 0f, ScConfig.MeleeStaminaCutMax);
        }

        /// <summary>That perk's rank on her (its calculated level: books and buffs counted, as the game applies it), 0 without.</summary>
        public static int PerkRank(EntityAlive npc, string perk)
        {
            try
            {
                ProgressionValue pv = npc != null && npc.Progression != null ? npc.Progression.GetProgressionValue(perk) : null;
                return pv != null ? Math.Max(0, pv.CalculatedLevel(npc)) : 0;
            }
            catch (Exception) { return 0; }
        }

        /// <summary>What SC adds over a perk of that rank to reach the target cut: never below 0.</summary>
        public static float TopUp(float target, int rank)
        {
            return Mathf.Max(0f, target - PerkCutByRank[Math.Max(0, Math.Min(PerkCutByRank.Length - 1, rank))]);
        }

        /// <summary>The same for a power swing: over both of the perk's cuts (untagged + secondary), never below 0 (review L1).</summary>
        public static float TopUpPower(float target, int rank)
        {
            int r = Math.Max(0, Math.Min(PerkCutByRank.Length - 1, rank));
            return Mathf.Max(0f, target - PerkCutByRank[r] - PerkPowerCutByRank[r]);
        }

        /// <summary>
        /// The cvars and the buff for these stars, then the stat's max. Where the NPC runs only; a dead body is left alone. Every
        /// value that is 0 is removed (a 0 cvar is not saved, and @cvar reads 0 without it); no stars above 1: no buff.
        /// </summary>
        public static void Stamp(EntityAlive npc, int fighting, int cardio)
        {
            if (npc == null || npc.Buffs == null || npc.isEntityRemote || npc.IsDead()) return;
            float max = MaxBonus(cardio), target = TargetCut(fighting);
            Put(npc, MaxCvar, max);
            Put(npc, CutCvar, -target);
            for (int i = 0; i < Perks.Length; i++)
            {
                int rank = target > 0f ? PerkRank(npc, Perks[i]) : 0;
                Put(npc, PerkCvars[i], target > 0f ? -TopUp(target, rank) : 0f);
                Put(npc, PerkPowerCvars[i], target > 0f ? -TopUpPower(target, rank) : 0f);   // review L1: the power swing's own
            }
            if (max > 0f || target > 0f)
            {
                if (!npc.Buffs.HasBuff(BuffName) && BuffManager.GetBuff(BuffName) != null) npc.Buffs.AddBuff(BuffName);
            }
            else if (npc.Buffs.HasBuff(BuffName)) npc.Buffs.RemoveBuff(BuffName);
            stamps++;
            Refresh(npc);
        }

        private static void Put(EntityAlive npc, string cvar, float v)
        {
            if (Mathf.Abs(v) < 0.0001f) { if (npc.Buffs.HasCustomVar(cvar)) npc.Buffs.RemoveCustomVar(cvar); }
            else if (!npc.Buffs.HasCustomVar(cvar) || npc.Buffs.GetCustomVar(cvar) != v) npc.Buffs.SetCustomVar(cvar, v);
        }

        /// <summary>ScSkills.StampCvars: a member's, a stand-in's, an enclave's or a band's person's own stars.</summary>
        public static void StampMember(Member m, EntityAlive npc)
        {
            if (m == null) return;
            Stamp(npc, m.Stars(Skill.Fighting), m.Stars(Skill.Cardio));
        }

        /// <summary>
        /// One of SC's strangers (its survivor classes on its body, never a raider): the profile's stars. Not for a body that
        /// ScSkills.StampCvars stamped (it carries sc_fighting: a member, a stand-in, an enclave's or a band's person), nor for
        /// one with no profile (1 star each: nothing to add - an old stamp is cleared).
        /// </summary>
        public static void StampProfile(EntityAlive npc)
        {
            if (npc == null || npc.Buffs == null || npc.isEntityRemote || !ScXnpc.IsBody(npc) || ScXnpc.IsRaider(npc)) return;
            if (npc.Buffs.HasCustomVar(StampedFightingVar)) return;
            int f = ScProfile.SkillStars(npc, Skill.Fighting), c = ScProfile.SkillStars(npc, Skill.Cardio);
            if (f <= 0 && c <= 0) { Clear(npc); return; }
            Stamp(npc, Math.Max(1, f), Math.Max(1, c));
        }

        /// <summary>
        /// ScShooting.OnPostInit, for a raider: its Fighting and Cardio stars rolled from its tier once (a raider from before
        /// this round gets them now), then the stamp. tier: 0-2 (ScXnpc.TierOf).
        /// </summary>
        public static void OnRaiderPostInit(EntityAlive e, int tier)
        {
            if (e == null || e.Buffs == null || e.isEntityRemote) return;
            tier = Math.Max(0, Math.Min(2, tier));
            bool rolled = false;
            if (!e.Buffs.HasCustomVar(RaiderFightingVar)) { e.Buffs.SetCustomVar(RaiderFightingVar, Roll(e, ScConfig.RaiderFightingStars, tier)); rolled = true; }
            if (!e.Buffs.HasCustomVar(RaiderCardioVar)) { e.Buffs.SetCustomVar(RaiderCardioVar, Roll(e, ScConfig.RaiderCardioStars, tier)); rolled = true; }
            if (rolled) raidersRolled++;
            Stamp(e, (int)e.Buffs.GetCustomVar(RaiderFightingVar), (int)e.Buffs.GetCustomVar(RaiderCardioVar));
        }

        private static int Roll(EntityAlive e, int[,] table, int tier)
        {
            int lo = table[tier, 0], hi = table[tier, 1];
            return Clamp(e.rand != null ? e.rand.RandomRange(lo, hi + 1) : lo);
        }

        /// <summary>A band's or an enclave's raider: its record's stars (as its Shooting stars), then the stamp.</summary>
        public static void StampRaider(EntityAlive e, int fighting, int cardio)
        {
            if (e == null || e.Buffs == null || e.isEntityRemote) return;
            e.Buffs.SetCustomVar(RaiderFightingVar, Clamp(fighting));
            e.Buffs.SetCustomVar(RaiderCardioVar, Clamp(cardio));
            Stamp(e, fighting, cardio);
        }

        /// <summary>The cvars and the buff off (ScSkills.ClearCvars: a member who leaves), then the stat's max back.</summary>
        public static void Clear(EntityAlive npc)
        {
            if (npc == null || npc.Buffs == null) return;
            if (npc.Buffs.HasCustomVar(MaxCvar)) npc.Buffs.RemoveCustomVar(MaxCvar);
            if (npc.Buffs.HasCustomVar(CutCvar)) npc.Buffs.RemoveCustomVar(CutCvar);
            for (int i = 0; i < PerkCvars.Length; i++) if (npc.Buffs.HasCustomVar(PerkCvars[i])) npc.Buffs.RemoveCustomVar(PerkCvars[i]);
            for (int i = 0; i < PerkPowerCvars.Length; i++) if (npc.Buffs.HasCustomVar(PerkPowerCvars[i])) npc.Buffs.RemoveCustomVar(PerkPowerCvars[i]);
            if (npc.Buffs.HasBuff(BuffName)) npc.Buffs.RemoveBuff(BuffName);
            Refresh(npc);
        }

        /// <summary>
        /// The stamina stat's max from StaminaMax over SCore's base of 100 (SCore's own formula; vanilla's Stat.Tick never runs
        /// for an NPC's stamina), where the NPC runs. A full bar stays full; a lower one is left for 0-XNPCCore's regeneration.
        /// </summary>
        public static void Refresh(EntityAlive npc)
        {
            try
            {
                if (npc == null || npc.isEntityRemote || npc.Stats == null) return;
                Stat st = npc.Stats.Stamina;
                if (st == null) return;                  // not one of SCore's NPCs: no stamina stat
                float max = Mathf.Max(1f, (int)EffectManager.GetValue(PassiveEffects.StaminaMax, null, SCoreBase, npc));
                if (st.BaseMax == max) return;
                bool full = st.Value >= st.ModifiedMax - 0.01f;
                st.BaseMax = max;
                if (full) st.Value = st.ModifiedMax;
                refreshes++;
            }
            catch (Exception e) { ScLog.Once("stamina-refresh", e); }
        }

        /// <summary>
        /// What a swing of her held weapon's first action costs - 0-XNPCCore's SdcsMeleeStamina.Cost, mirrored: StaminaLoss of the
        /// held item over 2 (dynamic melee) or 0 (the older melee action), with the action's tags, times the game's stamina usage
        /// multiplier. withBuffs false: bare, without any buff or perk (the probe's "before"). 0 for anything else. action 1: the power
        /// swing (0-XNPCCore charges it as action 1, with that action's "secondary" tags; the N352 delta review's probe line).
        /// </summary>
        public static float SwingCost(EntityAlive e, bool withBuffs, int action = 0)
        {
            try
            {
                Inventory inv = e != null ? e.inventory : null;
                ItemClass ic = inv != null ? inv.holdingItem : null;
                ItemInventoryData d = inv != null ? inv.holdingItemData : null;
                if (action < 0 || ic == null || ic.Actions == null || ic.Actions.Length <= action || d == null || d.actionData == null || d.actionData.Count <= action) return 0f;
                ItemAction a = ic.Actions[action];
                ItemActionData ad = d.actionData[action];
                float baseCost;
                if (a is ItemActionDynamicMelee) baseCost = 2f;
                else if (a is ItemActionMelee) baseCost = 0f;
                else return 0f;
                return EffectManager.GetValue(PassiveEffects.StaminaLoss, d.itemValue, baseCost, e, null, ad != null ? ad.ActionTags : default(FastTags<TagGroup.Global>),
                                              calcProgression: withBuffs, calcBuffs: withBuffs) * ItemActionAttack.StaminaUsageMultiplier;
            }
            catch (Exception ex) { ScLog.Once("stamina-cost", ex); return 0f; }
        }

        /// <summary>Too winded to swing her held melee weapon: less stamina than a swing costs (0-XNPCCore refuses it). The host's.</summary>
        public static bool Winded(EntityAlive e)
        {
            if (e == null || e.isEntityRemote || e.Stats == null || e.Stats.Stamina == null) return false;
            float cost = SwingCost(e, true);
            // review N1: a swing that costs more than her whole bar could never come back - not "winded", or the no-swing and
            // last-stand clocks would wait forever (only an extreme rationing setting gets there)
            if (cost > e.Stats.Stamina.ModifiedMax) return false;
            return cost > 0f && e.Stats.Stamina.Value < cost;
        }

        /// <summary>ScArms R2: a no-swing clock held for breath, not for a fence (counted for the probe).</summary>
        internal static void NoteWindedWait() { windedWaits++; }

        /// <summary>
        /// The talk card's stamina: the live stat where the body runs (single player, the host); on a client, which is not sent
        /// an NPC's stamina, the full bar her Cardio stars give.
        /// </summary>
        public static void ForCard(EntityAlive npc, Member shown, out float now, out float max)
        {
            if (npc != null && !npc.isEntityRemote && npc.Stats != null && npc.Stats.Stamina != null)
            {
                now = npc.Stats.Stamina.Value;
                max = npc.Stats.Stamina.ModifiedMax;
                return;
            }
            max = SCoreBase + MaxBonus(shown != null ? shown.Stars(Skill.Cardio) : 1);
            now = max;
        }

        /// <summary>Her stars for a skill and where they came from (member, stamped, profile, raider, none).</summary>
        public static int StarsOf(EntityAlive e, Skill s, out string source)
        {
            source = "none";
            if (e == null || e.Buffs == null) return 1;
            Member m = ScRegistry.Loaded ? ScRegistry.GetMember(e.entityId) : null;
            if (m != null) { source = "member"; return m.Stars(s); }
            string stamped = s == Skill.Fighting ? StampedFightingVar : StampedCardioVar;
            if (e.Buffs.HasCustomVar(stamped)) { source = "stamped"; return Clamp((int)e.Buffs.GetCustomVar(stamped)); }
            int p = ScProfile.SkillStars(e, s);
            if (p > 0) { source = "profile"; return p; }
            string rv = s == Skill.Fighting ? RaiderFightingVar : RaiderCardioVar;
            if (e.Buffs.HasCustomVar(rv)) { source = "raider"; return Clamp((int)e.Buffs.GetCustomVar(rv)); }
            return 1;
        }

        private static string F(float v) { return v.ToString("0.#", CultureInfo.InvariantCulture); }
        private static string Pct(float v) { return (100f * v).ToString("0.#", CultureInfo.InvariantCulture) + "%"; }

        /// <summary>sc stamina &lt;id|name&gt;: one NPC in full.</summary>
        public static string Describe(EntityAlive e)
        {
            if (e == null) return "-";
            var sb = new StringBuilder();
            sb.Append(ScCommunity.DisplayName(e)).Append(" (").Append(e.entityId).Append(')');
            string fs, cs;
            int f = StarsOf(e, Skill.Fighting, out fs), c = StarsOf(e, Skill.Cardio, out cs);
            sb.Append(": Fighting ").Append(f).Append(" (").Append(fs).Append("), Cardio ").Append(c).Append(" (").Append(cs).Append(')');
            Stat st = e.Stats != null ? e.Stats.Stamina : null;
            if (st == null) return sb.Append("; no stamina stat (not one of SCore's NPCs)").ToString();
            if (e.isEntityRemote) sb.Append("; remote here (the server runs her stamina)");
            sb.Append("; stamina ").Append(F(st.Value)).Append('/').Append(F(st.ModifiedMax)).Append(" (base max ").Append(F(st.BaseMax))
              .Append(", SCore's first max ").Append(F(st.OriginalMax)).Append(')');
            bool buff = e.Buffs != null && e.Buffs.HasBuff(BuffName);
            sb.Append("; ").Append(BuffName).Append(buff ? " on" : " off").Append(": +").Append(F(e.Buffs != null ? e.Buffs.GetCustomVar(MaxCvar) : 0f))
              .Append(" max, cut ").Append(Pct(-(e.Buffs != null ? e.Buffs.GetCustomVar(CutCvar) : 0f))).Append(" (target ").Append(Pct(TargetCut(f))).Append(')');
            var perks = new List<string>();
            for (int i = 0; i < Perks.Length; i++)
            {
                int r = PerkRank(e, Perks[i]);
                float top = e.Buffs != null ? -e.Buffs.GetCustomVar(PerkCvars[i]) : 0f;
                float top2 = e.Buffs != null ? -e.Buffs.GetCustomVar(PerkPowerCvars[i]) : 0f;
                int rc = Math.Max(0, Math.Min(r, PerkCutByRank.Length - 1));
                if (r > 0 || top > 0f || top2 > 0f)
                    perks.Add(Perks[i] + " rank " + r + " (" + Pct(PerkCutByRank[rc]) + ") + SC " + Pct(top) + ", power swing (" + Pct(PerkCutByRank[rc] + PerkPowerCutByRank[rc]) + ") + SC " + Pct(top2));
            }
            sb.Append("; class perks: ").Append(perks.Count > 0 ? string.Join(", ", perks.ToArray()) : "none");
            string held = e.inventory != null && e.inventory.holdingItem != null ? e.inventory.holdingItem.GetItemName() : "?";
            float with = SwingCost(e, true), without = SwingCost(e, false);
            sb.Append("; holds '").Append(held).Append('\'');
            if (with > 0f || without > 0f)
            {
                sb.Append(": a swing costs ").Append(F(with)).Append(" (").Append(F(without)).Append(" bare: no perk, no buff)").Append(Winded(e) ? " - WINDED" : "");
                if (with > st.ModifiedMax) sb.Append(" - more than her whole bar: she cannot swing it");
                float pw = SwingCost(e, true, 1), pwo = SwingCost(e, false, 1);
                if (pw > 0f || pwo > 0f) sb.Append("; a power swing costs ").Append(F(pw)).Append(" (").Append(F(pwo)).Append(" bare)");
            }
            else sb.Append(": no melee stamina cost");
            return sb.ToString();
        }

        /// <summary>sc stamina: the settings, the counters, then each loaded member and each of SC's bodies within 60 m of the sender.</summary>
        public static void ConsoleCmd(List<string> p, Action<string> output, EntityPlayer me, Func<string, EntityAlive> find)
        {
            ScConfig.EnsureParsed();
            if (p.Count >= 2)
            {
                EntityAlive one = find != null ? find(p[1]) : null;
                if (one == null) { output("[SC] no loaded NPC '" + p[1] + "'"); return; }
                output("[SC] " + Describe(one));
                return;
            }
            output("[SC] stamina (round N352): +" + F(ScConfig.StaminaMaxPerStar) + " max a Cardio star, swing cost -" + Pct(ScConfig.MeleeStaminaCutPerStar)
                   + " a Fighting star up to " + Pct(ScConfig.MeleeStaminaCutMax) + " (a weapon perk's cut topped up, never stacked); raiders by tier: Fighting "
                   + ScConfig.RaiderFightingStars[0, 0] + "-" + ScConfig.RaiderFightingStars[0, 1] + "/" + ScConfig.RaiderFightingStars[1, 0] + "-" + ScConfig.RaiderFightingStars[1, 1]
                   + "/" + ScConfig.RaiderFightingStars[2, 0] + "-" + ScConfig.RaiderFightingStars[2, 1] + ", Cardio "
                   + ScConfig.RaiderCardioStars[0, 0] + "-" + ScConfig.RaiderCardioStars[0, 1] + "/" + ScConfig.RaiderCardioStars[1, 0] + "-" + ScConfig.RaiderCardioStars[1, 1]
                   + "/" + ScConfig.RaiderCardioStars[2, 0] + "-" + ScConfig.RaiderCardioStars[2, 1]
                   + "; this session: " + stamps + " stamp(s), " + refreshes + " max change(s), " + raidersRolled + " raider(s) rolled, "
                   + windedWaits + " cornered no-swing tick(s) held for breath");
            var seen = new HashSet<int>();
            if (ScRegistry.Loaded)
            {
                foreach (Member m in ScRegistry.Members.Values)
                {
                    EntityAlive e = ScCommunity.FindNpc(m.Id);
                    if (e == null) continue;
                    seen.Add(e.entityId);
                    output("[SC]   " + Describe(e));
                }
            }
            World w = ScCommunity.World;
            if (w == null || me == null) return;
            for (int i = 0; i < w.Entities.list.Count; i++)
            {
                EntityAlive e = w.Entities.list[i] as EntityAlive;
                if (e == null || e.IsDead() || seen.Contains(e.entityId) || !ScXnpc.IsBody(e)) continue;
                if ((e.position - me.position).sqrMagnitude > 60f * 60f) continue;
                output("[SC]   " + Describe(e));
            }
        }
    }
}
