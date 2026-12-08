using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round AE1: the area outline's floor tiles - every standable cell inside a box, found column by column over as many frames
    /// as it takes. A cell (x, y, z) with Y1 &lt;= y &lt;= Y2 is standable when the block under it is solid and it and the cell
    /// above it are not (ScPatientPose's Floor and Open rule: solid = not air and Block.IsCollideMovement; the block under and the
    /// cell above may lie outside the box; below 0 and above 255 count as not solid, so the world's bottom is no floor).
    /// Pure but for the two delegates it is given: loaded(x, z) - is the column's chunk there (an unloaded one is skipped; the
    /// periodic refresh picks it up later) - and solid(x, y, z), asked only after loaded said yes for that column (the game side,
    /// ScAreaFloor.GameWorld, keeps that column's chunk between the two). Each column is read once, bottom to top (SizeY + 2
    /// cells), so a step's cost is its cell count. At MaxTiles tiles it stops (Capped).
    /// No facility lookups: a box in, cells out (the roam and safe areas of rounds RA1 and SA1 can use it as it is).
    /// </summary>
    public sealed class ScAreaFloor
    {
        /// <summary>
        /// The most tiles drawn: 4 full storeys of a 64 x 64 box (4 vertices each: 65,536, so the mesh needs 32-bit indices).
        /// </summary>
        public const int MaxTiles = 16384;
        /// <summary>
        /// About this many cells read in one frame (whole columns: a step ends after the column that passes it): a box at the
        /// default caps (32 x 32 x 12: 1,024 columns of 14 cells) takes 4 frames, one at the largest settings (64 x 64 x 32) 34.
        /// </summary>
        public const int CellsPerFrame = 4096;

        private readonly Func<int, int, bool> loaded;
        private readonly Func<int, int, int, bool> solid;
        private readonly List<Vector3i> tiles = new List<Vector3i>(256);
        private FacBox box;
        private int column, columns;
        private readonly Stopwatch watch = new Stopwatch();

        public ScAreaFloor(Func<int, int, bool> loaded, Func<int, int, int, bool> solid)
        {
            this.loaded = loaded;
            this.solid = solid;
            Done = true;
        }

        /// <summary>The box being (or last) worked out.</summary>
        public FacBox Box { get { return box; } }
        /// <summary>
        /// The standable cells found so far (world block positions: the cell stood in, its floor is the block under it).
        /// </summary>
        public List<Vector3i> Tiles { get { return tiles; } }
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
        /// One column, bottom to top: a tile for each standable cell (until MaxTiles); the number of cells read.
        /// </summary>
        private int ScanColumn(int x, int z)
        {
            int y1 = box.Y1, y2 = box.Y2;
            bool below = Solid(x, y1 - 1, z), at = Solid(x, y1, z), above = Solid(x, y1 + 1, z);
            int read = 3;
            for (int y = y1; y <= y2; y++)
            {
                if (below && !at && !above)
                {
                    tiles.Add(new Vector3i(x, y, z));
                    if (tiles.Count >= MaxTiles) return read;
                }
                if (y == y2) break;
                below = at;
                at = above;
                above = Solid(x, y + 2, z);
                read++;
            }
            return read;
        }

        private bool Solid(int x, int y, int z)
        {
            return y >= ScFacilityArea.WorldMinY && y <= ScFacilityArea.WorldMaxY && solid(x, y, z);
        }

        /// <summary>The same cells in the same order (a refresh that found nothing new: the mesh is kept).</summary>
        public static bool Same(List<Vector3i> a, List<Vector3i> b)
        {
            if (a == null || b == null || a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
                if (!a[i].Equals(b[i])) return false;
            return true;
        }

        /// <summary>The whole box at once (the harness's form; the outline steps it over frames).</summary>
        public static List<Vector3i> Find(FacBox b, Func<int, int, bool> loaded, Func<int, int, int, bool> solid, out bool capped)
        {
            var f = new ScAreaFloor(loaded, solid);
            f.Start(b);
            while (!f.Step(int.MaxValue)) { }
            capped = f.Capped;
            return new List<Vector3i>(f.Tiles);
        }

        /// <summary>
        /// A mesh of vertexCount vertices needs 32-bit indices past 65,535 (Unity's 16-bit limit; 65,000 leaves a margin).
        /// </summary>
        public static bool NeedsUInt32(int vertexCount)
        {
            return vertexCount > 65000;
        }

        /// <summary>The game's side: the world's chunks, read directly (one chunk lookup per column). Main thread only.</summary>
        internal static class GameWorld
        {
            private static Chunk chunk;
            private static global::World world;

            internal static readonly Func<int, int, bool> Loaded = LoadedImpl;
            internal static readonly Func<int, int, int, bool> Solid = SolidImpl;

            private static bool LoadedImpl(int x, int z)
            {
                GameManager gm = GameManager.Instance;
                world = gm != null ? gm.World : null;
                chunk = world != null ? world.GetChunkFromWorldPos(x, z) as Chunk : null;
                return chunk != null;
            }

            private static bool SolidImpl(int x, int y, int z)
            {
                if (chunk == null) return false;
                BlockValue bv = chunk.GetBlock(global::World.toBlockXZ(x), y, global::World.toBlockXZ(z));
                if (bv.isair) return false;
                Block b = bv.Block;
                return b != null && b.IsCollideMovement;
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
