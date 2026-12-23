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
    /// Round wg2: the rounds of an SC body's gun - counted, kept, and fired the way the gun fires. From the user's test
    /// of round wg1 (2026-12-12, an EFTX save): a guard on watch with an EFTX Glock was resupplied 30 rounds about
    /// every minute and lost them all within the minute (with no target in sight), and the EFTX automatics fired one
    /// round at a time.
    ///
    /// A. The ledger (survivor bodies: members and stand-ins, never raiders). Per body: the rounds its gun fired
    /// (ItemActionRanged.ConsumeAmmo, one round a call, cross-checked by the shot effects ScNoise's ItemActionEffects
    /// postfix sees), its reloads (CompleteReload: how many rounds went into the gun in its hand), the reloads stopped
    /// (B) and its watch draws (ScArms, round wg1). ScAmmo's resupply line reports the window since that body's
    /// previous resupply: its rounds then and now everywhere (RoundsAll: ScAmmo.Rounds plus the gun's rounds off the
    /// hand - 0-XNPCCore's stored copy and magazine table, another toolbelt slot, the bag), so "gone" is what really
    /// left it, and the shots say how much of that was fired.
    ///
    /// B. Protection. A reload ends in AnimatorRangedReloadState.OnStateExit, which hands the action data it captured
    /// at the reload's start to CompleteReload. Its target is adr.invData.itemValue read at completion, which is
    /// whatever the slot holds NOW: ItemInventoryData.itemValue reads its ItemStack, the toolbelt slot's own
    /// (Hand.BindToolbelt), and ItemStackGrid.SetItem puts a new ItemValue into that same stack. So when the gun
    /// leaves her hand mid-reload (a swap - 0-XNPCCore's close-range melee, SC's own, another gun - or a stow; not
    /// 0-XNPCCore's dry failover, which waits out a reload and an empty bag), vanilla pours the gun's rounds from the
    /// bag into the melee weapon's Meta, or into an emptied slot - gone for good. The rule (InHand):
    /// the target is in her hand when it is the hand's own ItemValue (Inventory.holdingItemItemValue, the same object)
    /// and of the class the reloading action belongs to (ItemAction.item, or that class's Actions holds it). Anything
    /// else is an orphan, and the reload is cancelled (isReloadCancelled: vanilla's own cancel branch, so the flags,
    /// events and animator bools are reset as for any cancel) - the rounds stay in her bag. A direct CompleteReload
    /// call with an orphan target is skipped too. Plus the drain guard (WatchDrainHeld): a guard whose previous watch
    /// resupply of this gun is mostly gone while she fired fewer than a third of it gets no more resupplies for that
    /// gun this shift.
    ///
    /// C. EFTX automatics. 0-XNPCCore plans an NPC's bursts (GunBurstPlanFor) as automatic only for a burst count of 0;
    /// EFTX encodes full auto as a fire mode (Action0's FireMode{i} with IsFullAuto true, BurstRoundCount 1000), so its
    /// automatics were planned as semi-auto: one round, then a pause. For an SC body with such a gun in its selected
    /// mode, the plan is redone as automatic (GunBurstRules.Plan, the gun's RoundsPerMinute); presses come no faster
    /// than the gun's Delay (a press inside it would only start a burst that the release then ends); and a release ends
    /// a burst of more than 255 rounds (curBurstCount is a byte: vanilla never finishes one, so it never resets on
    /// release). Guns without fire modes, and fire modes that are not full auto, are left alone. Round E2 (the user:
    /// "with raiders firing EFTX automatics in bursts like survivors"): raiders too, now that they carry EFTX's guns -
    /// C runs for every SC body, survivor or raider (ScXnpc.IsBody); A's ledger and B's drain guard stay members-only.
    /// </summary>
    internal static class ScGunRounds
    {
        public static void Reset()
        {
            ledgers.Clear();
            drained.Clear();
            stopLogAt.Clear();
            promoted.Clear();
            shotSeen.Clear();
        }

        // ------------------------------------------------------------------ A: the ledger ----

        /// <summary>One body's window since its previous resupply (or since the ledger first saw it).</summary>
        private sealed class Ledger
        {
            public int Shots;          // ConsumeAmmo calls
            public int Effects;        // shot effects (ItemActionEffects with a firing state)
            public int Reloads;        // CompleteReload into the gun in its hand
            public int ReloadRounds;   // the rounds those put in
            public int Stopped;        // reloads into something not in its hand, stopped (B)
            public int Draws;          // watch draws (ScArms.WatchDrawn, round wg1)
            // its previous resupply
            public bool Had;
            public float At;
            public string Gun;
            public string Ammo;
            public int Given;
            public int After;          // its rounds everywhere right after it
            public bool Watch;         // given on watch
            public ulong Shift;        // Member.WatchStart then
        }

        private static readonly Dictionary<int, Ledger> ledgers = new Dictionary<int, Ledger>();

        /// <summary>A survivor body on the host (members and stand-ins; raiders are never resupplied).</summary>
        private static bool Tracked(EntityAlive e)
        {
            return e != null && !e.isEntityRemote && ScXnpc.IsBody(e) && !ScXnpc.IsRaiderClass(e.entityClass);
        }

        private static Ledger LedgerOf(int id)
        {
            Ledger l;
            if (ledgers.TryGetValue(id, out l)) return l;
            if (ledgers.Count >= 256) ledgers.Clear();
            l = new Ledger();
            ledgers[id] = l;
            return l;
        }

        /// <summary>
        /// Gun classes whose shots a hook has counted this session, on any entity - the player's shots too (delta check
        /// S1: survivors only left a guard whose gun never fired unguarded) (review: a gun whose shots neither
        /// hook sees would read "fired 0" and could trip the drain guard on a guard who fights) - WatchDrainHeld acts
        /// only for these.
        /// </summary>
        private static readonly HashSet<int> shotSeen = new HashSet<int>();

        private static void SeenShot(ItemClass ic)
        {
            if (ic != null && shotSeen.Count < 4096) shotSeen.Add(ic.Id);
        }

        /// <summary>ConsumeAmmo's postfix: one round fired.</summary>
        private static void NoteShot(ItemActionData d)
        {
            EntityAlive e = d != null && d.invData != null ? d.invData.holdingEntity : null;
            if (d != null && d.invData != null) SeenShot(d.invData.item);    // any shooter proves the hook sees this class
            if (!Tracked(e)) return;
            LedgerOf(e.entityId).Shots++;
            Patches_Xnpc.Count("wg2-shot");
        }

        /// <summary>
        /// ScNoise's shot-effects postfix, for any shooter (the player too): this gun class's shots are seen.
        /// </summary>
        internal static void NoteShotClass(ItemClass ic)
        {
            SeenShot(ic);
        }

        /// <summary>ScNoise's shot-effects postfix (a firing state, one a round): NoteShot's cross-check.</summary>
        internal static void NoteShotEffect(EntityAlive e)
        {
            if (!Tracked(e)) return;
            if (e.inventory != null) SeenShot(e.inventory.holdingItem);
            LedgerOf(e.entityId).Effects++;
            Patches_Xnpc.Count("wg2-shot-effect");
        }

        /// <summary>ScArms.WatchDrawn (round wg1): a guard took her gun out.</summary>
        internal static void NoteDraw(EntityAlive e)
        {
            if (Tracked(e)) LedgerOf(e.entityId).Draws++;
        }

        /// <summary>
        /// The gun's rounds everywhere: ScAmmo.Rounds (loose rounds, and the gun's magazine while it is in her hand, or
        /// her L&amp;L magazines) plus 'off' - its rounds off her hand (OffHand).
        /// </summary>
        internal static int RoundsAll(EntityAlive e, ItemClass gun, out int off)
        {
            off = OffHand(e, gun);
            return ScAmmo.Rounds(e, gun) + off;
        }

        /// <summary>
        /// The gun's rounds that ScAmmo.Rounds does not see. While the gun is not in her hand (another weapon out, or
        /// her hand stowed), its magazine is kept in one of several records: SCore's kit copy (itemsOnEnterGame),
        /// 0-XNPCCore's magazine table (the SdcsMagRounds_ cvar), its toolbelt slot (a stowed hand keeps the slot's
        /// Meta), a copy in her inventory window (0-XNPCCore saves into it when its Meta is 0) - the largest of them
        /// counts once (review SF3: summed, a stowed gun counted twice). Plus spare copies in the bag. In her hand, the
        /// magazine is ScAmmo.Rounds' and only the bag adds.
        /// </summary>
        private static int OffHand(EntityAlive e, ItemClass gun)
        {
            if (e == null || gun == null) return 0;
            int type = gun.Id, saved = 0;
            ItemValue held = e.inventory != null ? e.inventory.holdingItemItemValue : null;
            bool holding = held != null && !held.IsEmpty() && held.type == type;
            if (!holding)
            {
                if (e.itemsOnEnterGame != null)
                    foreach (ItemStack s in e.itemsOnEnterGame)
                        if (s != null && !s.IsEmpty() && s.itemValue != null && s.itemValue.type == type) saved = Math.Max(saved, s.itemValue.Meta);
                if (e.Buffs != null)
                    saved = Math.Max(saved, Mathf.RoundToInt(e.Buffs.GetCustomVar(NPCSdcsCharacters.Pure.GivenWeaponRules.TableRoundsCVar(type))));
                if (e.inventory != null)
                    for (int i = 0; i < e.inventory.Length; i++)
                    {
                        ItemStack s = e.inventory.GetItem(i);
                        if (s != null && !s.IsEmpty() && s.itemValue != null && s.itemValue.type == type && !ReferenceEquals(s.itemValue, held))
                            saved = Math.Max(saved, s.itemValue.Meta);
                    }
                try
                {
                    // delta check nit: Has first - GetOrCreate would make (and keep) a window for a body that has none
                    ItemStack[] window = HarvestManager.Has(e.entityId) ? HarvestManager.GetOrCreate(e.entityId).items : null;
                    if (window != null)
                        foreach (ItemStack s in window)
                            if (s != null && !s.IsEmpty() && s.itemValue != null && s.itemValue.type == type) saved = Math.Max(saved, s.itemValue.Meta);
                }
                catch (Exception ex) { ScLog.Once("wg2-offhand-window", ex); }
            }
            int n = Math.Max(0, saved);
            if (e.bag != null)
            {
                int inBag = 0;
                e.bag.PerformActionOnSlots(s =>
                {
                    if (s != null && !s.IsEmpty() && s.itemValue != null && s.itemValue.type == type) inBag += Math.Max(0, s.itemValue.Meta);
                });
                n += inBag;
            }
            return n;
        }

        /// <summary>
        /// ScAmmo, right after a resupply put rounds in (before = RoundsAll just before it, beforeOff its off-hand
        /// part): the text for the resupply line - the window since this body's previous resupply - and a new window
        /// starts.
        /// </summary>
        internal static string Resupplied(Member m, EntityAlive e, ItemClass gun, ItemValue ammo, int before, int beforeOff, int given)
        {
            if (!Tracked(e) || gun == null) return "";
            Ledger l = LedgerOf(e.entityId);
            float now = Time.time;
            string text = Window(e, l, gun, before, beforeOff, now);
            int off;
            l.Had = true;
            l.At = now;
            l.Gun = gun.GetItemName();
            l.Ammo = ammo != null && ammo.ItemClass != null ? ammo.ItemClass.GetItemName() : "?";
            l.Given = given;
            l.After = RoundsAll(e, gun, out off);
            l.Watch = ScWatch.OnWatch(m);
            l.Shift = m != null ? m.WatchStart : 0UL;
            l.Shots = l.Effects = l.Reloads = l.ReloadRounds = l.Stopped = l.Draws = 0;
            return text;
        }

        private static string Window(EntityAlive e, Ledger l, ItemClass gun, int before, int beforeOff, float now)
        {
            string her = ScRetreat.Her(e);
            var sb = new StringBuilder(" - round wg2, ");
            if (!l.Had) sb.Append(her).Append(" first resupply this session, counted so far: ");
            else if (!string.Equals(l.Gun, gun.GetItemName(), StringComparison.OrdinalIgnoreCase))
                sb.Append("since ").Append(her).Append(" previous resupply (for the ").Append(l.Gun).Append(", ").Append(F(now - l.At)).Append(" s ago): ");
            else
                sb.Append("since ").Append(her).Append(" previous resupply ").Append(F(now - l.At)).Append(" s ago: ").Append(l.Given).Append(" given, ")
                  .Append(l.After).Append(" rounds then, ").Append(before).Append(" just now (").Append(beforeOff)
                  .Append(" of them off ").Append(her).Append(" hand) - ").Append(l.After - before).Append(" gone; ");
            sb.Append(l.Shots).Append(" shot");
            if (l.Effects != l.Shots) sb.Append(" (").Append(l.Effects).Append(" shot effects)");
            sb.Append(", ").Append(l.Reloads).Append(" reload(s) into the gun in ").Append(her).Append(" hand (").Append(l.ReloadRounds).Append(" rounds), ")
              .Append(l.Stopped).Append(" reload(s) into something not in ").Append(her).Append(" hand stopped");
            if (l.Draws > 0) sb.Append(", drawn on watch ").Append(l.Draws).Append(" time(s)");
            return sb.ToString();
        }

        private static string F(float v) { return v.ToString("0", CultureInfo.InvariantCulture); }

        // ------------------------------------------------------------------ B: the drain guard ----

        private struct Drain { public ulong Shift; public string Gun; }
        private static readonly Dictionary<int, Drain> drained = new Dictionary<int, Drain>();

        /// <summary>
        /// ScAmmo, before a resupply of a member on watch: true holds it back. Once her previous resupply of this gun
        /// was given on watch in this same shift (Member.WatchStart), at least two thirds of it is gone (RoundsAll then
        /// and now) and she fired fewer than a third of it (the larger of the shots and the shot effects counted), she
        /// gets no more resupplies for that gun for the rest of the shift - counted wg2-watch-drain-stopped and logged
        /// once; every resupply held back after that counts wg2-watch-drain-held. Another gun or her next shift starts
        /// again. Only for a gun whose shots the counters have seen this session (shotSeen).
        /// </summary>
        internal static bool WatchDrainHeld(Member m, EntityAlive e, ItemClass gun)
        {
            if (m == null || gun == null || !ScWatch.OnWatch(m) || !Tracked(e)) return false;
            string name = gun.GetItemName();
            Drain d;
            if (drained.TryGetValue(e.entityId, out d))
            {
                if (d.Shift == m.WatchStart && string.Equals(d.Gun, name, StringComparison.OrdinalIgnoreCase))
                {
                    Patches_Xnpc.Count("wg2-watch-drain-held");
                    return true;
                }
                drained.Remove(e.entityId);
            }
            Ledger l;
            if (!ledgers.TryGetValue(e.entityId, out l) || !l.Had || !l.Watch || l.Shift != m.WatchStart || l.Given <= 0
                || !string.Equals(l.Gun, name, StringComparison.OrdinalIgnoreCase)) return false;
            int off;
            int now = RoundsAll(e, gun, out off);
            int gone = l.After - now, fired = Math.Max(l.Shots, l.Effects);
            if (gone * 3 < l.Given * 2 || fired * 3 >= l.Given) return false;
            if (!shotSeen.Contains(gun.Id))
            {
                // the counters have never seen this gun fire: "fired 0" may be a hook that misses it, not a drain
                Patches_Xnpc.Count("wg2-watch-drain-unverified");
                ScLog.OnceOut("wg2-drain-unverified-" + name, "drain guard (round wg2): " + ScRetreat.Name(e) + "'s " + name + " lost "
                              + gone + " of " + l.Given + " resupplied rounds with no shot counted, but no shot of a " + name
                              + " has been counted yet this session, by anyone - not held back (no shot of that gun counted to compare with)");
                return false;
            }
            if (drained.Count >= 256) drained.Clear();
            drained[e.entityId] = new Drain { Shift = m.WatchStart, Gun = name };
            Patches_Xnpc.Count("wg2-watch-drain-stopped");
            ScLog.Out(ScRetreat.Name(e) + " is on watch: the " + l.Given + " " + l.Ammo + " resupplied " + F(Time.time - l.At) + " s ago for "
                      + ScRetreat.Her(e) + " " + name + " are gone (" + l.After + " rounds then, " + now + " now) and " + ScRetreat.She(e)
                      + " fired " + fired + " - no more resupplies for that gun this shift (round wg2's drain guard; " + l.Reloads
                      + " reload(s) into the gun in " + ScRetreat.Her(e) + " hand, " + l.Stopped + " stopped)");
            return true;
        }

        // ------------------------------------------------------------------ B: reloads ----

        /// <summary>
        /// The rule: the reload's target (adr.invData.itemValue, the slot's item now) is the ItemValue in her hand, and
        /// of the class the reloading action belongs to. False (an orphan) for the melee weapon or another gun that
        /// replaced the gun in that slot, an emptied slot, a slot she is not holding, or her bare (stowed) hand.
        /// </summary>
        internal static bool InHand(EntityAlive e, ItemActionRanged.ItemActionDataRanged d, ItemAction action, out ItemValue target)
        {
            target = d != null && d.invData != null ? d.invData.itemValue : null;
            if (target == null || target.IsEmpty() || action == null || e == null || e.inventory == null) return false;
            if (!ReferenceEquals(target, e.inventory.holdingItemItemValue)) return false;
            ItemClass ic = target.ItemClass;
            if (ic == null) return false;
            if (ReferenceEquals(action.item, ic)) return true;
            if (ic.Actions != null)
                for (int i = 0; i < ic.Actions.Length; i++) if (ReferenceEquals(ic.Actions[i], action)) return true;
            return false;
        }

        private static readonly Dictionary<int, float> stopLogAt = new Dictionary<int, float>();
        private const float StopLogSeconds = 60f;

        /// <summary>An SC body's orphan reload stopped (exit: the reload state's cancel; else a direct call).</summary>
        private static void OrphanStopped(EntityAlive e, ItemActionRanged.ItemActionDataRanged d, ItemAction action, ItemValue target, bool exit)
        {
            Patches_Xnpc.Count(exit ? "wg2-reload-orphan-stopped" : "wg2-reload-orphan-skipped");
            if (Tracked(e)) LedgerOf(e.entityId).Stopped++;
            float now = Time.time, at;
            if (stopLogAt.TryGetValue(e.entityId, out at) && now - at < StopLogSeconds) return;
            if (stopLogAt.Count >= 256) stopLogAt.Clear();
            stopLogAt[e.entityId] = now;
            string gun = action != null && action.item != null ? action.item.GetItemName() : "gun";
            string slot = target == null || target.IsEmpty() || target.ItemClass == null ? "nothing" : "the " + target.ItemClass.GetItemName();
            ItemValue held = e.inventory != null ? e.inventory.holdingItemItemValue : null;
            string hand = held == null || held.IsEmpty() || held.ItemClass == null ? "nothing" : "the " + held.ItemClass.GetItemName();
            int idx = d != null && d.invData != null ? d.invData.slotIdx : -1;
            ScLog.Out(ScRetreat.Name(e) + ": a reload of " + ScRetreat.Her(e) + " " + gun + " ended with " + slot + " in the slot it was loading (slot "
                      + idx + "; " + ScRetreat.She(e) + " holds " + hand + ") - " + (exit ? "stopped" : "skipped")
                      + ", the rounds stay in " + ScRetreat.Her(e) + " bag (round wg2)");
        }

        /// <summary>The reload state's exit: an orphan's reload is cancelled before vanilla completes it.</summary>
        public static MethodBase ReloadExitTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AnimatorRangedReloadState), "OnStateExit", new[] { typeof(Animator), typeof(AnimatorStateInfo), typeof(int) });
        }

        public static MethodBase CompleteReloadTarget()
        {
            return AccessTools.DeclaredMethod(typeof(ItemActionRanged), "CompleteReload", new[] { typeof(ItemActionRanged.ItemActionDataRanged) });
        }

        public static MethodBase ConsumeAmmoTarget()
        {
            return AccessTools.DeclaredMethod(typeof(ItemActionRanged), "ConsumeAmmo", new[] { typeof(ItemActionData) });
        }

        public static MethodBase ExecuteActionTarget()
        {
            return AccessTools.DeclaredMethod(typeof(ItemActionRanged), "ExecuteAction", new[] { typeof(ItemActionData), typeof(bool) });
        }

        /// <summary>A Prepare's lookup, fail-loud: an error names the target and what stays off.</summary>
        private static bool Bind(Func<MethodBase> target, string label, string effect)
        {
            try
            {
                if (target() != null) return true;
                ScLog.Err(label + " not found (game or 0-XNPCCore update?) - " + effect);
            }
            catch (Exception ex)
            {
                ScLog.Once("wg2-bind-" + label, ex);
            }
            return false;
        }

        /// <summary>
        /// B: the reload state's exit (AnimatorRangedReloadState.OnStateExit, the only vanilla caller of
        /// CompleteReload). For an SC body on the host whose reload target is an orphan (InHand), the reload is
        /// cancelled before vanilla reads the flag: its cancel branch skips CompleteReload (a launcher's loaded
        /// projectiles are deleted, as on any cancel) and every reset after it runs as usual, so neither vanilla,
        /// 0-XNPCCore's watchdogs nor L&amp;L see a reload left open. Locked &amp; Loaded's CompleteReload prefix (its
        /// magazine swap) is not reached either.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_ReloadExit
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return Bind(ReloadExitTarget, "AnimatorRangedReloadState.OnStateExit",
                            "a reload that ends with the gun out of an SC body's hand still loads into that slot (round wg2)");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return ReloadExitTarget(); }

            [HarmonyPrefix]
            public static void Prefix(AnimatorRangedReloadState __instance)
            {
                try
                {
                    ItemActionRanged.ItemActionDataRanged d = __instance != null ? __instance.actionData : null;
                    if (d == null || d.isReloadCancelled || d.invData == null) return;
                    EntityAlive e = d.invData.holdingEntity;
                    if (e == null || e.isEntityRemote || !ScXnpc.IsBody(e)) return;
                    ItemValue target;
                    if (InHand(e, d, __instance.actionRanged, out target)) return;
                    d.isReloadCancelled = true;
                    OrphanStopped(e, d, __instance.actionRanged, target, true);
                }
                catch (Exception ex)
                {
                    ScLog.Once("wg2-reload-exit", ex);
                }
            }
        }

        /// <summary>CompleteReload's prefix: the target and its count before (the postfix counts the rounds).</summary>
        public sealed class ReloadSeen { public ItemValue Target; public int Meta; }

        /// <summary>
        /// A+B: CompleteReload. The prefix runs ahead of Locked &amp; Loaded's magazine swap (Priority.First,
        /// HarmonyBefore its id), so the count before is the gun's own; the postfix counts the rounds that went in
        /// (vanilla's or the swap's). A direct call (not through the reload state, which B cancels first) whose target
        /// is an orphan is skipped - the rounds stay in the bag. Known callers never do that (0-XNPCCore's
        /// dedicated-server force-complete passes the held gun's data); L&amp;L's prefix does not read __runOriginal,
        /// so an L&amp;L magazine swap may still run there.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_CompleteReload
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return Bind(CompleteReloadTarget, "ItemActionRanged.CompleteReload",
                            "an SC body's reloads are not counted, and a direct orphan reload is not skipped (round wg2)");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return CompleteReloadTarget(); }

            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            [HarmonyBefore(ScMags.HarmonyId)]
            public static bool Prefix(ItemActionRanged __instance, ItemActionRanged.ItemActionDataRanged __0, out ReloadSeen __state)
            {
                __state = null;
                try
                {
                    if (__0 == null || __0.invData == null) return true;
                    EntityAlive e = __0.invData.holdingEntity;
                    if (e == null || e.isEntityRemote || !ScXnpc.IsBody(e)) return true;
                    ItemValue target;
                    if (!InHand(e, __0, __instance, out target))
                    {
                        OrphanStopped(e, __0, __instance, target, false);
                        return false;
                    }
                    __state = new ReloadSeen { Target = target, Meta = target.Meta };
                }
                catch (Exception ex)
                {
                    ScLog.Once("wg2-complete-reload", ex);
                }
                return true;
            }

            [HarmonyPostfix]
            public static void Postfix(ItemActionRanged.ItemActionDataRanged __0, ReloadSeen __state)
            {
                if (__state == null) return;
                try
                {
                    EntityAlive e = __0 != null && __0.invData != null ? __0.invData.holdingEntity : null;
                    Patches_Xnpc.Count("wg2-reload-in-hand");
                    if (!Tracked(e)) return;
                    Ledger l = LedgerOf(e.entityId);
                    l.Reloads++;
                    l.ReloadRounds += Math.Max(0, __state.Target.Meta - __state.Meta);
                }
                catch (Exception ex)
                {
                    ScLog.Once("wg2-complete-reload-post", ex);
                }
            }
        }

        /// <summary>
        /// A: every round an SC survivor body's gun fires (ItemActionRanged.ConsumeAmmo: TryExecuteAction calls it once
        /// a round, before the shot). An override that does not call the base (a launcher counts its burst off at once)
        /// is not seen here; the shot effects (NoteShotEffect) are the cross-check.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_ConsumeAmmo
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return Bind(ConsumeAmmoTarget, "ItemActionRanged.ConsumeAmmo", "an SC body's shots are counted from the shot effects only (round wg2)");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return ConsumeAmmoTarget(); }

            [HarmonyPostfix]
            public static void Postfix(ItemActionData __0)
            {
                try { NoteShot(__0); }
                catch (Exception ex) { ScLog.Once("wg2-consume-ammo", ex); }
            }
        }

        // ------------------------------------------------------------------ C: EFTX automatics ----

        /// <summary>Bodies whose held gun was planned automatic here, and its class (the press gate's test).</summary>
        private static readonly Dictionary<int, ItemClass> promoted = new Dictionary<int, ItemClass>();

        private static FieldInfo fAutomatic, fRounds, fPause, fRps, fHeldItem;
        private static MethodInfo gAuto, gSemi, gWindow;
        private static bool burstTried, burstBound;

        public static MethodBase PlanForTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "GunBurstPlanFor", new[] { typeof(EntityAlive), typeof(ItemActionRanged) });
        }

        public static MethodBase SkipPressTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "GunBurstShouldSkipPress", new[] { typeof(EntityAlive) });
        }

        /// <summary>
        /// 0-XNPCCore's burst plan fields (private) and its three settings (internal static properties), by name; a
        /// miss is an error line at start-up, and the promotion stays off.
        /// </summary>
        private static bool BindBurst()
        {
            if (burstTried) return burstBound;
            burstTried = true;
            try
            {
                Type t = typeof(AvatarSdcsNpcController);
                var missing = new List<string>();
                fAutomatic = Field(t, "gunBurstAutomatic", typeof(bool), missing);
                fRounds = Field(t, "gunBurstPlannedRounds", typeof(int), missing);
                fPause = Field(t, "gunBurstPlannedPause", typeof(float), missing);
                fRps = Field(t, "gunBurstRoundsPerSecond", typeof(float), missing);
                fHeldItem = Field(t, "gunBurstHeldItem", typeof(ItemClass), missing);      // round NB1 (review)
                gAuto = Getter(t, "GunBurstTargetRpsAuto", missing);
                gSemi = Getter(t, "GunBurstTargetRpsSemi", missing);
                gWindow = Getter(t, "GunBurstWindow", missing);
                burstBound = missing.Count == 0;
                if (!burstBound)
                    ScLog.Err("EFTX automatics (round wg2): 0-XNPCCore's burst plan " + string.Join(", ", missing.ToArray())
                              + " not found (0-XNPCCore update?) - SC's bodies fire EFTX automatics as 0-XNPCCore plans them");
            }
            catch (Exception ex)
            {
                ScLog.Once("wg2-bind-burst", ex);
                burstBound = false;
            }
            return burstBound;
        }

        private static FieldInfo Field(Type t, string name, Type type, List<string> missing)
        {
            FieldInfo f = AccessTools.DeclaredField(t, name);
            if (f == null || f.IsStatic || f.FieldType != type) { missing.Add(name); return null; }
            return f;
        }

        private static MethodInfo Getter(Type t, string name, List<string> missing)
        {
            PropertyInfo p = t.GetProperty(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            MethodInfo g = p != null ? p.GetGetMethod(true) : null;
            if (g == null || g.ReturnType != typeof(float)) { missing.Add(name); return null; }
            return g;
        }

        /// <summary>
        /// The gun's selected fire mode is full auto: Action0's FireMode{mode} block (EFTX, KFLib's FireModeSelector)
        /// says IsFullAuto true. The mode is the item's int metadata whose key names FireMode (0 when it has none yet).
        /// False for a gun with no FireMode blocks.
        /// </summary>
        internal static bool FullAutoMode(ItemActionRanged ranged, ItemValue iv, out int mode)
        {
            mode = 0;
            DynamicProperties p = ranged != null ? ranged.Properties : null;
            if (p == null || p.Classes == null || p.Classes.Count == 0 || !p.Classes.ContainsKey("FireMode0")) return false;
            string key = null;
            bool unread = false;
            if (iv != null && iv.Metadata != null)
                foreach (string k in iv.Metadata.Keys)
                {
                    int v;
                    if (k == null || k.IndexOf("FireMode", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (!iv.TryGetMetadata(k, out v)) { unread = true; continue; }
                    key = k;
                    mode = v;
                    break;
                }
            if (iv != null && iv.ItemClass != null)
                ScLog.OnceOut("wg2-firemode-" + iv.ItemClass.GetItemName(), "EFTX fire modes (round wg2): " + iv.ItemClass.GetItemName()
                              + " in an SC body's hand has metadata [" + (iv.Metadata != null ? string.Join(", ", new List<string>(iv.Metadata.Keys).ToArray()) : "")
                              + "]; fire mode " + mode + (key != null ? " read from '" + key + "'" : unread ? " (a fire-mode key that is no int: left as 0-XNPCCore plans it)" : " (no fire-mode key yet)"));
            if (key == null && unread) return false;    // review nit: a mode we cannot read is not taken for full auto
            DynamicProperties fm;
            string full;
            return p.Classes.TryGetValue("FireMode" + mode, out fm) && fm != null && fm.Values != null
                   && fm.Values.TryGetValue("IsFullAuto", out full) && full != null && string.Equals(full.Trim(), "true", StringComparison.OrdinalIgnoreCase);
        }

        private static ItemActionRanged.ItemActionDataRanged HeldRanged(EntityAlive e)
        {
            ItemInventoryData inv = e != null && e.inventory != null ? e.inventory.holdingItemData : null;
            return inv != null && inv.actionData != null && inv.actionData.Count > 0 ? inv.actionData[0] as ItemActionRanged.ItemActionDataRanged : null;
        }

        /// <summary>Rounds a second: RoundsPerMinute (as OnHoldingUpdate reads it), else 1 / OriginalDelay.</summary>
        private static float RoundsPerSecond(EntityAlive e, ItemValue iv, ItemActionRanged.ItemActionDataRanged adr)
        {
            float od = adr != null ? adr.OriginalDelay : 0f;
            if (od <= 0f) return 0f;
            float rpm = EffectManager.GetValue(PassiveEffects.RoundsPerMinute, iv, 60f / od, e);
            if (rpm > 0f && !float.IsNaN(rpm) && !float.IsInfinity(rpm)) return rpm / 60f;
            return 1f / od;
        }

        /// <summary>GunBurstPlanFor's postfix: an SC body's EFTX gun in full-auto mode planned automatic.</summary>
        private static void Promote(object ctl, EntityAlive e, ItemActionRanged ranged)
        {
            if (ctl == null || e == null || ranged == null || e.isEntityRemote || !ScXnpc.IsBody(e) || !burstBound) return;
            promoted.Remove(e.entityId);
            // round E2: raiders as well (review SF2's raider skip is gone: the user wants raiders' EFTX automatics
            // in bursts)
            if ((bool)fAutomatic.GetValue(ctl)) return;          // 0-XNPCCore's own automatic: a burst count of 0
            ItemValue iv = e.inventory != null ? e.inventory.holdingItemItemValue : null;
            if (iv == null || iv.IsEmpty() || iv.ItemClass == null) return;
            int mode;
            if (!FullAutoMode(ranged, iv, out mode)) return;
            float rps = RoundsPerSecond(e, iv, HeldRanged(e));
            if (rps <= 0f) rps = (float)fRps.GetValue(ctl);               // 0-XNPCCore's own 1 / Delay
            if (rps <= 0f) return;
            int was = (int)fRounds.GetValue(ctl);
            float wasPause = (float)fPause.GetValue(ctl);
            int rounds;
            float pause;
            NPCSdcsCharacters.Pure.GunBurstRules.Plan(rps, true, (float)gAuto.Invoke(null, null), (float)gSemi.Invoke(null, null),
                                                      (float)gWindow.Invoke(null, null), out rounds, out pause);
            fAutomatic.SetValue(ctl, true);
            fRounds.SetValue(ctl, rounds);
            fPause.SetValue(ctl, pause);
            fRps.SetValue(ctl, rps);
            if (promoted.Count >= 256) promoted.Clear();
            promoted[e.entityId] = iv.ItemClass;
            Patches_Xnpc.Count("wg2-auto-promoted");
            string gun = iv.ItemClass.GetItemName();
            ScLog.OnceOut("wg2-auto-" + gun, "EFTX automatic (round wg2): " + gun + " (fire mode " + mode + ", full auto) on SC's bodies fires "
                          + (rounds > 0 ? "bursts of " + rounds + " at " + rps.ToString("0.#", CultureInfo.InvariantCulture) + " rounds a second, "
                                          + pause.ToString("0.##", CultureInfo.InvariantCulture) + " s apart" : "freely")
                          + " (0-XNPCCore planned it as semi-auto: " + was + " round(s), " + wasPause.ToString("0.##", CultureInfo.InvariantCulture) + " s apart)");
        }

        /// <summary>
        /// C: 0-XNPCCore's burst plan (AvatarSdcsNpcController.GunBurstPlanFor, private; it runs when the held item
        /// changes, from the press gate and the release count). For an SC body holding a gun whose selected fire mode
        /// is full auto and that 0-XNPCCore planned as semi-auto, the plan is made again as automatic:
        /// GunBurstRules.Plan with the gun's rounds a second and 0-XNPCCore's own targets and window (an MP5 at 800
        /// RPM: bursts of 7, about 3 s apart). Counted wg2-auto-promoted; logged once per gun.
        /// Round NB1 (review): 0-XNPCCore plans once per held item and keeps it, and a plan made before the gun is in the hand
        /// (ScDress: its model on its way, or a switch is running; StartHolding sets the rate) has no rate and no pause, or another
        /// weapon's - that gun then fired as fast as it was pressed until another gun was held. Such a plan is forgotten, and the next
        /// press makes it again.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_AutoPlan
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return Bind(PlanForTarget, "AvatarSdcsNpcController.GunBurstPlanFor",
                            "SC's bodies fire EFTX automatics one round at a time (round wg2)") && BindBurst();
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return PlanForTarget(); }

            [HarmonyPostfix]
            public static void Postfix(object __instance, EntityAlive __0, ItemActionRanged __1)
            {
                try
                {
                    ItemActionRanged.ItemActionDataRanged d = HeldRanged(__0);
                    bool unseen = d == null || d.Delay <= 0f && d.OriginalDelay <= 0f || !ScDress.BuiltForIt(__0.inventory.holdingItemData);
                    if (burstBound && unseen && ScXnpc.IsBody(__0)) { fHeldItem.SetValue(__instance, null); return; }
                    Promote(__instance, __0, __1);
                }
                catch (Exception ex) { ScLog.Once("wg2-auto-plan", ex); }
            }
        }

        /// <summary>
        /// C: 0-XNPCCore's press gate (GunBurstShouldSkipPress, public; its own bookkeeping runs first). For a promoted
        /// gun still in the hand, a press inside the gun's Delay since its last shot is skipped too
        /// (wg2-auto-press-early): vanilla would refuse the shot but still mark a burst started, which the release then
        /// ends - a press spent with no round, and 0-XNPCCore's release count sees none either.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_AutoPress
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return Bind(SkipPressTarget, "AvatarSdcsNpcController.GunBurstShouldSkipPress",
                            "EFTX automatics on SC's bodies are pressed faster than they fire (round wg2)");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return SkipPressTarget(); }

            [HarmonyPostfix]
            public static void Postfix(EntityAlive __0, ref bool __result)
            {
                try
                {
                    if (__result || __0 == null || promoted.Count == 0) return;
                    ItemClass ic;
                    if (!promoted.TryGetValue(__0.entityId, out ic) || __0.inventory == null || !ReferenceEquals(ic, __0.inventory.holdingItem)) return;
                    ItemActionRanged.ItemActionDataRanged adr = HeldRanged(__0);
                    if (adr == null || adr.Delay <= 0f || Time.time - adr.m_LastShotTime >= adr.Delay) return;
                    __result = true;
                    Patches_Xnpc.Count("wg2-auto-press-early");
                }
                catch (Exception ex)
                {
                    ScLog.Once("wg2-auto-press", ex);
                }
            }
        }

        /// <summary>
        /// C: the release (ItemActionRanged.ExecuteAction with _bReleased). Vanilla resets a burst on release only once
        /// it finished, and a burst count above 255 (EFTX's 1000) never finishes: curBurstCount is a byte. For an SC
        /// body on the host, a running burst of such a gun is reset on release (wg2-auto-release-reset), so the gun
        /// stops when 0-XNPCCore lets go of the trigger; vanilla's OnHoldingUpdate then releases the trigger state
        /// after 2 x Delay. Every other holder, and finite bursts (1, 3), are left to vanilla.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_AutoRelease
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return Bind(ExecuteActionTarget, "ItemActionRanged.ExecuteAction",
                            "an EFTX automatic on an SC body may keep firing after its burst (round wg2)");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return ExecuteActionTarget(); }

            [HarmonyPostfix]
            public static void Postfix(ItemActionRanged __instance, ItemActionData __0, bool __1)
            {
                if (!__1) return;
                try
                {
                    ItemActionRanged.ItemActionDataRanged d = __0 as ItemActionRanged.ItemActionDataRanged;
                    if (d == null || !d.burstShotStarted || d.burstShotFinished || d.invData == null) return;
                    EntityAlive e = d.invData.holdingEntity;
                    if (e == null || e.isEntityRemote || !ScXnpc.IsBody(e) || __instance.GetBurstCount(d) <= byte.MaxValue) return;
                    __instance.ResetBurstShot(d);
                    Patches_Xnpc.Count("wg2-auto-release-reset");
                }
                catch (Exception ex)
                {
                    ScLog.Once("wg2-auto-release", ex);
                }
            }
        }
    }
}
