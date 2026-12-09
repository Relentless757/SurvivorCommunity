using System;
using System.Reflection;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round LP2 (2026-12-09, the user: "Tabs should work across all pages"): AshfallUI's loot tabs, read by reflection
    /// with no reference to AshfallUI. Its public class AshfallUI.LootTabs (AshfallUI.dll, the same in the full and the
    /// Minimalist edition) is a stable contract:
    ///  - ApiVersion, a const (1): a breaking change bumps it, and anything but 1 counts here as no tabs;
    ///  - Current { get; }: the loot scope's tab, "all" or one of "weapons", "tools", "armor", "medical", "food",
    ///    "resources", "mods", "other". Every container shares it, it starts as "all" when the game starts and lasts the
    ///    game run, and it changes on a tab click, on the main thread. There is no event: ScStoragePages.Pump compares it
    ///    each frame with the tab the view was laid out for (ScLinkedContainer.TabKey);
    ///  - MatchesKey(ItemStack, string): whether a stack shows under that tab; true for "all", for an unknown key and for
    ///    an empty stack. Main thread only; it never throws (a failure logs once there and counts as a match).
    /// Resolved once a game run, the first time it is asked (an open of linked storage: LogOnce says what was found), and the
    /// two delegates kept. Without AshfallUI, or with a build that lacks the class, has another ApiVersion or other members,
    /// Found is false, Current is "all" and every stack matches: linked storage then lays out every stack, with no tab, as
    /// before the round.
    /// </summary>
    internal static class ScLootTabs
    {
        /// <summary>The class, by its assembly-qualified name (no hard reference).</summary>
        internal const string TypeName = "AshfallUI.LootTabs, AshfallUI";
        private const string AssemblyName = "AshfallUI";
        private const string ClassName = "AshfallUI.LootTabs";
        /// <summary>The contract SC reads.</summary>
        internal const int Api = 1;
        /// <summary>The tab that filters nothing.</summary>
        internal const string All = "all";

        private static bool resolved, logged;
        private static Func<string> current;
        private static Func<ItemStack, string, bool> matchesKey;
        /// <summary>The ApiVersion of the class found (-1: no class, or none readable).</summary>
        private static int apiSeen = -1;
        /// <summary>Round LP2 (review NIT-6): a LootTabs class was found (bound or not).</summary>
        private static bool classSeen;

        /// <summary>Whether AshfallUI's LootTabs was found with ApiVersion 1 (both delegates bound).</summary>
        internal static bool Found
        {
            get
            {
                if (!resolved) Resolve();
                return current != null && matchesKey != null;
            }
        }

        /// <summary>The ApiVersion of the class found, -1 without one.</summary>
        internal static int ApiSeen
        {
            get
            {
                if (!resolved) Resolve();
                return apiSeen;
            }
        }

        /// <summary>Looks the class up once a game run: Type.GetType by its assembly-qualified name, else the loaded assembly
        /// named AshfallUI (a mod's assembly loaded from a file may not be found by name).</summary>
        internal static void Resolve()
        {
            if (resolved) return;
            Type t = null;
            try { t = Type.GetType(TypeName, false); }
            catch (Exception) { t = null; }
            if (t == null)
            {
                try
                {
                    foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        if (a.GetName().Name != AssemblyName) continue;
                        t = a.GetType(ClassName, false);
                        if (t != null) break;
                    }
                }
                catch (Exception e)
                {
                    ScLog.Once("loottabs-find", e);
                }
            }
            Bind(t);
        }

        /// <summary>
        /// Binds to a LootTabs class (null: none): its ApiVersion must be 1, Current a public static string property and
        /// MatchesKey a public static bool method of (ItemStack, string); else nothing is bound. Internal for the harness
        /// (lp2h binds its stubs: ApiVersion 1, ApiVersion 2, none).
        /// </summary>
        internal static void Bind(Type _t)
        {
            resolved = true;
            current = null;
            matchesKey = null;
            apiSeen = -1;
            classSeen = _t != null;
            if (_t == null) return;
            try
            {
                FieldInfo api = _t.GetField("ApiVersion", BindingFlags.Public | BindingFlags.Static);
                object v = api == null ? null : (api.IsLiteral ? api.GetRawConstantValue() : api.GetValue(null));
                apiSeen = v is int ? (int)v : -1;
                if (apiSeen != Api) return;
                PropertyInfo cur = _t.GetProperty("Current", BindingFlags.Public | BindingFlags.Static);
                MethodInfo get = cur != null ? cur.GetGetMethod() : null;
                MethodInfo mk = _t.GetMethod("MatchesKey", BindingFlags.Public | BindingFlags.Static, null,
                                             new[] { typeof(ItemStack), typeof(string) }, null);
                if (get == null || mk == null || get.ReturnType != typeof(string) || mk.ReturnType != typeof(bool)) return;
                var c = (Func<string>)Delegate.CreateDelegate(typeof(Func<string>), get);
                var m = (Func<ItemStack, string, bool>)Delegate.CreateDelegate(typeof(Func<ItemStack, string, bool>), mk);
                current = c;
                matchesKey = m;
            }
            catch (Exception e)
            {
                current = null;
                matchesKey = null;
                ScLog.Once("loottabs-bind", e);
            }
        }

        /// <summary>The loot tab in use now ("all" without LootTabs). Every frame while linked storage is open: a delegate
        /// call that reads one field over there, no allocation.</summary>
        internal static string Current()
        {
            if (!resolved) Resolve();
            Func<string> f = current;
            if (f == null) return All;
            try
            {
                string k = f();
                return string.IsNullOrEmpty(k) ? All : k;
            }
            catch (Exception e)
            {
                ScLog.Once("loottabs-current", e);
                return All;
            }
        }

        /// <summary>Whether a tab key filters nothing ("all", none).</summary>
        internal static bool IsAll(string _key)
        {
            return string.IsNullOrEmpty(_key) || string.Equals(_key, All, StringComparison.Ordinal);
        }

        /// <summary>Whether a stack shows under the tab _key: always with "all" or without LootTabs; else AshfallUI's own
        /// answer (a failure counts as a match, so a layout never loses a stack).</summary>
        internal static bool Matches(ItemStack _stack, string _key)
        {
            if (IsAll(_key)) return true;
            if (!resolved) Resolve();
            Func<ItemStack, string, bool> m = matchesKey;
            if (m == null) return true;
            try { return m(_stack, _key); }
            catch (Exception e)
            {
                ScLog.Once("loottabs-matches", e);
                return true;
            }
        }

        /// <summary>What was found, for the log and scl storage stats. DRAFT text, AWAITING APPROVAL (round LP2).</summary>
        internal static string Describe()
        {
            if (Found) return "AshfallUI's LootTabs found, ApiVersion " + apiSeen;
            if (apiSeen >= 0 && apiSeen != Api)
                return "AshfallUI's LootTabs found with ApiVersion " + apiSeen + " (SC reads " + Api + "): not used";
            // round LP2 (review NIT-6): ApiVersion 1 (or none readable) with other members than SC reads, or a bind that failed
            if (classSeen) return "AshfallUI's LootTabs found, but its members are not the ones SC reads: not used";
            return "AshfallUI's LootTabs not found";
        }

        /// <summary>One line the first time linked storage opens in a game run: whether LootTabs was found, and its
        /// ApiVersion. DRAFT text, AWAITING APPROVAL (round LP2).</summary>
        internal static void LogOnce()
        {
            if (logged) return;
            logged = true;
            ScLog.Out("linked storage: " + Describe() + (Found ? " - a loot tab other than All lays out its matches from every page"
                                                               : " - linked storage lays out every stack whatever the loot tab"));
        }
    }
}
