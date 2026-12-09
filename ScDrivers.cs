using System;
using System.Reflection;
using HarmonyLib;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round N35 (P7; the 3.5 feature audit's D1, D6 and V3; the user's decision Q3): 0-XNPCCore 3.5.00's survivors drive and
    /// fly. A survivor given the Driver role (Voice Control's ring Roles page or voice: VCCommandRouter.MutateDriver writes
    /// SdcsDriverRole) takes the wheel when her leader lets the survivors drive (his SdcsWhoDrives), keeps a parked vehicle
    /// and can be sent on to a waypoint. For SC's people:
    ///   - a member who follows you (Following or heading home with you: sc_following, DialogRequirementScFollowerVerb's
    ///     rule) and an enclave person you enlisted may have the role while MemberDrivers is on (the default);
    ///   - a resident, an outpost stand-in, an enclave's or a band's person (not enlisted) or another community's member never
    ///     does - nor anyone of SC's while MemberDrivers is off. Giving it is refused with SC's field-job line for a resident
    ///     (scJobResidentField: "take me along") and RefusalKey for the rest; a role already there comes off (Keep, every ticker
    ///     pass for a member; the enlisted lose it when they go home, ScEnclaveDeals.Unhire). Residents never drive on supply
    ///     runs (the user's decision).
    ///   - D6 (SC's order repair, ScTicker): a follower at the wheel keeps her order - 0-XNPCCore's drive writes no SCore order
    ///     (only SdcsVehicleOrder and SdcsVehicleStayOut), so a follower who drives on after you get out stays on Follow and is
    ///     never "repaired"; should Voice Control's drive order ever write one, Driving keeps the repair off her while she
    ///     drives. A follower heading home is not stationed while she is at the wheel of a vehicle you ride in, or one she is
    ///     driving on with (DefersStation): the station would pull her out of the seat and leave the car driverless. Parked
    ///     with you out, she is stationed as before (and the role comes off with it).
    /// Bound by name (no reference to Voice Control). Host side, as the router's mutations.
    /// </summary>
    public static class ScDrivers
    {
        /// <summary>The refusal for anyone of SC's but a resident (and for everyone while MemberDrivers is off) ({0}-less: said as her line).</summary>
        public const string RefusalKey = "scDriverRefused";

        private static int refused, stripped, deferred, repairKept;
        private static MethodInfo isDriving;
        private static bool isDrivingTried;

        // ------------------------------------------------------------------ the rule ----

        /// <summary>One of SC's people (members, stand-ins, enclave and band people, the enlisted included).</summary>
        public static bool Ours(EntityAlive e)
        {
            return e != null && (Patches_VoiceControl.IsCommunityNpc(e) || ScEnclavePeople.IsEnclaveNpc(e) || ScBands.IsBandNpc(e));
        }

        /// <summary>
        /// May she have the Driver role? Anyone who is not SC's: yes (0-XNPCCore's own rules). SC's people: only with
        /// MemberDrivers on, and only a member following this player (the follower-verb rule) or an enclave person enlisted.
        /// player: who gives it (her leader when null). Reads the body's cvars (any machine).
        /// </summary>
        public static bool Allows(EntityAlive npc, EntityPlayer player)
        {
            if (npc == null || npc.Buffs == null || !Ours(npc)) return true;
            if (!ScConfig.MemberDrivers) return false;
            if (ScEnclaveDeals.IsEnlistedBody(npc)) return true;
            if (player == null) player = EntityUtilities.GetLeaderOrOwner(npc.entityId) as EntityPlayer;
            return DialogRequirementScFollowerVerb.Allows(npc, player);
        }

        /// <summary>A resident of this world's records (the field-job line's case), else null.</summary>
        private static Member Resident(EntityAlive npc)
        {
            if (npc == null || !ScRegistry.Loaded) return null;
            Member m = ScRegistry.GetMember(npc.entityId);
            return m != null && m.Status == MemberStatus.Resident ? m : null;
        }

        /// <summary>Her refusal, said as SC's field-job refusals are: a tooltip in her words, and her recorded line where there is one.</summary>
        private static void Tell(EntityAlive npc)
        {
            Member m = Resident(npc);
            string key = m != null && ScConfig.MemberDrivers ? "scJobResidentField" : RefusalKey;
            string name = m != null ? m.Name : ScCommunity.DisplayName(npc);
            // her leader (the player who asked: a follower's, or the talk hold's), so a remote client gets it through TellKey's
            // net path; the host's own player when she has none (main session's fix after the N35 hand-back)
            EntityPlayer p = EntityUtilities.GetLeaderOrOwner(npc.entityId) as EntityPlayer;
            if (p == null) p = ScCommunity.LocalPlayer;
            if (p != null) ScCommunity.TellKey(p, "scEncCallSays", "ui_denied", name, ScCommunity.LocArg(key));   // in the leader's own language
            ScVoiceRoutes.SayRefusal(npc, key, "the Driver role refused (round N35)", true);
        }

        /// <summary>
        /// Every ticker pass for a loaded member (host): a Driver role she may not have comes off (stationed, sent home, a
        /// stand-in, MemberDrivers off), except while she is still at the wheel of a moving trip (it comes off once she is out).
        /// Round RD1: and except a role one of SC's own drives gave her and still holds (ScResidentDrive.Holds - phase 0's
        /// sc drivetest now, phase 2's vehicle runs later): AtTheWheel alone would take it during NPCCore's pre-trip service, when
        /// she is out of the seat but still on the trip. The drive takes it off itself when it ends.
        /// </summary>
        public static void Keep(Member m, EntityAlive npc)
        {
            try
            {
                if (npc == null || npc.Buffs == null || npc.Buffs.GetCustomVar(ScRideWatch.DriverRoleCvar) < 0.5f) return;
                if (ScResidentDrive.Holds(npc.entityId)) return;                // round RD1: SC's own drive holds it
                if (Allows(npc, null) || AtTheWheel(npc, null)) return;
                ClearRole(npc, m != null ? m.Status.ToString() : "not one who drives");
            }
            catch (Exception e)
            {
                ScLog.Once("drivers-keep", e);
            }
        }

        /// <summary>Takes the Driver role off (synced to clients, then removed). why: for the log.</summary>
        internal static void ClearRole(EntityAlive npc, string why)
        {
            if (npc == null || npc.Buffs == null || !npc.Buffs.HasCustomVar(ScRideWatch.DriverRoleCvar)) return;
            bool had = npc.Buffs.GetCustomVar(ScRideWatch.DriverRoleCvar) >= 0.5f;
            ScCommunity.ClearSynced(npc, ScRideWatch.DriverRoleCvar);
            if (!had) return;
            stripped++;
            ScLog.Out(ScCommunity.DisplayName(npc) + " is no longer a Driver (" + why + ") - round N35");
        }

        // ------------------------------------------------------------------ D6: at the wheel ----

        /// <summary>0-XNPCCore's NPCSdcsCharacters.SdcsDriveRunner.IsDriving(EntityAlive) (internal): she is on a drive-on trip.</summary>
        public static bool Driving(EntityAlive npc)
        {
            try
            {
                if (!isDrivingTried)
                {
                    isDrivingTried = true;
                    Type t = typeof(AvatarSdcsNpcController).Assembly.GetType("NPCSdcsCharacters.SdcsDriveRunner");
                    MethodInfo m = t != null ? AccessTools.DeclaredMethod(t, "IsDriving", new[] { typeof(EntityAlive) }) : null;
                    isDriving = m != null && m.IsStatic && m.ReturnType == typeof(bool) ? m : null;
                    if (isDriving == null)
                        ScLog.Err("0-XNPCCore method NPCSdcsCharacters.SdcsDriveRunner.IsDriving(EntityAlive) not found - SurvivorCommunity's round N35"
                                  + " drive test falls back to \"her leader rides with her\" (0-XNPCCore update?)");
                }
                return npc != null && isDriving != null && (bool)isDriving.Invoke(null, new object[] { npc });
            }
            catch (Exception e)
            {
                ScLog.Once("drivers-isdriving", e);
                return false;
            }
        }

        /// <summary>
        /// She sits in a vehicle's seat 0 (the driver's) while her leader rides in it too or she is driving on (Driving). A pure
        /// read; leader: her leader (looked up when null).
        /// </summary>
        public static bool AtTheWheel(EntityAlive npc, EntityPlayer leader)
        {
            EntityVehicle v = npc != null ? npc.AttachedToEntity as EntityVehicle : null;
            if (v == null || v.FindAttachSlot(npc) != 0) return false;
            if (leader == null) leader = EntityUtilities.GetLeaderOrOwner(npc.entityId) as EntityPlayer;
            return (leader != null && leader.AttachedToEntity == v) || Driving(npc);
        }

        /// <summary>ScTicker, PendingStation: her stationing waits while she is at the wheel (AtTheWheel). Counted, logged once a drive.</summary>
        public static bool DefersStation(Member m, EntityAlive npc, EntityPlayer leader)
        {
            if (!AtTheWheel(npc, leader)) return false;
            deferred++;
            ScLog.OnceOut("drivers-defer-" + npc.entityId + "-" + (npc.AttachedToEntity != null ? npc.AttachedToEntity.entityId : -1),
                          (m != null ? m.Name : ScCommunity.DisplayName(npc)) + " is home but at the wheel - stationed once she is out of the driver's seat (round N35)");
            return true;
        }

        /// <summary>ScTicker's order repair: kept off a follower while she drives on (D6). Counted.</summary>
        public static bool KeepsOrder(EntityAlive npc)
        {
            if (!Driving(npc)) return false;
            repairKept++;
            return true;
        }

        // ------------------------------------------------------------------ the patch ----

        /// <summary>Voice Control 3.5.00's internal static void VCCommandRouter.MutateDriver(EntityAlive npc, bool on).</summary>
        public static MethodBase MutateDriverTarget()
        {
            Type t = ScJobs.RouterType;
            MethodInfo m = t != null ? AccessTools.DeclaredMethod(t, "MutateDriver", new[] { typeof(EntityAlive), typeof(bool) }) : null;
            return m != null && m.IsStatic && m.ReturnType == typeof(void) ? m : null;
        }

        /// <summary>The Driver role given to one of SC's people who may not have it: refused with her line (the role "off" always goes through).</summary>
        [HarmonyPatch]
        public static class Patch_DriverRole
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                try
                {
                    if (MutateDriverTarget() != null) return true;
                    if (Patches_VoiceControl.ChatType != null)
                        ScLog.Err("Voice Control method VCCommandRouter.MutateDriver(EntityAlive, bool) not found - SurvivorCommunity's round N35"
                                  + " Driver rule is off at the order (a role given is still taken off a resident each second) (Voice Control update?)");
                }
                catch (Exception e) { ScLog.Once("drivers-bind", e); }
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return MutateDriverTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(EntityAlive __0, bool __1)
            {
                try
                {
                    if (!__1 || __0 == null || Allows(__0, null)) return true;
                    refused++;
                    Patches_VoiceControl.Count("n35-driver-role-refused");
                    Tell(__0);
                    ScLog.Out(ScCommunity.DisplayName(__0) + " was given the Driver role - refused: " + (ScConfig.MemberDrivers ? "only a follower or an enlisted ally drives" : "MemberDrivers is off") + " (round N35)");
                    return false;
                }
                catch (Exception e)
                {
                    ScLog.Once("drivers-role", e);
                    return true;
                }
            }
        }

        /// <summary>The report line's part (sc xnpc).</summary>
        public static string Report()
        {
            return "Driver role refused " + refused + ", taken off " + stripped + ", stations deferred at the wheel " + deferred
                   + " (passes), order repairs kept off while driving " + repairKept + (ScConfig.MemberDrivers ? "" : " (MemberDrivers off)");
        }
    }
}
