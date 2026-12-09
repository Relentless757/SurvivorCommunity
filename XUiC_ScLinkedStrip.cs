using System;
using UnityEngine;
using UnityEngine.Scripting;

namespace SurvivorCommunity
{
    /// <summary>
    /// The linked storage strip under vanilla's loot grid (Config/XUi_InGame/windows.xml), shown only while
    /// the open container is the linked storage: boxes / stacks / free room, what did not fit, and Refresh.
    /// Round s1: SC's own linked storage window (Tools/generate_linked_storage_ui.py) has one too, under its grid or
    /// (both looks since s1c) under its grid as well; its group has vanilla's XUiC_LootWindowGroup, so Container() finds it.
    /// Refresh closes and reopens the container through the normal path (a re-bind of the slots under
    /// GridInventory's takeover broke its scrolling). Same shape as the packing strip; every binding is
    /// non-null before Init.
    /// Round MP3 (part L): the figures are the view's, as the server counted them (ScStorage: the boxes live on the server),
    /// plus the boxes left out because someone has them open or they are locked; Refresh asks the server for the same view
    /// again (ScStorage.Refresh, once this view's last changes are answered).
    /// Round LP1: the pager - Prev, "Page 2 of 6" and Next (btnLinkedPrev, lblLinkedPage showing sclpage, btnLinkedNext). A
    /// press only asks for the page (ScStoragePages.Step); the turn is made after the frame's clicks (ScStorage.PumpTurn), never
    /// inside the press, as Refresh. The header no longer counts stacks the grid could not show: every stack is on a page.
    /// Round LP1-F1: a page turn keeps the claim's first look (AnchorGone), and with a controller the Prev or Next pressed is
    /// selected again after the turn (ScStorage.PumpPad, through PagerIdOf / PagerView).
    /// </summary>
    [Preserve]
    public class XUiC_ScLinkedStrip : XUiController
    {
        private const float RefreshSeconds = 0.5f;
        private float nextRefresh;
        private bool visible;
        private string header = "";
        private bool reopen;
        /// <summary>Round LP1: the pager's text and whether Prev / Next can go.</summary>
        private string pageText = "";
        private bool canPrev, canNext;
        /// <summary>Round s1: the claim SC's own window stands on (AnchorGone), and whether it stood on the first look.</summary>
        private bool anchorKnown, anchorStood;
        private Vector3i anchorPos;
        /// <summary>Round LP1-F1: the view (its session) the claim was first looked at for - a page turn (the same view,
        /// opened again) keeps that first look.</summary>
        private int anchorSession = -1;
        /// <summary>Round LP1-F1: the pager's buttons, and the strip that last opened with a linked storage view (ScStorage
        /// selects its Prev or Next again after a turn made with a controller).</summary>
        private XUiController prevButton, nextButton;
        private static XUiC_ScLinkedStrip shown;

        internal const string PrevId = "btnLinkedPrev", NextId = "btnLinkedNext";

        public override void Init()
        {
            base.Init();
            try
            {
                Hook("btnLinkedRefresh", () => { reopen = true; });
                prevButton = Hook(PrevId, () => { ScStoragePages.Step(Container(), -1); nextRefresh = 0f; });   // round LP1
                nextButton = Hook(NextId, () => { ScStoragePages.Step(Container(), 1); nextRefresh = 0f; });
            }
            catch (Exception e)
            {
                ScLog.Once("linked-strip-init", e);
            }
        }

        private XUiController Hook(string id, Action action)
        {
            XUiController c = GetChildById(id);
            if (c == null) { ScLog.Err("linked strip: no control named '" + id + "' in windows.xml"); return null; }
            c.OnPress += (s, m) => { if (m == -1) action(); };
            return c;
        }

        /// <summary>Round LP1-F1: PrevId or NextId when the view is that button of the strip showing the open view, else
        /// null.</summary>
        internal static string PagerIdOf(XUiView _v)
        {
            XUiC_ScLinkedStrip s = shown;
            if (_v == null || s == null || s.Container() == null) return null;
            if (s.prevButton != null && ReferenceEquals(s.prevButton.ViewComponent, _v)) return PrevId;
            if (s.nextButton != null && ReferenceEquals(s.nextButton.ViewComponent, _v)) return NextId;
            return null;
        }

        /// <summary>Round LP1-F1: the button _id of the strip showing view _c, null when none shows it.</summary>
        internal static XUiView PagerView(ScLinkedContainer _c, string _id)
        {
            XUiC_ScLinkedStrip s = shown;
            if (_c == null || s == null || !ReferenceEquals(s.Container(), _c)) return null;
            XUiController b = _id == PrevId ? s.prevButton : _id == NextId ? s.nextButton : null;
            return b != null ? b.ViewComponent : null;
        }

        internal static string OtherPager(string _id) { return _id == PrevId ? NextId : PrevId; }

        private ScLinkedContainer Container()
        {
            XUiC_LootWindowGroup lg = (windowGroup != null) ? windowGroup.Controller as XUiC_LootWindowGroup : null;
            return lg != null ? lg.te as ScLinkedContainer : null;
        }

        public override void OnOpen()
        {
            base.OnOpen();
            nextRefresh = 0f;
            reopen = false;
            try
            {
                ScLinkedContainer c = Container();
                // round LP1-F1: the claim's first look is kept over a page turn (the same view opened again: ScStorage.Turning),
                // so a claim lost while the pages turn still closes the window
                int session = c != null ? c.Session : -1;
                if (!ScStorage.Turning || session != anchorSession) anchorKnown = false;
                anchorSession = session;
                if (c != null) shown = this;
                ReadView(c);
            }
            catch (Exception e) { ScLog.Once("linked-strip-update", e); }
        }

