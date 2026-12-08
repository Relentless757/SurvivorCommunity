using System;
using UnityEngine;
using UnityEngine.Scripting;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round BX1 (decision 94): the facility area editor - a small modal window (Config/XUi_InGame/windows.xml
    /// windowScFacilityArea, group scfacarea in xui.xml, HM1's structure: no actionset attribute, the title bar drags it under
    /// ScUiLayout.FacArea) for the five boxed facilities. A -/+ pair per side (North +Z, South -Z, East +X, West -X, Up, Down)
    /// moves that side out or in by a block (shift-click: 5), within ScFacilityArea.PushInZone's limits (1 block, the caps, the
    /// zone's bounding rectangle, the world's height). It shows the size and the server's preview of the draft (the op
    /// facility.area's mode 2: asked about 0.3 s after the last change on a client, at once in single player or on the host), and
    /// warns when no anchor piece is inside.
    ///  - Done saves the draft (mode 0, with the edit counter the editor opened at: a stale one is refused and the draft dropped);
    ///    Reset deletes the saved area now (mode 1: the default square returns); Cancel drops the draft.
    /// Round AE1 (the user's layout K2): keys mode. The Facilities tab's Edit area (XUiC_ScCommunity, btnFacArea; the player must
    /// stand in the home zone) starts a draft with no window: the player walks and looks around freely while the numpad moves the
    /// box's sides (ScAreaKeys: the mapping, the repeat, the input gates) and the keys panel (XUiC_ScAreaKeys, on the HUD) shows
    /// the facility, the size, the preview, the warnings and the keys. FrameTick polls the keys every frame.
    ///  - Keypad 5 opens this window over the same draft; in the window, Keypad 5, Esc, Back to keys (btnAreaLook, the old Look
    ///    around) or another window taking the screen goes back to keys mode with the draft kept. Only Cancel, Done, Reset's
    ///    answer, a stale save and the end rules drop it.
    ///  - Edit area on the facility whose draft is open opens this window (a keyboard with no numpad still edits the old way).
    ///  - A draft ends after 10 minutes untouched (never while this window is open), on death, with the world, and when its player
    ///    is more than ScAreaKeys.LeaveMeters (16) outside the zone's rectangle (stepping outside the walls to look is fine).
    /// The outline (ScAreaOutline) shows every frame while a draft is open, this player's only. The checklist HUD keeps showing
    /// the saved state meanwhile (it hides while this window is open, as for any modal window).
    /// Button ids for a UI skin: btnNorthMinus/btnNorthPlus ... btnDownMinus/btnDownPlus, btnAreaReset, btnAreaLook,
    /// btnAreaCancel, btnAreaDone, dragBar.
    /// Rounds RA1 and SA1: the same editor for a box kind - a facility (draftId its id: the server's preview, Reset brings back
    /// its default square), the roam area or the safe area (draftId ScBaseAreas.Roam or Safe: the kind's caps and start box,
    /// the op base.area, Reset removes the box; no server preview - the preview line counts the outline's floor tiles, worked
    /// out with the kind's own floor rule, so it says what roaming or the safe pick can use).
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

        // ---- the draft: static, so keys mode keeps it while the window is closed ----
        private static bool open;               // a draft is being edited (keys mode, or the window open)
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
        private static int saveToken;           // review fix 2: a save's own token (a preview never moves it, so it never drops a save's reply)
        private static bool busy;               // a save or reset is on its way
        private static string saveWarn = "";    // a save's refusal, shown until the next change (a preview's answer does not hide it)
        private static bool startCropped;       // review fix 4: the start was cut to the caps or the zone, so it is not the default as it stands
        private static int version;             // the window refreshes its bindings when this moves
        private static int publishedVersion = -1;   // round AE1: the version the keys panel was last told (ScAreaKeys.Publish)

        private ScWindowMover mover;
        private Vector2i home;
        private bool ending;
        private int seenVersion = -1;

        /// <summary>A draft is open (keys mode or the window): the outline's and the Edit area button's question.</summary>
        public static bool DraftOpen { get { return open; } }
        public static string DraftFacility { get { return open ? draftId : ""; } }
        public static FacBox DraftBox { get { return draft; } }
        public static int LastSide { get { return lastSide; } }
        /// <summary>
        /// Rounds RA1 and SA1: the draft is the roam area's or the safe area's (draftId the kind), not a facility's.
        /// </summary>
        private static bool IsArea { get { return ScBaseAreas.IsKind(draftId); } }

        /// <summary>
        /// Fix round 1 (review L2): this player's draft of facility id is open (keys mode or the window): Edit area on that
        /// facility opens its window without the zone test, since the draft still lives up to ScAreaKeys.LeaveMeters outside.
        /// </summary>
        internal static bool DraftOpenFor(EntityPlayerLocal player, string id)
        {
            if (!open || player == null || draftPlayer != player || string.IsNullOrEmpty(id)) return false;
            if (ScBaseAreas.IsKind(id)) return draftId == id;          // rounds RA1 and SA1: a box kind
            FacDef d = ScFacilityKinds.Def(id);
            return d != null && d.Id == draftId;
        }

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
            // round AE1: Esc, Keypad 5, Back to keys or another window taking the screen: back to keys mode, the draft kept (was:
            // Esc dropped it); the buttons that end the draft (Cancel, a save's answer) drop it themselves first
            if (!ending && open)
            {
                touched = Time.unscaledTime;
                version++;
            }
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
            PushDraft(side, sign * (InputUtils.ShiftKeyPressed ? ShiftStep : 1));
        }

        /// <summary>
        /// A side of the draft moved by delta (out &gt; 0, in &lt; 0) within ScFacilityArea.PushInZone's limits: the window's -/+
        /// (shift-click: ShiftStep) and keys mode's keys (one block). It becomes the side changed last either way; true when the
        /// box changed. Nothing while a save is on its way.
        /// </summary>
        internal static bool PushDraft(int side, int delta)
        {
            if (!open || busy) return false;
            FacBox next = IsArea ? ScBaseAreas.PushInZone(draftId, draft, side, delta) : ScFacilityArea.PushInZone(draft, side, delta);
            lastSide = side;
            touched = Time.unscaledTime;
            bool changed = !next.Equals(draft);
            if (changed)
            {
                draft = next;
                saveWarn = "";
                AskPreview();
            }
            version++;
            return changed;
        }

        /// <summary>Back to keys (round AE1's name for Look around): the window closes, the draft stays in keys mode.</summary>
        private void LookAround()
        {
            if (!open) return;
            touched = Time.unscaledTime;
            CloseWindow();
        }

        /// <summary>
        /// Done (mode 0) or Reset (mode 1). Review fix 2: a save has its own token, and no preview goes while it is on its way
        /// (the due one is dropped here and asked again after a refusal), so a debounced preview can never drop the save's reply.
        /// Review fix 3: a client puts the reply's counter and box into its facbox= copy at once (ScFacilityArea.ApplyReply).
        /// </summary>
        private void Save(int mode)
        {
            if (!open || busy) return;
            busy = true;
            bool previewWasDue = previewDue;
            previewDue = false;
            previewToken++;                        // a preview on its way never writes over the outcome
            saveWarn = "";
            version++;
            string id = draftId;
            bool area = IsArea;
            int token = ++saveToken;
            ScActions.Request(area ? ScBaseAreas.Op : ScFacilityArea.Op, new[] { mode, draft.X1, draft.Y1, draft.Z1, draft.X2, draft.Y2, draft.Z2, draftSeen }, new[] { id }, r =>
            {
                // the server's counter moved even when this draft was dropped meanwhile: a client's copy follows it at once
                if (r.Ok && ScMirror.Active && ScRegistry.Ready)
                {
                    if (area) ScBaseAreas.ApplyReply(ScRegistry.Community, id, mode, r);
                    else ScFacilityArea.ApplyReply(ScRegistry.Community, id, mode, r);
                }
                if (token != saveToken) return;  // the draft was dropped (Drop moves the token on) or another began
                busy = false;
                version++;
                if (!open || draftId != id) return;
                if (r.Ok)
                {
                    EntityPlayerLocal p = draftPlayer;
                    End(true);
                    // review fix 10: formatted here, in this player's language
                    ScCommunity.Tell(p, area ? ScBaseAreas.DoneText(id, r) : ScFacilityArea.DoneText(id, r), "");
                    return;
                }
                if (r.Message == "scFacAreaChanged")
                {
                    EntityPlayerLocal p = draftPlayer;
                    End(true);                    // the saved area moved under the draft: start again from what is saved now
                    ScCommunity.Tell(p, r.Text, "ui_denied");
                    return;
                }
                saveWarn = r.Text;
                if (previewWasDue) AskPreview();  // the draft's preview the save held back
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
        /// The Facilities tab's Edit area (client side, no server call): a new draft of id's area - the area set by hand when
        /// there is one (facbox=), else the default square the server worked out (faclv=), else a square of the facility's size at
        /// the player's feet - limited to the zone and the caps - in keys mode, no window (round AE1); or, with a draft of the
        /// same facility open, that draft in the window (the way to the buttons without a numpad). False with why: not in the home
        /// zone (a new draft only: fix round 1, review L2 - the open draft's own facility reaches its window from up to
        /// ScAreaKeys.LeaveMeters outside the zone, where the draft still lives), no home, a facility with no area, no window.
        /// </summary>
        internal static bool Begin(EntityPlayerLocal player, string id, out string why)
        {
            why = null;
            bool area = ScBaseAreas.IsKind(id);            // rounds RA1 and SA1: the roam area or the safe area
            FacDef d = area ? null : ScFacilityKinds.Def(id);
            if (!area && !ScFacilityArea.Boxed(d)) { why = Localization.Get("scFacAreaNoBox"); return false; }
            string key = area ? id : d.Id;
            if (player == null || player.IsDead() || !ScRegistry.Ready || !ScRegistry.Community.HasHome) { why = Localization.Get("scNeedHome"); return false; }
            Vector3i feet = player.GetBlockPosition();
            if (!DraftOpenFor(player, key) && !ScZone.Contains(feet)) { why = Localization.Get("scFacAreaNotHome"); return false; }
            GUIWindowManager wm = player.PlayerUI != null ? player.PlayerUI.windowManager : null;
            GUIWindow win;
            if (wm == null || !wm.TryGetWindow(GroupName, out win)) { why = Localization.Get("scFacAreaCannot"); return false; }
            if (!open || draftId != key || draftPlayer != player)
            {
                Community c = ScRegistry.Community;
                FacBox start;
                if (area)
                {
                    // rounds RA1 and SA1: the saved box, else the kind's start box (ScBaseAreas.StartBox: the roam area the zone's
                    // rectangle around the claim's height, the safe area a small box at the feet) - a proposal: the state line
                    // says none is set until a side moves or Done saves it
                    bool saved = ScBaseAreas.TryBox(c, key, out start);
                    if (!saved)
                    {
                        int xMin, xMax, zMin, zMax;
                        ScZone.Bounds(out xMin, out xMax, out zMin, out zMax);
                        start = ScBaseAreas.StartBox(key, ScZone.Home, feet, xMin, xMax, zMin, zMax);
                    }
                    draft = ScBaseAreas.LimitToZone(key, start);
                    startCropped = saved && !draft.Equals(start);
                    draftSeen = ScBaseAreas.Edits(c, key);
                }
                else
                {
                    // the area set by hand (facbox=); else, a client right after its own Reset, the square the server answered
                    // with (review fix 3: faclv= may still show the old area); else the default square (faclv=; one still marked
                    // as set by hand is a client's copy from before a reset: not the default); else a square at the feet
                    if (!ScFacilityArea.TryCustom(c, d, out start) && !ScFacilityArea.TryResetHint(c, d, out start))
                    {
                        FacState s = ScFacilityKinds.State(d.Id);
                        start = s.HasSite && !s.Custom ? s.Box : FacBox.Around(feet, d.Radius(), d.Span());
                    }
                    draft = ScFacilityArea.LimitToZone(start);
                    startCropped = !draft.Equals(start);       // review fix 4: then the state line says "changed", not "default"
                    draftSeen = ScFacilityArea.Edits(c, d.Id);
                }
                draftId = key;
                draftPlayer = player;
                lastSide = -1;
                previewLine = Localization.Get("scFacAreaChecking");
                warnLine = "";
                saveWarn = "";
                noAnchor = false;
                busy = false;
                saveToken++;                               // a save of an older draft still on its way changes nothing here
                open = true;
                // rounds RA1 and SA1: the box kinds' preview is the outline's tiles (FrameTick)
                if (!area) AskPreview();
                touched = Time.unscaledTime;
                version++;
                ScLog.Out("area editor: " + key + " draft " + draft.Text() + " in keys mode (" + (ScCommunity.IsHost ? "host" : "client") + ")");
                return true;                               // round AE1: keys mode, no window
            }
            touched = Time.unscaledTime;
            version++;
            if (!wm.IsWindowOpen(GroupName)) wm.Open(GroupName, true);
            if (wm.IsWindowOpen(GroupName)) return true;
            why = Localization.Get("scFacAreaCannot");     // the draft stays in keys mode (round AE1; review fix 9 dropped it)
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
            saveToken++;            // review fix 2: a save on its way changes nothing here when it answers
            busy = false;
            saveWarn = "";
            version++;
            ScAreaKeys.Unpublish();     // round AE1: the keys panel hides, a key held is forgotten
            publishedVersion = -1;
        }

        /// <summary>ModApi, WorldShuttingDown: no draft into the next world.</summary>
        internal static void DropDraft()
        {
            Drop();
            ScAreaOutline.Reset();
        }

        private static void AskPreview()
        {
            if (IsArea) return;                 // rounds RA1 and SA1: no server preview for the box kinds (AreaPreview)
            previewDue = true;
            previewAt = ScCommunity.IsHost ? 0f : Time.unscaledTime + PreviewDelay;   // single player and the host: at once
            if (ScCommunity.IsHost) SendPreview();
        }

        private static void SendPreview()
        {
            previewDue = false;
            if (!open || busy) return;          // review fix 2: never while a save is on its way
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
        /// ModApi's GameUpdate, every frame (one bool test while no draft is open): the draft's end when its player is gone or
        /// dead, is more than ScAreaKeys.LeaveMeters outside the zone's rectangle (round AE1; was: outside the zone), or left it
        /// untouched DraftLapseSeconds with the window closed; then keys mode's keys (ScAreaKeys.Poll: a push, Keypad 5 to the
        /// window and back), the debounced preview, the keys panel's lines and the outline.
        /// </summary>
        internal static void FrameTick()
        {
            if (!open) return;
            EntityPlayerLocal p = draftPlayer;
            bool gone = p == null || p.IsDead() || !ScRegistry.Ready || !ScRegistry.Community.HasHome || GameManager.Instance == null || GameManager.Instance.World == null
                        || GameManager.Instance.World.GetPrimaryPlayer() != p;
            string why = null;
            if (!gone && FarFromZone(p.GetBlockPosition())) why = "scFacAreaLeftZone";
            else if (!gone && Time.unscaledTime - touched > DraftLapseSeconds && !WindowOpen(p)) why = "scFacAreaLapsed";
            if (gone || why != null)
            {
                string id = draftId;
                Drop();
                if (p != null && WindowOpen(p)) p.PlayerUI.windowManager.Close(GroupName);
                if (why != null && p != null) ScCommunity.Tell(p, Localization.Get(why), "");
                ScLog.Out("area editor: " + id + " draft ended (" + (why ?? "player gone or dead") + ")");
                return;
            }
            Keys(p);
            if (!open) return;
            if (previewDue && !busy && Time.unscaledTime >= previewAt) SendPreview();     // review fix 2: not while a save is on its way
            // rounds RA1 and SA1: the preview from the outline's tiles (moves version on a change)
            if (IsArea) AreaPreview();
            if (publishedVersion != version)
            {
                publishedVersion = version;
                ScAreaKeys.Publish(GroupName, Title(), draft, lastSide, StateLine(), previewLine, WarnLine());
            }
            ScAreaOutline.Show(draft, lastSide, Rule(draftId));
        }

        /// <summary>"Edit area: Kitchen", "Edit area: Roam area".</summary>
        private static string Title()
        {
            return string.Format(Localization.Get("scFacAreaTitle"), IsArea ? ScBaseAreas.Name(draftId) : ScFacilityKinds.Name(draftId));
        }

        /// <summary>
        /// Rounds RA1 and SA1: the outline's floor rule for a draft id (pure): the roam rule, the safe rule, else AE1's.
        /// </summary>
        internal static int Rule(string id)
        {
            return id == ScBaseAreas.Roam ? ScAreaOutline.RuleRoam : id == ScBaseAreas.Safe ? ScAreaOutline.RuleSafe : ScAreaOutline.RuleFacility;
        }

        /// <summary>
        /// Rounds RA1 and SA1: the box kinds' preview and warning lines from the outline's last finished tiles for this draft
        /// (ScAreaOutline.FloorResult): "412 floor blocks your people can roam to here, on 3 levels." / "38 spots to stand on
        /// here, on one level."; none: the no-floor warning. Moves version on when a line changed.
        /// </summary>
        private static void AreaPreview()
        {
            int tiles, levels;
            bool capped;
            string preview, warn;
            if (!ScAreaOutline.FloorResult(draft, Rule(draftId), out tiles, out levels, out capped))
            {
                preview = Localization.Get("scFacAreaChecking");
                warn = "";
            }
            else
            {
                preview = AreaPreviewText(draftId, tiles, levels, capped);
                warn = tiles == 0 ? Localization.Get("scAreaNoFloor") : "";
            }
            if (preview == previewLine && warn == warnLine) return;
            previewLine = preview;
            warnLine = warn;
            version++;
        }

        /// <summary>The preview line's text for a box kind (localized here): the tile count, on how many levels.</summary>
        internal static string AreaPreviewText(string kind, int tiles, int levels, bool capped)
        {
            string key = (kind == ScBaseAreas.Roam ? "scAreaRoamPreview" : "scAreaSafePreview") + (levels == 1 ? "1" : "");
            return string.Format(Localization.Get(key), tiles + (capped ? "+" : ""), levels);
        }

        /// <summary>Round AE1: the leave rule - more than ScAreaKeys.LeaveMeters outside the zone's bounding rectangle.</summary>
        private static bool FarFromZone(Vector3i pos)
        {
            int xMin, xMax, zMin, zMax;
            ScZone.Bounds(out xMin, out xMax, out zMin, out zMax);
            return ScAreaKeys.FarOutside(pos.x, pos.z, xMin, xMax, zMin, zMax, ScAreaKeys.LeaveMeters);
        }

        /// <summary>
        /// Round AE1: one frame of keys mode - a key's push (a refused fresh press says so with a sound; a refused repeat is
        /// silent), Keypad 5 to the window, Keypad 5 in the window back to keys mode. The sound plays in this player's head only
        /// (fix round 1, review L1: Entity.PlayOneShot without sound_in_head broadcasts it to the players nearby).
        /// </summary>
        private static void Keys(EntityPlayerLocal p)
        {
            int side, delta;
            switch (ScAreaKeys.Poll(p, GroupName, out side, out delta))
            {
                case ScAreaKeys.ActPush:
                    if (side >= 0 && !PushDraft(side, delta) && ScAreaKeys.Fresh && !busy) p.PlayOneShot("ui_denied", true);
                    break;
                case ScAreaKeys.ActMenu:
                    touched = Time.unscaledTime;
                    GUIWindowManager wm = p.PlayerUI.windowManager;
                    wm.Open(GroupName, true);
                    if (!wm.IsWindowOpen(GroupName)) p.PlayOneShot("ui_denied", true);
                    version++;
                    break;
                case ScAreaKeys.ActBack:
                    touched = Time.unscaledTime;
                    p.PlayerUI.windowManager.Close(GroupName);      // OnClose: back to keys mode
                    break;
            }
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
                case "scfatitle": _value = open ? Title() : ""; return true;
                // rounds RA1 and SA1: Reset's tooltip says what it does for the kind (a facility's default square, the whole
                // zone, none)
                case "scfaresettip": _value = Localization.Get(!open || !IsArea ? "scFacAreaResetTip" : draftId == ScBaseAreas.Roam ? "scAreaRoamResetTip" : "scAreaSafeResetTip"); return true;
                case "scfasize": _value = open ? ScFacilityArea.SizeText(draft) : ""; return true;
                case "scfastate": _value = open ? StateLine() : ""; return true;
                case "scfapreview": _value = open ? previewLine : ""; return true;
                case "scfawarn": _value = open ? WarnLine() : ""; return true;
                case "scfawarnvisible": _value = (open && (busy || saveWarn.Length > 0 || warnLine.Length > 0)) ? "true" : "false"; return true;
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

        /// <summary>
        /// The warning line: "Saving...", a save's refusal, else the preview's warning (no anchor inside, a stale draft).
        /// </summary>
        private static string WarnLine()
        {
            return busy ? Localization.Get("scFacAreaSaving") : saveWarn.Length > 0 ? saveWarn : warnLine;
        }

        /// <summary>
        /// "Saved area", "Default area (none set yet)" or "Changed: not saved yet". Review fix 4: a default square cut to the caps
        /// or the zone at the start is a change (Done saves the smaller box), so it says so from the first frame.
        /// </summary>
        private static string StateLine()
        {
            if (IsArea)
            {
                // rounds RA1 and SA1: "This is the saved area.", "No roam area yet. Your people roam the whole zone.",
                // "Changed. Not saved yet."
                FacBox kept = default(FacBox);
                bool has = ScRegistry.Ready && ScBaseAreas.TryBox(ScRegistry.Community, draftId, out kept);
                return Localization.Get(AreaStateKey(draftId, has, has && kept.Equals(draft), lastSide, startCropped));
            }
            FacDef d = ScFacilityKinds.Def(draftId);
            FacBox saved = default(FacBox);
            bool custom = ScRegistry.Ready && ScFacilityArea.TryCustom(ScRegistry.Community, d, out saved);
            return Localization.Get(StateKey(custom, custom && saved.Equals(draft), lastSide, startCropped));
        }

        /// <summary>Rounds RA1 and SA1: StateLine's key for a box kind (pure: the harness checks it).</summary>
        internal static string AreaStateKey(string kind, bool saved, bool sameAsSaved, int lastSide, bool startCropped)
        {
            if (saved && sameAsSaved) return "scFacAreaStateSaved";
            if (!saved && lastSide < 0 && !startCropped) return kind == ScBaseAreas.Roam ? "scAreaRoamStateNone" : "scAreaSafeStateNone";
            return "scFacAreaStateDraft";
        }

        /// <summary>StateLine's key (pure: the harness checks it).</summary>
        internal static string StateKey(bool custom, bool sameAsSaved, int lastSide, bool startCropped)
        {
            if (custom && sameAsSaved) return "scFacAreaStateSaved";
            if (!custom && lastSide < 0 && !startCropped) return "scFacAreaStateDefault";
            return "scFacAreaStateDraft";
        }
    }
}
