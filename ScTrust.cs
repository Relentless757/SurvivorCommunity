using System;
using System.Collections.Generic;

namespace SurvivorCommunity
{
    /// <summary>Where a wild survivor stands with a player (the user's design, 2026-10-07).</summary>
    public enum Trust { Neutral, Friendly, Hostile }

    /// <summary>
    /// Trust between a wild survivor and a player: Neutral by default, Friendly once their recruit favour is done (the
    /// existing Prospect.Done / sc_favourDone), Hostile for good once the player's damage lands on them - any hit at all,
    /// explosions too (the user's choice; round FF1: any hit after their warnings, ScFriendlyFire). A hostile survivor attacks that player on sight and has no talk prompt for
    /// them. Community members and stand-ins have no trust (their mood is the mechanic), raiders are hostile by class,
    /// traders are left alone.
    ///
    /// Hostility is a synced cvar on the survivor: %sc_hostile_&lt;player entity id&gt; (per player, read by the faction
    /// postfix and the talk prompt, which also run on clients) and %sc_hostile (anyone: turrets, POI security). Cvars
    /// are saved with the body (EntityAliveSDXV4.Write keeps every non-zero cvar), and Persist keeps the body itself.
    /// The hooks are Patches_Trust.
    /// </summary>
    public static class ScTrust
    {
        public const string AnyHostileCvar = "%sc_hostile";
        private const string HostilePrefix = "%sc_hostile_";
        private static readonly Dictionary<int, string> varNames = new Dictionary<int, string>();
        private static int madeHostile;

        /// <summary>The per-player hostility cvar name, cached (the faction postfix asks it constantly).</summary>
        public static string HostileVar(int playerId)
        {
            string name;
            if (!varNames.TryGetValue(playerId, out name))
            {
                name = HostilePrefix + playerId;
                varNames[playerId] = name;
            }
            return name;
        }

        /// <summary>
        /// A survivor trust applies to: a framework NPC (SCore's two classes) that is not a raider, not a member or
        /// stand-in, not one of an enclave's people (E2: the enclave's own rules, ScEnclavePeople.OnHitBy), not one of a
        /// band's (E13a: the band's own rule, ScBands.OnHitBy), not a trader, and not the stranded soldier (round MILi, the
        /// review's L6: at every stage, followed or not). Type and cvar tests only.
        /// </summary>
        public static bool Subject(EntityAlive npc)
        {
            return Loner(npc) && ScCommunity.HiredBy(npc) <= 0;      // not somebody's hired companion
        }

        /// <summary>Round FF1: Subject, somebody's hired companion included.</summary>
        internal static bool Loner(EntityAlive npc)
        {
            if (npc == null || npc.Buffs == null || !ScNpc.IsFramework(npc)) return false;
            if (ScXnpc.IsRaider(npc) || ScXnpc.IsCommunity(npc) || ScEnclavePeople.IsEnclaveNpc(npc) || ScBands.IsBandNpc(npc)) return false;
            if (ScMilitary.IsGraniteBody(npc)) return false;      // round MILi: the stranded soldier; round MIL4: the Overwatch soldier
            return !IsTrader(npc);
        }

