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
    /// 1. TryBoard (a prefix records SC's copy of its gates, the postfix the result): a refusal names the first gate that
    ///    failed with its values, once per body and ride and again when the gate changes; a success says the seat.
    /// 2. Entity.AttachToEntity (vanilla): the asked seat, whether the vehicle already held her, the slot it returned.
    /// 3. SendOnMission(true) on EntityAliveSDX and EntityAliveSDXV4 while her leader rides: who asked (the first frames of
    ///    the runtime stack, method names only), what came of it, and the Cloth components still active on her.
    /// 4. Each second (ScTicker.Relink, the host) her ride state when it changes: seated, hidden, on foot, with the gates now.
    ///
    /// Every line starts "vehicle: " and a ride logs at most MaxLinesPerRide lines (the end line aside). Counters vb1-* in sc
    /// xnpc; sc vehicle [id|name] shows each follower now. Four Harmony targets (ModApi's ExpectedTargets). Changes nothing.
    /// </summary>
    public static class ScRideWatch
    {
        private const string OrderCvar = "SdcsVehicleOrder";
        private const string LootCvar = "SdcsLootMode";
        private const string DownedCvar = "SdcsDowned";
        /// <summary>0-XNPCCore's default board range (its VehicleBoardRange setting), used when its getter is not read.</summary>
        internal const float DefaultBoardRange = 30f;
        /// <summary>Lines one ride may log (the end line aside); then one line says the budget is spent.</summary>
        internal const int MaxLinesPerRide = 10;
        /// <summary>A ride record not touched for this long is a new ride.</summary>
        private const float StaleSeconds = 10f;
        /// <summary>How often a hide ask may take a new stack trace to see whether its caller changed.</summary>
        private const float StackEverySeconds = 5f;
        private const int FramesShown = 5;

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
        /// Keys: rides, remote, dead, buffs, attached, downed, down-pending, no-vehicle, order, range, seat.
        /// </summary>
        internal static string FirstGate(bool rides, bool remote, bool dead, bool buffs, bool attached, bool downed,
                                         bool downPending, bool hasVehicle, int vehicleOrder, int scoreOrder, int lootMode,
                                         float distance, float range, bool[] occupied, bool gunnerFirst, out int seat)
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
            seat = FreeSeat(occupied, gunnerFirst);
            if (seat < 1) return "seat";
            return "";
        }

        /// <summary>VehicleRideRules.WantsBoard + IsAutoBoard: not told out (2); asked (1, 3) or Follow with loot 0/1.</summary>
        internal static bool WantsBoard(int vehicleOrder, int scoreOrder, int lootMode)
        {
            if (vehicleOrder == 2) return false;
            if (vehicleOrder == 1 || vehicleOrder == 3) return true;
            return scoreOrder == (int)EntityUtilities.Orders.Follow && (lootMode == 0 || lootMode == 1);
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

        internal static string HideLine(string who, string vehicle, string caller, string outcome, string cloth)
        {
            return "vehicle: " + who + " hide asked while her leader rides " + vehicle + " - by " + caller + "; " + outcome
                   + "; " + cloth;
        }

        internal static string WatchLine(string who, string state, string vehicle, string leader, float distance, int tries,
                                         string gateNow)
        {
            return "vehicle: " + who + " is " + state + " while " + leader + " rides " + vehicle + ", " + M(distance) + " away; "
                   + (tries == 0 ? "0-XNPCCore has not tried to seat her this ride"
                                 : "0-XNPCCore tried to seat her " + Times(tries) + " this ride") + "; gates now: " + gateNow;
        }

        internal static string EndLine(string who, string vehicle, int seated, int tries, int hides, int attaches)
        {
            return "vehicle: " + who + "'s ride on " + vehicle + " is over (her leader is out of it): seated " + Times(seated)
                   + ", tried " + Times(tries) + ", hide asks " + hides + ", attaches " + attaches;
        }

        internal static string AttachLine(string who, string other, int asked, bool already, string before, int result)
        {
            return "vehicle: " + who + " attach to " + other + " asked seat " + asked + " -> "
                   + (result >= 0 ? "seat " + result : "refused (" + result + ")") + " (it held her already: " + YesNo(already)
                   + "; attached before: " + before + ")";
        }

        internal static string BudgetLine(string who, int max)
        {
            return "vehicle: " + who + " - this ride's " + max + " log lines are spent; sc vehicle shows her state";
        }

        internal static string ClothText(int all, int active, int activeUnderModel)
        {
            if (all == 0) return "cloth: none";
            return "cloth: " + all + " on the body, " + active + " active (" + activeUnderModel
                   + " under the model, which 0-XNPCCore's cloth hold covers)";
        }

        /// <summary>
        /// The caller frames of a stack, method names only: Harmony's and MonoMod's own frames and the patched method's
        /// replacement are skipped; at most max, joined with " &lt; " (the nearest caller first). "?" when none is left.
        /// </summary>
        internal static string Frames(IList<string> names, int max)
        {
            if (names == null) return "?";
            var kept = new List<string>();
            for (int i = 0; i < names.Count && kept.Count < max; i++)
            {
                string n = names[i];
                if (string.IsNullOrEmpty(n)) continue;
                if (n.StartsWith("DMD<", StringComparison.Ordinal) || n.Contains(".DMD<")) continue;
                if (n.Contains("Harmony") || n.Contains("MonoMod") || n.Contains("_Patch")) continue;
                kept.Add(n);
            }
            return kept.Count == 0 ? "?" : string.Join(" < ", kept.ToArray());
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

        /// <summary>Whether a body is hidden (SCore's onMission, a zero scale or a disabled entity), and those facts.</summary>
        private static bool Hidden(EntityAlive npc, out string facts)
        {
            bool onMission = IsOnMission(npc);
            bool scale0 = npc.transform != null && npc.transform.localScale.sqrMagnitude < 0.0001f;
            bool off = !npc.enabled;
            facts = "onMission " + YesNo(onMission) + ", scale 0 " + YesNo(scale0) + ", enabled " + YesNo(!off);
            return onMission || scale0 || off;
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
            public string From = "";
        }

        /// <summary>"all pass (seat n)" or "gate: text", then the values.</summary>
        private static string GateNow(Probe p)
        {
            return (p.Gate.Length == 0 ? "all pass (seat " + p.Seat + ")" : p.Gate + ": " + GateText(p.Gate)) + " | " + p.Values;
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
            float dist = v != null ? Vector3.Distance(npc.position, v.position) : -1f;
            bool known;
            float range = BoardRange(out known);
            bool[] occ;
            string[] riders;
            Seats(v, out occ, out riders);
            bool gun = Gunner(npc);
            int seat;
            p.Gate = FirstGate(rides, npc.isEntityRemote, npc.IsDead(), buffs, npc.AttachedToEntity != null, downed,
                               DownPending(npc), v != null, vOrder, sOrder, loot, dist, range, occ, gun, out seat);
            p.Seat = seat;
            p.Values = ValuesText(SeatsText(riders), dist, range, known, vOrder, OrderName(sOrder), loot, rides, gun);
            if (p.Gate == "attached") p.Values += "; attached to " + Name(npc.AttachedToEntity);
            return p;
        }

        // ------------------------------------------------------------------ rides ----

        internal sealed class Ride
        {
            public int VehicleId;
            public string Vehicle = "";
            public int TryBoards, Refused, Seated, Hides, Attaches, Lines;
            public string LastGate;
            public string Watch = "";
            public string HideCaller;
            public float StackAt = -100f;
            public bool BudgetSaid;
            public float LastSeen;
        }

        private static readonly Dictionary<int, Ride> rides = new Dictionary<int, Ride>();
        private static readonly Dictionary<int, string> lastLine = new Dictionary<int, string>();
        private static readonly Dictionary<int, string> lastAttach = new Dictionary<int, string>();
        private static int hideId = -1;
        private static int hideFrame = -1;

        private static Ride RideFor(EntityAlive npc, EntityVehicle v)
        {
            Ride r;
            float now = Time.time;
            if (!rides.TryGetValue(npc.entityId, out r) || r.VehicleId != v.entityId || now - r.LastSeen > StaleSeconds)
            {
                r = new Ride { VehicleId = v.entityId, Vehicle = Name(v) };
                rides[npc.entityId] = r;
            }
            r.LastSeen = now;
            return r;
        }

        /// <summary>One line within the ride's budget (always kept as her last line for sc vehicle).</summary>
        private static void Emit(EntityAlive npc, Ride r, string line)
        {
            lastLine[npc.entityId] = line;
            Patches_Xnpc.Count("vb1-line");
            if (r == null || r.Lines < MaxLinesPerRide)
            {
                if (r != null) r.Lines++;
                ScLog.Out(line);
            }
            else if (!r.BudgetSaid)
            {
                r.BudgetSaid = true;
                ScLog.Out(BudgetLine(Who(npc), MaxLinesPerRide));
            }
        }

        private static void EndRide(EntityAlive npc, Ride r)
        {
            rides.Remove(npc.entityId);
            Patches_Xnpc.Count("vb1-ride-end");
            if (r.Lines == 0) return;
            string line = EndLine(Who(npc), r.Vehicle, r.Seated, r.TryBoards, r.Hides, r.Attaches);
            lastLine[npc.entityId] = line;
            ScLog.Out(line);
        }

        /// <summary>
        /// Each second from ScTicker.Relink (the host) for a Following or PendingStation member with a body: her ride state
        /// when it changes. Only on Follow or Loot, a board asked by voice (vehicle order 1 or 3), or a ride already watched.
        /// </summary>
        public static void Watch(Member m, EntityAlive npc)
        {
            try
            {
                if (m == null || npc == null || npc.isEntityRemote || npc.Buffs == null || !InScope(npc)) return;
                Ride r;
                rides.TryGetValue(npc.entityId, out r);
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
                string facts;
                string state;
                if (npc.AttachedToEntity == v) state = "seated";
                else if (npc.AttachedToEntity != null) state = "attached to " + Name(npc.AttachedToEntity);
                else if (Hidden(npc, out facts)) state = "hidden (" + facts + "; " + Cloth(npc) + ")";
                else state = "on foot";
                string key = state.StartsWith("hidden", StringComparison.Ordinal) ? "hidden" : state;
                if (key == r.Watch) return;
                r.Watch = key;
                if (key == "seated") return;
                Patches_Xnpc.Count(key == "hidden" ? "vb1-watch-hidden" : key == "on foot" ? "vb1-watch-on-foot"
                                   : "vb1-watch-other");
                Probe p = Evaluate(npc, v);
                string now = GateNow(p);
                Emit(npc, r, WatchLine(Who(npc), state, r.Vehicle, Name(leader), Vector3.Distance(npc.position, v.position),
                                       r.TryBoards, now));
            }
            catch (Exception e)
            {
                ScLog.Once("vb1-watch", e);
            }
        }

        // ------------------------------------------------------------------ patches ----

        /// <summary>1. TryBoard: SC's copy of the gates before, 0-XNPCCore's result after.</summary>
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
        }

        /// <summary>The attach probe's before-state.</summary>
        public sealed class AttachProbe
        {
            public int Asked;
            public bool Already;
            public string Before = "";
        }

        /// <summary>2. Vanilla Entity.AttachToEntity for SC's bodies: the asked seat, the returned one.</summary>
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
                    if (__0 == null || !InScope(__instance)) return;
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
                    Ride r;
                    rides.TryGetValue(npc.entityId, out r);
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
        }

        /// <summary>The hide probe's state: the ride, and the caller when a stack was taken.</summary>
        public sealed class HideProbe
        {
            internal Ride RideRef;
            internal string Vehicle = "";
            internal string Caller;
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
                st = new HideProbe { RideRef = r, Vehicle = r.Vehicle };
                float now = Time.time;
                if (r.HideCaller != null && now - r.StackAt < StackEverySeconds) return;
                r.StackAt = now;
                st.Caller = Frames(CallerNames(), FramesShown);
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
                if (send && npc != null && hideId == npc.entityId) { hideId = -1; hideFrame = -1; }
                if (st == null) return;
                string facts;
                bool hidden = Hidden(npc, out facts);
                if (hidden) Patches_Xnpc.Count("vb1-hide-hidden");
                if (st.Caller == null || st.Caller == st.RideRef.HideCaller) return;
                st.RideRef.HideCaller = st.Caller;
                string outcome = npc.AttachedToEntity != null ? "not hidden: attached to " + Name(npc.AttachedToEntity)
                                 : (hidden ? "hidden" : "not hidden") + " (" + facts + ")";
                Emit(npc, st.RideRef, HideLine(Who(npc), st.Vehicle, st.Caller, outcome, Cloth(npc)));
            }
            catch (Exception e)
            {
                ScLog.Once("vb1-hide-post", e);
            }
        }

        /// <summary>The runtime stack's method names (Type.Method), this class's own frames left out. Runtime info only.</summary>
        private static List<string> CallerNames()
        {
            var names = new List<string>();
            System.Diagnostics.StackFrame[] fs = new System.Diagnostics.StackTrace(1, false).GetFrames();
            if (fs == null) return names;
            for (int i = 0; i < fs.Length; i++)
            {
                MethodBase mb = fs[i] != null ? fs[i].GetMethod() : null;
                if (mb == null) continue;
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
                    sb.Append("; in ").Append(pr.Vehicle).Append("; gates now: ").Append(GateNow(pr));
                }
                Ride r;
                if (rides.TryGetValue(npc.entityId, out r))
                    sb.Append("; this ride: tried ").Append(r.TryBoards).Append(", refused ").Append(r.Refused).Append(", seated ")
                      .Append(r.Seated).Append(", hide asks ").Append(r.Hides).Append(", attaches ").Append(r.Attaches);
                string last;
                if (lastLine.TryGetValue(npc.entityId, out last)) sb.Append("; last: ").Append(last);
                return sb.ToString();
            }
            catch (Exception e)
            {
                return m.Name + " (" + m.Id + "): error " + e.Message;
            }
        }

        /// <summary>A new world: no rides, lines or markers carried over.</summary>
        public static void Reset()
        {
            rides.Clear();
            lastLine.Clear();
            lastAttach.Clear();
            hideId = -1;
            hideFrame = -1;
        }
    }
}
