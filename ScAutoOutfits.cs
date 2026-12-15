using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NPCSdcsCharacters.Pure;      // LookRollRules, WardrobeRules (SdcsArmorSets is in the global namespace)

namespace SurvivorCommunity
{
    /// <summary>
    /// Round AO1 (2026-12-15): automatic outfits. Without SC, 0-XNPCCore dresses its NPCs from its own armor pool
    /// (SdcsArmorSets.All: every armor item with an SDCS mesh and an ArmorGroup, one set per group, its Settings.xml
    /// exclusions applied), so any Visible Clothing style armor pack shows up on them. SC dresses its bodies itself
    /// (ScLooks.RollGear) from its vanilla set lists and its Outfits table, which names particular packs only. This adds
    /// every set of that pool that comes from a mod and that SC does not already name as an automatic outfit:
    ///  - from a mod: at least one piece's SDCS prefab is not one of the base game's own assets (vanilla's all start with
    ///    "@:"; a mod's "#@modfolder:" path is "#@modfolder(ModName):..." once loaded, XmlPatcher.ReadPatchXmlWithFixedModFolders);
    ///  - not named: no piece of it appears in any Outfits entry (installed or not) or in a vanilla set of SurvivorGearSets or
    ///    RaiderGearSets (whose sets SC chose on purpose - a vanilla set left out of them stays out);
    ///  - its pack: the mod named in its body armor's prefab (else another piece's), else the bundle's file name, else "other";
    ///  - AutoOutfitExclude drops a pack, a set (ArmorGroup) or an item (a variant; a slot left empty drops the set for that sex).
    /// Each pack weighs AutoOutfitPackWeight (or its AutoOutfitPackWeights entry) in all, split evenly across its sets, so
    /// a pack of fourteen sets weighs no more than a pack of one. Then they are rolled as Outfits entries are, inside
    /// SurvivorOutfitShare / RaiderOutfitShare: every band (tier 0), both sides, the set's sex (0-XNPCCore's own detection),
    /// OutfitTierWeights by the pool's armor class, and pieces swap only within the pack. A slot with several variants
    /// gets one picked per roll (ScLooks.Piece), from the wearer's sex's view (LookRollRules.ForSex).
    /// Built once per world, lazily, once the config is read and the world's items are in (never earlier: 0-XNPCCore
    /// builds its pool once per process from ItemClass.list at the first read, so an early read would leave it empty);
    /// ScConfig.Reset (GameStarting) clears it. The table is the same on every machine that has the same mods and
    /// 0-XNPCCore armor settings (a client gets the server's items and blocks), so nothing is sent: looks are rolled on
    /// the server and travel as item names (NetPackageScLook), as before.
    /// </summary>
    internal static class ScAutoOutfits
    {
        /// <summary>The pack of a set whose meshes come from a mod's bundle that names no mod, or from no bundle.</summary>
        private const string OtherPack = "other";

        private static readonly List<OutfitDef> table = new List<OutfitDef>();
        /// <summary>An automatic outfit's item: 0 either sex, 1 men only, 2 women only (0-XNPCCore's sex for that piece).</summary>
        private static readonly Dictionary<string, int> itemSex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<string> baseGameSets = new List<string>(), namedSets = new List<string>(),
            excludedSets = new List<string>(), emptySets = new List<string>();
        private static int poolSets;
        private static bool built;
        private static string failed;

        /// <summary>Per world (ScConfig.Reset): built again from this world's config and items at the next use.</summary>
        internal static void Reset()
        {
            built = false;
            failed = null;
            Clear();
        }

        private static void Clear()
        {
            table.Clear();
            itemSex.Clear();
            baseGameSets.Clear();
            namedSets.Clear();
            excludedSets.Clear();
            emptySets.Clear();
            poolSets = 0;
        }

        /// <summary>The automatic outfits, by pack then set (empty while off, and before the config and items are in).</summary>
        internal static List<OutfitDef> All
        {
            get
            {
                EnsureBuilt();
                return table;
            }
        }

        /// <summary>Builds the table once per world when it can (and logs the summary line); a no-op before that.</summary>
        internal static void EnsureBuilt()
        {
            if (built) return;
            ScConfig.EnsureParsed();
            // not latched: asked again later. ItemClass.list is allocated empty before the items load (ItemClass.InitStatic),
            // so the name table says whether they are in
            if (!ScConfig.Parsed || ScCommunity.World == null || ItemClass.list == null || ItemClass.nameToItem.Count == 0) return;
            built = true;
            try
            {
                Build();
            }
            catch (Exception e)
            {
                // a missing or changed 0-XNPCCore lands here (only Build and the helpers it calls name its types)
                Clear();
                failed = e.GetType().Name + ": " + e.Message;
                ScLog.Once("auto-outfits-build", e);
            }
            ScLog.Out("automatic outfits (round AO1): " + Summary());
        }

