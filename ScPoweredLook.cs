using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round PW1: the on or off look of one powered SC prop's model (BlockScPoweredProp), added to the model's root the first
    /// time the block shows it. Never on a dedicated server (the block never calls it there).
    ///
    /// The game pools block models by prefab (GameObjectPool, keyed by the Model string) and hands a pooled model to the next
    /// block that uses the same prefab: vanilla's radioHam uses the radio station's. So everything here is undone in
    /// OnDisable, which runs when the game pools or destroys the model (Chunk.poolBlockEntityTransform -> SetActive(false)),
    /// and the block's OnBlockEntityTransformAfterActivated shows it again when the model is next used for an SC block:
    ///  - emission: _EmissionColor (and _EmissionMultiply, where the material has it) set through each renderer's
    ///    MaterialPropertyBlock, read-modify-write so what vanilla keeps there stays (UpdateLight's _MacroAO,
    ///    BlockShapeModelEntity's _Damage and tint _Color). UpdateLight copies renderer 0's block to every renderer, so every
    ///    renderer gets the same values: black while off; on, and undone, the model's first emissive material's own values
    ///    (exact for the ham radio: one material, "Game/Entity Tint Mask", on its three LODs). Meant for a model whose
    ///    emission nothing else animates (no LightLOD; a light-like prop uses vanilla's PoweredLight class);
    ///  - the loop: an AudioPlayer (vanilla's) on a child "ScPoweredLoop", enabled only while on. AudioPlayer plays on enable
    ///    and stops on disable and destroy, so a pooled, unloaded, picked-up or destroyed model never leaves the loop behind;
    ///    undone: disabled;
    ///  - muted model audio: the model's own AudioPlayers re-enabled;
    ///  - the powered child: put back as the prefab had it a frame later, from a coroutine on GameManager, unless an SC block
    ///    has taken the model again by then (SetActive on a child while the parent is being deactivated is avoided).
    /// </summary>
    public class ScPoweredLook : MonoBehaviour
    {
        private const string LoopName = "ScPoweredLoop";
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int EmissionMultiplyId = Shader.PropertyToID("_EmissionMultiply");
        private static MaterialPropertyBlock mpb;
        private static readonly List<Renderer> rendererBuf = new List<Renderer>();
        private static readonly List<AudioPlayer> audioBuf = new List<AudioPlayer>();

        /// <summary>The block this model shows now; null while the model is pooled (or not yet shown).</summary>
        private BlockScPoweredProp owner;
        private bool dark, hasMultiply;
        private Color onColor;
        private float onMultiply;
        private readonly List<Renderer> darkened = new List<Renderer>();
        private readonly List<AudioPlayer> muted = new List<AudioPlayer>();
        private AudioPlayer loop;
        private Transform child;
        private string childName;
        private bool childTouched, childWasActive;

        public void Show(BlockScPoweredProp _block, bool _on)
        {
            owner = _block;
            if (_block.PoweredEmission && !_on) Darken();
            else Undarken();
            ShowChild(_block.PoweredChild, _on);
            ShowLoop(_block.PoweredLoop, _on);
            if (_block.MuteModelAudio && !_on) Mute();
            else Unmute();
        }

        /// <summary>Pooled or destroyed: the model back as the prefab made it (see the class summary).</summary>
        private void OnDisable()
        {
            try
            {
                owner = null;
                Undarken();
                if (loop != null) loop.enabled = false;
                Unmute();
                if (childTouched && child != null)
                {
                    GameManager gm = GameManager.Instance;
                    if (gm != null) gm.StartCoroutine(RestoreChildLater());
                }
            }
            catch (Exception e)
            {
                ScLog.Once("powered-look-undo", e);
            }
        }

        // ---------------------------------------------------------------------------------------------------- emission ----

        private static Material Emissive(Renderer _r)
        {
            Material[] mats = _r.sharedMaterials;
            if (mats == null) return null;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null && mats[i].HasProperty(EmissionColorId)) return mats[i];
            return null;
        }

        /// <summary>
        /// Off: black (and multiplier 0) on every renderer of the model, so UpdateLight's copy of renderer 0's block to the
        /// rest keeps them all dark. The on values are the model's first emissive material's, kept for Undarken.
        /// </summary>
        private void Darken()
        {
            if (dark) return;
            GetComponentsInChildren(true, rendererBuf);
            try
            {
                Material m = null;
                for (int i = 0; i < rendererBuf.Count && m == null; i++)
                    if (rendererBuf[i] != null) m = Emissive(rendererBuf[i]);
                if (m == null) return;                                        // nothing emissive: nothing to darken
                onColor = m.GetColor(EmissionColorId);
                hasMultiply = m.HasProperty(EmissionMultiplyId);
                onMultiply = hasMultiply ? m.GetFloat(EmissionMultiplyId) : 0f;
                if (mpb == null) mpb = new MaterialPropertyBlock();
                for (int i = 0; i < rendererBuf.Count; i++)
                {
                    Renderer r = rendererBuf[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(mpb);                                  // keeps _MacroAO, _Damage, _Color (tint)
                    mpb.SetColor(EmissionColorId, Color.black);
                    if (hasMultiply) mpb.SetFloat(EmissionMultiplyId, 0f);
                    r.SetPropertyBlock(mpb);
                    darkened.Add(r);
                }
                dark = true;
            }
            finally
            {
                rendererBuf.Clear();
            }
        }

        /// <summary>On, or undone: the material's own values back in every renderer it darkened (one value per model).</summary>
        private void Undarken()
        {
            if (!dark) return;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            for (int i = 0; i < darkened.Count; i++)
            {
                Renderer r = darkened[i];
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor(EmissionColorId, onColor);
                if (hasMultiply) mpb.SetFloat(EmissionMultiplyId, onMultiply);
                r.SetPropertyBlock(mpb);
            }
            darkened.Clear();
            dark = false;
        }

        // ------------------------------------------------------------------------------------------------------- child ----

        private void ShowChild(string _name, bool _on)
        {
            if (childTouched && _name != childName) RestoreChild();         // another prop (or none) on this model now
            if (_name == null) return;
            if (child == null || childName != _name)
            {
                childName = _name;
                child = FindChild(transform, _name);
                if (child == null)
                {
                    ScLog.Once("powered-child-" + _name, "PoweredChild '" + _name + "' is not a child of model " + name + "; the block shows no child");
                    return;
                }
            }
            if (!childTouched)
            {
                childWasActive = child.gameObject.activeSelf;
                childTouched = true;
            }
            if (child.gameObject.activeSelf != _on) child.gameObject.SetActive(_on);
        }

        private static Transform FindChild(Transform _root, string _name)
        {
            Transform t = _root.Find(_name);                                  // a direct child, or a path like "a/b"
            if (t != null) return t;
            Transform[] all = _root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != _root && all[i].name == _name) return all[i];
            return null;
        }

        private void RestoreChild()
        {
            if (childTouched && child != null && child.gameObject.activeSelf != childWasActive) child.gameObject.SetActive(childWasActive);
            childTouched = false;
        }

        private IEnumerator RestoreChildLater()
        {
            yield return null;
            if (this == null || owner != null) yield break;                   // destroyed, or an SC block has it again
            try
            {
                RestoreChild();
            }
            catch (Exception e)
            {
                ScLog.Once("powered-child-undo", e);
            }
        }

        // -------------------------------------------------------------------------------------------------- loop, mute ----

        private void ShowLoop(string _sound, bool _on)
        {
            if (_sound == null)
            {
                if (loop != null) loop.enabled = false;
                return;
            }
            if (loop == null)
            {
                GameObject go = new GameObject(LoopName);
                go.SetActive(false);
                go.transform.SetParent(transform, false);
                loop = go.AddComponent<AudioPlayer>();
                loop.soundName = _sound;
                loop.enabled = false;
                go.SetActive(true);
            }
            if (loop.soundName != _sound)
            {
                loop.enabled = false;                                         // stops the old sound before the name changes
                loop.soundName = _sound;
            }
            if (loop.enabled != _on) loop.enabled = _on;                      // AudioPlayer: plays on enable, stops on disable
        }

        private void Mute()
        {
            GetComponentsInChildren(true, audioBuf);
            try
            {
                for (int i = 0; i < audioBuf.Count; i++)
                {
                    AudioPlayer ap = audioBuf[i];
                    if (ap == null || ap == loop || !ap.enabled) continue;
                    ap.enabled = false;
                    muted.Add(ap);
                }
            }
            finally
            {
                audioBuf.Clear();
            }
        }

        private void Unmute()
        {
            for (int i = 0; i < muted.Count; i++)
                if (muted[i] != null) muted[i].enabled = true;
            muted.Clear();
        }
    }
}
