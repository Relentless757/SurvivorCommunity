using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FB1 part A (2026-12-08, FACILITY_BONUSES_PLAN.md 2.1, decisions Q102 "Everything" and Q103 B): every action on the
    /// Facilities tab costs Influence - the presser pays, from their own entry or the shared pool (InfluenceShared), exactly as
    /// Take and the radio do. Repair (ScUpkeep) is the one exception: Materials only.
    ///   Prices   one setting, FacilityActionInfluence: a default and Action:price pairs by the price ids below (Ids). An action
    ///            the table does not name costs the default (a later action is priced from day one). 0 = free; Influence switched
    ///            off = everything free, as before.
    ///   The tab  ScFacilityTab.Build's post-pass (Apply): each action carries its price (FacilityAction.Price), its label shows
    ///            it ("Prepare a feast (50)"), it is dim when the viewer's own balance is short, and its WhyNot says why. The
    ///            server builds the same entries for the presser in facility.do, so both sides agree.
    ///   Charging facility.do (ScActionsWindow.FacilityDo): after the action's Access and WhyNot pass, Afford (CanPay,
    ///            refused with ShortText), the action runs, and Charged takes the price only when it succeeded - there is never a
    ///            refund. A pick (Clean, Dry out, Call to work, Assign, Assign guard) is one facility.do per member picked, so it
    ///            costs the price once for each member. History: kind fac (ScInfluenceView.KFac, scIn4H_fac), a tell (scFacPaid).
    ///   Fix F1   (2026-12-08, the Opus review M2 + L4): a pick that STOPS someone (its PickState 0: her shift, her course,
    ///            her cleaning, her training) is free - no Afford, no Charged, allowed when the presser is short and on a
    ///            stopped room; only a start pays (the price is a pick's StartWhyNot, so the list still opens to stop
    ///            someone). User decision D1:
    ///            the Members tab's Call to work (member.work) pays the CallToWork price and a watch post's own Assign guard
    ///            (member.watch) the Guard price, the same way (AffordFor and ChargedFor, after their own refusals; ending a
    ///            shift or relieving a guard is free). Review N1: the history names the facility (scIn4H_facAt).
    /// Free: Repair, the well's radial Upgrade (decided), a stove's repair, and every stop.
    /// </summary>
    public static class ScFacilityCosts
    {
        public const string DefaultId = "Default";
        /// <summary>The reason's prefix in the Influence log and history (ScInfluenceView.Classify: KFac).</summary>
        public const string ReasonPrefix = "facility: ";
        /// <summary>Round FB1 fix F1 (user decision D1): the Facilities tab twins whose price member.work and member.watch
        /// pay.</summary>
        public const string WorkActionId = "scUiWorkCall", GuardActionId = "scUiFacAssignGuard";

        /// <summary>Round FB1 fix F1 (review N1): each tab row's name key by its id (the history names the facility).</summary>
        private static readonly Dictionary<string, string> RowNameKeys = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { ScFacilityTab.Defense, "scUiFacDefense" }, { ScFacilityTab.Beds, "scUiFacBeds" }, { ScFacilityTab.Water, "scUiFacWater" },
            { ScFacilityTab.Farm, "scUiFacFarm" }, { ScFacilityTab.Workshop, "scUiFacWorkshop" }, { ScFacilityTab.Kitchen, "scUiFacKitchen" },
            { ScFacilityTab.Infirmary, "scUiFacInfirmary" }, { ScFacilityTab.Latrine, "scUiFacLatrine" }, { ScFacilityTab.Lounge, "scUiFacLounge" },
            { ScFacilityTab.Recreation, "scUiFacRecreation" }, { ScFacilityTab.Gym, "scUiFacGym" }, { ScFacilityTab.Range, "scUiFacRange" },
            { ScFacilityTab.Radio, "scUiFacRadio" }, { ScFacilityTab.Watch, "scUiFacWatch" }, { ScFacilityTab.Tower, "scUiFacTower" },
        };

        /// <summary>
        /// Round FB1 fix F1 (review N1): the name key of the facility a tab row shows - its own (FacilityEntry.NameKey: a well's
        /// block), else its id's (RowNameKeys); "" none (the history then names the action only).
        /// </summary>
        public static string FacKeyOf(FacilityEntry e)
        {
            if (e == null) return "";
            if (!string.IsNullOrEmpty(e.NameKey)) return e.NameKey;
            string k;
            return RowNameKeys.TryGetValue(e.Key ?? "", out k) ? k : "";
        }

        /// <summary>The facility's name key the history keeps for an id (FacKeyOf's map; "" none). Pure.</summary>
        public static string FacKeyOfId(string id)
        {
            string k;
            return RowNameKeys.TryGetValue(id ?? "", out k) ? k : "";
        }

        /// <summary>The price ids, in the README's order.</summary>
        public static readonly string[] Ids =
        {
            "Upgrade", "DigPit", "Lights", "CallToWork", "Ration", "Clean", "DryOut", "Assign", "Guard", "Drinks", "GameNight", "Pool",
            "CardNight", "Sparring", "TargetPractice", "TreatEveryone", "Feast",
        };

        /// <summary>Each tab action's id (FacilityAction.Id up to its '@') and the price id it pays; Repair's ids are free
        /// (null).</summary>
        private static readonly Dictionary<string, string> ByAction = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "scUiFacUpgrade", "Upgrade" },            // the five rooms and each well or dew collector
            { "scUiFacLatDigDo", "DigPit" },
            { "scUiFacLightsOut", "Lights" },
            { "scUiFacLightsOn", "Lights" },
            { "scUiWorkCall", "CallToWork" },
            { "scUiActRationDo", "Ration" },
            { "scUiFacLatCleanDo", "Clean" },
            { "scUiFacInfDryDo", "DryOut" },
            { "scUiFacTrainDo", "Assign" },             // the Gym's and the Range's Assign
            { "scUiFacAssignGuard", "Guard" },          // the Watch row's Assign guard
            { "scUiActDrinksDo", "Drinks" },
            { "scUiRecGameDo", "GameNight" },
            { "scUiRecPoolDo", "Pool" },
            { "scUiRecCardsDo", "CardNight" },
            { "scUiFacSparDo", "Sparring" },
            { "scUiFacPracticeDo", "TargetPractice" },
            { "scUiFacInfTreatDo", "TreatEveryone" },
            { "scUiActFeastDo", "Feast" },
            { ScUpkeep.RepairId, null },                // round FB1 part B: Materials only
            { ScUpkeep.RepairWaterId, null },
            { ScFarmBoost.ActionId, ScFarmBoost.PriceId },  // round FB3: the Farm's Boost Yields - its own setting, not the table
        };

        // ------------------------------------------------------------------ the table (pure) ----

        /// <summary>The price id as the table spells it, or null when id is none of Ids (case ignored).</summary>
        public static string Known(string id)
        {
            foreach (string k in Ids) if (string.Equals(k, (id ?? "").Trim(), StringComparison.OrdinalIgnoreCase)) return k;
            return null;
        }

        /// <summary>
        /// FacilityActionInfluence read into def and table: entries split by ','; "N" or "Default:N" is the default, "Id:N" an
        /// action's price (Ids, case ignored), N a whole number 0..1000. An entry it cannot read is left out with a warning (into
        /// warnings) and the rest still count; a later entry for the same id wins. Pure.
        /// </summary>
        public static void ParseTable(string raw, ref int def, Dictionary<string, int> table, List<string> warnings)
        {
            foreach (string part in (raw ?? "").Split(','))
            {
                string t = part.Trim();
                if (t.Length == 0) continue;
                int colon = t.IndexOf(':');
                string id = colon < 0 ? DefaultId : t.Substring(0, colon).Trim();
                string num = colon < 0 ? t : t.Substring(colon + 1).Trim();
                int n;
                if (!int.TryParse(num, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) || n < 0 || n > 1000)
                {
                    if (warnings != null) warnings.Add("'" + t + "' is not a price 0..1000 - left out");
                    continue;
                }
                if (string.Equals(id, DefaultId, StringComparison.OrdinalIgnoreCase)) { def = n; continue; }
                string k = Known(id);
                if (k == null)
                {
                    if (warnings != null) warnings.Add("'" + id + "' is not an action (" + string.Join(", ", Ids) + ") - left out");
                    continue;
                }
                table[k] = n;
            }
        }

        /// <summary>The price of a price id in a table (the default when it is not named; 0 for null: free). Pure.</summary>
        public static int PriceIn(string priceId, int def, IDictionary<string, int> table)
        {
            if (priceId == null) return 0;
            int n;
            return table != null && table.TryGetValue(priceId, out n) ? Math.Max(0, n) : Math.Max(0, def);
        }

        /// <summary>The table for the config log line: "default 40, Upgrade 50, ..." (in Ids' order).</summary>
        public static string TableText(int def, IDictionary<string, int> table)
        {
            var sb = new StringBuilder("default " + def.ToString(CultureInfo.InvariantCulture));
            foreach (string k in Ids)
            {
                int n;
                if (table != null && table.TryGetValue(k, out n)) sb.Append(", ").Append(k).Append(' ').Append(n.ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        /// <summary>An action id's own part: up to its '@' (the level of an Upgrade, a guard's post).</summary>
        public static string BaseId(string actionId)
        {
            string a = actionId ?? "";
            int at = a.IndexOf('@');
            return at >= 0 ? a.Substring(0, at) : a;
        }

        /// <summary>The price id an action pays (DefaultId for an action the table does not know; null: free - Repair).
        /// Pure.</summary>
        public static string PriceIdOf(string actionId)
        {
            string b = BaseId(actionId), p;
            return ByAction.TryGetValue(b, out p) ? p : DefaultId;
        }

        /// <summary>The action's name key (its label's localization key: the id up to its '@').</summary>
        public static string NameKeyOf(string actionId) { return BaseId(actionId); }

        /// <summary>What an action costs now (0: free - Influence off, Repair, or priced 0).</summary>
        public static int PriceOf(string actionId)
        {
            if (!ScInfluence.On) return 0;
            string p = PriceIdOf(actionId);
            if (p == null) return 0;
            if (p == ScFarmBoost.PriceId) return Math.Max(0, ScConfig.BoostYieldsInfluence);     // round FB3: BoostYieldsInfluence
            return p == DefaultId ? Math.Max(0, ScConfig.FacilityActionDefault) : PriceIn(p, ScConfig.FacilityActionDefault, ScConfig.FacilityActionPrices);
        }

        /// <summary>"Prepare a feast (50)": a label with its price (scUiFacPriced; the label as it is at 0).</summary>
        public static string Priced(string label, int price)
        {
            if (price <= 0) return label ?? "";
            try { return string.Format(Localization.Get("scUiFacPriced"), label ?? "", price); }
            catch (FormatException) { return (label ?? "") + " (" + price.ToString(CultureInfo.InvariantCulture) + ")"; }
        }

        // ------------------------------------------------------------------ the tab (any machine) ----

        /// <summary>
        /// The viewer's balance for the tab's dim buttons: on the server their entry or the pool (a read: ScInfluenceView.Peek),
        /// on a client this machine's own (ScInfluenceView.MyBalance). -1: not known (no dimming; the server still checks).
        /// </summary>
        public static int ViewerBalance(EntityPlayer viewer)
        {
            if (!ScInfluence.On) return -1;
            if (ScCommunity.IsHost && ScRegistry.Loaded) return viewer != null ? ScInfluenceView.Peek(viewer) : -1;
            return ScInfluenceView.MyBalance(null);
        }

        /// <summary>
        /// ScFacilityTab.Build's post-pass: every action but Repair carries its price, shows it on its label, is dim when the
        /// viewer's balance is short and says why (its own WhyNot first). Influence off: nothing changes. Never throws.
        /// </summary>
        public static void Apply(List<FacilityEntry> list, EntityPlayer viewer)
        {
            if (list == null || !ScInfluence.On) return;
            try
            {
                int balance = ViewerBalance(viewer);
                foreach (FacilityEntry e in list)
                {
                    foreach (FacilityAction a in e.Actions)
                    {
                        string key = a.MatchKey;
                        a.PriceId = PriceIdOf(key);
                        a.Price = PriceOf(key);
                        if (a.Price <= 0) continue;
                        string name = a.Label;
                        a.Label = Priced(a.Label, a.Price);
                        int price = a.Price;
                        bool shortNow = balance >= 0 && balance < price;
                        Func<string> own = a.WhyNot;
                        if (a.Pick != null && a.PickState != null)
                        {
                            // fix F1 (review M2 + L4): only a start pays - the price is the start's refusal, and the list still
                            // opens to stop someone (free); with nobody to stop, it is refused as any other action
                            Func<string> start = a.StartWhyNot;
                            a.StartWhyNot = () => (start != null ? start() : null) ?? CostWhyNot(viewer, price, name);
                            if (!shortNow || ScFacilityTab.AnyToStop(a)) continue;
                        }
                        if (shortNow) a.Ready = false;
                        a.WhyNot = () => (own != null ? own() : null) ?? CostWhyNot(viewer, price, name);
                    }
                }
            }
            catch (Exception ex) { ScLog.Once("fb1-costs-apply", ex); }
        }

        /// <summary>
        /// Why the viewer cannot pay price now (null: they can, or nobody knows here): "Prepare a feast costs 50 Influence, you
        /// have 25." The server asks CanPay (a due starting grant settled first, as a spend would); a client its own balance.
        /// </summary>
        public static string CostWhyNot(EntityPlayer viewer, int price, string name)
        {
            if (price <= 0 || !ScInfluence.On) return null;
            int have, shortfall;
            if (ScCommunity.IsHost && ScRegistry.Loaded)
            {
                if (viewer == null || ScInfluenceSpend.CanPay(viewer, price, out have, out shortfall)) return null;
            }
            else
            {
                int bal = ScInfluenceView.MyBalance(null);
                if (bal < 0 || bal >= price) return null;
                shortfall = price - bal;
            }
            return ScInfluenceSpend.ShortText(KeyShort, price, shortfall, name ?? "");
        }

        public const string KeyShort = "scFacCostShort", KeyPaid = "scFacPaid";

        // ------------------------------------------------------------------ facility.do (the server) ----

        /// <summary>
        /// The Members tab's Call to work dims when the viewer is short of its price (ViewerBalance: a read; unknown: not
        /// short). Round FB1 fix F1 (user decision D1).
        /// </summary>
        public static bool ShortNow(EntityPlayer viewer, int price)
        {
            if (price <= 0) return false;
            int balance = ViewerBalance(viewer);
            return balance >= 0 && balance < price;
        }

        /// <summary>
        /// facility.do, after the action's Access and WhyNot passed (round FB1 fix F1: and for a pick, once it is known to start
        /// something - a stop is free): can the sender pay its price? True when they can (or it is free); else the reply refuses
        /// with the shortfall and the action must not run. Logged.
        /// </summary>
        internal static bool Afford(EntityPlayer sender, FacilityAction a, ScActionReply reply)
        {
            return a == null || AffordPrice(sender, a.Price, a.MatchKey, reply);
        }

        /// <summary>
        /// Round FB1 fix F1 (user decision D1): member.work's Call to work and member.watch's Assign guard, after their own
        /// refusals - Afford with the price of their Facilities tab twin (actionId: WorkActionId, GuardActionId).
        /// </summary>
        internal static bool AffordFor(EntityPlayer sender, string actionId, ScActionReply reply)
        {
            return AffordPrice(sender, PriceOf(actionId), actionId, reply);
        }

        private static bool AffordPrice(EntityPlayer sender, int price, string actionId, ScActionReply reply)
        {
            int have, shortfall;
            if (price <= 0 || ScInfluenceSpend.CanPay(sender, price, out have, out shortfall)) return true;
            ScLog.Out("influence: " + ScInfluence.Who(ScPlayers.IdOf(sender)) + " cannot pay " + price + " for the facility action " + actionId + " - holds " + have
                      + ", " + shortfall + " short: refused");
            if (reply != null) reply.Fail(ScInfluenceSpend.ShortText(KeyShort, price, shortfall, Localization.Get(NameKeyOf(actionId))));
            return false;
        }

        /// <summary>
        /// facility.do, after the action succeeded (round FB1 fix F1: a start - a stop is never charged): the sender pays its
        /// price (Afford said they could, in the same op) and is told. facKey: the row's name key (FacKeyOf; the history names
        /// the facility), member: the one picked ("" none), for the log. Returns what was charged. Should the charge fail after
        /// all (it cannot: nothing in between spends), the action stays done and a warning is logged.
        /// </summary>
        internal static int Charged(EntityPlayer sender, FacilityAction a, string facKey, string member)
        {
            return a == null ? 0 : ChargePrice(sender, a.Price, a.MatchKey, a.PriceId, facKey, member);
        }

        /// <summary>Round FB1 fix F1 (user decision D1): member.work and member.watch, after a start succeeded - Charged with the
        /// price of their Facilities tab twin.</summary>
        internal static int ChargedFor(EntityPlayer sender, string actionId, string facKey, string member)
        {
            return ChargePrice(sender, PriceOf(actionId), actionId, PriceIdOf(actionId), facKey, member);
        }

        /// <summary>
        /// The history's reason (ScInfluenceView.Classify: KFac): "facility: name key[@facility's name key][ (member)]" - fix F1
        /// (review N1) added the facility. Pure.
        /// </summary>
        public static string Reason(string actionId, string facKey, string member)
        {
            return ReasonPrefix + NameKeyOf(actionId) + (string.IsNullOrEmpty(facKey) ? "" : "@" + facKey)
                   + (string.IsNullOrEmpty(member) ? "" : " (" + member + ")");
        }

        private static int ChargePrice(EntityPlayer sender, int price, string actionId, string priceId, string facKey, string member)
        {
            try
            {
                int charged, shortfall;
                if (price <= 0) return 0;
                string nameKey = NameKeyOf(actionId);
                if (!ScInfluenceSpend.Charge(sender, price, Reason(actionId, facKey, member), out charged, out shortfall))
                {
                    ScLog.Warn("influence: the facility action " + actionId + " was done but " + ScInfluence.Who(ScPlayers.IdOf(sender)) + " could not be charged "
                               + price + " (" + shortfall + " short) - free this time");
                    return 0;
                }
                if (charged > 0)
                {
                    ScLog.Out("facility: " + actionId + " (" + priceId + (string.IsNullOrEmpty(facKey) ? "" : ", " + facKey) + ") cost "
                              + ScInfluence.Who(ScPlayers.IdOf(sender)) + " " + charged + " Influence" + (string.IsNullOrEmpty(member) ? "" : " for " + member));
                    ScCommunity.TellKey(sender, KeyPaid, "", charged, ScCommunity.LocArg(nameKey));
                }
                return charged;
            }
            catch (Exception e)
            {
                ScLog.Once("fb1-facility-charge", e);
                return 0;
            }
        }

        /// <summary>sc facility prices: every price id and what it costs now, then the actions on the tab now with
        /// theirs.</summary>
        public static List<string> ConsoleLines()
        {
            var o = new List<string>();
            o.Add("facility action prices (Influence " + (ScInfluence.On ? "on" : "off: everything is free") + "): "
                  + TableText(ScConfig.FacilityActionDefault, ScConfig.FacilityActionPrices) + "; Repair: Materials only");
            foreach (FacilityEntry e in ScFacilityTab.Build())
                foreach (FacilityAction a in e.Actions)
                    o.Add("  " + e.Key + " / " + a.MatchKey + " -> " + (a.PriceId ?? "free") + " " + a.Price);
            // round FB1 fix F1 (user decision D1): the twins outside the tab; every stop is free
            o.Add("  members tab / Call to work (member.work) -> " + PriceIdOf(WorkActionId) + " " + PriceOf(WorkActionId) + "; End work free");
            o.Add("  watch post radial / Assign guard (member.watch) -> " + PriceIdOf(GuardActionId) + " " + PriceOf(GuardActionId) + "; Relieve free");
            o.Add("  well radial / Upgrade (facility.upgrade) -> free; any pick that stops someone -> free");
            o.Add("  a talk's craft order (it starts a work shift) -> free");     // round FB1 fix F2 (user decision D6)
            // round FB3: Boost Yields is priced by its own setting (the table never names it) and pays through farm.boost
            o.Add("  farm row / Boost Yields (farm.boost) -> " + ScFarmBoost.PriceId + " " + PriceOf(ScFarmBoost.ActionId)
                  + " (BoostYieldsInfluence " + ScConfig.BoostYieldsInfluence + (ScFarmBoost.On ? "" : "; the action is off: BoostYieldsMult "
                  + ScConfig.BoostYieldsMult) + ")");
            return o;
        }
    }
}
