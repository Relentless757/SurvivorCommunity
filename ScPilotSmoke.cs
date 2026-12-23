#if SC_V34
using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL6b: the smoke of the downed pilot's helicopter (ScMilPilot): the game's own big chimney smoke (its picture and shader),
    /// made dark and thick and rising.
    ///  - On the wreck itself (ScWreckSmoke, on the block's model): every wreck smokes as long as it stands, seen as far as its chunk is
    ///    drawn (about 100 to 190 m).
    ///  - Far away (LocalTick, once a second, any machine with a player): the crash site is up to 6 km from home and has to be found, so
    ///    a taken contract of the player's community whose pilot is still out there shows a tall column over its place, up to FarTo
    ///    meters away. It is no block and needs no chunk: it stands at the spot the contract names (the board is on every machine).
    ///    Near the wreck its puffs, wider than the helicopter, begin above the wreck's own smoke, so both read as one.
    /// Nothing on a dedicated server.
    /// </summary>
    public static class ScPilotSmoke
    {
        /// <summary>The game's prefab with the smoke (its block: capChimneyLargeSmoke).</summary>
        private const string Donor = "@:Entities/Buildings/capChimneyLargeSmokePrefab.prefab";
        /// <summary>The far column is drawn up to this far away (meters, flat; it goes at FarTo + 100).</summary>
        private const float FarTo = 1600f;
        /// <summary>With the player this near its puffs begin so high above the wreck; from NearFrom + 40 on at the ground again.</summary>
        private const float NearFrom = 150f, NearHigh = 13f;
        /// <summary>Where the smoke leaves the helicopter: the torn engine deck (its nose +Z).</summary>
        private static readonly Vector3 Engine = new Vector3(-0.15f, 1.95f, -0.85f);

        /// <summary>One smoke's shape: how wide a puff starts and ends (meters), how long it lives (seconds), how fast it rises and drifts (meters a second), puffs a second, how dense.</summary>
        internal struct Shape
        {
            public float Start, End, Life, Rise, Drift, Rate, Dense;
        }

        /// <summary>The wreck's own smoke, and the column seen from afar.</summary>
        internal static readonly Shape Near = new Shape { Start = 0.55f, End = 4.5f, Life = 9f, Rise = 2.3f, Drift = 0.55f, Rate = 9f, Dense = 0.75f };
        internal static readonly Shape Far = new Shape { Start = 6f, End = 34f, Life = 24f, Rise = 5.2f, Drift = 1.1f, Rate = 5f, Dense = 0.85f };

        private sealed class Column
        {
            public GameObject Go;
            public ParticleSystem Ps;
            public Vector3 At;
            public bool On, High;
            public float OffSince = -1f;
        }

        private static readonly Dictionary<long, Column> columns = new Dictionary<long, Column>();
        private static readonly List<long> gone = new List<long>();
        private static GameObject donor;
        private static bool looked;

        /// <summary>Per world (ModApi).</summary>
        public static void Reset()
        {
            foreach (Column c in columns.Values) Remove(c);
            columns.Clear();
        }

        private static void Remove(Column c)
        {
            if (c.Go == null) return;
            ParticleSystemRenderer r = c.Go.GetComponentInChildren<ParticleSystemRenderer>(true);
            if (r != null && r.sharedMaterial != null && r.sharedMaterial.name == "SC_Smoke") UnityEngine.Object.Destroy(r.sharedMaterial);
            Origin.Remove(c.Go.transform);
            UnityEngine.Object.Destroy(c.Go);
        }

        private static GameObject Source()
        {
            if (looked) return donor;
            looked = true;
            GameObject chimney = DataLoader.LoadAsset<GameObject>(Donor);
            ParticleSystem ps = chimney != null ? chimney.GetComponentInChildren<ParticleSystem>(true) : null;
            donor = ps != null ? ps.gameObject : null;
            if (donor == null) ScLog.Warn("the game's " + Donor + " has no smoke to borrow - a downed pilot's helicopter does not smoke");
            return donor;
        }

        /// <summary>A smoke of this shape as a child of parent (a thing in the world, never a prefab: Unity gives a prefab no new children).</summary>
        internal static ParticleSystem Make(Transform parent, Vector3 local, Shape s)
        {
            GameObject src = Source();
            if (src == null || parent == null) return null;
            GameObject go = UnityEngine.Object.Instantiate(src, parent, false);
            go.name = "SC_Smoke";
            go.tag = "Untagged";
            go.layer = 0;
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.identity;                // the game's lies on its side: its up has to be up (Show lifts the puffs)
            go.transform.localScale = Vector3.one;
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.Destroy(c);
            ParticleSystem ps = go.GetComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule m = ps.main;
            m.loop = true;
            m.prewarm = true;                                                // it burns for a while already
            m.playOnAwake = true;
            m.simulationSpace = ParticleSystemSimulationSpace.Local;         // moves with the world's origin as its parent does
            m.startColor = Color.white;
            m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.8f * s.End, 1.15f * s.End);
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f * s.Life, 1.2f * s.Life);
            m.maxParticles = Mathf.CeilToInt(1.3f * s.Rate * s.Life) + 10;
            ParticleSystem.EmissionModule e = ps.emission;
            e.enabled = true;
            e.rateOverTime = s.Rate;
            ParticleSystem.ShapeModule h = ps.shape;
            h.radius = 0.5f * s.Start;
            ParticleSystem.VelocityOverLifetimeModule v = ps.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;                   // up, however the helicopter leans
            v.x = new ParticleSystem.MinMaxCurve(0.5f * s.Drift, 1.3f * s.Drift);
            v.y = new ParticleSystem.MinMaxCurve(0.8f * s.Rise, 1.2f * s.Rise);
            v.z = new ParticleSystem.MinMaxCurve(-0.35f * s.Drift, 0.65f * s.Drift);
            ParticleSystem.SizeOverLifetimeModule z = ps.sizeOverLifetime;
            z.enabled = true;
            z.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, s.Start / s.End, 0f, 2.2f), new Keyframe(1f, 1f, 0.4f, 0f)));
            ParticleSystem.ColorOverLifetimeModule o = ps.colorOverLifetime;
            o.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(0.030f, 0.029f, 0.028f), 0f), new GradientColorKey(new Color(0.065f, 0.064f, 0.063f), 0.35f), new GradientColorKey(new Color(0.20f, 0.20f, 0.20f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(s.Dense, 0.06f), new GradientAlphaKey(0.8f * s.Dense, 0.45f), new GradientAlphaKey(0f, 1f) });
            o.color = new ParticleSystem.MinMaxGradient(g);
            // the game's material thins its smoke out with the distance, to nothing at 780 m: a copy that does not (each smoke its own: it goes with it)
            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            if (r != null && r.sharedMaterial != null)
            {
                var mat = new Material(r.sharedMaterial) { name = "SC_Smoke" };
                mat.SetVector("_CameraFadeParams", new Vector4(0f, 10000f, 0f, 0f));
                r.sharedMaterial = mat;
            }
            go.SetActive(true);
            ps.Play(true);
            return ps;
        }

        /// <summary>The wreck's model as the game loads it: each one that stands makes its own smoke (ScWreckSmoke).</summary>
        internal static void AddTo(Transform prefab)
        {
            if (prefab != null && prefab.GetComponent<ScWreckSmoke>() == null) prefab.gameObject.AddComponent<ScWreckSmoke>();
        }

        internal static ParticleSystem OnWreck(Transform wreck) { return Make(wreck, Engine, Near); }

        /// <summary>Once a second. Never throws.</summary>
        internal static void LocalTick()
        {
            try
            {
                if (GameManager.IsDedicatedServer) return;
                World w = ScCommunity.World;
                EntityPlayerLocal p = w != null ? w.GetPrimaryPlayer() : null;
                int cid = p != null ? ScFightMarkers.LocalCommunity(p) : -1;     // the host's registry, a joined player's copy of it
                if (cid < 0) { if (columns.Count > 0) Reset(); return; }
                var want = new HashSet<long>();
                foreach (CommunityState cs in ScCommunities.All)
                {
                    if (cs == null || cs.Personal || cs.Id != cid) continue;
                    foreach (MilContract k in cs.Community.Mil.Board)
                    {
                        if (k.Kind != MilContract.KindPilot || k.State != MilContract.Taken || k.Stage == MilContract.PilotHome) continue;
                        long id = ((long)cs.Id << 32) | (uint)k.Id;
                        want.Add(id);
                        Show(id, k.At, p);
                    }
                }
                gone.Clear();
                foreach (KeyValuePair<long, Column> kv in columns)
                {
                    if (want.Contains(kv.Key)) continue;
                    if (kv.Value.On) Stop(kv.Value);
                    if (kv.Value.Go == null || Time.time - kv.Value.OffSince > 30f) gone.Add(kv.Key);
                }
                foreach (long id in gone)
                {
                    Remove(columns[id]);
                    columns.Remove(id);
                }
            }
            catch (Exception e) { ScLog.Once("pilot-smoke", e); }
        }

        private static void Show(long id, Vector3i at, EntityPlayerLocal p)
        {
            Column c;
            columns.TryGetValue(id, out c);
            Vector3 pos = new Vector3(at.x + 0.5f, at.y + 1.5f, at.z + 0.5f);
            float d = ScRunners.XZ(p.position, pos);
            bool on = d < (c != null && c.On ? FarTo + 100f : FarTo);
            if (c == null || c.Go == null)
            {
                if (!on) return;
                var go = new GameObject("SC_PilotSmoke");
                go.transform.position = pos - Origin.position;
                Origin.Add(go.transform, -1);                                // the game shifts its origin as the player travels: it moves along, its smoke with it
                columns[id] = new Column { Go = go, Ps = Make(go.transform, Vector3.zero, Far), At = pos, On = true };
                return;
            }
            if (c.At != pos) { c.At = pos; c.Go.transform.position = pos - Origin.position; }
            if (c.Ps == null) return;
            bool high = d < (c.High ? NearFrom + 40f : NearFrom);
            if (high != c.High)
            {
                c.High = high;
                ParticleSystem.ShapeModule h = c.Ps.shape;
                h.position = new Vector3(0f, high ? NearHigh : 0f, 0f);       // only the new puffs: those in the air go on
            }
            if (on == c.On) return;
            if (on) { c.On = true; c.Ps.Play(true); }
            else Stop(c);
        }

        private static void Stop(Column c)
        {
            c.On = false;
            c.OffSince = Time.time;
            if (c.Ps != null) c.Ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    /// <summary>On the helicopter's model (Patches_BlockModels adds it): the smoke of the one that stands here.</summary>
    public sealed class ScWreckSmoke : MonoBehaviour
    {
        private bool made;

        private void OnEnable()
        {
            if (made || GameManager.IsDedicatedServer) return;               // made once: it stops and starts with the model
            made = true;
            try { ScPilotSmoke.OnWreck(transform); }
            catch (Exception e) { ScLog.Once("wreck-smoke", e); }
        }
    }
}
#endif
