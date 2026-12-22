using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL5a (2026-12-21, the user after a first test: "is there any way to make the explosion visually bigger"): the drone
    /// strike's big look. The game's own explosion (MilitaryDroneParticle, 19) still goes off and brings its sound, its light and its
    /// push; on top of it every machine near the blast shows this - a fireball, streaks of fire, a low ring of smaller bursts that
    /// rolls outward, flaming debris, a light, smoke that hangs over the spot and a tall column that stays for about 8 seconds, and
    /// a shaking view. Cosmetic only: no damage, no force, no collider, no sound of its own.
    ///
    /// How big. Explosion 19 looks far smaller than its 124 particle systems: drawn in Unity with the game's own prefab, 40 m away, its
    /// fire is 2 to 3 m in radius and 4 m high, and gone within a second (GameMeters). A scale multiplies that:
    /// MilitaryDroneBlastScale 5 is a look of 15 m in radius, the blast's full-damage radius. At that size (R), measured the same way:
    /// the fireball is about R in radius and as high at 1 s, the streaks and the ring's dust reach 1.2 R, the column stands about 2 R
    /// high and has thinned out by 8 s. About 55 large cards and at most 600 particles in 11 systems, beside the game's own
    /// explosion's 2,000 to 3,700.
    ///
    /// What it is made of: only effects the game ships (Clone), taken from its own explosion prefabs (WorldStaticData.prefabExplosions):
    /// the high-explosive rocket's fireball, back blast, streaks, sparks and fire trails (5), the barrel's and the pipe bomb's ground
    /// bursts (19, 20) and the dynamite's smoke (22). A copy keeps its material, flipbook and curves; its bursts are off and
    /// each big card is emitted by the plan (Plan: when, where, how large in meters, for how long). Every copy's scalingMode is
    /// Hierarchy (the prefabs' Local ignores a parent's scale), its collision off, its shape too when the plan places it. A part a game
    /// update renames or empties is left out with one log line; none left: the game's explosion alone.
    ///
    /// No hitch at the blast. The set (ScDroneBlastRig) is built during the flight - on the host as the strike is called, on a client as
    /// the missile's sound comes (ScWorldSound) - and drawn for a few frames at a scale nobody can see, right before the camera, so its
    /// shaders and textures are ready. Show plays that one, or builds one when none waits. A set nobody shows goes after
    /// UnusedSeconds; one shown, after LifeSeconds; all of them with the world (Reset).
    ///
    /// Everywhere near: the server relays it as the missile's sound (ScWorldSound.At, NetPackageScSound: the place and the scale).
    /// Nothing on a dedicated server. sc mil drone show plays it anywhere, with the game's own explosion shown and heard but not gone off.
    /// </summary>
    public static class ScDroneBlast
    {
        /// <summary>The radius the game's explosion 19 reads at (measured, the class summary): scale 1.</summary>
        public const float GameMeters = 3f;
        /// <summary>The largest scale: 30 m.</summary>
        public const float MaxScale = 10f;
        /// <summary>The radius the rocket's fireball reads at at the prefab's own size (measured the same way).</summary>
        internal const float RocketMeters = 7f;
        /// <summary>A shown set is gone after this long; one nobody showed, after that long (a strike's flight is 122 s at most).</summary>
        internal const float LifeSeconds = 10.5f, UnusedSeconds = 180f;

        /// <summary>The kinds of card the plan emits.</summary>
        internal enum Kind { Fire, Burst, StreakA, StreakB, RingFire, RingDust, Smoke, Column }
        internal const int Kinds = 8;

        /// <summary>One particle of the plan: seconds after the blast, meters from it, its size (before the copy's own size curve), seconds of life, degrees, meters per second.</summary>
        internal struct Card
        {
            public Kind Kind;
            public float After, Size, Life, Degrees;
            public Vector3 At, Speed;
        }

        private static readonly List<ScDroneBlastRig> rigs = new List<ScDroneBlastRig>();
        private static int built, shown, missing;
        private static bool failed;
        /// <summary>The last one's numbers, for sc mil drone (the rig's own count).</summary>
        internal static string Last = "";

        /// <summary>Per world (ModApi), at its start and its end: every set gone.</summary>
        public static void Reset()
        {
            for (int i = rigs.Count - 1; i >= 0; i--)
            {
                try { if (rigs[i] != null) UnityEngine.Object.Destroy(rigs[i].gameObject); }
                catch (Exception e) { ScLog.Once("drone-blast-reset", e); }
            }
            rigs.Clear();
            built = shown = missing = 0;
            failed = false;
            Last = "";
        }

        /// <summary>The radius a scale reads at, in meters. A scale from the net may be anything: held to 0 to MaxScale.</summary>
        public static float Meters(float scale)
        {
            return (float.IsNaN(scale) ? 0f : Mathf.Clamp(scale, 0f, MaxScale)) * GameMeters;
        }

        /// <summary>This scale shows more than the game's own explosion.</summary>
        public static bool Bigger(float scale) { return Meters(scale) > GameMeters * 1.001f; }

        // ------------------------------------------------------------------ in and out ----

        /// <summary>This machine: a set of this size made ready ahead of its blast (nothing on a dedicated server, or when one waits already). Never throws.</summary>
        internal static void Prepare(float scale)
        {
            if (!ScVoice.PlaysHere || failed || !Bigger(scale) || ScCommunity.World == null) return;
            try
            {
                float r = Meters(scale);
                if (Waiting(r) == null) Build(r);
            }
            catch (Exception e)
            {
                failed = true;
                ScLog.Once("drone-blast-build", e);
            }
        }

        /// <summary>
        /// This machine: the look at the blast's point now. gameToo (sc mil drone show): the game's own explosion shown and heard there
        /// first, with nothing behind it. Never throws.
        /// </summary>
        internal static void Show(Vector3 at, float scale, bool gameToo)
        {
            if (!ScVoice.PlaysHere || ScCommunity.World == null) return;
            if (gameToo)
            {
                try { ShowGames(at); }
                catch (Exception e) { ScLog.Once("drone-blast-game", e); }
            }
            Prepare(scale);
            if (failed || !Bigger(scale)) return;
            try
            {
                ScDroneBlastRig rig = Waiting(Meters(scale));
                if (rig == null) return;
                rig.Play(at);
                shown++;
            }
            catch (Exception e)
            {
                failed = true;
                ScLog.Once("drone-blast-show", e);
            }
        }

        private static ScDroneBlastRig Waiting(float radius)
        {
            for (int i = rigs.Count - 1; i >= 0; i--)
            {
                if (rigs[i] == null) { rigs.RemoveAt(i); continue; }          // Unity null: its time was up
                if (!rigs[i].Playing && Mathf.Abs(rigs[i].Radius - radius) < 0.01f) return rigs[i];
            }
            return null;
        }

        /// <summary>The game's own explosion at this place for the eye and the ear alone: its prefab (sound, light, particles), without GameManager's damage, push, noise for zombies or quest event.</summary>
        private static void ShowGames(Vector3 at)
        {
            Transform prefab = GamesOwn(ScMilDrone.Particle());
            if (prefab == null) return;
            GameObject go = UnityEngine.Object.Instantiate(prefab.gameObject, at + Vector3.up * ScMilDrone.Rise() - Origin.position, Quaternion.identity);
            // its loose solid pieces (19: the bottoms of four barrels): a strike's push throws them, and without one they would lie there
            foreach (Rigidbody piece in go.GetComponentsInChildren<Rigidbody>(true)) piece.gameObject.SetActive(false);
            foreach (ExplosionDamageArea area in go.GetComponentsInChildren<ExplosionDamageArea>(true)) UnityEngine.Object.Destroy(area);    // a fire's burning ground
            if (go.GetComponent<TemporaryObject>() == null) UnityEngine.Object.Destroy(go, 15f);
        }

        private static Transform GamesOwn(int n)
        {
            Transform[] have = WorldStaticData.prefabExplosions;
            return have != null && n > 0 && n < have.Length ? have[n] : null;
        }

        // ------------------------------------------------------------------ the set ----

        private static void Build(float radius)
        {
            Stopwatch clock = Stopwatch.StartNew();
            var holder = new GameObject("ScDroneBlast");
            var rig = holder.AddComponent<ScDroneBlastRig>();
            rigs.Add(rig);                                                      // first: a fault below leaves nothing behind (Reset)
            var body = new GameObject("Body");
            body.SetActive(false);                                              // nothing copied under it wakes
            body.transform.SetParent(holder.transform, false);
            rig.Radius = radius;
            rig.Body = body.transform;
            float k = radius / RocketMeters;

            // ---- the cards the plan emits ----
            ParticleSystem[] c = rig.Cards;
            c[(int)Kind.Fire] = CloneCard(body.transform, 5, "v08/Blast_front");
            c[(int)Kind.Burst] = CloneCard(body.transform, 5, "v08/Blast_back_A");
            c[(int)Kind.StreakA] = CloneCard(body.transform, 5, "v08/trail_Y_coreBlast_v01");
            c[(int)Kind.StreakB] = CloneCard(body.transform, 5, "v08/trail_Y_coreBlast_v02");
            c[(int)Kind.RingFire] = CloneCard(body.transform, 19, "v06/groundDetector_card/groundDust");
            c[(int)Kind.RingDust] = CloneCard(body.transform, 20, "groundDetector_card_C/groundBlast_C");
            ParticleSystem smoke = c[(int)Kind.Smoke] = CloneCard(body.transform, 22, "v010/coreExplosion/coreBlast_mainBlast");
            if (smoke != null)
            {
                // from the flipbook's smoke on (its first third is fire), fading in out of the fireball, darker than the dynamite's dust
                Frames(smoke, 0.36f);
                Fade(smoke, 0.62f, 0.5f, 0.12f, 0.95f, 0.5f);
                Glow(smoke, 1.5f, 0.12f);
                Sizes(smoke, 0.55f, 1.15f);
                Front(smoke, 0);
            }
            ParticleSystem column = c[(int)Kind.Column] = CloneCard(body.transform, 5, "v08/trail_Y_coreBlast_v01");
            if (column != null)
            {
                Frames(column, 0.2f);
                Fade(column, 0.42f, 0.2f, 0.1f, 1f, 0.6f);
                Glow(column, 0.5f, 0.2f);
                Sizes(column, 0.7f, 1.15f);
                Front(column, 0);
                ParticleSystemRenderer r = column.GetComponent<ParticleSystemRenderer>();
                r.pivot = new Vector3(0f, 0.4f, 0f);                            // it stands on its spot
            }

            // ---- the small things, which emit themselves as they are played ----
            ParticleSystem sparks = Clone(body.transform, 5, "v08/part_Sparks_A_pS", null);
            if (sparks != null)
            {
                sparks.transform.localScale = Vector3.one * k;
                Burst(sparks, 120);
                Life(sparks, 1f, 3.5f);
                rig.Loose.Add(sparks);
            }
            ParticleSystem debris = Clone(body.transform, 5, "v08/exp_Trails_fireTip", "smokeTrail_A");
            if (debris != null)
            {
                debris.transform.localScale = Vector3.one * k;
                Burst(debris, 10);
                Life(debris, 0.8f, 2f);
                ParticleSystem.ShapeModule shape = debris.shape;                // up and outward, none into the ground
                shape.shapeType = ParticleSystemShapeType.Hemisphere;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                shape.radius = 1f;
                foreach (ParticleSystem trail in debris.GetComponentsInChildren<ParticleSystem>(true))
                {
                    if (trail == debris) continue;
                    // puffs left hanging behind each piece: the rocket's own are drawn stretched, and at this size that is a wire
                    Life(trail, 1.2f, 2.6f);
                    ParticleSystem.MainModule m = trail.main;
                    m.maxParticles = 400;
                    m.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2f);
                    ParticleSystem.EmissionModule e = trail.emission;
                    e.rateOverTime = 40f;
                    Sizes(trail, 0.5f, 1.3f);
                    ParticleSystem.InheritVelocityModule with = trail.inheritVelocity;
                    with.enabled = false;
                    ParticleSystemRenderer drawn = trail.GetComponent<ParticleSystemRenderer>();
                    drawn.renderMode = ParticleSystemRenderMode.Billboard;
                    // the grenade's gray dust in the place of the rocket's smoke, whose material is tinted red
                    Transform gray = GamesOwn(20) != null ? GamesOwn(20).Find("coreBlast_outwardDust_secondaryBlast") : null;
                    ParticleSystemRenderer dust = gray != null ? gray.GetComponent<ParticleSystemRenderer>() : null;
                    if (dust != null && dust.sharedMaterial != null)
                    {
                        ParticleSystem.TextureSheetAnimationModule to = trail.textureSheetAnimation, from = gray.GetComponent<ParticleSystem>().textureSheetAnimation;
                        to.numTilesX = from.numTilesX;
                        to.numTilesY = from.numTilesY;
                        drawn.sharedMaterial = dust.sharedMaterial;
                    }
                }
                rig.Loose.Add(debris);
            }

            int cards = 0;
            for (int i = 0; i < c.Length; i++) if (c[i] != null) cards++;
            if (cards == 0)
            {
                failed = true;
                rigs.Remove(rig);
                UnityEngine.Object.Destroy(holder);
                ScLog.Warn("drone blast: none of the game's explosion parts were found - the drone strike shows the game's own explosion alone");
                return;
            }

            var lit = new GameObject("Light");
            lit.transform.SetParent(body.transform, false);
            lit.transform.localPosition = new Vector3(0f, radius * 0.35f, 0f);
            Light light = lit.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.72f, 0.45f);                          // the game's own explosion light's
            light.range = Mathf.Min(radius * 3f, 70f);
            light.shadows = LightShadows.None;
            light.intensity = 0f;
            light.enabled = false;
            rig.Glow = light;
            rig.Systems = body.GetComponentsInChildren<ParticleSystem>(true);
            built++;
            rig.BuildMs = (float)clock.Elapsed.TotalMilliseconds;
            rig.Warm();
        }

        /// <summary>A copy of one part of one of the game's explosions, for the plan to emit: no bursts, shape or drift of its own, seconds of life in real time.</summary>
        private static ParticleSystem CloneCard(Transform under, int explosion, string path)
        {
            ParticleSystem ps = Clone(under, explosion, path, null);
            if (ps == null) return null;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;
            ParticleSystem.VelocityOverLifetimeModule drift = ps.velocityOverLifetime;
            drift.enabled = false;
            ParticleSystem.MainModule main = ps.main;
            main.simulationSpeed = 1f;                                          // the rocket's fireball runs at 2
            main.maxParticles = 64;
            main.gravityModifier = 0f;
            return ps;
        }

        /// <summary>
        /// A copy of one part of one of the game's explosions (its path in the prefab) under an inactive parent. Only the particle system, its
        /// renderer and, with keep, the child of that name (a sub-emitter) are left. Null, with one log line: the game has no such
        /// part, or it has no material or mesh to draw with (some of its prefabs have lost theirs).
        /// </summary>
        private static ParticleSystem Clone(Transform under, int explosion, string path, string keep)
        {
            Transform prefab = GamesOwn(explosion), part = prefab != null ? prefab.Find(path) : null;
            ParticleSystemRenderer drawn = part != null ? part.GetComponent<ParticleSystemRenderer>() : null;
            if (drawn == null || drawn.sharedMaterial == null || part.GetComponent<ParticleSystem>() == null
                || (drawn.renderMode == ParticleSystemRenderMode.Mesh && drawn.mesh == null))
            {
                missing++;
                ScLog.Once("drone-blast-part-" + explosion + "-" + path, "drone blast: the game's explosion " + explosion + " has no usable " + path + " - left out");
                return null;
            }
            GameObject go = UnityEngine.Object.Instantiate(part.gameObject, under, false);
            go.name = part.name;
            go.SetActive(true);
            Transform t = go.transform;
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;                              // the prefabs lay some on their back; the plan is in the world's axes
            t.localScale = Vector3.one;
            ParticleSystem ps = go.GetComponent<ParticleSystem>();
            ParticleSystem.SubEmittersModule subs = ps.subEmitters;
            if (subs.enabled)
            {
                for (int i = subs.subEmittersCount - 1; i >= 0; i--)
                {
                    ParticleSystem sub = subs.GetSubEmitterSystem(i);
                    if (keep == null || sub == null || sub.name != keep) subs.RemoveSubEmitter(i);
                }
                if (subs.subEmittersCount == 0) subs.enabled = false;
            }
            for (int i = t.childCount - 1; i >= 0; i--)
                if (keep == null || t.GetChild(i).name != keep) UnityEngine.Object.DestroyImmediate(t.GetChild(i).gameObject);
            foreach (Component c in go.GetComponentsInChildren<Component>(true))    // a part with a body, a collider, a sound or a script on it: not here
                if (c != null && !(c is Transform) && !(c is ParticleSystem) && !(c is ParticleSystemRenderer)) UnityEngine.Object.DestroyImmediate(c);
            foreach (ParticleSystem s in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.MainModule main = s.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;     // the set moves with the world's origin
                main.playOnAwake = false;
                main.stopAction = ParticleSystemStopAction.None;
                ParticleSystem.CollisionModule collision = s.collision;
                collision.enabled = false;
                ParticleSystem.TriggerModule trigger = s.trigger;
                trigger.enabled = false;
                ParticleSystem.LightsModule lights = s.lights;
                lights.enabled = false;
                ParticleSystemRenderer r = s.GetComponent<ParticleSystemRenderer>();
                if (r != null) r.maxParticleSize = 10f;                         // in screen heights: a card this large is cut to 0.5 or 2 by the prefabs'
            }
            return ps;
        }

        // ---- the copies' curves ----

        /// <summary>The flipbook from this share of its frames to its end over the particle's life.</summary>
        private static void Frames(ParticleSystem ps, float from)
        {
            ParticleSystem.TextureSheetAnimationModule sheet = ps.textureSheetAnimation;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, from, 1f, 1f));
        }

        /// <summary>Gray from first to last over the life; the alpha up to top by fadeIn, 0.9 of it at late, then out.</summary>
        private static void Fade(ParticleSystem ps, float first, float last, float fadeIn, float top, float late)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(first, first, first), 0f), new GradientColorKey(new Color(last, last, last), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(top, fadeIn), new GradientAlphaKey(top * 0.9f, late), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(g);
        }

        /// <summary>How strongly the flipbook's fire glows (the first custom value of the game's gas shader), out by this share of the life.</summary>
        private static void Glow(ParticleSystem ps, float strength, float gone)
        {
            ParticleSystem.CustomDataModule data = ps.customData;
            if (!data.enabled || data.GetMode(ParticleSystemCustomData.Custom1) != ParticleSystemCustomDataMode.Vector) return;
            data.SetVector(ParticleSystemCustomData.Custom1, 0, new ParticleSystem.MinMaxCurve(strength, AnimationCurve.Linear(0f, 1f, gone, 0f)));
        }

        private static void Sizes(ParticleSystem ps, float first, float last)
        {
            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, first, 0f, 2f * (last - first)), new Keyframe(1f, last, 0f, 0f)));
        }

        private static void Front(ParticleSystem ps, int order)
        {
            ps.GetComponent<ParticleSystemRenderer>().sortingOrder = order;     // behind the fireball (1) while it lasts
        }

        private static void Burst(ParticleSystem ps, int count)
        {
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            ParticleSystem.MainModule main = ps.main;
            main.maxParticles = count;
        }

        private static void Life(ParticleSystem ps, float from, float to)
        {
            ParticleSystem.MainModule main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(from, to);
        }

        // ------------------------------------------------------------------ the plan ----

        private static float Some(float from, float to) { return UnityEngine.Random.Range(from, to); }

        /// <summary>
        /// The blast's cards in the order of their time, for a look of this radius (R) at this place (the blast's point, half a block over
        /// the ground). The first four kinds' sizes are the prefab's own times R / RocketMeters; the rest are shares of R.
        /// </summary>
        internal static void Plan(World w, Vector3 at, float R, ParticleSystem[] c, List<Card> into)
        {
            into.Clear();
            float k = R / RocketMeters, ground = -0.5f;
            // the fireball: three clouds and the star of fire behind them, about R wide at 1 s, smoke by 1.5 s
            for (int i = 0; i < 3; i++)
                Add(into, Kind.Fire, 0f, new Vector3(Some(-0.12f, 0.12f) * R, Some(0.05f, 0.18f) * R, Some(-0.12f, 0.12f) * R), Some(5f, 6f) * k, Some(1.4f, 1.75f), Some(-35f, 35f), Vector3.zero);
            Add(into, Kind.Burst, 0f, new Vector3(0f, 0.12f * R, 0f), Some(5.5f, 6.5f) * k, Some(2.6f, 3f), Some(-45f, 45f), Vector3.zero);
            // eight streaks of fire, fanned over the upper half
            for (int i = 0; i < 8; i++)
                Add(into, i % 2 == 0 ? Kind.StreakB : Kind.StreakA, 0f, new Vector3(Some(-0.04f, 0.04f) * R, ground, Some(-0.04f, 0.04f) * R),
                    Some(8f, 12f) * k, Some(2f, 4f), -66f + 132f * (i + Some(0.2f, 0.8f)) / 8f, Vector3.zero);
            // the low ring: 6, 9 and 12 ground bursts, each circle further out and a little later, all sliding on outward; every third is dust alone
            for (int ring = 0; ring < 3; ring++)
            {
                int n = 6 + 3 * ring;
                float after = 0.05f + 0.125f * ring, circle = (0.3f + 0.25f * ring) * R, turn = Some(0f, 2f * Mathf.PI);
                for (int i = 0; i < n; i++)
                {
                    float a = turn + 2f * Mathf.PI * i / n + Some(-0.15f, 0.15f), away = circle * Some(0.93f, 1.07f), y;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    if (!GroundAt(w, at, dir * away, R, out y)) continue;
                    Kind kind = i % 3 == 0 ? Kind.RingDust : Kind.RingFire;
                    Add(into, kind, Mathf.Max(0f, after + Some(-0.03f, 0.03f)), dir * away + new Vector3(0f, y, 0f), Some(0.55f, 0.72f) * R / CardWidth(c[(int)kind]), Some(1.7f, 2.5f), 0f, dir * (0.16f * R));
                }
            }
            // dust that hangs low round the spot after the ring has gone out
            for (int i = 0; i < 6; i++)
            {
                float a = 2f * Mathf.PI * i / 6f + Some(-0.4f, 0.4f), y;
                Vector3 off = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (Some(0.2f, 0.5f) * R);
                if (GroundAt(w, at, off, R, out y))
                    Add(into, Kind.RingDust, Some(0.6f, 1f), off + new Vector3(0f, y, 0f), Some(0.8f, 1.1f) * R / CardWidth(c[(int)Kind.RingDust]), Some(3.5f, 5f), 0f, off * 0.12f);
            }
            // the smoke that stays: a dark mass over the spot, rising slowly
            for (int i = 0; i < 5; i++)
            {
                float a = 2f * Mathf.PI * i / 5f + Some(-0.4f, 0.4f), away = Some(0.1f, 0.35f) * R;
                Add(into, Kind.Smoke, Some(0.7f, 1.1f), new Vector3(away * Mathf.Cos(a), Some(0.12f, 0.32f) * R, away * Mathf.Sin(a)), Some(1.3f, 1.7f) * R, Some(4.5f, 6.5f), Some(-35f, 35f), new Vector3(0f, 0.05f * R, 0f));
            }
            // and the column, about 2 R high, thinning out by 9 s
            for (int i = 0; i < 5; i++)
                Add(into, Kind.Column, Some(0.3f, 0.8f), new Vector3(Some(-0.16f, 0.16f) * R, ground, Some(-0.16f, 0.16f) * R), Some(1.7f, 2.6f) * R, Some(6f, 9f), Some(-8f, 8f), Vector3.zero);
            into.Sort((p, q) => p.After.CompareTo(q.After));
        }

        private static void Add(List<Card> into, Kind kind, float after, Vector3 at, float size, float life, float degrees, Vector3 speed)
        {
            into.Add(new Card { Kind = kind, After = after, At = at, Size = size, Life = life, Degrees = degrees, Speed = speed });
        }

        /// <summary>The ground bursts are drawn on a mesh a tenth of a meter wide: its width, so a size can be given in meters (1: a plain card).</summary>
        private static float CardWidth(ParticleSystem ps)
        {
            ParticleSystemRenderer r = ps != null ? ps.GetComponent<ParticleSystemRenderer>() : null;
            if (r == null || r.renderMode != ParticleSystemRenderMode.Mesh || r.mesh == null) return 1f;
            float width = r.mesh.bounds.size.x;
            return width > 0.001f ? width : 1f;
        }

        /// <summary>The ground's height under a burst of the ring, from the blast's point. False: not loaded, or a drop or a wall (a roof's edge) no blast would roll over.</summary>
        private static bool GroundAt(World w, Vector3 at, Vector3 off, float R, out float y)
        {
            y = 0f;
            int x = Mathf.FloorToInt(at.x + off.x), z = Mathf.FloorToInt(at.z + off.z), top;
            if (w == null || w.GetChunkSync(World.toChunkXZ(x), World.toChunkXZ(z)) == null || !ScMilDrone.TopOf(w, x, z, out top)) return false;
            y = top + 1f - at.y;
            return Mathf.Abs(y + 0.5f) <= Mathf.Max(4f, 0.35f * R);
        }

        // ------------------------------------------------------------------ for sc mil drone ----

        /// <summary>This session's counts and the last one's numbers.</summary>
        internal static string Report()
        {
            if (!ScVoice.PlaysHere) return "not shown here (a dedicated server)";
            return shown + " shown here, " + built + " built" + (missing > 0 ? ", " + missing + " part(s) missing" : "") + (failed ? ", OFF after a fault (see the log)" : "") + (Last.Length > 0 ? "; the last: " + Last : "");
        }
    }

    /// <summary>
    /// Round MIL5a: one set of the drone blast's look (ScDroneBlast.Build). Warm: drawn for WarmFrames frames, far too small to see,
    /// in front of the camera; then hidden until Play. Playing: it keeps its place in the world (the origin moves with the
    /// player), emits the plan's cards as they come due, fades its light and shakes the local player's view, then goes. All of it on
    /// the game's clock: a paused game holds it.
    /// The shake is the camera's second shake, the one the game uses for a hit taken and a horde's arrival (vp_FPCamera.ShakeSpeed2 and
    /// ShakeAmplitude2, first and third person): the horde's strength at its strongest, within 1.7 R of the blast, down to
    /// nothing at 8 R. Unlike the game's it dies away and ends at zero, so the view comes back to where it was.
    /// </summary>
    public class ScDroneBlastRig : MonoBehaviour
    {
        private const int WarmFrames = 4;
        private const float WarmScale = 0.00005f, ShakeSpeed = 5f, ShakeTop = 50f, ShakeSeconds = 1.3f, ShakeRest = 0.15f, LightSeconds = 2f, LightTop = 6f;

        internal float Radius, BuildMs;
        internal Transform Body;
        internal Light Glow;
        internal readonly ParticleSystem[] Cards = new ParticleSystem[ScDroneBlast.Kinds];
        /// <summary>The copies that emit by themselves as they are played.</summary>
        internal readonly List<ParticleSystem> Loose = new List<ParticleSystem>();
        internal ParticleSystem[] Systems = new ParticleSystem[0];
        internal bool Playing { get; private set; }

        private readonly List<ScDroneBlast.Card> plan = new List<ScDroneBlast.Card>();
        private int next, warming, peak, frames;
        private float started, builtAt, worst;
        private Vector3 at;
        private float shake;
        private bool shaking, reported;
        private vp_FPCamera shaken;

        /// <summary>Built: a few frames before the camera, too small to see. With no camera (yet): only hidden.</summary>
        internal void Warm()
        {
            builtAt = Time.time;
            EntityPlayerLocal p = ScCommunity.LocalPlayer;
            if (p == null || p.playerCamera == null) return;
            Body.localScale = Vector3.one * WarmScale;
            transform.position = Before(p.playerCamera.transform);
            Body.gameObject.SetActive(true);
            for (int i = 0; i < Loose.Count; i++) Loose[i].Play(true);
            for (int i = 0; i < Cards.Length; i++)
                if (Cards[i] != null) Emit(new ScDroneBlast.Card { Kind = (ScDroneBlast.Kind)i, Size = Radius, Life = 1f });
            warming = WarmFrames;
        }

        private static Vector3 Before(Transform camera) { return camera.position + camera.forward * 3f; }

        /// <summary>The blast, here and now (the world position of its point).</summary>
        internal void Play(Vector3 where)
        {
            warming = 0;
            Playing = true;
            at = where;
            started = Time.time;
            next = 0;
            transform.position = at - Origin.position;
            Body.localScale = Vector3.one;
            for (int i = 0; i < Systems.Length; i++) if (Systems[i] != null) Systems[i].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            Body.gameObject.SetActive(true);
            ScDroneBlast.Plan(ScCommunity.World, at, Radius, Cards, plan);
            for (int i = 0; i < Loose.Count; i++) Loose[i].Play(true);
            if (Glow != null) Glow.enabled = true;
            StartShake();
            Step(0f);
        }

        private void Emit(ScDroneBlast.Card c)
        {
            ParticleSystem ps = Cards[(int)c.Kind];
            if (ps == null) return;
            if (!ps.isPlaying) ps.Play(false);
            var p = new ParticleSystem.EmitParams { position = c.At, velocity = c.Speed, startSize = c.Size, startLifetime = c.Life };
            if (c.Degrees != 0f) p.rotation = c.Degrees;
            ps.Emit(p, 1);
        }

        private void Update()
        {
            try { Tick(); }
            catch (Exception e)
            {
                ScLog.Once("drone-blast-rig", e);
                Destroy(gameObject);                                            // never the same fault every frame
            }
        }

        private void Tick()
        {
            if (!Playing)
            {
                if (warming > 0 && --warming == 0)
                {
                    for (int i = 0; i < Systems.Length; i++) if (Systems[i] != null) Systems[i].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    Body.gameObject.SetActive(false);
                }
                if (Time.time - builtAt > ScDroneBlast.UnusedSeconds) Destroy(gameObject);      // the strike was called off
                return;
            }
            float t = Time.time - started;
            if (t > 0f && t < 2.5f)
            {
                frames++;
                worst = Mathf.Max(worst, Time.unscaledDeltaTime);
            }
            Step(t);
            int n = 0;
            for (int i = 0; i < Systems.Length; i++) if (Systems[i] != null) n += Systems[i].particleCount;
            peak = Mathf.Max(peak, n);
            if (!reported && t >= 2.5f)
            {
                reported = true;
                ScDroneBlast.Last = Radius.ToString("0.#", CultureInfo.InvariantCulture) + " m in radius, " + plan.Count + " cards in " + Systems.Length + " particle systems, " + peak
                                    + " particles at the peak; built in " + BuildMs.ToString("0.0", CultureInfo.InvariantCulture) + " ms, the slowest of its first " + frames + " frames "
                                    + (worst * 1000f).ToString("0", CultureInfo.InvariantCulture) + " ms";
                ScLog.Out("drone blast: shown at " + World.worldToBlockPos(at) + " - " + ScDroneBlast.Last);
            }
            if (t > ScDroneBlast.LifeSeconds) Destroy(gameObject);
        }

        /// <summary>The cards due, the light and the shake this long after the blast.</summary>
        private void Step(float t)
        {
            while (next < plan.Count && plan[next].After <= t) Emit(plan[next++]);
            if (Glow != null && Glow.enabled)
            {
                float left = 1f - t / LightSeconds;
                Glow.intensity = left > 0f ? LightTop * Mathf.Clamp01(0.3f + t / 0.05f) * left : 0f;
                if (left <= 0f) Glow.enabled = false;
            }
            Shake(t);
        }

        private void LateUpdate()
        {
            if (Playing) transform.position = at - Origin.position;
            else if (warming > 0)
            {
                EntityPlayerLocal p = ScCommunity.LocalPlayer;
                if (p != null && p.playerCamera != null) transform.position = Before(p.playerCamera.transform);
            }
        }

        // ---- the view ----

        private void StartShake()
        {
            EntityPlayerLocal p = ScCommunity.LocalPlayer;
            if (p == null || p.IsDead()) return;
            float near = 1.7f * Radius, far = 8f * Radius, d = Vector3.Distance(p.position, at);
            float share = 1f - Mathf.Clamp01((d - near) / (far - near));
            shake = ShakeTop * Mathf.Min(1f, Radius / 15f) * share * share;
            shaken = p.vp_FPCamera;
            shaking = shaken != null && shake >= 0.5f;
        }

        private void Shake(float t)
        {
            if (!shaking) return;
            EntityPlayerLocal p = ScCommunity.LocalPlayer;
            if (shaken == null || p == null || p.IsDead() || t >= ShakeSeconds + ShakeRest) { StopShake(); return; }
            float left = Mathf.Clamp01(1f - t / ShakeSeconds);                 // at the end: a moment at zero, which takes the last offset off the view again
            shaken.ShakeSpeed2 = ShakeSpeed;
            shaken.ShakeAmplitude2 = new Vector3(1f, 1f, 0f) * (shake * left * left);
        }

        private void StopShake()
        {
            if (!shaking) return;
            shaking = false;
            if (shaken == null) return;
            shaken.ShakeSpeed2 = 0f;
            shaken.ShakeAmplitude2 = Vector3.zero;
        }

        private void OnDestroy()
        {
            StopShake();
        }
    }
}
