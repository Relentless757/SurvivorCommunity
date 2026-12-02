using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Scripting;

// Block classes resolve as "Block" + the Class property, so blocks.xml Class="ScStove, SurvivorCommunity" is this class in the
// global namespace (as BlockScPoweredProp).

/// <summary>
/// Round KS1 (decisions 47, 52-58, 65): a working stove - a workstation on a vanilla stove model with the campfire's recipes
/// (Workstation/CraftingAreaRecipes campfire) and tools, that burns gas or runs on power instead of wood.
///  - Gas (StoveEnergy gas: the gas ranges): a fuel module that takes only StoveFuel (gas cans) - the window's fuel slot refuses
///    anything else (XUiC_ScStoveFuelGrid), 0-XNPCCore's members are handed the same list (Patches_Kitchen) - and goes out once
///    nothing is left to cook (StoveGasOutWhenDone).
///  - Power (StoveEnergy power: the electric stoves and wall ovens): no fuel module; it cooks while a powered SC appliance plug
///    touches it (ScKitchen.Plugged); without one the queue waits, on the server (Patches_Kitchen's tick gate) and in the open
///    window (XUiC_ScStovePanel).
///  - Lit only while cooking: the server writes meta 15 / 0 (Patches_Kitchen's UpdateLightState prefix); every machine that
///    renders shows SC's look from it (ScLookSpec: a flame on each burner - the first keeps the particle's light - and a quiet
///    fire loop for gas, a warm glow for electric). The blocks set no ParticleName: the burners are model-local offsets, so
///    one coordinate system places all of them.
///  - Heat like a campfire while it cooks (HeatMapStrength), no warmth buff (no ActiveRadiusEffects).
/// Block properties (all optional): StoveEnergy (gas|power, default gas), StoveFuel (item names, default ammoGasCan),
/// StoveFlameParticle (default candle_flame), StoveFlames (model-local offsets x,y,z;x,y,z), StoveFlameColor (r,g,b[,a]: the
/// flame particles' start color, round kf1), StoveFlameLight (r,g,b: the first flame's light), StoveLoop (a sounds.xml loop),
/// StoveGlow (r,g,b,range,intensity: 0-1 colors) and StoveGlowOffset (x,y,z).
/// </summary>
[Preserve]
public class BlockScStove : BlockWorkstation
{
    public bool UsesPower;
    public readonly List<string> Fuel = new List<string>();
    public SurvivorCommunity.ScLookSpec Look = new SurvivorCommunity.ScLookSpec();

    public bool UsesGas { get { return !UsesPower; } }

