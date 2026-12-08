using System;

namespace SurvivorCommunity
{
    // round IN3, 2026-11-29: Influence spending - the moments a player pays Influence, on top of round IN1's balances (ScInfluence) and
    // round IN2's earns (ScInfluenceEarn). The user's IN3 decisions (the Influence plan's section 7) are the spec:
    // - The stockpile's Take (stock.withdraw, ScActionsStock.WithdrawFrom): InfluenceTake (10) a unit of Food, Water, Materials or Fuel,
    //   InfluenceTakeValuable (15) of Meds or Ammo, InfluenceTakeLuxury (20) of Luxury - at a packing station or an outpost's claim box
    //   alike (both are the stockpile). The withdrawal's own refusals come first (an empty stock, a full box: nothing is charged), then
    //   the payment. The refund ticket records the payer and the charge; stock.refund gives back both the unit and the Influence, into the
    //   community it was charged in (ScInfluence.Refund).
    // - With Take charged (ScInfluence.TakeCharged, true from this round) deposits earn (IN2's InfluenceDeposit 3, 2 since round
    //   DF1; 4 for Meds, Ammo and Luxury). A take-then-deposit loop must always lose: DepositCeiling keeps a deposited unit's earn
    //   below its Take cost even at the highest Leadership bonus (level 100), whatever the config says (a key set higher is cut,
    //   logged once).
    // - Linked storage, craft from storage and the outpost stash never cost Influence (decision 7): they are the player's own crates or
    //   items already in a box, never stock.withdraw.
    // - The radio (decision 9, on by default: InfluenceRadio): the air drop 100, scouting 25, an ally's fighter 50, an ally's supply drop 50
    //   (ScActionsRadio's ops). The act's own checks first (a cooldown refuses with its own words, never with a cost); then the payment
    //   (refused with the shortfall shown, the act not made); the act; charged only when it was made.
    // - A member's own gear is ScInfluenceGear's (decision 14).
    // - Floor 0, the owner pays (decisions 8 and 19): a spend the balance cannot cover is refused and says the shortfall; nothing checks
    //   the owner. Personal records never spend (their stock ops answer scNoCommunity; ScActions.PersonalOps).
    // - Server authority: every charge is made on the server inside the op that does the thing, from the op's sender (ScInfluence's
    //   EntityPlayer overloads); a client's balance is never trusted (none is sent: IN4). Ops run one after another on the main thread,
    //   so a check and its charge in one op see no other change in between.
    // - Results show as tells (ScCommunity.TellKey, each player in their own language) and refusals as the reply's words (formatted on
    //   the server, as SC's other refusals). Protocol 12: nothing new travels.
    // Server, main thread.

    /// <summary>Round IN3: Influence spending - the stockpile's Take, the radio's acts and the shared paying helpers (see the file's top).</summary>
    public static class ScInfluenceSpend
    {
        // ---- the tells and refusals (Config/Localization.csv): {0} is always the amount ----
        public const string TellTake = "scIn3Take", TellTakeRefund = "scIn3TakeRefund", KeyTakeShort = "scIn3TakeShort", KeyRadioShort = "scIn3RadioShort";

        // ---- the radio's acts that cost Influence ----
        public const string RadioDrop = "drop", RadioScout = "scout", RadioFighter = "fighter", RadioAllyDrop = "allydrop";

        // ------------------------------------------------------------------ the prices ----

        /// <summary>One unit of r taken from the stockpile: InfluenceTakeValuable for Meds and Ammo, InfluenceTakeLuxury for Luxury, else InfluenceTake.</summary>
        internal static int TakeCost(Resource r)
        {
            int c = r == Resource.Meds || r == Resource.Ammo ? ScConfig.InfluenceTakeValuable : r == Resource.Luxury ? ScConfig.InfluenceTakeLuxury : ScConfig.InfluenceTake;
            return Math.Max(0, c);
        }

        /// <summary>
        /// Round BS1: one Take of r - one Small bundle, so TakeCost(r) x the Small bundle's units (ScStockpile.TakeUnits; at a
        /// Small of 1 exactly TakeCost(r); round DF1: 3 x at the default sizes, 2 x for Luxury). Capped at int.MaxValue.
        /// </summary>
        internal static int TakeBundleCost(Resource r)
        {
            return (int)Math.Min(int.MaxValue, (long)TakeCost(r) * ScStockpile.TakeUnits(r));
        }