        private static void Build()
        {
            Clear();
            if (!ScConfig.AutoOutfits) return;
            IReadOnlyList<LookRollRules.ArmorSet> pool = SdcsArmorSets.All;
            poolSets = pool != null ? pool.Count : 0;
            if (poolSets == 0) return;
            HashSet<string> named = NamedItems();
            var made = new List<OutfitDef>();
            for (int i = 0; i < pool.Count; i++)
            {
                LookRollRules.ArmorSet set = pool[i];
                if (set == null || string.IsNullOrEmpty(set.Group) || set.Group.Trim().Length == 0) continue;
                string group = set.Group.Trim();
                string pack = PackOf(set);
                if (pack == null) { baseGameSets.Add(group); continue; }
                if (AnyNamed(set, named)) { namedSets.Add(group); continue; }
                if (PackListed(ScConfig.AutoOutfitExclude, pack) || ScConfig.Listed(ScConfig.AutoOutfitExclude, group))
                {
                    excludedSets.Add(group);
                    continue;
                }
                string[][] male = View(LookRollRules.ForSex(set, true)), female = View(LookRollRules.ForSex(set, false));
                if (male == null && female == null) { emptySets.Add(group); continue; }
                string[][] first = male ?? female;
                int cls = ClassOf(set.Weight);
                var o = new OutfitDef
                {
                    Id = group, Auto = true, Pack = pack, Mix = "auto:" + pack,
                    Sex = male == null ? 2 : female == null ? 1 : 0,
                    Survivors = true, Raiders = true, Tier = 0,
                    Class = cls, TagClass = cls,          // the pool's class; never read again from the tags
                    MaleVariants = male, FemaleVariants = female
                };
                for (int s = 0; s < 4; s++) o.Items[s] = first[s][0];
                made.Add(o);
            }
            made.Sort((a, b) =>
            {
                int c = string.Compare(a.Pack, b.Pack, StringComparison.OrdinalIgnoreCase);
                return c != 0 ? c : string.CompareOrdinal(a.Id, b.Id);
            });
            // one weight per pack, shared by its sets
            var sets = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (OutfitDef o in made)
            {
                int n;
                sets.TryGetValue(o.Pack, out n);
                sets[o.Pack] = n + 1;
            }
            foreach (OutfitDef o in made) o.Weight = PackWeight(o.Pack) / sets[o.Pack];
            table.AddRange(made);
            // which sexes' views hold each item, over every automatic outfit (1: a man's, 2: a woman's)
            var views = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (OutfitDef o in table)
                for (int s = 0; s < 4; s++)
                {
                    if (o.MaleVariants != null) foreach (string it in o.MaleVariants[s]) MarkView(views, it, 1);
                    if (o.FemaleVariants != null) foreach (string it in o.FemaleVariants[s]) MarkView(views, it, 2);
                }
            foreach (var kv in views) NoteSex(kv.Key, kv.Value);
        }

        private static void MarkView(Dictionary<string, int> views, string item, int bit)
        {
            int was;
            views.TryGetValue(item, out was);
            views[item] = was | bit;
        }

        /// <summary>
        /// A piece's own sex as 0-XNPCCore decided it (its wardrobe table: Settings.xml lists, SdcsArmorSex, the mesh name),
        /// not its set's: a set's view can drop a sex for one piece only, which says nothing about the others. Round AO1
        /// review: never a sex ruled out that a view of an automatic outfit holds the item for (views = MarkView's bits).
        /// The wardrobe table keeps one answer per item, the first one-sex result over all its ArmorGroups (PieceSexOf), while
        /// the sets' views are built per group, so an item in two groups with one of them on SdcsArmorFemaleOnly/MaleOnly
        /// could otherwise be rolled for a sex and then left off by Wanted.
        /// </summary>
        private static void NoteSex(string item, int views)
        {
            WardrobeRules.Piece piece;
            LookRollRules.PieceSex sex = SdcsArmorSets.PieceByName(item, out piece) ? piece.Sex : LookRollRules.PieceSex.Unisex;
            int one = sex == LookRollRules.PieceSex.Male ? 1 : sex == LookRollRules.PieceSex.Female ? 2 : 0;
            if ((one == 1 && (views & 2) != 0) || (one == 2 && (views & 1) != 0)) one = 0;
            itemSex[item] = one;
        }

