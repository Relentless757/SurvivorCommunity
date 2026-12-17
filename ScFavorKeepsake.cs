using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FV4 (2026-12-12; research favors_v2 DESIGN.md 3D, D26, D28, D29, D33): her keepsake.
    ///   the roll   ScFavorRoll.PickPoiAround (the clear's tiers, rings and exclusions, and no building another task
    ///              holds) around where she was met (Prospect.MetPos; an older prospect with none: around your home) -
    ///              "cleared" does not matter here (a fetch, not a clear: a cleared building is a quiet one to search).
    ///              The item: one of KeepsakeItems the game has that no other open keepsake of the community holds (any
    ///              of them when all are).
    ///   the box    once the favor is taken on, SC's own block scKeepsakeBox (no loot of its own) placed by the server
    ///              when the building's chunk is settled (Tick): beside one of its sleeper spawn points (a room a
    ///              player searches, never on the spawn point itself while another cell will do), roofed first - only
    ///              ever into air over a solid floor (ScCommunity.GoodPost), never over a block. Put back (the same
    ///              spot, or a new one when it is taken by a block now) while the favor is open and nobody holds the
    ///              item: a POI reset or a broken box. Taken away when the favor ends, or any box on the saved list
    ///              (Known: the FV4 review's A1) no open favor owns (Sweep); one left in a chunk that was not loaded
    ///              says "The box is empty." when searched and goes. Never placed or put back while the building
    ///              overlaps a player's land claim (the FV4 review's A2; the roll skips such a building too).
    ///   the take   "Search" on the box (keepsake.take, any player of her community within reach, the box standing
    ///              there): the item, tagged with her id (item metadata MetaKey), into the player's bag; found with her
    ///              at her leader's side counts as done together (ScVisit.OnFavorDone: FV3's +EscortBondBonus Bond when
    ///              she joins).
    ///   in hands   Prospect.KeepsakeTaken: someone holds it. Each machine's own player reports (keepsake.keeper):
    ///              carrying it (bag, toolbelt, or on the cursor) claims it - when nobody holds it, or once per pick-up
    ///              while someone else does (never back and forth); not carrying it for CarryGraceSeconds hands it
    ///              back - honored only from the player who holds it (KeepsakeBy, the platform id). A player who is
    ///              offline still holds it; an item put in a chest is in nobody's hands (its box comes back - the copy
    ///              left in the chest is worth nothing once she has hers). The server cannot see a client's bag: a
    ///              claim is taken on the client's word (refused only before any box was placed - no copy exists yet).
    ///   the marker a fetch_container marker on the box on the machine of a player inside the building's footprint who
    ///              has her quest, while the item is in the box.
    ///   the hand-over "I found this in your old place." (favor.keepsake): the item from the exact bag or toolbelt
    ///              slot that holds hers (TakeHers, the FV4 review's A3), the favor done, the join of the same row
    ///              (ScJoin).
    /// </summary>
    public static class ScFavorKeepsake
    {
        public const string BoxBlock = "scKeepsakeBox";
        /// <summary>Item metadata: the prospect id the keepsake belongs to.</summary>
        public const string MetaKey = "scKeepsake";
        /// <summary>Not carrying it this long (seconds) hands it back (the keeper's own machine reports it).</summary>
        public const float CarryGraceSeconds = 30f;
        /// <summary>A remote player's "Search" counts within this many meters of the box.</summary>
        private const float TakeReach = 8f;
        private const float AskEverySeconds = 5f;
        private const float RespotSeconds = 30f;

        private static readonly Vector3i[] Sides = { new Vector3i(1, 0, 0), new Vector3i(-1, 0, 0), new Vector3i(0, 0, 1), new Vector3i(0, 0, -1) };
        private static readonly List<Prospect> scratch = new List<Prospect>();
        private static readonly List<Vector3i> sweepScratch = new List<Vector3i>();
        private static readonly Dictionary<int, float> respotAt = new Dictionary<int, float>();
        private static bool scanned;
        private static int boxType = -1;
        private static int rolls, noBuilding, noItem, placed, putBack, respotted, taken, handed, swept, back;

        /// <summary>This machine's own player, per keepsake (prospect id): the keeper reports and the box
        /// marker.</summary>
        private sealed class Local
        {
            /// <summary>Claimed: this machine's claim was accepted and stands; Asked: a claim was sent while it has
            /// carried the item this time (one claim per pick-up while someone else holds it - never back and forth);
            /// ZeroSent: a hand-back was sent this session.</summary>
            public bool Claimed, Asked, ZeroSent;
            public float NotSince = -1f, NextAsk;
            public NavObject Marker;
            public Vector3i MarkerAt;
        }

        private static readonly Dictionary<int, Local> locals = new Dictionary<int, Local>();
        private static readonly List<int> localScratch = new List<int>();

        /// <summary>Game start: this session's state.</summary>
        public static void Reset()
        {
            respotAt.Clear();
            scanned = false;
            boxType = -1;
            rolls = noBuilding = noItem = placed = putBack = respotted = taken = handed = swept = back = 0;
            foreach (Local l in locals.Values) Unmark(l);
            locals.Clear();
        }

        internal static string Line()
        {
            return "keepsakes rolled " + rolls + " (no building " + noBuilding + ", no item " + noItem + "), boxes placed " + placed + ", put back "
                   + putBack + ", moved " + respotted + ", taken " + taken + ", handed over " + handed + ", swept " + swept + ", back in the box " + back;
        }

        // ------------------------------------------------------------------ the roll (server) ----

        /// <summary>
        /// ScFavorRoll.Roll's keepsake: a building of her tiers around where she was met (else your home) and an item.
        /// False with no building or no item here (the kind is skipped). how: the log's.
        /// </summary>
        internal static bool TryRoll(Prospect p, int tier, GameRandom rnd, System.Text.StringBuilder how)
        {
            Vector3i center = p.MetPos;
            string around = "where she was met";
            if (center == Vector3i.zero)
            {
                if (!ScZone.HasHome) { how.Append("keepsake: no place she was met and no home; "); noBuilding++; return false; }
                center = ScZone.Home;
                around = "your home (no place she was met on record)";
            }
            string item = PickItem(p, rnd);
            if (item == null) { how.Append("keepsake: none of KeepsakeItems is in this game; "); noItem++; return false; }
            int ring;
            float dist;
            PoiEntry e = ScFavorRoll.PickPoiAround(center, tier, false, "keepsake", how, out ring, out dist);
            if (e == null) { noBuilding++; return false; }
            p.Favour = FavourKind.Keepsake;
            p.PoiPos = e.Key;
            p.PoiName = e.Display ?? "";
            p.PoiWidth = e.Size.x;
            p.PoiDepth = e.Size.z;
            p.PoiTier = e.Tier;
            p.KeepsakeItem = item;
            rolls++;
            how.Append("keepsake: ").Append(item).Append(" in ").Append(e.Display).Append(" (tier ").Append(e.Tier).Append(", ")
               .Append(Mathf.RoundToInt(dist)).Append(" m from ").Append(around).Append(", the ").Append(ring).Append(" m ring)");
            return true;
        }

        /// <summary>An item of KeepsakeItems the game has, one no other open keepsake of the community in scope holds
        /// first.</summary>
        private static string PickItem(Prospect p, GameRandom rnd)
        {
            var have = new List<string>();
            foreach (string n in ScConfig.KeepsakeItems) if (ItemClass.GetItemClass(n) != null) have.Add(n);
            if (have.Count == 0) return null;
            var free = new List<string>(have);
            foreach (Prospect o in ScRegistry.Prospects.Values)
                if (o != p && o.Favour == FavourKind.Keepsake && !o.Done) free.Remove(o.KeepsakeItem);
            List<string> from = free.Count > 0 ? free : have;
            return from[rnd != null ? rnd.RandomRange(0, from.Count) : 0];
        }

        /// <summary>The item's name in this machine's language ("Faded Photograph"); the name itself when the game
        /// lacks it.</summary>
        public static string ItemName(string item)
        {
            if (string.IsNullOrEmpty(item)) return "";
            ItemClass ic = ItemClass.GetItemClass(item);
            string n = ic != null ? ic.GetLocalizedItemName() : null;
            return string.IsNullOrEmpty(n) ? item : n;
        }

        /// <summary>The item, tagged with her id (MetaKey) - this prospect's keepsake; null when the game lacks
        /// it.</summary>
        private static ItemStack MakeItem(Prospect p)
        {
            ItemClass ic = ItemClass.GetItemClass(p.KeepsakeItem);
            if (ic == null) return null;
            var iv = new ItemValue(ic.Id);
            iv.SetMetadata(MetaKey, p.Id);
            return new ItemStack(iv, 1);
        }

        /// <summary>Her keepsake: the item by name, untagged or tagged with her id.</summary>
        internal static bool IsHerItem(ItemValue iv, Prospect p)
        {
            try
            {
                if (iv == null || p == null || iv.IsEmpty() || iv.ItemClass == null) return false;
                if (!string.Equals(iv.ItemClass.Name, p.KeepsakeItem, StringComparison.Ordinal)) return false;
                int id;
                return !iv.TryGetMetadata(MetaKey, out id) || id == p.Id;
            }
            catch (Exception) { return false; }
        }

        /// <summary>This machine's player carries her keepsake: the bag, the toolbelt, or held on the cursor.</summary>
        internal static bool Carrying(EntityPlayerLocal lp, Prospect p)
        {
            if (lp == null || p == null || string.IsNullOrEmpty(p.KeepsakeItem)) return false;
            if (ScItemTx.CountLocal(lp, iv => IsHerItem(iv, p)) > 0) return true;
            try
            {
                XUiC_DragAndDropWindow dd = lp.PlayerUI != null && lp.PlayerUI.xui != null ? lp.PlayerUI.xui.DragAndDropWindow : null;
                ItemStack s = dd != null ? dd.CurrentStack : null;
                return s != null && !s.IsEmpty() && IsHerItem(s.itemValue, p);
            }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// The FV4 review's A3, the hand-over's take (this machine's own player): one of her keepsake out of the exact
        /// slot that holds it - a copy tagged with her id before an untagged one, the bag before the toolbelt (as
        /// Carrying reads them), slot order - through vanilla's own slot calls (ItemStackGrid.ChangeCount for the bag,
        /// Inventory.ChangeSlotCount for the toolbelt). Never XUiM_PlayerInventory.RemoveItems: it removes by item
        /// type, so a leftover copy tagged for another survivor in an earlier slot would go instead. removed: the exact
        /// stack that left. False when no slot holds hers (nothing left).
        /// </summary>
        internal static bool TakeHers(EntityPlayerLocal lp, Prospect p, List<ItemStack> removed)
        {
            if (lp == null || p == null || lp.bag == null || lp.inventory == null || removed == null) return false;
            try
            {
                ItemStackGrid bag = lp.bag.ItemGrid, belt = lp.inventory.ItemGrid;
                int best = -1, bestRank = int.MaxValue;
                bool bestBelt = false;
                for (int src = 0; src < 2; src++)
                {
                    ItemStackGrid g = src == 0 ? bag : belt;
                    for (int i = 0; i < g.Length; i++)
                    {
                        ItemStack s = g[i];
                        if (s == null || s.IsEmpty() || !IsHerItem(s.itemValue, p)) continue;
                        int id;
                        int rank = (s.itemValue.TryGetMetadata(MetaKey, out id) ? 0 : 2) + src;
                        if (rank < bestRank) { bestRank = rank; best = i; bestBelt = src == 1; }
                    }
                }
                if (best < 0) return false;
                ItemStack slot = bestBelt ? belt[best] : bag[best];
                var copy = new ItemStack(slot.itemValue.Clone(), 1);
                int left = -(bestBelt ? lp.inventory.ChangeSlotCount(best, -1) : bag.ChangeCount(best, -1));
                if (left <= 0) return false;
                removed.Add(copy);
                ScLog.Verbose("keepsake: " + p.KeepsakeItem + " taken from the " + (bestBelt ? "toolbelt" : "bag") + " slot " + best
                              + " for the hand-over (round FV4)");
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("fv4-take-hers", e);
                return false;
            }
        }

        // ------------------------------------------------------------------ the box (server) ----

        private static int BoxType()
        {
            if (boxType < 0)
            {
                Block b = Block.GetBlockByName(BoxBlock);
                boxType = b != null ? b.blockID : 0;
            }
            return boxType;
        }

        private static bool IsBox(BlockValue bv)
        {
            int t = BoxType();
            return t > 0 && bv.type == t;
        }

        private static Vector3 Center(Vector3i v) { return new Vector3(v.x + 0.5f, v.y, v.z + 0.5f); }

        /// <summary>
        /// The FV4 review's A1: every box spot SC placed, or read from a record, that it has not seen taken away yet,
        /// every community's (ScWorldState.KeepsakeBoxes, saved as [world] keepsakebox=): Sweep's list. Saved, so a box
        /// whose survivor left the records (died, left, turned hostile, joined) while its chunk was away still goes
        /// after a restart.
        /// </summary>
        private static List<Vector3i> Known { get { return ScRegistry.WorldState.KeepsakeBoxes; } }

        /// <summary>A spot on Sweep's list; true when it is new there (the caller saves).</summary>
        private static bool Remember(Vector3i spot)
        {
            List<Vector3i> k = Known;
            if (spot == Vector3i.zero || k.Contains(spot)) return false;
            k.Add(spot);
            return true;
        }

        /// <summary>A box spot that no longer belongs to her favor (rolled again, ended): taken away once its chunk is
        /// settled.</summary>
        internal static void Forget(Vector3i spot)
        {
            Remember(spot);
        }

        /// <summary>ScRegistry's [world] keepsakebox= line (none while the list is empty).</summary>
        internal static void WriteWorld(System.Text.StringBuilder sb, ScWorldState ws)
        {
            if (sb == null || ws == null || ws.KeepsakeBoxes.Count == 0) return;
            var line = new System.Text.StringBuilder();
            foreach (Vector3i v in ws.KeepsakeBoxes)
            {
                if (line.Length > 0) line.Append(';');
                line.Append(ScFavorFv4.Vec(v));
            }
            sb.AppendLine("keepsakebox=" + line);
        }

        /// <summary>ScRegistry's [world] keepsakebox= line read back.</summary>
        internal static void ParseWorld(ScWorldState ws, string val)
        {
            if (ws == null || string.IsNullOrEmpty(val)) return;
            foreach (string part in val.Split(';'))
            {
                Vector3i v;
                if (ScFavorFv4.TryVec(part, out v) && v != Vector3i.zero && !ws.KeepsakeBoxes.Contains(v)) ws.KeepsakeBoxes.Add(v);
            }
        }

        /// <summary>
        /// ScFavorFv4.Tick (server, the community in scope): each open keepsake's box kept in place while nobody holds
        /// the item; then the boxes no open favor owns taken away.
        /// </summary>
        internal static void Tick(World w)
        {
            if (!scanned)
            {
                // the records' boxes, every community's: Sweep knows them from the start (a favor that ended before
                // this session)
                scanned = true;
                bool added = false;
                foreach (CommunityState cs in ScCommunities.Array)
                    foreach (Prospect p in cs.Prospects.Values)
                        if (p.KeepsakeSpot != Vector3i.zero && Remember(p.KeepsakeSpot)) added = true;
                if (added) ScRegistry.SaveAtomic();
            }
            if (BoxType() <= 0)
            {
                ScLog.Once("fv4-nobox", "the block " + BoxBlock + " is not loaded (Config/blocks.xml) - no keepsake box can be placed (round FV4)");
                return;
            }
            scratch.Clear();
            // rounds FV4 and FV5 together (the merge review's S1): a keeper of another community now holds it for
            // nobody (ScMembership drops theirs as they go; this catches any other way out)
            foreach (Prospect p in ScRegistry.Prospects.Values) if (KeeperOutside(p)) scratch.Add(p);
            if (scratch.Count > 0)
            {
                for (int i = 0; i < scratch.Count; i++) DropKeeper(scratch[i], "is of another community now");
                ScRegistry.SaveAtomic();
                scratch.Clear();
            }
            foreach (Prospect p in ScRegistry.Prospects.Values)
                if (p.Favour == FavourKind.Keepsake && p.Started && !p.Done && !p.KeepsakeTaken) scratch.Add(p);
            for (int i = 0; i < scratch.Count; i++) Keep(w, scratch[i]);
            scratch.Clear();
            Sweep(w);
        }

        /// <summary>One open keepsake's box: there already - nothing; else placed (a first spot, or a new one when its
        /// old one is taken).</summary>
        private static void Keep(World w, Prospect p)
        {
            PrefabInstance pi = ScSecurity.PoiByKey(p.PoiPos);
            bool first = p.KeepsakeSpot == Vector3i.zero;
            // the FV4 review's A2, at spot time: never a box in a building that overlaps a player's land claim now (one
            // claimed after the roll) - nothing placed or put back there while it does
            if (ScSecurity.AnyClaimOverlaps(p.PoiPos, new Vector3i(Math.Max(1, p.PoiWidth), 1, Math.Max(1, p.PoiDepth))))
            {
                ScLog.Once("fv4-claimed-" + p.Id, p.Name + "'s keepsake: " + p.PoiName + " overlaps a player's land claim now - no box"
                           + " is placed there while it does (round FV4)");
                return;
            }
            if (first)
            {
                if (pi == null) return;
                Vector3 c = new Vector3(p.PoiPos.x + p.PoiWidth * 0.5f, p.PoiPos.y, p.PoiPos.z + p.PoiDepth * 0.5f);
                if (!ScRunners.Settled(w, c)) return;
                // the FV4 review: the first search is throttled as a new spot's is - a loaded building with no good
                // spot is not searched every second
                if (Throttled(p.Id)) return;
                Vector3i s;
                if (!FindBoxSpot(w, pi, Vector3i.zero, out s))
                {
                    ScLog.Once("fv4-nospot-" + p.Id, p.Name + "'s keepsake: no spot for the box in " + p.PoiName + " (round FV4)");
                    return;
                }
                p.KeepsakeSpot = s;
                ScRegistry.SaveAtomic();
            }
            Vector3i spot = p.KeepsakeSpot;
            if (!ScRunners.Settled(w, Center(spot))) return;
            BlockValue bv = w.GetBlock(spot);
            if (IsBox(bv))
            {
                if (Remember(spot)) ScRegistry.SaveAtomic();
                return;
            }
            string why = null;
            if (!bv.isair || !ScCommunity.GoodPost(w, spot, false, out why))
            {
                // a block in its place now (a reset of the building, a player's build) or no floor: a new spot, never
                // over a block - looked for at most every RespotSeconds (a building with no good spot left is not
                // searched every second)
                if (!bv.isair) why = "taken by " + (bv.Block != null ? bv.Block.GetBlockName() : "a block");
                if (Throttled(p.Id)) return;
                Vector3i s;
                if (pi == null || !FindBoxSpot(w, pi, spot, out s) || s == spot) return;
                ScLog.Out(p.Name + "'s keepsake box: the spot " + spot + " is " + why + " - now " + s + " (round FV4)");
                p.KeepsakeSpot = spot = s;
                respotted++;
                ScRegistry.SaveAtomic();
                if (!ScRunners.Settled(w, Center(spot))) return;
                bv = w.GetBlock(spot);
                if (!bv.isair || !ScCommunity.GoodPost(w, spot, false, out why)) return;
            }
            BlockValue box = Block.GetBlockValue(BoxBlock);
            if (box.isair) return;
            GameRandom rnd = w.GetGameRandom();
            box.rotation = (byte)(rnd != null ? rnd.RandomRange(0, 4) : 0);
            w.SetBlockRPC(spot, box);
            bool again = !first && Known.Contains(spot);
            if (Remember(spot)) ScRegistry.SaveAtomic();       // on Sweep's saved list before her record can go
            if (first) placed++;
            else putBack++;
            ScLog.Out(p.Name + "'s keepsake box " + (first ? "placed" : "put " + (again ? "back" : "in place")) + " at " + spot + " in " + p.PoiName
                      + " (" + p.KeepsakeItem + "; round FV4)");
        }

        /// <summary>
        /// A spot for the box in the building, only ever an air cell over a solid floor with room to stand at it
        /// (ScCommunity.GoodPost): beside one of its sleeper spawn points (a room a player searches; never a spawn
        /// point itself while another cell will do), uncramped first; then a spot of the ground-floor scan; then a
        /// spawn point itself - roofed before open, at random among equals. With none, ground in the footprint
        /// (ScRunners.WanderSpot) that passes the same test. avoid: a spot that will not do.
        /// </summary>
        internal static bool FindBoxSpot(World w, PrefabInstance pi, Vector3i avoid, out Vector3i spot)
        {
            int door, tight;
            return SearchSpot(w, pi, avoid, false, out spot, out door, out tight);
        }

        /// <summary>
        /// Round PT2: a spot a body is made at (the stranded soldier, a partner) - FindBoxSpot's search, every candidate also
        /// passing ScCommunity.BodyFits (not beside a door, room for a body there). door / tight: how many candidates were
        /// passed over for each (for the log).
        /// </summary>
        internal static bool FindBodySpot(World w, PrefabInstance pi, out Vector3i spot, out int door, out int tight)
        {
            return SearchSpot(w, pi, Vector3i.zero, true, out spot, out door, out tight);
        }

        /// <summary>Round PT2: for a log line - which kinds of spot FindBodySpot passed over, without counts (a once-per-reason
        /// line keeps one text): "" when none.</summary>
        internal static string PassedOver(int door, int tight)
        {
            if (door <= 0 && tight <= 0) return "";
            return " (spots " + (door > 0 && tight > 0 ? "beside a door and too tight for a body"
                                 : door > 0 ? "beside a door" : "too tight for a body") + " were passed over)";
        }

        private static bool SearchSpot(World w, PrefabInstance pi, Vector3i avoid, bool body, out Vector3i spot, out int door, out int tight)
        {
            spot = Vector3i.zero;
            door = tight = 0;
            if (w == null || pi == null) return false;
            Vector3i poi = pi.boundingBoxPosition, size = pi.boundingBoxSize;
            var center = new Vector3(poi.x + size.x * 0.5f, poi.y, poi.z + size.z * 0.5f);
            int fromSleepers;
            List<ScEnclavePeople.Spot> list = ScEnclavePeople.SpotsIn(w, pi, poi, size, center, 6, out fromSleepers);
            var spawn = new HashSet<Vector3i>();
            foreach (ScEnclavePeople.Spot s in list) if (s.Rank <= 1) spawn.Add(s.Pos);
            var best = new List<Vector3i>();
            int bestKey = int.MaxValue;
            string why;
            // round PT2: a body's spot - each cell's BodyFits once (a cell is offered again beside another spawn point)
            Dictionary<Vector3i, bool> fits = body ? new Dictionary<Vector3i, bool>() : null;
            int doors = 0, tights = 0;
            Func<Vector3i, bool> fitsBody = pos =>
            {
                if (fits == null) return true;
                bool ok;
                if (fits.TryGetValue(pos, out ok)) return ok;
                string bwhy;
                ok = ScCommunity.BodyFits(w, pos, out bwhy);
                fits[pos] = ok;
                if (!ok)
                {
                    if (bwhy == "door") doors++;
                    else tights++;
                }
                return ok;
            };
            Action<int, Vector3i> consider = (key, pos) =>
            {
                if (pos == avoid || key > bestKey) return;
                if (!ScEnclavePeople.InFootprint(poi, size, pos.x, pos.z) || pos.y < poi.y || pos.y >= poi.y + Math.Max(1, size.y)) return;
                if (!w.GetBlock(pos).isair || !ScCommunity.GoodPost(w, pos, false, out why)) return;
                if (!fitsBody(pos)) return;
                if (key < bestKey) { bestKey = key; best.Clear(); }
                if (!best.Contains(pos)) best.Add(pos);
            };
            foreach (ScEnclavePeople.Spot s in list)
            {
                int roof = s.Roofed ? 0 : 10;
                if (s.Rank <= 1)
                {
                    foreach (Vector3i d in Sides)
                    {
                        var nb = new Vector3i(s.Pos.x + d.x, s.Pos.y, s.Pos.z + d.z);
                        if (spawn.Contains(nb)) continue;
                        consider(roof + (ScCommunity.GoodPost(w, nb, true, out why) ? 0 : 1), nb);
                    }
                    consider(roof + 3, s.Pos);
                }
                else consider(roof + 2, s.Pos);
            }
            GameRandom rnd = w.GetGameRandom();
            if (best.Count > 0)
            {
                spot = best[rnd != null ? rnd.RandomRange(0, best.Count) : 0];
                door = doors;
                tight = tights;
                return true;
            }
            for (int i = 0; i < 4 && rnd != null; i++)
            {
                Vector3 g;
                if (!ScRunners.WanderSpot(w, rnd, poi, size, out g)) continue;
                Vector3i v = World.worldToBlockPos(g);
                if (v == avoid || !w.GetBlock(v).isair || !ScCommunity.GoodPost(w, v, false, out why)) continue;
                if (!fitsBody(v)) continue;
                spot = v;
                door = doors;
                tight = tights;
                return true;
            }
            door = doors;
            tight = tights;
            return false;
        }

        /// <summary>The open keepsake (any community's) whose box is at pos and whose item is in nobody's hands; null
        /// when none.</summary>
        private static Prospect OwnerAt(Vector3i pos)
        {
            foreach (CommunityState cs in ScCommunities.Array)
                foreach (Prospect p in cs.Prospects.Values)
                    if (p.Favour == FavourKind.Keepsake && p.Started && !p.Done && !p.KeepsakeTaken && p.KeepsakeSpot == pos) return p;
            return null;
        }

        /// <summary>The boxes on the saved list (Known) that no open favor owns now (ended, rolled again, her record
        /// gone, or its item in someone's hands): taken away once settled, and off the list.</summary>
        private static void Sweep(World w)
        {
            List<Vector3i> k = Known;
            if (k.Count == 0) return;
            sweepScratch.Clear();
            sweepScratch.AddRange(k);
            bool changed = false;
            foreach (Vector3i pos in sweepScratch)
            {
                if (OwnerAt(pos) != null) continue;
                if (!ScRunners.Settled(w, Center(pos))) continue;
                if (IsBox(w.GetBlock(pos)))
                {
                    w.SetBlockRPC(pos, BlockValue.Air);
                    swept++;
                    ScLog.Out("keepsake box at " + pos + " taken away - no open favor's item is in it now (round FV4)");
                }
                k.Remove(pos);
                changed = true;
            }
            sweepScratch.Clear();
            if (changed) ScRegistry.SaveAtomic();
        }

        /// <summary>At most one spot search per keepsake every RespotSeconds (the first and any new spot's).</summary>
        private static bool Throttled(int id)
        {
            float now = Time.time, last;
            if (respotAt.TryGetValue(id, out last) && now - last < RespotSeconds && now >= last) return true;
            respotAt[id] = now;
            return false;
        }

        // ------------------------------------------------------------------ a keeper who left (server) ----

        /// <summary>
        /// Rounds FV4 and FV5 together (the merge review's S1): the player who holds her keepsake (KeepsakeBy) is of
        /// another community than hers now - they left it, an admin's mode switch moved them out, or a disband handed
        /// her favor to another player's community. Nobody could hand it back then: their machine reports only its own
        /// community's keepsakes (LocalTick), and Keeper takes only the sender's own community's. False for a favor
        /// done, nobody holding it, or a key that cannot be told (none, or an entity id: a machine with no platform
        /// id).
        /// </summary>
        internal static bool KeeperOutside(Prospect p)
        {
            if (p == null || p.Favour != FavourKind.Keepsake || p.Done || !p.KeepsakeTaken) return false;
            string key = p.KeepsakeBy ?? "";
            if (key.Length == 0 || IsEntityKey(key)) return false;
            return ScPlayers.CommunityOfId(key) != p.CommunityId;
        }

        /// <summary>KeeperKey's fallback: "e" and the entity id (no platform id to tell a community by).</summary>
        private static bool IsEntityKey(string key)
        {
            if (key.Length < 2 || key[0] != 'e') return false;
            for (int i = 1; i < key.Length; i++) if (key[i] < '0' || key[i] > '9') return false;
            return true;
        }

        /// <summary>
        /// The merge review's S1: her keepsake is in nobody's hands now (its keeper is of another community, or is
        /// leaving hers: why), so her box comes back while her favor is taken on (Tick: Keep). Her community is told
        /// as at a hand-back when her favor is taken on now. The leaver's copy is worth nothing once she has hers.
        /// skip: a player not told (round FV6, FV4 and FV5's final check NIT-2: the keeper leaving the community now -
        /// ScMembership.ReleaseFavours runs before the membership map changes, so they are still on its list).
        /// </summary>
        internal static void DropKeeper(Prospect p, string why, EntityPlayer skip = null)
        {
            if (p == null || p.Favour != FavourKind.Keepsake || !p.KeepsakeTaken) return;
            string by = p.KeepsakeBy ?? "";
            p.KeepsakeTaken = false;
            p.KeepsakeBy = "";
            back++;
            ScLog.Out(p.Name + "'s keepsake (" + p.KeepsakeItem + ") is in nobody's hands now: " + (by.Length > 0 ? KeeperName(by) : "its keeper")
                      + " " + why + " - its box comes back while her favor is taken on (rounds FV4, FV5)");
            if (!p.Started || p.Done) return;
            using (ScRegistry.Use(p.CommunityId))
                ScPlayers.TellCommunityKeyExcept(skip, "scKeepsakeBack", "", p.Name ?? "", ItemName(p.KeepsakeItem), p.PoiName ?? "");
        }

        // ------------------------------------------------------------------ the ops (server) ----

        /// <summary>The keeper's key: the platform id, or the entity id where the platform gives none.</summary>
        internal static string KeeperKey(EntityPlayer p)
        {
            if (p == null) return "";
            string id = ScPlayers.IdOf(p);
            return !string.IsNullOrEmpty(id) ? id : "e" + p.entityId;
        }

        /// <summary>The keeper's name when they are online, else their key (the console).</summary>
        internal static string KeeperName(string key)
        {
            foreach (EntityPlayer pl in ScPlayers.All) if (pl != null && KeeperKey(pl) == key) return pl.PlayerDisplayName;
            return key + " (offline)";
        }

        /// <summary>
        /// keepsake.take x, y, z: "Search" on a keepsake box (BlockScKeepsakeBox). The open favor whose box it is: the
        /// item to the searcher (a remote player's in hint give), held by them now, the box gone, done together when
        /// she stands by her leader (ScVisit.OnFavorDone). A box no open favor owns goes ("The box is empty."); another
        /// community's stays.
        /// </summary>
        [ScAction("keepsake.take", ScActionAccess.Community)]
        private static void Take(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            World w = ScCommunity.World;
            Vector3i pos = args.Pos(0);
            if (w == null || sender == null) { reply.Fail(""); return; }
            if (!(sender is EntityPlayerLocal) && (Center(pos) - sender.position).sqrMagnitude > TakeReach * TakeReach) { reply.Fail(""); return; }
            // the FV4 review: only a box that stands there now is searched (never a spot whose box is gone - a late or
            // stray request)
            if (!IsBox(w.GetBlock(pos))) { reply.Fail(""); return; }
            Prospect p = null;
            foreach (CommunityState cs in ScCommunities.Array)
                foreach (Prospect o in cs.Prospects.Values)
                    if (o.Favour == FavourKind.Keepsake && o.Started && !o.Done && o.KeepsakeSpot == pos) { p = o; break; }
            if (p == null)
            {
                if (IsBox(w.GetBlock(pos))) w.SetBlockRPC(pos, BlockValue.Air);
                Known.Remove(pos);
                ScLog.Out("keepsake box at " + pos + " searched by " + sender.PlayerDisplayName + " - no open favor owns it: taken away (round FV4)");
                reply.Done("scKeepsakeBoxEmpty");
                return;
            }
            // another community's survivor's box: not theirs to take (it stays for her own community)
            if (ScCommunities.Count > 1 && ScPlayers.CommunityOf(sender) != p.CommunityId) { reply.Done("scKeepsakeBoxEmpty"); return; }
            using (ScRegistry.Use(p.CommunityId))
            {
                if (p.KeepsakeTaken)
                {
                    // someone holds the item already (a box left over): nothing in it
                    if (IsBox(w.GetBlock(pos))) w.SetBlockRPC(pos, BlockValue.Air);
                    reply.Done("scKeepsakeBoxEmpty");
                    return;
                }
                ItemStack stack = MakeItem(p);
                if (stack == null) { reply.Fail("scInternal"); return; }
                p.KeepsakeTaken = true;
                p.KeepsakeBy = KeeperKey(sender);
                if (IsBox(w.GetBlock(pos))) w.SetBlockRPC(pos, BlockValue.Air);
                Known.Remove(pos);
                taken++;
                try { ScVisit.OnFavorDone(p, ScCommunity.FindNpc(p.Id), sender); }       // found with her at her leader's side: together (D30)
                catch (Exception e) { ScLog.Once("fv4-together", e); }
                ScRegistry.SaveAtomic();
                var give = new List<ItemStack> { stack };
                EntityPlayerLocal lp = sender as EntityPlayerLocal;
                if (lp != null) ScItemTx.GiveToLocal(lp, give);
                else
                {
                    string hint = ScItemTx.StacksToHint(give);
                    if (hint != null) reply.SetHint(ScEncTalk.HintGive, hint);
                    else GameManager.Instance.ItemDropServer(stack, sender.GetDropPosition(), Vector3.zero, -1, 60f);
                }
                ScLog.Out(sender.PlayerDisplayName + " found " + p.Name + "'s keepsake (" + p.KeepsakeItem + ") at " + pos + " in " + p.PoiName
                          + (p.ClearedTogether ? " - together with her" : "") + " (round FV4)");
                reply.Done(string.Format(Localization.Get("scKeepsakeFound"), ItemName(p.KeepsakeItem), p.Name ?? ""));
            }
        }

        /// <summary>
        /// keepsake.keeper prospect, holds: a machine's own player carries her keepsake (1: they hold it now - its box
        /// goes) or has not for CarryGraceSeconds (0: honored only from the player who holds it - nobody does now, the
        /// box comes back).
        /// </summary>
        [ScAction("keepsake.keeper", ScActionAccess.Community)]
        private static void Keeper(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            Prospect p = ScRegistry.OwnProspect(args.Int(0, -1));
            if (p == null || p.Favour != FavourKind.Keepsake || !p.Started || p.Done || sender == null) { reply.Fail(""); return; }
            string key = KeeperKey(sender);
            if (args.Int(1, 0) != 0)
            {
                // the FV4 review: the server cannot see a client's bag, so a claim is taken on its word - but none
                // before her box was ever placed (no copy of her item can exist yet; a console-made one counts only
                // after that)
                if (p.KeepsakeSpot == Vector3i.zero) { reply.Fail(""); return; }
                if (!p.KeepsakeTaken || p.KeepsakeBy != key)
                {
                    bool was = p.KeepsakeTaken;
                    p.KeepsakeTaken = true;
                    p.KeepsakeBy = key;
                    ScRegistry.SaveAtomic();
                    ScLog.Out(sender.PlayerDisplayName + " carries " + p.Name + "'s keepsake (" + p.KeepsakeItem + ")"
                              + (was ? " - passed on" : " - its box goes") + " (round FV4)");
                }
                reply.Done();
                return;
            }
            if (p.KeepsakeTaken && p.KeepsakeBy == key)
            {
                p.KeepsakeTaken = false;
                p.KeepsakeBy = "";
                back++;
                ScRegistry.SaveAtomic();
                ScLog.Out(sender.PlayerDisplayName + " has not carried " + p.Name + "'s keepsake for " + CarryGraceSeconds + " s - in nobody's hands now, its box comes back (round FV4)");
                ScPlayers.TellCommunityKey("scKeepsakeBack", "", p.Name ?? "", ItemName(p.KeepsakeItem), p.PoiName ?? "");
            }
            reply.Done();
        }

        /// <summary>
        /// favor.keepsake npc; s: the item - "I found this in your old place.": her keepsake from the talker's own bag
        /// (taken on their machine, given back on any refusal), the favor done (never together here: that was the
        /// find's), the quest closed. The join is the same row's ScJoin.
        /// </summary>
        [ScAction("favor.keepsake", ScActionAccess.Community)]
        private static void Give(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            int npcId = args.Int(0, -1);
            Prospect p = ScRegistry.OwnProspect(npcId);
            bool silent;
            string why = ScFavorFv4.HandOverRefusal(sender, p, FavourKind.Keepsake, out silent);
            if (why != null) { reply.Fail(silent ? "" : why).SetHint(ScActionsMembers.HintRefund, 1); return; }
            if (!ScActionsMembers.FavourInReach(sender, npcId)) { reply.Fail("").SetHint(ScActionsMembers.HintRefund, 1); return; }
            List<ItemStack> stacks = ScItemTx.DecodeAll(args.Strs);
            if (stacks == null || stacks.Count != 1 || stacks[0] == null || stacks[0].count != 1 || !IsHerItem(stacks[0].itemValue, p))
            {
                reply.Fail("scKeepsakeNotCarried").SetHint(ScActionsMembers.HintRefund, 1);
                return;
            }
            try { ScFavours.MarkDone(ScCommunity.FindNpc(npcId), p, sender, false); }
            catch (Exception e) { ScLog.Once("fv4-keepsake-mark", e); }
            if (!p.Done) { reply.Fail("").SetHint(ScActionsMembers.HintRefund, 1); return; }
            try
            {
                handed++;
                ScRegistry.SaveAtomic();
                ScFavorFv4.CloseFavourFor(sender, p.Id, true, reply);
                ScLog.Out(p.Name + " has her keepsake back (" + p.KeepsakeItem + ", from " + sender.PlayerDisplayName + ")"
                          + (p.ClearedTogether ? " - found together" : "") + " (round FV4)");
            }
            catch (Exception e)
            {
                ScLog.Once("fv4-keepsake-after", e);
            }
            reply.Done();
        }

        // ------------------------------------------------------------------ every machine: its own player ----

        /// <summary>
        /// ScTicker (every machine, before the server's part): this machine's own player and the keepsakes of their
        /// community - the keeper reports (keepsake.keeper) and the box's marker; and their journal's stale FV4 quests
        /// (ScFavorFv4.SweepStale). Its own try.
        /// </summary>
        public static void LocalTick()
        {
            try
            {
                EntityPlayerLocal lp = ScCommunity.LocalPlayer;
                if (lp == null || lp.IsDead() || (!ScRegistry.Loaded && !ScRegistry.Mirrored))
                {
                    if (locals.Count > 0) { foreach (Local l in locals.Values) Unmark(l); locals.Clear(); }
                    return;
                }
                scratch.Clear();
                float now = Time.realtimeSinceStartup;
                if (ScCommunity.IsHost)
                {
                    using (ScRegistry.Use(lp))
                    {
                        foreach (Prospect p in ScRegistry.Prospects.Values) if (p.Favour == FavourKind.Keepsake && p.Started && !p.Done) scratch.Add(p);
                        ScFavorFv4.SweepStale(lp, now);      // a keepsake's or a debt's quest whose favor changed while this player was away
                    }
                }
                else
                {
                    foreach (Prospect p in ScRegistry.Prospects.Values) if (p.Favour == FavourKind.Keepsake && p.Started && !p.Done) scratch.Add(p);
                    ScFavorFv4.SweepStale(lp, now);
                }
                localScratch.Clear();
                for (int i = 0; i < scratch.Count; i++)
                {
                    Prospect p = scratch[i];
                    localScratch.Add(p.Id);
                    Local l;
                    if (!locals.TryGetValue(p.Id, out l)) locals[p.Id] = l = new Local();
                    Report(lp, p, l, now);
                    Mark(lp, p, l);
                }
                scratch.Clear();
                if (locals.Count > localScratch.Count)
                {
                    var gone = new List<int>();
                    foreach (var kv in locals) if (!localScratch.Contains(kv.Key)) gone.Add(kv.Key);
                    foreach (int id in gone) { Unmark(locals[id]); locals.Remove(id); }
                }
            }
            catch (Exception e)
            {
                ScLog.Once("fv4-localtick", e);
            }
        }

        /// <summary>
        /// The keeper reports: carrying it claims it - whenever nobody holds it, else once per pick-up (never back and
        /// forth between two copies); not carrying it for CarryGraceSeconds hands it back.
        /// </summary>
        private static void Report(EntityPlayerLocal lp, Prospect p, Local l, float now)
        {
            int pid = p.Id;
            if (Carrying(lp, p))
            {
                l.NotSince = -1f;
                // the FV4 review: a claim stands only while this player holds the item - another player's copy took
                // it over (the host sees who holds it; a client finds out once it is nobody's again)
                if (l.Claimed && ScCommunity.IsHost && p.KeepsakeTaken && p.KeepsakeBy != KeeperKey(lp)) l.Claimed = false;
                // claimed whenever nobody holds it (a claim that stood before does not stop that), else once while
                // carried
                if ((p.KeepsakeTaken && (l.Claimed || l.Asked)) || now < l.NextAsk) return;
                l.NextAsk = now + AskEverySeconds;
                l.Asked = true;
                ScActions.Request("keepsake.keeper", r => { Local x; if (r != null && r.Ok && locals.TryGetValue(pid, out x)) x.Claimed = true; }, pid, 1);
                return;
            }
            l.Asked = false;
            if (!p.KeepsakeTaken) { l.NotSince = -1f; l.Claimed = false; return; }
            if (l.NotSince < 0f) { l.NotSince = now; return; }
            // once claimed here, or once this session (a keeper from an earlier session): the server honors it from the
            // keeper only
            if (now - l.NotSince < CarryGraceSeconds || now < l.NextAsk || (!l.Claimed && l.ZeroSent)) return;
            l.NextAsk = now + AskEverySeconds;
            l.Claimed = false;
            l.ZeroSent = true;
            ScActions.Request("keepsake.keeper", (Action<ScActionReply>)null, pid, 0);
        }

        /// <summary>The box's marker on this machine: inside her building's footprint, with her quest, while the item
        /// is in the box.</summary>
        private static void Mark(EntityPlayerLocal lp, Prospect p, Local l)
        {
            bool want = !p.KeepsakeTaken && p.KeepsakeSpot != Vector3i.zero && Inside(lp.position, p) && ScQuests.FindFavour(lp, p.Id) != null;
            if (!want || (l.Marker != null && l.MarkerAt != p.KeepsakeSpot)) Unmark(l);
            if (!want || l.Marker != null) return;
            NavObjectManager nav = NavObjectManager.Instance;
            if (nav == null || NavObjectClass.GetNavObjectClass("fetch_container") == null) return;
            Vector3i s = p.KeepsakeSpot;
            l.Marker = nav.RegisterNavObject("fetch_container", new Vector3(s.x + 0.5f, s.y + 0.5f, s.z + 0.5f), "", false, -1, lp);
            l.MarkerAt = s;
        }

        private static void Unmark(Local l)
        {
            if (l == null || l.Marker == null) return;
            try
            {
                NavObjectManager nav = NavObjectManager.Instance;
                if (nav != null) nav.UnRegisterNavObject(l.Marker);
            }
            catch (Exception e) { ScLog.Once("fv4-unmark", e); }
            l.Marker = null;
        }

        /// <summary>Within her building's footprint (a block's margin), any height.</summary>
        private static bool Inside(Vector3 pos, Prospect p)
        {
            return pos.x >= p.PoiPos.x - 1 && pos.x <= p.PoiPos.x + Math.Max(1, p.PoiWidth) + 1
                   && pos.z >= p.PoiPos.z - 1 && pos.z <= p.PoiPos.z + Math.Max(1, p.PoiDepth) + 1;
        }

        // ------------------------------------------------------------------ the console ----

        /// <summary>sc favor keepsake &lt;id|name&gt; [place|break|lose]: her keepsake's state, the box now, the box
        /// broken, the item lost.</summary>
        internal static void Command(Prospect p, string sub, Action<string> output)
        {
            if (p.Favour != FavourKind.Keepsake) { output("[SC] " + p.Name + "'s favor is no keepsake (" + p.Favour + ") - sc favor " + p.Id + " roll keepsake"); return; }
            World w = ScCommunity.World;
            if (sub == "place")
            {
                if (!p.Started || p.Done || p.KeepsakeTaken) { output("[SC] no box while the favor is " + (p.Done ? "done" : !p.Started ? "not taken on" : "in someone's hands") + " (sc favor keepsake " + p.Id + " lose)"); return; }
                respotAt.Remove(p.Id);                 // the console's place searches now, whatever the throttle says
                if (w != null) Keep(w, p);
                output("[SC] " + (p.KeepsakeSpot != Vector3i.zero && w != null && IsBox(w.GetBlock(p.KeepsakeSpot)) ? "box at " + p.KeepsakeSpot : "no box yet - its building's chunks must be loaded (go there)"));
            }
            else if (sub == "break")
            {
                if (p.KeepsakeSpot == Vector3i.zero || w == null || !IsBox(w.GetBlock(p.KeepsakeSpot))) { output("[SC] no box to break here (not placed, or its chunk is not loaded)"); return; }
                w.SetBlockRPC(p.KeepsakeSpot, BlockValue.Air);
                output("[SC] the box at " + p.KeepsakeSpot + " is gone - it comes back within a second while the favor is open and nobody holds the item");
            }
            else if (sub == "lose")
            {
                p.KeepsakeTaken = false;
                p.KeepsakeBy = "";
                ScRegistry.SaveAtomic();
                output("[SC] " + p.Name + "'s keepsake is in nobody's hands now - its box comes back (a copy a player still carries claims it again)");
            }
            else if (sub.Length > 0) { output("[SC] usage: sc favor keepsake <id|name> [place|break|lose]"); return; }
            output("[SC] " + p.Id + " " + p.Name + ": " + ScFavorFv4.ConsoleText(p) + (p.Started ? " - taken on" : " - not taken on") + (p.Done ? " - DONE" : "")
                   + (p.MetPos != Vector3i.zero ? " | met at " + p.MetPos : " | no place she was met on record"));
        }
    }
}
