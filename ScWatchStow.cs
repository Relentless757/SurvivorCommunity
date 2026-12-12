using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round wg3: a guard on watch whose weapon was put away for a talk takes it back out once the talk is over.  From
    /// the user's test of round wg2: Mike, put on watch with a shotgun, stood bare-handed for a while before he took it
    /// out. Voice Control stows an NPC's weapon while a talk (or the member panel, round mt1's hold) is open with them
    /// and for its ChatWeaponGraceSeconds (20 s) after; 0-XNPCCore holds that as its chat stow (SdcsChatHolster: the
    /// hand in vanilla's Bare mode, meleeHandPlayer in it) and draws again when the grace ends, or at once for an
    /// attack or revenge target (HolsterRules.ShouldForceDraw). A bare-handed guard picks no target at range (each of
    /// the pack's attacks needs a gun in hand), so nothing drew early; and round wg1's watch draw (ScArms.HoldHand)
    /// waits under any stowed hand (its review's SF1: an equip under the stow fights it, and 0-XNPCCore's
    /// SdcsMagSaveHeld then reads the bare hand, so the gun's loaded rounds are not saved before the swap).  Now, for a
    /// guard on watch with a stowed hand, every TrySeconds: when the stow is 0-XNPCCore's chat stow
    /// (SdcsChatHolsterStowed) and nothing still wants it - no station stow (SdcsStationStowHolds: a crafting station,
    /// a station stay), no loot pose (SdcsLootStowHolds), no clip holding the hand (SdcsClipHoldsHand), no talk or
    /// panel open with the guard (TalkOpen) - 0-XNPCCore's own public SdcsForceChatDraw ends it: its chat draw
    /// (SdcsHandDraw, which loads the gun's magazine back from its table: SdcsMagBareLoad), the very draw the end of
    /// Voice Control's grace makes, only sooner. HoldHand's rules then run on the hand as usual (the gun drawn if her
    /// melee weapon came back). An order to put it away (Voice Control's holster order: 0-XNPCCore's SdcsHolsterStow,
    /// its private sdcsHolsterSpike until SdcsHolsterOff - set even when the order lands on a hand a talk already
    /// stowed, review SF1) and any other stow are waited out as before. A stow that comes back within ReturnSeconds of
    /// an end with no talk open (a new talk is not a return: review SF3), StowReturns times in one shift, is left alone
    /// for the rest of that shift. Host only (HoldHand runs there), main thread. The log cannot say what stowed the
    /// hand (the user's test: a talk is likely, 0-XNPCCore's loot pose or a clip fit too), so the lines name what this
    /// sees: logged once per shift per guard, the first stow ended (and whether a talk was open during it), the first
    /// wait and its reason, how long a waited-out stow lasted and its last reason. Counters: wg3-watch-stow-ended,
    /// wg3-watch-stow-wait, wg3-watch-stow-back, wg3-watch-stow-gave-up.
    /// </summary>
    internal static class ScWatchStow
    {
        private const float TrySeconds = 2f;
        private const float ReturnSeconds = 30f;
        private const int StowReturns = 3;

        private sealed class State
        {
            public ulong Shift;
            public float NextAt;
            public float EndedAt = -1f;
            public float StowSince = -1f;
            public int Ended, Back;
            public bool GaveUp, LoggedEnd, LoggedWait, LoggedLasted, TalkSeen, OrderAtStart;
            public string WaitWhy;
        }

        private static readonly Dictionary<int, State> states = new Dictionary<int, State>();

        private static bool bindTried, bindOk;
        private static MethodInfo chatStowed, stationHolds, lootHolds, clipHolds;
        private static FieldInfo holsterOrder;
        private static bool vcTried;
        private static MethodInfo vcTryGet, vcPause;

        /// <summary>Every machine, at world start (ModApi): the per-guard states.</summary>
        internal static void Reset()
        {
            states.Clear();
        }

        private static State StateOf(EntityAlive e, ulong shift)
        {
            State s;
            if (!states.TryGetValue(e.entityId, out s) || s.Shift != shift)
            {
                if (states.Count > 256) states.Clear();
                s = new State { Shift = shift };
                states[e.entityId] = s;
            }
            return s;
        }

        /// <summary>
        /// HoldHand, a guard on watch with a stowed hand. True when 0-XNPCCore's chat draw ran (the hand comes out over
        /// its 0.2 s draw; the next tick's rules take it from there).
        /// </summary>
        internal static bool Stowed(AvatarSdcsNpcController c, EntityAlive e, ulong shift, float now)
        {
            try
            {
                if (c == null || e == null || e.isEntityRemote) return false;
                State s = StateOf(e, shift);
                if (s.StowSince < 0f)
                {
                    s.StowSince = now;
                    s.TalkSeen = false;
                    // delta check SF-d1: the order flag as this stow begins - one set before it is stale for this stow
                    s.OrderAtStart = Bind() && Spike(c);
                }
                if (now < s.NextAt) return false;
                s.NextAt = now + TrySeconds;
                // review SF3: a talk or panel open now is a new stow of its own, not ours coming back
                string talk = TalkOpen(e);
                if (talk != null)
                {
                    s.TalkSeen = true;
                    s.EndedAt = -1f;
                }
                // the stow came back soon after an end of ours with no talk open (Voice Control again, or a rule we do
                // not see)
                else if (s.EndedAt >= 0f)
                {
                    bool back = now - s.EndedAt <= ReturnSeconds;
                    s.EndedAt = -1f;
                    if (back)
                    {
                        s.Back++;
                        Patches_Xnpc.Count("wg3-watch-stow-back");
                        if (s.Back >= StowReturns && !s.GaveUp)
                        {
                            s.GaveUp = true;
                            Patches_Xnpc.Count("wg3-watch-stow-gave-up");
                            ScLog.Out(ScRetreat.Name(e) + " is on watch: " + ScRetreat.Her(e) + " weapon was put away again " + s.Back
                                      + " times right after " + ScRetreat.She(e) + " took it out - it stays away until whatever stows it lets go, for the rest of this shift (round wg3)");
                        }
                    }
                }
                string why = WaitWhy(c, e, s, talk);
                if (why != null)
                {
                    Patches_Xnpc.Count("wg3-watch-stow-wait");
                    if (!s.LoggedWait || why != s.WaitWhy)
                    {
                        if (!s.LoggedWait)
                            ScLog.Out(ScRetreat.Name(e) + " is on watch with " + ScRetreat.Her(e) + " weapon put away (" + why + ") - "
                                      + ScRetreat.She(e) + " takes it out when that ends (round wg3)");
                        else ScLog.Verbose(ScRetreat.Name(e) + "'s weapon stays put away on watch: " + why + " (round wg3)");
                        s.LoggedWait = true;
                        s.WaitWhy = why;
                    }
                    return false;
                }
                ForceDraw(c);
                s.Ended++;
                s.EndedAt = now;
                s.StowSince = -1f;
                Patches_Xnpc.Count("wg3-watch-stow-ended");
                if (!s.LoggedEnd)
                {
                    s.LoggedEnd = true;
                    // review nit: say what was seen - a talk open during this stow, or not (then Voice Control's grace
                    // after an earlier talk, or another 0-XNPCCore chat stow nothing holds any more)
                    ScLog.Out(ScRetreat.Name(e) + " is on watch: " + ScRetreat.Her(e) + " weapon was put away ("
                              + (s.TalkSeen ? "for a talk, now over" : "0-XNPCCore's talk stow, with no talk open on " + ScRetreat.HerObj(e) + " now or since SC first saw it, and no order, station, loot pose or clip holding it")
                              + ") - " + ScRetreat.She(e) + " takes it back out now, not when Voice Control's grace ends (round wg3)");
                }
                return true;
            }
            catch (Exception ex)
            {
                ScLog.Once("wg3-watch-stow", ex);
                return false;
            }
        }

        /// <summary>
        /// 0-XNPCCore's public SdcsForceChatDraw, in a method of its own: were it gone (an update), the error lands in
        /// the caller's catch at the first call instead of in HoldHand (refcheck checks it at every build).
        /// </summary>
        private static void ForceDraw(AvatarSdcsNpcController c)
        {
            c.SdcsForceChatDraw("sc-watch");
        }

        /// <summary>
        /// HoldHand, a guard on watch whose hand is not stowed: a stow we waited out ended by itself - how long it
        /// lasted, logged once per shift. Cheap when nothing waits.
        /// </summary>
        internal static void NotStowed(EntityAlive e, float now)
        {
            if (states.Count == 0 || e == null) return;
            State s;
            if (!states.TryGetValue(e.entityId, out s) || s.StowSince < 0f) return;
            float lasted = now - s.StowSince;
            s.StowSince = -1f;
            if (s.LoggedLasted || !s.LoggedWait) return;
            s.LoggedLasted = true;
            ScLog.Out(ScRetreat.Name(e) + " is on watch: " + ScRetreat.Her(e) + " weapon is out again after "
                      + lasted.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " s put away (the last reason: " + (s.WaitWhy ?? "?") + ") (round wg3)");
        }

        /// <summary>Why the stow must stand, or null when 0-XNPCCore's chat stow may end now.</summary>
        private static string WaitWhy(AvatarSdcsNpcController c, EntityAlive e, State s, string talk)
        {
            if (s.GaveUp) return "it came back " + s.Back + " times this shift";
            if (!Bind()) return "SC cannot read 0-XNPCCore's stow state";
            // review SF1, delta check SF-d1: 0-XNPCCore clears sdcsHolsterSpike only at Voice Control's "off" (and
            // death), not when anything else undoes the order (an equip, its re-arm, a draw of ours) - so it counts for
            // the order's own stow (no chat flag: a stow order on a hand no talk held), or when set during this stow
            // (an order in the middle of a talk); a flag already up as a talk's stow began is stale and does not hold
            // it
            bool spike = Spike(c), chat = Flag(chatStowed, c);
            if (spike && (!s.OrderAtStart || !chat)) return "an order to put it away";
            if (!chat) return "not a talk's stow: 0-XNPCCore's own";
            if (Flag(stationHolds, c)) return "0-XNPCCore's station stow";
            if (Flag(lootHolds, c)) return "0-XNPCCore's loot pose";
            if (Flag(clipHolds, c)) return "a clip plays on " + ScRetreat.Her(e) + " hands";
            return talk;
        }

        /// <summary>
        /// A talk or a panel open with her: Voice Control's interaction hold, the dialog or SC's member panel.
        /// </summary>
        private static string TalkOpen(EntityAlive e)
        {
            if (XUiC_ScMemberInvGroup.HoldsNpc(e.entityId)) return ScRetreat.Her(e) + " member panel is open";
            if (ScPanelHold.HoldsNpc(e.entityId)) return "a player has " + ScRetreat.Her(e) + " member panel open";
            LocalPlayerUI ui = LocalPlayerUI.GetUIForPrimaryPlayer();
            if (ui != null && ui.windowManager != null && ui.xui != null && ui.xui.Dialog != null
                && ReferenceEquals(ui.xui.Dialog.Respondent, e) && ui.windowManager.IsWindowOpen("dialog"))
                return "you are talking with " + ScRetreat.HerObj(e);
            bool? pause = VcPause(e);
            if (pause == true) return "Voice Control holds " + ScRetreat.HerObj(e) + " for a talk";
            return null;
        }

        /// <summary>
        /// Voice Control's NPCChatComponent.ChatPauseActive for her (its interaction hold: a chat, a dialog, a trade, a
        /// harvest window, a remote player's chat window), through ChatComponentManager.TryGet - null without Voice
        /// Control or a component for her.
        /// </summary>
        private static bool? VcPause(EntityAlive e)
        {
            if (!vcTried)
            {
                vcTried = true;
                try
                {
                    Type mgr = ScTypes.Find("XNPCVoiceControl.Core.ChatComponentManager");
                    Type comp = ScTypes.Find("XNPCVoiceControl.NPCChatComponent");
                    if (mgr == null || comp == null)
                        ScLog.Out("watch (round wg3): Voice Control's ChatComponentManager or NPCChatComponent is not there (not installed, or "
                                  + "renamed) - a guard's talk stow is ended without Voice Control's talk hold check (the dialog and the "
                                  + "member panel still count)");
                    else
                    {
                        vcTryGet = AccessTools.DeclaredMethod(mgr, "TryGet", new[] { typeof(int), comp.MakeByRefType() });
                        vcPause = AccessTools.PropertyGetter(comp, "ChatPauseActive");
                        if (vcTryGet == null || vcPause == null || vcPause.ReturnType != typeof(bool))
                        {
                            vcTryGet = vcPause = null;
                            ScLog.Err("watch (round wg3): Voice Control's ChatComponentManager.TryGet(int, out NPCChatComponent) or "
                                      + "NPCChatComponent.ChatPauseActive is not there (Voice Control update?) - a guard's talk stow is ended "
                                      + "without that check (the dialog and the member panel still count)");
                        }
                    }
                }
                catch (Exception ex) { ScLog.Once("wg3-bind-vc", ex); vcTryGet = vcPause = null; }
            }
            if (vcTryGet == null || vcPause == null) return null;
            try
            {
                object[] args = { e.entityId, null };
                object ok = vcTryGet.Invoke(null, args);
                if (!(ok is bool) || !(bool)ok || args[1] == null) return null;
                object v = vcPause.Invoke(args[1], null);
                return v is bool ? (bool?)(bool)v : null;
            }
            catch (Exception ex)
            {
                ScLog.Once("wg3-vc-pause", ex);
                return null;
            }
        }

        private static bool Spike(AvatarSdcsNpcController c)
        {
            object v = holsterOrder.GetValue(c);
            return v is bool && (bool)v;
        }

        private static bool Flag(MethodInfo getter, AvatarSdcsNpcController c)
        {
            object v = getter.Invoke(c, null);
            return v is bool && (bool)v;
        }

        /// <summary>
        /// 0-XNPCCore's four internal stow getters on AvatarSdcsNpcController (bool properties) and its private
        /// holster-order flag (sdcsHolsterSpike, review SF1), bound once; any
        /// missing turns the early end off with one error line (the guard then waits as in round wg1).
        /// </summary>
        private static bool Bind()
        {
            if (bindTried) return bindOk;
            bindTried = true;
            try
            {
                Type t = typeof(AvatarSdcsNpcController);
                chatStowed = AccessTools.PropertyGetter(t, "SdcsChatHolsterStowed");
                stationHolds = AccessTools.PropertyGetter(t, "SdcsStationStowHolds");
                lootHolds = AccessTools.PropertyGetter(t, "SdcsLootStowHolds");
                clipHolds = AccessTools.PropertyGetter(t, "SdcsClipHoldsHand");
                holsterOrder = AccessTools.DeclaredField(t, "sdcsHolsterSpike");
                List<string> missing = new List<string>();
                if (chatStowed == null || chatStowed.ReturnType != typeof(bool)) missing.Add("SdcsChatHolsterStowed");
                if (stationHolds == null || stationHolds.ReturnType != typeof(bool)) missing.Add("SdcsStationStowHolds");
                if (lootHolds == null || lootHolds.ReturnType != typeof(bool)) missing.Add("SdcsLootStowHolds");
                if (clipHolds == null || clipHolds.ReturnType != typeof(bool)) missing.Add("SdcsClipHoldsHand");
                if (holsterOrder == null || holsterOrder.FieldType != typeof(bool)) missing.Add("sdcsHolsterSpike");
                bindOk = missing.Count == 0;
                if (!bindOk)
                    ScLog.Err("watch (round wg3): 0-XNPCCore's " + string.Join(", ", missing.ToArray()) + " not found (0-XNPCCore update?) - "
                              + "a guard whose weapon was put away for a talk waits out Voice Control's grace, as before");
            }
            catch (Exception ex)
            {
                ScLog.Once("wg3-bind", ex);
                bindOk = false;
            }
            return bindOk;
        }
    }
}
