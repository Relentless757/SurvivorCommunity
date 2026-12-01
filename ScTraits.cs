using System;
using System.Collections.Generic;

namespace SurvivorCommunity
{
    /// <summary>Trait rolling and the aggregation of a member's trait modifiers (definitions come from ScConfig).</summary>
    public static class ScTraits
    {
        public const string BuffPrefix = "traitSC_";

        public static TraitDef Find(string name)
        {
            for (int i = 0; i < ScConfig.Traits.Count; i++)
            {
                if (string.Equals(ScConfig.Traits[i].Name, name, StringComparison.OrdinalIgnoreCase)) return ScConfig.Traits[i];
            }
            return null;
        }

        /// <summary>
        /// Rolls N distinct traits by weight (or fewer when the table is short). Round m1t (T1): a pick takes every trait it
        /// excludes (excludes=, two-way since LinkExclusions) out of the pool, so no two conflicting traits are rolled together.
        /// </summary>
        public static List<string> Roll(int count, GameRandom rnd)
        {
            var result = new List<string>();
            var pool = new List<TraitDef>(ScConfig.Traits);
            pool.RemoveAll(t => t.Weight <= 0 || t.Hidden > 0);     // round H1: a hidden trait rolls only at the join (ScHidden)
            while (result.Count < count && pool.Count > 0)
            {
                int total = 0;
                for (int i = 0; i < pool.Count; i++) total += pool[i].Weight;
                int pick = rnd.RandomRange(0, total);
                int idx = 0;
                for (int i = 0; i < pool.Count; i++)
                {
                    pick -= pool[i].Weight;
                    if (pick < 0) { idx = i; break; }
                }
                TraitDef picked = pool[idx];
                result.Add(picked.Name);
                pool.RemoveAt(idx);
                pool.RemoveAll(t => Excludes(picked, t.Name));     // round m1t
            }
            return result;
        }

        // ------------------------------------------------------------------ round H1: hidden traits ----

        /// <summary>Round H1: is this a hidden trait (TraitDef.Hidden, hidden= in the Traits table)? Unknown names never are.</summary>
        public static bool IsHidden(string trait)
        {
            TraitDef t = Find(trait);
            return t != null && t.Hidden > 0;
        }

