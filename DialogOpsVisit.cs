using System;
using SurvivorCommunity;

// Round FV2 (2026-12-11): the home visit's dialog operators (Config/dialogs.xml's scVisit*, scVerdict*, scEscort* and scGuest*
// rows; ScVisit). As DialogOps.cs: type="ScVisitStage, SurvivorCommunity" resolves to the GLOBAL class
// DialogRequirementScVisitStage, so these live outside the namespace. Every requirement runs on the talking machine: the
// server reads the registry (the talker's community's own prospect), a client the talk facts (ScTalkContext: Build and
// ScVisit.FillFacts on the server, NetPackageScTalkContext version 4) and the synced body cvars (sc_escort, Leader). Every
// action is a request (ScActionsVisit; inline on the server).
//
// A grayed row with a reason (vanilla: XUiC_DialogResponseEntry stops at the first failing requirement - Hide hides the row,
// any other type grays it - and a grayed row reads the FIRST requirement's GetRequiredDescription): its first requirement is a
// "label" that always passes and gives the words, then its Hide gates, then the test that grays it.

/// <summary>
/// Round FV2: value="met visiting ..." - her stage (ScVisit's words: legacy met visiting seen refused guest; "none": no prospect
/// yet), any of the list; "not ..." inverts. The server rolls her up the first time (ScFavours.Ensure: Met, no favor yet) when she
/// may be asked - ScCanRecruit with the roster left out (her verdict judges a full roster) - so put it after ScVisitOk and
/// ScHasHome, as ScFavour sits after ScCanRecruit. A client reads ScTalkContext.View (its copy, the facts' stage first).
/// </summary>
public class DialogRequirementScVisitStage : BaseDialogRequirement
{
    public override bool CheckRequirement(EntityPlayer player, EntityNPC talkingTo)
    {
        try
        {
            EntityAlive npc = ScFavours.CurrentNpc(player);
            if (npc == null) return false;
            Prospect p;
            if (!ScCommunity.IsHost) p = ScTalkContext.View(npc.entityId);
            else
            {
                p = ScRegistry.OwnProspect(npc.entityId);
                string why;
                if (p == null && !ScTalkContext.NoCommunity(player) && ScCommunity.CanRecruit(npc, player, out why, false, true))
                    p = ScFavours.Ensure(npc, player);
                else if (p != null) ScVisit.Touch(p, npc, player);
            }
            string v = (Value ?? "").Trim().ToLowerInvariant();
            bool not = v.StartsWith("not ", StringComparison.Ordinal);
            if (not) v = v.Substring(4);
            string word = p == null ? "none" : ScVisit.StageWord(p.Stage);
            bool hit = false;
            foreach (string w in v.Split(' '))
                if (w.Length > 0 && w == word) { hit = true; break; }
            return not ? !hit : hit;
        }
        catch (Exception e) { ScLog.Once("req-visitstage", e); return false; }
    }
}

/// <summary>
/// Round FV2: the talker may show her the home and hear her verdict - ScCanRecruit with the roster left out (a full roster is
/// her verdict's, scVerdictNoRoom_text), never for a player with only their own relations (their favor rows are MP7's). A
/// client reads the talk facts' VisitOk.
/// </summary>
public class DialogRequirementScVisitOk : BaseDialogRequirement
{
    public override bool CheckRequirement(EntityPlayer player, EntityNPC talkingTo)
    {
        try
        {
            EntityAlive npc = ScFavours.CurrentNpc(player);
            if (npc == null) return false;
            if (!ScCommunity.IsHost)
            {
                ScTalkFacts f = ScTalkContext.Facts(npc.entityId);
                return f != null && f.VisitOk;
            }
            if (ScTalkContext.NoCommunity(player)) return false;
            // round FV6 (the review of 68f2de84, SF4): another community's partner, or a survivor whose partner is made
            if (ScRegistry.OwnProspect(npc.entityId) == null && ScFavorPartner.ClaimedByPair(npc.entityId, -1)) return false;
            string why;
            return ScCommunity.CanRecruit(npc, player, out why, false, true);
        }
        catch (Exception e) { ScLog.Once("req-visitok", e); return false; }
    }
}