        /// <summary>
        /// Every item SC names already: each piece of each Outfits entry (installed or not) and of each vanilla set in
        /// SurvivorGearSets or RaiderGearSets that this game has.
        /// </summary>
        private static HashSet<string> NamedItems()
        {
            var named = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (OutfitDef o in ScConfig.Outfits)
                foreach (string it in o.Items) if (!string.IsNullOrEmpty(it)) named.Add(it);
            foreach (List<string> list in new[] { ScConfig.SurvivorGearSets, ScConfig.RaiderGearSets })
                foreach (string set in list)
                    for (int slot = 0; slot < 4; slot++)
                    {
                        string it = ScLooks.SetItem(set, slot);
                        if (it.Length > 0) named.Add(it);
                    }
            return named;
        }

        private static bool AnyNamed(LookRollRules.ArmorSet set, HashSet<string> named)
        {
            for (int slot = 0; slot < 4; slot++)
            {
                string[] v = set.Variants((LookRollRules.Slot)slot);
                if (v == null) continue;
                foreach (string it in v) if (it != null && named.Contains(it)) return true;
            }
            return false;
        }

        /// <summary>
        /// One sex's view of a set (ForSex: null when that sex cannot wear it) as item variants per slot, less the items this
        /// world does not have and the items on AutoOutfitExclude; null when a slot is left with none.
        /// </summary>
        private static string[][] View(LookRollRules.ArmorSet view)
        {
            if (view == null) return null;
            var slots = new string[4][];
            for (int slot = 0; slot < 4; slot++)
            {
                var keep = new List<string>();
                string[] v = view.Variants((LookRollRules.Slot)slot);
                if (v != null)
                    foreach (string it in v)
                        if (!string.IsNullOrEmpty(it) && !ScConfig.Listed(ScConfig.AutoOutfitExclude, it) && ItemClass.GetItemClass(it, true) != null)
                            keep.Add(it);
                if (keep.Count == 0) return null;
                slots[slot] = keep.ToArray();
            }
            return slots;
        }

        /// <summary>The pool's armor weight as SC's armor class for OutfitTierWeights: cosmetic counts as light, unknown as none.</summary>
        private static int ClassOf(LookRollRules.ArmorWeight w)
        {
            switch (w)
            {
                case LookRollRules.ArmorWeight.Cosmetic:
                case LookRollRules.ArmorWeight.Light: return 0;
                case LookRollRules.ArmorWeight.Medium: return 1;
                case LookRollRules.ArmorWeight.Heavy: return 2;
                default: return -1;
            }
        }

        private static readonly int[] ChestFirst = { 1, 0, 2, 3 };

        /// <summary>
        /// The pack a set comes from: the mod named in its body armor's SDCS prefab ("#@modfolder(Name):..."), else in another
        /// piece's; a mod bundle that names no mod gives its file name, a mesh outside any bundle "other". Null: every piece's
        /// prefab is one of the base game's own assets ("@:...") - a vanilla set (pieces without a prefab say nothing).
        /// </summary>
        private static string PackOf(LookRollRules.ArmorSet set)
        {
            string fallback = null;
            foreach (int slot in ChestFirst)
            {
                string[] v = set.Variants((LookRollRules.Slot)slot);
                if (v == null) continue;
                foreach (string it in v)
                {
                    ItemClass ic = string.IsNullOrEmpty(it) ? null : ItemClass.GetItemClass(it, true);
                    string prefab = ic != null && ic.SDCSData != null ? (ic.SDCSData.PrefabName ?? "").Trim() : "";
                    if (prefab.Length == 0 || prefab.StartsWith("@:", StringComparison.Ordinal)) continue;
                    string mod = ModOf(prefab);
                    if (mod != null) return mod;
                    if (fallback == null) fallback = BundleOf(prefab);
                }
            }
            return fallback;
        }

        /// <summary>The mod named in "#@modfolder(Name):path" (any case), or null.</summary>
        internal static string ModOf(string prefab)
        {
            int a = prefab.IndexOf("@modfolder(", StringComparison.OrdinalIgnoreCase);
            if (a < 0) return null;
            a += "@modfolder(".Length;
            int b = prefab.IndexOf(')', a);
            if (b <= a) return null;
            string name = prefab.Substring(a, b - a).Trim();
            return name.Length > 0 ? name : null;
        }