    public override void Init()
    {
        base.Init();
        string energy = Prop("StoveEnergy");
        UsesPower = energy != null && string.Equals(energy, "power", StringComparison.OrdinalIgnoreCase);
        Fuel.Clear();
        foreach (string f in (Prop("StoveFuel") ?? "ammoGasCan").Split(','))
            if (f.Trim().Length > 0) Fuel.Add(f.Trim());
        var look = new SurvivorCommunity.ScLookSpec();
        look.Loop = Prop("StoveLoop");
        string flames = Prop("StoveFlames");
        if (flames != null)
        {
            var at = new List<Vector3>();
            foreach (string part in flames.Split(';'))
            {
                Vector3 v;
                if (TryVec(part, out v)) at.Add(v);
                else if (part.Trim().Length > 0) SurvivorCommunity.ScLog.Warn("block " + GetBlockName() + ": StoveFlames entry '" + part + "' is not x,y,z - left out");
            }
            if (at.Count > 0)
            {
                look.Flames = at.ToArray();
                look.FlameParticle = Prop("StoveFlameParticle") ?? "candle_flame";
                Color c;
                string tint = Prop("StoveFlameColor");
                if (tint != null)
                {
                    if (TryColor(tint, out c)) { look.FlameTint = true; look.FlameColor = c; }
                    else SurvivorCommunity.ScLog.Warn("block " + GetBlockName() + ": StoveFlameColor '" + tint + "' is not r,g,b or r,g,b,a - the particle's own color");
                }
                string light = Prop("StoveFlameLight");
                if (light != null)
                {
                    if (TryColor(light, out c)) { look.FlameLightTint = true; look.FlameLight = new Color(c.r, c.g, c.b); }
                    else SurvivorCommunity.ScLog.Warn("block " + GetBlockName() + ": StoveFlameLight '" + light + "' is not r,g,b - the particle's own light color");
                }
            }
        }
        string glow = Prop("StoveGlow");
        if (glow != null)
        {
            string[] g = glow.Split(',');
            float r, gr, b, range, intensity;
            if (g.Length == 5 && F(g[0], out r) && F(g[1], out gr) && F(g[2], out b) && F(g[3], out range) && F(g[4], out intensity))
            {
                look.Glow = true;
                look.GlowColor = new Color(Mathf.Clamp01(r), Mathf.Clamp01(gr), Mathf.Clamp01(b));
                look.GlowRange = Mathf.Clamp(range, 0.1f, 10f);
                look.GlowIntensity = Mathf.Clamp(intensity, 0f, 8f);
                Vector3 off;
                if (TryVec(Prop("StoveGlowOffset") ?? "", out off)) look.GlowOffset = off;
            }
            else SurvivorCommunity.ScLog.Warn("block " + GetBlockName() + ": StoveGlow '" + glow + "' is not r,g,b,range,intensity - no glow");
        }
        Look = look;
    }