        /// <summary>
        /// The most one deposited unit of r may earn so that taking it and depositing it again always loses: the largest whole number d
        /// with ScInfluenceEarn.Scaled(d, 100) below TakeCost(r) - the deposit at the highest Leadership bonus still earns less than the
        /// Take cost. Then any deposit of n units (of any mix) earns less than taking them cost: each unit's earn x the bonus is below its
        /// cost - 1/2, so the sum, rounded once, is below the sum of the costs. 0 while Take of r is free (a free Take must earn nothing
        /// back). At most configured (the key it would pay).
        /// </summary>
        internal static int DepositCeiling(Resource r, int configured)
        {
            int t = TakeCost(r);
            if (t <= 0 || configured <= 0) return 0;
            int cap = Math.Min(configured, t - 1);             // Scaled(d) >= d, so d >= t never fits
            if (cap <= 0) return 0;
            double m = Math.Max(1.0, ScInfluenceEarn.Scaled(1000000, 100) / 1000000.0);
            int d = (int)Math.Floor((t - 0.5) / m);
            if (d > cap) d = cap;
            if (d < 0) d = 0;
            while (d < cap && ScInfluenceEarn.Scaled(d + 1, 100) < t) d++;
            while (d > 0 && ScInfluenceEarn.Scaled(d, 100) >= t) d--;
            if (d < configured)
                ScLog.Once("in3-deposit-ceiling-" + r + "-" + configured + "-" + t, "influence: a deposited " + ScNames.Key(r) + " unit would earn " + configured
                           + " while taking it costs " + t + " - a take-then-deposit loop would gain at the highest Leadership bonus, so a unit earns at most " + d);
            return d;
        }

        /// <summary>What a radio act costs (RadioDrop, RadioScout, RadioFighter, RadioAllyDrop): its key, or 0 with InfluenceRadio off or an unknown act.</summary>
        internal static int RadioCost(string kind)
        {
            if (!ScConfig.InfluenceRadio) return 0;
            switch (kind)
            {
                case RadioDrop: return Math.Max(0, ScConfig.InfluenceRadioDrop);
                case RadioScout: return Math.Max(0, ScConfig.InfluenceRadioScout);
                case RadioFighter: return Math.Max(0, ScConfig.InfluenceRadioFighter);
                case RadioAllyDrop: return Math.Max(0, ScConfig.InfluenceRadioAllyDrop);
                default: return 0;
            }
        }

        /// <summary>A radio act's words for a refusal ("an air drop") - a localization key.</summary>
        internal static string RadioWhatKey(string kind)
        {
            switch (kind)
            {
                case RadioDrop: return "scIn3WhatDrop";
                case RadioScout: return "scIn3WhatScout";
                case RadioFighter: return "scIn3WhatFighter";
                default: return "scIn3WhatAllyDrop";
            }
        }

        /// <summary>A radio act's tell when it was paid ({0} the amount, {1} the ally's name where there is one).</summary>
        internal static string RadioTellKey(string kind)
        {
            switch (kind)
            {
                case RadioDrop: return "scIn3RadioDrop";
                case RadioScout: return "scIn3RadioScout";
                case RadioFighter: return "scIn3RadioFighter";
                default: return "scIn3RadioAllyDrop";
            }
        }

        /// <summary>The prices in one phrase (sc influence's header).</summary>
        internal static string CostsText()
        {
            return "take " + ScConfig.InfluenceTake + "/" + ScConfig.InfluenceTakeValuable + "/" + ScConfig.InfluenceTakeLuxury + " a unit (meds and ammo, luxury), radio "
                   + (ScConfig.InfluenceRadio ? "drop " + ScConfig.InfluenceRadioDrop + ", scout " + ScConfig.InfluenceRadioScout + ", ally fighter " + ScConfig.InfluenceRadioFighter
                                                + ", ally drop " + ScConfig.InfluenceRadioAllyDrop : "free (InfluenceRadio false)")
                   + ", member gear " + ScConfig.InfluenceGearFactor + " x the score she drops below what she joined with";
        }

        // ------------------------------------------------------------------ paying (the op's sender) ----