        /// <summary>"#path/Pack.unity3d?asset" -> "Pack"; "other" for a mesh outside any bundle.</summary>
        private static string BundleOf(string prefab)
        {
            if (prefab.Length < 2 || prefab[0] != '#') return OtherPack;
            int q = prefab.IndexOf('?');
            string path = q > 0 ? prefab.Substring(1, q - 1) : prefab.Substring(1);
            int cut = Math.Max(path.LastIndexOf('/'), path.LastIndexOf('\\'));
            string file = cut >= 0 ? path.Substring(cut + 1) : path;
            int dot = file.LastIndexOf('.');
            if (dot > 0) file = file.Substring(0, dot);
            file = file.Trim();
            return file.Length > 0 ? file : OtherPack;
        }

        /// <summary>A pack's names a setting may use: the mod's name, its folder name and its display name.</summary>
        private static IEnumerable<string> PackNames(string pack)
        {
            yield return pack;
            Mod mod = ModManager.GetMod(pack);
            if (mod == null) yield break;
            if (!string.IsNullOrEmpty(mod.FolderName) && !string.Equals(mod.FolderName, pack, StringComparison.OrdinalIgnoreCase)) yield return mod.FolderName;
            if (!string.IsNullOrEmpty(mod.DisplayName) && !string.Equals(mod.DisplayName, pack, StringComparison.OrdinalIgnoreCase)) yield return mod.DisplayName;
        }

        private static bool PackListed(List<string> list, string pack)
        {
            foreach (string n in PackNames(pack)) if (ScConfig.Listed(list, n)) return true;
            return false;
        }

        /// <summary>The pack's whole weight: its AutoOutfitPackWeights entry (by any of its names), else AutoOutfitPackWeight.</summary>
        private static float PackWeight(string pack)
        {
            float w;
            foreach (string n in PackNames(pack)) if (ScConfig.AutoOutfitPackWeights.TryGetValue(n, out w)) return w;
            return ScConfig.AutoOutfitPackWeight;
        }

        private static bool PackOverridden(string pack)
        {
            foreach (string n in PackNames(pack)) if (ScConfig.AutoOutfitPackWeights.ContainsKey(n)) return true;
            return false;
        }

        /// <summary>0 either sex (or not an automatic outfit's item), 1 men only, 2 women only.</summary>
        internal static int SexOf(string item)
        {
            if (string.IsNullOrEmpty(item)) return 0;
            EnsureBuilt();
            int sex;
            return itemSex.TryGetValue(item, out sex) ? sex : 0;
        }

