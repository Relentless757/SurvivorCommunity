using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL1: the radio window's Military tab (Tools/generate_radio_ui.py mil_reputation, mil_drops, mil_support) - GRANITE.
    /// Reputation: the band's word in its color (Unknown dim, Recognized body, Trusted and Honored gold; the danger red while the
    /// channel is closed), "34 / 100", the bar, and the next band with what it opens. Drops: four categories (Standard, Supplies,
    /// and Weapons and Vehicle, not on the list yet), the pick (Supplies cycles Food, Water, Meds, Ammo, Materials, Fuel, Luxury),
    /// its cost, Request (radio.mil.drop: ScActionsMilitary) grayed while it can't be called, with the reason on the line under
    /// it (what the drop is and when it lands otherwise), the clocks and the drops on their way. Support: locked plates.
    /// The category and the supply pick are this player's, kept for the session (as the tab). The host reads the registry and
    /// ScMilDrops; a client reads the server's view (radio.view's military hints, for the category and pick it shows: another
    /// pick is "not ready" until its answer) and its copy for the rest. MIL0's btnDrop is retired: the Standard category's
    /// Request is the radio's air drop (vanilla's plane while the community is Unknown to GRANITE).
    /// Round MIL2: the reputation reads as levels ("Level 2 - Recognized", "140 / 300", the bar to the next level; Unknown dim,
    /// Recognized body, Trusted and up gold), and the Contracts section (the generator's mil_contracts) shows the day's board -
    /// four rows of what it asks, the High Priority star, the reputation it pays and its state (offered, taken by whom, the
    /// kill count, done, failed, abandoned, withdrawn), with Accept on an offer and Abandon on the player's own (radio.mil.contract:
    /// not a station control). The board is the registry's (a client's copy: milboard= without the takers' ids); which rows
    /// are this player's and whether one can be taken are the server's view on a client (hints km, kr, kw).
    /// Round MIL3: Weapons and Vehicle are on the list. Weapons shows three tier buttons in the pick row's place (btnMilWeapon1-3,
    /// the selected one under a tab plate; each says "Tier 1" and its state: its level while it is locked, the shared weapons
    /// clock while it runs, else its cost); Request asks for the selected tier. The supply pick steps through the seven - a
    /// click forward, a right click back. The request and the view carry a vehicle drop's vehicle (its item name, string 0;
    /// the server checks it against its own list): a client's answer is for the vehicle it names (hint mv).
    /// Round VS1: Vehicle shows Select Vehicle and the pick beside it in MIL3's cycling picker's place (XUiC_ScRadioVehicles:
    /// the window with GRANITE's vehicle lineup); none is picked until the player picks one.
    /// Round MIL4: Support's recon and Overwatch plates are buttons (btnMilRecon, btnMilOverwatch: radio.mil.recon and
    /// radio.mil.overwatch, station controls), grayed while they can't be called; the line under them ({milhint}) is recon's and
    /// Overwatch's - on (the flyover's time left; the soldier on his way, with whom and how long, down, heading back), why not,
    /// or what it does and costs (the server's words: ScMilRecon.Line, ScMilOverwatch.Line; a client's from the view).
    /// Round MIL5: Support's third plate is a button too (btnMilDrone: radio.mil.drone.aim, a station control) - the drone strike:
    /// answered yes, the window closes and this player aims it by sight (ScDroneAim); its line is {milhint}'s third.
    /// </summary>
    public partial class XUiC_ScRadio
    {
        // Every field is set here, not in Init (bindings are read while the XML is parsed).
        /// <summary>The category shown (ScMilDrops.Cat*) and the supply pick's position, this player's, for the session.</summary>
        private static int milCat = ScMilDrops.CatStandard, milSupply;
        /// <summary>Round MIL3: the weapon tier selected (1-3) and the vehicle picked (its placeable's item name), this player's, for the session.</summary>
        private static int milWeapon = 1;
        private static string milVehicle = "";
        /// <summary>Round MIL2: a level's color - 1 (Unknown) dim, 2 (Recognized) body, 3 and up (Trusted, Honored, any added) gold.</summary>
        private static string LevelColor(int level) { return level <= ScMilitary.LevelUnknown ? Dim : level == ScMilitary.LevelRecognized ? Body : Gold; }
        private static readonly string[] PickIcons =
        {
            "ui_game_symbol_fork", "ui_game_symbol_medical", "ui_game_symbol_shape_ammo", "ui_game_symbol_brick", "ui_game_symbol_gas",
            "ui_game_symbol_water", "ui_game_symbol_beer"
        };

        /// <summary>Init's part: the categories, the pick and Request (a station control: StationControls).</summary>
        private void HookMilitary()
        {
            Hook("btnMilCatStandard", () => PickMilCat(ScMilDrops.CatStandard));
            Hook("btnMilCatSupplies", () => PickMilCat(ScMilDrops.CatSupplies));
            Hook("btnMilCatWeapons", () => PickMilCat(ScMilDrops.CatWeapons));
            Hook("btnMilCatVehicle", () => PickMilCat(ScMilDrops.CatVehicle));
            Hook("btnMilPick", () => StepMilPick(1));
            HookRight("btnMilPick", () => StepMilPick(-1));                 // round MIL3: a right click steps back (round VS1: Supplies only)
            for (int i = 1; i <= ScMilDrops.WeaponTiers; i++)               // round MIL3: the weapon tiers (a pick: not a station control)
            {
                int tier = i;
                Hook("btnMilWeapon" + tier, () =>
                {
                    milWeapon = tier;
                    AskView(true);
                    RefreshBindings();
                });
            }
            Hook("btnMilRequest", () =>
            {
                string item = MilItem();                                    // round MIL3: a vehicle drop's vehicle (string 0)
                Act(ScActionsMilitary.OpDrop, item.Length > 0 ? new[] { item } : null, r =>
                {
                    Sound(r);
                    // the plane's request tells its outcome itself (as radio.drop's); an aimed drop's answer carries its own words
                    message = r.Ok && string.IsNullOrEmpty(r.Message) ? Localization.Get("scRadioDropSent") : r.Text;
                    RefreshBindings();
                }, milCat, MilPick());
            });
            // round MIL4: Support's recon flyover and Overwatch soldier (station controls); the answer's words as the message
            Hook("btnMilRecon", () => Act(ScActionsMilitary.OpRecon, r =>
            {
                Sound(r);
                message = r.Text;
                RefreshBindings();
            }));
            Hook("btnMilOverwatch", () => Act(ScActionsMilitary.OpOverwatch, r =>
            {
                Sound(r);
                message = r.Text;
                RefreshBindings();
            }));
            // round MIL5: Support's drone strike - refused as the other two, else this window closes and the player aims by sight
            // (ScDroneAim), with the radio it was called from
            Hook("btnMilDrone", () =>
            {
                int opening = viewToken;
                var at = new int[4];
                FillRadio(at);
                Act(ScActionsMilitary.OpDroneAim, r =>
                {
                    if (opening != viewToken || !IsOpen) return;            // a late answer: the window was closed meanwhile
                    if (!r.Ok)
                    {
                        Sound(r);
                        message = r.Text;
                        RefreshBindings();
                        return;
                    }
                    EntityPlayerLocal p = Player;
                    if (p != null && p.AttachedToEntity != null)            // aiming ends in a vehicle, so it does not start in one
                    {
                        p.PlayOneShot("ui_denied", true);
                        message = Localization.Get("scMilAimVehicle");
                        RefreshBindings();
                        return;
                    }
                    Close();
                    ScDroneAim.Start(p, at);
                });
            });
            // round MIL2: each contract row's button - Accept on an offer, Abandon on this player's own (the row's contract id goes
            // with it, so a board renewed under the cursor refuses rather than takes another)
            for (int i = 1; i <= ScMilContracts.MaxSlots; i++)
            {
                int slot = i;
                Hook("btnMilContract" + slot, () => PressContract(slot));
            }
        }

        private void PressContract(int slot)
        {
            MilContract k = ScRegistry.Ready ? ScMilContracts.AtSlot(slot) : null;
            if (k == null) return;
            int action = ContractMine(k) ? ScMilContracts.ActAbandon : ScMilContracts.ActAccept;
            Act(ScActionsMilitary.OpContract, r =>
            {
                Sound(r);
                message = r.Text;
                BuildAlerts();
                RefreshBindings();
            }, slot, action, k.Id);
        }

        /// <summary>Round MIL2: the row's contract is this player's (taken by them): the host asks the board, a client the server's view.</summary>
        private bool ContractMine(MilContract k)
        {
            if (k == null || k.State != MilContract.Taken) return false;
            if (Client) return view.Has && (view.ContractMine & (1 << (k.Slot - 1))) != 0;
            return (ScMilContracts.MineMask(Player) & (1 << (k.Slot - 1))) != 0;
        }

        /// <summary>Round MIL2: a contract can be taken now (GRANITE and the contracts on, a community, the channel open) - why not otherwise.</summary>
        private bool ContractOk(out string why)
        {
            if (Client)
            {
                why = view.Has ? view.ContractWhy : "";
                return view.Has && view.ContractReady;
            }
            why = ScRegistry.Ready ? ScMilContracts.WhyNotHere() : Localization.Get("scActionNotReady");
            return why == null;
        }

        private bool ContractsOn() { return Client && view.Has ? view.ContractsOn : ScMilContracts.On; }

        /// <summary>Round MIL2: the contract-due alert's words (any taken contract unfinished with fewer than DueHours to midnight), or null.</summary>
        private static string ContractDueText()
        {
            if (!ScRegistry.Ready || !ScConfig.Military) return null;
            if (!ScMilContracts.DueSoon()) return null;
            int h = ScMilContracts.HoursToMidnight();
            MilContract first = null;
            int n = 0;
            foreach (MilContract k in ScMilContracts.Board())
            {
                if (k.State != MilContract.Taken || !ScMilContracts.EndsAtMidnight(k)) continue;       // round MIL6b: a pilot's rescue may run on
                n++;
                if (first == null || (k.Hp && !first.Hp)) first = k;
            }
            if (first == null) return null;
            string line = string.Format(Localization.Get("scMilAlertDue"), ScMilContracts.WhatText(first), ScMilContracts.StateText(first), h);
            return n > 1 ? string.Format(Localization.Get("scMilAlertDueMore"), line, n - 1) : line;
        }

        /// <summary>The contracts section's heading line: when the board renews, what a contract pays the taker.</summary>
        private string ContractsHead()
        {
            if (!MilOn() || !MilContacted()) return "";                            // round MILi: no board before GRANITE's contact
            if (!ContractsOn()) return Localization.Get("scMilContractsOff");
            return string.Format(Localization.Get("scMilContractsHead"), ScMilContracts.HoursToMidnight(), Math.Max(0, ScConfig.MilitaryContractInfluence));
        }

        /// <summary>milk&lt;slot&gt;&lt;part&gt;, milknone, milkhead: the Contracts section.</summary>
        private bool ContractBinding(string name, ref string value)
        {
            if (!name.StartsWith("milk", StringComparison.Ordinal)) return false;
            if (name == "milkhead") { value = ContractsHead(); return true; }
            bool on = MilOn() && ContractsOn() && ScRegistry.Ready && MilContacted();    // round MILi: no board before contact
            if (name == "milknone")
            {
                value = on && ScMilContracts.Board().Count == 0 ? Localization.Get("scMilContractsNone") : "";
                return true;
            }
            if (name.Length < 6 || name[4] < '1' || name[4] > '0' + ScMilContracts.MaxSlots) return false;
            MilContract k = on ? ScMilContracts.AtSlot(name[4] - '0') : null;
            string why;
            switch (name.Substring(5))
            {
                case "visible": value = (k != null).ToString(); return true;
                case "hp": value = (k != null && k.Hp).ToString(); return true;
                case "what": value = k != null ? ScMilContracts.WhatText(k) : ""; return true;
                case "reward": value = k != null ? string.Format(Localization.Get("scMilReward"), k.Rep) : ""; return true;
                case "state": value = k != null ? ScMilContracts.StateText(k) : ""; return true;
                case "statecolor":
                    value = k == null ? Dim : k.State == MilContract.Offered ? Body : k.State == MilContract.Taken ? (ContractMine(k) ? Gold : Body)
                          : k.State == MilContract.Done ? Friend : k.State == MilContract.Failed ? Danger : Off;
                    return true;
                case "btn": value = (k != null && (k.State == MilContract.Offered || ContractMine(k))).ToString(); return true;
                case "btnready": value = (k != null && (ContractMine(k) || (k.State == MilContract.Offered && ContractOk(out why)))).ToString(); return true;
                case "btnlabel": value = Localization.Get(ContractMine(k) ? "scMilContractAbandon" : "scMilContractAccept"); return true;
            }
            return false;
        }

        private void PickMilCat(int cat)
        {
            milCat = cat;
            AskView(true);
            RefreshBindings();
        }

        /// <summary>
        /// The pick the request and the view carry: a supply drop's resource number; round MIL3: the weapon tier selected, the
        /// picked vehicle's tier (round VS1: the lineup's, so a vehicle this machine lacks has one too); else 0.
        /// </summary>
        private int MilPick()
        {
            if (milCat == ScMilDrops.CatWeapons) return Mathf.Clamp(milWeapon, 1, ScMilDrops.WeaponTiers);
            if (milCat == ScMilDrops.CatVehicle)
            {
                ScMilLineup.Pick p = VehPick();
                if (p != null) return p.Tier;
                ScMilVehicles.Entry e = ScMilVehicles.Find(MilItem());
                return e != null ? e.Tier : 0;
            }
            return ScMilDrops.PickAt(milCat, milCat == ScMilDrops.CatSupplies ? milSupply : 0);
        }

        /// <summary>A client: the view was answered for the category and pick shown now (round MIL3: and the vehicle).</summary>
        private bool MilAnswered()
        {
            return view.Has && view.MilCat == milCat && view.MilPick == MilPick() && (milCat != ScMilDrops.CatVehicle || view.MilVehicle == MilItem());
        }

        /// <summary>Round MIL3: the picks the pick row cycles - Supplies' seven; one for the rest (round VS1: Vehicle has its window).</summary>
        private int MilPickCount()
        {
            return milCat == ScMilDrops.CatSupplies ? ScMilDrops.SupplyPicks.Length : 1;
        }

        /// <summary>Round MIL3: the pick row's step, forward (1, a click) or back (-1, a right click), inside the category (Supplies).</summary>
        private void StepMilPick(int d)
        {
            int n = MilPickCount();
            if (n <= 1 || milCat != ScMilDrops.CatSupplies) return;
            milSupply = ((milSupply + d) % n + n) % n;
            AskView(true);                  // a client asks for the new pick's view
            RefreshBindings();
        }

        /// <summary>
        /// Round MIL3: the vehicle the request and the view carry - round VS1: the one picked in the Select Vehicle window, "" until
        /// one is (the server's refusal says to pick one), and for every other category.
        /// </summary>
        private string MilItem()
        {
            return milCat == ScMilDrops.CatVehicle ? milVehicle ?? "" : "";
        }

        /// <summary>
        /// Round MIL3: a weapon tier button's state line and its color - the level that opens it while the community is below it
        /// (off), the weapons clock while it runs ("in 30 h", dim: every tier shares it), else its cost (gold). A client reads
        /// the clock from its registry copy (milclock=) and the selected tier's cost from the server's view.
        /// </summary>
        private string WeaponState(int tier, out string color)
        {
            color = Off;
            if (!MilOn() || !MilContacted()) return "";
            int need = ScMilDrops.WeaponLevel(tier);
            if (MilLevelNow() < need) return string.Format(Localization.Get("scMilTierLevel"), need);
            Community c = ScRegistry.Ready ? ScRegistry.Community : null;
            ulong t = c != null ? ScMilitary.Clock(c, ScMilDrops.KindWeapons) : 0UL;
            if (ScMilitary.Now() < t)
            {
                color = Dim;
                return string.Format(Localization.Get("scMilInHours"), ScMilitary.HoursUntil(t));
            }
            color = Gold;
            int cost = Client && milWeapon == tier && MilAnswered() ? view.MilCost : ScMilDrops.Cost(ScMilDrops.CatWeapons, tier);
            return cost > 0 ? string.Format(Localization.Get("scMilCost"), cost) : Localization.Get("scMilCostFree");
        }

        /// <summary>Round MIL3: milw&lt;tier&gt;&lt;part&gt; - a weapon tier button's selected plate, its "Tier 1" line, its state line and color.</summary>
        private bool WeaponBinding(string name, ref string value)
        {
            if (name.Length < 6 || !name.StartsWith("milw", StringComparison.Ordinal) || name[4] < '1' || name[4] > '0' + ScMilDrops.WeaponTiers) return false;
            int tier = name[4] - '0';
            string color;
            switch (name.Substring(5))
            {
                case "sel": value = (milWeapon == tier).ToString(); return true;
                case "label": value = string.Format(Localization.Get("scMilTier"), tier); return true;
                case "state": value = WeaponState(tier, out color); return true;
                case "color": WeaponState(tier, out color); value = color; return true;
            }
            return false;
        }

        private bool MilOn() { return Client && view.Has ? view.MilOn : ScConfig.Military; }

        /// <summary>
        /// Round MILi: GRANITE's contact made (the military intro done, or MilitaryIntro off) - false: the tab says nobody answers
        /// yet, no level, no reputation, no contracts (vanilla's air drop stays). A client: the server's mc (contacted until the view comes).
        /// </summary>
        private bool MilContacted()
        {
            if (Client) return !view.Has || view.MilContact;
            return !ScRegistry.Ready || ScMilIntro.Contacted();
        }

        private int MilRep()
        {
            if (Client && view.Has) return view.MilRep;
            return ScRegistry.Ready ? ScMilitary.Rep() : 0;
        }

        /// <summary>
        /// Round MIL2: the level shown (1 while GRANITE is off). A client shows the server's level (the view's mb, by the server's
        /// MilitaryLevels - the review's NIT-1), and works it out from the reputation by its own settings only while mb has not come.
        /// </summary>
        private int MilLevelNow()
        {
            if (!MilOn() || !MilContacted()) return ScMilitary.LevelUnknown;        // round MILi: no contact, no level
            if (Client && view.Has && view.MilLevel > 0) return view.MilLevel;
            return ScMilitary.LevelOf(MilRep());
        }

        private int MilFrozen()
        {
            if (Client) return view.Has ? view.MilFrozen : 0;
            return ScRegistry.Ready ? ScMilitary.FrozenHours() : 0;
        }

        /// <summary>The pick can be requested now (Influence not checked: the request does), and why not.</summary>
        private bool MilOk(out string why)
        {
            if (Client)
            {
                bool mine = MilAnswered();
                why = mine ? view.MilWhy : "";
                return mine && view.MilReady;
            }
            why = ScRegistry.Ready ? ScMilDrops.WhyNot(milCat, MilPick(), MilItem()) : Localization.Get("scActionNotReady");
            return why == null;
        }

        private int MilCost() { return Client && MilAnswered() ? view.MilCost : ScMilDrops.Cost(milCat, MilPick(), MilItem()); }

        /// <summary>
        /// What the pick is and when it lands (Request ready): the plane's line as before while the community is Unknown; the aimed
        /// standard drop's spot, wait and next clock; a supply drop's units, spot and wait; round MIL3: a weapon drop's tier, a
        /// vehicle drop's crate, their spot, wait and clock. The settings are the server's (a client's config is its copy), the
        /// sandbox days the server's view.
        /// </summary>
        private string MilWhenText()
        {
            int min = ScConfig.EnclaveDropRangeMin, max = Math.Max(min, ScConfig.EnclaveDropRangeMax);
            int lo = ScConfig.MilitaryDropMinutesMin, hi = Math.Max(lo, ScConfig.MilitaryDropMinutesMax);
            if (milCat == ScMilDrops.CatSupplies)
            {
                int pick = MilPick();
                return string.Format(Localization.Get("scMilWhenSupplies"), ScMilDrops.SupplyUnits(pick), Localization.Get(ScNames.LocKey((Resource)pick)),
                                     min, max, lo, hi, Math.Max(1, ScConfig.MilitaryClockSupplies));
            }
            if (milCat == ScMilDrops.CatWeapons)                            // round MIL3
                return string.Format(Localization.Get("scMilWhenWeapons"), MilPick(), min, max, lo, hi, Math.Max(1, ScConfig.MilitaryClockWeapons));
            if (milCat == ScMilDrops.CatVehicle)
                return string.Format(Localization.Get("scMilWhenVehicle"), min, max, lo, hi, Math.Max(1, ScConfig.MilitaryClockVehicles));
            int level = MilLevelNow();
            if (!MilOn() || level < ScMilitary.LevelRecognized) return DropDesc();
            int a = Client && view.Has ? view.DropMin : ScRadio.DropMinDays(), z = Client && view.Has ? view.DropMax : ScRadio.DropMaxDays();
            int sooner = ScMilDrops.Sooner(level);
            int da = Math.Max(1, a - sooner), dz = Math.Max(1, z - sooner);
            return string.Format(Localization.Get("scMilWhenStandard"), min, max, lo, hi, da == dz ? da.ToString(CultureInfo.InvariantCulture) : da + "-" + dz);
        }

        /// <summary>The clocks, then the drops on their way (the server's words on a client).</summary>
        private string MilClocksText()
        {
            string clocks, pending;
            if (Client)
            {
                clocks = view.Has ? view.MilClocks : "";
                pending = view.Has ? view.MilPending : "";
            }
            else if (ScRegistry.Ready)
            {
                clocks = ScMilDrops.ClocksText();
                pending = ScMilDrops.PendingText();
            }
            else return "";
            return pending.Length > 0 ? clocks + "\n" + pending : clocks;
        }

        /// <summary>
        /// The Military tab's badge: "closed" in the danger red while the channel is closed; round MIL2: "due" in red while a taken
        /// contract is due (the alert's rule); the level's name from level 2 (Recognized) up; at level 1 (or GRANITE off) "ready"
        /// while the air drop can be called, as MIL0's badge.
        /// </summary>
        private string MilBadge(out string color)
        {
            color = Gold;
            if (MilOn() && MilFrozen() > 0) { color = Danger; return Localization.Get("scMilBadgeClosed"); }
            if (MilOn() && HasAlert(AlertKind.ContractDue)) { color = Danger; return Localization.Get("scMilBadgeDue"); }
            int level = MilLevelNow();
            if (level >= ScMilitary.LevelRecognized) return ScMilitary.LevelName(level);
            string why;
            return DropOk(out why) && StationOk() ? Localization.Get("scRadioBadgeReady") : "";
        }

        /// <summary>The Military tab's bindings (mil*): asked after R2's, so a remote window with the home station offline grays Request there.</summary>
        private bool MilBinding(string name, ref string value)
        {
            if (!name.StartsWith("mil", StringComparison.Ordinal)) return false;
            if (ContractBinding(name, ref value)) return true;          // round MIL2: milk*
            if (WeaponBinding(name, ref value)) return true;            // round MIL3: milw<tier>*
            if (VehBinding(name, ref value)) return true;               // round VS1: milveh* (the pick row), milvs* (the window)
            string why;
            switch (name)
            {
                // round MIL2: the level line ("Level 2 - Recognized"), the points to the next level ("140 / 300") and the bar
                // round MILi: before GRANITE's contact (the military intro) "No contact. Nobody answers on the military channel yet." and no points
                case "millevel":
                    value = !MilOn() ? Localization.Get("scMilLevelOff") : !MilContacted() ? Localization.Get("scMiliNoContact") : ScMilitary.LevelLine(MilLevelNow());
                    return true;
                case "millevelcolor":
                    value = !MilOn() ? Off : !MilContacted() ? Dim : MilFrozen() > 0 ? Danger : LevelColor(MilLevelNow());
                    return true;
                case "milrep": value = MilOn() && !MilContacted() ? "" : ScMilitary.PointsText(MilRep()); return true;
                case "milrepfill":
                    value = MilOn() && !MilContacted() ? "0" : ScMilitary.PointsFill(MilRep()).ToString("0.###", CultureInfo.InvariantCulture);
                    return true;
                case "milnext":
                    value = MilOn() && !MilContacted() ? "" : ScRegistry.Ready || (Client && view.Has) ? ScMilitary.NextText(MilRep(), MilFrozen()) : "";
                    return true;
                case "milcatstandard": value = (milCat == ScMilDrops.CatStandard).ToString(); return true;
                case "milcatsupplies": value = (milCat == ScMilDrops.CatSupplies).ToString(); return true;
                case "milcatweapons": value = (milCat == ScMilDrops.CatWeapons).ToString(); return true;
                case "milcatvehicle": value = (milCat == ScMilDrops.CatVehicle).ToString(); return true;
                case "milpick":
                    if (milCat == ScMilDrops.CatSupplies)
                    {
                        var r = (Resource)MilPick();
                        value = string.Format(Localization.Get("scMilPickSupplies"), Localization.Get("scBundle" + r + "Large"), ScMilDrops.SupplyBundles);   // "2 x Large Food Bundle"
                    }
                    else value = milCat == ScMilDrops.CatStandard ? Localization.Get("scMilPickStandard") : "";   // Weapons: its tier buttons; Vehicle: milvehpick (round VS1)
                    return true;
                case "milpickicon":
                    value = milCat == ScMilDrops.CatSupplies ? PickIcons[Mathf.Clamp(MilPick(), 0, PickIcons.Length - 1)]
                          : milCat == ScMilDrops.CatWeapons ? "ui_game_symbol_rifle" : milCat == ScMilDrops.CatVehicle ? "ui_game_symbol_4x4" : "ui_game_symbol_airdrop";
                    return true;
                case "milpickready": value = (MilPickCount() > 1).ToString(); return true;
                case "milpickrow": value = (milCat == ScMilDrops.CatStandard || milCat == ScMilDrops.CatSupplies).ToString(); return true;   // round MIL3; round VS1: Vehicle has milvehrow
                case "milweaponsrow": value = (milCat == ScMilDrops.CatWeapons).ToString(); return true;
                case "milcost":
                {
                    if (milCat == ScMilDrops.CatWeapons || (milCat == ScMilDrops.CatVehicle && VehPick() == null)) { value = ""; return true; }
                    int cost = MilCost();
                    value = cost > 0 ? string.Format(Localization.Get("scMilCost"), cost) : Localization.Get("scMilCostFree");
                    return true;
                }
                case "milreqready": value = (MilOk(out why) && StationOk()).ToString(); return true;
                case "milreqlabel": value = Localization.Get("scMilRequest"); return true;
                case "milwhen": value = MilOk(out why) ? MilWhenText() : why ?? ""; return true;
                case "milwhencolor": value = MilOk(out why) ? Dim : Gold; return true;
                case "milclocks": value = MilClocksText(); return true;
                case "milreconready": value = (SupportLine(SupportRecon, out why) && StationOk()).ToString(); return true;     // round MIL4
                case "milowready": value = (SupportLine(SupportOverwatch, out why) && StationOk()).ToString(); return true;
                case "mildroneready": value = (SupportLine(SupportDrone, out why) && StationOk()).ToString(); return true;      // round MIL5
                case "milhint":
                {
                    value = "";
                    for (int i = SupportRecon; i <= SupportDrone; i++)
                    {
                        string line;
                        SupportLine(i, out line);
                        if (line.Length > 0) value += (value.Length > 0 ? "\n" : "") + line;
                    }
                    return true;
                }
            }
            return false;
        }

        /// <summary>Round MIL5: Support's plates left to right, as SupportLine takes them.</summary>
        private const int SupportRecon = 0, SupportOverwatch = 1, SupportDrone = 2;

        /// <summary>
        /// Round MIL4: one Support line (recon's or Overwatch's; round MIL5: the drone strike's), and whether it can be called now - the
        /// host asks ScMilRecon, ScMilOverwatch or ScMilDrone, a client the server's view (mrr/mrl, mor/mol, mdr/mdl). "" before any
        /// answer.
        /// </summary>
        private bool SupportLine(int which, out string line)
        {
            bool ready = false;
            line = "";
            if (Client)
            {
                if (!view.Has) return false;
                line = which == SupportRecon ? view.MilReconLine : which == SupportOverwatch ? view.MilOwLine : view.MilDroneLine;
                return which == SupportRecon ? view.MilReconReady : which == SupportOverwatch ? view.MilOwReady : view.MilDroneReady;
            }
            if (!ScRegistry.Ready) return false;
            line = (which == SupportRecon ? ScMilRecon.Line(Player, out ready) : which == SupportOverwatch ? ScMilOverwatch.Line(Player, out ready)
                    : ScMilDrone.Line(Player, out ready)) ?? "";
            return ready;
        }
    }
}
