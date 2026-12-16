using System;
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
    /// </summary>
    public partial class XUiC_ScRadio
    {
        // Every field is set here, not in Init (bindings are read while the XML is parsed).
        /// <summary>The category shown (ScMilDrops.Cat*) and the supply pick's position, this player's, for the session.</summary>
        private static int milCat = ScMilDrops.CatStandard, milSupply;
        /// <summary>The band colors: Unknown dim, Recognized body, Trusted and Honored gold.</summary>
        private static readonly string[] BandColors = { Dim, Body, Gold, Gold };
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
            Hook("btnMilPick", () =>
            {
                if (ScMilDrops.PickCount(milCat) <= 1) return;
                if (milCat == ScMilDrops.CatSupplies) milSupply = (milSupply + 1) % ScMilDrops.SupplyPicks.Length;
                AskView(true);                  // a client asks for the new pick's view
                RefreshBindings();
            });
            Hook("btnMilRequest", () => Act(ScActionsMilitary.OpDrop, r =>
            {
                Sound(r);
                // the plane's request tells its outcome itself (as radio.drop's); an aimed drop's answer carries its own words
                message = r.Ok && string.IsNullOrEmpty(r.Message) ? Localization.Get("scRadioDropSent") : r.Text;
                RefreshBindings();
            }, milCat, MilPick()));
        }

        private void PickMilCat(int cat)
        {
            milCat = cat;
            AskView(true);
            RefreshBindings();
        }

        /// <summary>The pick the request and the view carry: a supply drop's resource number, else 0.</summary>
        private static int MilPick() { return ScMilDrops.PickAt(milCat, milCat == ScMilDrops.CatSupplies ? milSupply : 0); }

        /// <summary>A client: the view was answered for the category and pick shown now.</summary>
        private bool MilAnswered() { return view.Has && view.MilCat == milCat && view.MilPick == MilPick(); }

        private bool MilOn() { return Client && view.Has ? view.MilOn : ScConfig.Military; }

        private int MilRep()
        {
            if (Client && view.Has) return view.MilRep;
            return ScRegistry.Ready ? ScMilitary.Rep() : 0;
        }

        private MilBand MilBandNow() { return MilOn() ? ScMilitary.BandOf(MilRep()) : MilBand.Unknown; }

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
            why = ScRegistry.Ready ? ScMilDrops.WhyNot(milCat, MilPick()) : Localization.Get("scActionNotReady");
            return why == null;
        }

        private int MilCost() { return Client && MilAnswered() ? view.MilCost : ScMilDrops.Cost(milCat, MilPick()); }

        /// <summary>
        /// What the pick is and when it lands (Request ready): the plane's line as before while the community is Unknown; the aimed
        /// standard drop's spot, wait and next clock; a supply drop's units, spot and wait. The settings are the server's (a client's
        /// config is its copy), the sandbox days the server's view.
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
            if (milCat != ScMilDrops.CatStandard) return Localization.Get("scMilLater");
            MilBand b = MilBandNow();
            if (!MilOn() || b == MilBand.Unknown) return DropDesc();
            int a = Client && view.Has ? view.DropMin : ScRadio.DropMinDays(), z = Client && view.Has ? view.DropMax : ScRadio.DropMaxDays();
            int sooner = ScMilDrops.Sooner(b);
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
        /// The Military tab's badge: "closed" in the danger red while the channel is closed; the band's word from Recognized up; at
        /// Unknown (or GRANITE off) "ready" while the air drop can be called, as MIL0's badge.
        /// </summary>
        private string MilBadge(out string color)
        {
            color = Gold;
            if (MilOn() && MilFrozen() > 0) { color = Danger; return Localization.Get("scMilBadgeClosed"); }
            MilBand b = MilBandNow();
            if (b >= MilBand.Recognized) return Localization.Get(ScMilitary.BandKey(b));
            string why;
            return DropOk(out why) && StationOk() ? Localization.Get("scRadioBadgeReady") : "";
        }

        /// <summary>The Military tab's bindings (mil*): asked after R2's, so a remote window with the home station offline grays Request there.</summary>
        private bool MilBinding(string name, ref string value)
        {
            if (!name.StartsWith("mil", StringComparison.Ordinal)) return false;
            string why;
            switch (name)
            {
                case "milband":
                    value = MilOn() ? Localization.Get(ScMilitary.BandKey(MilBandNow())) : Localization.Get("scMilBandOff");
                    return true;
                case "milbandcolor":
                    value = !MilOn() ? Off : MilFrozen() > 0 ? Danger : BandColors[(int)MilBandNow()];
                    return true;
                case "milrep": value = string.Format(Localization.Get("scMilRepOf"), MilRep(), ScMilitary.RepMax); return true;
                case "milrepfill": value = (Mathf.Clamp01(MilRep() / (float)ScMilitary.RepMax)).ToString("0.###", CultureInfo.InvariantCulture); return true;
                case "milnext": value = ScRegistry.Ready || (Client && view.Has) ? ScMilitary.NextText(MilRep(), MilFrozen()) : ""; return true;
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
                    else value = Localization.Get(milCat == ScMilDrops.CatStandard ? "scMilPickStandard" : "scMilPickLater");
                    return true;
                case "milpickicon":
                    value = milCat == ScMilDrops.CatSupplies ? PickIcons[Mathf.Clamp(MilPick(), 0, PickIcons.Length - 1)]
                          : milCat == ScMilDrops.CatWeapons ? "ui_game_symbol_rifle" : milCat == ScMilDrops.CatVehicle ? "ui_game_symbol_4x4" : "ui_game_symbol_airdrop";
                    return true;
                case "milpickready": value = (ScMilDrops.PickCount(milCat) > 1).ToString(); return true;
                case "milcost":
                {
                    if (milCat != ScMilDrops.CatStandard && milCat != ScMilDrops.CatSupplies) { value = ""; return true; }
                    int cost = MilCost();
                    value = cost > 0 ? string.Format(Localization.Get("scMilCost"), cost) : Localization.Get("scMilCostFree");
                    return true;
                }
                case "milreqready": value = (MilOk(out why) && StationOk()).ToString(); return true;
                case "milreqlabel": value = Localization.Get("scMilRequest"); return true;
                case "milwhen": value = MilOk(out why) ? MilWhenText() : why ?? ""; return true;
                case "milwhencolor": value = MilOk(out why) ? Dim : Gold; return true;
                case "milclocks": value = MilClocksText(); return true;
            }
            return false;
        }
    }
}
