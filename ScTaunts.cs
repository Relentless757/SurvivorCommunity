using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// V2: raider taunts (the voice research report and the ideas-and-voices plan). SC's raiders carry Voice
    /// Control's no_voice tag, so nothing of Voice Control's runs on them: SC has its own triggers and plays the clip from
    /// its own AudioSource on a child of the raider (ScVoice.PlayBark, no lip sync), in the raider's voice (ScVoice.Chain:
    /// their race and sex, dealt by name and id; round RV1: the raiders' own voices, Resources/RaiderVoices, never a
    /// resident's). Clip-only (VoiceBarkDebug: a silent one is shown and logged). Keys taunt.&lt;event&gt;.&lt;n&gt;:
    ///  - spot: a raider takes a living player as its attack target and hadn't had one for SpotForgetSeconds (postfix on
    ///    EntityAlive.SetAttackTarget, the previous target kept by its prefix - Patches_Voices; LastHadPlayer, refreshed
    ///    every second while it holds a player, decides it - a lost line in between doesn't shorten the 20 s);
    ///  - search: SCore's MoveToInvestigate starts on a raider not fighting a player (its Start postfix: SC's
    ///    ScRaiderInvestigate goes to a noise);
    ///  - lost: SCore gives up an investigation (EntityAlive.PlayGiveUpSound postfix), or a raider that had a player as its
    ///    target has had none for LostAfterSeconds while that player lives (the tick: the target also times out unseen,
    ///    EntityAlive.OnUpdateLive clearing the field directly);
    ///  - hit: a player's landed hit (Patches_Trust's ProcessDamageResponseLocal postfix), with RaiderTauntHitChance;
    ///  - retreat: instead of that, once, when the hit leaves the raider under RaiderTauntRetreatHealth of its health;
    ///  - killed: the raider that killed the local player (EntityAlive.AwardKill postfix on the dying player names it),
    ///    once in KillRepeatSeconds - only the killer (the V2 review's L2: the other raiders whose target was you stay quiet);
    ///  - idle: every RaiderTauntIdleSeconds or so (randomised) one raider near you with nobody to fight mutters;
    ///  - dying: the raider's death (Patches_Npc's SetDead postfix), once.
    /// Round RV1, seven more (Patches_Voices):
    ///  - flank: 0-XNPCCore's flank move starts on a raider fighting a player (UAI.UAITaskSlotFlankSdcs.Start postfix, the
    ///    move under way: its ActionData still Executing - every way it gives up calls Stop, which clears it), with
    ///    RaiderTauntFlankChance;
    ///  - cover: 0-XNPCCore's take-cover move starts on a raider fighting a player (UAI.UAITaskTakeCoverSdcs.Start postfix: a
    ///    cover state of its own that was not there before the call - a new spot, its own cell's cover or shelter; the call
    ///    that only resumes the state it holds says nothing), with RaiderTauntCoverChance;
    ///  - stagger: a hit puts the raider on a knee or flat from no stun - 0-XNPCCore's bandit stagger, or vanilla's own
    ///    knockdown (the RV1 follow-up: SC's prefix and Priority.Last postfix on EntityAlive.ProcessDamageResponseLocal, its
    ///    stun before and after, after 0-XNPCCore's stagger postfix there; RV1 wrapped that postfix itself). It plays instead
    ///    of the hit line for that same hit (the hit and
    ///    the stagger wait a frame for each other, OnHitBy / OnStaggered, then Resolve says one line: the retreat first, else
    ///    the stagger, else the hit by its chance); a stagger with no player's hit (a zombie's) says it too;
    ///  - reload: a raider's gun starts a reload while it has a living attack target (EntityAlive.OnReloadStart postfix -
    ///    ItemActionRanged / ItemActionLauncher / ItemActionCatapult.ReloadGun call it on the owner, the server, for every
    ///    reload: 0-XNPCCore's requestReload reaches it through GameManager.ItemReloadServer), with RaiderTauntReloadChance;
    ///  - allydown: a raider's death - once its dying line has finished (ScVoice.BarkEnd and AllyDownGap after it, or
    ///    AllyDownDelay when no dying line was said), the nearest other living raider within AllyDownMeters of where it died
    ///    says it (the next nearest when that one can't); it answers the dying line, so it passes the gap between any two
    ///    taunts as the dying line does, and a second death within RaiderTauntCooldown of the last allydown line says none;
    ///    with no player near where it died (TauntGateMeters) the wait is dropped at once (the RV1 follow-up);
    ///  - hurt: the player a raider is fighting falls under RaiderTauntHurtHealth of their health - once a fight per player
    ///    (a fight ends when no raider has had that player as its target for SpotForgetSeconds, the spot line's own rule);
    ///    the RV1 follow-up: only a drop under it during the fight (they were at or above it earlier in that fight) - a fight
    ///    that starts with them already that low says none;
    ///  - truce: 0-XNPCCore's bag truce sends a raider away from a dead player's spot (a postfix on SdcsBagTruce.BanditTick,
    ///    which starts the leave: SdcsBagTruce.TryGetLeaveStart names a new one) - one raider of their band says it, once
    ///    in TruceOnceSeconds per band (an enclave's or band's people one band each, raiders of neither one together); tried
    ///    each second for TruceRetrySeconds, after the kill line, passing its own cooldown as the kill line does.
    /// Only within RaiderTauntRange of a player. Pacing: one raider at most every RaiderTauntCooldown (dying, killed, retreat
    /// and truce pass it), any two taunts RaiderTauntGlobalCooldown apart (dying and allydown pass it), never over a line of
    /// theirs still playing (dying aside), so a band doesn't all shout at once. Main thread, host.
    /// Round MP4 (multiplayer): only the server taunts (a client's own hooks - its player's death, a body dying on its screen -
    /// say nothing: the server's line reaches it), within RaiderTauntRange of any player, and every remote player in earshot
    /// hears it (ScBarks.Say, NetPackageScVoice). A remote player's death is never awarded on the server (EntityAlive
    /// .OnEntityDeath calls AwardKill on the player's own machine only), so "killed" comes from the raider whose target they
    /// were as it lets go of them (OnTargetChanged) - the killer when the server knows it.
    /// Round vo12: a taunt is 3D at the raider's mouth on every machine and carries to TauntMaxDistance (80 m), farther than a
    /// survivor's line, so a raider can be located by ear; the server sends it to every player that far (ScBarks.Relay). Whether
    /// a raider taunts at all is still RaiderTauntRange (a player that close).
    /// Round vo13: by default a taunt carries exactly as a survivor's line does (TauntMinDistance and TauntMaxDistance 0: the
    /// voice's own range, ScConfig.TauntMinMeters / TauntMaxMeters) - vo12's 10 m / 80 m made a raider 20 m off sound beside you.
    /// Round VO13 review: a raider taunts only with a player within ScConfig.TauntGateMeters - RaiderTauntRange, at most three
    /// quarters of the taunt's range (30 m by default), since a taunt fades to silence over its last quarter.
    /// Round MILVO: GRANITE's soldiers (ScMilitary.IsGraniteBody: the Overwatch soldier, the stranded soldier) call out their
    /// fight with the same hooks, keys sol.&lt;event&gt;.&lt;n&gt; in a soldier's voice (SoldierEvents; SoldierCallouts and its pacing
    /// settings) - see the soldiers' part below.
    /// </summary>
    public static class ScTaunts
    {
        public const string Spot = "spot", Search = "search", Lost = "lost", Hit = "hit", Killed = "killed", Idle = "idle", Dying = "dying", Retreat = "retreat";
        /// <summary>Round RV1: the seven new moments.</summary>
        public const string Flank = "flank", Cover = "cover", Stagger = "stagger", Reload = "reload", AllyDown = "allydown", Hurt = "hurt", Truce = "truce";
        public static readonly string[] Events = { Spot, Search, Lost, Hit, Killed, Idle, Dying, Retreat, Flank, Cover, Stagger, Reload, AllyDown, Hurt, Truce };

        private const float Interval = 1f;
        /// <summary>A raider that had no player target for this long spots you afresh.</summary>
        private const float SpotForgetSeconds = 20f;
        /// <summary>A raider with no player target for this long, after having one, has lost you.</summary>
        private const float LostAfterSeconds = 8f;
        private const float KillRepeatSeconds = 30f;
        /// <summary>Round RV1: a hit or a stagger older than this (real seconds) is dropped unsaid (the game was paused in between).</summary>
        private const float HitStaleSeconds = 1f;
        /// <summary>Round RV1: the other raider who says allydown is within this many meters of where the raider died.</summary>
        private const float AllyDownMeters = 20f;
        /// <summary>Round RV1: allydown this long after the dying line has finished (real seconds).</summary>
        private const float AllyDownGap = 0.5f;
        /// <summary>Round RV1: ... or this long after the death when no dying line was said.</summary>
        private const float AllyDownDelay = 1.5f;
        /// <summary>Round RV1: an allydown nobody could say within this long of the death is dropped.</summary>
        private const float AllyDownWaitMax = 12f;
        /// <summary>Round RV1: one truce line per band in this many real seconds (one truce).</summary>
        private const float TruceOnceSeconds = 60f;
        /// <summary>Round RV1: a truce line not said at once (the kill line still playing, the gap between taunts) is tried each second this long.</summary>
        private const float TruceRetrySeconds = 10f;

        private sealed class State
        {
            public float Next;                     // its own cooldown
            public bool Engaged;                   // has had a player target since it last lost one
            public float LastHadPlayer = -999f;
            public float KilledAt = -999f;
            public bool Retreated, Died;
            // round RV1: a player's hit and 0-XNPCCore's stagger, waiting a frame for each other (Resolve)
            public bool HitPending, StaggerPending;
            public int MarkFrame = -1;
            public float MarkAt;
            /// <summary>Round RV1: the bag truce leave last seen on it (SdcsBagTruce's start time; -1 none).</summary>
            public float LeaveSeen = -1f;
        }

        /// <summary>Round RV1: a player being fought - when a raider last had them as its target, and whether hurt was said this fight.</summary>
        private sealed class Fight
        {
            public float LastTargeted = -999f;
            public bool HurtSaid;
            /// <summary>RV1 follow-up: they were at or above RaiderTauntHurtHealth at a check this fight (hurt needs the drop).</summary>
            public bool WasAbove;
        }

        /// <summary>Round RV1: a raider's death whose allydown line is still to be said.</summary>
        private sealed class AllyWait
        {
            public int Dead;
            public Vector3 At;
            public float From, Until;
            public bool AfterLine;                 // its dying line was said: wait for its end
        }

        /// <summary>Round RV1: a raider sent away by the bag truce whose band has not said the truce line yet.</summary>
        private sealed class TruceWait
        {
            public EntityAlive Raider;
            public string Band;
            public float Until;
        }

        private static readonly Dictionary<int, State> states = new Dictionary<int, State>();
        private static readonly System.Random rnd = new System.Random();
        private static readonly List<EntityAlive> near = new List<EntityAlive>();
        private static readonly List<int> gone = new List<int>();
        private static float nextTick, globalNext, nextIdle = -1f, nextPrune;
        private static readonly Dictionary<string, int> fired = new Dictionary<string, int>(StringComparer.Ordinal);
        // round RV1
        private static readonly List<int> pendingHits = new List<int>();
        private static readonly Dictionary<int, Fight> fights = new Dictionary<int, Fight>();
        private static readonly List<AllyWait> allyWaits = new List<AllyWait>();
        private static readonly List<EntityAlive> allies = new List<EntityAlive>();
        private static float allyNext;
        private static readonly List<TruceWait> truceWaits = new List<TruceWait>();
        private static readonly Dictionary<string, float> truceSaid = new Dictionary<string, float>(StringComparer.Ordinal);
        private static readonly List<string> goneKeys = new List<string>();

        public static void Reset()
        {
            solStates.Clear();         // round MILVO
            solPending.Clear();
            solFired.Clear();
            solNextTick = solGlobalNext = 0f;
            states.Clear();
            fired.Clear();
            nextTick = 0f;
            globalNext = 0f;
            nextIdle = -1f;
            nextPrune = 0f;
            pendingHits.Clear();       // round RV1
            fights.Clear();
            allyWaits.Clear();
            allyNext = 0f;
            truceWaits.Clear();
            truceSaid.Clear();
        }

        private static State Get(EntityAlive raider)
        {
            State s;
            if (!states.TryGetValue(raider.entityId, out s)) states[raider.entityId] = s = new State();
            return s;
        }

        /// <summary>Round RV1: a hook's first test - taunts on, the server, one of SC's living raiders.</summary>
        private static bool Ready(EntityAlive self)
        {
            return ScConfig.RaiderTaunts && ScCommunity.IsHost && self != null && ScXnpc.IsRaider(self) && !self.IsDead();
        }

        private static float HealthShare(EntityAlive e)
        {
            int max = e.GetMaxHealth();
            return max > 0 ? e.Health / (float)max : 1f;
        }

        /// <summary>Round RV1: its attack target, when that is a living player.</summary>
        private static EntityPlayer PlayerTarget(EntityAlive self)
        {
            EntityPlayer p = self.GetAttackTarget() as EntityPlayer;
            return p != null && !p.IsDead() ? p : null;
        }

        // ------------------------------------------------------------------ hooks (Patches_Voices, Patches_Trust, Patches_Npc) ----

        /// <summary>EntityAlive.SetAttackTarget's postfix, when the target changed: spot (killed is AwardKill's: OnKilledPlayer).</summary>
        public static void OnTargetChanged(EntityAlive self, EntityAlive was, EntityAlive now)
        {
            if (SoldierReady(self)) { SoldierTarget(self, now); return; }     // round MILVO
            if (!ScConfig.RaiderTaunts || self == null || !ScXnpc.IsRaider(self) || self.IsDead()) return;
            State s = Get(self);
            float t = Time.unscaledTime;
            EntityPlayer np = now as EntityPlayer;
            bool npAlive = np != null && !np.IsDead();
            // the old target a dead player: no lost line for them (the killer's taunt comes from AwardKill, OnKilledPlayer)
            EntityPlayer wp = was as EntityPlayer;
            if (wp != null && wp.IsDead())
            {
                // round MP4: a remote player's AwardKill runs on their own machine, never here - the raider that was fighting them
                // says it as it lets go (the killer, when the server knows it; the global cooldown keeps a band to one line).
                // Review m7: tested before the new target, so a raider turning straight to another living player says it too
                if (s.Engaged && !(wp is EntityPlayerLocal) && (wp.entityThatKilledMe == null || wp.entityThatKilledMe == self)) OnKilledPlayer(self, wp);
                if (!npAlive) s.Engaged = false;
            }
            if (npAlive)
            {
                if (ScCommunity.IsHost) NoteFight(np, t);               // RV1 review: their health as the fight starts, at any distance
                bool fresh = t - s.LastHadPlayer > SpotForgetSeconds;    // L1: no player target for 20 s, lost line or not
                s.Engaged = true;
                s.LastHadPlayer = t;
                if (fresh) Fire(self, Spot, s, false, false);
                return;
            }
        }

        /// <summary>EntityAlive.AwardKill's postfix on the dying local player: their killer, a raider, taunts.</summary>
        public static void OnKilledPlayer(EntityAlive killer, EntityPlayer victim)
        {
            if (!ScConfig.RaiderTaunts || killer == null || victim == null || !ScXnpc.IsRaider(killer) || killer.IsDead()) return;
            State s = Get(killer);
            float t = Time.unscaledTime;
            if (t - s.KilledAt < KillRepeatSeconds) return;
            s.Engaged = false;
            if (Fire(killer, Killed, s, true, false)) s.KilledAt = t;
        }

        /// <summary>EntityAlive.PlayGiveUpSound's postfix (SCore: an investigation blocked): lost.</summary>
        public static void OnGaveUp(EntityAlive self)
        {
            if (!ScConfig.RaiderTaunts || self == null || !ScXnpc.IsRaider(self) || self.IsDead()) return;
            State s = Get(self);
            s.Engaged = false;
            Fire(self, Lost, s, false, false);
        }

        /// <summary>SCore's UAITaskMoveToInvestigate.Start postfix: a raider not fighting a player goes to look - search.</summary>
        public static void OnInvestigate(EntityAlive self)
        {
            if (!ScConfig.RaiderTaunts || self == null || !ScXnpc.IsRaider(self) || self.IsDead()) return;
            if (self.GetAttackTarget() is EntityPlayer) return;
            Fire(self, Search, Get(self), false, false);
        }

        /// <summary>
        /// A player's landed, non-fatal hit (Patches_Trust): retreat once under RaiderTauntRetreatHealth, else hit with
        /// RaiderTauntHitChance. Round RV1: decided a frame later (Resolve), when 0-XNPCCore's stagger of the same hit is known.
        /// </summary>
        public static void OnHitBy(EntityAlive self, EntityPlayer player)
        {
            if (!ScConfig.RaiderTaunts || self == null || player == null || !ScXnpc.IsRaider(self) || self.IsDead()) return;
            Mark(self).HitPending = true;
        }

        /// <summary>
        /// Round RV1: a hit put this raider on a knee or flat from no stun - 0-XNPCCore's bandit stagger or vanilla's knockdown
        /// (Patches_Voices; the RV1 follow-up's own hook): stagger, a frame later (Resolve).
        /// </summary>
        public static void OnStaggered(EntityAlive self)
        {
            if (SoldierReady(self)) { SoldierMark(self).StaggerPending = true; return; }    // round MILVO
            if (!Ready(self)) return;
            Mark(self).StaggerPending = true;
        }

        /// <summary>Round RV1: a hit or a stagger noted on this raider, to be decided once the frame is over.</summary>
        private static State Mark(EntityAlive self)
        {
            State s = Get(self);
            if (!s.HitPending && !s.StaggerPending) pendingHits.Add(self.entityId);
            s.MarkFrame = Time.frameCount;
            s.MarkAt = Time.unscaledTime;
            return s;
        }

        /// <summary>Round RV1: 0-XNPCCore's flank move is under way on this raider (Patches_Voices): flank, by its chance.</summary>
        public static void OnFlank(EntityAlive self)
        {
            if (SoldierReady(self)) { SoldierChance(self, SolFlank, ScConfig.SoldierCalloutFlankChance); return; }   // round MILVO
            if (!Ready(self) || PlayerTarget(self) == null) return;
            if (rnd.NextDouble() < ScConfig.RaiderTauntFlankChance) Fire(self, Flank, Get(self), false, false);
        }

        /// <summary>Round RV1: 0-XNPCCore's take-cover move took a new spot on this raider (Patches_Voices): cover, by its chance.</summary>
        public static void OnCover(EntityAlive self)
        {
            if (SoldierReady(self)) { SoldierChance(self, SolCover, ScConfig.SoldierCalloutCoverChance); return; }   // round MILVO
            if (!Ready(self) || PlayerTarget(self) == null) return;
            if (rnd.NextDouble() < ScConfig.RaiderTauntCoverChance) Fire(self, Cover, Get(self), false, false);
        }

        /// <summary>Round RV1: this raider's gun starts a reload (EntityAlive.OnReloadStart, Patches_Voices): reload, in a fight, by its chance.</summary>
        public static void OnReload(EntityAlive self)
        {
            if (SoldierReady(self)) { SoldierChance(self, SolReload, ScConfig.SoldierCalloutReloadChance); return; }   // round MILVO
            if (!Ready(self)) return;
            EntityAlive t = self.GetAttackTarget();
            if (t == null || t.IsDead()) return;
            if (rnd.NextDouble() < ScConfig.RaiderTauntReloadChance) Fire(self, Reload, Get(self), false, false);
        }

        /// <summary>
        /// Round RV1: 0-XNPCCore's bag truce gave this raider a leave that started at startedAt (SdcsBagTruce's clock;
        /// Patches_Voices asks after each BanditTick): a new one waits for its band's truce line (TruceTick).
        /// </summary>
        public static void OnLeave(EntityAlive bandit, float startedAt)
        {
            if (!Ready(bandit)) return;
            State s = Get(bandit);
            if (s.LeaveSeen == startedAt) return;
            s.LeaveSeen = startedAt;
            string band = BandKey(bandit);
            float said;
            if (truceSaid.TryGetValue(band, out said) && Time.unscaledTime - said < TruceOnceSeconds) return;
            truceWaits.Add(new TruceWait { Raider = bandit, Band = band, Until = Time.unscaledTime + TruceRetrySeconds });
        }

        /// <summary>Round RV1: the band a raider belongs to for the truce line - a band's (b), an enclave's (e), or the raiders of neither together.</summary>
        private static string BandKey(EntityAlive raider)
        {
            BandPerson bp = ScBands.PersonOf(raider);
            if (bp != null) return "b" + bp.BandId;
            EncPerson ep = ScEnclavePeople.PersonOf(raider);
            if (ep != null) return "e" + ep.EnclaveId;
            return "-";
        }

        /// <summary>The raider's death (Patches_Npc's SetDead postfix, which runs again for every hit on the body): dying, once.</summary>
        public static void OnDied(EntityAlive self)
        {
            if (!ScConfig.RaiderTaunts || self == null || !ScXnpc.IsRaider(self)) return;
            State s = Get(self);
            if (s.Died) return;
            s.Died = true;
            bool said = Fire(self, Dying, s, true, true);
            // round RV1: another raider near says allydown once the dying line is over (PendingTick)
            if (!ScCommunity.IsHost) return;
            float now = Time.unscaledTime;
            allyWaits.Add(new AllyWait { Dead = self.entityId, At = self.position, From = now + (said ? 0.3f : AllyDownDelay), Until = now + AllyDownWaitMax, AfterLine = said });
        }

        // ------------------------------------------------------------------ the tick ----

        /// <summary>
        /// Once a second: lost (no player target for a while), the idle mutter, round RV1's hurt and truce, the state of raiders
        /// gone. Round RV1: every frame first, the hits and staggers to decide and the allydown lines due (PendingTick).
        /// </summary>
        public static void Tick()
        {
            if (ScConfig.SoldierCallouts) SoldierTick();     // round MILVO
            if (!ScConfig.RaiderTaunts) return;
            float now = Time.unscaledTime;
            if (pendingHits.Count > 0 || allyWaits.Count > 0) PendingTick(now);
            if (now < nextTick) return;
            nextTick = now + Interval;
            try
            {
                if (!ScCommunity.IsHost) return;
                World w = ScCommunity.World;
                // round MP4: any player who hears SC's lines (was the host's own player)
                if (w == null || !AnyListener()) return;
                if (now >= nextPrune) Prune(w, now);
                near.Clear();
                List<Entity> list = w.Entities.list;
                for (int i = 0; i < list.Count; i++)
                {
                    EntityAlive e = list[i] as EntityAliveSDXV4;
                    if (e == null || e.IsDead() || !ScXnpc.IsRaider(e)) continue;
                    EntityAlive t = e.GetAttackTarget();
                    bool onPlayer = t is EntityPlayer && !t.IsDead();
                    if (onPlayer) NoteFight(t, now);    // RV1 review: at any distance - a drop from afar still counts for hurt
                    if (!PlayerNear(e.position, true)) continue;
                    State s = Get(e);
                    if (onPlayer)
                    {
                        s.Engaged = true;               // the hook saw it, or it was set before you came near (then no spot)
                        s.LastHadPlayer = now;
                        HurtCheck(e, s, t, now);        // round RV1
                        continue;
                    }
                    if (s.Engaged && now - s.LastHadPlayer >= LostAfterSeconds)
                    {
                        s.Engaged = false;
                        if (PlayerNear(e.position, false)) Fire(e, Lost, s, false, false);   // round MP4: a living player near (was: you alive)
                        continue;
                    }
                    if (!s.Engaged && t == null && e.GetRevengeTarget() == null && !ScEvents.IsHolding(e)) near.Add(e);      // round EV1: an ambush gives itself away with no word
                }
                if (nextIdle < 0f) nextIdle = now + IdleGap();
                else if (now >= nextIdle)
                {
                    nextIdle = now + IdleGap();
                    // round MP4: a raider with a living player near mutters (was: one near you, while you live)
                    for (int i = near.Count - 1; i >= 0; i--) if (!PlayerNear(near[i].position, false)) near.RemoveAt(i);
                    if (near.Count > 0)
                    {
                        EntityAlive e = near[rnd.Next(near.Count)];
                        Fire(e, Idle, Get(e), false, false);
                    }
                }
                if (truceWaits.Count > 0) TruceTick(now);   // round RV1
            }
            catch (Exception e)
            {
                ScLog.Once("voice-taunts", e);
            }
        }

        /// <summary>
        /// Round RV1, every frame while something waits: each hit or stagger noted in an earlier frame is decided - the retreat
        /// (a player's hit leaving it under RaiderTauntRetreatHealth, once), else the stagger, else the hit by its chance - and
        /// each allydown whose dying line is over is said.
        /// </summary>
        private static void PendingTick(float now)
        {
            try
            {
                if (!ScCommunity.IsHost) { pendingHits.Clear(); allyWaits.Clear(); return; }
                World w = ScCommunity.World;
                int frame = Time.frameCount;
                for (int i = pendingHits.Count - 1; i >= 0; i--)
                {
                    State s;
                    if (!states.TryGetValue(pendingHits[i], out s)) { pendingHits.RemoveAt(i); continue; }
                    if (frame <= s.MarkFrame) continue;          // the same frame: the other hook may still come
                    int id = pendingHits[i];
                    pendingHits.RemoveAt(i);
                    bool hit = s.HitPending, stagger = s.StaggerPending;
                    s.HitPending = s.StaggerPending = false;
                    if (now - s.MarkAt > HitStaleSeconds) continue;
                    EntityAlive e = w != null ? w.GetEntity(id) as EntityAlive : null;
                    if (e == null || e.IsDead() || !ScXnpc.IsRaider(e)) continue;
                    if (hit && !s.Retreated && HealthShare(e) < ScConfig.RaiderTauntRetreatHealth)
                    {
                        s.Retreated = true;
                        Fire(e, Retreat, s, true, false);
                        continue;
                    }
                    if (stagger)
                    {
                        Fire(e, Stagger, s, false, false);       // instead of the hit line, said or not
                        continue;
                    }
                    if (hit && rnd.NextDouble() < ScConfig.RaiderTauntHitChance) Fire(e, Hit, s, false, false);
                }
                for (int i = allyWaits.Count - 1; i >= 0; i--)
                {
                    AllyWait a = allyWaits[i];
                    if (now > a.Until) { allyWaits.RemoveAt(i); continue; }
                    if (now < a.From) continue;
                    if (a.AfterLine && now < ScVoice.BarkEnd(a.Dead) + AllyDownGap) continue;   // its dying line still plays
                    if (now < allyNext) { allyWaits.RemoveAt(i); continue; }   // an allydown line not long ago: this death says none
                    a.From = now + 0.5f;                         // a try twice a second while nobody can say it
                    int said = SayAllyDown(w, a);
                    if (said != 0) allyWaits.RemoveAt(i);        // said (1), or nobody near to say it or no player near to hear it (-1)
                }
            }
            catch (Exception e)
            {
                pendingHits.Clear();
                allyWaits.Clear();
                ScLog.Once("voice-taunts-pending", e);
            }
        }

        /// <summary>
        /// Round RV1: allydown for a raider's death - the living raiders within AllyDownMeters of where it died, nearest first;
        /// the first that can says it. 1: said; -1: nobody there (done); 0: nobody could yet (tried again). RV1 follow-up: -1
        /// too with no player near where it died (PlayerNear, as Fire asks of the speaker) - no retries for nobody to hear.
        /// </summary>
        private static int SayAllyDown(World w, AllyWait a)
        {
            if (w == null || !PlayerNear(a.At, true)) return -1;
            allies.Clear();
            float r2 = AllyDownMeters * AllyDownMeters;
            List<Entity> list = w.Entities.list;
            for (int i = 0; i < list.Count; i++)
            {
                EntityAlive e = list[i] as EntityAliveSDXV4;
                if (e == null || e.entityId == a.Dead || (e.position - a.At).sqrMagnitude > r2 || e.IsDead() || !ScXnpc.IsRaider(e)) continue;
                allies.Add(e);
            }
            if (allies.Count == 0) return -1;
            Vector3 at = a.At;
            allies.Sort((x, y) => (x.position - at).sqrMagnitude.CompareTo((y.position - at).sqrMagnitude));
            for (int i = 0; i < allies.Count; i++)
            {
                if (!Fire(allies[i], AllyDown, Get(allies[i]), false, true)) continue;
                allyNext = Time.unscaledTime + ScConfig.RaiderTauntCooldown;
                allies.Clear();
                return 1;
            }
            allies.Clear();
            return 0;
        }

        /// <summary>
        /// RV1 review: player t is a raider's target now, at any distance (the tick, and SetAttackTarget's hook) - their fight
        /// goes on (a new one when no raider has had them as its target for SpotForgetSeconds), and whether they are at or above
        /// RaiderTauntHurtHealth of their health is noted (WasAbove). So a gun raider that shoots them low from 30-60 m, or one
        /// burst right after it spots them, still makes a drop the hurt line can call out once it is near.
        /// </summary>
        private static Fight NoteFight(EntityAlive t, float now)
        {
            Fight f;
            if (!fights.TryGetValue(t.entityId, out f)) fights[t.entityId] = f = new Fight();
            if (now - f.LastTargeted > SpotForgetSeconds) { f.HurtSaid = false; f.WasAbove = false; }   // a new fight
            f.LastTargeted = now;
            if (t.Health > 0 && HealthShare(t) >= ScConfig.RaiderTauntHurtHealth) f.WasAbove = true;
            return f;
        }

        /// <summary>
        /// Round RV1, the tick: this raider (near a player) fights player t - under RaiderTauntHurtHealth of their health, hurt,
        /// once this fight. RV1 follow-up: only once they have dropped under it during the fight (WasAbove, NoteFight).
        /// </summary>
        private static void HurtCheck(EntityAlive raider, State s, EntityAlive t, float now)
        {
            Fight f = NoteFight(t, now);
            if (f.HurtSaid || t.Health <= 0) return;
            if (HealthShare(t) >= ScConfig.RaiderTauntHurtHealth) return;
            if (!f.WasAbove) return;                             // the fight started with them already that low: no drop to call out
            if (Fire(raider, Hurt, s, false, false)) f.HurtSaid = true;
        }

        /// <summary>Round RV1, the tick: the truce lines due - one raider of each band says it; a band that has, or a wait run out, is dropped.</summary>
        private static void TruceTick(float now)
        {
            for (int i = truceWaits.Count - 1; i >= 0; i--)
            {
                TruceWait t = truceWaits[i];
                float said;
                if (now > t.Until || (truceSaid.TryGetValue(t.Band, out said) && now - said < TruceOnceSeconds)
                    || t.Raider == null || t.Raider.IsDead() || !ScXnpc.IsRaider(t.Raider))
                {
                    truceWaits.RemoveAt(i);
                    continue;
                }
                if (!Fire(t.Raider, Truce, Get(t.Raider), true, false)) continue;
                truceSaid[t.Band] = now;
                string band = t.Band;
                truceWaits.RemoveAll(x => x.Band == band);
                break;                                           // the gap between taunts holds every other band to a later second
            }
        }

        /// <summary>Round MP4: a player who hears SC's lines - the host's own, or a remote one with SC's protocol; living ones only unless alsoDead.</summary>
        private static bool Listens(EntityPlayer p, bool alsoDead)
        {
            return p != null && (alsoDead || !p.IsDead()) && (p is EntityPlayerLocal || ScNet.ClientMatches(p));
        }

        /// <summary>Round MP4: such a player is on the server, dead or alive (the old test: the host's own player exists).</summary>
        private static bool AnyListener()
        {
            List<EntityPlayer> all = ScPlayers.All;
            for (int i = 0; i < all.Count; i++) if (Listens(all[i], true)) return true;
            return false;
        }

        /// <summary>
        /// Round MP4: such a player within RaiderTauntRange (3D) of pos - the old test was the host's own player's, dead or alive
        /// (alsoDead). Round VO13 review: within TauntGateMeters - RaiderTauntRange, at most three quarters of the taunt's range.
        /// </summary>
        private static bool PlayerNear(Vector3 pos, bool alsoDead)
        {
            float gate = ScConfig.TauntGateMeters;
            float r2 = gate * gate;
            List<EntityPlayer> all = ScPlayers.All;
            for (int i = 0; i < all.Count; i++)
            {
                EntityPlayer p = all[i];
                if (Listens(p, alsoDead) && (pos - p.position).sqrMagnitude <= r2) return true;
            }
            return false;
        }

        private static float IdleGap()
        {
            return ScConfig.RaiderTauntIdleSeconds * (0.5f + (float)rnd.NextDouble());
        }

        private static void Prune(World w, float now)
        {
            nextPrune = now + 30f;
            gone.Clear();
            foreach (int id in states.Keys)
            {
                Entity e = w.GetEntity(id);
                if (e == null || !ScXnpc.IsRaider(e)) gone.Add(id);
            }
            foreach (int id in gone) states.Remove(id);
            // round RV1: fights over, truces past
            gone.Clear();
            foreach (KeyValuePair<int, Fight> kv in fights) if (now - kv.Value.LastTargeted > SpotForgetSeconds) gone.Add(kv.Key);
            foreach (int id in gone) fights.Remove(id);
            goneKeys.Clear();
            foreach (KeyValuePair<string, float> kv in truceSaid) if (now - kv.Value >= TruceOnceSeconds) goneKeys.Add(kv.Key);
            foreach (string k in goneKeys) truceSaid.Remove(k);
        }

        // ------------------------------------------------------------------ saying ----

        /// <summary>
        /// A taunt on this raider when it is near you and its pacing allows; true when something was said. Round MP4: the server
        /// only (a client's hooks stay quiet: the server's line reaches it), near any player; heard by everyone in earshot.
        /// </summary>
        private static bool Fire(EntityAlive raider, string ev, State s, bool passOwn, bool passGlobal)
        {
            try
            {
                if (!ScCommunity.IsHost || raider == null) return false;
                if (!PlayerNear(raider.position, true)) return false;
                float now = Time.unscaledTime;
                if (!passOwn && now < s.Next) return false;
                if (!passGlobal && now < globalNext) return false;
                if (ev != Dying && ScVoice.Busy(raider)) return false;
                if (!ScBarks.Say(raider, "taunt." + ev, "taunt (" + ev + ")", false, ev == Dying, null)) return false;
                s.Next = now + ScConfig.RaiderTauntCooldown;
                globalNext = now + ScConfig.RaiderTauntGlobalCooldown;
                int n;
                fired.TryGetValue(ev, out n);
                fired[ev] = n + 1;
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("voice-taunt-" + ev, e);
                return false;
            }
        }

        // ------------------------------------------------------------------ console ----

        /// <summary>The nearest living raider within r metres of a point, or null.</summary>
        public static EntityAlive NearestRaider(Vector3 at, float r)
        {
            World w = ScCommunity.World;
            if (w == null) return null;
            EntityAlive best = null;
            float bestSq = r * r;
            List<Entity> list = w.Entities.list;
            for (int i = 0; i < list.Count; i++)
            {
                EntityAlive e = list[i] as EntityAliveSDXV4;
                if (e == null || e.IsDead() || !ScXnpc.IsRaider(e)) continue;
                float sq = (e.position - at).sqrMagnitude;
                if (sq < bestSq) { best = e; bestSq = sq; }
            }
            return best;
        }

        /// <summary>sc voice taunt &lt;event&gt;: this raider taunts now, its pacing and range aside; what was said, or why not.</summary>
        public static string TauntNow(EntityAlive raider, string ev)
        {
            if (raider == null) return "no raider";
            string who = ScCommunity.DisplayName(raider) + " (" + raider.entityId + ")";
            if (!ScXnpc.IsRaider(raider)) return who + " is not one of SC's raiders";
            if (Array.IndexOf(Events, ev) < 0) return "no taunt event " + ev + " (" + string.Join(", ", Events) + ")";
            ScBarks.Pick p = ScBarks.Resolve(raider, ScBarks.KeysOf("taunt." + ev));
            if (p == null) return who + " has no voice";
            if (!ScBarks.Say(raider, "taunt." + ev, "taunt (" + ev + ", console)", false, ev == Dying, null))
                return who + ": taunt." + ev + " has no recording in " + (p.Voice ?? "any voice") + " - silent (VoiceBarkDebug shows a silent one)";
            return who + " says " + p.Key + (p.Path != null ? " in " + p.Voice : " (silent: no recording, VoiceBarkDebug)") + ": \"" + p.Words + "\"";
        }

        /// <summary>sc voice barks: the taunts said this session, by event.</summary>
        public static string Status()
        {
            var parts = new List<string>();
            foreach (string ev in Events)
            {
                int n;
                if (fired.TryGetValue(ev, out n)) parts.Add(ev + "=" + n);
            }
            var sol = new List<string>();      // round MILVO
            foreach (string ev in SoldierEvents)
            {
                int n;
                if (solFired.TryGetValue(ev, out n)) sol.Add(ev + "=" + n);
            }
            return "taunts " + (ScConfig.RaiderTaunts ? "on" : "off") + " (" + (parts.Count > 0 ? string.Join(", ", parts.ToArray()) : "none yet") + ", "
                   + states.Count + " raider(s) tracked); soldiers' callouts " + (ScConfig.SoldierCallouts ? "on" : "off") + " ("
                   + (sol.Count > 0 ? string.Join(", ", sol.ToArray()) : "none yet") + ", " + solStates.Count + " soldier(s) tracked)";
        }

        // ================================================================== round MILVO: GRANITE's soldiers' callouts ====
        //
        // The user's MILVO lines (2026-12-20), spec 1.3. GRANITE's soldiers - the Overwatch soldier and the stranded soldier
        // (ScMilitary.IsGraniteBody) - call out their fight in a soldier's voice (ScVoice.Chain: the soldiers' voices; the stranded
        // soldier's his own, only the lines marked IS), keys sol.<event>.<n>, clip-only (no recording: nothing is said). The server
        // only, near a player (PlayerNear, as the taunts), never while down (ScBarks.SayFrom). SoldierCallouts; pacing: one soldier
        // at most every SoldierCalloutCooldown seconds, any two callouts SoldierCalloutGlobalCooldown apart (the leader's death,
        // allydown and wounded pass the soldier's own; nothing passes the gap between two), never over a line of theirs:
        //  - spot: a living attack target after none for SpotForgetSeconds (SetAttackTarget's hook, as the raiders');
        //  - targetdown: the soldier killed anything but a player (EntityAlive.AwardKill: the server's every kill), by its chance;
        //  - reload, cover, flank: the raiders' hooks, in a fight (a living attack target), by their chances;
        //  - hit: an enemy's (not a player's) landed hit (Patches_Trust), by its chance; stagger instead of it when the hit put
        //    them on a knee or flat (a frame later, as the raiders'); wounded instead of both, once a fight, when the hit leaves
        //    them under SoldierCalloutWoundedHealth of their health;
        //  - leaderhurt: the player they follow (ScCommunity.HiredBy) drops under SoldierCalloutLeaderHurtHealth of their health
        //    during a fight - only a drop (they were at or above it this fight), once a fight;
        //  - allydown: another follower of that player goes down within AllyDownMeters of the soldier, or that player dies;
        //  - clear: no living target for SoldierClearSeconds after a fight (never the stranded soldier while his intro runs: the
        //    user's question 4 - his own lines say his moments);
        //  - idle: the Overwatch soldier following their player with nothing to fight, every SoldierIdleMinMinutes to
        //    SoldierIdleMaxMinutes (real time), with that player near.
        // Their down line is 0-XNPCCore's own (xn.downed.down, ScBarks.TakeAck) and revived ScMilOverwatch's (sol.revived).

        public const string SolSpot = "spot", SolTargetDown = "targetdown", SolReload = "reload", SolCover = "cover", SolFlank = "flank",
                            SolHit = "hit", SolStagger = "stagger", SolWounded = "wounded", SolLeaderHurt = "leaderhurt",
                            SolAllyDown = "allydown", SolClear = "clear", SolIdle = "idle";
        public static readonly string[] SoldierEvents = { SolSpot, SolTargetDown, SolReload, SolCover, SolFlank, SolHit, SolStagger, SolWounded,
                                                          SolLeaderHurt, SolAllyDown, SolClear, SolIdle };
        /// <summary>Round MILVO: the fight is over (clear) after this long with no living target.</summary>
        private const float SoldierClearSeconds = 8f;

        private sealed class SolState
        {
            public float Next;                         // its own cooldown
            public bool Engaged;                       // in a fight: a living target since the last clear
            public float LastHadTarget = -999f;
            public bool WoundedSaid, LeaderHurtSaid, LeaderWasAbove;
            public bool HitPending, StaggerPending;
            public int MarkFrame = -1;
            public float MarkAt;
            public int Leader;                         // the player they follow, last tick (0 none)
            public bool LeaderDead;
            public float NextIdle = -1f;
            public readonly HashSet<int> AlliesDown = new HashSet<int>();
            public bool AlliesSeen;                    // the first look after a new leader only notes who is down already
        }

        private static readonly Dictionary<int, SolState> solStates = new Dictionary<int, SolState>();
        private static readonly List<int> solPending = new List<int>();
        private static readonly Dictionary<string, int> solFired = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly List<int> solGone = new List<int>();
        private static readonly List<int> solDownNow = new List<int>();
        private static float solNextTick, solGlobalNext;

        /// <summary>Round MILVO: a soldiers' callout hook or a raider's taunt hook may say something (Patches_Voices' gates).</summary>
        public static bool Any { get { return ScConfig.RaiderTaunts || ScConfig.SoldierCallouts; } }

        /// <summary>Round MILVO: callouts on, the server, one of GRANITE's living soldiers, not down.</summary>
        private static bool SoldierReady(EntityAlive self)
        {
            return ScConfig.SoldierCallouts && ScCommunity.IsHost && self != null && !self.IsDead() && ScMilitary.IsGraniteBody(self) && !ScDowned.IsDown(self);
        }

        private static SolState SolGet(EntityAlive soldier)
        {
            SolState s;
            if (!solStates.TryGetValue(soldier.entityId, out s)) solStates[soldier.entityId] = s = new SolState();
            return s;
        }

        /// <summary>Round MILVO: its attack target, when that is alive (a zombie, a raider, a hostile animal).</summary>
        private static EntityAlive LivingTarget(EntityAlive self)
        {
            EntityAlive t = self.GetAttackTarget();
            return t != null && !t.IsDead() ? t : null;
        }

        /// <summary>Round MILVO, SetAttackTarget's hook: a living target after none for SpotForgetSeconds - spot.</summary>
        private static void SoldierTarget(EntityAlive self, EntityAlive now)
        {
            if (now == null || now.IsDead() || now is EntityPlayer) return;
            SolState s = SolGet(self);
            float t = Time.unscaledTime;
            bool fresh = t - s.LastHadTarget > SpotForgetSeconds;
            s.Engaged = true;
            s.LastHadTarget = t;
            if (fresh) SoldierFire(self, SolSpot, s, false);
        }

        /// <summary>Round MILVO: a fight's callout by its chance (reload, cover, flank) - only with a living target.</summary>
        private static void SoldierChance(EntityAlive self, string ev, float chance)
        {
            if (LivingTarget(self) == null) return;
            if (rnd.NextDouble() < chance) SoldierFire(self, ev, SolGet(self), false);
        }

        /// <summary>Round MILVO, EntityAlive.AwardKill's postfix (Patches_Voices): a soldier killed this - targetdown, by its chance.</summary>
        public static void OnSoldierKill(EntityAlive killer, EntityAlive victim)
        {
            if (victim == null || victim is EntityPlayer || !SoldierReady(killer)) return;
            if (rnd.NextDouble() < ScConfig.SoldierCalloutKillChance) SoldierFire(killer, SolTargetDown, SolGet(killer), false);
        }

        /// <summary>Round MILVO, Patches_Trust: an enemy's landed, non-fatal hit on a soldier - hit, stagger or wounded, a frame later.</summary>
        public static void OnSoldierHit(EntityAlive self, EntityAlive by)
        {
            if (by == null || by is EntityPlayer || by == self || !SoldierReady(self)) return;
            SoldierMark(self).HitPending = true;
        }

        private static SolState SoldierMark(EntityAlive self)
        {
            SolState s = SolGet(self);
            if (!s.HitPending && !s.StaggerPending) solPending.Add(self.entityId);
            s.MarkFrame = Time.frameCount;
            s.MarkAt = Time.unscaledTime;
            return s;
        }

        /// <summary>Round MILVO: every frame the soldiers' hits to decide, then once a second their fights, leaders and idle words.</summary>
        private static void SoldierTick()
        {
            float now = Time.unscaledTime;
            try
            {
                if (!ScCommunity.IsHost) { solPending.Clear(); return; }
                World w = ScCommunity.World;
                if (solPending.Count > 0) SoldierPending(w, now);
                if (now < solNextTick) return;
                solNextTick = now + Interval;
                if (w == null || !AnyListener()) return;
                List<Entity> list = w.Entities.list;
                for (int i = 0; i < list.Count; i++)
                {
                    EntityAlive e = list[i] as EntityAliveSDXV4;
                    if (e == null || !ScMilitary.IsGraniteBody(e)) continue;
                    if (e.IsDead()) { solStates.Remove(e.entityId); continue; }
                    SoldierTickOne(w, e, SolGet(e), now);
                }
                // the state of soldiers gone
                solGone.Clear();
                foreach (int id in solStates.Keys)
                {
                    EntityAlive e = w.GetEntity(id) as EntityAlive;
                    if (e == null || e.IsDead() || !ScMilitary.IsGraniteBody(e)) solGone.Add(id);
                }
                foreach (int id in solGone) solStates.Remove(id);
            }
            catch (Exception e)
            {
                solPending.Clear();
                ScLog.Once("voice-soldier-callouts", e);
            }
        }

        /// <summary>Round MILVO: each hit noted in an earlier frame - wounded (once a fight), else stagger, else hit by its chance.</summary>
        private static void SoldierPending(World w, float now)
        {
            int frame = Time.frameCount;
            for (int i = solPending.Count - 1; i >= 0; i--)
            {
                SolState s;
                if (!solStates.TryGetValue(solPending[i], out s)) { solPending.RemoveAt(i); continue; }
                if (frame <= s.MarkFrame) continue;
                int id = solPending[i];
                solPending.RemoveAt(i);
                bool hit = s.HitPending, stagger = s.StaggerPending;
                s.HitPending = s.StaggerPending = false;
                if (now - s.MarkAt > HitStaleSeconds) continue;
                EntityAlive e = w != null ? w.GetEntity(id) as EntityAlive : null;
                if (!SoldierReady(e)) continue;
                if (hit && !s.WoundedSaid && HealthShare(e) < ScConfig.SoldierCalloutWoundedHealth)
                {
                    if (SoldierFire(e, SolWounded, s, true)) s.WoundedSaid = true;
                    continue;
                }
                if (stagger) { SoldierFire(e, SolStagger, s, false); continue; }       // instead of the hit line, said or not
                if (hit && rnd.NextDouble() < ScConfig.SoldierCalloutHitChance) SoldierFire(e, SolHit, s, false);
            }
        }

        /// <summary>Round MILVO, once a second: one soldier's fight (clear), their leader (leaderhurt, allydown) and their idle word.</summary>
        private static void SoldierTickOne(World w, EntityAlive e, SolState s, float now)
        {
            bool down = ScDowned.IsDown(e);
            EntityAlive t = LivingTarget(e);
            if (t != null && !(t is EntityPlayer))
            {
                if (!s.Engaged) { s.WoundedSaid = false; s.LeaderHurtSaid = false; s.LeaderWasAbove = false; }   // a fight the hook missed
                s.Engaged = true;
                s.LastHadTarget = now;
            }
            else if (s.Engaged && now - s.LastHadTarget >= SoldierClearSeconds)
            {
                s.Engaged = false;
                s.WoundedSaid = s.LeaderHurtSaid = s.LeaderWasAbove = false;
                s.NextIdle = -1f;
                // the user's question 4: never the stranded soldier while his intro runs
                if (!down && !ScMilIntro.IsSoldierBody(e) && PlayerNear(e.position, false)) SoldierFire(e, SolClear, s, false);
            }
            // the player they follow
            int leaderId = ScCommunity.HiredBy(e);
            EntityPlayer leader = leaderId > 0 ? w.GetEntity(leaderId) as EntityPlayer : null;
            if (leaderId != s.Leader) { s.Leader = leaderId; s.LeaderDead = leader != null && leader.IsDead(); s.AlliesDown.Clear(); s.AlliesSeen = false; }
            if (leader == null) return;
            bool leaderDead = leader.IsDead();
            if (leaderDead && !s.LeaderDead && !down && (leader.position - e.position).sqrMagnitude <= AllyDownMeters * AllyDownMeters * 4f)
                SoldierFire(e, SolAllyDown, s, true);           // the player they follow died (within 40 m)
            s.LeaderDead = leaderDead;
            if (leaderDead || down) return;
            // leaderhurt: a drop during a fight, once a fight
            if (s.Engaged && !s.LeaderHurtSaid && leader.Health > 0)
            {
                if (HealthShare(leader) >= ScConfig.SoldierCalloutLeaderHurtHealth) s.LeaderWasAbove = true;
                else if (s.LeaderWasAbove && SoldierFire(e, SolLeaderHurt, s, false)) s.LeaderHurtSaid = true;
            }
            // allydown: another follower of that player went down near the soldier
            solDownNow.Clear();
            float r2 = AllyDownMeters * AllyDownMeters;
            List<Entity> list = w.Entities.list;
            for (int i = 0; i < list.Count; i++)
            {
                EntityAlive a = list[i] as EntityAliveSDXV4;
                if (a == null || a == e || a.IsDead() || (a.position - e.position).sqrMagnitude > r2) continue;
                if (ScCommunity.HiredBy(a) != leaderId || !ScDowned.IsDown(a)) continue;
                solDownNow.Add(a.entityId);
            }
            bool fresh = false;
            if (s.AlliesSeen) foreach (int id in solDownNow) if (!s.AlliesDown.Contains(id)) fresh = true;
            s.AlliesSeen = true;
            s.AlliesDown.Clear();
            foreach (int id in solDownNow) s.AlliesDown.Add(id);
            if (fresh) SoldierFire(e, SolAllyDown, s, true);
            // idle: the Overwatch soldier with nothing to fight, their player near
            if (s.Engaged || !ScMilOverwatch.IsSoldierBody(e)) { s.NextIdle = -1f; return; }
            if (s.NextIdle < 0f) { s.NextIdle = now + SoldierIdleGap(); return; }
            if (now < s.NextIdle) return;
            s.NextIdle = now + SoldierIdleGap();
            if ((leader.position - e.position).sqrMagnitude <= r2 && e.GetRevengeTarget() == null) SoldierFire(e, SolIdle, s, false);
        }

        private static float SoldierIdleGap()
        {
            float min = Mathf.Max(1f, ScConfig.SoldierIdleMinMinutes), max = Mathf.Max(min, ScConfig.SoldierIdleMaxMinutes);
            return 60f * (min + (float)rnd.NextDouble() * (max - min));
        }

        /// <summary>Round MILVO: a callout on this soldier when a player is near and the pacing allows; true when something was said.</summary>
        private static bool SoldierFire(EntityAlive soldier, string ev, SolState s, bool passOwn)
        {
            try
            {
                if (!ScCommunity.IsHost || soldier == null || !ScConfig.VoiceLines) return false;
                if (!PlayerNear(soldier.position, true)) return false;
                float now = Time.unscaledTime;
                if (!passOwn && now < s.Next) return false;
                if (now < solGlobalNext) return false;
                if (ScVoice.Busy(soldier)) return false;
                if (!ScBarks.Say(soldier, "sol." + ev, "soldier callout (" + ev + ")", true, false, null)) return false;
                s.Next = now + ScConfig.SoldierCalloutCooldown;
                solGlobalNext = now + ScConfig.SoldierCalloutGlobalCooldown;
                int n;
                solFired.TryGetValue(ev, out n);
                solFired[ev] = n + 1;
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("voice-soldier-" + ev, e);
                return false;
            }
        }

        /// <summary>sc voice callout &lt;event&gt;: this soldier calls it out now, pacing and range aside; what was said, or why not.</summary>
        public static string CalloutNow(EntityAlive soldier, string ev)
        {
            if (soldier == null) return "no soldier";
            string who = ScCommunity.DisplayName(soldier) + " (" + soldier.entityId + ")";
            if (!ScMilitary.IsGraniteBody(soldier)) return who + " is not one of GRANITE's soldiers";
            if (Array.IndexOf(SoldierEvents, ev) < 0) return "no callout " + ev + " (" + string.Join(", ", SoldierEvents) + ")";
            ScBarks.Pick p = ScBarks.Resolve(soldier, ScBarks.KeysOf("sol." + ev));
            if (p == null) return who + " has no voice";
            if (!ScBarks.Say(soldier, "sol." + ev, "soldier callout (" + ev + ", console)", true, false, null))
                return who + ": sol." + ev + " has no recording in " + (p.Voice ?? "any voice") + " - silent (VoiceBarkDebug shows a silent one)";
            return who + " says " + p.Key + (p.Path != null ? " in " + p.Voice : " (silent: no recording, VoiceBarkDebug)") + ": \"" + p.Words + "\"";
        }

        /// <summary>The nearest living GRANITE soldier within r meters of a point, or null (sc voice callout).</summary>
        public static EntityAlive NearestSoldier(Vector3 at, float r)
        {
            World w = ScCommunity.World;
            if (w == null) return null;
            EntityAlive best = null;
            float bestSq = r * r;
            List<Entity> list = w.Entities.list;
            for (int i = 0; i < list.Count; i++)
            {
                EntityAlive e = list[i] as EntityAliveSDXV4;
                if (e == null || e.IsDead() || !ScMilitary.IsGraniteBody(e)) continue;
                float sq = (e.position - at).sqrMagnitude;
                if (sq < bestSq) { best = e; bestSq = sq; }
            }
            return best;
        }
    }
}
