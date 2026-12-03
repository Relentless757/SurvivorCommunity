using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FA2a (2026-12-02; FACILITIES_PLAN.md section 2d, decision 3, built as recommended behind LatrineSickness): latrine
    /// sickness. While the base is short of latrines (ScLatrine: need minus usable, from LatrineFromMembers members), at each
    /// rollover every resident at home who was not sick when it began rolls LatrineSickChance x the latrines missing x her
    /// SicknessMult (Iron Stomach 0). Sick: Member.Sick days left (LatrineSickDays), counted down at each rollover; mood
    /// -LatrineSickMood; no supply runs, no watch, no work shift; not fit for the defense rating. At the rollover the sick are
    /// treated before the injured: the Infirmary's free care (at home), else a heal from a Meds bundle, cures her (ScStockpile.
    /// DailyConsume, through ScInfirmary.Step); Treat everyone does the same at once. Saved as sick=N in her [member] block (clients
    /// get it: the card's "Sick (2 days)"); an older build ignores it, and she is well there. The server owns every write.
    /// </summary>
    public static class ScSickness
    {
        // ------------------------------------------------------------------ the rules (pure) ----

        /// <summary>Latrines missing: needed minus usable (dirty ones are not usable), never below 0.</summary>
        public static int Missing(int need, int usable) { return Math.Max(0, need - Math.Max(0, usable)); }

        /// <summary>One member's chance at a rollover: chance x missing x mult, from 0 to 1 (0 with nothing missing).</summary>
        public static float ChanceFor(float chance, int missing, float mult)
        {
            if (missing <= 0 || chance <= 0f || mult <= 0f) return 0f;
            float p = chance * missing * mult;
            return p >= 1f ? 1f : p;
        }

        /// <summary>
        /// Does she roll at this rollover? Sickness on, a resident at home who is not missing, and not sick when the rollover began
        /// (one cured at this rollover does not fall sick again at it).
        /// </summary>
        public static bool Rolls(bool on, bool residentAtHome, bool sickAtStart)
        {
            return on && residentAtHome && !sickAtStart;
        }

        // ------------------------------------------------------------------ a member ----

        /// <summary>Sick now (any machine: a client reads its copy). LatrineSickness off: nobody is.</summary>
        public static bool IsSick(Member m)
        {
            return m != null && m.Sick > 0 && ScConfig.LatrineSickness;
        }

        /// <summary>ScMorale.Recompute: her mood term while sick (-LatrineSickMood), else 0.</summary>
        public static int MoodTerm(Member m)
        {
            return IsSick(m) ? -Math.Max(0, ScConfig.LatrineSickMood) : 0;
        }

        /// <summary>"Sick (2 days)" / "Sick (1 day)" for the card and the roster; "" when she is well.</summary>
        public static string StatusText(Member m)
        {
            if (!IsSick(m)) return "";
            return m.Sick == 1 ? Localization.Get("scStSickOne") : string.Format(Localization.Get("scStSick"), m.Sick);
        }

        /// <summary>A resident at home who is not missing (the roll's and the Infirmary's "at home").</summary>
        public static bool AtHome(Member m)
        {
            return m != null && m.Status == MemberStatus.Resident && !ScMissing.IsMissing(m);
        }

        /// <summary>Server: she is well again (a cure, Treat everyone, the console).</summary>
        public static void Cure(Member m)
        {
            if (m != null) m.Sick = 0;
        }

        // ------------------------------------------------------------------ the rollover (ScStockpile.DailyConsume) ----

        /// <summary>
        /// The rollover's first step: who was sick when it began (no new roll for her today), then every sickness counts down a day.
        /// With LatrineSickness off nobody stays sick. Server only.
        /// </summary>
        public static HashSet<int> CountDown()
        {
            var atStart = new HashSet<int>();
            if (!ScRegistry.Loaded) return atStart;
            foreach (Member m in ScRegistry.Members.Values)
            {
                if (m.Sick <= 0) continue;
                atStart.Add(m.Id);
                m.Sick = ScConfig.LatrineSickness ? Math.Max(0, m.Sick - 1) : 0;
            }
            return atStart;
        }

        /// <summary>
        /// The rollover's new sickness (after the day's care): while latrines are short, each member who rolls (Rolls) may fall sick
        /// for LatrineSickDays days. One on a work shift comes off it (a sick guard is relieved by the watch's own tick). The day's
        /// line names who fell sick. Returns how many did. Server only; never throws.
        /// </summary>
        public static int Roll(int day, StringBuilder lines, HashSet<int> sickAtStart, GameRandom rnd)
        {
            int fell = 0;
            try
            {
                if (!ScRegistry.Loaded || !ScConfig.LatrineSickness) return 0;
                ScLatrine.Facts f = ScLatrine.Now();
                int missing = Missing(f.Need, f.Usable);
                if (f.Need <= 0 || missing <= 0) return 0;
                var names = new List<string>();
                foreach (Member m in new List<Member>(ScRegistry.Members.Values))
                {
                    // review nit: one sick now never rolls (sc sick roll passes no sickAtStart) - she keeps her days
                    if (!Rolls(true, AtHome(m), (sickAtStart != null && sickAtStart.Contains(m.Id)) || m.Sick > 0)) continue;
                    float p = ChanceFor(ScConfig.LatrineSickChance, missing, ScTraitEffects.SicknessMult(m));
                    if (p <= 0f || ScTraitEffects.Rand01(rnd) >= p) continue;
                    m.Sick = Math.Max(1, ScConfig.LatrineSickDays);
                    fell++;
                    names.Add(m.Name);
                    ScLog.Out("sickness: " + m.Name + " fell sick on day " + day + " (" + missing + " latrine(s) missing, chance "
                              + (p * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%) - sick for " + m.Sick + " day(s)");
                    // FA2a re-check: a work shift only (a talk hold keeps its link, as in ScWork.Tick)
                    if (ScWork.OnWorkShift(m.Id)) ScWork.End(m, ScCommunity.FindNpc(m.Id), "sick", true);
                }
                if (names.Count > 0 && lines != null)
                    Append(lines, string.Format(Localization.Get("scDailySickNew"), string.Join(", ", names.ToArray()), missing));
            }
            catch (Exception e)
            {
                ScLog.Once("sickness-roll", e);
            }
            return fell;
        }

        internal static void Append(StringBuilder lines, string text)
        {
            if (lines == null || string.IsNullOrEmpty(text)) return;
            if (lines.Length > 0) lines.Append(' ');
            lines.Append(text);
        }

        /// <summary>sc sick / sc facility: the community's sick and the roll's figures now.</summary>
        public static string ConsoleLine()
        {
            ScLatrine.Facts f = ScLatrine.Now();
            int missing = Missing(f.Need, f.Usable), sick = 0;
            var who = new List<string>();
            foreach (Member m in ScRegistry.Members.Values)
                if (IsSick(m)) { sick++; who.Add(m.Name + " " + m.Sick + "d"); }
            return "sickness " + (ScConfig.LatrineSickness ? "on" : "OFF") + ": " + sick + " sick" + (who.Count > 0 ? " (" + string.Join(", ", who.ToArray()) + ")" : "")
                   + "; latrines needed " + f.Need + ", usable " + f.Usable + ", missing " + missing + " - a resident's chance at the rollover "
                   + (ChanceFor(ScConfig.LatrineSickChance, missing, 1f) * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "% (x her SicknessMult)";
        }
    }
}
