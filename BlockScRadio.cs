using System;
using UnityEngine.Scripting;

// Block classes resolve as "Block" + the Class property, so blocks.xml Class="ScRadio, SurvivorCommunity" is this
// class in the global namespace (ReflectionHelpers.GetTypeWithPrefix in BlocksFromXml).

/// <summary>
/// The Radio Station, retired in round LC3 (the user, 2026-12-22): the radio is the land claim's own now (ScRadio, ScClaimPower). No new
/// one can be made (its recipes are gone, CreativeMode None). One that stands in a save is a decoration: using it says where the radio
/// is, "Take" is vanilla's pickup, a wrench gives its parts back (blocks.xml), and on a power wire its dials still light up and it hums
/// (BlockScPoweredProp: PoweredEmission, PoweredLoop). It is no radio of the community's in any count.
/// </summary>
[Preserve]
public class BlockScRadio : BlockScPoweredProp
{
    private readonly BlockActivationCommand[] radioCmds =
    {
        new BlockActivationCommand("radio", "talk", true),
        new BlockActivationCommand("take", "hand", false)
    };

    public override BlockActivationCommand[] GetBlockActivationCommands(WorldBase _world, BlockValue _blockValue, Vector3i _blockPos, EntityAlive _entityFocusing)
    {
        try
        {
            bool mine = _world.IsMyLandProtectedBlock(_blockPos, _world.GetGameManager().GetPersistentLocalPlayer());
            radioCmds[0].enabled = true;
            radioCmds[1].enabled = mine && TakeDelay > 0f;
        }
        catch (Exception e)
        {
            SurvivorCommunity.ScLog.Once("radio-cmds", e);
        }
        return radioCmds;
    }

    public override string GetActivationText(WorldBase _world, BlockValue _blockValue, Vector3i _blockPos, EntityAlive _entityFocusing)
    {
        return Localization.Get("scRadioUse");
    }

    public override bool OnBlockActivated(string _commandName, WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, EntityPlayerLocal _player)
    {
        if (_commandName != "radio") return base.OnBlockActivated(_commandName, _world, _blockPos, _blockValue, _player);
        SurvivorCommunity.ScCommunity.TellKey(_player, "scRadioRetired", "ui_denied");
        return true;
    }
}