        /// <summary>Round H1: has the community learned this hidden trait of hers (Member.Revealed)?</summary>
        public static bool IsRevealed(Member m, string trait)
        {
            if (m == null || string.IsNullOrEmpty(trait)) return false;
            for (int i = 0; i < m.Revealed.Count; i++)
                if (string.Equals(m.Revealed[i], trait, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>
        /// Round H1: is this trait of hers concealed - a hidden trait not revealed yet? Then nothing the player sees shows it: the
        /// card, the community window, the quest giver's bio, the trait buffs, the profile cvars and the client snapshot all skip it
        /// (ShownAt / ShownCount). The one rule every display filter reads; any machine (a client's copy never holds a concealed one).
        /// </summary>
        public static bool Conceals(Member m, string trait)
        {
            return m != null && IsHidden(trait) && !IsRevealed(m, trait);
        }

        /// <summary>Round H1: how many of her traits are shown (her traits less the concealed ones).</summary>
        public static int ShownCount(Member m)
        {
            if (m == null) return 0;
            int n = 0;
            for (int i = 0; i < m.Traits.Count; i++) if (!Conceals(m, m.Traits[i])) n++;
            return n;
        }

        /// <summary>Round H1: her index-th shown trait (concealed ones skipped), or null past the last. No allocation.</summary>
        public static string ShownAt(Member m, int index)
        {
            if (m == null || index < 0) return null;
            for (int i = 0; i < m.Traits.Count; i++)
            {
                if (Conceals(m, m.Traits[i])) continue;
                if (index-- == 0) return m.Traits[i];
            }
            return null;
        }

        /// <summary>Round H1: her shown traits, in order (a new list).</summary>
        public static List<string> Shown(Member m)
        {
            var o = new List<string>();
            if (m == null) return o;
            for (int i = 0; i < m.Traits.Count; i++) if (!Conceals(m, m.Traits[i])) o.Add(m.Traits[i]);
            return o;
        }

        /// <summary>
        /// Round H1: her traits for the log and the admin console - every one, a hidden one marked "(hidden)" while concealed and
        /// "(revealed)" once known: "Optimist,Loner,Kleptomaniac(hidden)".
        /// </summary>
        public static string Marked(Member m)
        {
            if (m == null) return "";
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < m.Traits.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(m.Traits[i]);
                if (IsHidden(m.Traits[i])) sb.Append(Conceals(m, m.Traits[i]) ? "(hidden)" : "(revealed)");
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ round m1t (T1): exclusions ----

        /// <summary>Does trait a rule out trait b (excludes=, made two-way by LinkExclusions)?</summary>
        public static bool Excludes(TraitDef a, string b)
        {
            if (a == null || string.IsNullOrEmpty(b)) return false;
            for (int i = 0; i < a.Excludes.Count; i++)
                if (string.Equals(a.Excludes[i], b, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>Do these two traits (by name) rule each other out? Unknown names never do.</summary>
        public static bool Conflict(string a, string b)
        {
            return Excludes(Find(a), b) || Excludes(Find(b), a);
        }

        /// <summary>The first pair in this list that rules each other out ("A and B"), or null.</summary>
        public static string FirstConflict(IList<string> traits)
        {
            for (int i = 0; i < traits.Count; i++)
                for (int j = i + 1; j < traits.Count; j++)
                    if (Conflict(traits[i], traits[j])) return traits[i] + " and " + traits[j];
            return null;
        }

        /// <summary>
        /// After the config's Traits class is read: every excludes= pair made two-way (B excludes A whenever A excludes B), so
        /// the table may name a pair on one row or both. A name no trait has is warned once and dropped.
        /// </summary>
        public static void LinkExclusions()
        {
            List<TraitDef> all = ScConfig.Traits;
            for (int i = 0; i < all.Count; i++)
            {
                TraitDef a = all[i];
                for (int k = a.Excludes.Count - 1; k >= 0; k--)
                {
                    TraitDef b = Find(a.Excludes[k]);
                    if (b == null || b == a)
                    {
                        ScLog.Warn("config trait " + a.Name + ": excludes '" + a.Excludes[k] + "', " + (b == null ? "which is no trait" : "itself") + " - dropped");
                        a.Excludes.RemoveAt(k);
                        continue;
                    }
                    a.Excludes[k] = b.Name;
                    if (!Excludes(b, a.Name)) b.Excludes.Add(a.Name);
                }
            }
        }

        /// <summary>The excluded pairs, each once ("Optimist/Pessimist, ..."), for sc traits and the load log.</summary>
        public static string ExclusionPairs()
        {
            var sb = new System.Text.StringBuilder();
            List<TraitDef> all = ScConfig.Traits;
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                    if (Excludes(all[i], all[j].Name))
                    {
                        if (sb.Length > 0) sb.Append(", ");
                        sb.Append(all[i].Name).Append('/').Append(all[j].Name);
                    }
            return sb.Length > 0 ? sb.ToString() : "none";
        }

        /// <summary>
        /// Round ie1: the food she eats a day - MemberFoodPerDay, or the largest eats= of her traits (Bottomless Stomach 2).
        /// ScEconomy.FoodFor is the one caller (it also leaves out a member still on the way).
        /// </summary>
        public static int FoodUnits(Member m)
        {
            int eats = 0;
            if (m == null) return ScConfig.MemberFoodPerDay;
            for (int i = 0; i < m.Traits.Count; i++) { TraitDef t = Find(m.Traits[i]); if (t != null && t.Eats > eats) eats = t.Eats; }
            return eats > 0 ? eats : ScConfig.MemberFoodPerDay;
        }

        /// <summary>Round ie1: does the community's hunger leave her mood alone (nohungermood=1, Eats Like a Bird)?</summary>
        public static bool NoHungerMood(Member m)
        {
            if (m == null) return false;
            for (int i = 0; i < m.Traits.Count; i++) { TraitDef t = Find(m.Traits[i]); if (t != null && t.NoHungerMood) return true; }
            return false;
        }

        /// <summary>
        /// Round ie1: the bundles her traits add to a supply run of this kind (runbundles=, ScRuns.Yield), haul = the haul before
        /// them. A trait limited to some kinds (runkinds=, Tinkerer: materials and fuel) counts only on those runs; one with
        /// runfrom=N (Scavenger: 4) only when the haul with her other trait bonuses is at least N.
        /// </summary>
        public static int RunBundles(Member m, Resource kind, int haul)
        {
            if (m == null) return 0;
            int plain = 0, from = 0;
            for (int i = 0; i < m.Traits.Count; i++)
            {
                TraitDef t = Find(m.Traits[i]);
                if (t == null || t.RunBundles <= 0 || t.RunFrom > 0 || (t.RunKinds.Count > 0 && !t.RunKinds.Contains(kind))) continue;
                plain += t.RunBundles;
            }
            for (int i = 0; i < m.Traits.Count; i++)
            {
                TraitDef t = Find(m.Traits[i]);
                if (t == null || t.RunBundles <= 0 || t.RunFrom <= 0 || (t.RunKinds.Count > 0 && !t.RunKinds.Contains(kind))) continue;
                if (haul + plain >= t.RunFrom) from += t.RunBundles;
            }
            return plain + from;
        }

        public static int MoraleOffset(Member m)
        {
            int v = 0;
            for (int i = 0; i < m.Traits.Count; i++) { TraitDef t = Find(m.Traits[i]); if (t != null) v += t.MoraleOffset; }
            return v;
        }

        public static int MoodOffset(Member m)
        {
            int v = 0;
            for (int i = 0; i < m.Traits.Count; i++) { TraitDef t = Find(m.Traits[i]); if (t != null) v += t.MoodOffset; }
            return v;
        }

        public static bool IsTimid(Member m)
        {
            for (int i = 0; i < m.Traits.Count; i++) { TraitDef t = Find(m.Traits[i]); if (t != null && t.Timid) return true; }
            return false;
        }

        public static float XpMult(Member m)
        {
            float f = 1f;
            for (int i = 0; i < m.Traits.Count; i++) { TraitDef t = Find(m.Traits[i]); if (t != null) f *= t.XpMult; }
            return f;
        }

        /// <summary>yield= of her traits: a mining run's items x this (round ie1: supply runs read RunBundles).</summary>
        public static float RunYieldMult(Member m)
        {
            float f = 1f;
            for (int i = 0; i < m.Traits.Count; i++) { TraitDef t = Find(m.Traits[i]); if (t != null) f *= t.RunYieldMult; }
            return f;
        }

        /// <summary>The buff carrying a trait's tooltip; only applied when buffs.xml defines it.</summary>
        public static string BuffName(string trait) { return BuffPrefix + trait; }

        // buff name and "does buffs.xml define it" resolved once per trait: this runs once a second per member
        private static readonly Dictionary<string, string> buffNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, bool> buffExists = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        private static string ResolveBuff(string trait, out bool exists)
        {
            string buff;
            if (!buffNames.TryGetValue(trait, out buff)) { buff = BuffName(trait); buffNames[trait] = buff; }
            if (!buffExists.TryGetValue(trait, out exists))
            {
                exists = BuffManager.GetBuff(buff) != null;
                buffExists[trait] = exists;
                if (exists) FormatBuffDescription(trait);      // round H1 review: its numbers from the config (a second chance after the parse)
                if (!exists) ScLog.OnceOut("trait-buff-" + buff, "no buff named " + buff + " in buffs.xml - the trait shows only in the roster");
            }
            return buff;
        }

        /// <summary>Per-world reset (buff definitions may differ between worlds' mod sets).</summary>
        public static void Reset()
        {
            buffNames.Clear();
            buffExists.Clear();
        }

        /// <summary>Adds the trait buffs (tooltips) and the Timid flag to the entity; idempotent and allocation-free once warm.</summary>
        public static void ApplyBuffs(Member m, EntityAlive npc)
        {
            if (npc == null || npc.Buffs == null) return;
            for (int i = 0; i < m.Traits.Count; i++)
            {
                bool exists;
                string buff = ResolveBuff(m.Traits[i], out exists);
                // round H1: a concealed trait's buff (its name and icon on every buff bar) waits for the reveal - and one the body
                // still wears is taken off (the H1 review: concealed by the console while her body was unloaded, saved with it)
                if (Conceals(m, m.Traits[i]))
                {
                    if (exists && npc.Buffs.HasBuff(buff)) npc.Buffs.RemoveBuff(buff);
                    continue;
                }
                if (exists && !npc.Buffs.HasBuff(buff)) npc.Buffs.AddBuff(buff);
            }
            if (IsTimid(m))
            {
                if (npc.Buffs.GetCustomVar("$Timid") < 1f) npc.Buffs.SetCustomVar("$Timid", 1f);
                if (npc.Buffs.GetCustomVar(ScTimidCvar) < 1f) npc.Buffs.SetCustomVar(ScTimidCvar, 1f);   // X2
            }
#if SC_V34
            ScTraitEffects.ApplyBody(m, npc);   // round m1t (T1): Clumsy's tool wear cvar; Squeamish is never 0-XNPCCore's party medic
#endif
        }

        /// <summary>
        /// X2 (0-XNPCCore 3.4.03): marks a body whose $Timid SC wrote. 0-XNPCCore's own Flee (SdcsNpcCore, weight 9) is live
        /// again and reads $Timid with no Stay, watch or home gate; UAIConsiderationScNotScTimid keeps it off these bodies,
        /// whose flight is SC's ScFlee / ScEncFlee.
        /// </summary>
        public const string ScTimidCvar = "sc_timid";

        public static void RemoveBuffs(Member m, EntityAlive npc)
        {
            if (npc == null || npc.Buffs == null) return;
            for (int i = 0; i < m.Traits.Count; i++)
            {
                string buff = BuffName(m.Traits[i]);
                if (npc.Buffs.HasBuff(buff)) npc.Buffs.RemoveBuff(buff);
            }
            if (npc.Buffs.HasCustomVar("$Timid")) npc.Buffs.RemoveCustomVar("$Timid");
            if (npc.Buffs.HasCustomVar(ScTimidCvar)) npc.Buffs.RemoveCustomVar(ScTimidCvar);
#if SC_V34
            if (npc.Buffs.HasCustomVar(ScTraitEffects.WearCvar)) npc.Buffs.RemoveCustomVar(ScTraitEffects.WearCvar);   // round m1t
#endif
        }

        /// <summary>Removes every trait buff the config knows about (for an entity whose record is gone).</summary>
        public static void RemoveAllBuffs(EntityAlive npc)
        {
            if (npc == null || npc.Buffs == null) return;
            for (int i = 0; i < ScConfig.Traits.Count; i++)
            {
                string buff = BuffName(ScConfig.Traits[i].Name);
                if (npc.Buffs.HasBuff(buff)) npc.Buffs.RemoveBuff(buff);
            }
            if (npc.Buffs.HasCustomVar("$Timid")) npc.Buffs.RemoveCustomVar("$Timid");
            if (npc.Buffs.HasCustomVar(ScTimidCvar)) npc.Buffs.RemoveCustomVar(ScTimidCvar);
#if SC_V34
            if (npc.Buffs.HasCustomVar(ScTraitEffects.WearCvar)) npc.Buffs.RemoveCustomVar(ScTraitEffects.WearCvar);   // round m1t
#endif
        }

        /// <summary>
        /// Round H1 (the review): a description row's numbers come from the trait's own keys, so the text follows the config:
        /// {0} drinkevery=, {1} withdrawal= (signed), {2} drinksmult=, {3} steal= as a percent, {4} stealreveal=, {5} withdrawalaim=,
        /// {6} medicreveal=; round H2: {7} medic=, {8} stubborn=, {9} outburst= as a percent, {10} outburstbelow=, {11} outburstmood=
        /// (unsigned), {12} outburstdays=, {13} runbundles=, {14} the stars of skill=. A row without '{' is returned as it is; one whose
        /// tokens do not fit is returned unformatted.
        /// </summary>
        public static string Numbers(string row, TraitDef t)
        {
            if (string.IsNullOrEmpty(row) || t == null || row.IndexOf('{') < 0) return row;
            try
            {
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                return string.Format(row, t.DrinkEvery.ToString(ci), (t.WithdrawalMood > 0 ? "+" : "") + t.WithdrawalMood.ToString(ci),
                                     t.DrinksMult.ToString("0.##", ci), (t.StealChance * 100f).ToString("0.#", ci), t.StealReveal.ToString(ci),
                                     t.WithdrawalAim.ToString("0.##", ci), t.MedicReveal.ToString(ci),
                                     // round H2
                                     t.FreeMedic.ToString(ci), t.StubbornBelow.ToString(ci), (t.OutburstChance * 100f).ToString("0.#", ci),
                                     t.OutburstBelow.ToString(ci), Math.Abs(t.OutburstMood).ToString(ci), t.OutburstDays.ToString(ci),
                                     t.RunBundles.ToString(ci), (t.HasSkill ? t.SkillBonusStars : 0).ToString(ci));
            }
            catch (FormatException)
            {
                return row;
            }
        }

        /// <summary>
        /// Round H1 (the review): a trait buff's tooltip (BuffClass.Description, which the game resolved from its description_key
        /// when buffs.xml loaded) with the row's numbers filled in from the trait's keys (Numbers). For every trait in the table
        /// after the config's Traits class is read (every machine: a client parses the server's config too), and again when its
        /// buff is first resolved. A row with no '{' is left alone.
        /// </summary>
        public static void FormatBuffDescriptions()
        {
            for (int i = 0; i < ScConfig.Traits.Count; i++) FormatBuffDescription(ScConfig.Traits[i].Name);
        }

        private static void FormatBuffDescription(string trait)
        {
            try
            {
                string key = "scTrait" + trait + "Desc";
                string row = Localization.Get(key);
                if (string.IsNullOrEmpty(row) || row == key || row.IndexOf('{') < 0) return;
                BuffClass bc = BuffManager.Buffs != null ? BuffManager.GetBuff(BuffName(trait)) : null;
                if (bc != null) bc.Description = Numbers(row, Find(trait));
            }
            catch (Exception e)
            {
                ScLog.Once("trait-buff-desc", e);
            }
        }

        /// <summary>Localized trait name ("scTrait&lt;Name&gt;", falling back to the raw name).</summary>
        public static string Display(string trait)
        {
            string key = "scTrait" + trait;
            string s = Localization.Get(key);
            return (string.IsNullOrEmpty(s) || s == key) ? trait : s;
        }

        /// <summary>
        /// The trait's one-line effect ("scTrait&lt;Name&gt;Desc", the trait buff's description), or "". Round m1t: a trait whose
        /// effect waits for a feature not built yet (TraitDef.Needs, ScFeatures) reads "... (coming later)".
        /// </summary>
        public static string Describe(string trait)
        {
            if (string.IsNullOrEmpty(trait)) return "";
            string key = "scTrait" + trait + "Desc";
            string s = Localization.Get(key);
            s = (string.IsNullOrEmpty(s) || s == key) ? "" : Numbers(s, Find(trait));      // round H1 review: the row's {N} from the trait's keys
#if SC_V34
            if (s.Length > 0 && ScFeatures.Pending(Find(trait))) s += " " + ScFeatures.ComingLater();   // round m1t
#endif
            return s;
        }
    }
}
