using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round KS1, decision 68: "Repair into a working stove" on the vanilla stoves, gas ranges and wall ovens (POI and _Player;
    /// StoveRepairMap names them and the SC stove each becomes - the same model, so the same rotation). The wood-burning stove
    /// is not in the map: no command.
    ///  - The radial (Patches_Kitchen K5): Check first on a plain block (a tap is harmless), behind Search on a loot one, then the
    ///    repair - or, when it cannot be done here, an entry that says why (the radial shows enabled entries only, so a "grayed"
    ///    entry is its own command with its own label): not your land, take everything out first, search it first.
    ///  - The press (this machine): the cost (StoveRepairCost) out of the player's own bag and toolbelt; short, nothing is taken
    ///    and the line names what is missing. Then stove.repair; refused, the items come back.
    ///  - The server (stove.repair): the block is still that stove, the player stands near it and may place a block there
    ///    (World.CanPlaceBlockAt: land claims and trader areas), nobody has it open, its storage is empty (and was searched or is
    ///    a player's, StoveRepairNeedsSearch), and the items sent cover the cost. Then SetBlockRPC to the SC stove with the old
    ///    rotation; its workstation counts as player placed (vanilla's Take works in your land claim, as for a placed one).
    /// No save key: the block itself is the record.
    /// </summary>
    public static class ScStoveRepair
    {
        public const string CmdInfo = "scstoveinfo", CmdRepair = "scstoverepair", CmdHere = "scstoverepairhere",
                            CmdEmpty = "scstoverepairempty", CmdSearch = "scstoverepairsearch";

        public const string Op = "stove.repair";

        /// <summary>How far (blocks, from the stove's center) the player may stand when the server does the repair.</summary>
        public const float Reach = 6f;

        public static bool IsCommand(string cmd)
        {
            return cmd == CmdInfo || cmd == CmdRepair || cmd == CmdHere || cmd == CmdEmpty || cmd == CmdSearch;
        }

        /// <summary>Does this block value get the repair radial (a parent of a mapped vanilla stove, with the repair on)?</summary>
        public static bool IsRepairable(BlockValue bv)
        {
            return !bv.ischild && ScKitchen.RepairTarget(bv) != null;
        }

        // ------------------------------------------------------------------ the rule (pure) ----

        public enum Why { Ok = 0, Here = 1, Empty = 2, Search = 3 }

        /// <summary>
        /// Pure: may it be repaired now? Where the player cannot place a block: never. A stove with storage: empty first, and (when
        /// needsSearch) searched or a player's - an unsearched POI oven has not rolled its loot yet, so "empty" there is not empty.
        /// </summary>
        public static Why Decide(bool canPlace, bool hasStorage, bool empty, bool searchedOrOwned, bool needsSearch)
        {
            if (!canPlace) return Why.Here;
            if (hasStorage && !empty) return Why.Empty;
            if (hasStorage && needsSearch && !searchedOrOwned) return Why.Search;
            return Why.Ok;
        }

        /// <summary>
        /// Pure: what the paid items lack against the cost, as (item, missing count); empty when they cover it. Names compare
        /// without case; an item paid twice in two stacks adds up.
        /// </summary>
        public static List<KeyValuePair<string, int>> Shortfall(IList<KeyValuePair<string, int>> cost, IList<KeyValuePair<string, int>> paid)
        {
            var have = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (paid != null)
                foreach (KeyValuePair<string, int> p in paid)
                {
                    if (string.IsNullOrEmpty(p.Key) || p.Value <= 0) continue;
                    int n;
                    have.TryGetValue(p.Key, out n);
                    have[p.Key] = n + p.Value;
                }
            var o = new List<KeyValuePair<string, int>>();
            if (cost == null) return o;
            var want = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var order = new List<string>();
            foreach (KeyValuePair<string, int> c in cost)
            {
                if (string.IsNullOrEmpty(c.Key) || c.Value <= 0) continue;
                int n;
                if (!want.TryGetValue(c.Key, out n)) order.Add(c.Key);
                want[c.Key] = n + c.Value;
            }
            foreach (string k in order)
            {
                int h;
                have.TryGetValue(k, out h);
                if (h < want[k]) o.Add(new KeyValuePair<string, int>(k, want[k] - h));
            }
            return o;
        }

        // ------------------------------------------------------------------ the world (any machine) ----

        private static TEFeatureStorage StorageAt(WorldBase world, Vector3i pos)
        {
            TileEntityComposite te = world != null ? world.GetTileEntity(pos) as TileEntityComposite : null;
            return te != null ? te.GetFeature<TEFeatureStorage>() : null;
        }

        /// <summary>
        /// This machine's view. The server (the host, single player) reads everything; a client's copy of a loot grid does not
        /// know whether it was searched, so a client never shows "search it first" - the server says it on the press.
        /// </summary>
        private static Why Check(WorldBase world, Vector3i pos, PersistentPlayerData ppd, bool server)
        {
            bool canPlace = world != null && ppd != null && world.CanPlaceBlockAt(pos, ppd);
            TEFeatureStorage st = StorageAt(world, pos);
            bool searched = st == null || !server || st.ItemGrid.Touched || st.ItemGrid.PlayerOwned;
            return Decide(canPlace, st != null, st == null || st.IsEmpty(), searched, ScConfig.StoveRepairNeedsSearch);
        }

        private static string Loc(string key) { return Localization.Get(key); }

        // ------------------------------------------------------------------ the radial (this machine) ----

        /// <summary>The commands: Check on a plain stove (plain), then the repair or the entry saying why not (only when this machine can ask the server).</summary>
        public static BlockActivationCommand[] Commands(WorldBase world, Vector3i pos, BlockValue bv, EntityAlive focusing, bool plain)
        {
            var list = new List<BlockActivationCommand>();
            if (plain) list.Add(new BlockActivationCommand(CmdInfo, "campfire", true));
            if (ScActionsWindow.CanRequest)
            {
                GameManager gm = GameManager.Instance;
                PersistentPlayerData ppd = gm != null ? gm.GetPersistentLocalPlayer() : null;
                switch (Check(world, pos, ppd, ScCommunity.IsHost))
                {
                    case Why.Here: list.Add(new BlockActivationCommand(CmdHere, "x", true)); break;
                    case Why.Empty: list.Add(new BlockActivationCommand(CmdEmpty, "x", true)); break;
                    case Why.Search: list.Add(new BlockActivationCommand(CmdSearch, "x", true)); break;
                    default: list.Add(new BlockActivationCommand(CmdRepair, "wrench", true)); break;
                }
            }
            return list.ToArray();
        }

        /// <summary>A plain stove's focus prompt (vanilla has none for decor): "Press [E] to check the Gas Range - hold [E] to repair it into a working stove".</summary>
        public static string PromptText(BlockValue bv)
        {
            return string.Format(Loc(ScActionsWindow.CanRequest ? "scStoveRepairPromptUp" : "scStoveRepairPrompt"), "{0}", ScFacilities.NameOf(bv));
        }

        /// <summary>The cost in words: "Forged Iron x5, Mechanical Parts x2, ..." (an item the game lacks is left out).</summary>
        public static string CostText()
        {
            var parts = new List<string>();
            foreach (KeyValuePair<string, int> e in ScFacilityKinds.ParseKit(ScConfig.StoveRepairCost))
                parts.Add(ItemName(e.Key) + " x" + e.Value.ToString(CultureInfo.InvariantCulture));
            return parts.Count > 0 ? string.Join(", ", parts.ToArray()) : Loc("scStoveRepairFree");
        }

        private static string ItemName(string item)
        {
            try
            {
                ItemClass ic = ItemClass.GetItemClass(item, true);
                string loc = ic != null ? ic.GetLocalizedItemName() : null;
                return string.IsNullOrEmpty(loc) ? item : loc;
            }
            catch (Exception) { return item; }
        }

        /// <summary>"Gas Range: repair it into a Gas Stove for Forged Iron x5, ... from your bag."</summary>
        public static string InfoText(BlockValue bv)
        {
            Block to = ScKitchen.RepairTarget(bv);
            string toName = to != null ? to.GetLocalizedBlockName() : "?";
            return string.Format(Loc("scStoveRepairInfo"), ScFacilities.NameOf(bv), toName, CostText());
        }

        /// <summary>A command picked (Patches_Kitchen K5, the parent's position and value).</summary>
        public static void Handle(string cmd, WorldBase world, Vector3i pos, BlockValue bv, EntityPlayerLocal player)
        {
            try
            {
                switch (cmd)
                {
                    case CmdInfo: ScCommunity.Tell(player, InfoText(bv), ""); return;
                    case CmdHere: ScCommunity.TellKey(player, "scStoveRepairNotHere", "ui_denied"); return;
                    case CmdEmpty: ScCommunity.TellKey(player, "scStoveRepairEmptyFirst", "ui_denied"); return;
                    case CmdSearch: ScCommunity.TellKey(player, "scStoveRepairSearchFirst", "ui_denied"); return;
                    case CmdRepair: Press(pos, bv, player); return;
                }
            }
            catch (Exception e)
            {
                ScLog.Once("stove-repair-handle", e);
            }
        }

        /// <summary>The press: the cost out of this machine's own bag and toolbelt, then stove.repair; refused, it comes back.</summary>
        private static void Press(Vector3i pos, BlockValue bv, EntityPlayerLocal lp)
        {
            if (lp == null) return;
            string refusal = ScActionsWindow.RequestRefusal();
            if (refusal != null) { ScCommunity.TellKey(lp, refusal, "ui_denied"); return; }
            var cost = new List<KeyValuePair<int, int>>();
            var missing = new List<string>();
            foreach (KeyValuePair<string, int> e in ScFacilityKinds.ParseKit(ScConfig.StoveRepairCost))
            {
                ItemValue iv = ItemClass.GetItem(e.Key, true);
                if (iv == null || iv.IsEmpty() || iv.ItemClass == null)
                {
                    ScLog.Once("stove-repair-cost-" + e.Key, "stove repair: no item named '" + e.Key + "' (StoveRepairCost) - left out of the cost");
                    continue;
                }
                int type = iv.type;
                int have = ScItemTx.CountLocal(lp, x => x != null && x.type == type);
                if (have < e.Value) missing.Add(ItemName(e.Key) + " x" + (e.Value - have).ToString(CultureInfo.InvariantCulture));
                cost.Add(new KeyValuePair<int, int>(type, e.Value));
            }
            if (missing.Count > 0)
            {
                ScCommunity.Tell(lp, string.Format(Loc("scStoveRepairMissing"), string.Join(", ", missing.ToArray())), "ui_denied");
                return;
            }
            var taken = new List<ItemStack>();
            foreach (KeyValuePair<int, int> c in cost)
            {
                int type = c.Key;
                int got = ScItemTx.TakeFromLocal(lp, x => x != null && x.type == type, c.Value, taken);
                if (got < c.Value)
                {
                    // modded or split oddly (vanilla's RemoveItems takes plain stacks only): everything back, and say what is short
                    ScItemTx.GiveToLocal(lp, taken);
                    ScCommunity.Tell(lp, string.Format(Loc("scStoveRepairMissing"), CostText()), "ui_denied");
                    return;
                }
            }
            string[] strs = ScItemTx.EncodeAll(taken);
            if (strs == null)
            {
                ScItemTx.GiveToLocal(lp, taken);
                ScCommunity.TellKey(lp, "scInternal", "ui_denied");
                return;
            }
            ScActions.Request(Op, new[] { pos.x, pos.y, pos.z, bv.type }, strs, r =>
            {
                if (!r.Ok) ScItemTx.GiveToLocal(lp, taken);
                ScCommunity.Tell(lp, ReplyText(r), r.Sound);
            });
        }

        /// <summary>The hint naming the stove a repair made (its block name; the reply's text is formatted on the player's machine).</summary>
        public const string HintTo = "to";

        /// <summary>
        /// Review fix minor 5: the server answers with keys only, like every other reply; the two that take a value are formatted
        /// here in this player's language - the cost (this machine's settings, as the press checked them) and the new stove's name
        /// (the hint's block, localized here).
        /// </summary>
        private static string ReplyText(ScActionReply r)
        {
            if (r.Message == "scStoveRepairMissing") return string.Format(Loc("scStoveRepairMissing"), CostText());
            if (r.Ok && r.Message == "scStoveRepaired")
            {
                string to = r.HintStr(HintTo, null);
                Block b = !string.IsNullOrEmpty(to) ? Block.GetBlockByName(to, true) : null;
                return string.Format(Loc("scStoveRepaired"), b != null ? ScFacilities.NameOf(b.ToBlockValue()) : to ?? "");
            }
            return r.Text;
        }

        // ------------------------------------------------------------------ the server ----

        /// <summary>stove.repair: ints x, y, z, the block type the player saw; strs the items paid (ScItemTx). Anyone (no community needed).</summary>
        [ScAction(Op, ScActionAccess.Anyone)]
        public static void Handle_Repair(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            if (!ScConfig.StoveRepair) { reply.Fail("scStoveRepairOff"); return; }
            GameManager gm = GameManager.Instance;
            World w = gm != null ? gm.World : null;
            Vector3i pos = args.Pos(0);
            int seen = args.Int(3, -1);
            if (w == null || w.GetChunkFromWorldPos(pos) == null) { reply.Fail("scStoveRepairGone"); return; }
            BlockValue bv = w.GetBlock(pos);
            pos = ScFacilities.ParentOf(w, pos, ref bv);
            Block target = ScKitchen.RepairTarget(bv);
            if (target == null || bv.ischild || (seen >= 0 && bv.type != seen)) { reply.Fail("scStoveRepairGone"); return; }
            if (sender == null || (sender.GetPosition() - pos.ToVector3Center()).sqrMagnitude > Reach * Reach) { reply.Fail("scStoveRepairFar"); return; }
            PersistentPlayerData ppd = gm.persistentPlayers != null ? gm.persistentPlayers.GetPlayerDataFromEntityID(sender.entityId) : null;
            if (ppd == null || !w.CanPlaceBlockAt(pos, ppd)) { reply.Fail("scStoveRepairNotHere"); return; }
            TileEntity te = w.GetTileEntity(pos);
            TEFeatureStorage st = StorageAt(w, pos);
            LockManager lm = LockManager.Instance;
            if (lm != null && ((te != null && lm.IsLockedServer(te)) || (st != null && lm.IsLockedServer(st)))) { reply.Fail("scStoveRepairInUse"); return; }
            switch (Check(w, pos, ppd, true))
            {
                case Why.Here: reply.Fail("scStoveRepairNotHere"); return;
                case Why.Empty: reply.Fail("scStoveRepairEmptyFirst"); return;
                case Why.Search: reply.Fail("scStoveRepairSearchFirst"); return;
            }
            // what was paid covers the cost (an item the game lacks is not asked for: the press left it out too)
            var cost = new List<KeyValuePair<string, int>>();
            foreach (KeyValuePair<string, int> e in ScFacilityKinds.ParseKit(ScConfig.StoveRepairCost))
                if (ItemClass.GetItemClass(e.Key, true) != null) cost.Add(e);
            var paid = new List<KeyValuePair<string, int>>();
            foreach (ItemStack s in ScItemTx.DecodeAll(args.Strs))
                if (s != null && !s.IsEmpty() && s.itemValue.ItemClass != null) paid.Add(new KeyValuePair<string, int>(s.itemValue.ItemClass.GetItemName(), s.count));
            if (Shortfall(cost, paid).Count > 0) { reply.Fail("scStoveRepairMissing"); return; }        // the player's machine adds the cost (ReplyText)

            string from = bv.Block.GetBlockName();
            BlockValue nv = target.ToBlockValue();
            nv.rotation = bv.rotation;
            w.SetBlockRPC(pos, nv);
            MarkPlayerPlaced(w, pos);
            ScLog.Out("kitchen: " + sender.PlayerDisplayName + " repaired " + from + " at " + pos + " into " + target.GetBlockName());
            reply.Done("scStoveRepaired", "").SetHint(HintTo, target.GetBlockName());                   // the player's machine names it (ReplyText)
        }

        /// <summary>The new stove's workstation counts as player placed (BlockWorkstation.PlaceBlock's flag: Take in your land claim); a frame later when it is not there yet.</summary>
        private static void MarkPlayerPlaced(World w, Vector3i pos)
        {
            if (Mark(w, pos)) return;
            GameManager gm = GameManager.Instance;
            if (gm != null) gm.StartCoroutine(MarkLater(w, pos));
        }

        private static bool Mark(World w, Vector3i pos)
        {
            TileEntityWorkstation te = w.GetTileEntity(pos) as TileEntityWorkstation;
            if (te == null) return false;
            if (!te.IsPlayerPlaced) te.IsPlayerPlaced = true;
            return true;
        }

        private static IEnumerator MarkLater(World w, Vector3i pos)
        {
            yield return null;
            try
            {
                GameManager gm = GameManager.Instance;
                if (gm != null && ReferenceEquals(gm.World, w) && !Mark(w, pos)) ScLog.Warn("kitchen: the repaired stove at " + pos + " has no workstation yet - vanilla's Take will not work on it");
            }
            catch (Exception e) { ScLog.Once("stove-repair-mark", e); }
        }
    }
}
