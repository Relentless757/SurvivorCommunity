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
    /// Round MIL1p (the user's test, 2026-12-16: "the vanilla plane didn't fly over"): with MilitaryDropPlane on, an aimed crate
    /// comes by vanilla's supply plane. Once a due call's ground is found, Launch sends supplyPlane over the spot from a random
    /// heading (PlanePath: PlaneApproach m out, inside the map) at vanilla's height, and the call is in flight (flights, session
    /// only); FlightStep, every frame, releases the crate as the plane passes over (Release, then Land: the crate at the plane's
    /// height - CrateUnderPlane, the call done, the counter, the log, the save) and tells the caller when it is down (a Fall:
    /// the tell and the landed voice at its touchdown, Down). The call stays in Community.Mil.Calls until
    /// the crate exists, so a save or quit in flight only repeats the arrival on load (a new plane), and every refund path is
    /// unchanged. No plane could be made: logged once, the crate appears in the sky as in MIL1. An ally's drop (ScEncCalls) has no
    /// plane. The plane is vanilla's entity and replicates as vanilla's does (NetEntityDistribution: 1200 m, its motion sent).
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

        /// <summary>Round MIL1p: vanilla's supply plane (Data/Config/entityclasses.xml), which flies GRANITE's aimed crates in.</summary>
        public const string PlaneClass = "supplyPlane";
        /// <summary>The plane starts this many meters before the spot, and flies on this far past it before it unloads itself (vanilla's paths are 1500-2000 m).</summary>
        private const float PlaneApproach = 900f, PlaneBeyond = 900f;
        /// <summary>Vanilla's height (AIAirDrop.CreateFlightPaths): a player's height + 180, at most 276.</summary>
        private const float PlaneAbove = 180f, PlaneTop = 276f;
        /// <summary>
        /// Vanilla's crate: 10 under the plane, at least 15 over the ground, and at most CrateTop - vanilla's crate start goes
        /// through AIAirDrop.ClampToMapExtents (World.ClampToValidWorldPos), which clamps y to the world's extent, 255 (the
        /// plane itself flies up to 276). Above an ally crate's 250 ceiling (ScDropCrates).
        /// </summary>
        private const float CrateUnderPlane = 10f, CrateOverGround = 15f, CrateTop = 255f;
        /// <summary>Vanilla's FindSafePoint keeps a path's start this far from every player.</summary>
        private const float PlaneClearOfPlayers = 600f;
        /// <summary>Random headings tried for a start inside the map and clear of the players.</summary>
        private const int PlaneTries = 12;
        /// <summary>A start clamped into the map with less than this left to the spot: the plane comes from off the map instead (as vanilla's can).</summary>
        private const float PlaneMinApproach = 150f;
        /// <summary>
        /// A plane still in the world and short of the spot this long after it was due over it has stopped moving: the crate is
        /// released anyway. Only that: the plane moves by motion x partial ticks, which is scaled real time (Time.time), so a
        /// slow server keeps it at 120 m/s and on the clock's time; a pause (time scale 0) holds the plane and the clock alike.
        /// </summary>
        private const float PlaneStuckSeconds = 120f;
        /// <summary>
        /// A released crate's caller is told it is down at its touchdown, or at its deadline whatever (Fall): the time its fall
        /// takes at the parachute's speed (about 2.4 m/s), half again for a slow server (the crate falls by game ticks, unlike
        /// the plane) and TouchdownExtraSeconds more - never under TouchdownMinSeconds.
        /// </summary>
        private const float ParachuteSpeed = 2.4f, TouchdownMargin = 1.5f, TouchdownExtraSeconds = 10f, TouchdownMinSeconds = 90f;

        /// <summary>Round MIL1p, session only: a call's plane in the air - the crate falls when it passes over the spot (FlightStep).</summary>
        private sealed class Flight
        {
            /// <summary>The call's community (the scope of its release).</summary>
            public int Cid;
            /// <summary>The plane's entity.</summary>
            public int PlaneId = -1;
            /// <summary>The open ground by the caller (ScDropCrates.Spot), where the plane started, its heading on the ground (unit).</summary>
            public Vector3 Ground, Start;
            public Vector2 Dir;
            /// <summary>Start to the spot on the ground (m); the crate's starting height.</summary>
            public float Distance, ReleaseY;
            /// <summary>Time.time it is due over the spot (Distance at 120 m/s): the release by the clock when the plane is gone.</summary>
            public float ReleaseAt;
        }

        /// <summary>Round MIL1p, session only: the calls whose plane is in the air (keyed as callers). Cleared with a world.</summary>
        private static readonly Dictionary<ScMilCall, Flight> flights = new Dictionary<ScMilCall, Flight>();
        private static readonly List<ScMilCall> flying = new List<ScMilCall>();

        /// <summary>
        /// Round MIL1p, session only: a crate released by the plane, still under its parachute. Its call is done and saved; the
        /// caller is told it is down (scMilDropLanded, the landed voice) at its touchdown (Down). Not saved: a reload mid-fall
        /// tells nobody.
        /// </summary>
        private sealed class Fall
        {
            /// <summary>The crate's entity; the caller's entity at the release (-1: none) and platform id; the call's community.</summary>
            public int CrateId, CallerId = -1, Cid;
            public string Payer = "", WhatKey = "";
            /// <summary>The ground it was aimed at (the meters when the crate is gone).</summary>
            public Vector3 Ground;
            /// <summary>Time.time the caller is told whatever (Deadline: by the fall's height), and that span (for the log).</summary>
            public float Deadline, Span;
        }

        private static readonly List<Fall> falls = new List<Fall>();

        public static void Reset()
        {
            nextTick.Clear();
            callers.Clear();
            flights.Clear();                       // round MIL1p: a plane in the air is not saved (vanilla's); its call is, and flies again
            flying.Clear();
            falls.Clear();                         // round MIL1p: a crate falling at the quit is saved (vanilla's); its "down" goes untold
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

        /// <summary>
        /// The standard drop goes by vanilla's air drop (as before MIL1: the director's plane, its own path and loot): Military off,
        /// or the community below level 2 (Recognized). (Round MIL1p: the aimed drops come by vanilla's plane too - Launch - but
        /// stay GRANITE's calls.) Round MILi: and before GRANITE's contact (ScMilIntro.Contacted) - vanilla's air drop is no GRANITE request.
        /// </summary>
        public static bool ByPlane() { return !ScConfig.Military || !ScMilIntro.Contacted() || ScMilitary.Level() < ScMilitary.LevelRecognized; }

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
            if (!ScMilIntro.Contacted()) return L("scMiliNoContact");          // round MILi: nobody answers on the military channel yet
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
        /// Round MIL1p: with MilitaryDropPlane, a spot found sends the plane (Launch) and the crate falls as it passes (FlightStep);
        /// a call whose plane is in the air is left alone here.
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
                    if (flights.ContainsKey(k)) continue;            // round MIL1p: its plane is in the air - FlightStep drops the crate as it passes
                    if (k.Due > now + span) k.Due = now + span;      // the world clock went back: due within the window again
                    if (now < k.Due) continue;
                    if (k.SearchSince < 0f) k.SearchSince = real;
                    EntityPlayer caller = Caller(k);
                    Vector3 ground;
                    if (caller != null && !caller.IsDead() && ScDropCrates.Spot(w, caller.position, out ground))
                    {
                        // round MIL1p: vanilla's plane flies it in and the crate falls as it passes; no plane (MilitaryDropPlane false,
                        // or none could be made) - it appears in the sky above the spot now, as in MIL1
                        if (!ScConfig.MilitaryDropPlane || !Launch(w, k, caller, ground)) Land(w, c, k, caller, ground, null);
                        continue;
                    }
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
            return CallerOf(callers.TryGetValue(k, out eid) ? eid : -1, k.Payer);
        }

        /// <summary>The player by an entity id while it still has the platform id, else by the platform id (online), else none.</summary>
        private static EntityPlayer CallerOf(int eid, string payer)
        {
            if (eid != -1)
            {
                EntityPlayer p = ScPlayers.ByEntity(eid);
                if (p != null && string.Equals(ScPlayers.IdOf(p), payer ?? "", StringComparison.Ordinal)) return p;
            }
            return string.IsNullOrEmpty(payer) ? ScInfluence.LocalWithNoId() : ScPlayers.ById(payer);
        }

        /// <summary>
        /// The crate falls: spawned and registered (ScDropCrates), the call done, the caller told, a counter, the log, a save.
        /// Round MIL1p: f, the plane it falls from (its release height; null: no plane - EnclaveDropHeight up, as in MIL1). caller
        /// null when they are gone by the time the plane passes: the crate still falls, nobody is told. From a plane the crate
        /// starts about 170 m up, so the caller is told at its touchdown instead (a Fall; FlightStep); without one, at once (MIL1).
        /// </summary>
        private static void Land(World w, Community c, ScMilCall k, EntityPlayer caller, Vector3 ground, Flight f)
        {
            string used, err;
            Vector3 at;
            Entity crate = ScDropCrates.Spawn(w, CrateClass(k.Kind, k.Pick), ground, "GRANITE", out used, out at, out err, Contents(k), f != null ? f.ReleaseY : -1f);
            if (crate == null) { Fail(c, k, err); return; }
            c.Mil.Calls.Remove(k);
            callers.Remove(k);
            flights.Remove(k);                                                      // round MIL1p
            ScMilitary.Count(c, "drops");
            string near = "its caller gone";
            if (caller != null)
            {
                int meters = Mathf.RoundToInt(ScRunners.XZ(ground, caller.position));
                near = meters + " m from " + caller.PlayerDisplayName;
                if (f == null)
                {
                    ScCommunity.TellKey(caller, "scMilDropLanded", "", ScCommunity.LocArg(WhatKey(k)), meters);
                    ScMilVoice.ToCaller(caller, ScMilVoice.Landed);                 // round MILv
                }
            }
            if (f != null)                                                          // round MIL1p: told at its touchdown
            {
                float span = Mathf.Max(TouchdownMinSeconds, TouchdownMargin * (at.y - ground.y) / ParachuteSpeed + TouchdownExtraSeconds);
                falls.Add(new Fall
                {
                    CrateId = crate.entityId,
                    CallerId = caller != null ? caller.entityId : -1,
                    Payer = k.Payer ?? "",
                    Cid = ScRegistry.CurrentId,
                    WhatKey = WhatKey(k),
                    Ground = ground,
                    Deadline = Time.time + span,
                    Span = span
                });
            }
            ScLog.Out("military: GRANITE's crate (" + used + ", entity " + crate.entityId + ") falls from " + Mathf.RoundToInt(at.y)
                      + (f != null ? " under its plane (entity " + f.PlaneId + ")" : "") + " onto " + World.worldToBlockPos(ground) + ", " + near
                      + (f != null && caller != null ? " (told at its touchdown)" : "") + " (" + ScRegistry.Current.Label + ")");
            ScRegistry.SaveAtomic();
        }

        // ------------------------------------------------------------------ the plane (round MIL1p; the server) ----

        /// <summary>
        /// Round MIL1p: vanilla's supply plane sent over the spot, made as AIAirDrop.SpawnPlane makes its own (the class, the
        /// heading's angle, SetDirectionToFly at 120 m/s for the path and 10 s more - it unloads itself then - and
        /// SpawnEntityInWorld): PlaneApproach m before the spot (PlanePath), at vanilla's height (the caller's y + PlaneAbove, the
        /// ground's when that is higher; at most PlaneTop), on to PlaneBeyond m past it. The call is then in flight (flights): FlightStep releases the crate as the
        /// plane passes, CrateUnderPlane under it and at most CrateTop (255, as vanilla's; above an ally crate's 250), at least
        /// CrateOverGround over the ground.
        /// False when no plane could be made (logged once): the caller lands the crate now, as in MIL1.
        /// </summary>
        private static bool Launch(World w, ScMilCall k, EntityPlayer caller, Vector3 ground)
        {
            Entity made = null;
            try
            {
                int cls = EntityClass.FromString(PlaneClass);
                if (!ScCommunity.ClassExists(cls))
                {
                    ScLog.Once("mil-plane-class", "GRANITE: no entity class " + PlaneClass + " (vanilla's supply plane) - its crates appear in the sky with no plane");
                    return false;
                }
                // vanilla's height from the caller's y, or the ground's when the caller is under it (a basement, a mine); the plane
                // never under its crate (a peak near the top of the world)
                float planeY = Mathf.Min(Mathf.Max(caller != null ? caller.position.y : ground.y, ground.y) + PlaneAbove, PlaneTop);
                float releaseY = Mathf.Max(Mathf.Min(planeY - CrateUnderPlane, CrateTop), ground.y + CrateOverGround);
                planeY = Mathf.Max(planeY, releaseY + CrateUnderPlane);
                Vector3 start;
                Vector2 dir;
                float dist;
                string how = PlanePath(w, ground, out start, out dir, out dist);
                start.y = planeY;
                float heading = AIAirDrop.Angle(dir);
                made = EntityFactory.CreateEntity(cls, start, new Vector3(0f, heading, 0f));
                var plane = made as EntitySupplyPlane;
                if (plane == null)
                {
                    ScLog.Once("mil-plane-make", "GRANITE: the factory made no supply plane from " + PlaneClass + " (" + (made != null ? made.GetType().Name : "nothing")
                               + ") - its crates appear in the sky with no plane");
                    if (made != null) UnityEngine.Object.Destroy(made.gameObject);
                    made = null;
                    return false;
                }
                plane.SetDirectionToFly(new Vector3(dir.x, 0f, dir.y), (int)(20f * ((dist + PlaneBeyond) / AIAirDrop.cPlaneMetersPerSecond + 10f)));
                made = null;                       // the world's from here: never destroyed below, whatever throws
                w.SpawnEntityInWorld(plane);
                float secs = dist / AIAirDrop.cPlaneMetersPerSecond;
                flights[k] = new Flight
                {
                    Cid = ScRegistry.CurrentId,
                    PlaneId = plane.entityId,
                    Ground = ground,
                    Start = start,
                    Dir = dir,
                    Distance = dist,
                    ReleaseY = releaseY,
                    ReleaseAt = Time.time + secs
                };
                ScLog.Out("military: GRANITE's plane (" + PlaneClass + ", entity " + plane.entityId + ") for the " + Describe(k, false) + " starts at " + P(start)
                          + ", heading " + Mathf.RoundToInt(heading) + " deg" + how + ": over " + World.worldToBlockPos(ground) + " in " + secs.ToString("0.0", CultureInfo.InvariantCulture)
                          + " s (" + Mathf.RoundToInt(dist) + " m), the crate released at " + Mathf.RoundToInt(releaseY) + " (" + (caller != null ? caller.PlayerDisplayName : "?")
                          + ", " + ScRegistry.Current.Label + ")");
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("mil-plane", e);
                if (made != null) { try { UnityEngine.Object.Destroy(made.gameObject); } catch (Exception) { } }
                return flights.ContainsKey(k);     // in flight already: its crate comes with the plane; else the caller lands it now
            }
        }

        /// <summary>
        /// Round MIL1p: the plane's way to the spot. Of PlaneTries random headings, the first whose start (PlaneApproach m before
        /// the spot) is inside the map (World.ClampToValidWorldPos: the map less vanilla's 90 m edge, which AIAirDrop's
        /// ClampToMapExtents keeps its crates in) and PlaneClearOfPlayers m from every player (vanilla's FindSafePoint keeps its
        /// start that far from them); else the first inside the map; else the first heading's start clamped into the map - or,
        /// when that leaves less than PlaneMinApproach m, unclamped (vanilla's own planes may start off the map: they are never
        /// killed out of the world and pass through blocks). start (the spot's y), dir (on the ground, unit), dist (start to the
        /// spot). Answers how the start was found, for the log ("" when inside and clear).
        /// </summary>
        private static string PlanePath(World w, Vector3 ground, out Vector3 start, out Vector2 dir, out float dist)
        {
            GameRandom r = w.GetGameRandom();
            Vector3 first = ground, inside = ground;
            bool haveInside = false, clear = false;
            for (int i = 0; i < PlaneTries && !clear; i++)
            {
                float ang = (r != null ? r.RandomFloat : UnityEngine.Random.value) * 360f;
                Vector3 d = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                Vector3 s = new Vector3(ground.x - d.x * PlaneApproach, ground.y, ground.z - d.z * PlaneApproach);
                if (i == 0) first = s;
                if (!InsideMap(w, s)) continue;
                if (!haveInside) { haveInside = true; inside = s; }
                if (ClearOfPlayers(w, s)) { inside = s; clear = true; }
            }
            string how = "";
            Vector3 st;
            if (haveInside)
            {
                st = inside;
                if (!clear) how = " (no start " + Mathf.RoundToInt(PlaneClearOfPlayers) + " m from every player)";
            }
            else
            {
                st = w.ClampToValidWorldPos(first);
                st.y = ground.y;
                how = " (its start clamped into the map)";
                if (ScRunners.XZ(st, ground) < PlaneMinApproach) { st = first; how = " (from off the map: the spot is too near its edge)"; }
            }
            Vector2 v = new Vector2(ground.x - st.x, ground.z - st.z);
            dist = v.magnitude;
            dir = dist > 0.01f ? v / dist : new Vector2(0f, 1f);
            start = st;
            return how;
        }

        /// <summary>The point is inside the map's valid area (World.ClampToValidWorldPos leaves it where it is, on the ground).</summary>
        private static bool InsideMap(World w, Vector3 p)
        {
            Vector3 c = w.ClampToValidWorldPos(p);
            return Mathf.Abs(c.x - p.x) < 0.01f && Mathf.Abs(c.z - p.z) < 0.01f;
        }

        /// <summary>No player within PlaneClearOfPlayers m of the point (on the ground), as vanilla's FindSafePoint asks.</summary>
        private static bool ClearOfPlayers(World w, Vector3 p)
        {
            float min = PlaneClearOfPlayers * PlaneClearOfPlayers;
            List<EntityPlayer> all = w.Players.list;
            for (int i = 0; i < all.Count; i++)
            {
                EntityPlayer pl = all[i];
                if (pl == null) continue;
                float dx = pl.position.x - p.x, dz = pl.position.z - p.z;
                if (dx * dx + dz * dz < min) return false;
            }
            return true;
        }

        /// <summary>
        /// Round MIL1p, every frame (ScTicker.OnGameUpdate, ahead of its once-a-second gate: a second is 120 m of flight), the
        /// server: each plane past its spot (Passed) releases its crate (Release), in its call's community's scope. The flight goes
        /// first, so a plane releases one crate at most whatever follows. Then each released crate that is down (Down) tells its
        /// caller (Touchdown), once. Nothing at all while no plane is in the air and no crate is falling.
        /// </summary>
        public static void FlightStep()
        {
            if (flights.Count == 0 && falls.Count == 0) return;
            try
            {
                World w = ScCommunity.World;
                if (w == null || !ScCommunity.IsHost || !ScRegistry.Loaded) return;
                float t = Time.time;
                flying.Clear();
                foreach (KeyValuePair<ScMilCall, Flight> kv in flights) if (Passed(w, kv.Value, t)) flying.Add(kv.Key);
                for (int i = 0; i < flying.Count; i++)
                {
                    ScMilCall k = flying[i];
                    Flight f;
                    if (!flights.TryGetValue(k, out f)) continue;
                    flights.Remove(k);
                    if (ScCommunities.ById(f.Cid) == null)
                    {
                        ScLog.Out("military: GRANITE's plane (entity " + f.PlaneId + ") passed over " + World.worldToBlockPos(f.Ground) + ", but community " + f.Cid + " is gone - no crate");
                        continue;
                    }
                    using (ScRegistry.Use(f.Cid)) Release(w, k, f);
                }
                flying.Clear();
                for (int i = falls.Count - 1; i >= 0; i--)
                {
                    if (i >= falls.Count) continue;
                    Fall d = falls[i];
                    string how = Down(w, d, t);
                    if (how == null) continue;
                    falls.RemoveAt(i);                     // first: one message a crate, whatever follows
                    if (ScCommunities.ById(d.Cid) == null)
                    {
                        ScLog.Out("military: GRANITE's crate (entity " + d.CrateId + ") is down (" + how + "), but community " + d.Cid
                                  + " is gone (merged or disbanded) - nobody told");
                        continue;
                    }
                    using (ScRegistry.Use(d.Cid)) Touchdown(w, d, how);
                }
            }
            catch (Exception e)
            {
                ScLog.Once("mil-flight-step", e);
            }
        }

        /// <summary>
        /// The plane is over (or past) the spot: its position along its heading reached the spot's distance. It moves by motion x
        /// partial ticks, scaled real time: a slow server keeps it at 120 m/s (on ReleaseAt's clock), a pause (time scale 0) holds
        /// it; it unloads itself after its ticks, which at the game's 20 a second or fewer run out well past the spot. Gone
        /// (unloaded early): by the clock. Still there PlaneStuckSeconds after it was due: stopped.
        /// </summary>
        private static bool Passed(World w, Flight f, float t)
        {
            Entity plane = w.GetEntity(f.PlaneId);
            if (plane == null || plane.IsMarkedForUnload()) return t >= f.ReleaseAt;
            float along = (plane.position.x - f.Start.x) * f.Dir.x + (plane.position.z - f.Start.z) * f.Dir.y;
            return along >= f.Distance || t >= f.ReleaseAt + PlaneStuckSeconds;
        }

        /// <summary>
        /// Round MIL1p: a released crate is down - on the ground (its onGround, set by the server's own physics: what vanilla's
        /// EntitySupplyCrate.OnUpdateEntity answers its landing with), in water (where vanilla folds its parachute too), gone
        /// (opened, broken, or unloaded: a crate whose own chunk unloads leaves the world with it, Chunk.OnUnload), or its
        /// deadline (Fall.Deadline: by the fall's height; only an unloaded neighbor chunk holds it in the air, no longer updated).
        /// Why, for the log; null while it falls.
        /// </summary>
        private static string Down(World w, Fall d, float t)
        {
            Entity crate = w.GetEntity(d.CrateId);
            if (crate == null || crate.IsMarkedForUnload() || crate.IsDead()) return "gone";
            if (crate.onGround) return "on the ground";
            if (crate.IsInWater()) return "in water";
            if (t >= d.Deadline) return "still falling after " + Mathf.RoundToInt(d.Span) + " s";
            return null;
        }

        /// <summary>
        /// Round MIL1p: the crate is down - its caller told (scMilDropLanded with the meters to the crate, the landed voice) when
        /// they are in the world, and a log line. Its community in scope. The call was done and saved at the release.
        /// </summary>
        private static void Touchdown(World w, Fall d, string how)
        {
            Entity crate = w.GetEntity(d.CrateId);
            Vector3 at = crate != null ? crate.position : d.Ground;
            EntityPlayer caller = CallerOf(d.CallerId, d.Payer);
            string told = "its caller not in the world: nobody told";
            if (caller != null)
            {
                int meters = Mathf.RoundToInt(ScRunners.XZ(at, caller.position));
                ScCommunity.TellKey(caller, "scMilDropLanded", "", ScCommunity.LocArg(d.WhatKey), meters);
                ScMilVoice.ToCaller(caller, ScMilVoice.Landed);                     // round MILv
                told = meters + " m from " + caller.PlayerDisplayName + ", told";
            }
            ScLog.Out("military: GRANITE's crate (entity " + d.CrateId + ") is down (" + how + ") at " + World.worldToBlockPos(at) + ", " + told);
        }

        /// <summary>
        /// Round MIL1p: the plane is over the spot - the crate falls from under it (Land at the flight's height; its caller is
        /// told at its touchdown). Not when the call is gone meanwhile (failed or refunded: sc mil fail, Military
        /// off, a merge - it was told and refunded then), nor when the spot's chunk unloaded (the call stays due: the next tick
        /// finds ground by its caller and sends another plane, or gives up as before). The call's community in scope.
        /// </summary>
        private static void Release(World w, ScMilCall k, Flight f)
        {
            Community c = ScRegistry.Community;
            Vector3i spot = World.worldToBlockPos(f.Ground);
            if (c == null || !c.Mil.Calls.Contains(k))
            {
                ScLog.Out("military: GRANITE's plane (entity " + f.PlaneId + ") passed over " + spot + " with its call gone (called off meanwhile) - no crate");
                return;
            }
            if (w.GetChunkFromWorldPos(spot.x, 0, spot.z) == null)
            {
                ScLog.Out("military: GRANITE's plane (entity " + f.PlaneId + ") passed over " + spot + ", no longer loaded - the " + Describe(k, false) + " looks for ground by its caller again");
                return;
            }
            Land(w, c, k, Caller(k), f.Ground, f);
        }

        /// <summary>A position for the log, whole meters.</summary>
        private static string P(Vector3 v) { return "(" + Mathf.RoundToInt(v.x) + ", " + Mathf.RoundToInt(v.y) + ", " + Mathf.RoundToInt(v.z) + ")"; }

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
            flights.Remove(k);                     // round MIL1p: a plane in the air flies on with no crate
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
                flights.Remove(k);                 // round MIL1p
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
            Flight f;
            string due = flights.TryGetValue(k, out f)                             // round MIL1p
                ? "due, its plane in the air (entity " + f.PlaneId + ", over " + World.worldToBlockPos(f.Ground) + " in about " + Mathf.Max(0, Mathf.CeilToInt(f.ReleaseAt - Time.time)) + " s)"
                : now < k.Due ? "due in " + ((k.Due - now) * 60UL / 1000UL) + " game min" : "due" + (k.SearchSince >= 0f ? ", searching " + Mathf.RoundToInt(Time.unscaledTime - k.SearchSince) + " s" : "");
            return what + " (" + CrateClass(k.Kind, k.Pick) + ") for " + ScInfluence.Who(k.Payer ?? "") + ", " + due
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
