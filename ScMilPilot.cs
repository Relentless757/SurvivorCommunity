#if SC_V34
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL6b: one downed pilot of a community (ScMilPilot) and the wreck of the helicopter - from the contract being taken until
    /// both are gone, so beyond the contract and the day's board. Saved in milpilot= (the server's only).
    /// </summary>
    public sealed class MilPilot
    {
        /// <summary>The contract's id (ScMilContracts); 0 once it is closed.</summary>
        public int Contract;
        /// <summary>ScMilPilot.Stage*.</summary>
        public int Stage;
        /// <summary>The wreck's block; until it stands, the spot planned for it.</summary>
        public Vector3i At;
        /// <summary>The wreck was placed, and the day it goes from (-1: its contract runs).</summary>
        public bool Wreck;
        public int WreckDay = -1;
        public bool Male = true;
        /// <summary>The pilot's entity id (-1: no body made yet, or gone).</summary>
        public int Body = -1;
        /// <summary>The fight: how many zombies in all, how many are dead.</summary>
        public int Total, Killed;
        /// <summary>Told to wait where they are: nobody is followed until somebody asks them to come.</summary>
        public bool Waits;
        /// <summary>Where they were last on the way home (a body that does not load again is made there).</summary>
        public bool HasLast;
        public Vector3i Last;
        /// <summary>At home: the world time they walk off.</summary>
        public ulong LeaveAt;
    }

    /// <summary>Round MIL6b: a wreck whose community is gone (ScWorldState.MilWrecks): where, and the day it goes.</summary>
    public sealed class MilWreck
    {
        public Vector3i At;
        public int Day;
    }

    /// <summary>
    /// Round MIL6b (2026-12-23, the user's decisions): GRANITE's fourth kind of contract - bring a downed pilot home. The board's side
    /// (the offer, the pay, the journal) is ScMilContracts' kind "pilot"; this is what happens out there, on the server:
    ///   Site     the contract taken: a place of open, level ground MilitaryPilotMin..Max meters from home (chosen when the board was
    ///            rolled, so the offer says how far). As soon as a community player is near enough for its chunks to be in, the wreck
    ///            is placed (WreckBlock: one oversized block the game lays onto the ground as it does its cars, with its own smoke),
    ///            small growth under it cleared, and the pilot is made beside it: one of GRANITE's soldiers (ScMilSoldier: class,
    ///            stars, armor), a man or a woman, with a sidearm, at MilitaryPilotHealth percent health.
    ///   Waiting  until a community player is within MilitaryPilotFightRange of them.
    ///   Fight    MilitaryPilotZombies game-stage zombies come at the wreck, MilitaryPilotZombiesAlive at once. All dead: they follow
    ///            whoever of the community is near. Asked in the talk they come at once; led away from the wreck the rest stop coming.
    ///            With nobody of the community about it waits: the zombies there are taken away and come again.
    ///   Follow   on the way home, on foot or in the leader's vehicle (0-XNPCCore seats any follower): no fee, not one of the
    ///            community's followers. "Wait here." and "Come with me." in the talk. Their leader gone: the next one near. Their
    ///            leader dead: they stay there until somebody is near again (never carried along to that player's bed).
    ///   Home     inside the community's land claim, out of the vehicle: the contract is done. They stand guard there and walk off
    ///            from MilitaryPilotLeaveHour (Leaving), out of sight or far away: gone.
    /// They can die: down first (0-XNPCCore's state, anybody can revive them; nobody does: they bleed out), and then the contract
    /// fails. A contract that ends any other way sends them off on their own. The wreck can be searched and taken apart like any car
    /// (all of it Config/blocks.xml's); MilitaryPilotWreckDays days after the contract ended it goes when nobody is near.
    /// The contract does not end at midnight while the pilot is with somebody, nor within MilitaryPilotHoldHours of being taken
    /// (the user: up to 6 km away - Holds).
    /// The body carries sc_pilot (the community + 1) and sc_pilot_st (the stage), both synced: the talk's rows read them anywhere.
    /// A body no record names any more goes as soon as it is loaded (ScTicker's Doomed, and TickWorld's sweep); the wrecks of a
    /// community that ended are the world's (ScWorldState.MilWrecks) and go on their day as any.
    /// The zombies are never saved: a fight loaded again brings the ones left. Main thread; the ticker, each community in its scope.
    /// </summary>
    public static class ScMilPilot
    {
        public const int StageSite = 0, StageWaiting = 1, StageFight = 2, StageFollow = 3, StageHome = 4, StageLeaving = 5, StageGone = 6;
        private static readonly string[] StageNames = { "the crash site is not made yet", "waits at the wreck", "fighting", "on the way home", "at home", "leaving", "gone" };

        /// <summary>The community + 1 (synced): the body is that community's pilot.</summary>
        public const string Cvar = "sc_pilot";
        /// <summary>The stage (synced), for the talk.</summary>
        public const string StageCvar = "sc_pilot_st";
        /// <summary>Their name (a Localization key, saved with the body).</summary>
        public const string NameKey = "scMilPilotName";
        /// <summary>The helicopter (Config/blocks.xml).</summary>
        public const string WreckBlock = "scPilotWreck";
        /// <summary>The talk's op: ints 0 the pilot's entity id, 1 TalkFollow or TalkWait.</summary>
        internal const string OpTalk = "mil.pilot.talk";
        internal const int TalkFollow = 1, TalkWait = 2;

        /// <summary>The lines' families (Tools/voice_lines.py SOLDIER, who PL): the soldiers' own eight voices.</summary>
        internal const string LineHail = "sol.pl.hail", LineClear = "sol.pl.clear", LineFollow = "sol.pl.follow", LineWait = "sol.pl.wait", LineHome = "sol.pl.home",
                              LineLeave = "sol.pl.leave", LineDropped = "sol.pl.dropped", TalkFight = "sol.pl.talkfight", TalkWay = "sol.pl.talkway", TalkHome = "sol.pl.talkhome";

        /// <summary>The site is made with a community player this near (its chunks have to be in too: that is what decides).</summary>
        private const float SiteRange = 260f;
        /// <summary>Its chunks settled this long first (real seconds).</summary>
        private const float SettleSeconds = 2f;
        /// <summary>No player this near the wreck when it appears.</summary>
        private const float SitePlayerRange = 25f;
        /// <summary>Nothing fits at the planned spot this many times: another spot (the marker moves), and after MaxMoves the contract is withdrawn.</summary>
        private const int SiteTries = 4, MaxMoves = 3;
        /// <summary>The body is made (or looked for) with a community player this near.</summary>
        private const float BodyRange = 130f;
        /// <summary>A body the save names that does not load with a player near for this long: found by its mark, else made again.</summary>
        private const float LostSeconds = 20f;
        /// <summary>A new body is held at MilitaryPilotHealth this long (Hurt).</summary>
        private const float HurtSeconds = 8f;
        /// <summary>They follow the nearest community player within this many meters once they may.</summary>
        private const float FollowRange = 25f;
        /// <summary>Led this far from the wreck, the zombies not there yet stop coming.</summary>
        private const float AwayRange = 70f;
        /// <summary>The zombies come out of a ring this far from the wreck, never nearer a player than MinPlayerRange, one every SpawnGapSeconds; one with no target is sent again every SteerSeconds.</summary>
        private const float RingMin = 28f, RingMax = 48f, MinPlayerRange = 15f, SpawnGapSeconds = 1.5f, SteerSeconds = 10f;
        /// <summary>Their walk away: this far out, a new step this often, at least WalkSeconds; then gone out of sight, GoneRange from all or after WalkCapSeconds.</summary>
        private const float AwayDistance = 150f, StepSeconds = 5f, WalkSeconds = 6f, GoneRange = 80f, WalkCapSeconds = 300f;
        /// <summary>The wreck goes with no player this near, looked at this often.</summary>
        private const float WreckGoneRange = 90f, WreckSeconds = 5f;
        /// <summary>With no community player about for this long a fight's zombies are taken away, those nobody at all is this near to.</summary>
        private const float AloneSeconds = 5f, AloneRange = 60f;
        /// <summary>The world's own round (TickWorld): bodies no record names, wrecks of communities that ended.</summary>
        private const float WorldSeconds = 10f;
        /// <summary>Where they were is saved this often at most while they move.</summary>
        private const float LastSeconds = 20f, LastMeters = 15f;
        /// <summary>Old records kept (a wreck nobody comes back to): past this the oldest wreck becomes the world's.</summary>
        private const int MaxRecords = 24;
        private const float TalkRange = 10f;
        private const int SpotTries = 800;
        private const ulong TicksPerHour = 1000UL, TicksPerDay = 24000UL;
        private static readonly Vector3 Nudge = new Vector3(0f, 0.002f, 0f);
        /// <summary>Where the pilot stands, from the wreck (its nose +Z, the open doors on -X), and the next best places.</summary>
        private static readonly Vector3[] Posts =
        {
            new Vector3(-2.6f, 0f, 1.7f), new Vector3(-3.1f, 0f, 0.3f), new Vector3(-1.6f, 0f, 3.1f), new Vector3(-3.0f, 0f, -1.7f), new Vector3(1.2f, 0f, 3.3f), new Vector3(2.8f, 0f, 1.2f)
        };

        /// <summary>Session state (never saved).</summary>
        private sealed class Run
        {
            public float SettledSince = -1f, LostSince = -1f, ViewSince = -1f, NextSpawn, NextSteer, NextWreck, NextLast, DepartAt = -1f, NextStep, HomeSince = -1f, HurtUntil = -1f, AloneSince = -1f;
            public int SiteFails, PlayerFails, Moves;
            /// <summary>The player they follow who died while they were down themselves (LeaderDied): 0 none.</summary>
            public int DeadLead;
            public readonly List<int> Zombies = new List<int>();
            public bool WasDown, DownKnown;
            /// <summary>The home the taker's marker was sent to this session (a community may move while the pilot is on the way).</summary>
            public Vector3i MarkedHome;
            public Vector3 AwayTo;
            public readonly ScMilSoldier.Rounds Rounds = new ScMilSoldier.Rounds();
        }

        private static readonly Dictionary<MilPilot, Run> runs = new Dictionary<MilPilot, Run>();
        private static readonly Dictionary<int, float> nextTick = new Dictionary<int, float>();
        private static readonly Dictionary<string, string> lastSaid = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly System.Random dice = new System.Random();
        private static int sites, bodies, spawned, broughtHome, died, strays;
        private static float nextWorld;
        private static HashSet<int> litter;

        /// <summary>Per world (ModApi).</summary>
        public static void Reset()
        {
            runs.Clear();
            nextTick.Clear();
            lastSaid.Clear();
            litter = null;
            nextWorld = 0f;
            sites = bodies = spawned = broughtHome = died = strays = 0;
        }

        private static Run RunOf(MilPilot p)
        {
            Run r;
            if (!runs.TryGetValue(p, out r)) runs[p] = r = new Run();
            return r;
        }

        private static string L(string key) { return Localization.Get(key); }
        private static int Day(World w) { return GameUtils.WorldTimeToDays(w.worldTime); }
        private static string Num(int n) { return n.ToString(CultureInfo.InvariantCulture); }

        // ------------------------------------------------------------------ the body (every machine) ----

        /// <summary>A pilot's body (sc_pilot above 0, synced: true on a client too).</summary>
        public static bool IsPilotBody(EntityAlive e)
        {
            return e != null && e.Buffs != null && e.Buffs.GetCustomVar(Cvar) > 0f;
        }

        /// <summary>The community a pilot's body belongs to (-1: no pilot).</summary>
        internal static int CommunityOf(EntityAlive e)
        {
            return IsPilotBody(e) ? Mathf.RoundToInt(e.Buffs.GetCustomVar(Cvar)) - 1 : -1;
        }

        private static int TalkStage(EntityAlive e) { return IsPilotBody(e) ? Mathf.RoundToInt(e.Buffs.GetCustomVar(StageCvar)) : -1; }

        private static void SetStage(MilPilot p, EntityAlive npc, int stage)
        {
            p.Stage = stage;
            if (npc != null) ScCommunity.SetSynced(npc, StageCvar, stage);
        }

        // ------------------------------------------------------------------ the spot ----

        /// <summary>The wreck's block is there and a soldier can be made: the board may offer the contract.</summary>
        internal static bool Available(out string why)
        {
            why = null;
            if (!ScConfig.MilitaryPilot) why = "MilitaryPilot is off";
            else if (WreckType() <= 0) why = "the block " + WreckBlock + " is not loaded (Config/blocks.xml)";
            else if (string.IsNullOrEmpty(ScMilSoldier.ClassFor(true)) && string.IsNullOrEmpty(ScMilSoldier.ClassFor(false))) why = "no survivor class to make a pilot of";
            return why == null;
        }

        private static int WreckType()
        {
            Block b = Block.GetBlockByName(WreckBlock);
            return b != null ? b.blockID : 0;
        }

        private static bool IsWreck(BlockValue bv)
        {
            int t = WreckType();
            return t > 0 && bv.type == t;
        }

        /// <summary>
        /// A crash site for the scope's community: open, level ground in one of the biomes, MilitaryPilotMin to Max meters from home
        /// (any distance as likely as another, as far as the map goes) - ScMilContracts.OpenGround's rules (no POI, trader, claim,
        /// bedroll, enclave or water) and no slope the wreck would hang over. False and why.
        /// </summary>
        internal static bool FindSpot(World w, List<string> biomes, GameRandom rnd, out Vector3i spot, out string biome, out string why)
        {
            spot = Vector3i.zero;
            biome = "";
            Community c = ScRegistry.Community;
            if (c == null || !c.HasHome) { why = "no home"; return false; }
            if (biomes == null || biomes.Count == 0) { why = "no biome open to the community yet"; return false; }
            Vector3i wmin, wmax;
            if (!w.GetWorldExtent(out wmin, out wmax)) { why = "no world extent"; return false; }
            DynamicPrefabDecorator dec = GameManager.Instance != null ? GameManager.Instance.GetDynamicPrefabDecorator() : null;
            Vector3i h = c.Home;
            float fx = Math.Max(Math.Abs(wmax.x - h.x), Math.Abs(h.x - wmin.x)), fz = Math.Max(Math.Abs(wmax.z - h.z), Math.Abs(h.z - wmin.z));
            int lo = Math.Max(50, ScConfig.MilitaryPilotMin), hi = Math.Min(Math.Max(lo, ScConfig.MilitaryPilotMax), Mathf.CeilToInt(Mathf.Sqrt(fx * fx + fz * fz)));
            if (hi < lo) { why = "the map ends within " + lo + " m of home"; return false; }
            int outside = 0, wrong = 0, refused = 0;
            for (int t = 0; t < SpotTries; t++)
            {
                float d = lo + rnd.RandomFloat * (hi - lo), a = rnd.RandomFloat * Mathf.PI * 2f;
                int x = h.x + Mathf.RoundToInt(Mathf.Cos(a) * d), z = h.z + Mathf.RoundToInt(Mathf.Sin(a) * d);
                if (x < wmin.x + 80 || x > wmax.x - 80 || z < wmin.z + 80 || z > wmax.z - 80) { outside++; continue; }
                BiomeDefinition bd = w.GetBiomeInWorld(x, z);
                string b = bd != null ? bd.m_sBiomeName : null;
                if (string.IsNullOrEmpty(b) || !biomes.Exists(q => string.Equals(q, b, StringComparison.OrdinalIgnoreCase))) { wrong++; continue; }
                if (!LevelGround(w, x, z) || !ScMilContracts.OpenGround(w, dec, x, z, b, wmin, wmax)) { refused++; continue; }
                spot = new Vector3i(x, Mathf.FloorToInt(w.GetHeightAt(x, z)) + 1, z);
                biome = b;
                why = null;
                return true;
            }
            why = "no open, level ground " + lo + " to " + hi + " m from home in " + SpotTries + " tries (" + outside + " off the map, " + wrong + " in a biome not open yet, " + refused + " refused)";
            return false;
        }

        /// <summary>Still ground for a crash site when the contract is taken (a claim or a base may stand there since)?</summary>
        internal static bool StillGood(World w, Vector3i spot, string biome)
        {
            Vector3i wmin, wmax;
            if (!w.GetWorldExtent(out wmin, out wmax)) return false;
            DynamicPrefabDecorator dec = GameManager.Instance != null ? GameManager.Instance.GetDynamicPrefabDecorator() : null;
            return ScMilContracts.OpenGround(w, dec, spot.x, spot.z, biome, wmin, wmax);
        }

        /// <summary>The ground 4 m round a point (nine heights) lies within 0.6 m of a plane that rises less than 16 cm a meter.</summary>
        private static bool LevelGround(World w, int x, int z)
        {
            var g = new float[9];
            float mean = 0f;
            for (int i = 0; i < 9; i++) mean += g[i] = w.GetHeightAt(x + (i % 3 - 1) * 4, z + (i / 3 - 1) * 4);
            mean /= 9f;
            float sx = (g[2] + g[5] + g[8] - g[0] - g[3] - g[6]) / 24f, sz = (g[6] + g[7] + g[8] - g[0] - g[1] - g[2]) / 24f;
            if (sx * sx + sz * sz > 0.16f * 0.16f) return false;
            for (int i = 0; i < 9; i++) if (Mathf.Abs(g[i] - mean - sx * (i % 3 - 1) * 4f - sz * (i / 3 - 1) * 4f) > 0.6f) return false;
            return true;
        }

        /// <summary>"2.4 km" or "480 m": from the scope's home to a place, in a straight line.</summary>
        internal static string Far(Vector3i at)
        {
            Vector3i h = ScZone.Home;
            float d = Mathf.Sqrt((at.x - h.x) * (float)(at.x - h.x) + (at.z - h.z) * (float)(at.z - h.z));
            return d >= 950f ? (d / 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " km" : Num(Mathf.RoundToInt(d / 10f) * 10) + " m";
        }

        /// <summary>The direction's row ("scDirNE") from the scope's home.</summary>
        internal static string DirKey(Vector3i at) { return ScEnclaves.DirKey(ScZone.Home.ToVector3(), at.ToVector3()); }

        /// <summary>"2.4 km northeast of home", in this machine's language ("" with no home).</summary>
        internal static string Where(Vector3i at)
        {
            return ScZone.HasHome ? string.Format(L("scMilPilotWhere"), Far(at), L(DirKey(at))) : "";
        }

        // ------------------------------------------------------------------ the contract's side ----

        /// <summary>The contract was taken (ScMilContracts.Accept): its crash site is to be made.</summary>
        internal static void Begin(World w, CommunityState cs, MilContract k)
        {
            GameRandom rnd = w.GetGameRandom();
            var p = new MilPilot { Contract = k.Id, At = k.At, Total = Math.Max(1, ScConfig.MilitaryPilotZombies), Male = rnd.RandomFloat >= ScConfig.MilitarySoldierFemaleChance };
            if (string.IsNullOrEmpty(ScMilSoldier.ClassFor(p.Male))) p.Male = !p.Male;
            List<MilPilot> list = cs.Community.Mil.Pilots;
            while (list.Count >= MaxRecords)
            {
                int old = list.FindIndex(x => x.Contract <= 0 && x.Stage == StageGone);
                if (old < 0) break;
                KeepWreck(w, list[old]);
                runs.Remove(list[old]);
                list.RemoveAt(old);
            }
            list.Add(p);
            k.Target = p.Total;
            k.Progress = 0;
            k.Stage = MilContract.PilotReach;
        }

        internal static MilPilot Of(CommunityState cs, int contract)
        {
            return cs != null && contract > 0 ? cs.Community.Mil.Pilots.Find(p => p.Contract == contract) : null;
        }

        /// <summary>
        /// At the day's start: does this pilot's contract stay open? Yes within MilitaryPilotHoldHours of being taken, and while the
        /// pilot fights beside a player of the community or follows one who is online.
        /// </summary>
        internal static bool Holds(World w, CommunityState cs, MilContract k)
        {
            if (k == null || k.Kind != MilContract.KindPilot || k.State != MilContract.Taken || w == null) return false;
            ulong now = w.worldTime, until = k.TakenAt + (ulong)Math.Max(0, ScConfig.MilitaryPilotHoldHours) * TicksPerHour;
            if (k.TakenAt > 0UL && now < until && k.TakenAt <= now) return true;
            MilPilot p = Of(cs, k.Id);
            if (p == null || p.Stage < StageFight || p.Stage > StageFollow) return false;
            return WithOurs(w, cs, p.Body >= 0 ? ScNpc.As(ScNpc.Loaded(w, p.Body)) as EntityAlive : null);
        }

        /// <summary>The pilot follows a player of the community who is online, or one of them is about.</summary>
        private static bool WithOurs(World w, CommunityState cs, EntityAlive npc)
        {
            if (npc == null || npc.IsDead()) return false;
            EntityPlayer lead = w.GetEntity(ScCommunity.HiredBy(npc)) as EntityPlayer;
            return (lead != null && ScPlayers.InCommunity(lead, cs.Id)) || ScMilIntro.PlayerNear(cs, npc.position, BodyRange);
        }

        /// <summary>
        /// Any machine (ScMilContracts.EndsAtMidnight, the "due" note): is the scope's pilot with one of its players, as Holds asks at
        /// midnight? By the body's mark; a joined player's machine knows only the bodies around them.
        /// </summary>
        internal static bool InCompany(World w)
        {
            CommunityState cs = ScRegistry.Current;
            List<Entity> all = w != null && w.Entities != null ? w.Entities.list : null;
            if (cs == null || all == null) return false;
            for (int i = 0; i < all.Count; i++)
            {
                EntityAlive e = all[i] as EntityAlive;
                int st = TalkStage(e);
                if ((st == StageFight || st == StageFollow) && CommunityOf(e) == cs.Id && WithOurs(w, cs, e)) return true;
            }
            return false;
        }

        /// <summary>The pilots who follow this player, by the orders 0-XNPCCore counts as its party: they take nobody's place there (ScPartyCap).</summary>
        internal static int With(EntityPlayer player)
        {
            World w = ScCommunity.World;
            List<Entity> all = player != null && w != null && w.Entities != null ? w.Entities.list : null;
            int n = 0;
            for (int i = 0; all != null && i < all.Count; i++)
            {
                EntityAlive e = all[i] as EntityAlive;
                if (!IsPilotBody(e) || e.IsDead() || ScCommunity.HiredBy(e) != player.entityId) continue;
                EntityUtilities.Orders o = EntityUtilities.GetCurrentOrder(e.entityId);
                if (o == EntityUtilities.Orders.Follow || o == EntityUtilities.Orders.Loot) n++;
            }
            return n;
        }

        /// <summary>
        /// The contract ended (ScMilContracts: done, failed, abandoned, withdrawn): done, they are home; else they go their own way -
        /// walking off when somebody is near, else gone. The wreck goes MilitaryPilotWreckDays days from now.
        /// </summary>
        internal static void OnClosed(World w, CommunityState cs, MilContract k, bool done, string why)
        {
            MilPilot p = Of(cs, k != null ? k.Id : 0);
            if (p == null) return;
            try
            {
                p.Contract = 0;
                Run run = RunOf(p);
                if (w == null) return;
                if (p.Wreck) p.WreckDay = Day(w) + Math.Max(0, ScConfig.MilitaryPilotWreckDays);
                LetZombiesGo(w, run);
                if (p.Stage >= StageHome) return;                       // brought home (Arrive), or dead
                EntityAlive npc = p.Body >= 0 ? ScNpc.As(ScNpc.Loaded(w, p.Body)) as EntityAlive : null;
                if (done && npc != null) { SettleIn(w, cs, p, npc); return; }
                if (npc != null && !npc.IsDead() && !ScDowned.IsDown(npc) && ScMilIntro.PlayerNear(cs, npc.position, 60f))
                {
                    Say(npc, LineDropped, null);
                    Depart(w, cs, p, run, npc, "the contract ended: " + why);
                    return;
                }
                RemoveBody(w, p);
                p.Stage = StageGone;
            }
            catch (Exception e) { ScLog.Once("mil-pilot-closed", e); }
        }

        /// <summary>
        /// The community ends (ScMembership: a disband, a record joining another; before ScMilContracts.RetireAll): its pilots are taken out of
        /// the world now (no community is left to see them off; one not loaded when it loads), their wrecks are the world's from now on.
        /// </summary>
        internal static void Retire(CommunityState cs, string why)
        {
            if (cs == null || cs.Community == null || cs.Community.Mil.Pilots.Count == 0) return;
            try
            {
                using (ScRegistry.Use(cs.Id))
                {
                    World w = ScCommunity.World;
                    List<MilPilot> list = cs.Community.Mil.Pilots;
                    int n = list.Count;
                    foreach (MilPilot p in list.ToArray())
                    {
                        if (w != null) LetZombiesGo(w, RunOf(p));
                        RemoveBody(w, p);
                        KeepWreck(w, p);
                        runs.Remove(p);
                    }
                    list.Clear();
                    ScLog.Out("military: " + cs.Label + "'s " + n + " pilot record(s) closed: " + why + " (round MIL6b)");
                }
            }
            catch (Exception e) { ScLog.Once("mil-pilot-retire", e); }
        }

        // ------------------------------------------------------------------ the world's own (the server) ----

        /// <summary>A wreck whose record goes before it does: the world remembers it until its day (milwreck=).</summary>
        private static void KeepWreck(World w, MilPilot p)
        {
            if (!p.Wreck) return;
            ScRegistry.WorldState.MilWrecks.Add(new MilWreck { At = p.At, Day = p.WreckDay >= 0 ? p.WreckDay : (w != null ? Day(w) : 0) + Math.Max(0, ScConfig.MilitaryPilotWreckDays) });
        }

        /// <summary>
        /// The ticker's world steps (once, whatever the number of communities), every WorldSeconds: the wrecks no record holds any more
        /// go on their day, and a loaded body with a pilot's mark that no record names is taken out of the world. Never throws.
        /// </summary>
        internal static void TickWorld(World w)
        {
            try
            {
                float real = Time.unscaledTime;
                if (!ScCommunity.IsHost || w == null || !ScRegistry.Loaded || (real < nextWorld && nextWorld - real <= WorldSeconds)) return;
                nextWorld = real + WorldSeconds;
                if (ScRegistry.WorldState.MilWrecks.RemoveAll(x => WreckGone(w, x.At, x.Day)) > 0) ScRegistry.SaveAtomic();
                List<EntityAlive> stray = null;
                List<Entity> all = w.Entities != null ? w.Entities.list : null;
                for (int i = 0; all != null && i < all.Count; i++)
                {
                    EntityAlive e = all[i] as EntityAlive;
                    if (e == null || e.IsDead() || !IsStray(e) || MayBeAdopted(w, e)) continue;
                    if (stray == null) stray = new List<EntityAlive>();
                    stray.Add(e);
                }
                if (stray == null) return;
                foreach (EntityAlive e in stray)
                {
                    strays++;
                    ScLog.Out("military: a pilot no record names (entity " + e.entityId + ") was taken out of the world (round MIL6b)");
                    RemoveEntity(e);
                }
            }
            catch (Exception e) { ScLog.Once("mil-pilot-world", e); }
        }

        /// <summary>A pilot's body that no record of its community names (their time was over while it was not loaded, or the community is gone).</summary>
        internal static bool IsStray(EntityAlive e)
        {
            int cid = CommunityOf(e);
            if (cid < 0) return false;
            CommunityState cs = ScCommunities.ById(cid);
            return cs == null || cs.Community == null || !cs.Community.Mil.Pilots.Exists(p => p.Body == e.entityId);
        }

        /// <summary>A record of its community still looks for a body that is not loaded: Body's FindMarked may take this one.</summary>
        private static bool MayBeAdopted(World w, EntityAlive e)
        {
            CommunityState cs = ScCommunities.ById(CommunityOf(e));
            return cs != null && !ScRegistry.Doomed.Contains(e.entityId) && cs.Community.Mil.Pilots.Exists(p => p.Stage < StageGone && p.Body >= 0 && ScNpc.Loaded(w, p.Body) == null);
        }

        /// <summary>milwreck=: x,y,z:day, one after another (';'). Written only while there is one.</summary>
        internal static void WriteWorld(StringBuilder sb, ScWorldState ws)
        {
            if (ws.MilWrecks.Count == 0) return;
            var o = new StringBuilder();
            foreach (MilWreck x in ws.MilWrecks) o.Append(o.Length > 0 ? ";" : "").Append(V(x.At)).Append(':').Append(Num(x.Day));
            sb.AppendLine("milwreck=" + o);
        }

        internal static void ParseWorld(ScWorldState ws, string val)
        {
            ws.MilWrecks.Clear();
            foreach (string s in (val ?? "").Split(';'))
            {
                string[] f = s.Split(':');
                Vector3i at;
                int day;
                if (f.Length == 2 && Vec(f[0], out at) && int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out day)) ws.MilWrecks.Add(new MilWreck { At = at, Day = day });
            }
        }

        /// <summary>
        /// The ticker, before it looks who is online: a community with no player online does not tick, so its fight's zombies are taken
        /// away here (they come again with the first of them back).
        /// </summary>
        internal static void ReleasePaused(World w, List<int> online)
        {
            if (runs.Count == 0) return;
            foreach (CommunityState cs in ScCommunities.All)
            {
                if (cs == null || cs.Community == null || online.Contains(cs.Id)) continue;
                foreach (MilPilot p in cs.Community.Mil.Pilots)
                {
                    Run run;
                    if (runs.TryGetValue(p, out run) && run.Zombies.Count > 0) TakeZombiesAway(w, p, run);
                }
            }
        }

        // ------------------------------------------------------------------ the tick (the server) ----

        /// <summary>The ticker, each community online in its scope, once a second. Never throws.</summary>
        public static void Tick(World w)
        {
            try
            {
                if (!ScCommunity.IsHost || w == null || !ScRegistry.Loaded) return;
                CommunityState cs = ScRegistry.Current;
                if (cs == null || cs.Personal) return;
                List<MilPilot> list = cs.Community.Mil.Pilots;
                if (list.Count == 0) return;
                float real = Time.unscaledTime, next;
                if (nextTick.TryGetValue(cs.Id, out next) && real < next && next - real <= 1f) return;
                nextTick[cs.Id] = real + 1f;
                foreach (MilPilot p in list.ToArray())
                {
                    try { TickOne(w, cs, p, list, real); }
                    catch (Exception e) { ScLog.Once("mil-pilot-tick-" + p.Stage + "-" + e.GetType().Name, e); }     // the others go on
                }
            }
            catch (Exception e)
            {
                ScLog.Once("mil-pilot-tick", e);
            }
        }

        private static void TickOne(World w, CommunityState cs, MilPilot p, List<MilPilot> list, float real)
        {
            Run run = RunOf(p);
            MilContract k = p.Contract > 0 ? cs.Community.Mil.Board.Find(x => x.Id == p.Contract && x.Kind == MilContract.KindPilot) : null;
            if (p.Contract > 0 && (k == null || k.State != MilContract.Taken))
            {
                // the board lost it (a save edited, the contracts switched off): as if it had been withdrawn
                ScLog.Out("military: the pilot of contract #" + p.Contract + " has no open contract any more");
                OnClosed(w, cs, k ?? new MilContract { Id = p.Contract }, false, "its contract is gone");
                ScRegistry.SaveAtomic();
            }
            switch (p.Stage)
            {
                case StageSite: if (k != null) TickSite(w, cs, p, k, run, real); break;
                case StageWaiting: TickWaiting(w, cs, p, k, run, real); break;
                case StageFight: TickFight(w, cs, p, k, run, real); break;
                case StageFollow: TickFollow(w, cs, p, k, run, real); break;
                case StageHome: TickHome(w, cs, p, run, real); break;
                case StageLeaving: TickLeaving(w, cs, p, run, real); break;
            }
            if (p.Wreck && p.WreckDay >= 0 && real >= run.NextWreck) TickWreck(w, p, run, real);
            if (p.Stage != StageGone || p.Wreck || p.Contract > 0) return;
            runs.Remove(p);
            list.Remove(p);
            ScRegistry.SaveAtomic();
        }

        private static Vector3 Center(Vector3i b) { return new Vector3(b.x + 0.5f, b.y, b.z + 0.5f); }

        // ------------------------------------------------------------------ the crash site ----

        private static void TickSite(World w, CommunityState cs, MilPilot p, MilContract k, Run run, float real)
        {
            Vector3 c = Center(p.At);
            if (!ScMilIntro.PlayerNear(cs, c, SiteRange) || !SiteSettled(w, c)) { run.SettledSince = -1f; return; }
            if (run.SettledSince < 0f || real < run.SettledSince) run.SettledSince = real;
            if (real - run.SettledSince < SettleSeconds) return;
            Vector3i spot;
            byte rot;
            string why;
            bool player;
            if (!FindSite(w, p.At, k.Biome, out spot, out rot, out why, out player))
            {
                run.SettledSince = real;
                ScLog.Once("mil-pilot-site-" + p.At + "-" + why, "military: the wreck finds no room at " + p.At + ": " + why);
                if (player && ++run.PlayerFails % 15 != 0) return;              // a player in the way walks on: only every half minute of it counts
                if (++run.SiteFails < SiteTries) return;
                run.SiteFails = 0;
                MoveSite(w, cs, p, k, run, why);
                return;
            }
            int cleared = ClearGrowth(w, spot, rot);
            BlockValue bv = Wreck(rot);
            w.SetBlockRPC(spot, bv);
            bool moved = k.At != spot;
            p.At = spot;
            p.Wreck = true;
            p.Stage = StageWaiting;
            k.At = spot;
            sites++;
            ScRegistry.SaveAtomic();
            if (moved) ScMilContracts.UpdateQuest(k);                            // up to 28 m from the planned spot: the marker onto the wreck
            ScLog.Out("military: contract #" + k.Id + "'s wreck lies at " + spot + " (rotation " + rot + ", " + cleared + " plant(s) or stone(s) cleared), " + Far(spot) + " from home (round MIL6b)");
        }

        /// <summary>Nothing fits there: another spot anywhere the offer could have named, the marker moved; none, or too often: withdrawn at no cost.</summary>
        private static void MoveSite(World w, CommunityState cs, MilPilot p, MilContract k, Run run, string why)
        {
            Vector3i spot = Vector3i.zero;
            string biome = "", none = "moved " + run.Moves + " times";
            if (++run.Moves > MaxMoves || !FindSpot(w, ScMilContracts.OpenBiomes(w, cs), w.GetGameRandom(), out spot, out biome, out none))
            {
                ScMilContracts.WithdrawPilot(k, "no room for the wreck (" + why + "), and no other spot: " + none);
                return;
            }
            p.At = k.At = spot;
            k.Biome = biome;
            run.SettledSince = -1f;
            ScRegistry.SaveAtomic();
            ScMilContracts.UpdateQuest(k);
            ScPlayers.TellCommunityKey("scMilPilotMoved", "", Far(spot), ScCommunity.LocArg(DirKey(spot)));
            ScLog.Out("military: contract #" + k.Id + "'s crash site moved to " + spot + " in " + biome + ": " + why + " (round MIL6b)");
        }

        private static bool SiteSettled(World w, Vector3 c)
        {
            for (int i = 0; i < 5; i++)
                if (!ScRunners.Settled(w, c + new Vector3(i == 1 ? 12f : i == 2 ? -12f : 0f, 0f, i == 3 ? 12f : i == 4 ? -12f : 0f))) return false;
            return true;
        }

        private static BlockValue Wreck(byte rot)
        {
            BlockValue bv = Block.GetBlockValue(WreckBlock);
            bv.rotation = rot;
            return bv;
        }

        /// <summary>
        /// The wreck's exact place: rings of 4 m out to 28 m round the planned spot, each with the eight ways it can lie (steps of 45
        /// degrees), the first with nothing in the way; else the one with the least to clear. Each on open ground as the offer's spot
        /// (ScMilContracts.OpenGround: no POI, trader, claim, bedroll, enclave), no player within SitePlayerRange (player: one was in the way).
        /// </summary>
        private static bool FindSite(World w, Vector3i near, string biome, out Vector3i spot, out byte rot, out string why, out bool player)
        {
            spot = near;
            rot = 0;
            why = "no ground there";
            player = false;
            Block b = Block.GetBlockByName(WreckBlock);
            Vector3i wmin, wmax;
            if (b == null || !w.GetWorldExtent(out wmin, out wmax)) { why = b == null ? "no block " + WreckBlock : "no world extent"; return false; }
            DynamicPrefabDecorator dec = GameManager.Instance != null ? GameManager.Instance.GetDynamicPrefabDecorator() : null;
            GameRandom rnd = w.GetGameRandom();
            int best = int.MaxValue;
            for (int r = 0; r <= 28; r += 4)
            {
                int n = r == 0 ? 1 : Mathf.CeilToInt(2f * Mathf.PI * r / 6f);
                float a0 = rnd.RandomFloat * Mathf.PI * 2f;
                for (int i = 0; i < n; i++)
                {
                    int x = near.x + Mathf.RoundToInt(Mathf.Cos(a0 + i * Mathf.PI * 2f / n) * r), z = near.z + Mathf.RoundToInt(Mathf.Sin(a0 + i * Mathf.PI * 2f / n) * r);
                    if (ScPlayers.AnyWithin(new Vector3(x + 0.5f, near.y, z + 0.5f), SitePlayerRange, true)) { why = "a player stands there"; player = true; continue; }
                    if (!ScMilContracts.OpenGround(w, dec, x, z, biome, wmin, wmax)) { why = "no open ground (a building, a trader, a claim, an enclave, water or another biome)"; continue; }
                    int first = rnd.RandomRange(0, 8);
                    for (int q = 0; q < 8; q++)
                    {
                        int turn = (first + q) % 8;
                        byte way = (byte)(turn < 4 ? turn : 20 + turn);         // 0-3 and 24-27: upright, in steps of 45 degrees
                        int y, cost = CostAt(w, b, x, z, way, out y, ref why);
                        if (cost < 0 || cost >= best) continue;
                        best = cost;
                        spot = new Vector3i(x, y, z);
                        rot = way;
                        if (cost == 0) return true;
                    }
                }
                if (best <= 2 && r >= 8) return true;                          // a bush or two is no reason to look further
            }
            return best < int.MaxValue;
        }

        /// <summary>
        /// What lies in the way of the wreck here: -1 when it cannot lie here (a step in the ground, water, anything built), else the
        /// plants and stones to clear, a tree within the rotor's reach counting too. y: the block's height.
        /// </summary>
        private static int CostAt(World w, Block b, int x, int z, byte rot, out int y, ref string why)
        {
            y = w.GetTerrainHeight(x, z) + 1;
            if (y <= 2) return -1;
            var at = new Vector3i(x, y, z);
            int cost = 0, lo = y, hi = y;
            var all = new Bounds(new Vector3(x, y, z), new Vector3(200f, 512f, 200f));
            foreach (Vector3i c in OversizedBlockUtils.EnumerateOverlappingCells(at, b.oversizedBounds, rot, all))
            {
                if (!(w.GetChunkFromWorldPos(c) is Chunk)) { why = "its chunk is not in"; return -1; }
                int g = w.GetTerrainHeight(c.x, c.z) + 1;
                lo = Math.Min(lo, g);
                hi = Math.Max(hi, g);
                if (hi - lo > 1) { why = "the ground is uneven"; return -1; }
                for (int up = 0; up < 4; up++)
                {
                    var v = new Vector3i(c.x, g + up, c.z);
                    if (w.IsWater(v)) { why = "water"; return -1; }
                    if (up == 0 && ScStuck.InsideOversized(v)) { why = "a car or another big thing lies there"; return -1; }      // its hull is air in the block data
                    BlockValue bv = w.GetBlock(v);
                    if (bv.isair) continue;
                    if (!Growth(bv.Block)) { why = "something stands there (" + bv.Block.GetBlockName() + ")"; return -1; }
                    if (up > 0 || bv.Block.shape.IsSolidCube || bv.ischild) cost++;
                }
            }
            // the rotor over it: no tree within its reach
            for (int dx = -4; dx <= 4; dx += 2)
                for (int dz = -4; dz <= 4; dz += 2)
                {
                    var v = new Vector3i(x + dx, w.GetTerrainHeight(x + dx, z + dz) + 3, z + dz);
                    if (!w.GetBlock(v).isair) cost += 2;
                }
            return cost;
        }

        /// <summary>
        /// What may be cleared for the wreck: grass, bushes, wild plants, trees, and the loose stones and litter the biomes scatter about.
        /// Never a thing with a box or a state of its own (a chest, a workbench, a bedroll), a mine, another wreck, or what somebody
        /// planted. (IsTerrainDecoration is no test: 2740 of the game's blocks have it, workbenches among them.)
        /// </summary>
        private static bool Growth(Block b)
        {
            if (b == null || b.shape.IsTerrain() || b.HasTileEntity || b.isOversized || b is BlockMine || b is BlockSleepingBag) return false;
            if (Litter().Contains(b.blockID)) return true;
            string n = b.GetBlockName();
            if (b is BlockModelTree) return !n.StartsWith("treePlanted", StringComparison.Ordinal);
            return b.IsPlant() && !(b is BlockPlantGrowing) && !n.EndsWith("Player", StringComparison.Ordinal);
        }

        /// <summary>The blocks this world's biomes decorate their ground with (biomes.xml), once a world.</summary>
        private static HashSet<int> Litter()
        {
            if (litter != null) return litter;
            var s = new HashSet<int>();
            try
            {
                World w = ScCommunity.World;
                if (w != null && w.Biomes != null)
                    foreach (BiomeDefinition bd in w.Biomes.GetBiomeMap().Values) AddLitter(bd, s, 0);
            }
            catch (Exception e) { ScLog.Once("mil-pilot-litter", e); }
            return litter = s;
        }

        private static void AddLitter(BiomeDefinition bd, HashSet<int> s, int depth)
        {
            if (bd == null || depth > 4) return;
            if (bd.m_DecoBlocks != null)
                foreach (BiomeBlockDecoration d in bd.m_DecoBlocks)
                    if (d != null && d.blockValues != null) foreach (BlockValue v in d.blockValues) if (!v.isair) s.Add(v.type);
            if (bd.subbiomes != null) foreach (BiomeDefinition sub in bd.subbiomes) AddLitter(sub, s, depth + 1);
        }

        private static int ClearGrowth(World w, Vector3i spot, byte rot)
        {
            Block b = Block.GetBlockByName(WreckBlock);
            var gone = new HashSet<Vector3i>();
            var all = new Bounds(spot.ToVector3(), new Vector3(200f, 512f, 200f));
            foreach (Vector3i c in OversizedBlockUtils.EnumerateOverlappingCells(spot, b.oversizedBounds, rot, all))
            {
                int g = w.GetTerrainHeight(c.x, c.z) + 1;
                for (int up = 0; up < 4; up++)
                {
                    var v = new Vector3i(c.x, g + up, c.z);
                    BlockValue bv = w.GetBlock(v);
                    if (bv.isair || !Growth(bv.Block)) continue;
                    if (bv.ischild && bv.Block.multiBlockPos != null) v = bv.Block.multiBlockPos.GetParentPos(v, bv);
                    if (gone.Add(v)) w.SetBlockRPC(v, BlockValue.Air);
                }
            }
            return gone.Count;
        }

        /// <summary>The wreck goes: its day has come and nobody is near. Taken apart by somebody already: forgotten.</summary>
        private static void TickWreck(World w, MilPilot p, Run run, float real)
        {
            run.NextWreck = real + WreckSeconds;
            if (!WreckGone(w, p.At, p.WreckDay)) return;
            p.Wreck = false;
            ScRegistry.SaveAtomic();
        }

        /// <summary>Is this wreck gone (taken apart, or taken away just now)? False while its chunk is not in.</summary>
        private static bool WreckGone(World w, Vector3i at, int day)
        {
            if (!(w.GetChunkFromWorldPos(at) is Chunk)) return false;
            bool there = IsWreck(w.GetBlock(at));
            if (there && (Day(w) < day || ScPlayers.AnyWithin(Center(at), WreckGoneRange, true))) return false;
            if (there) w.SetBlockRPC(at, BlockValue.Air);
            ScLog.Out("military: the wreck at " + at + (there ? " is gone (its days are over)" : " was taken apart") + " (round MIL6b)");
            return true;
        }

        // ------------------------------------------------------------------ at the wreck ----

        private static void TickWaiting(World w, CommunityState cs, MilPilot p, MilContract k, Run run, float real)
        {
            EntityAlive npc = Body(w, cs, p, run, real, true);
            if (npc == null || k == null) return;
            DownWatch(cs, npc, run);
            EntityPlayer near = Seen(cs, npc.position, Math.Max(5, ScConfig.MilitaryPilotFightRange));
            if (near == null) return;
            SetStage(p, npc, StageFight);
            k.Stage = MilContract.PilotFight;
            run.Zombies.Clear();
            run.NextSpawn = real + 3f;
            ScRegistry.SaveAtomic();
            Say(npc, LineHail, null);
            TellNear(cs, npc.position, "scMilPilotFound");
            ScLog.Out("military: " + near.PlayerDisplayName + " reached the pilot (entity " + npc.entityId + ") of contract #" + k.Id + " - " + (p.Total - p.Killed) + " zombie(s) come (round MIL6b)");
        }

        /// <summary>A community player within range of the pilot, not far above or below.</summary>
        private static EntityPlayer Seen(CommunityState cs, Vector3 at, float range)
        {
            EntityPlayer e = ScMilIntro.NearestPlayer(cs, at, range);
            return e != null && Mathf.Abs(e.position.y - at.y) < 25f ? e : null;
        }

        private static void TickFight(World w, CommunityState cs, MilPilot p, MilContract k, Run run, float real)
        {
            EntityAlive npc = Body(w, cs, p, run, real, true);
            if (npc != null) LeaderDied(w, npc, run);
            int was = p.Killed;
            for (int i = run.Zombies.Count - 1; i >= 0; i--)
            {
                EntityAlive z = w.GetEntity(run.Zombies[i]) as EntityAlive;
                if (z != null && !z.IsDead()) continue;
                run.Zombies.RemoveAt(i);                                   // gone with its chunk: another comes in its place
                if (z != null) p.Killed++;
            }
            int unspawned = p.Total - p.Killed - run.Zombies.Count;
            if (unspawned > 0 && !EntityFactory.EnemySpawnMode)
            {
                p.Killed += unspawned;                                     // enemy spawning is off: only those there count
                ScLog.OnceOut("mil-pilot-nospawn", "military: enemy spawning is off - the zombies of a pilot's rescue count as dead (round MIL6b)");
            }
            bool led = npc != null && ScRunners.XZ(npc.position, Center(p.At)) > AwayRange;
            if (p.Killed != was && k != null) { k.Progress = Math.Min(k.Target, p.Killed); ScRegistry.SaveAtomic(); }
            if (p.Killed >= p.Total || led)
            {
                if (led) LetZombiesGo(w, run);
                SetStage(p, npc, StageFollow);
                if (k != null) { k.Stage = MilContract.PilotHome; ScMilContracts.UpdateQuest(k); }
                ScRegistry.SaveAtomic();
                if (npc != null)
                {
                    if (!led) Say(npc, LineClear, null);
                    KeepLeader(w, cs, p, npc);
                    TellNear(cs, npc.position, "scMilPilotClear");
                }
                else ScPlayers.TellCommunityKey("scMilPilotClear", "");
                ScLog.Out("military: the pilot of contract #" + p.Contract + (led ? " was led away from the wreck, " + p.Killed + " of " + p.Total + " zombie(s) dead" : "'s fight is won, " + p.Total + " zombie(s) dead")
                          + " - on the way home (round MIL6b)");
                return;
            }
            if (npc != null) DownWatch(cs, npc, run);
            Vector3 anchor = Center(p.At);
            if (!ScMilIntro.PlayerNear(cs, anchor, BodyRange))
            {   // nobody there: the fight waits, so that nobody dies of a player's way back
                if (run.AloneSince < 0f || real < run.AloneSince) run.AloneSince = real;
                if (real - run.AloneSince >= AloneSeconds && run.Zombies.Count > 0) TakeZombiesAway(w, p, run);
                return;
            }
            run.AloneSince = -1f;
            if (npc == null) return;
            if (p.Total - p.Killed - run.Zombies.Count > 0 && run.Zombies.Count < Math.Max(1, ScConfig.MilitaryPilotZombiesAlive) && real >= run.NextSpawn)
            {
                run.NextSpawn = real + SpawnGapSeconds;
                SpawnZombie(w, cs, run, npc, anchor);
            }
            if (real < run.NextSteer) return;
            run.NextSteer = real + SteerSeconds;
            foreach (int id in run.Zombies)
            {
                EntityAlive z = w.GetEntity(id) as EntityAlive;
                if (z != null && !z.IsDead() && z.GetAttackTarget() == null) Steer(cs, z, npc);
            }
        }

        /// <summary>One zombie of the nearest community player's game stage, from the ring round the wreck, out of every player's view.</summary>
        private static void SpawnZombie(World w, CommunityState cs, Run run, EntityAlive npc, Vector3 anchor)
        {
            if (!AIDirector.CanSpawn() || !EntityFactory.EnemySpawnMode) return;
            GameRandom rnd = w.GetGameRandom();
            EntityPlayer lead = ScMilIntro.NearestPlayer(cs, anchor, float.MaxValue);
            int stage = lead != null ? lead.gameStage : 1;
            for (int tries = 0; tries < 6; tries++)
            {
                Vector3 at = anchor + Quaternion.Euler(0f, rnd.RandomFloat * 360f, 0f) * Vector3.forward * (RingMin + rnd.RandomFloat * (RingMax - RingMin)), pos;
                if (!ScBaseAttack.LooseSpot(w, at, npc.position.y, MinPlayerRange, out pos) || ScEnclavePeople.PopsInView(w, pos)) continue;
                int cls = ScBaseAttack.PickClass(ScBaseAttack.GroupFor(stage, rnd), rnd);
                EntityAlive z = cls != 0 ? ScBaseAttack.SpawnHordeZombie(w, cls, pos) : null;
                if (z == null) return;
                ScFightMarkers.Mark(z, cs.Id);
                run.Zombies.Add(z.entityId);
                spawned++;
                Steer(cs, z, npc);
                return;
            }
        }

        /// <summary>Every other zombie at the pilot, the rest at the nearest community player.</summary>
        private static void Steer(CommunityState cs, EntityAlive z, EntityAlive npc)
        {
            try
            {
                EntityPlayer e = ScMilIntro.NearestPlayer(cs, z.position, 2f * BodyRange);
                EntityAlive target = (z.entityId & 1) == 0 || e == null ? npc : e;
                z.SetAttackTarget(target, 1200);
                z.SetInvestigatePosition(target.position, 1200, true);
            }
            catch (Exception ex) { ScLog.Once("mil-pilot-steer", ex); }
        }

        /// <summary>The fight waits: its living zombies leave the world, those no player at all is near to. They are not counted: they come again.</summary>
        private static void TakeZombiesAway(World w, MilPilot p, Run run)
        {
            int n = 0;
            for (int i = run.Zombies.Count - 1; i >= 0; i--)
            {
                EntityAlive z = w.GetEntity(run.Zombies[i]) as EntityAlive;
                if (z != null && (z.IsDead() || AnyoneNear(w, z.position, AloneRange))) continue;
                run.Zombies.RemoveAt(i);
                if (z == null) continue;
                ScFightMarkers.Unmark(z);
                w.RemoveEntity(z.entityId, EnumRemoveEntityReason.Despawned);
                n++;
            }
            if (n > 0) ScLog.Out("military: nobody is with the pilot of contract #" + p.Contract + " - " + n + " zombie(s) taken away until somebody is back (round MIL6b)");
        }

        /// <summary>Any player, a dead one still looking on too.</summary>
        private static bool AnyoneNear(World w, Vector3 at, float range)
        {
            List<EntityPlayer> list = w.Players != null ? w.Players.list : null;
            for (int i = 0; list != null && i < list.Count; i++)
                if (list[i] != null && ScRunners.XZ(list[i].position, at) <= range) return true;
            return false;
        }

        private static void LetZombiesGo(World w, Run run)
        {
            foreach (int id in run.Zombies)
            {
                EntityAlive z = w.GetEntity(id) as EntityAlive;
                if (z != null && !z.IsDead()) ScBaseAttack.Unflag(z);
            }
            run.Zombies.Clear();
        }

        // ------------------------------------------------------------------ the way home ----

        private static void TickFollow(World w, CommunityState cs, MilPilot p, MilContract k, Run run, float real)
        {
            if (k != null && ScZone.HasHome && run.MarkedHome != ScZone.Home) { run.MarkedHome = ScZone.Home; ScMilContracts.UpdateQuest(k); }
            EntityAlive npc = Body(w, cs, p, run, real, true);
            if (npc == null || k == null) return;
            DownWatch(cs, npc, run);
            LeaderDied(w, npc, run);
            KeepLeader(w, cs, p, npc);
            if (!ScNpc.IsOnMission(npc) && (run.NextLast <= real || run.NextLast > real + LastSeconds) && (!p.HasLast || (World.worldToBlockPos(npc.position) - p.Last).ToVector3().magnitude > LastMeters))
            {
                run.NextLast = real + LastSeconds;
                p.Last = World.worldToBlockPos(npc.position);
                p.HasLast = true;
                ScRegistry.SaveAtomic();
            }
            // home: inside the land claim, on their own feet (out of the vehicle, not lying there)
            bool home = ScZone.ContainsFor(cs.Id, World.worldToBlockPos(npc.position)) && !Riding(npc) && !ScDowned.IsDown(npc);
            if (!home) { run.HomeSince = -1f; return; }
            if (run.HomeSince < 0f || real < run.HomeSince) run.HomeSince = real;
            if (real - run.HomeSince < 2f) return;
            Say(npc, LineHome, null);
            SettleIn(w, cs, p, npc);
            broughtHome++;
            ScMilContracts.CompletePilot(k, "the pilot (entity " + npc.entityId + ") is inside the land claim");
        }

        private static bool Riding(EntityAlive npc) { return npc.AttachedToEntity != null || ScNpc.IsOnMission(npc) || !npc.enabled; }

        /// <summary>At home: nobody's follower any more, on guard where they stand, until the morning.</summary>
        private static void SettleIn(World w, CommunityState cs, MilPilot p, EntityAlive npc)
        {
            StopFollowing(npc);
            p.LeaveAt = Morning(w.worldTime);
            SetStage(p, npc, StageHome);
            ScRegistry.SaveAtomic();
        }

        /// <summary>The next MilitaryPilotLeaveHour o'clock at least two hours from now.</summary>
        private static ulong Morning(ulong now)
        {
            ulong at = now / TicksPerDay * TicksPerDay + (ulong)Math.Max(0, Math.Min(23, ScConfig.MilitaryPilotLeaveHour)) * TicksPerHour;
            while (at < now + 2UL * TicksPerHour) at += TicksPerDay;
            return at;
        }

        /// <summary>
        /// Who they follow: SC's hire shape (ScMilIntro.Hire: never a member, never billed). A leader who is gone, dead or no longer of
        /// the community: the nearest player of it. Not while they were told to wait, are down or ride.
        /// </summary>
        private static void KeepLeader(World w, CommunityState cs, MilPilot p, EntityAlive npc)
        {
            if (p.Waits || ScDowned.IsDown(npc)) return;
            int id = ScCommunity.HiredBy(npc);
            EntityPlayer lead = id > 0 ? w.GetEntity(id) as EntityPlayer : null;
            if (lead != null && !lead.IsDead() && ScPlayers.InCommunity(lead, cs.Id)) return;
            EntityPlayer next = ScMilIntro.NearestPlayer(cs, npc.position, FollowRange);
            if (next == null || (lead != null && next.entityId == lead.entityId)) return;
            if (id > 0) ScMilIntro.Unhire(npc);
            ScMilIntro.Hire(npc, next);
            ScLog.Out("military: the pilot (entity " + npc.entityId + ") follows " + next.PlayerDisplayName + " (round MIL6b)");
        }

        /// <summary>
        /// The player they follow died: they stay here, on guard, until one of the community is near again (KeepLeader). SCore keeps a dead
        /// leader, and its follow step sets a follower down beside them wherever they come back to life - which would bring the pilot home.
        /// While they are down themselves 0-XNPCCore holds them where they lie: let go once they are up, or the player lives again.
        /// </summary>
        private static void LeaderDied(World w, EntityAlive npc, Run run)
        {
            int id = ScCommunity.HiredBy(npc);
            if (run.DeadLead != id) run.DeadLead = 0;                            // somebody else leads them now, or nobody
            EntityPlayer lead = id > 0 ? w.GetEntity(id) as EntityPlayer : null;
            if (lead == null) return;
            if (lead.IsDead())
            {
                run.DeadLead = id;
                if (ScDowned.IsDown(npc)) return;
            }
            else if (run.DeadLead != id) return;
            run.DeadLead = 0;
            StopFollowing(npc);
            ScLog.Out("military: the pilot (entity " + npc.entityId + ") stays at " + World.worldToBlockPos(npc.position) + ": " + lead.PlayerDisplayName + ", whom they followed, died (round MIL6b)");
        }

        private static void StopFollowing(EntityAlive npc)
        {
            if (ScCommunity.HiredBy(npc) > 0) ScMilIntro.Unhire(npc);
            ScEnclavePeople.GuardAt(npc, npc.position, npc.position + npc.GetForwardVector() * 4f);
        }

        /// <summary>Down or up again: told to the community's players near when nobody leads them (0-XNPCCore tells a leader itself).</summary>
        private static void DownWatch(CommunityState cs, EntityAlive npc, Run run)
        {
            bool down = ScDowned.IsDown(npc);
            if (!run.DownKnown) { run.DownKnown = true; run.WasDown = down; return; }
            if (down == run.WasDown) return;
            run.WasDown = down;
            if (down && ScCommunity.HiredBy(npc) <= 0) TellNear(cs, npc.position, "scMilPilotDown");
            ScLog.Out("military: the pilot (entity " + npc.entityId + ") is " + (down ? "down" : "up again") + " (round MIL6b)");
        }

        // ------------------------------------------------------------------ at home, and away ----

        private static void TickHome(World w, CommunityState cs, MilPilot p, Run run, float real)
        {
            EntityAlive npc = Body(w, cs, p, run, real, false);
            bool due = w.worldTime >= p.LeaveAt || p.LeaveAt > w.worldTime + 3UL * TicksPerDay;      // (the world clock set back: never stuck)
            if (npc == null)
            {
                if (due && !(p.HasLast && ScMilIntro.PlayerNear(cs, Center(p.Last), BodyRange)))
                {
                    RemoveBody(w, p);                                    // nobody there to see them off
                    p.Stage = StageGone;
                    ScRegistry.SaveAtomic();
                }
                return;
            }
            if (!due || ScDowned.IsDown(npc) || ScMilIntro.InTalk(npc) || ScBaseAttack.BloodMoonWindow(w) || npc.GetAttackTarget() != null) return;
            Say(npc, LineLeave, null);
            Depart(w, cs, p, run, npc, "the morning has come");
        }

        /// <summary>They walk away from the nearest player (Leaving).</summary>
        private static void Depart(World w, CommunityState cs, MilPilot p, Run run, EntityAlive npc, string why)
        {
            StopFollowing(npc);
            SetStage(p, npc, StageLeaving);
            EntityPlayer near = ScMilIntro.NearestPlayer(cs, npc.position, float.MaxValue);
            Vector3 dir = near != null ? npc.position - near.position : Vector3.forward;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = Quaternion.Euler(0f, w.GetGameRandom().RandomFloat * 360f, 0f) * Vector3.forward;
            run.AwayTo = npc.position + dir.normalized * AwayDistance;
            run.DepartAt = Time.unscaledTime;
            run.NextStep = run.DepartAt + 2f;                            // the words first
            ScRegistry.SaveAtomic();
            ScLog.Out("military: the pilot (entity " + npc.entityId + ") leaves: " + why + " (round MIL6b)");
        }

        private static void TickLeaving(World w, CommunityState cs, MilPilot p, Run run, float real)
        {
            EntityAlive npc = Body(w, cs, p, run, real, false);
            float walked = 0f;
            bool gone = npc == null;
            if (npc != null)
            {
                if (run.DepartAt < 0f || real < run.DepartAt) { run.DepartAt = real; run.AwayTo = npc.position + Vector3.forward * AwayDistance; }
                if (ScCommunity.HiredBy(npc) > 0) ScMilIntro.Unhire(npc);
                if (real >= run.NextStep)
                {
                    run.NextStep = real + StepSeconds;
                    Vector3 at;
                    if (ScEnclaveDeals.StepToward(w, npc.position, run.AwayTo, out at)) ScEnclavePeople.GuardAt(npc, at, run.AwayTo);
                }
                walked = real - run.DepartAt;
                gone = walked >= WalkSeconds && (ScMilIntro.NearestPlayerDistance(w, npc.position) > GoneRange || !ScEnclavePeople.SeenByAny(w, npc.position) || walked > WalkCapSeconds);
            }
            if (!gone) return;
            int id = p.Body;
            RemoveBody(w, p);
            p.Stage = StageGone;
            ScRegistry.SaveAtomic();
            ScLog.Out("military: the pilot (entity " + id + ") is gone (round MIL6b)");
        }

        // ------------------------------------------------------------------ the body (the server) ----

        /// <summary>
        /// The pilot's body, loaded and alive, else null. None yet (make): made beside the wreck, or on the way home where they were
        /// last, once a community player is near and its chunks are settled. One the save names that does not load in LostSeconds: a
        /// loaded body with their mark is taken, else they are made again.
        /// </summary>
        private static EntityAlive Body(World w, CommunityState cs, MilPilot p, Run run, float real, bool make)
        {
            EntityAlive npc = p.Body >= 0 ? ScNpc.As(ScNpc.Loaded(w, p.Body)) as EntityAlive : null;
            if (npc != null)
            {
                run.LostSince = -1f;
                if (npc.IsDead()) return null;                             // OnBodyDied has it
                if (real < run.HurtUntil && run.HurtUntil - real <= HurtSeconds && npc.Health > Hurt(npc)) npc.Health = Hurt(npc);
                ScMilSoldier.ClearLoot(npc);
                ScMilSoldier.KeepPatrolRounds(npc, run.Rounds, real);
                ScDoors.Enable(npc, true);
                if (ScCommunity.HiredBy(npc) <= 0) ScCommunity.HoldSleeperLeave(npc);
                if (TalkStage(npc) != p.Stage) ScCommunity.SetSynced(npc, StageCvar, p.Stage);
                return npc;
            }
            Vector3 at = p.Stage >= StageFollow && p.HasLast ? Center(p.Last) : Center(p.At);
            if (!ScMilIntro.PlayerNear(cs, at, BodyRange) || !ScRunners.Settled(w, at)) { run.LostSince = -1f; return null; }
            if (run.LostSince < 0f || real < run.LostSince) run.LostSince = real;
            if (p.Body >= 0)
            {
                if (real - run.LostSince < LostSeconds) return null;
                EntityAlive found = FindMarked(w, cs, p);
                if (found != null)
                {
                    ScLog.Out("military: the pilot's body is entity " + found.entityId + " now (was " + p.Body + ") (round MIL6b)");
                    p.Body = found.entityId;
                    ScRegistry.SaveAtomic();
                    return found;
                }
                ScLog.Out("military: the pilot's body (entity " + p.Body + ") did not load" + (make ? " - made again" : "") + " (round MIL6b)");
                ScRegistry.Doomed.Add(p.Body);
                p.Body = -1;
                ScRegistry.SaveAtomic();
            }
            if (!make) return null;
            string why;
            npc = TryMake(w, cs, p, run, real, at, out why);
            if (npc == null) ScLog.Once("mil-pilot-make-" + p.At + "-" + why, "military: the pilot is not made yet - " + why + " (round MIL6b; logged once per reason)");
            return npc;
        }

        private static EntityAlive TryMake(World w, CommunityState cs, MilPilot p, Run run, float real, Vector3 near, out string why)
        {
            Vector3 at = Vector3.zero;
            bool ok = false;
            why = "no place to stand";
            Quaternion q = Quaternion.identity;
            BlockValue bv = w.GetBlock(p.At);
            bool wreck = p.Stage < StageFollow && IsWreck(bv);
            if (wreck) q = bv.Block.shape.GetRotation(bv);
            GameRandom rnd = w.GetGameRandom();
            for (int i = 0; i < Posts.Length + 12 && !ok; i++)
            {
                Vector3 v = i < Posts.Length && p.Stage < StageFollow ? near + q * Posts[i] : near + Quaternion.Euler(0f, rnd.RandomFloat * 360f, 0f) * Vector3.forward * (3f + rnd.RandomFloat * 5f);
                int x = Mathf.FloorToInt(v.x), z = Mathf.FloorToInt(v.z), y;
                string no;
                if (!ScCommunity.FindStandable(w, x, z, w.GetTerrainHeight(x, z) + 1, out y) || !ScCommunity.BodyFits(w, new Vector3i(x, y, z), out no)) continue;
                at = new Vector3(x + 0.5f, y, z + 0.5f);
                ok = true;
            }
            if (!ok) return null;
            if (ScEnclavePeople.PopsInView(w, at))
            {
                if (run.ViewSince < 0f || real < run.ViewSince) run.ViewSince = real;
                if (real - run.ViewSince < 15f) { why = "a player would see them appear"; return null; }
            }
            run.ViewSince = -1f;
            EntityAlive npc = Make(w, cs.Id, p, at, near, out why);
            if (npc == null) return null;
            p.Body = npc.entityId;
            run.DownKnown = false;
            run.LostSince = -1f;
            if (p.Stage < StageFollow) run.HurtUntil = real + HurtSeconds;
            bodies++;
            ScCommunity.SetSynced(npc, StageCvar, p.Stage);
            ScRegistry.SaveAtomic();
            return npc;
        }

        /// <summary>
        /// The body: GRANITE's soldier class of the sex, a rolled face, the soldiers' armor (never the Ghillie set), a sidearm
        /// (MilitaryPilotGun) and a blade, their stars' bonuses, MilitaryPilotHealth percent of their health; on guard, saved with the world.
        /// </summary>
        private static EntityAlive Make(World w, int cid, MilPilot p, Vector3 at, Vector3 wreck, out string why)
        {
            why = null;
            string clsName = ScMilSoldier.ClassFor(p.Male);
            int cls = string.IsNullOrEmpty(clsName) ? 0 : EntityClass.FromString(clsName);
            if (cls == 0 || !ScCommunity.ClassExists(cls)) { why = "no survivor class to make them of"; return null; }
            GameRandom rnd = w.GetGameRandom();
            Look look = ScLooks.Roll(p.Male, rnd, true);
            string set;
            string[] armor = ScMilSoldier.Armor(rnd, false, out set);
            ScArmorSets.Dress(look, armor, set, ScMilSoldier.ArmorQuality);
            string gun = GunName(), melee = ScMilSoldier.Melee(rnd);
            Vector3 away = at - wreck;
            float yaw = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
            EntityAlive npc;
            try
            {
                npc = ScSpawn.Create(cls, at + Nudge, new Vector3(0f, yaw, 0f), look, new Loadout(gun, melee), null, "pilot");
                if (npc == null) { why = "no body could be made (class " + clsName + ")"; return null; }
                ScStreamerNames.Keep(npc);
                ScNpc.SetName(npc, NameKey, "");                                // before the spawn: that is when the players near are told of the body, name and all
                w.SpawnEntityInWorld(npc);
            }
            catch (Exception e)
            {
                ScLog.Once("mil-pilot-spawn", e);
                why = "the spawn threw";
                return null;
            }
            npc.Buffs.SetCustomVar("Persist", 1f);
            ScCommunity.SetSynced(npc, Cvar, cid + 1);
            npc.SetSpawnerSource(EnumSpawnerSource.StaticSpawner);
            ScEnclavePeople.GuardAt(npc, at, at + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 4f);
            ScDoors.Enable(npc, true);
            ScCommunity.HoldSleeperLeave(npc);
            ScMilSoldier.Stamp(npc);
            if (p.Stage < StageFollow) npc.Health = Hurt(npc);
            ScLog.Out("military: the pilot (entity " + npc.entityId + ", " + ScCommunity.ClassName(npc) + ") is at " + World.worldToBlockPos(at) + ", " + npc.Health + " of " + npc.GetMaxHealth() + " health, in "
                      + (armor != null ? set : "the rolled gear") + ", with " + (gun ?? "a rolled gun") + " (round MIL6b)");
            return npc;
        }

        /// <summary>
        /// The health they are found with. Held for HurtSeconds: the game fills a new body's health once more a moment after it was
        /// made (EntityAlive.SetAlive), when its stars' bonus has raised the maximum too.
        /// </summary>
        private static int Hurt(EntityAlive npc)
        {
            return Math.Max(1, Mathf.RoundToInt(Math.Max(1, ScSkills.MaxHealth(npc)) * Math.Max(1, Math.Min(100, ScConfig.MilitaryPilotHealth)) / 100f));
        }

        /// <summary>The first of MilitaryPilotGun's names that is an item here (null: a rolled gun).</summary>
        private static string GunName()
        {
            foreach (string s in (ScConfig.MilitaryPilotGun ?? "").Split(','))
            {
                string g = s.Trim();
                if (g.Length > 0 && ItemClass.GetItemClass(g, true) != null) return g;
            }
            return null;
        }

        /// <summary>A loaded body with this community's pilot mark that no other record names. Null: none.</summary>
        private static EntityAlive FindMarked(World w, CommunityState cs, MilPilot p)
        {
            List<Entity> all = w.Entities != null ? w.Entities.list : null;
            if (all == null) return null;
            for (int i = 0; i < all.Count; i++)
            {
                EntityAlive e = all[i] as EntityAlive;
                if (e == null || e.IsDead() || CommunityOf(e) != cs.Id || ScRegistry.Doomed.Contains(e.entityId)) continue;
                if (!cs.Community.Mil.Pilots.Exists(x => x != p && x.Body == e.entityId)) return e;
            }
            return null;
        }

        /// <summary>The body out of the world (loaded: now; else when it loads: ScRegistry.Doomed).</summary>
        private static void RemoveBody(World w, MilPilot p)
        {
            int id = p.Body;
            p.Body = -1;
            if (id < 0) return;
            EntityAlive npc = w != null ? ScNpc.As(ScNpc.Loaded(w, id)) as EntityAlive : null;
            if (npc == null) { ScRegistry.Doomed.Add(id); return; }
            RemoveEntity(npc);
        }

        /// <summary>A loaded pilot's body leaves the world for good. ScTicker's Doomed bodies too.</summary>
        internal static void RemoveEntity(EntityAlive npc)
        {
            try
            {
                int id = npc.entityId;
                if (ScCommunity.HiredBy(npc) > 0) ScMilIntro.Unhire(npc);
                ScCommunity.ClearSynced(npc, Cvar);
                ScCommunity.ClearSynced(npc, StageCvar);
                ScRuns.RemoveEntity(npc);
                ScRunners.ClearScoreCaches(id);
                ScLooks.Forget(id);
            }
            catch (Exception e) { ScLog.Once("mil-pilot-remove", e); }
        }

        /// <summary>
        /// Patches_Npc's SetDead (which runs again for every hit on the body), after the soldiers' backpack dropped: the pilot is dead.
        /// Before they were home: the contract fails. True for a pilot's body (no member's death, nothing else to do).
        /// </summary>
        internal static bool OnBodyDied(EntityAlive e)
        {
            int cid = CommunityOf(e);
            if (cid < 0) return false;
            try
            {
                if (!ScRegistry.Loaded) return true;
                CommunityState cs = ScCommunities.ById(cid);
                MilPilot p = cs != null ? cs.Community.Mil.Pilots.Find(x => x.Body == e.entityId) : null;
                if (p == null || p.Stage == StageGone) return true;
                bool open = p.Stage < StageHome && p.Contract > 0;
                died++;
                using (ScRegistry.Use(cid))
                {
                    p.Body = -1;
                    p.Stage = StageGone;                                 // before the contract closes: OnClosed has nobody to send off
                    ScLog.Out("military: the pilot (entity " + e.entityId + ") died (round MIL6b)");
                    if (open) ScMilContracts.FailPilot(cs, p.Contract, "the pilot died");
                    else ScPlayers.TellCommunityKey("scMilPilotDiedHome", "");
                    ScRegistry.SaveAtomic();
                }
            }
            catch (Exception ex) { ScLog.Once("mil-pilot-died", ex); }
            return true;
        }

        private static void TellNear(CommunityState cs, Vector3 at, string key)
        {
            foreach (EntityPlayer e in ScPlayers.Community(cs.Id).ToArray())
                if (e != null && ScRunners.XZ(e.position, at) <= BodyRange) ScCommunity.TellKey(e, key, "");
        }

        /// <summary>A line of theirs, heard by whoever is near.</summary>
        private static void Say(EntityAlive npc, string family, EntityPlayer to)
        {
            try { ScBarks.Say(npc, family, "GRANITE pilot (round MIL6b)", true, false, to); }
            catch (Exception e) { ScLog.Once("mil-pilot-say", e); }
        }

        // ------------------------------------------------------------------ the talk ----

        /// <summary>
        /// The dialog's requirement (ScMilPilot): "talk" - a pilot (their one phase); "come" - may be asked to come along (the fight or
        /// the way home, by a player of the community that rescues them, not following this one yet); "wait" - follows this player. Any machine.
        /// </summary>
        internal static bool Check(string v, EntityPlayer player, EntityNPC talkingTo)
        {
            EntityAlive npc = talkingTo != null ? (EntityAlive)talkingTo : ScFavours.CurrentNpc(player);
            int st = TalkStage(npc);
            if (st < 0 || player == null || npc.IsDead()) return false;
            bool mine = ScCommunity.HiredBy(npc) == player.entityId;
            switch (v)
            {
                case "come": return (st == StageFight || st == StageFollow) && !mine && ScPlayers.InCommunity(player, CommunityOf(npc));
                case "wait": return st == StageFollow && mine;
                default: return true;
            }
        }

        /// <summary>{pltalk}: what they say to being talked to, by the stage; never the line said last. voiceKey: its clip.</summary>
        internal static string Fill(string text, EntityAlive npc, out string voiceKey)
        {
            voiceKey = null;
            if (text.IndexOf("{pltalk}", StringComparison.Ordinal) < 0) return text;
            int st = TalkStage(npc);
            string family = st <= StageFight ? TalkFight : st == StageFollow ? TalkWay : st == StageHome ? TalkHome : LineLeave;
            List<string> keys = ScBarks.KeysOf(family);
            string key = keys.Count > 0 ? keys[dice.Next(keys.Count)] : null, last;
            if (keys.Count > 1 && lastSaid.TryGetValue(family, out last) && last == key) key = keys[(keys.IndexOf(key) + 1) % keys.Count];
            if (key != null) lastSaid[family] = key;
            voiceKey = key;
            return text.Replace("{pltalk}", key != null ? ScBarks.WordsOf(key) ?? "" : "");
        }

        /// <summary>The talk's answers: "Come with me." and "Wait here." (this machine: the server is asked).</summary>
        internal static void Ask(EntityAlive npc, int what)
        {
            if (npc != null && IsPilotBody(npc)) ScActions.Request(OpTalk, null, npc.entityId, what);
        }

        [ScAction(OpTalk)]
        private static void OnTalk(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            World w = ScCommunity.World;
            CommunityState cs = ScRegistry.Current;
            int id = args.Int(0, -1), what = args.Int(1, 0);
            EntityAlive npc = w != null && id >= 0 ? ScNpc.As(ScNpc.Loaded(w, id)) as EntityAlive : null;
            MilPilot p = cs != null && !cs.Personal ? cs.Community.Mil.Pilots.Find(x => x.Body == id) : null;
            if (p == null || npc == null || npc.IsDead() || CommunityOf(npc) != cs.Id || sender == null || sender.IsDead() || Vector3.Distance(sender.position, npc.position) > TalkRange)
            { reply.Done(); return; }
            if (p.Stage != StageFight && p.Stage != StageFollow) { reply.Done(); return; }
            if (what == TalkFollow && ScCommunity.HiredBy(npc) != sender.entityId && !ScDowned.IsDown(npc))
            {
                if (ScCommunity.HiredBy(npc) > 0) ScMilIntro.Unhire(npc);
                ScMilIntro.Hire(npc, sender);
                p.Waits = false;
                ScRegistry.SaveAtomic();
                Say(npc, LineFollow, sender);
                ScLog.Out("military: the pilot (entity " + id + ") comes with " + sender.PlayerDisplayName + ", asked (round MIL6b)");
            }
            else if (what == TalkWait && ScCommunity.HiredBy(npc) == sender.entityId)
            {
                StopFollowing(npc);
                p.Waits = true;
                ScRegistry.SaveAtomic();
                Say(npc, LineWait, sender);
                ScLog.Out("military: the pilot (entity " + id + ") waits at " + World.worldToBlockPos(npc.position) + ", asked by " + sender.PlayerDisplayName + " (round MIL6b)");
            }
            reply.Done();
        }

        // ------------------------------------------------------------------ the save ----

        /// <summary>milpilot=: one record after another ('|'), each name:value pairs (';'). Server only.</summary>
        internal static void Write(Community c, StringBuilder sb)
        {
            if (c == null || sb == null || c.Mil.Pilots.Count == 0) return;
            var o = new StringBuilder();
            foreach (MilPilot p in c.Mil.Pilots)
            {
                if (o.Length > 0) o.Append('|');
                o.Append("st:").Append(Num(p.Stage)).Append(";con:").Append(Num(p.Contract)).Append(";at:").Append(V(p.At)).Append(";m:").Append(p.Male ? "1" : "0");
                if (p.Wreck) o.Append(";wr:1");
                if (p.WreckDay >= 0) o.Append(";wd:").Append(Num(p.WreckDay));
                if (p.Body >= 0) o.Append(";b:").Append(Num(p.Body));
                if (p.Stage < StageHome) o.Append(";tot:").Append(Num(p.Total)).Append(";kil:").Append(Num(p.Killed));
                if (p.Waits) o.Append(";wt:1");
                if (p.HasLast) o.Append(";last:").Append(V(p.Last));
                if (p.LeaveAt > 0UL) o.Append(";lv:").Append(p.LeaveAt.ToString(CultureInfo.InvariantCulture));
            }
            sb.AppendLine("milpilot=" + o);
        }

        internal static void Parse(Community c, string val)
        {
            if (c == null) return;
            List<MilPilot> list = c.Mil.Pilots;
            list.Clear();
            foreach (string rec in (val ?? "").Split('|'))
            {
                if (rec.Trim().Length == 0) continue;
                var p = new MilPilot();
                bool at = false;
                foreach (string part in rec.Split(';'))
                {
                    int colon = part.IndexOf(':');
                    if (colon <= 0) continue;
                    string k = part.Substring(0, colon).Trim(), v = part.Substring(colon + 1).Trim();
                    int n;
                    ulong u;
                    bool num = int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n);
                    switch (k)
                    {
                        case "st": if (num && n >= StageSite && n <= StageGone) p.Stage = n; break;
                        case "con": if (num) p.Contract = Math.Max(0, n); break;
                        case "at": at = Vec(v, out p.At); break;
                        case "m": p.Male = v != "0"; break;
                        case "wr": p.Wreck = v == "1"; break;
                        case "wd": if (num) p.WreckDay = n; break;
                        case "b": if (num) p.Body = n; break;
                        case "tot": if (num) p.Total = Math.Max(0, n); break;
                        case "kil": if (num) p.Killed = Math.Max(0, n); break;
                        case "wt": p.Waits = v == "1"; break;
                        case "last": p.HasLast = Vec(v, out p.Last); break;
                        case "lv": if (ulong.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out u)) p.LeaveAt = u; break;
                        // any other name: a later round's
                    }
                }
                if (!at) { ScLog.Warn("registry: skipped a pilot it cannot read: " + rec + " (round MIL6b)"); continue; }
                if (p.Total <= 0) p.Total = Math.Max(1, ScConfig.MilitaryPilotZombies);
                list.Add(p);
            }
        }

        private static string V(Vector3i v) { return Num(v.x) + "," + Num(v.y) + "," + Num(v.z); }

        private static bool Vec(string s, out Vector3i v)
        {
            v = Vector3i.zero;
            string[] f = s.Split(',');
            int x, y, z;
            if (f.Length != 3 || !int.TryParse(f[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out x) || !int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out y)
                || !int.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out z)) return false;
            v = new Vector3i(x, y, z);
            return true;
        }

        // ------------------------------------------------------------------ the console ----

        internal static string Describe(CommunityState cs, MilContract k)
        {
            MilPilot p = Of(cs, k.Id);
            return p == null ? "" : ", the pilot: " + StageNames[p.Stage] + (p.Body >= 0 ? " (entity " + p.Body + ")" : "") + ", " + p.Killed + " of " + p.Total + " zombie(s) dead";
        }

        internal static void StatusLines(World w, CommunityState cs, List<string> o)
        {
            if (cs == null || cs.Personal) return;
            foreach (MilPilot p in cs.Community.Mil.Pilots)
            {
                EntityAlive npc = p.Body >= 0 ? ScNpc.As(ScNpc.Loaded(w, p.Body)) as EntityAlive : null;
                EntityPlayer lead = npc != null ? w.GetEntity(ScCommunity.HiredBy(npc)) as EntityPlayer : null;
                o.Add("pilot" + (p.Contract > 0 ? " of contract #" + p.Contract : " (contract closed)") + ": " + StageNames[p.Stage]
                      + (npc != null ? ", entity " + p.Body + " at " + npc.GetBlockPosition() + ", " + npc.Health + "/" + npc.GetMaxHealth() + " health" + (ScDowned.IsDown(npc) ? ", DOWN" : "") + (Riding(npc) ? ", riding" : "")
                         : p.Body >= 0 ? ", entity " + p.Body + " not loaded" : "")
                      + (lead != null ? ", follows " + lead.PlayerDisplayName : "") + (p.Waits ? ", told to wait" : "") + (p.Stage == StageFight ? ", " + p.Killed + " of " + p.Total + " zombie(s) dead" : "")
                      + "; wreck " + (p.Wreck ? "at " + p.At + (p.WreckDay >= 0 ? " until day " + p.WreckDay : "") : "none (planned at " + p.At + ")"));
            }
            o.Add("pilots this session: " + sites + " wreck(s), " + bodies + " made, " + spawned + " zombie(s), " + broughtHome + " brought home, " + died + " died, " + strays + " stray(s) taken away; wrecks no community holds: " + ScRegistry.WorldState.MilWrecks.Count + "; settings: " + ScConfig.MilitaryPilotLine());
        }
    }
}

