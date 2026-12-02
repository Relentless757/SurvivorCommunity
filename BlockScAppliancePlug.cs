using System;
using System.Collections;
using UnityEngine.Scripting;

/// <summary>
/// Round KS1 (decisions 39, 42, 56): SC's appliance plug - a powered consumer (RequiredPower 10, wired like a light) that keeps
/// its on state in meta bit 2 like every PW1 prop (BlockScPoweredProp: ActivateBlock, the frame-later sync after a load). It
/// powers every SC electric stove and wall oven and every vanilla fridge it touches - any face of any of their cells
/// (ScKitchen.Touch) - so one plug serves a stove and a fridge side by side. No tile entity of its own beyond the power one,
/// no save key: the bit travels with the block, so every machine reads the same rule.
/// On a machine that renders, a change of the bit (or the plug going) re-shows the hum of the fridges it touches, a frame
/// later so the world already holds the new block (Patches_Kitchen.RefreshHumAround). So does its model showing (review fix
/// minor 6): a fridge whose chunk arrived before the plug's read the plug as missing and stayed quiet.
/// </summary>
[Preserve]
public class BlockScAppliancePlug : BlockScPoweredProp
{
    public override void OnBlockValueChanged(WorldBase _world, Chunk _chunk, Vector3i _blockPos, BlockValue _oldBlockValue, BlockValue _newBlockValue)
    {
        base.OnBlockValueChanged(_world, _chunk, _blockPos, _oldBlockValue, _newBlockValue);
        if (_newBlockValue.ischild || IsOn(_oldBlockValue) == IsOn(_newBlockValue)) return;
        RefreshLater(_world, _blockPos);
    }

    /// <summary>The plug's model shows (its chunk arrived on this machine): the fridges it touches look again, a frame later.</summary>
    public override void OnBlockEntityTransformAfterActivated(WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, BlockEntityData _ebcd)
    {
        base.OnBlockEntityTransformAfterActivated(_world, _blockPos, _blockValue, _ebcd);
        if (_blockValue.ischild || !IsOn(_blockValue)) return;
        RefreshLater(_world, _blockPos);
    }

    public override void OnBlockRemoved(WorldBase _world, Chunk _chunk, Vector3i _blockPos, BlockValue _blockValue)
    {
        base.OnBlockRemoved(_world, _chunk, _blockPos, _blockValue);
        if (_blockValue.ischild || !IsOn(_blockValue)) return;
        RefreshLater(_world, _blockPos);
    }

    private static void RefreshLater(WorldBase _world, Vector3i _blockPos)
    {
        try
        {
            if (GameManager.IsDedicatedServer || !ThreadManager.IsMainThread()) return;
            GameManager gm = GameManager.Instance;
            if (gm != null) gm.StartCoroutine(Refresh(_world, _blockPos));
        }
        catch (Exception e)
        {
            SurvivorCommunity.ScLog.Once("plug-refresh", e);
        }
    }

    private static IEnumerator Refresh(WorldBase _world, Vector3i _blockPos)
    {
        yield return null;
        try
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.World == null || !ReferenceEquals(gm.World, _world)) yield break;
            SurvivorCommunity.Patches_Kitchen.RefreshHumAround(_world, _blockPos);
        }
        catch (Exception e)
        {
            SurvivorCommunity.ScLog.Once("plug-refresh-later", e);
        }
    }
}