        public static bool IsTrader(EntityAlive npc)
        {
            EntityNPC n = npc as EntityNPC;
            return n != null && n.NPCInfo != null && !string.IsNullOrEmpty(n.NPCInfo.DialogID)
                   && n.NPCInfo.DialogID.StartsWith("trader", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>This survivor is hostile to this player (the per-player cvar). Hot path: two type tests and a dictionary hit.</summary>
        public static bool IsHostileTo(EntityAlive npc, EntityPlayer player)
        {
            if (npc == null || player == null || npc.Buffs == null) return false;
            if (npc.Buffs.GetCustomVar(HostileVar(player.entityId)) <= 0f) return false;
            return StillHolds(npc);
        }

        /// <summary>
        /// Round MP6 (part relations): a per-player grudge cvar's player (%sc_hostile_&lt;player entity id&gt;; never the any-player
        /// %sc_hostile itself). False for any other cvar.
        /// </summary>
        public static bool TryGrudgePlayer(string cvar, out int playerId)
        {
            playerId = -1;
            if (cvar == null || cvar.Length <= HostilePrefix.Length || !cvar.StartsWith(HostilePrefix, StringComparison.Ordinal)) return false;
            return int.TryParse(cvar.Substring(HostilePrefix.Length), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out playerId)
                   && playerId > 0;
        }

        /// <summary>This survivor is hostile to some player (turrets, POI security).</summary>
        public static bool IsHostileToAny(Entity e)
        {
            EntityAlive a = e as EntityAlive;
            if (a == null || a.Buffs == null || a.Buffs.GetCustomVar(AnyHostileCvar) <= 0f) return false;
            return StillHolds(a);
        }

        /// <summary>A grudge lapses once they are one of the community or somebody's hired companion (both also clear it:
        /// ScCommunity.Join and the OnHire handler in ModApi call StripOnJoin).</summary>
        private static bool StillHolds(EntityAlive npc)
        {
            return !ScXnpc.IsCommunity(npc) && ScCommunity.HiredBy(npc) <= 0;
        }

        public static Trust Level(EntityAlive npc, EntityPlayer player)
        {
            if (IsHostileTo(npc, player)) return Trust.Hostile;
            // round MP2 (E9): the value, not the presence - a client's copy keeps the 0 a clear sent it (ScCommunity.ClearSynced)
            // round MP6 (part relations): on a server with several communities, the player's own community's favour decides (the
            // body's sc_favourDone says some community's is done); with one community, and on a client, as before
            if (ScRelations.Several && npc != null && player != null)
            {
                CommunityState cs = ScCommunities.ById(ScPlayers.CommunityOf(player));
                Prospect own;
                return cs != null && cs.Prospects.TryGetValue(npc.entityId, out own) && own.Done ? Trust.Friendly : Trust.Neutral;
            }
            if (npc != null && npc.Buffs != null && npc.Buffs.GetCustomVar("sc_favourDone") > 0f) return Trust.Friendly;
            Prospect p = npc != null ? ScRegistry.GetProspect(npc.entityId) : null;
            return p != null && p.Done ? Trust.Friendly : Trust.Neutral;
        }

        /// <summary>
        /// Who the player may hurt (CanDamage / CanTakeDamage postfixes): any framework NPC that is not a trader, not one of
        /// the player's own people (members and stand-ins, unless CommunityFriendlyFire) and nobody's hired companion
        /// (SCore's ally and PvP rules decide those - a stray shot in a shared fight must not turn one hostile for good).
        /// </summary>
        public static bool PlayerMayHurt(EntityAlive npc, EntityPlayer player)
        {
            if (npc == null || player == null || npc is EntityPlayer || npc.IsDead()) return false;
            if (!ScNpc.IsFramework(npc)) return false;
            if (IsTrader(npc)) return false;
            // your own people: friendly fire decides (before the hire test - a member who ever followed carries Owner)
            // round MP2 (E9): sc_member by its value (a client's copy keeps the 0 a clear sent it)
            if (ScRegistry.GetMember(npc.entityId) != null
                || (npc.Buffs != null && (npc.Buffs.HasCustomVar(ScRadio.StandInCvar) || npc.Buffs.GetCustomVar("sc_member") > 0f)))
            {
                // round MP6 (part relations): another community's people are not yours - a hit lands, and draws her community's
                // grudge (the user's decision 4, ScRelations.OnMemberHit). With one community every member is yours, as before
                int theirs = ScRelations.MemberSideCid(npc);
                if (theirs < 0) theirs = ScRelations.MemberCid(npc.entityId);
                if (theirs >= 0 && theirs != ScRelations.PlayerCid(player)) return true;
                return ScConfig.CommunityFriendlyFire;
            }
            return ScCommunity.HiredBy(npc) <= 0;
        }

        /// <summary>
        /// Round FF1: this body follows somebody other than this player - another player's companion, one another player escorts
        /// (ScEncSearch), an NPC's follower. PlayerMayHurt leaves them to SCore, whose PvP rule may let the player's hit land
        /// (EntityPlayer.FriendlyFireCheck: "Player Killing"), so ScFriendlyFire has to know them.
        /// </summary>
        internal static bool FollowsAnother(EntityAlive npc, EntityPlayer player)
        {
            int by = ScCommunity.HiredBy(npc);
            return by > 0 && player != null && by != player.entityId && !IsTrader(npc);
        }

        /// <summary>
        /// Host: the player's damage landed on a survivor (Patches_Trust, after the hit). It makes them hostile (round FF1: the first
        /// one after every warning - ScFriendlyFire)
        /// to that player for good: both cvars, Persist so the body keeps its grudge through a chunk unload, and an open
        /// recruit favour ends (prospect dropped, its quest closed as failed).
        /// </summary>
        public static void OnHitBy(EntityAlive npc, EntityPlayer player)
        {
            if (!Subject(npc) || player == null || IsHostileTo(npc, player)) return;
            // round FV6 (the review's SF1; the user's call, 2026-12-12): a partner forgives a stray hit, as a hired
            // companion does - here, not in Subject, so their profile and talk card stay a stranger's
            if (ScFavorPartner.SparedTrust(npc)) return;
            npc.Buffs.SetCustomVar(HostileVar(player.entityId), 1f);
            npc.Buffs.SetCustomVar(AnyHostileCvar, 1f);
            npc.Buffs.SetCustomVar("Persist", 1f);
            // a prospect's wait-here order lives in the order cvars (buffOrderGuard only sets them, for a second)
            if (EntityUtilities.GetCurrentOrder(npc.entityId) == EntityUtilities.Orders.Guard) npc.Buffs.AddBuff("buffOrderWander");
            madeHostile++;
            string name = ScCommunity.DisplayName(npc);
            // round MP6 (core fix): the hitter's community's favour ends (the user's decision 5: the grudge blocks only the hitter's
            // community) - looked up and removed in that community's own table, not the global lookup's lowest community nor the
            // scope's (review C-M2). With one community: the one favour, as before
            CommunityState hitters = ScCommunities.OrNone(ScPlayers.CommunityOf(player));      // round MP7 (core): none - the empty record, never community 0's
            Prospect p;
            if (!hitters.Prospects.TryGetValue(npc.entityId, out p)) p = null;
            if (p != null)
            {
                // round MP2: the hitter's journal is on their own machine - the host's here as before; a client's (and every other
                // player's who took the favour on: it is shared, the E 4.4 decision) through ScTalkContext's favour close. Round MP4:
                // that close is the quest op (NetPackageScQuestOp); a remote hitter is not 'except' (null), so theirs closes too, and
                // one away closes it with their next journal report (ScQuestNet)
                if (player is EntityPlayerLocal) ScQuests.CloseFavour(player, p.Id, false);
                // round MP6 (part relations): the hitter's community's copies only - another community's favour for them goes on
                // (with one community: every player's, as before)
                CloseFavourForCommunity(p.Id, false, player as EntityPlayerLocal, hitters.Id);
                hitters.Prospects.Remove(p.Id);                     // round MP6 (core fix): the table it was found in
                // round MP6 (core fix): the body's favour marks stay while another community still courts them
                if (ScRegistry.GetProspect(npc.entityId) == null)
                {
                    ScCommunity.ClearSynced(npc, "sc_favour");      // round MP2 (E9): clients get the 0
                    ScCommunity.ClearSynced(npc, "sc_favourDone");
                }
                ScRegistry.SaveAtomic();
            }
            // round MP4 (part: tells): this file's tells go by localization key (ScCommunity.TellKey / ScPlayers.TellCommunityKey), so each player reads them in their own language
            ScCommunity.TellKey(player, "scTrustHostile", "", name);
            ScLog.Out(name + " (" + npc.entityId + ") is hostile to " + player.EntityName + " for good" + (p != null ? " - their favour is off" : ""));
        }

        /// <summary>
        /// Round MP6 (part relations): ScTalkContext.CloseFavourForOthers for one community's players only - a favour another
        /// community courts the same survivor with goes on (the user's decision 2). With one community: every player's, exactly
        /// CloseFavourForOthers.
        /// </summary>
        public static void CloseFavourForCommunity(int prospectId, bool completed, EntityPlayer except, int cid)
        {
            if (!ScRelations.Several)
            {
                ScTalkContext.CloseFavourForOthers(prospectId, completed, except);
                return;
            }
            try
            {
                if (!ScCommunity.IsHost || prospectId == 0) return;
                EntityPlayer[] to = ScPlayers.Community(cid).ToArray();        // copied: a close may re-enter code that walks the list
                for (int i = 0; i < to.Length; i++)
                {
                    EntityPlayer pl = to[i];
                    if (pl == null || ReferenceEquals(pl, except)) continue;
                    if (pl is EntityPlayerLocal)
                    {
                        if (ScQuests.FindFavour(pl, prospectId) != null) ScQuests.CloseFavour(pl, prospectId, completed);
                        continue;
                    }
                    if (!ScNet.ClientMatches(pl)) continue;
                    ScQuestNet.CloseFavourFor(pl, prospectId, completed);
                }
            }
            catch (Exception e)
            {
                ScLog.Once("trust-close-community", e);
            }
        }

        /// <summary>
        /// Round FV6 (the delta review's SF1 and its follow-up): one community's favor for p ends - its quest closes
        /// (completed: done, else failed) in the journals of p's community only (p.CommunityId: the table that holds or
        /// held the record): the host's own when the host is of it, then every other player's of it
        /// (CloseFavourForCommunity). Another community's favor for the same survivor goes on. With one community:
        /// exactly ScQuests.CloseFavour for the host and ScTalkContext.CloseFavourForOthers, as before. Used by FV2's
        /// leave (ScVisit.Leave), FV3's roll again (ScFavorRoll.Refresh), FV4's withdrawn debt
        /// (ScFavorFv4.CloseQuests) and FV6's arrival and failed favor (ScFavorPartner.Arrive, EndHer).
        /// </summary>
        public static void CloseFavourOfRecord(Prospect p, bool completed)
        {
            if (p == null) return;
            EntityPlayer local = ScCommunity.LocalPlayer;
            if (local != null && (!ScRelations.Several || ScPlayers.CommunityOf(local) == p.CommunityId)) ScQuests.CloseFavour(local, p.Id, completed);
            CloseFavourForCommunity(p.Id, completed, local, p.CommunityId);
        }

        /// <summary>sc trust: forgives (testing). Clears this player's grudge, and the any-player marker when no other is left.</summary>
        public static bool Forgive(EntityAlive npc, EntityPlayer player)
        {
            if (npc == null || player == null || npc.Buffs == null || !IsHostileTo(npc, player)) return false;
            // set to 0 rather than removed: a removal never reaches clients, a 0 does (and a 0 is never saved)
            npc.Buffs.SetCustomVar(HostileVar(player.entityId), 0f);
            bool other = false;
            foreach (KeyValuePair<string, float> kv in npc.Buffs.CVars)
                if (kv.Value > 0f && kv.Key.StartsWith(HostilePrefix, StringComparison.Ordinal)) { other = true; break; }
            if (!other) npc.Buffs.SetCustomVar(AnyHostileCvar, 0f);
            npc.SetRevengeTarget(null);
            npc.SetAttackTarget(null, 0);
            return true;
        }

        /// <summary>Join: whatever grudges the survivor held are gone (a member has no trust).</summary>
        public static void StripOnJoin(EntityAlive npc)
        {
            if (npc == null || npc.Buffs == null) return;
            var names = new List<string>();
            foreach (KeyValuePair<string, float> kv in npc.Buffs.CVars)
                if (kv.Value > 0f && kv.Key.StartsWith(AnyHostileCvar, StringComparison.Ordinal)) names.Add(kv.Key);
            for (int i = 0; i < names.Count; i++) npc.Buffs.SetCustomVar(names[i], 0f);
        }

        public static string Report() { return madeHostile + " survivor(s) turned hostile this session"; }
    }
}
