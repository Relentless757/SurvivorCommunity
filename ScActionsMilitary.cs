namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL1: the radio's Military tab as ScActions requests (the military design, section 4) - GRANITE's drops, and the tab's
    /// part of the radio's view. Like every radio op the ints start with mode, x, y, z (ScActionsRadio.Radio checks the radio
    /// they name; the drop acts through the station, so over a handheld radio it needs the home station's power).
    ///   radio.mil.drop  m x y z, category (ScMilDrops.Cat*), pick (a supply drop's resource number; 0 for the standard drop;
    ///                   round MIL3: a weapon drop's tier, 1-3; a vehicle drop's vehicle tier), string 0 (round MIL3: a vehicle drop's
    ///                   placeable item name - the server checks it against its own list, ScMilVehicles, and takes the tier from it)
    ///                   ScMilDrops.Request: the standard drop by vanilla's plane while Unknown (radio.drop's own checks and charge),
    ///                   else an aimed crate - refused with the server's words, or Done with them (the call made)
    ///   radio.view      (extended) ints 10 and 11: the category and pick the client's tab shows (round MIL3: string 0 the vehicle)
    ///                   - View's hints below
    ///   radio.mil.contract  (round MIL2) m x y z, slot (1-4), action (ScMilContracts.ActAccept 1, ActAbandon 2, ActJournal 3: the
    ///                   journal quest removed - no radio checked), the contract's id (the row the client saw: another one there now
    ///                   is refused). Not a station control: a handheld radio takes and gives up contracts with the home station off
    ///   radio.mil.recon (round MIL4) m x y z - ScMilRecon.Request: the recon flyover over the sender (a station control)
    ///   radio.mil.overwatch (round MIL4) m x y z - ScMilOverwatch.Request: the Overwatch soldier for the sender (a station control)
    ///   radio.mil.drone (round MIL5) m x y z, the column's x, z - ScMilDrone.Request: the drone strike on the spot the sender aims at
    ///                   (a station control; Owner: SharedOwnerOnly applies). A target position only - every refusal and the
    ///                   danger-close second click are the server's. The answer's hint aim= (ScDroneAim): 1 or 2, they go on aiming
    ///   radio.mil.drone.aim   m x y z - ScMilDrone.Ready: the radio's button - may they start aiming (nothing charged, nothing sent)
    ///   radio.mil.drone.look  m x y z, the column's x, z - ScMilDrone.Look: would that spot be refused now (the ring's color; quiet)
    /// All ride NetPackageScAction / NetPackageScResult (protocol 35 since round MIL2: the board is new
    /// registry data and the op is new; 38 since round MIL3: the drop's and the view's string, hint mv, the new call kinds;
    /// 39 since round VS1: the view's vehicle lineup, hints vl, vd and vp, and the server's lineup check on a vehicle drop;
    /// 40 since round MIL4: the recon and Overwatch ops, hints mrr, mrl, mor and mol, the synced cvars sc_recon and sc_milow;
    /// 41 since round MIL5: the three drone ops, hints mdr and mdl, and one new package, NetPackageScSound: the missile's sound).
    /// </summary>
    public static class ScActionsMilitary
    {
        public const string OpDrop = "radio.mil.drop";
        public const string OpContract = "radio.mil.contract";
        public const string OpRecon = "radio.mil.recon";             // round MIL4
        public const string OpOverwatch = "radio.mil.overwatch";
        public const string OpDrone = "radio.mil.drone";             // round MIL5
        public const string OpDroneAim = "radio.mil.drone.aim";
        public const string OpDroneLook = "radio.mil.drone.look";

        /// <summary>radio.mil.drop: GRANITE's drop for the sender (it lands by them), paid by them.</summary>
        [ScAction(OpDrop)]
        private static void Drop(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            if (!ScActionsRadio.Radio(sender, args, true, reply)) return;
            ScMilDrops.Request(sender, args.Int(4, -1), args.Int(5, 0), args.Str(0, ""), reply);     // round MIL3: string 0, the vehicle
        }

        /// <summary>Round MIL4: radio.mil.recon - GRANITE's recon flyover over the sender, paid by them.</summary>
        [ScAction(OpRecon)]
        private static void Recon(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            if (!ScActionsRadio.Radio(sender, args, true, reply)) return;
            ScMilRecon.Request(sender, reply);
        }

        /// <summary>Round MIL4: radio.mil.overwatch - GRANITE's Overwatch soldier for the sender, paid by them.</summary>
        [ScAction(OpOverwatch)]
        private static void Overwatch(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            if (!ScActionsRadio.Radio(sender, args, true, reply)) return;
            ScMilOverwatch.Request(sender, reply);
        }

        /// <summary>
        /// Round MIL5: radio.mil.drone - GRANITE's drone strike on the column the sender aims at (ints 4 and 5: x, z; its height is the
        /// server's to find: the missile goes off on what it meets from the sky), paid by them. A destructive act: Owner. The radio is
        /// checked again here, the window being closed since: a station out of reach is no reason to stop aiming (they can step back).
        /// </summary>
        [ScAction(OpDrone, ScActionAccess.Owner)]
        private static void Drone(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            if (ScActionsRadio.RadioLater(sender, args, reply)) ScMilDrone.Request(sender, args.Int(4, 0), args.Int(5, 0), reply);
            else if (reply.Message == ScActionsRadio.TooFar) reply.SetHint(ScDroneAim.Hint, ScDroneAim.AimOn);
        }

        /// <summary>Round MIL5: radio.mil.drone.aim - the radio's Drone strike button: whether the sender may start aiming.</summary>
        [ScAction(OpDroneAim, ScActionAccess.Owner)]
        private static void DroneAim(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            if (!ScActionsRadio.Radio(sender, args, true, reply)) return;
            ScMilDrone.Ready(sender, reply);
        }

        /// <summary>Round MIL5: radio.mil.drone.look - whether a strike on this column (ints 4 and 5) would be refused now.</summary>
        [ScAction(OpDroneLook, ScActionAccess.Owner, Quiet = true)]
        private static void DroneLook(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            if (ScActionsRadio.RadioLater(sender, args, reply)) ScMilDrone.Look(sender, args.Int(4, 0), args.Int(5, 0), reply);
        }

        /// <summary>
        /// Round MIL2: radio.mil.contract - take a slot's contract, or give up the sender's own (at the radio, or from the journal).
        /// Ints 4 the slot, 5 the action (1 accept, 2 abandon, 3 the journal's abandon), 6 the contract id, 7 (the journal's) the
        /// contract's community: ids are per community (the review's LOW-2); the radio's acts are on the board the tab shows.
        /// </summary>
        [ScAction(OpContract)]
        private static void Contract(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            int action = args.Int(5, 0);
            if (action != ScMilContracts.ActJournal && !ScActionsRadio.Radio(sender, args, false, reply)) return;
            ScMilContracts.Act(sender, args.Int(4, 0), action, args.Int(6, 0), args.Int(7, -1), reply);
        }

        /// <summary>
        /// radio.view's military hints for the category and pick in ints 10 and 11 (the client's tab; none sent: the standard drop):
        /// mo (GRANITE on), mr (reputation), mb (round MIL2: the level, 1-based; MIL1: the band), mz (freeze hours), mq/mp (what was
        /// answered), mpr/mpw/mpc (the pick ready, why not, cost), mk (the clocks line), mn (the drops on their way); round MIL2: ko
        /// (contracts on), kr/kw (a contract can be taken now, why not), km (a mask of the slots the sender holds: bit slot-1);
        /// round MILi: mc (GRANITE's contact made: 0 while the military intro is not done - the tab says nobody answers yet); round
        /// MIL3: mv (the vehicle answered, the view's string 0 - its readiness and cost are that vehicle's, by the server's list);
        /// round VS1, for the Vehicle category only: vl (the vehicle lineup, ScMilLineup.Encode: the server's roll, which the client
        /// shows whatever its own list says), vd (the day it changes) and vp (its period: a new one is a new lineup); round MIL4: mrr
        /// and mor (the recon flyover and the Overwatch soldier can be called now) with mrl and mol, their Support lines (the server's
        /// words: on, why not, or the offer - ScMilRecon.Line, ScMilOverwatch.Line); round MIL5: mdr and mdl, the drone strike's the
        /// same way (ScMilDrone.Line).
        /// powered: the station the sender acts through has power (the drop grays with scRadioNoPower otherwise, as radio.drop's).
        /// </summary>
        internal static void View(EntityPlayer sender, ScActionArgs args, ScActionReply reply, bool powered)
        {
            int cat = args.Int(10, ScMilDrops.CatStandard), pick = args.Int(11, 0);
            if (cat < 0 || cat >= ScMilDrops.CatCount) cat = ScMilDrops.CatStandard;
            string item = cat == ScMilDrops.CatVehicle ? args.Str(0, "") : "";      // round MIL3
            int rep = ScMilitary.Rep();
            reply.SetHint("mo", ScConfig.Military ? 1 : 0);
            reply.SetHint("mc", ScMilIntro.Contacted() ? 1 : 0);              // round MILi
            reply.SetHint("mr", rep);
            reply.SetHint("mb", ScMilitary.LevelOf(rep));
            reply.SetHint("mz", ScMilitary.FrozenHours());
            reply.SetHint("mq", cat);
            reply.SetHint("mp", pick);
            if (item.Length > 0) reply.SetHint("mv", ScActionsRadio.Esc(item));
            string why = ScMilDrops.WhyNot(cat, pick, item);
            bool ok = why == null && powered;
            ScActionsRadio.Put(reply, "mpr", ok, "mpw", ok ? "" : powered ? why : Localization.Get("scRadioNoPower"));
            reply.SetHint("mpc", ScMilDrops.Cost(cat, pick, item));
            reply.SetHint("mk", ScActionsRadio.Esc(ScMilDrops.ClocksText()));
            string pending = ScMilDrops.PendingText();
            if (pending.Length > 0) reply.SetHint("mn", ScActionsRadio.Esc(pending));
            reply.SetHint("ko", ScMilContracts.On ? 1 : 0);                     // round MIL2: the contracts
            string kw = ScMilContracts.WhyNotHere();
            ScActionsRadio.Put(reply, "kr", kw == null, "kw", kw ?? "");
            reply.SetHint("km", ScMilContracts.MineMask(sender));
            bool rr, orr;                                                       // round MIL4: recon and Overwatch
            string rl = Support(ScMilRecon.Line(sender, out rr), "scMilSupportRecon", ref rr, powered);
            string ol = Support(ScMilOverwatch.Line(sender, out orr), "scMilSupportOverwatch", ref orr, powered);
            reply.SetHint("mrr", rr ? 1 : 0);
            reply.SetHint("mor", orr ? 1 : 0);
            if (rl.Length > 0) reply.SetHint("mrl", ScActionsRadio.Esc(rl));
            if (ol.Length > 0) reply.SetHint("mol", ScActionsRadio.Esc(ol));
            bool dr;                                                            // round MIL5: the drone strike
            string dl = Support(ScMilDrone.Line(sender, out dr), "scMilSupportDrone", ref dr, powered);
            reply.SetHint("mdr", dr ? 1 : 0);
            if (dl.Length > 0) reply.SetHint("mdl", ScActionsRadio.Esc(dl));
            if (cat == ScMilDrops.CatVehicle)                                   // round VS1: the vehicle lineup (the Select Vehicle window)
            {
                reply.SetHint("vl", ScActionsRadio.Esc(ScMilLineup.Encode(ScMilLineup.Current())));
                reply.SetHint("vd", ScMilLineup.ChangeDay());
                reply.SetHint("vp", ScMilLineup.Period());
            }
        }

        /// <summary>Round MIL4: a Support line ready to call, but the station has no power - not ready, and the line says why.</summary>
        private static string Support(string line, string labelKey, ref bool ready, bool powered)
        {
            if (!ready || powered) return line ?? "";
            ready = false;
            return string.Format(Localization.Get("scMilSupportWhy"), Localization.Get(labelKey), Localization.Get("scRadioNoPower"));
        }
    }
}
