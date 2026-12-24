using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace SurvivorCommunity
{
    /// <summary>
    /// The hooks behind ScTrust (survivor trust toward the player).
    ///
    /// Who the player can hurt: SCore answers EntityTargetingUtilities.CanDamage(player, survivor) false for every
    /// survivor - whiteriver is Neutral (400) to the player and SCore counts Neutral as friendly fire for an EntityNPC -
    /// and its prefix on ItemActionDynamic.hitTarget returns that answer directly, so a melee swing on a survivor never
    /// landed at all. Bullets, arrows and thrown weapons went through CanTakeDamage, which Patches_Npc.Patch_FriendlyFire
    /// already opened. Patch_CanDamage applies the same rule (ScTrust.PlayerMayHurt) one level down, so melee lands too.
    ///
    /// Who the survivor fights: SCore's faction primitive EntityUtilities.GetFactionRelationship(self, target) feeds
    /// IsEnemy (the UAI target filter), CanDamage both ways and IsFriend. Patch_FactionRelationship answers 0 (hate) for
    /// a survivor and the player it is hostile to, in either order - the survivor attacks that player on sight and its
    /// hits land, the player's companions and members see it as an enemy - and leaves every other pair alone.
    ///
    /// The hit that starts it: Patch_DamageResponse, a postfix on ProcessDamageResponseLocal, which runs once on the host for
    /// every landed hit (the host's own, and a client's through NetPackageDamageEntity). Round FF1: on both of SCore's NPC
    /// classes (it was EntityAliveSDXV4 alone), and a friendly NPC's warnings come first: ScFriendlyFire keeps a hit from landing
    /// at all until every one is given, and says whose rule the one after them goes to (Landed).
    ///
    /// E2: a hit on one of an enclave's people goes to the enclave's rules instead (ScEnclavePeople.OnHitBy: the whole
    /// enclave hostile), and the faction check also answers 0 between a body of an enclave turned hostile
    /// and a player, one of the community or a player's companion (ScEnclavePeople.HostilePair) - residents share the
    /// survivors' faction, so without it they would watch such a body raid the base.
    ///
    /// E13a: a hit on one of a band's people goes to the band's rule (ScBands.OnHitBy: a drifter band turns as a whole);
    /// ScTrust.Subject leaves band bodies out, so they never carry a wild survivor's own grudge.
    ///
    /// Round 29b (3.4): the same postfix shows ScRunnerCall every landed hit first, so a supply runner with a handheld radio
    /// hurt by a raider or a zombie radios for help (its own tests: a runner's body, an enemy's hit).
    ///
    /// Round MP6 (part relations): an enclave turned hostile is hostile to the community that turned it (HostilePair finds the
    /// other side's community: ScRelations.SideCid); a player's hit on another community's member or stand-in makes that
    /// community's people hold a grudge against the player (ScRelations.OnMemberHit), and the faction check answers 0 between
    /// them and that player (ScRelations.GrudgePair).
    /// </summary>
    public static class Patches_Trust
    {
        [HarmonyPatch(typeof(EntityTargetingUtilities), nameof(EntityTargetingUtilities.CanDamage))]
        public static class Patch_CanDamage
        {
            [HarmonyPostfix]
            public static void Postfix(EntityAlive self, Entity target, ref bool __result)
            {
                try
                {
                    if (__result) return;
                    EntityPlayer p = self as EntityPlayer;
                    if (p == null) return;
                    if (ScTrust.PlayerMayHurt(target as EntityAlive, p)) __result = true;
                }
                catch (Exception e)
                {
                    ScLog.Once("trust-candamage", e);
                }
            }
        }

        [HarmonyPatch(typeof(EntityUtilities), nameof(EntityUtilities.GetFactionRelationship))]
        public static class Patch_FactionRelationship
        {
            [HarmonyPostfix]
            public static void Postfix(EntityAlive self, EntityAlive target, ref float __result)
            {
                // hot: per target, per action, per AI decision, for every NPC - type tests and one dictionary hit
                // round EV1: the people of a random event - no enemies among themselves; an ambush holds its fire (one volatile read while no event is on)
                if (ScEvents.AnyFellow && ScEvents.Truce(self, target, ref __result)) return;
                if (__result <= 0f) return;
                // E2: a body of an enclave turned hostile against a player, one of the community or a player's companion, in
                // either order (one volatile read while no enclave is hostile; then two cvar reads and a set hit)
                if (ScEnclavePeople.AnyHostile && ScEnclavePeople.HostilePair(self, target)) { __result = 0f; return; }
                // round MP6 (part relations): a member or stand-in of a community that holds a grudge against this player (they hit
                // one of its people: the user's decision 4), in either order (one volatile read while no community holds one)
                if (ScRelations.AnyGrudge && ScRelations.GrudgePair(self, target)) { __result = 0f; return; }
                EntityPlayer p = self as EntityPlayer;
                EntityAlive npc = target;
                if (p == null)
                {
                    p = target as EntityPlayer;
                    npc = self;
                }
                if (p == null || npc == null || npc is EntityPlayer) return;
                if (ScTrust.IsHostileTo(npc, p)) __result = 0f;
            }
        }

        [HarmonyPatch]
        public static class Patch_DamageResponse
        {
            [HarmonyPrepare]
            public static bool Prepare() { return Patches_FriendlyFire.LocalTargets().Count > 0; }

            [HarmonyTargetMethods]
            public static IEnumerable<MethodBase> TargetMethods() { return Patches_FriendlyFire.LocalTargets(); }

            [HarmonyPostfix]
            public static void Postfix(EntityAlive __instance, DamageResponse _dmResponse, bool __runOriginal)
            {
                try
                {
                    // round FF1: a hit that did nothing here (ScFriendlyFire: a soft one, warned about there) is no landed hit
                    if (!__runOriginal) return;
                    // any landed hit, even one the armour soaked up (the user's rule); a killing blow ends it anyway (round FF1: one
                    // that only downed them - 0-XNPCCore's catch - still turns them)
                    if (!ScCommunity.IsHost || __instance == null) return;
                    DamageSource src = _dmResponse.Source;
                    if (_dmResponse.Fatal)
                    {
                        if (__instance.IsDead() || src == null || src.BuffClass != null || ScFriendlyFire.ByTrap(src)) return;
                        EntityPlayer downer = ScCommunity.World != null ? ScCommunity.World.GetEntity(src.getEntityId()) as EntityPlayer : null;
                        if (downer != null) ScFriendlyFire.Landed(__instance, downer);
                        return;
                    }
                    if (src == null || src.BuffClass != null) return;   // a bleed or other effect over time: the hit that caused it counted
#if SC_V34
                    // round 29b: a runner with a handheld radio hurt by a raider or a zombie calls for help (ScRunnerCall; never a
                    // player's hit - those go on to the rules below)
                    ScRunnerCall.OnHit(__instance, src);
                    ScHidden.OnHitTaken(__instance, src);     // round H2: a zombie's or a raider's hit is her first fight (Crack Shot)
#endif
                    // a turret's or a trap's hit names its owner as the attacker (round FF1: ByTrap knows the dart trap's too)
                    if (ScFriendlyFire.ByTrap(src)) return;
                    World w = ScCommunity.World;
                    Entity by = w != null ? w.GetEntity(src.getEntityId()) : null;
                    // round MILVO: an enemy's hit on one of GRANITE's soldiers - their hit, stagger or wounded callout (ScTaunts)
                    if (ScConfig.SoldierCallouts && by is EntityAlive && !(by is EntityPlayer)) ScTaunts.OnSoldierHit(__instance, (EntityAlive)by);
                    EntityPlayer p = by as EntityPlayer;
                    if (p == null) return;
                    // V2: a raider's hit or retreat taunt (ScTaunts; raiders only, never stops the rules below)
                    if (ScXnpc.IsRaider(__instance)) ScTaunts.OnHitBy(__instance, p);
                    // whose people they are decides who turns: the whole enclave (E2), the whole drifter band (E13a), another
                    // community's people (round MP6; one's own is friendly fire, as before), else the lone survivor. Round FF1:
                    // ScFriendlyFire's rules, in that order, and only once every warning is given
                    ScFriendlyFire.Landed(__instance, p);
                }
                catch (Exception e)
                {
                    ScLog.Once("trust-hit", e);
                }
            }
        }
    }
}
