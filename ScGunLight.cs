// round fl1: new file - an SC body's gun light follows its switch (the light mods' events fired again after Hand.Equip)
using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FL1 (2026-12-03; the user's screenshot: by day a big white glow dome around a survivor whose gun carries a
    /// flashlight). The dome is the gun light's "glow" and "dust" children, which 0-XNPCCore 3.4.07 switches on for every
    /// lit NPC gun light (its own `&lt;Light&gt;&lt;GunLightGlow&gt;` setting, left alone here). Why the light was lit by day:
    ///
    /// vanilla 3.4's Hand.Equip seats the held model, then fires the activation events (FireActivationEvents: each mod with
    /// an onSelfItemActivate trigger gets onSelfItemActivate or onSelfItemDeactivate by its Activated), and only THEN
    /// onSelfHoldingItemCreated. IZY Classic (IGP_Classic's Visible Mods) appends a third-person group to modGunFlashlight
    /// (FlashlightFOR3rdPV, requirement !IsFPV - true for every entity but the local player): onSelfHoldingItemCreated
    /// activates #HeldItemRoot/flashlight2, and the activate and deactivate events switch flashlight_lightSource2 under
    /// parent_transform "flashlight2", which MinEventActionSetTransformActive finds with GameUtils.FindDeepChildActive
    /// (active children only). At the activation events flashlight2 is not active yet, so they find nothing and the
    /// third-person light keeps its prefab default whatever the mod's Activated says. 0-XNPCCore switches a gun light by
    /// Activated and a rebuild (SdcsGunLight.Apply), and every rebuild (its own, SC's ShowHand) runs Equip again. Vanilla's
    /// own side-attachment flashlight (AttachPrefabToHeldItem on onSelfHoldingItemCreated) has the same order.
    ///
    /// The fix: a postfix on Hand.Equip, for SC's own bodies (ScXnpc.IsBody) on every machine (the host and each client build
    /// the held model): once Equip is done, each mod's activation event is fired again, as FireActivationEvents fires it
    /// (the mod as the context's ItemValue, the model as its Transform, IsEquipping on so vanilla's silent_on_equip toggle
    /// sounds stay silent), and the context is put back. Never FireActivationEvents itself: it also calls the toolbelt's
    /// changed callback. Firing the event its Activated already names again is harmless (it sets the same objects active).
    /// Evidence: the Light components under the held model before and after; when the second firing changed any, one log
    /// line per body and item per world ("light: ...") and the counters fl1-light-refire / fl1-light-set in sc xnpc.
    /// One Harmony target (Hand::Equip, ModApi's ExpectedTargets). Nothing logged when nothing changed.
    /// </summary>
    public static class ScGunLight
    {
        /// <summary>Hand.Equip(ItemInventoryData): vanilla 3.4, private (publicized), seats a held item's model.</summary>
        public static MethodBase Target()
        {
            return AccessTools.DeclaredMethod(typeof(Hand), "Equip", new[] { typeof(ItemInventoryData) });
        }

        /// <summary>
        /// Fires each light mod's activation event again (the mods FireActivationEvents fires: a mod whose class has an
        /// onSelfItemActivate trigger), after Equip has seated the model and fired onSelfHoldingItemCreated. Returns how many
        /// it fired. The context's ItemValue and Transform are put back and IsEquipping (a counter) is lowered again, also on
        /// a throw. Logs once per body and item per world when a light under the model changed.
        /// </summary>
        internal static int Refire(EntityAlive e, ItemInventoryData held)
        {
            if (e == null || held == null) return 0;
            ItemValue iv = held.itemValue;
            if (iv == null || iv.IsEmpty() || iv.ModificationCount <= 0) return 0;
            ItemClass ic = iv.ItemClass;
            if (ic == null || ic.ItemTags.Test_AnySet(Hand.IgnoreWhenHeld)) return 0;   // vanilla fires none for these
            Transform model = held.model;
            MinEventParams ctx = e.MinEventContext;
            if (model == null || ctx == null || !ReferenceEquals(ctx.Self, e)) return 0;
            Light[] lights = null;
            bool[] lit = null;
            int fired = 0;
            string changedMod = null;
            bool wasOn = false, switchOn = false;
            ItemValue keepItem = ctx.ItemValue;
            Transform keepTransform = ctx.Transform;
            e.IsEquipping = true;
            try
            {
                ctx.Transform = model;
                for (int i = 0; i < iv.ModificationCount; i++)
                {
                    ItemValue mod = iv.GetModification(i);
                    if (mod == null || mod.IsEmpty() || mod.ItemClass == null || !mod.ItemClass.HasTrigger(MinEventTypes.onSelfItemActivate)) continue;
                    if (lights == null)
                    {
                        lights = model.GetComponentsInChildren<Light>(true);
                        lit = Lit(lights);
                    }
                    ctx.ItemValue = mod;
                    mod.FireEvent(mod.Activated ? MinEventTypes.onSelfItemActivate : MinEventTypes.onSelfItemDeactivate, ctx);
                    fired++;
                    bool[] now = Lit(lights);
                    int k = FirstChanged(lit, now);
                    if (k >= 0 && changedMod == null)
                    {
                        changedMod = ScHanded.NameOf(mod) ?? ("type " + mod.type);
                        wasOn = lit[k];
                        switchOn = mod.Activated;
                    }
                    lit = now;
                }
            }
            finally
            {
                ctx.ItemValue = keepItem;
                ctx.Transform = keepTransform;
                e.IsEquipping = false;
            }
            if (fired > 0) Patches_Xnpc.Count("fl1-light-refire");
            if (changedMod != null)
            {
                Patches_Xnpc.Count("fl1-light-set");
                string item = ScHanded.NameOf(iv) ?? ("type " + iv.type);
                ScLog.OnceOut("fl1-light:" + e.entityId + ":" + item, Line(ScCommunity.DisplayName(e), e.entityId, item, wasOn, switchOn, changedMod));
            }
            return fired;
        }

        /// <summary>Each light's state: lit = enabled and active in the hierarchy (sdcslight's "lit").</summary>
        private static bool[] Lit(Light[] lights)
        {
            var s = new bool[lights.Length];
            for (int i = 0; i < lights.Length; i++) s[i] = lights[i] != null && lights[i].enabled && lights[i].gameObject.activeInHierarchy;
            return s;
        }

        /// <summary>The first index whose state differs between the two, or -1 (null counts as none).</summary>
        internal static int FirstChanged(bool[] before, bool[] after)
        {
            if (before == null || after == null) return -1;
            int n = Math.Min(before.Length, after.Length);
            for (int i = 0; i < n; i++) if (before[i] != after[i]) return i;
            return -1;
        }

        /// <summary>The log line of a light the second firing changed: who, which gun, was it on, its switch, the mod.</summary>
        internal static string Line(string who, int id, string item, bool wasOn, bool switchOn, string mod)
        {
            return "light: " + who + "'s " + item + " third-person light was " + (wasOn ? "on" : "off") + " with its flashlight "
                   + (switchOn ? "on" : "off") + "; set to match (mod " + mod + ", entity " + id + ")";
        }

        /// <summary>
        /// After vanilla's Hand.Equip, for SC's own bodies: the light mods' activation events once more, now that
        /// onSelfHoldingItemCreated has made the objects they switch (see the class).
        /// </summary>
        [HarmonyPatch]
        public static class Patch_GunLightFollowsSwitch
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                if (Target() != null) return true;
                ScLog.Warn("Hand.Equip(ItemInventoryData) not found (a game update?) - an SC survivor's third-person gun light may not follow its switch (round FL1 off)");
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return Target(); }

            /// <summary>__0 the slot data Equip seated (vanilla's _held).</summary>
            [HarmonyPostfix]
            public static void Postfix(ItemInventoryData __0)
            {
                try
                {
                    if (__0 == null) return;
                    EntityAlive e = __0.holdingEntity;
                    if (!ScXnpc.IsBody(e)) return;
                    Refire(e, __0);
                }
                catch (Exception ex)
                {
                    ScLog.Once("gun-light-equip", ex);
                }
            }
        }
    }
}