        /// <summary>
        /// Can the player pay cost now? True when cost is 0 or less or Influence is off (nothing will be charged); else true when what they
        /// spend from (ScInfluence.Get: their entry, or the shared pool) covers it - false with what they hold and the shortfall. Off the
        /// server, or for a player whose id did not resolve, they hold 0 (refused). Reads only (a due starting grant is settled first).
        /// </summary>
        internal static bool CanPay(EntityPlayer p, int cost, out int have, out int shortfall)
        {
            have = 0;
            shortfall = 0;
            if (cost <= 0 || !ScInfluence.On) return true;
            have = ScInfluence.Get(p);
            if (have >= cost) return true;
            shortfall = cost - have;
            return false;
        }

        /// <summary>
        /// Charges the player cost for reason (ScInfluence.TrySpend: refused with the shortfall, never clamped). True when paid or nothing
        /// is due (cost 0, Influence off: charged 0). charged: what was really taken.
        /// </summary>
        internal static bool Charge(EntityPlayer p, int cost, string reason, out int charged, out int shortfall)
        {
            charged = 0;
            shortfall = 0;
            if (cost <= 0 || !ScInfluence.On) return true;
            if (!ScInfluence.TrySpend(p, cost, reason, out shortfall)) return false;
            charged = cost;
            return true;
        }

        /// <summary>
        /// A refusal's words in this machine's language: key formatted with the cost {0}, what is held {1}, the shortfall {2}, then more
        /// ({3}...). The row as it is when its tokens do not fit.
        /// </summary>
        internal static string ShortText(string key, int cost, int shortfall, params object[] more)
        {
            int n = more != null ? more.Length : 0;
            var a = new object[3 + n];
            a[0] = cost;
            a[1] = Math.Max(0, cost - shortfall);
            a[2] = shortfall;
            for (int i = 0; i < n; i++) a[3 + i] = more[i];
            string row = Localization.Get(key);
            try { return string.Format(row ?? key, a); }
            catch (FormatException) { return row ?? key; }
        }

        // ------------------------------------------------------------------ the radio ----

        /// <summary>
        /// A radio act whose own checks passed: can the sender pay for it? True when they can (or it is free); else the reply refuses with
        /// the shortfall (scIn3RadioShort) and the act must not be made. Logged.
        /// </summary>
        internal static bool RadioAfford(EntityPlayer sender, string kind, ScActionReply reply)
        {
            int cost = RadioCost(kind), have, shortfall;
            if (CanPay(sender, cost, out have, out shortfall)) return true;
            ScLog.Out("influence: " + ScInfluence.Who(ScPlayers.IdOf(sender)) + " cannot pay " + cost + " for the radio's " + kind + " - holds " + have + ", " + shortfall + " short: refused");
            if (reply != null) reply.Fail(ShortText(KeyRadioShort, cost, shortfall, Localization.Get(RadioWhatKey(kind))));
            return false;
        }

        /// <summary>
        /// A radio act was made: the sender pays for it (RadioAfford said they could, in the same op) and is told (about: the ally's name for
        /// an ally's call, else ""). Returns what was charged. Should the charge fail after all (it cannot: nothing changes in between), the
        /// act stays made and a warning is logged.
        /// </summary>
        internal static int RadioCharge(EntityPlayer sender, string kind, string about)
        {
            try
            {
                int cost = RadioCost(kind), charged, shortfall;
                if (!Charge(sender, cost, "the radio's " + kind + (string.IsNullOrEmpty(about) ? "" : " (" + about + ")"), out charged, out shortfall))
                {
                    ScLog.Warn("influence: the radio's " + kind + " was made but " + ScInfluence.Who(ScPlayers.IdOf(sender)) + " could not be charged " + cost + " (" + shortfall + " short) - free this time");
                    return 0;
                }
                if (charged > 0) ScCommunity.TellKey(sender, RadioTellKey(kind), "", charged, about ?? "");
                return charged;
            }
            catch (Exception e)
            {
                ScLog.Once("in3-radio-charge", e);
                return 0;
            }
        }

        /// <summary>
        /// Round IN3 (review m1, the user's decision): scouting is paid only when it marked something - Scout's own result says how many
        /// sites (found); none found still uses the day's scouting, but costs nothing. Returns what was charged.
        /// </summary>
        internal static int ScoutCharge(EntityPlayer sender, int found)
        {
            if (found <= 0)
            {
                ScLog.Out("influence: the radio's scouting found nothing for " + ScInfluence.Who(ScPlayers.IdOf(sender)) + " - nothing charged");
                return 0;
            }
            return RadioCharge(sender, RadioScout, "");
        }

        // ------------------------------------------------------------------ round IN3 (review M1): an ally's call, refunded if it falls through ----

