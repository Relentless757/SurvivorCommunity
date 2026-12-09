using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FB2 (2026-12-08, FACILITY_BONUSES_PLAN.md 2.3-2.6; the user's answers Q105-Q108): the Firing Range's and the Fighting
    /// Gym's passive bonuses, for the whole community, from the level that works now (ScFacilityKinds.Effective: a stopped
    /// facility gives none). Every number is a setting (ScConfigFacilityBonus.cs) and 0 turns that bonus off.
    ///
    /// - Range level 1 and up: members' Shooting and Wits XP (AddXp); the player's ranged kill XP and looting XP (vanilla's
    ///   PlayerExpGain, buffSCFacilityBonus); the cvars sc_fac_xpguns and sc_fac_xploot for other mods.
    /// - Gym level 1 and up: members' Fighting XP and max health (buffSCSkills' sc_fachp); the player's melee, tool and bare-hand
    ///   kill XP and max health; the cvar sc_fac_xpmelee.
    /// - Gym level GymBonusLevel2 and up: members' Cardio XP; injuries avoided by members (DodgeInjury, at every place that marks
    ///   a member injured) and by the player (BuffResistance on vanilla's injury triggers); the cvar sc_fac_xpbody.
    ///
    /// Members read their own community (ScRegistry.Use(m)); each player gets their own community's values (ScActivities.KeepBuffs
    /// runs in each community's tick for its players). The server works it all out; a client only shows it on the Facilities tab,
    /// from its copy of the levels and the stopped flags. Nothing new goes on the wire and nothing new is saved.
    /// </summary>
    public static class ScFacilityBonus
    {
        /// <summary>The hidden player buff (Config/buffs.xml): every line is valued by one of the cvars below.</summary>
        public const string PlayerBuff = "buffSCFacilityBonus";
        /// <summary>buffSCSkills' HealthMax base_add on members.</summary>
        public const string MemberHealthCvar = "sc_fachp";
        public const string KillRangedCvar = "sc_fac_killranged", KillMeleeCvar = "sc_fac_killmelee", LootCvar = "sc_fac_loot",
                            PlayerHealthCvar = "sc_fac_php", InjuryAddCvar = "sc_fac_inja", InjuryPercCvar = "sc_fac_injp",
                            XpGunsCvar = "sc_fac_xpguns", XpMeleeCvar = "sc_fac_xpmelee", XpBodyCvar = "sc_fac_xpbody",
                            XpLootCvar = "sc_fac_xploot";
        /// <summary>The player's cvars, in PlayerValuesFor's order.</summary>
        public static readonly string[] PlayerCvars =
        {
            KillRangedCvar, KillMeleeCvar, LootCvar, PlayerHealthCvar, InjuryAddCvar, InjuryPercCvar,
            XpGunsCvar, XpMeleeCvar, XpBodyCvar, XpLootCvar,
        };

        // ------------------------------------------------------------------ which bonuses work (the community in scope) ----

        /// <summary>The Range's bonuses: its level that works now is 1 or more (any machine; a client reads its copy).</summary>
        public static bool RangeOn() { return ScFacilityKinds.Working(ScRange.Id); }

        /// <summary>The Gym's first bonuses: its level that works now is 1 or more.</summary>
        public static bool GymOn() { return ScFacilityKinds.Working(ScGym.Id); }

        /// <summary>The Gym's second bonuses: its level that works now is GymBonusLevel2 or more.</summary>
        public static bool Gym2On() { return ScFacilityKinds.Effective(ScGym.Id) >= Math.Max(1, ScConfig.GymBonusLevel2); }

        /// <summary>
        /// A member of a community's roster (not an enclave's or a band's person, whose Member is never in one): only they get the
        /// community's bonuses.
        /// </summary>
        public static bool InRoster(Member m)
        {
            return m != null && ReferenceEquals(ScRegistry.GetMember(m.Id), m);
        }

        // ------------------------------------------------------------------ members ----

        /// <summary>The member XP factor of skill s with these bonuses working (pure).</summary>
        public static float XpMultFor(Skill s, bool range, bool gym, bool gym2)
        {
            switch (s)
            {
                case Skill.Shooting: return range ? 1f + ScConfig.RangeShootingXpBonus : 1f;
                case Skill.Wits: return range ? 1f + ScConfig.RangeWitsXpBonus : 1f;
                case Skill.Fighting: return gym ? 1f + ScConfig.GymFightingXpBonus : 1f;
                case Skill.Cardio: return gym2 ? 1f + ScConfig.GymCardioXpBonus : 1f;
            }
            return 1f;
        }

        /// <summary>ScSkills.AddXp: her community's Range and Gym factor on skill s (1 for anyone not in a roster).</summary>
        public static float XpMult(Member m, Skill s)
        {
            try
            {
                if (!InRoster(m)) return 1f;
                using (ScRegistry.Use(m)) return XpMultFor(s, RangeOn(), GymOn(), Gym2On());
            }
            catch (Exception e)
            {
                ScLog.Once("fb2-xpmult", e);
                return 1f;
            }
        }

        /// <summary>
        /// sc_fachp for a member whose Cardio health bonus is healthBonus (ScSkills.HealthBonus), pure. buffSCSkills' HealthMax
        /// perc_add @sc_hp scales a base_add too (vanilla's GetValue: (base + adds) x (1 + percs)), so the cvar is GymMemberHealth
        /// divided by (1 + sc_hp): her max health rises by exactly GymMemberHealth whatever her stars. A hair over, so the int
        /// health the game shows never truncates to one below.
        /// </summary>
        public static float MemberHealthFor(float healthBonus, bool gym)
        {
            if (!gym || ScConfig.GymMemberHealth <= 0) return 0f;
            float scale = 1f + healthBonus;
            if (scale <= 0.01f) scale = 0.01f;
            return ScConfig.GymMemberHealth / scale + HealthNudge;
        }

        /// <summary>What MemberHealthFor adds over the exact share (never shows: under 0.02 max health at 7 stars).</summary>
        public const float HealthNudge = 0.01f;

        /// <summary>sc_fachp for this member: her community's Gym (0 for anyone not in a roster).</summary>
        public static float MemberHealth(Member m)
        {
            try
            {
                if (!InRoster(m)) return 0f;
                using (ScRegistry.Use(m)) return MemberHealthFor(ScSkills.HealthBonus(m), GymOn());
            }
            catch (Exception e)
            {
                ScLog.Once("fb2-memberhealth", e);
                return 0f;
            }
        }

        /// <summary>ScSkills.StampCvars and the re-stamp: her sc_fachp. Current health is never topped up; losing the bonus
        /// lowers the max and vanilla's Stat.Tick brings a higher current health down to it, no damage.</summary>
        public static void StampMember(Member m, EntityAlive npc)
        {
            if (npc == null || npc.Buffs == null) return;
            float v = MemberHealth(m);
            if (npc.Buffs.GetCustomVar(MemberHealthCvar) != v) npc.Buffs.SetCustomVar(MemberHealthCvar, v);
        }

        /// <summary>
        /// The six places that mark a member injured call this first: true when the Gym's level-2 bonus spares her this time
        /// (GymInjuryCut, rolled once; one log line), and the caller leaves Member.Injured as it was. Never with the bonus off,
        /// below GymBonusLevel2, or for anyone not in a roster. why: the log line's reason.
        /// </summary>
        public static bool DodgeInjury(Member m, string why)
        {
            try
            {
                if (!InRoster(m) || ScConfig.GymInjuryCut <= 0f) return false;
                using (ScRegistry.Use(m))
                {
                    if (!Gym2On()) return false;
                    float roll = Roll();
                    if (roll >= ScConfig.GymInjuryCut) return false;
                    dodged++;
                    ScLog.Out("facility bonus: " + m.Name + " avoided an injury (" + why + ") - the Gym's level " + Math.Max(1, ScConfig.GymBonusLevel2)
                              + " bonus, " + Pct(ScConfig.GymInjuryCut) + "% (roll " + roll.ToString("0.000", CultureInfo.InvariantCulture) + ")");
                    return true;
                }
            }
            catch (Exception e)
            {
                ScLog.Once("fb2-dodge", e);
                return false;
            }
        }

        /// <summary>The fallback dice when there is no world (a test harness may seed it).</summary>
        private static Random fallback = new Random();
        private static int dodged;

        /// <summary>Injuries avoided this session (sc status).</summary>
        public static int Dodged { get { return dodged; } }

        private static float Roll()
        {
            World w = ScCommunity.World;
            GameRandom r = w != null ? w.GetGameRandom() : null;
            return r != null ? r.RandomFloat : (float)fallback.NextDouble();
        }

        // ------------------------------------------------------------------ the player ----

        /// <summary>
        /// The player's cvars (PlayerCvars' order) with these bonuses working, pure; each 0 when off. The injury pair makes
        /// vanilla's BuffResistance R into (R + a) x (1 + p) with a = c / (1 - c) and p = -c (c = GymInjuryCut): (R + a)(1 - c) =
        /// R(1 - c) + c, so the chance of the injury, 1 - R, becomes (1 - c)(1 - R) - a share c fewer - while R is 0 to 1.
        /// </summary>
        public static float[] PlayerValuesFor(bool range, bool gym, bool gym2)
        {
            float cut = Math.Max(0f, Math.Min(0.9f, ScConfig.GymInjuryCut));
            return new[]
            {
                range ? ScConfig.RangeKillXpBonus : 0f,
                gym ? ScConfig.GymKillXpBonus : 0f,
                range ? ScConfig.RangeLootXpBonus : 0f,
                gym ? (float)ScConfig.GymPlayerHealth : 0f,
                gym2 && cut > 0f ? cut / (1f - cut) : 0f,
                gym2 && cut > 0f ? -cut : 0f,
                range ? ScConfig.RangeSkillXpBonus : 0f,
                gym ? ScConfig.GymSkillXpBonus : 0f,
                gym2 ? ScConfig.GymBodyXpBonus : 0f,
                range ? ScConfig.RangeLootSkillXpBonus : 0f,
            };
        }

        /// <summary>The player's cvars for the community in scope.</summary>
        public static float[] PlayerValues()
        {
            return PlayerValuesFor(RangeOn(), GymOn(), Gym2On());
        }

        /// <summary>
        /// ScActivities.KeepBuffs (every 2 s, each community's players in its own tick) and the re-stamp: the cvars, then the
        /// buff on while any is not 0 and off when none is. Server-side SetCustomVar and AddBuff / RemoveBuff on a remote player
        /// reach their client (NetPackageModifyCVar, NetPackageAddRemoveBuff); a remote player's cvar is set to 0 rather than
        /// removed, as a removal never reaches the client (ScActivities.Keep's rule).
        /// </summary>
        public static void KeepPlayer(EntityAlive e, float[] values)
        {
            if (e == null || e.Buffs == null || values == null) return;
            bool any = false, remote = e is EntityPlayer && !(e is EntityPlayerLocal);
            for (int i = 0; i < PlayerCvars.Length && i < values.Length; i++)
            {
                string cvar = PlayerCvars[i];
                float v = values[i];
                if (v != 0f)
                {
                    any = true;
                    if (e.Buffs.GetCustomVar(cvar) != v) e.Buffs.SetCustomVar(cvar, v);
                }
                else if (remote) { if (e.Buffs.GetCustomVar(cvar) != 0f) e.Buffs.SetCustomVar(cvar, 0f); }
                else if (e.Buffs.HasCustomVar(cvar)) e.Buffs.RemoveCustomVar(cvar);
            }
            bool has = e.Buffs.HasBuff(PlayerBuff);
            if (any && !has && BuffManager.GetBuff(PlayerBuff) != null) e.Buffs.AddBuff(PlayerBuff);
            else if (!any && has) e.Buffs.RemoveBuff(PlayerBuff);
        }

        /// <summary>Every player of the community in scope who is online.</summary>
        public static int KeepPlayers(float[] values)
        {
            int n = 0;
            List<EntityPlayer> all = ScPlayers.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == null || !ScPlayers.InCommunity(all[i])) continue;
                KeepPlayer(all[i], values);
                n++;
            }
            return n;
        }

        // ------------------------------------------------------------------ the re-stamp (server, each community's tick) ----

        /// <summary>One community's last signature and its generation (one row per community, ScHomeState).</summary>
        private sealed class StampState
        {
            public string Sig;
            public int Generation;
        }
        private static readonly ScHomeState<StampState> homes = new ScHomeState<StampState>();

        /// <summary>The bonus generation of the community in scope: +1 each time what its bonuses give changes.</summary>
        public static int Generation { get { return homes.Current.Generation; } }

        /// <summary>
        /// Everything a stamp depends on but a member's own stars: which bonuses work and every value they give. A level bought
        /// or lost, a stop, a Repair or another setting changes it.
        /// </summary>
        public static string SignatureFor(bool range, bool gym, bool gym2)
        {
            var sb = new StringBuilder();
            sb.Append(range ? 'R' : '-').Append(gym ? 'G' : '-').Append(gym2 ? '2' : '-');
            foreach (Skill s in new[] { Skill.Cardio, Skill.Wits, Skill.Fighting, Skill.Shooting })
                sb.Append('|').Append(XpMultFor(s, range, gym, gym2).ToString("R", CultureInfo.InvariantCulture));
            sb.Append('|').Append(MemberHealthFor(0f, gym).ToString("R", CultureInfo.InvariantCulture));
            foreach (float v in PlayerValuesFor(range, gym, gym2)) sb.Append('|').Append(v.ToString("R", CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        /// <summary>
        /// ScTicker.TickCommunity, every second in the community's scope (server): when the signature changed since the last
        /// second, the generation goes up and the loaded members' sc_fachp and the community's players' buff are stamped again at
        /// once (KeepBuffs keeps the players every 2 s anyway; a member who loads later is stamped at her relink). One log line.
        /// </summary>
        public static void Tick()
        {
            try
            {
                if (!ScRegistry.Loaded) return;
                bool range = RangeOn(), gym = GymOn(), gym2 = Gym2On();
                string sig = SignatureFor(range, gym, gym2);
                StampState st = homes.Current;
                if (sig == st.Sig) return;
                bool first = st.Sig == null;
                st.Sig = sig;
                st.Generation++;
                int members = Restamp();
                int players = KeepPlayers(PlayerValuesFor(range, gym, gym2));
                ScLog.Out("facility bonuses" + (ScCommunities.Count > 1 ? " (" + ScRegistry.Current.Label + ")" : "") + (first ? " at load" : " changed")
                          + ", generation " + st.Generation + ": range " + (range ? "on" : "off") + ", gym " + (gym ? "on" : "off") + ", gym level "
                          + Math.Max(1, ScConfig.GymBonusLevel2) + " " + (gym2 ? "on" : "off") + " - stamped " + members + " loaded member(s) and "
                          + players + " player(s)");
            }
            catch (Exception e)
            {
                ScLog.Once("fb2-tick", e);
            }
        }

        /// <summary>The loaded members of the community in scope: their sc_fachp again. How many.</summary>
        private static int Restamp()
        {
            int n = 0;
            foreach (Member m in ScRegistry.Members.Values)
            {
                EntityAlive npc = ScNpc.Find(m.Id);              // never forces a body that is still being built
                if (npc == null || npc.IsDead()) continue;
                StampMember(m, npc);
                n++;
            }
            return n;
        }

        public static void Reset()
        {
            homes.Reset();
            dodged = 0;
        }

        // ------------------------------------------------------------------ the Facilities tab (any machine) ----

        /// <summary>
        /// The Range's or the Gym's bonus lines for the top of its About text, colored as the tab's facts: Good while it applies,
        /// Dim until it does (no level yet, or below GymBonusLevel2), Off and said so while the facility is stopped. A bonus of 0
        /// is not listed, and a line with nothing in it is left out. "" for any other facility.
        /// </summary>
        public static string TabLines(string id)
        {
            bool stopped = ScFacilityKinds.Stopped(id);
            int level = ScFacilityKinds.Effective(id);
            var sb = new StringBuilder();
            if (id == ScRange.Id)
            {
                Line(sb, 1, level, stopped,
                     new[] { Xp(ScConfig.RangeShootingXpBonus, "scSkillShooting"), Xp(ScConfig.RangeWitsXpBonus, "scSkillWits") },
                     new[] { Part("scUiFacBonusKillRanged", ScConfig.RangeKillXpBonus), Part("scUiFacBonusLoot", ScConfig.RangeLootXpBonus) });
            }
            else if (id == ScGym.Id)
            {
                Line(sb, 1, level, stopped,
                     new[] { Xp(ScConfig.GymFightingXpBonus, "scSkillFighting"), Health(ScConfig.GymMemberHealth) },
                     new[] { Part("scUiFacBonusKillMelee", ScConfig.GymKillXpBonus), Health(ScConfig.GymPlayerHealth) });
                string injury = ScConfig.GymInjuryCut > 0f ? Fmt("scUiFacBonusInjury", Pct(ScConfig.GymInjuryCut)) : null;
                Line(sb, Math.Max(1, ScConfig.GymBonusLevel2), level, stopped,
                     new[] { Xp(ScConfig.GymCardioXpBonus, "scSkillCardio"), injury }, new[] { injury });
            }
            return sb.ToString();
        }

        /// <summary>One bonus line: "Bonus: members {0}; you {1}", or "Bonus at level N: ..." for a level above 1.</summary>
        private static void Line(StringBuilder sb, int need, int level, bool stopped, string[] members, string[] you)
        {
            string m = Join(members), y = Join(you);
            if (m.Length == 0 && y.Length == 0) return;
            string what = m.Length > 0 && y.Length > 0 ? Fmt("scUiFacBonusBoth", m, y) : m.Length > 0 ? Fmt("scUiFacBonusMembers", m) : Fmt("scUiFacBonusYou", y);
            string text = need <= 1 ? Fmt(stopped ? "scUiFacBonusStopped" : "scUiFacBonus", what)
                                    : Fmt(stopped ? "scUiFacBonusAtStopped" : "scUiFacBonusAt", need, what);
            string color = stopped ? ScFacilityTab.Off : level >= need ? ScFacilityTab.Good : ScFacilityTab.Dim;
            if (sb.Length > 0) sb.Append('\n');
            sb.Append('[').Append(Hex(color)).Append(']').Append(text).Append("[-]");
        }

        private static string Join(string[] parts)
        {
            var keep = new List<string>();
            foreach (string p in parts) if (!string.IsNullOrEmpty(p)) keep.Add(p);
            return string.Join(", ", keep.ToArray());
        }

        private static string Xp(float bonus, string skillKey)
        {
            return bonus > 0f ? Fmt("scUiFacBonusXp", Pct(bonus), Localization.Get(skillKey)) : null;
        }

        private static string Part(string key, float bonus) { return bonus > 0f ? Fmt(key, Pct(bonus)) : null; }

        private static string Health(int add) { return add > 0 ? Fmt("scUiFacBonusHealth", add) : null; }

        /// <summary>A fraction as a percent: 0.25 -> "25", 0.125 -> "12.5".</summary>
        public static string Pct(float f) { return (f * 100f).ToString("0.#", CultureInfo.InvariantCulture); }

        private static string Fmt(string key, params object[] args)
        {
            try { return string.Format(Localization.Get(key), args); }
            catch (FormatException) { return Localization.Get(key); }
        }

        /// <summary>"142,208,108,255" -> "8ED06C" (the BBCode color of a label's text).</summary>
        private static string Hex(string rgba)
        {
            string[] p = (rgba ?? "").Split(',');
            if (p.Length < 3) return "FFFFFF";
            var sb = new StringBuilder();
            for (int i = 0; i < 3; i++)
            {
                int v;
                int.TryParse(p[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v);
                sb.Append(Math.Max(0, Math.Min(255, v)).ToString("X2", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }
    }
}
