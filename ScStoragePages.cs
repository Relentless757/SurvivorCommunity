using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round LP1 (2026-12-08, the user's decisions): the window's side of linked storage's pages (ScLinkedContainer: the
    /// layout and its pages; ScStorage.Turn: a page turn). Client-side only - no packet, no server call, protocol unchanged.
    ///
    ///  - The wheel over the grid turns a page (UW1's rule, XUiC_ScCommunity.WheelPage: up = the previous page, one turn a
    ///    WheelGap, nothing past an end). NGUI sends OnScroll to the hovered collider only, so every view under the grid gets
    ///    EventOnScroll and this handler (as RE Inventory's own grid does for its scrolling: XUiC_ContainerGrid.hookScroll).
    ///    On RE Inventory's grid a page can still be taller than RE's band (rotated or fragmented footprints): then the wheel
    ///    scrolls RE's grid, and once RE is at its top (the wheel up) or its bottom (the wheel down) the next notch turns the
    ///    page (round LP1-F1: RE's scroll row is read every frame, Pump - read only, by reflection).
    ///  - The window's search (vanilla's text and category filter) is heard where the window hears it: its
    ///    XUiC_ContainerStandardControls.SearchFiltersChanged, which the loot window sets in its Init, is wrapped - the window's
    ///    own handler runs first, then the view lays out the stacks that match across every page (ScLinkedContainer.SetFilter).
    ///    Vanilla calls it on every key typed; while the text field has the caret only the window's own filter narrows the
    ///    page shown, and the layout follows once the field lets go (Enter, a click elsewhere: PumpSearch) - a page turn
    ///    reopens the window, which would take the caret out of the field mid-word. The category buttons lay out at once.
    ///  - Take All: MoveAllDone (the loot window's: the take-all sound, and the window closes when everything went) is wrapped -
    ///    after vanilla's Take All of the page shown, the other pages are taken from (StashOffPage), and the window's own
    ///    handler is told about all of them: the window closes only when the whole storage is empty (round LP1-F1,
    ///    ScLinkedContainer.AnyLeft). Round LP1-F1: Fill Stacks, Smart Stash and the button that does one then the other act
    ///    on every page too (a press handler after vanilla's on each, with the move kind vanilla used); and during a search
    ///    every move takes only the stacks that match - on the other pages by the window's search, on the page shown by
    ///    handing vanilla's move the cells that do not match as ignored slots (the window's MoveAllowed and
    ///    GetLockedSlotsFromStorage are wrapped for that one move). No Harmony patch: the window's own delegates.
    ///  - RE Inventory's page size: its grid shows rows by the screen's height (viewRowsFor). ReRows sums it as RE does, and
    ///    two frames after the view opens Pump reads what RE's grid really shows (its public WindowDimensions, and its viewport's
    ///    CanScroll by reflection - read only); a page taller than that is laid out again at RE's rows, and remembered for this
    ///    screen height for the session.
    ///  - scl storage stats: the page, its cells and its NGUI panel (round LS1's scl storage cull went with its culling).
    /// Gamepad: vanilla's loot windows have no page paging (the bumpers page only paged windows, XUiC_Paging), so the strip's
    /// Prev and Next are plain buttons the controller's cursor can select.
    /// </summary>
    public static class ScStoragePages
    {
        // ---------------------------------------------------------------- RE Inventory (read only, by reflection)

        private const string ReGridType = "GridInv.UI.XUiC_ContainerGrid, GridInventory";
        private const string ReConfigType = "GridInv.Core.GridConfig, GridInventory";
        /// <summary>RE Inventory's defaults (GridConfig.MaxScreenFraction, ContainerStackReserve), when they cannot be
        /// read.</summary>
        internal const float ReScreenFraction = 0.8f;
        internal const int ReStackReserve = 120;
        /// <summary>RE Inventory's cell when the window cannot say (XUiC_ContainerGrid.DefaultCell; it takes the loot
        /// container's cell size, as LootCell reads it).</summary>
        internal const int ReCell = 75;
        /// <summary>Frames after an open before RE's grid is read (it binds on the open; its layout follows).</summary>
        private const int CheckFrames = 2;

        private static int measuredRows = -1, measuredScreenH = -1;
        private static ScLinkedContainer checkView;
        private static int checkLeft;
        private static float wheelNext;
        /// <summary>Round LP1-F1: RE Inventory's grid showing the view (read on each open), and where its scroll stood at the
        /// last frame's end (Pump) - the wheel's notch is judged against where RE stood before it.</summary>
        private static XUiController reGrid;
        private static ScLinkedContainer reGridView, edgeView;
        private static int edgeFrame = -1;
        private static bool edgeScrolls, edgeTop, edgeBottom;

        internal static void Reset()
        {
            measuredRows = -1;
            measuredScreenH = -1;
            checkView = null;
            wheelNext = 0f;
            searchView = null;
            searchControls = null;
            searchFilter = null;
            reGrid = null;
            reGridView = null;
            edgeView = null;
            edgeFrame = -1;
            ClearMove();
        }

        // ---------------------------------------------------------------- the search, once typed

        /// <summary>A search typed into the window's text field, laid out once the field lets go (Enter, a click
        /// elsewhere).</summary>
        private static ScLinkedContainer searchView;
        private static XUiC_ContainerStandardControls searchControls;
        private static string searchKey = "";
        private static XUiC_ContainerStandardControls.MatchesFiltersDelegate searchFilter;

        /// <summary>Whether the window's search text field has the caret (vanilla calls its search on every key).</summary>
        private static bool Typing(XUiC_ContainerStandardControls sc)
        {
            return sc != null && sc.txtFilterText != null && sc.txtFilterText.IsSelected;
        }

        /// <summary>
        /// Round LP2: every frame with a view open, AshfallUI's loot tab (ScLootTabs.Current: one delegate call, one field read
        /// over there) against the view's tab (the one it was laid out for, or asked for while a layout waits) - one string
        /// compare, nothing allocated. A change lays the view out again (ScLinkedContainer.SetTab; ScStorage.PumpTurn makes it
        /// at once, or once no change of the view's is on its way). The search and the tab are one filter: a change of either
        /// in the same frame makes one layout.
        /// </summary>
        private static void PumpTab(ScLinkedContainer c)
        {
            if (c == null) return;
            string now = ScLootTabs.Current();
            if (string.Equals(now, c.TabKey, StringComparison.Ordinal)) return;
            c.SetTab(now);
        }

        /// <summary>Every frame (Pump): the search typed last is laid out once its field lets go; dropped with its view.</summary>
        private static void PumpSearch(ScLinkedContainer c)
        {
            if (searchView == null) return;
            if (!ReferenceEquals(searchView, c)) { searchView = null; searchControls = null; searchFilter = null; return; }
            if (Typing(searchControls)) return;
            string key = searchKey;
            XUiC_ContainerStandardControls.MatchesFiltersDelegate f = searchFilter;
            searchView = null;
            searchControls = null;
            searchFilter = null;
            c.SetFilter(key, f);
        }

        /// <summary>A page's rows on RE Inventory's grid: what its grid measured on an earlier open this session (same screen
        /// height), else RE's own sum for this screen (EstimateReRows); never more than _cap.</summary>
        internal static int ReRows(int _cap)
        {
            try
            {
                int h = ScreenHeight();
                if (measuredRows > 0 && h == measuredScreenH) return Math.Max(1, Math.Min(_cap, measuredRows));
                int est = EstimateReRows(h, ReFloat("MaxScreenFraction", ReScreenFraction), ReInt("ContainerStackReserve", ReStackReserve), LootCell());
                return est > 0 ? Math.Max(1, Math.Min(_cap, est)) : _cap;
            }
            catch (Exception e)
            {
                ScLog.Once("storage-rerows", e);
                return _cap;
            }
        }

        /// <summary>RE Inventory's viewRowsFor, by screen: (the XUi screen height x MaxScreenFraction, rounded, less
        /// ContainerStackReserve) / the cell; 0 when it cannot tell (no screen or cell).</summary>
        internal static int EstimateReRows(int _screenH, float _fraction, int _reserve, int _cell)
        {
            if (_screenH <= 100 || _cell <= 0) return 0;
            return Math.Max(1, (Mathf.RoundToInt(_screenH * _fraction) - _reserve) / _cell);
        }

        private static int ScreenHeight()
        {
            LocalPlayerUI ui = LocalPlayerUI.GetUIForPrimaryPlayer();
            return ui != null && ui.xui != null ? ui.xui.GetXUiScreenSize().y : 0;
        }

        /// <summary>The looting window's cell (RE Inventory's windows.xml sizes it; its grid's Cell is the same).</summary>
        private static int LootCell()
        {
            LocalPlayerUI ui = LocalPlayerUI.GetUIForPrimaryPlayer();
            XUiC_LootWindowGroup g = ui != null && ui.xui != null ? ui.xui.FindWindowGroupByName(XUiC_LootWindowGroup.ID) as XUiC_LootWindowGroup : null;
            XUiC_LootContainer lc = g != null && g.lootWindow != null ? g.lootWindow.lootContainer : null;
            int cell = lc != null ? lc.GridCellSize.x : 0;
            return cell > 0 ? cell : ReCell;
        }

        private static float ReFloat(string _name, float _fallback)
        {
            FieldInfo f = ConfigField(_name);
            return f != null && f.FieldType == typeof(float) ? (float)f.GetValue(null) : _fallback;
        }

        private static int ReInt(string _name, int _fallback)
        {
            FieldInfo f = ConfigField(_name);
            return f != null && f.FieldType == typeof(int) ? (int)f.GetValue(null) : _fallback;
        }

        private static FieldInfo ConfigField(string _name)
        {
            Type t = Type.GetType(ReConfigType, false);
            return t != null ? t.GetField(_name, BindingFlags.Public | BindingFlags.Static) : null;
        }

        /// <summary>RE Inventory's grid in a window (XUiC_ContainerGrid.ForWindowOf), null without it.</summary>
        private static XUiController ReGridOf(XUiController _window)
        {
            if (_window == null) return null;
            Type t = Type.GetType(ReGridType, false);
            MethodInfo m = t != null ? t.GetMethod("ForWindowOf", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(XUiController) }, null) : null;
            return m != null ? m.Invoke(null, new object[] { _window }) as XUiController : null;
        }

        /// <summary>The rows RE's grid shows (WindowDimensions.y) and whether it scrolls (its viewport's CanScroll); false when
        /// it cannot tell.</summary>
        private static bool ReView(XUiController _grid, out int _rows, out bool _scrolls)
        {
            _rows = 0;
            _scrolls = false;
            if (_grid == null) return false;
            PropertyInfo wd = _grid.GetType().GetProperty("WindowDimensions", BindingFlags.Public | BindingFlags.Instance);
            if (wd == null || wd.PropertyType != typeof(Vector2i)) return false;
            _rows = ((Vector2i)wd.GetValue(_grid)).y;
            object view = ReViewport(_grid);
            if (view == null || reCanScroll == null) return false;
            _scrolls = (bool)reCanScroll.GetValue(view);
            return true;
        }

        // RE's grid's viewport (its private `view`, a GridViewport) and the members read off it, looked up once a type
        private static Type reGridType, reViewportType;
        private static FieldInfo reViewField;
        private static PropertyInfo reCanScroll, reScrollRow, reMaxScroll;

        private static object ReViewport(XUiController _grid)
        {
            Type t = _grid.GetType();
            if (t != reGridType)
            {
                reGridType = t;
                reViewField = t.GetField("view", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            }
            object v = reViewField != null ? reViewField.GetValue(_grid) : null;
            if (v == null) return null;
            Type vt = v.GetType();
            if (vt != reViewportType)
            {
                reViewportType = vt;
                reCanScroll = Prop(vt, "CanScroll", typeof(bool));
                reScrollRow = Prop(vt, "ScrollRow", typeof(int));
                reMaxScroll = Prop(vt, "MaxScroll", typeof(int));
            }
            return v;
        }

        private static PropertyInfo Prop(Type _t, string _name, Type _type)
        {
            PropertyInfo p = _t.GetProperty(_name, BindingFlags.Public | BindingFlags.Instance);
            return p != null && p.PropertyType == _type ? p : null;
        }

        /// <summary>Round LP1-F1: whether RE's grid can scroll and whether it is at its top / bottom (its viewport's ScrollRow
        /// against 0 and MaxScroll); false when it cannot tell.</summary>
        private static bool ReEdges(XUiController _grid, out bool _scrolls, out bool _top, out bool _bottom)
        {
            _scrolls = false;
            _top = _bottom = true;
            object view = _grid != null ? ReViewport(_grid) : null;
            if (view == null || reCanScroll == null || reScrollRow == null || reMaxScroll == null) return false;
            _scrolls = (bool)reCanScroll.GetValue(view);
            int row = (int)reScrollRow.GetValue(view);
            _top = row <= 0;
            _bottom = row >= (int)reMaxScroll.GetValue(view);
            return true;
        }

        /// <summary>Round LP1-F1: where RE's grid's scroll stands at this frame's end, for the next frame's wheel (only with two
        /// pages or more on RE's grid).</summary>
        private static void SampleEdges(ScLinkedContainer c)
        {
            edgeFrame = -1;
            if (!c.GridDrawn || c.Pages < 2 || reGrid == null || !ReferenceEquals(reGridView, c)) return;
            try
            {
                if (!ReEdges(reGrid, out edgeScrolls, out edgeTop, out edgeBottom)) return;
                edgeView = c;
                edgeFrame = Time.frameCount;
            }
            catch (Exception e)
            {
                ScLog.Once("storage-re-edges", e);
            }
        }

        /// <summary>
        /// Every frame with a view open (ScStorage.Pump): CheckFrames after an open on RE Inventory's grid, what its grid shows.
        /// A page it has to scroll is laid out again with the rows it shows (once an open), and those rows are kept for this
        /// screen height.
        /// </summary>
        internal static void Pump(ScLinkedContainer c)
        {
            ClearMove();            // round LP1-F1: a move is made within one call; nothing of it outlives the frame
            PumpSearch(c);
            PumpTab(c);
            SampleEdges(c);
            if (checkView == null) return;
            if (!ReferenceEquals(checkView, c)) { checkView = null; return; }
            if (--checkLeft > 0) return;
            checkView = null;
            if (!c.GridDrawn) return;
            try
            {
                XUiC_LootWindowGroup g = GroupShowing(c);
                int rows;
                bool scrolls;
                if (g == null || !ReView(ReGridOf(g.lootWindow), out rows, out scrolls))
                {
                    ScLog.Once("storage-re-measure", "linked storage: RE Inventory's grid could not be read - pages keep their estimated "
                               + c.RowsCap + " rows (if its grid scrolls, the wheel scrolls it and Prev / Next turn the pages)");
                    return;
                }
                if (!scrolls || rows <= 0 || rows >= c.RowsCap) return;
                measuredRows = rows;
                measuredScreenH = ScreenHeight();
                int first = c.Page * c.PageCells;
                c.RowsCap = rows;
                c.AskLayout(first / Math.Max(1, c.ViewCols * rows));
                ScLog.Out("linked storage: RE Inventory's grid shows " + rows + " rows here - pages are laid out again at " + rows + " rows");
            }
            catch (Exception e)
            {
                ScLog.Once("storage-re-measure", e);
            }
        }

        // ---------------------------------------------------------------- the window

        /// <summary>The loot window group showing the view (SC's own or "looting"), null when none.</summary>
        internal static XUiC_LootWindowGroup GroupShowing(ScLinkedContainer c)
        {
            EntityPlayerLocal p = ScCommunity.LocalPlayer;
            if (c == null || p == null || p.PlayerUI == null || p.PlayerUI.xui == null || p.PlayerUI.windowManager == null) return null;
            foreach (string id in new[] { ScStorage.OwnWindowGroup, XUiC_LootWindowGroup.ID })
            {
                if (!p.PlayerUI.windowManager.IsWindowOpen(id)) continue;
                XUiC_LootWindowGroup g = p.PlayerUI.xui.FindWindowGroupByName(id) as XUiC_LootWindowGroup;
                if (g != null && ReferenceEquals(g.te, c)) return g;
            }
            return null;
        }

        /// <summary>
        /// The view's window has just opened (ScStorage.OpenView, ScStorage.Turn): the wheel on the grid's views, the window's
        /// search and Take All wrapped (once a window), and RE Inventory's grid read in CheckFrames.
        /// </summary>
        internal static void Opened(ScLinkedContainer c)
        {
            try
            {
                XUiC_LootWindowGroup g = GroupShowing(c);
                XUiC_LootWindow lw = g != null ? g.lootWindow : null;
                if (lw == null) return;
                XUiC_ContainerStandardControls sc = lw.GetChildByType<XUiC_ContainerStandardControls>();
                if (sc != null) Wrap(sc);
                XUiController re = c.GridDrawn ? ReGridOf(lw) : null;
                reGrid = re;
                reGridView = c;
                edgeFrame = -1;     // round LP1-F1: a page just opened - RE's scroll is read again at this frame's end
                HookWheel(re ?? lw.lootContainer);
                if (c.GridDrawn)
                {
                    checkView = c;
                    checkLeft = CheckFrames;
                }
            }
            catch (Exception e)
            {
                ScLog.Once("storage-pages-opened", e);
            }
        }

        private static void HookWheel(XUiController _c)
        {
            if (_c == null) return;
            if (_c.ViewComponent != null)
            {
                _c.ViewComponent.EventOnScroll = true;
                _c.OnScroll -= OnWheel;
                _c.OnScroll += OnWheel;
            }
            for (int i = 0; i < _c.Children.Count; i++) HookWheel(_c.Children[i]);
        }

        /// <summary>The wheel over the grid: a page a notch (UW1's WheelPage); on RE Inventory's grid RE's own while its grid
        /// scrolls and is not at that end yet (round LP1-F1: at its top the wheel up turns back a page, at its bottom the wheel
        /// down turns on one).</summary>
        private static void OnWheel(XUiController _sender, float _delta)
        {
            try
            {
                ScLinkedContainer c = ScStorage.Current;
                if (c == null || c.Pages < 2 || !c.IsShown()) return;
                if (c.GridDrawn)
                {
                    bool scrolls, top, bottom;
                    if (ReferenceEquals(edgeView, c) && edgeFrame >= Time.frameCount - 1)
                    {
                        // where RE stood before this notch (its own handler may have scrolled it already)
                        scrolls = edgeScrolls;
                        top = edgeTop;
                        bottom = edgeBottom;
                    }
                    else
                    {
                        // not read since the page opened: while RE's grid can scroll, the notch is RE's
                        XUiC_LootWindowGroup g = GroupShowing(c);
                        int rows;
                        if (g != null && ReView(ReGridOf(g.lootWindow), out rows, out scrolls) && scrolls) return;
                        scrolls = false;
                        top = bottom = true;
                    }
                    if (WheelIsRe(scrolls, top, bottom, _delta)) return;
                }
                int from = c.WantPage >= 0 ? c.WantPage : c.Page;
                int to = XUiC_ScCommunity.WheelPage(from, _delta, c.Pages, 1, Time.unscaledTime, ref wheelNext);
                if (to != from) c.AskPage(to);
            }
            catch (Exception e)
            {
                ScLog.Once("storage-wheel", e);
            }
        }

        /// <summary>Round LP1-F1: the notch is RE Inventory's own (it scrolls its grid) - its grid scrolls and is not at that
        /// end yet (the wheel up: its top; down: its bottom). Static for the harness (lp1h).</summary>
        internal static bool WheelIsRe(bool _scrolls, bool _top, bool _bottom, float _delta)
        {
            return _scrolls && !(_delta > 0f ? _top : _bottom);
        }

        /// <summary>Round LP1-F1: the move kind vanilla used for a button's kind - the fill-then-smart button fills
        /// (FillOnly), or on a second press within 2 s of the last stash also takes more of what the player carries
        /// (FillAndCreate), as XUiM_LootContainer.StashItems decides from its lastStashTime. Static for the harness.</summary>
        internal static XUiM_LootContainer.EItemMoveKind KindFor(XUiM_LootContainer.EItemMoveKind _kind, float _now, float _lastStash)
        {
            if (_kind != XUiM_LootContainer.EItemMoveKind.FillOnlyFirstCreateSecond) return _kind;
            return _now - _lastStash < SecondPressSeconds ? XUiM_LootContainer.EItemMoveKind.FillAndCreate : XUiM_LootContainer.EItemMoveKind.FillOnly;
        }

        /// <summary>Prev (-1) / Next (+1): the strip's buttons.</summary>
        internal static void Step(ScLinkedContainer c, int _by)
        {
            if (c == null) return;
            int from = c.WantPage >= 0 ? c.WantPage : c.Page;
            c.AskPage(from + _by);
        }

        /// <summary>The window's search handler, then the view's.</summary>
        private sealed class SearchWrap
        {
            public XUiC_ContainerStandardControls Controls;
            public XUiC_ContainerStandardControls.SearchFiltersChangedDelegate Orig;

            public void Call(XUiC_ContainerStandardControls.MatchesFiltersDelegate _filter)
            {
                Orig?.Invoke(_filter);
                try
                {
                    ScLinkedContainer c = ViewIn(Controls);
                    if (c == null) return;
                    string key = _filter == null ? "" : SearchKey(Controls);
                    if (Typing(Controls))
                    {
                        // still typing: the window's own filter narrows the page shown (vanilla's), and the layout waits for the
                        // field to let go - a page turn reopens the window, which would take the caret out of the field
                        searchView = c;
                        searchControls = Controls;
                        searchKey = key;
                        searchFilter = _filter;
                        return;
                    }
                    searchView = null;
                    searchControls = null;
                    searchFilter = null;
                    c.SetFilter(key, _filter);
                }
                catch (Exception e)
                {
                    ScLog.Once("storage-search", e);
                }
            }
        }

        // ---------------------------------------------------------------- the move buttons (round LP1-F1)

        /// <summary>The move vanilla is making on the view's window right now: asked by MoveAllowed, made by StashItems, ended
        /// by MoveAllDone (Take All) or the button's press handler (the others) - or at the frame's end (Pump).</summary>
        private static XUiC_ContainerStandardControls moveControls;
        private static int moveFrame = -1;
        private static IInventory moveInv;
        private static XUiC_ContainerStandardControls.MatchesFiltersDelegate moveTest;
        private static PackedBoolArray moveIgnore;
        /// <summary>Vanilla's last stash time before this move (XUiM_LootContainer.lastStashTime): its fill-then-smart button
        /// fills on a first press and smart-stashes on a second within 2 s.</summary>
        private static float stashBefore;
        private const float SecondPressSeconds = 2f;

        private static void ClearMove()
        {
            moveControls = null;
            moveFrame = -1;
            moveInv = null;
            moveTest = null;
            moveIgnore = null;
        }

        /// <summary>The move this window is making now (MoveAllowed asked it in this frame).</summary>
        private static bool Moving(XUiC_ContainerStandardControls _sc)
        {
            return moveControls != null && ReferenceEquals(moveControls, _sc) && moveFrame == Time.frameCount;
        }

        /// <summary>The window's MoveAllowed (asked by every move button and the R / LeftStick Take All right before vanilla's
        /// StashItems): the window's own answer; for the view, the move is noted - its inventory, the window's search and the
        /// page shown's cells the search leaves out.</summary>
        private sealed class MoveAllowedWrap
        {
            public XUiC_ContainerStandardControls Controls;
            public XUiC_ContainerStandardControls.MoveAllowedDelegate Orig;

            public bool Call(out XUiController _parentWindow, out XUiC_ItemStackGrid _grid, out IInventory _inventory)
            {
                _parentWindow = null;
                _grid = null;
                _inventory = null;
                bool ok = Orig != null && Orig(out _parentWindow, out _grid, out _inventory);
                ClearMove();
                if (!ok) return false;
                try
                {
                    ScLinkedContainer c = ViewIn(Controls);
                    if (c != null)
                    {
                        moveControls = Controls;
                        moveFrame = Time.frameCount;
                        moveInv = _inventory;
                        stashBefore = XUiM_LootContainer.lastStashTime;
                        moveTest = _grid != null ? _grid.MatchesFiltersFunc : null;
                        moveIgnore = c.IgnoreFor(moveTest);
                    }
                }
                catch (Exception e)
                {
                    ScLog.Once("storage-move-allowed", e);
                    ClearMove();
                }
                return true;
            }
        }

        /// <summary>The window's GetLockedSlotsFromStorage: during the view's move with a search on, the cells it must leave
        /// (vanilla's StashItems skips ignored slots); else the window's own (the view has no slot locks).</summary>
        private sealed class LocksWrap
        {
            public XUiC_ContainerStandardControls Controls;
            public Func<PackedBoolArray> Orig;

            public PackedBoolArray Call()
            {
                if (moveIgnore != null && Moving(Controls)) return moveIgnore;
                return Orig != null ? Orig() : null;
            }
        }

        /// <summary>Fill Stacks, Smart Stash and the fill-then-smart button: after vanilla's own press handler (which moved the
        /// page shown), the same move over every other page.</summary>
        private sealed class MovePress
        {
            public XUiC_ContainerStandardControls Controls;
            public XUiM_LootContainer.EItemMoveKind Kind;

            public void Call(XUiController _sender, int _button)
            {
                try
                {
                    if (!Moving(Controls)) return;              // vanilla made no move (not the view, or not allowed)
                    ScLinkedContainer c = ViewIn(Controls);
                    if (c == null) return;
                    c.StashOffPage(moveInv, KindFor(Kind, Time.unscaledTime, stashBefore), moveTest);
                }
                catch (Exception e)
                {
                    ScLog.Once("storage-move-press", e);
                }
                finally
                {
                    ClearMove();
                }
            }
        }

        /// <summary>The view's Take All of the other pages, then the window's handler with all of it: the window closes only
        /// when the whole storage is empty (round LP1-F1, AnyLeft: every page, and the stacks a search leaves out).</summary>
        private sealed class MoveAllWrap
        {
            public XUiC_ContainerStandardControls Controls;
            public Action<bool, bool> Orig;

            public void Call(bool _allMoved, bool _anyMoved)
            {
                try
                {
                    ScLinkedContainer c = ViewIn(Controls);
                    if (c != null)
                    {
                        bool moving = Moving(Controls);
                        IInventory inv = moving ? moveInv : (Controls.xui != null ? Controls.xui.PlayerInventory : null);
                        var r = c.StashOffPage(inv, XUiM_LootContainer.EItemMoveKind.All, moving ? moveTest : null);
                        _anyMoved = _anyMoved || r.anyMoved;
                        _allMoved = _allMoved && !c.AnyLeft();
                    }
                }
                catch (Exception e)
                {
                    ScLog.Once("storage-takeall", e);
                    _allMoved = false;
                }
                finally
                {
                    ClearMove();
                }
                Orig?.Invoke(_allMoved, _anyMoved);
            }
        }

        /// <summary>Wraps a window's search, Take All, move and slot-lock handlers once (the loot window sets them in its
        /// Init), and adds the press handlers of its fill / smart buttons with the MoveAllowed wrap (once: the wrap stays on
        /// the window's controls, as vanilla's handlers stay on its buttons).</summary>
        private static void Wrap(XUiC_ContainerStandardControls sc)
        {
            if (!Has<SearchWrap>(sc.SearchFiltersChanged))
                sc.SearchFiltersChanged = new SearchWrap { Controls = sc, Orig = sc.SearchFiltersChanged }.Call;
            if (!Has<MoveAllWrap>(sc.MoveAllDone))
                sc.MoveAllDone = new MoveAllWrap { Controls = sc, Orig = sc.MoveAllDone }.Call;
            if (!Has<LocksWrap>(sc.GetLockedSlotsFromStorage))
                sc.GetLockedSlotsFromStorage = new LocksWrap { Controls = sc, Orig = sc.GetLockedSlotsFromStorage }.Call;
            if (!Has<MoveAllowedWrap>(sc.MoveAllowed))
            {
                sc.MoveAllowed = new MoveAllowedWrap { Controls = sc, Orig = sc.MoveAllowed }.Call;
                HookMove(sc, "btnMoveFillAndSmart", XUiM_LootContainer.EItemMoveKind.FillOnlyFirstCreateSecond);
                HookMove(sc, "btnMoveFillStacks", XUiM_LootContainer.EItemMoveKind.FillOnly);
                HookMove(sc, "btnMoveSmart", XUiM_LootContainer.EItemMoveKind.FillAndCreate);
            }
        }

        private static void HookMove(XUiC_ContainerStandardControls sc, string _id, XUiM_LootContainer.EItemMoveKind _kind)
        {
            XUiController b = sc.GetChildById(_id);
            if (b != null) b.OnPress += new MovePress { Controls = sc, Kind = _kind }.Call;
        }

        private static bool Has<TW>(Delegate d)
        {
            if (d == null) return false;
            Delegate[] list = d.GetInvocationList();
            for (int i = 0; i < list.Length; i++) if (list[i].Target is TW) return true;
            return false;
        }

        /// <summary>The open view, when it is the one this window shows.</summary>
        private static ScLinkedContainer ViewIn(XUiController _c)
        {
            XUiC_LootWindowGroup g = _c != null && _c.WindowGroup != null ? _c.WindowGroup.Controller as XUiC_LootWindowGroup : null;
            ScLinkedContainer c = g != null ? g.te as ScLinkedContainer : null;
            return c != null && ReferenceEquals(c, ScStorage.Current) ? c : null;
        }

        /// <summary>The search as a key: the text (while the text filter is on) and the category (while the category filter is
        /// on), as vanilla's GetActiveFilters reads them.</summary>
        internal static string SearchKey(XUiC_ContainerStandardControls sc)
        {
            string t = sc.FilterTextSelected ? (sc.FilterText ?? "") : "";
            string cat = sc.FilterCategories ? (sc.FilterCategory ?? "") : "";
            return t.Length == 0 && cat.Length == 0 ? "" : "t:" + t + "|c:" + cat;
        }

        // ---------------------------------------------------------------- scl storage

        /// <summary>scl storage stats (ConsoleCmdSc.ExecuteClientLocal): this game only.</summary>
        internal static void ConsoleCmd(List<string> p, Action<string> output)
        {
            string a = p != null && p.Count > 1 ? p[1].ToLowerInvariant() : "";
            if (a != "stats")
            {
                output("[SC] usage: scl storage stats");
                return;
            }
            ScLinkedContainer c = ScStorage.Current;
            XUiC_LootWindowGroup g = GroupShowing(c);
            if (c == null || g == null)
            {
                output("[SC] linked storage stats: no linked storage view is open");
                return;
            }
            int stacks, empty;
            c.PageCounts(out stacks, out empty);
            string drawn = c.GridDrawn ? "RE Inventory's grid" : (c.OwnWindow ? "SC's window" : "vanilla's looting window");
            // round LP2: the loot tab part (and ScLootTabs.Describe) is DRAFT text, AWAITING APPROVAL (round LP2)
            output("[SC] linked storage stats: page " + (c.Page + 1) + " of " + c.Pages + " (" + c.ViewCols + " x " + (c.PageCells / Math.Max(1, c.ViewCols))
                   + " cells, " + c.RowsCap + " rows a page, " + drawn + "); this page: " + stacks + " stack(s), " + empty + " empty cell(s)"
                   + (c.GridDrawn ? ", " + c.CellsNow() + " cell(s) drawn" : "") + "; " + c.Total + " cell(s) in all"
                   + (c.FilterKey.Length > 0 ? "; a search is on" : "")
                   + (ScLootTabs.Found ? "; loot tab: " + c.TabKey + (c.TabOn ? " (" + c.HiddenStacks() + " stack(s) it hides)" : "")
                                       : "") + "; " + ScLootTabs.Describe());
            XUiController lc = g.lootWindow != null ? (c.GridDrawn ? (ReGridOf(g.lootWindow) ?? g.lootWindow.lootContainer) : g.lootWindow.lootContainer) : null;
            Transform tr = lc != null && lc.ViewComponent != null ? lc.ViewComponent.UiTransform : null;
            UIPanel panel = tr != null ? NGUITools.FindInParents<UIPanel>(tr.gameObject) : null;
            if (panel != null)
                output("[SC] the grid draws in NGUI panel '" + panel.name + "': " + panel.widgets.Count + " widget(s), "
                       + panel.drawCalls.Count + " draw call(s)");
        }
    }
}
