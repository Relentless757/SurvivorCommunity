using System;
using System.Collections.Generic;
using SurvivorCommunity;
using UnityEngine.Scripting;

// Round FV4 (2026-12-12): the dialog operators and the quest objective of the keepsake and the debt (ScFavorKeepsake,
// ScFavorDebt). Global classes, as DialogOps.cs's (type="ScX, SurvivorCommunity" resolves to DialogRequirementScX /
// DialogActionScX here). Requirements read on the talking machine (the host's records; a client's talk view, copy and
// own bag); every action that changes the community is a request (inline on the server).

/// <summary>
/// "Come with me." / "I'll handle it myself." (a keepsake), "I'll handle it myself." (a debt): the favor's quest into
/// this machine's journal and favour.start (taken on). value="escort": she comes along too (a keepsake's;
/// favour.start's escort argument, as FV3's clear). The host starts the quest first, a client asks first and drops the
/// quest it added on a refusal.
/// </summary>
public class DialogActionScStartFv4Quest : BaseDialogAction
{
    public override void PerformAction(EntityPlayer player)
    {
        try
        {
            EntityPlayerLocal lp = player as EntityPlayerLocal;
            EntityAlive npc = ScFavours.CurrentNpc(player);
            Prospect p = ScFavours.Lookup(npc);
            if (lp == null || !ScFavorFv4.IsFv4(p) || p.Done) return;
            int npcId = npc.entityId, pid = p.Id, kind = (int)p.Favour;
            int escort = p.Favour == FavourKind.Keepsake && (Value ?? "").Trim().Equals("escort", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            string error;
            if (ScCommunity.IsHost)
            {
                if (ScFavorFv4.StartQuest(lp, p, out error) || error == "scQuestAlready")
                    ScActions.Request("favour.start", r => ScTalkContext.Tell(player, r, false), npcId, kind, escort);
                else ScCommunity.TellKey(player, error ?? "scInternal", "ui_denied");
                return;
            }
            bool had = ScQuests.FindFavour(lp, pid) != null, refused = false;
            ScActions.Request("favour.start", r =>
            {
                if (r.Ok) ScTalkContext.Note(npcId, true, false);
                else
                {
                    refused = true;
                    if (!had) ScQuests.CloseFavour(lp, pid, false);            // the server said no: the quest this action added goes again
                }
                ScTalkContext.Tell(player, r, false);
            }, npcId, kind, escort);
            if (refused) return;
            if (!ScFavorFv4.StartQuest(lp, p, out error) && error != "scQuestAlready") ScCommunity.TellKey(player, error ?? "scInternal", "ui_denied");
        }
        catch (Exception e) { ScLog.Once("act-startfv4", e); }
    }
}

/// <summary>The talker carries her keepsake (bag, toolbelt or cursor; this machine's own player). value="not": does
/// not.</summary>
public class DialogRequirementScKeepsakeHeld : BaseDialogRequirement
{
    public override bool CheckRequirement(EntityPlayer player, EntityNPC talkingTo)
    {
        try
        {
            Prospect p = ScFavours.Lookup(ScFavours.CurrentNpc(player));
            bool held = p != null && p.Favour == FavourKind.Keepsake && ScFavorKeepsake.Carrying(player as EntityPlayerLocal, p);
            return (Value ?? "").Trim().Equals("not", StringComparison.OrdinalIgnoreCase) ? !held : held;
        }
        catch (Exception e) { ScLog.Once("req-keepsakeheld", e); return false; }
    }
}

/// <summary>
/// "I found this in your old place.": her keepsake out of the exact bag or toolbelt slot of this machine's own player
/// that holds it (ScFavorKeepsake.TakeHers; given back on any refusal), then
/// favor.keepsake (the favor done; the quest closes). The row's ScJoin waits for it on a client (the host's runs
/// inline).
/// </summary>
public class DialogActionScKeepsakeGive : BaseDialogAction
{
    public override void PerformAction(EntityPlayer player)
    {
        try
        {
            EntityPlayerLocal lp = player as EntityPlayerLocal;
            EntityAlive npc = ScFavours.CurrentNpc(player);
            Prospect p = ScFavours.Lookup(npc);
            if (lp == null || p == null || p.Favour != FavourKind.Keepsake || p.Done) return;
            int npcId = npc.entityId;
            var removed = new List<ItemStack>();
            // the FV4 review's A3: the exact slot that holds hers, never the first of the item's type
            if (!ScFavorKeepsake.TakeHers(lp, p, removed))
            {
                if (removed.Count > 0) ScTalkContext.Refund(lp, removed);
                ScCommunity.TellKey(lp, "scKeepsakeNotCarried", "ui_denied");
                return;
            }
            string[] strs = ScItemTx.EncodeAll(removed);
            if (strs == null)
            {
                ScTalkContext.Refund(lp, removed);
                ScCommunity.TellKey(lp, "scKeepsakeNotCarried", "ui_denied");
                return;
            }
            if (!ScCommunity.IsHost) ScTalkContext.BeginHandOver(npcId);
            ScActions.Request("favor.keepsake", new[] { npcId }, strs, r =>
            {
                ScTalkContext.ApplyQuestHint(lp, r);
                if (!r.Ok)
                {
                    // every refusal: the server kept nothing (its own refund=1, or the core's before the handler) - it
                    // goes back
                    ScTalkContext.Refund(lp, removed, "keepsake: the hand-over was refused");
                    ScTalkContext.Tell(lp, r, false);
                    ScTalkContext.EndHandOver(npcId, false);
                    return;
                }
                ScTalkContext.Note(npcId, false, true);
                ScTalkContext.EndHandOver(npcId, true);         // a client's ScJoin of the same row goes now
            });
        }
        catch (Exception e) { ScLog.Once("act-keepsakegive", e); }
    }
}

/// <summary>Her debt is paid at the enclave's leader (Prospect.DebtPaid; a client's talk view). value="not": it is
/// not.</summary>
public class DialogRequirementScDebtPaid : BaseDialogRequirement
{
    public override bool CheckRequirement(EntityPlayer player, EntityNPC talkingTo)
    {
        try
        {
            Prospect p = ScFavours.Lookup(ScFavours.CurrentNpc(player));
            bool paid = p != null && p.Favour == FavourKind.Debt && p.DebtPaid;
            return (Value ?? "").Trim().Equals("not", StringComparison.OrdinalIgnoreCase) ? !paid : paid;
        }
        catch (Exception e) { ScLog.Once("req-debtpaid", e); return false; }
    }
}

/// <summary>"Your debt's settled.": favor.debt (ModeSettle) - the favor done, its quest closed; the row's ScJoin after
/// it.</summary>
public class DialogActionScDebtSettle : BaseDialogAction
{
    public override void PerformAction(EntityPlayer player)
    {
        try
        {
            EntityPlayerLocal lp = player as EntityPlayerLocal;
            EntityAlive npc = ScFavours.CurrentNpc(player);
            Prospect p = ScFavours.Lookup(npc);
            if (lp == null || p == null || p.Favour != FavourKind.Debt || p.Done) return;
            int npcId = npc.entityId;
            if (!ScCommunity.IsHost) ScTalkContext.BeginHandOver(npcId);
            ScActions.Request("favor.debt", r =>
            {
                ScTalkContext.ApplyQuestHint(lp, r);
                if (r.Ok) ScTalkContext.Note(npcId, false, true);
                else ScTalkContext.Tell(lp, r, false);
                ScTalkContext.EndHandOver(npcId, r.Ok);
            }, npcId, 0, ScFavorDebt.ModeSettle);
        }
        catch (Exception e) { ScLog.Once("act-debtsettle", e); }
    }
}

/// <summary>The enclave leader being talked to is owed an open debt of the talker's community
/// (ScFavorDebt.OpenAt).</summary>
public class DialogRequirementScDebtPay : BaseDialogRequirement
{
    public override bool CheckRequirement(EntityPlayer player, EntityNPC talkingTo)
    {
        try { return ScFavorDebt.OpenAt(player, ScFavours.CurrentNpc(player)) != null; }
        catch (Exception e) { ScLog.Once("req-debtpay", e); return false; }
    }
}

/// <summary>"I'm here to settle {0}'s debt." (at the leader): ScFavorDebt.Pay - the leader's answer is the reply
/// statement's line.</summary>
public class DialogActionScDebtPay : BaseDialogAction
{
    public override void PerformAction(EntityPlayer player)
    {
        try { ScFavorDebt.Pay(player); }
        catch (Exception e) { ScLog.Once("act-debtpay", e); }
    }
}

/// <summary>
/// A keepsake's or a debt's objective: "Bring &lt;name&gt; the Faded Photograph from X" / "Pay ... to Y, then tell
/// &lt;name&gt;" - the line made when the quest started (ScFavorFv4.TaskVar). Display only: the hand-over in
/// her talk closes the quest (Completed); a withdrawn favor, her death or a skipped favor removes it.
/// </summary>
[Preserve]
public class ObjectiveScFavorTask : BaseObjective
{
    public override void SetupDisplay()
    {
        string task = null;
        try
        {
            if (base.OwnerQuest != null && base.OwnerQuest.DataVariables != null)
                base.OwnerQuest.DataVariables.TryGetValue(ScFavorFv4.TaskVar, out task);
        }
        catch (Exception) { }
        base.Description = task ?? "";
        StatusText = "";
    }

#if SC_V34
    /// <summary>3.4: nothing for the quest analytics (see ObjectiveScRescue).</summary>
    public override void InternalToParametersDictionary(ref Dictionary<string, object> parameters) { }

#endif
    public override BaseObjective Clone()
    {
        ObjectiveScFavorTask o = new ObjectiveScFavorTask();
        CopyValues(o);
        return o;
    }
}