/// <summary>
/// Round FV2: she stands inside the home's land claim (value="not": outside). A client reads the talk facts. The review's N1:
/// value="label" - always true, the grayed row's words (scVisitAtHome: "{0} will tell you what they think at your home.") - put
/// it first in a row that ends with this requirement and no value: the verdict rows gray outside the claim.
/// </summary>
public class DialogRequirementScVisitInZone : BaseDialogRequirement
{
    public override bool CheckRequirement(EntityPlayer player, EntityNPC talkingTo)
    {
        try
        {
            string v = (Value ?? "").Trim().ToLowerInvariant();
            if (v == "label") return true;
            bool inZone = ScVisit.InZone(ScFavours.CurrentNpc(player));
            return v == "not" ? !inZone : inZone;
        }
        catch (Exception e) { ScLog.Once("req-visitinzone", e); return false; }
    }

    private string text = "";
    private float at = -10f;

    public override string GetRequiredDescription(EntityPlayer player)
    {
        try
        {
            // the response binding asks every frame while the row shows grayed: the words are worked out at most twice a second
            float t = UnityEngine.Time.unscaledTime;
            if (t - at < 0.5f) return text;
            at = t;
            EntityAlive npc = ScFavours.CurrentNpc(player);
            text = npc == null ? "" : string.Format(Localization.Get("scVisitAtHome"), ScCommunity.DisplayName(npc));
            return text;
        }
        catch (Exception e) { ScLog.Once("req-visitinzone-why", e); return ""; }
    }
}

/// <summary>Round FV2: she comes with the TALKER (sc_escort and her Leader cvar, both synced; value="not" inverts).</summary>
public class DialogRequirementScEscorting : BaseDialogRequirement
{
    public override bool CheckRequirement(EntityPlayer player, EntityNPC talkingTo)
    {
        try
        {
            EntityAlive npc = ScFavours.CurrentNpc(player);
            bool mine = npc != null && player != null && ScVisit.EscortLeader(npc) == player.entityId;
            return (Value ?? "").Trim().Equals("not", StringComparison.OrdinalIgnoreCase) ? !mine : mine;
        }
        catch (Exception e) { ScLog.Once("req-escorting", e); return false; }
    }
}

/// <summary>Round FV2: she comes with anyone (sc_escort; value="not": nobody leads her).</summary>
public class DialogRequirementScEscortLed : BaseDialogRequirement
{
    public override bool CheckRequirement(EntityPlayer player, EntityNPC talkingTo)
    {
        try
        {
            bool led = ScVisit.IsEscortBody(ScFavours.CurrentNpc(player));
            return (Value ?? "").Trim().Equals("not", StringComparison.OrdinalIgnoreCase) ? !led : led;
        }
        catch (Exception e) { ScLog.Once("req-escortled", e); return false; }
    }
}

/// <summary>
/// Round FV2 (the review's N4): she has a leader or an owner - a paid companion (the talker's own: anyone else's hire never gets
/// the visit rows, ScVisitOk) or an escort (ScCommunity.HiredBy, the cvars; value="not": nobody's). escort.start's own refusal
/// (scAlreadyHired), so "Change of plans - come with me." hides where it would be refused. A client reads the talk facts.
/// </summary>
public class DialogRequirementScHired : BaseDialogRequirement
{
    public override bool CheckRequirement(EntityPlayer player, EntityNPC talkingTo)
    {
        try
        {
            EntityAlive npc = ScFavours.CurrentNpc(player);
            bool hired;
            if (npc == null) hired = false;
            else if (ScCommunity.IsHost) hired = ScCommunity.HiredBy(npc) > 0;
            else
            {
                ScTalkFacts f = ScTalkContext.Facts(npc.entityId);
                hired = (f != null && f.VisitHired) || ScVisit.IsEscortBody(npc);
            }
            return (Value ?? "").Trim().Equals("not", StringComparison.OrdinalIgnoreCase) ? !hired : hired;
        }
        catch (Exception e) { ScLog.Once("req-hired", e); return false; }
    }
}

