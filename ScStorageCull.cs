using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round LS1: SC's own linked storage window (ScStorage.OwnWindowGroup, Tools/generate_linked_storage_ui.py) draws only
    /// the rows near its view. The window has 360 vanilla item cells (40 rows of 9, 45 of 8 in AshfallUI's look) of about 25
    /// NGUI widgets each while 10 (7) rows show, and NGUI walks every enabled widget of a panel each frame
    /// (UIPanel.UpdateWidgets), clipped out or not, and refills a whole draw call when one of its widgets changes: with the
    /// window open the game fell from 110-140 FPS to 41 (empty) and 28 (233 stacks), almost all of it NGUI's LateUpdate.
    ///
    /// The switch: each cell's PARTS (the child views of its root rect: frame, icon, count, durability, lock, ...) are
    /// switched off (GameObject.SetActive(false)) while the cell's row is more than BufferRows away from the scroll view's
    /// clip region, and back on, each to its own XUiView.IsVisible, as the row comes near. The cell's ROOT is never touched:
    ///  - the grid's layout: XUiV_Grid's UIGrid has hideInactive (vanilla's default), so a switched-off root would close up
    ///    the rows (UIGrid.GetChildList skips it) - with the root on, rows never shift;
    ///  - the root's own visibility is XUi's: its visible binding (container_slots, matches_search: vanilla's search hides
    ///    what does not match and the matches close up) and AshfallUI's loot tabs (its GridFilter) set it, and
    ///    XUiC_ItemStackGrid.FindFirstEmptySlot (a controller entering the grid with an item) asks it (IsActiveInHierarchy);
    ///  - the root rect holds the cell's collider and is the gamepad's navigation target: a cell selected out of view is
    ///    scrolled to (XUiController.OnCursorSelected, MakeVisible) and its row comes on.
    /// A part keeps its XUiView state while it is off (XUiController.Update keeps updating a view whose IsVisible is set,
    /// whatever its GameObject), so a row that comes back on draws its current stack, lock, durability and search state;
    /// NGUI adds the re-enabled widgets to the panel (UIWidget.OnEnable) and fills them anew.
    ///
    /// The scroll range does not move: the window's scrollview counts the grid's widget, the cells' roots and a 3-tall
    /// "boundsTop" rect only (maxboundsdepth 2, generate_linked_storage_ui.py), never a part.
    ///
    /// When it runs: ScStorage.Pump (ScStoragePump.LateUpdate) calls Tick once a frame. It reads the cells' root visibility
    /// (360 managed reads) and the clip region's edges in the grid's space (two transforms), and switches parts only when
    /// the rows to keep on or the laid-out rows change. A binding that turns a part's view visible while its cell is off
    /// switches that part back on (XUiView.IsVisible's setter), so each frame one row's worth of switched-off cells is
    /// checked again (Sweep), and all of them two frames after the cells are rewritten.
    ///
    /// Not culled (every cell on): culling off (scl storage cull off), a view drawn by Grid Inventory or in vanilla's looting
    /// window, the window closed (on close every cell goes back on: the window is reused), the first SettleFrames frames
    /// after the window opens (its scroll view goes to the top then), and a grid laid out in a way this does not follow -
    /// AshfallUI's loot tabs order it themselves (UIGrid.Sorting.Custom) while a tab other than All is on.
    ///
    /// The search (round LS1 part 3): the filter of the window's search (XUiC_ItemStackGrid.MatchesFiltersFunc, a new
    /// delegate on every change, set by XUiC_LootWindow from ContainerStandardControls) is read here once a frame - no hook -
    /// and handed to the view (ScLinkedContainer.FilterChanged), which orders the matching stacks first; the window then goes
    /// to the top (OrderGen).
    /// </summary>
    public static class ScStorageCull
    {
        /// <summary>scl storage cull on|off: this game, this session (no config). On by default.</summary>
        internal static bool Enabled = true;
        /// <summary>Rows kept on above and below the rows the clip region shows (a wheel step, a frame's lag).</summary>
        internal const int BufferRows = 1;
        /// <summary>Frames after the window opens before rows are switched off: XUiV_ScrollView puts its view at the top in
        /// its first two (ResetPositionOnOpen).</summary>
        private const int SettleFrames = 2;

        private static XUi boundXui;
        private static XUiC_LootWindowGroup group;
        private static XUiC_LootContainer grid;
        private static ScLinkedContainer view;
        private static XUiC_ItemStack[] cells = new XUiC_ItemStack[0];
        /// <summary>The cell's parts are off (switched by this class).</summary>
        private static bool[] culled = new bool[0];
        /// <summary>The cell's root view is visible (as last read).</summary>
        private static bool[] shown = new bool[0];
        /// <summary>The cell's laid-out row, -1 for a hidden cell.</summary>
        private static int[] rowOf = new int[0];
        private static int rows, cols, culledCount;
        private static bool hideInactive, layoutRead, applied, broken;
        private static int onFirst, onLast = -1;
        private static int boundFrame, sweepAt, fullSweepFrame = -1;
        private static XUiC_ContainerStandardControls.MatchesFiltersDelegate filterSeen;
        private static int orderSeen;
        /// <summary>Parts a binding switched back on in a switched-off cell, switched off again since the view opened.</summary>
        private static int escapes;

        /// <summary>
        /// Once a frame (ScStorage.Pump): the open view in SC's own window - its search order, then its rows. Any other state
        /// lets the cells go (every one back on).
        /// </summary>
        internal static void Tick(ScLinkedContainer c)
        {
            XUiC_LootContainer g;
            try
            {
                g = Showing(c);
                if (g == null) { Release(); return; }
                if (!ReferenceEquals(g, grid) || !ReferenceEquals(c, view)) Bind(g, c);
                XUiC_ContainerStandardControls.MatchesFiltersDelegate f = g.MatchesFiltersFunc;
                if (!ReferenceEquals(f, filterSeen))
                {
                    filterSeen = f;
                    c.FilterChanged(f);
                }
                if (c.OrderGen != orderSeen)
                {
                    // the view put the matching stacks first (or back): the window shows the top of it
                    orderSeen = c.OrderGen;
                    if (g.scrollView != null) g.scrollView.ResetPosition();
                    fullSweepFrame = Time.frameCount + SettleFrames;   // the cells' bindings follow in their next update
                }
            }
            catch (Exception e)
            {
                // the view's state could not be read this frame: every cell on until it can
                ScLog.Once("storage-cull-view", e);
                try { RestoreAll(); } catch (Exception) { }
                return;
            }
            try
            {
                if (!Enabled || broken || !Cullable(g)) { RestoreAll(); return; }
                if (Time.frameCount - boundFrame < SettleFrames) return;
                bool layout = ReadLayout(g);
                int first, last;
                VisibleRows(g, out first, out last);
                if (layout || !applied || first != onFirst || last != onLast)
                {
                    Apply(first, last);
                    if (layout) fullSweepFrame = Time.frameCount + SettleFrames;
                    return;
                }
                if (fullSweepFrame >= 0 && Time.frameCount >= fullSweepFrame)
                {
                    fullSweepFrame = -1;
                    Sweep(cells.Length);
                }
                else Sweep(Math.Max(1, cols));
            }
            catch (Exception e)
            {
                // never leave a cell half drawn: every cell back on, and no culling for the rest of the session
                broken = true;
                ScLog.Once("storage-cull", e);
                try { RestoreAll(); } catch (Exception) { }
            }
        }

        /// <summary>The cells' grid of SC's own window while it shows this view, else null.</summary>
        private static XUiC_LootContainer Showing(ScLinkedContainer c)
        {
            if (c == null || !c.OwnWindow || c.GridDrawn || c.Closed) return null;
            EntityPlayerLocal p = ScCommunity.LocalPlayer;
            XUi xui = p != null && p.PlayerUI != null ? p.PlayerUI.xui : null;
            if (xui == null) return null;
            if (!ReferenceEquals(xui, boundXui) || group == null)
            {
                boundXui = xui;
                group = xui.FindWindowGroupByName(ScStorage.OwnWindowGroup) as XUiC_LootWindowGroup;
            }
            XUiC_LootWindowGroup lg = group;
            if (lg == null || lg.windowGroup == null || !lg.windowGroup.isShowing || !ReferenceEquals(lg.te, c)) return null;
            return lg.lootWindow != null ? lg.lootWindow.lootContainer : null;
        }

        /// <summary>A grid laid out as this class reads it: vanilla's UIGrid in rows from the top left, in the cells'
        /// order.</summary>
        private static bool Cullable(XUiC_LootContainer g)
        {
            XUiV_Grid v = g.grid;
            UIGrid u = v != null ? v.grid : null;
            if (u == null || v.UiTransform == null || g.scrollView == null || g.scrollView.panel == null) return false;
            // AshfallUI's loot tabs sort the grid themselves (its GridFilter: UIGrid.Sorting.Custom) until All puts it back
            return u.sorting == UIGrid.Sorting.None && u.arrangement == UIGrid.Arrangement.Horizontal
                   && u.pivot == UIWidget.Pivot.TopLeft && u.cellHeight > 0f;
        }

        private static void Bind(XUiC_LootContainer g, ScLinkedContainer c)
        {
            RestoreAll();
            grid = g;
            view = c;
            cells = g.GetItemStackControllers() ?? new XUiC_ItemStack[0];
            int n = cells.Length;
            culled = new bool[n];
            shown = new bool[n];
            rowOf = new int[n];
            culledCount = 0;
            rows = 0;
            cols = 0;
            layoutRead = false;
            applied = false;
            onFirst = 0;
            onLast = -1;
            boundFrame = Time.frameCount;
            sweepAt = 0;
            fullSweepFrame = -1;
            escapes = 0;
            filterSeen = null;
            orderSeen = c.OrderGen;
        }

        /// <summary>Every cell back on and the window let go (closed, another view, culling off for good).</summary>
        private static void Release()
        {
            if (grid == null && culledCount == 0) return;
            RestoreAll();
            grid = null;
            view = null;
            cells = new XUiC_ItemStack[0];
            culled = new bool[0];
            shown = new bool[0];
            rowOf = new int[0];
            filterSeen = null;
        }

        /// <summary>Every switched-off cell back on.</summary>
        private static void RestoreAll()
        {
            applied = false;
            if (culledCount == 0) return;
            for (int i = 0; i < cells.Length; i++) if (culled[i]) Switch(i, false);
            culledCount = 0;
        }

        /// <summary>Reads the cells' root visibility and the grid's line length; true when the laid-out rows changed.</summary>
        private static bool ReadLayout(XUiC_LootContainer g)
        {
            UIGrid u = g.grid.grid;
            int per = u.maxPerLine > 0 ? u.maxPerLine : Math.Max(1, cells.Length);
            bool hide = u.hideInactive;
            bool changed = !layoutRead || per != cols || hide != hideInactive;
            for (int i = 0; i < cells.Length; i++)
            {
                XUiView cv = cells[i] != null ? cells[i].ViewComponent : null;
                bool s = cv != null && cv.IsVisible;
                if (s != shown[i])
                {
                    shown[i] = s;
                    changed = true;
                }
            }
            if (!changed) return false;
            layoutRead = true;
            cols = per;
            hideInactive = hide;
            rows = LayRows(shown, cols, hide, rowOf);
            return true;
        }

        /// <summary>The rows to keep on from the scroll view's clip region, in the grid's space.</summary>
        private static void VisibleRows(XUiC_LootContainer g, out int first, out int last)
        {
            Vector3[] wc = g.scrollView.panel.worldCorners;           // bottom left, top left, top right, bottom right
            Transform t = g.grid.UiTransform;
            float top = t.InverseTransformPoint(wc[1]).y, bottom = t.InverseTransformPoint(wc[0]).y;
            RowRange(top, bottom, g.grid.grid.cellHeight, rows, BufferRows, out first, out last);
        }

        /// <summary>
        /// Each cell's laid-out row in a grid of _cols per row, as UIGrid.ResetPosition lays it out (horizontal, no sorting):
        /// with hideInactive the shown cells close up in their order and a hidden one has no row (-1); without it every cell
        /// keeps index / _cols (a hidden one still -1: its root is off, nothing of it is drawn). Returns the rows laid out.
        /// </summary>
        internal static int LayRows(bool[] _shown, int _cols, bool _hideInactive, int[] _rowOf)
        {
            int per = Math.Max(1, _cols);
            int n = _shown.Length, k = 0;
            for (int i = 0; i < n; i++)
            {
                if (!_shown[i]) { _rowOf[i] = -1; continue; }
                _rowOf[i] = (_hideInactive ? k : i) / per;
                k++;
            }
            int laid = _hideInactive ? k : n;
            return (laid + per - 1) / per;
        }

        /// <summary>
        /// The rows to keep on: those the clip region shows - row r spans -(r+1) * _cellH .. -r * _cellH from the grid's top
        /// (y up), as UIGrid lays it out from its top left - plus _buffer rows above and below, within 0 .. _rows - 1.
        /// _top and _bottom are the clip region's edges in the grid's space. No rows: 0 and -1 (none); a region that cannot
        /// be read (not above its bottom, not a number): every row.
        /// </summary>
        internal static void RowRange(float _top, float _bottom, float _cellH, int _rows, int _buffer,
                                      out int _first, out int _last)
        {
            _first = 0;
            _last = _rows - 1;
            if (_rows <= 0) { _last = -1; return; }
            if (!(_cellH > 0f) || !(_top > _bottom) || float.IsInfinity(_top) || float.IsInfinity(_bottom)) return;
            double a = Math.Max(-1e6, Math.Min(1e6, -_top / (double)_cellH));
            double b = Math.Max(-1e6, Math.Min(1e6, -_bottom / (double)_cellH));
            int f = (int)Math.Floor(a) - Math.Max(0, _buffer);
            int l = (int)Math.Ceiling(b) - 1 + Math.Max(0, _buffer);
            _first = Math.Max(0, Math.Min(_rows - 1, f));
            _last = Math.Max(_first, Math.Min(_rows - 1, l));
        }

        /// <summary>Switches the parts of every cell whose state differs from the rows to keep on; only those cells
        /// change.</summary>
        private static void Apply(int first, int last)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                int r = rowOf[i];
                bool cull = shown[i] && r >= 0 && (r < first || r > last);
                if (cull != culled[i]) Switch(i, cull);
            }
            onFirst = first;
            onLast = last;
            applied = true;
        }

        /// <summary>A cell's parts off, or back on each to its own view's IsVisible (XUi's state; nothing else is kept).</summary>
        private static void Switch(int i, bool cull)
        {
            XUiC_ItemStack cell = cells[i];
            List<XUiController> kids = cell != null ? cell.Children : null;
            if (kids != null)
            {
                for (int k = 0; k < kids.Count; k++)
                {
                    XUiView kv = kids[k] != null ? kids[k].ViewComponent : null;
                    Transform kt = kv != null ? kv.UiTransform : null;
                    if (kt == null) continue;
                    bool want = !cull && kv.IsVisible;
                    GameObject go = kt.gameObject;
                    if (go.activeSelf != want) go.SetActive(want);
                }
            }
            if (culled[i] != cull) culledCount += cull ? 1 : -1;
            culled[i] = cull;
        }

        /// <summary>Up to _budget switched-off cells, in turn: a part a binding switched back on goes off again.</summary>
        private static void Sweep(int _budget)
        {
            int n = cells.Length;
            if (n == 0 || culledCount == 0) return;
            for (int seen = 0; seen < n && _budget > 0; seen++)
            {
                int i = sweepAt;
                sweepAt = (sweepAt + 1) % n;
                if (!culled[i]) continue;
                _budget--;
                List<XUiController> kids = cells[i] != null ? cells[i].Children : null;
                if (kids == null) continue;
                for (int k = 0; k < kids.Count; k++)
                {
                    XUiView kv = kids[k] != null ? kids[k].ViewComponent : null;
                    Transform kt = kv != null ? kv.UiTransform : null;
                    if (kt == null || !kt.gameObject.activeSelf) continue;
                    kt.gameObject.SetActive(false);
                    escapes++;
                }
            }
        }

        // ------------------------------------------------------------------ scl storage

        /// <summary>scl storage cull [on|off] | scl storage stats (ConsoleCmdSc.ExecuteClientLocal): this game only.</summary>
        internal static void ConsoleCmd(List<string> p, Action<string> output)
        {
            string a = p != null && p.Count > 1 ? p[1].ToLowerInvariant() : "";
            if (a == "cull")
            {
                string b = p.Count > 2 ? p[2].ToLowerInvariant() : "";
                if (b == "on" || b == "off")
                {
                    Enabled = b == "on";
                    if (!Enabled) RestoreAll();
                    ScLog.Out("linked storage: culling of rows out of view " + (Enabled ? "on" : "off") + " (scl storage cull)");
                }
                else if (b.Length > 0)
                {
                    output("[SC] usage: scl storage cull [on|off] | scl storage stats");
                    return;
                }
                output("[SC] linked storage culling: " + (Enabled ? "on" : "off")
                       + (broken ? " (stopped after an error, see the log)" : "")
                       + " - SC's own linked storage window " + (Enabled ? "draws only the rows near its view" : "draws every row")
                       + " (this game, this session; scl storage cull on|off)");
                return;
            }
            if (a == "stats")
            {
                if (grid == null || view == null)
                    output("[SC] linked storage stats: no linked storage view is open in SC's own window (culling "
                           + (Enabled ? "on" : "off") + ")");
                else Stats(output);
                return;
            }
            output("[SC] usage: scl storage cull [on|off] | scl storage stats");
        }

        /// <summary>The open view's cells and its grid's NGUI panel (ConsoleCmd: only with a view bound).</summary>
        private static void Stats(Action<string> output)
        {
            int on = 0, off = 0, hidden = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                XUiView cv = cells[i] != null ? cells[i].ViewComponent : null;
                if (cv == null || !cv.IsVisible) hidden++;
                else if (culled[i]) off++;
                else on++;
            }
            string state = !Enabled ? "off" : broken ? "stopped after an error"
                           : !Cullable(grid) ? "on, paused (the grid is sorted by AshfallUI's loot tab)" : "on";
            output("[SC] linked storage stats: culling " + state + "; " + cells.Length + " cells: " + on + " on, " + off + " off, "
                   + hidden + " hidden; " + rows + " row(s) laid out" + (applied ? ", rows " + onFirst + "-" + onLast + " on" : "")
                   + "; " + escapes + " part(s) switched off again");
            XUiV_Grid v = grid.grid;
            UIPanel panel = v != null && v.UiTransform != null ? NGUITools.FindInParents<UIPanel>(v.UiTransform.gameObject) : null;
            if (panel != null)
                output("[SC] the cells draw in NGUI panel '" + panel.name + "': " + panel.widgets.Count + " widget(s), "
                       + panel.drawCalls.Count + " draw call(s)");
        }
    }
}
