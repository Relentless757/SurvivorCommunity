#if SC_V34
// round TI1: new file - members are immune to trap damage (MemberTrapImmunity)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round TI1 (2026-12-04; the user: "Can you add a setting that makes members immune to trap damage (spikes, blade trap). On
    /// will be the default"). With MemberTrapImmunity true (the default) no trap block hurts a member: not spikes or barbed
    /// wire, a blade trap, an electric fence (or its shock), a dart trap, an auto, shotgun or M60 turret, or a land mine. False:
    /// vanilla. Every hook sits in the trap's own code, so nothing else that hurts her (a zombie, a player, a fall, fire, a
    /// grenade or a fuel barrel) ever reaches a test here:
    ///  - spikes and wire (BlockDamage and its kin: BlockSpikes, BlockBarbed, BlockTrunkTip; the "Damage" class): their
    ///    OnEntityCollidedWithBlock deals the touch's damage (DamageSourceEntity External, the block's DamageType, entity -1,
    ///    BlockPosition the block). Patch_SpikesAndWire skips it for her and answers false (not hurt), as vanilla does for a
    ///    hit that did no damage: no wear on the block, no spikes broken (a hit that hurts nobody never wears a trap in vanilla
    ///    either). The slowdown (MovementFactor) stays. A cactus (BlockCactus is a BlockDamage too) is a plant, not a trap;
    ///  - the blade trap (SpinningBladeTrapBladeController.Update, the server only): each blade's ray asks GetEntityFromCollider
    ///    who it touches; Patch_BladeTrapRay answers nobody for her, so the blade neither hits her (Slashing, its buffs) nor
    ///    wears itself on her (DamageSelf comes only after a hit). Its ray still stops at her: a zombie right behind her on
    ///    that ray is not cut by it. A modded hub that uses the same controller (ModularBladeTraps) is expected to ask the
    ///    same method (not seen in game);
    ///  - turrets (AutoTurretFireController: autoTurret, shotgunTurret, m60Turret; the server, or a client operating one):
    ///    Patch_TurretLooksAway makes the target filter pass her by (by default a turret shoots every EntityNPC, our members
    ///    too), and a stray bullet is refused by Patch_TrapAttack: ItemActionAttack.Hit with the trap flag (_flags bit 2,
    ///    vanilla's bTrapKillXP/bIgnorePartyShare - only the turret and the blade trap pass it; every weapon, zombie, thrown
    ///    weapon, arrow, vehicle, junk turret and drone passes 0 or 1, with 4 and 8 for melee) on her is skipped whole, its
    ///    buffs too - also from a turret a player is manning (still flags 3). The blade trap's hits land there as well,
    ///    should its ray ever name her; a flags-3 hit that is neither (a modded trap) counts as "other trap";
    ///  - the dart trap (BlockLauncher; its BlockProjectileMoveScript.checkCollision runs on every machine): the dart's
    ///    DamageEntity (bTrapKillXP true, the trap's mark) and its ammo's buff actions skip her (Patch_DartTrap swaps both
    ///    calls for DartDamage and DartBuffs). A client's copy decides the same from the synced cvars and the server's config;
    ///  - the land mine (BlockMine): she does not set one off (Patch_MineStep, like vanilla's LandMineImmunity perk), and a
    ///    mine someone else sets off does not hurt her. BlockMine.explode runs where the mine was hit (a client's shot sets
    ///    it off on that client) and calls GameManager.ExplosionServer, which a client forwards to the server
    ///    (NetPackageExplosionInitiate -> ExplosionServer there). Patch_MineBlastMark marks the blast's block in the
    ///    server's ExplosionServer when it is a mine's (MineStartCore: no entity (-1), the block removed, the blast at the
    ///    block's center, a BlockMine's ExplosionData, the block there a mine or already air); the blast's
    ///    Explosion.AttackEntites (the server, 0.1 s later) takes the mark at its own block (worldPos) only when it too has
    ///    no entity and a mine's data (TakesMark), and for that blast alone skips her DamageEntity and its buffs
    ///    (Patch_MineBlast; BlastDamage and BlastBuff). Any other explosion (a grenade, even one lying on a mine, a barrel,
    ///    a demolisher, a modded explosive dart) has no mark and stays vanilla;
    ///  - the electric fence (ElectricWireController.touched; built where the wire is drawn - single player, a listen host and
    ///    clients, never a dedicated server): Patch_FenceTouch skips the touch for her - no shock buff (buffShocked: Electrical
    ///    damage over time and a stun), no ETrapHit cvar, no wear on the post. A client decides it for the members it sees from
    ///    the synced sc_member and sc_standin cvars and the server's config, as vanilla lets the client shock (its buff goes to
    ///    the server as NetPackageAddRemoveBuff). No new packet: the protocol is unchanged.
    /// Not traps: a cactus, a fire hazard pipe (BlockHazard: fire), a trap door (BlockTrapDoor: the fall), a campfire, the
    /// junk turret and junk sledge (a player's weapons: CommunityFriendlyFire), the tripwire, the motion sensor and the
    /// pressure plate (they only switch traps on).
    /// A member (IsMember): one of any community's members, wherever she is (home, following, at work, on a run, at an
    /// outpost, downed), or an outpost or rescue stand-in (the body standing in for a member). Not an enclave's people (they
    /// are not a community's members), not a hire of 0-XNPCCore's (SC does not manage it), not a prospect, raider, stranger
    /// or player. Counted per trap kind (at most one hit per member and trap a second) with one Verbose line per member at
    /// most every LogGapMs; sc traps (scl traps on a client) shows the setting and the counts. Main thread only.
    /// </summary>
    public static class ScTrapImmunity
    {
        // ------------------------------------------------------------------ the trap test (pure) ----

        /// <summary>The traps TI1 knows. None: not a trap (a cactus, fire, a fall, a weapon, a zombie, a plain block).</summary>
        /// Other: a trap-marked hit (ItemActionAttack.Hit flags 3) that is no turret's bullet and no known trap block's.
        public enum TrapKind { None, Spikes, Wire, BladeTrap, Fence, DartTrap, Turret, Mine, Other }

        public const int KindCount = 9;

        internal static readonly string[] KindNames =
            { "none", "spikes", "barbed wire", "blade trap", "electric fence", "dart trap", "turret", "land mine", "other trap" };

        public static string KindName(TrapKind k)
        {
            int i = (int)k;
            return i >= 0 && i < KindNames.Length ? KindNames[i] : "?";
        }

        /// <summary>
        /// The kind of trap a block class is (and, for a BlockDamage, whether it is barbed wire), or None. Pure: the type alone.
        /// A cactus is a BlockDamage too but a plant; a fire hazard pipe (BlockHazard), a trap door (BlockTrapDoor: the fall
        /// hurts) and every other block are None.
        /// </summary>
        public static TrapKind KindOfBlockType(Type t, bool barbedWire)
        {
            if (t == null) return TrapKind.None;
            if (typeof(BlockCactus).IsAssignableFrom(t)) return TrapKind.None;
            if (typeof(BlockDamage).IsAssignableFrom(t)) return barbedWire ? TrapKind.Wire : TrapKind.Spikes;
            if (typeof(BlockBladeTrap).IsAssignableFrom(t)) return TrapKind.BladeTrap;
            if (typeof(BlockElectricWire).IsAssignableFrom(t)) return TrapKind.Fence;
            if (typeof(BlockLauncher).IsAssignableFrom(t)) return TrapKind.DartTrap;
            if (typeof(BlockRanged).IsAssignableFrom(t)) return TrapKind.Turret;
            if (typeof(BlockMine).IsAssignableFrom(t)) return TrapKind.Mine;
            return TrapKind.None;
        }

        /// <summary>
        /// KindOfBlockType for a loaded block: barbed wire is BlockBarbed or a BlockDamage of DamageType BarbedWire.
        /// </summary>
        public static TrapKind KindOfBlock(Block b)
        {
            if (b == null) return TrapKind.None;
            BlockDamage d = b as BlockDamage;
            bool barbed = b is BlockBarbed || (d != null && d.damageType == EnumDamageTypes.BarbedWire);
            return KindOfBlockType(b.GetType(), barbed);
        }

        /// <summary>
        /// ItemActionAttack.Hit's trap mark: bit 2 of _flags (vanilla turns it into bIgnorePartyShare and bTrapKillXP). In 3.4
        /// only the auto turret family (3) and the blade trap (3) pass it; ranged weapons pass 0, melee and zombies 1 (1|4,
        /// 1|4|8 for melee), thrown weapons, arrows, vehicles, the junk turret and drones 1.
        /// </summary>
        public static bool IsTrapAttack(int flags)
        {
            return (flags & 2) != 0;
        }

        /// <summary>
        /// A DamageSource marked as a trap's (bTrapKillXP: the dart trap's darts, and every Hit with the trap mark). A zombie's or
        /// a player's hit, a fall, fire, a buff's damage over time and an explosion are never marked.
        /// </summary>
        public static bool IsTrapSource(DamageSource src)
        {
            return src != null && src.bTrapKillXP;
        }

        /// <summary>
        /// The Hit path's trap kind: the trap block the damaging item stands for; else a turret when the hit is a bullet
        /// (AutoTurretFireController passes _attackingDeviceMadeOf "bullet" and its ammo); else Other (a modded trap).
        /// </summary>
        public static TrapKind KindOfHitCore(int flags, Type damagingBlockType, bool barbed, string madeOf)
        {
            if (!IsTrapAttack(flags)) return TrapKind.None;
            TrapKind k = KindOfBlockType(damagingBlockType, barbed);
            if (k != TrapKind.None) return k;
            return madeOf == "bullet" ? TrapKind.Turret : TrapKind.Other;
        }

        /// <summary>Whether a trap's hit on this body is refused: the setting on, a member, a trap.</summary>
        public static bool Spares(bool setting, bool member, TrapKind kind)
        {
            return setting && member && kind != TrapKind.None;
        }

        // ------------------------------------------------------------------ the member test ----

        /// <summary>
        /// Pure: a member's body for TI1 - not a player, alive, one of SC's framework bodies (EntityAliveSDX/V4), and a member
        /// in the registry (the server), or carrying sc_member (CommunityId + 1; 0 once cleared) or sc_standin (synced to
        /// clients, so a client decides the fence and the darts the same).
        /// </summary>
        public static bool MemberCore(bool isPlayer, bool framework, bool dead, bool registered, float scMemberCvar, bool standIn)
        {
            if (isPlayer || !framework || dead) return false;
            return registered || scMemberCvar > 0f || standIn;
        }

        /// <summary>MemberCore for a body. Cheap for a zombie: two type tests and out.</summary>
        public static bool IsMember(EntityAlive e)
        {
            if ((object)e == null || !ScNpc.IsFramework(e) || e.Buffs == null) return false;
            bool registered = ScRegistry.Loaded && ScRegistry.GetMember(e.entityId) != null;
            return MemberCore(e is EntityPlayer, true, e.IsDead(), registered, e.Buffs.GetCustomVar("sc_member"),
                              e.Buffs.HasCustomVar(ScRadio.StandInCvar) || ScMilPilot.IsPilotBody(e) || ScEvents.IsGuest(e));      // round MIL6b: a rescued pilot, the community's guest; round EV3: a random event's
        }

        /// <summary>Why a body counts as a member for TI1, or null (sc traps &lt;id|name&gt;).</summary>
        internal static string MemberWhy(EntityAlive e)
        {
            if ((object)e == null) return null;
            if (e is EntityPlayer) return null;
            if (!ScNpc.IsFramework(e) || e.Buffs == null || e.IsDead()) return null;
            if (ScRegistry.Loaded && ScRegistry.GetMember(e.entityId) != null) return "a member in the registry";
            if (e.Buffs.GetCustomVar("sc_member") > 0f) return "the sc_member cvar (a member)";
            if (e.Buffs.HasCustomVar(ScRadio.StandInCvar))
                return "a stand-in for member " + (int)e.Buffs.GetCustomVar(ScRadio.StandInCvar);
            if (ScMilPilot.IsPilotBody(e)) return "a downed pilot (sc_pilot)";
            if (ScEvents.IsGuest(e)) return "the guest of a random event (sc_event)";
            return null;
        }

        // ------------------------------------------------------------------ mine blasts (the mark) ----

        /// <summary>A mine's blast to come: the block it explodes at and when the mark lapses (ms on Clock).</summary>
        public struct MineMark
        {
            public Vector3i Pos;
            public long DueMs;
        }

        /// <summary>A mark lapses after this long: the blast comes 0.1 s after BlockMine.explode.</summary>
        public const long MineMarkMs = 10000;

        private static readonly List<MineMark> mineMarks = new List<MineMark>();

        /// <summary>
        /// The explosions in progress that are a marked mine's (Patch_MineBlast's prefix adds, its finalizer removes).
        /// </summary>
        private static readonly HashSet<Explosion> mineBlasts = new HashSet<Explosion>();

        /// <summary>Pure: marks a mine's blast at pos, dropping lapsed marks.</summary>
        public static void AddMineMark(List<MineMark> marks, Vector3i pos, long nowMs)
        {
            Prune(marks, nowMs);
            marks.Add(new MineMark { Pos = pos, DueMs = nowMs + MineMarkMs });
        }

        /// <summary>Pure: true (and the mark used up) when a live mark sits at pos - this explosion is that mine's.</summary>
        public static bool TakeMineMark(List<MineMark> marks, Vector3i pos, long nowMs)
        {
            Prune(marks, nowMs);
            for (int i = 0; i < marks.Count; i++)
            {
                if (marks[i].Pos != pos) continue;
                marks.RemoveAt(i);
                return true;
            }
            return false;
        }

        private static void Prune(List<MineMark> marks, long nowMs)
        {
            for (int i = marks.Count - 1; i >= 0; i--)
                if (marks[i].DueMs <= nowMs) marks.RemoveAt(i);
        }

        /// <summary>
        /// Pure: whether an explosion's data is a mine's. ParticleIndex, EntityRadius and BlockDamage exactly, BlockRadius
        /// within its network rounding (sent as a short of BlockRadius * 20); never EntityDamage, which BlockMine sets from
        /// the TrapIncomingDamage of whoever stepped on it.
        /// </summary>
        public static bool SameMineData(ExplosionData d, ExplosionData mine)
        {
            return d.ParticleIndex == mine.ParticleIndex && d.EntityRadius == mine.EntityRadius
                   && d.BlockDamage == mine.BlockDamage && Math.Abs(d.BlockRadius - mine.BlockRadius) < 0.051f;
        }

        /// <summary>
        /// Pure: an ExplosionServer call is a mine's blast starting: no entity (BlockMine.explode passes -1), the block at
        /// the blast removed, the blast at that block's center, a mine's data, and the block there a mine (the server's own
        /// path) or already air (a client removed it before it sent the blast).
        /// </summary>
        public static bool MineStartCore(int entityId, bool removeBlock, bool atBlockCenter, bool mineData,
                                         bool blockMineOrAir)
        {
            return entityId == -1 && removeBlock && atBlockCenter && mineData && blockMineOrAir;
        }

        /// <summary>
        /// Pure: an Explosion may take a mine's mark only when no entity caused it and its data is a mine's - a grenade
        /// lying on the mine (its thrower's id) never takes it.
        /// </summary>
        public static bool TakesMark(int entityThatCausedExplosion, bool mineData)
        {
            return entityThatCausedExplosion == -1 && mineData;
        }

        private static Block[] mineDataOf;
        private static readonly List<ExplosionData> mineData = new List<ExplosionData>();

        /// <summary>Whether this data is any BlockMine's in Block.list (read once per block list).</summary>
        internal static bool IsMineData(ExplosionData d)
        {
            Block[] list = Block.list;
            if (list == null) return false;
            if (!ReferenceEquals(list, mineDataOf))
            {
                mineData.Clear();
                for (int i = 0; i < list.Length; i++)
                    if (list[i] is BlockMine bm) mineData.Add(bm.Explosion);
                mineDataOf = list;
            }
            for (int i = 0; i < mineData.Count; i++)
                if (SameMineData(d, mineData[i])) return true;
            return false;
        }

        // ------------------------------------------------------------------ counts and the log ----

        private static readonly Stopwatch clock = Stopwatch.StartNew();

        internal static long NowMs() { return clock.ElapsedMilliseconds; }

        /// <summary>One trap's touches on one member count once a second.</summary>
        public const long HitGapMs = 1000;

        /// <summary>At most one Verbose line per member this often; the hits between are summed into the next.</summary>
        public const long LogGapMs = 10000;

        /// <summary>Pure: a new hit to count (another trap, or a second after the last one counted).</summary>
        public static bool NewHit(long lastMs, int lastKey, long nowMs, int key)
        {
            return lastMs < 0 || key != lastKey || nowMs - lastMs >= HitGapMs;
        }

        /// <summary>Pure: a member's Verbose line is due.</summary>
        public static bool LogDue(long lastLogMs, long nowMs)
        {
            return lastLogMs < 0 || nowMs - lastLogMs >= LogGapMs;
        }

        /// <summary>
        /// Hits refused this session, by TrapKind (this machine's: the fence and a client's darts count where they run).
        /// </summary>
        public static readonly int[] Spared = new int[KindCount];
        /// <summary>Times a turret passed a member by (at most once per member a second).</summary>
        public static int TurretLookedAway;
        /// <summary>Times a member stepped on a mine without setting it off (once per member and mine a second).</summary>
        public static int MinesNotSetOff;
        /// <summary>
        /// Whether the two transpilers swapped their calls (false: that path is vanilla; the error line says why).
        /// </summary>
        public static bool DartWired, BlastWired;

        private sealed class Body
        {
            public string Name = "";
            public int Hits;
            public TrapKind LastKind;
            public string LastTrap = "";
            public string LastWhat = "";
            public long LastHitMs = -1;
            public int LastKey;
            public long LastLogMs = -1;
            public int Unlogged;
            public long LastAimMs = -1;
            public long LastStepMs = -1;
            public int LastStepKey;
        }

        private static readonly Dictionary<int, Body> bodies = new Dictionary<int, Body>();

        /// <summary>A new world: no counts, no marks (ScConfig.ResetTraps, at GameStarting).</summary>
        internal static void ResetSession()
        {
            for (int i = 0; i < Spared.Length; i++) Spared[i] = 0;
            TurretLookedAway = 0;
            MinesNotSetOff = 0;
            bodies.Clear();
            mineMarks.Clear();
            mineBlasts.Clear();
            mineDataOf = null;
            mineData.Clear();
        }

        private static Body BodyOf(EntityAlive a)
        {
            Body b;
            if (!bodies.TryGetValue(a.entityId, out b))
            {
                b = new Body();
                bodies[a.entityId] = b;
            }
            try { b.Name = ScCommunity.DisplayName(a); }
            catch (Exception) { b.Name = "?"; }
            return b;
        }

        /// <summary>
        /// A trap's hit on her was refused: counted (once per trap a second) and logged (once per LogGapMs). Never throws: the
        /// refusal stands whatever the bookkeeping does.
        /// </summary>
        private static void Note(EntityAlive a, TrapKind kind, string trap, int key, string what)
        {
            try
            {
                long now = NowMs();
                Body b = BodyOf(a);
                if (!NewHit(b.LastHitMs, b.LastKey, now, key)) return;
                b.LastHitMs = now;
                b.LastKey = key;
                b.Hits++;
                b.LastKind = kind;
                b.LastTrap = trap ?? "?";
                b.LastWhat = what ?? "";
                int k = (int)kind;
                if (k > 0 && k < Spared.Length) Spared[k]++;
                Patches_Xnpc.Count("ti1-trap-spared");
                if (!LogDue(b.LastLogMs, now))
                {
                    b.Unlogged++;
                    return;
                }
                string more = b.Unlogged > 0 ? "; " + b.Unlogged + " more trap hit(s) on her since the last line" : "";
                b.LastLogMs = now;
                b.Unlogged = 0;
                ScLog.Verbose("trap: " + b.Name + " (id " + a.entityId + ") is not hurt by " + b.LastTrap + " (" + KindName(kind)
                              + (b.LastWhat.Length > 0 ? ", " + b.LastWhat : "") + ") - MemberTrapImmunity true" + more);
            }
            catch (Exception ex)
            {
                ScLog.Once("ti1-note", ex);
            }
        }

        private static string BlockName(Block b)
        {
            try { return b != null ? b.GetBlockName() : "?"; }
            catch (Exception) { return "?"; }
        }

        private static string ItemName(ItemValue iv)
        {
            try
            {
                ItemClass ic = iv != null ? iv.ItemClass : null;
                return ic != null ? ic.GetItemName() : "?";
            }
            catch (Exception) { return "?"; }
        }

        private static int Key(TrapKind kind, Vector3i pos)
        {
            return ((int)kind * 397) ^ pos.GetHashCode();
        }

        private static int Key(TrapKind kind, string name)
        {
            return ((int)kind * 397) ^ (name != null ? name.GetHashCode() : 0);
        }

        // ------------------------------------------------------------------ the hooks ----

        /// <summary>BlockDamage.OnEntityCollidedWithBlock (vanilla, public virtual): spikes and wire touching an entity.</summary>
        public static MethodBase SpikesTarget()
        {
            return AccessTools.DeclaredMethod(typeof(BlockDamage), "OnEntityCollidedWithBlock",
                                              new[] { typeof(WorldBase), typeof(Vector3i), typeof(BlockValue), typeof(Entity) });
        }

        /// <summary>SpinningBladeTrapBladeController.GetEntityFromCollider (vanilla; public in the shipped assembly).</summary>
        public static MethodBase BladeTarget()
        {
            return AccessTools.DeclaredMethod(typeof(SpinningBladeTrapBladeController), "GetEntityFromCollider",
                                              new[] { typeof(Collider) });
        }

        /// <summary>ItemActionAttack.Hit - the same lookup as ScRangePractice.HitTarget (already in ModApi's list).</summary>
        public static MethodBase HitTarget()
        {
            return AccessTools.DeclaredMethod(typeof(ItemActionAttack), "Hit");
        }

        /// <summary>
        /// AutoTurretFireController.shouldIgnoreTarget - Patches_Xnpc.AutoTurretTarget (already in ModApi's list).
        /// </summary>
        public static MethodBase TurretTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AutoTurretFireController), "shouldIgnoreTarget", new[] { typeof(Entity) });
        }

        /// <summary>
        /// BlockProjectileMoveScript.checkCollision (vanilla, an override of ProjectileMoveScript's): a dart's hit.
        /// </summary>
        public static MethodBase DartTarget()
        {
            return AccessTools.DeclaredMethod(typeof(BlockProjectileMoveScript), "checkCollision", Type.EmptyTypes);
        }

        /// <summary>BlockMine.OnEntityWalking (vanilla, public override): an entity stepping on a mine.</summary>
        public static MethodBase MineStepTarget()
        {
            return AccessTools.DeclaredMethod(typeof(BlockMine), "OnEntityWalking",
                new[] { typeof(WorldBase), typeof(int), typeof(int), typeof(int), typeof(BlockValue), typeof(Entity) });
        }

        /// <summary>
        /// GameManager.ExplosionServer (vanilla, public): every explosion starts here; on a client it only forwards the blast
        /// to the server (NetPackageExplosionInitiate), whose ProcessPackage calls it again there.
        /// </summary>
        public static MethodBase MineStartTarget()
        {
            return AccessTools.DeclaredMethod(typeof(GameManager), "ExplosionServer",
                new[] { typeof(Vector3), typeof(Vector3i), typeof(Quaternion), typeof(ExplosionData), typeof(int), typeof(float),
                        typeof(bool), typeof(ItemValue) });
        }

        /// <summary>Explosion.AttackEntites (vanilla, public; the server): an explosion's damage to entities.</summary>
        public static MethodBase BlastTarget()
        {
            return AccessTools.DeclaredMethod(typeof(Explosion), "AttackEntites",
                                              new[] { typeof(int), typeof(ItemValue), typeof(EnumDamageTypes) });
        }

        /// <summary>ElectricWireController.touched (vanilla, public): something touching a powered fence wire.</summary>
        public static MethodBase FenceTarget()
        {
            return AccessTools.DeclaredMethod(typeof(ElectricWireController), "touched", new[] { typeof(Collider) });
        }

        // the calls the two transpilers swap, and what they become
        internal static MethodInfo EntityDamage()
        {
            return AccessTools.DeclaredMethod(typeof(Entity), "DamageEntity",
                                              new[] { typeof(DamageSource), typeof(int), typeof(bool), typeof(float) });
        }

        internal static MethodInfo BuffActions()
        {
            return AccessTools.DeclaredMethod(typeof(ItemAction), "ExecuteBuffActions",
                new[] { typeof(List<string>), typeof(int), typeof(EntityAlive), typeof(bool), typeof(EnumBodyPartHit),
                        typeof(string) });
        }

        /// <summary>
        /// EntityBuffs.AddBuff(string, int, bool, bool, float, string), the overload AttackEntites calls. Game 3.5 appended the
        /// `string _instigatorItemName = null`; BlastBuff takes every argument of the call it replaces, so any other parameter
        /// count is refused here (the swap would unbalance the stack) rather than found by its leading parameters alone.
        /// </summary>
        internal static MethodInfo AddBuff()
        {
            MethodInfo m = ScTypes.DeclaredLeading(typeof(EntityBuffs), "AddBuff", typeof(string), typeof(int), typeof(bool),
                                                   typeof(bool), typeof(float));
            if (m == null) return null;
            ParameterInfo[] ps = m.GetParameters();
            return ps.Length == 6 && ps[5].ParameterType == typeof(string) ? m : null;
        }

        private static bool Ready(MethodBase target, string label, string effect)
        {
            if (target != null) return true;
            ScLog.Err(label + " not found (a game update?) - " + effect + " (MemberTrapImmunity)");
            return false;
        }

        /// <summary>
        /// Swaps each call to a method for a call to a static wrapper taking the instance first (and, pushThis, the patched
        /// method's own instance last), when it is found exactly as many times as expected and no branch lands on it. All or
        /// nothing: false leaves the list untouched and logs an error.
        /// </summary>
        internal static bool SwapCalls(List<CodeInstruction> list, MethodInfo[] from, MethodInfo[] to, int[] expect, bool pushThis,
                                       string where)
        {
            var at = new List<int>[from.Length];
            for (int f = 0; f < from.Length; f++)
            {
                at[f] = new List<int>();
                if (from[f] == null || to[f] == null)
                {
                    ScLog.Err(where + ": a call to swap was not found (a game update?) - left vanilla (MemberTrapImmunity)");
                    return false;
                }
                for (int i = 0; i < list.Count; i++) if (list[i].Calls(from[f])) at[f].Add(i);
                if (at[f].Count != expect[f])
                {
                    ScLog.Err(where + ": " + from[f].DeclaringType.Name + "." + from[f].Name + " found " + at[f].Count
                              + " time(s), expected " + expect[f] + " (a game update?) - left vanilla (MemberTrapImmunity)");
                    return false;
                }
                if (pushThis)
                    foreach (int i in at[f])
                        if (list[i].labels.Count > 0 || list[i].blocks.Count > 0)
                        {
                            ScLog.Err(where + ": a branch lands on " + from[f].Name + " - left vanilla (MemberTrapImmunity)");
                            return false;
                        }
            }
            var all = new List<KeyValuePair<int, MethodInfo>>();
            for (int f = 0; f < from.Length; f++) foreach (int i in at[f]) all.Add(new KeyValuePair<int, MethodInfo>(i, to[f]));
            all.Sort((x, y) => y.Key.CompareTo(x.Key));     // back to front: an insert never moves one still to come
            foreach (var kv in all)
            {
                list[kv.Key].opcode = OpCodes.Call;
                list[kv.Key].operand = kv.Value;
                if (pushThis) list.Insert(kv.Key, new CodeInstruction(OpCodes.Ldarg_0));
            }
            return true;
        }

        /// <summary>Spikes and wire: no damage, no wear for a member; vanilla's slowdown stays.</summary>
        [HarmonyPatch]
        public static class Patch_SpikesAndWire
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return Ready(SpikesTarget(), "BlockDamage.OnEntityCollidedWithBlock", "spikes and barbed wire hurt members");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return SpikesTarget(); }

            /// <summary>__1 the block's position, __3 the entity touching it.</summary>
            [HarmonyPrefix]
            public static bool Prefix(BlockDamage __instance, Vector3i __1, Entity __3, ref bool __result)
            {
                try
                {
                    if (!ScConfig.MemberTrapImmunity) return true;
                    EntityAlive a = __3 as EntityAlive;
                    if ((object)a == null || !ScNpc.IsFramework(a)) return true;
                    TrapKind kind = KindOfBlock(__instance);
                    if (!Spares(true, IsMember(a), kind)) return true;
                    if (__instance.MovementFactor != 1f)
                        a.SetMotionMultiplier(EffectManager.GetValue(PassiveEffects.MovementFactorMultiplier, null,
                                                                     __instance.MovementFactor, a));
                    Note(a, kind, BlockName(__instance), Key(kind, __1), __instance.damage + " damage");
                    __result = false;
                    return false;
                }
                catch (Exception ex)
                {
                    ScLog.Once("ti1-spikes", ex);
                    return true;
                }
            }
        }

        /// <summary>The blade trap: its blades do not see a member.</summary>
        [HarmonyPatch]
        public static class Patch_BladeTrapRay
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return Ready(BladeTarget(), "SpinningBladeTrapBladeController.GetEntityFromCollider", "blade traps hurt members");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return BladeTarget(); }

            [HarmonyPostfix]
            public static void Postfix(SpinningBladeTrapBladeController __instance, ref EntityAlive __result)
            {
                try
                {
                    if ((object)__result == null || !ScConfig.MemberTrapImmunity || !ScNpc.IsFramework(__result)) return;
                    if (!IsMember(__result)) return;
                    TileEntityPoweredMeleeTrap te = __instance != null ? __instance.OwnerTE : null;
                    string name = te != null ? BlockName(te.blockValue.Block) : "a blade trap";
                    Vector3i pos = te != null ? te.ToWorldPos() : Vector3i.zero;
                    string what = __instance != null ? ((int)__instance.entityDamage) + " damage" : "";
                    Note(__result, TrapKind.BladeTrap, name, Key(TrapKind.BladeTrap, pos), what);
                    __result = null;
                }
                catch (Exception ex)
                {
                    ScLog.Once("ti1-blade", ex);
                }
            }
        }

        /// <summary>
        /// A trap's attack (the trap mark on ItemActionAttack.Hit: a turret's bullet, a blade) on a member is skipped.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_TrapAttack
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return Ready(HitTarget(), "ItemActionAttack.Hit", "a turret's stray bullets hurt members");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return HitTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(WorldRayHitInfo hitInfo, int _flags, float _entityDamage, ItemValue damagingItemValue,
                                      string _attackingDeviceMadeOf)
            {
                if (!IsTrapAttack(_flags)) return true;          // every weapon, zombie, arrow and vehicle: out at once
                try
                {
                    if (!ScConfig.MemberTrapImmunity || hitInfo == null || hitInfo.tag == null) return true;
                    EntityAlive a = ItemActionAttack.FindHitEntity(hitInfo) as EntityAlive;
                    if ((object)a == null || !ScNpc.IsFramework(a) || !IsMember(a)) return true;
                    Block blk = null;
                    ItemClass ic = damagingItemValue != null ? damagingItemValue.ItemClass : null;
                    if (ic != null && ic.IsBlock()) blk = damagingItemValue.ToBlockValue(false).Block;
                    TrapKind kind = blk != null
                        ? KindOfHitCore(_flags, blk.GetType(), KindOfBlock(blk) == TrapKind.Wire, _attackingDeviceMadeOf)
                        : KindOfHitCore(_flags, null, false, _attackingDeviceMadeOf);
                    string what = blk != null ? BlockName(blk) : ItemName(damagingItemValue);
                    string name = kind == TrapKind.Other ? "a trap (" + what + ")"
                                : blk != null ? what
                                : "a turret (" + ItemName(damagingItemValue) + ")";
                    Note(a, kind, name, Key(kind, name), ((int)_entityDamage) + " damage");
                    return false;
                }
                catch (Exception ex)
                {
                    ScLog.Once("ti1-hit", ex);
                    return true;
                }
            }
        }

        /// <summary>A turret passes a member by (vanilla shoots EntityNPCs under "target strangers", on by default).</summary>
        [HarmonyPatch]
        public static class Patch_TurretLooksAway
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return Ready(TurretTarget(), "AutoTurretFireController.shouldIgnoreTarget", "turrets aim at members");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return TurretTarget(); }

            /// <summary>
            /// After SCore's postfix and X10's (Patches_Xnpc.Patch_AutoTurretRaiders turns "ignore" into "shoot" for raiders and
            /// hostiles only - never a member); this one only turns "shoot" into "ignore", so their order does not matter.
            /// </summary>
            [HarmonyPostfix]
            [HarmonyPriority(Priority.Last)]
            [HarmonyAfter("Harmony.SphereIICoreInit")]
            public static void Postfix(Entity _target, ref bool __result)
            {
                try
                {
                    if (__result || !ScConfig.MemberTrapImmunity) return;
                    EntityAlive a = _target as EntityAlive;
                    EntityVehicle v = _target as EntityVehicle;
                    if (v != null) a = v.AttachedMainEntity as EntityAlive;      // vanilla aims at a vehicle's driver
                    if ((object)a == null || !ScNpc.IsFramework(a) || !IsMember(a)) return;
                    __result = true;
                    long now = NowMs();
                    Body b = BodyOf(a);
                    if (b.LastAimMs >= 0 && now - b.LastAimMs < HitGapMs) return;
                    b.LastAimMs = now;
                    TurretLookedAway++;
                }
                catch (Exception ex)
                {
                    ScLog.Once("ti1-turret", ex);
                }
            }
        }

        /// <summary>The dart trap: a dart's damage and buffs skip a member (checkCollision's two calls swapped).</summary>
        [HarmonyPatch]
        public static class Patch_DartTrap
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return Ready(DartTarget(), "BlockProjectileMoveScript.checkCollision", "dart traps hurt members")
                       && Ready(EntityDamage(), "Entity.DamageEntity", "dart traps hurt members")
                       && Ready(BuffActions(), "ItemAction.ExecuteBuffActions", "dart traps hurt members");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return DartTarget(); }

            [HarmonyTranspiler]
            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var list = new List<CodeInstruction>(instructions);
                DartWired = SwapCalls(list,
                    new[] { EntityDamage(), BuffActions() },
                    new[] { AccessTools.Method(typeof(ScTrapImmunity), "DartDamage"),
                            AccessTools.Method(typeof(ScTrapImmunity), "DartBuffs") },
                    new[] { 1, 1 }, false, "BlockProjectileMoveScript.checkCollision");
                return list;
            }
        }

        /// <summary>
        /// checkCollision's DamageEntity: refused (-1) for a member when the source is a trap's (the dart's mark).
        /// </summary>
        public static int DartDamage(Entity e, DamageSource src, int strength, bool crit, float impulse)
        {
            try
            {
                if (ScConfig.MemberTrapImmunity && IsTrapSource(src))
                {
                    EntityAlive a = e as EntityAlive;
                    if ((object)a != null && ScNpc.IsFramework(a) && IsMember(a))
                    {
                        string name = ItemName(src.AttackingItem);
                        Note(a, TrapKind.DartTrap, "a dart trap (" + name + ")", Key(TrapKind.DartTrap, name),
                             strength + " damage");
                        return -1;
                    }
                }
            }
            catch (Exception ex)
            {
                ScLog.Once("ti1-dart", ex);
            }
            return e.DamageEntity(src, strength, crit, impulse);
        }

        /// <summary>checkCollision's ExecuteBuffActions (the dart's ammo buffs): none on a member.</summary>
        public static void DartBuffs(List<string> actions, int instigatorId, EntityAlive target, bool isCritical,
                                     EnumBodyPartHit hitLocation, string context)
        {
            try
            {
                if (ScConfig.MemberTrapImmunity && (object)target != null && ScNpc.IsFramework(target) && IsMember(target)) return;
            }
            catch (Exception ex)
            {
                ScLog.Once("ti1-dart-buffs", ex);
            }
            ItemAction.ExecuteBuffActions(actions, instigatorId, target, isCritical, hitLocation, context);
        }

        /// <summary>A member stepping on a mine does not set it off.</summary>
        [HarmonyPatch]
        public static class Patch_MineStep
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return Ready(MineStepTarget(), "BlockMine.OnEntityWalking", "members set off mines");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return MineStepTarget(); }

            /// <summary>__1..__3 the mine's block, __5 the entity on it.</summary>
            [HarmonyPrefix]
            public static bool Prefix(int __1, int __2, int __3, Entity __5)
            {
                try
                {
                    if (!ScConfig.MemberTrapImmunity) return true;
                    EntityAlive a = __5 as EntityAlive;
                    if ((object)a == null || !ScNpc.IsFramework(a) || !IsMember(a)) return true;
                    long now = NowMs();
                    Body b = BodyOf(a);
                    int key = Key(TrapKind.Mine, new Vector3i(__1, __2, __3));
                    if (NewHit(b.LastStepMs, b.LastStepKey, now, key))
                    {
                        b.LastStepMs = now;
                        b.LastStepKey = key;
                        MinesNotSetOff++;
                    }
                    return false;
                }
                catch (Exception ex)
                {
                    ScLog.Once("ti1-mine-step", ex);
                    return true;
                }
            }
        }

        /// <summary>
        /// Every mine blast, marked on the server where it starts (ExplosionServer; a client's blast arrives there as
        /// NetPackageExplosionInitiate), so Patch_MineBlast knows the explosion is a mine's.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_MineBlastMark
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return Ready(MineStartTarget(), "GameManager.ExplosionServer", "a mine's blast hurts members");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return MineStartTarget(); }

            /// <summary>
            /// BlockMine.explode: worldPos = the block's center, blockPos = World.worldToBlockPos(worldPos), entity -1, the
            /// block removed. Runs before vanilla removes the block (the server's own path still sees the mine there).
            /// </summary>
            [HarmonyPrefix]
            public static void Prefix(Vector3 _worldPos, Vector3i _blockPos, ExplosionData _explosionData, int _entityId,
                                      bool _bRemoveBlockAtExplPosition)
            {
                if (_entityId != -1 || !_bRemoveBlockAtExplPosition) return;     // a grenade, a rocket, a barrel: out at once
                try
                {
                    if (!ScConfig.MemberTrapImmunity) return;
                    ConnectionManager cm = SingletonMonoBehaviour<ConnectionManager>.Instance;
                    if (cm == null || !cm.IsServer) return;           // a client only forwards the blast: marked on the server
                    World w = GameManager.Instance != null ? GameManager.Instance.World : null;
                    if (w == null) return;
                    BlockValue bv = w.GetBlock(_blockPos);
                    bool mineOrAir = bv.isair || bv.Block is BlockMine;
                    if (!MineStartCore(_entityId, _bRemoveBlockAtExplPosition, _blockPos == World.worldToBlockPos(_worldPos),
                                       IsMineData(_explosionData), mineOrAir)) return;
                    AddMineMark(mineMarks, _blockPos, NowMs());
                }
                catch (Exception ex)
                {
                    ScLog.Once("ti1-mine-mark", ex);
                }
            }
        }

        /// <summary>A marked mine's blast skips a member's damage and its buffs; every other explosion is untouched.</summary>
        [HarmonyPatch]
        public static class Patch_MineBlast
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return Ready(BlastTarget(), "Explosion.AttackEntites", "a mine's blast hurts members")
                       && Ready(EntityDamage(), "Entity.DamageEntity", "a mine's blast hurts members")
                       && Ready(AddBuff(), "EntityBuffs.AddBuff", "a mine's blast hurts members");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return BlastTarget(); }

            [HarmonyPrefix]
            public static void Prefix(Explosion __instance, int _entityThatCausedExplosion)
            {
                if (mineMarks.Count == 0) return;                 // no mine went off: every other explosion, out at once
                try
                {
                    if (__instance == null || !TakesMark(_entityThatCausedExplosion, IsMineData(__instance.explosionData))) return;
                    if (TakeMineMark(mineMarks, World.worldToBlockPos(__instance.worldPos), NowMs())) mineBlasts.Add(__instance);
                }
                catch (Exception ex)
                {
                    ScLog.Once("ti1-mine-blast", ex);
                }
            }

            /// <summary>
            /// Void: the shipped HarmonyX rethrows an exception unchanged. The blast is done (or failed): unmarked.
            /// </summary>
            [HarmonyFinalizer]
            public static void Finalizer(Explosion __instance)
            {
                if (mineBlasts.Count > 0 && (object)__instance != null) mineBlasts.Remove(__instance);
            }

            [HarmonyTranspiler]
            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var list = new List<CodeInstruction>(instructions);
                BlastWired = SwapCalls(list,
                    new[] { EntityDamage(), AddBuff() },
                    new[] { AccessTools.Method(typeof(ScTrapImmunity), "BlastDamage"),
                            AccessTools.Method(typeof(ScTrapImmunity), "BlastBuff") },
                    new[] { 1, 1 }, true, "Explosion.AttackEntites");
                return list;
            }
        }

        private static bool InMineBlast(Explosion blast)
        {
            return mineBlasts.Count > 0 && (object)blast != null && mineBlasts.Contains(blast) && ScConfig.MemberTrapImmunity;
        }

        /// <summary>
        /// AttackEntites' DamageEntity (blast is the explosion itself): none on a member in a marked mine's blast.
        /// </summary>
        public static int BlastDamage(Entity e, DamageSource src, int strength, bool crit, float impulse, Explosion blast)
        {
            try
            {
                if (InMineBlast(blast))
                {
                    EntityAlive a = e as EntityAlive;
                    if ((object)a != null && ScNpc.IsFramework(a) && IsMember(a))
                    {
                        Vector3i pos = World.worldToBlockPos(blast.worldPos);
                        Note(a, TrapKind.Mine, "a land mine at " + pos, Key(TrapKind.Mine, pos), strength + " damage");
                        return 0;
                    }
                }
            }
            catch (Exception ex)
            {
                ScLog.Once("ti1-blast", ex);
            }
            return e.DamageEntity(src, strength, crit, impulse);
        }

        /// <summary>AttackEntites' AddBuff (the blast's buff actions): none on a member in a marked mine's blast.</summary>
        public static EntityBuffs.BuffStatus BlastBuff(EntityBuffs buffs, string name, int instigatorId, bool netSync,
                                                       bool fromElectrical, float duration, string instigatorItemName,
                                                       Explosion blast)
        {
            try
            {
                if (InMineBlast(blast) && buffs != null && IsMember(buffs.parent)) return EntityBuffs.BuffStatus.FailedImmune;
            }
            catch (Exception ex)
            {
                ScLog.Once("ti1-blast-buff", ex);
            }
            return buffs.AddBuff(name, instigatorId, netSync, fromElectrical, duration, instigatorItemName);
        }

        /// <summary>The electric fence: no shock on a member, no ETrapHit, no wear on the post. Round FF1: nor on anyone friendly to its owner, whatever the setting.</summary>
        [HarmonyPatch]
        public static class Patch_FenceTouch
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return Ready(FenceTarget(), "ElectricWireController.touched", "electric fences shock members");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return FenceTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(ElectricWireController __instance, Collider collider)
            {
                try
                {
                    if (__instance == null || collider == null) return true;
                    EntityAlive a = Touching(collider);
                    if ((object)a == null || !ScNpc.IsFramework(a)) return true;
                    if (!ScConfig.MemberTrapImmunity || !IsMember(a))
                        return __instance.TileEntityParent == null || !ScFriendlyFire.SparedByTrapOf(a, __instance.TileEntityParent.OwnerEntityID);
                    // counted only for a touch vanilla would shock her with: both posts powered, the wire whole, no shock on her
                    TileEntityPoweredMeleeTrap te = __instance.TileEntityParent;
                    bool live = te != null && __instance.TileEntityChild != null && te.IsPowered
                                && __instance.TileEntityChild.IsPowered
                                && __instance.HealthRatio >= __instance.brokenPercentage && __instance.buffActions != null
                                && !a.Electrocuted && a.Buffs.GetCustomVar("ShockImmunity") == 0f;
                    if (live)
                        Note(a, TrapKind.Fence, BlockName(te.blockValue.Block), Key(TrapKind.Fence, te.ToWorldPos()),
                             string.Join(", ", __instance.buffActions.ToArray()));
                    return false;
                }
                catch (Exception ex)
                {
                    ScLog.Once("ti1-fence", ex);
                    return true;
                }
            }
        }

        /// <summary>
        /// The fence's own lookup of the body a collider belongs to (ElectricWireController.touched, in its order).
        /// </summary>
        private static EntityAlive Touching(Collider c)
        {
            Transform t = c.transform;
            if (t == null) return null;
            EntityAlive a = t.GetComponent<EntityAlive>();
            if (a == null) a = t.GetComponentInParent<EntityAlive>();
            if (a == null && t.parent != null) a = t.parent.GetComponentInChildren<EntityAlive>();
            if (a == null) a = t.GetComponentInChildren<EntityAlive>();
            return a != null && a.IsAlive() ? a : null;
        }

        // ------------------------------------------------------------------ sc traps ----

        /// <summary>
        /// sc traps [id|name] (scl traps on a client): the setting, this machine's counts; with a body, whether it counts.
        /// </summary>
        public static void ConsoleCmd(List<string> p, Action<string> output)
        {
            ScConfig.EnsureParsed();
            output("[SC] traps TI1: " + ScConfig.TrapsLine());
            var sb = new System.Text.StringBuilder();
            for (int k = 1; k < KindCount; k++) sb.Append(k > 1 ? ", " : "").Append(KindNames[k]).Append(' ').Append(Spared[k]);
            output("[SC] trap hits refused on members this session (on this machine; at most one per member and trap a second): "
                   + sb);
            output("[SC] turrets passed a member by " + TurretLookedAway + " time(s); members stepped on a mine without setting it"
                   + " off " + MinesNotSetOff + " time(s); dart path " + (DartWired ? "wired" : "NOT wired (vanilla)")
                   + ", mine blast path " + (BlastWired ? "wired" : "NOT wired (vanilla)")
                   + (mineMarks.Count > 0 ? "; " + mineMarks.Count + " mine blast(s) marked" : ""));
            output("[SC] the electric fence is decided where its wire is drawn (single player, a host, each client - never a"
                   + " dedicated server): a client's own counts are under scl traps");
            long now = NowMs();
            foreach (KeyValuePair<int, Body> kv in bodies)
            {
                Body b = kv.Value;
                if (b.Hits == 0) continue;
                output("[SC]   " + b.Name + " (id " + kv.Key + "): " + b.Hits + " hit(s) refused, the last " + b.LastTrap + " ("
                       + KindName(b.LastKind) + (b.LastWhat.Length > 0 ? ", " + b.LastWhat : "") + ") "
                       + ((now - b.LastHitMs) / 1000).ToString(CultureInfo.InvariantCulture) + " s ago");
            }
            if (p == null || p.Count < 2) return;
            string key = p[1];
            World w = ScCommunity.World;
            EntityAlive e = null;
            int id;
            if (int.TryParse(key, out id)) e = w != null ? w.GetEntity(id) as EntityAlive : null;
            else if (ScRegistry.Ready)              // a client's mirrored copy too (scl traps <name>)
                foreach (Member m in ScRegistry.Members.Values)
                    if (m.Name != null && m.Name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        e = ScCommunity.FindNpc(m.Id);
                        break;
                    }
            if (e == null) { output("[SC] no loaded body '" + key + "' - sc traps [id|name]"); return; }
            string why = MemberWhy(e);
            output("[SC] " + ScCommunity.DisplayName(e) + " (id " + e.entityId + "): " + (why != null
                   ? "counts as a member (" + why + ") - "
                     + (ScConfig.MemberTrapImmunity ? "traps do not hurt her" : "MemberTrapImmunity is off: traps hurt her")
                   : "not a member (a player, an enclave's person, a hire, a prospect, a raider, a stranger or a dead body)"
                     + " - MemberTrapImmunity does not cover this body (a player's own turrets and traps still barely hurt friendly people)"));
        }
    }
}
#endif