/// <summary>Round FV2: 0-XNPCCore's party has room for her with the talker (D20; value="not": full). A client reads the talk facts.</summary>
public class DialogRequirementScEscortRoom : BaseDialogRequirement
{
    public override bool CheckRequirement(EntityPlayer player, EntityNPC talkingTo)
    {
        try
        {
            bool room = ScVisit.PartyRoom(ScFavours.CurrentNpc(player), player);
            return (Value ?? "").Trim().Equals("not", StringComparison.OrdinalIgnoreCase) ? !room : room;
        }
        catch (Exception e) { ScLog.Once("req-escortroom", e); return false; }
    }
}

/// <summary>
/// Round FV2: value="yes|yesskilled|yesdesperate|nolow|noskilled|noroom" - her verdict for the talker now (ScVisit.Verdict: the
/// user's rule; the server notes what the row showed, so visit.verdict applies it). One "So, what do you think?" row per verdict,
/// each leading to its own line. A client reads the talk facts.
/// </summary>
public class DialogRequirementScVerdict : BaseDialogRequirement
{
    public override bool CheckRequirement(EntityPlayer player, EntityNPC talkingTo)
    {
        try
        {
            int want = ScVisit.VerdictOf(Value);
            return want != ScVisit.VerdictNone && ScVisit.VerdictFor(ScFavours.CurrentNpc(player), player) == want;
        }
        catch (Exception e) { ScLog.Once("req-verdict", e); return false; }
    }
}

/// <summary>
/// Round FV2 (D16): room for one more visitor at the home (MaxGuests: the community's other visitors and guests). value="label":
/// always true, the grayed row's words (scGuestCap) - put it first; value="full": no room; no value: room (put it last: the row
/// grays with the words when the home is full of guests). A client reads the talk facts.
/// </summary>
public class DialogRequirementScGuestRoom : BaseDialogRequirement
{
    public override bool CheckRequirement(EntityPlayer player, EntityNPC talkingTo)
    {
        try
        {
            string v = (Value ?? "").Trim().ToLowerInvariant();
            if (v == "label") return true;
            bool room = ScVisit.GuestRoom(ScFavours.CurrentNpc(player));
            return v == "full" ? !room : room;
        }
        catch (Exception e) { ScLog.Once("req-guestroom", e); return false; }
    }

    private string text = "";
    private float at = -10f;

    public override string GetRequiredDescription(EntityPlayer player)
    {
        try
        {
            // the response binding asks every frame while the row shows grayed: the words are worked out at most twice a second
            float t = UnityEngine.Time.unscaledTime;
            if (t - at < 0.5f) return text;
            at = t;
            text = ScVisit.GuestCapText(ScFavours.CurrentNpc(player)) ?? "";
            return text;
        }
        catch (Exception e) { ScLog.Once("req-guestroom-why", e); return ""; }
    }
}

/// <summary>
/// Round FV2 (D24): value="label" - always true, the grayed row's words: "{0} is already with {1}." (her name, her leader's). Put
/// it first in a row that ends with ScVisitGray.
/// </summary>
public class DialogRequirementScEscortTaken : BaseDialogRequirement
{
    public override bool CheckRequirement(EntityPlayer player, EntityNPC talkingTo)
    {
        return true;
    }

    private string text = "";
    private float at = -10f;

    public override string GetRequiredDescription(EntityPlayer player)
    {
        try
        {
            float t = UnityEngine.Time.unscaledTime;
            if (t - at < 0.5f) return text;
            at = t;
            EntityAlive npc = ScFavours.CurrentNpc(player);
            int leader = ScVisit.EscortLeader(npc);
            World w = ScCommunity.World;
            EntityPlayer by = leader > 0 && w != null ? w.GetEntity(leader) as EntityPlayer : null;
            text = npc == null ? "" : string.Format(Localization.Get("scEscortTaken"), ScCommunity.DisplayName(npc), by != null ? by.PlayerDisplayName : "?");
            return text;
        }
        catch (Exception e) { ScLog.Once("req-escorttaken-why", e); return ""; }
    }
}

