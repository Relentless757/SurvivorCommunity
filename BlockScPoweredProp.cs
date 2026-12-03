using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Scripting;

// Block classes resolve as "Block" + the Class property, so blocks.xml Class="ScPoweredProp, SurvivorCommunity" is this
// class in the global namespace (as BlockScRadio, which extends it).

/// <summary>
/// Round PW1: a powered SC prop that looks and sounds on or off. A plain powered consumer (vanilla's BlockPowered, wired like
/// a light) that keeps its on state in meta bit 2 (mask 0x2), as vanilla's BlockSpeaker and BlockPoweredLight do. The server
/// writes the bit when the power graph switches the block (ActivateBlock) and a frame after its chunk loads (OnBlockLoaded),
/// and sends it with SetBlockRPC only when it changed. Every machine that renders (never a dedicated server) shows the look from the
/// bit, in OnBlockValueChanged and OnBlockEntityTransformAfterActivated, so a client that joins later gets it with the chunk.
/// No save key and no packet of SC's own: the state lives in the block, which the world saves.
///
/// Block properties, all optional (a block with none of them is a plain BlockPowered that still keeps the bit):
///   PoweredEmission (bool) - the model's emission black while off, the material's own while on;
///   PoweredChild (name)    - a child GameObject of the model, active only while on;
///   PoweredLoop (sound)    - a sounds.xml loop played from the model only while on (a vanilla AudioPlayer, which stops by
///                            itself when the model goes: chunk unload, pickup, destruction);
///   MuteModelAudio (bool)  - the model's own AudioPlayers silent while off (a fridge model's hum);
///   PoweredLight (bool)    - round FA2a: the model's own light (its MainLight / "Point light" LightLOD, as vanilla's
///                            BlockPoweredLight drives it) on only while on - SC's X-ray viewer, vanilla's always-lit display
///                            model made a powered consumer.
/// SurvivorCommunity.ScPoweredLook, a component on the model, does the work and puts the model back as the prefab made it
/// when the game pools it, because a pooled model can go to another block that uses the same prefab.
/// </summary>
[Preserve]
public class BlockScPoweredProp : BlockPowered
{
    /// <summary>Meta bit 2 (mask 0x2): on (powered). Vanilla's speakers and powered lights use the same bit.</summary>
    public const int OnBit = 2;

    public bool PoweredEmission;
    public string PoweredChild;
    public string PoweredLoop;
    public bool MuteModelAudio;
    /// <summary>Round FA2a: the model's LightLOD follows the on bit (PoweredLight).</summary>
    public bool PoweredLight;
    /// <summary>Round KS1: the four properties as the shared look description (SurvivorCommunity.ScPoweredLook shows it).</summary>
    public SurvivorCommunity.ScLookSpec Look = new SurvivorCommunity.ScLookSpec();

    /// <summary>Does this block change its model at all (else no component is ever added)?</summary>
    public bool HasLook
    {
        get { return Look != null && Look.Any; }
    }

    public static bool IsOn(BlockValue _blockValue)
    {
        return (_blockValue.meta & OnBit) != 0;
    }

    public override void Init()
    {
        base.Init();
        Properties.ParseBool("PoweredEmission", ref PoweredEmission);
        Properties.ParseBool("MuteModelAudio", ref MuteModelAudio);
        Properties.ParseBool("PoweredLight", ref PoweredLight);      // round FA2a
        PoweredChild = Prop("PoweredChild");
        PoweredLoop = Prop("PoweredLoop");
        Look = new SurvivorCommunity.ScLookSpec { Emission = PoweredEmission, Child = PoweredChild, Loop = PoweredLoop, MuteModelAudio = MuteModelAudio };
    }

    private string Prop(string _name)
    {
        string v;
        if (!Properties.Values.TryGetValue(_name, out v) || v == null) return null;
        v = v.Trim();
        return v.Length > 0 ? v : null;
    }

    /// <summary>
    /// The power graph switched it (the server: TileEntityPoweredBlock.Activate, from PowerConsumer.HandlePowerUpdate and the
    /// tile entity's first tick with a model). The bit, sent only when it changed (BlockSpeaker's pattern); the look follows
    /// on every machine from OnBlockValueChanged.
    /// </summary>
    public override bool ActivateBlock(WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, bool isOn, bool isPowered)
    {
        try
        {
            if (_blockValue.ischild) return true;
            byte meta = (byte)((_blockValue.meta & ~OnBit) | (isOn ? OnBit : 0));
            if (_blockValue.meta != meta)
            {
                _blockValue.meta = meta;
                _world.SetBlockRPC(_blockPos, _blockValue);
            }
        }
        catch (Exception e)
        {
            SurvivorCommunity.ScLog.Once("powered-prop-activate", e);
        }
        return true;
    }

    /// <summary>
    /// The chunk loaded (main thread, after its tile entities were read): a frame later the server puts the bit right from the
    /// tile entity's power. The graph calls ActivateBlock only when something changes, and the tile entity's own load-time
    /// call (activateDirty) waits for a model, which a dedicated server builds only near a player; without this, a station
    /// switched off while its chunk was unloaded would show on to a client that sees it from farther away. A block placed
    /// before round PW1 (bit clear) gets its bit here too. A frame later, not now: this runs inside the chunk layer's load
    /// loop, and SetBlockRPC from there is nothing vanilla does.
    /// </summary>
    public override void OnBlockLoaded(WorldBase _world, Vector3i _blockPos, BlockValue _blockValue)
    {
        base.OnBlockLoaded(_world, _blockPos, _blockValue);
        try
        {
            if (_blockValue.ischild || !ThreadManager.IsMainThread() || _world.IsEditor()) return;
            ConnectionManager cm = SingletonMonoBehaviour<ConnectionManager>.Instance;
            GameManager gm = GameManager.Instance;
            if (cm == null || !cm.IsServer || gm == null) return;
            gm.StartCoroutine(SyncLater(_world, _blockPos));
        }
        catch (Exception e)
        {
            SurvivorCommunity.ScLog.Once("powered-prop-loaded", e);
        }
    }

