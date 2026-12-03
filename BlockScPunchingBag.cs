using System;
using UnityEngine.Scripting;

// Block classes resolve as "Block" + the Class property, so a blocks.xml Class="ScPunchingBag, SurvivorCommunity" is this class
// in the global namespace (as BlockScWatchPost).

/// <summary>
/// Round AS1 (2026-12-02; ASSIGN_GYM_RANGE_RESEARCH.md, decision 87): a punching bag that takes no damage from the member who
/// trains at it - her gym session's swings (SurvivorCommunity.ScTraining.GymSwing) hit the bag like any melee swing
/// (ItemActionAttack.Hit -> Block.DamageBlock), and this override drops that damage for her alone (ScTraining.TrainsAtBag: her
/// session trains both skills at this very bag). Everyone else, and she outside her session, damages it as vanilla does.
/// Round PB1 (2026-12-03) shipped the bag: Config/blocks.xml's scPunchingBag (GymBagBlocks' default) names
/// Class="ScPunchingBag, SurvivorCommunity". It is several blocks high (three since round PB2, two before), so a hit on an upper
/// cell (a child) is checked at its parent.
/// Round PB1 part 2: every other hit sways the bag (SurvivorCommunity.ScBagSway.Hit, on the machine that worked the hit out); her
/// own swings sway it from ScTraining.GymSwing instead, since they deal it nothing. A model built or taken out of the pool starts
/// at rest (OnBlockEntityTransformAfterActivated). Vanilla sends a hit on the child cell to the parent through OnBlockDamaged,
/// not DamageBlock, so each hit reaches DamageBlock once.
/// Round PB2 made the bag three blocks high (MultiBlockDim 1,3,1; it was 1,2,1). A bag placed before keeps its two cells: vanilla
/// adds a multi-block's children only when it is placed (MultiBlockArray.AddChilds from OnBlockAdded) and never re-checks them
/// on load. When it is removed, though, vanilla clears every cell of the NEW shape above it that holds a punching bag
/// (Block.RemoveChilds checks the block type alone) - so a new bag placed straight on top of an old one would lose its bottom
/// cell when the old one is picked up, leaving its upper cells behind as invisible blocks. CanPlaceBlockAt refuses that one
/// spot (OnOldBagTop).
/// </summary>
[Preserve]
public class BlockScPunchingBag : Block
{
    public override int DamageBlock(WorldBase _world, BlockValueRef _blockValueRef, BlockValue _blockValue, int _damagePoints, int _entityIdThatDamaged,
                                    ItemActionAttack.AttackHitInfo _attackHitInfo = null, bool _bUseHarvestTool = false, bool _bBypassMaxDamage = false)
    {
        try
        {
            Vector3i pos;
            if (_damagePoints > 0 && _entityIdThatDamaged > 0 && _blockValueRef.TryGetBlockPos(out pos))
            {
                Vector3i parent = _blockValue.ischild && isMultiBlock && multiBlockPos != null ? multiBlockPos.GetParentPos(pos, _blockValue) : pos;
                if (SurvivorCommunity.ScTraining.TrainsAtBag(_entityIdThatDamaged, parent)) return 0;
                SurvivorCommunity.ScBagSway.Hit(_world, parent, _entityIdThatDamaged, _attackHitInfo, _damagePoints);
            }
        }
        catch (Exception e)
        {
            SurvivorCommunity.ScLog.Once("punching-bag-damage", e);
        }
        return base.DamageBlock(_world, _blockValueRef, _blockValue, _damagePoints, _entityIdThatDamaged, _attackHitInfo, _bUseHarvestTool, _bBypassMaxDamage);
    }

    /// <summary>
    /// Round PB2, pure: is this block (the cell just below where a bag would go) the top of a punching bag placed before round PB2 -
    /// the child cell one above its parent, of this block's type? Its removal would clear the cell above it too (see the class).
    /// A three-high bag's middle cell answers the same, but a bag can't be placed straight above that: its top cell is there.
    /// </summary>
    public static bool OnOldBagTop(BlockValue below, int type)
    {
        return below.type == type && below.ischild && below.parenty == -1 && below.parentx == 0 && below.parentz == 0;
    }

    public override bool CanPlaceBlockAt(WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, bool _bOmitCollideCheck = false)
    {
        if (!base.CanPlaceBlockAt(_world, _blockPos, _blockValue, _bOmitCollideCheck)) return false;
        try
        {
            if (_world != null && OnOldBagTop(_world.GetBlock(_blockPos + Vector3i.down), _blockValue.type))
            {
                SurvivorCommunity.ScLog.OnceOut("punching-bag-on-old-bag", "punching bag: not placed at " + _blockPos + ", straight on top of a bag"
                    + " placed before round PB2 (two blocks high): picking that one up would take this one's bottom cell with it");
                return false;
            }
        }
        catch (Exception e)
        {
            SurvivorCommunity.ScLog.Once("punching-bag-place", e);
        }
        return true;
    }

    public override void OnBlockEntityTransformAfterActivated(WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, BlockEntityData _ebcd)
    {
        base.OnBlockEntityTransformAfterActivated(_world, _blockPos, _blockValue, _ebcd);
        if (_blockValue.ischild || GameManager.IsDedicatedServer) return;
        try
        {
            if (_ebcd != null && _ebcd.transform != null) SurvivorCommunity.ScBagSway.AtRest(_ebcd.transform);
        }
        catch (Exception e)
        {
            SurvivorCommunity.ScLog.Once("punching-bag-model", e);
        }
    }
}
