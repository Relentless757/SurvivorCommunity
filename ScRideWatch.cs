// round vb1: new file - why a follower is hidden instead of seated in her leader's vehicle (a diagnostic only)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round VB1 (2026-12-04; the user's report: followers turn invisible instead of riding along, and come back when the
    /// player gets out). 0-XNPCCore seats a follower in her leader's vehicle: its prefix on SCore's SendOnMission(true) calls
    /// SdcsVehicleRide.TryBoard and lets SCore's hide run only when that fails, and its 1 s ride tick calls TryBoard too. A
    /// failed TryBoard logs nothing (only a voice-asked board says a line), so nothing in the log says why she was hidden.
    /// Nothing found in code makes it fail for an SC follower, so this round watches it, scoped to SC's bodies and quiet
    /// unless a ride is on:
    ///
    /// 1. TryBoard (a prefix records SC's copy of its gates, the postfix the result, a finalizer a throw): a refusal names
    ///    the first gate that failed with its values, once per body and ride and again when the gate changes; a success
    ///    says the seat.
    /// 2. Entity.AttachToEntity (vanilla): the asked seat, whether the vehicle already held her, the slot it returned (and a
    ///    throw, from a finalizer).
    /// 3. SendOnMission(true) on EntityAliveSDX and EntityAliveSDXV4 while her leader rides: who asked (the first frames of
    ///    the runtime stack, method names only), whether TryBoard ran inside it, what came of it, the Cloth still active.
    /// 4. Entity.Detach (vanilla) while a ride is watched: who took her off her seat (the same caller frames).
    /// 5. Each second (ScTicker.Relink, the host) her ride state when it changes: seated, seated but hidden, hidden, on
    ///    foot, with the gates now and what 0-XNPCCore's ride tick does with her.
    ///
    /// Every line starts "vehicle: "; a ride logs at most MaxLinesPerRide lines (the end line aside), a body outside a ride
    /// MaxLooseLines. Counters vb1-* in sc xnpc; sc vehicle [id|name] shows each follower now. Five Harmony targets
    /// (ModApi's ExpectedTargets). Changes nothing.
    /// </summary>
    public static class ScRideWatch
    {
        private const string OrderCvar = "SdcsVehicleOrder";
        private const string LootCvar = "SdcsLootMode";
        private const string DownedCvar = "SdcsDowned";
        /// <summary>SCore's dismiss buff: 0-XNPCCore's ride tick does not keep a dismissed follower hidden.</summary>
        private const string DismissBuff = "buffOrderDismiss";
        /// <summary>Round N35 (P9): 0-XNPCCore 3.5.00's Driver role on a survivor, and her leader's "who drives" choice (1: the survivors).</summary>
        internal const string DriverRoleCvar = "SdcsDriverRole";
        internal const string WhoDrivesCvar = "SdcsWhoDrives";
        /// <summary>0-XNPCCore's default board range (its VehicleBoardRange setting), used when its getter is not read.</summary>
        internal const float DefaultBoardRange = 30f;
        /// <summary>Lines one ride may log (the end line aside); then one line says the budget is spent.</summary>
        internal const int MaxLinesPerRide = 10;
        /// <summary>Lines one body may log outside a watched ride (an attach or a throw), until a new world.</summary>
        internal const int MaxLooseLines = 10;
        /// <summary>A member's ride not watched this long (she stopped following) starts over when she is watched again.</summary>
        private const float StaleSeconds = 10f;
        /// <summary>How often a hide ask may take a new stack trace to see whether its caller changed.</summary>
        private const float StackEverySeconds = 5f;
        private const int FramesShown = 5;

        // Watch's states (Ride.WatchState; 0 = not seen yet)
        private const int WsSeated = 1;
        private const int WsSeatedHidden = 2;
        private const int WsAttached = 3;
        private const int WsHidden = 4;
        private const int WsOnFoot = 5;

        // ------------------------------------------------------------------ 0-XNPCCore, bound by name ----

        private static bool bound;
        private static MethodInfo tryBoard;
        private static Func<float> boardRange;
        private static Func<EntityAlive, bool> downPending;
        private static Func<EntityAlive, bool> gunner;

        private static void Bind()
        {
            if (bound) return;
            bound = true;
            try
            {
                Assembly a = typeof(AvatarSdcsNpcController).Assembly;
                Type ride = a.GetType("SdcsVehicleRide", false);
                if (ride != null)
                {
                    MethodInfo m = AccessTools.DeclaredMethod(ride, "TryBoard", new[] { typeof(EntityAlive) });
                    if (m != null && m.IsStatic && m.ReturnType == typeof(bool)) tryBoard = m;
                    gunner = Pred(AccessTools.DeclaredMethod(ride, "RidesAsGunner", new[] { typeof(EntityAlive) }));
                }
                MethodInfo r = AccessTools.DeclaredPropertyGetter(typeof(AvatarSdcsNpcController), "VehicleBoardRangeMetres");
                if (r != null && r.IsStatic && r.ReturnType == typeof(float))
                    boardRange = (Func<float>)Delegate.CreateDelegate(typeof(Func<float>), r, false);
                Type down = a.GetType("SdcsDowned", false);
                if (down != null)
                    downPending = Pred(AccessTools.DeclaredMethod(down, "HasPending", new[] { typeof(EntityAlive) }));
            }
            catch (Exception e)
            {
                ScLog.Once("vb1-bind", e);
            }
        }

        private static Func<EntityAlive, bool> Pred(MethodInfo m)
        {
            if (m == null || !m.IsStatic || m.ReturnType != typeof(bool)) return null;
            return (Func<EntityAlive, bool>)Delegate.CreateDelegate(typeof(Func<EntityAlive, bool>), m, false);
        }

        /// <summary>0-XNPCCore's SdcsVehicleRide.TryBoard(EntityAlive): public static bool, found by name.</summary>
        public static MethodBase TryBoardTarget()
        {
            Bind();
            return tryBoard;
        }

        /// <summary>Vanilla Entity.AttachToEntity(Entity, int): EntityAlive's override calls it.</summary>
        public static MethodBase AttachTarget()
        {
            return AccessTools.DeclaredMethod(typeof(Entity), "AttachToEntity", new[] { typeof(Entity), typeof(int) });
        }

        /// <summary>SCore's EntityAliveSDX.SendOnMission(bool), declared there.</summary>
        public static MethodBase HideSdxTarget()
        {
            return AccessTools.DeclaredMethod(typeof(EntityAliveSDX), "SendOnMission", new[] { typeof(bool) });
        }

        /// <summary>SCore's EntityAliveSDXV4.SendOnMission(bool), declared there (V4 is no EntityAliveSDX).</summary>
        public static MethodBase HideV4Target()
        {
            return AccessTools.DeclaredMethod(typeof(EntityAliveSDXV4), "SendOnMission", new[] { typeof(bool) });
        }

        /// <summary>Vanilla Entity.Detach(): EntityAlive's override and SendDetach call it (SCore declares none).</summary>
        public static MethodBase DetachTarget()
        {
            return AccessTools.DeclaredMethod(typeof(Entity), "Detach", Type.EmptyTypes);
        }

        /// <summary>0-XNPCCore's board range in meters, and whether it was read (else the default is assumed).</summary>
        private static float BoardRange(out bool known)
        {
            Bind();
            known = false;
            if (boardRange == null) return DefaultBoardRange;
            try { float r = boardRange(); known = true; return r; }
            catch (Exception) { return DefaultBoardRange; }
        }

        private static bool DownPending(EntityAlive npc)
        {
            Bind();
            if (downPending == null) return false;
            try { return downPending(npc); }
            catch (Exception) { return false; }
        }

        /// <summary>Whether 0-XNPCCore seats her gunner-first (a back seat): her held item's first action is ranged.</summary>
        private static bool Gunner(EntityAlive npc)
        {
            Bind();
            if (gunner != null)
            {
                try { return gunner(npc); }
                catch (Exception) { }
            }
            if (npc == null || npc.inventory == null) return false;
            ItemStack st = npc.inventory.GetItemStack(npc.inventory.holdingItemIdx);
            ItemClass ic = st != null && !st.IsEmpty() ? st.itemValue.ItemClass : npc.inventory.holdingItem;
            return ic != null && ic.Actions != null && ic.Actions.Length != 0 && ic.Actions[0] is ItemActionRanged;
        }

        // ------------------------------------------------------------------ scope ----

        /// <summary>One of SC's bodies or members (type tests first: this runs for every attach and hide).</summary>
        internal static bool InScope(Entity e)
        {
            if (!(e is EntityAliveSDXV4) && !(e is EntityAliveSDX)) return false;
            return ScXnpc.IsBody(e) || Patches_VoiceControl.IsCommunityNpc((EntityAlive)e);
        }

        /// <summary>Her leader's vehicle, as 0-XNPCCore finds it (SCore's leader or owner, its AttachedToEntity).</summary>
        private static EntityVehicle LeaderVehicle(EntityAlive npc, out EntityAlive leader)
        {
            leader = npc != null ? EntityUtilities.GetLeaderOrOwner(npc.entityId) as EntityAlive : null;
            return leader != null ? leader.AttachedToEntity as EntityVehicle : null;
        }

        // ------------------------------------------------------------------ pure (the harness calls these) ----

        /// <summary>0-XNPCCore's VehicleRideRules.FreeSeat: gunner-first takes the first free seat from 2, then from 1.</summary>
        internal static int FreeSeat(bool[] occupied, bool preferBack)
        {
            if (occupied == null) return -1;
            if (preferBack)
                for (int i = 2; i < occupied.Length; i++) if (!occupied[i]) return i;
            for (int j = 1; j < occupied.Length; j++) if (!occupied[j]) return j;
            return -1;
        }

        /// <summary>
        /// SC's copy of TryBoard's gates in TryBoard's order: the key of the first that fails, "" when all pass (then the seat).
        /// Keys: rides, remote, dead, buffs, attached, downed, down-pending, no-vehicle, order, range, driver-seat, seat.
        /// </summary>
        internal static string FirstGate(bool rides, bool remote, bool dead, bool buffs, bool attached, bool downed,
                                         bool downPending, bool hasVehicle, int vehicleOrder, int scoreOrder, int lootMode,
                                         float distance, float range, bool[] occupied, bool gunnerFirst, out int seat)
        {
            return FirstGate(rides, remote, dead, buffs, attached, downed, downPending, hasVehicle, vehicleOrder, scoreOrder,
                             lootMode, distance, range, false, false, 0, occupied, gunnerFirst, out seat);
        }

        /// <summary>
        /// Round N35 (P9, the audit's H; 0-XNPCCore 3.5.00): FirstGate with TryBoard's Driver seat rule, between "range" and the
        /// seat - while her leader lets the survivors drive (SdcsWhoDrives &gt;= 0.5) a survivor with no Driver role
        /// (SdcsDriverRole &lt; 0.5) leaves the last free passenger seats to the leader's Drivers still waiting to board
        /// (VehicleRideRules.LeavesSeatForDriver: refused while the free seats are no more than the Drivers waiting; asked, she
        /// says "vehicle.noroom"). driversWaiting: SC's count of them (DriversWaiting, an estimate of 0-XNPCCore's own).
        /// </summary>
        internal static string FirstGate(bool rides, bool remote, bool dead, bool buffs, bool attached, bool downed,
                                         bool downPending, bool hasVehicle, int vehicleOrder, int scoreOrder, int lootMode,
                                         float distance, float range, bool driverRole, bool npcDrives, int driversWaiting,
                                         bool[] occupied, bool gunnerFirst, out int seat)
        {
            seat = -1;
            if (!rides) return "rides";
            if (remote) return "remote";
            if (dead) return "dead";
            if (!buffs) return "buffs";
            if (attached) return "attached";
            if (downed) return "downed";
            if (downPending) return "down-pending";
            if (!hasVehicle) return "no-vehicle";
            if (!WantsBoard(vehicleOrder, scoreOrder, lootMode)) return "order";
            if (!(distance <= range)) return "range";
            if (LeavesSeatForDriver(npcDrives, driverRole, FreeSeatCount(occupied), driversWaiting)) return "driver-seat";
            seat = FreeSeat(occupied, gunnerFirst);
            if (seat < 1) return "seat";
            return "";
        }

        /// <summary>Round N35 (P9): VehicleRideRules.FreeSeatCount - the free passenger seats (seat 0, the driver's, not counted).</summary>
        internal static int FreeSeatCount(bool[] occupied)
        {
            if (occupied == null) return 0;
            int n = 0;
            for (int i = 1; i < occupied.Length; i++) if (!occupied[i]) n++;
            return n;
        }

        /// <summary>Round N35 (P9): VehicleRideRules.LeavesSeatForDriver - a non-Driver leaves the last free seats to the Drivers waiting.</summary>
        internal static bool LeavesSeatForDriver(bool npcDrives, bool sheIsDriver, int freeSeats, int driversWaiting)
        {
            return npcDrives && !sheIsDriver && driversWaiting > 0 && freeSeats <= driversWaiting;
        }

        /// <summary>VehicleRideRules.WantsBoard + IsAutoBoard: not told out (2); asked (1, 3) or Follow with loot 0/1.</summary>
        internal static bool WantsBoard(int vehicleOrder, int scoreOrder, int lootMode)
        {
            if (vehicleOrder == 2) return false;
            if (vehicleOrder == 1 || vehicleOrder == 3) return true;
            return scoreOrder == (int)EntityUtilities.Orders.Follow && (lootMode == 0 || lootMode == 1);
        }

        /// <summary>
        /// 0-XNPCCore's ride tick (SdcsVehicleRide.Tick) for a body on no seat, before it calls TryBoard: "told-out" (vehicle
        /// order 2: it stops); "no-try" (not asked and not auto-boarding: Follow with loot mode 0 or 1); "drops-ask" (asked,
        /// 1 or 3, while not on Follow: it sets her vehicle order back to 0); "waits" (her leader is in no vehicle);
        /// "tries" (it calls TryBoard).
        /// </summary>
        internal static string TickGate(int vehicleOrder, int scoreOrder, int lootMode, bool hasVehicle)
        {
            if (vehicleOrder == 2) return "told-out";
            bool asked = vehicleOrder == 1 || vehicleOrder == 3;
            bool follow = scoreOrder == (int)EntityUtilities.Orders.Follow;
            bool auto = follow && (lootMode == 0 || lootMode == 1);
            if (!asked && !auto) return "no-try";
            if (asked && !follow) return "drops-ask";
            if (!hasVehicle) return "waits";
            return "tries";
        }

        /// <summary>
        /// VehicleRideRules.KeepHidden: the tick keeps a hidden follower hidden while her leader rides, she is on Follow or
        /// Loot, not dismissed and not told out (2). Loot, or Follow with loot mode 2 and up, is kept hidden but never boards.
        /// </summary>
        internal static bool KeepsHidden(bool followOrLoot, bool leaderInVehicle, bool hasLeader, bool dismissed, int vehicleOrder)
        {
            return hasLeader && !dismissed && followOrLoot && leaderInVehicle && vehicleOrder != 2;
        }

        /// <summary>What the ride tick does with her, for the log.</summary>
        internal static string TickText(string tickGate, bool keepsHidden)
        {
            string t;
            switch (tickGate)
            {
                case "told-out": t = "she was told out (vehicle order 2), so it does not seat her"; break;
                case "no-try": t = "it does not try (not asked, and not on Follow with loot mode 0 or 1)"; break;
                case "drops-ask": t = "it drops the ask (asked, but not on Follow: vehicle order back to 0)"; break;
                case "waits": t = "her leader is in no vehicle, so it waits"; break;
                case "tries": t = "it calls TryBoard each second"; break;
                default: t = tickGate; break;
            }
            return "ride tick: " + t + "; it keeps her hidden: " + YesNo(keepsHidden);
        }

        /// <summary>What a gate key means, for the log.</summary>
        internal static string GateText(string gate)
        {
            switch (gate)
            {
                case "rides": return "not a 0-XNPCCore rider (no AvatarSdcsNpcController), so it never seats her";
                case "remote": return "her body is remote here (0-XNPCCore seats her on the host)";
                case "dead": return "she is dead";
                case "buffs": return "she has no buffs yet";
                case "attached": return "she is already attached to something";
                case "downed": return "she is downed";
                case "down-pending": return "her downed state is pending";
                case "no-vehicle": return "her leader is in no vehicle";
                case "order": return "her orders do not board her (it boards on Follow with loot mode 0 or 1, or when asked)";
                case "range": return "she is farther from the vehicle than the board range";
                case "driver-seat": return "her leader lets the survivors drive and she has no Driver role: she leaves the last free seats to the Drivers waiting to board";
                case "seat": return "no free passenger seat (seat 0 is the driver's)";
                case "attach": return "every gate passed, but the attach did not seat her";
                case "": return "every gate passes";
                default: return gate;
            }
        }

        /// <summary>"2 seats: 0 Mara, 1 free" from the rider names per seat (null = free).</summary>
        internal static string SeatsText(string[] riders)
        {
            if (riders == null) return "no seats";
            var sb = new StringBuilder();
            sb.Append(riders.Length).Append(riders.Length == 1 ? " seat" : " seats");
            for (int i = 0; i < riders.Length; i++)
            {
                sb.Append(i == 0 ? ": " : ", ").Append(i).Append(' ').Append(riders[i] ?? "free");
            }
            return sb.ToString();
        }

        /// <summary>The gate inputs in one clause list.</summary>
        internal static string ValuesText(string seats, float distance, float range, bool rangeKnown, int vehicleOrder,
                                          string scoreOrder, int lootMode, bool rides, bool gunnerFirst)
        {
            return seats + "; " + M(distance) + " of " + M(range) + (rangeKnown ? "" : " (assumed)")
                   + "; vehicle order " + vehicleOrder + "; SCore order " + scoreOrder + "; loot mode " + lootMode
                   + "; rides " + YesNo(rides) + "; gunner (back seat first) " + YesNo(gunnerFirst);
        }

        /// <summary>
        /// Whether a body is hidden: SCore's onMission, a zero scale, a disabled entity, a model not visible, or every
        /// renderer under the model off.
        /// </summary>
        internal static bool IsHidden(bool onMission, bool scale0, bool enabled, bool visible, int renderers, int renderersOn)
        {
            return onMission || scale0 || !enabled || !visible || (renderers > 0 && renderersOn == 0);
        }

        internal static string HiddenFacts(bool onMission, bool scale0, bool enabled, bool visible, int renderers,
                                           int renderersOn)
        {
            return "onMission " + YesNo(onMission) + ", scale 0 " + YesNo(scale0) + ", enabled " + YesNo(enabled)
                   + ", model visible " + YesNo(visible) + ", renderers " + renderersOn + " of " + renderers + " on";
        }

        /// <summary>Watch's state from booleans: on her leader's vehicle (hidden or not), elsewhere, hidden, on foot.</summary>
        internal static int WatchStateOf(bool onLeaderVehicle, bool attachedElsewhere, bool hidden)
        {
            if (onLeaderVehicle) return hidden ? WsSeatedHidden : WsSeated;
            if (attachedElsewhere) return WsAttached;
            return hidden ? WsHidden : WsOnFoot;
        }

        /// <summary>Whether Watch logs a change: always, but plain seated only after seated but hidden.</summary>
        internal static bool WatchLogs(int was, int state)
        {
            return state != WsSeated || was == WsSeatedHidden;
        }

        /// <summary>Whether 0-XNPCCore's TryBoard ran inside a hide (its count moved), and how it ended.</summary>
        internal static string TriedText(int before, int after, string lastGate)
        {
            if (after <= before) return "TryBoard ran inside this hide: no";
            string how = lastGate == "seated" ? "seated" : "gate " + (string.IsNullOrEmpty(lastGate) ? "?" : lastGate);
            return "TryBoard ran inside this hide: yes (" + how + ")";
        }

        internal static string SeatedLine(string who, string vehicle, int seat, string from, string note)
        {
            return "vehicle: " + who + " seated on " + vehicle + " seat " + seat + " (" + from + ")" + note;
        }

        internal static string RefusedLine(string who, string vehicle, string gate, string from, string values, string after,
                                           string note)
        {
            return "vehicle: " + who + " not seated on " + vehicle + " - " + (gate.Length == 0 ? "?" : gate) + ": "
                   + GateText(gate) + " (" + from + ") | " + values + " | after: " + after + note;
        }

        internal static string HideLine(string who, string vehicle, string caller, string tried, string outcome, string cloth)
        {
            return "vehicle: " + who + " hide asked while her leader rides " + vehicle + " - by " + caller + "; " + tried + "; "
                   + outcome + "; " + cloth;
        }

        internal static string DetachLine(string who, string from, int seat, bool leaderStillRides, string caller)
        {
            return "vehicle: " + who + " taken off " + from + " seat " + seat + " (her leader still rides it: "
                   + YesNo(leaderStillRides) + ") - by " + caller;
        }

        internal static string ThrewLine(string who, string what, string type, string message)
        {
            return "vehicle: " + who + " - " + what + " threw " + type + ": " + message;
        }

        internal static string WatchLine(string who, string state, string vehicle, string leader, float distance, int tries,
                                         string gateNow)
        {
            return "vehicle: " + who + " is " + state + " while " + leader + " rides " + vehicle + ", " + M(distance) + " away; "
                   + (tries == 0 ? "0-XNPCCore has not tried to seat her this ride"
                                 : "0-XNPCCore tried to seat her " + Times(tries) + " this ride") + "; gates now: " + gateNow;
        }

        internal static string EndLine(string who, string vehicle, int seated, int tries, int hides, int attaches, int detaches)
        {
            return "vehicle: " + who + "'s ride on " + vehicle + " is over (her leader is out of it): seated " + Times(seated)
                   + ", tried " + Times(tries) + ", hide asks " + hides + ", attaches " + attaches + ", detaches " + detaches;
        }

        internal static string AttachLine(string who, string other, int asked, bool already, string before, int result)
        {
            return "vehicle: " + who + " attach to " + other + " asked seat " + asked + " -> "
                   + (result >= 0 ? "seat " + result : "refused (" + result + ")") + " (it held her already: " + YesNo(already)
                   + "; attached before: " + before + ")";
        }

        internal static string BudgetLine(string who, int max, bool ride)
        {
            return "vehicle: " + who + " - " + (ride ? "this ride's " + max + " log lines are spent"
                                                     : "her " + max + " log lines outside a ride are spent (until a new world)")
                   + "; sc vehicle shows her state";
        }

        internal static string ClothText(int all, int active, int activeUnderModel)
        {
            if (all == 0) return "cloth: none";
            return "cloth: " + all + " on the body, " + active + " active (" + activeUnderModel
                   + " under the model, which 0-XNPCCore's cloth hold covers)";
        }

        /// <summary>
        /// One stack frame as the log shows it: a Harmony replacement ("Owner.DMD&lt;Type::Method&gt;?n", the method a
        /// patch runs as) becomes "Type.Method (patched)"; no method is "?".
        /// </summary>
        internal static string Frame(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "?";
            int d = raw.IndexOf("DMD<", StringComparison.Ordinal);
            if (d < 0) return raw;
            int start = d + 4, depth = 1, j = start;
            for (; j < raw.Length; j++)
            {
                if (raw[j] == '<') depth++;
                else if (raw[j] == '>' && --depth == 0) break;
            }
            string inner = raw.Substring(start, j - start);
            int sep = inner.IndexOf("::", StringComparison.Ordinal);
            string name;
            if (sep >= 0)
            {
                string type = inner.Substring(0, sep);
                int dot = type.LastIndexOf('.');
                name = (dot >= 0 ? type.Substring(dot + 1) : type) + "." + inner.Substring(sep + 2);
            }
            else name = raw.Substring(0, d) + inner;   // "Owner." (or nothing) + the method
            return name + " (patched)";
        }

        /// <summary>Whether a frame is the patched method itself (its replacement, or an override that called it).</summary>
        private static bool IsSelf(string frame, string self)
        {
            if (string.IsNullOrEmpty(self) || frame == "?") return false;
            string n = frame.EndsWith(" (patched)", StringComparison.Ordinal) ? frame.Substring(0, frame.Length - 10) : frame;
            int dot = n.LastIndexOf('.');
            return (dot >= 0 ? n.Substring(dot + 1) : n) == self;
        }

        /// <summary>
        /// The caller frames of a stack (the nearest first, joined with " &lt; "): the leading frames that are the patched
        /// method self (Harmony's replacement of it, an override that called it; or one unknown frame in their place) are
        /// left out, every frame after them is kept - a patched caller as "Type.Method (patched)", one with no method as
        /// "?". At most max; "... (n more)" says frames were cut. "?" when none is left.
        /// </summary>
        internal static string Frames(IList<string> names, int max, string self)
        {
            if (names == null) return "?";
            int i = 0;
            bool skipped = false;
            while (i < names.Count && IsSelf(Frame(names[i]), self)) { i++; skipped = true; }
            if (!skipped && i < names.Count && Frame(names[i]) == "?") i++;
            var kept = new List<string>();
            int more = 0;
            for (; i < names.Count; i++)
            {
                if (kept.Count < max) kept.Add(Frame(names[i]));
                else more++;
            }
            if (kept.Count == 0) return "?";
            return string.Join(" < ", kept.ToArray()) + (more > 0 ? " < ... (" + more + " more)" : "");
        }

        private static string M(float m)
        {
            return m < 0f ? "? m" : m.ToString("0.0", CultureInfo.InvariantCulture) + " m";
        }

        private static string YesNo(bool b) { return b ? "yes" : "no"; }

        private static string Times(int n) { return n == 1 ? "once" : n + " times"; }

        // ------------------------------------------------------------------ live values ----

        private static string Who(EntityAlive npc)
        {
            return npc == null ? "?" : ScCommunity.DisplayName(npc) + " (" + npc.entityId + ")";
        }

        private static string Name(Entity e)
        {
            if (e == null) return "nothing";
            string n = null;
            EntityAlive ea = e as EntityAlive;
            if (ea != null) n = ea.EntityName;
            if (string.IsNullOrEmpty(n))
            {
                EntityClass ec;
                if (EntityClass.list != null && EntityClass.list.TryGetValue(e.entityClass, out ec) && ec != null)
                    n = ec.entityClassName;
            }
            return (string.IsNullOrEmpty(n) ? "entity" : n) + " (" + e.entityId + ")";
        }

        private static string OrderName(int o)
        {
            return ((EntityUtilities.Orders)o).ToString();
        }

        private static void Seats(EntityVehicle v, out bool[] occupied, out string[] riders)
        {
            occupied = null;
            riders = null;
            if (v == null) return;
            int n = v.GetAttachMaxCount();
            occupied = new bool[n];
            riders = new string[n];
            for (int i = 0; i < n; i++)
            {
                Entity a = v.GetAttached(i);
                occupied[i] = a != null;
                if (a == null) continue;
                EntityAlive ea = a as EntityAlive;
                riders[i] = ea != null && !string.IsNullOrEmpty(ea.EntityName) ? ea.EntityName : "entity " + a.entityId;
            }
        }

        /// <summary>A reused list for the renderer count (no garbage each second).</summary>
        private static readonly List<Renderer> rendererBuf = new List<Renderer>();

        /// <summary>A body's visibility facts, no strings: onMission, zero scale, enabled, model visible, renderers.</summary>
        private static void Look(EntityAlive npc, out bool onMission, out bool scale0, out bool enabled, out bool visible,
                                 out int renderers, out int renderersOn)
        {
            onMission = IsOnMission(npc);
            scale0 = npc.transform != null && npc.transform.localScale.sqrMagnitude < 0.0001f;
            enabled = npc.enabled;
            visible = npc.emodel == null || npc.emodel.visible;
            renderers = 0;
            renderersOn = 0;
            Transform model = npc.ModelTransform;
            if (model == null) return;
            rendererBuf.Clear();
            model.GetComponentsInChildren(true, rendererBuf);
            renderers = rendererBuf.Count;
            for (int i = 0; i < rendererBuf.Count; i++)
            {
                Renderer r = rendererBuf[i];
                if (r != null && r.enabled && r.gameObject.activeInHierarchy) renderersOn++;
            }
            rendererBuf.Clear();
        }

        private static bool HiddenNow(EntityAlive npc)
        {
            bool m, s, e, v;
            int all, on;
            Look(npc, out m, out s, out e, out v, out all, out on);
            return IsHidden(m, s, e, v, all, on);
        }

        /// <summary>Whether a body is hidden (IsHidden), and the facts.</summary>
        private static bool Hidden(EntityAlive npc, out string facts)
        {
            bool m, s, e, v;
            int all, on;
            Look(npc, out m, out s, out e, out v, out all, out on);
            facts = HiddenFacts(m, s, e, v, all, on);
            return IsHidden(m, s, e, v, all, on);
        }

        private static bool IsOnMission(EntityAlive npc)
        {
            EntityAliveSDXV4 v4 = npc as EntityAliveSDXV4;
            if (v4 != null) return v4.IsOnMission();
            EntityAliveSDX sdx = npc as EntityAliveSDX;
            return sdx != null && sdx.IsOnMission();
        }

        /// <summary>The Cloth components on the body: all, active, active under the model transform.</summary>
        private static string Cloth(EntityAlive npc)
        {
            try
            {
                if (npc == null || npc.transform == null) return "cloth: ?";
                UnityEngine.Cloth[] cs = npc.transform.GetComponentsInChildren<UnityEngine.Cloth>(true);
                Transform model = npc.ModelTransform;
                int active = 0, under = 0;
                for (int i = 0; i < cs.Length; i++)
                {
                    UnityEngine.Cloth c = cs[i];
                    if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue;
                    active++;
                    if (model != null && c.transform.IsChildOf(model)) under++;
                }
                return ClothText(cs.Length, active, under);
            }
            catch (Exception e)
            {
                ScLog.Once("vb1-cloth", e);
                return "cloth: ?";
            }
        }

        /// <summary>A probe of TryBoard's gates on a body now (SC's copy; 0-XNPCCore's own result is the word).</summary>
        public sealed class Probe
        {
            public int Id;
            public string Who = "?";
            public string Vehicle = "?";
            public int VehicleId = -1;
            public string Gate = "";
            public int Seat = -1;
            public string Values = "";
            public string Tick = "";
            public string From = "";
        }

        /// <summary>"all pass (seat n)" or "gate: text", then the values, then what the ride tick does.</summary>
        private static string GateNow(Probe p)
        {
            return (p.Gate.Length == 0 ? "all pass (seat " + p.Seat + ")" : p.Gate + ": " + GateText(p.Gate)) + " | " + p.Values
                   + " | " + p.Tick;
        }

        internal static Probe Evaluate(EntityAlive npc, EntityVehicle v)
        {
            var p = new Probe { Id = npc.entityId, Who = Who(npc), Vehicle = Name(v), VehicleId = v != null ? v.entityId : -1 };
            bool rides = npc.emodel != null && npc.emodel.avatarController is AvatarSdcsNpcController;
            bool buffs = npc.Buffs != null;
            bool downed = buffs && npc.Buffs.GetCustomVar(DownedCvar) != 0f;
            int vOrder = buffs ? (int)npc.Buffs.GetCustomVar(OrderCvar) : 0;
            int sOrder = (int)EntityUtilities.GetCurrentOrder(npc.entityId);
            int loot = buffs ? (int)npc.Buffs.GetCustomVar(LootCvar) : 0;
            bool dismissed = buffs && npc.Buffs.HasBuff(DismissBuff);
            float dist = v != null ? Vector3.Distance(npc.position, v.position) : -1f;
            bool known;
            float range = BoardRange(out known);
            bool[] occ;
            string[] riders;
            Seats(v, out occ, out riders);
            bool gun = Gunner(npc);
            // round N35 (P9, the audit's H): the Driver seat rule's three facts
            bool driverRole = buffs && npc.Buffs.GetCustomVar(DriverRoleCvar) >= 0.5f;
            EntityAlive leaderNow = EntityUtilities.GetLeaderOrOwner(npc.entityId) as EntityAlive;
            bool npcDrives = leaderNow is EntityPlayer && leaderNow.Buffs != null && leaderNow.Buffs.GetCustomVar(WhoDrivesCvar) >= 0.5f;
            int waiting = npcDrives && !driverRole ? DriversWaiting(npc, leaderNow, v, range) : 0;
            int seat;
            p.Gate = FirstGate(rides, npc.isEntityRemote, npc.IsDead(), buffs, npc.AttachedToEntity != null, downed,
                               DownPending(npc), v != null, vOrder, sOrder, loot, dist, range, driverRole, npcDrives, waiting, occ, gun,
                               out seat);
            p.Seat = seat;
            p.Values = ValuesText(SeatsText(riders), dist, range, known, vOrder, OrderName(sOrder), loot, rides, gun)
                       + "; Driver role " + YesNo(driverRole) + "; survivors drive " + YesNo(npcDrives)
                       + (npcDrives && !driverRole ? "; Drivers waiting " + waiting : "");
            if (p.Gate == "attached") p.Values += "; attached to " + Name(npc.AttachedToEntity);
            bool followOrLoot = sOrder == (int)EntityUtilities.Orders.Follow || sOrder == (int)EntityUtilities.Orders.Loot;
            p.Tick = TickText(TickGate(vOrder, sOrder, loot, v != null), KeepsHidden(followOrLoot, v != null, v != null, dismissed,
                                                                                     vOrder));
            return p;
        }

        /// <summary>
        /// Round N35 (P9, the audit's H): SC's estimate of 0-XNPCCore's DriversWaitingToBoard (private) for the probe - the
        /// leader's other living followers with the Driver role, on no seat and within the board range of this vehicle. 0-XNPCCore
        /// also counts a Driver seated in another vehicle who would switch to this one, and runs her whole board gate; the log
        /// line is a diagnosis, 0-XNPCCore's own refusal the word.
        /// </summary>
        private static int DriversWaiting(EntityAlive npc, EntityAlive leader, EntityVehicle v, float range)
        {
            if (npc == null || leader == null || v == null || npc.world == null) return 0;
            int n = 0;
            List<Entity> list = npc.world.Entities.list;
            for (int i = 0; i < list.Count; i++)
            {
                EntityAlive e = list[i] as EntityAlive;
                if (e == null || e.entityId == npc.entityId || e.IsDead() || e.Buffs == null || e.AttachedToEntity != null) continue;
                if (e.Buffs.GetCustomVar(DriverRoleCvar) < 0.5f) continue;
                EntityAlive l = EntityUtilities.GetLeaderOrOwner(e.entityId) as EntityAlive;
                if (l == null || l.entityId != leader.entityId) continue;
                if (Vector3.Distance(e.position, v.position) <= range) n++;
            }
            return n;
        }

        // ------------------------------------------------------------------ rides ----

        internal sealed class Ride
        {
            public int VehicleId;
            public string Vehicle = "";
            public int TryBoards, Refused, Seated, Hides, Attaches, Detaches, Lines;
            public string LastGate;
            public int WatchState;
            public int WatchOther = -1;
            public float WatchedAt = -1f;
            public string HideCaller;
            public float StackAt = -100f;
            public bool BudgetSaid;
        }

        private static readonly Dictionary<int, Ride> rides = new Dictionary<int, Ride>();
        private static readonly Dictionary<int, string> lastLine = new Dictionary<int, string>();
        private static readonly Dictionary<int, string> lastAttach = new Dictionary<int, string>();
        private static readonly Dictionary<int, int> looseLines = new Dictionary<int, int>();
        private static int hideId = -1;
        private static int hideFrame = -1;

        /// <summary>
        /// Her ride on this vehicle: kept while the vehicle is the same (a body no member watch ends gets no fresh record, stack
        /// and lines every few seconds); a new record for another vehicle. A member's ride ends in Watch.
        /// </summary>
        private static Ride RideFor(EntityAlive npc, EntityVehicle v)
        {
            Ride r;
            if (!rides.TryGetValue(npc.entityId, out r) || r.VehicleId != v.entityId)
            {
                r = new Ride { VehicleId = v.entityId, Vehicle = Name(v) };
                rides[npc.entityId] = r;
            }
            return r;
        }

        /// <summary>A line into the log; vb1-line counts the lines written.</summary>
        private static void Out(string line)
        {
            Patches_Xnpc.Count("vb1-line");
            ScLog.Out(line);
        }

        /// <summary>
        /// One line within the ride's budget, or with no ride within the body's own (MaxLooseLines); kept as her last line
        /// for sc vehicle either way.
        /// </summary>
        private static void Emit(EntityAlive npc, Ride r, string line)
        {
            lastLine[npc.entityId] = line;
            if (r != null)
            {
                if (r.Lines < MaxLinesPerRide)
                {
                    r.Lines++;
                    Out(line);
                }
                else if (!r.BudgetSaid)
                {
                    r.BudgetSaid = true;
                    Out(BudgetLine(Who(npc), MaxLinesPerRide, true));
                }
                return;
            }
            int n;
            looseLines.TryGetValue(npc.entityId, out n);
            if (n > MaxLooseLines) return;
            looseLines[npc.entityId] = n + 1;
            Out(n < MaxLooseLines ? line : BudgetLine(Who(npc), MaxLooseLines, false));
        }

        private static void EndRide(EntityAlive npc, Ride r)
        {
            rides.Remove(npc.entityId);
            Patches_Xnpc.Count("vb1-ride-end");
            if (r.Lines == 0) return;
            string line = EndLine(Who(npc), r.Vehicle, r.Seated, r.TryBoards, r.Hides, r.Attaches, r.Detaches);
            lastLine[npc.entityId] = line;
            Out(line);
        }

        /// <summary>
        /// Each second from ScTicker.Relink (the host) for a Following or PendingStation member with a body: her ride state
        /// when it changes. Only on Follow or Loot, a board asked by voice (vehicle order 1 or 3), or a ride already watched.
        /// The state comes from booleans first; the facts, the Cloth and the gates are read only when it changed.
        /// </summary>
        public static void Watch(Member m, EntityAlive npc)
        {
            try
            {
                if (m == null || npc == null || npc.isEntityRemote || npc.Buffs == null || !InScope(npc)) return;
                Ride r;
                rides.TryGetValue(npc.entityId, out r);
                float now = Time.time;
                if (r != null && r.WatchedAt >= 0f && now - r.WatchedAt > StaleSeconds)
                {
                    rides.Remove(npc.entityId);   // not watched for a while (she was not following): her next ride starts fresh
                    r = null;
                }
                EntityAlive leader;
                EntityVehicle v = LeaderVehicle(npc, out leader);
                if (v == null)
                {
                    if (r != null) EndRide(npc, r);
                    return;
                }
                if (r == null)
                {
                    EntityUtilities.Orders o;
                    int asked = (int)npc.Buffs.GetCustomVar(OrderCvar);
                    if (!(ScOrders.TryCurrent(npc, out o) && ScOrders.WithLeader(o)) && asked != 1 && asked != 3) return;
                }
                r = RideFor(npc, v);
                r.WatchedAt = now;
                Entity att = npc.AttachedToEntity;
                bool hidden = HiddenNow(npc);
                int st = WatchStateOf(att == v, att != null, hidden);
                int other = st == WsAttached ? att.entityId : -1;
                if (st == r.WatchState && other == r.WatchOther) return;
                int was = r.WatchState;
                r.WatchState = st;
                r.WatchOther = other;
                if (!WatchLogs(was, st)) return;   // plain seated: the TryBoard line says it
                string facts;
                Hidden(npc, out facts);
                string state;
                string counter;
                switch (st)
                {
                    case WsSeatedHidden:
                        state = "seated but hidden (" + facts + "; " + Cloth(npc) + ")";
                        counter = "vb1-watch-seated-hidden";
                        break;
                    case WsSeated:
                        state = "seated and visible again (" + facts + ")";
                        counter = "vb1-watch-seated-visible";
                        break;
                    case WsAttached:
                        state = "attached to " + Name(att);
                        counter = "vb1-watch-other";
                        break;
                    case WsHidden:
                        state = "hidden (" + facts + "; " + Cloth(npc) + ")";
                        counter = "vb1-watch-hidden";
                        break;
                    default:
                        state = "on foot";
                        counter = "vb1-watch-on-foot";
                        break;
                }
                Patches_Xnpc.Count(counter);
                Probe p = Evaluate(npc, v);
                Emit(npc, r, WatchLine(Who(npc), state, r.Vehicle, Name(leader), Vector3.Distance(npc.position, v.position),
                                       r.TryBoards, GateNow(p)));
            }
            catch (Exception e)
            {
                ScLog.Once("vb1-watch", e);
            }
        }

        /// <summary>A throw seen by a finalizer: one line for an SC body (it never throws: Harmony would rethrow it).</summary>
        private static void Threw(Entity e, string what, Exception ex, string counter)
        {
            try
            {
                if (!InScope(e)) return;
                EntityAlive npc = (EntityAlive)e;
                Patches_Xnpc.Count(counter);
                Ride r;
                rides.TryGetValue(npc.entityId, out r);
                Emit(npc, r, ThrewLine(Who(npc), what, ex.GetType().Name, ex.Message));
            }
            catch (Exception x)
            {
                ScLog.Once("vb1-threw", x);
            }
        }

        // ------------------------------------------------------------------ patches ----

        /// <summary>1. TryBoard: SC's copy of the gates before, 0-XNPCCore's result after, a throw in a finalizer.</summary>
        [HarmonyPatch]
        public static class Patch_TryBoard
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                if (TryBoardTarget() != null) return true;
                ScLog.Err("0-XNPCCore's SdcsVehicleRide.TryBoard(EntityAlive) not found - the vehicle boarding diagnostic"
                          + " (round VB1) cannot say why a follower is not seated");
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return TryBoardTarget(); }

            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            public static void Prefix(EntityAlive __0, out Probe __state)
            {
                __state = null;
                try
                {
                    if (!InScope(__0)) return;
                    EntityAlive leader;
                    EntityVehicle v = LeaderVehicle(__0, out leader);
                    if (v == null) return;
                    __state = Evaluate(__0, v);
                    __state.From = hideId == __0.entityId && hideFrame == Time.frameCount ? "called by the hide"
                                   : "called by 0-XNPCCore's ride tick";
                }
                catch (Exception e)
                {
                    ScLog.Once("vb1-tryboard-pre", e);
                }
            }

            [HarmonyPostfix]
            public static void Postfix(bool __result, EntityAlive __0, Probe __state)
            {
                try
                {
                    if (__state == null || __0 == null) return;
                    EntityAlive leader;
                    EntityVehicle v = LeaderVehicle(__0, out leader);
                    if (v == null || v.entityId != __state.VehicleId)
                    {
                        // the vehicle changed under the call: judge against the one probed
                        v = GameManager.Instance != null && GameManager.Instance.World != null
                            ? GameManager.Instance.World.GetEntity(__state.VehicleId) as EntityVehicle : null;
                        if (v == null) return;
                    }
                    Ride r = RideFor(__0, v);
                    r.TryBoards++;
                    Patches_Xnpc.Count("vb1-tryboard");
                    if (__result)
                    {
                        r.Seated++;
                        Patches_Xnpc.Count("vb1-seated");
                        if (r.LastGate == "seated") return;
                        r.LastGate = "seated";
                        int slot = v.FindAttachSlot(__0);
                        string note = __state.Gate.Length == 0 ? ""
                                      : " - SC's copy of the gates said '" + __state.Gate + "' (0-XNPCCore's rules changed?)";
                        Emit(__0, r, SeatedLine(__state.Who, __state.Vehicle, slot, __state.From, note));
                        return;
                    }
                    r.Refused++;
                    string gate = __state.Gate.Length == 0 ? "attach" : __state.Gate;
                    Patches_Xnpc.Count("vb1-refused");
                    Patches_Xnpc.Count("vb1-gate-" + gate);
                    if (r.LastGate == gate) return;
                    r.LastGate = gate;
                    Entity att = __0.AttachedToEntity;
                    string after = "attached to " + Name(att) + ", slot " + (att != null ? att.FindAttachSlot(__0) : -1)
                                   + (gate == "attach" ? " (asked seat " + __state.Seat + ")" : "");
                    Emit(__0, r, RefusedLine(__state.Who, __state.Vehicle, gate, __state.From, __state.Values, after, ""));
                }
                catch (Exception e)
                {
                    ScLog.Once("vb1-tryboard-post", e);
                }
            }

            /// <summary>A throw inside TryBoard (or a patch on it) leaves a line; void: Harmony rethrows it unchanged.</summary>
            [HarmonyFinalizer]
            public static void Finalizer(Exception __exception, EntityAlive __0)
            {
                if (__exception == null) return;
                Threw(__0, "0-XNPCCore's TryBoard", __exception, "vb1-tryboard-threw");
            }
        }

        /// <summary>The attach probe's before-state.</summary>
        public sealed class AttachProbe
        {
            public int Asked;
            public bool Already;
            public string Before = "";
        }

        /// <summary>2. Vanilla Entity.AttachToEntity for SC's bodies: the asked seat, the returned one, a throw.</summary>
        [HarmonyPatch]
        public static class Patch_Attach
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                if (AttachTarget() != null) return true;
                ScLog.Err("Entity.AttachToEntity(Entity, int) not found (a game update?) - the vehicle boarding diagnostic"
                          + " (round VB1) cannot see a seat attach");
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return AttachTarget(); }

            /// <summary>__0 the entity to attach to (vanilla's _other), __1 the asked slot.</summary>
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            public static void Prefix(Entity __instance, Entity __0, int __1, out AttachProbe __state)
            {
                __state = null;
                try
                {
                    if (!InScope(__instance) || __0 == null) return;
                    __state = new AttachProbe { Asked = __1, Already = __0.IsAttached(__instance),
                                                Before = Name(__instance.AttachedToEntity) };
                }
                catch (Exception e)
                {
                    ScLog.Once("vb1-attach-pre", e);
                }
            }

            [HarmonyPostfix]
            public static void Postfix(Entity __instance, Entity __0, int __result, AttachProbe __state)
            {
                try
                {
                    if (__state == null) return;
                    EntityAlive npc = (EntityAlive)__instance;
                    Patches_Xnpc.Count("vb1-attach");
                    if (__result < 0) Patches_Xnpc.Count("vb1-attach-failed");
                    // her leader's vehicle: the ride (made here when the attach comes first), else whatever ride she has
                    Ride r = null;
                    EntityVehicle ev = __0 as EntityVehicle;
                    EntityAlive leader;
                    if (ev != null && LeaderVehicle(npc, out leader) == ev) r = RideFor(npc, ev);
                    else rides.TryGetValue(npc.entityId, out r);
                    if (r != null && r.VehicleId == __0.entityId) r.Attaches++;
                    string key = __0.entityId + "/" + __state.Asked + "/" + __result;
                    string was;
                    if (lastAttach.TryGetValue(npc.entityId, out was) && was == key) return;
                    lastAttach[npc.entityId] = key;
                    Emit(npc, r, AttachLine(Who(npc), Name(__0), __state.Asked, __state.Already, __state.Before, __result));
                }
                catch (Exception e)
                {
                    ScLog.Once("vb1-attach-post", e);
                }
            }

            /// <summary>A throw inside the attach leaves a line for an SC body; void, so Harmony rethrows it unchanged.</summary>
            [HarmonyFinalizer]
            public static void Finalizer(Exception __exception, Entity __instance)
            {
                if (__exception == null) return;
                Threw(__instance, "the seat attach", __exception, "vb1-attach-threw");
            }
        }

        /// <summary>The hide probe, made only when a hide line will be written: ride, caller, TryBoard's count before.</summary>
        public sealed class HideProbe
        {
            internal Ride RideRef;
            internal string Vehicle = "";
            internal string Caller;
            internal int TriesBefore;
        }

        private static void HidePrefix(EntityAlive npc, bool send, out HideProbe st)
        {
            st = null;
            try
            {
                if (!send || !InScope(npc) || npc.isEntityRemote) return;
                EntityAlive leader;
                EntityVehicle v = LeaderVehicle(npc, out leader);
                if (v == null) return;
                Ride r = RideFor(npc, v);
                r.Hides++;
                Patches_Xnpc.Count("vb1-hide-asked");
                hideId = npc.entityId;
                hideFrame = Time.frameCount;
                float now = Time.time;
                if (r.HideCaller != null && now - r.StackAt < StackEverySeconds) return;
                r.StackAt = now;
                string caller = Frames(CallerNames(), FramesShown, "SendOnMission");
                if (caller == r.HideCaller) return;   // the same caller: no line, so no probe
                st = new HideProbe { RideRef = r, Vehicle = r.Vehicle, Caller = caller, TriesBefore = r.TryBoards };
            }
            catch (Exception e)
            {
                ScLog.Once("vb1-hide-pre", e);
            }
        }

        private static void HidePostfix(EntityAlive npc, bool send, HideProbe st)
        {
            try
            {
                if (send && npc != null && hideId == npc.entityId)
                {
                    hideId = -1;
                    hideFrame = -1;
                    if (HiddenNow(npc)) Patches_Xnpc.Count("vb1-hide-hidden");
                }
                if (st == null) return;
                Ride r = st.RideRef;
                r.HideCaller = st.Caller;
                string facts;
                bool hidden = Hidden(npc, out facts);
                string outcome = npc.AttachedToEntity != null ? "not hidden: attached to " + Name(npc.AttachedToEntity)
                                 : (hidden ? "hidden" : "not hidden") + " (" + facts + ")";
                Emit(npc, r, HideLine(Who(npc), st.Vehicle, st.Caller, TriedText(st.TriesBefore, r.TryBoards, r.LastGate),
                                      outcome, Cloth(npc)));
            }
            catch (Exception e)
            {
                ScLog.Once("vb1-hide-post", e);
            }
        }

        /// <summary>
        /// The runtime stack's method names (Type.Method; a Harmony replacement keeps its "DMD&lt;...&gt;" name for Frames),
        /// null for a frame with no method; this class's own frames left out. Runtime info only.
        /// </summary>
        private static List<string> CallerNames()
        {
            var names = new List<string>();
            System.Diagnostics.StackFrame[] fs = new System.Diagnostics.StackTrace(1, false).GetFrames();
            if (fs == null) return names;
            for (int i = 0; i < fs.Length; i++)
            {
                MethodBase mb = fs[i] != null ? fs[i].GetMethod() : null;
                if (mb == null)
                {
                    names.Add(null);
                    continue;
                }
                Type t = mb.DeclaringType;
                if (t == typeof(ScRideWatch) || (t != null && t.DeclaringType == typeof(ScRideWatch))) continue;
                names.Add(t != null ? t.Name + "." + mb.Name : mb.Name);
            }
            return names;
        }

        /// <summary>3. SCore's hide on an EntityAliveSDX.</summary>
        [HarmonyPatch]
        public static class Patch_HideSdx
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                if (HideSdxTarget() != null) return true;
                ScLog.Err("EntityAliveSDX.SendOnMission(bool) not found (an SCore update?) - the vehicle boarding diagnostic"
                          + " (round VB1) cannot see who hides a follower");
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return HideSdxTarget(); }

            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            public static void Prefix(EntityAlive __instance, bool __0, out HideProbe __state)
            {
                HidePrefix(__instance, __0, out __state);
            }

            [HarmonyPostfix]
            public static void Postfix(EntityAlive __instance, bool __0, HideProbe __state)
            {
                HidePostfix(__instance, __0, __state);
            }
        }

        /// <summary>3. SCore's hide on an EntityAliveSDXV4 (SC's bodies).</summary>
        [HarmonyPatch]
        public static class Patch_HideV4
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                if (HideV4Target() != null) return true;
                ScLog.Err("EntityAliveSDXV4.SendOnMission(bool) not found (an SCore update?) - the vehicle boarding diagnostic"
                          + " (round VB1) cannot see who hides a follower");
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return HideV4Target(); }

            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            public static void Prefix(EntityAlive __instance, bool __0, out HideProbe __state)
            {
                HidePrefix(__instance, __0, out __state);
            }

            [HarmonyPostfix]
            public static void Postfix(EntityAlive __instance, bool __0, HideProbe __state)
            {
                HidePostfix(__instance, __0, __state);
            }
        }

        /// <summary>4. Vanilla Entity.Detach for an SC body with a watched ride: who took her off her seat (log only).</summary>
        [HarmonyPatch]
        public static class Patch_Detach
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                if (DetachTarget() != null) return true;
                ScLog.Err("Entity.Detach() not found (a game update?) - the vehicle boarding diagnostic (round VB1) cannot see"
                          + " who takes a follower off her seat");
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return DetachTarget(); }

            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            public static void Prefix(Entity __instance)
            {
                try
                {
                    if (!(__instance is EntityAliveSDXV4) && !(__instance is EntityAliveSDX)) return;
                    Ride r;
                    if (!rides.TryGetValue(__instance.entityId, out r) || !InScope(__instance)) return;
                    Entity from = __instance.AttachedToEntity;
                    if (from == null) return;
                    EntityAlive npc = (EntityAlive)__instance;
                    r.Detaches++;
                    Patches_Xnpc.Count("vb1-detach");
                    EntityAlive leader;
                    bool still = LeaderVehicle(npc, out leader) == from;
                    Emit(npc, r, DetachLine(Who(npc), Name(from), from.FindAttachSlot(npc), still,
                                            Frames(CallerNames(), FramesShown, "Detach")));
                }
                catch (Exception e)
                {
                    ScLog.Once("vb1-detach", e);
                }
            }
        }

        // ------------------------------------------------------------------ console ----

        /// <summary>sc vehicle [id|name]: each follower's ride state now (or the named member's).</summary>
        public static void ConsoleCmd(List<string> p, Action<string> output)
        {
            ScConfig.EnsureParsed();
            if (!ScRegistry.Loaded) { output("[SC] the registry is not loaded"); return; }
            bool known;
            float range = BoardRange(out known);
            output("[SC] vehicle boarding (round VB1): TryBoard " + (TryBoardTarget() != null ? "found" : "NOT found")
                   + ", board range " + M(range) + (known ? "" : " (assumed)") + ", counters: "
                   + Patches_Xnpc.ReportPrefix("vb1-"));
            Member one = null;
            if (p.Count > 1)
            {
                one = FindMember(p[1]);
                if (one == null) { output("[SC] no member '" + p[1] + "' - sc vehicle [id|name]"); return; }
            }
            int shown = 0;
            foreach (Member m in ScRegistry.Members.Values)
            {
                bool follows = m.Status == MemberStatus.Following || m.Status == MemberStatus.PendingStation;
                if (one != null ? m != one : !follows) continue;
                output("[SC] " + StateLine(m));
                shown++;
            }
            if (shown == 0) output("[SC] no member is following anyone");
        }

        private static Member FindMember(string key)
        {
            int id;
            if (int.TryParse(key, out id)) return ScRegistry.GetMember(id);
            foreach (var m in ScRegistry.Members.Values)
                if (m.Name != null && m.Name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0) return m;
            return null;
        }

        private static string StateLine(Member m)
        {
            try
            {
                EntityAlive npc = ScCommunity.FindNpc(m.Id);
                if (npc == null || npc.IsDead()) return m.Name + " (" + m.Id + "): not loaded";
                var sb = new StringBuilder();
                sb.Append(Who(npc)).Append(", ").Append(m.Status);
                if (npc.isEntityRemote) sb.Append(" (remote here: 0-XNPCCore seats her on the host)");
                if (!InScope(npc)) sb.Append(" (not an SC body: not watched)");
                EntityAlive leader;
                EntityVehicle v = LeaderVehicle(npc, out leader);
                sb.Append("; leader ").Append(leader != null ? Name(leader) : "none");
                string facts;
                bool hidden = Hidden(npc, out facts);
                sb.Append("; attached to ").Append(Name(npc.AttachedToEntity)).Append("; hidden ").Append(YesNo(hidden))
                  .Append(" (").Append(facts).Append(")");
                if (hidden) sb.Append("; ").Append(Cloth(npc));
                if (v == null) sb.Append("; her leader is in no vehicle");
                else
                {
                    Probe pr = Evaluate(npc, v);
                    sb.Append("; in ").Append(pr.Vehicle).Append("; gates now (TryBoard's): ").Append(GateNow(pr));
                }
                Ride r;
                if (rides.TryGetValue(npc.entityId, out r))
                    sb.Append("; this ride: tried ").Append(r.TryBoards).Append(", refused ").Append(r.Refused).Append(", seated ")
                      .Append(r.Seated).Append(", hide asks ").Append(r.Hides).Append(", attaches ").Append(r.Attaches)
                      .Append(", detaches ").Append(r.Detaches);
                string last;
                if (lastLine.TryGetValue(npc.entityId, out last)) sb.Append("; last: ").Append(last);
                return sb.ToString();
            }
            catch (Exception e)
            {
                return m.Name + " (" + m.Id + "): error " + e.Message;
            }
        }

        /// <summary>A new world: no rides, lines, budgets or markers carried over.</summary>
        public static void Reset()
        {
            rides.Clear();
            lastLine.Clear();
            lastAttach.Clear();
            looseLines.Clear();
            hideId = -1;
            hideFrame = -1;
        }
    }
}
