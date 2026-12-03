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
/// Class="ScPunchingBag, SurvivorCommunity". It is two blocks high, so a hit on its upper cell (a child) is checked at its parent.
/// Round PB1 part 2: every other hit sways the bag (SurvivorCommunity.ScBagSway.Hit, on the machine that worked the hit out); her
/// own swings sway it from ScTraining.GymSwing instead, since they deal it nothing. A model built or taken out of the pool starts
/// at rest (OnBlockEntityTransformAfterActivated). Vanilla sends a hit on the child cell to the parent through OnBlockDamaged,
/// not DamageBlock, so each hit reaches DamageBlock once.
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
