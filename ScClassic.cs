using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round CC1: SC's people in the garments of the Classic Clothing System, when that mod is there. It brings ten equipment slots of its own
    /// (20 to 29) and takes the game's armor away from the player; NPC Core's people are dressed by it, SC's by SC (its class
    /// ClassicClothing.Npc, bound here by name, so neither mod needs the other).
    ///
    /// A look has fourteen places: 0 to 3 the game's four pieces, as ever, 4 to 13 the ten garments. Look.Classic says that an outfit was
    /// given; then the ten are worn and the four are only kept, for a game without that mod. Every index into Look.Gear, ScHanded's armor
    /// slots and the member panel's armor slots is such a place.
    ///
    /// The outfit comes from that mod's own list (Config/NpcOutfits.xml there), by tier and side, seeded by the body; GRANITE's soldiers have
    /// uniforms (ScConfig.ClassicUniforms). The garments protect less than the game's armor, so a flat bonus by tier (ResistCvar) makes up for
    /// it, up to ClassicResistMax in all.
    ///
    /// Garments are fitted to each other in other threads: a body is built once Ready says so (Update; a bare one: ScDress).
    /// </summary>
    internal static class ScClassic
    {
        /// <summary>That mod's first slot, how many it has, and the look's first place for them.</summary>
        internal const int FirstSlot = 20, Count = 10, First = 4;
        /// <summary>The flat protection that makes up for the thinner clothes (Config/entityclasses.xml: PhysicalDamageResist base_add).</summary>
        internal const string ResistCvar = "sc_classicresist";
        /// <summary>Seconds a changed outfit may be on its way before the body is built all the same.</summary>
        internal const float FitWait = 15f;
        private const string Prefix = "classic";

        private static bool looked;
        private static Func<bool> active;
        private static Func<EntityAlive, bool> can, ready;
        private static Action<EntityAlive, IEnumerable<ItemValue>> wear;
        private static Func<IEnumerable<ItemValue>, List<ItemValue>> refused;
        private static Func<int, bool, bool, int, string> outfit;

        private sealed class Wait { public EntityAlive Npc; public float Since; public bool Undressed; }
        private static readonly List<Wait> waiting = new List<Wait>();
        private static Dictionary<string, List<string[]>> uniforms;
        private static string uniformsOf;
        private static int given, mixed, built, late;

        /// <summary>The mod is there, its NPC part works, and SC's setting wants it.</summary>
        internal static bool On
        {
            get
            {
                if (!ScConfig.ClassicClothes) return false;
                if (!looked) Bind();
                try { return active != null && active(); }
                catch (Exception e) { ScLog.Once("classic-active", e); return false; }
            }
        }

        private static void Bind()
        {
            looked = true;
            Type t = AccessTools.TypeByName("ClassicClothing.Npc");
            if (t == null) return;
            try
            {
                can = AccessTools.MethodDelegate<Func<EntityAlive, bool>>(Need(t, "Can"));
                ready = AccessTools.MethodDelegate<Func<EntityAlive, bool>>(Need(t, "Ready"));
                wear = AccessTools.MethodDelegate<Action<EntityAlive, IEnumerable<ItemValue>>>(Need(t, "Wear"));
                refused = AccessTools.MethodDelegate<Func<IEnumerable<ItemValue>, List<ItemValue>>>(Need(t, "Refused"));
                outfit = AccessTools.MethodDelegate<Func<int, bool, bool, int, string>>(Need(t, "Outfit"));
                active = AccessTools.MethodDelegate<Func<bool>>(AccessTools.PropertyGetter(t, "Active") ?? throw new MissingMethodException(t.Name, "Active"));
                ScLog.Out("Classic Clothing System found: SC's people can wear its garments (round CC1)");
            }
            catch (Exception e)
            {
                active = null;
                ScLog.Warn("this version of the Classic Clothing System does not fit SC (" + e.Message + ") - SC's people keep the game's armor");
            }
        }

        private static System.Reflection.MethodInfo Need(Type t, string name)
        {
            return AccessTools.Method(t, name) ?? throw new MissingMethodException(t.Name, name);
        }

        /// <summary>Per world: nobody waits, the uniforms are read again (its items).</summary>
        internal static void Reset()
        {
            waiting.Clear();
            wearable.Clear();
            pools.Clear();
            garments = null;
            mixed = 0;
            uniforms = null;
            given = built = late = 0;
        }

        // ------------------------------------------------------------------ the look ----

        /// <summary>This look is worn as garments: an outfit was given, and the mod is there.</summary>
        internal static bool Wears(Look look) { return look != null && look.Classic && On; }

        /// <summary>The first and the last place of the look that are worn now.</summary>
        internal static void Places(Look look, out int from, out int to)
        {
            bool c = Wears(look);
            from = c ? First : 0;
            to = c ? Look.Places : First;
        }

        /// <summary>The look's place for this armor (0 to 3, 4 to 13), or -1.</summary>
        internal static int PlaceOf(ItemClass ic)
        {
            ItemClassArmor a = ic as ItemClassArmor;
            if (a == null) return -1;
            int s = (int)a.EquipSlot;
            if (s >= 0 && s < First) return s;
            return s >= FirstSlot && s < FirstSlot + Count ? s - FirstSlot + First : -1;
        }

        /// <summary>
        /// An outfit for a look that has none yet (host): by the class's tier and side, the same for the same seed. False: the mod is not
        /// there, or its list has nothing (switched off there).
        /// </summary>
        internal static bool Give(Look look, string cls, bool raider, int seed)
        {
            if (look == null || look.Classic || !On) return false;
            try
            {
                int band = ScLoadout.TierCap(cls);
                string names = outfit(Mathf.Clamp(band, 0, 2) + 1, raider, look.Male, seed);
                if (string.IsNullOrEmpty(names)) return false;
                int lo, hi;
                ScConfig.GearQuality(band, out lo, out hi);
                var r = new System.Random(seed ^ 0x5CC1);
                bool mix = r.NextDouble() < ScConfig.ClassicMix;
                Put(look, mix ? Mix(Mathf.Clamp(band, 0, 2), raider, look.Male, r) : (IEnumerable<string>)names.Split(','), lo, hi, r);
                if (look.Classic && mix) mixed++;
                else if (mix) Put(look, names.Split(','), lo, hi, r);          // lists that name nothing in this game
                return look.Classic;
            }
            catch (Exception e) { ScLog.Once("classic-give", e); return false; }
        }

        private static void Put(Look look, IEnumerable<string> names, int lo, int hi, System.Random r)
        {
            for (int i = First; i < Look.Places; i++) { look.Gear[i] = ""; look.Quality[i] = 1; }
            foreach (string raw in names)
            {
                string n = (raw ?? "").Trim();
                ItemClass ic = n.Length > 0 ? ItemClass.GetItemClass(n, true) : null;
                int p = PlaceOf(ic);
                if (p < First || look.Gear[p].Length > 0) continue;
                look.Gear[p] = ic.GetItemName();
                look.Quality[p] = ScGearQuality.Cap(r.Next(lo, Math.Max(lo, hi) + 1), "garment");
                look.Classic = true;
            }
            if (look.Classic) given++;
        }

        /// <summary>
        /// The look of a body that is made now (ScLooks.ForEntity, host): given an outfit if it has none. A member's stored pieces for the
        /// game's four slots go into the pack (ScHanded), and the garments count as the member's own (ScInfluenceGear).
        /// </summary>
        internal static void OnBody(Look look, Entity e, string cls)
        {
            if (e == null || e.isEntityRemote) return;
            Record(look, cls, ScRegistry.Loaded ? ScRegistry.GetMember(e.entityId) : null);
        }

        /// <summary>
        /// The same for a record's own look before a body takes a copy of it (ScSpawn, ScRunners), and at each relink (ScLooks.Sync): an
        /// outfit on the copy alone would be another one at every visit. whose: the member with this look, if it is one's.
        /// </summary>
        internal static void Record(Look look, string cls, Member whose)
        {
            if (look == null || !ScCommunity.IsHost || !On) return;
            if (whose != null && !ReferenceEquals(whose.Look, look)) whose = null;
            bool fresh = !look.Classic && Give(look, cls, ScXnpc.IsRaiderClass(cls), Seed(look));
            if (whose == null || !look.Classic) return;
            int spare = ScHanded.SpareArmor(whose);          // each time: handed over while that mod was away
            if (fresh) ScInfluenceGear.OwnGarments(whose, look);
            if (fresh || spare > 0)
                ScLog.Out("classic clothes: " + whose.Name + " wears " + Names(look) + (spare > 0 ? "; " + spare + " piece(s) of the game's armor they were given go into their pack" : ""));
        }

        /// <summary>The same person gets the same outfit: by the face and the clothes they had.</summary>
        private static int Seed(Look look)
        {
            uint h = 2166136261;
            foreach (char c in look.Encode() + "|" + look.EncodeGear()) h = (h ^ c) * 16777619;
            return (int)(h & 0x7FFFFFFF);
        }

        // ------------------------------------------------------------------ mixed clothes ----

        private sealed class Pick { public string Item; public int Place, Tier; public bool Women; }
        private static readonly Dictionary<string, List<Pick>> pools = new Dictionary<string, List<Pick>>();
        private static List<KeyValuePair<string, int>> garments;

        // the places in the order they are put on: what comes first stays where two can't be worn together
        private const int Headgear = 4, Eyewear = 5, Face = 6, Jacket = 7, Chest = 8, Shirt = 9, Gloves = 10, Legs = 11, Pants = 12, Footwear = 13;
        private static readonly int[] Order = { Shirt, Pants, Footwear, Chest, Legs, Headgear, Jacket, Gloves, Face, Eyewear };

        /// <summary>
        /// Clothes put together piece by piece. Each place armor goes on is rolled for a piece of the tier's armor (ClassicArmorChance); where
        /// there is none, and at the other places, a piece of clothing: shirt, pants and shoes always, the rest by chance.
        /// </summary>
        private static List<string> Mix(int band, bool raider, bool male, System.Random r)
        {
            List<Pick> clothes = Pool(raider ? ScConfig.ClassicRaiderClothing : ScConfig.ClassicClothing, false);
            string[] tiers = (raider ? ScConfig.ClassicRaiderArmor : ScConfig.ClassicArmor).Split('|');
            List<Pick> armor = Pool(tiers[Math.Min(band, tiers.Length - 1)], true);
            var names = new List<string>();
            foreach (int place in Order)
            {
                bool hard = IsArmorPlace(place) && r.NextDouble() < ScConfig.ClassicArmorChance[band];
                bool soft = r.NextDouble() < Often(place, raider);
                string n = hard ? One(armor, place, band, male, r) : null;
                if (n == null && soft) n = One(clothes, place, band, male, r);
                if (n != null && !names.Exists(o => Hides(o, n) || Hides(n, o))) names.Add(n);
            }
            return Fitting(names);
        }

        /// <summary>With a on, b would not be seen (a jacket over chest armor, a hood over a hat): such a pair is not put together.</summary>
        private static bool Hides(string a, string b)
        {
            DynamicProperties pa = Traits(a), pb = Traits(b);
            int place = PlaceOf(ItemClass.GetItemClass(b, true));
            if (pa == null || place < First || Array.IndexOf(pa.GetString("Hides").Replace(" ", "").Split(','), SlotNames[place - First]) < 0) return false;
            // a vest goes over the jacket, and a thin one is seen under an open one
            return !(place == Chest && pb != null && (pb.GetBool("OverJacket") && !pa.GetBool("NothingOver") || pb.GetBool("UnderJacket") && pa.GetBool("OpenFront")));
        }

        private static readonly string[] SlotNames = { "Headgear", "Eyewear", "Face", "Jacket", "ChestArmor", "Shirt", "Gloves", "LegArmor", "Pants", "Footwear" };

        private static DynamicProperties Traits(string item)
        {
            ItemClass ic = ItemClass.GetItemClass(item, true);
            DynamicProperties p;
            return ic != null && ic.Properties.Classes.TryGetValue("ClassicClothing", out p) ? p : null;
        }

        private static bool IsArmorPlace(int p) { return p == Headgear || p == Chest || p == Gloves || p == Legs || p == Footwear; }

        /// <summary>How often a place without armor has clothing.</summary>
        private static double Often(int place, bool raider)
        {
            switch (place)
            {
                case Shirt: case Pants: case Footwear: return 1.0;
                case Jacket: return 0.45;
                case Headgear: return 0.5;
                case Gloves: return 0.3;
                case Face: return raider ? 0.5 : 0.12;
                case Eyewear: return raider ? 0.25 : 0.2;
                default: return 0.0;
            }
        }

        private static string One(List<Pick> pool, int place, int band, bool male, System.Random r)
        {
            var fit = new List<string>();
            foreach (Pick p in pool) if (p.Place == place && p.Tier <= band && !(p.Women && male)) fit.Add(p.Item);
            return fit.Count > 0 ? fit[r.Next(fit.Count)] : null;
        }

        /// <summary>
        /// A list of the settings, read once per world: names without "classic"; "*" everything at the places no armor goes on, "Iron*" what
        /// begins so (in an armor list only at the places armor goes on); "-X" not this one; "@2", "@3" from this tier on; "@women".
        /// </summary>
        private static List<Pick> Pool(string list, bool armor)
        {
            List<Pick> got;
            string key = (armor ? "a:" : "c:") + list;
            if (pools.TryGetValue(key, out got)) return got;
            if (garments == null)
            {
                garments = new List<KeyValuePair<string, int>>();
                foreach (ItemClass ic in ItemClass.list ?? new ItemClass[0])
                {
                    int p = PlaceOf(ic);
                    if (p >= First && ic.GetItemName().StartsWith(Prefix, StringComparison.Ordinal) && IsGarment(ScLooks.MakeItem(ic.GetItemName(), 1)))
                        garments.Add(new KeyValuePair<string, int>(ic.GetItemName(), p));
                }
            }
            got = new List<Pick>();
            foreach (string raw in (list ?? "").Split(','))
            {
                string[] at = raw.Trim().Split('@');
                string n = at[0].Trim();
                bool not = n.StartsWith("-", StringComparison.Ordinal);
                if (not) n = n.Substring(1);
                if (n.Length == 0) continue;
                int tier = 0;
                bool women = false;
                for (int i = 1; i < at.Length; i++)
                    if (at[i].Trim() == "women") women = true;
                    else if (int.TryParse(at[i], out tier)) tier--;
                bool open = n.EndsWith("*", StringComparison.Ordinal);
                string begin = Prefix + (open ? n.Substring(0, n.Length - 1) : n);
                foreach (KeyValuePair<string, int> g in garments)
                {
                    if (open ? !g.Key.StartsWith(begin, StringComparison.OrdinalIgnoreCase) : !g.Key.Equals(begin, StringComparison.OrdinalIgnoreCase)) continue;
                    if (open && !not && IsArmorPlace(g.Value) != armor) continue;
                    got.RemoveAll(p => p.Item == g.Key);         // the last word on a piece counts
                    if (!not) got.Add(new Pick { Item = g.Key, Place = g.Value, Tier = tier, Women = women });
                }
            }
            pools[key] = got;
            return got;
        }

        internal static string Names(Look look)
        {
            var sb = new StringBuilder();
            for (int i = First; i < Look.Places; i++)
                if (look.Gear[i].Length > 0) sb.Append(sb.Length > 0 ? ", " : "").Append(look.Gear[i].StartsWith(Prefix, StringComparison.Ordinal) ? look.Gear[i].Substring(Prefix.Length) : look.Gear[i]);
            return sb.Length > 0 ? sb.ToString() : "nothing";
        }

        // ------------------------------------------------------------------ uniforms ----

        /// <summary>ClassicUniforms, read once per world and text: a set's name to its pieces, each one of several.</summary>
        private static Dictionary<string, List<string[]>> Uniforms()
        {
            if (uniforms != null && uniformsOf == ScConfig.ClassicUniforms) return uniforms;
            uniformsOf = ScConfig.ClassicUniforms;
            uniforms = new Dictionary<string, List<string[]>>(StringComparer.OrdinalIgnoreCase);
            foreach (string part in (uniformsOf ?? "").Split(';'))
            {
                int c = part.IndexOf(':');
                if (c <= 0) continue;
                var pieces = new List<string[]>();
                bool whole = true;
                foreach (string p in part.Substring(c + 1).Split(','))
                {
                    var any = new List<string>();
                    foreach (string raw in p.Split('/'))
                    {
                        string n = raw.Trim();
                        if (n == "-") { any.Add(""); continue; }
                        ItemClass ic = n.Length == 0 ? null : ItemClass.GetItemClass(Prefix + n, true) ?? ItemClass.GetItemClass(n, true);
                        if (PlaceOf(ic) >= First) any.Add(ic.GetItemName());
                    }
                    if (any.Count > 0) pieces.Add(any.ToArray());
                    else whole = false;                      // an add-on that is not there
                }
                if (whole && pieces.Count > 0) uniforms[part.Substring(0, c).Trim()] = pieces;
            }
            return uniforms;
        }

        /// <summary>ClassicUniforms names this set, whether or not all its garments are in this game.</summary>
        internal static bool IsUniform(string set)
        {
            set = (set ?? "").Trim();
            foreach (string part in (ScConfig.ClassicUniforms ?? "").Split(';'))
            {
                int c = part.IndexOf(':');
                if (c > 0 && set.Length > 0 && string.Equals(part.Substring(0, c).Trim(), set, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>A set of the armor-set settings (ScArmorSets) that has a uniform whose garments are all in this game.</summary>
        internal static bool HasUniform(string set) { return On && Uniforms().ContainsKey((set ?? "").Trim()); }

        /// <summary>Puts a set's uniform on this look; false when there is none.</summary>
        internal static bool Uniform(Look look, string set, int quality)
        {
            List<string[]> pieces;
            if (look == null || !On || !Uniforms().TryGetValue((set ?? "").Trim(), out pieces)) return false;
            var r = new System.Random(ScCommunity.World != null ? ScCommunity.World.GetGameRandom().RandomRange(int.MaxValue) : 1);
            var names = new List<string>();
            foreach (string[] any in pieces) names.Add(any[r.Next(any.Length)]);
            look.Classic = false;
            Put(look, Fitting(names), quality, quality, r);
            return look.Classic;
        }

        /// <summary>Without those that can't be worn with one before them (glasses under a closed helmet).</summary>
        private static List<string> Fitting(List<string> names)
        {
            var values = new List<ItemValue>();
            foreach (string n in names) { ItemValue v = n.Length > 0 ? ScLooks.MakeItem(n, 1) : null; if (v != null) values.Add(v); }
            foreach (ItemValue no in refused(values)) values.Remove(no);
            return values.ConvertAll(v => v.ItemClass.GetItemName());
        }

        // ------------------------------------------------------------------ on the body ----

        private static readonly List<ItemValue> pieces = new List<ItemValue>();

        /// <summary>Makes the body wear exactly the look's garments. True when something changed; the body is built as soon as they are fitted.</summary>
        internal static bool Sync(EntityAlive npc, Look look)
        {
            try
            {
                if (npc == null || npc.equipment == null || !can(npc) || Same(npc, look)) return false;
                Dress(npc, look);
                Later(npc);
                return true;
            }
            catch (Exception e) { ScLog.Once("classic-sync", e); return false; }
        }

        /// <summary>Takes the garments off a body whose look is not worn as garments (any more). True when there were some.</summary>
        internal static bool Strip(EntityAlive npc)
        {
            if (npc == null || npc.equipment == null || wear == null || npc.equipment.GetSlotCount() < FirstSlot + Count) return false;
            bool any = false;
            for (int s = FirstSlot; s < FirstSlot + Count; s++) { ItemValue v = npc.equipment.GetSlotItem(s); any |= v != null && !v.IsEmpty(); }
            if (any) wear(npc, new ItemValue[0]);
            return any;
        }

        private static readonly Dictionary<string, bool> wearable = new Dictionary<string, bool>();

        /// <summary>The garment at this place, "" for one that can't be worn in this game now (its add-on is gone): the look keeps it.</summary>
        private static string At(Look look, int p)
        {
            string n = look.Gear[p];
            if (n.Length == 0) return n;
            bool ok;
            if (!wearable.TryGetValue(n, out ok)) wearable[n] = ok = PlaceOf(ItemClass.GetItemClass(n, true)) == p && IsGarment(ScLooks.MakeItem(n, 1));
            return ok ? n : "";
        }

        /// <summary>That mod takes this item as a garment (another mod's armor may use its slots).</summary>
        internal static bool IsGarment(ItemValue v) { return v != null && refused(new[] { v }).Count == 0; }

        /// <summary>Before the first build (ScLooks.StageGear): only put on.</summary>
        internal static void Stage(EntityAlive npc, Look look)
        {
            if (can(npc)) Dress(npc, look);
            else Later(npc).Undressed = true;               // its model is not far enough: from Update
        }

        private static void Dress(EntityAlive npc, Look look)
        {
            pieces.Clear();
            for (int p = First; p < Look.Places; p++)
            {
                ItemValue iv = At(look, p).Length > 0 ? ScLooks.WornItem(npc, p, look.Gear[p], look.Quality[p]) : null;
                if (iv != null) pieces.Add(iv);
            }
            wear(npc, pieces);
            pieces.Clear();
            SetResist(npc, look);
        }

        private static bool Same(EntityAlive npc, Look look)
        {
            if (npc.equipment.GetSlotCount() < FirstSlot + Count) return false;
            for (int s = 0; s < First; s++) { ItemValue v = npc.equipment.GetSlotItem(s); if (v != null && !v.IsEmpty()) return false; }
            for (int p = First; p < Look.Places; p++)
                if (!ScLooks.SameWorn(npc, p - First + FirstSlot, p, At(look, p), look.Quality[p])) return false;
            return true;
        }

        /// <summary>The body's clothes are fitted (or it has none of these): building it takes milliseconds. Asked every frame while it waits.</summary>
        internal static bool Ready(EntityAlive npc)
        {
            if (npc == null || !Wears(ScLooks.Get(npc))) return true;
            try { return ready(npc); }
            catch (Exception e) { ScLog.Once("classic-ready", e); return true; }
        }

        /// <summary>The body wears this look and its clothes are being fitted: worth waiting for.</summary>
        internal static bool Fitting(EntityAlive npc, Look look)
        {
            try { return npc != null && npc.equipment != null && !npc.IsDead() && can(npc) && !ScDress.IsBare(npc.emodel as EModelSdcsNpc) && Same(npc, look) && !Ready(npc); }
            catch (Exception e) { ScLog.Once("classic-fitting", e); return false; }
        }

        private static Wait Later(EntityAlive npc)
        {
            foreach (Wait w in waiting) if (ReferenceEquals(w.Npc, npc)) return w;
            var n = new Wait { Npc = npc, Since = Time.realtimeSinceStartup };
            waiting.Add(n);
            return n;
        }

        /// <summary>Every frame: the next body whose new clothes are fitted is built, one a frame.</summary>
        internal static void Update()
        {
            float now = Time.realtimeSinceStartup;
            bool done = false;
            for (int i = 0; i < waiting.Count; i++)
            {
                Wait w = waiting[i];
                try
                {
                    if (w.Npc == null || w.Npc.isUnloaded || w.Npc.IsMarkedForUnload() || w.Npc.IsDead()) { waiting.RemoveAt(i--); continue; }
                    if (w.Npc.emodel != null && w.Npc.emodel.IsRagdollActive) { w.Since = now; continue; }       // lying there: once they are up
                    if (w.Undressed && can(w.Npc))
                    {
                        w.Undressed = false;
                        Look look = ScLooks.Get(w.Npc);
                        if (Wears(look)) Dress(w.Npc, look);
                    }
                    if (ScDress.IsBare(w.Npc.emodel as EModelSdcsNpc)) { if (!w.Undressed) waiting.RemoveAt(i--); continue; }     // ScDress builds it
                    bool over = now - w.Since > FitWait;
                    if (!Ready(w.Npc) && !over || done) continue;
                    waiting.RemoveAt(i--);
                    if (over) late++;
                    built++;
                    done = true;
                    ScLooks.Rebuild(w.Npc);
                }
                catch (Exception e)
                {
                    ScLog.Once("classic-update", e);
                    if (waiting.Remove(w)) i--;
                }
            }
        }

        /// <summary>The live body shows this look's garments: a portrait can be taken from it.</summary>
        internal static bool Shows(EntityAlive npc, Look look)
        {
            if (npc == null || npc.equipment == null || npc.IsDead() || !can(npc) || ScDress.IsBare(npc.emodel as EModelSdcsNpc)) return false;
            foreach (Wait w in waiting) if (ReferenceEquals(w.Npc, npc)) return false;
            return Same(npc, look) && Ready(npc);
        }

        // ------------------------------------------------------------------ protection ----

        /// <summary>
        /// The bonus that makes them as sturdy as in the game's armor (ClassicResist by tier), less where better clothes would take the whole
        /// above ClassicResistMax. Host; the cvar travels with the body. Removed when the look is not worn as garments.
        /// </summary>
        internal static void SetResist(EntityAlive npc, Look look)
        {
            if (npc == null || npc.Buffs == null || npc.isEntityRemote) return;
            try
            {
                float had = npc.Buffs.GetCustomVar(ResistCvar);
                if (!Wears(look))
                {
                    if (had != 0f) npc.Buffs.SetCustomVar(ResistCvar, 0f);
                    return;
                }
                float scale = 1f + npc.Buffs.GetCustomVar(ScLoadout.ArmorResistCvar);
                float clothes = scale > 0.01f ? npc.equipment.GetTotalPhysicalArmorRating(null, null) / scale - had : 0f;
                int tier = Mathf.Clamp(ScLoadout.TierCap(ScCommunity.ClassName(npc)), 0, 2);
                float want = ScXnpc.IsSoldier(npc) ? Mathf.Max(0f, ScConfig.ClassicSoldierResist - clothes)      // uniforms nobody changes: one value for all
                                                   : Mathf.Clamp(ScConfig.ClassicResistMax - clothes, 0f, ScConfig.ClassicResist[tier]);
                want = Mathf.Round(want);
                if (want != had) npc.Buffs.SetCustomVar(ResistCvar, want);
            }
            catch (Exception e) { ScLog.Once("classic-resist", e); }
        }

        // ------------------------------------------------------------------ the panel ----

        /// <summary>The garment a new one can't be worn with, or null. at: the place the new one takes.</summary>
        internal static ItemClass Clash(Look look, int at, ItemValue garment)
        {
            for (int p = First; p < Look.Places; p++)
            {
                if (p == at || At(look, p).Length == 0) continue;
                ItemValue on = ScLooks.MakeItem(look.Gear[p], 1);
                if (on != null && refused(new[] { on, garment }).Count > 0) return on.ItemClass;
            }
            return null;
        }

        /// <summary>sc gear's line.</summary>
        internal static string Line()
        {
            if (!On) return "classic clothes: off (" + (!ScConfig.ClassicClothes ? "ClassicClothes false" : active == null ? "the Classic Clothing System is not there" : "its NPC part is not active") + ")";
            return "classic clothes: on, " + given + " outfit(s) given (" + mixed + " mixed), " + built + " body(ies) built after a change (" + late + " late), " + waiting.Count + " waiting; uniforms: "
                   + string.Join(", ", new List<string>(Uniforms().Keys).ToArray()) + "; protection +" + string.Join("/", Array.ConvertAll(ScConfig.ClassicResist, f => f.ToString("0.#", CultureInfo.InvariantCulture)))
                   + " up to " + ScConfig.ClassicResistMax.ToString("0.#", CultureInfo.InvariantCulture);
        }
    }
}