/// <summary>Round MIL6b: ScMilPilot.Check's word (value) for the one talked to. Host and client.</summary>
public class DialogRequirementScMilPilot : BaseDialogRequirement
{
    public override bool CheckRequirement(EntityPlayer player, EntityNPC talkingTo)
    {
        try { return SurvivorCommunity.ScMilPilot.Check((Value ?? "").Trim().ToLowerInvariant(), player, talkingTo); }
        catch (Exception e) { SurvivorCommunity.ScLog.Once("req-milpilot", e); return false; }
    }
}

/// <summary>Round MIL6b: "Come with me." (value "come") and "Wait here." ("wait") to a downed pilot. Host and client.</summary>
public class DialogActionScMilPilot : BaseDialogAction
{
    public override void PerformAction(EntityPlayer player)
    {
        try
        {
            if (!(player is EntityPlayerLocal)) return;
            SurvivorCommunity.ScMilPilot.Ask(SurvivorCommunity.ScFavours.CurrentNpc(player),
                                             (Value ?? "").Trim().ToLowerInvariant() == "wait" ? SurvivorCommunity.ScMilPilot.TalkWait : SurvivorCommunity.ScMilPilot.TalkFollow);
        }
        catch (Exception e) { SurvivorCommunity.ScLog.Once("act-milpilot", e); }
    }
}
#endif
