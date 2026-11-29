using System;
using System.Collections.Generic;

namespace SurvivorCommunity
{
    /// <summary>
    /// Which resource an item counts as, and what it is worth in packing points. First match wins:
    /// Luxury = a LuxuryItems name (alcohol: vanilla has no tag for it); Water = tag drinks AND it hydrates (a
    /// $waterAmountAdd or water-stat effect above 0 - round wl: stews and canned soup hydrate too, but they are
    /// tagged food and stay Food); Food = tags food/drinks; Meds = medical; Ammo = ammo; Fuel = the gasoline tag or a
    /// FuelItems entry (NOT FuelValue: wood, coal, cloth and leather all burn but are building materials); Materials =
    /// Group "Resources" or a resource* name (empty jars included). Bundles themselves never count. Points =
    /// EconomicValue / EconomicBundleSize per piece (round pv1: vanilla's price per piece, MilliEach) x count, unless
    /// ValueOverrides names the item (whole points per piece).
    /// </summary>
    public static class ScCategories
    {
        private static readonly FastTags<TagGroup.Global> FoodTags = FastTags<TagGroup.Global>.Parse("food,drinks");
        private static readonly FastTags<TagGroup.Global> DrinkTags = FastTags<TagGroup.Global>.Parse("drinks");
        private static readonly FastTags<TagGroup.Global> MedTags = FastTags<TagGroup.Global>.Parse("medical");
        private static readonly FastTags<TagGroup.Global> AmmoTags = FastTags<TagGroup.Global>.Parse("ammo");
        private static readonly FastTags<TagGroup.Global> FuelTags = FastTags<TagGroup.Global>.Parse("gasoline");
        private static readonly FastTags<TagGroup.Global> BundleTags = FastTags<TagGroup.Global>.Parse("scbundle");

        /// <summary>Per item name: does drinking it add water? (read once from its effects; items are fixed for a world).</summary>
        private static readonly Dictionary<string, bool> hydrates = new Dictionary<string, bool>(StringComparer.Ordinal);

        /// <summary>Per-world reset (ModEvents.GameStarting): the items are parsed again.</summary>
        public static void Reset() { hydrates.Clear(); }

        /// <summary>The resource an item belongs to, or false for anything else.</summary>
        public static bool Classify(ItemClass ic, out Resource r)
        {
            r = Resource.Food;
            if (ic == null) return false;
            try
            {
                if (ic.HasAnyTags(BundleTags)) return false;
                string name = ic.Name ?? "";
                ScConfig.EnsureParsed();
                // alcohol before anything food-like: it is a luxury, never a meal or a drink of water
                for (int i = 0; i < ScConfig.LuxuryItems.Count; i++)
                {
                    if (string.Equals(ScConfig.LuxuryItems[i], name, StringComparison.OrdinalIgnoreCase)) { r = Resource.Luxury; return true; }
                }
                if (ic.HasAnyTags(DrinkTags) && Hydrates(ic)) { r = Resource.Water; return true; }
                if (ic.HasAnyTags(FoodTags)) { r = Resource.Food; return true; }
                if (ic.HasAnyTags(MedTags)) { r = Resource.Meds; return true; }
                if (ic.HasAnyTags(AmmoTags)) { r = Resource.Ammo; return true; }
                if (ic.HasAnyTags(FuelTags)) { r = Resource.Fuel; return true; }
                for (int i = 0; i < ScConfig.FuelItems.Count; i++)
                {
                    if (string.Equals(ScConfig.FuelItems[i], name, StringComparison.OrdinalIgnoreCase)) { r = Resource.Fuel; return true; }
                }
                if (ic.Groups != null)
                {
                    for (int i = 0; i < ic.Groups.Length; i++)
                    {
                        if (ic.Groups[i] != null && ic.Groups[i].IndexOf("Resources", StringComparison.OrdinalIgnoreCase) >= 0) { r = Resource.Materials; return true; }
                    }
                }
                if (name.StartsWith("resource", StringComparison.OrdinalIgnoreCase)) { r = Resource.Materials; return true; }
            }
            catch (Exception e)
            {
                ScLog.Once("classify", e);
            }
            return false;
        }

