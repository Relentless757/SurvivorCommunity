using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round PT2 (2026-12-17, play-test fixes part 2; the user's decisions): the enemies of SC's fights on the compass and the map,
    /// for the players of the fight's community only - a zombie as vanilla's zombie marker (the red head, pulsing: the nav class
    /// sc_fight_zombie, Config/nav_objects.xml, extends vanilla's zombie), a raider (any EntityNPC: SCore's and 0-XNPCCore's
    /// bodies) as vanilla's enemy dot (sc_fight_raider: the same, with the clear-quest sleeper's ui_game_symbol_enemy_dot). The
    /// fights: a siege on the base (ScBaseAttack), the stranded soldier's fight (ScMilIntro), a downed pilot's (ScMilPilot, round MIL6b), an outpost's attack, zombies or
    /// raiders, an enclave's raid on an outpost included (ScOutpostRisk, ScEncRaids' party), an enclave's siege (ScEncSiege) and
    /// the dead round a runner calling for rescue (ScRadio's distress event: the runner's community). Not GRANITE's contract
    /// hunts, a band's trouble or a wild raider.
    ///  - The host marks each zombie as it spawns it (Mark: the synced cvar sc_fight, its community's id + 1) and clears the mark
    ///    when the fight lets it go (Unmark: ScBaseAttack.Unflag, the outpost fight's end). A client reads it at once
    ///    (NetPackageModifyCVar), or with the entity's buffs and cvars (vanilla's EntityStats sync, every few seconds) when the
    ///    zombie reaches it later. The zombies are Dynamic spawns, never saved: no mark outlives the session.
    ///  - Every machine with a player (LocalTick, once a second): each loaded zombie marked for this player's community gets the
    ///    class added to its map object - its own (every zombie has one: zombieTemplateMale's NavObject list, vanilla's twitch
    ///    and quest markers; NavObjectManager.RegisterNavObject would hand that one back unchanged, so the class goes INTO it),
    ///    or a new one - first in the list, so it is the one shown while it applies. A raider's own object is the one round X11
    ///    registers (Patches_Xnpc.Patch_RaiderNavObject: the class's twitch and clear-sleeper list, once, at PostInit); X11 never
    ///    registers again for a body that has one, so the class added first stays first. A survivor-class body of a hostile
    ///    enclave has none (SCore's HandleNavObject keeps one only for a local leader): it gets a new one, and if SCore ever
    ///    unregisters it the next tick makes it again. Dead, gone, unmarked, of another community or
    ///    this player out of the community: the class comes off (an object left empty is unregistered, as Entity.RemoveNavObject
    ///    does). Between two ticks the class's own rule hides a dead or sleeping body (NavObject.IsValidEntity).
    /// A dedicated server shows nothing (no player of its own).
    /// </summary>
    public static class ScFightMarkers
    {
        /// <summary>The synced cvar on a fight's zombie: its community's id + 1 (0 or none: not marked).</summary>
        public const string Cvar = "sc_fight";
        /// <summary>The nav class for a zombie (Config/nav_objects.xml).</summary>
        public const string ClassName = "sc_fight_zombie";
        /// <summary>The nav class for a raider, any EntityNPC (Config/nav_objects.xml).</summary>
        public const string RaiderClassName = "sc_fight_raider";

        private sealed class Shown
        {
            public EntityAlive Z;
            public NavObject Host;
            public NavObjectClass Class;
        }

        private static readonly Dictionary<int, Shown> shown = new Dictionary<int, Shown>();
        private static readonly HashSet<int> seen = new HashSet<int>();
        private static readonly List<int> gone = new List<int>();
        private static int marked, unmarked;

        public static void Reset()
        {
            shown.Clear();
            seen.Clear();
            gone.Clear();
            marked = unmarked = 0;
        }

        // ------------------------------------------------------------------ the host ----

        /// <summary>Host: an enemy of a fight of community cid - marked for that community's players (the synced cvar; counted once).</summary>
        public static void Mark(EntityAlive z, int cid)
        {
            if (z == null || cid < 0 || z.Buffs == null || z.IsDead()) return;
            try
            {
                if (z.Buffs.HasCustomVar(Cvar) && z.Buffs.GetCustomVar(Cvar) == cid + 1) return;
                ScCommunity.SetSynced(z, Cvar, cid + 1);
                marked++;
            }
            catch (Exception e) { ScLog.Once("fight-mark", e); }
        }

        /// <summary>Host: every body of a fight's list (entity ids) marked for community cid - those already marked stay as they are.</summary>
        public static void MarkAll(World w, List<int> ids, int cid)
        {
            if (w == null || ids == null) return;
            for (int i = 0; i < ids.Count; i++) Mark(w.GetEntity(ids[i]) as EntityAlive, cid);
        }

        /// <summary>Host: every body of a fight's list (entity ids) unmarked - the fight let them go.</summary>
        public static void UnmarkAll(World w, List<int> ids)
        {
            if (w == null || ids == null) return;
            for (int i = 0; i < ids.Count; i++) Unmark(w.GetEntity(ids[i]) as EntityAlive);
        }

        /// <summary>Host: the fight let the zombie go - no longer marked (nothing when it was not).</summary>
        public static void Unmark(EntityAlive z)
        {
            if (z == null || z.Buffs == null || !z.Buffs.HasCustomVar(Cvar)) return;
            try
            {
                ScCommunity.ClearSynced(z, Cvar);
                unmarked++;
            }
            catch (Exception e) { ScLog.Once("fight-unmark", e); }
        }

        // ------------------------------------------------------------------ every machine with a player ----

        /// <summary>This machine's player's community: the host's registry, a client's copy; -1 with none. Round MIL4: internal (ScMilRecon's markers).</summary>
        internal static int LocalCommunity(EntityPlayerLocal lp)
        {
            int cid;
            if (ScCommunity.IsHost) return ScRegistry.Loaded && ScPlayers.TryCommunityOf(lp, out cid) ? cid : -1;
            return ScRegistry.Ready ? ScRegistry.MirroredCommunity : -1;
        }

        /// <summary>Once a second (ScTicker), on every machine: the markers squared with the marked zombies of this player's community.</summary>
        public static void LocalTick()
        {
            try
            {
                EntityPlayerLocal lp = ScCommunity.LocalPlayer;
                World w = ScCommunity.World;
                NavObjectManager nav = NavObjectManager.Instance;
                NavObjectClass nc = NavObjectClass.GetNavObjectClass(ClassName);
                NavObjectClass rc = NavObjectClass.GetNavObjectClass(RaiderClassName);
                int cid = lp != null && w != null && nav != null && nc != null ? LocalCommunity(lp) : -1;
                if (nc == null && w != null) ScLog.Once("fight-no-class", "the nav class " + ClassName + " is missing - Config/nav_objects.xml did not apply (no markers on fight zombies; round PT2)");
                if (rc == null && w != null) ScLog.Once("fight-no-raider-class", "the nav class " + RaiderClassName + " is missing - fight raiders get the zombie marker (round PT2)");
                seen.Clear();
                if (cid >= 0)
                {
                    float want = cid + 1;
                    List<Entity> list = w.Entities.list;
                    for (int i = 0; i < list.Count; i++)
                    {
                        EntityAlive z = list[i] as EntityAlive;
                        if (z == null || z is EntityPlayer || z.Buffs == null || z.IsDead()) continue;
                        if (z.Buffs.GetCustomVar(Cvar) != want) continue;
                        seen.Add(z.entityId);
                        Shown s;
                        if (!shown.TryGetValue(z.entityId, out s)) shown[z.entityId] = s = new Shown();
                        Show(nav, z is EntityNPC && rc != null ? rc : nc, z, s);
                    }
                }
                if (shown.Count == seen.Count) return;
                gone.Clear();
                foreach (var kv in shown) if (!seen.Contains(kv.Key)) gone.Add(kv.Key);
                for (int i = 0; i < gone.Count; i++)
                {
                    Hide(nav, shown[gone[i]]);
                    shown.Remove(gone[i]);
                }
                gone.Clear();
            }
            catch (Exception e)
            {
                ScLog.Once("fight-localtick", e);
            }
        }

        /// <summary>The class on the zombie's map object (its own, or a new one), first in the list; nothing when it is there already.</summary>
        private static void Show(NavObjectManager nav, NavObjectClass nc, EntityAlive z, Shown s)
        {
            NavObject host = s.Host;
            if (host != null && ReferenceEquals(s.Z, z) && ReferenceEquals(s.Class, nc) && ReferenceEquals(host.TrackedEntity, z)
                && nav.NavObjectList.Contains(host) && host.NavObjectClassList.Contains(nc))
                return;
            // the manager pools its objects: one no longer this body's (unloaded, made again) is let go untouched
            s.Host = null;
            s.Z = z;
            s.Class = nc;
            host = z.NavObject != null && nav.NavObjectList.Contains(z.NavObject) ? z.NavObject : nav.RegisterNavObject(nc.NavObjectClassName, z);
            if (host == null) return;
            host.AddNavObjectClass(nc);                     // first in the list (a no-op when there)
            host.HandleActiveNavClass(ScCommunity.LocalPlayer);
            s.Host = host;
        }

        /// <summary>The class off the zombie's map object - only one that still follows that zombie; an object left empty is unregistered.</summary>
        private static void Hide(NavObjectManager nav, Shown s)
        {
            NavObject host = s.Host;
            EntityAlive z = s.Z;
            NavObjectClass nc = s.Class;
            s.Host = null;
            s.Z = null;
            s.Class = null;
            if (host == null || (object)z == null || nav == null || nc == null) return;
            if (!nav.NavObjectList.Contains(host) || !ReferenceEquals(host.TrackedEntity, z)) return;
            if (ReferenceEquals(z.NavObject, host)) z.RemoveNavObject(nc.NavObjectClassName);   // its own: emptied, unregistered and dropped, as vanilla
            else host.RemoveNavObjectClass(nc);                                                   // a new one: emptied, unregistered
        }

        /// <summary>For the console (sc status): how many marked and unmarked this session (host), shown here now.</summary>
        public static string StatusLine()
        {
            return "fight markers: " + marked + " marked, " + unmarked + " unmarked (host); " + shown.Count + " shown here";
        }
    }
}
