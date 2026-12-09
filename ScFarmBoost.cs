using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FB3 (2026-12-08, FACILITY_BONUSES_PLAN.md 2.9; the user's answers Q109 A and Q110 A): Boost Yields, an action of
    /// the Farm plots row.
    ///  - Ready when: BoostYieldsMult is above 1 (else the button is not shown), the Farm was not boosted today, a Gardening
    ///    specialist is at home (ScSkills.BestSpecialist), the garden would give something tonight as it stands now (fix F1:
    ///    YieldNow, Harvest() + HerbalMeds(), the medic rule included; it can still change before the day ends), the presser
    ///    carries BoostYieldsFertilizer of FertilizerItem in their own bag and toolbelt (this machine's player only: a viewer
    ///    elsewhere is not judged on it), and can pay BoostYieldsInfluence (ScFacilityCosts.Apply adds that last, as for every
    ///    button). The Farm pays no upkeep (ScUpkeep's rooms and water sources only), so it is never stopped and this has no
    ///    stopped refusal.
    ///  - The press (this machine, FacilityAction.Press): the bags out of the presser's own bag and toolbelt; short, nothing is
    ///    taken and the need line says so. Then farm.boost with them; refused, they come back (into the bag, else at the feet).
    ///    The take-then-refund is ScStoveRepair's (stove.repair): a client request the server never answers is dropped without
    ///    a callback (ScActions.Purge), so the bags are lost then, as a stove repair's parts are; on a host and in single player
    ///    the op runs inline and always answers. Influence is charged on the server only when the boost goes through.
    ///  - The server (farm.boost): the day the client saw is today, the rollover into today has run (fix F1: else a press in
    ///    the second after midnight would overwrite yesterday's unpaid boost before it pays), the same refusals in the same
    ///    order (the fertilizer: what was sent), then FB1's Afford, the boost saved (Community.FarmBoostDay, farmboost=), FB1's
    ///    Charged (the Influence history: "Facility: Boost yields (Farm plots)") and an atomic save.
    ///  - The effect: the rollover into day D + 1 (it closes day D) multiplies Harvest() and HerbalMeds() by BoostYieldsMult,
    ///    after the remainder is dropped (5 crops at 1 per 5 = 1 food = 2 boosted); the medical still needs a medic at home;
    ///    nobody to harvest for = nothing extra. Exactly one payout per boosted day: TakeMult marks it paid in the rollover that
    ///    pays it (saved with that rollover's stock), so a rerun of that rollover ("sc day" ahead of the world, a world day going
    ///    back) pays nothing again, and a catch-up of several days pays only the rollover that closes the boosted day. A
    ///    community paused through that rollover (several communities, none of its players online) skips it with the day's
    ///    harvest. Real time does not apply.
    /// </summary>
    public static class ScFarmBoost
    {
        public const string Op = "farm.boost";
        /// <summary>The button's id: its label's localization key (FacilityAction.Id), and the history's name.</summary>
        public const string ActionId = "scUiFacBoostDo";
        /// <summary>
        /// The price id it pays (ScFacilityCosts.PriceOf: BoostYieldsInfluence; FacilityActionInfluence never names it).
        /// </summary>
        public const string PriceId = "BoostYields";
        /// <summary>The [community] key: farmboost=day, or day:paid once the rollover paid it.</summary>
        public const string Key = "farmboost";

        public const string KeyToday = "scUiFacBoostToday", KeyNoGardener = "scUiFacBoostNoGardener", KeyNeeds = "scUiFacBoostNeeds",
                            KeyOff = "scUiFacBoostOff", KeyDone = "scUiFacBoostDone", KeyBoosted = "scUiFacBoosted",
                            KeyNothing = "scUiFacBoostNothing";

        public enum Why { Ok, Off, Today, NoGardener, NothingToHarvest, NoFertilizer }

        /// <summary>Is the action on (BoostYieldsMult above 1)? Off: no button, and farm.boost refuses.</summary>
        public static bool On { get { return ScConfig.BoostYieldsMult > 1; } }

        // ------------------------------------------------------------------ pure ----

        /// <summary>
        /// Pure: why the boost cannot be pressed now, in the tab's order - off, already boosted today, no gardener at home,
        /// nothing to harvest (fix F1: yield, tonight's unboosted food and medical as the garden stands now, is 0), short of
        /// fertilizer (need 0: none needed; have less than 0: not known here, not judged). The Influence price comes after
        /// (ScFacilityCosts.Apply on the tab, Afford on the server).
        /// </summary>
        public static Why Decide(int mult, bool boostedToday, bool gardenerHome, int yield, int need, int have)
        {
            if (mult <= 1) return Why.Off;
            if (boostedToday) return Why.Today;
            if (!gardenerHome) return Why.NoGardener;
            if (yield <= 0) return Why.NothingToHarvest;
            if (need > 0 && have >= 0 && have < need) return Why.NoFertilizer;
            return Why.Ok;
        }

        /// <summary>
        /// Pure (fix F1): the rollover into today has not run yet - the community's last rollover day is before today (lastDay
        /// -1: no rollover yet, nothing to wait for). In the second after midnight, before ScTicker's rollover runs, a boost
        /// for the new day would overwrite yesterday's unpaid one and its price would be lost; farm.boost refuses then.
        /// </summary>
        public static bool RolloverPending(int lastDay, int today)
        {
            return lastDay >= 0 && lastDay < today;
        }

        /// <summary>
        /// Pure: the multiplier the rollover into rolloverDay applies to the garden - mult when the boost was pressed on the day
        /// that rollover closes (boostDay == rolloverDay - 1) and has not been paid out; else 1 (mult 1 or less: 1).
        /// </summary>
        public static int MultFor(int boostDay, bool paid, int rolloverDay, int mult)
        {
            if (mult <= 1 || paid || boostDay < 0 || rolloverDay <= 0 || boostDay != rolloverDay - 1) return 1;
            return mult;
        }

        /// <summary>
        /// Pure: a whole yield times the multiplier (after the remainder was dropped); 0 stays 0, never overflows.
        /// </summary>
        public static int Boosted(int whole, int mult)
        {
            if (whole <= 0) return 0;
            if (mult <= 1) return whole;
            long v = (long)whole * mult;
            return v > int.MaxValue ? int.MaxValue : (int)v;
        }

        /// <summary>Pure: farmboost's value - "day" or "day:paid"; false (day -1) for anything else.</summary>
        public static bool ParseValue(string val, out int day, out bool paid)
        {
            day = -1;
            paid = false;
            string[] f = (val ?? "").Trim().Split(':');
            int d;
            if (f.Length < 1 || f.Length > 2 || !int.TryParse(f[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out d) || d < 0) return false;
            if (f.Length == 2 && !string.Equals(f[1].Trim(), "paid", StringComparison.OrdinalIgnoreCase)) return false;
            day = d;
            paid = f.Length == 2;
            return true;
        }

        /// <summary>Pure: farmboost's value for a day and its paid flag ("" for no boost).</summary>
        public static string ValueText(int day, bool paid)
        {
            return day < 0 ? "" : day.ToString(CultureInfo.InvariantCulture) + (paid ? ":paid" : "");
        }

        // ------------------------------------------------------------------ the community (any machine) ----

        /// <summary>The multiplier the rollover into rolloverDay applies (1: none) - the registry's boost; any machine.</summary>
        public static int MultFor(int rolloverDay)
        {
            if (!ScRegistry.Ready) return 1;
            Community c = ScRegistry.Community;
            return c != null ? MultFor(c.FarmBoostDay, c.FarmBoostPaid, rolloverDay, ScConfig.BoostYieldsMult) : 1;
        }

        /// <summary>
        /// Fix F1: what the garden would give at tonight's rollover as it stands now, unboosted - Harvest() + HerbalMeds() (the
        /// medicinal crops only with a medic at home; 0 with nobody in the community). Any machine: the crops, the medicinal
        /// crops and the members are in the clients' copy. It can still change before the day ends (crops planted or picked, the
        /// medic leaving).
        /// </summary>
        public static int YieldNow()
        {
            if (!ScRegistry.Ready || ScRegistry.Community == null) return 0;
            return Math.Max(0, ScEconomy.Harvest()) + Math.Max(0, ScEconomy.HerbalMeds());
        }

        /// <summary>Was the Farm boosted today (paid out or not: once a day)?</summary>
        public static bool BoostedToday
        {
            get { return ScRegistry.Ready && ScRegistry.Community != null && ScRegistry.Community.FarmBoostDay >= 0 && ScRegistry.Community.FarmBoostDay == ScCommunity.Today; }
        }

        public static void ParseKey(Community c, string val)
        {
            int day;
            bool paid;
            if (c == null) return;
            if (!ParseValue(val, out day, out paid)) { ScLog.Warn("registry: farmboost='" + (val ?? "") + "' is not day or day:paid - no boost kept"); day = -1; paid = false; }
            c.FarmBoostDay = day;
            c.FarmBoostPaid = paid;
        }

        /// <summary>farmboost= (to clients too: the tab's "Already boosted today" and its About line).</summary>
        public static void WriteKey(Community c, StringBuilder sb)
        {
            if (c == null || c.FarmBoostDay < 0) return;
            sb.AppendLine(Key + "=" + ValueText(c.FarmBoostDay, c.FarmBoostPaid));
        }

        // ------------------------------------------------------------------ the rollover (the server) ----

        /// <summary>
        /// ScStockpile.DailyConsume, at the start of the rollover into rolloverDay: the multiplier this rollover applies to the
        /// garden (1: none). The boost it pays is marked paid here (saved with the rollover's stock by ScDaily.Run), and logged,
        /// also when there is nothing to multiply - and a boost the settings have switched off since is marked paid with nothing.
        /// </summary>
        public static int TakeMult(int rolloverDay)
        {
            Community c = ScRegistry.Community;
            if (c == null || c.FarmBoostDay < 0 || c.FarmBoostPaid || c.FarmBoostDay != rolloverDay - 1) return 1;
            int mult = MultFor(c.FarmBoostDay, c.FarmBoostPaid, rolloverDay, ScConfig.BoostYieldsMult);
            c.FarmBoostPaid = true;
            if (mult <= 1)
            {
                ScLog.Out("farm: Boost Yields of day " + c.FarmBoostDay + " pays nothing at the rollover into day " + rolloverDay
                          + ": BoostYieldsMult is " + ScConfig.BoostYieldsMult + " now");
                return 1;
            }
            int food = ScEconomy.Harvest(), meds = ScEconomy.HerbalMeds();
            ScLog.Out("farm: Boost Yields of day " + c.FarmBoostDay + " pays out at the rollover into day " + rolloverDay + ": x" + mult
                      + " - food " + food + " -> " + Boosted(food, mult) + ", medical " + meds + " -> " + Boosted(meds, mult)
                      + (ScRegistry.Members.Count == 0 ? " (nobody in the community)" : ""));
            return mult;
        }

        // ------------------------------------------------------------------ the fertilizer item ----

        /// <summary>FertilizerItem's value, null when the game has no such item (logged once).</summary>
        public static ItemValue FertilizerValue()
        {
            string name = ScConfig.FertilizerItem ?? "";
            ItemValue iv = name.Length > 0 ? ItemClass.GetItem(name, true) : null;
            if (iv == null || iv.IsEmpty() || iv.ItemClass == null)
            {
                ScLog.Once("farm-boost-item-" + name, "farm: no item named '" + name + "' (FertilizerItem) - Boost Yields cannot be paid with it");
                return null;
            }
            return iv;
        }

        /// <summary>
        /// The fertilizer's name for a count: the item's own localized name for 1, else its "&lt;item&gt;Plural" localization when
        /// there is one ("Bags of Fertilizer"; another mod's stand-in may add its own), else its name again.
        /// </summary>
        public static string FertilizerName(int count)
        {
            string item = ScConfig.FertilizerItem ?? "";
            try
            {
                if (count != 1 && item.Length > 0 && Localization.Exists(item + "Plural")) return Localization.Get(item + "Plural");
                ItemClass ic = item.Length > 0 ? ItemClass.GetItemClass(item, true) : null;
                string loc = ic != null ? ic.GetLocalizedItemName() : null;
                return string.IsNullOrEmpty(loc) ? item : loc;
            }
            catch (Exception) { return item; }
        }

        /// <summary>"5 Bags of Fertilizer".</summary>
        public static string ItemsText(int count)
        {
            return Fmt("scUiFacBoostItems", count, FertilizerName(count));
        }

        /// <summary>"Needs 5 Bags of Fertilizer." (the settings' count).</summary>
        public static string NeedsText(int need)
        {
            return Fmt(KeyNeeds, ItemsText(need));
        }

        /// <summary>The fertilizer this machine's player carries in bag and toolbelt (-1: no such item).</summary>
        public static int CountLocal(EntityPlayerLocal lp)
        {
            ItemValue iv = FertilizerValue();
            if (lp == null || iv == null) return -1;
            int type = iv.type;
            return ScItemTx.CountLocal(lp, x => x != null && x.type == type);
        }

        // ------------------------------------------------------------------ the tab (any machine) ----

        /// <summary>
        /// Why the viewer cannot press it now (null: they can; the price comes after, ScFacilityCosts.Apply). The fertilizer is
        /// judged for this machine's own player only: the server's tab for another player leaves it to farm.boost.
        /// </summary>
        public static string WhyNot(EntityPlayer viewer)
        {
            Community c = ScRegistry.Community;
            Member g;
            ScSkills.BestSpecialist(Specialty.Gardening, out g);
            int need = Math.Max(0, ScConfig.BoostYieldsFertilizer);
            int have = -1;
            var lp = viewer as EntityPlayerLocal;
            if (need > 0 && lp != null) have = Math.Max(0, CountLocal(lp));
            return Text(Decide(ScConfig.BoostYieldsMult, BoostedToday, g != null, YieldNow(), need, have), need);
        }

        /// <summary>A refusal's line (null for Ok).</summary>
        public static string Text(Why w, int need)
        {
            switch (w)
            {
                case Why.Off: return L(KeyOff);
                case Why.Today: return L(KeyToday);
                case Why.NoGardener: return L(KeyNoGardener);
                case Why.NothingToHarvest: return L(KeyNothing);
                case Why.NoFertilizer: return NeedsText(need);
            }
            return null;
        }

        /// <summary>
        /// The Farm plots row's Boost Yields button (ScFacilityTab.AddFarm), when the action is on. ScFacilityCosts.Apply then
        /// prices it ("Boost yields (35)") and dims it when the viewer is short.
        /// </summary>
        public static void AddAction(FacilityEntry e, EntityPlayer viewer)
        {
            if (e == null || !On) return;
            string why = WhyNot(viewer);
            e.Actions.Add(new FacilityAction
            {
                Label = L(ActionId),
                Id = ActionId,
                Ready = why == null,
                WhyNot = () => WhyNot(viewer),
                Press = Press,
            });
        }

        /// <summary>The About text's first line while today's boost waits for tonight: "Boosted today: tomorrow's harvest x2", in
        /// the facts' green ("" otherwise).</summary>
        public static string AboutTop()
        {
            if (!On || !BoostedToday || ScRegistry.Community.FarmBoostPaid) return "";
            return "[" + Hex(ScFacilityTab.Good) + "]" + Fmt(KeyBoosted, ScConfig.BoostYieldsMult) + "[-]";
        }

        /// <summary>The About text's rule line with this game's numbers ("" while the action is off).</summary>
        public static string AboutRule()
        {
            if (!On) return "";
            int need = Math.Max(0, ScConfig.BoostYieldsFertilizer), price = ScFacilityCosts.PriceOf(ActionId);
            string cost = need > 0 && price > 0 ? Fmt("scUiFacBoostCostBoth", ItemsText(need), price)
                        : need > 0 ? ItemsText(need) : price > 0 ? Fmt("scUiFacBoostCostInf", price) : L("scUiFacBoostCostFree");
            return Fmt("scUiFacBoostAbout", ScConfig.BoostYieldsMult, cost);
        }

        // ------------------------------------------------------------------ the press (this machine) ----

        /// <summary>
        /// The press: the fertilizer out of this machine's own bag and toolbelt, then farm.boost; refused, it comes back (the
        /// stove repair's take-then-refund). done gets the line to show (formatted here, in this player's language).
        /// </summary>
        private static void Press(EntityPlayerLocal lp, Action<ScActionReply> done)
        {
            if (done == null) return;
            if (lp == null) { done(new ScActionReply().Fail("scInternal")); return; }
            string refusal = ScActionsWindow.RequestRefusal();
            if (refusal != null) { done(new ScActionReply().Fail(refusal)); return; }
            int need = Math.Max(0, ScConfig.BoostYieldsFertilizer);
            var taken = new List<ItemStack>();
            string[] strs = null;
            if (need > 0)
            {
                ItemValue iv = FertilizerValue();
                int type = iv != null ? iv.type : -1;
                if (type < 0 || ScItemTx.CountLocal(lp, x => x != null && x.type == type) < need) { done(new ScActionReply().Fail(NeedsText(need))); return; }
                int got = ScItemTx.TakeFromLocal(lp, x => x != null && x.type == type, need, taken);
                if (got < need)
                {
                    // modded or split oddly (vanilla's RemoveItems takes plain stacks only): everything back, and the need line
                    ScItemTx.GiveToLocal(lp, taken);
                    done(new ScActionReply().Fail(NeedsText(need)));
                    return;
                }
                strs = ScItemTx.EncodeAll(taken);
                if (strs == null)
                {
                    ScItemTx.GiveToLocal(lp, taken);
                    done(new ScActionReply().Fail("scInternal"));
                    return;
                }
            }
            ScActions.Request(Op, new[] { ScCommunity.Today }, strs, r =>
            {
                // fix F1: refused, the bags come back first (the rest at the feet), as the stove's repair does, then the text
                int dropped = !r.Ok && taken.Count > 0 ? ScItemTx.GiveToLocal(lp, taken) : 0;
                string text = ReplyText(r, need);
                if (dropped > 0) text += " " + Fmt("scFacKitDropped", dropped);
                var shown = r.Ok ? new ScActionReply().Done(text, r.Sound) : new ScActionReply().Fail(text, r.Sound);
                shown.Hint = r.Hint;
                done(shown);
            });
        }

        /// <summary>The server answers with keys only; the two that take a number are formatted here (this machine's settings,
        /// which are the server's: blocks.xml reaches every client).</summary>
        private static string ReplyText(ScActionReply r, int need)
        {
            if (r == null) return "";
            if (r.Message == KeyNeeds) return NeedsText(need);
            if (r.Ok && r.Message == KeyDone) return Fmt(KeyDone, ScConfig.BoostYieldsMult);
            return r.Text;
        }

        // ------------------------------------------------------------------ the server ----

        /// <summary>
        /// farm.boost: ints [0] the day the presser saw (today on their machine); strs the fertilizer they sent (ScItemTx).
        /// Community access (as facility.do). Refused before anything changes; done, the boost is saved and the price charged.
        /// </summary>
        [ScAction(Op, ScActionAccess.Community)]
        public static void Handle_Boost(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            Community c = ScRegistry.Community;
            int today = ScCommunity.Today;
            int seen = args.Int(0, -1);
            if (!On) { reply.Fail(KeyOff); return; }
            if (seen >= 0 && seen != today) { reply.Fail("scActionChanged"); return; }      // midnight came between the press and here
            // fix F1: the rollover into today has not run yet (the second after midnight): a boost now would overwrite yesterday's
            // unpaid one before it pays. Refused; the presser's bags come back (Press)
            if (RolloverPending(c.LastDay, today)) { reply.Fail("scActionChanged"); return; }
            int need = Math.Max(0, ScConfig.BoostYieldsFertilizer);
            int paid = 0;
            string item = ScConfig.FertilizerItem ?? "";
            foreach (ItemStack s in ScItemTx.DecodeAll(args.Strs))
                if (s != null && !s.IsEmpty() && s.itemValue.ItemClass != null
                    && string.Equals(s.itemValue.ItemClass.GetItemName(), item, StringComparison.OrdinalIgnoreCase)) paid += s.count;
            Member g;
            ScSkills.BestSpecialist(Specialty.Gardening, out g);
            Why w = Decide(ScConfig.BoostYieldsMult, c.FarmBoostDay >= 0 && c.FarmBoostDay == today, g != null, YieldNow(), need, paid);
            if (w != Why.Ok)
            {
                reply.Fail(w == Why.Today ? KeyToday : w == Why.NoGardener ? KeyNoGardener : w == Why.NothingToHarvest ? KeyNothing
                           : w == Why.NoFertilizer ? KeyNeeds : KeyOff);
                return;
            }
            // FB1's charge path: the price as the tab shows it, Afford before, Charged after (the history names the Farm)
            var a = new FacilityAction { Label = L(ActionId), Id = ActionId };
            a.PriceId = ScFacilityCosts.PriceIdOf(ActionId);
            a.Price = ScFacilityCosts.PriceOf(ActionId);
            if (!ScFacilityCosts.Afford(sender, a, reply)) return;
            c.FarmBoostDay = today;
            c.FarmBoostPaid = false;
            int charged = ScFacilityCosts.Charged(sender, a, ScFacilityCosts.FacKeyOfId(ScFacilityTab.Farm), "");
            ScRegistry.SaveAtomic();
            ScLog.Out("farm: " + sender.PlayerDisplayName + " boosted the yields on day " + today + " (" + paid + " " + item + ", " + charged
                      + " Influence; gardener " + g.Name + ") - the rollover into day " + (today + 1) + " pays x" + ScConfig.BoostYieldsMult);
            reply.Done(KeyDone, "");
        }

        // ------------------------------------------------------------------ the console ----

        /// <summary>
        /// sc farmboost [on|off]: on boosts today for free (no fertilizer, no Influence), off forgets the boost.
        /// </summary>
        public static void ConsoleSet(bool on)
        {
            Community c = ScRegistry.Community;
            c.FarmBoostDay = on ? ScCommunity.Today : -1;
            c.FarmBoostPaid = false;
            ScRegistry.SaveAtomic();
            ScLog.Out("farm: console " + (on ? "boosted today (day " + ScCommunity.Today + ", free)" : "cleared the boost"));
        }

        /// <summary>
        /// Pure: the boost's state for sc farmboost - never; paid out; missed (fix F1: unpaid, and the community's rollovers are
        /// already past the one that would have paid it - a paused community skipped it, ScTicker.Resume); else pending.
        /// </summary>
        public static string StateWord(int boostDay, bool paid, int lastDay)
        {
            if (boostDay < 0) return "never";
            if (paid) return "paid out";
            return lastDay > boostDay ? "missed" : "pending";
        }

        /// <summary>
        /// sc farmboost: the setting, the boost's state, tonight's yields and why the console's player cannot press it.
        /// </summary>
        public static List<string> ConsoleLines(EntityPlayer viewer)
        {
            var o = new List<string>();
            Community c = ScRegistry.Community;
            int day = ScCommunity.Today + 1, mult = MultFor(day);
            Member g, medic;
            int medPer;
            ScSkills.BestSpecialist(Specialty.Gardening, out g);
            int food = ScEconomy.Harvest(), meds = ScEconomy.HerbalMeds(out medic, out medPer);
            o.Add("farm boost: " + ScConfig.FarmBoostLine());
            o.Add("  boosted day " + c.FarmBoostDay + " (" + StateWord(c.FarmBoostDay, c.FarmBoostPaid, c.LastDay) + "), today " + ScCommunity.Today
                  + "; tonight's rollover (into day " + day + ") x" + mult + ": food " + food + " -> " + Boosted(food, mult) + ", medical " + meds + " -> "
                  + Boosted(meds, mult) + (medic == null ? " (no medic at home)" : ""));
            string why = viewer != null ? WhyNot(viewer) : null;
            o.Add("  gardener at home: " + (g != null ? g.Name + " level " + g.SpecLevel : "none") + "; price " + ScFacilityCosts.PriceOf(ActionId)
                  + " Influence; " + (viewer == null ? "no player to judge" : why == null ? "the button is ready for you (the price is checked on press)" : "refused: " + why));
            return o;
        }

        // ------------------------------------------------------------------ helpers ----

        private static string L(string key) { return Localization.Get(key); }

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
