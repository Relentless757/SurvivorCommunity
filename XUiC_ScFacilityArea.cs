using System;
using UnityEngine;
using UnityEngine.Scripting;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round BX1 (decision 94): the facility area editor - a small modal window (Config/XUi_InGame/windows.xml
    /// windowScFacilityArea, group scfacarea in xui.xml, HM1's structure: no actionset attribute, the title bar drags it under
    /// ScUiLayout.FacArea). Opened by the Facilities tab's Edit area (XUiC_ScCommunity, btnFacArea) for the five boxed facilities
    /// while the player stands in the home zone. A -/+ pair per side (North +Z, South -Z, East +X, West -X, Up, Down) moves that
    /// side out or in by a block (shift-click: 5), within ScFacilityArea.PushInZone's limits (1 block, the caps, the zone's
    /// bounding rectangle, the world's height). It shows the size and the server's preview of the draft (the op facility.area's
    /// mode 2: asked about 0.3 s after the last click on a client, at once in single player or on the host), and warns when no
    /// anchor piece is inside.
    ///  - Done saves the draft (mode 0, with the edit counter the editor opened at: a stale one is refused and the draft dropped);
    ///    Reset deletes the saved area now (mode 1: the default square returns); Cancel and Esc drop the draft.
    ///  - Look around closes the window but keeps the draft and its outline (ScAreaOutline, drawn every frame while a draft is
    ///    open, this player's only); Edit area on the same facility brings the window back. A draft ends when the player leaves
    ///    the home zone, after 10 minutes untouched, on death and with the world.
    /// The checklist HUD keeps showing the saved state meanwhile (the window is modal, so it hides while the window is open).
    /// Button ids for a UI skin: btnNorthMinus/btnNorthPlus ... btnDownMinus/btnDownPlus, btnAreaReset, btnAreaLook,
    /// btnAreaCancel, btnAreaDone, dragBar.
    /// </summary>
    [Preserve]
    public class XUiC_ScFacilityArea : XUiController
    {
        public const string GroupName = "scfacarea";
        public const float PreviewDelay = 0.3f;
        public const float DraftLapseSeconds = 600f;
        public const int ShiftStep = 5;
        internal static readonly string[] SideNames = { "North", "South", "East", "West", "Up", "Down" };
        internal const string SideColor = "255,255,255,255", HotSideColor = "232,170,60,255";

        // ---- the draft: static, so Look around keeps it while the window is closed ----
        private static bool open;               // a draft is being edited (the window open, or Look around)
        private static string draftId = "";
        private static FacBox draft;
        private static int draftSeen;           // the edit counter the editor opened at (ScFacilityArea.Edits)
        private static int lastSide = -1;
        private static float touched;
        private static EntityPlayerLocal draftPlayer;
        private static string previewLine = "", warnLine = "";
        private static bool previewDue, noAnchor;
        private static float previewAt;
        private static int previewToken;
        private static bool busy;               // a save or reset is on its way
        private static int version;             // the window refreshes its bindings when this moves

        private ScWindowMover mover;
        private Vector2i home;
        private bool lookingAround, ending;
        private int seenVersion = -1;

        /// <summary>A draft is open (the window or Look around): the outline's and the Edit area button's question.</summary>
        public static bool DraftOpen { get { return open; } }
        public static string DraftFacility { get { return open ? draftId : ""; } }
        public static FacBox DraftBox { get { return draft; } }
        public static int LastSide { get { return lastSide; } }

        public override void Init()
        {
            base.Init();
            for (int i = 0; i < ScFacilityArea.Sides; i++)
            {
                int side = i;
                Hook("btn" + SideNames[i] + "Minus", () => Push(side, -1));
                Hook("btn" + SideNames[i] + "Plus", () => Push(side, 1));
            }
            Hook("btnAreaDone", () => Save(ScFacilityArea.ModeSave));
            Hook("btnAreaReset", () => Save(ScFacilityArea.ModeReset));
            Hook("btnAreaCancel", () => End(true));
            Hook("btnAreaLook", LookAround);
            XUiV_Window w = ViewComponent as XUiV_Window;
            if (w != null)
            {
                home = w.Position;
                mover = new ScWindowMover(this, ScUiLayout.FacArea, Home);
                if (!mover.Attach("dragBar")) ScLog.Err("area editor: no dragBar in windowScFacilityArea - the window cannot be moved");
            }
        }

        private void Hook(string id, Action action)
        {
            XUiController c = GetChildById(id);
            if (c == null) { ScLog.Err("area editor: no " + id + " in windowScFacilityArea"); return; }
            c.OnPress += (s, m) => { if (m == -1) { try { action(); } catch (Exception e) { ScLog.Once("area-editor-" + id, e); } } };
        }

        private bool Home(XUiV_Window w, out Vector2i p)
        {
            p = home;
            return true;
        }

        public override void OnOpen()
        {
            base.OnOpen();
            lookingAround = false;
            ending = false;
            seenVersion = -1;
            if (mover != null)
            {
                mover.EndDrag();
                mover.Place();
            }
            try
            {
                if (xui != null && xui.playerUI != null && xui.playerUI.CursorController != null)
                {
                    xui.playerUI.CursorController.Locked = false;
                    xui.playerUI.CursorController.SetCursorHidden(false);
                }
                RefreshBindings();
            }
            catch (Exception e)
            {
                ScLog.Once("area-editor-open", e);
            }
        }

        public override void OnClose()
        {
            base.OnClose();
            if (mover != null) mover.FinishDrag();
            // Esc (or another window taking the screen) is Cancel; Look around and the buttons that end it say so first
            if (!lookingAround && !ending) Drop();
            lookingAround = false;
            ending = false;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (mover != null && !mover.Dragging && windowGroup != null && windowGroup.isShowing) mover.Place();
            if (seenVersion != version)
            {
                seenVersion = version;
                RefreshBindings();
            }
        }

        // ------------------------------------------------------------------ the buttons ----

        private void Push(int side, int sign)
        {
            if (!open || busy) return;
            int step = InputUtils.ShiftKeyPressed ? ShiftStep : 1;
            FacBox next = ScFacilityArea.PushInZone(draft, side, sign * step);
            lastSide = side;
            touched = Time.unscaledTime;
            if (!next.Equals(draft))
            {
                draft = next;
                AskPreview();
            }
            version++;
        }

        private void LookAround()
        {
            if (!open) return;
            touched = Time.unscaledTime;
            lookingAround = true;
            CloseWindow();
        }

        private void Save(int mode)
        {
            if (!open || busy) return;
            busy = true;
            warnLine = "";
            version++;
            string id = draftId;
            int token = ++previewToken;            // a late preview never writes over the outcome
            ScActions.Request(ScFacilityArea.Op, new[] { mode, draft.X1, draft.Y1, draft.Z1, draft.X2, draft.Y2, draft.Z2, draftSeen }, new[] { id }, r =>
            {
                busy = false;
                version++;
                if (!open || draftId != id || token != previewToken) return;
                if (r.Ok)
                {
                    EntityPlayerLocal p = draftPlayer;
                    End(true);
                    ScCommunity.Tell(p, r.Text, "");
                    return;
                }
                if (r.Message == "scFacAreaChanged")
                {
                    EntityPlayerLocal p = draftPlayer;
                    End(true);                    // the saved area moved under the draft: start again from what is saved now
                    ScCommunity.Tell(p, r.Text, "ui_denied");
                    return;
                }
                warnLine = r.Text;
            });
        }

        /// <summary>The draft ends (Done, Reset, Cancel, a stale save); the window closes when it is open.</summary>
        private void End(bool closeWindow)
        {
            Drop();
            if (!closeWindow) return;
            ending = true;
            CloseWindow();
        }

        private void CloseWindow()
        {
            try
            {
                if (xui != null && xui.playerUI != null && xui.playerUI.windowManager != null) xui.playerUI.windowManager.Close(GroupName);
            }
            catch (Exception e)
            {
                ScLog.Once("area-editor-close", e);
            }
        }

        // ------------------------------------------------------------------ the draft ----

        /// <summary>
        /// The Facilities tab's Edit area (client side, no server call): a new draft of id's area - the area set by hand when there is
        /// one (facbox=), else the default square the server worked out (faclv=), else a square of the facility's size at the
        /// player's feet - limited to the zone and the caps; or, with a draft of the same facility open (Look around), that draft
        /// again. Opens the window. False with why: not in the home zone, no home, a facility with no area, no window.
        /// </summary>
        internal static bool Begin(EntityPlayerLocal player, string id, out string why)
        {
            why = null;
            FacDef d = ScFacilityKinds.Def(id);
            if (!ScFacilityArea.Boxed(d)) { why = Localization.Get("scFacAreaNoBox"); return false; }
            if (player == null || player.IsDead() || !ScRegistry.Ready || !ScRegistry.Community.HasHome) { why = Localization.Get("scNeedHome"); return false; }
            Vector3i feet = player.GetBlockPosition();
            if (!ScZone.Contains(feet)) { why = Localization.Get("scFacAreaNotHome"); return false; }
            GUIWindowManager wm = player.PlayerUI != null ? player.PlayerUI.windowManager : null;
            GUIWindow win;
            if (wm == null || !wm.TryGetWindow(GroupName, out win)) { why = Localization.Get("scFacAreaCannot"); return false; }
            if (!open || draftId != d.Id || draftPlayer != player)
            {
                Community c = ScRegistry.Community;
                FacBox start;
                if (!ScFacilityArea.TryCustom(c, d, out start))
                {
                    FacState s = ScFacilityKinds.State(d.Id);
                    start = s.HasSite ? s.Box : FacBox.Around(feet, d.Radius(), d.Span());
                }
                draft = ScFacilityArea.LimitToZone(start);
                draftId = d.Id;
                draftSeen = ScFacilityArea.Edits(c, d.Id);
                draftPlayer = player;
                lastSide = -1;
                previewLine = Localization.Get("scFacAreaChecking");
                warnLine = "";
                noAnchor = false;
                busy = false;
                open = true;
                AskPreview();
            }
            touched = Time.unscaledTime;
            version++;
            if (!wm.IsWindowOpen(GroupName)) wm.Open(GroupName, true);
            if (wm.IsWindowOpen(GroupName)) return true;
            why = Localization.Get("scFacAreaCannot");
            return false;
        }

        /// <summary>The draft is dropped (no server call); the outline goes with the next frame.</summary>
        internal static void Drop()
        {
            open = false;
            draftId = "";
            draftPlayer = null;
            lastSide = -1;
            previewDue = false;
            previewToken++;
            busy = false;
            version++;
        }

        /// <summary>ModApi, WorldShuttingDown: no draft into the next world.</summary>
        internal static void DropDraft()
        {
            Drop();
            ScAreaOutline.Reset();
        }

        private static void AskPreview()
        {
            previewDue = true;
            previewAt = ScCommunity.IsHost ? 0f : Time.unscaledTime + PreviewDelay;   // single player and the host: at once
            if (ScCommunity.IsHost) SendPreview();
        }

        private static void SendPreview()
        {
            previewDue = false;
            if (!open) return;
            string id = draftId;
            int token = ++previewToken;
            FacDef d = ScFacilityKinds.Def(id);
            ScActions.Request(ScFacilityArea.Op, new[] { ScFacilityArea.ModePreview, draft.X1, draft.Y1, draft.Z1, draft.X2, draft.Y2, draft.Z2, draftSeen }, new[] { id }, r =>
            {
                if (!open || draftId != id || token != previewToken) return;     // an older answer, or another draft
                previewLine = ScFacilityArea.PreviewText(d, r);
                noAnchor = r.Ok && r.HintInt("anchor", 1) == 0;
                bool stale = r.Ok && r.HasHint("edits") && r.HintInt("edits", draftSeen) != draftSeen;
                warnLine = stale ? Localization.Get("scFacAreaChanged") : noAnchor ? ScFacilityArea.NoAnchorWarning(d) : "";
                version++;
            });
        }

        /// <summary>
        /// ModApi's GameUpdate, every frame (one bool test while no draft is open): the outline, the debounced preview, and the
        /// draft's end when its player is gone or dead, left the home zone, or left it untouched DraftLapseSeconds.
        /// </summary>
        internal static void FrameTick()
        {
            if (!open) return;
            EntityPlayerLocal p = draftPlayer;
            bool gone = p == null || p.IsDead() || !ScRegistry.Ready || !ScRegistry.Community.HasHome || GameManager.Instance == null || GameManager.Instance.World == null
                        || GameManager.Instance.World.GetPrimaryPlayer() != p;
            string why = null;
            if (!gone && !ScZone.Contains(p.GetBlockPosition())) why = "scFacAreaLeftZone";
            else if (!gone && Time.unscaledTime - touched > DraftLapseSeconds && !WindowOpen(p)) why = "scFacAreaLapsed";
            if (gone || why != null)
            {
                Drop();
                if (p != null && WindowOpen(p)) p.PlayerUI.windowManager.Close(GroupName);
                if (why != null && p != null) ScCommunity.Tell(p, Localization.Get(why), "");
                return;
            }
            if (previewDue && Time.unscaledTime >= previewAt) SendPreview();
            ScAreaOutline.Show(draft, lastSide);
        }

        private static bool WindowOpen(EntityPlayerLocal p)
        {
            return p != null && p.PlayerUI != null && p.PlayerUI.windowManager != null && p.PlayerUI.windowManager.IsWindowOpen(GroupName);
        }

        // ------------------------------------------------------------------ bindings ----

        public override bool GetBindingValueInternal(ref string _value, string _bindingName)
        {
            switch (_bindingName)
            {
                case "scfatitle": _value = open ? string.Format(Localization.Get("scFacAreaTitle"), ScFacilityKinds.Name(draftId)) : ""; return true;
                case "scfasize": _value = open ? ScFacilityArea.SizeText(draft) : ""; return true;
                case "scfastate": _value = open ? StateLine() : ""; return true;
                case "scfapreview": _value = open ? previewLine : ""; return true;
                case "scfawarn": _value = open ? (busy ? Localization.Get("scFacAreaSaving") : warnLine) : ""; return true;
                case "scfawarnvisible": _value = (open && (busy || warnLine.Length > 0)) ? "true" : "false"; return true;
            }
            // scfaside<0..5>color: the side changed last in amber
            if (_bindingName != null && _bindingName.StartsWith("scfaside", StringComparison.Ordinal) && _bindingName.Length == 14 && _bindingName.EndsWith("color", StringComparison.Ordinal))
            {
                int side = _bindingName[8] - '0';
                _value = side == lastSide ? HotSideColor : SideColor;
                return true;
            }
            return base.GetBindingValueInternal(ref _value, _bindingName);
        }

        /// <summary>"Saved area", "Default area (none set yet)" or "Changed: not saved yet".</summary>
        private static string StateLine()
        {
            FacDef d = ScFacilityKinds.Def(draftId);
            FacBox saved = default(FacBox);
            bool custom = ScRegistry.Ready && ScFacilityArea.TryCustom(ScRegistry.Community, d, out saved);
            if (custom && saved.Equals(draft)) return Localization.Get("scFacAreaStateSaved");
            if (!custom && lastSide < 0) return Localization.Get("scFacAreaStateDefault");
            return Localization.Get("scFacAreaStateDraft");
        }
    }
}