        /// <summary>The tell when a call that cost Influence fell through before it arrived ({0} the amount back, {1} the ally).</summary>
        public const string TellCallRefund = "scIn3RadioRefund";

        /// <summary>
        /// Round IN3 (review M1): the ally answered (ScEncCalls.Call made the call, in the sender's community's scope) and the sender was
        /// charged: the pending call (the scope's row) records who paid, how much and the community it was charged in, so a call that falls
        /// through before it arrives gives it back (RefundCall). Saved (server only). Nothing when nothing was charged.
        /// </summary>
        internal static void NoteCallCharge(Enclave e, EntityPlayer payer, int charged)
        {
            if (e == null || charged <= 0) return;
            string pid = ScPlayers.IdOf(payer);
            CommunityState cs = ScInfluence.Locate(pid, false);
            e.CallPayer = pid;
            e.CallCharge = charged;
            e.CallChargeCid = cs != null ? cs.Id : ScRegistry.CurrentId;
            ScLog.Out("influence: the radio call to " + e.Name + " (" + e.CallKind + ") cost " + ScInfluence.Who(pid) + " " + charged + " in community " + e.CallChargeCid
                      + " - given back if it falls through before it arrives");
            ScRegistry.SaveAtomic();
        }

        /// <summary>Round IN3 (review M1): the call arrived (a fighter came, a crate fell): its charge stays spent - the record goes.</summary>
        internal static void KeepCallCharge(Enclave e)
        {
            EncRel row = e != null ? e.Rels.Peek(ScRelations.Cid) : null;
            if (row == null || (row.CallCharge <= 0 && row.CallPayer.Length == 0 && row.CallChargeCid < 0)) return;
            if (row.CallCharge > 0) ScLog.Out("influence: the radio call to " + e.Name + " arrived - its " + row.CallCharge + " stays spent");
            row.CallCharge = 0;
            row.CallPayer = "";
            row.CallChargeCid = -1;
        }

        /// <summary>
        /// Round IN3 (review M1): the pending call of the scope's row fell through before it arrived (ScEncCalls.Cancel / Fail): its charge
        /// back to its payer (RefundRow). The caller saves.
        /// </summary>
        internal static int RefundCall(Enclave e, string why)
        {
            return e != null ? RefundRow(e.Rels.Peek(ScRelations.Cid), e.Name, why) : 0;
        }

        /// <summary>Round IN3 (review M1): an enclave about to be dropped (its building gone, a reseed) - every row's pending charge back. The caller saves.</summary>
        internal static int RefundCalls(Enclave e, string why)
        {
            int n = 0;
            if (e == null) return 0;
            for (int i = 0; i < e.Rels.Count; i++) n += RefundRow(e.Rels.At(i), e.Name, why);
            return n;
        }

        /// <summary>
        /// Round IN3 (re-check): a community about to retire into another (Shared mode's DisbandMerged, a personal record's merge) - its row's
        /// pending charge on every enclave back to the payer, in that community, before ScInfluence.MergeInto folds its balances (the call
        /// itself stays behind with the rows). Returns what came back. The caller saves.
        /// </summary>
        internal static int RefundCallsOf(int cid, string why)
        {
            int n = 0;
            if (cid < 0) return 0;
            foreach (Enclave e in ScEnclaves.All) n += RefundRow(e.Rels.Peek(cid), e.Name, why);
            return n;
        }

        /// <summary>
        /// Round IN3 (review M1): one row's charge back to its payer, into the community it was charged in (ScInfluence.Refund: wherever the
        /// payer is now; that community gone, where they are now - as the stockpile's refund), the payer told when online. At most once: the
        /// record is cleared before the refund (a Cancel then a Fail, a restart in between: the saved record is already 0). Returns what came back.
        /// </summary>
        private static int RefundRow(EncRel row, string name, string why)
        {
            if (row == null || row.CallCharge <= 0) return 0;
            int amount = row.CallCharge, cid = row.CallChargeCid;
            string payer = row.CallPayer ?? "";
            row.CallCharge = 0;
            row.CallPayer = "";
            row.CallChargeCid = -1;
            try
            {
                if (!ScInfluence.Refund(cid, payer, amount, "the radio call to " + name + " fell through (" + why + ")"))
                {
                    ScLog.Warn("influence: the radio call to " + name + " fell through (" + why + ") - its " + amount + " could not go back to " + ScInfluence.Who(payer) + " (not the server?)");
                    return 0;
                }
                EntityPlayer p = payer.Length == 0 ? ScInfluence.LocalWithNoId() : ScPlayers.ById(payer);
                if (p != null) ScCommunity.TellKey(p, TellCallRefund, "", amount, name ?? "");
                return amount;
            }
            catch (Exception e)
            {
                ScLog.Once("in3-call-refund", e);
                return 0;
            }
        }

