using System;
using SurvivorCommunity;

// Round FV6 (2026-12-12): the dialog operators of "Find my partner." (ScFavorPartner). Global classes, as
// DialogOps.cs's (type="ScX, SurvivorCommunity" resolves to DialogRequirementScX / DialogActionScX here). Requirements
// read on the talking machine (the host's records; a client's talk view, copy and own journal); every action that
// changes the community is a request (inline on the server).

/// <summary>
/// The partner favor's rows. value="not": the NPC is no community's partner - the vanilla hire and the guest's own row
/// hide on a partner; "waiting": the partner, not found yet, her quest in this machine's journal ("Your partner sent
/// me."); "lost": the partner found - before the arrival with her quest in this machine's journal, after it until the
/// join ("Change of plans - come with me."); "join": her favor done and both may join now
/// (ScFavorPartner.JoinRefusalHere); "pair": the two are there to join (open, or grayed with words); "label": always
/// true, the grayed join row's words - put it first in a row that ends with value="join".
/// </summary>
public class DialogRequirementScPartner : BaseDialogRequirement
{
    public override bool CheckRequirement(EntityPlayer player, EntityNPC talkingTo)
    {
        try
        {
            string v = (Value ?? "").Trim().ToLowerInvariant();
            if (v == "label") return true;
            EntityAlive npc = ScFavours.CurrentNpc(player);
            Prospect p = ScFavours.Lookup(npc);
            switch (v)
            {
                // any community's partner, on every machine (the review of 68f2de84, N4/SF4): the host reads every
                // community's records, a client the body's synced mark (its view holds only its own community's)
                case "not":
                    if (ScFavorPartner.IsPartner(p)) return false;
                    if (npc == null) return true;
                    if (ScCommunity.IsHost) return !ScFavorPartner.HeldAsPartner(npc.entityId, -1);
                    return npc.Buffs == null || npc.Buffs.GetCustomVar(ScFavorPartner.PartnerCvar) <= 0f;
                case "waiting": return ScFavorPartner.Waiting(p, player);
                case "lost": return ScFavorPartner.Lost(p, player);
                case "join": return ScFavorPartner.JoinRefusalHere(p, player) == null;
                // the review of 68f2de84, SF3: the join row shows (open or grayed with words) only while the pair is
                // there to join - never a grayed row with no words
                case "pair": return ScFavorPartner.JoinRefusalHere(p, player) != "";
                default: return false;
            }
        }
        catch (Exception e) { ScLog.Once("req-partner", e); return false; }
    }

    private string text = "";
    private float at = -10f;

    public override string GetRequiredDescription(EntityPlayer player)
    {
        try
        {
            // the response binding asks every frame while the row shows grayed: the words are worked out at most twice
            // a second
            float t = UnityEngine.Time.unscaledTime;
            if (t - at < 0.5f) return text;
            at = t;
            text = ScFavorPartner.JoinRefusalHere(ScFavours.Lookup(ScFavours.CurrentNpc(player)), player) ?? "";
            return text;
        }
        catch (Exception e) { ScLog.Once("req-partner-why", e); return ""; }
    }
}

/// <summary>
/// "Come with me." / "I'll handle it myself." (a partner favor): the favor's quest into this machine's journal and
/// favour.start (taken on). value="escort": she comes along too (favour.start's escort argument, as FV3's clear). The
/// host starts the quest first, a client asks first and drops the quest it added on a refusal (FV4's ScStartFv4Quest).
/// </summary>
public class DialogActionScStartPartnerQuest : BaseDialogAction
{
    public override void PerformAction(EntityPlayer player)
    {
        try
        {
            EntityPlayerLocal lp = player as EntityPlayerLocal;
            EntityAlive npc = ScFavours.CurrentNpc(player);
            Prospect p = ScFavours.Lookup(npc);
            if (lp == null || p == null || p.Favour != FavourKind.Partner || p.Done) return;
            int npcId = npc.entityId, pid = p.Id, kind = (int)p.Favour;
            int escort = (Value ?? "").Trim().Equals("escort", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            string error;
            if (ScCommunity.IsHost)
            {
                if (ScFavorPartner.StartQuest(lp, p, out error) || error == "scQuestAlready")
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
                    // the server said no: the quest this action added goes again
                    if (!had) ScQuests.CloseFavour(lp, pid, false);
                }
                ScTalkContext.Tell(player, r, false);
            }, npcId, kind, escort);
            if (refused) return;
            if (!ScFavorPartner.StartQuest(lp, p, out error) && error != "scQuestAlready") ScCommunity.TellKey(player, error ?? "scInternal", "ui_denied");
        }
        catch (Exception e) { ScLog.Once("act-startpartner", e); }
    }
}

/// <summary>"Your partner sent me. Let's get you out of here.": favor.partner (VerbRescue) - found, and they come along
/// (the reply's words: a full party, a refusal).</summary>
public class DialogActionScPartnerRescue : BaseDialogAction
{
    public override void PerformAction(EntityPlayer player)
    {
        try
        {
            EntityAlive npc = ScFavours.CurrentNpc(player);
            if (npc == null) return;
            ScActions.Request("favor.partner", r => ScTalkContext.Tell(player, r, true), npc.entityId, ScFavorPartner.VerbRescue);
        }
        catch (Exception e) { ScLog.Once("act-partnerrescue", e); }
    }
}

/// <summary>"You're both home. Come join my community.": favor.partner (VerbJoin) - she and her partner join (Admit
/// tells the talker; a refusal's words, the partner's own refusal after hers went through).</summary>
public class DialogActionScPartnerJoin : BaseDialogAction
{
    public override void PerformAction(EntityPlayer player)
    {
        try
        {
            EntityAlive npc = ScFavours.CurrentNpc(player);
            if (npc == null) return;
            ScActions.Request("favor.partner", r =>
            {
                ScTalkContext.ApplyQuestHint(player, r);
                ScTalkContext.Tell(player, r, true);
            }, npc.entityId, ScFavorPartner.VerbJoin);
        }
        catch (Exception e) { ScLog.Once("act-partnerjoin", e); }
    }
}
