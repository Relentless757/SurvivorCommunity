using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round nc4 (the user's decision Q8): SC's new survivors get a first name nobody around has. 0-XNPCCore 3.4.07 rolls its
    /// own new NPCs' names free of the loaded NPCs' (SdcsLookApplier, NameRollRules.PickFreeNameIndex over SdcsAliveNames);
    /// SC's survivor classes have SC's look instead of its applier, so their names were SCore's plain roll from the class's
    /// Names (a community could hold two Tess). Now, at the one place a body's name is decided (ScStreamerNames' prefix on
    /// World.SpawnEntityInWorld, which also tells a new body from a saved or known one):
    ///  - only a NEW body of a survivor class (wild, or a stranger SC makes) that took no streamer name: a body read from a save,
    ///    a known survivor SC re-makes, one SC has a record or marks for, or one placed back from its item keeps its name -
    ///    nobody the player already knows is renamed, and no existing member ever is. Raiders keep their own lists.
    ///  - the names in use: every loaded EntityAliveSDXV4's first name but its own (0-XNPCCore's own set), every member of every
    ///    community (on a run, posted, away: their bodies need not be loaded), every prospect and every living enclave person.
    ///  - a name in use: its class's Names again, by 0-XNPCCore's own free pick (seeded by the entity id, as its own NPCs are;
    ///    SC's random free pick on an 0-XNPCCore before 3.4.07). Every name taken: it keeps the one it rolled.
    ///  - 0-XNPCCore's creator faces (X17): the creator's name only when it is free, as 0-XNPCCore does for its own NPCs;
    ///    taken, the body keeps its own (already free) name.
    /// Host only (the prefix runs there), main thread. Counted for sc names.
    /// </summary>
    public static class ScUniqueNames
    {
        private static readonly HashSet<string> inUse = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<string> free = new List<string>();
        private static readonly Dictionary<int, string[]> poolByClass = new Dictionary<int, string[]>();
        private static readonly List<string> recent = new List<string>();
        private static int checkedNew, renamed, allTaken, creatorTaken;
        private static bool noXnpcPick;

        /// <summary>Per world: the counters and the cached pools go.</summary>
        public static void Reset()
        {
            inUse.Clear();
            free.Clear();
            poolByClass.Clear();
            recent.Clear();
            checkedNew = renamed = allTaken = creatorTaken = 0;
        }

        /// <summary>sc names: the line.</summary>
        public static string Report()
        {
            return "unique first names (round nc4): " + checkedNew + " new survivor(s) checked, " + renamed + " renamed off a name in use"
                   + (allTaken > 0 ? ", " + allTaken + " kept a taken name (every name of their list in use)" : "")
                   + ", creator names taken (kept their own) " + creatorTaken
                   + (recent.Count > 0 ? "; last: " + string.Join(", ", recent.ToArray()) : "");
        }

        /// <summary>
        /// ScStreamerNames' spawn prefix, for a body it found new and gave no streamer name: a survivor class's first name that is
        /// in use becomes a free one of the same list.
        /// </summary>
        public static void OnNewBody(EntityAlive e, string kind)
        {
            EntityAliveSDXV4 v4 = e as EntityAliveSDXV4;
            if (v4 == null || ScXnpc.IsRaiderClass(e.entityClass) || !ScXnpc.IsSurvivorClass(e.entityClass)) return;
            string[] pool = PoolOf(e.entityClass);
            if (pool.Length == 0) return;
            checkedNew++;
            Collect(e);
            string now = v4.FirstName;
            if (!string.IsNullOrEmpty(now) && !inUse.Contains(now)) return;
            string pick = PickFree(e.entityId, pool);
            if (pick == null)
            {
                allTaken++;
                ScLog.Verbose("unique names: " + ScCommunity.ClassName(e) + " " + e.entityId + " keeps '" + now + "' - every name of its list is in use");
                return;
            }
            if (!ScNpc.SetFirstName(e, pick)) return;
            renamed++;
            string line = (now ?? "") + " -> " + pick + " (" + (kind ?? "new") + " " + e.entityId + ")";
            recent.Add(line);
            while (recent.Count > 5) recent.RemoveAt(0);
            ScLog.Verbose("unique names: " + line + " - '" + now + "' is in use");
        }

        /// <summary>X17: is the creator face's name in use (by anyone but this body)? Then the body keeps its own.</summary>
        public static bool CreatorNameTaken(EntityAlive e, string name)
        {
            if (e == null || string.IsNullOrEmpty(name)) return false;
            Collect(e);
            if (!inUse.Contains(name)) return false;
            creatorTaken++;
            return true;
        }

        /// <summary>
        /// Round FV6: a free first name of this class's list for a person SC rolls before any body is made (a
        /// partner, ScFavorPartner.TryRoll) - the same names in use and the same pick as a new body's; every name in
        /// use: one of the list all the same (seeded). Null: the class has no list.
        /// </summary>
        internal static string FreeName(int entityClass, int seed)
        {
            string[] pool = PoolOf(entityClass);
            if (pool.Length == 0) return null;
            Collect(null);
            return PickFree(seed, pool) ?? pool[(seed & int.MaxValue) % pool.Length];
        }

        /// <summary>The names in use, for a body about to be named: loaded V4 bodies but itself, the records of SC's
        /// people (round FV6: self null - no body yet; a partner rolled and not made yet counts too).</summary>
        private static void Collect(EntityAlive self)
        {
            int selfId = self != null ? self.entityId : int.MinValue;
            inUse.Clear();
            World w = ScCommunity.World;
            if (w != null)
            {
                List<EntityAlive> all = w.EntityAlives;
                for (int i = 0; i < all.Count; i++)
                {
                    EntityAliveSDXV4 v4 = all[i] as EntityAliveSDXV4;
                    if (v4 == null || v4.entityId == selfId || string.IsNullOrEmpty(v4.FirstName)) continue;
                    inUse.Add(v4.FirstName);
                }
            }
            if (!ScRegistry.Loaded) return;
            foreach (Member m in ScCommunities.AllMembers())
                if (m != null && m.Id != selfId && !string.IsNullOrEmpty(m.Name)) inUse.Add(m.Name);
            foreach (Prospect p in ScCommunities.AllProspects())
            {
                if (p == null) continue;
                if (p.Id != selfId && !string.IsNullOrEmpty(p.Name)) inUse.Add(p.Name);
                if (p.Favour == FavourKind.Partner && p.PartnerId != selfId && !string.IsNullOrEmpty(p.PartnerName)) inUse.Add(p.PartnerName);     // round FV6
            }
            foreach (EncPerson p in ScRegistry.EncPeople)
                if (p != null && p.Alive && p.Who != null && !string.IsNullOrEmpty(p.Who.Name)) inUse.Add(p.Who.Name);
        }

        /// <summary>The class's Names list (cached per class); empty without one.</summary>
        private static string[] PoolOf(int entityClass)
        {
            string[] pool;
            if (poolByClass.TryGetValue(entityClass, out pool)) return pool;
            var list = new List<string>();
            EntityClass ec;
            string csv;
            if (EntityClass.list.TryGetValue(entityClass, out ec) && ec != null && ec.Properties != null
                && ec.Properties.Values.TryGetValue("Names", out csv) && !string.IsNullOrEmpty(csv))
            {
                foreach (string s in csv.Split(','))
                {
                    string n = s.Trim();
                    if (n.Length > 0 && !list.Contains(n)) list.Add(n);
                }
            }
            pool = list.ToArray();
            poolByClass[entityClass] = pool;
            return pool;
        }

        /// <summary>A free name of the pool - 0-XNPCCore's own pick where it has one - or null when every one is in use.</summary>
        private static string PickFree(int seed, string[] pool)
        {
            free.Clear();
            foreach (string n in pool) if (!inUse.Contains(n)) free.Add(n);
            if (free.Count == 0) return null;
            if (!noXnpcPick)
            {
                try
                {
                    int idx = XnpcPick(seed, pool, inUse);
                    if (idx >= 1 && idx <= pool.Length && !inUse.Contains(pool[idx - 1])) return pool[idx - 1];
                }
                catch (MissingMethodException)
                {
                    noXnpcPick = true;      // 0-XNPCCore before 3.4.07: SC's own pick from here on
                }
                catch (Exception ex)
                {
                    noXnpcPick = true;
                    ScLog.Once("unique-names-pick", ex);
                }
            }
            return free[UnityEngine.Random.Range(0, free.Count)];
        }

        /// <summary>0-XNPCCore 3.4.07's NameRollRules.PickFreeNameIndex (1-based); its own method so an older one fails here, caught.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int XnpcPick(int seed, string[] pool, ICollection<string> used)
        {
            return NPCSdcsCharacters.Pure.NameRollRules.PickFreeNameIndex(seed, pool, used);
        }
    }
}