        /// <summary>
        /// Round IN3 (review M1): [enclave] callpaid=cid:chargecid:amount:payer - one per row with a pending call's charge (community 0's too),
        /// after the rel= lines; the payer %-escaped as infl= escapes ids. Never in a client's snapshot (the caller writes it for the save only).
        /// </summary>
        internal static void WriteCallCharges(System.Text.StringBuilder sb, Enclave e)
        {
            if (sb == null || e == null) return;
            for (int i = 0; i < e.Rels.Count; i++)
            {
                EncRel r = e.Rels.At(i);
                if (r.CallCharge <= 0) continue;
                sb.AppendLine("callpaid=" + Num(e.Rels.IdAt(i)) + ":" + Num(r.CallChargeCid) + ":" + Num(r.CallCharge) + ":" + ScInfluence.Esc(r.CallPayer ?? ""));
            }
        }

        /// <summary>Round IN3 (review M1): one callpaid= line into its row (read after the row's own keys and rel= line). A line that does not read is skipped, logged.</summary>
        internal static void ParseCallCharge(Enclave e, string val)
        {
            string[] f = (val ?? "").Split(new[] { ':' }, 4);
            int cid, ccid, amount;
            if (e == null || f.Length < 4 || !int.TryParse(f[0].Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out cid)
                || !int.TryParse(f[1].Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out ccid)
                || !int.TryParse(f[2].Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out amount) || cid < 0 || amount <= 0)
            {
                ScLog.Warn("registry: skipped an Influence line it cannot read: callpaid=" + val);
                return;
            }
            EncRel r = e.Rels.Get(cid);
            r.CallCharge = Math.Min(amount, ScInfluence.MaxBalance);
            r.CallChargeCid = ccid;
            r.CallPayer = ScInfluence.Unesc(f[3]);
        }

        private static string Num(int n) { return n.ToString(System.Globalization.CultureInfo.InvariantCulture); }

        // ------------------------------------------------------------------ the stockpile's Take ----

        /// <summary>
        /// stock.withdraw, after the withdrawal's own checks passed (ScStockpile.WithdrawRefusal): the sender pays
        /// TakeBundleCost(r) (round BS1: TakeCost(r) per unit of the Small bundle taken; TakeCost(r) at a Small of 1). True
        /// when paid (or free: charged 0); else the refusal's words (scIn3TakeShort, with the shortfall) and nothing is taken.
        /// </summary>
        internal static bool ChargeTake(EntityPlayer sender, Resource r, out int charged, out string refusal)
        {
            refusal = null;
            int cost = TakeBundleCost(r), shortfall;
            if (Charge(sender, cost, "took a small " + ScNames.Key(r) + " bundle from the stockpile", out charged, out shortfall)) return true;
            refusal = ShortText(KeyTakeShort, cost, shortfall, Localization.Get(ScNames.LocKey(r)));
            return false;
        }

        /// <summary>The sender paid for a Take that went through: told how much (scIn3Take).</summary>
        internal static void TellTaken(EntityPlayer sender, Resource r, int charged)
        {
            if (sender == null || charged <= 0) return;
            ScCommunity.TellKey(sender, TellTake, "", charged, ScCommunity.LocArg(ScNames.LocKey(r)));
        }

        /// <summary>
        /// stock.refund: a withdrawn unit went back - the ticket's charge comes back to its payer, into the community it was charged in
        /// (ScInfluence.Refund), and the sender is told. Returns what came back.
        /// </summary>
        internal static int RefundTake(EntityPlayer sender, int cid, string payer, int charge, Resource r)
        {
            try
            {
                if (charge <= 0 || payer == null) return 0;
                if (!ScInfluence.Refund(cid, payer, charge, "a small " + ScNames.Key(r) + " bundle went back to the stockpile")) return 0;
                if (sender != null) ScCommunity.TellKey(sender, TellTakeRefund, "", charge, ScCommunity.LocArg(ScNames.LocKey(r)));
                return charge;
            }
            catch (Exception e)
            {
                ScLog.Once("in3-take-refund", e);
                return 0;
            }
        }
    }
}
