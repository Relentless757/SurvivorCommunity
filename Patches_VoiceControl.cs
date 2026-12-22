using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace SurvivorCommunity
{
    /// <summary>
    /// Members are never billed (the user's call, 2026-10-01) but keep their voice.
    ///
    /// 0-XNPCCore 3.2 bundles Voice Control (1-XNPCVoiceControl.dll). It gives a chat component to every NPC whose
    /// class or type reads as one (ChatTargetRules.IsChatTarget: "survivor"/"npc" in the class name, the npc tag, an
    /// NPC/Bandit/Trader type), which is every class this mod has. Once such an NPC has a leader, the component seeds a
    /// weekly hire contract (NPCChatComponent.MaybeStampHireDay writes the Retainer* cvars), asks the leader for money
    /// when it falls due (CheckBillingReactor, every 2 s) and, unpaid after the grace days, runs SCore's Dismiss - which
    /// this mod reads as the member leaving. Its modconfig has rates but no off switch, and the no_voice tag that
    /// exempts an NPC also silences it. So, for members and their outpost stand-ins:
    ///  - no contract is ever seeded (MaybeStampHireDay skipped; 3.4 X1: Voice Control 3.4.02's SeedContract too, which
    ///    today only MaybeStampHireDay calls - a guard in case another path ever does);
    ///  - (3.4 X1) a player's reply to a billing prompt ("pay", "yes", "no") never reaches HandleBillingResponse for a
    ///    member, and (X2) TryDeductPayment takes nothing from the leader for one - Voice Control 3.4.03 deducts before
    ///    HandleBillingResponse runs;
    ///  - the reactor is skipped and an old contract stripped, which covers one seeded before they joined;
    ///  - the contract cvars are stripped when someone joins (ScCommunity.StampCvars) and at every relink (ScTicker),
    ///    so nothing lingers in the save;
    ///  - the spoken "dismiss" sends a member home (ScCommunity.ReturnHome) instead of out of the community, and
    ///    "pick up" and "hire" are refused - the dialog's Dismiss, Pickup and Hire are hidden from members for the same
    ///    reason. Voice Control never reads dialog requirements: its "hire" opens SCore's hire window for any NPC
    ///    without a leader, which would charge the fee for a resident and flip them to Following, or turn an outpost
    ///    stand-in into a saved, untracked copy of the member.
    /// Other NPCs, including companions hired the vanilla way, keep Voice Control's billing.
    /// E2: one of an enclave's people (the %sc_enc cvar) is refused the spoken hire, pick-up and dismiss as well - they stay
    /// with their group, and SCore's Dismiss would end the Guard that holds them at their spot.
    /// E3: one of them enlisted with the player (the sc_enlisted cvar; SC handles the fee, Q8 a) never gets a contract or a
    /// bill either - the narrowest hook: the two billing prefixes ask for it, IsCommunityNpc stays the members' test (it also
    /// drives the drop window, hold-fire, XNPC's levels and trust) - and the spoken dismiss sends them home (ScEnclaveDeals.GoHome).
    /// E8: Voice Control's LLM chat with one of an enclave's people carries what they know of their group (ScVoiceContext), and
    /// the spoken "trade" is refused by a hostile enclave's people, raiders and survivors with a grudge (the section at the end);
    /// round 28 (3.4): by every member and stand-in too, with their own friendly line (MemberTrade).
    /// Round 28 (B1, 3.4): no "Pick me up" from Voice Control 3.4.04's hold-E ring on members, stand-ins, enclave or band people
    /// (SCore's Collect, Voice Control's TryPickup, the ring's entry and, on Voice Control 3.4, "Jobs and orders"'s page).
    /// E13a: one of a band on the road (the %sc_band cvar) is refused the spoken hire, pick-up and dismiss as an enclave's people
    /// are, and fights at will (Patch_MayEngage).
    ///
    /// Bound by name, with no reference to the DLL: without Voice Control every patch here skips itself (Prepare), and
    /// ModApi only expects them when NPCChatComponent exists, so a changed signature shows up as a MISSING PATCH line.
    /// </summary>
    public static class Patches_VoiceControl
    {
        /// <summary>
        /// Voice Control's contract cvars (BillingContractRules.ContractCvars). RetainerLeader is new in 3.4.02 (the leader
        /// the contract was made with, which carries it across sessions); an older Voice Control never writes it.
        /// </summary>
        public static readonly string[] ContractCvars =
            { "RetainerWeek", "RetainerNextDueDay", "RetainerGraceDay", "RetainerAwaitingApproval", "RetainerPromptDay", "RetainerEarnings",
              "RetainerLeader" };

        /// <summary>Counters for sc xnpc. Main thread only.</summary>
        private static readonly Dictionary<string, int> counts = new Dictionary<string, int>();

        public static Type ChatType { get { return ScTypes.Find("XNPCVoiceControl.NPCChatComponent"); } }
        public static Type TriggerType { get { return ScTypes.Find("XNPCVoiceControl.PhraseTriggerHandler"); } }

        public static MethodBase StampTarget()
        {
            Type t = ChatType;
            return t != null ? AccessTools.DeclaredMethod(t, "MaybeStampHireDay", new[] { typeof(Entity) }) : null;
        }

        public static MethodBase ReactorTarget()
        {
            Type t = ChatType;
            return t != null ? AccessTools.DeclaredMethod(t, "CheckBillingReactor", new Type[0]) : null;
        }

#if SC_V34
        /// <summary>X1: NPCChatComponent.SeedContract(), private (Voice Control 3.4.02; not in 3.4.01).</summary>
        public static MethodBase SeedTarget()
        {
            Type t = ChatType;
            return t != null ? Returning(AccessTools.DeclaredMethod(t, "SeedContract", new Type[0]), typeof(void), false) : null;
        }

        /// <summary>
        /// X1: NPCChatComponent.HandleBillingResponse, private: the player's answer to a bill. (bool accepted, bool paid) since
        /// Voice Control 3.4.03 (X2), (bool accepted) before it. The new shape first.
        /// </summary>
        public static MethodBase BillingReplyTarget()
        {
            Type t = ChatType;
            if (t == null) return null;
            return FirstReturning(t, "HandleBillingResponse", typeof(void), false,
                new[] { typeof(bool), typeof(bool) }, new[] { typeof(bool) });
        }

        /// <summary>
        /// X2: NPCChatComponent.TryDeductPayment(), private bool: the one place Voice Control takes the leader's money. Since
        /// 3.4.03 it runs BEFORE HandleBillingResponse (SettleBillingReply, and a client's routed answer), so the reply
        /// prefix alone no longer keeps a member from being charged.
        /// </summary>
        public static MethodBase DeductTarget()
        {
            Type t = ChatType;
            return t != null ? Returning(AccessTools.DeclaredMethod(t, "TryDeductPayment", new Type[0]), typeof(bool), false) : null;
        }
#endif

        private static readonly Type[] OrderArgs = { typeof(EntityAlive), typeof(EntityPlayer), typeof(string), typeof(string) };

        public static MethodBase DismissTarget()
        {
            Type t = TriggerType;
            MethodInfo m = t != null ? AccessTools.DeclaredMethod(t, "Dismiss", OrderArgs) : null;
            return m != null && m.ReturnType == typeof(string) ? m : null;
        }

        public static MethodBase PickupTarget()
        {
            Type t = TriggerType;
            MethodInfo m = t != null ? AccessTools.DeclaredMethod(t, "Pickup", OrderArgs) : null;
            return m != null && m.ReturnType == typeof(string) ? m : null;
        }

        public static MethodBase HireTarget()
        {
            Type t = TriggerType;
            MethodInfo m = t != null ? AccessTools.DeclaredMethod(t, "Hire", OrderArgs) : null;
            return m != null && m.ReturnType == typeof(string) ? m : null;
        }

        /// <summary>The component's NPC field, which the two billing prefixes take by injection (____npcEntity). Round N35: internal (ScNpcNeeds).</summary>
        internal static bool HasNpcField()
        {
            Type t = ChatType;
            FieldInfo f = t != null ? AccessTools.Field(t, "_npcEntity") : null;
            return f != null && f.FieldType == typeof(EntityAlive);
        }

        public static void Reset()
        {
            counts.Clear();
#if SC_V34
            ringEntryHidden = 0;
            ordersHidden = 0;                 // round nc4
            inventoryAsked = 0;
#endif
        }

        /// <summary>A counter on the sc xnpc report's Voice Control line. Round N35: internal (ScNpcNeeds, ScDrivers count here too).</summary>
        internal static void Count(string what)
        {
            int n;
            counts.TryGetValue(what, out n);
            counts[what] = n + 1;
        }

        public static string Report()
        {
            if (ChatType == null) return "Voice Control not loaded";
#if SC_V34
            if (counts.Count == 0 && ringEntryHidden == 0 && ordersHidden == 0) return "nothing intercepted yet";
#else
            if (counts.Count == 0) return "nothing intercepted yet";
#endif
            var keys = new List<string>(counts.Keys);
            keys.Sort(StringComparer.Ordinal);
            var parts = new List<string>();
            foreach (string k in keys) parts.Add(k + "=" + counts[k]);
#if SC_V34
            if (ringEntryHidden > 0) parts.Add("ring-entry-hidden-calls=" + ringEntryHidden);   // B1 + U1's D2: per UpdateActivationCommands call
            if (ordersHidden > 0) parts.Add("orders-entry-hidden-reads=" + ordersHidden);       // round nc4: per ring or page read
#endif
            return string.Join(", ", parts.ToArray());
        }

        /// <summary>A community member or an outpost stand-in (both carry our cvar from the moment they exist).</summary>
        public static bool IsCommunityNpc(EntityAlive e)
        {
            return e != null && e.Buffs != null && (e.Buffs.GetCustomVar("sc_member") > 0f || e.Buffs.HasCustomVar(ScRadio.StandInCvar));   // round MP2 (E9): the value (0 on a client once cleared)
        }

        /// <summary>
        /// The billing guards' test: never a contract, a bill or a payment for a member or a stand-in (IsCommunityNpc), an enclave
        /// person enlisted with the player (E3) or - round FV2 - a survivor coming with a player to see the home (ScVisit's escort,
        /// a free, contract-less hire: D19). One cvar read each. Round MILi: nor the stranded soldier (ScMilIntro: he follows a player
        /// for the fight, never hired).
        /// </summary>
        internal static bool NeverBilled(EntityAlive e)
        {
            return IsCommunityNpc(e) || ScEnclaveDeals.IsEnlistedBody(e) || ScVisit.IsEscortBody(e) || ScMilitary.IsGraniteBody(e);     // round MIL4: GRANITE's soldiers
        }

        /// <summary>
        /// Removes a Voice Control hire contract. True when there was one. Round N35 (P1, the user's decision Q1): with it the
        /// marks a hire's neglect leaves (ScNpcNeeds.StripNeglect: the quit markers and the last contract's leader and week),
        /// which never count as a contract here.
        /// </summary>
        public static bool StripContract(EntityAlive e)
        {
            if (e == null || e.Buffs == null) return false;
            bool had = false;
            for (int i = 0; i < ContractCvars.Length; i++)
            {
                if (!e.Buffs.HasCustomVar(ContractCvars[i])) continue;
                e.Buffs.RemoveCustomVar(ContractCvars[i]);
                had = true;
            }
            // round N35 (P1): Voice Control 3.5.00's own list of its contract cvars, read once - any it gained since SC's list above
            string[] more = ScNpcNeeds.VcContractCvars;
            for (int i = 0; i < more.Length; i++)
            {
                if (!e.Buffs.HasCustomVar(more[i])) continue;
                e.Buffs.RemoveCustomVar(more[i]);
                had = true;
            }
            if (had) Count("contract-stripped");
            ScNpcNeeds.StripNeglect(e);
            return had;
        }

        [HarmonyPatch]
        public static class Patch_NoHireContract
        {
            [HarmonyPrepare]
            public static bool Prepare() { return StampTarget() != null && HasNpcField(); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return StampTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(EntityAlive ____npcEntity)
            {
                try
                {
                    // E3: one of an enclave's people enlisted with the player is not billed either
                    if (!NeverBilled(____npcEntity)) return true;     // round FV2: NeverBilled (a home visit's escort too)
                    Count("contract-refused");
                    return false;
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-stamp", e);
                    return true;
                }
            }
        }

        [HarmonyPatch]
        public static class Patch_NoBilling
        {
            [HarmonyPrepare]
            public static bool Prepare() { return ReactorTarget() != null && HasNpcField(); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return ReactorTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(EntityAlive ____npcEntity)
            {
                try
                {
                    if (!NeverBilled(____npcEntity)) return true;     // round FV2: NeverBilled (a home visit's escort too)
                    StripContract(____npcEntity);
                    return false;
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-billing", e);
                    return true;
                }
            }
        }

#if SC_V34
        /// <summary>
        /// X1 (Voice Control 3.4.02). 3.4.02 split the contract's writes out of MaybeStampHireDay into SeedContract (which also
        /// writes the new RetainerLeader). Its only caller today is MaybeStampHireDay, which Patch_NoHireContract already
        /// skips for these NPCs (TryReadLeaderFromSCore, at chat start and on every player message, calls MaybeStampHireDay,
        /// as in 3.4.01), so this is a guard: should another path ever seed a contract, members, outpost stand-ins and E3's
        /// enlisted people still get none, and any they carry is stripped. Other NPCs keep their contracts.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_NoContractSeed
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                if (SeedTarget() != null && HasNpcField()) return true;
                return false;   // Voice Control before 3.4.02 has no SeedContract: MaybeStampHireDay (skipped) seeds there
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return SeedTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(EntityAlive ____npcEntity)
            {
                try
                {
                    if (!NeverBilled(____npcEntity)) return true;     // round FV2: NeverBilled (a home visit's escort too)
                    StripContract(____npcEntity);
                    Count("contract-seed-refused");
                    return false;
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-seed", e);
                    return true;
                }
            }
        }

        /// <summary>
        /// X1. Voice Control's HandleBillingResponse - the player's "pay" / "yes" / "no" to a bill (ProcessPlayerMessage takes a
        /// message as one only while the NPC carries RetainerNextDueDay; 3.4.02 adds "pay" in the grace days) and the only
        /// caller of TryDeductPayment - never runs for a member, a stand-in or an enlisted person, so no path can take money
        /// for one, even in the 2 s before Patch_NoBilling strips a contract left from before they joined; it strips it here.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_NoBillingReply
        {
            [HarmonyPrepare]
            public static bool Prepare() { return BillingReplyTarget() != null && HasNpcField(); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return BillingReplyTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(EntityAlive ____npcEntity)
            {
                try
                {
                    if (!NeverBilled(____npcEntity)) return true;     // round FV2: NeverBilled (a home visit's escort too)
                    StripContract(____npcEntity);
                    Count("billing-reply-refused");
                    return false;
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-billing-reply", e);
                    return true;
                }
            }
        }

        /// <summary>
        /// X2. Voice Control 3.4.03 takes the money (TryDeductPayment) before HandleBillingResponse, in SettleBillingReply and
        /// in a client's routed answer, so the guard sits on the deduction itself: for a member, a stand-in or an enlisted
        /// person it takes nothing, answers "not paid" and strips the contract. On 3.4.01/02 the reply prefix above already
        /// keeps this from running for them.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_NoBillingDeduct
        {
            [HarmonyPrepare]
            public static bool Prepare() { return DeductTarget() != null && HasNpcField(); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return DeductTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(EntityAlive ____npcEntity, ref bool __result)
            {
                try
                {
                    if (!NeverBilled(____npcEntity)) return true;     // round FV2: NeverBilled (a home visit's escort too)
                    StripContract(____npcEntity);
                    Count("billing-deduct-refused");
                    __result = false;
                    return false;
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-billing-deduct", e);
                    return true;
                }
            }
        }
#endif

        /// <summary>The spoken "dismiss": a member goes home, never out of the community.</summary>
        [HarmonyPatch]
        public static class Patch_VoiceDismiss
        {
            [HarmonyPrepare]
            public static bool Prepare() { return DismissTarget() != null; }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return DismissTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(object __instance, object[] __args, ref string __result)
            {
                try
                {
                    EntityAlive npc = __args[0] as EntityAlive;
                    // one of an enclave's people (E2): nobody's to dismiss - SCore's Dismiss would end their Guard at their spot;
                    // E3: one enlisted with the player goes home, never left as a stranger
                    if (ScEnclavePeople.IsEnclaveNpc(npc))
                    {
                        if (ScEnclaveDeals.IsEnlistedBody(npc) && ScEnclaveDeals.GoHome(ScNpc.As(npc), "Voice Control's spoken dismiss"))
                        {
                            Count("dismiss-enlisted-home");
                            __result = Localization.Get("scEncVoiceGoingHome");
                            SetActionSubtitle(__instance, __result);   // round m1p: SC's answer is the subtitle too
                            return false;
                        }
                        Count("dismiss-refused-enclave");
                        __result = Localization.Get("scEncVoiceStays");
                        SetActionSubtitle(__instance, __result);   // round m1p: SC's answer is the subtitle too
                        return false;
                    }
                    // E13a: one of a band on the road is nobody's to dismiss either (SCore's Dismiss would end the Guard that walks them).
                    // Round MIL6: a GRANITE patrol's soldier says it in the soldiers' words, below
                    if (ScBands.IsBandNpc(npc) && !ScMilitary.IsPatrolBody(npc))
                    {
                        Count("dismiss-refused-enclave");
                        __result = Localization.Get("scEncVoiceStays");
                        SetActionSubtitle(__instance, __result);   // round m1p: SC's answer is the subtitle too
                        return false;
                    }
                    // round FV2: a survivor coming with you to see the home waits where she stands ("Wait here. I'll handle it myself.",
                    // escort.stop: her leader only) - never SCore's Dismiss, which would leave her nobody's prospect waiting nowhere.
                    // Anyone else's dismiss goes on as before (a Leader cleared by a side door ends the escort too: ScVisit's tick).
                    // The review's N3: as the speaker (on the server for a remote one too), at any distance (ScActionsVisit.RequestStop)
                    EntityPlayer by = __args.Length > 1 ? __args[1] as EntityPlayer : null;
                    if (by != null && ScVisit.IsEscortBody(npc) && ScVisit.EscortLeader(npc) == by.entityId)
                    {
                        Count("dismiss-escort-wait");
                        ScActionsVisit.RequestStop(by, npc);
                        __result = Localization.Get("scEscortWait_text");
                        SetActionSubtitle(__instance, __result);   // round m1p: SC's answer is the subtitle too
                        return false;
                    }
                    // round MILVO (the user's question 1): GRANITE's Overwatch soldier is nobody's to dismiss - the loan ends by its clock
                    // or the talk's "Head back" (the caller only). SCore's Dismiss would leave them nobody's follower: refused, in the
                    // soldiers' words (sol.nodismiss: Voice Control says them, ScBarks.SubstituteSpeech plays the soldier's clip)
                    if (ScMilitary.SpeaksAsSoldier(npc))           // round MIL6: nor a patrol's soldier (a walk ends by its clock or "Head back")
                    {
                        Count("dismiss-refused-soldier");
                        string w = ScBarks.SoldierWordsOf(ScBarks.SoldierNoDismiss);
                        __result = !string.IsNullOrEmpty(w) ? w : Localization.Get("scSolNoDismiss_1Said");
                        SetActionSubtitle(__instance, __result);
                        return false;
                    }
                    if (!IsCommunityNpc(npc)) return true;
                    Count("dismiss-to-home");
                    StripContract(npc);
                    Member m = ScRegistry.Loaded ? ScRegistry.GetMember(npc.entityId) : null;
                    EntityAlive sdx = ScNpc.As(npc);
                    EntityPlayerLocal lp = __args[1] as EntityPlayerLocal;
                    string error = "scVoiceStays";
                    // round MP6 (part G): another community's member takes no orders (the user's decision 4): she stays, and says so
                    if (m != null && lp != null && m.CommunityId != ScPlayers.CommunityOf(lp)) { error = "scGateNotYourMember"; m = null; }
                    if (m != null && sdx != null && lp != null && ScCommunity.ReturnHome(m, sdx, lp, out error))
                    {
                        // round MP4 (part: tells): this file's tells go by localization key (ScCommunity.TellKey / ScPlayers.TellCommunityKey), so each player reads them in their own language
                        ScCommunity.TellKey(lp, "scStationed", "", m.Name);
                        __result = Localization.Get("scVoiceGoingHome");
                    }
                    else
                    {
                        if (lp != null && error != null && error != "scVoiceStays") ScCommunity.TellKey(lp, error, "ui_denied");
                        __result = Localization.Get("scVoiceStays");
                    }
                    SetActionSubtitle(__instance, __result);   // round m1p: SC's answer is the subtitle too
                    return false;
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-dismiss", e);
                    __result = Localization.Get("scVoiceStays");
                    SetActionSubtitle(__instance, __result);   // round m1p: SC's answer is the subtitle too
                    return false;       // never fall through to SCore's Dismiss for a member
                }
            }
        }
#if SC_V34

        /// <summary>3.4 (D5): SCore 3.4's companion window (ESC, its NPC list) Dismiss button (private, on XUiC_SCoreCompanion).</summary>
        public static MethodBase CompanionDismissTarget()
        {
            return AccessTools.DeclaredMethod(typeof(XUiC_SCoreCompanion), "BtnDismiss_Controller_OnPress", new[] { typeof(XUiController), typeof(int) });
        }

        /// <summary>The companion the window row shows (XUiC_SCoreCompanion.Companion, a private auto-property).</summary>
        private static MethodInfo companionGetter;
        private static bool companionGetterBound;

        private static EntityAlive CompanionOf(XUiC_SCoreCompanion row)
        {
            if (!companionGetterBound)
            {
                companionGetterBound = true;
                companionGetter = AccessTools.PropertyGetter(typeof(XUiC_SCoreCompanion), "Companion");
                if (companionGetter == null) ScLog.Warn("SCore's XUiC_SCoreCompanion.Companion not found - its Dismiss button makes a member leave again (SCore update?)");
            }
            return companionGetter != null ? companionGetter.Invoke(row, null) as EntityAlive : null;
        }

        /// <summary>
        /// 3.4 (decision D5). SCore 3.4's companion window lists V4 hires - our members who follow - with Follow, Stay,
        /// Teleport and Dismiss. Dismiss runs SCore's own (ExecuteCMD "Dismiss" and buffOrderDismiss: Persist 0, Leader and
        /// Owner zeroed), which ScTicker reads as a member leaving the community. For a member it is SC's Go Home instead,
        /// the same as the spoken "dismiss" (Patch_VoiceDismiss) and the dialog's and community window's: ScCommunity
        /// .ReturnHome, which walks or sends them to their post, or says why not (on a run, no home yet, too far - bring them
        /// home first; the host's alone on a client). An outpost stand-in is refused. A survivor coming with you to see the home
        /// (round FV2, sc_escort) waits where she stands, as after the spoken dismiss (ScActionsVisit.RequestStop). Every other
        /// companion keeps SCore's Dismiss; an enlisted enclave person's already sends them home (ScEnclaveDeals reads the side door).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_CompanionDismiss
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                try
                {
                    if (CompanionDismissTarget() != null) return true;
                    ScLog.Err("XUiC_SCoreCompanion.BtnDismiss_Controller_OnPress not found (SCore update?) - its Dismiss button makes a member leave the community");
                }
                catch (Exception e) { ScLog.Once("vc-bind-companion-dismiss", e); }
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return CompanionDismissTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(XUiC_SCoreCompanion __instance)
            {
                bool ours = false;
                try
                {
                    EntityAlive npc = __instance != null ? CompanionOf(__instance) : null;
                    // round FV2 (the review's N10): a survivor coming with you to see the home waits where she stands, as the spoken
                    // dismiss has her do (escort.stop from afar, her leader only) - never SCore's Dismiss
                    if (ScVisit.IsEscortBody(npc))
                    {
                        EntityPlayerLocal by = __instance.xui != null && __instance.xui.playerUI != null ? __instance.xui.playerUI.entityPlayer : null;
                        if (by == null || ScVisit.EscortLeader(npc) != by.entityId) return true;
                        Count("companion-dismiss-escort-wait");
                        ScActionsVisit.RequestStop(by, npc);
                        if (__instance.ViewComponent != null) __instance.ViewComponent.IsVisible = false;    // as SCore's own button hides the row
                        return false;
                    }
                    if (!IsCommunityNpc(npc)) return true;
                    ours = true;
                    EntityPlayerLocal lp = __instance.xui != null && __instance.xui.playerUI != null ? __instance.xui.playerUI.entityPlayer : null;
                    Member m = ScRegistry.Loaded ? ScRegistry.GetMember(npc.entityId) : null;
                    if (m == null)
                    {
                        Count("companion-dismiss-refused");
                        if (lp != null) ScCommunity.TellKey(lp, ScCommunity.IsHost ? "scVoiceStays" : "scHostOnly", "ui_denied");
                        return false;
                    }
                    StripContract(npc);
                    string error = null;
                    if (lp != null && ScCommunity.ReturnHome(m, ScNpc.As(npc) ?? npc, lp, out error))
                    {
                        Count("companion-dismiss-to-home");
                        ScCommunity.TellKey(lp, "scStationed", "", m.Name);
                        if (__instance.ViewComponent != null) __instance.ViewComponent.IsVisible = false;    // as SCore's own button hides the row
                    }
                    else
                    {
                        Count("companion-dismiss-refused");
                        if (lp != null) ScCommunity.TellKey(lp, error ?? "scInternal", "ui_denied");
                    }
                    return false;
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-companion-dismiss", e);
                    return !ours;       // never fall through to SCore's Dismiss for a member
                }
            }
        }
#endif

        /// <summary>The spoken "pick up": refused for members (an NPC carried as an item would vanish from the roster).</summary>
        [HarmonyPatch]
        public static class Patch_VoicePickup
        {
            [HarmonyPrepare]
            public static bool Prepare() { return PickupTarget() != null; }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return PickupTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(object __instance, object[] __args, ref string __result)
            {
                try
                {
                    EntityAlive npc = __args[0] as EntityAlive;
                    // round MIL6 (review): GRANITE's soldiers in their own words
                    if (ScMilitary.IsGraniteBody(npc))
                    {
                        Count("pickup-refused-soldier");
                        __result = SoldierRefusal(__instance, npc, "scVoiceWalk");
                        return false;
                    }
                    // one of an enclave's people (E2): they stay with their group; E13a: so does one of a band on the road
                    if (ScEnclavePeople.IsEnclaveNpc(npc) || ScBands.IsBandNpc(npc))
                    {
                        Count("pickup-refused-enclave");
                        __result = Localization.Get("scEncVoiceStays");
                        SetActionSubtitle(__instance, __result);   // round m1p: SC's answer is the subtitle too
                        return false;
                    }
                    if (!IsCommunityNpc(npc)) return true;
                    Count("pickup-refused");
                    __result = Localization.Get("scVoiceWalk");
                    SetActionSubtitle(__instance, __result);   // round m1p: SC's answer is the subtitle too
                    return false;
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-pickup", e);
                    __result = Localization.Get("scVoiceWalk");
                    SetActionSubtitle(__instance, __result);   // round m1p: SC's answer is the subtitle too
                    return false;
                }
            }
        }

        /// <summary>The spoken "hire": refused for members and stand-ins (no fee, no SCore hire behind the community's back),
        /// and by a survivor hostile to the player (ScTrust: the talk prompt is refused, this would be a side door). Round N352:
        /// and by any of SC's strangers while HideXnpcHireOnStrangers is on (the dialog's Hire row is hidden on them too).</summary>
        [HarmonyPatch]
        public static class Patch_VoiceHire
        {
            [HarmonyPrepare]
            public static bool Prepare() { return HireTarget() != null; }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return HireTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(object __instance, object[] __args, ref string __result)
            {
                try
                {
                    EntityAlive npc = __args[0] as EntityAlive;
                    if (ScTrust.IsHostileTo(npc, __args[1] as EntityPlayer))
                    {
                        Count("hire-refused-hostile");
                        __result = Localization.Get("scTrustNoHire");
                        SetActionSubtitle(__instance, __result);   // round m1p: SC's answer is the subtitle too
                        return false;
                    }
                    // round MIL6 (review): one of GRANITE's soldiers is nobody's to hire, in their own words
                    if (ScMilitary.IsGraniteBody(npc))
                    {
                        Count("hire-refused-soldier");
                        __result = SoldierRefusal(__instance, npc, "scVoiceNoHireStranger");
                        return false;
                    }
                    // one of an enclave's people (E2): not for hire - E3's enlisting goes through their dialog, SC taking the fee;
                    // E13a: nor one of a band on the road (a body never saved: they come as a band, "Come to our place.")
                    if (ScEnclavePeople.IsEnclaveNpc(npc) || ScBands.IsBandNpc(npc))
                    {
                        Count("hire-refused-enclave");
                        __result = Localization.Get("scEncVoiceNoHire");
                        SetActionSubtitle(__instance, __result);   // round m1p: SC's answer is the subtitle too
                        return false;
                    }
                    if (!IsCommunityNpc(npc))
                    {
                        // round N352 (the user's answer Q6): one of SC's strangers is not for a paid hire while HideXnpcHireOnStrangers
                        // is on - recruiting goes through SC (the dialog's Hire row hides on them too: ScStrangerHire)
                        ScConfig.EnsureParsed();
                        if (!ScConfig.HideXnpcHireOnStrangers || !ScStrangerHire.Hides(npc)) return true;
                        Count("hire-refused-stranger");
                        __result = Localization.Get("scVoiceNoHireStranger");
                        SetActionSubtitle(__instance, __result);
                        return false;
                    }
                    Count("hire-refused");
                    __result = Localization.Get("scVoiceNoHire");
                    SetActionSubtitle(__instance, __result);   // round m1p: SC's answer is the subtitle too
                    return false;
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-hire", e);
                    __result = Localization.Get("scVoiceNoHire");
                    SetActionSubtitle(__instance, __result);   // round m1p: SC's answer is the subtitle too
                    return false;
                }
            }
        }
#if SC_V34

        // ------------------------------------------------------------------ n08: "follow me" by voice to a member ----

        /// <summary>
        /// PhraseTriggerHandler.ExecuteMatch(PhraseTrigger, EntityAlive, EntityPlayer, string, bool, string, string, out string,
        /// out string, bool, string), private bool: where every spoken order is answered.
        /// </summary>
        public static MethodBase ExecuteMatchTarget()
        {
            Type t = TriggerType, pt = PhraseTriggerType;
            if (t == null || pt == null) return null;
            Type so = typeof(string).MakeByRefType();
            MethodInfo m = AccessTools.DeclaredMethod(t, "ExecuteMatch", new[] { pt, typeof(EntityAlive), typeof(EntityPlayer), typeof(string),
                typeof(bool), typeof(string), typeof(string), so, so, typeof(bool), typeof(string) });
            return m != null && m.ReturnType == typeof(bool) && !m.IsStatic ? m : null;
        }

        private static MemberInfo actionTypeMember;
        private static MethodInfo tryHandlePhrase, readLeader;
        private static PropertyInfo handlerInstance, lastMatchedTrigger;
        private static bool followBound;

        /// <summary>
        /// Will Voice Control answer this player message with its FollowPlayer order? Asked of its REAL matcher,
        /// PhraseTriggerHandler.TryHandlePhrase, with no NPC, no player and executeAction false - exactly how Voice Control's
        /// own self-test calls it (no side effects; SC's ExecuteMatch prefix returns at once for a null NPC) - then its
        /// LastMatchedTriggerName, which the real call right after resets. Not IsActionCommand: that probe is a plain
        /// substring test that takes the first trigger whose phrase or alias appears anywhere, so "how many followers can I
        /// have", "is anything following us" and "stop following me" all read as FollowPlayer (alias "follow") where the
        /// real matcher answers with chat, or StopFollow - and a resident would have been made a follower by small talk.
        /// </summary>
        private static bool IsFollowOrder(string message)
        {
            if (string.IsNullOrEmpty(message)) return false;
            if (!followBound)
            {
                followBound = true;
                Type t = TriggerType;
                handlerInstance = t != null ? AccessTools.Property(t, "Instance") : null;
                lastMatchedTrigger = t != null ? AccessTools.Property(t, "LastMatchedTriggerName") : null;
                tryHandlePhrase = t != null ? AccessTools.DeclaredMethod(t, "TryHandlePhrase", new[] { typeof(string), typeof(EntityAlive), typeof(EntityPlayer),
                    typeof(string), typeof(string).MakeByRefType(), typeof(bool), typeof(bool), typeof(string), typeof(string) }) : null;
                if (tryHandlePhrase != null && tryHandlePhrase.ReturnType != typeof(bool)) tryHandlePhrase = null;
                Type chat = ChatType;
                readLeader = chat != null ? AccessTools.DeclaredMethod(chat, "TryReadLeaderFromSCore", Type.EmptyTypes) : null;
                if (handlerInstance == null || lastMatchedTrigger == null || tryHandlePhrase == null)
                    ScLog.Warn("voice follow: Voice Control's PhraseTriggerHandler.TryHandlePhrase / LastMatchedTriggerName not found - "
                               + "a spoken \"follow me\" to a member is still taken, but Voice Control may shake her head while she agrees");
            }
            if (handlerInstance == null || lastMatchedTrigger == null || tryHandlePhrase == null) return false;
            object h = handlerInstance.GetValue(null, null);
            if (h == null) return false;
            object[] args = { message, null, null, "probe", null, false, false, "en", "en" };
            object r = tryHandlePhrase.Invoke(h, args);
            return r is bool && (bool)r
                   && string.Equals(lastMatchedTrigger.GetValue(h, null) as string, "followplayer", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// The member side of a spoken "follow me": 0 not SC's business (not a member, already following someone - Voice
        /// Control's own rules then answer -, already his, a remote player), 1 she follows him now (SC's Follow ran), 2 SC
        /// refused (error says why).
        /// </summary>
        private static int MemberFollow(EntityAlive npc, EntityPlayer player, out string error, out Member m)
        {
            error = null;
            m = null;
            if (npc == null || player == null || !ScCommunity.IsHost || !ScRegistry.Loaded) return 0;
            m = ScRegistry.GetMember(npc.entityId);
            if (m == null || m.Status == MemberStatus.Following) return 0;
            Entity leader = EntityUtilities.GetLeaderOrOwner(npc.entityId);
            if (leader != null && leader.entityId == player.entityId) return 0;
            EntityPlayerLocal lp = player as EntityPlayerLocal;
            if (lp == null) return 0;
            // round MP6 (part G): another community's member takes no orders (the user's decision 4). Never with one community
            if (m.CommunityId != ScPlayers.CommunityOf(lp)) { error = "scGateNotYourMember"; return 2; }
            if (ScWork.RefuseHeldByOther(m, lp, null)) { error = "scWorkHeldOther"; return 2; }   // round mt1 (re-check F2): another player's talk keeps her
            if (!ScCommunity.Follow(m, npc, lp, out error)) return 2;
            Count("voice-follow-member");
            ScCommunity.TellKey(player, "scWinNowFollowing", "", m.Name);
            return 1;
        }

        /// <summary>
        /// Round n08: the spoken "follow me" to a member, BEFORE Voice Control decides whether the speaker may give orders.
        /// NPCChatComponent.ProcessPlayerMessage reads CanExecuteActions from its cached _leaderEntityId before it matches the
        /// phrase and passes that as executeAction - so SC's Follow inside ExecuteMatch (below) came too late: Voice Control
        /// skipped its own follow and shook her head while she agreed. Here SC's Follow runs first and the component re-reads
        /// her leader from SCore (TryReadLeaderFromSCore), so the order runs as for any follower, nod and all. A refusal is
        /// left to the ExecuteMatch prefix, which answers it.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_VoiceFollowEarly
        {
            [HarmonyPrepare]
            public static bool Prepare() { return HasNpcField() && PlayerMessageTarget() != null && ExecuteMatchTarget() != null; }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return PlayerMessageTarget(); }

            [HarmonyPrefix]
            public static void Prefix(object __instance, EntityAlive ____npcEntity, string playerMessage, EntityPlayer player)
            {
                try
                {
                    // round MP1: only the real registry (a client's copy would only run Voice Control's phrase probe for nothing)
                    if (____npcEntity == null || player == null || !ScRegistry.Loaded || ScRegistry.GetMember(____npcEntity.entityId) == null) return;
                    if (!IsFollowOrder(playerMessage)) return;
                    string error;
                    Member m;
                    if (MemberFollow(____npcEntity, player, out error, out m) != 1) return;
                    if (readLeader != null) readLeader.Invoke(__instance, null);
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-follow-early", e);
                }
            }
        }

        /// <summary>The trigger's ActionType as its enum name ("FollowPlayer"), or null.</summary>
        private static string ActionName(object trigger)
        {
            if (trigger == null) return null;
            if (actionTypeMember == null)
                actionTypeMember = (MemberInfo)AccessTools.Field(trigger.GetType(), "ActionType") ?? AccessTools.Property(trigger.GetType(), "ActionType");
            object v = actionTypeMember is FieldInfo ? ((FieldInfo)actionTypeMember).GetValue(trigger)
                     : actionTypeMember is PropertyInfo ? ((PropertyInfo)actionTypeMember).GetValue(trigger, null) : null;
            return v != null ? v.ToString() : null;
        }

        /// <summary>
        /// Round n08 (play test 2026-11-14: "I asked a member to follow me, and they declined"). Voice Control 3.4 answers an
        /// order only from the NPC's leader: ExecuteMatch refuses everything but a hire, a trade and a custom dialog with one of
        /// its LeaderlessRefusals while NpcRelation.LeaderEntity (SCore's GetLeaderOrOwner) is not the speaker - and a resident
        /// at home has no leader. On 3.2 "follow me" hired her (and SC refused the bill); on 3.4 it simply bounced.
        /// So for a community MEMBER told to follow by a player, while she is not following anyone, SC runs its own Follow
        /// first - the talk menu's "Follow me", with all of its rules (not on watch, not away on a run or at an outpost, the
        /// follower cap, morale) - which makes the speaker her leader. Normally that happens a step earlier, in
        /// Patch_VoiceFollowEarly, so Voice Control's own leader check passes too; this prefix covers any other route and
        /// answers a refusal. When SC refuses, she says she can't and the player is told why (the talk menu's message),
        /// instead of the leaderless line. Strangers, prospects, enclave people and a member already following someone keep
        /// Voice Control's rules.
        /// Local players only: SC's Follow takes the local player (a remote player's order still gets Voice Control's
        /// answer, as before).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_VoiceFollowMember
        {
            [HarmonyPrepare]
            public static bool Prepare() { return ExecuteMatchTarget() != null; }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return ExecuteMatchTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(object __instance, object trigger, EntityAlive npc, EntityPlayer player, ref bool executeAction,
                                      ref string audioResponse, ref string subtitleResponse, ref bool __result)
            {
                try
                {
                    if (npc == null || player == null || ActionName(trigger) != "FollowPlayer") return true;
                    string error;
                    Member m;
                    int r = MemberFollow(npc, player, out error, out m);
                    if (r == 0) return true;
                    if (r == 1)
                    {
                        // a route the early prefix did not see (typed chat, another caller): she is his now, so let Voice
                        // Control run its follow as its own gate would have had it known
                        executeAction = true;
                        return true;
                    }
                    Count("voice-follow-refused");
                    ScCommunity.TellKey(player, error ?? "scInternal", "ui_denied");
                    // round m1w: no room in the party says so, as the talk's "Come with me." does (scFollowFullSaid)
                    audioResponse = Localization.Get(ScVoiceRoutes.IsFollowFull(error) ? "scFollowFullSaid" : "scVoiceCantFollow");
                    subtitleResponse = audioResponse;
                    // no stale trigger name for SC's reply swap (ScBarks reads it): this order did not run
                    try { Traverse.Create(__instance).Property("LastMatchedTriggerName").SetValue(null); } catch (Exception) { }
                    __result = true;
                    return false;
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-follow-member", e);
                    return true;
                }
            }
        }

        // ------------------------------------------------------------------ B1 (round 28): no "Pick me up" on SC's people ----
        //
        // 0-XNPCCore / Voice Control 3.4.04 put "Pick me up" (vcpickup) on the hold-E ring and on her "Jobs and orders" page, both
        // calling NpcPickup.TryPickup directly - past Patch_VoicePickup above (the spoken phrase only) and past the dialog's
        // hidden Pickup row. TryPickup ends in SCore's EntitySyncUtils.Collect, which turns the body into an item and removes
        // the entity: a member, a stand-in or an enlisted enclave person would vanish while SC's registry still lists them.
        // Three layers: SCore's Collect refuses them first of all (any caller, any machine, Priority.First); Voice Control's
        // TryPickup answers Refused for them with SC's line (its ring then says nothing of its own); the ring and the page never
        // offer the entry for them (UpdateActivationCommands after Voice Control's own postfix; HerRingPage.Open's list, on a
        // Voice Control 3.4 only - 3.5.00 removed "Jobs and orders" and its page, round P35).

        /// <summary>
        /// Round 28 (B1): who is never picked up as an item - a member or a stand-in (IsCommunityNpc), one of an enclave's people
        /// (enlisted with the player too) or of a band on the road. Round MIL4 (the review's dialog check): nor one of GRANITE's
        /// soldiers (ScMilitary.IsGraniteBody: the Overwatch soldier on loan is hired, so the ring's Pick me up, SCore's Collect and
        /// the debug Remove would take his body and leave the loan with none). The Localization key of what they say; null for
        /// anyone else.
        /// </summary>
        internal static string PickupRefusal(EntityAlive e)
        {
            if (e == null || e.Buffs == null) return null;
            if (IsCommunityNpc(e) || ScMilitary.IsGraniteBody(e)) return "scVoiceWalk";
            if (ScEnclavePeople.IsEnclaveNpc(e) || ScBands.IsBandNpc(e)) return "scEncVoiceStays";
            return null;
        }

        private static void TellPickupRefused(EntityPlayer player, EntityAlive npc, string key)
        {
            if (player == null || npc == null) return;
            ScCommunity.TellKey(player, "scEncCallSays", "ui_denied", ScCommunity.DisplayName(npc), ScCommunity.LocArg(key));
        }

        /// <summary>The hold-E ring's pick-up entry (HoldERingTable.Entries: "vcpickup", gate Pack).</summary>
        private const string RingPickupId = "vcpickup";
        /// <summary>
        /// Round U1 (D2): the ring's old "Inventory" entry (HoldERingTable.Entries: "vcinventory", gate Pack, SCore's
        /// OpenInventory). On a member whose "Equipment" entry opens SC's member panel (ScEquipRedirect.Redirects) both entries
        /// would open the same panel, so this one goes.
        /// </summary>
        private const string RingInventoryId = "vcinventory";
        /// <summary>
        /// Round nc4: Voice Control 3.4.07's "Orders" entry (HoldERingTable.Entries: "vcorders", the order wheel's Orders page 8,
        /// gate Leader, on her "Jobs and orders" page too): Crouch, Stand up, Scout, Guard and return, the patrol, Clear building.
        /// </summary>
        private const string RingOrdersId = "vcorders";
        private static int ringEntryHidden, ordersHidden;
        /// <summary>
        /// Round MIL4 (the review's dialog check): the hold-E ring entries GRANITE's Overwatch soldier on loan does not get - what
        /// his talk hides (Config/dialogs.xml, sc_milow): his gear and inventory (Character, Inventory), Pick me up, Gift, Jobs,
        /// Roles and Read. Orders, Emotes and Revive stay (a normal follower).
        /// </summary>
        private static readonly HashSet<string> OverwatchRingHidden = new HashSet<string>(StringComparer.Ordinal)
        {
            "vcequipment", "vcinventory", "vcpickup", "vcgift", "vcjobs", "vcroles", "vcread"
        };

        /// <summary>
        /// Which hold-E ring entry this NPC does not get: "Pick me up" for SC's people (PickupRefusal), and round U1's D2
        /// "Inventory" for a member whose Equipment entry opens SC's panel. Round nc4: "Orders" for whoever the talk's "Order
        /// wheel" is hidden from (DialogRequirementScFollowerVerb.Allows: a member who is not following, a stand-in, an enclave's
        /// or a band's person) - round 28's rule, which the new entry would bypass (a resident in a talk hold counts as hired for
        /// Voice Control: an order ended her talk or shift, Clear building was taken and dropped). Round MIL4: the Overwatch
        /// soldier's gear, pick-up, gift and job entries (OverwatchRingHidden). player: the one the ring or page is for (null:
        /// unknown). A read.
        /// </summary>
        private static bool HiddenRingEntry(EntityAlive npc, string commandId, EntityPlayer player = null)
        {
            if (npc == null || commandId == null) return false;
            if (string.Equals(commandId, RingOrdersId, StringComparison.Ordinal) && !DialogRequirementScFollowerVerb.Allows(npc, player))
            {
                ordersHidden++;
                return true;
            }
            // round MP6 (fix G-m7): another community's member is talk only (the user's decision 4) - none of Voice Control's own
            // ring entries (their ids start "vc": orders, jobs, Equipment, Inventory, Pick me up); vanilla's talk stays
            // round t2 (the user, 2026-11-27): but anyone may revive another community's downed member - while she is down Voice
            // Control offers only Revive, and that stays
#if SC_V34
            if (commandId.StartsWith("vc", StringComparison.Ordinal) && XUiC_ScMemberInvGroup.IsForeign(npc) && !ScDowned.IsDown(npc)) return true;
#else
            if (commandId.StartsWith("vc", StringComparison.Ordinal) && XUiC_ScMemberInvGroup.IsForeign(npc)) return true;
#endif
            if (string.Equals(commandId, RingPickupId, StringComparison.Ordinal)) return PickupRefusal(npc) != null;
            if (OverwatchRingHidden.Contains(commandId) && ScMilitary.SpeaksAsSoldier(npc)) return true;    // round MIL4; round MIL6: a patrol's soldier
#if SC_V34
            // only while the ring's Equipment entry is the redirected one (0-XNPCCore 3.4.06+ AND the redirect patched - the Fable
            // review of U1, finding 4): otherwise Inventory is the ring's only way into her inventory
            if (string.Equals(commandId, RingInventoryId, StringComparison.Ordinal)) return ScEquipRedirect.OpenPatched && ScEquipRedirect.Redirects(npc);
#endif
            return false;
        }

        public static Type NpcPickupType { get { return ScTypes.Find("XNPCVoiceControl.Core.NpcPickup"); } }
        public static Type HerRingType { get { return ScTypes.Find("XNPCVoiceControl.Harmony.HerRingPage"); } }
        /// <summary>Voice Control 3.4.04's hold-E ring (its table): the ring patches are expected only with it.</summary>
        public static bool HasHoldERing { get { return ScTypes.Find("XNPCVoiceControl.Core.Pure.HoldERingTable") != null; } }

        /// <summary>SCore's EntitySyncUtils.Collect(int entityId, int playerId), public static void.</summary>
        public static MethodBase CollectTarget()
        {
            return Returning(AccessTools.DeclaredMethod(typeof(EntitySyncUtils), "Collect", new[] { typeof(int), typeof(int) }), typeof(void), true);
        }

        /// <summary>NpcPickup.TryPickup(EntityAlive npc, EntityPlayer player), internal static, returning its internal enum PickupResult.</summary>
        public static MethodBase TryPickupTarget()
        {
            Type t = NpcPickupType;
            MethodInfo m = t != null ? AccessTools.DeclaredMethod(t, "TryPickup", new[] { typeof(EntityAlive), typeof(EntityPlayer) }) : null;
            return m != null && m.IsStatic && m.ReturnType.IsEnum ? m : null;
        }

        /// <summary>vanilla's Entity.UpdateActivationCommands(EntityPlayerLocal), public bool (Voice Control's ring entries are enabled in its postfix).</summary>
        public static MethodBase ActivationTarget()
        {
            return Returning(AccessTools.DeclaredMethod(typeof(Entity), "UpdateActivationCommands", new[] { typeof(EntityPlayerLocal) }), typeof(bool), false);
        }

        /// <summary>HerRingPage.Open(int playerEntityId, int npcEntityId), public void on an internal class ("Jobs and orders"'s page).</summary>
        public static MethodBase HerRingOpenTarget()
        {
            Type t = HerRingType;
            return t != null ? Returning(AccessTools.DeclaredMethod(t, "Open", new[] { typeof(int), typeof(int) }), typeof(void), false) : null;
        }

        /// <summary>B1, first layer: SCore's Collect - whoever calls it, on any machine (a client's request reaches the server's too).</summary>
        [HarmonyPatch]
        public static class Patch_NoCollect
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                try
                {
                    if (CollectTarget() != null) return true;
                    ScLog.Err("pick-up guard: SCore's EntitySyncUtils.Collect(int, int) not found (SCore update?) - a member could be picked up as an item from the hold-E ring");
                }
                catch (Exception e) { ScLog.Once("vc-bind-collect", e); }
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return CollectTarget(); }

            /// <summary>__0 the NPC's entity id, __1 the player's.</summary>
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            public static bool Prefix(int __0, int __1)
            {
                try
                {
                    World w = ScCommunity.World;
                    EntityAlive npc = w != null ? w.GetEntity(__0) as EntityAlive : null;
                    string key = PickupRefusal(npc);
                    if (key == null) return true;
                    Count("collect-refused");
                    TellPickupRefused(w.GetEntity(__1) as EntityPlayer, npc, key);
                    ScLog.Out("pick-up refused: " + ScCommunity.DisplayName(npc) + " (" + npc.entityId + ") is " + (key == "scVoiceWalk" ? "one of the community or GRANITE's" : "one of an enclave or a band")
                              + " - SCore's Collect skipped");
                    return false;
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-collect", e);
                    return true;
                }
            }
        }

        /// <summary>B1, second layer: Voice Control's pick-up (the ring, the page) answers Refused for SC's people, with SC's line.</summary>
        [HarmonyPatch]
        public static class Patch_RingPickup
        {
            /// <summary>PickupResult.Refused, boxed (the enum is internal: read by name in Prepare).</summary>
            private static object refused;

            [HarmonyPrepare]
            public static bool Prepare()
            {
                try
                {
                    MethodInfo m = TryPickupTarget() as MethodInfo;
                    if (m == null)
                    {
                        if (ChatType != null && HasHoldERing) ScLog.Err("pick-up guard: Voice Control's NpcPickup.TryPickup(EntityAlive, EntityPlayer) not found (Voice Control update?) - SCore's Collect still refuses SC's people, silently");
                        return false;
                    }
                    refused = Enum.Parse(m.ReturnType, "Refused");
                    return true;
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-bind-trypickup", e);
                    return false;
                }
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return TryPickupTarget(); }

            /// <summary>__0 the NPC, __1 the player; the result by ref as object (a value-type return: Harmony boxes and unboxes it).</summary>
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            public static bool Prefix(EntityAlive __0, EntityPlayer __1, ref object __result)
            {
                try
                {
                    string key = PickupRefusal(__0);
                    if (key == null) return true;
                    __result = refused;
                    Count("ring-pickup-refused");
                    TellPickupRefused(__1, __0, key);
                    ScLog.Out("pick-up refused: " + ScCommunity.DisplayName(__0) + " (" + __0.entityId + ") - Voice Control's Pick me up answered Refused");
                    return false;
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-trypickup", e);
                    return true;
                }
            }
        }

        /// <summary>
        /// B1, third layer: the hold-E ring (vanilla's activation radial; Voice Control enables its entries in its own postfix on
        /// UpdateActivationCommands) shows no "Pick me up" on SC's people - this postfix runs after Voice Control's (Priority.Last)
        /// and disables that one entry, the call's answer (any entry enabled) recomputed. Round U1 (D2): and no "Inventory" on a
        /// member whose "Equipment" opens SC's member panel (HiddenRingEntry).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_RingNoPickupEntry
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                try
                {
                    if (!HasHoldERing) return false;            // Voice Control before 3.4.04: no ring entry to hide
                    if (ActivationTarget() != null) return true;
                    ScLog.Err("pick-up guard: Entity.UpdateActivationCommands(EntityPlayerLocal) not found (game update?) - the hold-E ring lists Pick me up on SC's people (picking it is refused)");
                }
                catch (Exception e) { ScLog.Once("vc-bind-activation", e); }
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return ActivationTarget(); }

            /// <summary>__0 the local player the ring is for (round nc4: the Orders entry's follower test).</summary>
            [HarmonyPostfix]
            [HarmonyPriority(Priority.Last)]
            public static void Postfix(Entity __instance, EntityPlayerLocal __0, ref bool __result)
            {
                try
                {
                    EntityTrader npc = __instance as EntityTrader;
                    if (npc == null) return;
                    EntityActivationCommand[] cmds = __instance.GetActivationCommands();
                    if (cmds == null) return;
                    bool changed = false, any = false;
                    for (int i = 0; i < cmds.Length; i++)
                    {
                        if (cmds[i].enabled && HiddenRingEntry(npc, cmds[i].commandId, __0))
                        {
                            EntityActivationCommand c = cmds[i];
                            c.enabled = false;
                            cmds[i] = c;
                            changed = true;
                        }
                        any |= cmds[i].enabled;
                    }
                    if (!changed) return;
                    __result = any;
                    ringEntryHidden++;
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-ring-entry", e);
                }
            }
        }

        /// <summary>
        /// B1: "Jobs and orders"'s page (HerRingPage, the order wheel locked on her) lists no "Pick me up" for SC's people; round
        /// U1 (D2): and no "Inventory" for a member whose "Equipment" opens SC's member panel (HiddenRingEntry). Voice Control
        /// 3.4 only: 3.5.00 removed the page (round P35), so Prepare skips this class quietly there.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_HerRingNoPickup
        {
            private static FieldInfo fSockets, fEntries, fCommandId;

            [HarmonyPrepare]
            public static bool Prepare()
            {
                try
                {
                    Type t = HerRingType;
                    // round P35: Voice Control 3.5.00 removed the page ("Jobs and orders") with no successor; "Pick me up" is
                    // left on the hold-E ring only, which the other layers cover - nothing to guard, nothing to report
                    if (t == null) return false;
                    if (HerRingOpenTarget() == null)
                    {
                        if (ChatType != null && HasHoldERing) ScLog.Err("pick-up guard: Voice Control's HerRingPage.Open(int, int) not found (Voice Control update?) - Jobs and orders lists Pick me up on SC's people (picking it is refused)");
                        return false;
                    }
                    fSockets = AccessTools.Field(t, "_sockets");
                    fEntries = AccessTools.Field(t, "_entries");
                    Type entry = fEntries != null && fEntries.FieldType.IsArray ? fEntries.FieldType.GetElementType() : null;
                    fCommandId = entry != null ? AccessTools.Field(entry, "CommandId") : null;
                    if (fSockets != null && fSockets.FieldType.IsArray && fCommandId != null && fCommandId.FieldType == typeof(string)) return true;
                    ScLog.Err("pick-up guard: HerRingPage's _sockets / _entries / HoldERingEntry.CommandId not found (Voice Control update?) - Jobs and orders lists Pick me up on SC's people (picking it is refused)");
                }
                catch (Exception e) { ScLog.Once("vc-bind-herring", e); }
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return HerRingOpenTarget(); }

            /// <summary>
            /// __0 the player's entity id (round nc4: the Orders entry's follower test), __1 the NPC's; the two parallel arrays lose
            /// the entry together (Commit indexes both alike).
            /// </summary>
            [HarmonyPostfix]
            public static void Postfix(object __instance, int __0, int __1)
            {
                try
                {
                    World w = ScCommunity.World;
                    EntityAlive npc = w != null ? w.GetEntity(__1) as EntityAlive : null;
                    if (__instance == null || npc == null) return;
                    EntityPlayer player = w.GetEntity(__0) as EntityPlayer;
                    Array entries = fEntries.GetValue(__instance) as Array, sockets = fSockets.GetValue(__instance) as Array;
                    if (entries == null || sockets == null || entries.Length != sockets.Length) return;
                    var keep = new List<int>(entries.Length);
                    for (int i = 0; i < entries.Length; i++)
                        if (!HiddenRingEntry(npc, fCommandId.GetValue(entries.GetValue(i)) as string, player)) keep.Add(i);
                    if (keep.Count == entries.Length) return;
                    Array e2 = Array.CreateInstance(entries.GetType().GetElementType(), keep.Count);
                    Array s2 = Array.CreateInstance(sockets.GetType().GetElementType(), keep.Count);
                    for (int k = 0; k < keep.Count; k++)
                    {
                        e2.SetValue(entries.GetValue(keep[k]), k);
                        s2.SetValue(sockets.GetValue(keep[k]), k);
                    }
                    fEntries.SetValue(__instance, e2);
                    fSockets.SetValue(__instance, s2);
                    Count("ring-page-pickup-hidden");
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-herring", e);
                }
            }
        }

        // ------------------------------------------------------------------ MayEngage (3.4) ----

        /// <summary>3.4: Voice Control's engage consideration (UAI.UAIConsiderationMayEngage.GetScore(Context, object)), or null.</summary>
        public static MethodBase MayEngageTarget()
        {
            Type t = ScTypes.Find("UAI.UAIConsiderationMayEngage");
            MethodInfo m = t != null ? AccessTools.DeclaredMethod(t, "GetScore", new[] { typeof(UAI.Context), typeof(object) }) : null;
            return m != null && m.ReturnType == typeof(float) ? m : null;
        }

        /// <summary>
        /// SC's people who fight at will, as every leaderless NPC did on 3.2: a raider; a community member or stand-in with no
        /// leader or owner (a resident at their post, a garrison stand-in); one of an enclave's people with none; E13a: one of a
        /// band on the road (drifters fight off what comes at them on the way, the trouble's zombies first of all). The leader
        /// test is 3.2 MayEngage's own (SCore's GetLeaderOrOwner).
        /// </summary>
        internal static bool EngagesAtWill(EntityAlive e)
        {
            if (e == null || e.Buffs == null) return false;
            if (ScXnpc.IsRaider(e)) return true;
            if (!IsCommunityNpc(e) && !ScEnclavePeople.IsEnclaveNpc(e) && !ScBands.IsBandNpc(e)) return false;
            // C1: a resident on a work shift has an owner (the player) only for 0-XNPCCore's crafting - still a resident in a fight
            return EntityUtilities.GetLeaderOrOwner(e.entityId) == null || ScWork.OnShift(e.entityId);
        }

        /// <summary>
        /// 3.4: SC's leaderless people fire at range again. Every attack and approach action of 0-XNPCCore's
        /// SdcsNpcRangedAdvanced carries MayEngage. On 3.2 it passed any NPC without a leader (return 1); 3.4 sends a
        /// leaderless one through its "wild" rule (EngageRules.ShouldEngageWild: its revenge target, an enemy within 5 m, an
        /// enemy targeting it within 15 m, or a 10 s commitment within 20 m) - so SC's raiders stopped shooting at players at
        /// range and residents and enclave people held fire until an intruder was 5 m away or hit them, which SC's base
        /// defence and enclave sieges need. For those three (EngagesAtWill) a refusal (0) becomes 3.2's 1; a pass keeps
        /// Voice Control's own score (StickScore, 0..1: a little under 1 for an enemy that is not the current target, so the
        /// NPC sticks to the one it is fighting - turning that into 1 made it switch targets). Everyone else - a follower, a
        /// stranger, 0-XNPCCore's own NPCs - keeps 3.4's rules, the original still runs first (its commitment and log
        /// bookkeeping), and nothing else of XNPC's package changes.
        /// Round n08 (the user's rule): a member at home (a resident, not on watch) leaves alone an enemy that is after nobody
        /// - its attack and revenge targets are neither a member nor a player - outside a home attack, whatever Voice Control
        /// said (its wild rule passes any enemy within 5 m). UAIConsiderationScIntruder.LeavesAlone.
        ///
        /// A postfix rather than an SC copy of SdcsNpcRangedAdvanced without MayEngage: residents and enclave people carry
        /// XNPC's packages through npcSdcsBase (decision D1), so a copy would mean a second package list per body and an
        /// XML fork of XNPC's actions to keep up with each release; the postfix touches the one gate. Bound by name (no
        /// reference to Voice Control's DLL), off without it (Prepare), listed in ModApi's ExpectedTargets.
        /// Round nc1 (the audit's finding C: Tom, 7242, fought weakly at home - SC's own bug, not the update): the refusal became a
        /// flat 1, a perfect score, so a zombie 26 m out past DefendBaseRadius scored MeleeApproach 5.0 - and since a survivor
        /// class sets no SdcsKeepTarget, MeleeAttack on the biker in reach could at best tie at 5.0, and vanilla's
        /// UAIPackage.DecideAction keeps the first strictly higher score, so MeleeApproach (listed first) won every tie: he walked
        /// off from the fight in front of him. Now a refusal becomes RefusalPass (0.85), below Voice Control's own pass for the
        /// enemy she is fighting (round nc3 removed nc1's second rule, 0 beyond DefendBaseRadius for a resident at home: it
        /// gated every shot, so residents stopped shooting zombies that followed the player out of the base). As a follower
        /// Voice Control refuses the far zombie itself, which is why followers never showed it.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_MayEngage
        {
            /// <summary>Round nc1: what Voice Control's refusal becomes for SC's people who fight at will (was 1, 3.2's answer).</summary>
            private const float RefusalPass = 0.85f;     // the review: below Voice Control's 0.9 for a non-current enemy, not tied

            [HarmonyPrepare]
            public static bool Prepare()
            {
                try
                {
                    if (MayEngageTarget() != null) return true;
                    if (ChatType != null)
                        ScLog.Err("UAIConsiderationMayEngage.GetScore(Context, object) not found (Voice Control update?) - raiders, residents and enclave people hold fire at range");
                }
                catch (Exception e) { ScLog.Once("vc-bind-mayengage", e); }
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return MayEngageTarget(); }

            [HarmonyPostfix]
            public static void Postfix(UAI.Context _context, object target, ref float __result)
            {
                try
                {
                    EntityAlive self = _context != null ? _context.Self : null;
                    float raw = __result;                        // round wp1 (review WP1-M1): for the no-swing watchdog
                    // round n08 (the user's rule): at home a resident fights only an enemy that is after somebody - Voice
                    // Control's own wild pass (an enemy within 5 m, a 10 s commitment) included
                    if (UAI.UAIConsiderationScIntruder.LeavesAlone(self, target as EntityAlive))
                    {
                        if (__result > 0f) Count("mayengage-home-wanderer");
                        __result = 0f;
                        ScArms.NoteEngage(self, target as EntityAlive, raw, 0f);
                        return;
                    }
                    if (__result > 0f) { ScArms.NoteEngage(self, target as EntityAlive, raw, __result); return; }   // Voice Control let it fight: its stick score stands
                    if (!EngagesAtWill(self)) { ScArms.NoteEngage(self, target as EntityAlive, raw, __result); return; }
                    // round nc3 (the user, 2026-11-21: "members continue engaging a zombie even if that zombie leaves the base,
                    // especially if they're attacking me" - Leo stopped shooting the zombies chasing the player the moment they
                    // followed the player out): nc1's 0 beyond DefendBaseRadius is gone - it gated every shot of 0-XNPCCore's
                    // ranged package, not only the walk. Tom's far-target walk stays fixed by RefusalPass alone (below Voice
                    // Control's own pass for the enemy in reach, so MeleeAttack there outscores MeleeApproach toward a refused far
                    // one); the walk itself is bounded by the leash (ScReturn, PastLeash / ScTeam.NeedsGun), and a wanderer is
                    // still left alone (LeavesAlone, above)
                    __result = RefusalPass;
                    Count("mayengage-pass");
                    ScArms.NoteEngage(self, target as EntityAlive, raw, __result);
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-mayengage", e);
                }
            }
        }
#endif

        // ------------------------------------------------------------------ V1: the voice gate ----
        //
        // While SC's talk is open on one of the community's survivors, or SC's line still plays on them, Voice Control keeps
        // quiet on that NPC (ScVoice.HoldsVoice, MuteVcInTalk; the voice research report). Every one of its
        // utterances and its queued sentences is refused at the sinks it reaches - with the call's own callback invoked, so
        // its speech queue drains, onAllDone fires, s_proactiveGreetingBusy and _isWaitingForResponse clear as after a played
        // line. SC never calls Voice Control's StopSpeaking (it drops the queue without onAllDone and can wedge the greeting
        // flag for every NPC). The prefixes, all bound by name with the exact 3.4 / 3.2 signatures (identical but for
        // AcknowledgeCommand; X2: Voice Control 3.4.03 appended a parameter to four of them, and each target tries the 3.4.03
        // shape first, then the one before - FirstReturning), off by Prepare without Voice Control or on a changed signature
        // (ModApi then logs MISSING PATCH):
        //  - NPCAudioPlayer.OnWavBytesReady(byte[], VcTrace, Action, bool), private: every TTS sentence ends here, queued or
        //    prefetched before the talk opened included;
        //  - NPCAudioPlayer.PlayClipFile(ClipEntry, Action[, Action]): clip personalities - SC's own call (ScVoice.SelfCall) passes;
        //  - NPCAudioPlayer.SpeakStreaming(string, bool, Action, VcTrace, bool[, bool[, Action]]): Voice Control's every new TTS line; it starts
        //    with StopSpeaking whenever the player is playing, which would cut SC's clip before the sentence even reached
        //    OnWavBytesReady (NPCAudioPlayer.cs:933-936), so it is refused at the door;
        //  - NetPackageVCVoiceRelay.PlayVoiceLocally(int, byte[], float), private static (NetPackageNPCVoice before Voice Control
        //    3.4.02; both names are tried): another machine's relayed TTS (MP);
        //  - NPCChatComponent.PlayProactiveGreeting(string, string, bool) and SubtitleManager.AcknowledgeCommand: no VC HUD
        //    subtitle over SC's line panel. Skipping either leaves Voice Control's state exactly as before the call: the
        //    greeting sets s_proactiveGreetingBusy only inside, together with the callback that clears it, never touches
        //    _isWaitingForResponse, and has no subscribers to its speech events; AcknowledgeCommand is static and stateless.
        // Round nc4 (Voice Control 3.4.07, bundled with 0-XNPCCore 3.4.07): PlayClipFile and SpeakStreaming gained a last optional
        // Action onDropped - a line that ends without being heard (cut, stopped) calls it instead of onComplete. Each target tries
        // the 3.4.07 shape first; the prefixes read onDropped from __args at its position (DroppedIndex: -1 on an older shape),
        // never as a named parameter, which an older shape could not bind. A line SC silences here is one Voice Control's caller
        // never hears: its onDropped runs when it passed one, else its onComplete as before - exactly one of the two
        // (ScVoice.RunSilenced, counted per sink for sc voice gate).
        // The answer pass (the player speaking to that NPC through Voice Control during the talk): a prefix on
        // NPCChatComponent.ProcessPlayerMessage (push-to-talk, typed chat) and, 3.4 only, DialogActionSayCarrying.PerformAction
        // (the dialog's "What are you carrying?" row, answered with a say-line). Not IsWaitingForResponse: Voice Control
        // clears it before the answer reaches the sinks (on the first streamed chunk, and in HandleLLMResponse before its
        // SpeakStreaming), so it would let the first words through and swallow the rest.

        public static Type AudioPlayerType { get { return ScTypes.Find("XNPCVoiceControl.TTS.NPCAudioPlayer"); } }
        private static Type TraceType { get { return ScTypes.Find("XNPCVoiceControl.Core.Pure.VcTrace"); } }
        private static Type ClipEntryType { get { return ScTypes.Find("XNPCVoiceControl.Core.ClipEntry"); } }
        private static Type PhraseTriggerType { get { return ScTypes.Find("XNPCVoiceControl.PhraseTrigger"); } }

        private static MethodBase Returning(MethodInfo m, Type ret, bool isStatic)
        {
            return m != null && m.ReturnType == ret && m.IsStatic == isStatic ? m : null;
        }

        /// <summary>
        /// X2: the first of several exact signatures that exists. Voice Control 3.4.03 appended a parameter to five of the
        /// methods SC hooks here (isReply, cacheEligible, lineId, paid), and 3.4.07 onDropped to two (round nc4); the newest shape
        /// goes first, the ones before it after. Every prefix takes its parameters by name, and each of those names is in every
        /// shape - an appended one is read from __args by position (DroppedIndex), never by name.
        /// </summary>
        private static MethodBase FirstReturning(Type t, string name, Type ret, bool isStatic, params Type[][] shapes)
        {
            foreach (Type[] shape in shapes)
            {
                MethodBase m = Returning(AccessTools.DeclaredMethod(t, name, shape), ret, isStatic);
                if (m != null) return m;
            }
            return null;
        }

        /// <summary>
        /// NPCAudioPlayer.OnWavBytesReady(byte[] wavBytes, VcTrace e2e, Action onComplete, bool isAck, bool isReply), private;
        /// no isReply before Voice Control 3.4.03.
        /// </summary>
        public static MethodBase WavReadyTarget()
        {
            Type t = AudioPlayerType, tr = TraceType;
            if (t == null || tr == null) return null;
            return FirstReturning(t, "OnWavBytesReady", typeof(void), false,
                new[] { typeof(byte[]), tr, typeof(Action), typeof(bool), typeof(bool) },
                new[] { typeof(byte[]), tr, typeof(Action), typeof(bool) });
        }

        /// <summary>
        /// NPCAudioPlayer.PlayClipFile(ClipEntry entry, Action onComplete, Action onDropped = null) since Voice Control 3.4.07
        /// (round nc4), (ClipEntry, Action) before it. The new shape first.
        /// </summary>
        public static MethodBase PlayClipFileTarget()
        {
            Type t = AudioPlayerType, ce = ClipEntryType;
            if (t == null || ce == null) return null;
            return FirstReturning(t, "PlayClipFile", typeof(void), false,
                new[] { ce, typeof(Action), typeof(Action) },
                new[] { ce, typeof(Action) });
        }

        /// <summary>
        /// NPCAudioPlayer.SpeakStreaming(string text, bool cacheEligible, Action onComplete, VcTrace e2e, bool isAck,
        /// bool isReply, Action onDropped = null); no onDropped before Voice Control 3.4.07 (round nc4), no isReply before
        /// 3.4.03. The newest shape first.
        /// </summary>
        public static MethodBase SpeakStreamingTarget()
        {
            Type t = AudioPlayerType, tr = TraceType;
            if (t == null || tr == null) return null;
            return FirstReturning(t, "SpeakStreaming", typeof(void), false,
                new[] { typeof(string), typeof(bool), typeof(Action), tr, typeof(bool), typeof(bool), typeof(Action) },
                new[] { typeof(string), typeof(bool), typeof(Action), tr, typeof(bool), typeof(bool) },
                new[] { typeof(string), typeof(bool), typeof(Action), tr, typeof(bool) });
        }

        /// <summary>
        /// Round nc4: the position of a target's Action onDropped (Voice Control 3.4.07), or -1 when its shape has none. The
        /// prefixes read it from __args at that position.
        /// </summary>
        public static int DroppedIndex(MethodBase m)
        {
            if (m == null) return -1;
            ParameterInfo[] ps = m.GetParameters();
            for (int i = 0; i < ps.Length; i++)
                if (ps[i].Name == "onDropped" && ps[i].ParameterType == typeof(Action)) return i;
            return -1;
        }

        /// <summary>Round nc4: the onDropped among a call's arguments (at DroppedIndex), or null.</summary>
        internal static Action DroppedArg(object[] args, int index)
        {
            return args != null && index >= 0 && index < args.Length ? args[index] as Action : null;
        }

        /// <summary>Round VO13 review: a bool parameter's position by name (isReply: Voice Control 3.4.03 on), or -1.</summary>
        public static int BoolIndex(MethodBase m, string name)
        {
            if (m == null) return -1;
            ParameterInfo[] ps = m.GetParameters();
            for (int i = 0; i < ps.Length; i++)
                if (ps[i].Name == name && ps[i].ParameterType == typeof(bool)) return i;
            return -1;
        }

        /// <summary>
        /// Round VO13 review: the call says whether it is a reply to the player - 1 yes, 0 no, -1 it cannot say (no isReply in
        /// this Voice Control, or a sink without one).
        /// </summary>
        internal static int ReplyArg(object[] args, int index)
        {
            if (args == null || index < 0 || index >= args.Length || !(args[index] is bool)) return -1;
            return (bool)args[index] ? 1 : 0;
        }

        /// <summary>
        /// Round VO13 review: the same call again, later (ScVoicePause's resume) - the target through reflection, which runs it
        /// with its patches (this prefix asks the gate again then). Built only while the game is paused; the arguments copied.
        /// Round VO13 re-check: also while answers are held with the game resumed (ScVoicePause.HoldingCalls), so a new one can
        /// wait behind them; a byte[] argument (a sentence's WAV) is copied too, in case Voice Control reuses its buffer.
        /// </summary>
        internal static Action Replay(MethodBase original, object instance, object[] args)
        {
            if (original == null || args == null || !(ScVoicePause.Now || ScVoicePause.HoldingCalls)) return null;
            object[] copy = (object[])args.Clone();
            for (int i = 0; i < copy.Length; i++)
            {
                byte[] b = copy[i] as byte[];
                if (b != null) copy[i] = (byte[])b.Clone();
            }
            return () => original.Invoke(instance, copy);
        }

        /// <summary>
        /// The relay's PlayVoiceLocally(int npcEntityId, byte[] wavData, float volume), private static: on
        /// NetPackageVCVoiceRelay since Voice Control 3.4.02 (the class was renamed; method and parameters the same), on
        /// NetPackageNPCVoice before it. The new name first.
        /// </summary>
        public static MethodBase RelayTarget()
        {
            foreach (string name in RelayTypes)
            {
                Type t = ScTypes.Find(name);
                if (t == null) continue;
                MethodBase m = Returning(AccessTools.DeclaredMethod(t, "PlayVoiceLocally", new[] { typeof(int), typeof(byte[]), typeof(float) }), typeof(void), true);
                if (m != null) return m;
            }
            return null;
        }

        /// <summary>The relay package's class: Voice Control 3.4.02's name, then the one before it.</summary>
        private static readonly string[] RelayTypes = { "XNPCVoiceControl.NetPackageVCVoiceRelay", "XNPCVoiceControl.NetPackageNPCVoice" };

        /// <summary>
        /// NPCChatComponent.PlayProactiveGreeting(string greeting, string localizedSubtitle, bool showSubtitle, bool
        /// cacheEligible); no cacheEligible before Voice Control 3.4.03.
        /// </summary>
        public static MethodBase GreetingTarget()
        {
            Type t = ChatType;
            if (t == null) return null;
            return FirstReturning(t, "PlayProactiveGreeting", typeof(void), false,
                new[] { typeof(string), typeof(string), typeof(bool), typeof(bool) },
                new[] { typeof(string), typeof(string), typeof(bool) });
        }

        /// <summary>
        /// SubtitleManager.AcknowledgeCommand, static: Voice Control 3.4.03 (EntityAlive npc, PhraseTrigger trigger, string
        /// fallbackText, VcTrace e2e, string localizedSubtitle, string lineId); 3.4.01/02 have no lineId; 3.2 (Voice Control
        /// 3.2.06) has no localizedSubtitle either. Patch_ScAck reads localizedSubtitle at __args[4], the same in both 3.4 shapes.
        /// </summary>
        public static MethodBase AckTarget()
        {
            Type t = ScTypes.Find("XNPCVoiceControl.UI.SubtitleManager"), pt = PhraseTriggerType, tr = TraceType;
            if (t == null || pt == null || tr == null) return null;
#if SC_V34
            return FirstReturning(t, "AcknowledgeCommand", typeof(void), true,
                new[] { typeof(EntityAlive), pt, typeof(string), tr, typeof(string), typeof(string) },
                new[] { typeof(EntityAlive), pt, typeof(string), tr, typeof(string) });
#else
            Type[] args = { typeof(EntityAlive), pt, typeof(string), tr };
            return Returning(AccessTools.DeclaredMethod(t, "AcknowledgeCommand", args), typeof(void), true);
#endif
        }

        /// <summary>NPCChatComponent.ProcessPlayerMessage(string playerMessage, EntityPlayer player, bool usedName, Action&lt;string&gt; onComplete, VcTrace e2e).</summary>
        public static MethodBase PlayerMessageTarget()
        {
            Type t = ChatType, tr = TraceType;
            if (t == null || tr == null) return null;
            return Returning(AccessTools.DeclaredMethod(t, "ProcessPlayerMessage", new[] { typeof(string), typeof(EntityPlayer), typeof(bool), typeof(Action<string>), tr }), typeof(void), false);
        }

        /// <summary>The gate can bind: the target, every parameter the prefix takes by name, and the _npcEntity field it reads.</summary>
        private static bool Bindable(MethodBase m, string label, Type npcFieldOn, params string[] paramNames)
        {
            try
            {
                if (m == null)
                {
                    if (ChatType != null) ScLog.Err("voice gate: " + label + " not found (Voice Control update?) - Voice Control can talk over SC's line there");
                    return false;
                }
                ParameterInfo[] ps = m.GetParameters();
                foreach (string name in paramNames)
                {
                    bool found = false;
                    foreach (ParameterInfo p in ps) if (p.Name == name) { found = true; break; }
                    if (!found)
                    {
                        ScLog.Err("voice gate: " + label + " has no parameter '" + name + "' (Voice Control update?) - not patched");
                        return false;
                    }
                }
                if (npcFieldOn != null)
                {
                    FieldInfo f = AccessTools.Field(npcFieldOn, "_npcEntity");
                    if (f == null || f.FieldType != typeof(EntityAlive))
                    {
                        ScLog.Err("voice gate: " + npcFieldOn.Name + "._npcEntity not found (Voice Control update?) - " + label + " not patched");
                        return false;
                    }
                }
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("vc-gate-bind-" + label, e);
                return false;
            }
        }

        /// <summary>
        /// The gate's common body: true runs Voice Control's call; false swallows it, one of its callbacks invoked first. Round
        /// nc4: the line is silenced, not said in SC's voice - its onDropped (Voice Control 3.4.07) when the call passed one,
        /// else its onComplete as before; never both (ScVoice.RunSilenced).
        /// Round VO13 review: while the game is paused, an answer to the player (reply: the call's isReply; -1, it cannot say:
        /// the NPC the player spoke to) is held instead and the same call made again at the resume (replay; its callbacks wait
        /// with it, as for a long line) - ScVoice.DeferWhilePaused. Every other line is swallowed while paused.
        /// Round VO13 re-check: an answer also waits while others are held with the game resumed, behind them.
        /// </summary>
        private static bool Pass(EntityAlive npc, string sink, string what, Action onComplete, Action onDropped = null, int reply = -1,
                                 object owner = null, Action replay = null)
        {
            bool swallow;
            try
            {
                if (replay != null && ScVoice.DeferWhilePaused(npc, sink, what, reply, owner, replay, onComplete, onDropped)) return false;
                swallow = ScVoice.Swallow(npc, sink, what);
            }
            catch (Exception e)
            {
                ScLog.Once("vc-gate-" + sink, e);
                return true;
            }
            if (!swallow) return true;
            // the call still ends: Voice Control's queue moves on, its greeting-busy flag and waiting state clear
            ScVoice.RunSilenced(npc, sink, onComplete, onDropped);
            return false;
        }

        [HarmonyPatch]
        public static class Patch_GateWavReady
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bindable(WavReadyTarget(), "NPCAudioPlayer.OnWavBytesReady", AudioPlayerType, "onComplete"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return WavReadyTarget(); }

            /// <summary>Round VO13 review: an answer that arrives while the game is paused waits for the resume (Pass).</summary>
            [HarmonyPrefix]
            public static bool Prefix(EntityAlive ____npcEntity, Action onComplete, object __instance, MethodBase __originalMethod, object[] __args)
            {
                return Pass(____npcEntity, "OnWavBytesReady", "a TTS sentence", onComplete, null, ReplyArg(__args, replyAt), __instance,
                            Replay(__originalMethod, __instance, __args));
            }

            /// <summary>Round VO13 review: the target's isReply position (-1 before Voice Control 3.4.03), read once.</summary>
            private static readonly int replyAt = BoolIndex(WavReadyTarget(), "isReply");
        }

        [HarmonyPatch]
        public static class Patch_GatePlayClipFile
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bindable(PlayClipFileTarget(), "NPCAudioPlayer.PlayClipFile", AudioPlayerType, "onComplete"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return PlayClipFileTarget(); }

            /// <summary>
            /// Round nc4: onDropped read from __args (DroppedIndex), never by name - Voice Control before 3.4.07 has none. Round
            /// VO13 review: no isReply here - a clip on the NPC the player spoke to counts as the answer while paused (Pass).
            /// </summary>
            [HarmonyPrefix]
            public static bool Prefix(EntityAlive ____npcEntity, Action onComplete, object[] __args, object __instance, MethodBase __originalMethod)
            {
                if (ScVoice.SelfCall) return true;      // SC's own line
                return Pass(____npcEntity, "PlayClipFile", "a voice clip", onComplete, DroppedArg(__args, droppedAt), -1, __instance,
                            Replay(__originalMethod, __instance, __args));
            }

            /// <summary>Round nc4: the target's onDropped position (-1 before Voice Control 3.4.07), read once.</summary>
            private static readonly int droppedAt = DroppedIndex(PlayClipFileTarget());
        }

        [HarmonyPatch]
        public static class Patch_GateSpeakStreaming
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bindable(SpeakStreamingTarget(), "NPCAudioPlayer.SpeakStreaming", AudioPlayerType, "onComplete", "isAck"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return SpeakStreamingTarget(); }

            /// <summary>
            /// Round nc4: onDropped read from __args (DroppedIndex), never by name - Voice Control before 3.4.07 has none. Round
            /// VO13 review: a reply (isReply) that arrives while the game is paused waits for the resume (Pass); an ack does not.
            /// </summary>
            [HarmonyPrefix]
            public static bool Prefix(EntityAlive ____npcEntity, Action onComplete, bool isAck, object[] __args, object __instance, MethodBase __originalMethod)
            {
                return Pass(____npcEntity, "SpeakStreaming", isAck ? "a spoken ack" : "a TTS line", onComplete, DroppedArg(__args, droppedAt),
                            isAck ? 0 : ReplyArg(__args, replyAt), __instance, Replay(__originalMethod, __instance, __args));
            }

            /// <summary>Round nc4: the target's onDropped position (-1 before Voice Control 3.4.07), read once.</summary>
            private static readonly int droppedAt = DroppedIndex(SpeakStreamingTarget());
            /// <summary>Round VO13 review: the target's isReply position (-1 before Voice Control 3.4.03), read once.</summary>
            private static readonly int replyAt = BoolIndex(SpeakStreamingTarget(), "isReply");
        }

        [HarmonyPatch]
        public static class Patch_GateRelay
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bindable(RelayTarget(), "NetPackageVCVoiceRelay.PlayVoiceLocally (NetPackageNPCVoice before 3.4.02)", null, "npcEntityId"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return RelayTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(int npcEntityId)
            {
                try
                {
                    if (!ScVoice.MayHold(npcEntityId)) return true;
                    World w = GameManager.Instance != null ? GameManager.Instance.World : null;
                    EntityAlive npc = w != null ? w.GetEntity(npcEntityId) as EntityAlive : null;
                    return !ScVoice.Swallow(npc, "PlayVoiceLocally", "a relayed TTS sentence");
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-gate-relay", e);
                    return true;
                }
            }
        }

        [HarmonyPatch]
        public static class Patch_GateGreeting
        {
            [HarmonyPrepare]
            public static bool Prepare() { return HasNpcField() && Bindable(GreetingTarget(), "NPCChatComponent.PlayProactiveGreeting", null, "showSubtitle"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return GreetingTarget(); }

            /// <summary>Skipped whole: no HUD subtitle, no synthesis. State as before the call (see the section's note).</summary>
            [HarmonyPrefix]
            public static bool Prefix(EntityAlive ____npcEntity, bool showSubtitle)
            {
                return Pass(____npcEntity, "PlayProactiveGreeting", showSubtitle ? "a greeting" : "an NPC-to-NPC line", null);
            }
        }

        [HarmonyPatch]
        public static class Patch_GateAck
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bindable(AckTarget(), "SubtitleManager.AcknowledgeCommand", null, "npc"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return AckTarget(); }

            /// <summary>Say-lines (ammo.dry and the rest), order acks and refusals: skipped whole, HUD subtitle and speech.</summary>
            [HarmonyPrefix]
            public static bool Prefix(EntityAlive npc)
            {
                return Pass(npc, "AcknowledgeCommand", "an ack or say-line", null);
            }
        }

        /// <summary>The answer pass: the player spoke to this NPC through Voice Control (push-to-talk, typed chat).</summary>
        [HarmonyPatch]
        public static class Patch_GatePlayerMessage
        {
            [HarmonyPrepare]
            public static bool Prepare() { return HasNpcField() && Bindable(PlayerMessageTarget(), "NPCChatComponent.ProcessPlayerMessage", null, "playerMessage", "player"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return PlayerMessageTarget(); }

            [HarmonyPrefix]
            public static void Prefix(EntityAlive ____npcEntity, string playerMessage, EntityPlayer player)
            {
                try
                {
                    if (player == null || string.IsNullOrEmpty(playerMessage) || playerMessage.Trim().Length == 0) return;
                    ScVoice.PlayerSpoke(____npcEntity, "the player spoke to them");
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-gate-message", e);
                }
            }
        }
#if SC_V34

        /// <summary>
        /// 3.4: DialogActionSayCarrying.PerformAction(EntityPlayer player) - 0-XNPCCore's "What are you carrying?" row (action
        /// type SayCarrying, 1-XNPCVoiceControl; Voice Control 3.4.01 to 3.4.05), answered with a say-line through
        /// AcknowledgeCommand. Global namespace; only Voice Control's own type counts.
        /// </summary>
        public static MethodBase SayCarryingTarget()
        {
            Type chat = ChatType, t = SayCarryingType;
            if (chat == null || t == null) return null;
            return Returning(AccessTools.DeclaredMethod(t, "PerformAction", new[] { typeof(EntityPlayer) }), typeof(void), false);
        }

        /// <summary>
        /// Round U1 (B3): Voice Control's DialogActionSayCarrying, or null - 0-XNPCCore 3.4.06 removed it with its "What are you
        /// carrying?" row. The gate below is then simply not wanted: no error, and ModApi does not expect it.
        /// </summary>
        public static Type SayCarryingType
        {
            get
            {
                Type chat = ChatType, t = ScTypes.Find("DialogActionSayCarrying");
                return chat != null && t != null && t.Assembly == chat.Assembly ? t : null;
            }
        }

        /// <summary>
        /// The answer pass, 3.4: the player picked "What are you carrying?" in the open talk. Round U1 (B3): optional - with no
        /// such type (0-XNPCCore 3.4.06) it is skipped without a word; a later version that brings the type back binds it again.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_GateSayCarrying
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                if (SayCarryingType == null) return false;
                return Bindable(SayCarryingTarget(), "DialogActionSayCarrying.PerformAction", null);
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return SayCarryingTarget(); }

            [HarmonyPrefix]
            public static void Prefix()
            {
                try { ScVoice.PlayerAskedInTalk("the player asked what they carry"); }
                catch (Exception e) { ScLog.Once("vc-gate-saycarrying", e); }
            }
        }
