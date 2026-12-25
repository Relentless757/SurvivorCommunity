using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Base defence D2: live horde attacks on the home base (BaseDefence_Plan.md in the game root; its section 6 decides).
    /// Host only, all behind BaseAttacks.
    ///   Call      attention (ScNoise) at 100 calls a horde - while the player is away too (D4, BaseAttacksAway), but only
    ///             once per absence: after one fight without the player a call waits for them (HoldsFullAttention: full
    ///             stays full until a call, whatever holds it back). Never within BaseAttackGapDays of the last attack's end,
    ///             never from 10:00 on blood-moon day until the blood moon ends at dawn (vanilla's blood moon comes for
    ///             the player at home already), never while an outpost attack is being fought (one live attack at a
    ///             time). Attention resets at the call and gains nothing while an attack is open.
    ///   Arrival   BaseAttackLeadMin..MaxHours later, from one side (the bearing kept with the attack). The player within
    ///             BaseAttackJoinRange of the zone fights it live; farther off, the defenders fight it alone (D4: Away). A
    ///             blood-moon window puts it off (so does the player being away once this absence's fight has been had):
    ///             it comes the lead time after the window is over.
    ///   Away      (D4) it lasts BaseAwayHoursBase + BaseAwayHoursPer10 per 10 attackers of game time, the defenders
    ///             wearing it down at the rate the defence rating gives (ScDefence). The player coming within
    ///             BaseAttackJoinRange joins it: the attackers not yet dealt with come live (their ammo is billed). Not
    ///             joined, it is settled on the rating (ScDefence.Settle: ammo, the hurt, maybe a death, morale). A powered
    ///             radio tells the player at the call, the arrival and the end; without one they hear on their return.
    ///   Size      (BaseAttackBase + gamestage x BaseAttackPerGamestage) x (1 + BaseAttackPerMember x residents),
    ///             BaseAttackMin..BaseAttackMax, fixed at the call.
    ///   Mix       vanilla's gamestage list BaseAttackGameStages (ScoutGSList: the screamer hordes, the one vanilla horde
    ///             that comes to a place): the stage for the host's gamestage names the entity group, so ferals and
    ///             radiated come when they would in vanilla. Never a WanderingHorde (its stages stop at 50).
    ///   Spawning  one a second, BaseAttackSpawnMin..Max m beyond the zone's edge within BaseAttackSpread degrees of the
    ///             bearing, on vanilla's own spawn-point rules (a loaded chunk, terrain mobs may spawn on, two free
    ///             blocks, BaseAttackMinPlayerRange from every player, clear of bedrolls), and only while vanilla's
    ///             live-zombie cap (AIDirector.CanSpawn) has room: they wait, never drop. After SideFailSeconds without a
    ///             spot on that side they may come from any side; after twice that with none at all (a base ringed by POI
    ///             floors or paving, which vanilla's terrain-only rule rejects), from any standable block in the ring.
    ///   Steering  marching zombies are kept on a point by the home block (an investigate position, re-asserted, as
    ///             vanilla's wandering hordes are). In the base they are let go to vanilla's horde behaviour - an
    ///             investigate position hides every non-player from them (EAISetNearestEntityAsTarget), so a steered
    ///             zombie would walk past the residents - and only nudged to another spot in the zone after IdleNudge
    ///             seconds with nothing to do. A zombie that wanders far off is steered back.
    ///   Defence   while it is live the residents defend the whole zone + BaseAttackDefendMargin (WideDefence: ScIntruder,
    ///             the leash ScFarFromPost, the watchdog), not just DefendBaseRadius around their posts - except a guard on
    ///             watch (D3, ScWatch), who stays at the Watch post and shoots from there.
    ///   Warning   none from here: a guard on watch calls the horde out (ScWatch, decision Q6) with ApproachPoint, SeenBy
    ///             and Centroid; Community.AttackWarned records what was told and is cleared with each call and ending.
    ///             vo4: the guard's call-outs, the all clear (ScWatch.CalloutClear, at Held) and the radio's words from home
    ///             (the call, the arrival, ScDefence's result) are spoken too (ScHordeVoice).
    ///   Held      every attacker dead while the player is home: the Defence morale part, sc_ev_defend, a tooltip and a
    ///             ledger line with what the fight cost the stockpile (ScAmmo's resupplies, NoteResupply).
    ///   Left      the player more than BaseAttackLeaveRange m outside the zone: the attackers still standing go, and the
    ///             defenders fight the rest alone (Away, the kills so far credited; D2 without BaseAttacksAway: they come
    ///             back the lead time after the player returns). A save and reload mid-fight brings back only the ones
    ///             still standing (the attackers are Dynamic and never saved), BaseAttackResumeSeconds after the load.
    ///   Timeout   BaseAttackMaxHours after it went live with no kill in the last game hour, the stragglers are let go
    ///             as ordinary zombies and it counts as held (none killed at all: they lost the trail).
    ///   Round MP6 (part H): one attack per community - its state was always the community record's; its session (attackers,
    ///             zone, clocks) is one per community too, and a community that pauses mid-fight lets its attackers go as a reload
    ///             would (ReleasePaused; round MP6 fix H-M2: back from a pause its clocks move on, ShiftPaused).
    /// </summary>
    public static class ScBaseAttack
    {
        public const int StateNone = 0, StateCalled = 1, StateLive = 2, StateAway = 3;
        public const string DefendEvent = ScLeadership.DefendEvent;
        /// <summary>Metres past the defended area a defender may go before its defence pauses (ScIntruder's stray rule)...</summary>
        public const float StrayExtra = 3f;
        /// <summary>...and before the leash and the watchdog's far rule walk it home: 2 m past the stray band, as at a post.</summary>
        public const float LeashExtra = 5f;
        /// <summary>Seconds without a spawn spot on the attack's side before the spawns may come from any side.</summary>
        private const int SideFailSeconds = 20;
        /// <summary>Seconds a zombie in the base may stand with no target and nowhere to go before it is sent elsewhere in the zone.</summary>
        private const float IdleNudge = 45f;
        /// <summary>A zombie this far outside the defended area is steered back to the base.</summary>
        private const float StrayBack = 20f;
        private const ulong TicksPerHour = 1000UL;
        private const ulong TicksPerDay = 24000UL;

        private sealed class Attacker
        {
            public Vector3 Steer;
            public bool Arrived;
            public float IdleSince;
        }

        /// <summary>
        /// Round MP6 (part H): one home's attack session - its attackers in the world, its zone as last seen (refreshed every tick)
        /// and the fight's clocks. One per community (ScHomeState); the old statics below read the row of the community in scope,
        /// so every community's home attack runs on its own.
        /// </summary>
        private sealed class AttackState
        {
            public readonly Dictionary<int, Attacker> Attackers = new Dictionary<int, Attacker>();
            public readonly List<int[]> Rects = new List<int[]>();
            public bool SessionReady;
            public float NextTick, ResumeAt, FirstSpawnAt, NextSave;
            public bool ArrivalTold, AnySide, LooseGround;
            public int SideFails, SpawnFails;
            public ulong LastProgress;
            public Vector3 HomeCentre;
            public int FighterId;
        }
        private static readonly ScHomeState<AttackState> homes = new ScHomeState<AttackState>();

        // session state: the attackers in the world, and the zone as last seen (refreshed every tick). Round MP6 (part H): the row
        // of the community in scope
        private static Dictionary<int, Attacker> attackers { get { return homes.Current.Attackers; } }
        private static readonly List<int> scratch = new List<int>();
        private static List<int[]> rects { get { return homes.Current.Rects; } }
        private static bool sessionReady { get { return homes.Current.SessionReady; } set { homes.Current.SessionReady = value; } }
        private static float nextTick { get { return homes.Current.NextTick; } set { homes.Current.NextTick = value; } }
        private static float resumeAt { get { return homes.Current.ResumeAt; } set { homes.Current.ResumeAt = value; } }
        private static float firstSpawnAt { get { return homes.Current.FirstSpawnAt; } set { homes.Current.FirstSpawnAt = value; } }
        private static float nextSave { get { return homes.Current.NextSave; } set { homes.Current.NextSave = value; } }
        private static bool arrivalTold { get { return homes.Current.ArrivalTold; } set { homes.Current.ArrivalTold = value; } }
        private static bool anySide { get { return homes.Current.AnySide; } set { homes.Current.AnySide = value; } }
        private static bool looseGround { get { return homes.Current.LooseGround; } set { homes.Current.LooseGround = value; } }
        private static int sideFails { get { return homes.Current.SideFails; } set { homes.Current.SideFails = value; } }
        private static int spawnFails { get { return homes.Current.SpawnFails; } set { homes.Current.SpawnFails = value; } }
        private static ulong lastProgress { get { return homes.Current.LastProgress; } set { homes.Current.LastProgress = value; } }
        private static int lastClass = -1;
        private static Vector3 homeCentre { get { return homes.Current.HomeCentre; } set { homes.Current.HomeCentre = value; } }
        /// <summary>Round MP0: the entity id of a community player last seen at the live fight (told when it is left), 0 = none.</summary>
        private static int fighterId { get { return homes.Current.FighterId; } set { homes.Current.FighterId = value; } }

        public static void Reset()
        {
            homes.Reset();                        // round MP6 (part H): every community's session
        }

        /// <summary>The registry was (re)loaded: whatever this session spawned is squared with it on the next tick.</summary>
        public static void OnRegistryChanged()
        {
            // round MP6 (part H): every community's session
            homes.ForEach((cid, s) => { s.Attackers.Clear(); s.SessionReady = false; });
        }

        /// <summary>
        /// Round MP6 (part H), the user's decision 9: a community whose players all went offline pauses - its ticks stop, but its live
        /// attackers would stay in the world as chunk observers and fight its residents with nobody there. A session that has
        /// attackers lets them go (despawned) and is no longer ready: when the community ticks again it resumes exactly as after a
        /// load (only the ones still standing come back, BaseAttackResumeSeconds later; then the usual rules - a fight nobody is at
        /// is handed to the defenders). Never with one community: the server stands still with nobody online.
        /// Round MP6 (fix H-m1): called by ScTicker once a pass with the communities that have a player online - "paused" is decided
        /// from that list, not from 5 real seconds without a tick (a stall, or a step that threw before this one, despawned a fight
        /// its players were at).
        /// </summary>
        internal static void ReleasePaused(World w, List<int> online)
        {
            if (ScCommunities.Count < 2) return;
            foreach (KeyValuePair<int, AttackState> kv in homes.Rows())
            {
                AttackState s = kv.Value;
                if (s.Attackers.Count == 0 || online.Contains(kv.Key)) continue;
                int gone = Release(s.Attackers, w, true);
                s.SessionReady = false;
                ScLog.Out("base attack: community " + kv.Key + " paused mid-fight (none of its players online) - " + gone + " attacker(s) despawned; the ones still standing come back when it resumes");
            }
        }

        /// <summary>
        /// Round MP6 (fix H-M2): the community in scope was paused for gap world ticks while others played (ScTicker.PauseShift) - its
        /// open attack's stamps move on by the gap, so the arrival, the defenders' fight and a live fight's length pick up where
        /// they stood, and the gap to the next call does not run while it was paused. A stamp already past stays past.
        /// </summary>
        internal static void ShiftPaused(Community c, ulong gap)
        {
            if (c.AttackNotBefore > 0UL) c.AttackNotBefore += gap;
            if (c.AttackState == StateNone) return;
            if (c.AttackArrive > 0UL) c.AttackArrive += gap;
            if (c.AttackStarted > 0UL) c.AttackStarted += gap;
            if (c.AttackAwaySince > 0UL) c.AttackAwaySince += gap;
            if (c.AttackAwayEnd > 0UL) c.AttackAwayEnd += gap;
            if (lastProgress > 0UL) lastProgress += gap;
            ScLog.Out("base attack: the open attack (state " + c.AttackState + ") was paused - its clocks move on by " + (gap / 1000f).ToString("0.#", CultureInfo.InvariantCulture) + " game hour(s)");
        }

        public static bool Open { get { return ScRegistry.Community.AttackState != StateNone; } }
        public static bool Live { get { return ScRegistry.Community.AttackState == StateLive; } }
        /// <summary>The defenders are fighting the open attack alone (D4): the player is away.</summary>
        public static bool Away { get { return ScRegistry.Community.AttackState == StateAway; } }

        /// <summary>
        /// A full attention meter stays full until a horde is called (ScNoise): whatever holds the call back - the player
        /// away (the user's D2 answer), the gap, the blood moon, an outpost fight - the dead do not forget the base.
        /// </summary>
        public static bool HoldsFullAttention { get { return ScConfig.BaseAttacks && !Open; } }

        /// <summary>The residents defend the whole zone + BaseAttackDefendMargin (a live attack, the zone known).</summary>
        public static bool WideDefence { get { return Live && rects.Count > 0; } }

        // ------------------------------------------------------------------ geometry ----

        /// <summary>Metres outside the home zone, XZ (0 inside), from the zone as last refreshed; MaxValue with none.</summary>
        public static float OutsideZone(Vector3 p)
        {
            if (rects.Count == 0) return float.MaxValue;
            float best = float.MaxValue;
            for (int i = 0; i < rects.Count; i++)
            {
                int[] r = rects[i];
                float dx = Math.Max(Math.Max(r[0] - p.x, 0f), p.x - (r[1] + 1));
                float dz = Math.Max(Math.Max(r[2] - p.z, 0f), p.z - (r[3] + 1));
                float d = dx * dx + dz * dz;
                if (d < best) best = d;
            }
            return Mathf.Sqrt(best);
        }

        /// <summary>Inside the zone + BaseAttackDefendMargin (+ extra) - the area defended during an attack.</summary>
        public static bool InDefenceArea(Vector3 p, float extra = 0f)
        {
            return OutsideZone(p) <= ScConfig.BaseAttackDefendMargin + extra;
        }

        /// <summary>
        /// Round tm1 (ScTeam, decision 4): the box round the defended area (the zone + BaseAttackDefendMargin + extra, from
        /// the zone as last refreshed), centered at height y and 2 x halfHeight tall, for one entity sweep over the whole
        /// area. False with no zone known.
        /// </summary>
        public static bool DefenceBounds(float y, float halfHeight, float extra, out Bounds b)
        {
            b = default(Bounds);
            if (rects.Count == 0) return false;
            float m = ScConfig.BaseAttackDefendMargin + extra;
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            for (int i = 0; i < rects.Count; i++)
            {
                int[] r = rects[i];
                x0 = Math.Min(x0, r[0]);
                x1 = Math.Max(x1, r[1] + 1);
                z0 = Math.Min(z0, r[2]);
                z1 = Math.Max(z1, r[3] + 1);
            }
            b = new Bounds(new Vector3((x0 + x1) * 0.5f, y, (z0 + z1) * 0.5f), new Vector3(x1 - x0 + 2f * m, 2f * halfHeight, z1 - z0 + 2f * m));
            return true;
        }

        public static bool PlayerHome(EntityPlayer player)
        {
            return player != null && OutsideZone(player.position) <= ScConfig.BaseAttackHomeMargin;
        }

        /// <summary>Near enough to fight it (D4): an arriving horde comes live and an away fight is joined within BaseAttackJoinRange.</summary>
        public static bool Near(EntityPlayer player)
        {
            return player != null && OutsideZone(player.position) <= Math.Max(ScConfig.BaseAttackHomeMargin, ScConfig.BaseAttackJoinRange);
        }

        /// <summary>
        /// Round MP0: a community player near enough to fight it (Near) - any of them, so a client at home gets the real fight,
        /// not only the host's own player - or null. In single player the one player, exactly as Near(player) was.
        /// </summary>
        public static EntityPlayer NearPlayer()
        {
            List<EntityPlayer> all = ScPlayers.All;
            for (int i = 0; i < all.Count; i++)
                if (ScPlayers.InCommunity(all[i]) && Near(all[i])) return all[i];
            return null;
        }

        /// <summary>Round MP0: any community player near enough to fight it (NearPlayer).</summary>
        public static bool AnyNear()
        {
            return NearPlayer() != null;
        }

        /// <summary>Round MP0: the community players home (PlayerHome) - any of them, not only the host's own player.</summary>
        public static bool AnyHome()
        {
            List<EntityPlayer> all = ScPlayers.All;
            for (int i = 0; i < all.Count; i++)
                if (ScPlayers.InCommunity(all[i]) && PlayerHome(all[i])) return true;
            return false;
        }

        /// <summary>
        /// Round MP0: a community player within BaseAttackLeaveRange of the zone, or null - a live fight goes on while any one
        /// of them is there (it was the host's own player alone).
        /// </summary>
        private static EntityPlayer InFight()
        {
            List<EntityPlayer> all = ScPlayers.All;
            for (int i = 0; i < all.Count; i++)
                if (ScPlayers.InCommunity(all[i]) && OutsideZone(all[i].position) <= ScConfig.BaseAttackLeaveRange) return all[i];
            return null;
        }

        /// <summary>Round MP0: a tell to every community player within BaseAttackLeaveRange of the zone (those at the fight).</summary>
        internal static void TellInFight(string text, string sound)
        {
            List<EntityPlayer> all = ScPlayers.All;
            for (int i = 0; i < all.Count; i++)
                if (ScPlayers.InCommunity(all[i]) && OutsideZone(all[i].position) <= ScConfig.BaseAttackLeaveRange) ScCommunity.Tell(all[i], text, sound);
        }

        /// <summary>Round MP4 (part: tells): TellInFight by localization key (ScCommunity.TellKey: each player's own language).</summary>
        internal static void TellInFightKey(string key, string sound, params object[] args)
        {
            List<EntityPlayer> all = ScPlayers.All;
            for (int i = 0; i < all.Count; i++)
                if (ScPlayers.InCommunity(all[i]) && OutsideZone(all[i].position) <= ScConfig.BaseAttackLeaveRange) ScCommunity.TellKey(all[i], key, sound, args);
        }

        /// <summary>A horde may come while the player is away (D4): switched on, and this absence's one fight not yet had.</summary>
        private static bool AwayAllowed(Community c)
        {
            return ScConfig.BaseAttacksAway && !c.AttackAwayUsed;
        }

        /// <summary>How far from 'from' the zone ends along 'dir' (its last block on that line, for an L or a T too).</summary>
        private static float EdgeAlong(Vector3 from, Vector3 dir)
        {
            float last = 0f;
            for (float t = 0f; t <= 400f; t += 2f)
                if (OutsideZone(from + dir * t) <= 0f) last = t;
            return last;
        }

        private static Vector3 Dir(float bearingDeg)
        {
            float a = bearingDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));     // 0 = north (+z), 90 = east (+x)
        }

        /// <summary>
        /// The eight sides, from north clockwise - player text (scWatchGathering, scDefRadioCall ...) and, vo4, the suffix of
        /// the spoken horde warnings' keys (scHordeGather_northeast: ScHordeVoice.SideKey). American spelling, no hyphen.
        /// </summary>
        private static readonly string[] SideNames = { "north", "northeast", "east", "southeast", "south", "southwest", "west", "northwest" };

        public static string Side(int bearing)
        {
            int i = Mathf.RoundToInt(((bearing % 360) + 360) % 360 / 45f) % 8;
            return SideNames[i];
        }

        /// <summary>A random spot inside the zone (inset 2 m), at the home block's height.</summary>
        private static Vector3 ZonePoint(GameRandom rnd)
        {
            if (rects.Count == 0) return homeCentre;
            int[] r = rects[rnd.RandomRange(0, rects.Count)];
            float x0 = r[0] + 2f, x1 = r[1] - 1f, z0 = r[2] + 2f, z1 = r[3] - 1f;
            if (x1 < x0) { x0 = r[0]; x1 = r[1] + 1f; }
            if (z1 < z0) { z0 = r[2]; z1 = r[3] + 1f; }
            return new Vector3(x0 + rnd.RandomFloat * (x1 - x0), homeCentre.y, z0 + rnd.RandomFloat * (z1 - z0));
        }

        // ------------------------------------------------------------------ rules ----

        /// <summary>
        /// From 10:00 on blood-moon day (a 1-2 hour lead never lands an arrival in the afternoon) until the blood moon ends
        /// at the next dawn. (Vanilla moves BloodMoonDay on to the next blood moon at that dawn - EndBloodMoon ->
        /// CalcNextDay - so the day after is never "blood-moon day + 1" here.)
        /// </summary>
        public static bool BloodMoonWindow(World w)
        {
            try
            {
                if (w == null) return false;
                if (w.aiDirector != null && w.aiDirector.BloodMoonComponent != null && w.aiDirector.BloodMoonComponent.BloodMoonActive) return true;
                int bm = GameStats.GetInt(EnumGameStats.BloodMoonDay);
                if (bm <= 0) return false;
                int day = GameUtils.WorldTimeToDays(w.worldTime), hour = GameUtils.WorldTimeToHours(w.worldTime);
                if (day == bm && hour >= 10) return true;
            }
            catch (Exception e)
            {
                ScLog.Once("baseattack-bloodmoon", e);
            }
            return false;
        }

        /// <summary>
        /// Why no horde could be called right now (null: it could). 'forced' (the console) skips the gap, the blood moon and
        /// the player being away (such a call waits for them like any other).
        /// </summary>
        public static string WhyNoCall(World w, EntityPlayer player, bool forced)
        {
            Community c = ScRegistry.Community;
            if (!ScConfig.BaseAttacks) return "base attacks are off (BaseAttacks=false)";
            if (!forced && !ScConfig.BaseNoise) return "the noise meter is off (BaseNoise=false): only the console calls one";
            if (!c.HasHome) return "no community home";
            if (Open) return "an attack is already open";
#if SC_V34
            if (ScEvents.RaidAt(ScRegistry.CurrentId)) return "raiders are in the home (a random event)";      // round EV3
#endif
            if (!EntityFactory.EnemySpawnMode) return "enemy spawning is off";
            if (!forced && w.worldTime < c.AttackNotBefore) return "too soon after the last attack (not before " + Clock(c.AttackNotBefore) + ")";
            if (!forced && BloodMoonWindow(w)) return "the blood moon (no calls from 10:00 on its day until it ends at dawn)";
            // only an outpost fight where the player is: one they walked away from stays live in name for hours (the E5 review's N5).
            // Round MP0: where any community player is
            if (player != null ? ScOutpostRisk.AnyLiveNearPlayers() : ScOutpostRisk.AnyLive()) return "an outpost attack is being fought";
            if (ScEncSiege.Live) return "an enclave's siege is being fought";       // E5: one live attack at a time
            // round MP0: any community player near counts as the player near (a client at home too)
            if (!forced && !AnyNear() && !AwayAllowed(c))
                return ScConfig.BaseAttacksAway ? "the defenders already fought a horde while the player was away (one per absence: the next call waits for them)"
                                                : "the player is away from home (a call waits for them)";
            return null;
        }

        /// <summary>
        /// Round MP5 (part W): the player whose gamestage sizes and mixes the home's horde - "the players involved": of the
        /// community players near enough to fight it (Near) the one with the highest gamestage; with none near (a fight without
        /// the player, a siege) of every community player online (StrongestOnline); else the given player (the anchor). On a
        /// client (its window's figures), the given player. In single player always the one player, exactly as before.
        /// </summary>
        public static EntityPlayer InvolvedPlayer(EntityPlayer player)
        {
            if (!ScRegistry.Loaded) return player;
            return Strongest(true) ?? StrongestOnline(player);
        }

        /// <summary>Round MP5 (part W): the community player online with the highest gamestage (alive or not), else fallback. Server side.</summary>
        public static EntityPlayer StrongestOnline(EntityPlayer fallback)
        {
            if (!ScRegistry.Loaded) return fallback;
            return Strongest(false) ?? fallback;
        }

        private static EntityPlayer Strongest(bool nearOnly)
        {
            EntityPlayer best = null;
            int bestGs = int.MinValue;
            List<EntityPlayer> all = ScPlayers.All;
            for (int i = 0; i < all.Count; i++)
            {
                EntityPlayer p = all[i];
                // round MP5 (review W-m3): "near" is anyone at the fight - Near, or within BaseAttackLeaveRange, as InFight (the
                // call's size and the window's figure read it too)
                if (p == null || !ScPlayers.InCommunity(p) || (nearOnly && !Near(p) && OutsideZone(p.position) > ScConfig.BaseAttackLeaveRange)) continue;
                int gs;
                try { gs = p.gameStage; } catch (Exception) { continue; }
                if (gs > bestGs) { bestGs = gs; best = p; }
            }
            return best;
        }

        /// <summary>How many come: the decided sizes, about 8 early, 14 at gamestage 50, 22 at 100, +5% per resident.</summary>
        public static int Size(EntityPlayer player)
        {
            int gs = 0;
            // round MP0: the anchor's gamestage (the host's own player whenever there is one). Round MP5 (part W): the players
            // involved (InvolvedPlayer)
            EntityPlayer by = InvolvedPlayer(player);
            try { gs = by != null ? by.gameStage : 0; } catch (Exception) { }
            int residents = ScRegistry.CountStatus(MemberStatus.Resident);
            float n = (ScConfig.BaseAttackBase + gs * ScConfig.BaseAttackPerGamestage) * (1f + ScConfig.BaseAttackPerMember * residents);
            int hi = Math.Max(1, ScConfig.BaseAttackMax);
            return Mathf.Clamp(Mathf.RoundToInt(n), Math.Min(hi, Math.Max(1, ScConfig.BaseAttackMin)), hi);
        }

        private static ulong LeadTicks(GameRandom rnd)
        {
            float lo = Math.Max(0f, ScConfig.BaseAttackLeadMinHours), hi = Math.Max(lo, ScConfig.BaseAttackLeadMaxHours);
            return (ulong)((lo + rnd.RandomFloat * (hi - lo)) * TicksPerHour);
        }

        // ------------------------------------------------------------------ the ticker ----

        /// <summary>ScTicker, every second: the call, the arrival, the fight.</summary>
        public static void Tick(World w, EntityPlayer player)
        {
            try
            {
                if (w == null || player == null) return;
                float now = Time.unscaledTime;
                // round MP6 (fix H-m1): a paused community's live attackers go from ScTicker (ReleasePaused), by its online list
                if (now < nextTick) return;
                nextTick = now + 1f;
                // the pause menu stops the world but not this ticker: nothing spawns into a frozen world
                if (GameManager.Instance != null && GameManager.Instance.IsPaused()) return;
                Community c = ScRegistry.Community;
                ScZone.Rects(rects);
                if (!c.HasHome || rects.Count == 0)
                {
                    if (Open) Abort(w, "the community has no home any more");
                    return;
                }
                homeCentre = new Vector3(c.Home.x + 0.5f, c.Home.y, c.Home.z + 0.5f);
                if (Open && !ScConfig.BaseAttacks) { Abort(w, "BaseAttacks is off"); return; }
                SaneTimes(w, c);
                ScDefence.TickNews(player, now);
                // round MP0: any community player back near enough
                if (c.AttackAwayUsed && c.AttackState == StateNone && AnyNear())
                {
                    // back (near enough to fight one live) with no attack open: the next absence may have its fight
                    c.AttackAwayUsed = false;
                    ScRegistry.SaveAtomic();
                }
                switch (c.AttackState)
                {
                    case StateNone:
                        if (c.Attention >= 100f && WhyNoCall(w, player, false) == null) Call(w, player, 0, false, "attention 100%");
                        break;
                    case StateCalled:
                        TickCalled(w, player, c);
                        break;
                    case StateLive:
                        TickLive(w, player, c, now);
                        break;
                    case StateAway:
                        TickAway(w, player, c, now);
                        break;
                    default:
                        ScLog.Warn("unknown base attack state " + c.AttackState + " - cleared");
                        Clear(c);
                        ScRegistry.SaveAtomic();
                        break;
                }
            }
            catch (Exception e)
            {
                ScLog.Once("baseattack-tick", e);
            }
        }

        /// <summary>
        /// The world clock went back (an older save, a time command) or the registry was edited: no wait longer than the
        /// gap, no arrival further off than the longest lead (then it comes the lead time after the player is home), no
        /// fight that started in the future (the timeout would never come).
        /// </summary>
        private static void SaneTimes(World w, Community c)
        {
            ulong now = w.worldTime;
            ulong gapEnd = now + (ulong)(Math.Max(0f, ScConfig.BaseAttackGapDays) * TicksPerDay);
            if (c.AttackNotBefore > gapEnd) { c.AttackNotBefore = gapEnd; ScLog.Out("base attack: the next call's wait was beyond the gap (clock went back?) - now " + Clock(gapEnd)); }
            if (c.AttackState == StateCalled && c.AttackArrive > now + (ulong)((Math.Max(0f, ScConfig.BaseAttackLeadMaxHours) + 1f) * TicksPerHour))
            {
                c.AttackArrive = 0UL;
                ScLog.Out("base attack: the arrival was further off than any lead (clock went back?) - it comes the lead time after the player is home");
            }
            if (c.AttackState == StateLive && c.AttackStarted > now) c.AttackStarted = now;
            if (c.AttackState == StateAway)
            {
                ulong span = AwayTicks(c.AttackSize - c.AttackAwayBase);
                if (c.AttackAwaySince > now || c.AttackAwayEnd > now + span || c.AttackAwayEnd == 0UL)
                {
                    c.AttackAwaySince = now;
                    c.AttackAwayEnd = now + span;
                    ScLog.Out("base attack: the defenders' fight was in the future (clock went back?) - it runs its full length from " + Clock(now));
                }
            }
            if (lastProgress > now) lastProgress = now;
        }

        /// <summary>How long the defenders hold out alone against 'left' attackers (D4): BaseAwayHoursBase + BaseAwayHoursPer10 per 10.</summary>
        private static ulong AwayTicks(int left)
        {
            float h = Math.Max(0.25f, ScConfig.BaseAwayHoursBase + ScConfig.BaseAwayHoursPer10 * Math.Max(0, left) / 10f);
            return (ulong)(h * TicksPerHour);
        }

        private static string Hours(ulong ticks)
        {
            return Math.Max(1, Mathf.RoundToInt(ticks / (float)TicksPerHour)).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>A horde is called: size, side and arrival are fixed now. 'size' 0 = the usual; 'now' = it arrives at once.</summary>
        public static void Call(World w, EntityPlayer player, int size, bool now, string why)
        {
            Community c = ScRegistry.Community;
            GameRandom rnd = w.GetGameRandom();
            Release(w, true);
            c.AttackState = StateCalled;
            c.AttackBearing = rnd.RandomRange(0, 360);
            c.AttackSize = size > 0 ? Math.Min(size, 200) : Size(player);
            c.AttackSpawned = c.AttackKilled = 0;
            c.AttackAmmoRounds = c.AttackAmmoPoints = 0;
            c.AttackStarted = 0UL;
            c.AttackArrive = w.worldTime + (now ? 0UL : LeadTicks(rnd));
            if (c.AttackArrive == 0UL) c.AttackArrive = 1UL;
            c.Attention = 0f;                     // the dead have found the base: attention starts over
            c.AttackWarned = 0;
            c.AttackAwaySince = c.AttackAwayEnd = 0UL;
            c.AttackAwayBase = 0;
            c.AttackHeard = 0;
            sessionReady = true;
            // at the base only a guard on watch sees a horde coming (decision Q6) - ScWatch's call-out, within the second;
            // away (beyond the join range: it will be the defenders' fight), a powered radio tells of it (D4)
            bool radio = false;
            // round MP0: away = no community player near; the radio's news goes to every community player
            bool near = AnyNear();
            if (!near && ScDefence.Radio())
            {
                radio = true;
                c.AttackHeard |= 1;
                // round MP4 (part: tells): this file's tells go by localization key (ScCommunity.TellKey / ScPlayers.TellCommunityKey), so each player reads them in their own language
                ScPlayers.TellCommunityKey("scDefRadioCall", "ui_denied", c.AttackSize, Side(c.AttackBearing),
                                           Hours(c.AttackArrive > w.worldTime ? c.AttackArrive - w.worldTime : 0UL));
#if SC_V34
                // vo4: and spoken, while you carry a handheld. Round MP5 (merge): SayAway takes any player (part R) - the host's own
                // is judged as before, the remote players away get the line once (a dedicated server too)
                ScHordeVoice.SayAway(HordeMoment.Call, Side(c.AttackBearing), null, player, false);
#endif
            }
            ScLog.Out("base attack called (" + why + "): " + c.AttackSize + " zombie(s) from the " + Side(c.AttackBearing)
                      + " (bearing " + c.AttackBearing + "), arriving " + Clock(c.AttackArrive) + "; mix " + Mix(InvolvedPlayer(player))   // round MP5 (part W)
                      + (near ? "" : radio ? "; the player is away - told over the radio" : "; the player is away - no radio to hear it"));
            ScRegistry.SaveAtomic();
        }

        private static void TickCalled(World w, EntityPlayer player, Community c)
        {
            bool near = AnyNear();      // round MP0: any community player near
            // the blood moon holds every arrival; an outpost (E5: or an enclave's siege) being fought holds one the player
            // would fight live - only an outpost fight where the player is (E10, the E5 review's R3: one they walked away from
            // stays live in name until its deadline, AnyLiveNear's N5). Round MP0: where any community player is
            bool held = BloodMoonWindow(w) || (near && (ScOutpostRisk.AnyLiveNearPlayers() || ScEncSiege.Live));
            if (c.AttackArrive == 0UL)
            {
                // put off (the blood moon, an outpost fight, or the player away with this absence's fight had): it comes
                // the lead time after that is over
                if (!held && (near || AwayAllowed(c)))
                {
                    c.AttackArrive = w.worldTime + LeadTicks(w.GetGameRandom());
                    ScLog.Out("base attack: no longer held back - " + (c.AttackSize - c.AttackKilled) + " zombie(s) arrive " + Clock(c.AttackArrive));
                    ScRegistry.SaveAtomic();
                }
                return;
            }
            if (w.worldTime < c.AttackArrive) return;
            if (held || (!near && !AwayAllowed(c)))
            {
                c.AttackArrive = 0UL;
                ScLog.Out("base attack due but " + (held ? "it is the blood moon or an outpost fight" : "the player is away and this absence's fight was had") + " - it waits");
                ScRegistry.SaveAtomic();
                return;
            }
            if (near) GoLive(w, c);
            else GoAway(w, player, c, false);
        }

        // ------------------------------------------------------------------ without the player (D4) ----

        /// <summary>
        /// The defenders fight it alone: at the arrival with the player far off, or handed over when the player left a live
        /// fight ('handoff'). It lasts AwayTicks of the ones not yet killed (those already killed are credited).
        /// </summary>
        private static void GoAway(World w, EntityPlayer player, Community c, bool handoff)
        {
            c.AttackState = StateAway;
            c.AttackSpawned = c.AttackKilled;
            if (c.AttackStarted == 0UL) c.AttackStarted = w.worldTime;
            c.AttackAwaySince = w.worldTime;
            c.AttackAwayBase = c.AttackKilled;
            int left = c.AttackSize - c.AttackKilled;
            ulong span = AwayTicks(left);
            c.AttackAwayEnd = w.worldTime + span;
            c.AttackAwayUsed = true;               // this absence's fight
            bool radio = false;
            if (handoff)
            {
                // round MP0: 'player' is the one who left the fight (Suspend)
                if (player != null) ScCommunity.TellKey(player, "scBaseLeftAway", "ui_denied", left, Hours(span));
            }
            else if (ScDefence.Radio())
            {
                radio = true;
                c.AttackHeard |= 2;
                // round MP0: the radio's news to every community player
                if (player != null) ScPlayers.TellCommunityKey("scDefRadioArrived", "ui_denied", left, Side(c.AttackBearing), Hours(span));
#if SC_V34
                // vo4: and spoken, while you carry a handheld. Round MP5 (merge): any player, as the call
                if (player != null) ScHordeVoice.SayAway(HordeMoment.Arrived, Side(c.AttackBearing), null, player, false);
#endif
            }
            ScLog.Out("base attack " + (handoff ? "handed to the defenders (the player left the fight)" : "arrives with the player away") + ": " + left + " zombie(s) from the "
                      + Side(c.AttackBearing) + (c.AttackKilled > 0 ? " (" + c.AttackKilled + " already killed)" : "") + "; the defenders hold until " + Clock(c.AttackAwayEnd)
                      + " (rating " + ScDefence.Rating(left, null) + ")" + (handoff ? "" : radio ? "; told over the radio" : "; no radio to hear it"));
            ScRegistry.SaveAtomic();
        }

        /// <summary>How many the defenders have dealt with by 't': the credited ones, plus the rest at the rate the rating gives.</summary>
        private static int Dealt(Community c, ulong t)
        {
            int left = c.AttackSize - c.AttackAwayBase;
            if (left <= 0) return c.AttackSize;
            ulong span = c.AttackAwayEnd > c.AttackAwaySince ? c.AttackAwayEnd - c.AttackAwaySince : 1UL;
            float frac = t <= c.AttackAwaySince ? 0f : Mathf.Clamp01((t - c.AttackAwaySince) / (float)span);
            int rating = ScDefence.Rating(left, null);
            return Math.Min(c.AttackSize, c.AttackAwayBase + Mathf.FloorToInt(left * frac * rating / 100f));
        }

        private static void TickAway(World w, EntityPlayer player, Community c, float now)
        {
            // one live attack at a time: back from an outpost (E5: or an enclave's siege) still being fought, the defenders
            // carry on until it is over - an outpost fight only where the player is (E10, the E5 review's R3: AnyLiveNear).
            // Round MP0: any community player back near joins it (they are told), an outpost fight where any of them is
            EntityPlayer back = NearPlayer();
            if (back != null && !ScOutpostRisk.AnyLiveNearPlayers() && !ScEncSiege.Live) { Join(w, back, c); return; }
            if (w.worldTime >= c.AttackAwayEnd) { SettleAway(w, player, c, -1, "the defenders fought it alone"); return; }
            int dealt = Dealt(c, w.worldTime);
            if (dealt > c.AttackKilled)
            {
                c.AttackKilled = dealt;
                if (now >= nextSave) { nextSave = now + 10f; ScRegistry.SaveAtomic(); }
            }
        }

        /// <summary>The player is back in time: what the defenders have dealt with is billed, the rest come live.</summary>
        private static void Join(World w, EntityPlayer player, Community c)
        {
            c.AttackKilled = Math.Max(c.AttackKilled, Dealt(c, w.worldTime));
            if (c.AttackKilled >= c.AttackSize)
            {
                // the defenders had already finished it (a rating of 100 on its last tick): their win, not the player's
                SettleAway(w, player, c, ScDefence.Held, "the defenders finished it as the player came back");
                return;
            }
            int part = c.AttackKilled - c.AttackAwayBase;
            int took = ScDefence.TakeAmmo(ScDefence.Bundles(part, 1f));
            int left = c.AttackSize - c.AttackKilled;
            ScLog.Out("base attack joined: the player is back - the defenders dealt with " + part + " (" + took + " ammo unit(s)), " + left + " come live");
            c.AttackAwaySince = c.AttackAwayEnd = 0UL;
            c.AttackAwayBase = 0;
            if (player != null) ScCommunity.TellKey(player, "scDefJoin", "ui_denied", part, left, took);
            GoLive(w, c);
        }

        /// <summary>Not joined in time (or the console): settled on the defence rating; only the ones not yet killed count.</summary>
        private static void SettleAway(World w, EntityPlayer player, Community c, int forced, string why)
        {
            int left = Math.Max(1, c.AttackSize - c.AttackAwayBase);
            ScSalvage.NoteAwayTotal(Math.Max(left, c.AttackSize));   // round m1f: the whole horde's corpse pile, your kills before you left too
            Release(w, true);
            // the attack is closed before its costs are applied: should anything in them throw, the tick does not settle it
            // again every second (ammo, the hurt and the death rolls once only)
            c.Attention = 0f;
            c.AttackNotBefore = w.worldTime + (ulong)(Math.Max(0f, ScConfig.BaseAttackGapDays) * TicksPerDay);
            Clear(c);
            ScRegistry.SaveAtomic();
            ScDefence.Settle(w, player, left, 0, false, forced, why);
            ScRegistry.SaveAtomic();
        }

        /// <summary>
        /// sc attack settle [held|damaged|overrun]: the open attack ends now as a fight without the player would - its
        /// attackers in the world go, and the ones not yet killed are settled on the rating (or the given result).
        /// </summary>
        public static bool SettleNow(World w, EntityPlayer player, int forced)
        {
            Community c = ScRegistry.Community;
            if (!Open) return false;
            if (c.AttackState != StateAway) c.AttackAwayBase = c.AttackKilled;
            SettleAway(w, player, c, forced, "the console");
            return true;
        }

        private static void GoLive(World w, Community c)
        {
            c.AttackState = StateLive;
            c.AttackStarted = w.worldTime;
            c.AttackSpawned = c.AttackKilled;      // everyone not yet killed comes
            Release(w, true);
            StartSession(w, 0f);
            ScLog.Out("base attack arrives: " + (c.AttackSize - c.AttackKilled) + " zombie(s) from the " + Side(c.AttackBearing));
            ScRegistry.SaveAtomic();
        }

        private static void StartSession(World w, float graceUntil)
        {
            sessionReady = true;
            resumeAt = graceUntil;
            firstSpawnAt = 0f;
            arrivalTold = anySide = looseGround = false;
            sideFails = spawnFails = 0;
            lastProgress = w.worldTime;
        }

        private static void TickLive(World w, EntityPlayer player, Community c, float now)
        {
            if (!sessionReady)
            {
                // loaded mid-fight: the attackers were never saved (Dynamic) - only the ones still standing come back
                attackers.Clear();
                c.AttackSpawned = c.AttackKilled;
                StartSession(w, now + Math.Max(0f, ScConfig.BaseAttackResumeSeconds));
                ScLog.Out("base attack resumes after a load: " + (c.AttackSize - c.AttackKilled) + " zombie(s) still standing come back from the " + Side(c.AttackBearing));
                ScRegistry.SaveAtomic();
            }
            // round MP0: the fight goes on while any community player is within the leave range; it is left only when none is
            // (told to the last one seen in it, else the anchor - in single player the player, as before)
            EntityPlayer fighting = InFight();
            if (fighting == null)
            {
                EntityPlayer left = ScPlayers.ByEntity(fighterId);
                Suspend(w, left != null ? left : player, c);
                return;
            }
            fighterId = fighting.entityId;

            bool changed = Watch(w, c, now);
            if (c.AttackSpawned < c.AttackSize && now >= resumeAt && TrySpawn(w, player, c, now)) changed = true;

            if (c.AttackSpawned >= c.AttackSize && attackers.Count == 0)
            {
                // nothing killed (nothing could be spawned, or a size of 0) is no win
                if (c.AttackKilled > 0) Held(w, player, c, false);
                else LostTrail(w, c);
                return;
            }
            if (w.worldTime >= c.AttackStarted + (ulong)(Math.Max(0.5f, ScConfig.BaseAttackMaxHours) * TicksPerHour)
                && w.worldTime >= lastProgress + TicksPerHour)
            {
                if (c.AttackKilled > 0) Held(w, player, c, true);
                else LostTrail(w, c);
                return;
            }
            if (!arrivalTold && attackers.Count > 0 && (AnyAtTheWalls(w) || now - firstSpawnAt >= 60f))
            {
                arrivalTold = true;
                TellInFightKey("scBaseArrived", "ui_denied", c.AttackSize - c.AttackKilled);   // round MP0: everyone at the fight
            }
            KeepGrid(w, c);
            if (changed && now >= nextSave) { nextSave = now + 10f; ScRegistry.SaveAtomic(); }
        }

        /// <summary>Counts the dead and steers the rest. True when a count changed.</summary>
        private static bool Watch(World w, Community c, float now)
        {
            bool changed = false;
            scratch.Clear();
            scratch.AddRange(attackers.Keys);
            GameRandom rnd = w.GetGameRandom();
            foreach (int id in scratch)
            {
                Attacker r = attackers[id];
                EntityAlive z = w.GetEntity(id) as EntityAlive;
                if (z == null || z.IsDead())
                {
                    // dead, or gone from the world (nothing despawns a horde zombie while a player is about): one fewer
                    attackers.Remove(id);
                    c.AttackKilled = Math.Min(c.AttackSize, c.AttackKilled + 1);
                    lastProgress = w.worldTime;
                    if (z != null) Unflag(z);           // the body lingers a while: it keeps no chunks loaded
                    changed = true;
                    continue;
                }
                try
                {
                    Steer(z, r, rnd, now);
                }
                catch (Exception e)
                {
                    ScLog.Once("baseattack-steer", e);   // one odd body never stops the count, the spawning or the timeout
                }
            }
            return changed;
        }

        private static void Steer(EntityAlive z, Attacker r, GameRandom rnd, float now)
        {
            EntityAlive t = z.GetAttackTarget();
            if (t == null || t.IsDead()) t = z.GetRevengeTarget();
            if (t != null && !t.IsDead()) { r.IdleSince = 0f; return; }      // its own fight: vanilla behaviour
            if (!r.Arrived)
            {
                // at the walls: vanilla's horde behaviour from here (it keeps the way in it has, which runs out by itself)
                if (InDefenceArea(z.position)) { r.Arrived = true; r.IdleSince = 0f; return; }
                if (z.HasInvestigatePosition)
                {
                    Vector3 ip = z.InvestigatePosition;
                    if ((ip - r.Steer).sqrMagnitude >= 0.25f && InDefenceArea(ip)) return;   // heard something in the base: it goes there anyway
                }
                z.SetInvestigatePosition(r.Steer, 6000, true);                  // on its way (re-asserted), lost it, or drawn off
                return;
            }
            if (OutsideZone(z.position) > ScConfig.BaseAttackDefendMargin + StrayBack)
            {
                // wandered off: back to the base
                r.Arrived = false;
                r.Steer = AIWanderingHordeSpawner.RandomPos(ScCommunity.World.aiDirector, homeCentre, 6f);
                z.SetInvestigatePosition(r.Steer, 6000, true);
                return;
            }
            if (z.HasInvestigatePosition) { r.IdleSince = 0f; return; }
            if (r.IdleSince <= 0f) { r.IdleSince = now; return; }
            if (now - r.IdleSince < IdleNudge) return;
            // nothing to fight where it stands: another part of the base (an investigate position hides the residents from
            // it only on the way; it meets them, or they it)
            r.IdleSince = 0f;
            z.SetInvestigatePosition(ZonePoint(rnd), 6000, true);
        }

        private static bool AnyAtTheWalls(World w)
        {
            foreach (int id in attackers.Keys)
            {
                EntityAlive z = w.GetEntity(id) as EntityAlive;
                if (z != null && !z.IsDead() && InDefenceArea(z.position, 5f)) return true;
            }
            return false;
        }

        /// <summary>Vanilla's A* grid along the way in while they spawn, then around the horde (AIWanderingHordeSpawner's pattern).</summary>
        private static void KeepGrid(World w, Community c)
        {
            try
            {
                AstarManager a = AstarManager.Instance;
                if (a == null) return;
                if (c.AttackSpawned < c.AttackSize)
                {
                    Vector3 dir = Dir(c.AttackBearing);
                    float mid = EdgeAlong(homeCentre, dir) + 0.5f * (ScConfig.BaseAttackSpawnMin + ScConfig.BaseAttackSpawnMax);
                    a.AddLocationLine(homeCentre + dir * mid, homeCentre, 64);
                    return;
                }
                Vector3 sum = Vector3.zero;
                int n = 0;
                foreach (int id in attackers.Keys)
                {
                    EntityAlive z = w.GetEntity(id) as EntityAlive;
                    if (z == null || z.IsDead()) continue;
                    sum += z.position;
                    n++;
                }
                if (n > 0) a.AddLocation(sum / n, 64);
            }
            catch (Exception e)
            {
                ScLog.Once("baseattack-grid", e);
            }
        }

        // ------------------------------------------------------------------ spawning ----

        private static bool TrySpawn(World w, EntityPlayer player, Community c, float now)
        {
            if (!AIDirector.CanSpawn() || !EntityFactory.EnemySpawnMode) return false;   // the live-zombie cap: wait for room
            GameRandom rnd = w.GetGameRandom();
            Vector3 pos;
            if (!FindSpawn(w, c, rnd, out pos))
            {
                if (++sideFails >= SideFailSeconds && !anySide)
                {
                    anySide = true;
                    ScLog.Out("base attack: no spawn spot on the " + Side(c.AttackBearing) + " side for " + SideFailSeconds + " s - they may come from any side");
                }
                else if (anySide && !looseGround && sideFails >= SideFailSeconds * 2)
                    looseGround = true;                                        // from now on (this fight) any standable block will do
                else if (looseGround && sideFails == SideFailSeconds * 6)
                    ScLog.Warn("base attack: still no spawn spot anywhere around the base (unloaded ground, or the player out there)");
                return false;
            }
            sideFails = 0;
            int gs = 0;
            EntityPlayer by = InvolvedPlayer(player);                 // round MP0: the anchor's. Round MP5 (part W): the players involved
            try { gs = by != null ? by.gameStage : 0; } catch (Exception) { }
            string group = GroupFor(gs, rnd);
            int cls = PickClass(group, rnd);
            EntityAlive z = SpawnHordeZombie(w, cls, pos);
            if (z == null)
            {
                if (++spawnFails >= 10)
                {
                    ScLog.Warn("base attack: nothing could be spawned from " + group + " (10 tries) - the " + (c.AttackSize - c.AttackSpawned) + " not yet come are dropped");
                    c.AttackSize = c.AttackSpawned;
                    return true;
                }
                return false;
            }
            spawnFails = 0;
            ScFightMarkers.Mark(z, ScRegistry.CurrentId);             // round PT2: on the community's compass and map (Unflag clears it)
            var r = new Attacker { Steer = AIWanderingHordeSpawner.RandomPos(w.aiDirector, homeCentre, 6f) };
            z.SetInvestigatePosition(r.Steer, 6000, true);
            attackers[z.entityId] = r;
            c.AttackSpawned++;
            lastProgress = w.worldTime;
            if (firstSpawnAt <= 0f) firstSpawnAt = now;
            ScLog.Verbose("base attack: spawned " + z.EntityName + " (" + c.AttackSpawned + "/" + c.AttackSize + ") from " + group + " at " + pos);
            return true;
        }

        /// <summary>A spawn spot on the attack's side (any side after SideFailSeconds), vanilla's rules in a small ring.</summary>
        private static bool FindSpawn(World w, Community c, GameRandom rnd, out Vector3 pos)
        {
            pos = Vector3.zero;
            float lo = Math.Max(1f, ScConfig.BaseAttackSpawnMin), hi = Math.Max(lo + 1f, ScConfig.BaseAttackSpawnMax);
            float spread = anySide ? 180f : Mathf.Clamp(ScConfig.BaseAttackSpread, 0f, 180f);
            for (int i = 0; i < 4; i++)
            {
                Vector3 dir = Dir(c.AttackBearing + (rnd.RandomFloat * 2f - 1f) * spread);
                Vector3 at = homeCentre + dir * (EdgeAlong(homeCentre, dir) + lo + rnd.RandomFloat * (hi - lo));
                if (w.GetMobRandomSpawnPosWithWater(at, 1, 5, Math.Max(0, ScConfig.BaseAttackMinPlayerRange), true, out pos)) return true;
                // no vanilla spot for SideFailSeconds on any side either: a base ringed by POI floors, paving or water,
                // where vanilla's terrain-only rule (CanMobsSpawnOn) finds nothing - any standable block will do
                if (looseGround && LooseSpot(w, at, out pos))
                {
                    ScLog.OnceOut("baseattack-loose", "base attack: no terrain spawn spot around the base - spawning on any standable block in the ring");
                    return true;
                }
            }
            return false;
        }

        /// <summary>A standable block near 'at' (the home's level first, then the column's top), loaded, away from every player.</summary>
        private static bool LooseSpot(World w, Vector3 at, out Vector3 pos)
        {
            return LooseSpot(w, at, homeCentre.y, ScConfig.BaseAttackMinPlayerRange, out pos);
        }

        /// <summary>
        /// LooseSpot round any place (E5's siege: an enclave's): a standable block near 'at' - at refY's level first, then the
        /// column's top - in a loaded chunk, never in a trader's area or a bedroll's dead zone, minPlayerRange from every player.
        /// </summary>
        internal static bool LooseSpot(World w, Vector3 at, float refY, float minPlayerRange, out Vector3 pos)
        {
            pos = Vector3.zero;
            Vector3i b = World.worldToBlockPos(at);
            Chunk chunk = w.GetChunkFromWorldPos(b) as Chunk;
            if (chunk == null || w.IsWithinTraderArea(b)) return false;      // vanilla's own spots never come from a trader
            int top = chunk.GetHeight(World.toBlockXZ(b.x), World.toBlockXZ(b.z)) + 1;
            int y;
            if (!ScCommunity.FindStandable(w, b.x, b.z, Mathf.RoundToInt(refY), out y) && !ScCommunity.FindStandable(w, b.x, b.z, top, out y)) return false;
            Vector3 p = new Vector3(b.x + 0.5f, y, b.z + 0.5f);
            if (w.isPositionInRangeOfBedrolls(p)) return false;                // ...nor from a bedroll's dead zone
            float min = Math.Max(0f, minPlayerRange);
            for (int i = 0; i < w.Players.list.Count; i++)
                if (w.Players.list[i].GetDistanceSq(p) < min * min) return false;
            pos = p;
            return true;
        }

        /// <summary>
        /// One horde zombie of a class at a spot, flagged as every attacker is (E5's siege spawns its own this way too): Dynamic
        /// (never written with the chunk), IsHordeZombie (no despawn while a player is about), a chunk observer (its chunks
        /// stay loaded, as vanilla's hordes), IsScoutZombie (its approach adds an A* line, EAIApproachSpot). Null when the class
        /// makes nothing.
        /// </summary>
        internal static EntityAlive SpawnHordeZombie(World w, int cls, Vector3 pos)
        {
            EntityAlive z = ScCommunity.ClassExists(cls) ? EntityFactory.CreateEntity(cls, pos) as EntityAlive : null;
            if (z == null) return null;
            z.SetSpawnerSource(EnumSpawnerSource.Dynamic);                     // never written with the chunk
            w.SpawnEntityInWorld(z);
            EntityEnemy e = z as EntityEnemy;
            if (e != null) e.IsHordeZombie = true;                             // no despawn while a player is about
            z.bIsChunkObserver = true;                                         // its chunks stay loaded (as vanilla's hordes)
            z.IsScoutZombie = true;                                            // its approach adds an A* line (EAIApproachSpot)
            return z;
        }

        /// <summary>The entity group the gamestage list's stage names (weighted by each group's count), else DistressZombieGroup.</summary>
        internal static string GroupFor(int gs, GameRandom rnd)
        {
            try
            {
                GameStageDefinition def;
                if (!string.IsNullOrEmpty(ScConfig.BaseAttackGameStages) && GameStageDefinition.TryGetGameStage(ScConfig.BaseAttackGameStages, out def) && def != null)
                {
                    GameStageDefinition.Stage st = def.GetStage(Math.Max(1, gs));
                    if (st != null)
                    {
                        int total = 0;
                        for (int i = 0; i < st.Count; i++)
                        {
                            GameStageDefinition.SpawnGroup g = st.GetSpawnGroup(i);
                            if (g != null && EntityGroups.list.ContainsKey(g.groupName)) total += Math.Max(1, (int)g.spawnCount);
                        }
                        if (total > 0)
                        {
                            int pick = rnd.RandomRange(0, total);
                            for (int i = 0; i < st.Count; i++)
                            {
                                GameStageDefinition.SpawnGroup g = st.GetSpawnGroup(i);
                                if (g == null || !EntityGroups.list.ContainsKey(g.groupName)) continue;
                                pick -= Math.Max(1, (int)g.spawnCount);
                                if (pick < 0) return g.groupName;
                            }
                        }
                    }
                }
                ScLog.Once("baseattack-gs", "base attack: no usable stage in the gamestage list '" + ScConfig.BaseAttackGameStages + "' for gamestage " + gs + " - using " + ScConfig.DistressZombieGroup);
            }
            catch (Exception e)
            {
                ScLog.Once("baseattack-gsx", e);
            }
            return ScConfig.DistressZombieGroup;
        }

        /// <summary>An enemy within the sandbox's tier limit from the group (vanilla's own pick), else the distress group's.</summary>
        internal static int PickClass(string group, GameRandom rnd)
        {
            try
            {
                int cls = EntityGroups.GetRandomEntityFromGroupMaxTier(group, EntityFactory.MaxEntityTier, ref lastClass, true, false, rnd);
                if (ScCommunity.ClassExists(cls)) return cls;
            }
            catch (Exception e)
            {
                ScLog.Once("baseattack-pick", e);
            }
            if (group != ScConfig.DistressZombieGroup && EntityGroups.list.ContainsKey(ScConfig.DistressZombieGroup))
                return EntityGroups.GetRandomFromGroup(ScConfig.DistressZombieGroup, ref lastClass, rnd);
            return 0;
        }

        /// <summary>"list stage S: group" for the log and the console.</summary>
        public static string Mix(EntityPlayer player)
        {
            int gs = 0;
            try { gs = player != null ? player.gameStage : 0; } catch (Exception) { }     // round MP0: the anchor's (as Size)
            try
            {
                GameStageDefinition def;
                if (GameStageDefinition.TryGetGameStage(ScConfig.BaseAttackGameStages ?? "", out def) && def != null)
                {
                    GameStageDefinition.Stage st = def.GetStage(Math.Max(1, gs));
                    if (st != null)
                    {
                        var sb = new StringBuilder();
                        for (int i = 0; i < st.Count; i++)
                        {
                            GameStageDefinition.SpawnGroup g = st.GetSpawnGroup(i);
                            if (g == null) continue;
                            if (sb.Length > 0) sb.Append(", ");
                            sb.Append(g.groupName);
                        }
                        return ScConfig.BaseAttackGameStages + " stage " + st.stageNum + " (gamestage " + gs + "): " + sb;
                    }
                }
            }
            catch (Exception) { }
            return "gamestage " + gs + ": " + ScConfig.DistressZombieGroup + " (no stage in '" + ScConfig.BaseAttackGameStages + "')";
        }

        // ------------------------------------------------------------------ endings ----

        private static void Held(World w, EntityPlayer player, Community c, bool dispersed)
        {
            int killed = c.AttackKilled;
            string ammo = AmmoText(c);
            int left = attackers.Count;
            Release(w, false);                     // a timeout's stragglers carry on as ordinary zombies
            c.DefenceTriumph = Math.Min(10f, c.DefenceTriumph + ScConfig.BaseAttackWinMorale);
            c.Attention = 0f;
            c.AttackNotBefore = w.worldTime + (ulong)(Math.Max(0f, ScConfig.BaseAttackGapDays) * TicksPerDay);
            // round MP5 (part W): Leadership's event for every community player at the fight (single player: the one player, as before)
            List<EntityPlayer> all = ScPlayers.All;
            var atFight = new List<EntityPlayer>();      // round IN2: the same players earn Influence (InfluenceBaseHeld)
            for (int i = 0; i < all.Count; i++)
                if (ScPlayers.InCommunity(all[i]) && OutsideZone(all[i].position) <= ScConfig.BaseAttackLeaveRange)
                {
                    ScLeadership.Count(DefendEvent, all[i]);
                    atFight.Add(all[i]);
                }
            ScInfluenceEarn.BaseHeld(atFight);
            ScMilitary.Passive(ScConfig.MilitaryGainBaseHeld, "scMilWhyBaseHeld", "a base attack held");     // round MIL1: GRANITE hears of it
            if (player != null) TellInFightKey("scBaseHeld", "", killed, ammo);   // round MP0: everyone at the fight
            // vo4: the guard on watch calls the all clear (its own tooltip, and their voice) - not when a timeout let stragglers go
            if (!(dispersed && left > 0))
            {
                ScWatch.CalloutClear(player);
#if SC_V34
                // round GS1: a few residents near a player cheer (Uneasy: a hard nod)
                ScGestures.OnAllClear(ScRegistry.CurrentId);
#endif
            }
            ScOutposts.NoteLedger(string.Format(Localization.Get("scBaseLedgerHeld"), killed, ammo));
            ScSalvage.Held(player, killed);        // round m1f (BD1): the corpse pile's materials; the Defense entry's last attack
            ScLog.Out("base attack HELD: " + killed + " killed" + (dispersed ? ", " + left + " straggler(s) let go after " + ScConfig.BaseAttackMaxHours + " h" : "")
                      + "; " + c.AttackAmmoRounds + " round(s) resupplied from the stockpile (" + c.AttackAmmoPoints + " point(s)); next call not before " + Clock(c.AttackNotBefore));
            Clear(c);
            ScMorale.Recompute();
            ScRegistry.SaveAtomic();
        }

        private static void LostTrail(World w, Community c)
        {
            Release(w, false);
            c.AttackNotBefore = w.worldTime + (ulong)(Math.Max(0f, ScConfig.BaseAttackGapDays) * TicksPerDay);
            ScLog.Warn("base attack ended without a fight: none of " + c.AttackSize + " was killed (spawned " + c.AttackSpawned
                       + "; stalled " + ScConfig.BaseAttackMaxHours + " h, or nothing could be spawned) - no reward");
            ScSalvage.Record(ScSalvage.KindLostTrail, c.AttackSize, 0);     // round m1f: the Defense entry's last attack
            Clear(c);
            ScRegistry.SaveAtomic();
        }

        /// <summary>
        /// The player left mid-fight: the attackers still standing go, and the defenders fight the rest alone (D4, the kills
        /// so far credited); without BaseAttacksAway only they come back once the player does (D2).
        /// </summary>
        private static void Suspend(World w, EntityPlayer player, Community c)
        {
            int gone = Release(w, true);
            c.AttackSpawned = c.AttackKilled;
            if (c.AttackWarned > 1) c.AttackWarned = 1;   // the ones met again on a return are a fresh sighting for a guard on watch (D3)
            if (ScConfig.BaseAttacksAway)
            {
                ScLog.Out("base attack: the player left the fight (" + (int)OutsideZone(player.position) + " m out) - " + gone + " attacker(s) despawned");
                GoAway(w, player, c, true);
                return;
            }
            c.AttackState = StateCalled;
            c.AttackArrive = 0UL;
            int left = c.AttackSize - c.AttackKilled;
            if (player != null && arrivalTold) ScCommunity.TellKey(player, "scBaseLeft", "", left);   // round MP0: the one who left (TickLive)
            ScLog.Out("base attack: the player left the fight (" + (int)OutsideZone(player.position) + " m out) - " + gone + " attacker(s) despawned; "
                      + left + " come back the lead time after the player returns");
            ScRegistry.SaveAtomic();
        }

        /// <summary>The console's end, a lost home, or the switch turned off: everything goes, nothing is won.</summary>
        public static void Abort(World w, string why)
        {
            Community c = ScRegistry.Community;
            int gone = Release(w, true);
            ScLog.Out("base attack ended (" + why + "): " + gone + " attacker(s) despawned");
            Clear(c);
            ScRegistry.SaveAtomic();
        }

        /// <summary>Lets go of every attacker this session tracks: despawned, or left as an ordinary zombie. Returns how many were alive.</summary>
        private static int Release(World w, bool despawn)
        {
            return Release(attackers, w, despawn);      // round MP6 (part H): the community in scope's
        }

        /// <summary>Round MP6 (part H): Release for one community's attackers (ReleasePaused passes a paused community's own).</summary>
        private static int Release(Dictionary<int, Attacker> those, World w, bool despawn)
        {
            int alive = 0;
            if (w != null)
            {
                foreach (int id in those.Keys)
                {
                    EntityAlive z = w.GetEntity(id) as EntityAlive;
                    if (z == null) continue;
                    if (!z.IsDead()) alive++;
                    if (despawn && !z.IsDead()) w.RemoveEntity(id, EnumRemoveEntityReason.Despawned);
                    else Unflag(z);
                }
            }
            those.Clear();
            return alive;
        }

        internal static void Unflag(EntityAlive z)
        {
            EntityEnemy e = z as EntityEnemy;
            if (e != null) e.IsHordeZombie = false;
            z.bIsChunkObserver = false;
            z.IsScoutZombie = false;
            ScFightMarkers.Unmark(z);           // round PT2: off the compass and map with the fight (nothing for one never marked)
        }

        private static void Clear(Community c)
        {
            c.AttackState = StateNone;
            c.AttackArrive = c.AttackStarted = 0UL;
            c.AttackBearing = c.AttackSize = c.AttackSpawned = c.AttackKilled = 0;
            c.AttackAmmoRounds = c.AttackAmmoPoints = 0;
            c.AttackWarned = 0;                    // ScWatch's call-outs; its marker goes on its next tick
            c.AttackAwaySince = c.AttackAwayEnd = 0UL;
            c.AttackAwayBase = 0;
            c.AttackHeard = 0;
            attackers.Clear();
            arrivalTold = false;
            fighterId = 0;                         // round MP0
        }

        // ------------------------------------------------------------------ for the watch posts (D3, ScWatch) ----

        /// <summary>Where the called horde gathers: on its side, half-way out the spawn ring (the guard's "gathering" marker).</summary>
        public static Vector3 ApproachPoint()
        {
            Vector3 dir = Dir(ScRegistry.Community.AttackBearing);
            return homeCentre + dir * (EdgeAlong(homeCentre, dir) + 0.5f * (ScConfig.BaseAttackSpawnMin + ScConfig.BaseAttackSpawnMax));
        }

        /// <summary>The centre of the live attackers in the world; false with none.</summary>
        public static bool Centroid(World w, out Vector3 at)
        {
            at = Vector3.zero;
            if (w == null || attackers.Count == 0) return false;
            int n = 0;
            foreach (int id in attackers.Keys)
            {
                EntityAlive z = w.GetEntity(id) as EntityAlive;
                if (z == null || z.IsDead()) continue;
                at += z.position;
                n++;
            }
            if (n == 0) return false;
            at /= n;
            return true;
        }

        /// <summary>
        /// A live attacker the guard can see - within its sight (raised on watch) with no block between their heads
        /// (EntityAlive.CanSee: it sees through glass) - or null. Once a second per guard until one is seen.
        /// </summary>
        public static EntityAlive SeenBy(World w, EntityAlive guard)
        {
            if (w == null || guard == null || attackers.Count == 0) return null;
            float see = guard.GetSeeDistance();
            Vector3 eye = guard.getHeadPosition();
            foreach (int id in attackers.Keys)
            {
                EntityAlive z = w.GetEntity(id) as EntityAlive;
                if (z == null || z.IsDead()) continue;
                Vector3 head = z.getHeadPosition();
                if ((head - eye).sqrMagnitude > see * see) continue;
                if (guard.CanSee(head)) return z;
            }
            return null;
        }

        // ------------------------------------------------------------------ ammo, the day, text ----

        /// <summary>ScAmmo: a resupply at home paid from the stockpile while an attack is live goes on the fight's bill.</summary>
        public static void NoteResupply(int rounds, int points)
        {
            if (!Live || rounds <= 0) return;
            Community c = ScRegistry.Community;
            c.AttackAmmoRounds += rounds;
            c.AttackAmmoPoints += Math.Max(0, points);
        }

        private static string AmmoText(Community c)
        {
            if (c.AttackAmmoRounds <= 0) return Localization.Get("scBaseAmmoNone");
            float bundles = c.AttackAmmoPoints / (float)Math.Max(1, ScConfig.PointsPerBundle[(int)Resource.Ammo]);
            return string.Format(Localization.Get("scBaseAmmo"), c.AttackAmmoRounds, bundles.ToString("0.#", CultureInfo.InvariantCulture));
        }

        /// <summary>Day rollover: the Defence morale part fades a point a day.</summary>
        public static void Daily(int day)
        {
            Community c = ScRegistry.Community;
            if (c.DefenceTriumph > 0f) c.DefenceTriumph = Math.Max(0f, c.DefenceTriumph - 1f);
            if (c.DefenceLoss > 0f) c.DefenceLoss = Math.Max(0f, c.DefenceLoss - 1f);          // D4: fights lost without the player
        }

        public static string Clock(ulong t)
        {
            return "day " + GameUtils.WorldTimeToDays(t) + " " + GameUtils.WorldTimeToHours(t).ToString("00") + ":" + GameUtils.WorldTimeToMinutes(t).ToString("00");
        }

        /// <summary>sc attack / sc noise: the open attack and what the next call waits for.</summary>
        public static string StatusText(World w, EntityPlayer player)
        {
            Community c = ScRegistry.Community;
            var sb = new StringBuilder();
            switch (c.AttackState)
            {
                case StateCalled:
                    sb.Append("attack: called, ").Append(c.AttackSize - c.AttackKilled).Append(" of ").Append(c.AttackSize).Append(" zombie(s) from the ")
                      .Append(Side(c.AttackBearing)).Append(", ").Append(c.AttackArrive == 0UL ? "held back (the blood moon, an outpost fight, or the player away with this absence's fight had)" : "arriving " + Clock(c.AttackArrive));
                    break;
                case StateLive:
                    sb.Append("attack: LIVE from the ").Append(Side(c.AttackBearing)).Append(" since ").Append(Clock(c.AttackStarted)).Append(" - spawned ")
                      .Append(c.AttackSpawned).Append('/').Append(c.AttackSize).Append(", killed ").Append(c.AttackKilled).Append(", in the world ").Append(attackers.Count)
                      .Append(anySide ? " (from any side)" : "").Append("; resupplied ").Append(c.AttackAmmoRounds).Append(" round(s)");
                    break;
                case StateAway:
                    sb.Append("attack: the defenders fight it alone (the player is away) from the ").Append(Side(c.AttackBearing)).Append(" since ").Append(Clock(c.AttackAwaySince))
                      .Append(", settled ").Append(Clock(c.AttackAwayEnd)).Append(" unless the player comes within ").Append(ScConfig.BaseAttackJoinRange.ToString("0", CultureInfo.InvariantCulture))
                      .Append(" m - dealt with ").Append(c.AttackKilled).Append(" of ").Append(c.AttackSize).Append(" (").Append(c.AttackAwayBase).Append(" before), rating ")
                      .Append(ScDefence.Rating(c.AttackSize - c.AttackAwayBase, null)).Append("; radio heard: ").Append((c.AttackHeard & 1) != 0 ? "call " : "").Append((c.AttackHeard & 2) != 0 ? "arrival" : "")
                      .Append(c.AttackHeard == 0 ? "nothing" : "");
                    break;
                default:
                    sb.Append("attack: none; ");
                    string why = w != null ? WhyNoCall(w, player, false) : "no world";
                    sb.Append(why == null ? (c.Attention >= 100f ? "a call is due" : "a call comes at attention 100%") : "a call waits: " + why);
                    break;
            }
            sb.Append('\n').Append("next horde: ").Append(Size(player)).Append(" zombie(s), ").Append(Mix(InvolvedPlayer(player)));     // round MP5 (part W): the players involved, as Size
            if (c.AttackAwayUsed) sb.Append("; this absence's fight without the player has been had (the next call waits until the player is back within the join range)");
            if (c.AwayNews.Count > 0) sb.Append("; ").Append(c.AwayNews.Count).Append(" result(s) to tell on the return");
            if (w != null && c.AttackNotBefore > w.worldTime) sb.Append("; no call before ").Append(Clock(c.AttackNotBefore));
            return sb.ToString();
        }
    }
}
