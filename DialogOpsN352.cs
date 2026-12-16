using System;
using SurvivorCommunity;

// Round N352 (2026-12-16): the Hire switch's dialog requirement. As DialogOps.cs: type="ScStrangerHire, SurvivorCommunity"
// resolves to the GLOBAL class DialogRequirementScStrangerHire, so it lives outside the namespace.

/// <summary>
/// Round N352 (the user's answer Q6): 0-XNPCCore's paid "Hire" row hides on SC's own strangers - a survivor on 0-XNPCCore's
/// body in one of SC's classes (ScXnpc.IsBody, not a raider) - while HideXnpcHireOnStrangers is on (the default), so
/// recruiting goes through SC alone. Members, stand-ins, enclave and band people already lose the row to SC's other
/// requirements; another mod's NPCs keep it. Trade is not touched. Type and class tests and the config only, so a
/// multiplayer client decides as the server does (ScConfig is read from the server's blocks).
/// </summary>
public class DialogRequirementScStrangerHire : BaseDialogRequirement
{
    public override bool CheckRequirement(EntityPlayer player, EntityNPC talkingTo)
    {
        try
        {
            ScConfig.EnsureParsed();
            if (!ScConfig.HideXnpcHireOnStrangers) return true;
            EntityAlive npc = ScFavours.CurrentNpc(player) ?? talkingTo;
            return !ScStrangerHire.Hides(npc);
        }
        catch (Exception e) { ScLog.Once("req-stranger-hire", e); return true; }
    }
}

namespace SurvivorCommunity
{
    /// <summary>Round N352 (Q6): the Hire switch's one test, shared by the dialog row and Voice Control's spoken hire (Patch_VoiceHire).</summary>
    public static class ScStrangerHire
    {
        /// <summary>One of SC's strangers whose paid hire the switch hides (the switch itself is the caller's to read).</summary>
        public static bool Hides(EntityAlive npc)
        {
            return npc != null && ScXnpc.IsBody(npc) && !ScXnpc.IsRaider(npc);
        }
    }
}