#endif

        // ------------------------------------------------------------------ V2: SC's greetings, XNPCCore's lines in SC's voices ----
        //
        // The voice research report, option (b). Three prefixes, bound by name with the exact 3.4 signatures (Prepare false
        // without Voice Control or on a changed signature; ModApi then logs MISSING PATCH), each try/catch + ScLog.Once
        // letting Voice Control run on any error:
        //  - NPCChatComponent.TriggerProactiveGreeting(EntityPlayer player), public instance void (VC34 NPCChatComponent.cs
        //    :1296): skipped for one of the community's survivors SC greets itself (ScGreetings.OwnsGreeting: their voice has
        //    a clip of their greeting). Skipping it whole leaves Voice Control's state as if its chance roll had failed (its
        //    cooldown, contact and LLM call all live inside), so it greets them again once SC's clip is gone.
        //  - SubtitleManager.AcknowledgeCommand (V1's AckTarget): say-lines, wheel and voice orders, refusals in SC's voice
        //    (ScBarks.SubstituteAck); skipped whole when SC plays its clip, as V1's gate does - it is static and stateless.
        //  - NPCAudioPlayer.SpeakStreaming (V1's SpeakStreamingTarget): Voice Control's fixed lines and the chat path's acks
        //    by their words (ScBarks.SubstituteSpeech); SC's clip gets Voice Control's onComplete, so its queue and waiting
        //    state end as after its own sentence.
        // The two shared with V1's gate run after it (Priority.Low; every prefix runs, Harmony ANDs their answers) and leave a
        // call the gate swallowed alone (__runOriginal false). Neither substitutes while Voice Control is saying something on
        // that NPC: SpeakStreaming would stop its own queue first, which SC never does (REPORT 1.5). EnqueueSpeech is not
        // hooked: in Voice Control 3.4 it carries only the LLM's streamed chunks (NPCChatComponent.cs:131, :606), never a
        // fixed line.
        // Round MP4 (multiplayer): Voice Control relays its text-to-speech to the players within 32 m (OnWavBytesReady); a line
        // SC says in its place never reaches OnWavBytesReady, so on the server SC sends its own clip to the same players
        // (ScBarks.RelayVc) - except inside SayToEarshot (Patch_ScSayLineScope), whose say-line Voice Control sends to the
        // clients itself. TriggerProactiveGreeting runs on the greeted player's own machine; on a client OwnsGreeting answers
        // from the server's facts (the copy of the registry, synced cvars), as the server greets that player by them.

        /// <summary>NPCChatComponent.TriggerProactiveGreeting(EntityPlayer player), public instance void.</summary>
        public static MethodBase TriggerGreetingTarget()
        {
            Type t = ChatType;
            if (t == null) return null;
            return Returning(AccessTools.DeclaredMethod(t, "TriggerProactiveGreeting", new[] { typeof(EntityPlayer) }), typeof(void), false);
        }

        /// <summary>V2: Voice Control's walk-up greeting is skipped where SC greets the survivor itself.</summary>
        [HarmonyPatch]
        public static class Patch_ScGreetsInstead
        {
            [HarmonyPrepare]
            public static bool Prepare() { return HasNpcField() && Bindable(TriggerGreetingTarget(), "NPCChatComponent.TriggerProactiveGreeting", null, "player"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return TriggerGreetingTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(EntityAlive ____npcEntity, EntityPlayer player)
            {
                try
                {
                    if (!ScGreetings.OwnsGreeting(____npcEntity, player)) return true;
                    Count("greeting-sc-instead");
                    return false;
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-sc-greets", e);
                    return true;
                }
            }
        }

        /// <summary>V2: a say-line, order ack or refusal SC has recorded in that survivor's voice plays SC's clip instead.</summary>
        [HarmonyPatch]
        public static class Patch_ScAck
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bindable(AckTarget(), "SubtitleManager.AcknowledgeCommand", null, "npc", "trigger", "fallbackText"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return AckTarget(); }

            /// <summary>
            /// __args: npc, trigger, fallbackText, e2e, localizedSubtitle (3.4), lineId (Voice Control 3.4.03+). Round m1w (P1):
            /// the say-line's id goes to ScBarks too - an older Voice Control's shape has none (null: matched by its words).
            /// </summary>
            [HarmonyPrefix]
            [HarmonyPriority(Priority.Low)]
            public static bool Prefix(object[] __args, bool __runOriginal)
            {
                if (!__runOriginal) return true;           // V1's gate swallowed it
                try
                {
                    string sub = __args.Length > 4 ? __args[4] as string : null;
                    string lineId = __args.Length > 5 ? __args[5] as string : null;     // round m1w (P1)
                    return !ScBarks.SubstituteAck(__args[0] as EntityAlive, __args[1], __args[2] as string, sub, lineId);
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-sc-ack", e);
                    return true;
                }
            }
        }

        /// <summary>
        /// Round MP4: SubtitleManager.SayToEarshot(EntityAlive npc, string text, string lineId), public static void - Voice
        /// Control's say-line, sent to the clients in earshot by its own package (NetPackageVCSayLine).
        /// </summary>
        public static MethodBase SayToEarshotTarget()
        {
            Type t = ScTypes.Find("XNPCVoiceControl.UI.SubtitleManager");
            if (t == null) return null;
            return Returning(AccessTools.DeclaredMethod(t, "SayToEarshot", new[] { typeof(EntityAlive), typeof(string), typeof(string) }), typeof(void), true);
        }

        /// <summary>
        /// Round MP4 (D_npc 4.9 point 5): while Voice Control's SayToEarshot runs (ScBarks.SayLineDepth). It sends the say-line to
        /// the clients in earshot itself - each runs AcknowledgeCommand, and SC's Patch_ScAck there - so a line SC says in its
        /// place inside it (Patch_ScAck, Patch_ScSpeech on the host) is not relayed again; any other line SC says in Voice
        /// Control's place on the server goes to the players Voice Control's own voice relay would have reached (ScBarks.RelayVc).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_ScSayLineScope
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bindable(SayToEarshotTarget(), "SubtitleManager.SayToEarshot", null); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return SayToEarshotTarget(); }

            [HarmonyPrefix]
            public static void Prefix(EntityAlive __0, string __1, string __2)
            {
                ScBarks.SayLineDepth++;
                try { ScBarks.NoteSayLine(__0, __1, __2); } catch (Exception) { }   // review m8 (re-check F1): on whom, when, which line
            }

            [HarmonyFinalizer]
            public static void Finalizer()
            {
                if (ScBarks.SayLineDepth > 0) ScBarks.SayLineDepth--;
            }
        }

        /// <summary>
        /// V2: a fixed line or chat-path ack SC has recorded in that survivor's voice plays SC's clip instead, with Voice Control's
        /// onComplete. Round nc4: and its onDropped (Voice Control 3.4.07), run instead when SC's clip is cut short or the line is
        /// only silenced (ScBarks.SubstituteSpeech).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_ScSpeech
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bindable(SpeakStreamingTarget(), "NPCAudioPlayer.SpeakStreaming", AudioPlayerType, "text", "onComplete", "isAck"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return SpeakStreamingTarget(); }

            [HarmonyPrefix]
            [HarmonyPriority(Priority.Low)]
            public static bool Prefix(EntityAlive ____npcEntity, string text, Action onComplete, bool isAck, bool __runOriginal, object[] __args)
            {
                if (!__runOriginal) return true;           // V1's gate swallowed it (and ran one of its callbacks)
                try
                {
                    return !ScBarks.SubstituteSpeech(____npcEntity, text, onComplete, isAck, DroppedArg(__args, droppedAt));
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-sc-speech", e);
                    return true;
                }
            }

            /// <summary>Round nc4: the target's onDropped position (-1 before Voice Control 3.4.07), read once.</summary>
            private static readonly int droppedAt = DroppedIndex(SpeakStreamingTarget());
        }

        // ------------------------------------------------------------------ E8: voice chat context ----
        //
        // Voice Control's LLM chat knows the enclave an NPC belongs to (the ideas design; ScVoiceContext).
        // Its system prompt is VC's cached BuildSystemPrompt (built at Initialize, so it could not carry a standing that
        // changes), its action-tag list, then per message the RAG memories, the sense block and the player's name, and goes
        // out in LLMService.SendStreamingChatRequest - called only from NPCChatComponent's chat coroutine on the main thread
        // (3.4 NPCChatComponent.cs:588), which builds the request body synchronously before its Task.Run (LLMService.cs:517).
        // So a prefix there, with the NPC's entity id (argument 0) and the prompt (argument 1, by ref), adds SC's paragraph to
        // that one request. Injected by index, the parameters' names don't matter. VoiceEnclaveContext switches it off.
        // The spoken trade: PhraseTriggerHandler.OpenTraderInventory (private), Voice Control's "trade" phrase - also reached
        // from its OpenInventory phrase on a trader - is let through its leaderless gate (PhraseTriggerHandler.cs:1051) and
        // on 3.4 opens 0-XNPCCore's stock trade for any unhired body with trader id 64 (:432), which every survivor body has
        // on 3.4, without asking AllowActivationCommand - even in a fight: it is one of the commands Voice Control lets
        // through while a leaderless NPC is in combat (NPCChatComponent.IsCombatPassableCommand). So the talk prompt's
        // refusal (X9) does not reach it. A prefix refuses it for the NPCs whose talk prompt is refused
        // (ScVoiceContext.TradeRefusal) with a spoken line, set as the subtitle too (ActionSubtitleOverride: ExecuteMatch
        // shows the trigger's own reply - "Take a look at my wares." - otherwise).
        // Both bound by name with the exact signatures (3.4 and 3.2 alike), off by Prepare without Voice Control or on a
        // changed signature (ModApi then logs MISSING PATCH).

        public static Type LlmServiceType { get { return ScTypes.Find("XNPCVoiceControl.LLMService"); } }
        private static Type ChatMessageType { get { return ScTypes.Find("XNPCVoiceControl.ChatMessage"); } }

        /// <summary>
        /// LLMService.SendStreamingChatRequest(int npcId, string systemPrompt, List&lt;ChatMessage&gt; conversationHistory, string
        /// playerMessage, CancellationToken interruptToken, Action&lt;string&gt; onChunk, Action&lt;string&gt; onComplete,
        /// Action&lt;string&gt; onError, VcTrace e2e = null), public instance void.
        /// </summary>
        public static MethodBase ChatRequestTarget()
        {
            Type t = LlmServiceType, cm = ChatMessageType, tr = TraceType;
            if (t == null || cm == null || tr == null) return null;
            Type[] args = { typeof(int), typeof(string), typeof(List<>).MakeGenericType(cm), typeof(string), typeof(System.Threading.CancellationToken),
                            typeof(Action<string>), typeof(Action<string>), typeof(Action<string>), tr };
            return Returning(AccessTools.DeclaredMethod(t, "SendStreamingChatRequest", args), typeof(void), false);
        }

        /// <summary>PhraseTriggerHandler.OpenTraderInventory(EntityAlive npc, EntityPlayer player, string npcName, string dialogText), private, string.</summary>
        public static MethodBase TradeTarget()
        {
            Type t = TriggerType;
            return t != null ? Returning(AccessTools.DeclaredMethod(t, "OpenTraderInventory", OrderArgs), typeof(string), false) : null;
        }
