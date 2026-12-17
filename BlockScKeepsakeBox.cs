using System;
using UnityEngine.Scripting;

// Block classes resolve as "Block" + the Class property, so blocks.xml Class="ScKeepsakeBox, SurvivorCommunity" is this
// class in the global namespace (as BlockScEncRemains).

/// <summary>
/// Round FV4 (2026-12-12), a keepsake's box (SurvivorCommunity.ScFavorKeepsake): a small box SC places in a room of her
/// old building once her favor is taken on, put back while the item is in nobody's hands, taken away when the favor
/// ends. It rolls no loot of its own and holds no inventory: its one command, "Search", asks the server (keepsake.take)
/// - the item comes in the answer (a client's in its give hint; the host's own player's into the bag at once).
/// </summary>
[Preserve]
public class BlockScKeepsakeBox : Block
{
    private const string CmdSearch = "sckeepsakesearch";

    private readonly BlockActivationCommand[] boxCmds =
    {
        new BlockActivationCommand(CmdSearch, "search", true)
    };

    public override bool HasBlockActivationCommands(WorldBase _world, BlockValue _blockValue, Vector3i _blockPos, EntityAlive _entityFocusing)
    {
        return true;
    }

    public override BlockActivationCommand[] GetBlockActivationCommands(WorldBase _world, BlockValue _blockValue, Vector3i _blockPos, EntityAlive _entityFocusing)
    {
        boxCmds[0].enabled = true;
        return boxCmds;
    }

    public override string GetActivationText(WorldBase _world, BlockValue _blockValue, Vector3i _blockPos, EntityAlive _entityFocusing)
    {
        return Localization.Get("scKeepsakeBoxText");
    }

    public override bool OnBlockActivated(string _commandName, WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, EntityPlayerLocal _player)
    {
        try
        {
            if (_commandName != CmdSearch) return false;
            EntityPlayerLocal pl = _player;
            SurvivorCommunity.ScActions.Request("keepsake.take", r =>
            {
                if (r == null || pl == null) return;
                // a client's item comes in the answer (the host's own player has it already)
                string give = r.HintStr(SurvivorCommunity.ScEncTalk.HintGive, null);
                if (!string.IsNullOrEmpty(give)) SurvivorCommunity.ScItemTx.GiveToLocal(pl, SurvivorCommunity.ScItemTx.HintToStacks(give));
                if (r.Text.Length > 0) SurvivorCommunity.ScCommunity.ShowLocal(pl, r.Text, r.Sound);     // round PT2: where SC's messages show
            }, _blockPos.x, _blockPos.y, _blockPos.z);
            return true;
        }
        catch (Exception e)
        {
            SurvivorCommunity.ScLog.Once("keepsakebox-activate", e);
        }
        return false;
    }
}