        /// <summary>
        /// Round s1: SC's own linked storage window lost what it stands on - the land claim it was opened at (the home's, or
        /// an outpost's) was picked up or destroyed while it showed, or (a view of the home's boxes) the community has no home
        /// any more. Vanilla closes only "looting" for that (TEFeatureStorage.OnDestroy, the claim's storage feature, calls
        /// XUiC_LootWindowGroup.CloseIfOpenAtPos at the view's position), so this window stayed until E, Escape or 32 m. Only a
        /// change while it shows counts, as vanilla's close: a home claim already gone when the view opened (the home record
        /// is kept) closes nothing. The claim test is the land claim map, as ScZone.EnsureHome's.
        /// </summary>
        private bool AnchorGone(ScLinkedContainer c)
        {
            if (windowGroup == null || windowGroup.Id != ScStorage.OwnWindowGroup) return false;   // "looting": vanilla closes it
            Vector3i pos = c.ToWorldPos();
            bool stands = ClaimStands(pos);
            if (!anchorKnown || pos != anchorPos)
            {
                anchorKnown = true;
                anchorPos = pos;
                anchorStood = stands;
                return false;
            }
            if (anchorStood && !stands) return true;
            // the home zone's boxes (at home, or from an outpost), and no home any more (round MP3: a client reads its copy)
            return ScStorage.CurrentKind != ScStorage.KindOutpost && !ScZone.HasHome;
        }

        /// <summary>A live land claim at this position (the host's land claim map); true when the map cannot tell.</summary>
        private static bool ClaimStands(Vector3i pos)
        {
            var pp = GameManager.Instance != null ? GameManager.Instance.persistentPlayers : null;
            return pp == null || pp.m_lpBlockMap == null || pp.m_lpBlockMap.ContainsKey(pos);
        }

        public override void OnClose()
        {
            base.OnClose();
            visible = false;
            header = "";
            RefreshBindings();
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            try
            {
                if (reopen)
                {
                    // outside the press handler: the open path closes every modal window first
                    reopen = false;
                    if (Container() != null) ScStorage.Refresh();     // round MP3: the same view again, from the server
                    return;
                }
                float now = Time.unscaledTime;
                if (now < nextRefresh) return;
                nextRefresh = now + RefreshSeconds;
                ScLinkedContainer c = Container();
                if (c != null && AnchorGone(c))
                {
                    // a clean close through the window manager: the group's OnClose lets the view go (SetUserAccessing false,
                    // the backpack closed, the lock request released), as vanilla's CloseIfOpenAtPos does for "looting"
                    ScLog.Out("linked storage: the claim at " + anchorPos + " is gone or the community has no home - its window closes");
                    xui.playerUI.windowManager.Close(windowGroup);
                    return;
                }
                ReadView(c);
            }
            catch (Exception e)
            {
                ScLog.Once("linked-strip-update", e);
            }
        }

        /// <summary>The strip's text and the pager's state from the view (Update; round LP1: also OnOpen, so a page turn - the
        /// window closed and opened in one frame - never draws a frame with the strip hidden).</summary>
        private void ReadView(ScLinkedContainer c)
        {
            {
                bool v = c != null;
                string h = "";
                string pt = "";
                bool prev = false, next = false;
                if (v)
                {
                    // round LP1: the pager
                    pt = string.Format(Localization.Get("scStoragePage"), c.Page + 1, c.Pages);
                    prev = c.Page > 0;
                    next = c.Page < c.Pages - 1;
                    // the boxes' whole free room, in the unit the grid is drawn in (the grid itself only lays out a
                    // band of empty rows under the stacks)
                    // round MP3: cells when the server counted them with the grid bridge (the boxes live there)
                    bool cellsUnit = c.GridDrawn && ScStorage.RoomInCells;
                    h = string.Format(Localization.Get(cellsUnit ? "scStorageHeaderCells" : "scStorageHeader"),
                                      ScStorage.Boxes, ScStorage.LiveStacks(), ScStorage.FreeFor(c.GridDrawn));
                    if (ScStorage.SkippedChunks > 0) h += " " + string.Format(Localization.Get("scStorageUnloaded"), ScStorage.SkippedChunks);
                    if (ScStorage.SkippedBoxes > 0) h += " " + string.Format(Localization.Get("scStorageSkipped"), ScStorage.SkippedBoxes);   // round MP3
                }
                if (v != visible || h != header || pt != pageText || prev != canPrev || next != canNext)
                {
                    visible = v; header = h;
                    pageText = pt; canPrev = prev; canNext = next;
                    RefreshBindings();
                }
            }
        }

        public override bool GetBindingValueInternal(ref string _value, string _bindingName)
        {
            switch (_bindingName)
            {
                case "sclvisible": _value = visible ? "true" : "false"; return true;
                case "sclheader": _value = header ?? ""; return true;
                case "sclpage": _value = pageText ?? ""; return true;                  // round LP1: "Page 2 of 6"
                case "sclprev": _value = canPrev ? "true" : "false"; return true;
                case "sclnext": _value = canNext ? "true" : "false"; return true;
            }
            return base.GetBindingValueInternal(ref _value, _bindingName);
        }
    }
}