        /// <summary>Whether an automatic outfit has this item in this slot, for either sex.</summary>
        internal static bool Has(OutfitDef o, int slot, string item)
        {
            if (o == null || !o.Auto || string.IsNullOrEmpty(item)) return false;
            foreach (string[][] v in new[] { o.MaleVariants, o.FemaleVariants })
                if (v != null) foreach (string it in v[slot]) if (string.Equals(it, item, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>The packs in table order, each with its sets.</summary>
        private static List<KeyValuePair<string, List<OutfitDef>>> Packs()
        {
            var packs = new List<KeyValuePair<string, List<OutfitDef>>>();
            foreach (OutfitDef o in table)
            {
                if (packs.Count == 0 || !string.Equals(packs[packs.Count - 1].Key, o.Pack, StringComparison.OrdinalIgnoreCase))
                    packs.Add(new KeyValuePair<string, List<OutfitDef>>(o.Pack, new List<OutfitDef>()));
                packs[packs.Count - 1].Value.Add(o);
            }
            return packs;
        }

        /// <summary>The start-up line: what was found and what was left out.</summary>
        private static string Summary()
        {
            if (failed != null) return "not built (" + failed + ") - none are rolled";
            if (!ScConfig.AutoOutfits) return "off (AutoOutfits false)";
            var sb = new StringBuilder();
            var packs = Packs();
            sb.Append(table.Count).Append(" set(s) from ").Append(packs.Count).Append(" pack(s)");
            for (int i = 0; i < packs.Count; i++)
                sb.Append(i == 0 ? ": " : ", ").Append(packs[i].Key).Append(' ').Append(packs[i].Value.Count)
                  .Append(" (weight ").Append(F(PackWeight(packs[i].Key))).Append(')');
            sb.Append("; 0-XNPCCore's armor pool ").Append(poolSets).Append(" set(s): ").Append(baseGameSets.Count).Append(" base game, ")
              .Append(namedSets.Count).Append(" named by SC already, ").Append(excludedSets.Count).Append(" excluded");
            if (emptySets.Count > 0) sb.Append(", ").Append(emptySets.Count).Append(" with no pieces left");
            return sb.ToString();
        }

        private static string F(float f) { return f.ToString("0.##", CultureInfo.InvariantCulture); }

        private static string Pct(float p) { return (100f * p).ToString("0.0", CultureInfo.InvariantCulture); }

        /// <summary>"T1 7.0/6.5%, T2 ..., T3 ..." (man/woman) for one side.</summary>
        private static string OddsText(Predicate<OutfitDef> which, bool raider)
        {
            var sb = new StringBuilder();
            for (int band = 0; band < 3; band++)
                sb.Append(band > 0 ? ", " : "").Append('T').Append(band + 1).Append(' ')
                  .Append(Pct(ScLooks.OutfitOdds(which, raider, band, true))).Append('/')
                  .Append(Pct(ScLooks.OutfitOdds(which, raider, band, false))).Append('%');
            return sb.ToString();
        }

        private static string SexText(int sex) { return sex == 1 ? "men only" : sex == 2 ? "women only" : "both sexes"; }

        private static string ClassText(int cls) { return cls == 0 ? "light" : cls == 1 ? "medium" : cls == 2 ? "heavy" : "unclassed"; }

        private static string VariantsText(OutfitDef o)
        {
            string[][] v = o.MaleVariants ?? o.FemaleVariants;
            return v[0].Length + "/" + v[1].Length + "/" + v[2].Length + "/" + v[3].Length;
        }

        /// <summary>sc gear auto: the setting, the pool's count, each pack with its sets, weights and chances.</summary>
        internal static List<string> Report()
        {
            EnsureBuilt();
            var lines = new List<string>();
            if (!built)
            {
                lines.Add("[SC] automatic outfits: not built yet (the config or this world's items are not in)");
                return lines;
            }
            lines.Add("[SC] automatic outfits: " + ScConfig.AutoOutfitsLine() + "; outfit share survivors "
                      + F(ScConfig.SurvivorOutfitShare) + ", raiders " + F(ScConfig.RaiderOutfitShare));
            lines.Add("[SC] " + Summary());
            var packs = Packs();
            foreach (var kv in packs)
            {
                string pack = kv.Key;
                Mod mod = ModManager.GetMod(pack);
                string label = mod != null && !string.IsNullOrEmpty(mod.DisplayName) && !string.Equals(mod.DisplayName, pack, StringComparison.Ordinal)
                    ? pack + " (\"" + mod.DisplayName + "\")" : pack;
                float w = PackWeight(pack);
                Predicate<OutfitDef> mine = o => o.Auto && string.Equals(o.Pack, pack, StringComparison.OrdinalIgnoreCase);
                lines.Add("[SC] pack " + label + ": " + kv.Value.Count + " set(s), weight " + F(w) + (PackOverridden(pack) ? " (AutoOutfitPackWeights)" : "")
                          + " = " + F(kv.Value.Count > 0 ? w / kv.Value.Count : 0f) + " each" + (w <= 0f ? " - never rolled" : "")
                          + "; chance (man/woman) survivors " + OddsText(mine, false) + "; raiders " + OddsText(mine, true));
                foreach (OutfitDef o in kv.Value)
                    lines.Add("[SC]   " + o.Id + ": " + ClassText(o.Class) + ", " + SexText(o.Sex) + ", variants head/chest/hands/feet " + VariantsText(o)
                              + ", body armor " + o.Items[1]);
            }
            if (table.Count > 0)
            {
                Predicate<OutfitDef> any = o => o.Auto;
                lines.Add("[SC] every automatic outfit together (man/woman): survivors " + OddsText(any, false) + "; raiders " + OddsText(any, true));
            }
            Predicate<OutfitDef> listed = o => !o.Auto;
            lines.Add("[SC] the Outfits table's outfits (man/woman): survivors " + OddsText(listed, false) + "; raiders " + OddsText(listed, true));
            if (namedSets.Count > 0) lines.Add("[SC] named by SC already (Outfits or the vanilla set lists): " + string.Join(", ", namedSets.ToArray()));
            if (excludedSets.Count > 0) lines.Add("[SC] excluded (AutoOutfitExclude): " + string.Join(", ", excludedSets.ToArray()));
            if (emptySets.Count > 0) lines.Add("[SC] no pieces left (missing or excluded items): " + string.Join(", ", emptySets.ToArray()));
            lines.Add("[SC] the base game's sets are SurvivorGearSets / RaiderGearSets' business (" + baseGameSets.Count + " in the pool). sc gear sim checks the odds by rolling; sc gear <id|name> <set> puts one on.");
            return lines;
        }
    }
}
