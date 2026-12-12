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
    ///   escort.stop   (npc[, away])  "Wait here. I'll handle it myself.", Voice Control's spoken dismiss and SCore's companion
    ///                                window's Dismiss - her leader only; away = StopAway (the voice and the window): at any
    ///                                distance, no talking reach (RequestStop)
    ///   visit.verdict (npc, code)    "So, what do you think?" / "Take another look." - the verdict the row showed (ScVisit.Judge)
    /// </summary>
    public static class ScActionsVisit
    {
        /// <summary>escort.stop's second argument: the stop comes by voice or from the companion window, not from a talk.</summary>
        internal const int StopAway = 1;

        private static Prospect Own(EntityAlive npc)
        {
            return npc != null ? ScRegistry.OwnProspect(npc.entityId) : null;
        }

        /// <summary>
        /// The review's N3: Voice Control's spoken dismiss and SCore's companion window's Dismiss, from her leader - escort.stop as
        /// THAT player. On the server it runs at once for him (ScActions.Dispatch: his community's scope and access): a request
        /// made there runs as the host's own player, so a remote speaker's dismiss failed silently. A client sends the request.
        /// Either way with StopAway: Voice Control hears a hire farther off than the talk's 20 m, and only her leader can stop her.
        /// </summary>
        internal static void RequestStop(EntityPlayer by, EntityAlive npc)
        {
            if (by == null || npc == null) return;
            int npcId = npc.entityId;
            if (ScCommunity.IsHost)
            {
                ScActionReply r = ScActions.Dispatch(by, "escort.stop", new ScActionArgs(new[] { npcId, StopAway }, null));
                if (by is EntityPlayerLocal) ScTalkContext.Tell(by, r, false);
                return;
            }
            ScActions.Request("escort.stop", r => ScTalkContext.Tell(by, r, false), npcId, StopAway);
        }

        /// <summary>escort.stop from afar (StopAway): her body, loaded and alive, wherever the sender stands.</summary>
        private static EntityAlive AnyReach(int npcId)
        {
            World w = ScCommunity.World;
            EntityAlive npc = w != null && npcId > 0 ? ScNpc.As(ScNpc.Loaded(w, npcId)) : null;
            return npc != null && !npc.IsDead() ? npc : null;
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
            bool away = args.Int(1, 0) == StopAway;
            EntityAlive npc = away ? AnyReach(args.Int(0, -1)) : ScActionsMembers.TalkNpc(sender, args.Int(0, -1));
            Prospect p = Own(npc);
            string who = sender != null ? sender.PlayerDisplayName : "her leader";
            bool ok = p != null && ScVisit.StopBy(p, npc, sender, away ? who + " sent her to wait (by voice or the companion window)" : who + " asked her to wait");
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
