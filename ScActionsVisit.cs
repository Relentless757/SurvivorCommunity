namespace SurvivorCommunity
{
    /// <summary>
    /// Round FV2 (2026-12-11): the home visit's requests (DialogOpsVisit's actions; inline on the host, NetPackageScAction from a
    /// client). Each runs on the server in the sender's community's scope, for a body in the sender's talking reach
    /// (ScActionsMembers.TalkNpc), and sends a remote sender fresh talk facts before the answer (ScTalkContext.SendFactsAfter: the
    /// reliable channel keeps the order), so the open talk's rows read the new stage when the reply arrives. A refusal of a row
    /// that should not have shown is silent; the facts that follow put the rows right.
    ///   visit.start   (npc)          "Come with me. I'll show you." - Met to Visiting (ScVisit.Start)
    ///   escort.start  (npc)          "Change of plans - come with me." - a visitor nobody leads comes along again
    ///   escort.stop   (npc)          "Wait here. I'll handle it myself." and Voice Control's spoken dismiss - her leader only
    ///   visit.verdict (npc, code)    "So, what do you think?" / "Take another look." - the verdict the row showed (ScVisit.Judge)
    /// </summary>
    public static class ScActionsVisit
    {
        private static Prospect Own(EntityAlive npc)
        {
            return npc != null ? ScRegistry.OwnProspect(npc.entityId) : null;
        }

        [ScAction("visit.start", ScActionAccess.Community)]
        private static void VisitStart(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            EntityAlive npc = ScActionsMembers.TalkNpc(sender, args.Int(0, -1));
            Prospect p = Own(npc);
            string why;
            if (p == null || !ScCommunity.CanRecruit(npc, sender, out why, false, true)) { ScTalkContext.SendFactsAfter(sender, npc); reply.Fail(""); return; }
            bool full;
            string refused = ScVisit.Start(p, npc, sender, out full);
            ScTalkContext.SendFactsAfter(sender, npc);
            if (refused != null) { reply.Fail(refused); return; }
            if (full) reply.Done(ScActionsMembers.Fmt("scEscortPartyFull", p.Name));
            else reply.Done();
        }

        [ScAction("escort.start", ScActionAccess.Community)]
        private static void EscortStart(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            EntityAlive npc = ScActionsMembers.TalkNpc(sender, args.Int(0, -1));
            Prospect p = Own(npc);
            string why;
            if (p == null || !ScCommunity.CanRecruit(npc, sender, out why, false, true)) { ScTalkContext.SendFactsAfter(sender, npc); reply.Fail(""); return; }
            bool full;
            string refused = ScVisit.Resume(p, npc, sender, out full);
            ScTalkContext.SendFactsAfter(sender, npc);
            if (refused != null) { reply.Fail(refused); return; }
            if (full) reply.Done(ScActionsMembers.Fmt("scEscortPartyFull", p.Name));
            else reply.Done();
        }

        [ScAction("escort.stop", ScActionAccess.Community)]
        private static void EscortStop(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            EntityAlive npc = ScActionsMembers.TalkNpc(sender, args.Int(0, -1));
            Prospect p = Own(npc);
            bool ok = p != null && ScVisit.StopBy(p, npc, sender, sender != null ? sender.PlayerDisplayName + " asked her to wait" : "asked to wait");
            ScTalkContext.SendFactsAfter(sender, npc);
            if (ok) reply.Done();
            else reply.Fail("");
        }

        [ScAction("visit.verdict", ScActionAccess.Community)]
        private static void VisitVerdict(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            EntityAlive npc = ScActionsMembers.TalkNpc(sender, args.Int(0, -1));
            Prospect p = Own(npc);
            string why;
            // the roster's room is the verdict's own (scVerdictNoRoom_text), never a refusal of the question
            bool ok = p != null && ScCommunity.CanRecruit(npc, sender, out why, false, true) && ScVisit.Judge(p, npc, sender, args.Int(1, 0));
            ScTalkContext.SendFactsAfter(sender, npc);
            if (ok) reply.Done();
            else reply.Fail("");
        }
    }
}
