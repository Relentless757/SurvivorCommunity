using System;
using System.Collections.Generic;
using System.Text;

namespace SurvivorCommunity
{
    /// <summary>
    /// The stockpile (one number per resource in the registry, counted in UNITS) and the packing station's
    /// verbs on its container:
    ///   Pack     - turns the loose items of one category in the box into whole units (points = the price per
    ///              piece, EconomicValue / EconomicBundleSize (round pv1: ScCategories.MilliEach, counted in thousandths
    ///              of a point), x count, PointsPerBundle&lt;Resource&gt; per unit; the highest-value stacks go first and
    ///              anything not needed for a whole unit stays in the box; a small overshoot on the last
    ///              stack is accepted), handed out as Large bundles (3 units) first, then one Medium (2) or Small (1)
    ///   Deposit  - moves every bundle in the box into the stockpile at its size (bundles only exist in transit;
    ///              the old one-size bundle counts 1)
    ///   Withdraw - one Small bundle from the stockpile back into the box
    /// and the daily consumption the ticker runs.
    /// Round MP3 (multiplayer, part T): an open box belongs to the player who has it open - the server never writes it (a
    /// server write into a box a client has open is thrown away and then overwritten by the client's copy). So the verbs are
    /// split: the ITEM side runs on the machine that has the station open, in its own open grid (Pack, TakeBundles, PutBack,
    /// AddSmall - the host's own box, or a client's), and the STOCKPILE side on the server (CreditDeposit, DebitWithdraw, the
    /// Craftsmanship XP), asked through ScActionsStock's ops. On the host and in single player both halves run back to back,
    /// inline, with the same checks, lines and order as before.
    /// </summary>
    public static class ScStockpile
    {
        private static readonly FastTags<TagGroup.Global> BundleTags = FastTags<TagGroup.Global>.Parse("scbundle");

