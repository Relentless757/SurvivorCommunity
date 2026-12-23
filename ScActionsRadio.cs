using System;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MP5 (multiplayer, part R): what a client's radio window shows that its copy of the registry lacks - the controls'
    /// readiness with their reasons, the call that is on with the picked ally, the siege's clock and answer, the picked
    /// runner's recall - as the server answers radio.view (ScActionsRadio.View). Parsed once per answer (Read), so the window's
    /// bindings only read fields. The picks an answer was made for are kept beside it (BarterGive ... RunId): a binding whose
    /// pick changed since shows "not ready" until the next answer, never another pick's readiness. Reasons are the server's
    /// words (the verbs' own refusals: a formatted text, in the server's language).
    /// </summary>
    public sealed class ScRadioView
    {
        /// <summary>An answer came since the window opened.</summary>
        public bool Has;
        /// <summary>The home station has power (ScRadio.Online on the server).</summary>
        public bool Online;
        public bool DropReady, CallReady, ScoutReady, BarterReady, AllyTradeReady, FighterReady, AllyDropReady, RecallReady, SiegeAcked;
        public string DropWhy = "", CallWhy = "", ScoutWhy = "", BarterWhy = "", AllyTradeWhy = "", FighterWhy = "", AllyDropWhy = "", RecallWhy = "";
        /// <summary>The sandbox's air drop days (ScRadio.DropMinDays / DropMaxDays on the server).</summary>
        public int DropMin, DropMax;
        /// <summary>The terms with Bartering's cut (ScLifeSkills.RadioBarter / AllyBarter on the server).</summary>
        public int BarterN = 1, BarterGetN = 1, AllyN = 1, AllyGetN = 1;
        /// <summary>The call that is on with the picked ally (ScEncCalls.StateText), "" with none.</summary>
        public string AllyCall = "";
        /// <summary>The open siege's request id (-1 none) and its "12:34" to reach them while called.</summary>
        public int SiegeId = -1;
        public string SiegeClock = "";
        /// <summary>The picks this answer was made for.</summary>
        public int BarterGive = -1, BarterGet = -1, AllyId = -1, AllyGive = -1, AllyGet = -1, RunId = -1;
        /// <summary>
        /// Round MIL1: the Military tab - GRANITE on, the reputation, its band and the freeze's hours; the category and pick this answer
        /// was made for (-1: none), the pick's readiness, reason and cost; the clocks line and the drops on their way (the server's words).
        /// </summary>
        public bool MilOn, MilReady;
        public int MilRep, MilLevel, MilFrozen, MilCat = -1, MilPick = -1, MilCost;
        public string MilWhy = "", MilClocks = "", MilPending = "";
        /// <summary>Round MIL2: contracts on, one can be taken now (and why not), the slots this player holds (bit slot-1).</summary>
        public bool ContractsOn, ContractReady;
        public int ContractMine;
        public string ContractWhy = "";
        /// <summary>Round MILi: GRANITE's contact made (mc; an older server sends none: true) - false while the military intro is not done.</summary>
        public bool MilContact = true;
        /// <summary>Round MIL3: the vehicle (its placeable's item name) this answer was made for (mv; "" for any other pick).</summary>
        public string MilVehicle = "";
        /// <summary>
        /// Round VS1: the server's vehicle lineup (vl, ScMilLineup.Encode; sent with the Vehicle category only: VehHas), the day it
        /// changes (vd) and its period (vp).
        /// </summary>
        public bool VehHas;
        public string VehLineup = "";
        public int VehChangeDay, VehPeriod = -1;
        /// <summary>
        /// Round MIL4: the recon flyover and the Overwatch soldier can be called now (mrr, mor), and their Support lines (mrl, mol:
        /// on, why not, or the offer - the server's words).
        /// </summary>
        public bool MilReconReady, MilOwReady;
        public string MilReconLine = "", MilOwLine = "";
        /// <summary>Round MIL5: the drone strike can be called now (mdr), and its Support line (mdl), the same way.</summary>
        public bool MilDroneReady;
        public string MilDroneLine = "";

        public void Clear()
        {
            Has = Online = DropReady = CallReady = ScoutReady = BarterReady = AllyTradeReady = FighterReady = AllyDropReady = RecallReady = SiegeAcked = false;
            DropWhy = CallWhy = ScoutWhy = BarterWhy = AllyTradeWhy = FighterWhy = AllyDropWhy = RecallWhy = AllyCall = SiegeClock = "";
            DropMin = DropMax = 0;
            BarterN = BarterGetN = AllyN = AllyGetN = 1;
            SiegeId = BarterGive = BarterGet = AllyId = AllyGive = AllyGet = RunId = -1;
            MilOn = MilReady = false;                       // round MIL1
            MilRep = MilLevel = MilFrozen = MilCost = 0;
            MilCat = MilPick = -1;
            MilWhy = MilClocks = MilPending = "";
            ContractsOn = ContractReady = false;            // round MIL2
            ContractMine = 0;
            ContractWhy = "";
            MilContact = true;                              // round MILi
            MilVehicle = "";                                // round MIL3
            VehHas = false;                                 // round VS1
            VehLineup = "";
            MilReconReady = MilOwReady = false;             // round MIL4
            MilReconLine = MilOwLine = "";
            MilDroneReady = false;                          // round MIL5
            MilDroneLine = "";
            VehChangeDay = 0;
            VehPeriod = -1;
        }

        /// <summary>The view an answer carries (hint v=1), into this; false when the answer has none (a refusal).</summary>
        public bool Read(ScActionReply r)
        {
            if (r == null || string.IsNullOrEmpty(r.Hint)) return false;
            string[] parts = r.Hint.Split(';');
            bool any = false;
            foreach (string part in parts)
            {
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                string k = part.Substring(0, eq), v = ScActionsRadio.Unesc(part.Substring(eq + 1));
                if (k == "v") { any = v == "1"; if (any) Clear(); continue; }
                if (!any) continue;
                switch (k)
                {
                    case "on": Online = v == "1"; break;
                    case "dr": DropReady = v == "1"; break;
                    case "dw": DropWhy = v; break;
                    case "dn": DropMin = Num(v); break;
                    case "dx": DropMax = Num(v); break;
                    case "cr": CallReady = v == "1"; break;
                    case "cw": CallWhy = v; break;
                    case "sr": ScoutReady = v == "1"; break;
                    case "sw": ScoutWhy = v; break;
                    case "bg": BarterGive = Num(v, -1); break;
                    case "bt": BarterGet = Num(v, -1); break;
                    case "br": BarterReady = v == "1"; break;
                    case "bw": BarterWhy = v; break;
                    case "bn": BarterN = Num(v, 1); break;
                    case "bm": BarterGetN = Num(v, 1); break;
                    case "ai": AllyId = Num(v, -1); break;
                    case "ag": AllyGive = Num(v, -1); break;
                    case "at": AllyGet = Num(v, -1); break;
                    case "atr": AllyTradeReady = v == "1"; break;
                    case "atw": AllyTradeWhy = v; break;
                    case "afr": FighterReady = v == "1"; break;
                    case "afw": FighterWhy = v; break;
                    case "adr": AllyDropReady = v == "1"; break;
                    case "adw": AllyDropWhy = v; break;
                    case "ac": AllyCall = v; break;
                    case "an": AllyN = Num(v, 1); break;
                    case "am": AllyGetN = Num(v, 1); break;
                    case "si": SiegeId = Num(v, -1); break;
                    case "sc": SiegeClock = v; break;
                    case "sa": SiegeAcked = v == "1"; break;
                    case "ri": RunId = Num(v, -1); break;
                    case "rr": RecallReady = v == "1"; break;
                    case "rw": RecallWhy = v; break;
                    // round MIL1: the Military tab (ScActionsMilitary.View)
                    case "mo": MilOn = v == "1"; break;
                    case "mr": MilRep = Num(v); break;
                    case "mb": MilLevel = Num(v); break;          // round MIL2: the level (MIL1: the band)
                    case "mz": MilFrozen = Num(v); break;
                    case "mq": MilCat = Num(v, -1); break;
                    case "mp": MilPick = Num(v, -1); break;
                    case "mpr": MilReady = v == "1"; break;
                    case "mpw": MilWhy = v; break;
                    case "mpc": MilCost = Num(v); break;
                    case "mk": MilClocks = v; break;
                    case "mn": MilPending = v; break;
                    case "mc": MilContact = v == "1"; break;     // round MILi: GRANITE's contact
                    case "mv": MilVehicle = v; break;            // round MIL3: the vehicle answered
                    case "vl": VehLineup = v; VehHas = true; break;   // round VS1: the vehicle lineup
                    case "vd": VehChangeDay = Num(v); break;
                    case "vp": VehPeriod = Num(v, -1); break;
                    case "mrr": MilReconReady = v == "1"; break;      // round MIL4: recon and Overwatch
                    case "mor": MilOwReady = v == "1"; break;
                    case "mrl": MilReconLine = v; break;
                    case "mol": MilOwLine = v; break;
                    case "mdr": MilDroneReady = v == "1"; break;      // round MIL5: the drone strike
                    case "mdl": MilDroneLine = v; break;
                    // round MIL2: the contracts
                    case "ko": ContractsOn = v == "1"; break;
                    case "kr": ContractReady = v == "1"; break;
                    case "kw": ContractWhy = v; break;
                    case "km": ContractMine = Num(v); break;
                }
            }
            if (any) Has = true;
            return any;
        }

        private static int Num(string s, int def = 0)
        {
            int n;
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : def;
        }
    }

    /// <summary>
    /// Round MP5 (multiplayer, part R): the radio for every player - the radio window's acts as ScActions requests, and the view a
    /// client's window polls for what its copy of the registry lacks. The window (XUiC_ScRadio) asks on every machine; on the host
    /// and in single player each handler runs inline with the host's own player and its window shows the answer exactly as the
    /// old inline call did (the same tells, lines and sounds).
    ///
    /// Where the radio is: every op starts with mode, x, y, z - mode 0 at a radio station (round LC3: a land claim, the home's or a held
    /// outpost's; x, y, z: its position; the window's
    /// ScRadio.CurrentRadio), 1 over a handheld radio (the Radio tab; x, y, z unused). For a remote sender the server checks a
    /// station request against the world (such a claim there, the sender within StationReach of it, and for an act
    /// through it power there or at the home station: the host's window opens only with power) and notes it as
    /// theirs (ScRadio.NoteStationFor: ScRadio.Usable(who) then reads its power, as the host's window reads CurrentRadio); a
    /// handheld request is trusted (the bag is the client's own: co-op trust, as the audit allows) while HandheldRadioTab is on.
    /// A control that acts through the station is refused over a handheld while the home station is offline
    /// (scRadioRemoteOffline), as the window grays and refuses it. The host's own requests are its own window's: not checked
    /// again. Every verb re-checks its own rules (cooldowns, the stockpile, the ally, the siege) on the server.
    ///
    /// Ops (whole numbers; m x y z = the mode and the station above):
    ///   radio.view      m x y z, barter give, barter get, ally id, ally give, ally get, runner id   (quiet) the view: hints below
    ///   radio.drop      m x y z                     ScMilDrops.Request(CatStandard) since round MIL1 (the plane or GRANITE's crate)
    ///   radio.call      m x y z                     ScRadio.Call (a contact at the sender's gamestage)
    ///   radio.scout     m x y z, resource           ScScouting.Scout
    ///   radio.barter    m x y z, give, get          ScBarter.Trade (stockpile only)
    ///   radio.demand    m x y z, outpost id, pay 1/0   ScOutpostRisk.PayDemand / RefuseDemand (stockpile only)
    ///   radio.siege     m x y z, 1 on our way / 2 can't come, siege request id   ScEncSiege.OnOurWay / CantCome
    ///   radio.allytrade m x y z, enclave id, give, get   ScEncBarter.Trade (stockpile only)
    ///   radio.allycall  m x y z, enclave id, 0 fighter / 1 drop   ScEncCalls.Call (it comes to the sender)
    ///   radio.recall    m x y z, member id          ScRunners.Recall + ScRadioTalk.OnRecalled ("Copy that." to the sender)
    ///   radio.mil.drop  m x y z, category, pick      ScMilDrops.Request (round MIL1: ScActionsMilitary; round MIL3: string 0 the vehicle)
    /// A pick that changed on the server since the client saw it (another siege, another demand) answers the verb's own "gone"
    /// words or scActionChanged, never the other one's act.
    /// The view's hints (values %-escaped: Esc): v=1; on (home station); dr/dw, dn/dx (drop ready, why, the sandbox days);
    /// cr/cw (call); sr/sw (scout); bg/bt the barter pair answered, br/bw, bn/bm (terms); ai/ag/at the ally pick answered,
    /// atr/atw (trade), afr/afw (fighter), adr/adw (drop), ac (the call that is on), an/am (terms); si (open siege id, -1),
    /// sc (its clock), sa (answered "on our way"); ri the runner answered, rr/rw (recall). Round MIL1 (ScActionsMilitary.View, for
    /// the category and pick in ints 10 and 11): mo (GRANITE on), mr/mb/mz (reputation, band, freeze hours), mq/mp (the category
    /// and pick answered), mpr/mpw/mpc (the pick ready, why, cost), mk (the clocks line), mn (the drops on their way); round MIL3:
    /// mv (the vehicle answered: the view's string 0, a vehicle placeable's item name); round VS1 (the Vehicle category only): vl,
    /// vd, vp (the vehicle lineup, the day it changes, its period: ScMilLineup).
    /// Nothing here moves an item: every trade is the stockpile's (MP3's no-loss rules have nothing to hold).
    /// Round IN3 (decision 9, InfluenceRadio on by default): radio.drop (100), radio.scout (25) and radio.allycall (a fighter 50, a supply
    /// drop 50) cost the sender Influence - checked once the act's own rules pass (a cooldown still answers with its own words), refused
    /// with the shortfall before the act, charged only when it was made (ScInfluenceSpend.RadioAfford / RadioCharge). The console's
    /// sc scout and sc enclave call stay free.
    /// </summary>
    public static class ScActionsRadio
    {
        public const string OpView = "radio.view", OpDrop = "radio.drop", OpCall = "radio.call", OpScout = "radio.scout", OpBarter = "radio.barter",
                            OpDemand = "radio.demand", OpSiege = "radio.siege", OpAllyTrade = "radio.allytrade", OpAllyCall = "radio.allycall",
                            OpRecall = "radio.recall";
        public const int ModeStation = 0, ModeHandheld = 1;
        /// <summary>A remote player at a radio station acts within this many meters (3D) of its block - a little more than a block's reach, for lag.</summary>
        public const float StationReach = 10f;

        // ------------------------------------------------------------------ the radio a request names ----

        /// <summary>
        /// The radio a request names (args 0..3), checked for a remote sender and noted as theirs (ScRadio.NoteStationFor).
        /// stationControl: the control acts through the station (refused over a handheld with the home station offline). False:
        /// refused, the reply set.
        /// </summary>
        internal static bool Radio(EntityPlayer sender, ScActionArgs args, bool stationControl, ScActionReply reply)     // round MIL1: internal (ScActionsMilitary)
        {
            bool handheld = args.Int(0, ModeStation) == ModeHandheld;
            if (!(sender is EntityPlayerLocal))
            {
                if (handheld)
                {
                    // the bag is the client's own (its window closes when the radio leaves it): trusted, while the server has the tab on
                    if (!ScConfig.HandheldRadioTab) { reply.Fail("scRadioTooFar"); return false; }
                    ScRadio.NoteStationFor(sender, null);
                }
                else
                {
                    Vector3i pos = args.Pos(1);
                    string why = WhyNotStation(sender, pos);
                    if (why != null) { reply.Fail(why); return false; }
                    ScRadio.NoteStationFor(sender, pos);
                    // a powered station (theirs, or the home one): the host's window opens only with power - a client's act
                    // through the station is refused once it has none (the view grays those buttons: View)
                    if (stationControl && !ScRadio.Usable(sender)) { reply.Fail(Localization.Get("scRadioNoPower")); return false; }
                }
            }
            if (handheld && stationControl && !ScRadio.Online()) { reply.Fail("scRadioRemoteOffline"); return false; }
            return true;
        }

        /// <summary>
        /// Round MIL5: Radio for a station control used after the window closed (the drone strike's aiming): the host's own player, whom
        /// Radio takes at their word - their window was open at the radio - is asked for the radio as a joined player is, and for the
        /// handheld in their bag.
        /// </summary>
        internal static bool RadioLater(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            if (!Radio(sender, args, true, reply)) return false;
            if (!(sender is EntityPlayerLocal)) return true;
            string why = null;
            if (args.Int(0, ModeStation) == ModeHandheld) { if (!ScHandheld.Carries(sender)) why = "scMilAimNoHandheld"; }
            else
            {
                why = WhyNotStation(sender, args.Pos(1));
                if (why == null && !ScRadio.Online() && !ScRadio.IsPoweredAt(ScCommunity.World, args.Pos(1))) why = "scRadioNoPower";
            }
            if (why == null) return true;
            reply.Fail(why);
            return false;
        }

        /// <summary>WhyNotStation's "too far" (a key).</summary>
        internal const string TooFar = "scRadioTooFar";

        /// <summary>A sender's station: a claim of their community's (its home's or a held outpost's) at pos, within StationReach of them; null when it is, else the refusal's key.</summary>
        private static string WhyNotStation(EntityPlayer sender, Vector3i pos)
        {
            World w = ScCommunity.World;
            if (w == null || sender == null) return "scActionNotReady";
            Vector3 c = new Vector3(pos.x + 0.5f, pos.y + 0.5f, pos.z + 0.5f);
            if (Vector3.Distance(sender.position, c) > StationReach) return TooFar;      // first: far away its chunk may not be loaded
            Vector3i claim;
            if (!ScClaimPower.ClaimAt(w, pos, out claim) || claim != pos) return "scRadioGone";
            if (ScGates.OutsiderAt(pos, sender)) return "scGateNotYourStation";     // round MP6 (part G): another community's station (decision 3)
            return ScClaimPower.IsStation(pos) ? null : "scRadioGone";              // a claim that is neither the home nor an outpost any more
        }

        private static bool ResourceArg(ScActionArgs args, int i, int count, out Resource r)
        {
            int n = args.Int(i, -1);
            r = (Resource)Math.Max(0, n);
            return n >= 0 && n < count;
        }

        // ------------------------------------------------------------------ the view ----

        /// <summary>radio.view: what a client's window needs and its copy lacks (ScRadioView), for the picks it names.</summary>
        [ScAction(OpView, ScActionAccess.Community, Quiet = true)]
        private static void View(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            if (!Radio(sender, args, false, reply)) return;
            string why;
            reply.Done();
            reply.SetHint("v", 1);
            reply.SetHint("on", ScRadio.Online() ? 1 : 0);
            // a remote player at a station that lost its power (and no home station with it): the drop and the call gray as the
            // acts are refused (Radio); the rest say so through their own Usable(who)
            bool powered = sender is EntityPlayerLocal || args.Int(0, ModeStation) == ModeHandheld || ScRadio.Usable(sender);
            string noPower = Localization.Get("scRadioNoPower");
            bool ok = ScRadio.CanDrop(out why) && powered;
            Put(reply, "dr", ok, "dw", ok ? "" : powered ? ScRadio.DropWhy(why) : noPower);
            reply.SetHint("dn", ScRadio.DropMinDays());
            reply.SetHint("dx", ScRadio.DropMaxDays());
            ok = ScRadio.CanCall(out why) && powered;
            Put(reply, "cr", ok, "cw", ok ? "" : powered ? ScRadio.CallWhy(why) : noPower);
            ok = ScScouting.CanScout(out why, sender);
            Put(reply, "sr", ok, "sw", why);
            Resource give, get;
            if (ResourceArg(args, 4, ScNames.ResourceCount, out give) && ResourceArg(args, 5, ScNames.ResourceCount, out get))
            {
                reply.SetHint("bg", (int)give);
                reply.SetHint("bt", (int)get);
                ok = ScBarter.CanTrade(give, get, out why, sender);
                Put(reply, "br", ok, "bw", why);
            }
            ScLifeSkills.Terms radio = ScLifeSkills.RadioBarter();
            reply.SetHint("bn", radio.Give);
            reply.SetHint("bm", radio.Get);
            int allyId = args.Int(6, -1);
            Enclave e = allyId >= 0 ? ScEnclaves.ById(allyId) : null;
            reply.SetHint("ai", allyId);
            if (ResourceArg(args, 7, ScNames.ResourceCount, out give) && ResourceArg(args, 8, ScNames.ResourceCount, out get))
            {
                reply.SetHint("ag", (int)give);
                reply.SetHint("at", (int)get);
                ok = ScEncBarter.CanTrade(e, give, get, out why, sender);
                Put(reply, "atr", ok, "atw", why);
            }
            ok = ScEncCalls.CanCall(e, ScEncCalls.Fighter, false, out why, sender);
            Put(reply, "afr", ok, "afw", why);
            ok = ScEncCalls.CanCall(e, ScEncCalls.Drop, false, out why, sender);
            Put(reply, "adr", ok, "adw", why);
            reply.SetHint("ac", Esc(ScEncCalls.StateText(e)));
            ScLifeSkills.Terms ally = ScLifeSkills.AllyBarter();
            reply.SetHint("an", ally.Give);
            reply.SetHint("am", ally.Get);
            EnclaveRequest siege = ScEncSiege.Open;
            reply.SetHint("si", siege != null ? siege.Id : -1);
            reply.SetHint("sc", Esc(ScEncSiege.Countdown(siege)));
            reply.SetHint("sa", ScEncSiege.Acknowledged(siege) ? 1 : 0);
            int runId = args.Int(9, -1);
            reply.SetHint("ri", runId);
            ok = ScRadioTalk.CanRecall(ScGates.OwnMember(runId), out why);      // round MP6 (part G): the sender's community's runner only
            Put(reply, "rr", ok, "rw", why);
            ScActionsMilitary.View(sender, args, reply, powered);     // round MIL1: the Military tab (the category and pick in ints 10 and 11)
        }

        internal static void Put(ScActionReply reply, string readyKey, bool ready, string whyKey, string why)     // round MIL1: internal (ScActionsMilitary)
        {
            reply.SetHint(readyKey, ready ? 1 : 0);
            if (!ready && !string.IsNullOrEmpty(why)) reply.SetHint(whyKey, Esc(why));
        }

        /// <summary>A hint value with '%', ';' and '=' escaped (a reason is free text).</summary>
        public static string Esc(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (s.IndexOf('%') < 0 && s.IndexOf(';') < 0 && s.IndexOf('=') < 0) return s;
            return s.Replace("%", "%25").Replace(";", "%3B").Replace("=", "%3D");
        }

        public static string Unesc(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf('%') < 0) return s ?? "";
            return s.Replace("%3B", ";").Replace("%3D", "=").Replace("%25", "%");
        }

        // ------------------------------------------------------------------ the acts ----

        /// <summary>
        /// radio.drop: the radio's air drop op from before round MIL1. No protocol-34 window sends it (the Military tab sends
        /// radio.mil.drop); kept so the op still answers. The MIL1 review's L2: it goes the way GRANITE's standard drop goes - the
        /// freeze, the plane or the aimed crate by the band. With GRANITE off it is the plane as before (Request's ByPlane).
        /// </summary>
        [ScAction(OpDrop)]
        private static void Drop(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            if (!Radio(sender, args, true, reply)) return;
            ScMilDrops.Request(sender, ScMilDrops.CatStandard, 0, null, reply);
        }

        /// <summary>radio.call: reach out for a survivor (a contact). Call tells the sender either way.</summary>
        [ScAction(OpCall)]
        private static void Call(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            if (!Radio(sender, args, true, reply)) return;
            if (ScRadio.Call(sender)) reply.Done();
            else reply.Fail("", "");
        }

        /// <summary>radio.scout: the chatter about one resource. The answer's text is Scout's words (the window shows and tells them).</summary>
        [ScAction(OpScout)]
        private static void Scout(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            if (!Radio(sender, args, true, reply)) return;
            Resource r;
            if (!ResourceArg(args, 4, ScNames.ResourceCount, out r)) { reply.Fail(Localization.Get("scScoutClassicOnly")); return; }
            // round IN3 (decision 9): scouting costs Influence - checked once its own rules pass, charged only when it was made. Round IN3
            // (review m1, the user's decision): and only when it marked a site - nothing found uses the day's scouting but costs nothing
            string msg, why;
            int found;
            if ((int)r < ScNames.ClassicCount && ScScouting.CanScout(out why, sender) && !ScInfluenceSpend.RadioAfford(sender, ScInfluenceSpend.RadioScout, reply)) return;
            if (ScScouting.Scout(r, sender, out msg, out found))
            {
                ScInfluenceSpend.ScoutCharge(sender, found);
                reply.Done(msg ?? "");
            }
            else reply.Fail(msg ?? "");
        }

        /// <summary>radio.barter: the radio's barter (stockpile only). The answer's text is Trade's words.</summary>
        [ScAction(OpBarter)]
        private static void Barter(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            if (!Radio(sender, args, true, reply)) return;
            Resource give, get;
            if (!ResourceArg(args, 4, ScNames.ResourceCount, out give) || !ResourceArg(args, 5, ScNames.ResourceCount, out get))
            {
                reply.Fail(Localization.Get("scBarterNoLuxury"));
                return;
            }
            string msg;
            if (ScBarter.Trade(give, get, sender, out msg)) reply.Done(msg ?? "");
            else reply.Fail(msg ?? "");
        }

        /// <summary>
        /// radio.demand: pay or refuse the raiders' demand on an outpost (stockpile only) - the first one asking, as the window
        /// shows it; the outpost id is the one the client saw (another one now: scActionChanged). A refusal's failure is silent,
        /// as the window's was.
        /// </summary>
        [ScAction(OpDemand)]
        private static void Demand(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            if (!Radio(sender, args, true, reply)) return;
            bool pay = args.Int(5, 1) != 0;
            Outpost d = ScOutpostRisk.FirstDemand();
            int seen = args.Int(4, -1);
            if (d != null && seen >= 0 && d.Id != seen) { reply.Fail("scActionChanged"); return; }
            string msg;
            // round MP5 (merge): PayDemand / RefuseDemand take any player (part O), so a client's refusal starts the raid with its
            // radio call told to the community and the raiders' answer, as the host's does
            if (pay)
            {
                if (ScOutpostRisk.PayDemand(d, sender, out msg)) reply.Done(msg ?? "");
                else reply.Fail(msg ?? "");
                return;
            }
            if (ScOutpostRisk.RefuseDemand(d, sender, out msg)) reply.Done(msg ?? "");
            else reply.Fail(msg ?? "", "");
        }

        /// <summary>
        /// radio.siege: a called siege answered - 1 "On our way" (their thanks; OnOurWay tells the sender), 2 "We can't come" (the
        /// siege is lost; the window asked twice). The id is the siege the client saw (another one, or none: the verb's own "That
        /// call is over.").
        /// </summary>
        [ScAction(OpSiege)]
        private static void Siege(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            if (!Radio(sender, args, true, reply)) return;
            EnclaveRequest open = ScEncSiege.Open;
            if (open == null || open.Id != args.Int(5, -1)) { reply.Fail(Localization.Get("scRadioSiegeGone")); return; }
            string msg;
            bool ok = args.Int(4, 1) == 2 ? ScEncSiege.CantCome(sender, out msg) : ScEncSiege.OnOurWay(sender, out msg);
            if (ok) reply.Done(msg ?? "");
            else reply.Fail(msg ?? "");
        }

        /// <summary>radio.allytrade: the barter with an ally (stockpile only). The answer's text is Trade's words.</summary>
        [ScAction(OpAllyTrade)]
        private static void AllyTrade(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            if (!Radio(sender, args, true, reply)) return;
            int id = args.Int(4, -1);
            Enclave e = id >= 0 ? ScEnclaves.ById(id) : null;
            Resource give, get;
            if (!ResourceArg(args, 5, ScNames.ResourceCount, out give) || !ResourceArg(args, 6, ScNames.ResourceCount, out get))
            {
                reply.Fail(Localization.Get("scBarterNoLuxury"));
                return;
            }
            string msg;
            if (ScEncBarter.Trade(e, give, get, sender, out msg)) reply.Done(msg ?? "");
            else reply.Fail(msg ?? "");
        }

        /// <summary>radio.allycall: a fighter (0) or a supply drop (1) from an ally - it comes to the sender. Made: Call told them (no words here); refused: why.</summary>
        [ScAction(OpAllyCall)]
        private static void AllyCall(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            if (!Radio(sender, args, true, reply)) return;
            int id = args.Int(4, -1);
            Enclave e = id >= 0 ? ScEnclaves.ById(id) : null;
            string kind = args.Int(5, 0) == 1 ? ScEncCalls.Drop : ScEncCalls.Fighter;
            // round IN3 (decision 9): an ally's fighter or supply drop costs Influence - checked once the call's own rules pass, charged
            // when the ally answers. Round IN3 (review M1): the charge is recorded on the pending call and given back if the call falls
            // through before it arrives (ScEncCalls.Cancel / Fail: ScInfluenceSpend.RefundCall)
            string cost = kind == ScEncCalls.Drop ? ScInfluenceSpend.RadioAllyDrop : ScInfluenceSpend.RadioFighter;
            string msg, why;
            if (ScEncCalls.CanCall(e, kind, false, out why, sender) && !ScInfluenceSpend.RadioAfford(sender, cost, reply)) return;
            if (ScEncCalls.Call(e, kind, sender, false, false, out msg))
            {
                int charged = ScInfluenceSpend.RadioCharge(sender, cost, e != null ? e.Name ?? "" : "");
                ScInfluenceSpend.NoteCallCharge(e, sender, charged);
                reply.Done();
            }
            else reply.Fail(msg ?? "");
        }

        /// <summary>
        /// radio.recall: a runner told to come home over the radio (decision 6) - no station needed (radio to radio). Their answer
        /// "Copy that." goes to the sender's radio (ScRadioTalk.OnRecalled).
        /// </summary>
        [ScAction(OpRecall)]
        private static void Recall(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            if (!Radio(sender, args, false, reply)) return;
            Member m = ScGates.OwnMember(args.Int(4, -1));          // round MP6 (part G): the sender's community's only
            string why;
            if (!ScRadioTalk.CanRecall(m, out why)) { reply.Fail(why ?? ""); return; }
            string err;
            if (!ScRunners.Recall(m, sender, out err)) { reply.Fail(Localization.Get(err ?? "scInternal")); return; }
            ScRadioTalk.OnRecalled(m, sender);
            ScRegistry.SaveAtomic();
            ScLog.Out(m.Name + " was called home over the radio" + (args.Int(0, ModeStation) == ModeHandheld ? " (handheld)" : "")
                      + (sender is EntityPlayerLocal ? "" : " by " + sender.PlayerDisplayName));
            reply.Done(string.Format(Localization.Get("scRunRecalled"), m.Name));
        }
    }
}
