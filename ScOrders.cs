using System;
using System.Text;

namespace SurvivorCommunity
{
    /// <summary>
    /// Orders a member is given through 0-XNPCCore's Voice Control - typed "@name stay", the order wheel, spoken
    /// commands - read as member STATES, never as the member leaving (migration M2.4, decision D6).
    ///
    /// Voice Control obeys only the NPC's leader (VCCommandRouter.ExecuteAuthoritative), so only a Following or
    /// PendingStation member can receive one: residents, runners and stand-ins have no leader. Every order it gives is
    /// one of SCore's, written to the CurrentOrder cvar (SCore's buffOrder* buffs, or ExecuteCMD):
    ///   Follow, a formation slot, MoveTo   1  (buffOrderFollow; the vcFormation* / vcMoveTo* cvars say where)
    ///   Stay / wait / hold position        2  (buffOrderStay: GuardThere, the NPC's own spot)
    ///   Guard (wheel, squad)               2  (buffOrderGuardHere: Guarding 1, the leader's spot)
    ///   Guard and return                   9  (buffOrderGuard: Guarding 2 - the very order a resident holds)
    ///   Wander                             3
    ///   Show me a route (SetPatrolPoint)   4  (ExecuteCMD SetPatrol, then the cvar directly)
    ///   Patrol                             5
    ///   Loot (SCore's dialog / pack menus) 7  (keeps Owner, drops Leader; V4 teleports and hides it like a follower)
    /// None of them touches Owner, Voice Control never writes Leader or Owner, and a spoken "dismiss" is already a Go
    /// Home for members (Patches_VoiceControl). So a member holding one of these is still a follower - in the party,
    /// counted against MaxFollowers - who stays where the player put them until called back ("@name follow") or
    /// fetched. Engage stances (vcEngage), the follow distance (vcFollowMin) and crouch (CrouchOverride) are cvars
    /// beside the order; they change nothing here and are only shown.
    /// </summary>
    public static class ScOrders
    {
        /// <summary>
        /// Voice Control's per-NPC movement state, cleared when a member is stationed (Station) or leaves (CleanupStale):
        /// a formation slot or a MoveTo target means nothing at a post, and SCore's SetCrouching honours CrouchOverride
        /// for ANY NPC, so a resident told to crouch while following would otherwise crouch at home for good. vcEngage and
        /// vcFollowMin stay: they are the player's preferences for when that member follows again.
        /// </summary>
#if SC_V34
        // 3.4: and 0-XNPCCore 3.4's job orders - a field job (SdcsLootMode 1-9: loot, harvest, mine, dig, pick, butcher,
        // repair, base keeper; its filters), the party-medic role, a vehicle order and a remembered base - which would keep
        // a stationed member looting or driving over their post (VCCommandRouter sets them, nothing at a post clears them).
        // X2 (0-XNPCCore 3.4.03): SdcsHolsteredByOrder, "put your weapon away" kept through a save (the world-entry re-arm
        // leaves the hand bare while it is set; only Voice Control's dismiss clears it), so a resident is armed at the post
        // Round nc1 (0-XNPCCore 3.4.06 final): its quiet-kill order (SdcsStealthTargetId, SdcsStealthOrderAt: the enemy she was
        // told to take out quietly and when) - a stationed member must not stalk off her post after it (only another order of
        // Voice Control's or its own 20 s give-up clears it)
        // Round nc4 (0-XNPCCore 3.4.07): its building clear (SdcsPoiClearId / At / Loot) and its quiet kill's stalk stop
        // (SdcsStealthStalkStopAt). The clear needs a Leader and ends itself within a second of the stationing (its own Clear,
        // which also gives her gun back and ends the run's quiet kills); ClearVoiceMovement ends it through that same Clear first
        // (EndPoiClear), so these four only go as a safeguard after it - removed alone they would skip that clean-up.
        // Round N352 (0-XNPCCore 3.5.02): its snipe order (SdcsSnipeTargetId, SdcsSnipeOrderAt, SdcsSnipeShotAt: the enemy she
        // was told to pick off from where she stands, when, and her last shot), as the quiet kill's - a stationed member must not
        // keep shooting at an old mark from her post. Its ride-back record (SdcsRideBack*) stays: 0-XNPCCore writes it only when
        // the game is saved, never sends it, and drops a stale one itself (SdcsRideBack.Arm: the vehicle no longer near her).
        public static readonly string[] VoiceMovementCvars =
        {
            "vcFormationDist", "vcFormationAngle", "vcMoveToActive", "vcMoveToFailed", "vcMoveToX", "vcMoveToY", "vcMoveToZ",
            "vcTargetX", "vcTargetY", "vcTargetZ", "CrouchOverride", "$XVC_PendingCommand", "$XVC_LadderHold", "$XVC_LadderFollowMode",
            "SdcsLootMode", "SdcsMedicRole", "SdcsVehicleOrder", "SdcsRememberBase", "SdcsMineFilter", "SdcsPickFilter",
            "SdcsHolsteredByOrder", "SdcsStealthTargetId", "SdcsStealthOrderAt",
            "SdcsPoiClearId", "SdcsPoiClearAt", "SdcsPoiClearLoot", "SdcsStealthStalkStopAt",
            "SdcsSnipeTargetId", "SdcsSnipeOrderAt", "SdcsSnipeShotAt"
        };
#else
        public static readonly string[] VoiceMovementCvars =
        {
            "vcFormationDist", "vcFormationAngle", "vcMoveToActive", "vcMoveToFailed", "vcMoveToX", "vcMoveToY", "vcMoveToZ",
            "vcTargetX", "vcTargetY", "vcTargetZ", "CrouchOverride", "$XVC_PendingCommand", "$XVC_LadderHold", "$XVC_LadderFollowMode"
        };
#endif

