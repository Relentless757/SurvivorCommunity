using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Linked storage as a loot container - the game 3.4 edition (compiled only by the ScGame=34 build, in place of
    /// ScLinkedContainer.cs; SurvivorCommunity.csproj). One virtual container whose slots are the merged stacks of every player
    /// box in the zone (ScStorage.Slots), opened in vanilla's own loot window.
    ///
    /// Why it is built differently on 3.4. The loot window no longer takes an interface: ITileEntityLootable is gone and
    /// XUiC_LootWindowGroup.OpenLooting, XUiC_LootWindow and XUiC_LootContainer bind a TEFeatureStorage - a feature of a
    /// TileEntityComposite - whose UpdateSlot, AddItem and TryStackItem are not virtual, and whose slots are an
    /// ItemStackGrid of ItemStacks bound to the grid (a write to one raises the grid's SlotChanged). So:
    ///  - the class derives from SCore 3.4's SCoreLootContainer: a TEFeatureStorage on a detached composite that is never
    ///    registered with the world and has its modified check disabled (so SetModified sends nothing - 3.2's no-op
    ///    setModified), with an empty feature table (the window's GetSelfOrFeature lookups answer "none"). It borrows the
    ///    anchor's chunk and local position, so ToWorldPos and blockValue resolve: the window's 32 m auto-close measures from
    ///    there, and its close path reads both;
    ///  - every writer - the window's drag and drop, take and half, swap, take all, Grid Inventory's grid - changes the view's
    ///    grid, whose SlotChanged marks the cell (OnViewSlotChanged); SC's own writes to the view are made with it off (quiet);
    ///  - TEFeatureStorage.AddItem and TryStackItem (shift-click from the backpack, the backpack's move-all) and ItemStackGrid.Sort
    ///    are prefixed for this class alone (Patch_LinkedAddItem, Patch_LinkedTryStackItem, Patch_LinkedSort);
    ///  - no slot locks (3.2's HasSlotLocksSupport false): a lock on a cell of a view rebuilt on every open means nothing.
    ///
    /// Round MP3 (part L, multiplayer): the server writes the boxes (ScStorageServer). The view only proposes:
    ///  - Each cell is backed by a box slot (map: ScStorage.Slot, whose Stack and Code are what the server last confirmed) or by
    ///    none (an empty cell: what lands there is a deposit, into the first box with room).
    ///  - The window's changes mark cells; once a frame, after the window's clicks (Pump, from ScStoragePump.LateUpdate), every
    ///    changed cell goes to the server as ONE batch (storage.cells): a compare-and-set per backed cell ("the slot holds what I
    ///    saw; put this there"), a deposit per empty one. One batch is in flight per view; what changes meanwhile waits for it.
    ///  - The server judges the batch as a whole. Accepted: the cells' slots take the new codes. Refused (another view or the
    ///    world changed a slot, a box is gone, no room): nothing was written, and Refuse puts EVERY cell this batch touched,
    ///    and every cell changed since, back to the box as it is now - and settles the difference with the player: what those
    ///    cells held here goes back into the player's inventory, what they showed before goes back out of the player's cursor
    ///    and inventory (Settle: netted per item first, so an item that only moved between cells costs nothing). The settle
    ///    exists because vanilla's grid moves an item onto the cursor before anyone can ask the server.
    ///  - On the host and in single player the batch is answered at once, inline, in the same frame (one code path); AddItem,
    ///    TryStackItem and Sort ask the server first there, as 3.2's logic did, and nothing moves on a refusal. On a client they
    ///    move at once and a refusal gives the items back.
    ///  - Round MP3 review fixes: with the grid bridge on the server, a swap (a different item into a backed cell) goes as a take
    ///    and then, once answered, a deposit the footprint test judges (M1); a deposit the server could not place comes back on
    ///    its own while the rest of the batch stands (m10); a batch held at a death keeps its cells unsettled (m2); the host's own
    ///    view codes stacks past ScItemTx's cap in full (m9, ScStorageServer.CodeFor).
    /// Round LP1 (2026-12-08, the user's decisions): the view is shown in PAGES of one screen each, no scrolling. Rebuild lays
    /// every live stack out in order (then the boxes' free room as empty cells) across as many pages as it takes; the window's
    /// grid holds the page shown, and the other pages' cells wait in `store`. Every index the view keeps - the map, the
    /// changed cells, the batches - is a cell of the whole layout (page * PageCells + cell), so a batch, a refusal, a settle or
    /// another player's change lands on its cell whichever page shows. A page turn (Prev / Next, the wheel) and a new layout
    /// (a search, Sort) are made with the window closed and the window opened again on the new page (ScStorage.Turn): the
    /// grid is never rewritten in place under RE Inventory. A page is ViewCols x RowsCap: the rows the window shows without
    /// scrolling (ScStorage.SizeFor). Without RE Inventory the view opens in SC's own window (round s1, OwnWindow).
    /// Round LP2 (2026-12-09, the user's decisions): AshfallUI's loot tab filters the whole storage, as the search does. The
    /// layout's filter is (the search, the tab): the stacks that pass both are laid out from page 1, and Prev / Next go by
    /// those pages. The stacks the search passes but the tab hides are laid out ASIDE - cells of their own past every page
    /// (AsideBase + k), never shown, which the moves still reach: Take All, Fill Stacks, Smart Stash and their second press
    /// act on every stack while only a tab is on (the tab is a view, as on every loot container with AshfallUI), and during
    /// a search on its matches, the ones the tab hides included. An aside cell is a cell like any other for the batches, the
    /// refusals, the settle and the pushes. A deposit the tab hides sits in its cell of a page, hidden there by AshfallUI, until
    /// the next layout lays it aside; it is told ("Stored, but this loot tab hides it. Pick All items to see it."). The tab is
    /// AshfallUI's (ScLootTabs, by reflection); without it no stack is ever laid aside.
    /// </summary>
    public class ScLinkedContainer : SCoreLootContainer
    {
        /// <summary>The view's columns in vanilla's looting window and on RE Inventory's grid (and SC's own window's vanilla look).</summary>
        public const int Cols = 9;
        /// <summary>Round s1b: the columns this view is laid out in - Cols, or in SC's own window the columns its grid declares
        /// (read once by ScStorage.OwnWindowFor, set by OpenView, kept by SizeFor; Tools/generate_linked_storage_ui.py: 9,
        /// and 8 in AshfallUI's look, the width of AshfallUI's loot
        /// window for the widest vanilla crate). The container is built this wide, and XUiC_LootContainer.SetSlots gives the
        /// grid the container's width, so this is what the window draws.</summary>
        public int ViewCols = Cols;
        /// <summary>A loot container defined in Config/loot.xml: vanilla looks lootListName up on open and close (and SCore
        /// closes a loot window whose container has no loot list name).</summary>
        public const string LootListKey = "scLinkedStorage";

        /// <summary>Round LP1: a page's rows - the rows the window shows without scrolling (ScStorage.SizeFor: 10 in SC's own
        /// window, 7 in its AshfallUI look, the rows RE Inventory's grid shows on this screen).</summary>
        public int RowsCap = 10;
        /// <summary>Whether Grid Inventory draws this view (set by ScStorage.SizeFor).</summary>
        public bool GridDrawn;
        /// <summary>Round s1: the view opens in SC's own linked storage window (ScStorage.OwnWindowGroup: vanilla's looting
        /// window, one page of cells) rather than vanilla's looting window - without RE Inventory. Set by
        /// ScStorage.OpenView before SizeFor, which then sizes the view to that window's widgets.</summary>
        public bool OwnWindow;

        // ---- round LP1: pages ----

        /// <summary>The page the window shows (0 = the first).</summary>
        public int Page { get; private set; }
        /// <summary>Cells a page has in this layout: ViewCols x RowsCap with two pages or more; one page has the rows its
        /// stacks and free cells take (as the one grid did before), so a small storage keeps a small window.</summary>
        public int PageCells { get { return pageCells; } }
        private int pageCells = 1;
        /// <summary>Pages in this layout (one at least).</summary>
        public int Pages { get { return Math.Max(1, (map.Length + pageCells - 1) / Math.Max(1, pageCells)); } }
        /// <summary>Every cell of the layout off the page shown (the page shown is the window's grid itself).</summary>
        private ItemStack[] store = new ItemStack[0];
        /// <summary>A page turn waiting for ScStorage.Turn (-1: none).</summary>
        internal int WantPage = -1;
        /// <summary>A new layout waiting for ScStorage.Turn (a search, Sort, the page size measured), on page layoutPage; it
        /// waits until no change is on its way (Busy).</summary>
        internal bool LayoutWanted;
        private int layoutPage;
        /// <summary>Sort was pressed: every later layout of this view orders the stacks as vanilla's sort does.</summary>
        private bool sorted;
        /// <summary>The window's search (vanilla's text and category filter, XUiC_ContainerStandardControls): its key ("" none)
        /// and the window's own test. While one is on, the layout holds only the stacks that match.</summary>
        internal string FilterKey = "";
        private XUiC_ContainerStandardControls.MatchesFiltersDelegate filter;
        /// <summary>Round LP2: the page shown before a filter came on - the search or the loot tab, one page for both: taken
        /// when the view goes from no filter to one, given back when it goes back to none (no search, the tab All).</summary>
        private int pageBeforeFilter;
        /// <summary>Round LP2: the loot tab the layout is made for (AshfallUI's LootTabs.Current, ScLootTabs; "all" or null:
        /// none). While one is on, the pages hold only the stacks it shows, and the ones it hides lie aside.</summary>
        internal string TabKey = ScLootTabs.All;
        /// <summary>Round LP2: the aside cells, AsideBase + k - the stacks the search passes but the loot tab hides (a deposit
        /// the tab hides joins them at the next layout). Never on a page (no window shows them); every move, batch, refusal and
        /// push reaches them. Null = none (as Rebuild leaves them with no tab on).</summary>
        internal const int AsideBase = 1 << 24;
        private ScStorage.Slot[] asideMap;
        private ItemStack[] asideStore;
        /// <summary>Round LP2: a deposit of this frame went where the loot tab hides it (told once, Pump).</summary>
        private bool storedAside;
        /// <summary>Round LP2 (review LOW-1): the cells the window itself changed (a drop, a swap - OnViewSlotChanged; never SC's
        /// own writes, which are quiet) and not sent yet: SendDirty marks a stack put in by hand that the loot tab hides
        /// (Change.Hidden), told once a box has it (Accept).</summary>
        private readonly HashSet<int> byHand = new HashSet<int>();
        /// <summary>The pages (1-based, in order) this frame's deposits went to other than the page shown: told once (Pump) -
        /// round LP1-F1, every page a deposit spread over, not only the last.</summary>
        private readonly List<int> storedPages = new List<int>();
        /// <summary>Round LP1-F1: the cells the last Rebuild laid out. A page added for a deposit (AddPage) goes again once it
        /// is empty after a refusal (TrimTo), never below this.</summary>
        private int laidOut;
        /// <summary>Round LP1-F1: cells of the window's grid past the page (only a grid resized by something else has them):
        /// what lands there goes back to the player (Pump, ReturnStrays) - never dropped.</summary>
        private readonly List<int> stray = new List<int>();

        /// <summary>Round MP3: the server's session this view belongs to (every batch names it).</summary>
        public int Session = -1;
        /// <summary>Round MP3: the window let the view go; its last changes are still sent and answered (ScStorage.Pump).</summary>
        internal bool Closed;
        internal float ClosedAt;

        /// <summary>
        /// A batch with no answer after this many real seconds is given up (only a dropped connection does that). Round MP3 (review
        /// storage m6, the residual): as long as ScActions keeps a request (900 s) - a late answer after a give-up is ignored, and
        /// a late REFUSAL ignored would leave the player holding what the box still holds; the server answers every request, so
        /// only a stall (the view stays busy) or a broken connection (the world closes) ever gets near this.
        /// </summary>
        private const float FlightTimeout = 900f;
        /// <summary>Times in a row the view may make good a shortfall from a box (TakeFromView) before it only logs it.</summary>
        private const int MakeGoodLimit = 3;
        /// <summary>A batch refused because the player was dead is held this long for the respawn (the server holds the view
        /// ScStorageServer.DeadHold); past it, it is put back as any refusal.</summary>
        private const float DeathHoldSeconds = 150f;

        /// <summary>The box slot behind each cell (null: none - an empty cell; Index -1: a deposit not placed yet).</summary>
        private ScStorage.Slot[] map = new ScStorage.Slot[0];

        /// <summary>The mirror is off: SC itself is writing the view (Rebuild, a cell put back).</summary>
        private bool quiet;

        /// <summary>Round MP3: cells the window changed since the last batch, in the order they changed.</summary>
        private readonly List<int> dirty = new List<int>();
        private readonly HashSet<int> dirtySet = new HashSet<int>();
        private Flight flight;
        /// <summary>Round MP3: a batch the server refused because the player was dead (scActionDead) - nothing was written, and
        /// it is sent again once they are alive; reverting it would take back items the death may have dropped in a backpack.</summary>
        private Flight held;
        private float heldSince;
        private int makeGood;
        private static int nextBatch;

        /// <summary>One cell's change in a batch: a compare-and-set on Slot (Expect -> New), or a deposit of New.</summary>
        private sealed class Change
        {
            public ScStorage.Slot Slot;
            public bool Deposit;
            public string Expect = "";
            public string New = "";
            /// <summary>Round LP2 (review LOW-1): a stack put in by hand that the loot tab hides - told as hidden once
            /// accepted.</summary>
            public bool Hidden;
        }

        /// <summary>The batch in flight.</summary>
        private sealed class Flight
        {
            public int Id;
            public float At;
            public List<Change> Changes;
        }

        public ScLinkedContainer(Chunk _chunk, Vector3i _localPos) : base(_chunk)
        {
            localChunkPos = _localPos;
            EntityId = -1;
            bPlayerStorage = true;          // the grid's PlayerOwned: no looting XP, no loot respawn, no timer
            bTouched = true;
            lootListName = LootListKey;
            ItemGrid.SetSlotLocks(null);
            ItemGrid.SlotChanged += OnViewSlotChanged;
        }

        /// <summary>Round MP3: changes on their way - unsent cells or a batch in flight.</summary>
        internal bool Busy { get { return flight != null || held != null || dirty.Count > 0; } }

        /// <summary>Round MP3 (review storage m9): this machine's codes - the host's own view is never sent anywhere, so a stack past
        /// ScItemTx's cap is coded in full there (ScStorageServer.CodeFor); a client's are capped (null = too large), as before.</summary>
        private static string Code(ItemStack s) { return ScStorageServer.CodeFor(s, ScCommunity.IsHost); }

        private static ItemStack StackOf(string code) { return ScStorageServer.StackOf(code, ScCommunity.IsHost); }

        // ---- layout (round LP1: pages) ----

        /// <summary>Free room in the boxes past the last page's cells on the last Rebuild (logged; a deposit still finds it:
        /// AddItemLinked adds a page).</summary>
        public int HiddenCells { get; private set; }

        /// <summary>The cells of the whole layout (every page).</summary>
        internal int Total { get { return map.Length; } }

        /// <summary>Round LP2: the aside cells (the stacks and deposits the loot tab hides), past every page.</summary>
        internal int AsideCount { get { return asideMap != null ? asideMap.Length : 0; } }

        /// <summary>Round LP2: whether a cell index is an aside cell (AsideBase + k).</summary>
        internal static bool IsAside(int _g) { return _g >= AsideBase; }

        /// <summary>Round LP2: whether a cell index is a cell of this view - of a page, or aside.</summary>
        private bool IsCell(int _g)
        {
            return (_g >= 0 && _g < map.Length) || (IsAside(_g) && _g - AsideBase < AsideCount);
        }

        /// <summary>Round LP2: every cell of the view, pages then aside - the i-th of Total + AsideCount.</summary>
        private int CellNo(int _i) { return _i < map.Length ? _i : AsideBase + (_i - map.Length); }

        /// <summary>Round LP2: the stacks laid aside (the loot tab hides them).</summary>
        internal int AsideStacks()
        {
            int n = 0;
            for (int k = 0; k < AsideCount; k++) if (!At(AsideBase + k).IsEmpty()) n++;
            return n;
        }

        /// <summary>Round LP2 (review NIT-5): every stack the loot tab hides - the aside ones, and the deposits it hides still in
        /// a cell of a page until the next layout - for the open's log line and scl storage stats (never per frame).</summary>
        internal int HiddenStacks()
        {
            if (!TabOn) return 0;
            int n = AsideStacks();
            for (int g = 0; g < map.Length; g++)
            {
                ItemStack s = At(g);
                if (!s.IsEmpty() && !TabMatches(s)) n++;
            }
            return n;
        }

        /// <summary>Round LP2: whether a loot tab is on (the layout's TabKey is not All).</summary>
        internal bool TabOn { get { return !ScLootTabs.IsAll(TabKey); } }

        /// <summary>Round LP2: whether any filter is on - the search or the loot tab.</summary>
        internal bool FilterOn { get { return (FilterKey ?? "").Length > 0 || TabOn; } }

        /// <summary>The first cell of the page shown.</summary>
        private int Off { get { return Page * pageCells; } }

        /// <summary>Whether a cell of the layout is on the page shown (the window's grid holds it).</summary>
        private bool OnPage(int _g)
        {
            return _g >= Off && _g < Off + Math.Min(pageCells, ItemGrid.Length);
        }

        /// <summary>A cell of the layout: the window's grid on the page shown, the store elsewhere (never null). Round LP2: an
        /// aside cell from its own store.</summary>
        internal ItemStack At(int _g)
        {
            if (IsAside(_g))
            {
                int k = _g - AsideBase;
                ItemStack a = asideStore != null && k < asideStore.Length ? asideStore[k] : null;
                return a ?? ItemStack.Empty.Clone();
            }
            if (OnPage(_g)) return ItemGrid[_g - Off];
            ItemStack s = _g >= 0 && _g < store.Length ? store[_g] : null;
            return s ?? ItemStack.Empty.Clone();
        }

        /// <summary>The page a cell of the layout is on.</summary>
        internal int PageOf(int _g) { return _g / Math.Max(1, pageCells); }

        /// <summary>
        /// Lays the view out afresh from ScStorage.Slots (the boxes' stacks as the view knows them: an answered change, a
        /// push and an accepted deposit update them) and shows page _page (clamped to the pages there are). The stacks in
        /// order - name, or vanilla's sort order once Sort was pressed; with a search on, only those that match - fill the pages
        /// one after the other: a stack a cell on vanilla's grid, its area in cells on Grid Inventory's (ScStorage.AreaOf, as
        /// before: its grid draws a footprint), each page up to ViewCols x RowsCap. Then the boxes' free room as empty cells:
        /// the rest of the last page, or a page of its own when the last page is full, so the last page always has room to
        /// drop into while the boxes have any. With one page the grid has only the rows that takes, as the one grid had
        /// before; with more, every page has RowsCap rows (the window keeps its size from page to page). Written with the
        /// mirror off and no change events, so nothing is written back to the boxes. Only with no change on its way (a fresh
        /// view, or ScStorage.Turn once Busy is over): the changed cells and the map are the layout's. Round LP1-F1: _wanted, a
        /// page asked while the layout waited (Prev / Next, the wheel), is shown when the new layout has it; else _page.
        /// Round LP2: with a loot tab on, the pages take only the stacks it shows; the ones the search passes and the tab hides
        /// are laid out aside, in the same order (AsideBase + k: no page, but every move reaches them).
        /// </summary>
        public void Rebuild(int _page = 0, int _wanted = -1)
        {
            var live = new List<ScStorage.Slot>();
            var aside = new List<ScStorage.Slot>();
            for (int i = 0; i < ScStorage.Slots.Count; i++)
            {
                ScStorage.Slot s = ScStorage.Slots[i];
                if (s.Stack == null || s.Stack.IsEmpty() || !Matches(s.Stack)) continue;
                if (TabMatches(s.Stack)) live.Add(s);
                else aside.Add(s);
            }
            Comparison<ScStorage.Slot> order = ScStorage.Compare;
            if (sorted) order = (a, b) => { int c = ItemStackGrid.CompareForSort(a.Stack, b.Stack); return c != 0 ? c : ScStorage.Compare(a, b); };
            live.Sort(order);
            aside.Sort(order);
            asideMap = aside.Count > 0 ? aside.ToArray() : null;
            asideStore = null;
            if (aside.Count > 0)
            {
                asideStore = new ItemStack[aside.Count];
                for (int k = 0; k < aside.Count; k++) asideStore[k] = aside[k].Stack.Clone();
            }
            int cols = Math.Max(1, ViewCols);
            int rowsCap = Math.Max(1, RowsCap);
            int cap = cols * rowsCap;
            int[] areas = new int[live.Count];
            for (int i = 0; i < live.Count; i++) areas[i] = GridDrawn ? Math.Min(ScStorage.AreaOf(live[i].Stack), cap) : 1;
            int lastArea;
            List<int> starts = PageStarts(areas, cap, out lastArea);
            int free = ScStorage.FreeFor(GridDrawn);
            int shown = Math.Max(0, Math.Min(free, cap - lastArea));
            if (shown == 0 && free > 0 && live.Count > 0)
            {
                // the last page is full: a page of free cells of its own
                starts.Add(live.Count);
                lastArea = 0;
                shown = Math.Min(free, cap);
            }
            HiddenCells = Math.Max(0, free - shown);
            int pages = starts.Count;
            int rows = pages > 1 ? rowsCap : Mathf.Clamp((lastArea + shown + cols - 1) / cols, 1, rowsCap);
            pageCells = cols * rows;
            int total = pageCells * pages;
            map = new ScStorage.Slot[total];
            store = new ItemStack[total];
            for (int g = 0; g < total; g++) store[g] = ItemStack.Empty.Clone();
            for (int p = 0; p < pages; p++)
            {
                int from = starts[p], to = p + 1 < pages ? starts[p + 1] : live.Count;
                for (int k = from; k < to; k++)
                {
                    int g = p * pageCells + (k - from);
                    map[g] = live[k];
                    store[g] = live[k].Stack.Clone();
                }
            }
            dirty.Clear();
            dirtySet.Clear();
            byHand.Clear();
            laidOut = total;
            Page = Mathf.Clamp(_wanted >= 0 && _wanted < Pages ? _wanted : _page, 0, Pages - 1);
            LoadPage();
        }

        /// <summary>Where each page starts in the stacks: a page takes stacks while their areas fit its cap (one stack at
        /// least). lastArea: the area the last page holds. Static for the harness (lp1h).</summary>
        internal static List<int> PageStarts(int[] _areas, int _cap, out int lastArea)
        {
            var starts = new List<int> { 0 };
            int area = 0;
            for (int i = 0; i < _areas.Length; i++)
            {
                if (area > 0 && area + _areas[i] > _cap)
                {
                    starts.Add(i);
                    area = 0;
                }
                area += _areas[i];
            }
            lastArea = area;
            return starts;
        }

        /// <summary>The window's grid takes the page shown, from the store, with the mirror off. Only while the window is
        /// closed (Rebuild before the view opens, ScStorage.Turn): the grid is never rewritten under an open window.</summary>
        private void LoadPage()
        {
            int cols = Math.Max(1, ViewCols);
            int rows = Math.Max(1, pageCells / cols);
            var stacks = new ItemStack[pageCells];
            for (int k = 0; k < pageCells; k++)
            {
                int g = Off + k;
                stacks[k] = g < store.Length && store[g] != null ? store[g].Clone() : ItemStack.Empty.Clone();
            }
            quiet = true;
            try
            {
                SetContainerSize(new Vector2i(cols, rows), false);
                ItemGrid.SetItems(stacks, false);
                ItemGrid.SetSlotLocks(null);
            }
            finally
            {
                quiet = false;
            }
        }

        /// <summary>The page shown goes back into the store (before another is loaded).</summary>
        private void SavePage()
        {
            int n = Math.Min(pageCells, ItemGrid.Length);
            for (int k = 0; k < n; k++)
            {
                int g = Off + k;
                if (g < store.Length) store[g] = ItemGrid[k].Clone();
            }
        }

        /// <summary>A layout with one more page of empty cells (AddItemLinked: no empty cell left on any page while the boxes
        /// still have room). Nothing on the page shown moves. Returns the new page's first cell.</summary>
        private int AddPage()
        {
            if (Pages == 1 && pageCells < Math.Max(1, ViewCols) * Math.Max(1, RowsCap))
            {
                // one page shorter than a full page: the next page is a full one, so this one becomes full too (padded
                // in the store; the window shows it padded from the next time it opens)
                int full = Math.Max(1, ViewCols) * Math.Max(1, RowsCap);
                Resize(full);
                pageCells = full;
            }
            int first = Pages * pageCells;
            Resize(first + pageCells);
            return first;
        }

        private void Resize(int _n)
        {
            int old = map.Length;
            if (_n <= old) return;
            Array.Resize(ref map, _n);
            Array.Resize(ref store, _n);
            for (int g = old; g < _n; g++) store[g] = ItemStack.Empty.Clone();
        }

        /// <summary>
        /// Drops the empty pages past _n again - pages AddPage added for deposits that were refused (the host's at once, a
        /// client's in Refuse or Accept). Round LP1-F1: only whole pages from the end, only past the last cell that holds
        /// anything, is mapped or is changed, and never the page shown or a cell its window draws - so the window can never
        /// show a cell past the layout (a change there would have had no cell to go to).
        /// </summary>
        private void TrimTo(int _n)
        {
            int per = Math.Max(1, pageCells);
            int keep = Math.Max(_n, Off + Math.Max(per, ItemGrid.Length));
            for (int g = map.Length - 1; g >= keep; g--)
            {
                if (map[g] != null || dirtySet.Contains(g) || (store[g] != null && !store[g].IsEmpty()))
                {
                    keep = g + 1;
                    break;
                }
            }
            keep = (keep + per - 1) / per * per;
            if (keep <= 0 || keep >= map.Length) return;
            Array.Resize(ref map, keep);
            Array.Resize(ref store, keep);
        }

        /// <summary>Round LP1-F1: the layout grows by whole pages to hold cell _g (a change is never dropped for want of a
        /// cell).</summary>
        private void Cover(int _g)
        {
            if (_g < map.Length || IsAside(_g)) return;         // round LP2: an aside cell is no page's (Rebuild made it)
            int per = Math.Max(1, pageCells);
            Resize((_g / per + 1) * per);
        }

        /// <summary>A deposit kept in a cell of another page: told once this frame (Pump), with every other page the frame's
        /// deposits went to. Round LP2: one the loot tab hides (an aside cell, or a cell whose stack the tab does not show) is
        /// told as hidden instead - never as a page that does not show it.</summary>
        private void NoteStored(int _g)
        {
            if (_g < 0) return;
            if (IsAside(_g) || !TabMatches(At(_g)))
            {
                storedAside = true;
                return;
            }
            if (OnPage(_g)) return;
            int pg = PageOf(_g) + 1;
            int at = storedPages.BinarySearch(pg);
            if (at < 0) storedPages.Insert(~at, pg);
        }

        /// <summary>Round LP2 (review LOW-1): whether a cell's change is a stack put in by hand (_hand: a drop or a swap in the
        /// window) that the loot tab hides - an item new to that cell (_was: the stack of the box slot behind it, null for a
        /// deposit). Such a change is told as hidden once a box has it (Accept), as NoteStored tells SC's own deposits. Never for
        /// a stack the tab shows: a stack moved within the view was picked up where the tab showed it.</summary>
        private bool PutHidden(bool _hand, ItemStack _now, ItemStack _was)
        {
            if (!_hand || !TabOn || _now == null || _now.IsEmpty() || TabMatches(_now)) return false;
            return _was == null || _was.IsEmpty() || _was.itemValue == null || _now.itemValue == null
                   || _was.itemValue.type != _now.itemValue.type;
        }

        /// <summary>
        /// Round LP1: a page turn, made by ScStorage.Turn with the window closed: the page shown goes to the store and the
        /// page asked for comes out of it (WantPage), or the view is laid out afresh (LayoutWanted). Every cell keeps its
        /// index in the layout, so changes on their way land where they belong whichever page shows. Round LP1-F1: a page asked
        /// while the layout waited is the new layout's page when it has that page (Rebuild's _wanted).
        /// </summary>
        internal void ApplyTurn()
        {
            ReturnStrays();
            if (LayoutWanted)
            {
                int wanted = WantPage;
                LayoutWanted = false;
                WantPage = -1;
                Rebuild(layoutPage, wanted);
                return;
            }
            int to = WantPage;
            WantPage = -1;
            if (to < 0) return;
            SavePage();
            Page = Mathf.Clamp(to, 0, Pages - 1);
            LoadPage();
        }

        /// <summary>A turn is waiting: a page other than the one shown, or a new layout.</summary>
        internal bool TurnWanted { get { return LayoutWanted || (WantPage >= 0 && WantPage != Page); } }

        /// <summary>Asks for page _page (clamped; ScStorage.Turn makes it). Round LP1-F1: the page shown is no page asked (a
        /// Prev and a Next before the turn cancel out, and a later layout does not take it as a page asked).</summary>
        internal void AskPage(int _page)
        {
            int to = Mathf.Clamp(_page, 0, Pages - 1);
            WantPage = to == Page ? -1 : to;
        }

        /// <summary>Asks for a new layout on page _page (ScStorage.Turn makes it once no change is on its way).</summary>
        internal void AskLayout(int _page)
        {
            LayoutWanted = true;
            layoutPage = Math.Max(0, _page);
        }

        /// <summary>
        /// The window's search changed (vanilla's text or category filter; ScStoragePages hears the window's own
        /// SearchFiltersChanged): the stacks that match are laid out from page 1, across every page. Cleared, the view goes back
        /// to every stack, on the page it showed before the search. The same key again (the window opened again) changes nothing.
        /// </summary>
        internal void SetFilter(string _key, XUiC_ContainerStandardControls.MatchesFiltersDelegate _filter)
        {
            _key = _key ?? "";
            if (_key == FilterKey) { filter = _filter ?? filter; return; }
            bool was = FilterOn;
            FilterKey = _key;
            filter = _key.Length > 0 ? _filter : null;
            Refilter(was);
        }

        /// <summary>
        /// Round LP2: AshfallUI's loot tab changed (ScStoragePages.Pump compares LootTabs.Current with TabKey every frame): the
        /// stacks the tab shows are laid out from page 1, across every page, the others aside. Back to All with no search on,
        /// the view goes back to every stack on the page it showed before the filter, as clearing the search does. The same
        /// tab again changes nothing.
        /// </summary>
        internal void SetTab(string _key)
        {
            _key = ScLootTabs.IsAll(_key) ? ScLootTabs.All : _key;
            if (string.Equals(_key, ScLootTabs.IsAll(TabKey) ? ScLootTabs.All : TabKey, StringComparison.Ordinal)) return;
            bool was = FilterOn;
            TabKey = _key;
            Refilter(was);
        }

        /// <summary>
        /// Round LP2: the layout's filter (the search, the tab) changed: a filter on lays out from page 1; none any more, the
        /// page shown before the first filter came on (pageBeforeFilter, shared by the search and the tab: a change from one
        /// filter to another keeps it). Static rules for the harness: FilterPage. A page asked before the change (Prev / Next
        /// on the old layout, not turned yet) goes: only one asked after it is the new layout's page (Rebuild's _wanted).
        /// </summary>
        private void Refilter(bool _was)
        {
            int page = FilterPage(_was, FilterOn, PageAhead, ref pageBeforeFilter);
            WantPage = -1;
            AskLayout(page);
        }

        /// <summary>Round LP2: the page the view shows - or, with a new layout still waiting for the last moves, the page that
        /// layout goes to. A filter change starts from it (Refilter), and Refresh keeps it (review LOW-2).</summary>
        internal int PageAhead { get { return LayoutWanted ? layoutPage : Page; } }

        /// <summary>Round LP2: the page a filter change lays out on (see Refilter); _before is the page kept for "no filter"
        /// again. Static for the harness (lp2h).</summary>
        internal static int FilterPage(bool _was, bool _on, int _page, ref int _before)
        {
            if (!_was && _on) _before = _page;
            return _on ? 0 : (_was ? _before : _page);
        }

        /// <summary>The window's search test in use (null: none) - Refresh hands it to the view it asks for.</summary>
        internal XUiC_ContainerStandardControls.MatchesFiltersDelegate FilterTest { get { return filter; } }

        /// <summary>Round LP2: the page shown before the filter came on (Refresh hands it to the view it asks for).</summary>
        internal int PageBeforeFilter { get { return pageBeforeFilter; } }

        /// <summary>A fresh view (Refresh's) starts with the last one's search, before its first Rebuild.</summary>
        internal void StartFilter(string _key, XUiC_ContainerStandardControls.MatchesFiltersDelegate _filter)
        {
            FilterKey = _key ?? "";
            filter = FilterKey.Length > 0 ? _filter : null;
            if (filter == null) FilterKey = "";
        }

        /// <summary>Round LP2: a fresh view starts with the loot tab in use now (a tab picked in any container: one choice for
        /// all of them), before its first Rebuild.</summary>
        internal void StartTab(string _key)
        {
            TabKey = ScLootTabs.IsAll(_key) ? ScLootTabs.All : _key;
        }

        /// <summary>
        /// Round LP2: the page Refresh's fresh view opens on, after StartFilter and StartTab: the last view's page, with the
        /// page it kept for "no filter" again - unless the tab changed since Refresh was pressed (a tab click while Refresh
        /// waited for the last moves), which lays out as that change would have: from page 1, or back on the page before the
        /// filter when none is on any more.
        /// </summary>
        internal int StartPage(int _page, int _before, string _tab)
        {
            pageBeforeFilter = Math.Max(0, _before);
            string was = ScLootTabs.IsAll(_tab) ? ScLootTabs.All : _tab;
            string now = ScLootTabs.IsAll(TabKey) ? ScLootTabs.All : TabKey;
            if (string.Equals(was, now, StringComparison.Ordinal)) return Math.Max(0, _page);
            bool wasOn = (FilterKey ?? "").Length > 0 || !ScLootTabs.IsAll(was);
            return FilterPage(wasOn, FilterOn, Math.Max(0, _page), ref pageBeforeFilter);
        }

        /// <summary>Whether a stack is laid out: every stack with no search on, else what the window's search takes.</summary>
        private bool Matches(ItemStack _s)
        {
            if (filter == null) return true;
            try { return filter(_s); }
            catch (Exception e) { ScLog.Once("linked-filter", e); return true; }
        }

        /// <summary>Round LP2: whether a stack shows under the layout's loot tab (every stack with none, or without AshfallUI's
        /// LootTabs).</summary>
        private bool TabMatches(ItemStack _s)
        {
            return ScLootTabs.Matches(_s, TabKey);
        }

        /// <summary>
        /// The cells the view should have right now on the page shown, for RE Inventory 3.3+ (the bridge's cell limit, asked on
        /// every layout; it does not draw the cells past it): the page's stacks' area plus the boxes' free room, at most the
        /// page, at least 1 because 0 = no limit (vanilla's grid). A whole page of stacks shows a whole page; the last page
        /// shows its stacks and the free room the boxes have, not the padding of its last row (user, 2026-10-30).
        /// </summary>
        public int CellsNow()
        {
            if (!GridDrawn) return 0;
            int cap = Math.Max(1, pageCells);
            int used = 0;
            int n = Math.Min(pageCells, ItemGrid.Length);
            for (int k = 0; k < n; k++)
            {
                ScStorage.Slot s = MapAt(Off + k);
                if (s != null && s.Stack != null && !s.Stack.IsEmpty()) used += Math.Min(ScStorage.AreaOf(s.Stack), cap);
            }
            return Mathf.Clamp(used + ScStorage.FreeFor(GridDrawn), 1, cap);
        }

        /// <summary>Stacks on the page shown and empty cells there (scl storage stats).</summary>
        internal void PageCounts(out int stacks, out int empty)
        {
            stacks = 0;
            empty = 0;
            int n = Math.Min(pageCells, ItemGrid.Length);
            for (int k = 0; k < n; k++)
            {
                if (ItemGrid[k].IsEmpty()) empty++;
                else stacks++;
            }
        }

        private ScStorage.Slot MapAt(int _idx)
        {
            if (IsAside(_idx))
            {
                int k = _idx - AsideBase;
                return asideMap != null && k < asideMap.Length ? asideMap[k] : null;
            }
            return _idx >= 0 && _idx < map.Length ? map[_idx] : null;
        }

        /// <summary>Sets the box slot behind a cell of the layout. Round LP2: an aside cell only if Rebuild made it (no deposit
        /// ever goes aside: FreeCell finds cells on the pages).</summary>
        private void SetMap(int _idx, ScStorage.Slot _s)
        {
            if (_idx < 0) return;
            if (IsAside(_idx))
            {
                int k = _idx - AsideBase;
                if (asideMap != null && k < asideMap.Length) asideMap[k] = _s;
                return;
            }
            if (_idx >= map.Length) Resize(_idx + 1);
            map[_idx] = _s;
        }

        /// <summary>The cell of the layout a box slot is shown in, -1 when none. Round LP2: or its aside cell.</summary>
        private int CellOf(ScStorage.Slot _s)
        {
            if (_s == null) return -1;
            for (int i = 0; i < map.Length; i++) if (ReferenceEquals(map[i], _s)) return i;
            for (int k = 0; k < AsideCount; k++) if (ReferenceEquals(asideMap[k], _s)) return AsideBase + k;
            return -1;
        }

        /// <summary>A box slot whose content is unknown until the batch in flight is answered. Round MP3 (review storage m2): a batch
        /// held at the player's death counts too - it is sent again after the respawn, so a push must not overwrite its cells
        /// (the player would keep what they took and the box's new content would show as well).</summary>
        private bool InFlight(ScStorage.Slot _s)
        {
            if (_s == null) return false;
            if (flight != null)
                for (int i = 0; i < flight.Changes.Count; i++) if (ReferenceEquals(flight.Changes[i].Slot, _s)) return true;
            if (held != null)
                for (int i = 0; i < held.Changes.Count; i++) if (ReferenceEquals(held.Changes[i].Slot, _s)) return true;
            return false;
        }

        /// <summary>A backed cell whose box slot is known (not changed here, not in flight).</summary>
        private bool Settled(int _idx)
        {
            ScStorage.Slot s = MapAt(_idx);
            return s != null && s.Index >= 0 && s.Stack != null && !dirtySet.Contains(_idx) && !InFlight(s);
        }

        /// <summary>Writes a cell of the layout with the mirror off (nothing is sent for it): on the page shown into the window's
        /// grid (one cell, as every answer of the server's and every other player's change did before), elsewhere into the
        /// store.</summary>
        private void SetQuiet(int _idx, ItemStack _stack)
        {
            ItemStack v = _stack != null && !_stack.IsEmpty() ? _stack.Clone() : null;
            if (IsAside(_idx))
            {
                // round LP2: an aside cell (no window shows it)
                int k = _idx - AsideBase;
                if (asideStore != null && k < asideStore.Length) asideStore[k] = v ?? ItemStack.Empty.Clone();
                return;
            }
            if (OnPage(_idx))
            {
                quiet = true;
                try { ItemGrid.SetItem(_idx - Off, v); }
                finally { quiet = false; }
                return;
            }
            if (_idx >= 0 && _idx < store.Length) store[_idx] = v ?? ItemStack.Empty.Clone();
        }

        // ---- the window's changes ----

        /// <summary>
        /// A cell changed (the grid's SlotChanged): round MP3, it is only marked. The pump sends the frame's changed cells as one
        /// batch after the window has finished the click - vanilla moves the cursor and the cell in either order, in one call,
        /// so only then do the cell and the cursor agree. Any exception is caught: this runs inside the window's own write.
        /// </summary>
        private void OnViewSlotChanged(int _idx)
        {
            if (quiet) return;
            try
            {
                // round LP1: the grid holds the page shown - its cell _idx is the layout's Off + _idx
                if (_idx < 0) return;
                if (_idx >= pageCells)
                {
                    // round LP1-F1: a cell past the page (a grid something else made longer): what landed there goes back to
                    // the player once the window is done (Pump) - never dropped, never sent as another page's cell
                    if (!stray.Contains(_idx)) stray.Add(_idx);
                    return;
                }
                int g = Off + _idx;
                Cover(g);           // round LP1-F1: the layout always has the cell (never "changed past the layout - not sent")
                MarkDirty(g);
                byHand.Add(g);      // round LP2 (review LOW-1): the window's own change - a drop or a swap, never SC's write
            }
            catch (Exception e)
            {
                ScLog.Once("linked-slotchanged", e);
            }
        }

        private void MarkDirty(int _idx)
        {
            if (dirtySet.Add(_idx)) dirty.Add(_idx);
        }

        /// <summary>Round LP1-F1: what landed in the window's grid past the page goes back to the player
        /// (ScItemTx.GiveToLocal through Settle: the bag, else at their feet) and the cell is emptied with the mirror off -
        /// nothing reaches a box.</summary>
        private void ReturnStrays()
        {
            if (stray.Count == 0) return;
            var back = new List<ItemStack>();
            for (int n = 0; n < stray.Count; n++)
            {
                int k = stray[n];
                if (k < pageCells || k >= ItemGrid.Length) continue;
                ItemStack here = ItemGrid[k];
                if (here == null || here.IsEmpty()) continue;
                back.Add(here.Clone());
                quiet = true;
                try { ItemGrid.SetItem(k, null); }
                finally { quiet = false; }
            }
            stray.Clear();
            if (back.Count == 0) return;
            ScLog.Warn("linked storage: " + back.Count + " stack(s) put past the page's " + pageCells + " cells went back to the player");
            Settle(back, new List<ItemStack>());
            Notify();
        }

        private void Notify()
        {
            try { if (Parent != null) Parent.NotifyListeners(); }
            catch (Exception e) { ScLog.Once("linked-notify", e); }
        }

        /// <summary>Round LP2: the tell for a deposit the loot tab hides. The row is DRAFT text, AWAITING APPROVAL (round LP2):
        /// "Stored, but this loot tab hides it. Pick All items to see it."</summary>
        internal const string StoredHiddenKey = "scStorageStoredHidden";

        private static void TellStored(EntityPlayerLocal _p, List<int> _pages)
        {
            string key;
            object[] args = StoredTell(_pages, out key);
            if (args != null) ScCommunity.TellKey(_p, key, "", args);
        }

        /// <summary>Round LP1-F1: the tell for the pages a frame's deposits went to (1-based, in order): "Stored on page 3."
        /// (scStorageStoredOnPage), or "Stored on pages 3 and 5." / "Stored on pages 2, 3 and 5." (scStorageStoredOnPages: {0}
        /// every page but the last, joined by ", "; {1} the last). Null when none. Static for the harness (lp1h).</summary>
        internal static object[] StoredTell(List<int> _pages, out string _key)
        {
            _key = null;
            if (_pages == null || _pages.Count == 0) return null;
            if (_pages.Count == 1)
            {
                _key = "scStorageStoredOnPage";
                return new object[] { _pages[0] };
            }
            _key = "scStorageStoredOnPages";
            return new object[] { string.Join(", ", _pages.GetRange(0, _pages.Count - 1).ConvertAll(x => x.ToString()).ToArray()), _pages[_pages.Count - 1] };
        }

        private static void Tell(string key, string sound = "ui_denied")
        {
            EntityPlayerLocal p = ScCommunity.LocalPlayer;
            // round MP4 (part: tells): this file's tells go by localization key (ScCommunity.TellKey / ScPlayers.TellCommunityKey), so each player reads them in their own language
            if (p != null && !string.IsNullOrEmpty(key)) ScCommunity.TellKey(p, key, sound);
        }

        /// <summary>The view shows this container in the loot window (vanilla's looting window or SC's own).</summary>
        internal bool IsShown()
        {
            try
            {
                EntityPlayerLocal p = ScCommunity.LocalPlayer;
                if (p == null || p.PlayerUI == null || p.PlayerUI.windowManager == null || p.PlayerUI.xui == null) return false;
                return ShownIn(p, XUiC_LootWindowGroup.ID) || ShownIn(p, ScStorage.OwnWindowGroup);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private bool ShownIn(EntityPlayerLocal p, string group)
        {
            if (!p.PlayerUI.windowManager.IsWindowOpen(group)) return false;
            XUiC_LootWindowGroup lg = p.PlayerUI.xui.FindWindowGroupByName(group) as XUiC_LootWindowGroup;
            return lg != null && ReferenceEquals(lg.te, this);
        }

        // ---- batches ----

        /// <summary>
        /// Once a frame (ScStorage.Pump): with no batch in flight, every changed cell goes as one batch. The host is answered
        /// at once, so it sends again while cells are left (a settle can mark some). A batch never answered is given up.
        /// </summary>
        internal void Pump(float now)
        {
            try
            {
                ReturnStrays();
                if (storedPages.Count > 0)
                {
                    // round LP1: where the frame's deposits went when it is not the page shown; round LP1-F1: every page they
                    // went to ("Stored on pages 3 and 5.")
                    EntityPlayerLocal pl = ScCommunity.LocalPlayer;
                    if (pl != null && !Closed) TellStored(pl, storedPages);
                    storedPages.Clear();
                }
                if (storedAside)
                {
                    // round LP2: a deposit of this frame the loot tab hides - stored, but no page of this layout shows it (it
                    // shows once the tab is All again); vanilla's tooltips queue, so it follows a page tell of the same frame
                    storedAside = false;
                    EntityPlayerLocal pl = ScCommunity.LocalPlayer;
                    if (pl != null && !Closed) ScCommunity.TellKey(pl, StoredHiddenKey, "");
                }
                for (int guard = 0; guard < 8; guard++)
                {
                    if (flight != null)
                    {
                        if (now - flight.At > FlightTimeout) GiveUp();
                        return;
                    }
                    if (held != null)
                    {
                        // the batch refused at the player's death: again once they are alive (the server held the view)
                        EntityPlayerLocal p = ScCommunity.LocalPlayer;
                        Flight h = held;
                        if (p != null && !p.IsDead())
                        {
                            held = null;
                            Transmit(h.Changes, null);
                            continue;
                        }
                        if (now - heldSince > DeathHoldSeconds)
                        {
                            held = null;
                            Refuse(h, null);
                        }
                        return;
                    }
                    // round LP1: Sort's new layout waits in LayoutWanted (ScStorage.Turn, once nothing is on its way)
                    if (dirty.Count == 0) return;
                    if (!SendDirty()) return;
                }
            }
            catch (Exception e)
            {
                ScLog.Once("linked-pump", e);
            }
        }

        /// <summary>Builds the batch from the changed cells and sends it. False when none of them changed after all.</summary>
        private bool SendDirty()
        {
            var cells = dirty.ToArray();
            dirty.Clear();
            dirtySet.Clear();
            var changes = new List<Change>();
            List<int> again = null;         // round MP3 (review storage M1): swapped cells, sent again as deposits once this batch is answered
            List<int> againByHand = null;   // round LP2 (review LOW-1): those of them the window changed (byHand again for that send)
            bool notify = false;
            for (int n = 0; n < cells.Length; n++)
            {
                int i = cells[n];
                bool hand = byHand.Remove(i);   // round LP2 (review LOW-1): the window's own change, not SC's deposit (NoteStored tells those)
                if (i < 0) continue;
                Cover(i);                       // round LP1-F1: never skipped for want of a cell
                ItemStack now = At(i);
                ScStorage.Slot s = MapAt(i);
                bool backed = s != null && s.Index >= 0 && s.Stack != null && !s.Stack.IsEmpty();
                if (!backed)
                {
                    // no box slot behind it (or one a take emptied): what lands here is a deposit - the first box with room, as
                    // before - never a write into the emptied slot past the grid bridge's footprint test
                    if (s != null) SetMap(i, null);
                    if (now.IsEmpty()) continue;
                    // round LP1: no cap past which a cell cannot be drawn any more - every cell is on a page (the old
                    // ShowLimit refusal went with the one long grid; round LP1-F1: its tell's row is gone too)
                    string dep = Code(now);         // round MP3 (review storage m9): never null on the host
                    if (dep == null) { RefuseLocal(i, "scStorageTooLarge"); notify = true; continue; }
                    var placeholder = new ScStorage.Slot { Pos = Vector3i.zero, Index = -1, Stack = ItemStack.Empty.Clone(), Code = "" };
                    SetMap(i, placeholder);
                    changes.Add(new Change { Slot = placeholder, Deposit = true, New = dep, Hidden = PutHidden(hand, now, null) });
                    continue;
                }
                string code = Code(now);
                if (code == null)
                {
                    // too large to send (an item with a huge payload): the cell goes back to its box's content, the player's side too
                    var back = new List<ItemStack> { now.Clone() };
                    var owed = new List<ItemStack> { s.Stack.Clone() };
                    SetQuiet(i, s.Stack);
                    Settle(back, owed);
                    Tell("scStorageTooLarge");
                    notify = true;
                    continue;
                }
                if (string.Equals(code, s.Code, StringComparison.Ordinal)) continue;     // back to what the box holds: nothing to send
                if (ScStorage.RoomInCells && !now.IsEmpty() && now.itemValue != null && s.Stack.itemValue != null
                    && now.itemValue.type != s.Stack.itemValue.type)
                {
                    // round MP3 (review storage M1): a DIFFERENT item in a backed cell - RE Inventory's swap writes the old stack's
                    // cell empty and the new one into it in one call, one dirty cell by the pump. Written as one compare-and-set it
                    // skipped the footprint test and could put a box past its grid. With the grid bridge on the server it goes the
                    // way it went before round MP3 (two writes: the take unmapped the cell, the drop was a deposit): the old stack
                    // leaves its slot in this batch, and once that is answered the cell (still holding the new item, its slot now
                    // empty) goes as a deposit, into the first box whose grid seats it - refused, it comes back to the player.
                    // Refused here, the cell is put back and settled as any refused change (the cell stays mapped to the old slot).
                    // Without the bridge a slot is a slot and the swap stays one compare-and-set into the same slot, as before.
                    changes.Add(new Change { Slot = s, Expect = s.Code ?? "", New = "" });
                    if (again == null) again = new List<int>();
                    again.Add(i);
                    if (hand)
                    {
                        if (againByHand == null) againByHand = new List<int>();
                        againByHand.Add(i);
                    }
                    continue;
                }
                changes.Add(new Change { Slot = s, Expect = s.Code ?? "", New = code, Hidden = PutHidden(hand, now, s.Stack) });
            }
            byHand.Clear();                 // every cell the window changed was in this batch (dirty holds them all)
            if (notify) Notify();
            if (changes.Count == 0) return false;
            if (again != null) for (int a = 0; a < again.Count; a++) MarkDirty(again[a]);
            if (againByHand != null) for (int a = 0; a < againByHand.Count; a++) byHand.Add(againByHand[a]);
            Transmit(changes, null);
            return true;
        }

        /// <summary>
        /// Sends a batch (in parts of ScStorageServer.PartEntries; the server judges it at the last part) and keeps it in flight.
        /// onAnswer replaces the usual answer (OnAnswer) - the host's ask-first paths; on the host it runs before this returns.
        /// </summary>
        private void Transmit(List<Change> changes, Action<Flight, ScActionReply> onAnswer)
        {
            var f = new Flight { Id = ++nextBatch, At = Time.unscaledTime, Changes = changes };
            flight = f;
            int per = ScStorageServer.PartEntries;
            int parts = Math.Max(1, (changes.Count + per - 1) / per);
            for (int part = 0; part < parts; part++)
            {
                int from = part * per, n = Math.Min(per, changes.Count - from);
                var ints = new int[ScStorageServer.HeadInts + n * ScStorageServer.EntryInts];
                var strs = new string[2 * n];
                ints[0] = Session; ints[1] = f.Id; ints[2] = part; ints[3] = parts;
                for (int k = 0; k < n; k++)
                {
                    Change c = changes[from + k];
                    int o = ScStorageServer.HeadInts + k * ScStorageServer.EntryInts;
                    ints[o] = c.Deposit ? ScStorageServer.FlagDeposit : 0;
                    ints[o + 1] = c.Slot.Pos.x; ints[o + 2] = c.Slot.Pos.y; ints[o + 3] = c.Slot.Pos.z;
                    ints[o + 4] = c.Slot.Index;
                    strs[2 * k] = c.Deposit ? c.New : c.Expect;
                    strs[2 * k + 1] = c.Deposit ? "" : c.New;
                }
                Action<ScActionReply> cb = null;
                if (part == parts - 1)
                {
                    if (onAnswer != null) cb = r => { if (ReferenceEquals(flight, f)) flight = null; onAnswer(f, r); };
                    else cb = r => OnAnswer(f, r);
                }
                ScActions.Request(ScStorageServer.OpCells, ints, strs, cb);
            }
        }

        /// <summary>The server's answer to a batch from the pump: accepted, or refused and put back.</summary>
        private void OnAnswer(Flight f, ScActionReply r)
        {
            try
            {
                if (!ReferenceEquals(flight, f)) return;         // given up meanwhile
                flight = null;
                ScStorage.Slot[] res;
                bool hasRes = ScStorageServer.ParseResults(r.HintStr("res", null), f.Changes.Count, out res);
                if (r.HasHint("fs") && ReferenceEquals(ScStorage.Current, this)) ScStorage.SetFree(r.HintInt("fs"), r.HintInt("fc", -1));
                if (r.Ok)
                {
                    if (!hasRes)
                    {
                        // a server of this protocol always answers res: without it the view cannot know where a deposit went
                        ScLog.Err("linked storage: the server took batch " + f.Id + " without saying where - the view closes");
                        dirty.Clear();
                        dirtySet.Clear();
                        byHand.Clear();
                        ScStorage.CloseWindowOf(this);
                        return;
                    }
                    // round MP3 (review storage m10): a deposit the server found no room for came back on its own - say why
                    if (Accept(f, res) > 0 && !string.IsNullOrEmpty(r.Message)) Tell(r.Message, string.IsNullOrEmpty(r.Sound) ? "ui_denied" : r.Sound);
                    makeGood = 0;
                    return;
                }
                if (r.Message == "scActionDead")
                {
                    // ScActions refuses a dead player before the handler runs: nothing was written. Sent again after the respawn.
                    held = f;
                    heldSince = Time.unscaledTime;
                    if (ScConfig.Verbose) ScLog.Verbose("linked storage: batch " + f.Id + " held until the respawn (the server refused it: dead)");
                    return;
                }
                Refuse(f, hasRes ? res : null);
                if (!string.IsNullOrEmpty(r.Message)) Tell(r.Message, r.Sound);
            }
            catch (Exception e)
            {
                ScLog.Once("linked-answer", e);
            }
        }

        /// <summary>
        /// Accepted: each slot takes the server's code; a deposit learns its box and slot; an emptied slot leaves its cell. Round
        /// MP3 (review storage m10): a deposit answered "-" was not placed (no box had room) while the rest was written - its cell is
        /// emptied and whatever the cell holds now goes back to the player (none of it reached a box: the deposit, and anything
        /// changed on that cell since). Returns how many deposits came back.
        /// </summary>
        private int Accept(Flight f, ScStorage.Slot[] res)
        {
            bool current = ReferenceEquals(ScStorage.Current, this);
            List<ItemStack> back = null;
            int returned = 0;
            for (int k = 0; k < f.Changes.Count; k++)
            {
                Change c = f.Changes[k];
                ScStorage.Slot r = res[k];
                ScStorage.Slot s = c.Slot;
                if (c.Deposit && r.Code == ScStorageServer.ResNotPlaced)
                {
                    returned++;
                    int dc = CellOf(s);
                    if (!IsCell(dc)) continue;
                    ItemStack here = At(dc).Clone();
                    if (!here.IsEmpty())
                    {
                        if (back == null) back = new List<ItemStack>();
                        back.Add(here);
                    }
                    SetMap(dc, null);
                    SetQuiet(dc, null);
                    if (dirtySet.Remove(dc)) dirty.Remove(dc);       // its pending change (if any) went back with it
                    byHand.Remove(dc);
                    continue;
                }
                // round LP2 (review LOW-1): a stack put in by hand that the loot tab hides is in a box now - told once (Pump)
                if (c.Hidden) storedAside = true;
                if (c.Deposit)
                {
                    s.Pos = r.Pos;
                    s.Index = r.Index;
                    if (current && !ScStorage.Slots.Contains(s))
                    {
                        // an older entry for that box slot (emptied since, no longer in a cell) would count twice in the strip
                        ScStorage.Slots.RemoveAll(o => !ReferenceEquals(o, s) && o.Pos == s.Pos && o.Index == s.Index && CellOf(o) < 0);
                        ScStorage.Slots.Add(s);
                    }
                }
                bool gone = r.Code == ScStorageServer.ResGone;
                s.Code = gone ? "" : r.Code;
                s.Stack = gone ? ItemStack.Empty.Clone() : StackOf(r.Code);
                int cell = CellOf(s);
                if (cell >= 0 && s.Stack.IsEmpty() && At(cell).IsEmpty() && !dirtySet.Contains(cell)) SetMap(cell, null);
            }
            if (back != null)
            {
                Settle(back, new List<ItemStack>());
                Notify();
            }
            if (returned > 0) TrimTo(laidOut);          // round LP1-F1: a page added for a deposit no box took goes again
            return returned;
        }

        /// <summary>
        /// Refused: the server wrote nothing. Every cell this batch touched and every cell changed since goes back to its box slot
        /// as it is now (res; without it, as the view last knew it), and the player gets back what those cells' changes moved:
        /// what the cells hold here returns to them, what the cells showed before is taken back from their cursor and inventory.
        /// </summary>
        private void Refuse(Flight f, ScStorage.Slot[] res)
        {
            var cells = new List<int>();
            var now = new Dictionary<ScStorage.Slot, string>();
            var expect = new Dictionary<ScStorage.Slot, string>();
            for (int k = 0; k < f.Changes.Count; k++)
            {
                Change c = f.Changes[k];
                int cell = CellOf(c.Slot);
                if (cell >= 0 && !cells.Contains(cell)) cells.Add(cell);
                if (!c.Deposit && res != null) now[c.Slot] = res[k].Code;
                if (!c.Deposit && !expect.ContainsKey(c.Slot)) expect[c.Slot] = c.Expect ?? "";
            }
            for (int i = 0; i < dirty.Count; i++) if (!cells.Contains(dirty[i])) cells.Add(dirty[i]);
            dirty.Clear();
            dirtySet.Clear();
            byHand.Clear();
            var back = new List<ItemStack>();
            var owed = new List<ItemStack>();
            for (int n = 0; n < cells.Count; n++)
            {
                int i = cells[n];
                if (i < 0) continue;
                Cover(i);                       // round LP1-F1: never skipped for want of a cell
                ScStorage.Slot s = MapAt(i);
                ItemStack here = At(i).Clone();
                bool real = s != null && s.Index >= 0;
                ItemStack before = real && s.Stack != null ? s.Stack.Clone() : ItemStack.Empty.Clone();
                // round MP3 (review storage m2): a slot of this batch is owed as the batch saw it (its Expect), whatever reached
                // Slot.Stack since - a push while the batch was held at a death made the take look settled, and doubled it
                string ex;
                if (real && expect.TryGetValue(s, out ex)) before = StackOf(ex);
                if (!here.IsEmpty()) back.Add(here);
                if (!before.IsEmpty()) owed.Add(before);
                ItemStack show = ItemStack.Empty.Clone();
                if (real)
                {
                    string code;
                    if (now.TryGetValue(s, out code))
                    {
                        // its box as it is now; a box gone or out of reach (locked, opened) leaves the view
                        bool gone = code == ScStorageServer.ResGone;
                        s.Code = gone ? "" : code;
                        s.Stack = gone ? ItemStack.Empty.Clone() : StackOf(code);
                    }
                    show = s.Stack != null ? s.Stack.Clone() : ItemStack.Empty.Clone();
                    if (show.IsEmpty()) SetMap(i, null);
                }
                else SetMap(i, null);
                SetQuiet(i, show);
            }
            if (ScConfig.Verbose) ScLog.Verbose("linked storage: batch " + f.Id + " refused - " + cells.Count + " cell(s) put back");
            Settle(back, owed);
            TrimTo(laidOut);            // round LP1-F1: a page a refused deposit added (a client's AddItemLinked) goes again
            Notify();
        }

        /// <summary>A change the view refuses by itself (nothing sent): the cell is emptied and its item goes back to the player.</summary>
        private void RefuseLocal(int _idx, string why)
        {
            ItemStack v = At(_idx).Clone();
            if (ScConfig.Verbose)
                ScLog.Verbose("linked storage: cell " + _idx + " of " + Total + " refused (" + why + ") for "
                              + (v.itemValue != null && v.itemValue.ItemClass != null ? v.itemValue.ItemClass.GetItemName() : "?") + " x" + v.count);
            SetMap(_idx, null);
            SetQuiet(_idx, null);
            Settle(new List<ItemStack> { v }, new List<ItemStack>());
            Tell(why);
        }

        /// <summary>A batch never answered (only a dropped connection does that): the view closes; what was in flight is unknown.</summary>
        private void GiveUp()
        {
            Flight f = flight;
            flight = null;
            dirty.Clear();
            dirtySet.Clear();
            byHand.Clear();
            ScLog.Warn("linked storage: the server never answered batch " + (f != null ? f.Id : 0) + " (" + (f != null ? f.Changes.Count : 0)
                       + " change(s)) - the view closes");
            ScStorage.CloseWindowOf(this);
        }

        /// <summary>
        /// Another view wrote boxes this view shows: a cell that is settled here (not changed, not in flight) takes the slot's new
        /// content. A cell with a change of its own keeps it - the server judges that change against the box.
        /// </summary>
        internal void ApplyPush(List<ScStorage.Slot> updates)
        {
            if (updates == null) return;
            bool changed = false;
            for (int u = 0; u < updates.Count; u++)
            {
                ScStorage.Slot up = updates[u];
                // round MP3: "!" = the slot left this view (its box was opened by hand, review storage M2; or its stack is too large
                // for a client's view, m9) - shown as empty here, the stack stays in its box
                bool gone = up.Code == ScStorageServer.ResGone;
                string code = gone ? "" : (up.Code ?? "");
                // round LP2: the aside cells too (a stack the loot tab hides keeps its cell aside; one whose new item the tab
                // would show stays aside until the next layout, as one the tab would hide stays on its page, where AshfallUI
                // hides it)
                for (int n = 0, all = Total + AsideCount; n < all; n++)
                {
                    int i = CellNo(n);
                    ScStorage.Slot s = MapAt(i);
                    if (s == null || s.Index != up.Index || s.Pos != up.Pos) continue;
                    if (!Settled(i)) break;
                    s.Code = code;
                    s.Stack = StackOf(code);
                    SetQuiet(i, s.Stack);
                    if (s.Stack.IsEmpty()) SetMap(i, null);
                    changed = true;
                    break;
                }
                if (!ReferenceEquals(ScStorage.Current, this)) continue;
                // a stack with no cell (round LP1: one a search leaves out of the layout) is counted in the strip all the
                // same, and laid out as it is now when the search is cleared
                for (int k = 0; k < ScStorage.Slots.Count; k++)
                {
                    ScStorage.Slot s = ScStorage.Slots[k];
                    if (s.Index != up.Index || s.Pos != up.Pos || CellOf(s) >= 0) continue;
                    s.Code = code;
                    s.Stack = StackOf(code);
                }
            }
            if (changed) Notify();
        }

        // ---- settling with the player (round MP3) ----

        /// <summary>
        /// The player's side of a put-back: `back` is what the put-back cells held here (it returns to the player), `owed` what
        /// they showed before (the player took it, so it comes back from them). Netted per item first, so an item that moved
        /// between the view's own cells, or was put back where it was, costs nothing. Given back: into the bag and toolbelt, the
        /// rest dropped at their feet (ScItemTx.GiveToLocal - never lost). Taken back: from the cursor, then the bag and toolbelt
        /// (the exact item). What the player no longer has (used or dropped within the round trip) is taken from a box of the view
        /// that holds it instead - a take the next batch asks for - else logged.
        /// </summary>
        private void Settle(List<ItemStack> back, List<ItemStack> owed)
        {
            var give = new List<ItemStack>();
            var take = new List<ItemStack>();
            Net(back, owed, give, take);
            if (give.Count == 0 && take.Count == 0) return;
            EntityPlayerLocal p = ScCommunity.LocalPlayer;
            if (p == null)
            {
                ScLog.Warn("linked storage: no player to settle a refused change with (" + give.Count + " stack(s) to give, " + take.Count + " to take)");
                return;
            }
            if (give.Count > 0)
            {
                int dropped = ScItemTx.GiveToLocal(p, give);
                if (dropped > 0 && ScConfig.Verbose) ScLog.Verbose("linked storage: " + dropped + " item(s) given back did not fit - dropped at the player's feet");
            }
            for (int i = 0; i < take.Count; i++)
            {
                ItemStack t = take[i];
                int left = t.count - TakeBackLocal(p, t);
                if (left > 0 && makeGood < MakeGoodLimit) left = TakeFromView(t, left);
                if (left > 0)
                    ScLog.Warn("linked storage: " + left + " x " + ItemName(t) + " could not be taken back after a refused change (the item left the player's inventory) - the player keeps it");
            }
        }

        private static string ItemName(ItemStack s)
        {
            ItemClass ic = s != null && s.itemValue != null ? s.itemValue.ItemClass : null;
            return ic != null ? ic.GetItemName() : "?";
        }

        /// <summary>
        /// The item's identity for settling: a plain stackable item (no quality) by its type - stacks of it are one and the same,
        /// as vanilla's merge treats them - anything else by its whole encoding (that gun, with its quality, mods and wear).
        /// </summary>
        private static string Key(ItemStack s)
        {
            if (s == null || s.IsEmpty() || s.itemValue == null) return null;
            ItemClass ic = s.itemValue.ItemClass;
            if (ic != null && ic.CanStack() && !s.itemValue.HasQuality) return "t" + s.itemValue.type;
            string c = Code(new ItemStack(s.itemValue.Clone(), 1));           // round MP3 (review storage m9): the host's own codes
            return "x" + (c ?? s.itemValue.type.ToString());
        }

        private static void Net(List<ItemStack> back, List<ItemStack> owed, List<ItemStack> give, List<ItemStack> take)
        {
            var net = new Dictionary<string, int>();
            var sample = new Dictionary<string, ItemStack>();
            var order = new List<string>();
            for (int pass = 0; pass < 2; pass++)
            {
                List<ItemStack> list = pass == 0 ? back : owed;
                for (int i = 0; i < list.Count; i++)
                {
                    string k = Key(list[i]);
                    if (k == null) continue;
                    int n;
                    if (!net.TryGetValue(k, out n)) { n = 0; order.Add(k); sample[k] = list[i]; }
                    net[k] = n + (pass == 0 ? list[i].count : -list[i].count);
                }
            }
            for (int i = 0; i < order.Count; i++)
            {
                int n = net[order[i]];
                ItemStack smp = sample[order[i]];
                if (n < 0) { take.Add(new ItemStack(smp.itemValue.Clone(), -n)); continue; }
                ItemClass ic = smp.itemValue.ItemClass;
                int max = Math.Max(1, ic != null ? ic.MaxCount : 1);
                while (n > 0)
                {
                    int k = Math.Min(n, max);
                    give.Add(new ItemStack(smp.itemValue.Clone(), k));
                    n -= k;
                }
            }
        }

        /// <summary>The player's own machine: removes up to want.count of the exact item - the cursor first, then the bag and the toolbelt. Returns how many.</summary>
        private static int TakeBackLocal(EntityPlayerLocal p, ItemStack want)
        {
            int got = 0;
            try
            {
                string key = Key(want);
                int need = want.count;
                XUi xui = p.PlayerUI != null ? p.PlayerUI.xui : null;
                XUiC_DragAndDropWindow dd = xui != null ? xui.DragAndDropWindow : null;
                if (dd != null && need > 0)
                {
                    ItemStack cur = dd.CurrentStack;
                    if (Key(cur) == key)
                    {
                        int k = Math.Min(need, cur.count);
                        cur.count -= k;
                        dd.SetCurrentStack(cur.count > 0 ? cur : ItemStack.Empty.Clone(), false);
                        got += k;
                        need -= k;
                    }
                }
                if (need > 0 && p.bag != null)
                {
                    ItemStackGrid g = p.bag.ItemGrid;
                    for (int i = 0; i < g.Length && need > 0; i++)
                    {
                        ItemStack s = g[i];
                        if (Key(s) != key) continue;
                        int k = Math.Min(need, s.count);
                        p.bag.SetSlot(i, s.count > k ? new ItemStack(s.itemValue.Clone(), s.count - k) : ItemStack.Empty.Clone());
                        got += k;
                        need -= k;
                    }
                }
                if (need > 0 && p.inventory != null)
                {
                    ItemStackGrid g = p.inventory.ItemGrid;
                    for (int i = 0; i < g.Length && need > 0; i++)
                    {
                        ItemStack s = g[i];
                        if (Key(s) != key) continue;
                        int k = Math.Min(need, s.count);
                        p.inventory.SetItem(i, s.count > k ? new ItemStack(s.itemValue.Clone(), s.count - k) : ItemStack.Empty.Clone());
                        got += k;
                        need -= k;
                    }
                }
                if (xui != null && xui.PlayerInventory != null)
                {
                    xui.PlayerInventory.dispatchBackpackItemsChanged();
                    xui.PlayerInventory.dispatchToolbeltItemsChanged();
                }
            }
            catch (Exception e)
            {
                ScLog.Once("linked-takeback", e);
            }
            return got;
        }

        /// <summary>
        /// The player kept `left` of this item that the server never gave them: a settled cell of the view that holds it gives it
        /// up instead - a take the next batch asks the server for (judged like any other). Returns what is still left.
        /// </summary>
        private int TakeFromView(ItemStack want, int left)
        {
            string key = Key(want);
            bool any = false;
            for (int n = 0, all = Total + AsideCount; n < all && left > 0; n++)
            {
                int i = CellNo(n);              // round LP2: the aside cells too
                if (!Settled(i)) continue;
                ItemStack here = At(i);
                if (Key(here) != key) continue;
                int k = Math.Min(left, here.count);
                SetQuiet(i, here.count > k ? new ItemStack(here.itemValue.Clone(), here.count - k) : null);
                MarkDirty(i);
                left -= k;
                any = true;
            }
            if (any)
            {
                makeGood++;
                Notify();
            }
            return left;
        }

        // ---- AddItem / TryStackItem (3.2's IInventory logic, reached through the prefixes below) ----

        /// <summary>An empty cell of the layout with no change of its own, on any page; -1 when none. Round LP1: any page -
        /// the page shown first, then the pages after it, then the ones before (wrapping round). On RE Inventory's grid a page
        /// draws at most PageCells cells of footprint, so only a page whose stacks leave room for _area cells is taken.</summary>
        private int FreeCell(int _area = 1)
        {
            int n = Total;
            int per = Math.Max(1, pageCells);
            int start = n > 0 ? Math.Min(Off, n - 1) : 0;
            int roomPage = -1;
            bool roomOk = true;
            int drawnTo = Off + Math.Min(per, ItemGrid.Length);
            for (int step = 0; step < n; step++)
            {
                int i = (start + step) % n;
                // the page shown past what its window draws (a one-page grid AddPage padded): from its next open only
                if (i >= drawnTo && i < Off + per) continue;
                if (!At(i).IsEmpty() || dirtySet.Contains(i)) continue;
                ScStorage.Slot s = MapAt(i);
                if (!(s == null || (s.Index >= 0 && !InFlight(s) && (s.Stack == null || s.Stack.IsEmpty())))) continue;
                if (GridDrawn)
                {
                    int pg = i / per;
                    if (pg != roomPage) { roomPage = pg; roomOk = PageArea(pg) + Math.Max(1, _area) <= per; }
                    if (!roomOk) continue;
                }
                return i;
            }
            return -1;
        }

        /// <summary>The cells of footprint the stacks on a page take (RE Inventory's grid; ScStorage.AreaOf).</summary>
        private int PageArea(int _page)
        {
            int per = Math.Max(1, pageCells);
            int from = _page * per, to = Math.Min(Total, from + per), area = 0;
            for (int g = from; g < to; g++)
            {
                ItemStack s = At(g);
                if (!s.IsEmpty()) area += Math.Min(ScStorage.AreaOf(s), per);
            }
            return area;
        }

        /// <summary>Round MP3: deposits not answered yet - their slots and their cells (a client's own estimate of the room left).</summary>
        private void PendingDeposits(out int slots, out int cells)
        {
            slots = 0;
            cells = 0;
            for (int i = 0; i < dirty.Count; i++)
            {
                int c = dirty[i];
                if (c < 0 || c >= Total || At(c).IsEmpty()) continue;
                ScStorage.Slot s = MapAt(c);
                if (s != null && s.Index >= 0 && s.Stack != null && !s.Stack.IsEmpty()) continue;
                slots++;
                cells += ScStorage.AreaOf(At(c));
            }
            if (flight == null) return;
            for (int i = 0; i < flight.Changes.Count; i++)
            {
                if (!flight.Changes[i].Deposit) continue;
                slots++;
                int cell = CellOf(flight.Changes[i].Slot);
                cells += cell >= 0 ? ScStorage.AreaOf(At(cell)) : 1;
            }
        }

        /// <summary>
        /// Shift-click and move-all from the backpack (and every other mod's quick stack through AddItem): into a box first,
        /// shown in an empty cell. False - with the reason told - when no box has room: nothing moves. Round LP1: the cell may be
        /// on any page (FreeCell: the page shown first), and with none left on any page a page of empty cells is added for it
        /// (AddPage) - a full page never refuses what the boxes can take; a deposit shown on another page is told once a
        /// frame ("Stored on page 3."). Round MP3: on the host the server is asked first (answered at once), as before; a client
        /// puts it in the cell at once and the batch follows - a refusal gives it back (Refuse) - after a check against the room
        /// the server last reported.
        /// </summary>
        internal bool AddItemLinked(ItemStack _itemStack)
        {
            try
            {
                if (_itemStack == null || _itemStack.IsEmpty()) return false;
                int at = FreeCell(GridDrawn ? ScStorage.AreaOf(_itemStack) : 1);
                if (at < 0 && ScStorage.FreeFor(GridDrawn) <= 0) { Tell(ScStorage.ViewFullKey()); return false; }   // round m1p
                if (!ScCommunity.IsHost)
                {
                    int pendSlots, pendCells;
                    PendingDeposits(out pendSlots, out pendCells);
                    if (ScStorage.FreeSlots - pendSlots <= 0
                        || (ScStorage.RoomInCells && ScStorage.FreeCellsServer - pendCells < ScStorage.AreaOf(_itemStack)))
                    {
                        Tell(ScStorage.ViewFullKey());
                        return false;
                    }
                    if (at < 0) at = AddPage();
                    SetMap(at, null);
                    SetQuiet(at, _itemStack);
                    MarkDirty(at);
                    NoteStored(at);
                    Notify();
                    return true;
                }
                // the host: the boxes first, as before (the frame's own changes go ahead of it)
                if (flight == null && dirty.Count > 0) SendDirty();
                if (flight != null) { Tell("scStorageBusy"); return false; }
                string code = Code(_itemStack);             // round MP3 (review storage m9): never too large on the host
                if (code == null) { Tell("scStorageTooLarge"); return false; }
                if (at < 0) at = AddPage();
                var placeholder = new ScStorage.Slot { Pos = Vector3i.zero, Index = -1, Stack = ItemStack.Empty.Clone(), Code = "" };
                SetMap(at, placeholder);
                SetQuiet(at, _itemStack);
                bool ok = false;
                Transmit(new List<Change> { new Change { Slot = placeholder, Deposit = true, New = code } }, (f, r) =>
                {
                    ScStorage.Slot[] res;
                    if (r.HasHint("fs") && ReferenceEquals(ScStorage.Current, this)) ScStorage.SetFree(r.HintInt("fs"), r.HintInt("fc", -1));
                    // round LP1-F1: a deposit no box took (Accept gives it back) is not told as stored
                    if (r.Ok && ScStorageServer.ParseResults(r.HintStr("res", null), 1, out res)) { if (Accept(f, res) == 0) NoteStored(at); ok = true; return; }
                    // 3.4: say so, as a drop on a cell does. With RE Inventory each box takes an item only where its own grid fits
                    // the footprint, so a free cell in the view no longer means a box will take a rifle, and a shift-click that
                    // silently did nothing read as broken. Nothing moved: the backpack keeps it.
                    SetMap(at, null);
                    SetQuiet(at, null);
                    TrimTo(laidOut);            // round LP1: the page added for it goes again (round LP1-F1: whole pages only)
                    Tell(string.IsNullOrEmpty(r.Message) ? ScStorage.ViewFullKey() : r.Message, r.Sound);
                });
                if (flight != null) flight = null;           // a host answers inline; never leave this one in flight
                // the item is in a box now: a failing redraw must not report the add as failed (the caller would keep its
                // copy too)
                Notify();
                return ok;
            }
            catch (Exception e)
            {
                ScLog.Once("linked-additem", e);
                return false;
            }
        }

        /// <summary>
        /// Merges into the view's stacks of the same item. Round MP3: on the host each merge is asked first (answered at once),
        /// as before; on a client the stack is merged at once and the batch follows (a refusal gives it back).
        /// </summary>
        internal (bool anyMoved, bool allMoved) TryStackItemLinked(int _startIndex, ItemStack _itemStack)
        {
            bool any = false;
            try
            {
                if (_itemStack == null || _itemStack.IsEmpty()) return (false, false);
                bool host = ScCommunity.IsHost;
                // round LP1: every page - the page shown first (from _startIndex, a cell of it: vanilla passes 0), then the
                // pages after it and the ones before; a merge on another page is told as a deposit there is. Round LP2: then the
                // aside cells (the stacks the loot tab hides: the storage is one pool), told as hidden (NoteStored)
                int n0 = Total;
                int start = n0 > 0 ? Math.Min(Off + Math.Max(0, _startIndex), n0 - 1) : 0;
                for (int step = 0, steps = n0 + AsideCount; step < steps && _itemStack.count > 0; step++)
                {
                    int i = step < n0 ? (start + step) % n0 : AsideBase + (step - n0);
                    if (!Settled(i)) continue;
                    ItemStack s = At(i);
                    ScStorage.Slot box = MapAt(i);
                    if (s.IsEmpty() || s.itemValue.type != _itemStack.itemValue.type) continue;
                    int n = _itemStack.count;
                    if (!s.CanStackPartly(ref n) || n <= 0) continue;
                    ItemStack merged = s.Clone();
                    merged.count += n;
                    if (!host)
                    {
                        SetQuiet(i, merged);
                        MarkDirty(i);
                        NoteStored(i);
                        _itemStack.count -= n;
                        any = true;
                        continue;
                    }
                    if (!AskNow(new List<Change> { Cas(box, merged) })) continue;
                    SetQuiet(i, merged);
                    NoteStored(i);
                    _itemStack.count -= n;
                    any = true;
                }
                if (any) Notify();
            }
            catch (Exception e)
            {
                ScLog.Once("linked-trystack", e);
            }
            return (any, _itemStack != null && _itemStack.count == 0);
        }

        /// <summary>
        /// Round LP1: Take All takes from every page; round LP1-F1: so do Fill Stacks, Smart Stash and their button that does
        /// one then the other (the storage is one pool). Vanilla's move (XUiM_LootContainer.StashItems over the window's grid)
        /// takes from the page shown; this goes on over every other page the same way, with the same kind - into the player's
        /// inventory, onto stacks they carry (TryStackItem), then (All; FillAndCreate when they carry that item already: HasItem)
        /// into a free slot (AddItem) - with each cell it emptied or lessened marked, so the next batch takes it from its box (a
        /// refusal gives it back, as for any change). Only settled cells (no change of their own on its way). With a search on
        /// (_test: the window's own, as it shows it) only the stacks that match are taken. Returns whether everything it looked
        /// at went and whether anything moved. On the host the batch is answered in the next pump, as a client's.
        /// Round LP2: the aside cells too, after the pages - the stacks the loot tab hides (the user: the moves act on everything
        /// while only a tab is on; with a search on, on its matches, the ones the tab hides included - the aside cells hold
        /// only stacks the search passes, and _test is the search alone, never the tab).
        /// </summary>
        internal (bool allMoved, bool anyMoved) StashOffPage(IInventory _inv, XUiM_LootContainer.EItemMoveKind _kind,
                                                             XUiC_ContainerStandardControls.MatchesFiltersDelegate _test)
        {
            bool all = true, any = false;
            if (_inv == null) return (false, false);
            try
            {
                for (int n = 0, cells = Total + AsideCount; n < cells; n++)
                {
                    int g = CellNo(n);
                    if (OnPage(g)) continue;
                    ItemStack here = At(g);
                    if (here.IsEmpty() || !Passes(_test, here)) continue;
                    if (!Settled(g)) { all = false; continue; }
                    ItemStack s = here.Clone();
                    int count = s.count;
                    _inv.TryStackItem(0, s);
                    if (s.count > 0 && (_kind == XUiM_LootContainer.EItemMoveKind.All
                                        || (_kind == XUiM_LootContainer.EItemMoveKind.FillAndCreate && _inv.HasItem(s.itemValue)))
                        && _inv.AddItem(s)) s = ItemStack.Empty.Clone();
                    if (s.count <= 0) s = ItemStack.Empty.Clone();
                    else all = false;
                    if (s.count == count) continue;
                    SetQuiet(g, s);
                    MarkDirty(g);
                    any = true;
                }
            }
            catch (Exception e)
            {
                ScLog.Once("linked-takeall", e);
                all = false;
            }
            return (all, any);
        }

        /// <summary>Round LP1-F1: whether a stack passes the window's search (none: every stack).</summary>
        private static bool Passes(XUiC_ContainerStandardControls.MatchesFiltersDelegate _test, ItemStack _s)
        {
            if (_test == null) return true;
            try { return _test(_s); }
            catch (Exception e) { ScLog.Once("linked-move-filter", e); return true; }
        }

        /// <summary>
        /// Round LP1-F1: the page shown's cells a move must leave alone during a search - the stacks the window's search does not
        /// take (vanilla's move would take every stack the grid holds). Handed to vanilla's StashItems as its ignored slots
        /// (ScStoragePages: the window's GetLockedSlotsFromStorage, for that one move); cell k is the grid's slot k, as the
        /// window's (and RE Inventory's) widgets are. Null when the move may take every stack.
        /// </summary>
        internal PackedBoolArray IgnoreFor(XUiC_ContainerStandardControls.MatchesFiltersDelegate _test)
        {
            if (_test == null) return null;
            int n = ItemGrid.Length;
            PackedBoolArray a = null;
            for (int k = 0; k < n; k++)
            {
                ItemStack s = ItemGrid[k];
                if (s == null || s.IsEmpty() || Passes(_test, s)) continue;
                if (a == null) a = new PackedBoolArray(n);
                a[k] = true;
            }
            return a;
        }

        /// <summary>
        /// Round LP1-F1: the storage still holds something after a Take All - a cell of any page (the page shown is the window's
        /// grid), or a stack a search left out of the layout. Vanilla closes the loot window when everything moved; the view's
        /// window closes only when the whole storage is empty (ScStoragePages' MoveAllDone). Round LP2: an aside cell counts
        /// too (a stack the loot tab hides, or a deposit it hid).
        /// </summary>
        internal bool AnyLeft()
        {
            for (int n = 0, cells = Total + AsideCount; n < cells; n++) if (!At(CellNo(n)).IsEmpty()) return true;
            var laid = new HashSet<ScStorage.Slot>();
            for (int g = 0; g < map.Length; g++) if (map[g] != null) laid.Add(map[g]);
            for (int k = 0; k < AsideCount; k++) if (asideMap[k] != null) laid.Add(asideMap[k]);
            for (int i = 0; i < ScStorage.Slots.Count; i++)
            {
                ScStorage.Slot s = ScStorage.Slots[i];
                if (s.Stack != null && !s.Stack.IsEmpty() && !laid.Contains(s)) return true;
            }
            return false;
        }

        /// <summary>A compare-and-set for the host's ask-first paths; New is null when the stack is too large to send (AskNow
        /// refuses it - never "" for it, which would empty the slot).</summary>
        private static Change Cas(ScStorage.Slot s, ItemStack next)
        {
            return new Change { Slot = s, Expect = s.Code ?? "", New = Code(next) };       // round MP3 (review storage m9)
        }

        /// <summary>
        /// The host's ask-first path (TryStackItem, the sort's merges): sends these changes as one batch, answered at once. True
        /// when written (the slots take the server's codes). Refused: nothing moved here either, so the cells only take their
        /// boxes' content as it is now - no settle.
        /// </summary>
        private bool AskNow(List<Change> changes)
        {
            for (int i = 0; i < changes.Count; i++) if (changes[i].New == null) return false;
            bool ok = false;
            Transmit(changes, (f, r) =>
            {
                ScStorage.Slot[] res;
                bool hasRes = ScStorageServer.ParseResults(r.HintStr("res", null), f.Changes.Count, out res);
                if (r.HasHint("fs") && ReferenceEquals(ScStorage.Current, this)) ScStorage.SetFree(r.HintInt("fs"), r.HintInt("fc", -1));
                if (r.Ok && hasRes) { Accept(f, res); ok = true; return; }
                if (!hasRes) return;
                for (int k = 0; k < f.Changes.Count; k++)
                {
                    ScStorage.Slot s = f.Changes[k].Slot;
                    bool gone = res[k].Code == ScStorageServer.ResGone;
                    s.Code = gone ? "" : res[k].Code;
                    s.Stack = gone ? ItemStack.Empty.Clone() : StackOf(res[k].Code);
                    int cell = CellOf(s);
                    if (cell < 0) continue;
                    SetQuiet(cell, s.Stack);
                    if (s.Stack.IsEmpty()) SetMap(cell, null);
                }
                Notify();
            });
            if (flight != null) flight = null;           // a host answers inline; never leave this one in flight
            return ok;
        }

        // ---- Sort (reached through Patch_LinkedSort) ----

        /// <summary>
        /// The Sort button: partial stacks of an item are merged, each write going through to its box, and no other stack
        /// moves in any box. Vanilla's ItemGrid.Sort reorders the view's cells, then raises SlotChanged for every one, so the
        /// mirror wrote each cell's new stack into whichever box slot stood behind that cell, with no room check: stacks were
        /// dealt across the boxes by position, a box's free cells changed with nothing added, and a box could go past its grid
        /// (user's log, 2026-10-30: a 28-cell land claim block holding 31 or 32, reached past Deposit's footprint test).
        /// Round LP1: the whole storage, every page - the merges run over every cell of the layout, and the view is laid out
        /// again in vanilla's sort order (ItemStackGrid.CompareForSort) from page 1, by ScStorage.Turn once no change is on its
        /// way: the cells and the map move together, each stack keeps its box slot and no box is written. On Grid Inventory's
        /// grid its own repack after the button still tidies the page it shows.
        /// </summary>
        internal void SortView()
        {
            MergeStacks();
            sorted = true;
            AskLayout(0);
        }

        /// <summary>Same stacking rule as vanilla's CompactSlots (never an item with quality), plus CanStackPartlyWith's own
        /// tests. A merge that would make the target stack's footprint bigger is left alone (RE Inventory's stack footprints
        /// option, off by default). Round MP3: only between settled cells (no change of their own on its way). Round LP1: over
        /// every page, the cells grouped by item first (a storage of many pages would make the pairwise pass slow).</summary>
        private void MergeStacks()
        {
            try
            {
                int merged = 0;
                var groups = new Dictionary<int, List<int>>();
                var order = new List<int>();
                for (int c = 0, cells = Total + AsideCount; c < cells; c++)
                {
                    int i = CellNo(c);          // round LP2: the aside cells too (the storage is one pool)
                    if (!Settled(i)) continue;
                    ItemStack a = At(i);
                    ItemClass ic = a.IsEmpty() ? null : a.itemValue.ItemClass;
                    if (ic == null || ic.HasQuality) continue;
                    List<int> g;
                    if (!groups.TryGetValue(a.itemValue.type, out g)) { g = new List<int>(); groups[a.itemValue.type] = g; order.Add(a.itemValue.type); }
                    g.Add(i);
                }
                for (int o = 0; o < order.Count; o++)
                {
                    List<int> g = groups[order[o]];
                    if (g.Count < 2) continue;
                    for (int x = 0; x < g.Count; x++)
                    {
                        int i = g[x];
                        if (!Settled(i)) continue;
                        ScStorage.Slot to = MapAt(i);
                        ItemStack a = At(i);
                        if (a.IsEmpty()) continue;
                        for (int y = x + 1; y < g.Count; y++)
                        {
                            int k = g[y];
                            if (!Settled(k)) continue;
                            ScStorage.Slot from = MapAt(k);
                            ItemStack b = At(k);
                            int n;
                            if (b.IsEmpty() || !a.CanStackPartlyWith(b, out n) || n <= 0) continue;
                            if (MergeInto(i, to, k, from, n)) merged++;
                            a = At(i);
                        }
                    }
                }
                if (merged > 0 && ScConfig.Verbose) ScLog.Verbose("linked storage: sort merged " + merged + " partial stack(s)");
            }
            catch (Exception e)
            {
                ScLog.Once("linked-sort", e);
            }
        }

        /// <summary>Moves _n from cell _k's stack to cell _i's. On the host both boxes are written as one batch first (answered at
        /// once; a refusal changes nothing). On a client both cells change at once and go in the same batch (all or nothing).</summary>
        private bool MergeInto(int _i, ScStorage.Slot _to, int _k, ScStorage.Slot _from, int _n)
        {
            ItemStack more = At(_i).Clone();
            more.count += _n;
            if (ScStorage.AreaOf(more) > ScStorage.AreaOf(At(_i))) return false;
            ItemStack less = At(_k).Clone();
            less.count -= _n;
            if (less.count <= 0) less = ItemStack.Empty.Clone();
            if (ScCommunity.IsHost)
            {
                if (!AskNow(new List<Change> { Cas(_from, less), Cas(_to, more) })) return false;
            }
            else
            {
                MarkDirty(_k);
                MarkDirty(_i);
            }
            SetQuiet(_i, more);
            SetQuiet(_k, less);
            if (less.IsEmpty() && ScCommunity.IsHost) SetMap(_k, null);
            return true;
        }

        // ---- the prefixes ----

        /// <summary>
        /// TEFeatureStorage.AddItem(ItemStack) for linked storage only: AddItemLinked instead of the cell-first original.
        /// Every other container runs vanilla's. It runs LAST and decides alone (Priority.Last). The game's Harmony calls
        /// every prefix in order and ANDs their answers, and `__result` is one shared local, so the last writer wins. The
        /// other prefixes judge the VIEW as if it were a box: RE Inventory 3.3+'s room gate packs the view's footprints
        /// (GridSpace.ContainerHasRoomFor), and SCore's slot-tag prefix asks about the view's own block. Round 3 ran first
        /// (SC is patched before RE, same priority). It deposited, then RE's gate on the fuller view set `__result` false,
        /// so the backpack kept the rifle the crate now held: a duplicate per shift-click (user's test, 2026-10-30:
        /// `... into cntWoodWritableCrate ..., slot 18`, then `[GridInv] no grid space for gunRifleT3SniperRifle (5x2);
        /// refused`). The boxes are what take the item, and AddItemLinked asks them; nothing writes `__result` after it.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_LinkedAddItem
        {
            public static MethodBase Target()
            {
                return AccessTools.DeclaredMethod(typeof(TEFeatureStorage), "AddItem", new[] { typeof(ItemStack) });
            }

            [HarmonyPrepare]
            public static bool Prepare()
            {
                try
                {
                    if (Target() != null) return true;
                    ScLog.Err("TEFeatureStorage.AddItem(ItemStack) not found (game update?) - a shift-click into linked storage with no room moves the item and hands it back");
                }
                catch (Exception e) { ScLog.Once("linked-bind-additem", e); }
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return Target(); }

            [HarmonyPrefix]
            [HarmonyPriority(Priority.Last)]
            public static bool Prefix(TEFeatureStorage __instance, ItemStack _itemStack, ref bool __result)
            {
                ScLinkedContainer c = __instance as ScLinkedContainer;
                if (c == null) return true;
                __result = c.AddItemLinked(_itemStack);
                return false;
            }
        }

        /// <summary>TEFeatureStorage.TryStackItem(int, ItemStack) for linked storage only: TryStackItemLinked - last and
        /// alone, as Patch_LinkedAddItem (a merge into a view stack is written into its box).</summary>
        [HarmonyPatch]
        public static class Patch_LinkedTryStackItem
        {
            public static MethodBase Target()
            {
                return AccessTools.DeclaredMethod(typeof(TEFeatureStorage), "TryStackItem", new[] { typeof(int), typeof(ItemStack) });
            }

            [HarmonyPrepare]
            public static bool Prepare()
            {
                try
                {
                    if (Target() != null) return true;
                    ScLog.Err("TEFeatureStorage.TryStackItem(int, ItemStack) not found (game update?) - a shift-click merge into linked storage goes through the mirror only");
                }
                catch (Exception e) { ScLog.Once("linked-bind-trystack", e); }
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return Target(); }

            [HarmonyPrefix]
            [HarmonyPriority(Priority.Last)]
            public static bool Prefix(TEFeatureStorage __instance, int _startIndex, ItemStack _itemStack, ref (bool anyMoved, bool allMoved) __result)
            {
                ScLinkedContainer c = __instance as ScLinkedContainer;
                if (c == null) return true;
                __result = c.TryStackItemLinked(_startIndex, _itemStack);
                return false;
            }
        }

        /// <summary>ItemStackGrid.Sort on the view's own grid: SortView instead (the boxes keep their stacks). Every other
        /// grid runs vanilla's. XUiC_LootWindow's button calls this and then NotifyListeners, and RE Inventory's repack
        /// (a postfix on the button) still tidies what the player sees.</summary>
        [HarmonyPatch]
        public static class Patch_LinkedSort
        {
            public static MethodBase Target()
            {
                return AccessTools.DeclaredMethod(typeof(ItemStackGrid), "Sort", Type.EmptyTypes);
            }

            [HarmonyPrepare]
            public static bool Prepare()
            {
                try
                {
                    if (Target() != null) return true;
                    ScLog.Err("ItemStackGrid.Sort() not found (game update?) - Sort in linked storage moves stacks between boxes with no room check");
                }
                catch (Exception e) { ScLog.Once("linked-bind-sort", e); }
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return Target(); }

            [HarmonyPrefix]
            public static bool Prefix(ItemStackGrid __instance)
            {
                ScLinkedContainer c = ScStorage.Current;
                if (c == null || !ReferenceEquals(c.ItemGrid, __instance)) return true;
                c.SortView();
                return false;
            }
        }
    }
}
