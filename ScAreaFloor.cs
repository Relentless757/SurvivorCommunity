using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round AE1: the area outline's floor tiles - every standable cell inside a box, found column by column over as many frames
    /// as it takes. Each cell is one of three kinds (cell(x, y, z)): Open (no movement collision: air, a plant, grass, water),
    /// Blocks (it collides but is no floor: a model shape - a bed, a chair, a sofa, gym equipment, a range target, a rug - or,
    /// fix round 3, a thin piece - a fence, a railing, a pole, a ladder, an upright plate) or Floor (it collides and can be stood
    /// on: a cube, terrain, a slab, a plate laid flat, a ramp, stairs). A cell (x, y, z) with Y1 &lt;= y &lt;= Y2 is standable
    /// when the cell under it is Floor and it and the cell above it are Open (fix round 1, review M1: a model shape blocked a
    /// tile under it before too, but also counted as a floor, so tiles hovered on beds and chairs). The cell under and the cell
    /// above may lie outside the box; below 0 and above 255 count as Open, so the world's bottom is no floor.
    /// Each tile has a height (Heights, the same order): where its floor's top is, from the cell's bottom (top(x, y, z), asked
    /// once per tile: 0 on a full block, -0.5 on a bottom half slab, -0.4 to +0.4 on smoothed terrain).
    /// Pure but for the three delegates it is given: loaded(x, z) - is the column's chunk there (an unloaded one is skipped; the
    /// periodic refresh picks it up later) - and cell and top, asked only after loaded said yes for that column (the game side,
    /// ScAreaFloor.GameWorld, keeps that column's chunk between them). Each column is read once, bottom to top (SizeY + 2
    /// cells), so a step's cost is its cell count plus one top a tile. At MaxTiles tiles it stops (Capped).
    /// No facility lookups: a box in, cells out. Rounds RA1 and SA1: the roam and safe areas give it their own rule - the cell
    /// kinds (GameWorld.StandCell: air Open, ScCommunity.SolidFloor Floor, anything else Blocks, so a standable cell is exactly
    /// ScCommunity.Standable over SolidFloor) and keep(x, y, z), a last test of each standable cell (the stand range, and for
    /// the roam area the roof rule), so the tiles show the cells roaming and the safe pick can really use.
    /// </summary>
    public sealed class ScAreaFloor
    {
        /// <summary>
        /// The most tiles drawn: 4 full stories of a 64 x 64 box (4 vertices each: 65,536, so the mesh needs 32-bit indices).
        /// </summary>
        public const int MaxTiles = 16384;
        /// <summary>
        /// About this many cells read in one frame (whole columns: a step ends after the column that passes it): a box at the
        /// default caps (32 x 32 x 12: 1,024 columns of 14 cells) takes 4 frames, one at the largest settings (64 x 64 x 32) 34.
        /// </summary>
        public const int CellsPerFrame = 4096;
        /// <summary>
        /// A cell's kinds (cell(x, y, z)): no movement collision; collides but is no floor; collides and is a floor.
        /// </summary>
        public const int Open = 0, Blocks = 1, Floor = 2;
        /// <summary>
        /// Fix round 3 (review L-A): a shape narrower than this across (x or z) is no floor (Thin). Under half a block, with a
        /// margin: the half-wide pieces (quarter blocks, eighth cubes, half plates laid flat, logs) are 0.5 exactly, and float
        /// rounding of the rotated bounds can land a hair under it; fences, railings, poles, ladders and upright plates are 0.2
        /// (BlockShapeNew's least box).
        /// </summary>
        public const float ThinWidth = 0.45f;
        /// <summary>
        /// Round RA1 (AE1's LOW-1, road paint): a narrow shape is Thin only when it is also taller than this - road paint's center
        /// lines and parking stall lines (BlockShapeNew's least box, 0.2 tall) are floors again; fences, railings, poles,
        /// ladders and upright plates (about 0.8 tall and more) stay thin.
        /// </summary>
        public const float ThinHeight = 0.3f;

        private readonly Func<int, int, bool> loaded;
        private readonly Func<int, int, int, int> cell;
        private readonly Func<int, int, int, float> top;
        private readonly Func<int, int, int, bool> keep;
        private readonly List<Vector3i> tiles = new List<Vector3i>(256);
        private readonly List<float> heights = new List<float>(256);
        private FacBox box;
        private int column, columns;
        private readonly Stopwatch watch = new Stopwatch();

        /// <summary>top may be null: every tile at its cell's bottom (height 0).</summary>
        public ScAreaFloor(Func<int, int, bool> loaded, Func<int, int, int, int> cell, Func<int, int, int, float> top)
            : this(loaded, cell, top, null)
        {
        }

        /// <summary>
        /// Rounds RA1 and SA1: keep (may be null: every standable cell) is asked once per standable cell, after its kinds.
        /// </summary>
        public ScAreaFloor(Func<int, int, bool> loaded, Func<int, int, int, int> cell, Func<int, int, int, float> top, Func<int, int, int, bool> keep)
        {
            this.loaded = loaded;
            this.cell = cell;
            this.top = top;
            this.keep = keep;
            Done = true;
        }

        /// <summary>The box being (or last) worked out.</summary>
        public FacBox Box { get { return box; } }
        /// <summary>
        /// The standable cells found so far (world block positions: the cell stood in, its floor is the block under it).
        /// </summary>
        public List<Vector3i> Tiles { get { return tiles; } }
        /// <summary>
        /// Each tile's floor top, from its cell's bottom (Tiles' order): 0 on a full block, -1 to 0 on a lower shape, -0.4 to
        /// +0.4 on terrain.
        /// </summary>
        public List<float> Heights { get { return heights; } }
        public bool Done { get; private set; }
        public bool Capped { get; private set; }
        public int Cells { get; private set; }
        public int Frames { get; private set; }
        public int SkippedColumns { get; private set; }
        /// <summary>Time spent in Step for this box, and the longest single Step (milliseconds).</summary>
        public double Ms { get { return watch.Elapsed.TotalMilliseconds; } }
        public double WorstMs { get; private set; }

        /// <summary>Starts over on b (the old tiles are forgotten).</summary>
        public void Start(FacBox b)
        {
            box = b;
            tiles.Clear();
            heights.Clear();
            column = 0;
            columns = Math.Max(0, b.SizeX) * Math.Max(0, b.SizeZ);
            Done = columns == 0;
            Capped = false;
            Cells = 0;
            Frames = 0;
            SkippedColumns = 0;
            WorstMs = 0;
            watch.Reset();
        }

        /// <summary>Works on for about budget cells (at least one column); true once the box is done.</summary>
        public bool Step(int budget)
        {
            if (Done) return true;
            long before = watch.ElapsedTicks;
            watch.Start();
            Frames++;
            int read = 0;
            int sizeZ = box.SizeZ;
            while (column < columns && read < Math.Max(1, budget))
            {
                int x = box.X1 + column / sizeZ, z = box.Z1 + column % sizeZ;
                column++;
                if (!loaded(x, z)) { SkippedColumns++; continue; }
                read += ScanColumn(x, z);
                if (tiles.Count >= MaxTiles) { Capped = true; break; }
            }
            Cells += read;
            if (column >= columns || Capped) Done = true;
            watch.Stop();
            double ms = (watch.ElapsedTicks - before) * 1000.0 / Stopwatch.Frequency;
            if (ms > WorstMs) WorstMs = ms;
            return Done;
        }

        /// <summary>
        /// One column, bottom to top: a tile for each standable cell (until MaxTiles), with its height; the number of cells read.
        /// </summary>
        private int ScanColumn(int x, int z)
        {
            int y1 = box.Y1, y2 = box.Y2;
            int below = Kind(x, y1 - 1, z), at = Kind(x, y1, z), above = Kind(x, y1 + 1, z);
            int read = 3;
            for (int y = y1; y <= y2; y++)
            {
                if (below == Floor && at == Open && above == Open && (keep == null || keep(x, y, z)))
                {
                    tiles.Add(new Vector3i(x, y, z));
                    heights.Add(Height(x, y, z));
                    if (tiles.Count >= MaxTiles) return read;
                }
                if (y == y2) break;
                below = at;
                at = above;
                above = Kind(x, y + 2, z);
                read++;
            }
            return read;
        }

        private int Kind(int x, int y, int z)
        {
            return y >= ScFacilityArea.WorldMinY && y <= ScFacilityArea.WorldMaxY ? cell(x, y, z) : Open;
        }

        /// <summary>The floor's top for the standable cell (x, y, z), kept within -1 (the floor's own bottom) and +0.5.</summary>
        private float Height(int x, int y, int z)
        {
            if (top == null) return 0f;
            float h = top(x, y, z);
            if (float.IsNaN(h)) return 0f;
            if (h < -1f) return -1f;
            return h > 0.5f ? 0.5f : h;
        }

        /// <summary>
        /// The same cells at the same heights in the same order (a refresh that found nothing new: the mesh is kept).
        /// </summary>
        public static bool Same(List<Vector3i> a, List<float> ha, List<Vector3i> b, List<float> hb)
        {
            if (a == null || b == null || ha == null || hb == null || a.Count != b.Count || ha.Count != a.Count || hb.Count != b.Count)
                return false;
            for (int i = 0; i < a.Count; i++)
                if (!a[i].Equals(b[i]) || ha[i] != hb[i]) return false;
            return true;
        }

        /// <summary>
        /// Fix round 1 (review N4): of cells (and their heights), the ones inside box, in order, into keptCells / keptHeights
        /// (cleared first); true when any was left out.
        /// </summary>
        public static bool Clip(FacBox box, List<Vector3i> cells, List<float> cellHeights, List<Vector3i> keptCells, List<float> keptHeights)
        {
            keptCells.Clear();
            keptHeights.Clear();
            for (int i = 0; i < cells.Count; i++)
            {
                Vector3i p = cells[i];
                if (p.x < box.X1 || p.x > box.X2 || p.y < box.Y1 || p.y > box.Y2 || p.z < box.Z1 || p.z > box.Z2) continue;
                keptCells.Add(p);
                keptHeights.Add(i < cellHeights.Count ? cellHeights[i] : 0f);
            }
            return keptCells.Count != cells.Count;
        }

        /// <summary>The whole box at once (the harness's form; the outline steps it over frames).</summary>
        public static List<Vector3i> Find(FacBox b, Func<int, int, bool> loaded, Func<int, int, int, int> cell, Func<int, int, int, float> top,
                                          out List<float> heights, out bool capped)
        {
            return Find(b, loaded, cell, top, null, out heights, out capped);
        }

        /// <summary>Rounds RA1 and SA1: Find with a keep test (the roam and safe rules; the safe pick's cells).</summary>
        public static List<Vector3i> Find(FacBox b, Func<int, int, bool> loaded, Func<int, int, int, int> cell, Func<int, int, int, float> top,
                                          Func<int, int, int, bool> keep, out List<float> heights, out bool capped)
        {
            var f = new ScAreaFloor(loaded, cell, top, keep);
            f.Start(b);
            while (!f.Step(int.MaxValue)) { }
            capped = f.Capped;
            heights = new List<float>(f.Heights);
            return new List<Vector3i>(f.Tiles);
        }

        /// <summary>
        /// Fix round 3 (review L-A): collision boxes (BlockShape.GetBounds, in the block's 0-1 space; several: their union)
        /// narrower than ThinWidth in x or z. None given: not thin (the floor as before). A box with no size (NaN: a
        /// BlockShapeNew whose mesh has only middle faces, as three of vanilla's window panes) counts as thin.
        /// Round RA1 (AE1's LOW-1): and taller than ThinHeight - a narrow piece lying flat (road paint) is a floor.
        /// </summary>
        public static bool Thin(UnityEngine.Bounds[] boxes)
        {
            if (boxes == null || boxes.Length == 0) return false;
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            float y0 = float.MaxValue, y1 = float.MinValue;
            for (int i = 0; i < boxes.Length; i++)
            {
                UnityEngine.Vector3 lo = boxes[i].min, hi = boxes[i].max;
                if (lo.x < x0) x0 = lo.x;
                if (hi.x > x1) x1 = hi.x;
                if (lo.z < z0) z0 = lo.z;
                if (hi.z > z1) z1 = hi.z;
                if (lo.y < y0) y0 = lo.y;
                if (hi.y > y1) y1 = hi.y;
            }
            // no box with a size (only NaN boxes: every test above was false, so no span was taken) - thin, as before RA1
            if (!(y1 >= y0)) return true;
            float w = x1 - x0 < z1 - z0 ? x1 - x0 : z1 - z0;
            return !(w >= ThinWidth) && y1 - y0 > ThinHeight;
        }

        /// <summary>
        /// A mesh of vertexCount vertices needs 32-bit indices past 65,535 (Unity's 16-bit limit; 65,000 leaves a margin).
        /// </summary>
        public static bool NeedsUInt32(int vertexCount)
        {
            return vertexCount > 65000;
        }

        /// <summary>
        /// The game's side: the world's chunks, read directly (one chunk lookup per column). Main thread only.
        /// A cell's kind: air, or a block without movement collision (Block.IsCollideMovement: plants, grass, water, cobwebs),
        /// is Open; a model shape (BlockShapeModelEntity, and so its DistantDeco subclasses: beds, chairs, sofas, tables,
        /// appliances, gym equipment, range targets, trees, and vanilla's one rug, which collides) Blocks - it still keeps a tile
        /// from the cell under it and from its own; so is a thin shape (Thin, fix round 3, review L-A: fences, railings, poles,
        /// ladders, bars, window frames, trims, upright plates); terrain and any other colliding shape is a Floor (a cube,
        /// BlockShapeNew's slabs, plates laid flat, ramps, stairs, counters). A multi-block model's other cells are its child
        /// blocks, of the same block and shape. A thin shape turned 45 degrees has wide bounds and still counts as a floor.
        /// A tile's height (fix round 1, review L3): on terrain (BlockShape.IsTerrain) vanilla's own decoration offset,
        /// World.GetTerrainOffset's formula on the chunk's densities (MarchingCubes.GetDecorationOffsetY of the cell's and the
        /// floor's density: -0.4 to +0.4, where vanilla sets grass and spawns); on any other shape the top of its collision box
        /// (BlockShape.GetBounds, the boxes Block.GetCollisionAABB collides with, in the block's 0-1 space) minus 1: 0 for a
        /// cube, -0.5 for a bottom half slab. BlockShapeNew's box is its face meshes' (the middle face left out), at least 0.2
        /// thick, so a thin plate's tile sits about 0.1 over it; a ramp's or stairs' tile sits at its top.
        /// </summary>
        internal static class GameWorld
        {
            private static Chunk chunk;
            private static global::World world;

            internal static readonly Func<int, int, bool> Loaded = LoadedImpl;
            internal static readonly Func<int, int, int, int> Cell = CellImpl;
            internal static readonly Func<int, int, int, float> Top = TopImpl;
            /// <summary>
            /// Rounds RA1 and SA1, the roam and safe kinds' cells: air Open, ScCommunity.SolidFloor Floor, anything else Blocks -
            /// so a standable cell is ScCommunity.Standable (two air cells) over SolidFloor (no plates, no ramps, no models).
            /// </summary>
            internal static readonly Func<int, int, int, int> StandCell = StandCellImpl;
            /// <summary>The safe kind's keep: Standable's range (y 2 to 250).</summary>
            internal static readonly Func<int, int, int, bool> StandRange = StandRangeImpl;
            /// <summary>The roam kind's keep: the range and no roof (ScBaseAreas.Roof on the chunk's height map).</summary>
            internal static readonly Func<int, int, int, bool> RoamKeep = RoamKeepImpl;

            private static bool LoadedImpl(int x, int z)
            {
                GameManager gm = GameManager.Instance;
                world = gm != null ? gm.World : null;
                chunk = world != null ? world.GetChunkFromWorldPos(x, z) as Chunk : null;
                return chunk != null;
            }

            private static int CellImpl(int x, int y, int z)
            {
                if (chunk == null) return Open;
                BlockValue bv = chunk.GetBlock(global::World.toBlockXZ(x), y, global::World.toBlockXZ(z));
                if (bv.isair) return Open;
                Block b = bv.Block;
                if (b == null || !b.IsCollideMovement) return Open;
                if (b.shape == null) return Floor;
                if (b.shape is BlockShapeModelEntity) return Blocks;
                if (b.shape.IsTerrain()) return Floor;
                return Thin(b.shape.GetBounds(bv)) ? Blocks : Floor;
            }

            private static int StandCellImpl(int x, int y, int z)
            {
                if (chunk == null) return Open;
                BlockValue bv = chunk.GetBlock(global::World.toBlockXZ(x), y, global::World.toBlockXZ(z));
                if (bv.isair) return Open;
                return ScCommunity.SolidFloor(bv) ? Floor : Blocks;
            }

            private static bool StandRangeImpl(int x, int y, int z)
            {
                return y >= ScBaseAreas.StandMinY && y <= ScBaseAreas.StandMaxY;
            }

            private static bool RoamKeepImpl(int x, int y, int z)
            {
                if (!StandRangeImpl(x, y, z)) return false;
                if (chunk == null) return true;
                int lx = global::World.toBlockXZ(x), lz = global::World.toBlockXZ(z);
                int columnTop = chunk.GetHeight(lx, lz);
                if (columnTop != y - 1) return true;
                Chunk c = chunk;
                return !ScBaseAreas.Roof(y, columnTop, yy => c.GetBlock(lx, yy, lz).isair);
            }

            /// <summary>The floor's top for the standable cell (x, y, z): the block at y - 1 is its floor.</summary>
            private static float TopImpl(int x, int y, int z)
            {
                if (chunk == null) return 0f;
                int lx = global::World.toBlockXZ(x), lz = global::World.toBlockXZ(z);
                BlockValue bv = chunk.GetBlock(lx, y - 1, lz);
                Block b = bv.Block;
                if (b == null || b.shape == null) return 0f;
                if (b.shape.IsTerrain()) return MarchingCubes.GetDecorationOffsetY(chunk.GetDensity(lx, y, lz), chunk.GetDensity(lx, y - 1, lz));
                UnityEngine.Bounds[] boxes = b.shape.GetBounds(bv);
                if (boxes == null || boxes.Length == 0) return 0f;
                float max = boxes[0].max.y;
                for (int i = 1; i < boxes.Length; i++)
                    if (boxes[i].max.y > max) max = boxes[i].max.y;
                return (max < 0f ? 0f : max > 1f ? 1f : max) - 1f;
            }

            /// <summary>No chunk kept past the scan (a world unloads its chunks).</summary>
            internal static void Forget()
            {
                chunk = null;
                world = null;
            }
        }
    }
}
