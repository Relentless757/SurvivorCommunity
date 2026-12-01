// round IN5: new file - Influence for killing special zombies
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace SurvivorCommunity
{
    // round IN5, 2026-12-01: players earn Influence for killing special zombies (the user's request, their numbers; the Influence plan's
    // IN5 tuning round). The rules:
    // - The table is one config key, InfluenceKills: "class:amount" entries separated by commas ("zombieScreamer:8,..."). A class is an
    //   entity class name, case as the game writes it. An entry that does not read (no colon, a bad name, an amount that is no whole
    //   number from 0 to 100000) is skipped with a warning; a name listed twice: the last one counts. Empty = no kill pays.
    // - Which entry a kill matches: the victim's own class, then the class it extends, then that one's, and so on up its extends chain -
    //   the nearest class named in the table decides. So every variant of a listed type pays as the type does (feral, radiated, charged,
    //   infernal, another mod's child of it), and a type listed on its own beats the one it extends (zombieMutated extends zombieFatCop:
    //   it pays Mutated's 15, not Cop's 5). An amount of 0 stops the walk: that class and its own children pay nothing (the default lists
    //   AtmosphericWeather's hallucination spider at 0 - it extends zombieSpiderFeral and dies at a touch). With no class named on the
    //   chain, an entry ending in * matches by name: "zombieRiot*:5" pays for every class whose name starts zombieRiot (the longest such
    //   prefix wins). Anything else pays nothing.
    // - The extends chain: the game keeps no parent on an EntityClass, so Patch_EntityClassParent notes each one as the game builds it
    //   (EntityClass.CopyFrom, which EntityClassesFromXml calls exactly once per entity_class that has an extends, with the parent built
    //   just before it). Held by instance (a ConditionalWeakTable): a later load's classes are new instances, so nothing goes stale.
    // - Who earns: the player vanilla names as the killer (ModEvents.EntityKilled's KillingEntity: EntityAlive.entityThatKilledMe, the
    //   entity on the killing blow's damage source) - a gun, a bow, melee, a thrown weapon or explosive, a vehicle they drive (the
    //   driver), and a turret, dart trap or blade trap vanilla credits to its owner (OwnerEntityID / ProjectileOwnerID: only while the
    //   owner's entity is in the world). With InfluenceKillsByFollowers (default true) a kill by one of SC's members who follows a
    //   player (Following or PendingStation) pays that player - her leader by Member.LeaderId (ScFollowers' rule; single player: the one
    //   player; with no leader id, her body's live leader, else nobody), still of her community and online; the killer must be her body
    //   (its class is the member's: an entity that only shares her id is no member). Nobody else: no other NPC (an enclave's people,
    //   0-XNPCCore's own hires), no zombie killing a zombie (a Demolition zombie's blast is the zombie's), and no kill with no entity on
    //   its damage source - a fall, the console's kill and killall, spikes, and every buff's damage over time (burning, bleeding, an
    //   electric fence's shock: a non-player's EntityStats deals it with a plain DamageSource, so the event's KillingEntity is null).
    //   Round IN5 (review): such a burn or bleed finisher pays no Influence even where it gives experience - vanilla's EntityBuffs.OnDeath
    //   awards the kill's experience (AddKillXP, AwardKill) to a damaging buff's instigator when that is this machine's local player,
    //   outside the kill event. And OnDeath clears entityThatKilledMe when the victim carries a block-placed damaging buff
    //   (InstigatorPos set: buffBurningEnvironment, buffBurningHazardPlayer - a campfire, a forge, embers, a fire hazard), so a direct killing shot on
    //   a special still burning from one pays nothing either. Crediting a buff's instigator waits for the user's decision. A Cop or a
    //   Demolition zombie that blows itself up dies with no killer at all (vanilla's SetDead, no kill event) or by its own blast (itself),
    //   as despawning does: nobody earns.
    // - One kill, one earn: vanilla raises the event once per death (OnEntityDeath's deathUpdateTime guard); the victim's entity id is
    //   also kept (the last CreditedKept) and a second event for it is ignored. Several players' or followers' damage never splits it.
    // - Zombies SC spawns for its own events (base attacks, sieges, infestations, a runner's attackers) pay like any other kill.
    // - Server only (ModEvents.EntityKilled fires where the victim is not remote: the server, a listen host, single player). The kill is
    //   judged in the event (who, which entry) and queued; ScTicker drains the queue once a second (Drain): each kill is its own earn
    //   through ScInfluenceEarn.Pay (the killer's own Leadership bonus, InfluenceDailyCap, their community or their personal record),
    //   with the reason "killed a Screamer (zombieScreamerFeral)" or "their follower Mia killed a Screamer (...)" in their history, and
    //   the batch saves once (ScRegistry.HoldSaves). A player who left before the drain is paid by platform id (PayOffline). A kill past
    //   today's cap is skipped without a message (logged; the cap's own message came with the earn that reached it). Round IN5 (review):
    //   ModApi's WorldShuttingDown pays what is still queued before the registry's last save (DrainAtShutdown: no tells then).
    // - Tells: one per player per burst - a kill's tell waits for a drain that brings that player no new kill, or for TellOpenSeconds,
    //   then says "Killed a Screamer: +8 Influence." (one kill) or "5 special kills: +27 Influence." (several), so a blood moon does not
    //   queue a tooltip per kill.
    // - The names: the kill is named by the listed class (the type, not the variant): SC's scIn5KillName_<class> where the game's name is
    //   no noun ("a Demolition zombie", "a Mutated zombie", "Grace"), else "a"/"an" and the game's own name of the class.
    // - Multiplayer: no protocol change. A client gets its balance and history through round IN4's receiver lines as for any earn; its
    //   Influence view's line for kills reads the server's InfluenceKills (round mt1: the server's blocks.xml on every machine).
    // - Off: Influence false (the master switch) or InfluenceKills empty - nothing is queued or paid.

    /// <summary>Round IN5: Influence for special zombie kills - the table, the extends chain, the kill's judge, the queue and its tells (see the file's top).</summary>
    public static class ScInfluenceKills
    {
        // ---- the tells (Config/Localization.csv): {0} is always the amount ----
        public const string TellKill = "scIn5Kill", TellKillFollower = "scIn5KillFollower", TellKills = "scIn5Kills";
        /// <summary>SC's own name for a listed class whose game name is no noun: scIn5KillName_&lt;class&gt; ("a Demolition zombie", "Grace").</summary>
        public const string NameKeyPrefix = "scIn5KillName_";

        /// <summary>The most one kill may pay (an entry asking more is skipped).</summary>
        internal const int MaxAmount = 100000;
        /// <summary>The longest extends chain walked (a guard: the game's chains are a few classes long).</summary>
        internal const int MaxDepth = 32;
        /// <summary>How many victims' entity ids are kept against a second event for one death.</summary>
        internal const int CreditedKept = 2048;
        /// <summary>A burst of kills says its tell after this long at the most, even while the kills go on.</summary>
        internal const float TellOpenSeconds = 5f;

        // ------------------------------------------------------------------ the table ----

        /// <summary>Round IN5: InfluenceKills as read.</summary>
        internal sealed class Table
        {
            /// <summary>Class name -> amount (ordinal: the game's own case).</summary>
            public readonly Dictionary<string, int> Exact = new Dictionary<string, int>(StringComparer.Ordinal);
            /// <summary>The "name*" entries without their *, longest first.</summary>
            public readonly List<KeyValuePair<string, int>> Prefixes = new List<KeyValuePair<string, int>>();
            /// <summary>The entries that did not read, as written.</summary>
            public readonly List<string> Skipped = new List<string>();
            public bool Empty { get { return Exact.Count == 0 && Prefixes.Count == 0; } }
            public int Count { get { return Exact.Count + Prefixes.Count; } }
        }

        private static Table table;
        private static string tableFrom;

        /// <summary>ScConfig.InfluenceKills as a table, read again when the setting's text changes (its skipped entries warned once then).</summary>
        internal static Table Current
        {
            get
            {
                string s = ScConfig.InfluenceKills ?? "";
                if (table != null && string.Equals(s, tableFrom, StringComparison.Ordinal)) return table;
                Table t = Parse(s);
                table = t;
                tableFrom = s;
                foreach (string bad in t.Skipped)
                    ScLog.Warn("config InfluenceKills: '" + bad + "' is not class:amount (an entity class name, then a whole number from 0 to " + MaxAmount + ") - skipped");
                return t;
            }
        }

        /// <summary>
        /// InfluenceKills' text as a table: comma-separated class:amount entries (spaces around them are fine). An entry that does not read
        /// goes to Skipped. A name ending in * is a prefix entry. A name listed twice: the last one counts. Never null.
        /// </summary>
        internal static Table Parse(string text)
        {
            var t = new Table();
            var prefixes = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string raw in (text ?? "").Split(','))
            {
                string part = raw.Trim();
                if (part.Length == 0) continue;
                int c = part.LastIndexOf(':');
                string name = c > 0 ? part.Substring(0, c).Trim() : "";
                bool prefix = name.EndsWith("*", StringComparison.Ordinal);
                string key = prefix ? name.Substring(0, name.Length - 1) : name;
                int n;
                if (c <= 0 || !ValidName(key) || !int.TryParse(part.Substring(c + 1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n)
                    || n < 0 || n > MaxAmount)
                {
                    t.Skipped.Add(part);
                    continue;
                }
                if (prefix) prefixes[key] = n;
                else t.Exact[key] = n;
            }
            foreach (KeyValuePair<string, int> kv in prefixes) t.Prefixes.Add(kv);
            t.Prefixes.Sort((a, b) => a.Key.Length != b.Key.Length ? b.Key.Length.CompareTo(a.Key.Length) : string.CompareOrdinal(a.Key, b.Key));
            return t;
        }

        /// <summary>An entity class name as a table may hold it: letters, digits, _ - and ., at least one.</summary>
        private static bool ValidName(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (!(char.IsLetterOrDigit(ch) || ch == '_' || ch == '-' || ch == '.')) return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ matching ----

        /// <summary>
        /// What a kill of class cls pays by table t: the nearest class on its extends chain (itself first; parentOf gives each one's parent,
        /// null at the top) that the table names; else the longest prefix entry cls starts with; else 0. listed: the entry that decided
        /// (a prefix entry with its *), null when none did. An entry of 0 decides too (0).
        /// </summary>
        internal static int AmountFor(Table t, string cls, Func<string, string> parentOf, out string listed)
        {
            listed = null;
            if (t == null || t.Empty || string.IsNullOrEmpty(cls)) return 0;
            string c = cls;
            for (int d = 0; d < MaxDepth && !string.IsNullOrEmpty(c); d++)
            {
                int n;
                if (t.Exact.TryGetValue(c, out n)) { listed = c; return n; }
                c = parentOf != null ? parentOf(c) : null;
            }
            for (int i = 0; i < t.Prefixes.Count; i++)
            {
                if (!cls.StartsWith(t.Prefixes[i].Key, StringComparison.Ordinal)) continue;
                listed = t.Prefixes[i].Key + "*";
                return t.Prefixes[i].Value;
            }
            return 0;
        }

        /// <summary>The class's extends chain for the console and the log: "zombieMutatedRadiated -> zombieMutatedFeral -> zombieMutated -> ...".</summary>
        internal static string Chain(string cls, Func<string, string> parentOf)
        {
            var parts = new List<string>();
            string c = cls;
            for (int d = 0; d < MaxDepth && !string.IsNullOrEmpty(c); d++)
            {
                parts.Add(c);
                c = parentOf != null ? parentOf(c) : null;
            }
            return string.Join(" -> ", parts.ToArray());
        }

        /// <summary>
        /// The smallest and largest amount the table pays for a kill (0s excluded), counting only exact entries for which inGame says the
        /// class exists here (null: all; prefix entries always count). False when nothing pays.
        /// </summary>
        internal static bool Range(Table t, Func<string, bool> inGame, out int min, out int max)
        {
            min = int.MaxValue;
            max = 0;
            if (t != null)
            {
                foreach (KeyValuePair<string, int> kv in t.Exact)
                {
                    if (kv.Value <= 0 || (inGame != null && !inGame(kv.Key))) continue;
                    min = Math.Min(min, kv.Value);
                    max = Math.Max(max, kv.Value);
                }
                foreach (KeyValuePair<string, int> kv in t.Prefixes)
                {
                    if (kv.Value <= 0) continue;
                    min = Math.Min(min, kv.Value);
                    max = Math.Max(max, kv.Value);
                }
            }
            if (max > 0) return true;
            min = 0;
            return false;
        }

        // ------------------------------------------------------------------ the extends chain ----

        private static readonly ConditionalWeakTable<EntityClass, EntityClass> parents = new ConditionalWeakTable<EntityClass, EntityClass>();
        private static readonly object parentGate = new object();
        /// <summary>How many parents were noted this process (sc influence kills; a 0 in a game means the patch did not run).</summary>
        internal static int ParentsNoted;

        /// <summary>The game built child from parent (an entity_class's extends).</summary>
        internal static void NoteParent(EntityClass child, EntityClass parent)
        {
            if (child == null || parent == null || ReferenceEquals(child, parent)) return;
            lock (parentGate)
            {
                parents.Remove(child);
                parents.Add(child, parent);
            }
            ParentsNoted++;
        }

        /// <summary>The name of the class the game's class cls extends, or null (none, or no such class in this game).</summary>
        internal static string ParentOf(string cls)
        {
            try
            {
                if (string.IsNullOrEmpty(cls)) return null;
                EntityClass ec, p;
                if (!EntityClass.list.TryGetValue(EntityClass.FromString(cls), out ec) || ec == null) return null;
                lock (parentGate)
                    if (!parents.TryGetValue(ec, out p)) return null;
                return p != null ? p.entityClassName : null;
            }
            catch (Exception e)
            {
                ScLog.Once("in5-parent", e);
                return null;
            }
        }

        /// <summary>The game has an entity class of this name.</summary>
        internal static bool InGame(string cls)
        {
            try { return !string.IsNullOrEmpty(cls) && EntityClass.list.ContainsKey(EntityClass.FromString(cls)); }
            catch (Exception) { return false; }
        }

        /// <summary>The parent lookup the judge uses (the game's, ParentOf; the offline harness puts the XML's own map here: it has no game).</summary>
        internal static Func<string, string> Parents = ParentOf;
        /// <summary>A player online by platform id (ScPlayers.ById; the offline harness's seam: it has no world).</summary>
        internal static Func<string, EntityPlayer> FindPlayer = ScPlayers.ById;

        /// <summary>EntityClass.CopyFrom(EntityClass, HashSet&lt;string&gt;) - vanilla, called by EntityClassesFromXml for each entity_class with an extends.</summary>
        public static MethodBase CopyFromTarget()
        {
            return AccessTools.DeclaredMethod(typeof(EntityClass), "CopyFrom", new[] { typeof(EntityClass), typeof(HashSet<string>) });
        }

        /// <summary>
        /// Round IN5: each entity class's parent noted as the game builds it - __instance is the class being built (its name already set),
        /// __0 the class it extends. Every machine (cheap); only the server reads it.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_EntityClassParent
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                if (CopyFromTarget() != null) return true;
                ScLog.Warn("EntityClass.CopyFrom(EntityClass, HashSet<string>) not found (a game update?) - a special zombie's variants pay for their kill only when InfluenceKills names them");
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return CopyFromTarget(); }

            [HarmonyPostfix]
            public static void Postfix(EntityClass __instance, EntityClass __0)
            {
                try { NoteParent(__instance, __0); }
                catch (Exception e) { ScLog.Once("in5-copyfrom", e); }
            }
        }

        // ------------------------------------------------------------------ the kill ----

        /// <summary>One judged kill, waiting for the drain.</summary>
        private sealed class Kill
        {
            public EntityPlayer Player;
            public string Pid = "";
            public int Amount;
            public string Phrase = "", VictimClass = "", Listed = "";
            /// <summary>The member who killed it for her leader, or null (the player's own kill).</summary>
            public string Follower;
        }

        private static readonly List<Kill> queue = new List<Kill>();
        private static readonly object gate = new object();
        private static readonly HashSet<int> credited = new HashSet<int>();
        private static readonly Queue<int> creditedOrder = new Queue<int>();
        /// <summary>This session (sc influence kills): listed kills seen, credited to a player (queued), paid.</summary>
        internal static int Seen, Queued, Paid;

        /// <summary>The server, its registry loaded, Influence on.</summary>
        private static bool Ready
        {
            get { return ScCommunity.IsHost && ScRegistry.Loaded && ScInfluence.On; }
        }

        /// <summary>A new session (ScInfluence.OnRegistryLoaded): no kill, tell or credited victim carries over.</summary>
        internal static void OnRegistryLoaded()
        {
            lock (gate)
            {
                queue.Clear();
                credited.Clear();
                creditedOrder.Clear();
            }
            tells.Clear();
            Seen = Queued = Paid = 0;
        }

        /// <summary>ModEvents.EntityKilled (registered in ModApi; where the victim is not remote): the kill judged and queued (Judge).</summary>
        internal static void OnEntityKilled(Entity killed, Entity killer)
        {
            try
            {
                if (killed == null || killer == null || !Ready) return;
                EntityAlive victim = killed as EntityAlive;
                if (victim == null || victim is EntityPlayer || ReferenceEquals(victim, killer)) return;
                string why;
                Judge(victim.entityId, ScCommunity.ClassName(victim), killer, out why);
            }
            catch (Exception e)
            {
                ScLog.Once("in5-killed", e);
            }
        }

        /// <summary>
        /// A kill of victimClass (entity victimId) by killer: what its table entry pays and who earns it (the player, or a following member's
        /// leader), queued for the drain. Returns the amount queued; 0 with why when nothing is (not the server or Influence off, the table
        /// empty, the class not listed or listed at 0, no player's kill, the victim credited already).
        /// </summary>
        internal static int Judge(int victimId, string victimClass, Entity killer, out string why)
        {
            why = "";
            if (!Ready) { why = "not the server, or Influence is off"; return 0; }
            Table t = Current;
            if (t.Empty) { why = "InfluenceKills is empty"; return 0; }
            string listed;
            int amount = AmountFor(t, victimClass, Parents, out listed);
            if (amount <= 0) { why = listed != null ? "listed at 0 (" + listed + ")" : "not listed"; return 0; }
            Seen++;
            EntityPlayer p = killer as EntityPlayer;
            string follower = null;
            if (p == null)
            {
                Member m = killer != null ? ScRegistry.GetMember(killer.entityId) : null;
                if (m == null) { why = "the killer is no player and no member"; return 0; }
                // round IN5 (review): her body, as ScAmmo.BodyOf tells it - an entity of another class that only shares her id is no member
                if (!IsBodyOf(m, killer)) { why = "entity " + killer.entityId + " (" + ClassOf(killer) + ") has a member's id but is not her body (" + m.Class + ")"; return 0; }
                if (!ScConfig.InfluenceKillsByFollowers) { why = m.Name + "'s kill (InfluenceKillsByFollowers false)"; return 0; }
                p = LeaderOf(m);
                if (p == null) { why = m.Name + " follows no player online of her community"; return 0; }
                follower = m.Name ?? "";
            }
            string pid = ScPlayers.IdOf(p);
            if (pid.Length == 0 && !(p is EntityPlayerLocal)) { why = "no platform id resolved for the player"; return 0; }
            string phrase = Phrase(listed, victimClass);
            lock (gate)
            {
                if (!credited.Add(victimId)) { why = "entity " + victimId + " was credited already"; return 0; }
                creditedOrder.Enqueue(victimId);
                while (creditedOrder.Count > CreditedKept) credited.Remove(creditedOrder.Dequeue());
                queue.Add(new Kill { Player = p, Pid = pid, Amount = amount, Phrase = phrase, VictimClass = victimClass ?? "", Listed = listed, Follower = follower });
            }
            Queued++;
            return amount;
        }

        /// <summary>
        /// Round IN5 (review): the killer is the member's own body - its class is the one her record names (ScAmmo.BodyOf's test; a record
        /// with no class, from an older save, takes the id alone). A stranger that came to hold her entity id is not her.
        /// </summary>
        internal static bool IsBodyOf(Member m, Entity killer)
        {
            if (m == null || killer == null) return false;
            return string.IsNullOrEmpty(m.Class) || string.Equals(ClassOf(killer), m.Class, StringComparison.OrdinalIgnoreCase);
        }

        private static string ClassOf(Entity e)
        {
            EntityAlive a = e as EntityAlive;
            return a != null ? ScCommunity.ClassName(a) : "";
        }

        /// <summary>
        /// The player a member who killed something follows: none unless she is Following or PendingStation. Her leader by Member.LeaderId
        /// when that player is online; in single player the one player (whatever id a save recorded); with no leader id recorded, her body's
        /// live leader (SCore's Leader, else Owner). Round IN5 (review): nobody else - not ScGates.LocalPlayerOf's anchor, which on a listen
        /// host can be another community's player. Only while that player is of her community.
        /// </summary>
        internal static EntityPlayer LeaderOf(Member m)
        {
            if (m == null || (m.Status != MemberStatus.Following && m.Status != MemberStatus.PendingStation)) return null;
            EntityPlayer p = null;
            string lid = m.LeaderId ?? "";
            if (lid.Length > 0) p = FindPlayer != null ? FindPlayer(lid) : null;
            if (p == null && Solo) p = ScCommunity.LocalPlayer;
            if (p == null && lid.Length == 0)
            {
                try { p = EntityUtilities.GetLeaderOrOwner(m.Id) as EntityPlayer; }
                catch (Exception e) { ScLog.Once("in5-live-leader", e); }
            }
            return p != null && ScPlayers.InCommunity(p, m.CommunityId) ? p : null;
        }

        /// <summary>Single player (not a listen host with no clients): one player, who leads every follower.</summary>
        private static bool Solo
        {
            get
            {
                ConnectionManager cm = SingletonMonoBehaviour<ConnectionManager>.Instance;
                return cm != null && cm.CurrentMode == ProtocolManager.NetworkType.OfflineServer;
            }
        }

        /// <summary>
        /// The kill's words (this machine's language, English on a server): the listed class names the type (a prefix entry: the victim's
        /// own class) - SC's scIn5KillName_&lt;class&gt; when it has one, else "a"/"an" and the game's name of the class.
        /// </summary>
        internal static string Phrase(string listed, string victimClass)
        {
            string cls = string.IsNullOrEmpty(listed) || listed.EndsWith("*", StringComparison.Ordinal) ? victimClass ?? "" : listed;
            string key = NameKeyPrefix + cls;
            if (Localization.Exists(key)) return Localization.Get(key);
            string name = Localization.Exists(cls) ? Localization.Get(cls) : cls;
            return Article(name) + name;
        }

        /// <summary>"an " before a vowel, else "a " (English: SC's words are English).</summary>
        internal static string Article(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            return "aeiouAEIOU".IndexOf(name[0]) >= 0 ? "an " : "a ";
        }

        /// <summary>
        /// The earn's reason (the log, sc influence log, and the history IN4 classifies: ScInfluenceView.KKill / KKillFollower):
        /// "killed a Screamer (zombieScreamerFeral)", or "their follower Mia killed a Screamer (zombieScreamerFeral)".
        /// </summary>
        internal static string Reason(string phrase, string victimClass, string follower)
        {
            string tail = " (" + (victimClass ?? "") + ")";
            return follower == null ? "killed " + phrase + tail : "their follower " + follower + " killed " + phrase + tail;
        }

        // ------------------------------------------------------------------ the drain and the tells ----

        /// <summary>One player's tell for a burst of kills.</summary>
        private sealed class TellBuf
        {
            public EntityPlayer Player;
            public int Count, Amount;
            public string Phrase = "", Follower;
            public float First;
            /// <summary>This drain brought the player a kill (the burst goes on).</summary>
            public bool Touched;
        }

        /// <summary>Platform id -> the burst's tell still to say. Main thread.</summary>
        private static readonly Dictionary<string, TellBuf> tells = new Dictionary<string, TellBuf>(StringComparer.Ordinal);

        /// <summary>
        /// ScTicker, once a second on the server (now: Time.unscaledTime): each queued kill is paid (ScInfluenceEarn.Pay, or PayOffline
        /// for a player gone since), the batch saved once; then the tells of the bursts that ended (TellOpenSeconds at the most). Returns
        /// how many kills earned.
        /// </summary>
        internal static int Drain(float now)
        {
            return PayQueued(now, true);
        }

        /// <summary>
        /// Round IN5 (review): ModApi's WorldShuttingDown, before the registry's last save - what is still queued (the last second's kills) is
        /// paid, with no tells (the world is going). Returns how many kills earned.
        /// </summary>
        internal static int DrainAtShutdown()
        {
            int n = PayQueued(0f, false);
            tells.Clear();
            if (n > 0) ScLog.Out("influence: " + n + " special kill(s) of the last second paid as the world shuts down");
            return n;
        }

        /// <summary>The queue paid (Drain's body); tell: the bursts' tells are kept and said (FlushTells), else none is kept.</summary>
        private static int PayQueued(float now, bool tell)
        {
            List<Kill> batch = null;
            lock (gate)
            {
                if (queue.Count > 0)
                {
                    batch = new List<Kill>(queue);
                    queue.Clear();
                }
            }
            if (batch == null && tells.Count == 0) return 0;
            if (!Ready)
            {
                if (batch != null) ScLog.Out("influence: " + batch.Count + " special kill(s) not paid - Influence is off now");
                tells.Clear();
                return 0;
            }
            int paid = 0;
            if (batch != null)
            {
                int day = ScCommunity.Today;
                ScRegistry.HoldSaves();
                try
                {
                    foreach (Kill k in batch)
                    {
                        string why = Reason(k.Phrase, k.VictimClass, k.Follower);
                        if (ScInfluenceEarn.CapRoom(k.Pid, day) <= 0)
                        {
                            ScLog.Out("influence: " + ScInfluence.Who(k.Pid) + " " + why + " - past today's cap of " + ScConfig.InfluenceDailyCap + ", nothing earned");
                            continue;
                        }
                        EntityPlayer p = k.Player != null && string.Equals(ScPlayers.IdOf(k.Player), k.Pid, StringComparison.Ordinal) ? k.Player : null;
                        int got = p != null ? ScInfluenceEarn.Pay(p, k.Amount, why, null)
                                  : k.Pid.Length > 0 ? ScInfluenceEarn.PayOffline(k.Pid, k.Amount, why) : 0;
                        if (got <= 0) continue;
                        paid++;
                        Paid++;
                        if (p == null || !tell) continue;  // gone since (or the world is going): no tell
                        TellBuf b;
                        if (!tells.TryGetValue(k.Pid, out b)) tells[k.Pid] = b = new TellBuf { First = now, Phrase = k.Phrase, Follower = k.Follower };
                        b.Player = p;
                        b.Count++;
                        b.Amount += got;
                        b.Touched = true;
                    }
                }
                finally
                {
                    ScRegistry.ReleaseSaves();
                }
            }
            if (tell) FlushTells(now);
            return paid;
        }

        /// <summary>
        /// Says each burst's tell whose player got no kill in this drain, or that has been open TellOpenSeconds: one kill names it ("Killed a
        /// Screamer: +8 Influence.", or "Mia killed ..."), several count them ("5 special kills: +27 Influence.").
        /// </summary>
        private static void FlushTells(float now)
        {
            if (tells.Count == 0) return;
            List<string> done = null;
            foreach (KeyValuePair<string, TellBuf> kv in tells)
            {
                TellBuf b = kv.Value;
                bool open = b.Touched && now - b.First < TellOpenSeconds;
                b.Touched = false;
                if (open) continue;
                if (done == null) done = new List<string>();
                done.Add(kv.Key);
                if (b.Player == null || !string.Equals(ScPlayers.IdOf(b.Player), kv.Key, StringComparison.Ordinal)) continue;
                if (b.Count > 1) ScCommunity.TellKey(b.Player, TellKills, "", b.Amount, b.Count);
                else if (b.Follower == null) ScCommunity.TellKey(b.Player, TellKill, "", b.Amount, b.Phrase);
                else ScCommunity.TellKey(b.Player, TellKillFollower, "", b.Amount, b.Phrase, b.Follower);
            }
            if (done != null) foreach (string k in done) tells.Remove(k);
        }

        /// <summary>The tells still waiting (the offline harness).</summary>
        internal static int TellsWaiting { get { return tells.Count; } }

        /// <summary>The kills waiting for the drain (the offline harness).</summary>
        internal static int Waiting { get { lock (gate) return queue.Count; } }

        // ------------------------------------------------------------------ what players and admins read ----

        /// <summary>The Influence view's line for kills (IN4's how-to-earn list): the range the server's table pays here, "see the guide".</summary>
        public static string EarnLine()
        {
            int min, max;
            Func<string, bool> here = null;
            try { if (EntityClass.list.Count > 0) here = InGame; }
            catch (Exception) { here = null; }
            if (!Range(Current, here, out min, out max)) return Localization.Get("scIn5EarnKillsOff");
            return min == max ? Fmt("scIn5EarnKillsOne", min) : Fmt("scIn5EarnKills", min, max);
        }

        private static string Fmt(string key, params object[] args)
        {
            string s = Localization.Get(key) ?? key;
            try { return string.Format(s, args); }
            catch (FormatException) { return s; }
        }

        /// <summary>The config line's part: how many listed, the range, the followers' setting.</summary>
        internal static string ConfigText()
        {
            Table t = Current;
            if (t.Empty) return "off (InfluenceKills empty)";
            int min, max;
            string range = Range(t, null, out min, out max) ? (min == max ? min.ToString(CultureInfo.InvariantCulture) : min + " to " + max) : "0";
            return t.Count + " listed (" + range + " a kill" + (t.Skipped.Count > 0 ? ", " + t.Skipped.Count + " skipped" : "") + "), followers' kills "
                   + (ScConfig.InfluenceKillsByFollowers ? "pay their leader" : "pay nothing");
        }

        /// <summary>Every class of this game a table entry decides, by entry (its own 0 entries too). Classes sorted.</summary>
        internal static Dictionary<string, List<string>> Matches(Table t)
        {
            var by = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            if (t == null || t.Empty) return by;
            foreach (EntityClass ec in EntityClass.list.Dict.Values)
            {
                if (ec == null || string.IsNullOrEmpty(ec.entityClassName)) continue;
                string listed;
                AmountFor(t, ec.entityClassName, Parents, out listed);
                if (listed == null) continue;
                List<string> l;
                if (!by.TryGetValue(listed, out l)) by[listed] = l = new List<string>();
                l.Add(ec.entityClassName);
            }
            foreach (List<string> l in by.Values) l.Sort(StringComparer.Ordinal);
            return by;
        }

        /// <summary>
        /// ModApi's game start (the server): one line - what each entry pays for in this game (its classes counted) - and one for the listed
        /// names this game has no class of (another mod's zombies, not installed).
        /// </summary>
        internal static void LogTable()
        {
            try
            {
                if (!ScCommunity.IsHost) return;
                Table t = Current;
                if (!ScInfluence.On) { ScLog.Out("influence kills: Influence is off - no kill pays"); return; }
                if (t.Empty) { ScLog.Out("influence kills: off (InfluenceKills is empty)"); return; }
                Dictionary<string, List<string>> by = Matches(t);
                var parts = new List<string>();
                var absent = new List<string>();
                int classes = 0;
                foreach (string key in Ordered(t))
                {
                    List<string> l;
                    int n = by.TryGetValue(key, out l) ? l.Count : 0;
                    int amount = AmountOfEntry(t, key);
                    if (amount > 0) classes += n;
                    if (n == 0 && !key.EndsWith("*", StringComparison.Ordinal)) { absent.Add(key); continue; }
                    parts.Add(key + " " + amount + " (" + n + ")");
                }
                ScLog.Out("influence kills: " + ConfigText() + "; " + classes + " entity class(es) in this game pay - " + string.Join(", ", parts.ToArray())
                          + " [class amount (its classes here)]; " + ParentsNoted + " extends links noted");
                if (absent.Count > 0)
                    ScLog.Out("influence kills: listed with no entity class in this game (another mod's, not installed?): " + string.Join(", ", absent.ToArray()));
                if (ParentsNoted == 0)
                    ScLog.Warn("influence kills: no entity class's extends was noted (EntityClass.CopyFrom's patch did not run?) - only the classes InfluenceKills names exactly pay");
            }
            catch (Exception e)
            {
                ScLog.Once("in5-table", e);
            }
        }

        /// <summary>The table's entries in the order of the setting's text (exact and prefix entries alike, a prefix with its *).</summary>
        private static List<string> Ordered(Table t)
        {
            var l = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string raw in (ScConfig.InfluenceKills ?? "").Split(','))
            {
                int c = raw.LastIndexOf(':');
                string name = c > 0 ? raw.Substring(0, c).Trim() : "";
                string bare = name.EndsWith("*", StringComparison.Ordinal) ? name.Substring(0, name.Length - 1) : name;
                bool known = name.EndsWith("*", StringComparison.Ordinal) ? t.Prefixes.Exists(kv => kv.Key == bare) : t.Exact.ContainsKey(name);
                if (known && seen.Add(name)) l.Add(name);
            }
            return l;
        }

        private static int AmountOfEntry(Table t, string key)
        {
            int n;
            if (!key.EndsWith("*", StringComparison.Ordinal)) return t.Exact.TryGetValue(key, out n) ? n : 0;
            string bare = key.Substring(0, key.Length - 1);
            foreach (KeyValuePair<string, int> kv in t.Prefixes) if (kv.Key == bare) return kv.Value;
            return 0;
        }

        /// <summary>
        /// sc influence kills [class]: none - the table as read, each entry's amount and its classes in this game, the session's counts; a
        /// class - what a kill of it pays, the entry that decides and its extends chain.
        /// </summary>
        internal static List<string> ConsoleLines(string cls)
        {
            var lines = new List<string>();
            Table t = Current;
            if (string.IsNullOrEmpty(cls))
            {
                lines.Add("Influence for special kills: " + (!ScInfluence.On ? "OFF (Influence false)" : ConfigText()) + "; this session " + Seen + " listed kill(s) seen, "
                          + Queued + " credited to a player, " + Paid + " paid; " + ParentsNoted + " extends links noted");
                Dictionary<string, List<string>> by = Matches(t);
                foreach (string key in Ordered(t))
                {
                    List<string> l;
                    int amount = AmountOfEntry(t, key);
                    if (!by.TryGetValue(key, out l) || l.Count == 0) { lines.Add("  " + key + ": " + amount + " - no entity class of it in this game"); continue; }
                    const int shown = 8;
                    string names = string.Join(", ", l.GetRange(0, Math.Min(shown, l.Count)).ToArray()) + (l.Count > shown ? " and " + (l.Count - shown) + " more" : "");
                    lines.Add("  " + key + ": " + amount + " - " + l.Count + " class(es): " + names);
                }
                foreach (string bad in t.Skipped) lines.Add("  skipped (not class:amount): '" + bad + "'");
                lines.Add("(sc influence kills <class> shows what one class pays and why)");
                return lines;
            }
            string listed;
            int pays = AmountFor(t, cls, Parents, out listed);
            string verdict = pays > 0 ? "pays " + pays + " (listed as " + listed + ")"
                           : listed != null ? "pays nothing (listed as " + listed + " at 0)" : "pays nothing (not listed)";
            lines.Add(cls + (InGame(cls) ? "" : " (no entity class of that name in this game)") + ": " + verdict + "; its extends chain: " + Chain(cls, Parents));
            if (pays > 0) lines.Add("  a player's kill reads \"" + Reason(Phrase(listed, cls), cls, null) + "\" in their history");
            return lines;
        }
    }
}
