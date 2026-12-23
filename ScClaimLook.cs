using System;
using System.Collections;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round LC3: a land claim's model with and without power, on every machine that draws it. Without: the radio's display and meter,
    /// the lamp's bulb and the switch box's pilot light are dark. With: they glow, the lamp gives light and a quiet hum plays, as the
    /// retired Radio Station's did. The look itself is ScPoweredLook's (undone when the game pools the model).
    ///
    /// Added by the claim's feature when its model shows (TEFeatureSCCommunity.SetBlockEntityData). It looks at the claim's power
    /// connection twice a second (ScClaimPower: on a joined player's machine that is the copy the server keeps sent, so nothing of SC's own
    /// travels), makes a missing one, and gives it a place on the model: the game draws a wire from its tile entity's BlockTransform and
    /// to its cell's center, each plus its WireOffset, so the transform is a point in the middle of that cell and the offset leads from
    /// there to the insulators on the wall's top. On a dedicated server only that: TileEntityPowered.DrawWires gives up on all wires of a
    /// block while one it feeds has no place, and a trip wire works by its wire there.
    /// </summary>
    public sealed class ScClaimLook : MonoBehaviour
    {
        /// <summary>Where the wire ends on the model (between the two insulators; the model script's PLUG), in the model's own space.</summary>
        private static readonly Vector3 Plug = new Vector3(-0.105f, 1.984f, -0.432f);

        /// <summary>The lamp gives the light of the game's own desk lamp (a point light, 4 m, soft shadows), a little warmer.</summary>
        private static readonly ScLookSpec Spec = new ScLookSpec
        {
            Emission = true,
            Loop = "NeonSignLP",
            Glow = true,
            GlowColor = new Color(1f, 0.86f, 0.66f),
            GlowRange = 4f,
            GlowIntensity = 1f,
            GlowOffset = new Vector3(0.110f, 1.205f, -0.050f),
            GlowShadows = true
        };

        private const float Every = 0.5f;
        /// <summary>The lamp's light is off when the camera is farther away than this (the game's desk lamp: 30 m).</summary>
        private const float LightRange = 30f;

        private Vector3i claim;
        private bool has, shown, on;
        private float next;
        private Transform point;
        private TileEntityPoweredBlock wired;

        /// <summary>The model shows the claim at this position now.</summary>
        internal static void Show(Transform model, Vector3i claim)
        {
            if (model == null) return;
            ScClaimLook look = model.GetComponent<ScClaimLook>();
            if (look == null) look = model.gameObject.AddComponent<ScClaimLook>();
            look.Unwire();
            look.claim = claim;
            look.has = true;
            look.shown = false;
            look.next = 0f;
            look.Apply();
        }

        private void Update()
        {
            if (has && Time.unscaledTime >= next) Apply();
        }

        private void Apply()
        {
            next = Time.unscaledTime + Every;
            try
            {
                GameManager gm = GameManager.Instance;
                World w = gm != null ? gm.World : null;
                if (w == null) return;
                TileEntityPoweredBlock te = ScClaimPower.Ensure(w, claim);
                if (te != null && !ReferenceEquals(te, wired)) Wire(gm, te);
                if (GameManager.IsDedicatedServer) return;          // nobody looks
                bool now = te != null && te.IsPowered;
                ScPoweredLook look = GetComponent<ScPoweredLook>();
                if (look == null) look = gameObject.AddComponent<ScPoweredLook>();
                if (!shown || now != on)
                {
                    on = now;
                    shown = true;
                    look.Show(Spec, on);
                }
                // the player's own camera, as the game's lamps measure it (GameLightManager.CameraPos): Camera.main is not always theirs
                EntityPlayerLocal p = w.GetPrimaryPlayer();
                Transform cam = p != null ? p.cameraTransform : null;
                look.LightNear(cam == null || (cam.position - transform.position).sqrMagnitude < LightRange * LightRange);
            }
            catch (Exception e)
            {
                ScLog.Once("claim-look", e);
            }
        }

        // ------------------------------------------------------------------ the wire's end on the model ----

        private void Wire(GameManager gm, TileEntityPoweredBlock te)
        {
            Unwire();
            if (point == null)
            {
                point = new GameObject("ScPowerPoint").transform;
                point.SetParent(transform, false);
            }
            Vector3i cell = ScClaimPower.CellOf(claim);
            Vector3 center = new Vector3(cell.x + 0.5f, cell.y + 0.5f, cell.z + 0.5f) - Origin.position;
            point.position = center;
            // the fields, not the BlockTransform property: its setter turns the offset by the cell's own rotation, and an upper cell of
            // a block of many cells keeps the way to its parent in those bits
            te.blockTransform = point;
            te.WireOffset = transform.TransformPoint(Plug) - center;
            te.MarkWireDirty();
            wired = te;
            gm.StartCoroutine(DrawLater(te));
        }

        /// <summary>As BlockPowered: its own wires and the one that comes to it are drawn a moment after the model shows.</summary>
        private static IEnumerator DrawLater(TileEntityPoweredBlock te)
        {
            yield return new WaitForSeconds(0.5f);
            try
            {
                GameManager gm = GameManager.Instance;
                if (gm == null || gm.World == null || te.GetChunk() == null) yield break;
                te.DrawWires();
                TileEntityPowered from = ParentOf(gm.World, te);
                if (from != null) from.DrawWires();
            }
            catch (Exception e)
            {
                ScLog.Once("claim-wire-draw", e);
            }
        }

        /// <summary>
        /// The powered block the claim's wire comes from, when it is loaded. The server knows it from the power graph. A joined player's
        /// copy only knows its own children, so there the loaded blocks are asked which of them has the claim as a child.
        /// </summary>
        private static TileEntityPowered ParentOf(World w, TileEntityPoweredBlock te)
        {
            PowerItem item = te.GetPowerItem();
            if (item != null) return item.Parent != null ? item.Parent.TileEntity : null;
            Vector3i cell = te.ToWorldPos();
            foreach (Chunk ch in w.ChunkCache.GetChunkArrayCopySync())
            {
                if (ch == null) continue;
                var list = ch.GetTileEntities().list;
                for (int i = 0; i < list.Count; i++)
                {
                    TileEntityPowered p = list[i] as TileEntityPowered;
                    if (p != null && p.wireDataList.Contains(cell)) return p;
                }
            }
            return null;
        }

        private void Unwire()
        {
            if (wired != null && ReferenceEquals(wired.blockTransform, point)) wired.blockTransform = null;
            wired = null;
        }

        /// <summary>Pooled or destroyed: it is no claim's any more (ScPoweredLook puts its own part back).</summary>
        private void OnDisable()
        {
            has = shown = on = false;
            Unwire();
        }
    }
}
