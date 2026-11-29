using System;
using System.Collections.Generic;
using System.Globalization;
using NPCSdcsCharacters.Pure;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round U4 (2026-11-16, decision D9; research/npc306/part_relationship.md section 3.2): a follower's drinks for putting out
    /// fire. 0-XNPCCore 3.4.06 lets a burning survivor douse herself; one with a Leader (a hired companion, and so SC's follower)
    /// spends a drink from her stores to do it (SdcsHealSeqApplyDouse; SdcsHasWater says she has one), anyone else douses for
    /// free. SC never stocked drinks on members, so a follower could burn once 0-XNPCCore's two seeded jars were gone. Drinks
    /// handed to her as gifts are used the same way.
    ///
    /// Here, at home (inside the community's zone), a follower (Following or PendingStation, with a Leader cvar) who carries fewer
    /// than MemberDrinksBelow (1) of 0-XNPCCore's douse drinks (DouseRules.DrinkNames, window and bag) is topped up to
    /// MemberDrinks (2) of MemberDrinkItem (boiled water), paid from the Water stockpile at packing value (a jar's points against
    /// PointsPerBundleWater; whole units are opened, what is left over pays the next jars this session), never from the water
    /// tonight's rollover needs. At most once per MemberDrinksCooldownHours per member (session only; a refusal - no Water, no
    /// room - does not start it, so she is topped up as soon as she can be). Into her inventory window
    /// first (0-XNPCCore's gift room for drinks is her bag), then her bag; never dropped; not while her window is open (the
    /// window copy would undo it). Called from ScMedic.HomeTick (ScAmmo.Tick's 5 s member loop: a ticker path). MemberDrinks 0:
    /// never.
    /// </summary>
    public static class ScDrinks
    {
        private static readonly Dictionary<int, ulong> lastAt = new Dictionary<int, ulong>();
        private static readonly Dictionary<int, string> lastWhy = new Dictionary<int, string>();
        /// <summary>Round MP6 (part H): a community's opened Water - one per community (ScHomeState): its points came from its stockpile.</summary>
        private sealed class WaterState
        {
            public int OpenPoints;
        }
        private static readonly ScHomeState<WaterState> homes = new ScHomeState<WaterState>();
        /// <summary>Session only: Water points opened from the stockpile and not yet given as drinks. Round MP6 (part H): the community in scope's.</summary>
        private static int openPoints { get { return homes.Current.OpenPoints; } set { homes.Current.OpenPoints = value; } }
        private static int topUps, given, refused;
        private const ulong TicksPerHour = 1000UL;

        public static void Reset()
        {
            lastAt.Clear();
            lastWhy.Clear();
            homes.Reset();                        // round MP6 (part H): every community's opened Water
            topUps = 0;
            given = 0;
            refused = 0;
        }

        internal static void HomeTick(Member m, EntityAlive e)
        {
            ScScope scope = ScHomeScope.Of(m != null ? m.CommunityId : -1);     // round MP6 (part H): her own community's stockpile, zone and opened Water
            try
            {
                if (ScConfig.MemberDrinks <= 0 || m == null || e == null || e.Buffs == null || e.IsDead()) return;
                if (m.Status != MemberStatus.Following && m.Status != MemberStatus.PendingStation) return;
                if (e.Buffs.GetCustomVar("Leader") <= 0f) return;                   // 0-XNPCCore charges a drink only with a Leader
                World w = e.world;
                if (w == null || w.IsRemote() || !ScCommunity.IsHost) return;
                if (!ScZone.HasHome || !ScZone.Contains(e.GetBlockPosition())) return;
                if (!ScNpc.UsesWindow(e) || ScAmmo.IsWindowOpen(e.entityId)) return;
                int have = Count(e);
                if (have >= ScConfig.MemberDrinksBelow) return;
                ulong now = w.worldTime, last;
                ulong cd = (ulong)(Math.Max(0f, ScConfig.MemberDrinksCooldownHours) * TicksPerHour);
                if (lastAt.TryGetValue(m.Id, out last) && now >= last && now - last < cd) return;
                // the Fable review (finding 4): only a top-up that placed something starts the cooldown, set below
                ItemValue drink = ItemClass.GetItem(ScConfig.MemberDrinkItem, true);
                if (drink == null || drink.IsEmpty() || drink.ItemClass == null || !DouseRules.IsDrink(drink.ItemClass.GetItemName()))
                {
                    Refuse(m, "MemberDrinkItem '" + ScConfig.MemberDrinkItem + "' is no drink 0-XNPCCore douses with");
                    return;
                }
                int want = ScConfig.MemberDrinks - have;
                if (want <= 0) return;
                Community c = ScRegistry.Community;
                // round pv1: a jar's packing value per piece in thousandths of a point (ScCategories.MilliEach, the price per
                // piece); worth nothing still costs 1 point, as before. The hand-out's cost is rounded up once (PointsUp), so
                // the opened points stay whole.
                long each = ScCategories.MilliEach(drink.ItemClass);
                if (each <= 0) each = ScCategories.MilliPerPoint;
                int perUnit = Math.Max(1, ScConfig.PointsPerBundle[(int)Resource.Water]);
                int reserve = ScEconomy.WaterShortfall();                           // tonight's rollover drinks first (round ie1: whole)
                int spare = Math.Max(0, c.Get(Resource.Water) - reserve);
                int give = (int)Math.Min((long)want, ScCategories.PiecesFor((long)openPoints + (long)spare * perUnit, each));
                if (give <= 0)
                {
                    Refuse(m, c.Get(Resource.Water) <= 0 ? "the stockpile has no Water" : "the stockpile has no Water to spare (" + reserve + " kept for tonight)");
                    return;
                }
                int placed = Place(e, drink, give);
                if (placed <= 0) { Refuse(m, "there is no room in " + ScMedic.Her(m) + " pack"); return; }
                int cost = (int)ScCategories.PointsUp(each, placed), opened = 0;     // round pv1: never above what give was sized on
                while (openPoints < cost && c.Get(Resource.Water) > 0) { c.Add(Resource.Water, -1); openPoints += perUnit; opened++; }
                openPoints = Math.Max(0, openPoints - cost);
                lastAt[m.Id] = now;
                topUps++;
                given += placed;
                lastWhy.Remove(m.Id);
                ScLog.Out(m.Name + " (id " + e.entityId + ") was given " + placed + " " + drink.ItemClass.GetItemName() + " for putting out fire (had " + have + "): "
                          + opened + " Water opened, " + openPoints + " point(s) left over, " + c.Get(Resource.Water) + " Water left (round U4)");
                if (opened > 0) ScRegistry.SaveAtomic();
            }
            catch (Exception ex)
            {
                ScLog.Once("drinks-home", ex);
            }
            finally
            {
                scope.Dispose();                  // round MP6 (part H)
            }
        }

        /// <summary>A refusal, logged and counted once per reason in a row (it is checked every 5 s: a refusal starts no cooldown).</summary>
        private static void Refuse(Member m, string why)
        {
            string last;
            if (lastWhy.TryGetValue(m.Id, out last) && last == why) return;
            lastWhy[m.Id] = why;
            refused++;
            ScLog.Out(m.Name + " needs a drink for putting out fire but " + why + " (round U4)");
        }

        /// <summary>0-XNPCCore's douse drinks she carries: inventory window and bag.</summary>
        public static int Count(EntityAlive e)
        {
            int n = CountIn(ScNpc.UsesWindow(e) ? ScNpc.Items(e) : null);
            if (e.bag != null) n += CountIn(e.bag.ItemGrid.items);
            return n;
        }

        private static int CountIn(ItemStack[] slots)
        {
            if (slots == null) return 0;
            int n = 0;
            foreach (ItemStack s in slots)
                if (s != null && !s.IsEmpty() && s.itemValue.ItemClass != null && DouseRules.IsDrink(s.itemValue.ItemClass.GetItemName())) n += s.count;
            return n;
        }

        /// <summary>One at a time into her inventory window (SCore's HarvestManager), else her bag; never dropped. Returns how many went in.</summary>
        private static int Place(EntityAlive e, ItemValue item, int count)
        {
            int placed = 0;
            for (int k = 0; k < count; k++)
            {
                if (HarvestManager.AddItem(e.entityId, new ItemStack(item.Clone(), 1))) { placed++; continue; }
                if (e.bag != null && e.bag.AddItem(new ItemStack(item.Clone(), 1))) { placed++; continue; }
                break;
            }
            return placed;
        }

        /// <summary>sc bond's line for the followers' drink top-up.</summary>
        public static string Report()
        {
            return "followers' drinks (round U4): " + (ScConfig.MemberDrinks > 0 ? "to " + ScConfig.MemberDrinks + " below " + ScConfig.MemberDrinksBelow + " of "
                   + ScConfig.MemberDrinkItem : "off") + " - " + topUps + " top-up(s), " + given + " drink(s) given, " + refused + " refusal(s), "
                   + openPoints.ToString(CultureInfo.InvariantCulture) + " Water point(s) open this session";
        }
    }
}
