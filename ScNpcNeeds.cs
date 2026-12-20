using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round N35 (P1; the 3.5 feature audit's H1-H4, the NPCCore audit's A, the SCore audit's S1 and Voice Control's V2; the
    /// user's decision Q1): SC's people eat from the community, never by SCore's or 0-XNPCCore's needs. SCore 3.5.8's NPCNeeds
    /// gives a hired survivor hunger and thirst (its buffNPCNeeds), 0-XNPCCore 3.5.00 feeds that from her bag and tops the bag
    /// up from her leader's chests in the base (SdcsNeedsRestockTick), and Voice Control 3.5.00 warns about an unfed hire
    /// (CheckNeedsNeglect) and lets her quit over it (QuitOverNeglect). SC's members, outpost stand-ins, enclave people (an
    /// enlisted one too), band people and (round FV2's review, S1) a survivor coming with a player to see the home (sc_escort:
    /// the visit is free, and a guest eats nothing of yours) have none of it; a stranger hired the paid way keeps all of it.
    ///   - N1 NPCNeeds.ShouldHaveNeeds (SCore)                     postfix  false for SC's people: SCore pauses (or never
    ///        starts) their needs and takes buffNPCNeeds off them, which is what every later step reads.
    ///   - N2 AvatarSdcsNpcController.SdcsNeedsRestockTick (0-XNPCCore)  prefix   skipped for them (a backstop: it needs that
    ///        buff too): a base chest's food and drink are never taken for them.
    ///   - N3 NPCChatComponent.CheckNeedsNeglect (Voice Control)   prefix   skipped for them: no hunger warning.
    ///   - N4 NPCChatComponent.QuitOverNeglect (Voice Control)     prefix   false for them: no quit over neglect.
    ///   - StripNeglect (from Patches_VoiceControl.StripContract, every ticker pass for a member): the quit markers
    ///     (vcQuitLeader, vcQuitDay) and the last contract's leader and week come off, as the contract does.
    /// Bound by name (no reference to SCore or Voice Control); each Prepare says once what is missing. Host / owner side, as
    /// the methods themselves.
    /// </summary>
    public static class ScNpcNeeds
    {
        private static readonly Type[] NoArgs = new Type[0];

        /// <summary>0-XNPCCore 3.5.00's neglect markers (NeglectMarkerRules.LeaderCvar / DayCvar: who she quit and when).</summary>
        private static readonly string[] XnpcNeglectCvars = { "vcQuitLeader", "vcQuitDay" };

        private static string[] vcContract, vcNeglect;

        /// <summary>
        /// SC's people (Q1): a member or a stand-in (sc_member, sc_standin), an enclave's person (enlisted too), a band's, or a home
        /// visit's escort (round FV2's review, S1: the synced sc_escort, set before her leader - the free hire never eats from the
        /// leader's base chests). A paid companion asked to visit keeps her contract's needs. Round MILi (the review's M1): the
        /// stranded soldier (the synced sc_soldier) - no hunger or thirst, no restock from the leader's chests, no neglect.
        /// </summary>
        public static bool Ours(EntityAlive e)
        {
            return e != null && (Patches_VoiceControl.IsCommunityNpc(e) || ScEnclavePeople.IsEnclaveNpc(e) || ScBands.IsBandNpc(e)
                                 || ScVisit.IsEscortBody(e) || ScMilitary.IsGraniteBody(e));     // round MIL4: GRANITE's soldiers
        }

        // ------------------------------------------------------------------ targets ----

        public static Type NeedsType { get { return ScTypes.Find("NPCNeeds"); } }

        /// <summary>N1: SCore's public static bool NPCNeeds.ShouldHaveNeeds(EntityAlive).</summary>
        public static MethodBase ShouldTarget()
        {
            Type t = NeedsType;
            MethodInfo m = t != null ? AccessTools.DeclaredMethod(t, "ShouldHaveNeeds", new[] { typeof(EntityAlive) }) : null;
            return m != null && m.IsStatic && m.ReturnType == typeof(bool) ? m : null;
        }

        /// <summary>N2: 0-XNPCCore 3.5.00's needs restock (private, every frame from the controller's Update, self-throttled).</summary>
        public static MethodBase RestockTarget()
        {
            return AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "SdcsNeedsRestockTick", NoArgs);
        }

        /// <summary>N3: Voice Control 3.5.00's private void NPCChatComponent.CheckNeedsNeglect().</summary>
        public static MethodBase NeglectTarget()
        {
            Type t = Patches_VoiceControl.ChatType;
            MethodInfo m = t != null ? AccessTools.DeclaredMethod(t, "CheckNeedsNeglect", NoArgs) : null;
            return m != null && !m.IsStatic && m.ReturnType == typeof(void) ? m : null;
        }

        /// <summary>N4: Voice Control 3.5.00's private bool NPCChatComponent.QuitOverNeglect(string lineId, string reason).</summary>
        public static MethodBase QuitTarget()
        {
            Type t = Patches_VoiceControl.ChatType;
            MethodInfo m = t != null ? AccessTools.DeclaredMethod(t, "QuitOverNeglect", new[] { typeof(string), typeof(string) }) : null;
            return m != null && !m.IsStatic && m.ReturnType == typeof(bool) ? m : null;
        }

        /// <summary>Prepare's test: the target, or one error naming it while the mod it belongs to is loaded (quiet without that mod).</summary>
        private static bool Bound(Func<MethodBase> target, string label, bool ownerLoaded, string owner)
        {
            try
            {
                if (target() != null) return true;
                if (ownerLoaded)
                    ScLog.Err(owner + " method " + label + " not found - SurvivorCommunity's round N35 needs patch on it is off, so SC's"
                              + " people may get that mod's hunger, thirst or neglect (" + owner + " update?)");
            }
            catch (Exception e) { ScLog.Once("needs-bind-" + label, e); }
            return false;
        }

        // ------------------------------------------------------------------ the strip ----

        /// <summary>Voice Control's BillingContractRules.ContractCvars, read once (empty without Voice Control or the field).</summary>
        internal static string[] VcContractCvars
        {
            get
            {
                if (vcContract == null) vcContract = ReadStrings("XNPCVoiceControl.Core.Pure.BillingContractRules", "ContractCvars");
                return vcContract;
            }
        }

        /// <summary>The neglect and last-contract cvars to take off: 0-XNPCCore's markers and Voice Control's named fields.</summary>
        private static string[] NeglectCvars
        {
            get
            {
                if (vcNeglect != null) return vcNeglect;
                var list = new List<string>(XnpcNeglectCvars);
                foreach (string s in ReadStrings("XNPCVoiceControl.Core.Pure.NeglectRules", "MarkerLeaderCvar", "MarkerDayCvar"))
                    if (!list.Contains(s)) list.Add(s);
                foreach (string s in ReadStrings("XNPCVoiceControl.Core.Pure.BillingContractRules", "LastLeaderCvar", "LastWeekCvar"))
                    if (!list.Contains(s)) list.Add(s);
                vcNeglect = list.ToArray();
                return vcNeglect;
            }
        }

        /// <summary>
        /// Opus review (round N35): a name read from Voice Control's lists is taken off a member only when it cannot be one of the
        /// links SCore and SC keep her by (Leader, Owner, CurrentOrder and the like, SC's own sc_ cvars, SCore's $ cvars), should
        /// a later Voice Control add one to those lists. A name kept back is logged once (the lists are read once).
        /// </summary>
        private static bool Strippable(string cvar, string field)
        {
            if (string.IsNullOrEmpty(cvar)) return false;
            if (Array.IndexOf(KeepCvars, cvar) < 0 && !cvar.StartsWith("sc_", StringComparison.Ordinal) && !cvar.StartsWith("$", StringComparison.Ordinal))
                return true;
            ScLog.Out("Voice Control's " + field + " names '" + cvar + "', a link SC keeps its people by - left on them (round N35)");
            return false;
        }

        private static readonly string[] KeepCvars = { "Leader", "Owner", "CurrentOrder", "EntityID", "Guarding", "Persist", "CurrentWeaponClass" };

        /// <summary>Static string or string[] fields of a type, by name; the ones missing are skipped (no exception).</summary>
        private static string[] ReadStrings(string typeName, params string[] fields)
        {
            var list = new List<string>();
            try
            {
                Type t = ScTypes.Find(typeName);
                if (t == null) return list.ToArray();
                foreach (string name in fields)
                {
                    FieldInfo f = AccessTools.Field(t, name);
                    if (f == null || !f.IsStatic) continue;
                    object v = f.GetValue(null);
                    string one = v as string;
                    if (!string.IsNullOrEmpty(one)) { if (Strippable(one, name)) list.Add(one); continue; }
                    string[] many = v as string[];
                    if (many == null) continue;
                    foreach (string s in many) if (Strippable(s, name)) list.Add(s);
                }
            }
            catch (Exception e) { ScLog.Once("needs-read-" + typeName, e); }
            return list.ToArray();
        }

        /// <summary>
        /// The quit markers and the last contract's leader and week off one of SC's people (Patches_VoiceControl.StripContract
        /// calls it). True when one was there.
        /// </summary>
        internal static bool StripNeglect(EntityAlive e)
        {
            if (e == null || e.Buffs == null) return false;
            bool had = false;
            string[] names = NeglectCvars;
            for (int i = 0; i < names.Length; i++)
            {
                if (!e.Buffs.HasCustomVar(names[i])) continue;
                e.Buffs.RemoveCustomVar(names[i]);
                had = true;
            }
            if (had) Patches_VoiceControl.Count("n35-neglect-marks-stripped");
            return had;
        }

        // ------------------------------------------------------------------ the patches ----

        /// <summary>N1: SCore's needs never apply to SC's people (SCore pauses them and takes buffNPCNeeds off at its next check).</summary>
        [HarmonyPatch]
        public static class Patch_NoScoreNeeds
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(ShouldTarget, "NPCNeeds.ShouldHaveNeeds", NeedsType != null, "0-SCore"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return ShouldTarget(); }

            [HarmonyPostfix]
            public static void Postfix(EntityAlive __0, ref bool __result)
            {
                try
                {
                    if (!__result || !Ours(__0)) return;
                    __result = false;
                    Patches_Xnpc.Count("n35-score-needs-refused");
                }
                catch (Exception e)
                {
                    ScLog.Once("needs-should", e);
                }
            }
        }

        /// <summary>N2: 0-XNPCCore's needs restock never takes a base chest's food or drink for SC's people.</summary>
        [HarmonyPatch]
        public static class Patch_NoNeedsRestock
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Bound(RestockTarget, "AvatarSdcsNpcController.SdcsNeedsRestockTick", true, "0-XNPCCore"); }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return RestockTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(AvatarSDCSController __instance)
            {
                try
                {
                    EntityAlive e = __instance != null ? __instance.entity : null;
                    if (e == null || !Ours(e)) return true;
                    restockSkips++;                               // every frame: a plain counter, shown on the report
                    return false;
                }
                catch (Exception ex)
                {
                    ScLog.Once("needs-restock", ex);
                    return true;
                }
            }
        }

        private static int restockSkips, neglectSkips;

        /// <summary>N3: no Voice Control hunger warning (nor its neglect count) for SC's people.</summary>
        [HarmonyPatch]
        public static class Patch_NoNeglectCheck
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return Patches_VoiceControl.HasNpcField() && Bound(NeglectTarget, "NPCChatComponent.CheckNeedsNeglect", Patches_VoiceControl.ChatType != null, "Voice Control");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return NeglectTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(EntityAlive ____npcEntity)
            {
                try
                {
                    if (!Ours(____npcEntity)) return true;
                    neglectSkips++;
                    return false;
                }
                catch (Exception e)
                {
                    ScLog.Once("needs-neglect", e);
                    return true;
                }
            }
        }

        /// <summary>N4: SC's people never quit over neglect (the backstop behind N1 and N3).</summary>
        [HarmonyPatch]
        public static class Patch_NoNeglectQuit
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                return Patches_VoiceControl.HasNpcField() && Bound(QuitTarget, "NPCChatComponent.QuitOverNeglect", Patches_VoiceControl.ChatType != null, "Voice Control");
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return QuitTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(EntityAlive ____npcEntity, string __0, string __1, ref bool __result)
            {
                try
                {
                    if (!Ours(____npcEntity)) return true;
                    __result = false;
                    Patches_VoiceControl.Count("n35-neglect-quit-refused");
                    ScLog.OnceOut("needs-quit-" + ____npcEntity.entityId, ScCommunity.DisplayName(____npcEntity) + " would have quit over neglect (Voice Control: "
                               + (__0 ?? "?") + ", " + (__1 ?? "?") + ") - SC's people never do (round N35)");
                    return false;
                }
                catch (Exception e)
                {
                    ScLog.Once("needs-quit", e);
                    return true;
                }
            }
        }

        /// <summary>The report line's part (sc xnpc).</summary>
        public static string Report()
        {
            return "needs: restock skipped " + restockSkips + " frames, neglect checks skipped " + neglectSkips;
        }
    }
}
