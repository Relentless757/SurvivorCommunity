using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round KS1: what a block's on look changes on its model - PW1's powered props (BlockScPoweredProp builds one from its
    /// properties), KS1's stoves (BlockScStove: flames and a fire loop for gas, a warm glow for electric, only while cooking) and
    /// the fridges whose hum follows the appliance plug (Patches_Kitchen). One instance per block type, made once in its Init.
    /// </summary>
    public sealed class ScLookSpec
    {
        /// <summary>PW1's PoweredEmission: the model's emission black while off, the material's own while on.</summary>
        public bool Emission;
        /// <summary>PW1's PoweredChild: a child of the model active only while on.</summary>
        public string Child;
        /// <summary>A sounds.xml loop played from the model only while on (PW1's PoweredLoop; a gas stove's quiet fire).</summary>
        public string Loop;
        /// <summary>PW1's MuteModelAudio: the model's own AudioPlayers silent while off (a fridge's hum).</summary>
        public bool MuteModelAudio;
        /// <summary>Round KS1: copies of this vanilla particle (ParticleEffect's name, no p_) at Flames, model-local, only while on.</summary>
        public string FlameParticle;
        public Vector3[] Flames;
        /// <summary>Round kf1: when FlameTint, every flame copy's particles start with FlameColor (r,g,b,a: the gas stoves' blue);
        /// when FlameLightTint, the first copy's kept light takes FlameLight.</summary>
        public bool FlameTint, FlameLightTint;
        public Color FlameColor = Color.white, FlameLight = Color.white;
        /// <summary>Round KS1: a point light at GlowOffset (model-local) only while on.</summary>
        public bool Glow;
        public Color GlowColor = new Color(1f, 0.55f, 0.25f);
        public float GlowRange = 1.5f, GlowIntensity = 1.2f;
        public Vector3 GlowOffset;

        /// <summary>Does it change the model at all (else no component is ever added)?</summary>
        public bool Any
        {
            get { return Emission || MuteModelAudio || Child != null || Loop != null || Glow || (FlameParticle != null && Flames != null && Flames.Length > 0); }
        }
    }

    /// <summary>
    /// Round PW1: the on or off look of one powered SC prop's model (BlockScPoweredProp), added to the model's root the first
    /// time the block shows it. Never on a dedicated server (the block never calls it there). Round KS1: it takes a look
    /// description (ScLookSpec), so the stoves' flames and glow and the fridge hum share the pooling and undo code; its own
    /// flame copies and glow light are destroyed when the model is pooled (vanilla's decor gas ranges and fridges use the same
    /// prefabs).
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
        private const string LoopName = "ScPoweredLoop", GlowName = "ScStoveGlow", FlameName = "ScStoveFlame";
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int EmissionMultiplyId = Shader.PropertyToID("_EmissionMultiply");
        private static MaterialPropertyBlock mpb;
        private static readonly List<Renderer> rendererBuf = new List<Renderer>();
        private static readonly List<AudioPlayer> audioBuf = new List<AudioPlayer>();

        /// <summary>The look this model shows now; null while the model is pooled (or not yet shown).</summary>
        private ScLookSpec owner;
        private bool dark, hasMultiply;
        private Color onColor;
        private float onMultiply;
        private readonly List<Renderer> darkened = new List<Renderer>();
        private readonly List<AudioPlayer> muted = new List<AudioPlayer>();
        private AudioPlayer loop;
        private Transform child;
        private string childName;
        private bool childTouched, childWasActive;
        private readonly List<GameObject> flames = new List<GameObject>();
        private string flamesFor;
        private Light glow;

        public void Show(BlockScPoweredProp _block, bool _on)
        {
            if (_block != null) Show(_block.Look, _on);
        }

        public void Show(ScLookSpec _spec, bool _on)
        {
            if (_spec == null) return;
            owner = _spec;
            if (_spec.Emission && !_on) Darken();
            else Undarken();
            ShowChild(_spec.Child, _on);
            ShowLoop(_spec.Loop, _on);
            if (_spec.MuteModelAudio && !_on) Mute();
            else Unmute();
            ShowFlames(_spec, _on);
            ShowGlow(_spec, _on);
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
                DropFlames();
                DropGlow();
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

        // ------------------------------------------------------------------------------------------- flames, glow (KS1) ----

        /// <summary>Particles asked for and not loaded (review fix minor 7): looked up once, one warning, never again.</summary>
        private static readonly HashSet<string> missingFlames = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// Copies of the spec's particle (vanilla's loaded prefab, ParticleEffect.GetDynamicTransform) as children of the model at
        /// each offset, active only while on. Only the first copy keeps the particle's light (one light a stove, not one a burner);
        /// made on first use, destroyed when the model is pooled. Round kf1: the spec's tint (FlameColor on every copy's particles,
        /// whose own color over lifetime then keeps only its fading; FlameLight on the kept light) is set as each copy is made
        /// (LightLOD only writes a light's intensity and range, never its color), and every copy skips soft-particle fading
        /// (NoSoftFade). A particle the game did not load is checked first
        /// (ParticleEffect.IsAvailable): GetDynamicTransform would log an error on every lit stove.
        /// </summary>
        private void ShowFlames(ScLookSpec _spec, bool _on)
        {
            bool want = _spec.FlameParticle != null && _spec.Flames != null && _spec.Flames.Length > 0;
            string key = want ? _spec.FlameParticle + "|" + _spec.Flames.Length + "|" + TintKey(_spec) : null;
            if (flamesFor != key) DropFlames();
            if (!want) return;
            if (flames.Count == 0)
            {
                if (!_on || missingFlames.Contains(_spec.FlameParticle)) return;
                Transform prefab = null;
                try
                {
                    if (ParticleEffect.IsAvailable(_spec.FlameParticle)) prefab = ParticleEffect.GetDynamicTransform(ParticleEffect.ToId(_spec.FlameParticle));
                }
                catch (Exception e) { ScLog.Once("stove-flame-prefab", e); }
                if (prefab == null)
                {
                    missingFlames.Add(_spec.FlameParticle);
                    ScLog.Once("stove-flame-missing-" + _spec.FlameParticle, "stove flames: no particle '" + _spec.FlameParticle + "' is loaded - the extra burners show no flame");
                    return;
                }
                for (int i = 0; i < _spec.Flames.Length; i++)
                {
                    Transform t = Instantiate(prefab, transform, false);
                    t.name = FlameName;
                    t.localPosition = _spec.Flames[i];
                    t.localRotation = Quaternion.identity;
                    if (i > 0) foreach (Light l in t.GetComponentsInChildren<Light>(true)) l.enabled = false;
                    else if (_spec.FlameLightTint) foreach (Light l in t.GetComponentsInChildren<Light>(true)) l.color = _spec.FlameLight;
                    if (_spec.FlameTint)
                        foreach (ParticleSystem ps in t.GetComponentsInChildren<ParticleSystem>(true))
                        {
                            ParticleSystem.MainModule main = ps.main;
                            main.startColor = new ParticleSystem.MinMaxGradient(_spec.FlameColor);
                            KeepFadeOnly(ps);
                        }
                    foreach (ParticleSystemRenderer r in t.GetComponentsInChildren<ParticleSystemRenderer>(true)) NoSoftFade(r);
                    flames.Add(t.gameObject);
                }
                flamesFor = key;
            }
            for (int i = 0; i < flames.Count; i++)
                if (flames[i] != null && flames[i].activeSelf != _on) flames[i].SetActive(_on);
        }

        /// <summary>
        /// Round kf1 (review): a particle's own color over lifetime multiplies its start color (candle_flame goes blue, then
        /// orange), so under a tint it keeps only its fading: every color white, the alpha as it was.
        /// </summary>
        private static void KeepFadeOnly(ParticleSystem _ps)
        {
            ParticleSystem.ColorOverLifetimeModule col = _ps.colorOverLifetime;
            if (!col.enabled) return;
            ParticleSystem.MinMaxGradient g = col.color;
            switch (g.mode)
            {
                case ParticleSystemGradientMode.Gradient:
                    col.color = new ParticleSystem.MinMaxGradient(Whitened(g.gradient));
                    break;
                case ParticleSystemGradientMode.TwoGradients:
                    col.color = new ParticleSystem.MinMaxGradient(Whitened(g.gradientMin), Whitened(g.gradientMax));
                    break;
                case ParticleSystemGradientMode.Color:
                    col.color = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, g.color.a));
                    break;
                case ParticleSystemGradientMode.TwoColors:
                    col.color = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, g.colorMin.a), new Color(1f, 1f, 1f, g.colorMax.a));
                    break;
            }
        }

        private static Gradient Whitened(Gradient _g)
        {
            var w = new Gradient();
            if (_g == null) return w;
            w.mode = _g.mode;
            w.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, _g.alphaKeys);
            return w;
        }

        /// <summary>SC's copies of flame materials without soft-particle fading, one per vanilla material, never destroyed.</summary>
        private static readonly Dictionary<Material, Material> hardFlameMats = new Dictionary<Material, Material>();

        /// <summary>
        /// Round kf1 (review): candle_flame's material fades a particle within 1 m of the surface behind it (soft particles,
        /// keyword _FADING_ON), and a burner's flame sits 3-4 cm over the cooktop, so seen from above it would all but vanish.
        /// The flame copies use SC's copy of the material with that keyword off (made once per material; the vanilla one is
        /// untouched).
        /// </summary>
        private static void NoSoftFade(ParticleSystemRenderer _r)
        {
            Material src = _r.sharedMaterial;
            if (src == null || !src.IsKeywordEnabled("_FADING_ON")) return;
            Material hard;
            if (!hardFlameMats.TryGetValue(src, out hard) || hard == null)
            {
                hard = new Material(src);
                hard.name = src.name + " (SC, no soft fade)";
                hard.DisableKeyword("_FADING_ON");
                if (hard.HasProperty("_SoftParticlesEnabled")) hard.SetFloat("_SoftParticlesEnabled", 0f);
                hardFlameMats[src] = hard;
            }
            _r.sharedMaterial = hard;
        }

        /// <summary>Round kf1: the tint part of the flames' key, so a pooled model shown for a differently tinted stove remakes them.</summary>
        private static string TintKey(ScLookSpec _spec)
        {
            return (_spec.FlameTint ? ColorUtility.ToHtmlStringRGBA(_spec.FlameColor) : "-") + "|"
                + (_spec.FlameLightTint ? ColorUtility.ToHtmlStringRGB(_spec.FlameLight) : "-");
        }

        private void DropFlames()
        {
            for (int i = 0; i < flames.Count; i++)
                if (flames[i] != null) Destroy(flames[i]);
            flames.Clear();
            flamesFor = null;
        }

        /// <summary>A point light (the spec's color, range and intensity, no shadows) at its offset, enabled only while on.</summary>
        private void ShowGlow(ScLookSpec _spec, bool _on)
        {
            if (!_spec.Glow)
            {
                DropGlow();
                return;
            }
            if (glow == null)
            {
                if (!_on) return;
                GameObject go = new GameObject(GlowName);
                go.transform.SetParent(transform, false);
                glow = go.AddComponent<Light>();
                glow.type = LightType.Point;
                glow.shadows = LightShadows.None;
                glow.enabled = false;
            }
            glow.transform.localPosition = _spec.GlowOffset;
            glow.color = _spec.GlowColor;
            glow.range = _spec.GlowRange;
            glow.intensity = _spec.GlowIntensity;
            if (glow.enabled != _on) glow.enabled = _on;
        }

        private void DropGlow()
        {
            if (glow != null) Destroy(glow.gameObject);
            glow = null;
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