        /// <summary>
        /// The order in the CurrentOrder cvar; false when the cvar is absent. Read here rather than through SCore's
        /// GetCurrentOrder, which answers Wander for a missing cvar - that would read as a held voice order.
        /// </summary>
        public static bool TryCurrent(EntityAlive npc, out EntityUtilities.Orders order)
        {
            order = EntityUtilities.Orders.None;
            if (npc == null || npc.Buffs == null || !npc.Buffs.HasCustomVar("CurrentOrder")) return false;
            order = (EntityUtilities.Orders)(int)npc.Buffs.GetCustomVar("CurrentOrder");
            return true;
        }

        /// <summary>
        /// An order a following member may hold: Follow itself and every order Voice Control (or SCore's own order menus)
        /// gives a follower. False for None (0), Hire (6) and Task (8, a supply runner's): nothing gives a follower those,
        /// so they are a broken state the ticker repairs.
        /// </summary>
        public static bool IsHeld(EntityUtilities.Orders o)
        {
            switch (o)
            {
                case EntityUtilities.Orders.Follow:
                case EntityUtilities.Orders.Stay:
                case EntityUtilities.Orders.Wander:
                case EntityUtilities.Orders.SetPatrolPoint:
                case EntityUtilities.Orders.Patrol:
                case EntityUtilities.Orders.Loot:
                case EntityUtilities.Orders.Guard:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// The member is actually with the player: Follow, or Loot (which V4's leader component treats the same way -
        /// teleported after the player beyond 60 m and hidden for a vehicle ride). Everything else is held somewhere.
        /// </summary>
        public static bool WithLeader(EntityUtilities.Orders o)
        {
            return o == EntityUtilities.Orders.Follow || o == EntityUtilities.Orders.Loot;
        }

        /// <summary>Removes Voice Control's movement cvars (VoiceMovementCvars). Idempotent; any NPC.</summary>
        private static readonly string[] CombatModeBuffs = { "buffNPCModFullControlMode", "buffNPCModThreatControlMode", "buffNPCModStopAttacking" };

        public static void ClearVoiceMovement(EntityAlive npc)
        {
            if (npc == null || npc.Buffs == null) return;
            try
            {
#if SC_V34
                EndPoiClear(npc);            // round nc4: 0-XNPCCore's own end of a building clear, before its cvars go
#endif
                for (int i = 0; i < VoiceMovementCvars.Length; i++)
                    if (npc.Buffs.HasCustomVar(VoiceMovementCvars[i])) npc.Buffs.RemoveCustomVar(VoiceMovementCvars[i]);
                // XNPCCore's player-wide combat modes stamp these on NPCs whose Leader is the player and remove them the
                // same way; a resident has no Leader, so one stationed under "full control" would keep never attacking
                for (int i = 0; i < CombatModeBuffs.Length; i++)
                    if (npc.Buffs.HasBuff(CombatModeBuffs[i])) npc.Buffs.RemoveBuff(CombatModeBuffs[i]);
            }
            catch (Exception e)
            {
                ScLog.Once("orders-clear-voice", e);
            }
        }

#if SC_V34
        /// <summary>Round nc4: SdcsPoiClearOrder.Clear(EntityAlive, string), public static (0-XNPCCore 3.4.07), bound once; null before it.</summary>
        private static System.Reflection.MethodInfo poiClearEnd;
        private static bool poiClearBound;

        /// <summary>
        /// Round nc4: a building clear still on her (SdcsPoiClearId above 0) ends through 0-XNPCCore's own Clear - her gun given
        /// back, the run's quiet kill and loot room ended, its cvars reset - as its tick would end it a second later for want of a
        /// Leader. Host only (the run is the server's); nothing without 0-XNPCCore 3.4.07.
        /// </summary>
        private static void EndPoiClear(EntityAlive npc)
        {
            if (npc.isEntityRemote || npc.Buffs.GetCustomVar("SdcsPoiClearId") <= 0f) return;
            if (!poiClearBound)
            {
                poiClearBound = true;
                Type t = typeof(AvatarSdcsNpcController).Assembly.GetType("SdcsPoiClearOrder", false);
                poiClearEnd = t != null ? HarmonyLib.AccessTools.DeclaredMethod(t, "Clear", new[] { typeof(EntityAlive), typeof(string) }) : null;
            }
            if (poiClearEnd == null) return;
            poiClearEnd.Invoke(null, new object[] { npc, "SurvivorCommunity: stationed" });
            ScLog.Verbose(ScCommunity.DisplayName(npc) + " (" + npc.entityId + "): her building clear ended as she was stationed (round nc4)");
        }
#endif

        /// <summary>
        /// The held order as a word for the community window ("holding", "guarding" ...), or "" while the member simply
        /// follows. Stay and the wheel's Guard are both order 2; SCore's Guarding cvar (1) tells the guard apart, read
        /// from the loaded NPC when there is one.
        /// </summary>
        public static string StateWord(Member m)
        {
            if (m == null || (m.Status != MemberStatus.Following && m.Status != MemberStatus.PendingStation)) return "";
            // round MP1: the held order is the server's runtime state (relink reads it each second): a client has it in the derived block
            int[] held = ScMirror.Active ? ScMirror.Ints("held." + m.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), 2) : null;
            if (ScMirror.Active && held == null) return "";
            switch (held != null ? (EntityUtilities.Orders)held[0] : m.HeldOrder)
            {
                case EntityUtilities.Orders.Stay:
                    EntityAlive npc = held != null ? null : ScCommunity.FindNpc(m.Id);
                    bool guarding = held != null ? held[1] != 0 : npc != null && npc.Buffs != null && npc.Buffs.GetCustomVar("Guarding") >= 1f;
                    return Localization.Get(guarding ? "scHeldGuardHere" : "scHeldStay");
                case EntityUtilities.Orders.Guard: return Localization.Get("scHeldGuard");
                case EntityUtilities.Orders.Wander: return Localization.Get("scHeldWander");
                case EntityUtilities.Orders.SetPatrolPoint: return Localization.Get("scHeldRoute");
                case EntityUtilities.Orders.Patrol: return Localization.Get("scHeldPatrol");
                case EntityUtilities.Orders.Loot: return Localization.Get("scHeldLoot");
                default: return "";
            }
        }

        /// <summary>The order and Voice Control's state beside it, for the console and the log.</summary>
        public static string Describe(EntityAlive npc)
        {
            if (npc == null || npc.Buffs == null) return "-";
            var sb = new StringBuilder();
            EntityUtilities.Orders o;
            sb.Append("order ").Append(TryCurrent(npc, out o) ? o + "(" + (int)o + ")" : "unset");
            if (npc.Buffs.HasCustomVar("Guarding")) sb.Append(" guarding=").Append(npc.Buffs.GetCustomVar("Guarding").ToString("0"));
            if (npc.Buffs.HasCustomVar("vcEngage"))
            {
                int engage = (int)npc.Buffs.GetCustomVar("vcEngage");
#if SC_V34
                // round nc1: Voice Control 3.4.06 final's stance 3 (its SetEngage 4, a leashed stalker that takes enemies out quietly);
                // its disengage (SetEngage 3) breaks off and leaves hold fire (2) behind, never a 3. Round N352: 0-XNPCCore 3.5.02
                // names that stance Standard (its own "Standard." reply), and so does SC
                sb.Append(" engage=").Append(engage == 1 ? "aggressive" : engage == 2 ? "hold fire" : engage == 3 ? "standard" : "defensive");
#else
                sb.Append(" engage=").Append(engage == 1 ? "aggressive" : engage == 2 ? "hold fire" : engage == 3 ? "disengage" : "defensive");
#endif
            }
            if (npc.Buffs.GetCustomVar("vcFollowMin") > 0f) sb.Append(" followMin=").Append(npc.Buffs.GetCustomVar("vcFollowMin").ToString("0.#"));
            if (npc.Buffs.GetCustomVar("vcFormationDist") > 0f)
                sb.Append(" formation=").Append(npc.Buffs.GetCustomVar("vcFormationDist").ToString("0.#")).Append("m@").Append(npc.Buffs.GetCustomVar("vcFormationAngle").ToString("0"));
            if (npc.Buffs.GetCustomVar("vcMoveToActive") > 0f) sb.Append(" moveTo=active");
            if (npc.Buffs.GetCustomVar("CrouchOverride") >= 1f) sb.Append(" crouched");
#if SC_V34
            if (npc.Buffs.GetCustomVar("SdcsLootMode") > 0f) sb.Append(" job=").Append(npc.Buffs.GetCustomVar("SdcsLootMode").ToString("0"));   // C1: 10 = crafting
            if (npc.Buffs.GetCustomVar("SdcsStealthTargetId") > 0f) sb.Append(" quietKill=").Append(npc.Buffs.GetCustomVar("SdcsStealthTargetId").ToString("0"));   // round nc1
            sb.Append(ScDowned.ConsoleState(npc));   // round nc1 (D3): DOWN, or the fragile time after a revive (sc members, sc xnpc)
#endif
            if (npc.Buffs.GetCustomVar("SdcsSnipeTargetId") > 0f) sb.Append(" snipe=").Append(npc.Buffs.GetCustomVar("SdcsSnipeTargetId").ToString("0"));   // round N352
            return sb.ToString();
        }

        // ---------------------------------------------------------------- round N352: a follower's first stance ----

        /// <summary>
        /// Round N352 (the user's answer Q5): marks a body whose engage stance SC has settled once (saved with it; host only).
        /// Defensive is no vcEngage at all, so without the mark a follower set to Defensive could not be told from one never set.
        /// </summary>
        public const string StanceSetCvar = "sc_stanceset";

        private static System.Reflection.MethodInfo hireStanceGetter;
        private static bool hireStanceLooked;

        /// <summary>
        /// Voice Control 3.5.02's default stance for a new hire (XNPCVoiceControlMod.DefaultHireStance, a public static int read
        /// from its modconfig.xml's DefaultHireStance: hunting, its Standard), as vcEngage: 0 defensive, 1 aggressive, 2 hold
        /// fire, 3 Standard. Read by signature only; a 4 (its SetEngage number for Standard) is 3. Missing or out of range:
        /// 3, Standard, as the user chose.
        /// </summary>
        public static int DefaultHireStance()
        {
            try
            {
                if (!hireStanceLooked)
                {
                    hireStanceLooked = true;
                    Type t = ScJobs.VcModType;
                    hireStanceGetter = t != null ? HarmonyLib.AccessTools.PropertyGetter(t, "DefaultHireStance") : null;
                    if (hireStanceGetter == null || !hireStanceGetter.IsStatic || hireStanceGetter.ReturnType != typeof(int))
                    {
                        hireStanceGetter = null;
                        ScLog.Warn("Voice Control's XNPCVoiceControlMod.DefaultHireStance not found (Voice Control update?) - SC's followers start on Standard");
                    }
                }
                if (hireStanceGetter == null) return 3;
                int v = (int)hireStanceGetter.Invoke(null, null);
                if (v == 4) return 3;
                if (v >= 0 && v <= 3) return v;
                ScLog.OnceOut("stance-default-range", "Voice Control's DefaultHireStance is " + v + " (not a stance SC knows) - SC's followers start on Standard");
                return 3;
            }
            catch (Exception e)
            {
                ScLog.Once("stance-default", e);
                return 3;
            }
        }

        /// <summary>
        /// Round N352 (Q5): the first time SC has a body follow a player (ScCommunity.FollowInternal: a member following or on
        /// her way to be stationed; ScEnclaveDeals.Hire: an enlisted person or a found survivor), one with no stance of her own
        /// starts on Voice Control's default for a hire - Standard. One that has a stance keeps it; after this first time, no
        /// stance means the player chose Defensive, and it is left so. Host only; vcEngage goes to the clients at once.
        /// </summary>
        public static void DefaultStanceOnce(EntityAlive npc)
        {
            try
            {
                if (npc == null || npc.Buffs == null || !ScCommunity.IsHost || npc.Buffs.HasCustomVar(StanceSetCvar)) return;
                npc.Buffs.SetCustomVar(StanceSetCvar, 1f);
                if (npc.Buffs.HasCustomVar("vcEngage")) return;                                 // her own stance stays
                int stance = DefaultHireStance();
                if (stance <= 0) return;                                                        // Voice Control's default is Defensive
                ScCommunity.SetSynced(npc, "vcEngage", stance);
                ScLog.Verbose(ScCommunity.DisplayName(npc) + " (id " + npc.entityId + ") starts on stance " + stance + " (Voice Control's default for a hire; round N352)");
            }
            catch (Exception e) { ScLog.Once("stance-default-set", e); }
        }

        /// <summary>
        /// Round N352: a paid hire joining keeps whatever stance she had with Voice Control, Defensive (no vcEngage) included -
        /// Voice Control already gave her its default when she was hired.
        /// </summary>
        public static void KeepStance(EntityAlive npc)
        {
            if (npc != null && npc.Buffs != null && ScCommunity.IsHost) npc.Buffs.SetCustomVar(StanceSetCvar, 1f);
        }
    }
}
