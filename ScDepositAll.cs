using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round PK1 (the user, 2026-12-22: "a new button in the community window to deposit all bundles the player is carrying, or
    /// bundles stored in a vehicle that is inside the land claim"): the community window's DEPOSIT BUNDLES - every bundle in the
    /// player's bag and toolbelt, and every bundle in the vehicles on the same ground, into the stockpile at one press.
    /// - Where: the player stands inside their community's home claim (an upgraded claim's whole zone), or on a held outpost's
    ///   ground (its box is the stockpile's door out there): its building's plot, or its flag's own land claim around it (the street in
    ///   front, where the car is). The vehicles are the ones inside that same claim or outpost.
    /// - Which vehicles: in the world, with storage, that the player could open: their own, shared with them by its keypad, or
    ///   unlocked and nobody's or a community mate's. Never one that somebody has open or is picking up (busy: said in the answer).
    /// - A locked slot (the padlock of the bag's and the vehicle's own windows) keeps its bundle, as vanilla's sorting and moving do.
    /// Who does what, as at the packing station (ScActionsStock): the carried bundles leave on the player's own machine first, then
    /// stock.depositall asks the server, which takes the vehicles' bundles itself (a vehicle's storage is the server's while nobody
    /// has it open), credits everything and pays the depositor's Influence once. A refusal gives the carried ones back.
    ///
    /// stock.depositall  carried bundles, their units per Resource (7)
    /// Hints: moved (every bundle), units (per Resource, "a,b,..."), cars (vehicles emptied), carb (bundles from them), busy (vehicles
    /// skipped because somebody has them open), stock and infearn as stock.deposit's.
    /// </summary>
    public static class ScDepositAll
    {
        public const string Op = "stock.depositall";
        private const string HintMoved = "moved", HintUnits = "units", HintCars = "cars", HintCarBundles = "carb", HintBusy = "busy";

        /// <summary>A remote player's carried bundles are their own word (trusted in co-op): more than this many slots' full stacks is a mistake.</summary>
        private const int MaxCarriedSlots = 500;

        // ------------------------------------------------------------------ where (every machine) ----

        /// <summary>Is the position inside the home claim, or on a held outpost's ground (outpost: which one) of the community in scope?</summary>
        public static bool OnGround(Vector3 world, out Outpost outpost)
        {
            outpost = null;
            if (!ScRegistry.Loaded && !ScRegistry.Mirrored) return false;
            Vector3i b = World.worldToBlockPos(world);
            if (ScZone.HasHome && ScZone.Contains(b)) return true;
            outpost = ScOutposts.OutpostAt(b.x, b.z);
            if (outpost == null)
                foreach (Outpost o in ScRegistry.Outposts) if (o.Holding && OnOutpost(o, b)) { outpost = o; break; }
            return outpost != null;
        }

        private static bool OnOutpost(Outpost o, Vector3i b)
        {
            int r = ScZone.VanillaRadius;
            return o.Contains(b.x, b.z) || (Math.Abs(b.x - o.Flag.x) <= r && Math.Abs(b.z - o.Flag.z) <= r);
        }

        private static bool SameGround(Vector3 world, Outpost outpost)
        {
            Vector3i b = World.worldToBlockPos(world);
            return outpost != null ? OnOutpost(outpost, b) : ScZone.Contains(b);
        }

        // ------------------------------------------------------------------ carried (the player's own machine) ----

        /// <summary>The bundles in the bag and on the toolbelt, those in locked bag slots left out.</summary>
        public static int Carried(EntityPlayerLocal p)
        {
            int n = 0;
            EachCarried(p, (belt, slot, stack, r, units) => { n += stack.count; });
            return n;
        }

        private static void EachCarried(EntityPlayerLocal p, Action<bool, int, ItemStack, Resource, int> visit)
        {
            if (p == null) return;
            Resource r;
            int units;
            ItemStackGrid grid = p.bag != null ? p.bag.ItemGrid : null;
            ItemStack[] items = grid != null ? grid.items : null;
            for (int i = 0; items != null && i < items.Length; i++)
                if (!grid.IsSlotLocked(i) && ScStockpile.IsBundle(items[i], out r, out units)) visit(false, i, items[i], r, units);
            Inventory inv = p.inventory;
            for (int i = 0; inv != null && i < Math.Min(inv.SlotCount, inv.Length); i++)
            {
                ItemStack s = inv.GetItem(i);
                if (ScStockpile.IsBundle(s, out r, out units)) visit(true, i, s, r, units);
            }
        }

        /// <summary>
        /// The press, on the player's own machine. say: the answer's line, its sound (null: none) and the bundles that went in (0 on a
        /// refusal) - at once on the host, a moment later on a client (the window may be closed by then).
        /// </summary>
        public static void Press(EntityPlayerLocal p, Action<string, string, int> say)
        {
            string why = ScActionsWindow.RequestRefusal();
            if (why != null) { say(ScActions.Localize(why), "ui_denied", 0); return; }
            Outpost o;
            if (p == null || !OnGround(p.position, out o)) { say(Localization.Get("scDepAllNotHere"), "ui_denied", 0); return; }
            ScConfig.EnsureParsed();
            var args = new int[1 + ScNames.ResourceCount];
            List<ItemStack> taken = TakeCarried(p, args);
            ScActions.Request(Op, args, null, reply =>
            {
                if (reply.Ok) { say(DoneText(reply), null, reply.HintInt(HintMoved, 0)); return; }
                string text = reply.Text;
                int fell = taken.Count > 0 ? ScItemTx.GiveToLocal(p, taken) : 0;
                if (fell > 0) text += (string.IsNullOrEmpty(text) ? "" : " ") + string.Format(Localization.Get("scDepositBack"), taken.Sum(s => s.count));
                say(text, string.IsNullOrEmpty(reply.Sound) ? "ui_denied" : reply.Sound, 0);
            });
        }

        /// <summary>
        /// Clears a slot and says whether it is empty now. The slot decides, not whether the call returned: it raises the bag's and the
        /// toolbelt's "changed" events, and another mod's listener that throws there would lose the bundle (round PK1's review, 4).
        /// </summary>
        private static bool Emptied(Action clear, Func<ItemStack> now)
        {
            try { clear(); }
            catch (Exception e) { ScLog.Once("depall-listener", e); }
            ItemStack s = now();
            return s == null || s.IsEmpty();
        }

        /// <summary>The carried bundles out of their slots (the list, to give back on a refusal), counted into args: bundles, then units per Resource.</summary>
        private static List<ItemStack> TakeCarried(EntityPlayerLocal p, int[] args)
        {
            var found = new List<KeyValuePair<bool, int>>();
            EachCarried(p, (belt, slot, stack, r, units) => found.Add(new KeyValuePair<bool, int>(belt, slot)));
            var taken = new List<ItemStack>();
            foreach (KeyValuePair<bool, int> f in found)
            {
                try
                {
                    Resource r;
                    int units;
                    ItemStack s = f.Key ? p.inventory.GetItem(f.Value) : p.bag.ItemGrid.items[f.Value];
                    if (!ScStockpile.IsBundle(s, out r, out units)) continue;
                    ItemStack was = s.Clone();
                    bool belt = f.Key;
                    int slot = f.Value;
                    if (!Emptied(() => { if (belt) p.inventory.SetItem(slot, ItemStack.Empty.Clone()); else p.bag.SetSlot(slot, ItemStack.Empty.Clone()); },
                                 () => belt ? p.inventory.GetItem(slot) : p.bag.ItemGrid.items[slot]))
                    {
                        ScLog.Once("depall-slot", "a carried bundle did not leave its slot - left where it is");
                        continue;
                    }
                    taken.Add(was);
                    args[0] += was.count;
                    args[1 + (int)r] += was.count * units;
                }
                catch (Exception e)
                {
                    ScLog.Once("depall-carried", e);
                }
            }
            return taken;
        }

        /// <summary>"9 bundles added to the stockpile: 12 food, 6 water. 4 of them came from 2 vehicles." and what it earned.</summary>
        private static string DoneText(ScActionReply reply)
        {
            var units = new int[ScNames.ResourceCount];
            string[] parts = (reply.HintStr(HintUnits, "") ?? "").Split(',');
            for (int i = 0; i < units.Length && i < parts.Length; i++) int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out units[i]);
            string s = string.Format(Localization.Get("scDepositedUnits"), reply.HintInt(HintMoved, 0), ScOutposts.Amounts(units));
            int cars = reply.HintInt(HintCars, 0), busy = reply.HintInt(HintBusy, 0), earned = reply.HintInt(ScInfluenceView.HintEarned, 0);
            if (cars > 0) s += " " + string.Format(Localization.Get("scDepAllFromCars"), reply.HintInt(HintCarBundles, 0), cars);
            if (busy > 0) s += " " + Localization.Get("scDepAllSkipped");
            if (earned > 0) s += " " + string.Format(Localization.Get("scIn4StripEarned"), ScInfluenceView.Num(earned));
            return s;
        }

        // ------------------------------------------------------------------ vehicles (the server) ----

        /// <summary>Could the player open its storage: theirs, shared by the keypad, or unlocked and nobody's or a community mate's.</summary>
        private static bool MayOpen(EntityVehicle v, EntityPlayer p)
        {
            PlatformUserIdentifierAbs me = ScVehicleLend.UserOf(p), owner = v.vehicle.OwnerId;
            if (me != null && ((owner != null && owner.Equals(me)) || (v.vehicle.AllowedUsers != null && v.vehicle.AllowedUsers.Contains(me)))) return true;
            if (v.isLocked && v.hasLock()) return false;
            return owner == null || ScPlayers.CommunityOfId(owner.CombinedString) == ScRegistry.CurrentId;
        }

        /// <summary>The vehicles on that ground (outpost null: the home claim) the player could open; busy: how many of them somebody has open.</summary>
        private static List<EntityVehicle> Vehicles(EntityPlayer p, Outpost outpost, out int busy)
        {
            var l = new List<EntityVehicle>();
            busy = 0;
            VehicleManager vm = VehicleManager.Instance;
            if (vm == null) return l;
            for (int i = 0; i < vm.vehiclesActive.Count; i++)
            {
                EntityVehicle v = vm.vehiclesActive[i];
                try
                {
                    if (v == null || v.vehicle == null || v.bag == null || !v.hasStorage() || !SameGround(v.position, outpost) || !MayOpen(v, p)) continue;
                    if (LockManager.Instance != null && (LockManager.Instance.IsLockedServer(v, 0) || LockManager.Instance.IsLockedServer(v, 1))) { busy++; continue; }
                    l.Add(v);
                }
                catch (Exception e)
                {
                    ScLog.Once("depall-vehicle", e);
                }
            }
            return l;
        }

        /// <summary>The bundles on the ground's vehicles (the host's own window: a client's copy of a vehicle's storage may be old).</summary>
        public static int InVehicles(EntityPlayer p)
        {
            Outpost o;
            int busy, n = 0;
            if (!ScCommunity.IsHost || p == null || !OnGround(p.position, out o)) return 0;
            Resource r;
            int units;
            foreach (EntityVehicle v in Vehicles(p, o, out busy))
            {
                ItemStackGrid g = v.bag.ItemGrid;
                for (int i = 0; i < g.items.Length; i++) if (!g.IsSlotLocked(i) && ScStockpile.IsBundle(g.items[i], out r, out units)) n += g.items[i].count;
            }
            return n;
        }

        /// <summary>A vehicle's bundles out of its storage, counted per Resource in units; the bundles taken.</summary>
        private static int Unload(EntityVehicle v, int[] counts)
        {
            int n = 0;
            try
            {
                ItemStackGrid g = v.bag.ItemGrid;
                for (int i = 0; i < g.items.Length; i++)
                {
                    Resource r;
                    int units;
                    if (g.IsSlotLocked(i) || !ScStockpile.IsBundle(g.items[i], out r, out units)) continue;
                    int c = g.items[i].count, slot = i;
                    if (!Emptied(() => v.bag.SetSlot(slot, ItemStack.Empty.Clone()), () => v.bag.ItemGrid.items[slot])) continue;
                    counts[(int)r] += c * units;
                    n += c;
                }
            }
            catch (Exception e)
            {
                ScLog.Once("depall-unload", e);
            }
            if (n > 0) v.SetBagModified();          // as its own storage window does: to the clients near it
            return n;
        }

        // ------------------------------------------------------------------ the op (the server) ----

        [ScAction(Op, ScActionAccess.Community)]
        private static void Deposit(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            Outpost o;
            if (!OnGround(sender.position, out o)) { reply.Fail("scDepAllNotHere"); return; }
            ScConfig.EnsureParsed();
            int carried = args.Int(0);
            var counts = new int[ScNames.ResourceCount];
            bool bad = carried < 0;
            long sum = 0;
            for (int i = 0; i < counts.Length; i++)
            {
                counts[i] = args.Int(1 + i);
                if (counts[i] < 0) bad = true;
                sum += counts[i];
            }
            if (!bad && carried == 0) bad = sum != 0;
            // the host's own bag was just counted by this very build; a remote sender's figures are its own (ScActionsStock.Deposit's test)
            else if (!bad && !(sender is EntityPlayerLocal)) bad = !ScStockpile.DepositPlausible(counts, carried) || carried > (long)MaxCarriedSlots * ScActionsStock.LargestStack();
            if (bad)
            {
                ScLog.Once("depall-bad-" + sender.entityId, Op + " from " + sender.PlayerDisplayName + " is not plausible ("
                           + string.Join(",", Array.ConvertAll(args.Ints, x => x.ToString(CultureInfo.InvariantCulture))) + ") - refused");
                reply.Fail("scInternal", "");
                return;
            }
            int busy, cars = 0, fromCars = 0;
            foreach (EntityVehicle v in Vehicles(sender, o, out busy))
            {
                int n = Unload(v, counts);
                if (n <= 0) continue;
                cars++;
                fromCars += n;
            }
            if (cars > 0) VehicleManager.Instance.TriggerSave();      // the stockpile is saved at once below, the emptied vehicles within 10 s
            int moved = carried + fromCars;
            if (moved == 0) { reply.Fail(busy > 0 ? "scDepAllBusy" : "scDepAllNone"); return; }
            ScStockpile.CreditDeposit(counts, moved, sender.PlayerDisplayName + " from the community window (" + carried + " carried, " + fromCars + " out of " + cars
                                                     + " vehicle(s)" + (o != null ? ", at the outpost at " + o.Name : "") + ")");
            int earned = ScInfluenceEarn.Deposit(sender, counts, moved);
            reply.Done();
            ScActionsStock.SetStockHint(reply);
            reply.SetHint(HintMoved, moved);
            reply.SetHint(HintUnits, string.Join(",", Array.ConvertAll(counts, x => x.ToString(CultureInfo.InvariantCulture))));
            if (cars > 0) { reply.SetHint(HintCars, cars); reply.SetHint(HintCarBundles, fromCars); }
            if (busy > 0) reply.SetHint(HintBusy, busy);
            if (earned > 0) reply.SetHint(ScInfluenceView.HintEarned, earned);
        }
    }
}
