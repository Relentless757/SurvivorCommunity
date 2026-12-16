namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL1: the radio's Military tab as ScActions requests (the military design, section 4) - GRANITE's drops, and the tab's
    /// part of the radio's view. Like every radio op the ints start with mode, x, y, z (ScActionsRadio.Radio checks the radio
    /// they name; the drop acts through the station, so over a handheld radio it needs the home station's power).
    ///   radio.mil.drop  m x y z, category (ScMilDrops.Cat*), pick (a supply drop's resource number; 0 for the standard drop)
    ///                   ScMilDrops.Request: the standard drop by vanilla's plane while Unknown (radio.drop's own checks and charge),
    ///                   else an aimed crate - refused with the server's words, or Done with them (the call made)
    ///   radio.view      (extended) ints 10 and 11: the category and pick the client's tab shows - View's hints below
    /// No new NetPackage: both ride NetPackageScAction / NetPackageScResult (protocol 34).
    /// </summary>
    public static class ScActionsMilitary
    {
        public const string OpDrop = "radio.mil.drop";

        /// <summary>radio.mil.drop: GRANITE's drop for the sender (it lands by them), paid by them.</summary>
        [ScAction(OpDrop)]
        private static void Drop(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            if (!ScActionsRadio.Radio(sender, args, true, reply)) return;
            ScMilDrops.Request(sender, args.Int(4, -1), args.Int(5, 0), reply);
        }

        /// <summary>
        /// radio.view's military hints for the category and pick in ints 10 and 11 (the client's tab; none sent: the standard drop):
        /// mo (GRANITE on), mr (reputation), mb (band), mz (freeze hours), mq/mp (what was answered), mpr/mpw/mpc (the pick ready,
        /// why not, cost), mk (the clocks line), mn (the drops on their way). powered: the station the sender acts through has power
        /// (the drop grays with scRadioNoPower otherwise, as radio.drop's).
        /// </summary>
        internal static void View(EntityPlayer sender, ScActionArgs args, ScActionReply reply, bool powered)
        {
            int cat = args.Int(10, ScMilDrops.CatStandard), pick = args.Int(11, 0);
            if (cat < 0 || cat >= ScMilDrops.CatCount) cat = ScMilDrops.CatStandard;
            int rep = ScMilitary.Rep();
            reply.SetHint("mo", ScConfig.Military ? 1 : 0);
            reply.SetHint("mr", rep);
            reply.SetHint("mb", (int)ScMilitary.BandOf(rep));
            reply.SetHint("mz", ScMilitary.FrozenHours());
            reply.SetHint("mq", cat);
            reply.SetHint("mp", pick);
            string why = ScMilDrops.WhyNot(cat, pick);
            bool ok = why == null && powered;
            ScActionsRadio.Put(reply, "mpr", ok, "mpw", ok ? "" : powered ? why : Localization.Get("scRadioNoPower"));
            reply.SetHint("mpc", ScMilDrops.Cost(cat, pick));
            reply.SetHint("mk", ScActionsRadio.Esc(ScMilDrops.ClocksText()));
            string pending = ScMilDrops.PendingText();
            if (pending.Length > 0) reply.SetHint("mn", ScActionsRadio.Esc(pending));
        }
    }
}