    private IEnumerator SyncLater(WorldBase _world, Vector3i _blockPos)
    {
        yield return null;
        SyncFromPower(_world, _blockPos);
    }

    /// <summary>The server: the bit from the tile entity's power (IsPowered: the graph's state, false once a source is off).</summary>
    private void SyncFromPower(WorldBase _world, Vector3i _blockPos)
    {
        try
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.World == null || !ReferenceEquals(gm.World, _world)) return;
            BlockValue bv = _world.GetBlock(_blockPos);
            if (bv.ischild || bv.Block != this) return;                 // unloaded again, or no longer this block
            TileEntityPowered te = _world.GetTileEntity(_blockPos) as TileEntityPowered;
            if (te == null) return;                                     // never wired: nothing ever set the bit
            bool on = te.IsPowered;
            if (on != IsOn(bv)) ActivateBlock(_world, _blockPos, bv, on, on);
        }
        catch (Exception e)
        {
            SurvivorCommunity.ScLog.Once("powered-prop-sync", e);
        }
    }

    public override void OnBlockValueChanged(WorldBase _world, Chunk _chunk, Vector3i _blockPos, BlockValue _oldBlockValue, BlockValue _newBlockValue)
    {
        base.OnBlockValueChanged(_world, _chunk, _blockPos, _oldBlockValue, _newBlockValue);
        if (_newBlockValue.ischild || (!HasLook && !PoweredLight) || GameManager.IsDedicatedServer || !ThreadManager.IsMainThread()) return;
        try
        {
            BlockEntityData bed = _chunk != null ? _chunk.GetBlockEntity(_blockPos) : null;
            if (bed != null && bed.bHasTransform && bed.transform != null)
            {
                if (HasLook) Show(bed.transform, IsOn(_newBlockValue));
                if (PoweredLight) SwitchLight(_world, _blockPos, _newBlockValue, bed);     // round FA2a
            }
        }
        catch (Exception e)
        {
            SurvivorCommunity.ScLog.Once("powered-prop-changed", e);
        }
    }

    /// <summary>The model was taken from the pool and activated for this block: its look from the bit.</summary>
    public override void OnBlockEntityTransformAfterActivated(WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, BlockEntityData _ebcd)
    {
        base.OnBlockEntityTransformAfterActivated(_world, _blockPos, _blockValue, _ebcd);
        if (_blockValue.ischild || (!HasLook && !PoweredLight) || GameManager.IsDedicatedServer) return;
        try
        {
            if (_ebcd != null && _ebcd.transform != null)
            {
                if (HasLook) Show(_ebcd.transform, IsOn(_blockValue));
                if (PoweredLight) SwitchLight(_world, _blockPos, _blockValue, _ebcd);    // round FA2a
            }
        }
        catch (Exception e)
        {
            SurvivorCommunity.ScLog.Once("powered-prop-model", e);
        }
    }

    /// <summary>The model's light children vanilla's BlockPoweredLight switches (updateLightState).</summary>
    private static readonly string[] LightChildren = { "MainLight", "Point light" };

    /// <summary>
    /// Round FA2a (PoweredLight): vanilla BlockPoweredLight.updateLightState's switch - on = the on bit and, with a powered tile
    /// entity, its switch (IsToggled) - for the MainLight and "Point light" LightLODs (any LightLOD in the model when it has
    /// neither). SetBlockEntityData lets the LightLOD read the block's bit 2 itself when it wakes (LightLOD.CheckInitialBlock).
    /// </summary>
    private void SwitchLight(WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, BlockEntityData _bed)
    {
        bool on = IsOn(_blockValue);
        TileEntityPoweredBlock te = _world != null ? _world.GetTileEntity(_blockPos) as TileEntityPoweredBlock : null;
        if (te != null) on = on && te.IsToggled;
        bool any = false;
        foreach (string n in LightChildren)
        {
            Transform t = _bed.transform.Find(n);
            LightLOD l = t != null ? t.GetComponent<LightLOD>() : null;
            if (l == null) continue;
            l.SwitchOnOff(on, true);   // round FA2a (review nit): the light follows the block, whatever the prefab's bToggleable
            l.SetBlockEntityData(_bed);
            any = true;
        }
        if (any) return;
        foreach (LightLOD l in _bed.transform.GetComponentsInChildren<LightLOD>(true))
        {
            l.SwitchOnOff(on, true);   // round FA2a (review nit): the light follows the block, whatever the prefab's bToggleable
            l.SetBlockEntityData(_bed);
        }
    }

    private void Show(Transform _model, bool _on)
    {
        SurvivorCommunity.ScPoweredLook look = _model.GetComponent<SurvivorCommunity.ScPoweredLook>();
        if (look == null) look = _model.gameObject.AddComponent<SurvivorCommunity.ScPoweredLook>();
        look.Show(Look, _on);
    }
}
