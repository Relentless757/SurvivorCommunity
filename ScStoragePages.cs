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
    ///    On RE Inventory's grid the wheel is its own while its grid can scroll (a page RE draws taller than its band): then it
    ///    scrolls and no page turns.
    ///  - The window's search (vanilla's text and category filter) is heard where the window hears it: its
    ///    XUiC_ContainerStandardControls.SearchFiltersChanged, which the loot window sets in its Init, is wrapped - the window's
    ///    own handler runs first, then the view lays out the stacks that match across every page (ScLinkedContainer.SetFilter).
    ///    Vanilla calls it on every key typed; while the text field has the caret only the window's own filter narrows the
    ///    page shown, and the layout follows once the field lets go (Enter, a click elsewhere: PumpSearch) - a page turn
    ///    reopens the window, which would take the caret out of the field mid-word. The category buttons lay out at once.
    ///  - Take All: MoveAllDone (the loot window's: the take-all sound, and the window closes when everything went) is wrapped -
    ///    after vanilla's Take All of the page shown, the other pages are taken from (TakeAllOffPage), and the window's own
    ///    handler is told about all of them.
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

        internal static void Reset()
        {
            measuredRows = -1;
            measuredScreenH = -1;
            checkView = null;
            wheelNext = 0f;
            searchView = null;
            searchControls = null;
            searchFilter = null;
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
            FieldInfo vf = _grid.GetType().GetField("view", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            object view = vf != null ? vf.GetValue(_grid) : null;
            PropertyInfo cs = view != null ? view.GetType().GetProperty("CanScroll", BindingFlags.Public | BindingFlags.Instance) : null;
            if (cs == null || cs.PropertyType != typeof(bool)) return false;
            _scrolls = (bool)cs.GetValue(view);
            return true;
        }

        /// <summary>
        /// Every frame with a view open (ScStorage.Pump): CheckFrames after an open on RE Inventory's grid, what its grid shows.
        /// A page it has to scroll is laid out again with the rows it shows (once an open), and those rows are kept for this
        /// screen height.
        /// </summary>
        internal static void Pump(ScLinkedContainer c)
        {
            PumpSearch(c);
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

        /// <summary>The wheel over the grid: a page a notch (UW1's WheelPage); RE Inventory's own while its grid
        /// scrolls.</summary>
        private static void OnWheel(XUiController _sender, float _delta)
        {
            try
            {
                ScLinkedContainer c = ScStorage.Current;
                if (c == null || c.Pages < 2 || !c.IsShown()) return;
                if (c.GridDrawn)
                {
                    XUiC_LootWindowGroup g = GroupShowing(c);
                    int rows;
                    bool scrolls;
                    if (g != null && ReView(ReGridOf(g.lootWindow), out rows, out scrolls) && scrolls) return;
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

        /// <summary>The view's Take All of the other pages, then the window's handler with all of it.</summary>
        private sealed class MoveAllWrap
        {
            public XUiC_ContainerStandardControls Controls;
            public Action<bool, bool> Orig;

            public void Call(bool _allMoved, bool _anyMoved)
            {
                try
                {
                    ScLinkedContainer c = ViewIn(Controls);
                    if (c != null && c.Pages > 1)
                    {
                        var r = c.TakeAllOffPage(Controls.xui != null ? Controls.xui.PlayerInventory : null);
                        _allMoved = _allMoved && r.allMoved;
                        _anyMoved = _anyMoved || r.anyMoved;
                    }
                }
                catch (Exception e)
                {
                    ScLog.Once("storage-takeall", e);
                }
                Orig?.Invoke(_allMoved, _anyMoved);
            }
        }

        /// <summary>Wraps a window's search and Take All handlers once (the loot window sets them in its Init).</summary>
        private static void Wrap(XUiC_ContainerStandardControls sc)
        {
            if (!Has<SearchWrap>(sc.SearchFiltersChanged))
                sc.SearchFiltersChanged = new SearchWrap { Controls = sc, Orig = sc.SearchFiltersChanged }.Call;
            if (!Has<MoveAllWrap>(sc.MoveAllDone))
                sc.MoveAllDone = new MoveAllWrap { Controls = sc, Orig = sc.MoveAllDone }.Call;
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
            output("[SC] linked storage stats: page " + (c.Page + 1) + " of " + c.Pages + " (" + c.ViewCols + " x " + (c.PageCells / Math.Max(1, c.ViewCols))
                   + " cells, " + c.RowsCap + " rows a page, " + drawn + "); this page: " + stacks + " stack(s), " + empty + " empty cell(s)"
                   + (c.GridDrawn ? ", " + c.CellsNow() + " cell(s) drawn" : "") + "; " + c.Total + " cell(s) in all"
                   + (c.FilterKey.Length > 0 ? "; a search is on" : ""));
            XUiController lc = g.lootWindow != null ? (c.GridDrawn ? (ReGridOf(g.lootWindow) ?? g.lootWindow.lootContainer) : g.lootWindow.lootContainer) : null;
            Transform tr = lc != null && lc.ViewComponent != null ? lc.ViewComponent.UiTransform : null;
            UIPanel panel = tr != null ? NGUITools.FindInParents<UIPanel>(tr.gameObject) : null;
            if (panel != null)
                output("[SC] the grid draws in NGUI panel '" + panel.name + "': " + panel.widgets.Count + " widget(s), "
                       + panel.drawCalls.Count + " draw call(s)");
        }
    }
}
