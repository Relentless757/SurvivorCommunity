using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL5: a sound of SC's own at a place in the world - Resources/Sounds/&lt;name&gt;.ogg, played as a 3D sound there on every
    /// machine near it (the drone strike's missile, ScMilDrone). The server says so (At): it plays it itself unless it is dedicated,
    /// and sends NetPackageScSound to every client with SC's protocol whose player is within RelayMeters; each plays its own copy
    /// of the file. A client takes only the names listed here (Names).
    /// The clip is loaded as SC's voices are (ScClipCache). The source is a copy of the game's own explosion source
    /// (AudioSource_Explosion: 3D, heard to 150 m, in the game's mixer), so it fades with distance as the blast after it does; none in
    /// this game: a plain 3D source with that reach. A load that takes a moment is made up for: the sound starts as far in as the
    /// wait was long, so its loudest moment falls when it was meant to. The paused game holds it (ScVoicePause, by Playing).
    /// Round MIL5a: the drone blast's look (ScDroneBlast) travels the same way, under names that are no sounds (DroneBlast, DroneShow)
    /// and with its scale; the missile's own message carries the scale too, so each machine gets the look ready while it flies.
    /// </summary>
    public static class ScWorldSound
    {
        /// <summary>The drone strike's incoming missile: 2.2 s, loudest at ScMilDrone.MissilePeakSeconds.</summary>
        public const string DroneMissile = "scDroneMissile";
        /// <summary>Round MIL5a: no sounds but looks (ScDroneBlast.Show): the drone's blast there now; the same with the game's own explosion shown too (sc mil drone show).</summary>
        public const string DroneBlast = "scDroneBlast", DroneShow = "scDroneShow";
        /// <summary>The names a client plays; anything else is dropped.</summary>
        private static readonly string[] Names = { DroneMissile, DroneBlast, DroneShow };
        /// <summary>Clients whose player is within this many meters of the place get it (the sound carries MaxMeters; the blast is seen from further).</summary>
        public const float RelayMeters = 300f;
        private const float MinMeters = 10f, MaxMeters = 150f, Volume = 0.75f;
        private const string SourcePrefab = "@:Sounds/Prefabs/AudioSource_Explosion.prefab";

        private static readonly List<AudioSource> sources = new List<AudioSource>();
        private static string folder;
        private static int played, sent, noClip;

        /// <summary>Per world (ModApi).</summary>
        public static void Reset()
        {
            sources.Clear();
            played = sent = noClip = 0;
        }

        /// <summary>A name SC sends: a client takes no other.</summary>
        public static bool Known(string name)
        {
            return !string.IsNullOrEmpty(name) && Array.IndexOf(Names, name) >= 0;
        }

        private static string PathOf(string name)
        {
            if (folder == null)
            {
                Mod mod = ModManager.GetMod("SurvivorCommunity");
                if (mod == null) return null;
                folder = System.IO.Path.Combine(System.IO.Path.Combine(mod.Path, "Resources"), "Sounds");
            }
            return System.IO.Path.Combine(folder, name + ".ogg");
        }

        /// <summary>The clip into the cache ahead of its use, so it starts on time (nothing on a dedicated server).</summary>
        public static void Preload(string name)
        {
            if (!ScVoice.PlaysHere || !Known(name)) return;
            try { ScClipCache.Get(PathOf(name), true, null); }
            catch (Exception e) { ScLog.Once("world-sound-preload", e); }
        }

        /// <summary>The server: the sound at this place, here and for every client near it. scale: the drone blast's look (round MIL5a). Never throws.</summary>
        public static void At(string name, Vector3 at, float scale)
        {
            try
            {
                ConnectionManager cm = ScNet.Cm;
                World w = ScCommunity.World;
                if (cm != null && cm.IsServer && cm.Clients != null && w != null)
                    foreach (ClientInfo ci in cm.Clients.List)
                    {
                        if (ci == null || ci.entityId == -1 || !ScNet.ClientMatches(ci.entityId)) continue;
                        EntityPlayer p = w.GetEntity(ci.entityId) as EntityPlayer;
                        if (p == null || (p.position - at).sqrMagnitude > RelayMeters * RelayMeters) continue;
                        ci.SendPackage(NetPackageManager.GetPackage<NetPackageScSound>().Setup(name, at, scale));
                        if (name == DroneMissile) sent++;
                    }
            }
            catch (Exception e)
            {
                ScLog.Once("world-sound-send", e);
            }
            EntityPlayerLocal me = ScCommunity.LocalPlayer;
            if (me != null && (me.position - at).sqrMagnitude > RelayMeters * RelayMeters) return;    // the host's own player as a client's
            Here(name, at, scale);
        }

        /// <summary>This machine: the sound at this place now (nothing on a dedicated server). Never throws.</summary>
        internal static void Here(string name, Vector3 at, float scale)
        {
            if (!ScVoice.PlaysHere || !Known(name)) return;
            if (name == DroneBlast || name == DroneShow)                                 // round MIL5a
            {
                ScDroneBlast.Show(at, scale, name == DroneShow);
                return;
            }
            if (name == DroneMissile) ScDroneBlast.Prepare(scale);
            try
            {
                float asked = Time.time;
                ScClipCache.Get(PathOf(name), true, clip =>
                {
                    if (clip == null) { noClip++; return; }                              // the cache logged why
                    if (ScCommunity.World == null) return;                               // left the game while it loaded
                    Start(clip, at, Mathf.Max(0f, Time.time - asked));
                });
            }
            catch (Exception e)
            {
                ScLog.Once("world-sound-play", e);
            }
        }

        private static void Start(AudioClip clip, Vector3 at, float late)
        {
            if (late >= clip.length) return;
            AudioSource src = Source();
            GameObject go = src.gameObject;
            go.name = "ScWorldSound";
            go.transform.position = at - Origin.position;
            src.clip = clip;
            src.loop = false;
            src.dopplerLevel = 0f;
            src.Play();
            if (late > 0f) src.time = late;
            ScClipCache.MarkPlaying(clip);
            for (int i = sources.Count - 1; i >= 0; i--) if (sources[i] == null) sources.RemoveAt(i);      // Unity null: ended
            sources.Add(src);
            UnityEngine.Object.Destroy(go, clip.length - late + 0.5f);                    // on the game's clock: a pause holds it too
            played++;
        }

        /// <summary>A new source: the game's explosion source, else a plain 3D one with its reach.</summary>
        private static AudioSource Source()
        {
            GameObject prefab = DataLoader.LoadAsset<GameObject>(SourcePrefab);
            if (prefab != null && prefab.GetComponent<AudioSource>() != null) return UnityEngine.Object.Instantiate(prefab).GetComponent<AudioSource>();
            ScLog.Once("world-sound-prefab", "world sounds: the game's " + SourcePrefab + " was not found - a plain 3D source plays them (round MIL5)");
            AudioSource src = new GameObject().AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = MinMeters;
            src.maxDistance = MaxMeters;
            src.volume = Volume;
            return src;
        }

        /// <summary>The sources playing now, into the list (ScVoicePause pauses them with the game).</summary>
        internal static void Playing(List<AudioSource> into)
        {
            for (int i = sources.Count - 1; i >= 0; i--)
            {
                AudioSource s = sources[i];
                if (s == null) { sources.RemoveAt(i); continue; }
                if (s.isPlaying) into.Add(s);
            }
        }

        /// <summary>For sc mil drone: this session's counts.</summary>
        internal static string Report()
        {
            return "missile sound " + played + " played here, " + sent + " sent to clients" + (noClip > 0 ? ", " + noClip + " with no clip" : "");
        }
    }
}