    /// <summary>May this item go into the stove's fuel slot (StoveFuel; a power stove takes none)?</summary>
    public bool AllowsFuel(ItemValue _item)
    {
        if (UsesPower || _item == null || _item.IsEmpty()) return false;
        ItemClass ic = _item.ItemClass;
        string name = ic != null ? ic.GetItemName() : null;
        if (name == null) return false;
        for (int i = 0; i < Fuel.Count; i++)
            if (string.Equals(Fuel[i], name, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    /// <summary>The first fuel item's name (the window's grayed preview and 0-XNPCCore's list).</summary>
    public string FirstFuel { get { return Fuel.Count > 0 ? Fuel[0] : "ammoGasCan"; } }

    /// <summary>Does it cook now, as far as power goes (a gas stove always may; an electric one while a powered plug touches it)?</summary>
    public bool HasPower(WorldBase _world, Vector3i _pos, BlockValue _bv)
    {
        return !UsesPower || SurvivorCommunity.ScKitchen.IsPlugged(_world, _pos, _bv);
    }

    public override void OnBlockValueChanged(WorldBase _world, Chunk _chunk, Vector3i _blockPos, BlockValue _oldBlockValue, BlockValue _newBlockValue)
    {
        base.OnBlockValueChanged(_world, _chunk, _blockPos, _oldBlockValue, _newBlockValue);
        if (_newBlockValue.ischild || !Look.Any || GameManager.IsDedicatedServer || !ThreadManager.IsMainThread()) return;
        try
        {
            BlockEntityData bed = _chunk != null ? _chunk.GetBlockEntity(_blockPos) : null;
            if (bed != null && bed.bHasTransform && bed.transform != null) Show(bed.transform, IsLit(_newBlockValue));
        }
        catch (Exception e)
        {
            SurvivorCommunity.ScLog.Once("stove-changed", e);
        }
    }

    /// <summary>The model was taken from the pool and activated for this block: its look from the lit state.</summary>
    public override void OnBlockEntityTransformAfterActivated(WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, BlockEntityData _ebcd)
    {
        base.OnBlockEntityTransformAfterActivated(_world, _blockPos, _blockValue, _ebcd);
        if (_blockValue.ischild || !Look.Any || GameManager.IsDedicatedServer) return;
        try
        {
            if (_ebcd != null && _ebcd.transform != null) Show(_ebcd.transform, IsLit(_blockValue));
        }
        catch (Exception e)
        {
            SurvivorCommunity.ScLog.Once("stove-model", e);
        }
    }

    /// <summary>
    /// The chunk loaded (the server): a frame later its Kitchen level (meta2) may only go down - to 0 when it no longer lies in a
    /// Kitchen's site (ScKitchen.CheckLoaded); the home scan raises it. A frame later for BlockScPoweredProp's reason: this runs
    /// inside the chunk layer's load loop.
    /// </summary>
    public override void OnBlockLoaded(WorldBase _world, Vector3i _blockPos, BlockValue _blockValue)
    {
        base.OnBlockLoaded(_world, _blockPos, _blockValue);
        try
        {
            if (_blockValue.ischild || _blockValue.meta2 == 0 || !ThreadManager.IsMainThread() || _world.IsEditor()) return;
            ConnectionManager cm = SingletonMonoBehaviour<ConnectionManager>.Instance;
            GameManager gm = GameManager.Instance;
            if (cm == null || !cm.IsServer || gm == null) return;
            gm.StartCoroutine(CheckLater(_world, _blockPos));
        }
        catch (Exception e)
        {
            SurvivorCommunity.ScLog.Once("stove-loaded", e);
        }
    }

    private System.Collections.IEnumerator CheckLater(WorldBase _world, Vector3i _blockPos)
    {
        yield return null;
        try
        {
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.World != null && ReferenceEquals(gm.World, _world)) SurvivorCommunity.ScKitchen.CheckLoaded(gm.World, _blockPos);
        }
        catch (Exception e)
        {
            SurvivorCommunity.ScLog.Once("stove-loaded-later", e);
        }
    }

    /// <summary>Vanilla's line, and for an electric stove with no powered plug against it, what it needs.</summary>
    public override string GetActivationText(WorldBase _world, BlockValue _blockValue, Vector3i _blockPos, EntityAlive _entityFocusing)
    {
        string s = base.GetActivationText(_world, _blockValue, _blockPos, _entityFocusing);
        try
        {
            if (UsesPower && !HasPower(_world, _blockPos, _blockValue)) s += "\n" + Localization.Get("scStoveNoPowerHint");
        }
        catch (Exception e)
        {
            SurvivorCommunity.ScLog.Once("stove-text", e);
        }
        return s;
    }

    private void Show(Transform _model, bool _on)
    {
        SurvivorCommunity.ScPoweredLook look = _model.GetComponent<SurvivorCommunity.ScPoweredLook>();
        if (look == null) look = _model.gameObject.AddComponent<SurvivorCommunity.ScPoweredLook>();
        look.Show(Look, _on);
    }

    private string Prop(string _name)
    {
        string v;
        if (!Properties.Values.TryGetValue(_name, out v) || v == null) return null;
        v = v.Trim();
        return v.Length > 0 ? v : null;
    }

    private static bool F(string s, out float v)
    {
        return float.TryParse((s ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
    }

    /// <summary>Round kf1: "r,g,b" or "r,g,b,a", each 0-1 (clamped; alpha 1 when left out).</summary>
    private static bool TryColor(string s, out Color c)
    {
        c = Color.white;
        string[] p = (s ?? "").Split(',');
        float r, g, b, a = 1f;
        if ((p.Length != 3 && p.Length != 4) || !F(p[0], out r) || !F(p[1], out g) || !F(p[2], out b) || (p.Length == 4 && !F(p[3], out a))) return false;
        c = new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), Mathf.Clamp01(a));
        return true;
    }

    private static bool TryVec(string s, out Vector3 v)
    {
        v = Vector3.zero;
        string[] p = (s ?? "").Split(',');
        float x, y, z;
        if (p.Length != 3 || !F(p[0], out x) || !F(p[1], out y) || !F(p[2], out z)) return false;
        v = new Vector3(x, y, z);
        return true;
    }
}
