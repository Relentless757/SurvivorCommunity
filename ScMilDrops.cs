using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL1 (the military design, section 3.3, the user's answers 2026-12-16): GRANITE's drops from the radio's Military
    /// tab (ScActionsMilitary, radio.mil.drop). Four categories - Standard, Supplies, and Weapons and Vehicle (later rounds:
    /// refused here as "not on the list yet").
    ///
    /// The standard drop. While the community is Unknown to GRANITE (or Military is off) it is exactly the radio's air drop
    /// before MIL1: vanilla's plane flies to the caller (ScRadio.RequestDrop), InfluenceRadioDrop, the sandbox's clock
    /// (radiodrop=). From Recognized it is an aimed crate instead (scMilDropStandard: the air drop's own loot list, airDrop) that
    /// lands by the caller, at the same price, its clock the sandbox's roll MilitarySoonerDays sooner (Honored:
    /// MilitarySoonerDaysHonored), at least a day; the sandbox's air drops off keep it off.
    /// Supply drops, from Recognized: Food, Water, Meds, Ammo, Materials, Fuel or Luxury - a crate scMilDrop&lt;Resource&gt;
    /// holding two Large bundles of it (put in at the spawn, Contents; Config/loot.xml the fallback) for MilitaryCostSupplies (Meds and Ammo: ...Valuable, Luxury:
    /// ...Luxury), one a community every MilitaryClockSupplies days (every kind shares the clock, milclock=res:).
    ///
    /// A request (Request) checks, in order: the category, the level (round MIL2; MIL1: the band), the freeze, the clock, the sandbox's loot (LootContainer.NoLoot:
    /// a crate would open empty - the radio's own air drop refuses it too since MIL1, ScRadio.CanDrop), the sandbox's air drops
    /// (MilitaryDropsFollowSandboxOff for supplies) - then the caller's Influence (IN3's order: the act's own refusals first). Made,
    /// it charges, sets the clock and records the call (Community.Mil.Calls, milcall=): the caller, what, the charge, the clock
    /// before, due MilitaryDropMinutes game minutes from now. When due (Tick, each community's pass), the crate falls by the
    /// caller (ScDropCrates: an open column EnclaveDropRangeMin..Max m away, registered with vanilla's air drop director - the
    /// map marker, the smoke) and the caller is told. No spot within GiveUpSeconds real seconds of being due - the caller dead,
    /// offline or nowhere open - and the call fails: its Influence back to the caller (ScInfluence.Refund, offline too), its
    /// clock back as it was (Fail). Military switched off with calls on their way: each fails the same way. A save keeps them.
    /// Host only; Influence with InfluenceRadio false costs nothing here either (as every radio act).
    /// Round MILv: GRANITE says each of these to the caller too (ScMilVoice.ToCaller) - the plane's air drop or an aimed drop
    /// called, a crate down or called off, and a request refused for the wait, the level, the closed channel or the Influence
    /// (WhyNot's refusal) - beside the text, which is unchanged.
    /// </summary>
    public static class ScMilDrops
    {
        public const int CatStandard = 0, CatSupplies = 1, CatWeapons = 2, CatVehicle = 3, CatCount = 4;
        /// <summary>A call's kind - and the clock it sets: the standard drop's radiodrop=, supply drops' milclock=res:.</summary>
        public const string KindStandard = "std", KindSupplies = "res";
        /// <summary>The supply drops in the tab's order (a pick is the resource's number).</summary>
        public static readonly Resource[] SupplyPicks = { Resource.Food, Resource.Water, Resource.Meds, Resource.Ammo, Resource.Materials, Resource.Fuel, Resource.Luxury };
        /// <summary>Two Large bundles in each supply crate (Config/loot.xml, scMilDrop&lt;Resource&gt;).</summary>
        public const int SupplyBundles = 2;
        /// <summary>A due call finds no spot near its caller in this many real seconds: it fails (refunded).</summary>
        private const float GiveUpSeconds = 300f;
        private const float TickSeconds = 1f;
        private const ulong TicksPerDay = 24000UL;
        /// <summary>Each community's next tick (real time), by id.</summary>
        private static readonly Dictionary<int, float> nextTick = new Dictionary<int, float>();
        /// <summary>Session only: the entity of the player who made each call (the same object as the record).</summary>
        private static readonly Dictionary<ScMilCall, int> callers = new Dictionary<ScMilCall, int>();

        public static void Reset()
        {
            nextTick.Clear();
            callers.Clear();
        }

        // ------------------------------------------------------------------ the catalog (every machine) ----

        /// <summary>How many picks a category has: Standard 1, Supplies 7, Weapons and Vehicle none yet.</summary>
        public static int PickCount(int cat) { return cat == CatStandard ? 1 : cat == CatSupplies ? SupplyPicks.Length : 0; }

        /// <summary>The pick at position i of a category (Supplies: the resource's number; Standard: 0).</summary>
        public static int PickAt(int cat, int i)
        {
            if (cat == CatSupplies) return (int)SupplyPicks[((i % SupplyPicks.Length) + SupplyPicks.Length) % SupplyPicks.Length];
            return 0;
        }

        /// <summary>The position of a pick in its category's list (0 when it is not there).</summary>
        public static int IndexOf(int cat, int pick)
        {
            if (cat != CatSupplies) return 0;
            for (int i = 0; i < SupplyPicks.Length; i++) if ((int)SupplyPicks[i] == pick) return i;
            return 0;
        }

        private static bool IsSupply(int pick)
        {
            for (int i = 0; i < SupplyPicks.Length; i++) if ((int)SupplyPicks[i] == pick) return true;
            return false;
        }

        /// <summary>The standard drop goes by vanilla's plane (as before MIL1): Military off, or the community below level 2 (Recognized).</summary>
        public static bool ByPlane() { return !ScConfig.Military || ScMilitary.Level() < ScMilitary.LevelRecognized; }

        /// <summary>
        /// The Influence a pick costs (0 = free; free with InfluenceRadio or Influence false, as every radio act): the standard drop what the radio's
        /// air drop costs (InfluenceRadioDrop, by plane or aimed), a supply drop MilitaryCostSupplies / ...Valuable (Meds, Ammo) / ...Luxury.
        /// </summary>
        public static int Cost(int cat, int pick)
        {
            if (!ScInfluence.On) return 0;                  // Influence off: nothing is charged (ScInfluenceSpend.Charge)
            if (cat == CatStandard) return ScInfluenceSpend.RadioCost(ScInfluenceSpend.RadioDrop);
            if (cat != CatSupplies || !ScConfig.InfluenceRadio) return 0;
            var r = (Resource)pick;
            return Math.Max(0, r == Resource.Luxury ? ScConfig.MilitaryCostSuppliesLuxury
                             : r == Resource.Meds || r == Resource.Ammo ? ScConfig.MilitaryCostSuppliesValuable : ScConfig.MilitaryCostSupplies);
        }

        /// <summary>The drop's words in a sentence ("the standard drop", "an Ammo supply drop"): a localization key.</summary>
        public static string WhatKey(int cat, int pick) { return cat == CatSupplies ? "scMilWhat" + (Resource)pick : "scMilWhatStandard"; }

        private static string WhatKey(ScMilCall k) { return k.Kind == KindSupplies ? WhatKey(CatSupplies, k.Pick) : WhatKey(CatStandard, 0); }

        /// <summary>The crate's entity class (Config/entityclasses.xml): scMilDropStandard, or scMilDrop + the resource.</summary>
        public static string CrateClass(string kind, int pick) { return kind == KindSupplies ? "scMilDrop" + (Resource)pick : "scMilDropStandard"; }

        /// <summary>The units a supply crate holds: two Large bundles at the server's sizes (BundleUnits&lt;Resource&gt;).</summary>
        public static int SupplyUnits(int pick)
        {
            int r = pick >= 0 && pick < ScConfig.BundleUnitsBy.Length ? pick : 0;
            return SupplyBundles * ScConfig.BundleUnitsBy[r][2];
        }

        /// <summary>The aimed standard drop's days sooner than the sandbox's roll at a level (round MIL2: from level 4, Honored, the second number).</summary>
        public static int Sooner(int level) { return level >= ScMilitary.LevelHonored ? ScConfig.MilitarySoonerDaysHonored : ScConfig.MilitarySoonerDays; }

        /// <summary>Game minutes as world ticks (1000 an hour).</summary>
        private static ulong Minutes(int minutes) { return (ulong)Math.Max(0, minutes) * 1000UL / 60UL; }

        private static string L(string key) { return Localization.Get(key); }

        // ------------------------------------------------------------------ asking (the server) ----

        /// <summary>
        /// Why a pick cannot be requested now (the server's words), null when it can - Influence not checked (Request does, after).
        /// The standard drop by plane: the freeze, then the radio's air drop's own (ScRadio.CanDrop: off, the loot, the clock).
        /// </summary>
        public static string WhyNot(int cat, int pick)
        {
            string refusal;
            return WhyNot(cat, pick, out refusal);
        }

        /// <summary>
        /// Round MILv: WhyNot with GRANITE's refusal for the answer (ScMilVoice's moment: the wait, the level, the closed channel),
        /// null when it is none of those (the text alone) or the pick can be requested.
        /// </summary>
        internal static string WhyNot(int cat, int pick, out string refusal)
        {
            refusal = null;
            if (!ScCommunity.IsHost) return L("scHostOnly");
            if (!ScRegistry.Loaded) return L("scActionNotReady");
            int fh = ScMilitary.FrozenHours();
            if (cat == CatStandard && ByPlane())
            {
                if (fh > 0) { refusal = ScMilVoice.RefuseClosed; return ScMilitary.FrozenText(fh); }
                string key;
                if (ScRadio.CanDrop(out key)) return null;
                if (key == "scRadioDropWait") refusal = ScMilVoice.RefuseWait;
                return ScRadio.DropWhy(key);
            }
            if (!ScConfig.Military) return L("scMilOff");
            if (cat == CatWeapons || cat == CatVehicle) return L("scMilLater");
            if (cat != CatStandard && (cat != CatSupplies || !IsSupply(pick))) return L("scActionChanged");
            if (ScMilitary.Level() < ScMilitary.LevelRecognized)
            {
                refusal = ScMilVoice.RefuseBand;
                return string.Format(L("scMilNeedLevel"), ScMilitary.LevelLine(ScMilitary.LevelRecognized), ScMilitary.LevelStart(ScMilitary.LevelRecognized));
            }
            if (fh > 0) { refusal = ScMilVoice.RefuseClosed; return ScMilitary.FrozenText(fh); }
            Community c = ScRegistry.Community;
            ulong now = ScMilitary.Now();
            if (cat == CatStandard)
            {
                if (now < c.RadioNextDrop) { refusal = ScMilVoice.RefuseWait; return ScRadio.DropWhy("scRadioDropWait"); }
            }
            else
            {
                ulong t = ScMilitary.Clock(c, KindSupplies);
                if (now < t) { refusal = ScMilVoice.RefuseWait; return string.Format(L("scMilSuppliesWait"), ScMilitary.HoursUntil(t)); }
            }
            if (LootContainer.NoLoot) return L("scRadioDropNoLoot");
            if (cat == CatStandard && ScRadio.DropMaxDays() <= 0) return L("scRadioDropsOff");
            if (cat == CatSupplies && ScConfig.MilitaryDropsFollowSandboxOff && ScRadio.DropMaxDays() <= 0) return L("scMilSuppliesOff");
            if (cat == CatSupplies && !ScCommunity.ClassExists(EntityClass.FromString(CrateClass(KindSupplies, pick)))) return L("scMilNoCrate");
            return null;
        }

        /// <summary>
        /// radio.mil.drop's act (ScActionsMilitary, after the radio's own checks): the standard drop by plane exactly as radio.drop, else
        /// the aimed drop - WhyNot, the Influence, the charge, the clock, the call. The reply carries the words (the window's footer).
        /// </summary>
        public static void Request(EntityPlayer sender, int cat, int pick, ScActionReply reply)
        {
            if (cat == CatStandard && ByPlane())
            {
                int fh = ScMilitary.FrozenHours();
                if (fh > 0) { reply.Fail(ScMilitary.FrozenText(fh)); ScMilVoice.ToCaller(sender, ScMilVoice.RefuseClosed); return; }   // round MILv: GRANITE says so too
                // radio.drop's own (round IN3): a cooldown says so itself, the Influence is checked once its rules pass and charged
                // only when the planes are sent; RequestDrop tells the sender either way (MIL1: it refuses a game with no loot first)
                string why;
                bool can = ScRadio.CanDrop(out why);
                if (can && !ScInfluenceSpend.RadioAfford(sender, ScInfluenceSpend.RadioDrop, reply)) { ScMilVoice.ToCaller(sender, ScMilVoice.RefuseInfluence); return; }
                if (ScRadio.RequestDrop(sender))
                {
                    ScInfluenceSpend.RadioCharge(sender, ScInfluenceSpend.RadioDrop, "");
                    reply.Done("scRadioDropSent");
                    ScMilVoice.ToCaller(sender, ScMilVoice.DropPlane);              // round MILv
                }
                else
                {
                    reply.Fail("", "");
                    if (!can && why == "scRadioDropWait") ScMilVoice.ToCaller(sender, ScMilVoice.RefuseWait);   // round MILv: the clock; other refusals the text alone
                }
                return;
            }
            string refusal;
            string no = WhyNot(cat, pick, out refusal);
            if (no != null)
            {
                reply.Fail(no);
                if (refusal != null) ScMilVoice.ToCaller(sender, refusal);          // round MILv: the wait, the level, the closed channel
                return;
            }
            World w = ScCommunity.World;
            Community c = ScRegistry.Community;
            string whatKey = WhatKey(cat, pick);
            int cost = Cost(cat, pick), have, shortfall, charged;
            string pid = ScPlayers.IdOf(sender);
            if (!ScInfluenceSpend.CanPay(sender, cost, out have, out shortfall))
            {
                ScLog.Out("influence: " + ScInfluence.Who(pid) + " cannot pay " + cost + " for GRANITE's " + Log(cat, pick) + " - holds " + have + ", " + shortfall + " short: refused");
                reply.Fail(ScInfluenceSpend.ShortText(ScInfluenceSpend.KeyRadioShort, cost, shortfall, L(whatKey)));
                ScMilVoice.ToCaller(sender, ScMilVoice.RefuseInfluence);            // round MILv
                return;
            }
            if (!ScInfluenceSpend.Charge(sender, cost, "GRANITE's " + Log(cat, pick), out charged, out shortfall))
            {
                ScLog.Warn("influence: GRANITE's " + Log(cat, pick) + " was called but " + ScInfluence.Who(pid) + " could not be charged " + cost + " (" + shortfall + " short) - free this time");
                charged = 0;
            }
            CommunityState payIn = charged > 0 ? ScInfluence.Locate(pid, false) : null;
            var k = new ScMilCall
            {
                Kind = cat == CatSupplies ? KindSupplies : KindStandard,
                Pick = cat == CatSupplies ? pick : 0,
                Payer = pid,
                Charge = charged,
                ChargeCid = charged > 0 ? (payIn != null ? payIn.Id : ScRegistry.CurrentId) : -1
            };
            ulong now = w.worldTime;
            GameRandom rnd = w.GetGameRandom();
            int days;
            if (k.Kind == KindStandard)
            {
                int roll = Math.Max(1, rnd != null ? rnd.RandomRange(ScRadio.DropMinDays(), ScRadio.DropMaxDays() + 1) : ScRadio.DropMaxDays());
                days = Math.Max(1, roll - Sooner(ScMilitary.Level()));
                k.ClockBefore = c.RadioNextDrop;
                c.RadioNextDrop = k.ClockSet = now + (ulong)days * TicksPerDay;
            }
            else
            {
                days = Math.Max(1, ScConfig.MilitaryClockSupplies);
                k.ClockBefore = ScMilitary.Clock(c, KindSupplies);
                c.Mil.Clocks[KindSupplies] = k.ClockSet = now + (ulong)days * TicksPerDay;
            }
            int lo = Math.Max(0, ScConfig.MilitaryDropMinutesMin), hi = Math.Max(lo, ScConfig.MilitaryDropMinutesMax);
            int minutes = rnd != null ? rnd.RandomRange(lo, hi + 1) : hi;
            k.Due = now + Math.Max(1UL, Minutes(minutes));
            c.Mil.Calls.Add(k);
            callers[k] = sender.entityId;
            string who = sender.PlayerDisplayName ?? "";
            ScOutposts.NoteLedger(string.Format(L("scMilLedgerDrop"), L(whatKey), charged, who));
            string tell = charged > 0 ? "scMilDropCalled" : "scMilDropCalledFree";
            ScCommunity.TellKey(sender, tell, "", ScCommunity.LocArg(whatKey), minutes, charged);
            ScMilVoice.ToCaller(sender, cat == CatSupplies ? ScMilVoice.DropSupplies : ScMilVoice.DropAimed);   // round MILv
            ScLog.Out("military: " + who + " called GRANITE's " + Log(cat, pick) + " (" + ScRegistry.Current.Label + ", level " + ScMilitary.Level() + ") for " + charged
                      + " Influence - due in " + minutes + " game min; the " + (k.Kind == KindStandard ? "standard drop" : "supplies") + " clock now " + days + " day(s)");
            ScRegistry.SaveAtomic();
            reply.Done(string.Format(L(tell), L(whatKey), minutes, charged));
        }

        /// <summary>The console's forced drop (sc mil drop): to me, free, no clock, any level, due now. Its answer's words.</summary>
        public static string Forced(EntityPlayer me, int cat, int pick)
        {
            if (!ScConfig.Military) return "GRANITE is off (Military false): sc mil drop needs it on";
            World w = ScCommunity.World;
            if (w == null || me == null) return "no world or player";
            Community c = ScRegistry.Community;
            var k = new ScMilCall
            {
                Kind = cat == CatSupplies ? KindSupplies : KindStandard,
                Pick = cat == CatSupplies ? pick : 0,
                Payer = ScPlayers.IdOf(me),
                Due = w.worldTime,
                ClockBefore = 0UL,
                ClockSet = ulong.MaxValue          // never the clock's value: a failure leaves the clock alone
            };
            c.Mil.Calls.Add(k);
            callers[k] = me.entityId;
            ScRegistry.SaveAtomic();
            ScLog.Out("military: sc mil drop - GRANITE's " + Log(cat, pick) + " forced for " + me.PlayerDisplayName + " (free, no clock)");
            return "GRANITE's " + Log(cat, pick) + " is coming down by you (" + CrateClass(k.Kind, k.Pick) + ", free, no clock)";
        }

        private static string Log(int cat, int pick) { return cat == CatSupplies ? ScNames.Key((Resource)pick) + " supply drop" : "standard drop"; }

        // ------------------------------------------------------------------ the calls (the server, each community's pass) ----

        /// <summary>
        /// The scope's community's calls (ScTicker, after an ally's calls), once a second: a due call's crate falls by its caller as
        /// soon as a spot is open (Land); none in GiveUpSeconds - the caller dead, gone or nowhere open - and it fails (Fail).
        /// </summary>
        public static void Tick(World w, EntityPlayer player)
        {
            try
            {
                if (!ScCommunity.IsHost || w == null || !ScRegistry.Loaded) return;
                Community c = ScRegistry.Community;
                if (c == null) return;
                float real = Time.unscaledTime;
                int cid = ScRegistry.CurrentId;
                float next;
                if (nextTick.TryGetValue(cid, out next) && real < next) return;
                nextTick[cid] = real + TickSeconds;
                ulong now = w.worldTime;
                ScMilitary.Normalize(c, now);
                if (c.Mil.Calls.Count == 0) return;
                if (!ScConfig.Military) { FailAll("GRANITE is off in this game's settings (Military false)"); return; }
                ulong span = Math.Max(1UL, Minutes(ScConfig.MilitaryDropMinutesMax));
                foreach (ScMilCall k in c.Mil.Calls.ToArray())
                {
                    if (k.Due > now + span) k.Due = now + span;      // the world clock went back: due within the window again
                    if (now < k.Due) continue;
                    if (k.SearchSince < 0f) k.SearchSince = real;
                    EntityPlayer caller = Caller(k);
                    Vector3 ground;
                    if (caller != null && !caller.IsDead() && ScDropCrates.Spot(w, caller.position, out ground)) { Land(w, c, k, caller, ground); continue; }
                    if (real - k.SearchSince <= GiveUpSeconds) continue;
                    Fail(c, k, caller == null ? "the caller was not in the world" : caller.IsDead() ? "the caller was dead"
                             : "no open ground within " + ScConfig.EnclaveDropRangeMin + "-" + ScConfig.EnclaveDropRangeMax + " m of them in " + Mathf.RoundToInt(GiveUpSeconds) + " s");
                }
            }
            catch (Exception e)
            {
                ScLog.Once("mil-drops-tick", e);
            }
        }

        /// <summary>
        /// What a supply crate holds: SupplyBundles Large bundles of its resource, put in at the spawn (ScDropCrates.Spawn) so the
        /// sandbox's loot abundance cannot shrink what was paid for (vanilla scales a crate's roll by it, down to nothing at 25%).
        /// Null for the standard drop (its airDrop list rolls as vanilla's), and when the bundle item did not load (the crate's
        /// own list, Config/loot.xml, rolls the same two then - scaled).
        /// </summary>
        private static ItemStack[] Contents(ScMilCall k)
        {
            if (k.Kind != KindSupplies) return null;
            string name = ScNames.BundleItem((Resource)k.Pick, BundleSize.Large);
            ItemValue iv = ItemClass.GetItem(name, false);
            if (iv == null || iv.IsEmpty() || iv.ItemClass == null)
            {
                ScLog.Once("mil-bundle-" + name, "GRANITE: no item " + name + " - the supply crate rolls its loot list instead");
                return null;
            }
            return new[] { new ItemStack(iv, SupplyBundles) };
        }

        /// <summary>The player a call comes to: the one who made it this session, else by its platform id (online), else none.</summary>
        private static EntityPlayer Caller(ScMilCall k)
        {
            int eid;
            if (callers.TryGetValue(k, out eid))
            {
                EntityPlayer p = ScPlayers.ByEntity(eid);
                if (p != null && string.Equals(ScPlayers.IdOf(p), k.Payer ?? "", StringComparison.Ordinal)) return p;
            }
            return string.IsNullOrEmpty(k.Payer) ? ScInfluence.LocalWithNoId() : ScPlayers.ById(k.Payer);
        }

        /// <summary>The crate falls: spawned and registered (ScDropCrates), the call done, the caller told, a counter, the log, a save.</summary>
        private static void Land(World w, Community c, ScMilCall k, EntityPlayer caller, Vector3 ground)
        {
            string used, err;
            Vector3 at;
            Entity crate = ScDropCrates.Spawn(w, CrateClass(k.Kind, k.Pick), ground, "GRANITE", out used, out at, out err, Contents(k));
            if (crate == null) { Fail(c, k, err); return; }
            c.Mil.Calls.Remove(k);
            callers.Remove(k);
            ScMilitary.Count(c, "drops");
            int meters = Mathf.RoundToInt(ScRunners.XZ(ground, caller.position));
            ScCommunity.TellKey(caller, "scMilDropLanded", "", ScCommunity.LocArg(WhatKey(k)), meters);
            ScMilVoice.ToCaller(caller, ScMilVoice.Landed);                         // round MILv
            ScLog.Out("military: GRANITE's crate (" + used + ", entity " + crate.entityId + ") falls from " + Mathf.RoundToInt(at.y) + " onto " + World.worldToBlockPos(ground)
                      + ", " + meters + " m from " + caller.PlayerDisplayName + " (" + ScRegistry.Current.Label + ")");
            ScRegistry.SaveAtomic();
        }

        /// <summary>
        /// A call fell through: gone from the list, its clock back to what it was (while it still reads what the call set), its
        /// Influence back to the caller in the community it was charged in (ScInfluence.Refund, offline too), the caller told when
        /// online, a ledger line, the log, a save. The scope's community (c).
        /// </summary>
        private static void Fail(Community c, ScMilCall k, string why)
        {
            c.Mil.Calls.Remove(k);
            EntityPlayer caller = Caller(k);
            callers.Remove(k);
            if (k.Kind == KindStandard)
            {
                if (c.RadioNextDrop == k.ClockSet) c.RadioNextDrop = k.ClockBefore;
            }
            else if (ScMilitary.Clock(c, KindSupplies) == k.ClockSet)
            {
                if (k.ClockBefore == 0UL) c.Mil.Clocks.Remove(KindSupplies);
                else c.Mil.Clocks[KindSupplies] = k.ClockBefore;
            }
            int back = 0;
            if (k.Charge > 0)
            {
                if (ScInfluence.Refund(k.ChargeCid, k.Payer ?? "", k.Charge, "GRANITE's " + Describe(k, false) + " fell through (" + why + ")")) back = k.Charge;
                else ScLog.Warn("influence: GRANITE's " + Describe(k, false) + " fell through (" + why + ") - its " + k.Charge + " could not go back to " + ScInfluence.Who(k.Payer ?? ""));
            }
            if (caller != null)
            {
                ScCommunity.TellKey(caller, back > 0 ? "scMilDropRefund" : "scMilDropFailed", "ui_denied", ScCommunity.LocArg(WhatKey(k)), back);
                ScMilVoice.ToCaller(caller, ScMilVoice.CalledOff);                  // round MILv (nothing while Military is off: ScMilVoice.On)
            }
            ScOutposts.NoteLedger(string.Format(L("scMilLedgerRefund"), L(WhatKey(k)), back));
            ScLog.Out("military: GRANITE's " + Describe(k, false) + " failed (" + why + ") - " + back + " Influence back, the clock " + (k.ClockSet == ulong.MaxValue ? "untouched (forced)" : "back"));
            ScRegistry.SaveAtomic();
        }

        /// <summary>Every call of the scope's community fails now (sc mil fail; Military switched off). Returns how many.</summary>
        public static int FailAll(string why)
        {
            Community c = ScRegistry.Community;
            if (c == null) return 0;
            ScMilCall[] all = c.Mil.Calls.ToArray();
            foreach (ScMilCall k in all) Fail(c, k, why);
            return all.Length;
        }

        /// <summary>
        /// A community about to retire into another (ScMembership's merges, before the balances fold): each call's Influence back to its
        /// payer in that community, the calls dropped (their clocks retire with it). Returns what came back. The caller saves.
        /// </summary>
        internal static int RefundAll(Community c, string why)
        {
            int n = 0;
            if (c == null) return 0;
            foreach (ScMilCall k in c.Mil.Calls.ToArray())
            {
                c.Mil.Calls.Remove(k);
                callers.Remove(k);
                if (k.Charge <= 0) continue;
                try
                {
                    if (ScInfluence.Refund(k.ChargeCid, k.Payer ?? "", k.Charge, "GRANITE's " + Describe(k, false) + " was called off (" + why + ")")) n += k.Charge;
                }
                catch (Exception e) { ScLog.Once("mil-refund-all", e); }
            }
            return n;
        }

        // ------------------------------------------------------------------ words ----

        /// <summary>A call for the log and the console: what, for whom, when, the charge.</summary>
        public static string Describe(ScMilCall k, bool full = true)
        {
            string what = k.Kind == KindSupplies ? ScNames.Key((Resource)k.Pick) + " supply drop" : "standard drop";
            if (!full) return what;
            ulong now = ScMilitary.Now();
            return what + " (" + CrateClass(k.Kind, k.Pick) + ") for " + ScInfluence.Who(k.Payer ?? "") + ", "
                   + (now < k.Due ? "due in " + ((k.Due - now) * 60UL / 1000UL) + " game min" : "due" + (k.SearchSince >= 0f ? ", searching " + Mathf.RoundToInt(Time.unscaledTime - k.SearchSince) + " s" : ""))
                   + ", " + (k.Charge > 0 ? k.Charge + " Influence (community " + k.ChargeCid + ")" : "free") + (k.ClockSet == ulong.MaxValue ? ", forced" : "");
        }

        /// <summary>The tab's clocks line (the server's words on a client): the standard drop's, and supply drops' once they are open.</summary>
        public static string ClocksText()
        {
            Community c = ScRegistry.Community;
            if (c == null) return "";
            var sb = new StringBuilder();
            sb.Append(string.Format(L("scMilClockStandard"), When(c.RadioNextDrop)));
            if (ScConfig.Military)
            {
                string s = ScMilitary.Level() < ScMilitary.LevelRecognized
                           ? string.Format(L("scMilAtLevel"), ScMilitary.LevelLine(ScMilitary.LevelRecognized), ScMilitary.LevelStart(ScMilitary.LevelRecognized))
                           : When(ScMilitary.Clock(c, KindSupplies));
                sb.Append(' ').Append(string.Format(L("scMilClockSupplies"), s));
            }
            return sb.ToString();
        }

        private static string When(ulong at)
        {
            int h = ScMilitary.HoursUntil(at);
            return h > 0 ? string.Format(L("scMilInHours"), h) : L("scMilReady");
        }

        /// <summary>The scope's calls on their way, one line each (the server's words on a client): what, for whom, about when. "" with none.</summary>
        public static string PendingText()
        {
            Community c = ScRegistry.Community;
            if (c == null || c.Mil.Calls.Count == 0) return "";
            var sb = new StringBuilder();
            ulong now = ScMilitary.Now();
            foreach (ScMilCall k in c.Mil.Calls)
            {
                EntityPlayer p = Caller(k);
                string who = p != null && !string.IsNullOrEmpty(p.PlayerDisplayName) ? p.PlayerDisplayName : ScMembership.NameOf(k.Payer ?? "");
                if (string.IsNullOrEmpty(who)) who = L("scMilCallerUnknown");
                if (sb.Length > 0) sb.Append('\n');
                if (now < k.Due) sb.Append(string.Format(L("scMilPending"), L(WhatKey(k)), who, Math.Max(1UL, ((k.Due - now) * 60UL + 999UL) / 1000UL)));
                else sb.Append(string.Format(L("scMilPendingDue"), L(WhatKey(k)), who));
            }
            return sb.ToString();
        }
    }
}
