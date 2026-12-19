using System;
using System.Collections.Generic;
using System.Globalization;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL3 (the military design, 3.3.3; the user, 2026-12-18: "a method that would be universally compatible so other mod
    /// added vehicles would have a chance to be found in the vehicle drop"): which vehicles GRANITE's vehicle drop flies. Read at
    /// runtime on every machine from its own item, entity and vehicle data (the game's parsed configs) - SC keeps no list, so any
    /// vehicle mod's vehicles count. A vehicle placeable is an item with an ItemActionSpawnVehicle action (any subclass); its
    /// vehicle is the entity class the action's Vehicle property names. It qualifies when:
    ///  1. it is a vehicle placeable at all (above);
    ///  2. its vehicle is not vanilla's - none of vanilla's seven vehicle entity classes, and the class's Prefab does not start
    ///     with "@:" (vanilla's own assets; a mod's is "#@modfolder(Name):...");
    ///  3. the vehicle is motorized: its vehicles.xml entry (Vehicle.PropertyMap, by the class name lowercased, as Vehicle reads
    ///     it) has an engine part - a property class "engine" with a part class, the part Vehicle.HasEnginePart finds. Bicycles,
    ///     carts and trailers have none. The vengine tag is not asked (it is logged when a placeable has it and no engine part).
    /// Tags on the placeable item decide before rule 3: scMilDrop - always flown (rules 1-2 still hold), engine or not;
    /// scMilNoDrop - never. The settings decide before everything: MilitaryVehicleExclude (item names) and
    /// MilitaryVehicleExcludeMods (a mod's ModInfo name or folder, the one the vehicle's Prefab names, else the item's Meshfile).
    /// Its tier (0-4: the price, MilitaryCostVehicles, and the level that opens it, MilitaryLevelVehicles): an scMilTier0 ..
    /// scMilTier4 tag on the placeable (the first that is there), else the item's own T0-T5 tag (T5 counts as 4), else
    /// MilitaryVehicleDefaultTier.
    /// Built once per world on first use (and again when the game's item list is new), sorted by tier, then name; the console's
    /// sc mil vehicles lists every vehicle placeable with its verdict. A client builds its own from its own data (matching mods
    /// are needed for multiplayer anyway): the request carries the placeable's item name and the server checks it again.
    /// </summary>
    public static class ScMilVehicles
    {
        /// <summary>The highest vehicle tier (T5 counts as this); tiers run 0..TopTier.</summary>
        public const int TopTier = 4;
        public const string TagDrop = "scMilDrop", TagNoDrop = "scMilNoDrop", TagTier = "scMilTier";

        /// <summary>Vanilla's vehicle entity classes (Data/Config/entityclasses.xml): never flown.</summary>
        private static readonly HashSet<string> VanillaVehicles = new HashSet<string>(StringComparer.Ordinal)
        {
            "vehicleBicycle", "vehicleMinibike", "vehicleMotorcycle", "vehicleTruck4x4", "vehicleGyrocopter", "vehicleHelicopter", "vehicleJokeblimp"
        };

        /// <summary>One vehicle placeable and its verdict.</summary>
        public sealed class Entry
        {
            /// <summary>The placeable's item name, the vehicle's entity class, the mod its assets come from ("" unknown).</summary>
            public string Item = "", Vehicle = "", Mod = "";
            /// <summary>Flown by GRANITE; why not otherwise (the console's words), and what decided a flown one (the tag or the engine).</summary>
            public bool Ok;
            public string Why = "";
            /// <summary>The tier (0-4) and where it came from: "scMilTier" (the SC tag), "T" (the item's own tag) or "default".</summary>
            public int Tier;
            public string TierFrom = "";
            /// <summary>The vehicle's fuel tank in the game's fuel units (vehicles.xml fuelTank capacity; 0 unknown): the crate's gas.</summary>
            public float Tank;

            /// <summary>The placeable's name in this machine's language (its item name when it has none).</summary>
            public string Name
            {
                get
                {
                    ItemClass ic = ItemClass.GetItemClass(Item, true);
                    string n = ic != null ? ic.GetLocalizedItemName() : null;
                    return string.IsNullOrEmpty(n) ? Item : n;
                }
            }
        }

        private static List<Entry> all, flown;
        private static Dictionary<string, Entry> byItem;
        /// <summary>The item list the lists were built from: a new one (another world's configs) builds them again.</summary>
        private static ItemClass[] builtFrom;
        private static readonly List<Entry> None = new List<Entry>();

        /// <summary>Per world (ModEvents.GameStarting): built again on first use.</summary>
        public static void Reset()
        {
            all = flown = null;
            byItem = null;
            builtFrom = null;
        }

        /// <summary>Every vehicle placeable with its verdict, by item name.</summary>
        public static List<Entry> All() { Build(); return all ?? None; }

        /// <summary>The vehicles GRANITE flies, by tier, then name (any level).</summary>
        public static List<Entry> Flown() { Build(); return flown ?? None; }

        /// <summary>A placeable's entry (any verdict), or null when it is no vehicle placeable.</summary>
        public static Entry Find(string item)
        {
            Build();
            Entry e;
            return byItem != null && !string.IsNullOrEmpty(item) && byItem.TryGetValue(item, out e) ? e : null;
        }

        /// <summary>The vehicles a level opens (MilitaryLevelVehicles by tier), in the list's order.</summary>
        public static List<Entry> Open(int level)
        {
            var o = new List<Entry>();
            foreach (Entry e in Flown()) if (level >= LevelFor(e.Tier)) o.Add(e);
            return o;
        }

        /// <summary>The level a tier opens at (MilitaryLevelVehicles).</summary>
        public static int LevelFor(int tier)
        {
            int[] l = ScConfig.MilitaryLevelVehicles;
            return l != null && l.Length > 0 ? l[Math.Max(0, Math.Min(tier, l.Length - 1))] : ScMilitary.LevelTrusted;
        }

        /// <summary>The lowest level any flown vehicle opens at (0: none is flown).</summary>
        public static int FirstLevel()
        {
            int best = 0;
            foreach (Entry e in Flown())
            {
                int l = LevelFor(e.Tier);
                if (best == 0 || l < best) best = l;
            }
            return best;
        }

        /// <summary>The next level above this one that opens more vehicles (0: none).</summary>
        public static int NextLevel(int level)
        {
            int best = 0;
            foreach (Entry e in Flown())
            {
                int l = LevelFor(e.Tier);
                if (l > level && (best == 0 || l < best)) best = l;
            }
            return best;
        }

        // ------------------------------------------------------------------ the build ----

        private static void Build()
        {
            ItemClass[] list = ItemClass.list;
            if (list == null || EntityClass.list == null) return;          // the configs are not in yet: try again on the next ask
            if (all != null && ReferenceEquals(builtFrom, list)) return;
            try
            {
                ScConfig.EnsureParsed();
                var a = new List<Entry>();
                var f = new List<Entry>();
                var by = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
                var engineless = new List<string>();
                FastTags<TagGroup.Global> tagDrop = FastTags<TagGroup.Global>.Parse(TagDrop), tagNoDrop = FastTags<TagGroup.Global>.Parse(TagNoDrop);
                FastTags<TagGroup.Global> vengine = FastTags<TagGroup.Global>.Parse("vengine");
                foreach (ItemClass ic in list)
                {
                    string veh;
                    if (ic == null || !SpawnsVehicle(ic, out veh)) continue;
                    var e = new Entry { Item = ic.GetItemName() ?? "", Vehicle = veh ?? "" };
                    if (e.Item.Length == 0 || by.ContainsKey(e.Item)) continue;
                    bool engine;
                    Judge(ic, e, tagDrop, tagNoDrop, out engine);
                    if (!engine && !e.Ok && (e.Why == WhyNoEngine || e.Why.StartsWith(WhyNoEntry, StringComparison.Ordinal)) && ic.ItemTags.Test_AnySet(vengine))
                        engineless.Add(e.Item);
                    a.Add(e);
                    by[e.Item] = e;
                    if (e.Ok) f.Add(e);
                }
                a.Sort((x, y) => string.CompareOrdinal(x.Item, y.Item));
                f.Sort(Order);
                all = a;
                flown = f;
                byItem = by;
                builtFrom = list;
                ScLog.Out("military: GRANITE can fly " + f.Count + " vehicle(s) of " + a.Count + " vehicle placeable(s) (round MIL3: mod vehicles with an engine"
                          + " part or the scMilDrop tag; sc mil vehicles lists them)" + (ScCommunity.IsHost ? "" : " - this machine's own list"));
                if (engineless.Count > 0)
                    ScLog.Out("military: " + engineless.Count + " vehicle placeable(s) carry the vengine tag but their vehicle has no engine part in vehicles.xml, so GRANITE"
                              + " does not fly them (tag one scMilDrop to fly it): " + string.Join(", ", engineless.ToArray()));
            }
            catch (Exception ex)
            {
                ScLog.Once("mil-vehicles-build", ex);
                all = all ?? new List<Entry>();
                flown = flown ?? new List<Entry>();
                byItem = byItem ?? new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
                builtFrom = list;                                                      // logged once: not retried every frame
            }
        }

        private const string WhyNoEngine = "no engine part in vehicles.xml", WhyNoEntry = "no vehicles.xml entry";

        /// <summary>By tier, then the name in this machine's language, then the item name.</summary>
        private static int Order(Entry x, Entry y)
        {
            if (x.Tier != y.Tier) return x.Tier.CompareTo(y.Tier);
            int n = string.Compare(x.Name, y.Name, StringComparison.CurrentCultureIgnoreCase);
            return n != 0 ? n : string.CompareOrdinal(x.Item, y.Item);
        }

        /// <summary>The item has an ItemActionSpawnVehicle action (any subclass); veh: its Vehicle property (null when it has none).</summary>
        private static bool SpawnsVehicle(ItemClass ic, out string veh)
        {
            veh = null;
            if (ic.Actions == null) return false;
            foreach (ItemAction act in ic.Actions)
            {
                if (!(act is ItemActionSpawnVehicle)) continue;
                string v;
                if (act.Properties != null && act.Properties.Values.TryGetValue("Vehicle", out v)) veh = (v ?? "").Trim();
                return true;
            }
            return false;
        }

        /// <summary>The verdict (the rule in the class's summary); engine: the vehicle has an engine part.</summary>
        private static void Judge(ItemClass ic, Entry e, FastTags<TagGroup.Global> tagDrop, FastTags<TagGroup.Global> tagNoDrop, out bool engine)
        {
            engine = false;
            EntityClass ec = null;
            if (e.Vehicle.Length > 0) EntityClass.list.TryGetValue(EntityClass.FromString(e.Vehicle), out ec);
            if (ec == null) { e.Why = e.Vehicle.Length > 0 ? "no entity class " + e.Vehicle : "its action names no vehicle"; return; }
            string prefab = Prop(ec.Properties, "Prefab");
            e.Mod = ModOf(prefab);
            if (e.Mod.Length == 0) e.Mod = ModOf(Prop(ic.Properties, "Meshfile"));
            if (VanillaVehicles.Contains(e.Vehicle) || prefab.StartsWith("@:", StringComparison.Ordinal)) { e.Why = "vanilla"; return; }
            DynamicProperties vp = VehicleProps(e.Vehicle);
            engine = HasPart(vp, "engine");
            e.Tank = Capacity(vp);
            if (ScConfig.MilitaryVehicleExclude.Contains(e.Item)) { e.Why = "excluded by item (MilitaryVehicleExclude)"; return; }
            if (ModExcluded(e.Mod)) { e.Why = "excluded by mod " + e.Mod + " (MilitaryVehicleExcludeMods)"; return; }
            if (ic.ItemTags.Test_AnySet(tagNoDrop)) { e.Why = "tagged out (" + TagNoDrop + ")"; return; }
            bool tagged = ic.ItemTags.Test_AnySet(tagDrop);
            if (!tagged && !engine) { e.Why = vp == null ? WhyNoEntry + " for " + e.Vehicle : WhyNoEngine; return; }
            e.Ok = true;
            e.Why = tagged ? "tagged in (" + TagDrop + ")" + (engine ? "" : ", no engine part") : "engine part";
            TierOf(ic, e);
        }

        /// <summary>The tier: scMilTier0..4, else the item's T0-T5 (T5 as 4), else MilitaryVehicleDefaultTier.</summary>
        private static void TierOf(ItemClass ic, Entry e)
        {
            for (int t = 0; t <= TopTier; t++)
            {
                if (!ic.ItemTags.Test_AnySet(FastTags<TagGroup.Global>.Parse(TagTier + t.ToString(CultureInfo.InvariantCulture)))) continue;
                e.Tier = t;
                e.TierFrom = TagTier + t.ToString(CultureInfo.InvariantCulture) + " tag";
                return;
            }
            for (int t = 0; t <= 5; t++)
            {
                if (!ic.ItemTags.Test_AnySet(FastTags<TagGroup.Global>.Parse("T" + t.ToString(CultureInfo.InvariantCulture)))) continue;
                e.Tier = Math.Min(t, TopTier);
                e.TierFrom = "T" + t.ToString(CultureInfo.InvariantCulture) + " tag";
                return;
            }
            e.Tier = Math.Max(0, Math.Min(ScConfig.MilitaryVehicleDefaultTier, TopTier));
            e.TierFrom = "default (MilitaryVehicleDefaultTier)";
        }

        private static string Prop(DynamicProperties p, string key)
        {
            string v;
            return p != null && p.Values.TryGetValue(key, out v) && v != null ? v.Trim() : "";
        }

        /// <summary>The vehicle's vehicles.xml properties (Vehicle.PropertyMap, keyed by the name lowercased with ToLower() - exactly as VehiclesFromXml and Vehicle key it), or null.</summary>
        internal static DynamicProperties VehicleProps(string vehicle)
        {
            DynamicProperties p;
            return !string.IsNullOrEmpty(vehicle) && Vehicle.PropertyMap != null && Vehicle.PropertyMap.TryGetValue(vehicle.ToLower(), out p) ? p : null;
        }

        /// <summary>
        /// Round VS1: the vehicle entity class a placeable item spawns on this machine (its ItemActionSpawnVehicle's Vehicle), any
        /// verdict - the Select Vehicle window's preview; "" when this machine has no such item or it spawns nothing.
        /// </summary>
        internal static string VehicleOf(string item)
        {
            Entry e = Find(item);
            if (e != null) return e.Vehicle;
            ItemClass ic = string.IsNullOrEmpty(item) ? null : ItemClass.GetItemClass(item, true);
            string veh;
            return ic != null && SpawnsVehicle(ic, out veh) ? veh ?? "" : "";
        }

        /// <summary>The vehicle has a part of this tag with a part class (Vehicle.CreateParts makes those only).</summary>
        private static bool HasPart(DynamicProperties vp, string tag)
        {
            DynamicProperties part;
            return vp != null && vp.Classes != null && vp.Classes.TryGetValue(tag, out part) && Prop(part, "class").Length > 0;
        }

        /// <summary>The fuel tank's capacity (its fuelTank part), 0 when it has none or it does not read.</summary>
        private static float Capacity(DynamicProperties vp)
        {
            DynamicProperties part;
            float cap;
            if (vp == null || vp.Classes == null || !vp.Classes.TryGetValue("fuelTank", out part)) return 0f;
            return StringParsers.TryParseFloat(Prop(part, "capacity"), out cap) && cap > 0f ? cap : 0f;
        }

        /// <summary>The mod a "#@modfolder(Name):..." path names (the XML patcher's form of @modfolder:), "" for any other path.</summary>
        private static string ModOf(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            int at = path.IndexOf("@modfolder(", StringComparison.OrdinalIgnoreCase);
            if (at < 0) return "";
            int start = at + "@modfolder(".Length, end = path.IndexOf("):", start, StringComparison.Ordinal);
            return end > start ? path.Substring(start, end - start).Trim() : "";
        }

        /// <summary>MilitaryVehicleExcludeMods names the mod - its ModInfo name or its folder.</summary>
        private static bool ModExcluded(string mod)
        {
            if (string.IsNullOrEmpty(mod) || ScConfig.MilitaryVehicleExcludeMods.Count == 0) return false;
            if (ScConfig.MilitaryVehicleExcludeMods.Contains(mod)) return true;
            Mod m = ModManager.GetMod(mod, true);
            return m != null && (ScConfig.MilitaryVehicleExcludeMods.Contains(m.Name ?? "") || ScConfig.MilitaryVehicleExcludeMods.Contains(m.FolderName ?? ""));
        }

        // ------------------------------------------------------------------ the console ----

        /// <summary>sc mil vehicles: every vehicle placeable with its verdict, the flown ones first (by tier), then the rest.</summary>
        public static List<string> ConsoleLines()
        {
            var o = new List<string>();
            List<Entry> a = All();
            List<Entry> f = Flown();
            o.Add("GRANITE flies " + f.Count + " of " + a.Count + " vehicle placeable(s) on this machine (round MIL3; " + ScConfig.MilitaryDropsLine() + ")");
            if (a.Count == 0) o.Add("  no vehicle placeables at all (the configs are not in yet?)");
            foreach (Entry e in f)
                o.Add("  OK   tier " + e.Tier + " (" + e.TierFrom + "), " + Cost(e.Tier) + " Influence, level " + LevelFor(e.Tier) + ": " + e.Item + " \"" + e.Name + "\" - "
                      + e.Vehicle + (e.Mod.Length > 0 ? " [" + e.Mod + "]" : "") + " - " + e.Why + (e.Tank > 0f ? ", tank " + e.Tank.ToString("0.#", CultureInfo.InvariantCulture) : ""));
            foreach (Entry e in a)
            {
                if (e.Ok) continue;
                o.Add("  --   " + e.Item + " - " + (e.Vehicle.Length > 0 ? e.Vehicle : "?") + (e.Mod.Length > 0 ? " [" + e.Mod + "]" : "") + ": " + e.Why);
            }
            return o;
        }

        /// <summary>A tier's Influence by the settings (MilitaryCostVehicles), before InfluenceRadio and the Influence switch.</summary>
        public static int Cost(int tier)
        {
            int[] c = ScConfig.MilitaryCostVehicles;
            return c != null && c.Length > 0 ? Math.Max(0, c[Math.Max(0, Math.Min(tier, c.Length - 1))]) : 0;
        }
    }
}