#if SC_V34

        /// <summary>PhraseTriggerHandler.OpenInventoryRouted(EntityAlive, EntityPlayer, string, string), private string: the inventory phrase.</summary>
        public static MethodBase InventoryRoutedTarget()
        {
            Type t = TriggerType;
            return t != null ? Returning(AccessTools.DeclaredMethod(t, "OpenInventoryRouted", OrderArgs), typeof(string), false) : null;
        }

        /// <summary>Above 0 while Voice Control's inventory phrase runs: on a trader body it redirects to OpenTraderInventory (round 28).</summary>
        private static int inventoryAsked;

        /// <summary>
        /// Round 28 (the Trade bug): Voice Control's "show me your inventory" phrase on a trader body - every survivor body -
        /// goes through OpenTraderInventory too (OpenInventoryRouted's redirect), so the trade prefix below must know which phrase
        /// it is: this marks the inventory phrase while it runs (a finalizer: the mark goes on any exit).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_VoiceInventoryAsked
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                try
                {
                    if (InventoryRoutedTarget() != null) return true;
                    if (ChatType != null) ScLog.Warn("voice trade: PhraseTriggerHandler.OpenInventoryRouted not found (Voice Control update?) - \"show me your inventory\" by voice is refused on members like the trade");
                }
                catch (Exception e) { ScLog.Once("vc-bind-inventory", e); }
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return InventoryRoutedTarget(); }

            [HarmonyPrefix]
            public static void Prefix() { inventoryAsked++; }

            [HarmonyFinalizer]
            public static void Finalizer() { if (inventoryAsked > 0) inventoryAsked--; }
        }

        /// <summary>
        /// Round 28 (the Trade bug, findings_x3): a member or a stand-in never trades by voice, in any state. Voice Control opens
        /// 0-XNPCCore's stock trade (selling her pack) for a trader-64 body with no player leader - a resident at home, a runner,
        /// a stand-in - and her inventory for one with a leader. The trade phrase is refused with a friendly line
        /// (scVoiceNoTradeMember); the inventory phrase (redirected here on her trader body) opens her SCore inventory - the
        /// talk's "Show me your inventory" - for a member who is not out on a run, and "not now" (scVoiceNoPackNow) for a runner
        /// or a stand-in, as the talk offers it to neither. False: the original is skipped.
        /// </summary>
        private static bool MemberTrade(object handler, EntityAlive npc, EntityPlayer player, string dialogText, ref string result)
        {
            string who = ScCommunity.DisplayName(npc) + " (" + npc.entityId + ")";
            if (inventoryAsked > 0)
            {
                bool away = npc.Buffs.GetCustomVar(ScRunners.OnRunCvar) > 0f || !(npc.Buffs.GetCustomVar("sc_member") > 0f);   // round MP2 (E9): the values
                if (!away && player != null && EntityUtilities.ExecuteCMD(npc.entityId, "OpenInventory", player))
                {
                    result = dialogText ?? "*opens inventory*";
                    Count("voice-inventory-member");
                    return false;
                }
                string later = Localization.Get("scVoiceNoPackNow");
                result = later;
                SetActionSubtitle(handler, later);
                Count("voice-inventory-member-refused");
                ScLog.Out("voice inventory refused: " + who + " - " + (away ? "a runner or a stand-in" : "SCore's OpenInventory failed"));
                return false;
            }
            string line = Localization.Get("scVoiceNoTradeMember");
            result = line;
            SetActionSubtitle(handler, line);
            Count("voice-trade-refused-member");
            ScLog.Out("voice trade refused: " + who + " is one of the community - members and stand-ins never trade");
            return false;
        }
