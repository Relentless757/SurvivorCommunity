using System;
using System.Collections.Generic;
using System.Text;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL4 (2026-12-20, the user's decisions): the armor sets GRANITE's soldiers wear, by name. A set X is every armor item
    /// whose ArmorGroup holds groupX (case ignored: an armor pack's sets, which may offer several pieces for a slot - two helmets
    /// and three outfits of different weights, say) plus the game's own naming, armor + X + Helmet/Outfit/Gloves/Boots (a vanilla
    /// set, or a pack that names its items that way). A set is installed when it has an outfit (the chest slot).
    /// A setting lists sets in tiers: "|" between tiers, "," between the sets of one tier. The first tier with an installed set
    /// is the one picked from, a set at random among its installed ones ("Ghillie|Nomad": Ghillie while it is installed, else
    /// Nomad). A value without "|" is one tier, as before this round.
    /// A soldier wears one piece per slot, each at random among the set's pieces for that slot: the outfit first, then the
    /// helmet, gloves and boots nearest its weight class (the lightArmor, mediumArmor and heavyArmor tags: a heavy outfit gets
    /// the heavy helmet when the set has one; a piece with no weight tag fits any). A slot the set has no piece for stays empty.
    /// IsCosmetic is not read: in 3.5 it defaults to true on every armor item and means "listed among the cosmetics", not
    /// "only a look" (armor packs set it true on real armor). The index is built once per world (the item list is fixed once
    /// the configs load). Host, main thread.
    /// </summary>
    public static class ScArmorSets
    {
        public const int Slots = 4, ChestSlot = 1;
        private static readonly string[] SlotNames = { "head", "chest", "hands", "feet" };
        private static readonly FastTags<TagGroup.Global>[] WeightTags =
        {
            FastTags<TagGroup.Global>.Parse("lightArmor"), FastTags<TagGroup.Global>.Parse("mediumArmor"), FastTags<TagGroup.Global>.Parse("heavyArmor")
        };

        /// <summary>The ArmorGroup index: a set's name (lower case, without "group") to its items per slot.</summary>
        private static Dictionary<string, List<string>[]> groups;

        /// <summary>Per world (ModApi): the index is built again from this world's items.</summary>
        public static void Reset() { groups = null; }

        private static void Index()
        {
            if (groups != null) return;
            var g = new Dictionary<string, List<string>[]>(StringComparer.Ordinal);
            try
            {
                ItemClass[] list = ItemClass.list;
                for (int i = 0; list != null && i < list.Length; i++)
                {
                    ItemClassArmor a = list[i] as ItemClassArmor;
                    if (a == null || a.ArmorGroup == null) continue;
                    int slot = (int)a.EquipSlot;
                    if (slot < 0 || slot >= Slots) continue;
                    foreach (string raw in a.ArmorGroup)
                    {
                        string n = (raw ?? "").Trim();
                        if (n.Length <= 5 || !n.StartsWith("group", StringComparison.OrdinalIgnoreCase)) continue;
                        string key = n.Substring(5).ToLowerInvariant();
                        List<string>[] bySlot;
                        if (!g.TryGetValue(key, out bySlot)) g[key] = bySlot = new List<string>[Slots];
                        if (bySlot[slot] == null) bySlot[slot] = new List<string>();
                        string item = a.GetItemName();
                        if (!bySlot[slot].Contains(item)) bySlot[slot].Add(item);
                    }
                }
            }
            catch (Exception e) { ScLog.Once("armor-sets-index", e); }
            foreach (List<string>[] bySlot in g.Values)
                foreach (List<string> l in bySlot) if (l != null) l.Sort(StringComparer.Ordinal);      // a stable order for a seeded roll
            groups = g;
        }

        /// <summary>The set's pieces for a slot (0 head, 1 chest, 2 hands, 3 feet): its ArmorGroup items, then armor + set + the slot's word.</summary>
        public static List<string> Items(string set, int slot)
        {
            var o = new List<string>();
            set = (set ?? "").Trim();
            if (set.Length == 0 || slot < 0 || slot >= Slots) return o;
            Index();
            List<string>[] bySlot;
            if (groups.TryGetValue(set.ToLowerInvariant(), out bySlot) && bySlot[slot] != null) o.AddRange(bySlot[slot]);
            string named = ScLooks.SetItem(set, slot);
            ItemClass ic = named.Length > 0 ? ItemClass.GetItemClass(named, true) : null;
            if (ic != null)
            {
                string real = ic.GetItemName();
                if (!o.Exists(x => string.Equals(x, real, StringComparison.OrdinalIgnoreCase))) o.Add(real);
            }
            return o;
        }

        /// <summary>The set has an outfit on this machine (its pack is installed).</summary>
        public static bool Installed(string set)
        {
            // round CC1: with the Classic Clothing System a set that has a uniform there counts by its garments
            return ScClassic.On && ScClassic.IsUniform(set) ? ScClassic.HasUniform(set) : Items(set, ChestSlot).Count > 0;
        }

        /// <summary>Round CC1: what Pick gave, on this look (quality 0: the look's own per slot), and the set's uniform of garments (ScClassic) when there is one.</summary>
        internal static void Dress(Look look, string[] armor, string set, int quality)
        {
            if (look == null || armor == null) return;
            for (int i = 0; i < Slots; i++)
            {
                look.Gear[i] = armor[i] ?? "";
                if (quality > 0) look.Quality[i] = quality;
            }
            ScClassic.Uniform(look, set, quality > 0 ? quality : Math.Max(1, look.Quality[ChestSlot]));
        }

        /// <summary>A setting's tiers ("|"), each its sets (","), trimmed, empty ones left out.</summary>
        public static List<List<string>> Tiers(string setting)
        {
            var o = new List<List<string>>();
            foreach (string tier in (setting ?? "").Split('|'))
            {
                var sets = new List<string>();
                foreach (string part in tier.Split(','))
                {
                    string s = part.Trim();
                    if (s.Length > 0 && !sets.Exists(x => string.Equals(x, s, StringComparison.OrdinalIgnoreCase))) sets.Add(s);
                }
                if (sets.Count > 0) o.Add(sets);
            }
            return o;
        }

        /// <summary>The installed sets the setting picks from now: its first tier that has any. Empty: none installed.</summary>
        public static List<string> Choices(string setting)
        {
            foreach (List<string> tier in Tiers(setting))
            {
                var ok = new List<string>();
                foreach (string s in tier) if (Installed(s)) ok.Add(s);
                if (ok.Count > 0) return ok;
            }
            return new List<string>();
        }

        /// <summary>
        /// A soldier's armor by the setting: one piece per slot of a set picked as the class summary says ("" for a slot the set
        /// has no piece for), and the set's name. Null (set null) when no set of the setting is installed.
        /// </summary>
        public static string[] Pick(string setting, GameRandom rnd, out string set)
        {
            set = null;
            List<string> ok = Choices(setting);
            if (ok.Count == 0) return null;
            set = ok[Roll(rnd, ok.Count)];
            var o = new string[Slots];
            List<string> chest = Items(set, ChestSlot);
            o[ChestSlot] = chest.Count > 0 ? chest[Roll(rnd, chest.Count)] : "";      // round CC1: a set of garments only
            int weight = WeightOf(o[ChestSlot]);
            for (int slot = 0; slot < Slots; slot++)
            {
                if (slot == ChestSlot) continue;
                List<string> fit = Nearest(Items(set, slot), weight);
                o[slot] = fit.Count > 0 ? fit[Roll(rnd, fit.Count)] : "";
            }
            return o;
        }

        private static int Roll(GameRandom rnd, int n) { return n <= 1 || rnd == null ? 0 : rnd.RandomRange(0, n); }

        /// <summary>An armor item's weight class: 0 light, 1 medium, 2 heavy (its tags); -1 with none.</summary>
        public static int WeightOf(string item)
        {
            ItemClass ic = string.IsNullOrEmpty(item) ? null : ItemClass.GetItemClass(item, true);
            if (ic == null) return -1;
            for (int i = WeightTags.Length - 1; i >= 0; i--) if (ic.HasAnyTags(WeightTags[i])) return i;
            return -1;
        }

        /// <summary>The pieces nearest the weight class (a piece with no weight tag fits any); all of them when the weight is unknown.</summary>
        private static List<string> Nearest(List<string> items, int weight)
        {
            if (weight < 0 || items.Count <= 1) return items;
            int best = int.MaxValue;
            var o = new List<string>();
            foreach (string it in items)
            {
                int w = WeightOf(it);
                int d = w < 0 ? 0 : Math.Abs(w - weight);
                if (d < best) { best = d; o.Clear(); }
                if (d == best) o.Add(it);
            }
            return o;
        }

        private static readonly string[] WeightWords = { "light", "medium", "heavy" };

        /// <summary>The console (sc mil armor): a setting's tiers, each set installed or not, and its pieces per slot with their weight.</summary>
        public static List<string> Describe(string key, string setting)
        {
            var o = new List<string>();
            List<List<string>> tiers = Tiers(setting);
            List<string> ok = Choices(setting);
            o.Add(key + " \"" + (setting ?? "") + "\": " + (tiers.Count == 0 ? "no sets (the rolled gear)"
                  : ok.Count == 0 ? "none installed (the rolled gear)" : "picks from " + string.Join(", ", ok.ToArray())));
            for (int t = 0; t < tiers.Count; t++)
                foreach (string set in tiers[t])
                {
                    var sb = new StringBuilder();
                    sb.Append("  tier ").Append(t + 1).Append(' ').Append(set).Append(Installed(set) ? ": " : ": not installed");
                    if (Installed(set))
                        for (int slot = 0; slot < Slots; slot++)
                        {
                            List<string> items = Items(set, slot);
                            sb.Append(slot > 0 ? "; " : "").Append(SlotNames[slot]).Append(' ');
                            if (items.Count == 0) { sb.Append("none"); continue; }
                            for (int i = 0; i < items.Count; i++)
                            {
                                int w = WeightOf(items[i]);
                                sb.Append(i > 0 ? ", " : "").Append(items[i]).Append(w >= 0 ? " (" + WeightWords[w] + ")" : "");
                            }
                        }
                    o.Add(sb.ToString());
                }
            return o;
        }
    }
}
