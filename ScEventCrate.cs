#if SC_V34
using System;
using SurvivorCommunity;
using UnityEngine;
using UnityEngine.Scripting;

/// <summary>
/// Round EV3: a supply crate that is already there when somebody finds it (entity class scEventCrate): the game's own crate without its
/// parachute, smoke and landing, on no map and no compass, not one of the air drops' list. Closed, it goes, and what is left in it lies
/// there in a bag, as with any supply crate. An event's (EvCrate): never opened, it is never saved. What is in it can be another loot
/// list than its class's (Holds), on every machine. Any machine.
/// </summary>
[Preserve]
public class EntityScCrate : EntitySupplyCrate
{
    public override void Awake()
    {
        base.Awake();
        Stands();
    }

    /// <summary>
    /// Nobody has lit a signal here. The game only lets one burn down (StopSmokeAndLights ends its loop), so it would smoke for some seconds
    /// on every machine the crate comes to, and its sparks, which carry no tag, never end: every effect of the model is switched off.
    /// </summary>
    public override void PostInit()
    {
        base.PostInit();
        try
        {
            foreach (ParticleSystem s in emodel.GetModelTransform().GetComponentsInChildren<ParticleSystem>(true)) s.gameObject.SetActive(false);
        }
        catch (Exception e) { ScLog.Once("event-crate-smoke", e); }
    }

    /// <summary>Landed long ago: PostInit then takes the parachute away and puts out the lights, and the landing never comes.</summary>
    private void Stands()
    {
        wasOnGround = true;
        isSmokeOn = false;
    }

    public override void OnUpdateEntity()
    {
        wasOnGround = true;
        base.OnUpdateEntity();
    }

    /// <summary>What is in it, from now on: rolled from this loot list when somebody opens it.</summary>
    internal void Holds(string list)
    {
        if (string.IsNullOrEmpty(list) || list == lootList) return;
        lootList = list;
        bag = null;
        InitializeBagFromLootList();
    }

    public override void Read(byte _version, PooledBinaryReader _br, StreamModeRead _eStreamMode)
    {
        string own = null;
        base.Read(_version, _br, _eStreamMode);
        own = _br.ReadString();
        if (own != lootList && own.Length > 0)
        {
            Bag full = bag;
            Holds(own);
            if (full != null && bag != null)
            {
                if (!full.IsEmpty()) bag.ItemGrid.CopyItemsFrom(full.ItemGrid);
                bag.ItemGrid.WorldTimeTouched = full.ItemGrid.WorldTimeTouched;             // opened before, and emptied: not filled again
            }
        }
        Stands();
    }

    public override void Write(PooledBinaryWriter _bw, StreamModeWrite _eStreamMode)
    {
        base.Write(_bw, _eStreamMode);
        _bw.Write(lootList ?? "");
    }

    public override void HandleNavObject() { }

    /// <summary>The game takes a crate that is gone off the air drops' list, and warns when it is not on it: on it, for this moment.</summary>
    public override void OnEntityUnload()
    {
        try
        {
            if (unloadReason == EnumRemoveEntityReason.Killed && ScCommunity.IsHost)
            {
                AIDirectorAirDropComponent drops = ScDropCrates.AirDrops();
                if (drops != null) drops.AddSupplyCrate(entityId);
            }
        }
        catch (Exception e) { ScLog.Once("event-crate-gone", e); }
        base.OnEntityUnload();
    }

    public override bool IsSavedToFile() { return bag != null && bag.Touched; }
}
#endif
