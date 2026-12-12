using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// The base's noise and the dead's attention (base defence D1, BaseDefence_Plan.md in the game root). Host only.
    ///   noise     = steady + events. Steady: NoisePerMember for every member living at home, NoisePerGenerator for every
    ///               running generator in the zone (read from the power graph, so it holds while the base is unloaded),
    ///               NoisePerFacility for every workstation the scan counted. Events: every vanilla heat event that lands
    ///               in the zone (AIDirector.NotifyActivity: burning stations, torches, the player's gunfire, explosions,
    ///               block destruction) at vanilla's own strength, and NPC gunfire, which vanilla never hears (its sound
    ///               path forwards players only), at the gun's own heat. Events fade with NoiseHalfLifeHours.
    ///   attention = 0-100. Each game hour it gains (noise - NoiseNoticeable) x AttentionPerNoiseHour, plus (I3) a flat
    ///               InfestHomeAttention for each infestation near home (at most InfestHomeAttentionCap), and loses
    ///               AttentionDecayPerHour; it gains nothing while the blood moon is up or a home attack is open (the
    ///               fight's own gunfire never calls the next horde). At 100 ScBaseAttack calls a horde (D2); until it
    ///               can (the player away, the 2-day gap, the blood moon, an outpost fight) a full meter stays full.
    /// Vanilla's own heat map is not used as the meter: it wipes an area to 0 at 25, exists only near a player and
    /// never hears NPCs (the base-defense engine report).
    /// Round MP6 (part H): one meter per community - an event counts for the community whose home zone it lands in, and each
    /// community's steady part, attention and clocks are its own (a community that was paused picks up with no catch-up).
    /// </summary>
    public static class ScNoise
    {
        public enum Level { Quiet, Noticeable, Loud, VeryLoud }

        /// <summary>The kind of an NPC shot in the counters (vanilla's own kinds are EnumAIDirectorChunkEvent values).</summary>
        public const int KindNpcShot = 100;
        private const int QueueCap = 512;
        /// <summary>Game hours one catch-up may cover (a long sleep or a time command), in steps of a quarter hour.</summary>
        private const float MaxCatchUpHours = 24f * 60f;

        private struct Heard
        {
            public Vector3i Pos;
            public float Value;
            public int Kind;
        }

        // the patches fill the queue (whatever thread vanilla calls from); the ticker drains it once a second
        private static readonly object gate = new object();
        private static readonly List<Heard> queue = new List<Heard>(64);
        private static readonly List<Heard> drain = new List<Heard>(64);

        // session counters for "sc noise" (heard: everything, any community's)
        private static int heardHeat, heardShots, dropped;
        private static bool bloodMoon;

        /// <summary>
        /// Round MP6 (part H): one home's noise state - what was counted in its zone, its steady part's counts and clocks. One per
        /// community (ScHomeState); the old statics below read the row of the community in scope.
        /// </summary>
        private sealed class NoiseState
        {
            public int CountedHeat, CountedShots;
            public readonly Dictionary<int, float> CountedByKind = new Dictionary<int, float>();
            public float NextSteady, NextSave;
            public int SteadyMembers, SteadyGenerators;
            public bool FullLogged;
            /// <summary>The real time this community's noise last ticked (-1: not yet this session) - a gap means it was paused.</summary>
            public float LastTick = -1f;
        }
        private static readonly ScHomeState<NoiseState> homes = new ScHomeState<NoiseState>();
        private static int countedHeat { get { return homes.Current.CountedHeat; } set { homes.Current.CountedHeat = value; } }
        private static int countedShots { get { return homes.Current.CountedShots; } set { homes.Current.CountedShots = value; } }
        private static Dictionary<int, float> countedByKind { get { return homes.Current.CountedByKind; } }
        private static float nextSteady { get { return homes.Current.NextSteady; } set { homes.Current.NextSteady = value; } }
        private static float nextSave { get { return homes.Current.NextSave; } set { homes.Current.NextSave = value; } }
        private static int steadyMembers { get { return homes.Current.SteadyMembers; } set { homes.Current.SteadyMembers = value; } }
        private static int steadyGenerators { get { return homes.Current.SteadyGenerators; } set { homes.Current.SteadyGenerators = value; } }
        private static bool fullLogged { get { return homes.Current.FullLogged; } set { homes.Current.FullLogged = value; } }
        /// <summary>Round MP6 (part H): real seconds without a tick after which a community counts as having been paused.</summary>
        private const float PausedGap = 5f;

        public static void Reset()
        {
            lock (gate) { queue.Clear(); }
            drain.Clear();
            heardHeat = heardShots = dropped = 0;
            homes.Reset();                       // round MP6 (part H): every community's counters, counts and clocks
            bloodMoon = false;
        }

        // ------------------------------------------------------------------ the meter ----

        public static int SteadyMembers { get { return steadyMembers; } }
        public static int SteadyGenerators { get { return steadyGenerators; } }
        public static bool BloodMoonPause { get { return bloodMoon; } }

        public static float Steady()
        {
            // round m1f: Lights out (ScLightsOut) lowers the people's part for a quiet night
            return steadyMembers * ScConfig.NoisePerMember * ScLightsOut.PeopleNoiseMult() + steadyGenerators * ScConfig.NoisePerGenerator
                   + ScRegistry.Community.Facilities * ScConfig.NoisePerFacility;
        }

        /// <summary>Round m1f: the members at home and the running generators counted again now (Lights out switched some off or on).</summary>
        public static void RefreshNow()
        {
            nextSteady = Time.unscaledTime + 10f;
            RefreshSteady();
        }

        public static float Current()
        {
            if (ScMirror.Active) return ScMirror.Float("noise");     // round MP1: the server counts the people and generators at home
            return Steady() + ScRegistry.Community.NoiseEvents;
        }

        public static Level LevelOf(float noise)
        {
            if (noise >= ScConfig.NoiseVeryLoud) return Level.VeryLoud;
            if (noise >= ScConfig.NoiseLoud) return Level.Loud;
            if (noise >= ScConfig.NoiseNoticeable) return Level.Noticeable;
            return Level.Quiet;
        }

        public static string Word(Level l)
        {
            switch (l)
            {
                case Level.VeryLoud: return Localization.Get("scNoiseVeryLoud");
                case Level.Loud: return Localization.Get("scNoiseLoud");
                case Level.Noticeable: return Localization.Get("scNoiseNoticeable");
                default: return Localization.Get("scNoiseQuiet");
            }
        }

        /// <summary>Attention gained (or lost, negative) per game hour at this noise, outside a blood moon.</summary>
        public static float RatePerHour(float noise)
        {
            return Math.Max(0f, noise - ScConfig.NoiseNoticeable) * ScConfig.AttentionPerNoiseHour - ScConfig.AttentionDecayPerHour;
        }

        /// <summary>ScTicker, every second: drain what was heard into the zone's noise, then advance by the game time passed.</summary>
        public static void Tick(World w, EntityPlayer player)     // round MP0: any player (the anchor); not used here
        {
            try
            {
                Community c = ScRegistry.Community;
                lock (gate) { drain.AddRange(queue); queue.Clear(); }
                if (!ScConfig.BaseNoise) { drain.Clear(); return; }

                // round MP6 (part H): every event goes to the community whose home zone it landed in (ScZone.CommunityAt) - the
                // first community to tick this second takes the whole queue for all of them; one in no zone is dropped, as before.
                // With one community: community 0 exactly where ScZone.Contains was true
                for (int i = 0; i < drain.Count; i++)
                {
                    Heard h = drain[i];
                    int cid = ScZone.CommunityAt(h.Pos);
                    CommunityState cs = cid >= 0 ? ScCommunities.ById(cid) : null;
                    if (cs == null) continue;
                    // round MP6 (fix H-m2): a paused community (none of its players online) hears nothing - its noise does not fade
                    // while paused, so it would come back to a loud base and a horde
                    if (ScCommunities.Count > 1 && !ScTicker.OnlineNow(cid)) continue;
                    float v = h.Value * (h.Kind == KindNpcShot ? ScConfig.NoiseNpcShotMult : ScConfig.NoiseHeatMult);
                    if (v <= 0f) continue;
                    Community hc = cs.Community;
                    hc.NoiseEvents += v;
                    if (hc.NoiseEvents > ScConfig.NoiseEventCap) hc.NoiseEvents = ScConfig.NoiseEventCap;   // the cap, as after the loop before
                    NoiseState ns = homes.For(cid);
                    if (h.Kind == KindNpcShot) ns.CountedShots++; else ns.CountedHeat++;
                    float sum;
                    ns.CountedByKind.TryGetValue(h.Kind, out sum);
                    ns.CountedByKind[h.Kind] = sum + v;
                }
                drain.Clear();
                if (!c.HasHome) return;

                float now = Time.unscaledTime;
                if (now >= nextSteady) { nextSteady = now + 10f; RefreshSteady(); }
                bloodMoon = w.aiDirector != null && w.aiDirector.BloodMoonComponent != null && w.aiDirector.BloodMoonComponent.BloodMoonActive;

                ulong t = w.worldTime;
                // round MP6 (part H), the user's decision 9: a community whose players were all offline paused - its attention does
                // not integrate the hours other communities played meanwhile (it would call a horde the moment one logs in); it picks
                // up from now. Never with one community (the server stood still with nobody online, so the hours are its own)
                NoiseState st = homes.Current;
                bool paused = st.LastTick < 0f || now - st.LastTick > PausedGap;
                st.LastTick = now;
                if (paused && ScCommunities.Count > 1 && c.NoiseStamp != 0UL && t > c.NoiseStamp + 250UL)      // a quarter hour or more
                {
                    ScLog.Out(ScRegistry.Current.Label + ": base noise resumes - " + ((t - c.NoiseStamp) / 1000f).ToString("0.#", CultureInfo.InvariantCulture)
                              + " game hour(s) while it was paused do not count for its attention");
                    c.NoiseStamp = t;
                    return;
                }
                if (c.NoiseStamp == 0UL || t < c.NoiseStamp) { c.NoiseStamp = t; return; }   // first look, or the clock went back
                float hours = (t - c.NoiseStamp) / 1000f;
                if (hours < 0.05f) return;
                c.NoiseStamp = t;
                Advance(c, Math.Min(hours, MaxCatchUpHours));
                if (now >= nextSave) { nextSave = now + 300f; ScRegistry.SaveAtomic(); }
            }
            catch (Exception e)
            {
                ScLog.Once("noise", e);
            }
        }

        /// <summary>Members living at home and the zone's running generators (every 10 s; the power graph works unloaded).</summary>
        private static void RefreshSteady()
        {
            int members = 0;
            foreach (var m in ScRegistry.Members.Values) if (m.Status == MemberStatus.Resident) members++;
            int gens = 0;
            if (PowerManager.HasInstance)
            {
                List<PowerSource> sources = PowerManager.Instance.PowerSources;
                if (sources != null)
                {
                    for (int i = 0; i < sources.Count; i++)
                    {
                        PowerGenerator g = sources[i] as PowerGenerator;
                        if (g == null || !g.IsOn || g.CurrentFuel <= 0) continue;
                        if (ScZone.Contains(g.Position)) gens++;
                    }
                }
            }
            steadyMembers = members;
            steadyGenerators = gens;
        }

        /// <summary>
        /// Game hours pass: the event noise fades and attention integrates the noise, in quarter-hour steps (a long sleep or
        /// a time jump is one call). A step uses the event noise's average over the step. (I3) The nests near home add their
        /// flat term to each step's rate before the watch posts' cut and the pauses, so those hold it as they hold the noise's.
        /// </summary>
        private static void Advance(Community c, float hours)
        {
            float steady = Steady();
            float nests = ScInfestations.NestsAttention();
            bool attack = ScBaseAttack.Open;
            // manned watch posts (base defence D3): each cuts the gain by WatchAttentionCut, at most WatchAttentionCutMax
            float watch = ScWatch.AttentionFactor();
            float halfLife = Math.Max(0.05f, ScConfig.NoiseHalfLifeHours);
            float lambda = 0.6931472f / halfLife;
            float left = hours;
            while (left > 1e-4f)
            {
                float dt = Math.Min(0.25f, left);
                left -= dt;
                float keep = (float)Math.Exp(-lambda * dt);
                float avgEvents = c.NoiseEvents * (1f - keep) / (lambda * dt);
                c.NoiseEvents *= keep;
                if (c.NoiseEvents < 0.01f) c.NoiseEvents = 0f;
                float rate = RatePerHour(steady + avgEvents) + nests;
                if (rate > 0f) rate *= watch;
                if ((bloodMoon || attack) && rate > 0f) rate = 0f;   // the dead are busy (the blood moon, or here already): nothing gained
                // full is full until a horde is called (D2: the call waits for the player, the gap, the blood moon)
                if (rate < 0f && c.Attention >= 100f && ScBaseAttack.HoldsFullAttention) rate = 0f;
                c.Attention = Mathf.Clamp(c.Attention + rate * dt, 0f, 100f);
            }
            if (c.Attention >= 100f && !fullLogged)
            {
                fullLogged = true;
                ScLog.Out("base attention reached 100% (noise " + Current().ToString("0.#", CultureInfo.InvariantCulture)
                          + ")" + (ScConfig.BaseAttacks ? "; a horde is called when nothing holds it back (sc attack status)" : "; base attacks are off"));
            }
            else if (c.Attention < 90f) fullLogged = false;
        }

        // ------------------------------------------------------------------ what was heard ----

        private static void Enqueue(Vector3i pos, float value, int kind)
        {
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) return;
            lock (gate)
            {
                if (kind == KindNpcShot) heardShots++; else heardHeat++;
                if (queue.Count >= QueueCap) { dropped++; return; }
                queue.Add(new Heard { Pos = pos, Value = value, Kind = kind });
            }
        }

        /// <summary>A sound's vanilla heat (sounds.xml's Noise heat_map_strength; a Noise entry without one is 0, as for bows); false when the sound has no Noise entry.</summary>
        private static bool HeatOf(string clip, out float heat)
        {
            heat = 0f;
            AIDirectorData.Noise n;
            if (string.IsNullOrEmpty(clip) || !AIDirectorData.FindNoise(clip, out n)) return false;
            heat = n.heatMapStrength;
            return true;
        }

        /// <summary>Every vanilla heat event, at the strength vanilla asked for (before its sandbox multiplier and gates).</summary>
        [HarmonyPatch(typeof(AIDirector), nameof(AIDirector.NotifyActivity), new[] { typeof(EnumAIDirectorChunkEvent), typeof(Vector3i), typeof(float), typeof(float) })]
        public static class Patch_NotifyActivity
        {
            [HarmonyPostfix]
            public static void Postfix(EnumAIDirectorChunkEvent __0, Vector3i __1, float __2)
            {
                try
                {
                    if (__2 > 0f && ScConfig.BaseNoise) Enqueue(__1, __2, (int)__0);
                }
                catch (Exception e)
                {
                    ScLog.Once("AIDirector.NotifyActivity", e);
                }
            }
        }

        /// <summary>
        /// An NPC's shot: the effects call that plays the gun's sound (ItemActionLauncher calls this base). Players are left
        /// out here, because their shots already reach NotifyActivity through the sound path; so are zombies (a cop's or
        /// a plague spitter's vomit is an ItemActionVomit : ItemActionLauncher, and vanilla's own NotifyNoise drops every
        /// EntityEnemy) and drones, which vanilla does not hear either. The heat is the shot sound's own, exactly as for
        /// the player (a bow's Noise entry has none: 0); only a sound with no Noise entry at all counts NoiseNpcShotDefault.
        /// Round wg2: whatever BaseNoise says, an SC survivor's shot is also counted for ScGunRounds' ledger (the
        /// cross-check of its ConsumeAmmo count), and anyone's shot - players included - marks the gun's class as one
        /// whose shots the hooks see (ScGunRounds.NoteShotClass, before the holder filter).
        /// </summary>
        [HarmonyPatch(typeof(ItemActionRanged), nameof(ItemActionRanged.ItemActionEffects), new[] { typeof(GameManager), typeof(ItemActionData), typeof(int), typeof(Vector3), typeof(Vector3), typeof(int) })]
        public static class Patch_ShotEffects
        {
            [HarmonyPostfix]
            public static void Postfix(ItemActionData __1, int __2)
            {
                try
                {
                    if (__2 == 0) return;
                    ItemActionRanged.ItemActionDataRanged d = __1 as ItemActionRanged.ItemActionDataRanged;
                    if (d == null || d.invData == null) return;
                    EntityAlive holder = d.invData.holdingEntity;
                    ScGunRounds.NoteShotClass(d.invData.item); // round wg2: any shooter's shot proves the hooks see this gun
                    if (holder == null || holder is EntityPlayer || holder is EntityEnemy || holder is EntityDrone) return;
                    ScGunRounds.NoteShotEffect(holder);        // round wg2: ConsumeAmmo's cross-check
                    if (!ScConfig.BaseNoise) return;
                    float v;
                    if (!HeatOf(__2 == 1 ? d.SoundStart : d.SoundLoop, out v) && !HeatOf(__2 == 1 ? d.SoundLoop : d.SoundStart, out v))
                        v = ScConfig.NoiseNpcShotDefault;
                    if (v > 0f) Enqueue(holder.GetBlockPosition(), v, KindNpcShot);
                }
                catch (Exception e)
                {
                    ScLog.Once("ItemActionRanged.ItemActionEffects", e);
                }
            }
        }

        // ------------------------------------------------------------------ console ----

        public static string Breakdown()
        {
            Community c = ScRegistry.Community;
            var sb = new StringBuilder();
            if (!ScConfig.BaseNoise) sb.Append("noise meter off (BaseNoise=false)\n");
            float steady = Steady(), cur = Current();
            sb.Append("noise ").Append(F(cur)).Append(" (").Append(Word(LevelOf(cur))).Append(") = steady ").Append(F(steady))
              .Append(" (members at home ").Append(steadyMembers).Append(" x").Append(F(ScConfig.NoisePerMember))
              .Append(ScLightsOut.Active ? " x" + F(ScLightsOut.PeopleNoiseMult()) + " lights out" : "")     // round m1f
              .Append(", running generators ").Append(steadyGenerators).Append(" x").Append(F(ScConfig.NoisePerGenerator))
              .Append(", workstations ").Append(c.Facilities).Append(" x").Append(F(ScConfig.NoisePerFacility))
              .Append(") + events ").Append(F(c.NoiseEvents)).Append(" (half-life ").Append(F(ScConfig.NoiseHalfLifeHours)).Append(" h)\n");
            // I3: the nests near home add a flat term, as Advance does
            float nests = ScConfig.Infestations ? ScInfestations.NestsAttention() : 0f;
            if (ScConfig.Infestations && ScConfig.InfestHomeRange > 0)
            {
                int near = ScInfestations.NearHome().Count;
                sb.Append("nests near home: ").Append(near).Append(" within ").Append(ScConfig.InfestHomeRange).Append(" m, +").Append(F(ScConfig.InfestHomeAttention))
                  .Append("/h attention each, at most ").Append(ScConfig.InfestHomeAttentionCap).Append(" counted: +").Append(F(nests)).Append("/h\n");
            }
            float rate = RatePerHour(cur) + nests;
            float watch = ScWatch.AttentionFactor();
            if (rate > 0f) rate *= watch;
            sb.Append("attention ").Append(F(c.Attention)).Append("% (");
            if (bloodMoon) sb.Append("paused: blood moon");
            else if (ScBaseAttack.Open) sb.Append("paused: an attack is open");
            else if (c.Attention >= 100f && ScBaseAttack.HoldsFullAttention && rate < 0f) sb.Append("held full until a horde is called");
            else
            {
                sb.Append(rate >= 0f ? "+" : "").Append(rate.ToString("0.##", CultureInfo.InvariantCulture)).Append("/h at this noise");
                if (nests > 0f) sb.Append(" and ").Append(ScInfestations.NestsForAttention()).Append(" nest(s) near home");
                if (rate > 0f && c.Attention < 100f) sb.Append(", full in about ").Append(F((100f - c.Attention) / rate)).Append(" h");
            }
            if (watch < 1f) sb.Append("; gain x").Append(watch.ToString("0.##", CultureInfo.InvariantCulture)).Append(" for ").Append(ScWatch.Manned()).Append(" manned watch post(s)");
            sb.Append("); levels: noticeable ").Append(F(ScConfig.NoiseNoticeable)).Append(", loud ").Append(F(ScConfig.NoiseLoud))
              .Append(", very loud ").Append(F(ScConfig.NoiseVeryLoud)).Append('\n');
            sb.Append("heard this session: heat events ").Append(heardHeat).Append(" (in the zone ").Append(countedHeat)
              .Append("), NPC shots ").Append(heardShots).Append(" (in the zone ").Append(countedShots).Append("), dropped ").Append(dropped);
            if (countedByKind.Count > 0)
            {
                sb.Append("; counted:");
                foreach (var kv in countedByKind) sb.Append(' ').Append(KindName(kv.Key)).Append('=').Append(F(kv.Value));
            }
            return sb.ToString();
        }

        private static string KindName(int kind)
        {
            if (kind == KindNpcShot) return "npcShot";
            return ((EnumAIDirectorChunkEvent)kind).ToString();
        }

        private static string F(float v) { return v.ToString("0.#", CultureInfo.InvariantCulture); }
    }
}