/// <summary>Round FV2: always false - a grayed row's last requirement (its first gives the words).</summary>
public class DialogRequirementScVisitGray : BaseDialogRequirement
{
    public override bool CheckRequirement(EntityPlayer player, EntityNPC talkingTo)
    {
        return false;
    }
}

// ---------------------------------------------------------------- actions ----

/// <summary>Round FV2 (D10): "I could use someone like you in my community." on a new prospect - the tooltip says what her verdict will need.</summary>
public class DialogActionScVisitBrief : BaseDialogAction
{
    public override void PerformAction(EntityPlayer player)
    {
        try
        {
            Prospect p = ScFavours.Lookup(ScFavours.CurrentNpc(player));
            string tip = ScVisit.BarTip(p);
            if (tip.Length > 0) ScCommunity.Tell(player, tip, "");
        }
        catch (Exception e) { ScLog.Once("act-visitbrief", e); }
    }
}

/// <summary>Round FV2: "Come with me. I'll show you." - visit.start (the answer's words: a full party's tooltip, or a refusal's).</summary>
public class DialogActionScVisitStart : BaseDialogAction
{
    public override void PerformAction(EntityPlayer player)
    {
        try
        {
            EntityAlive npc = ScFavours.CurrentNpc(player);
            if (npc == null) return;
            ScActions.Request("visit.start", r => ScTalkContext.Tell(player, r, true), npc.entityId);
        }
        catch (Exception e) { ScLog.Once("act-visitstart", e); }
    }
}

/// <summary>Round FV2: "Change of plans - come with me." - escort.start.</summary>
public class DialogActionScEscortStart : BaseDialogAction
{
    public override void PerformAction(EntityPlayer player)
    {
        try
        {
            EntityAlive npc = ScFavours.CurrentNpc(player);
            if (npc == null) return;
            ScActions.Request("escort.start", r => ScTalkContext.Tell(player, r, true), npc.entityId);
        }
        catch (Exception e) { ScLog.Once("act-escortstart", e); }
    }
}

/// <summary>Round FV2: "Wait here. I'll handle it myself." - escort.stop (her leader only).</summary>
public class DialogActionScEscortStop : BaseDialogAction
{
    public override void PerformAction(EntityPlayer player)
    {
        try
        {
            EntityAlive npc = ScFavours.CurrentNpc(player);
            if (npc == null) return;
            ScActions.Request("escort.stop", r => ScTalkContext.Tell(player, r, false), npc.entityId);
        }
        catch (Exception e) { ScLog.Once("act-escortstop", e); }
    }
}

/// <summary>
/// Round FV2: "So, what do you think?" / "Things are better now. Take another look." - visit.verdict with the verdict its row
/// showed (value: ScVerdict's word). The row's statement is her line; the server applies it (a yes: a guest, her favor next).
/// </summary>
public class DialogActionScVisitVerdict : BaseDialogAction
{
    public override void PerformAction(EntityPlayer player)
    {
        try
        {
            EntityAlive npc = ScFavours.CurrentNpc(player);
            int v = ScVisit.VerdictOf(Value);
            if (npc == null || v == ScVisit.VerdictNone) return;
            ScActions.Request("visit.verdict", r => ScTalkContext.Tell(player, r, false), npc.entityId, v);
        }
        catch (Exception e) { ScLog.Once("act-visitverdict", e); }
    }
}

/// <summary>
/// Round TG1: on the join rows (scJoinPoi, scJoinSupplies, scVisitJoinAsk) - the player made her an offer, so her "Still thinking
/// about that offer?" and "Come to talk about joining up?" may greet him from now on (ScMet.NoteOffer: this machine's record, and
/// the server's through met.offer).
/// </summary>
public class DialogActionScMetOffer : BaseDialogAction
{
    public override void PerformAction(EntityPlayer player)
    {
        try
        {
            ScMet.NoteOffer(player, ScFavours.CurrentNpc(player));
        }
        catch (Exception e) { ScLog.Once("act-metoffer", e); }
    }
}