#endif

        /// <summary>
        /// Round MIL6 (review): what one of GRANITE's soldiers answers to a spoken order SC refuses, by a residents' key the soldiers have
        /// words and a clip of their own for (scVoiceWalk, scVoiceNoHireStranger). With the clip: the key's row, which
        /// ScBarks.SubstituteSpeech knows and says in the soldier's voice and words; without it the soldiers' words themselves.
        /// The subtitle is the soldiers' words either way.
        /// </summary>
        private static string SoldierRefusal(object handler, EntityAlive npc, string key)
        {
            string row = Localization.Get(key), words = ScBarks.SoldierWordsOfKey(key) ?? row;
            SetActionSubtitle(handler, words);
            return ScBarks.HasClip(npc, key) ? row : words;
        }

        /// <summary>The handler's subtitle for the action just run (ExecuteMatch shows it instead of the trigger's own reply).</summary>
        private static FieldInfo subtitleField;
        private static bool subtitleFieldBound;

        /// <summary>
        /// Voice Control's ExecuteMatch (PhraseTriggerHandler.cs:1059-1073 in 3.4.06) speaks what the action returned but shows
        /// the trigger's own reply as the subtitle unless ActionSubtitleOverride is set - so SC's answer to a spoken trade or
        /// inventory (round 28, E8) and, since round m1p (the 3.4 port notes), to a spoken dismiss, pick-up or hire sets it too:
        /// the line shown is the line spoken. Never throws (it runs in those prefixes' catch blocks as well).
        /// </summary>
        private static void SetActionSubtitle(object handler, string text)
        {
            try
            {
                if (!subtitleFieldBound)
                {
                    subtitleFieldBound = true;
                    Type t = TriggerType;
                    FieldInfo f = t != null ? AccessTools.Field(t, "ActionSubtitleOverride") : null;
                    subtitleField = f != null && f.FieldType == typeof(string) && !f.IsStatic ? f : null;
                    if (subtitleField == null) ScLog.Warn("voice: PhraseTriggerHandler.ActionSubtitleOverride not found (Voice Control update?) - SC's answer to a spoken trade, inventory, dismiss, pick-up or hire shows Voice Control's own reply as its subtitle");
                }
                if (subtitleField != null && handler != null && !string.IsNullOrEmpty(text)) subtitleField.SetValue(handler, text);
            }
            catch (Exception e)
            {
                ScLog.Once("vc-subtitle", e);
            }
        }

        /// <summary>E8: every LLM chat request with one of an enclave's people carries what they know of their group.</summary>
        [HarmonyPatch]
        public static class Patch_VoiceEnclaveContext
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                try
                {
                    MethodBase m = ChatRequestTarget();
                    if (m == null)
                    {
                        if (ChatType != null) ScLog.Err("voice context: LLMService.SendStreamingChatRequest not found (Voice Control update?) - Voice Control's chat does not know the enclaves");
                        return false;
                    }
                    ParameterInfo[] ps = m.GetParameters();
                    if (ps.Length < 2 || ps[0].ParameterType != typeof(int) || ps[1].ParameterType != typeof(string)) return false;
                    return true;
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-bind-context", e);
                    return false;
                }
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return ChatRequestTarget(); }

            /// <summary>__0 the NPC's entity id, __1 the system prompt (by index: the names don't matter).</summary>
            [HarmonyPrefix]
            public static void Prefix(int __0, ref string __1)
            {
                try
                {
                    if (!ScConfig.VoiceEnclaveContext) return;
                    World w = ScCommunity.World;
                    EntityAlive npc = w != null ? w.GetEntity(__0) as EntityAlive : null;
                    string what;
                    string add = ScVoiceContext.For(npc, out what);
                    if (string.IsNullOrEmpty(add)) return;
                    __1 = (__1 ?? "") + "\n\n" + add;
                    Count(what != null && what.EndsWith(", hostile", StringComparison.Ordinal) ? "voice-context-hostile" : "voice-context-added");
                    ScLog.Verbose("voice context: " + ScCommunity.DisplayName(npc) + " (" + __0 + "), " + what + " - " + add.Length
                                  + " characters added to Voice Control's chat prompt");
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-context", e);
                }
            }
        }

        /// <summary>E8: the spoken "trade" is refused by the NPCs whose talk prompt is refused (a hostile enclave's people above all).</summary>
        [HarmonyPatch]
        public static class Patch_VoiceTradeHostile
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                try
                {
                    if (TradeTarget() != null) return true;
                    if (ChatType != null) ScLog.Err("voice trade: PhraseTriggerHandler.OpenTraderInventory not found (Voice Control update?) - a hostile enclave's people can be traded with by voice");
                }
                catch (Exception e) { ScLog.Once("vc-bind-trade", e); }
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return TradeTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(object __instance, object[] __args, ref string __result)
            {
                try
                {
                    EntityAlive npc = __args[0] as EntityAlive;
#if SC_V34
                    // round 28 (the Trade bug): members and stand-ins, in any state - their own line, not the hostile one
                    if (IsCommunityNpc(npc)) return MemberTrade(__instance, npc, __args[1] as EntityPlayer, __args[3] as string, ref __result);
                    // round MIL6: nor one of GRANITE's soldiers - the trade phrase and the inventory phrase alike, in the soldiers' words
                    if (ScMilitary.IsGraniteBody(npc) && !ScTrust.IsHostileTo(npc, __args[1] as EntityPlayer))
                    {
                        string w = ScBarks.SoldierWordsOf(ScBarks.SoldierGearStays);
                        __result = !string.IsNullOrEmpty(w) ? w : Localization.Get("scSolGearStays_1Said");
                        SetActionSubtitle(__instance, __result);
                        Count("voice-trade-refused-soldier");
                        ScLog.Out("voice trade refused: " + ScCommunity.DisplayName(npc) + " (" + npc.entityId + ") is one of GRANITE's soldiers (round MIL6)");
                        return false;
                    }
#endif
                    string why = ScVoiceContext.TradeRefusal(npc, __args[1] as EntityPlayer);
                    if (why == null) return true;
                    string line = Localization.Get("scVoiceNoTradeHostile");
                    __result = line;
                    SetActionSubtitle(__instance, line);
                    Count("voice-trade-refused");
                    ScLog.Out("voice trade refused: " + ScCommunity.DisplayName(npc) + " (" + npc.entityId + ") won't trade by voice - " + why);
                    return false;
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-trade", e);
                    return true;
                }
            }
        }