        /// <summary>
        /// The storage feature of an open packing station - or of an outpost's land claim, whose box is the
        /// stockpile's door out there - or null for any other container.
        /// </summary>
#if SC_V34
        public static TEFeatureStorage StationOf(TEFeatureStorage te)      // 3.4: the loot window holds a TEFeatureStorage (no ITileEntityLootable)
#else
        public static TEFeatureStorage StationOf(ITileEntityLootable te)
#endif
        {
            try
            {
                TEFeatureStorage st = te as TEFeatureStorage;
                if (st == null || st.Parent == null) return null;
                if (st.Parent.GetFeature<TEFeatureSCPacking>() != null) return st;
                if (st.Parent.GetFeature<TEFeatureLandClaim>() != null && IsOutpostDoor(st.Parent.ToWorldPos())) return st;
                return null;
            }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// Round MP3: whether a land claim is a held outpost's (its box is the stockpile's door out there). The server asks
        /// ScOutposts' flags as before; a client's flags are never built (its copy of the registry has no load hook, MP1), so it
        /// reads the copy's outposts instead - the same test ScOutposts.Rebuild makes (held, this flag).
        /// </summary>
        private static bool IsOutpostDoor(Vector3i claim)
        {
            if (ScOutposts.IsOutpostClaim(claim)) return true;
            if (!ScMirror.Active) return false;
            foreach (Outpost o in ScRegistry.Outposts)
                if (o != null && o.Holding && o.Flag == claim) return true;
            return false;
        }

        /// <summary>
        /// A bundle stack: its resource and the units ONE of its items holds - round BS1: that resource's size from the settings
        /// (BundleUnits&lt;Resource&gt;, default 3, 5, 7, Luxury 2, 3, 4; the old one-size bundle as a Small one).
        /// </summary>
        public static bool IsBundle(ItemStack s, out Resource r, out int units)
        {
            BundleSize size;
            units = 0;
            if (!IsBundle(s, out r, out size)) return false;
            units = ScConfig.BundleUnits(r, size);
            return true;
        }

        /// <summary>Round BS1: a bundle stack's resource and size (by its item's name; it must carry the scbundle tag).</summary>
        public static bool IsBundle(ItemStack s, out Resource r, out BundleSize size)
        {
            r = Resource.Food;
            size = BundleSize.Legacy;
            if (s == null || s.IsEmpty() || s.itemValue == null || s.itemValue.ItemClass == null) return false;
            ItemClass ic = s.itemValue.ItemClass;
            if (!ic.HasAnyTags(BundleTags)) return false;
            return ScNames.TryBundle(ic.Name, out r, out size);
        }

        /// <summary>
        /// Round BS1 (fix round 1, the coordinator's rule): units as bundles of the given sizes - as many of the units as
        /// any mix of bundles can hold, then the fewest bundles, then the most Large, then the most Medium. Returns the
        /// remainder: the units no bundle holds (always fewer than small: one more Small would fit otherwise; 0 when small
        /// is 1). 8 units at 2, 5, 10: four Small, nothing left (the greedy split made a Medium and a Small and left 1). At
        /// 1, 2, 3 (round BS1's defaults) this is the old split exactly: as many Large as fit, then one Medium or one Small,
        /// remainder 0. Pure (the offline harness runs it against a brute force).
        /// Bounded: in the best mix there are fewer Small bundles than the Medium size and fewer Medium bundles than the Large
        /// size. Otherwise, with sizes s &lt; m &lt; l, m Small bundles (m x s units) could become s Medium ones, or l Medium
        /// bundles (l x m units) m Large ones: the same units in fewer bundles, so that mix was not the best. So only Small and
        /// Medium counts below the largest size are tried, each with as many Large as the rest holds (more Large for the same
        /// Small and Medium is always more units): at most 100 x 100 tries at the 100-unit cap, whatever the units. Sizes are
        /// clamped to 1..BundleUnitsMax.
        /// </summary>
        public static int SplitUnits(int units, int small, int medium, int large, out int nLarge, out int nMedium, out int nSmall)
        {
            long u = Math.Max(0, units);
            long s = Math.Max(1, Math.Min(ScConfig.BundleUnitsMax, small));
            long m = Math.Max(1, Math.Min(ScConfig.BundleUnitsMax, medium));
            long l = Math.Max(1, Math.Min(ScConfig.BundleUnitsMax, large));
            long cap = Math.Max(s, Math.Max(m, l)) - 1;     // Small and Medium counts tried: below the largest size (see above)
            long bestUsed = -1, bestCount = 0, bestA = 0, bestB = 0, bestC = 0;
            for (long a = 0; a <= cap && a * s <= u; a++)
            {
                for (long b = 0; b <= cap && a * s + b * m <= u; b++)
                {
                    long c = (u - a * s - b * m) / l;
                    long used = a * s + b * m + c * l, count = a + b + c;
                    if (used > bestUsed || (used == bestUsed && (count < bestCount
                        || (count == bestCount && (c > bestC || (c == bestC && b > bestB))))))
                    {
                        bestUsed = used;
                        bestCount = count;
                        bestA = a;
                        bestB = b;
                        bestC = c;
                    }
                }
            }
            nLarge = (int)bestC;
            nMedium = (int)bestB;
            nSmall = (int)bestA;
            return (int)(u - bestUsed);
        }

        /// <summary>
        /// Round BS1: units of r as bundles by r's sizes (BundleUnits&lt;Resource&gt;): the most units, the fewest bundles, the
        /// biggest first; returns the remainder no bundle holds (only ever with a Small size above 1). Packing leaves the goods
        /// for it in the box; an outpost's stash sends it home as units (ScOutpostPerks.Unstash).
        /// </summary>
        public static int SplitUnits(Resource r, int units, out int large, out int medium, out int small)
        {
            return SplitUnits(units, ScConfig.BundleUnits(r, BundleSize.Small), ScConfig.BundleUnits(r, BundleSize.Medium),
                              ScConfig.BundleUnits(r, BundleSize.Large), out large, out medium, out small);
        }

        /// <summary>Round BS1: the units the given counts of r's bundles hold (Large, Medium, Small) by r's sizes.</summary>
        public static long UnitsOf(Resource r, long large, long medium, long small)
        {
            return large * ScConfig.BundleUnits(r, BundleSize.Large) + medium * ScConfig.BundleUnits(r, BundleSize.Medium)
                   + small * ScConfig.BundleUnits(r, BundleSize.Small);
        }

        /// <summary>
        /// Round BS1: whether a pack's sizes are the split of its units by r's sizes (SplitUnits, the function the client packed
        /// with: stock.packed's check of a client's report against the server's sizes, which are the client's - the game sends
        /// the server's blocks.xml to every player). At 1, 2, 3 the same test as before: the units add up and at most
        /// one Medium or Small.
        /// </summary>
        public static bool PackAddsUp(Resource r, int units, int large, int medium, int small)
        {
            if (units <= 0 || large < 0 || medium < 0 || small < 0) return false;
            int l, m, s;
            int rest = SplitUnits(r, units, out l, out m, out s);
            return rest == 0 && l == large && m == medium && s == small;
        }

        /// <summary>
        /// Round BS1 (fix round 1): whether a deposit's figures can be true - stock.deposit's test of a remote sender, which
        /// reports each resource's units and the bundles in all, not their sizes. Each resource's units need at least units /
        /// Large of its bundles (rounded up) and at most units / Small (rounded down), by its own sizes; that range must not be
        /// empty, and the bundles in all must lie between the sums. Every honest deposit passes. At 1, 2, 3 (round BS1's defaults)
        /// it passes only what the old test (bundles &lt;= units &lt;= 3 x bundles) passed, and every honest one. Pure but for
        /// the sizes.
        /// </summary>
        public static bool DepositPlausible(int[] counts, int moved)
        {
            if (counts == null || moved <= 0) return false;
            long fewest = 0, most = 0;
            for (int i = 0; i < counts.Length; i++)
            {
                long c = counts[i];
                if (c < 0 || (c > 0 && i >= ScNames.ResourceCount)) return false;
                if (c == 0) continue;
                long small = Math.Max(1, ScConfig.BundleUnits((Resource)i, BundleSize.Small));
                long large = Math.Max(small, ScConfig.BundleUnits((Resource)i, BundleSize.Large));
                long least = (c + large - 1) / large, upTo = c / small;
                if (least > upTo) return false;          // no number of this resource's bundles holds exactly so many units
                fewest += least;
                most += upTo;
            }
            return fewest <= moved && moved <= most;
        }

        /// <summary>The item of a sized bundle, or null (an error is logged once) when Config/items.xml did not define it.</summary>
        public static ItemValue BundleValue(Resource r, BundleSize size)
        {
            string name = ScNames.BundleItem(r, size);
            ItemValue iv = ItemClass.GetItem(name, true);
            if (iv == null || iv.IsEmpty() || iv.ItemClass == null) { ScLog.Once("bundle-item-" + name, "bundle item " + name + " is not defined - Config/items.xml did not apply"); return null; }
            return iv;
        }

        /// <summary>"2 large and 1 small" (the sizes Pack made).</summary>
        public static string SizesText(int large, int medium, int small)
        {
            var parts = new List<string>(3);
            if (large > 0) parts.Add(large + " " + Localization.Get("scBundleSizeLarge"));
            if (medium > 0) parts.Add(medium + " " + Localization.Get("scBundleSizeMedium"));
            if (small > 0) parts.Add(small + " " + Localization.Get("scBundleSizeSmall"));
            if (parts.Count == 0) return "0";
            if (parts.Count == 1) return parts[0];
            return string.Join(", ", parts.GetRange(0, parts.Count - 1).ToArray()) + " " + Localization.Get("scAnd") + " " + parts[parts.Count - 1];
        }

        private struct Slot
        {
            public int Index;
            public int Count;
            public long MilliEach;          // round pv1: one piece's value in thousandths of a point (ScCategories.MilliEach)
        }

        /// <summary>The Craftsmanship pack threshold for a resource: PointsPerBundle x (1 - PackBonusPerStar x stars), floor 0.6, at least 1.</summary>
        public static int PackThreshold(Resource r, int craftStars)
        {
            float packMult = Math.Max(0.6f, 1f - ScConfig.PackBonusPerStar * craftStars);
            return Math.Max(1, (int)Math.Round(ScConfig.PointsPerBundle[(int)r] * packMult));
        }

        /// <summary>The box's goods of a kind: their stacks (slots, worthless: may be null) and their worth in thousandths of a point.</summary>
        private static long Goods(ItemStack[] items, Resource r, List<Slot> slots, List<string> worthless)
        {
            long totalMilli = 0;
            for (int i = 0; i < items.Length; i++)
            {
                ItemStack s = items[i];
                if (s == null || s.IsEmpty() || s.itemValue == null) continue;
                if (!ScCategories.Is(s.itemValue.ItemClass, r)) continue;
                long each = ScCategories.MilliEach(s.itemValue.ItemClass);
                if (each <= 0) { if (worthless != null) NoteWorthless(worthless, s.itemValue.ItemClass); continue; }
                if (slots != null) slots.Add(new Slot { Index = i, Count = s.count, MilliEach = each });
                totalMilli += each * s.count;
            }
            return totalMilli;
        }

        /// <summary>
        /// Round PK1: the units Pack would make of the box's goods of a kind now (0: too little for a bundle) - its own sums, nothing
        /// changed. For the packing panel's next step.
        /// </summary>
        public static int PackUnits(TEFeatureStorage st, Resource r)
        {
            ItemStack[] items = st != null && st.ItemGrid != null ? st.ItemGrid.items : null;
            if (items == null) return 0;
            ScConfig.EnsureParsed();
            long totalMilli = Goods(items, r, null, null);
            if (totalMilli <= 0) return 0;
            int threshold = PackThreshold(r, ScSkills.SpecialistStars(Specialty.Craftsmanship)), large, medium, small;
            int worth = (int)Math.Min(int.MaxValue, totalMilli / (threshold * ScCategories.MilliPerPoint));
            return worth - SplitUnits(r, worth, out large, out medium, out small);
        }

        /// <summary>Round PK1: the bundles in the box (any resource, any size).</summary>
        public static int BundlesIn(TEFeatureStorage st)
        {
            ItemStack[] items = st != null && st.ItemGrid != null ? st.ItemGrid.items : null;
            int n = 0, units;
            Resource r;
            for (int i = 0; items != null && i < items.Length; i++) if (IsBundle(items[i], out r, out units)) n += items[i].count;
            return n;
        }

        /// <summary>
        /// Packs one category. Returns the number of bundles made (0 with a message key + args).
        /// Round MP3: runs on the machine that has the station open (the host, or a client in its own open grid - the box is
        /// its holder's), with the Craftsmanship stars of the registry or, on a client, of the server's copy; the strip asks
        /// only where ScActionsWindow.RequestRefusal() is null. The craftsmen's XP is the server's: stock.packed
        /// (ScActionsStock.RequestPacked), inline on the host. The overflow goes to the player's own bag (GiveBundles): on a
        /// client that is its own local player.
        /// </summary>
        public static int Pack(TEFeatureStorage st, Resource r, EntityPlayer player, out string message)
        {
            message = null;
            try
            {
                // round MP3: no host gate any more - the item side is whoever has the box open (see above)
                if (st == null) { message = Localization.Get("scInternal"); return 0; }
                ScConfig.EnsureParsed();
#if SC_V34
                ItemStack[] items = st.ItemGrid != null ? st.ItemGrid.items : null;     // 3.4: the grid's slots, written through UpdateSlot
#else
                ItemStack[] items = st.items;
#endif
                if (items == null) { message = Localization.Get("scInternal"); return 0; }

                // round pv1: every sum here is in thousandths of a point (ScCategories.MilliEach: the price per piece,
                // EconomicValue / EconomicBundleSize), so 10 clay (0.04 each) add 0.4 of a point - neither 10 points (the old
                // floor of 1 a piece) nor 0. Nothing is carried over between packs: what is short of a whole unit stays in the
                // box as items, and a piece worth 0 (no price, or a ValueOverrides entry of 0) is never taken.
                var slots = new List<Slot>();
                var worthless = new List<string>();     // round pv1 (review): stacks of this kind with no trade value, named in the message
                long totalMilli = Goods(items, r, slots, worthless);        // round PK1: shared with PackUnits (the panel's next step)
                // Craftsmanship: stationed craftsmen pack tighter (threshold x (1 - PackBonusPerStar x stars), floor 0.6)
                // round MP3: on a client the members are the server's copy (status, specialty and stars: a pure read of it)
                int craftStars = ScSkills.SpecialistStars(Specialty.Craftsmanship);
                int threshold = PackThreshold(r, craftStars);
                long thresholdMilli = threshold * ScCategories.MilliPerPoint;       // round pv1
                int worth = (int)Math.Min(int.MaxValue, totalMilli / thresholdMilli);  // the whole units the box is worth
                // round BS1: the units as bundles by r's sizes (the most units, the fewest bundles, the biggest first); a
                // remainder smaller than a Small bundle cannot be packed - its goods stay in the box (only the packed units'
                // worth is taken below). At 1, 2, 3 the remainder is always 0 and this is the old split.
                int large, medium, small;
                int leftUnits = SplitUnits(r, worth, out large, out medium, out small);
                int bundles = worth - leftUnits;                                    // the units packed
                if (bundles <= 0)
                {
                    // round pv1: the box's worth as points with their fraction ("0.4 of 1000 points"), so a stack worth under a
                    // point is shown, not lost. Round BS1: against the points of the smallest bundle (threshold x the Small
                    // bundle's units; threshold at a Small of 1)
                    long smallPoints = (long)threshold * ScConfig.BundleUnits(r, BundleSize.Small);
                    message = string.Format(Localization.Get("scPackShort"), Localization.Get(ScNames.LocKey(r)),
                                            ScCategories.PointsText(totalMilli), smallPoints)
                              + WorthlessText(worthless);
                    return 0;
                }

                // take the most valuable items first until the whole bundles are covered; the piece that finishes it may
                // overshoot by less than its own value (round pv1: in thousandths of a point, so a cheap piece overshoots little)
                slots.Sort((a, b) => b.MilliEach.CompareTo(a.MilliEach));
                long need = (long)bundles * thresholdMilli;
                for (int k = 0; k < slots.Count && need > 0; k++)
                {
                    Slot sl = slots[k];
                    int take = (int)Math.Min(sl.Count, (need + sl.MilliEach - 1) / sl.MilliEach);
                    if (take <= 0) continue;
                    ItemStack s = items[sl.Index];
                    if (take >= s.count) st.UpdateSlot(sl.Index, ItemStack.Empty.Clone());
                    else { s.count -= take; st.UpdateSlot(sl.Index, s); }
                    need -= take * sl.MilliEach;
                }

                // round MP3: the sizes really given are kept apart (stock.packed checks them against the units)
                int gotLarge = GiveBundles(st, r, BundleSize.Large, large, player);
                int gotMedium = GiveBundles(st, r, BundleSize.Medium, medium, player);
                int gotSmall = GiveBundles(st, r, BundleSize.Small, small, player);
                int made = (int)UnitsOf(r, gotLarge, gotMedium, gotSmall);         // round BS1: by r's sizes (was 3, 2, 1)
                st.SetModified();
                // round MP3: the craftsmen's XP (made > 0 and stars > 0, as before) is paid by the server - inline on the host,
                // where it runs right here as it always did
                if (made > 0) ScActionsStock.RequestPacked(st, r, made, gotLarge, gotMedium, gotSmall, threshold);
                message = string.Format(Localization.Get("scPackedInto"), made, Localization.Get(ScNames.LocKey(r)), SizesText(large, medium, small))
                          + WorthlessText(worthless)           // round pv1 (review)
                          + PackLeftText(r, leftUnits);        // round BS1: the goods for a remainder below a Small bundle stay
                // round pv1: points with their fraction
                ScLog.Out("packed " + made + " " + r + " unit(s) (" + large + " large, " + medium + " medium, " + small + " small) from "
                          + ScCategories.PointsText(totalMilli) + " points at the station"
                          + (leftUnits > 0 ? "; the goods for " + leftUnits + " more unit(s) stay in the box (a small bundle"
                                             + " holds " + ScConfig.BundleUnits(r, BundleSize.Small) + ")" : ""));
                return made;
            }
            catch (Exception e)
            {
                ScLog.Once("pack", e);
                message = Localization.Get("scInternal");
                return 0;
            }
        }

        /// <summary>
        /// Round pv1 (review): an item of the packed kind with no trade value (ScCategories.MilliEach 0: no price, or a
        /// ValueOverrides entry of 0) is left in the box - before round pv1 it counted 1 point a piece. Its name is noted once.
        /// </summary>
        private static void NoteWorthless(List<string> names, ItemClass ic)
        {
            string n;
            try { n = ic.GetLocalizedItemName(); }
            catch (Exception) { n = null; }
            if (string.IsNullOrEmpty(n)) n = ic.Name ?? "?";
            if (!names.Contains(n)) names.Add(n);
        }

        /// <summary>
        /// Round BS1: " The goods for 1 more unit stay in the box: a small bundle holds 2." - or "" with no remainder (always at
        /// 1, 2, 3). The text: scPackLeft.
        /// </summary>
        private static string PackLeftText(Resource r, int leftUnits)
        {
            if (leftUnits <= 0) return "";
            return " " + string.Format(Localization.Get("scPackLeft"), leftUnits, ScConfig.BundleUnits(r, BundleSize.Small));
        }

        /// <summary>Round pv1 (review): " Left in the box, worth nothing in trade: a, b, c +2." - or "" when every stack had a value.</summary>
        private static string WorthlessText(List<string> names)
        {
            if (names == null || names.Count == 0) return "";
            string list = names.Count <= 3 ? string.Join(", ", names.ToArray())
                                           : string.Join(", ", names.GetRange(0, 3).ToArray()) + " +" + (names.Count - 3);
            return " " + string.Format(Localization.Get("scPackWorthless"), list);
        }

        /// <summary>
        /// Bundles of one size into the box; what does not fit goes to the player, then the ground. No box (st null: an
        /// enclave's threat payout, E2): the player, then the ground. Returns the bundles given.
        /// Round MP3: the box must be one this machine has open (the server never writes a box a client has open). The player
        /// may be any player:
        /// - this machine's own (EntityPlayerLocal: the host's, or a client packing in its own grid): their bag, then their
        ///   feet, as before;
        /// - a remote player on the server: their bag is their own machine's. With toRemote given, the stacks go into it, and
        ///   the caller sends them in its reply (ScItemTx.StacksToHint) for that player's machine to add (ScItemTx.GiveToLocal:
        ///   the bag, the rest at their feet); without it they are dropped at the player's feet from here (never lost).
        /// </summary>
        public static int GiveBundles(TEFeatureStorage st, Resource r, BundleSize size, int count, EntityPlayer player, List<ItemStack> toRemote = null)
        {
            if (count <= 0) return 0;
            ItemValue iv = BundleValue(r, size);
            if (iv == null) return 0;
            int stackMax = Math.Max(1, iv.ItemClass.Stacknumber.Value);
            int given = 0;
            EntityPlayerLocal local = player as EntityPlayerLocal;
            while (given < count)
            {
                int n = Math.Min(stackMax, count - given);
                var stack = new ItemStack(iv.Clone(), n);
                if (st != null && st.AddItem(stack)) { given += n; continue; }
                if (local != null && local.PlayerUI != null && local.PlayerUI.xui != null && local.PlayerUI.xui.PlayerInventory != null
                    && local.PlayerUI.xui.PlayerInventory.AddItem(stack)) { given += n; continue; }
                // round MP3: a remote player's bag is reached through the caller's reply
                if (player != null && local == null && toRemote != null) { toRemote.Add(stack); given += n; continue; }
                if (player != null)
                {
                    GameManager.Instance.ItemDropServer(stack, player.GetDropPosition(), UnityEngine.Vector3.zero, -1, 60f);
                    given += n;
                    continue;
                }
                break;
            }
            return given;
        }

        // ---- deposit and withdraw (round MP3: the item side on the box's machine, the stockpile side on the server) ----

        /// <summary>
        /// Deposit, the item side (the machine that has the station open): takes every bundle out of the box, recording each
        /// slot and stack in taken (to put back on a refusal) and the units per resource in counts. Returns the bundles taken
        /// (0 with the message: none in the box, or no grid). The stockpile is credited by stock.deposit (CreditDeposit).
        /// </summary>
        public static int TakeBundles(TEFeatureStorage st, List<KeyValuePair<int, ItemStack>> taken, int[] counts, out string message)
        {
            message = null;
            try
            {
#if SC_V34
                if (st == null || st.ItemGrid == null) { message = Localization.Get("scInternal"); return 0; }
                ItemStack[] items = st.ItemGrid.items;
#else
                if (st == null || st.items == null) { message = Localization.Get("scInternal"); return 0; }
                ItemStack[] items = st.items;
#endif
                int moved = 0;
                ScConfig.EnsureParsed();        // round BS1: a bundle's units are the settings' (BundleUnits<Resource>)
                for (int i = 0; i < items.Length; i++)
                {
                    Resource r;
                    int units;
                    if (!IsBundle(items[i], out r, out units)) continue;
                    counts[(int)r] += items[i].count * units;
                    moved += items[i].count;
                    if (taken != null) taken.Add(new KeyValuePair<int, ItemStack>(i, items[i].Clone()));
                    st.UpdateSlot(i, ItemStack.Empty.Clone());
                }
                if (moved == 0) { message = Localization.Get("scNoBundles"); return 0; }
                st.SetModified();
                return moved;
            }
            catch (Exception e)
            {
                ScLog.Once("deposit", e);
                message = Localization.Get("scInternal");
                return 0;
            }
        }

        /// <summary>Round MP3 (re-check F1): how many of this item (by type) the box holds now.</summary>
        private static int CountOf(TEFeatureStorage st, ItemValue iv)
        {
            try
            {
                ItemStack[] items = st != null && st.ItemGrid != null ? st.ItemGrid.items : null;
                if (items == null || iv == null) return 0;
                int n = 0;
                foreach (ItemStack x in items) if (x != null && !x.IsEmpty() && x.itemValue != null && x.itemValue.type == iv.type) n += x.count;
                return n;
            }
            catch (Exception) { return 0; }
        }

        /// <summary>
        /// Deposit refused (the machine that took them): the bundles go back - into their own slots, else any empty slot,
        /// while boxHeld (this machine still has that box open); the rest (all of them when it does not) into the player's
        /// bag, then at their feet (ScItemTx.GiveToLocal). Returns how many bundles did not go back into the box.
        /// </summary>
        public static int PutBack(TEFeatureStorage st, List<KeyValuePair<int, ItemStack>> taken, EntityPlayerLocal player, bool boxHeld)
        {
            if (taken == null || taken.Count == 0) return 0;
            var rest = new List<ItemStack>();
            try
            {
                ItemStack[] items = boxHeld && st != null && st.ItemGrid != null ? st.ItemGrid.items : null;
                bool changed = false;
                foreach (var kv in taken)
                {
                    ItemStack s = kv.Value;
                    if (s == null || s.IsEmpty()) continue;
                    int before = items != null ? CountOf(st, s.itemValue) : 0;
                    try        // round MP3 (review m3): a try per stack - one slot that throws does not stop the rest going back
                    {
                        if (items != null && kv.Key >= 0 && kv.Key < items.Length && (items[kv.Key] == null || items[kv.Key].IsEmpty()))
                        {
                            st.UpdateSlot(kv.Key, s.Clone());
                            changed = true;
                            continue;
                        }
                        if (items != null && st.AddItem(s.Clone())) { changed = true; continue; }
                    }
                    catch (Exception e)
                    {
                        ScLog.Once("deposit-putback-slot", e);
                        // round MP3 (re-check F1): the write has usually landed before a listener threw - only what the box did NOT
                        // take goes to the player, never a bundle the box holds too
                        changed = true;
                        int landed = Math.Max(0, CountOf(st, s.itemValue) - before);
                        if (landed >= s.count) continue;
                        if (landed > 0) { ItemStack r2 = s.Clone(); r2.count = s.count - landed; rest.Add(r2); continue; }
                    }
                    rest.Add(s);
                }
                if (changed) st.SetModified();
            }
            catch (Exception e)
            {
                ScLog.Once("deposit-putback", e);
            }
            int n = 0;
            foreach (ItemStack s in rest) n += s.count;
            if (rest.Count > 0) ScItemTx.GiveToLocal(player, rest);
            return n;
        }

        /// <summary>
        /// Deposit, the stockpile side (the server, stock.deposit): the units in, saved; the old log line (a remote player's
        /// deposit names them: by).
        /// </summary>
        public static void CreditDeposit(int[] counts, int moved, string by = null)
        {
            for (int i = 0; i < ScNames.ResourceCount; i++) ScRegistry.Community.Add((Resource)i, counts[i]);
            ScRegistry.SaveAtomic();
            ScLog.Out("deposited " + moved + " bundle(s) (" + ScOutposts.Amounts(counts) + ")" + (by != null ? " by " + by : "") + ": " + StockText());
        }

        /// <summary>
        /// Round BS1 (fix round 1): a Take refused because the stockpile holds some units of the resource but fewer than its Small
        /// bundle (scStockBelowSmall): "The stockpile has only {0} unit(s) of {1}: a small bundle holds
        /// {2}." - the units, the resource's name, the Small size.
        /// </summary>
        public const string BelowSmallKey = "scStockBelowSmall";

        /// <summary>Withdraw, before asking: the box has an empty slot (st.AddItem's test).</summary>
        public static bool HasRoom(TEFeatureStorage st)
        {
            ItemStack[] items = st != null && st.ItemGrid != null ? st.ItemGrid.items : null;
            if (items == null) return false;
            for (int i = 0; i < items.Length; i++) if (items[i] == null || items[i].IsEmpty()) return true;
            return false;
        }

        /// <summary>
        /// Round BS1: the units one Take hands out - one Small bundle of r, so the Small size's units (round DF1: 3 at the
        /// default sizes, 2 for Luxury).
        /// </summary>
        public static int TakeUnits(Resource r)
        {
            ScConfig.EnsureParsed();
            return Math.Max(1, ScConfig.BundleUnits(r, BundleSize.Small));
        }

        /// <summary>
        /// Withdraw, the stockpile side (the server, stock.withdraw): one Small bundle's units out (round BS1: TakeUnits; round
        /// DF1: 3 at the default sizes, 2 for Luxury), saved - or false with the reason as a localization key (scStockEmpty
        /// takes the resource's name; the strip formats it), checked in the old order: the stock, the bundle item, the box's
        /// room (as the asking machine saw it).
        /// </summary>
        public static bool DebitWithdraw(Resource r, bool room, out string why)
        {
            why = WithdrawRefusal(r, room);       // round IN3: the checks on their own (stock.withdraw charges Influence between them and the debit)
            if (why != null) return false;
            ScRegistry.Community.Add(r, -TakeUnits(r));
            ScRegistry.SaveAtomic();
            return true;
        }

        /// <summary>
        /// Round IN3: why one Small bundle of r cannot be withdrawn now (a localization key), or null - DebitWithdraw's checks in
        /// their old order: the stock, the bundle item, the box's room (as the asking machine saw it). stock.withdraw asks first,
        /// so Influence is charged only for a withdrawal that will be made. Round BS1: the stock must hold a whole Small bundle
        /// (TakeUnits; fewer units stay in the stockpile). None is scStockEmpty; some, but fewer than a Small bundle holds, is
        /// scStockBelowSmall (fix round 1; its numbers ride the reply's hints, ScActionsStock.WithdrawFrom) - with a Small
        /// bundle of 1 unit it is the old test, stock 0 or less, and only scStockEmpty.
        /// </summary>
        public static string WithdrawRefusal(Resource r, bool room)
        {
            int have = ScRegistry.Community.Get(r);
            if (have < TakeUnits(r)) return have > 0 ? BelowSmallKey : "scStockEmpty";
            if (BundleValue(r, BundleSize.Small) == null) return "scInternal";
            if (!room) return "scBoxFull";
            return null;
        }

        /// <summary>Withdraw, the item side (the machine that has the box open, after the server's debit): one Small bundle in.</summary>
        public static bool AddSmall(TEFeatureStorage st, Resource r)
        {
            ItemValue iv = st != null ? BundleValue(r, BundleSize.Small) : null;
            if (iv == null || !st.AddItem(new ItemStack(iv.Clone(), 1))) return false;
            st.SetModified();
            return true;
        }

        /// <summary>A Small bundle of r (or null), for a withdrawal that ends in the player's bag.</summary>
        public static ItemStack SmallStack(Resource r)
        {
            ItemValue iv = BundleValue(r, BundleSize.Small);
            return iv != null ? new ItemStack(iv.Clone(), 1) : null;
        }

        public static string StockText()
        {
            Community c = ScRegistry.Community;
            return string.Format(Localization.Get("scStockText"), c.Get(Resource.Food), c.Get(Resource.Meds), c.Get(Resource.Ammo), c.Get(Resource.Materials), c.Get(Resource.Fuel),
                                 c.Get(Resource.Water), c.Get(Resource.Luxury));
        }

        // ---- daily use ----

        /// <summary>
        /// One day of the community: the wells and dew collectors fill the water store, the garden adds its food and the medicinal
        /// crops their medical while a medic is at home (round FP1), then food and
        /// water for every member who has arrived (round ie1: whole units from ScEconomy, nothing carried), meds for injured
        /// members (one per injury, healing it), and the day's ammo resupplies reported (no ammo upkeep), and the Meds the
        /// members' own medical restocks took (round md1). Appends a summary line.
        /// </summary>
        public static void DailyConsume(int day, StringBuilder summary)
        {
            Community c = ScRegistry.Community;
            int members = ScRegistry.Members.Count;
            // round HC1: this rollover decides hunger and thirst afresh - the day before's changes and pending ones are history
            coverNotes.Current.Clear();
            // water facilities in the home zone (the last scan's count): they run with or without anyone to drink
            int drawn = Math.Max(0, c.HomeWater);
            if (drawn > 0) c.Add(Resource.Water, drawn);
            // round FB3: Boost Yields pressed on the day this rollover closes pays out here, once - TakeMult marks it paid (and
            // logs it) even when there is nothing to multiply, so a rerun of this rollover never pays it again
            int boost = ScFarmBoost.TakeMult(day);
            if (members == 0)
            {
                c.Hungry = false; c.Thirsty = false; c.HungryDay = c.ThirstyDay = -1; c.AmmoOpened = 0; c.AmmoShort = false; c.MedsRestocked = 0;
                if (drawn > 0) { if (summary.Length > 0) summary.Append(' '); summary.Append(string.Format(Localization.Get("scDailyWells"), drawn)); }
                return;
            }

            // Gardening (round fd1): living crops in the zone (last scan) feed the stockpile - 1 food per CropsPerFood crops,
            // lowered by the best gardener at home (ScEconomy.Harvest), the remainder dropped, never carried; no gardener needed.
            // Every gardener at home still learns from tending them.
            int harvested = ScFarmBoost.Boosted(ScEconomy.Harvest(), boost);     // round FB3: x BoostYieldsMult on a boosted day
            if (harvested > 0) c.Add(Resource.Food, harvested);
            // round FP1: every crop grown in the base teaches the gardeners at home (food, medicinal or other; wild crops never count)
            if (c.Crops > 0 || c.MedCrops > 0 || c.OtherCrops > 0)
            {
                foreach (var g in ScRegistry.Members.Values)
                    if (g.Specialty == Specialty.Gardening && g.IsHome && g.Status != MemberStatus.OnRun) ScSkills.AddSpecialtyXp(g, 2f);
            }

            // Medicinal crops (round FP1, the user 2026-12-01): 1 medical per CropsPerMeds medicinal crops, lowered by the best
            // medic at home (ScEconomy.HerbalMeds), the remainder dropped - and only while a resident with the Medicine specialty
            // is at home. Into the stockpile before the injured are treated below, as the garden's food lands before the meal;
            // the medic who makes it learns from it.
            Member herbalist;
            int herbPer;
            int herbal = ScFarmBoost.Boosted(ScEconomy.HerbalMeds(out herbalist, out herbPer), boost);   // round FB3: still needs the medic
            if (herbal > 0)
            {
                c.Add(Resource.Meds, herbal);
                if (herbalist != null) ScSkills.AddSpecialtyXp(herbalist, 2f);
            }

            // food (round ie1): ScEconomy.FoodEaten - MemberFoodPerDay a member who has arrived (a trait's eats= instead), less
            // the best cook's ceil(stars / CookStarsPerFood), never more than half. Whole units: a short day is a hungry day,
            // nothing is owed or carried to the next
            int foodRaw, cookSaved, rationCut;
            Member cook;
            // round fd1: the rollover into `day` closes day - 1; rationing enacted that day eats RationShare of it
            int foodWhole = ScEconomy.FoodEaten(day, out foodRaw, out cookSaved, out cook, out rationCut);
            int foodUsed = Math.Min(foodWhole, c.Get(Resource.Food));
            c.Add(Resource.Food, -foodUsed);
            bool hungry = foodUsed < foodWhole;
            c.Hungry = hungry;
            c.HungryDay = hungry ? day : -1;      // round HC1: this day began hungry - hunger follows the stockpile until the next rollover

            // water (round wl): MemberWaterPerDay a member who has arrived (ScEconomy.WaterDrunk); short = thirsty, the hunger rules again
            int waterWhole = ScEconomy.WaterDrunk();
            int waterUsed = Math.Min(waterWhole, c.Get(Resource.Water));
            c.Add(Resource.Water, -waterUsed);
            bool thirsty = waterUsed < waterWhole;
            c.Thirsty = thirsty;
            c.ThirstyDay = thirsty ? day : -1;    // round HC1: the same for thirst

            // meds: one bundle heals 1 + floor(medic stars x MedicPerStar) injuries
            if (cook != null && foodUsed > 0) ScSkills.AddSpecialtyXp(cook, 2f);
            Member medic;
            int medicStars = ScSkills.BestSpecialist(Specialty.Medicine, out medic);
            int healsPerBundle = 1 + (int)Math.Floor(medicStars * ScConfig.MedicPerStar);
            int medsUsed = 0, stillInjured = 0, healsLeft = 0, healed = 0;
            int clinic = ScOutpostPerks.PerkActive(Resource.Meds) ? ScConfig.OutpostClinicHeals : 0;   // a medical outpost's field clinic
#if SC_V34
            int selfHealed = 0;
            GameRandom healRnd = ScCommunity.World != null ? ScCommunity.World.GetGameRandom() : null;
#endif
#if SC_V34
            // round FA2a: latrine sickness counts down a day (who was sick at the start rolls no new sickness today); the
            // Infirmary's free care (members at home) and its medic's extra heals a bundle; the sick are treated before the
            // injured below (a bundle opened for them heals the injured too)
            var fa2a = new StringBuilder();
            HashSet<int> sickAtStart = ScSickness.CountDown();
            int infFree = ScInfirmary.FreeCareToday(), infFreeInjured = 0, infFreeSick;
            healsPerBundle += ScInfirmary.MedicBonus(medic);
            healed += ScInfirmary.TreatSick(ref infFree, ref healsLeft, ref medsUsed, healsPerBundle, fa2a, out infFreeSick);
#endif
            foreach (var m in ScRegistry.Members.Values)
            {
                if (!m.Injured) continue;
#if SC_V34
                // round m1t (T1): Fast Healer - her injury heals with no Meds bundle (or clinic place) half of the time
                if (ScTraitEffects.HealsUnaided(m, healRnd)) { m.Injured = false; selfHealed++; continue; }   // no medic XP for it
                // round H2: Former Medic (medic=) at home patches her up - no Meds bundle, no clinic place
                if (ScHidden.FreeHeal(m, day, summary)) continue;      // its own line names who patched up whom
#endif
#if SC_V34
                // round FA2a: the Infirmary's free care for a member at home, before the clinic's places
                if (infFree > 0 && ScSickness.AtHome(m)) { infFree--; infFreeInjured++; m.Injured = false; healed++; continue; }
#endif
                if (clinic > 0) { clinic--; m.Injured = false; healed++; continue; }
                if (healsLeft == 0 && c.Get(Resource.Meds) > 0) { c.Add(Resource.Meds, -1); medsUsed++; healsLeft = healsPerBundle; }
                if (healsLeft > 0) { healsLeft--; m.Injured = false; healed++; }
                else stillInjured++;
            }
            if (healed > 0 && medic != null && medicStars > 0) ScSkills.AddSpecialtyXp(medic, 2f);
#if SC_V34
            // round FA2a: the day's new sickness while latrines are short (after the care: one cured today is not sick again
            // today), then Dry out's day; their lines follow the day's others
            if (infFreeSick + infFreeInjured > 0)
                ScSickness.Append(fa2a, string.Format(Localization.Get("scDailyInfFree"), infFreeSick + infFreeInjured));
            ScSickness.Roll(day, fa2a, sickAtStart, healRnd);
            ScInfirmary.DryOutDaily(day, fa2a);
#endif

            // Wits: every day lived
            foreach (var m in ScRegistry.Members.Values) ScSkills.AddXp(m, Skill.Wits, ScConfig.DailyWitsXp);
            // round FA3a: the Gym's Fighting XP and the Range's Shooting XP for the residents at home (ScGym, ScRange); their lines
            // go at the end of the day's summary, after what was used
            var training = new StringBuilder();
            ScGym.Daily(day, training);
            ScRange.Daily(day, training);

            // ammo: no daily upkeep (decision D3, the weapons task's W3 call: ammo is spent only by shooting). The
            // survivors' guns are finite and are refilled from the stockpile only when they run low in the base or at an
            // outpost (ScAmmo), which opens a bundle when it needs one: today's "ammo used" is the bundles opened since
            // the last rollover, and "out of ammo" means a resupply found the stockpile empty
            int ammoUsed = c.AmmoOpened;
            bool dryAmmo = c.AmmoShort;
            c.AmmoOpened = 0;
            c.AmmoShort = false;
            // round md1 (decision 23): the Meds members' own restocks took since the last rollover (ScMedic.Restock), shown
            // apart from the injury Meds above
            int restocked = c.MedsRestocked;
            c.MedsRestocked = 0;

            if (summary.Length > 0) summary.Append(' ');     // runs and outposts report first
            summary.Append(string.Format(Localization.Get("scDailyUse"), foodUsed, medsUsed, ammoUsed, waterUsed));
            if (restocked > 0) summary.Append(' ').Append(string.Format(Localization.Get("scDailyMedsRestock"), restocked));
            // round FB3: a boosted day says so on its lines ("x2"), and says when the boost had nothing to multiply
            if (harvested > 0) summary.Append(' ').Append(string.Format(Localization.Get(boost > 1 ? "scDailyHarvestBoost" : "scDailyHarvest"), harvested, boost));
            if (herbal > 0) summary.Append(' ').Append(string.Format(Localization.Get(boost > 1 ? "scDailyHerbalBoost" : "scDailyHerbal"), herbal, boost));   // round FP1
            if (boost > 1 && harvested + herbal == 0) summary.Append(' ').Append(Localization.Get("scDailyBoostNothing"));
            if (rationCut > 0) summary.Append(' ').Append(string.Format(Localization.Get("scDailyRationed"), rationCut));   // round fd1
            if (drawn > 0) summary.Append(' ').Append(string.Format(Localization.Get("scDailyWells"), drawn));
            if (hungry) summary.Append(' ').Append(Localization.Get("scDailyHungry"));
            if (thirsty) summary.Append(' ').Append(Localization.Get("scDailyThirsty"));
            if (stillInjured > 0) summary.Append(' ').Append(string.Format(Localization.Get("scDailyInjured"), stillInjured));
#if SC_V34
            if (selfHealed > 0) summary.Append(' ').Append(string.Format(Localization.Get("scDailySelfHealed"), selfHealed));   // round m1t
            if (fa2a.Length > 0) summary.Append(' ').Append(fa2a);      // round FA2a: the infirmary, sickness, Dry out
#endif
            if (dryAmmo) summary.Append(' ').Append(Localization.Get("scDailyNoAmmo"));
            if (training.Length > 0) summary.Append(' ').Append(training);     // round FA3a
        }

        // ---- round HC1: hunger and thirst follow the stockpile on a day that began short ----

        /// <summary>
        /// Round HC1 (the user's review answer): real seconds a change's condition must hold, unbroken, before a flag changes - the
        /// debounce, both ways, so depositing and withdrawing around the line never sends a stream of messages.
        /// </summary>
        public const float CoverSettleSeconds = 3f;

        /// <summary>The change a check made to one flag: none, ended (the stockpile covers tonight), back (it no longer does).</summary>
        public const int CoverNone = 0, CoverEnded = 1, CoverBack = 2;

        /// <summary>
        /// Round HC1, session only, per community (ScHomeState): each flag's last change since the rollover (world time, which
        /// change) for sc status, and since when (real time) its pending change's condition has held (-1: none pending) - the
        /// debounce. The rollover clears it (DailyConsume); nothing in it is saved, so a load starts with nothing pending.
        /// </summary>
        private sealed class CoverNote
        {
            public ulong FoodAt, WaterAt;
            public int FoodWas, WaterWas;
            public float FoodSince = -1f, WaterSince = -1f;
            public void Clear() { FoodAt = WaterAt = 0UL; FoodWas = WaterWas = CoverNone; FoodSince = WaterSince = -1f; }
        }
        private static readonly ScHomeState<CoverNote> coverNotes = new ScHomeState<CoverNote>();

        /// <summary>Round HC1: a new world forgets the notes and the pending changes (ModApi, GameStarting).</summary>
        public static void Reset() { coverNotes.Reset(); }

        /// <summary>
        /// Round HC1 (the user's review answer, "Yes, same day"): the rollover that opened the community's day found too little
        /// food (Community.HungryDay, saved), so hunger may come back today when the stockpile drops below tonight's food. Every
        /// rollover rewrites HungryDay (its day, or -1), so this is "the last rollover found it short" while the community's day
        /// is still that one or earlier: "sc day"'s resync back to the world's day and a world day set back (the ticker puts
        /// LastDay back) keep the last rollover's flag and its arming, as the flag itself always stayed until the next rollover;
        /// a paused community that resumes (LastDay moved on with no rollover) is disarmed - its flag can still end, never come
        /// back. A well-stocked day (the rollover was not short) is never armed: hunger cannot start mid-day.
        /// </summary>
        public static bool HungerArmed(Community c) { return c != null && c.HungryDay >= 0 && c.HungryDay >= c.LastDay; }

        /// <summary>Round HC1: the same for thirst (Community.ThirstyDay).</summary>
        public static bool ThirstArmed(Community c) { return c != null && c.ThirstyDay >= 0 && c.ThirstyDay >= c.LastDay; }

        /// <summary>
        /// Round HC1 (the user 2026-12-01: "once there's enough food/water for the community, the morale penalty clears"; the
        /// review answers: it comes back the same day, and rationing counts): one check of the community in scope at real time
        /// now. Hungry ends when the stockpile covers tonight's food (ScEconomy.FoodCoversDay: stock + the garden's harvest at
        /// least what tonight's rollover eats, tonight's rationing included) and, on a day that began hungry (HungerArmed),
        /// comes back when it no longer does; Thirsty the same with WaterCoversDay (stock + the wells and dew collectors at
        /// least what is drunk). Either change waits until its condition has held CoverSettleSeconds unbroken. food / water:
        /// CoverNone, CoverEnded or CoverBack. A registry change plus the debounce's session state - no save, no tell
        /// (TickCovered). The next rollover decides both afresh (DailyConsume). Host only.
        /// </summary>
        public static bool SettleCover(float now, out int food, out int water)
        {
            Community c = ScRegistry.Community;
            CoverNote note = coverNotes.Current;
            food = Settle(c.Hungry, HungerArmed(c), true, now, ref note.FoodSince);
            water = Settle(c.Thirsty, ThirstArmed(c), false, now, ref note.WaterSince);
            if (food != CoverNone) c.Hungry = food == CoverBack;
            if (water != CoverNone) c.Thirsty = water == CoverBack;
            return food != CoverNone || water != CoverNone;
        }

        /// <summary>One flag's check: the change it is due (CoverNone until its condition has held CoverSettleSeconds).</summary>
        private static int Settle(bool on, bool armed, bool food, float now, ref float since)
        {
            if (!on && !armed) { since = -1f; return CoverNone; }      // a day that did not begin short: nothing to follow
            bool covers = food ? ScEconomy.FoodCoversDay() : ScEconomy.WaterCoversDay();
            if (on != covers) { since = -1f; return CoverNone; }       // hungry and short, or fed and covered: as it should be
            if (since < 0f || now < since) since = now;               // first seen (or the clock went back): from now
            if (now - since < CoverSettleSeconds) return CoverNone;
            since = -1f;
            return on ? CoverEnded : CoverBack;
        }

        /// <summary>
        /// Round HC1: ScTicker, every second in each online community's pass (inside its scope), after the rollover and before
        /// Relink; now = real time (Time.unscaledTime). Nothing to do unless a flag is on or armed (SettleCover). A change: morale
        /// and every mood are recomputed at once (the -20 Food or Water term and each member's -10 go or come back), the HUD's
        /// morale is due this second (ScMorale.SyncHud, later in the same pass), the community is told - one message per flag -
        /// and its Recent days line for the day is written (one line, replaced at each change: NoteCoverLedger), and the registry
        /// is saved (clients get the snapshot's hungry= / thirsty= at the next push, a second later). Relink, right after this in
        /// the same pass, puts buffSCHungry / buffSCThirsty on or takes them off every loaded member (SyncStatusBuffs).
        /// </summary>
        public static void TickCovered(World w, float now)
        {
            if (!ScRegistry.Loaded) return;
            Community c = ScRegistry.Community;
            int food, water;
            if (!SettleCover(now, out food, out water)) return;
            ulong at = Math.Max(1UL, w != null ? w.worldTime : 0UL);
            CoverNote note = coverNotes.Current;
            if (food != CoverNone) { note.FoodAt = at; note.FoodWas = food; }
            if (water != CoverNone) { note.WaterAt = at; note.WaterWas = water; }
            ScMorale.Recompute();
            ScMorale.HudDue();
            string label = ScCommunities.Count > 1 ? " - " + ScRegistry.Current.Label : "";
            int cut;
            if (food != CoverNone)
                ScLog.Out((food == CoverEnded ? "hunger over" : "hungry again") + ": the stockpile holds " + c.Get(Resource.Food) + " food, tonight takes "
                          + ScEconomy.FoodToCoverDay(out cut) + " of it" + (cut > 0 ? " (rationed, -" + cut + ")" : "") + " (round HC1)" + label);
            if (water != CoverNone)
                ScLog.Out((water == CoverEnded ? "thirst over" : "thirsty again") + ": the stockpile holds " + c.Get(Resource.Water) + " water, tonight takes "
                          + ScEconomy.WaterToCoverDay() + " of it (round HC1)" + label);
            if (ScRegistry.Members.Count > 0)           // as the day's summary: no news with nobody to feed
            {
                if (food != CoverNone) ScPlayers.TellCommunityKey(food == CoverEnded ? "scFedAgain" : "scHungryAgain", food == CoverEnded ? "" : "ui_denied");
                if (water != CoverNone) ScPlayers.TellCommunityKey(water == CoverEnded ? "scWateredAgain" : "scThirstyAgain", water == CoverEnded ? "" : "ui_denied");
                NoteCoverLedger(food, water);
            }
            ScRegistry.SaveAtomic();
        }

        /// <summary>Round HC1: the Recent days line's parts - hunger's, then thirst's - by the last change of the day (index CoverEnded, CoverBack).</summary>
        private static readonly string[] HungerParts = { null, "scLedgerHungerOver", "scLedgerHungerBack" };
        private static readonly string[] ThirstParts = { null, "scLedgerThirstOver", "scLedgerThirstBack" };

        /// <summary>
        /// The line's text for hunger's last change f and thirst's w (CoverNone leaves that part out); null for neither. In the
        /// form the save keeps (ScRegistry's ledger= writes each line cleaned: ';' and '=' replaced, no line breaks), so the line
        /// is found by its text after a load too.
        /// </summary>
        private static string CoverLedgerText(int f, int w)
        {
            string a = f != CoverNone ? Localization.Get(HungerParts[f]) : null, b = w != CoverNone ? Localization.Get(ThirstParts[w]) : null;
            string t = a != null && b != null ? a + ", " + b : a ?? b;
            if (t == null) return null;
            return t.Replace("\r", "").Replace("\n", " ").Replace("=", "-").Replace(";", ",").Trim();
        }

        /// <summary>
        /// Round HC1 (the review: the 7-line Recent days list must not lose the daily summaries): one line a day for hunger and
        /// thirst, whatever the number of changes - it says each one's last change of the day ("hunger ended (...), thirsty
        /// again (...)"). The day's line is found by its text (no state: after a load too), rewritten and moved to the top; with
        /// none yet it is added (ScOutposts.NoteLedger). food / water: this check's changes (CoverNone keeps that part).
        /// </summary>
        internal static void NoteCoverLedger(int food, int water)
        {
            Community c = ScRegistry.Community;
            string prefix = "day " + ScCommunity.Today + ": ";
            int at = -1, pf = CoverNone, pw = CoverNone;
            for (int i = 0; i < c.Ledger.Count && at < 0; i++)
            {
                string l = c.Ledger[i];
                if (l == null || !l.StartsWith(prefix, StringComparison.Ordinal)) continue;
                for (int f = 0; f < 3 && at < 0; f++)
                    for (int w = 0; w < 3 && at < 0; w++)
                        if ((f != CoverNone || w != CoverNone) && l == prefix + CoverLedgerText(f, w)) { at = i; pf = f; pw = w; }
            }
            string text = CoverLedgerText(food != CoverNone ? food : pf, water != CoverNone ? water : pw);
            if (text == null) return;
            if (at >= 0) c.Ledger.RemoveAt(at);
            ScOutposts.NoteLedger(text);
        }

        /// <summary>Round HC1: sc status's line - each stock against what tonight takes from it, whether the day began short, and this session's changes.</summary>
        public static string CoverLine()
        {
            Community c = ScRegistry.Community;
            CoverNote note;
            coverNotes.TryGet(ScRegistry.CurrentId, out note);
            int cut;
            int food = ScEconomy.FoodToCoverDay(out cut);
            return "tonight covered (round HC1): food " + c.Get(Resource.Food) + " of " + food + (cut > 0 ? " (rationed, -" + cut + ")" : "")
                   + CoverState(c.Hungry, HungerArmed(c), "hungry", note != null ? note.FoodAt : 0UL, note != null ? note.FoodWas : CoverNone, note != null ? note.FoodSince : -1f)
                   + ", water " + c.Get(Resource.Water) + " of " + ScEconomy.WaterToCoverDay()
                   + CoverState(c.Thirsty, ThirstArmed(c), "thirsty", note != null ? note.WaterAt : 0UL, note != null ? note.WaterWas : CoverNone, note != null ? note.WaterSince : -1f);
        }

        private static string CoverState(bool on, bool armed, string word, ulong at, int was, float since)
        {
            var sb = new StringBuilder(" (");
            sb.Append(on ? word + " until the stockpile holds it" : "not " + word);
            if (armed) sb.Append(on ? "; the day began " + word : "; the day began " + word + ", so it comes back below it");
            if (at > 0UL) sb.Append("; ").Append(was == CoverBack ? "came back " : "ended ").Append(ScBaseAttack.Clock(at));
            if (since >= 0f) sb.Append("; changing within ").Append(CoverSettleSeconds.ToString("0", System.Globalization.CultureInfo.InvariantCulture)).Append(" s");
            return sb.Append(')').ToString();
        }

        /// <summary>
        /// Whole bundles of each resource the next rollover will want (the Home Status panel shows a stock below it in red).
        /// Round ie1: every figure is the rollover's own function (ScEconomy), so the panel and the rollover agree:
        ///   food      - ScEconomy.FoodEaten (the members who have arrived, their traits, the cook), less ScEconomy.Harvest(day)
        ///               (round FB3 fix F1: the next rollover's, so Boost Yields pressed today counts, as in DailyFlow);
        ///   meds      - one bundle per healsPerBundle injured members the outpost clinic does not cover, less
        ///               ScEconomy.HerbalMeds(day) (round FP1: the medicinal crops' medical lands first; FB3 F1: boosted too);
        ///   ammo      - no upkeep (D3): 1 while any member at home fights with a gun, so an empty stockpile (no resupply)
        ///               shows red;
        ///   materials - ScEconomy.Upkeep, the producing outposts' upkeep by level;
        ///   fuel      - ScEconomy.Haulage of what the rollover will deliver (ScOutposts.ProjectedDelivery);
        ///   water     - ScEconomy.WaterShortfall, what is drunk less what the wells and dew collectors add first;
        ///   luxury    - nothing (only the Activities spend it).
        /// </summary>
        public static int[] NeedForRollover()
        {
            // round MP1: a client shows the server's figures (the outposts' delivery reads the server's power and runtime state)
            if (ScMirror.Active)
            {
                int[] mn = ScMirror.Ints("need", ScNames.ResourceCount);
                if (mn != null) return mn;
            }
            var need = new int[ScNames.ResourceCount];
            int day = ScCommunity.Today + 1;       // the next rollover's day
            // the review of ie1 (L3): the outposts' upkeep and hauling are due with or without members
            if (ScRegistry.Outposts.Count > 0)
            {
                need[(int)Resource.Materials] = ScEconomy.Upkeep(day);
                need[(int)Resource.Fuel] = ScEconomy.Haulage(ScOutposts.ProjectedDelivery(day));
            }
            if (ScRegistry.Members.Count == 0) return need;
            need[(int)Resource.Water] = ScEconomy.WaterShortfall();
            // round FB3 fix F1: tonight's harvest and medicinal crops as the rollover will give them (Boost Yields pressed today
            // counts, as in DailyFlow), so the Home Status need agrees with the rollover
            need[(int)Resource.Food] = Math.Max(0, ScEconomy.FoodEaten() - ScEconomy.Harvest(day));

            bool gunner = false;
            foreach (var m in ScRegistry.Members.Values)
                if (m.Ranged && m.Status == MemberStatus.Resident) gunner = true;
            need[(int)Resource.Meds] = Math.Max(0, MedsForRollover() - ScEconomy.HerbalMeds(day));   // round FP1: less what the medicinal crops give first
            need[(int)Resource.Ammo] = gunner ? 1 : 0;
            return need;
        }

        /// <summary>
        /// NeedForRollover's meds term: whole Meds bundles the next rollover will want for injured members - one per
        /// healsPerBundle (1 + floor(medic stars x MedicPerStar)) injured members the outpost clinic does not cover. Also the
        /// reserve a member's own medical restock never takes (round md1, ScMedic.Restock, MedsResupplyKeepForInjured). A
        /// pure read.
        /// </summary>
        public static int MedsForRollover()
        {
            if (ScRegistry.Members.Count == 0) return 0;
            Member medic;
            int medicStars = ScSkills.BestSpecialist(Specialty.Medicine, out medic);
            int healsPerBundle = 1 + (int)Math.Floor(medicStars * ScConfig.MedicPerStar);
#if SC_V34
            // round FA2a: the sick too (treated first), less the Infirmary's free care, with its medic's extra heals a bundle
            return ScInfirmary.RolloverMeds(healsPerBundle, medic);
#else
            int injured = 0;
            foreach (var m in ScRegistry.Members.Values)
                if (m.Injured) injured++;
            if (ScOutpostPerks.PerkActive(Resource.Meds)) injured = Math.Max(0, injured - ScConfig.OutpostClinicHeals);
            return (injured + healsPerBundle - 1) / healsPerBundle;
#endif
        }
    }
}
