using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round LC3 (the user, 2026-12-22): the land claim takes a power wire and is the community's radio (the Radio Station block is
    /// retired). The claim - keystoneBlock, the Outpost Claim Block - is a composite block: its tile entity can't hold a wire, and a
    /// position holds one tile entity. So its power connection is a plain vanilla TileEntityPoweredBlock in the claim's own upper middle
    /// cell (CellOf: the claim's position + up): always a cell of the claim (3 x 2 x 1, turned round the vertical only) and always in the
    /// claim's own chunk. From there on everything is the game's: the power graph (PowerManager, which also runs for unloaded chunks), the
    /// wires, power.dat, the chunk's save, the copy a joined player gets with the chunk.
    ///  - Made on every machine a frame after a claim is placed or its chunk loads (TEFeatureSCCommunity.OnAdded, OnLoad), and by the
    ///    model when it shows (ScClaimLook); gone with the claim (OnRemove), the way BlockPowered.OnBlockRemoved lets one go.
    ///  - Its watts are RequiredPower on keystoneBlock (Config/blocks.xml).
    ///  - The wire tool looks for a BlockPowered at the cell the player looks at: Patches_ClaimPower points it at the connection from any
    ///    cell of the claim.
    ///  - A claim placed before its block was 3 x 2 x 1 (without this mod, or with its pre-releases 1 and 2) has no upper cell of its own.
    ///    It takes no wire (scClaimNoWire: remove it, place a new one in the same spot): a tile entity in a cell of somebody else's block
    ///    would be a trap.
    /// Who asks: Powered - the radio at home and at the outposts (ScRadio, ScOutposts, ScRadioSpeaker), starting a community
    /// (WhyNotPowered: ScMembership, ScActionsClaim) and the claim's look (ScClaimLook). Main thread.
    /// </summary>
    public static class ScClaimPower
    {
        /// <summary>No cell (Aim: the wire tool is not looking at a claim).</summary>
        internal static readonly Vector3i None = new Vector3i(0, int.MinValue, 0);

        /// <summary>The cell that holds the claim's power connection.</summary>
        public static Vector3i CellOf(Vector3i claim)
        {
            return new Vector3i(claim.x, claim.y + 1, claim.z);
        }

        /// <summary>A block that is a land claim of SC's (it carries TEFeatureSCCommunity: keystoneBlock, scOutpostFlag).</summary>
        public static bool IsClaim(Block b)
        {
            BlockCompositeTileEntity c = b as BlockCompositeTileEntity;
            return c != null && c.CompositeData != null && c.CompositeData.HasFeature<TEFeatureSCCommunity>();
        }

        /// <summary>Is this cell part of a land claim? claim: the claim's own position (the block the radial and the claim map know).</summary>
        public static bool ClaimAt(WorldBase w, Vector3i cell, out Vector3i claim)
        {
            claim = cell;
            if (w == null) return false;
            BlockValue bv = w.GetBlock(cell);
            if (bv.isair || !IsClaim(bv.Block)) return false;
            if (!bv.ischild) return true;
            if (bv.Block.multiBlockPos == null) return false;
            claim = bv.Block.multiBlockPos.GetParentPos(cell, bv);
            BlockValue parent = w.GetBlock(claim);
            return !parent.ischild && parent.type == bv.type;
        }

        /// <summary>The claim's power connection, or null (its chunk is not loaded, or it has none).</summary>
        public static TileEntityPoweredBlock At(WorldBase w, Vector3i claim)
        {
            return w != null ? w.GetTileEntity(CellOf(claim)) as TileEntityPoweredBlock : null;
        }

        /// <summary>
        /// The claim's power connection, made when it is missing (as the wire tool makes a powered block's). Null when its chunk is not
        /// loaded, or for a claim whose upper cell is not its own (see the summary).
        /// </summary>
        public static TileEntityPoweredBlock Ensure(World w, Vector3i claim)
        {
            try
            {
                TileEntityPoweredBlock te = At(w, claim);
                if (te != null || w == null) return te;
                Vector3i cell = CellOf(claim), of;
                Chunk ch = w.GetChunkFromWorldPos(cell) as Chunk;
                if (ch == null || !ClaimAt(w, cell, out of) || of != claim || ch.GetTileEntity(World.toBlock(cell)) != null) return null;
                te = new TileEntityPoweredBlock(ch);
                te.localChunkPos = World.toBlock(cell);
                te.InitializePowerData();                 // its node in the power graph (the server), its watts
                ch.AddTileEntity(te);
                if (ScConfig.Verbose) ScLog.Out("land claim at " + claim + ": power connection made at " + cell + ", " + te.RequiredPower + " W");
                return te;
            }
            catch (Exception e)
            {
                ScLog.Once("claim-power-ensure", e);
                return null;
            }
        }

        /// <summary>
        /// A claim was placed or its chunk loaded: its connection a frame later - then its cells stand and the chunk is in the world
        /// (a load runs inside the chunk's own loop over its tile entities).
        /// </summary>
        internal static void EnsureLater(Vector3i claim)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.World == null || !ThreadManager.IsMainThread()) return;
            gm.StartCoroutine(Later(gm.World, claim));
        }

        private static IEnumerator Later(World w, Vector3i claim)
        {
            yield return null;
            GameManager gm = GameManager.Instance;
            if (gm != null && ReferenceEquals(gm.World, w)) Ensure(w, claim);
        }

        /// <summary>
        /// The claim block is gone (picked up, destroyed, fallen): its connection goes as BlockPowered.OnBlockRemoved lets one go - a wire
        /// in hand that starts there, its node in the power graph (the server; its parent draws its wires again), its own wires.
        /// </summary>
        internal static void Remove(World w, Vector3i claim)
        {
            try
            {
                TileEntityPoweredBlock te = At(w, claim);
                if (te == null) return;
                Vector3i cell = CellOf(claim);
                if (!GameManager.IsDedicatedServer)
                {
                    EntityPlayerLocal p = w.GetPrimaryPlayer();
                    ItemAction[] acts = p != null && p.inventory != null && p.inventory.holdingItem != null ? p.inventory.holdingItem.Actions : null;
                    ItemActionConnectPower tool = acts != null && acts.Length > 1 ? acts[1] as ItemActionConnectPower : null;
                    if (tool != null) tool.CheckForWireRemoveNeeded(p, cell);
                }
                PowerItem item = IsServer ? te.GetPowerItem() : null;
                if (item != null && PowerManager.HasInstance)
                {
                    TileEntityPowered up = item.Parent != null ? item.Parent.TileEntity : null;
                    PowerManager.Instance.RemovePowerNode(item);
                    if (up != null)
                    {
                        up.CreateWireDataFromPowerItem();
                        up.SendWireData();                      // the joined players' copies
                        up.RemoveWires();
                        up.DrawWires();
                    }
                }
                te.RemoveWires();
                Chunk ch = te.GetChunk();
                if (ch != null) ch.RemoveTileEntityAt<TileEntityPowered>(w, World.toBlock(cell));
            }
            catch (Exception e)
            {
                ScLog.Once("claim-power-remove", e);
            }
        }

        private static bool IsServer
        {
            get
            {
                ConnectionManager cm = SingletonMonoBehaviour<ConnectionManager>.Instance;
                return cm != null && cm.IsServer;
            }
        }

        /// <summary>
        /// Does this claim have power? The server asks the power graph, so the answer holds with the claim's chunk unloaded; a joined
        /// player's machine asks its copy of the connection (false out of view - what the community needs from afar is the mirror's:
        /// ScMirror "radio").
        /// </summary>
        public static bool Powered(Vector3i claim)
        {
            try
            {
                if (IsServer)
                {
                    if (!PowerManager.HasInstance) return false;
                    PowerItem item = PowerManager.Instance.GetPowerItemByWorldPos(CellOf(claim));
                    return item != null && item.IsPowered;
                }
                GameManager gm = GameManager.Instance;
                TileEntityPoweredBlock te = At(gm != null ? gm.World : null, claim);
                return te != null && te.IsPowered;
            }
            catch (Exception e)
            {
                ScLog.Once("claim-power-ask", e);
                return false;
            }
        }

        /// <summary>
        /// Why a community can't start at this claim: it has no power (StartNeedsPower, the user's rule); null when it can. A claim that
        /// takes no wire yet is told how to.
        /// </summary>
        internal static string WhyNotPowered(Vector3i claim)
        {
            if (!ScConfig.StartNeedsPower || Powered(claim)) return null;
            return Ensure(ScCommunity.World, claim) == null && ScZone.IsLoaded(claim) ? "scClaimNoWire" : "scStartNoPower";
        }

        /// <summary>
        /// What to tell a player about a claim that takes no wire: remove it and place a new one (a home carries on in the same spot) - but never
        /// at an outpost, which is lost with its claim (ScOutposts.OnClaimDestroyed); it reports in over the home's radio.
        /// </summary>
        internal static string NoWireKey(Vector3i claim, EntityPlayer player)
        {
            using (ScGates.ScopeOfPlayer(player)) return ScOutposts.AtClaim(claim) != null ? "scClaimNoWireOutpost" : "scClaimNoWire";
        }

        /// <summary>The claims that are the radios of the community in scope: its home and its held outposts' (their claim's position).</summary>
        internal static void Stations(List<Vector3i> into)
        {
            if (ScZone.HasHome) into.Add(ScZone.Home);
            foreach (Outpost o in ScRegistry.Outposts) if (o.Holding && !into.Contains(o.Flag)) into.Add(o.Flag);
        }

        /// <summary>Is this position a radio of the community in scope (its home's claim or a held outpost's)?</summary>
        internal static bool IsStation(Vector3i claim)
        {
            return (ScZone.HasHome && ScZone.Home == claim) || ScOutposts.AtClaim(claim) != null;
        }

        // ------------------------------------------------------------------ the wire tool (Patches_ClaimPower) ----

        /// <summary>
        /// The wire tool is about to look: when the player looks at any cell of a claim, the cell they look at becomes the claim's
        /// connection for the tool's own code (its label, the wire's start and end, the messages it sends). Returns the cell it was, for
        /// AimBack; None: not a claim, nothing changed.
        /// </summary>
        internal static Vector3i Aim(ItemActionData data)
        {
            WorldRayHitInfo hit = HitOf(data);
            Vector3i claim, of;
            if (hit == null || !hit.bHitValid || !ClaimAt(data.invData.world, hit.hit.blockPos, out claim)) return None;
            // a claim of one cell (see the summary): the look stays on the claim, so a click reaches ForTool, which says why
            Vector3i cell = CellOf(claim);
            if (!ClaimAt(data.invData.world, cell, out of) || of != claim) return None;
            Vector3i was = hit.hit.blockPos;
            hit.hit.blockPos = cell;
            return was;
        }

        internal static void AimBack(ItemActionData data, Vector3i was)
        {
            if (was == None) return;
            WorldRayHitInfo hit = HitOf(data);
            if (hit != null) hit.hit.blockPos = was;
        }

        internal static WorldRayHitInfo HitOf(ItemActionData data)
        {
            EntityPlayerLocal p = data != null && data.invData != null ? data.invData.holdingEntity as EntityPlayerLocal : null;
            return p != null ? p.HitInfo : null;
        }

        /// <summary>The claim's connection for the wire tool (a click on it); a claim that takes no wire says why (once a click).</summary>
        internal static TileEntityPoweredBlock ForTool(Vector3i claim, EntityAlive holder)
        {
            TileEntityPoweredBlock te = Ensure(GameManager.Instance.World, claim);
            EntityPlayerLocal p = holder as EntityPlayerLocal;
            if (te == null && p != null) ScCommunity.TellKey(p, NoWireKey(claim, p), "ui_denied");
            return te;
        }
    }
}
