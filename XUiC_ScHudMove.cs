using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round HM1 (FACILITIES_PLAN decision 79, the user's ask 2026-12-02: the community overview panel and the facility info
    /// panel movable like the survivor snapshot): the Move HUD panels mode - Config/XUi_InGame/windows.xml windowScHudMove, in
    /// its own modal group (xui.xml schudmove), opened by the community window's MOVE HUD PANELS and by sc ui move. While it is
    /// open the Home Status panel (XUiC_ScHomeStatus) and the facility checklist (XUiC_ScFacilityHud) show whatever they would
    /// otherwise show (sample values when they have nothing; ScHudPanel), each with a drag frame over its whole window (scMove,
    /// shown only now): drag one to move it, right-click it to put it back - ScWindowMover under ScUiLayout.HomeStatus /
    /// FacilityHud, so a place holds across worlds and saves. Done or Esc closes the mode. The mode's own window moves too (the
    /// fix round's review: a panel dragged under it could not be seen): drag its title bar (dragBar) to move it, right-click the
    /// bar to put it back - ScWindowMover under ScUiLayout.HudMove. Its default place is low in the middle, above the toolbelt
    /// (and CATUI's center stat bars), clear of both panels' default places with every UI mod SC patches for.
    ///
    /// Why it works (vanilla 3.4): a modal group with no actionset attribute pushes the GUI action set, so the cursor shows
    /// (LocalPlayerUI.AnyModalWindowOpen); the HUD's toolbelt group is not closed by a modal window (only the ESC menu, a dialog,
    /// the tip window and a quest offer close it), and XUiController.Pressed / Dragged have no modal check, so the panels'
    /// frames take NGUI's presses and drags. NGUI gives a press to the hit with the highest raycastDepth (widget depth plus
    /// 1000 x its panel's depth): the panels sit at panel depth -19 (window depth -20) under the toolbelt's 6, so while the mode
    /// is open they are raised to RaisedDepth (over every HUD window, under this window's own 21 and the tooltip's) and put back
    /// when it closes. With MothUI's layout (ScMothUI.Layout) MothUI's Edit HUD moves both panels: SC's mover stays off there, the
    /// community window's button hides and sc ui move says so.
    /// Every binding is valid from the constructor (bindings are read while the XML is parsed, before Init).
    /// </summary>
    [Preserve]
    public class XUiC_ScHudMove : XUiController
    {
        public const string GroupName = "schudmove";

        /// <summary>The panels' UIPanel depth while the mode is open: over the toolbelt's (6) and every HUD window, under this window's (21).</summary>
        internal const int RaisedDepth = 18;

        /// <summary>sc ui move waits this long for the console to close (and no other window to be open), then lapses.</summary>
        private const float RequestSeconds = 60f;

        /// <summary>Bumped on every opening and closing: the panels refresh at once rather than on their next half-second tick.</summary>
        internal static int Version;

        // sc ui move's request: until when it waits, and for which screen and player (another world's, or another player's,
        // never opens it - DropRequest, also on world exit)
        private static float requestUntil = -1f;
        private static XUi requestXui;
        private static EntityPlayerLocal requestPlayer;

        private string note = "";
        private bool noteVisible;
        private ScWindowMover mover;         // the fix round: the title bar drags this window (null until Init)
        private Vector2i home;               // where windows.xml (and every UI mod's patch) puts it: its default place

        public override void Init()
        {
            base.Init();
            XUiController done = GetChildById("btnDone");
            if (done != null) done.OnPress += (s, m) => { if (m == -1) Close(); };    // -1 = left mouse button (NGUI touch id)
            else ScLog.Err("Move HUD panels: no btnDone in windowScHudMove - Esc still closes the mode");
            XUiV_Window w = ViewComponent as XUiV_Window;
            if (w != null)
            {
                home = w.Position;
                mover = new ScWindowMover(this, ScUiLayout.HudMove, Home);
                if (!mover.Attach("dragBar")) ScLog.Err("Move HUD panels: no dragBar in windowScHudMove - the window cannot be moved");
            }
        }

        private bool Home(XUiV_Window w, out Vector2i p)
        {
            p = home;
            return true;
        }

        public override void OnOpen()
        {
            base.OnOpen();
            Version++;
            if (mover != null)
            {
                mover.EndDrag();
                mover.Place();
            }
            try
            {
                if (xui != null && xui.playerUI != null)
                {
                    if (xui.playerUI.CursorController != null)
                    {
                        xui.playerUI.CursorController.Locked = false;
                        xui.playerUI.CursorController.SetCursorHidden(false);
                    }
                    // the panels ride the HUD's toolbelt group: open whenever the HUD is (EntityPlayerLocal reopens it only while
                    // no modal window is open, so a group a dialog had closed would stay shut under this one)
                    GUIWindowManager wm = xui.playerUI.windowManager;
                    if (wm != null && !wm.IsWindowOpen("toolbelt")) wm.Open("toolbelt", false);
                }
                var off = new List<string>();
                if (!ScConfig.HomeStatusHud) off.Add(Localization.Get("scHomeStatusTitle"));
                if (!ScConfig.FacilityHud) off.Add(Localization.Get("scFacHudTitle"));
                noteVisible = off.Count > 0;
                note = noteVisible ? string.Format(Localization.Get("scHudMoveOffNote"), string.Join(", ", off.ToArray())) : "";
                RefreshBindings();
            }
            catch (Exception e)
            {
                ScLog.Once("hud-move-open", e);
            }
        }

        public override void OnClose()
        {
            base.OnClose();
            Version++;
            if (mover != null) mover.FinishDrag();     // Esc in the middle of dragging the window: kept where it got to
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (mover != null && !mover.Dragging && windowGroup != null && windowGroup.isShowing) mover.Place();   // kept on screen
        }

        /// <summary>sc ui reset: the window back to its default place (and forgotten).</summary>
        internal void ResetPosition()
        {
            if (mover != null) mover.Reset();
            else ScUiLayout.Clear(ScUiLayout.HudMove);
        }

        /// <summary>For sc ui: where the window sits.</summary>
        internal string Where() { return mover != null ? mover.Where() : "-"; }

        /// <summary>The mode's window on the local player's screen (its own group), or null (a dedicated server).</summary>
        internal static XUiC_ScHudMove Find()
        {
            if (GameManager.IsDedicatedServer) return null;
            LocalPlayerUI ui = LocalPlayerUI.GetUIForPrimaryPlayer();
            XUiController g = ui != null && ui.xui != null ? ui.xui.FindWindowGroupByName(GroupName) : null;
            return g != null ? g.GetChildByType<XUiC_ScHudMove>() : null;
        }

        private void Close()
        {
            try
            {
                if (xui != null && xui.playerUI != null && xui.playerUI.windowManager != null) xui.playerUI.windowManager.Close(GroupName);
            }
            catch (Exception e)
            {
                ScLog.Once("hud-move-close", e);
            }
        }

        public override bool GetBindingValueInternal(ref string _value, string _bindingName)
        {
            switch (_bindingName)
            {
                case "schmnote": _value = note; return true;
                case "schmnotevisible": _value = noteVisible ? "true" : "false"; return true;
                default: return base.GetBindingValueInternal(ref _value, _bindingName);
            }
        }

        // ---- the mode, for the panels, the community window and the console ----

        /// <summary>The mode is open on this screen.</summary>
        internal static bool ModeOpen(XUi xui)
        {
            return xui != null && xui.playerUI != null && xui.playerUI.windowManager != null && xui.playerUI.windowManager.IsWindowOpen(GroupName);
        }

        /// <summary>SC moves the HUD panels itself: not with MothUI's layout, whose Edit HUD moves them (they are its widgets there).</summary>
        internal static bool Available { get { return !ScMothUI.Layout; } }

        /// <summary>Opens the mode (modal: any other modal window closes); false with the reason, a player-facing line.</summary>
        internal static bool Open(EntityPlayerLocal player, out string why)
        {
            why = null;
            if (!Available) { why = Localization.Get("scHudMoveMothUI"); return false; }
            GUIWindowManager wm = player != null && player.PlayerUI != null ? player.PlayerUI.windowManager : null;
            GUIWindow win;
            if (wm == null || !wm.TryGetWindow(GroupName, out win)) { why = Localization.Get("scHudMoveCannot"); return false; }
            if (player.IsDead()) { why = Localization.Get("scHudMoveCannot"); return false; }
            if (wm.IsWindowOpen(GroupName)) return true;
            wm.Open(GroupName, true);
            if (wm.IsWindowOpen(GroupName)) return true;
            why = Localization.Get("scHudMoveCannot");          // nothing opened (the HUD fully hidden)
            return false;
        }

        /// <summary>
        /// sc ui move / scl ui move: the console is open as it is typed, and NGUI takes no mouse button while it is (the cursor
        /// controller's clicks are off with GUIWindowConsole open), and Esc closing the console must not close the mode too. So
        /// the first frame after the console closes decides (FrameTick, from ModApi's GameUpdate handler: every frame on a
        /// client, paused or not, whether the HUD's toolbelt group is open or not - the ESC menu, a dialog, the tip window and a
        /// quest offer close that group, so the panels' own refresh would wait for them), once: the mode opens, or, with any
        /// modal window up then (the ESC menu is one: PlayerMoveController opens it by SwitchVisible, modal by default), the
        /// request is dropped with a line saying so, rather than have the mode pop up whenever that window closes. The request
        /// is for this screen and player only (a world exit drops it: DropRequest), and lapses after RequestSeconds (the console
        /// left open). False: no local player's screen to open it on.
        /// </summary>
        internal static bool RequestFromConsole()
        {
            LocalPlayerUI ui = LocalPlayerUI.GetUIForPrimaryPlayer();
            if (ui == null || ui.xui == null || ui.entityPlayer == null) { DropRequest(); return false; }
            requestXui = ui.xui;
            requestPlayer = ui.entityPlayer;
            requestUntil = Time.unscaledTime + RequestSeconds;
            return true;
        }

        /// <summary>Forgets a waiting sc ui move (world exit: ModApi's WorldShuttingDown; a used or lapsed request).</summary>
        internal static void DropRequest()
        {
            requestUntil = -1f;
            requestXui = null;
            requestPlayer = null;
        }

        /// <summary>A request waiting for the console to close (for sc ui).</summary>
        internal static bool RequestPending { get { return requestUntil >= 0f && Time.unscaledTime <= requestUntil; } }

        /// <summary>Every frame on a machine with a screen (ModApi's GameUpdate handler): a waiting sc ui move decided (Tick).</summary>
        internal static void FrameTick()
        {
            if (requestUntil < 0f) return;               // nothing waiting: one float test a frame
            LocalPlayerUI ui = LocalPlayerUI.GetUIForPrimaryPlayer();
            Tick(ui != null ? ui.xui : null);
        }

        /// <summary>Opens the mode sc ui move asked for, on the first frame after the console closed - or drops the request.</summary>
        internal static void Tick(XUi xui)
        {
            if (requestUntil < 0f) return;
            if (Time.unscaledTime > requestUntil || xui == null || xui != requestXui || xui.playerUI == null
                || xui.playerUI.entityPlayer == null || xui.playerUI.entityPlayer != requestPlayer)
            {
                DropRequest();                           // lapsed, or another world's screen or player: never opens it there
                return;
            }
            if (GUIWindowConsole.IsOpen()) return;       // (the console is not a modal window: GUIWindowConsole.Open, _bModal false)
            EntityPlayerLocal player = requestPlayer;
            DropRequest();                               // this frame decides, once
            if (ModeOpen(xui)) return;                   // typed over the open mode: it stays open
            GUIWindowManager wm = xui.playerUI.windowManager;
            if (wm == null) return;
            if (wm.IsModalWindowOpen())                  // the backpack, a trader, the ESC menu...: not later, when it closes
            {
                ScCommunity.Tell(player, Localization.Get("scHudMoveBusy"), "ui_denied");
                return;
            }
            string why;
            if (!Open(player, out why)) ScCommunity.Tell(player, why, "ui_denied");
        }

        /// <summary>A HUD panel's window over every HUD window while the mode is open (on), back to its own depth after (off).</summary>
        internal static void Raise(XUiV_Window w, bool on)
        {
            if (w == null || w.panel == null) return;
            int depth = on ? Math.Max(RaisedDepth, w.Depth + 1) : w.Depth + 1;   // w.Depth + 1: XUiV_Window.InitView's own
            if (w.panel.depth != depth) w.panel.depth = depth;
        }
    }

    /// <summary>
    /// Round HM1: one HUD panel's part in the Move HUD panels mode (XUiC_ScHomeStatus, XUiC_ScFacilityHud): its ScWindowMover, built
    /// at Init with the window's place then as the default - wherever windows.xml and every UI mod's patches put it (CATUI's,
    /// AshfallUI's, Steelshot UI's), so only a player's drag overrides it; none with MothUI's layout (MothUI's Edit HUD moves the
    /// panel there). Each refresh it follows the mode's opening and closing (the window raised, a drag the closing cut short kept)
    /// and keeps the window in its place. (A waiting sc ui move is not decided here: FrameTick, every frame.)
    /// </summary>
    internal sealed class ScHudPanel
    {
        private readonly XUiController owner;
        private readonly string key;
        private readonly ScWindowMover mover;
        private readonly Vector2i home;
        private bool moving;
        private int seen = -1;

        public ScHudPanel(XUiController owner, string key, string what)
        {
            this.owner = owner;
            this.key = key;
            XUiV_Window w = owner.ViewComponent as XUiV_Window;
            if (w == null || !XUiC_ScHudMove.Available) return;
            home = w.Position;
            mover = new ScWindowMover(owner, key, Home);
            if (!mover.Attach("scMoveArea")) ScLog.Err(what + ": no scMoveArea in its window - the Move HUD panels mode cannot drag it");
        }

        private bool Home(XUiV_Window w, out Vector2i p)
        {
            p = home;
            return true;
        }

        /// <summary>The Move HUD panels mode is open (and SC moves this panel): it shows, with its drag frame.</summary>
        public bool Moving { get { return moving; } }

        /// <summary>True once each time the mode opened or closed since the last call: the panel refreshes now.</summary>
        public bool ModeChanged()
        {
            if (seen == XUiC_ScHudMove.Version) return false;
            seen = XUiC_ScHudMove.Version;
            return true;
        }

        /// <summary>
        /// The toolbelt group opened: the window put in its place. A drag its closing cut short (the ESC menu, a dialog, the tip
        /// window or a quest offer closes the toolbelt group, and the mode with it: no DragEnd comes) is kept where it got to, as
        /// the mode's own closing keeps one (Refresh). Whether or not the mode is open again by now: its closing hid the drag
        /// frame, so no drag can still be under way - only one cut short, which FinishDrag saves (and none is a no-op).
        /// </summary>
        public void OnOpen()
        {
            if (mover == null) return;
            mover.FinishDrag();
            mover.Place();
        }

        /// <summary>Every refresh: the mode's start or end, the window's place.</summary>
        public void Refresh()
        {
            if (mover == null) return;
            bool on = XUiC_ScHudMove.ModeOpen(owner.xui);
            if (on != moving)
            {
                moving = on;
                if (!on) mover.FinishDrag();
                XUiC_ScHudMove.Raise(owner.ViewComponent as XUiV_Window, on);
            }
            if (!mover.Dragging) mover.Place();
        }

        /// <summary>Right-click's twin for sc ui reset: the default place, the saved one forgotten.</summary>
        public void Reset()
        {
            if (mover != null) mover.Reset();
            else ScUiLayout.Clear(key);
        }

        /// <summary>For sc ui: where the window sits, and whether SC moves it.</summary>
        public string Where()
        {
            return mover != null ? mover.Where() : "(MothUI's Edit HUD places it)";
        }
    }
}