        public static bool Is(ItemClass ic, Resource want)
        {
            Resource r;
            return Classify(ic, out r) && r == want;
        }

        /// <summary>
        /// Does using the item add water? Vanilla drinks raise the $waterAmountAdd cvar (drinkJarBoiledWater +20); an older
        /// or modded one may change the water stat directly. Either, as an add above 0, counts (a subtract or a random
        /// roll does not).
        /// </summary>
        public static bool Hydrates(ItemClass ic)
        {
            if (ic == null) return false;
            string name = ic.Name ?? "";
            bool yes;
            if (hydrates.TryGetValue(name, out yes)) return yes;
            yes = false;
            try
            {
                List<MinEffectGroup> groups = ic.Effects != null ? ic.Effects.EffectGroups : null;
                if (groups != null)
                {
                    for (int g = 0; g < groups.Count && !yes; g++)
                    {
                        MinEffectGroup grp = groups[g];
                        if (grp == null || grp.TriggeredEffects == null) continue;
                        foreach (List<MinEventActionBase> actions in grp.TriggeredEffects.Values)
                        {
                            if (actions == null) continue;
                            for (int a = 0; a < actions.Count && !yes; a++)
                            {
                                var cv = actions[a] as MinEventActionModifyCVar;
                                if (cv != null && cv.operation == CVarOperation.add && cv.value > 0f
                                    && string.Equals(cv.cvarName, "$waterAmountAdd", StringComparison.OrdinalIgnoreCase)) yes = true;
                                var st = actions[a] as MinEventActionModifyStats;
                                if (st != null && st.operation == MinEventActionModifyStats.OperationTypes.add && st.value > 0f && st.statName == "water") yes = true;
                            }
                            if (yes) break;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                ScLog.Once("hydrates", e);
            }
            hydrates[name] = yes;
            return yes;
        }

        // ---- round pv1: the packing value of one piece ----

        /// <summary>
        /// Round pv1: packing values are counted in thousandths of a point, so a piece worth less than a point (clay is 0.04)
        /// still counts for what it is worth - never rounded up to a whole point, never dropped to 0.
        /// </summary>
        public const long MilliPerPoint = 1000;

        /// <summary>
        /// Round pv1: vanilla's price and bundle size for an item, read as the trader reads them (XUiM_Trader.GetBuyPrice): a
        /// block item's from its Block, any other item's from its ItemClass. EconomicValue is the price of EconomicBundleSize
        /// pieces (wood: 25 for 50, clay: 6 for 150); a bundle size of 0 or less counts as 1.
        /// </summary>
        public static void PriceOf(ItemClass ic, out float value, out int bundleSize)
        {
            value = 0f;
            bundleSize = 1;
            if (ic == null) return;
            Block block = null;
            try { block = ic.IsBlock() ? ic.GetBlock() : null; }
            catch (Exception) { block = null; }
            if (block != null) { value = block.EconomicValue; bundleSize = block.EconomicBundleSize; }
            else { value = ic.EconomicValue; bundleSize = ic.EconomicBundleSize; }
            if (bundleSize < 1) bundleSize = 1;
        }

        /// <summary>
        /// Round pv1: the packing value of ONE piece of this class, in thousandths of a point (MilliPerPoint): vanilla's price
        /// per piece, EconomicValue / EconomicBundleSize - wood 25 / 50 = 0.5 point (500), clay 6 / 150 = 0.04 (40), forged
        /// iron 12 / 1 = 12 (12000) - rounded down, so nothing is ever worth more than its price. A ValueOverrides entry is whole
        /// points per piece and skips the bundle size. 0 = worth nothing (a price of 0 or below): the station leaves it in the
        /// box. Before round pv1 this was max(1, EconomicValue) whole points a piece, so the bulk goods vanilla prices per
        /// bundle counted 10 to 150 times over (20 small stones made a Materials unit). Every items-to-points and
        /// points-to-items path reads this one value: packing (ScStockpile.Pack), opening a bundle (ScBundleOpen), the ammo
        /// resupply (ScAmmo.MilliPerRound) and the followers' drinks (ScDrinks).
        /// </summary>
        public static long MilliEach(ItemClass ic)
        {
            if (ic == null) return 0;
            int v;
            if (ScConfig.ValueOverrides.TryGetValue(ic.Name ?? "", out v)) return Math.Min(int.MaxValue, Math.Max(0, v) * MilliPerPoint);   // round pv1 (review): capped as below
            try
            {
                float value;
                int size;
                PriceOf(ic, out value, out size);
                if (!(value > 0f)) return 0;            // no price (NaN included): worth nothing
                // float -> decimal keeps the 7 digits the price was written with (12.7f is 12.6999998..., as a decimal 12.7),
                // so a price is never floored a thousandth under itself. Capped to an int so ScBundleOpen's int sums hold.
                decimal milli = (decimal)Math.Min(value, 1e15f) * MilliPerPoint / size;
                return (long)Math.Min(int.MaxValue, decimal.Floor(milli));
            }
            catch (Exception e)
            {
                ScLog.Once("milli-each", e);
                return 0;
            }
        }

        /// <summary>Round pv1: whole points 'count' pieces of milliEach each are worth, rounded down (a stack never counts more than it is worth).</summary>
        public static long PointsDown(long milliEach, long count)
        {
            if (milliEach <= 0 || count <= 0) return 0;
            return milliEach * count / MilliPerPoint;
        }

        /// <summary>
        /// Round pv1: whole points 'count' pieces of milliEach each cost from the stockpile, rounded up - the stockpile's saved
        /// remainders (Community.AmmoOpenPoints, Member.WatchPrepaid) stay whole points, and a hand-out never costs less than
        /// it is worth. At most one point over, per hand-out (not per piece).
        /// </summary>
        public static long PointsUp(long milliEach, long count)
        {
            if (milliEach <= 0 || count <= 0) return 0;
            return (milliEach * count + MilliPerPoint - 1) / MilliPerPoint;
        }

        /// <summary>Round pv1: how many pieces of milliEach each 'points' whole points pay for, rounded down (their PointsUp is never above points).</summary>
        public static long PiecesFor(long points, long milliEach)
        {
            if (points <= 0 || milliEach <= 0) return 0;
            return points * MilliPerPoint / milliEach;
        }

        /// <summary>Round pv1: thousandths of a point as text: "12", "2.5", "0.04" (invariant culture).</summary>
        public static string PointsText(long milli)
        {
            if (milli % MilliPerPoint == 0) return (milli / MilliPerPoint).ToString(System.Globalization.CultureInfo.InvariantCulture);
            return (milli / (double)MilliPerPoint).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>Round pv1: the value before round pv1 - max(1, EconomicValue) whole points, or the ValueOverrides entry. Only sc value shows it.</summary>
        public static int PointsEachBeforePv1(ItemClass ic)
        {
            if (ic == null) return 0;
            int v;
            if (ScConfig.ValueOverrides.TryGetValue(ic.Name ?? "", out v)) return Math.Max(0, v);
            try { return Math.Max(1, (int)ic.EconomicValue); }
            catch (Exception) { return 1; }
        }

        /// <summary>
        /// Round pv1: one line at world start (GameStartDone, after vanilla's recipe pass filled in the prices it calculates): how
        /// many item classes vanilla prices per bundle (EconomicBundleSize above 1), and how many of them pack into a resource.
        /// </summary>
        public static void LogBundleSizes()
        {
            try
            {
                ItemClass[] list = ItemClass.list;
                if (list == null) return;
                int sized = 0, blocks = 0, packs = 0;
                for (int i = 0; i < list.Length; i++)
                {
                    ItemClass ic = list[i];
                    if (ic == null) continue;
                    float value;
                    int size;
                    PriceOf(ic, out value, out size);
                    if (size <= 1) continue;
                    if (ic.IsBlock()) blocks++;         // building blocks and their shapes, sold by the stack
                    else sized++;
                    Resource r;
                    if (Classify(ic, out r)) packs++;
                }
                ScLog.Out("packing values (round pv1): " + sized + " item class(es) and " + blocks + " block item(s) have a bundle size above 1, "
                          + packs + " of them pack into a resource - each piece counts EconomicValue / EconomicBundleSize (sc value <item> shows one)");
            }
            catch (Exception e)
            {
                ScLog.Once("pv1-bundle-sizes", e);
            }
        }

        /// <summary>Counts items of a category across the player's backpack and toolbelt.</summary>
        public static int CountInPlayer(EntityPlayer player, Resource r)
        {
            int n = 0;
            try
            {
                if (player == null) return 0;
#if SC_V34
                // 3.4: the bag's and the toolbelt's grids (read only)
                ItemStack[] bag = player.bag != null ? player.bag.ItemGrid.items : null;
                if (bag != null) for (int i = 0; i < bag.Length; i++) n += Count(bag[i], r);
                ItemStack[] belt = player.inventory != null ? player.inventory.ItemGrid.items : null;
                if (belt != null) for (int i = 0; i < belt.Length; i++) n += Count(belt[i], r);
#else
                ItemStack[] bag = player.bag != null ? player.bag.GetSlots() : null;
                if (bag != null) for (int i = 0; i < bag.Length; i++) n += Count(bag[i], r);
                ItemStack[] belt = player.inventory != null ? player.inventory.GetSlots() : null;
                if (belt != null) for (int i = 0; i < belt.Length; i++) n += Count(belt[i], r);
#endif
            }
            catch (Exception e)
            {
                ScLog.Once("count-player", e);
            }
            return n;
        }

        private static int Count(ItemStack s, Resource r)
        {
            if (s == null || s.IsEmpty() || s.itemValue == null) return 0;
            return Is(s.itemValue.ItemClass, r) ? s.count : 0;
        }

        /// <summary>Removes up to 'count' items of a category from the player (backpack first). Returns what was removed.</summary>
        public static int RemoveFromPlayer(EntityPlayerLocal player, Resource r, int count)
        {
            int removed = 0;
            try
            {
                if (player == null || count <= 0) return 0;
                XUiM_PlayerInventory inv = (player.PlayerUI != null && player.PlayerUI.xui != null) ? player.PlayerUI.xui.PlayerInventory : null;
                if (inv == null) return 0;
                var take = new System.Collections.Generic.List<ItemStack>();
#if SC_V34
                // 3.4: copies of the grids' slot arrays (the stacks are the live ones), as 3.2's GetSlots gave the toolbelt
                ItemStack[][] sources = { player.bag != null ? (ItemStack[])player.bag.ItemGrid.items.Clone() : null,
                                          player.inventory != null ? (ItemStack[])player.inventory.ItemGrid.items.Clone() : null };
#else
                ItemStack[][] sources = { player.bag != null ? player.bag.GetSlots() : null, player.inventory != null ? player.inventory.GetSlots() : null };
#endif
                for (int src = 0; src < sources.Length && removed < count; src++)
                {
                    ItemStack[] slots = sources[src];
                    if (slots == null) continue;
                    for (int i = 0; i < slots.Length && removed < count; i++)
                    {
                        ItemStack s = slots[i];
                        if (s == null || s.IsEmpty() || s.itemValue == null || !Is(s.itemValue.ItemClass, r)) continue;
                        int n = Math.Min(s.count, count - removed);
                        take.Add(new ItemStack(s.itemValue.Clone(), n));
                        removed += n;
                    }
                }
                if (take.Count == 0) return 0;
                // report what actually left the inventory, not what was asked for (vanilla skips the last
                // toolbelt slot when removing and silently no-ops when a stack is missing)
                int before = CountInPlayer(player, r);
                ScCraftFromBase.SuppressContainers(() => inv.RemoveItems(take));   // round MP4 (review cfs1 m5): the bag and toolbelt alone
                int after = CountInPlayer(player, r);
                removed = Math.Max(0, before - after);
            }
            catch (Exception e)
            {
                ScLog.Once("remove-player", e);
            }
            return removed;
        }
    }
}