#if SC_V34

        // ------------------------------------------------------------------ round mt1 (part G, H1): the panel holds her ----
        //
        // The user (2026-11-25): "the equipment menu stays up when the NPC walks away. They shouldn't walk away when you are
        // managing equipment unless they go to investigate or engage enemies." Voice Control's interaction hold - the one every
        // talk uses - is what keeps an NPC in place: NPCChatComponent.UpdateChatPauseState (every frame, on every machine with
        // a component for her) holds her while the dialog with her, the trade window or the vanilla "looting" window bound to
        // her container is open on that machine (LocalHarvestWindowOpenOn). SC's member panel is its own window group and
        // closes the dialog as it opens, so the hold dropped the moment the panel came up: Guard walked her back to her post,
        // Wander, RoutineWalk, the jobs and SC's roam and small-talk took her (bug_gear_equip_window.md 2.1-2.2).
        // A postfix on LocalHarvestWindowOpenOn counts SC's panel (and Voice Control's own equipment window, NpcEquipGroup, for
        // its NPC - non-members, or everyone with MemberInventoryPanel off) as that window. From the Voice Control 3.4 decompile:
        //  - The hold only scores NoActiveChat 0 (UAIConsiderationNoActiveChat), which 0-XNPCCore puts on Guard, Stay, Wander,
        //    the follows, patrols, RoutineWalk, the medic walk and the jobs, and SC on ScAtPost, ScRoam, ScNightIdle, ScChat and
        //    ScGather. Every attack, approach, back-off, cover, throw, flee and LeaveArea, SC's base defense and its investigate
        //    walk carry no such gate: she still leaves to fight or investigate (the user's exception), and the panel then closes
        //    at a person's reach (XUiC_ScMemberInv.WalkedOff, round mt1's H3).
        //  - On a client its own component sees its own panel and tells the server (VCChatStateNotifier.Notify ->
        //    NetPackageVCChatState -> SetRemoteChatActive(player, true) for 45 s, refreshed every 20 s; the close sends false;
        //    ChatStateAuthorityRules takes it within the chat range, 15 m, 40 m for a hired NPC). On the host and in single
        //    player the host's component holds her and turns her to the player (hold reason "inventory").
        //  - Side effect, as in any talk: Voice Control stows her weapon while the hold is up and for ChatWeaponGraceSeconds
        //    (20 s) after; the panel's close no longer re-arms a member by name (XUiC_ScMemberInvGroup.ReArm, round mt1's F3).
        // Bound by name (a private static bool), off with one error line when Voice Control renamed it; listed in ModApi's
        // ExpectedTargets.

        /// <summary>Round mt1 (part G, H1): NPCChatComponent.LocalHarvestWindowOpenOn(EntityAlive), private static bool.</summary>
        public static MethodBase HarvestWindowTarget()
        {
            Type t = ChatType;
            return t != null ? Returning(AccessTools.DeclaredMethod(t, "LocalHarvestWindowOpenOn", new[] { typeof(EntityAlive) }), typeof(bool), true) : null;
        }

        [HarmonyPatch]
        public static class Patch_PanelHold
        {
            /// <summary>
            /// Voice Control's own equipment window (XUiC_NpcEquipWindow): its NPC (static s_npcId) and window group name; null without it.
            /// Round mt1 (review fix G-m5): a field ref bound once - FieldInfo.GetValue boxed an int for every NPC with a chat
            /// component, every frame, on every machine.
            /// </summary>
            private static AccessTools.FieldRef<int> equipNpc;
            private const string EquipGroup = "NpcEquipGroup";

            [HarmonyPrepare]
            public static bool Prepare()
            {
                try
                {
                    if (HarvestWindowTarget() == null)
                    {
                        if (ChatType != null)
                            ScLog.Err("NPCChatComponent.LocalHarvestWindowOpenOn(EntityAlive) not found (Voice Control update?) - a member walks off while her inventory panel is open");
                        return false;
                    }
                    // optional: without it only SC's panel counts
                    Type w = ScEquipRedirect.WindowType;      // Voice Control's own assembly only
                    FieldInfo f = w != null ? AccessTools.Field(w, "s_npcId") : null;
                    equipNpc = null;
                    try { if (f != null && f.IsStatic && f.FieldType == typeof(int)) equipNpc = AccessTools.StaticFieldRefAccess<int>(f); }   // round mt1 (review fix G-m5)
                    catch (Exception e) { ScLog.Once("vc-bind-panelhold-equip", e); }
                    return true;
                }
                catch (Exception e) { ScLog.Once("vc-bind-panelhold", e); }
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return HarvestWindowTarget(); }

            [HarmonyPostfix]
            public static void Postfix(EntityAlive __0, ref bool __result)
            {
                try
                {
                    if (__result || __0 == null) return;
                    int id = __0.entityId;
                    if (XUiC_ScMemberInvGroup.HoldsNpc(id))
                    {
                        __result = true;
                        return;
                    }
                    if (equipNpc != null && id > 0 && equipNpc() == id)     // round mt1 (review fix G-m5): no boxing
                    {
                        LocalPlayerUI ui = LocalPlayerUI.GetUIForPrimaryPlayer();
                        if (ui != null && ui.windowManager != null && ui.windowManager.IsWindowOpen(EquipGroup)) __result = true;
                    }
                }
                catch (Exception e)
                {
                    ScLog.Once("vc-panelhold", e);
                }
            }
        }
#endif
    }
}
