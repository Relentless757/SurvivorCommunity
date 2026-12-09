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
    ///    what does not match and the matches close up; ReadLayout follows that) and AshfallUI's loot tabs (its GridFilter)
    ///    set it, and XUiC_ItemStackGrid.FindFirstEmptySlot (a controller entering the grid with an item) asks it
    ///    (IsActiveInHierarchy);
    ///  - the root rect holds the cell's collider and is the gamepad's navigation target: a cell selected out of view is
    ///    scrolled to (XUiController.OnCursorSelected, MakeVisible) and its row comes on.
    /// A part keeps its XUiView state while it is off (XUiController.Update keeps updating a view whose IsVisible is set,
    /// whatever its GameObject), so a row that comes back on draws its current stack, lock, durability and search state;
    /// NGUI adds the re-enabled widgets to the panel (UIWidget.OnEnable) and fills them anew.
    ///
    /// The scroll range does not move: the window's scrollview counts the grid's widget, the cells' roots and a 3-tall
    /// "boundsTop" rect only (maxboundsdepth 2; generate_linked_storage_ui.py: BOUNDS_DEPTH, BOUNDS_TOP, FRAME_OUT), never a
    /// part.
    ///
    /// When it runs: ScStorage.Pump (ScStoragePump.LateUpdate) calls Tick once a frame, from a finally (a view's exception
    /// never skips it). It reads the cells' root visibility (360 managed reads) and the clip region's edges in the grid's
    /// space (two transforms), and switches parts only when the rows to keep on or the laid-out rows change. A binding that
    /// turns a part's view visible while its cell is off switches that part back on (XUiView.IsVisible's setter), so each
    /// frame one row's worth of switched-off cells is checked again (Sweep), and all of them two frames after the view's
    /// cells are rewritten (CellsRewritten: Rebuild, SortCells, every quiet cell write, which is how the server's answers and
    /// other players' changes reach the cells) or the layout changes.
    ///
    /// Not culled (every cell on): culling off (scl storage cull off), a view drawn by Grid Inventory or in vanilla's looting
    /// window, the window closed (on close every cell goes back on: the window is reused), the first SettleFrames frames
    /// after the window opens (its scroll view goes to the top then), a grid laid out in a way this does not follow -
    /// AshfallUI's loot tabs order it themselves (UIGrid.Sorting.Custom) while a tab other than All is on - and after an
    /// exception (logged once; off until scl storage cull on). Every way back to "all on" (RestoreAll, an exception) walks
    /// every cell (ForceRestore), not only the ones marked culled.
    /// </summary>
    public static class ScStorageCull
    {
        /// <summary>scl storage cull on|off: this game, this session (no config). On by default.</summary>
        internal static bool Enabled = true;
        /// <summary>Rows kept on above and below the rows the clip region shows (a wheel step, a frame's lag).</summary>
        internal const int BufferRows = 1;
        /// <summary>Frames after the window opens before rows are switched off: XUiV_ScrollView puts its view at the top in
        /// its first two (ResetPositionOnOpen); also the frames a rewritten cell's bindings take to follow.</summary>
        private const int SettleFrames = 2;

        private static XUi boundXui;
        private static XUiC_LootWindowGroup group;
        private static XUiC_LootContainer grid;
        private static ScLinkedContainer view;
        private static XUiC_ItemStack[] cells = new XUiC_ItemStack[0];
        /// <summary>Each cell's parts (the child views of its root) and their GameObjects, read once in Bind; a GameObject
        /// that was not there then (or was destroyed since) is read again from its view (PartObject).</summary>
        private static XUiView[][] partViews = new XUiView[0][];
        private static GameObject[][] partObjects = new GameObject[0][];
        /// <summary>The cell's parts are off (switched by this class).</summary>
        private static bool[] culled = new bool[0];
        /// <summary>The cell's root view is visible (as last read).</summary>
        private static bool[] shown = new bool[0];
        /// <summary>The cell's laid-out row, -1 for a hidden cell.</summary>
        private static int[] rowOf = new int[0];
        private static int rows, cols, culledCount;
        private static bool hideInactive, layoutRead, applied, broken;
        /// <summary>A part may be off by this class's hand since the last walk over every cell (ForceRestore).</summary>
        private static bool partsOff;
        /// <summary>The view's cells were rewritten (CellsRewritten): a sweep over every switched-off cell is due once their
        /// bindings have followed.</summary>
        private static bool rewritten;
        private static int onFirst, onLast = -1;
        private static int boundFrame, sweepAt, fullSweepFrame = -1;
        /// <summary>Parts a binding switched back on in a switched-off cell, switched off again since the view opened.</summary>
        private static int escapes;

        /// <summary>
        /// The open view's cells were rewritten (ScLinkedContainer: Rebuild, SortCells, every quiet cell write): their bindings
        /// may switch parts of switched-off cells back on in their next update, so every switched-off cell is swept
        /// SettleFrames later (Tick) rather than one row's worth a frame. Only a flag: callable from any view, any time.
        /// </summary>
        internal static void CellsRewritten()
        {
            rewritten = true;
        }

        /// <summary>
        /// Once a frame (ScStorage.Pump): the open view in SC's own window. Any other state lets the cells go (every one
        /// back on).
        /// </summary>
        internal static void Tick(ScLinkedContainer c)
        {
            try
            {
                XUiC_LootContainer g = Showing(c);
                if (g == null) { Release(); return; }
                if (!ReferenceEquals(g, grid) || !ReferenceEquals(c, view)) Bind(g, c);
                if (rewritten)
                {
                    rewritten = false;
                    fullSweepFrame = SweepDue(fullSweepFrame, Time.frameCount);   // the bindings follow in their next update
                }
                if (!Enabled || broken || !Cullable(g)) { RestoreAll(); return; }
                if (Time.frameCount - boundFrame < SettleFrames) return;
                bool layout = ReadLayout(g);
                int first, last;
                VisibleRows(g, out first, out last);
                if (layout || !applied || first != onFirst || last != onLast)
                {
                    Apply(first, last);
                    if (layout) fullSweepFrame = SweepDue(fullSweepFrame, Time.frameCount);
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
                // never leave a cell half drawn: every cell back on, and no culling until scl storage cull on
                bool first = !broken;
                broken = true;
                ScLog.Once("storage-cull", e);
                if (first || partsOff) ForceRestore();
            }
        }

        /// <summary>
        /// The frame of the full sweep after a rewrite or a layout change: SettleFrames from now, unless one is already due
        /// (_pending >= 0) - that one stays, so changes every frame (a busy server answering each frame) cannot push the full
        /// sweep out for ever.
        /// </summary>
        internal static int SweepDue(int _pending, int _now)
        {
            return _pending >= 0 ? _pending : _now + SettleFrames;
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
            partsOff = false;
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
            partViews = new XUiView[n][];
            partObjects = new GameObject[n][];
            for (int i = 0; i < n; i++) ReadParts(i);
        }

        /// <summary>A cell's parts: the views of its root's child controllers, and their GameObjects (the parts are made
        /// with the window and never change; a cell's root is all a cell controller adds to its children).</summary>
        private static void ReadParts(int i)
        {
            List<XUiController> kids = cells[i] != null ? cells[i].Children : null;
            int m = kids != null ? kids.Count : 0;
            var pv = new XUiView[m];
            var po = new GameObject[m];
            for (int k = 0; k < m; k++)
            {
                pv[k] = kids[k] != null ? kids[k].ViewComponent : null;
                Transform t = pv[k] != null ? pv[k].UiTransform : null;
                po[k] = t != null ? t.gameObject : null;
            }
            partViews[i] = pv;
            partObjects[i] = po;
        }

        /// <summary>A part's GameObject from Bind's list; one missing there (or destroyed since: Unity's null) is read again
        /// from its view.</summary>
        private static GameObject PartObject(GameObject[] po, XUiView[] pv, int k)
        {
            GameObject go = po[k];
            if (go != null) return go;
            Transform t = pv[k] != null ? pv[k].UiTransform : null;
            go = t != null ? t.gameObject : null;
            po[k] = go;
            return go;
        }

        /// <summary>Every cell back on and the window let go (closed, another view).</summary>
        private static void Release()
        {
            if (grid == null && !partsOff && culledCount == 0) return;
            RestoreAll();
            grid = null;
            view = null;
            cells = new XUiC_ItemStack[0];
            partViews = new XUiView[0][];
            partObjects = new GameObject[0][];
            culled = new bool[0];
            shown = new bool[0];
            rowOf = new int[0];
        }

        /// <summary>Every cell on: a walk over every cell (ForceRestore) when any part may be off by this class's hand
        /// since the last one; nothing to do otherwise (culling off or paused costs nothing a frame).</summary>
        private static void RestoreAll()
        {
            applied = false;
            if (!partsOff && culledCount == 0) return;
            ForceRestore();
        }

        /// <summary>
        /// Every cell's every part back to its own view's IsVisible (ShowPart), whatever culled[] says (a Switch or Sweep an
        /// exception stopped half way leaves parts off in a cell that is not marked), read from the cells as they are (not
        /// Bind's list), each cell and each part in its own try: one that throws is logged once and the walk goes on. Then
        /// nothing is marked culled.
        /// </summary>
        private static void ForceRestore()
        {
            applied = false;
            for (int i = 0; i < cells.Length; i++)
            {
                try
                {
                    List<XUiController> kids = cells[i] != null ? cells[i].Children : null;
                    if (kids == null) continue;
                    for (int k = 0; k < kids.Count; k++)
                    {
                        try
                        {
                            XUiView kv = kids[k] != null ? kids[k].ViewComponent : null;
                            if (kv != null) ShowPart(kv);
                        }
                        catch (Exception e)
                        {
                            ScLog.Once("storage-cull-restore", e);
                        }
                    }
                }
                catch (Exception e)
                {
                    ScLog.Once("storage-cull-restore", e);
                }
            }
            Array.Clear(culled, 0, culled.Length);
            culledCount = 0;
            partsOff = false;
        }

        /// <summary>A part's GameObject back to its view's IsVisible (ForceRestore; Unity's calls kept out of the walk).</summary>
        private static void ShowPart(XUiView kv)
        {
            Transform kt = kv.UiTransform;
            if (kt == null) return;
            bool want = kv.IsVisible;
            GameObject go = kt.gameObject;
            if (go.activeSelf != want) go.SetActive(want);
        }

        /// <summary>Reads the cells' root visibility and the grid's line length; true when the laid-out rows changed. The
        /// roots' visibility carries vanilla's search too (the template's matches_search): the matches close up, and the rows
        /// follow them.</summary>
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
            if (cull) partsOff = true;                  // before the first part goes: ForceRestore walks every cell then
            XUiView[] pv = partViews[i];
            GameObject[] po = partObjects[i];
            for (int k = 0; k < pv.Length; k++)
            {
                GameObject go = PartObject(po, pv, k);
                if (go == null) continue;
                bool want = !cull && pv[k].IsVisible;
                if (go.activeSelf != want) go.SetActive(want);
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
                XUiView[] pv = partViews[i];
                GameObject[] po = partObjects[i];
                for (int k = 0; k < pv.Length; k++)
                {
                    GameObject go = PartObject(po, pv, k);
                    if (go == null || !go.activeSelf) continue;
                    go.SetActive(false);
                    escapes++;
                }
            }
        }

        // ------------------------------------------------------------------ scl storage

        /// <summary>The state as the console says it.</summary>
        private static string StateText()
        {
            if (!Enabled) return "off";
            return broken ? "on, but stopped after an error (see the log; scl storage cull on starts it again)" : "on";
        }

        /// <summary>scl storage cull [on|off] | scl storage stats (ConsoleCmdSc.ExecuteClientLocal): this game only.</summary>
        internal static void ConsoleCmd(List<string> p, Action<string> output)
        {
            string a = p != null && p.Count > 1 ? p[1].ToLowerInvariant() : "";
            if (a == "cull")
            {
                string b = p.Count > 2 ? p[2].ToLowerInvariant() : "";
                bool restarted = false;
                if (b == "on" || b == "off")
                {
                    Enabled = b == "on";
                    if (Enabled && broken)
                    {
                        // an explicit on starts it again after an error (the error is logged once a session: see the log);
                        // the binding goes too (every cell back on, the lists dropped), so the next Tick binds the grid
                        // from scratch - a Bind the error stopped half way is done again
                        broken = false;
                        restarted = true;
                        Release();
                    }
                    if (!Enabled) RestoreAll();
                    ScLog.Out("linked storage: culling of rows out of view " + (Enabled ? "on" : "off")
                              + (restarted ? " again after an error" : "") + " (scl storage cull)");
                }
                else if (b.Length > 0)
                {
                    output("[SC] usage: scl storage cull [on|off] | scl storage stats");
                    return;
                }
                bool drawsNear = Enabled && !broken;
                output("[SC] linked storage culling: " + (restarted ? "on again after an error (see the log)" : StateText())
                       + " - SC's own linked storage window "
                       + (drawsNear ? "draws only the rows near its view" : "draws every row")
                       + " (this game, this session; scl storage cull on|off)");
                return;
            }
            if (a == "stats")
            {
                if (grid == null || view == null)
                    output("[SC] linked storage stats: no linked storage view is open in SC's own window; culling " + StateText());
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
            string state = Enabled && !broken && !Cullable(grid)
                           ? "on, paused (the grid is sorted by AshfallUI's loot tab)" : StateText();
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
