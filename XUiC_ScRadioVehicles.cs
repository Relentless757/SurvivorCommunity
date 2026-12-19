using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round VS1 (2026-12-19, user: cycling through every vehicle one by one was tedious): the Military tab's Vehicle category
    /// and the Select Vehicle window (Tools/generate_radio_ui.py mil_drops and mil_vehicles).
    ///
    /// THE PICK ROW. Vehicle shows btnMilVehSelect ("Select Vehicle") where MIL3's picker cycled the vehicles, and beside it
    /// the pick ({milvehpick}: "Humvee (tier 3)", or why there is none) over its cost ({milcost}). Request (MIL1's) calls the
    /// pick: select, then request. None is picked until the player picks one (the server's scMilVehicleNoPick).
    ///
    /// THE WINDOW. btnMilVehSelect opens it over the radio (a part of the radio's own window, milVehSelect, shown by
    /// {milvsopen}, over a veil that takes the clicks and the wheel): one page per tier of GRANITE's vehicle lineup
    /// (ScMilLineup: the server's; a client shows the one its view brought, hints vl, vd, vp), in tier order. A page: the
    /// tier, its cost and whether the community's level opens it (a locked tier shows its vehicles grayed, "Level 4" on each,
    /// and they can't be picked); the cards - one big card, two stacked or a grid of up to six (MilitaryVehicleLineup), each
    /// a live 3D preview (ScVehiclePreview, turning slowly; dragged, it turns by hand), the name and its state (Selected,
    /// Not installed here: a vehicle the host lists that this machine lacks, still pickable - the server checks its own);
    /// "Tier 2 - 2 of 4"; when the lineup changes. The wheel anywhere over it pages (down: the next tier), and so do the
    /// arrows. It opens on the pick's page, else the lowest tier the level opens. Clicking an open vehicle picks it and closes
    /// the window; Close or Esc closes it and changes nothing (Esc is the window's while it shows: the radio's group is not
    /// Esc-closable meanwhile, vanilla's XUiC_CamPositionAdd way, given back a frame after it closes).
    ///
    /// Only the shown page's vehicles are loaded and rendered, each at most every 1/30 s and all of them together at most 60
    /// times a second (a page of six turns at 10 frames a second each): a new page's first renders are spread over the first
    /// interval, and a frame renders at most what 60 a second allows for its length (one at 60 fps), so cards that finish
    /// loading together don't all render in one frame. Leaving a page drops its copies and their full-resolution requests
    /// (ScVehiclePreview.Drop); the window's close takes the rest, the rig and the textures (ScVehiclePreview.Clear); the
    /// loaded prefabs stay for the session.
    ///
    /// A CONTROLLER. The radio's buttons take a controller's Submit the way vanilla's windows do: the game's soft cursor turns
    /// it into a left click (CursorControllerAbs.GetMouseButtonDown), touch id -1, so Hook's m == -1 test passes. While this
    /// window shows, the cursor's navigation is locked to it (SetNavigationLockView, XUiC_ConfirmationPrompt's way) with the
    /// first card selected, so the controller can't reach the radio's buttons under the veil; the lock goes when it closes.
    ///
    /// A pick the lineup no longer has (it turned over, or sc mil lineup next) is dropped, with scMilVehicleRotated in the footer.
    /// </summary>
    public partial class XUiC_ScRadio
    {
        /// <summary>The card slots: 1 the single card, 2-3 the two stacked, 4-9 the grid of up to six (the generator's VS_LAYOUTS).</summary>
        private const int VehSlots = 9;
        private static readonly int[][] VehLayouts = { new[] { 1 }, new[] { 2, 3 }, new[] { 4, 5, 6, 7, 8, 9 } };
        private const float VehSpinDegPerSec = 18f, VehStartYaw = -30f, VehStartPitch = 12f, VehDegPerPx = 0.4f, VehZoom = 1f;
        private const float VehMinInterval = 1f / 30f, VehRendersPerSec = 60f, VehTexScale = 1.5f;
        private const int VehTexMax = 1280;

        /// <summary>A client's copy of the server's lineup and the day it changes (the view's vl, vd; null until one came), for the session.</summary>
        private static List<ScMilLineup.Pick> vehLineup;
        private static string vehLineupRaw;
        private static int vehChangeDay;

        private sealed class VehPage
        {
            public int Tier;
            public readonly List<ScMilLineup.Pick> Picks = new List<ScMilLineup.Pick>();
        }

        private sealed class VehCard
        {
            public XUiV_Texture View;
            public RenderTexture Rt;
            public string Item = "", Name = "", Vehicle = "";
            public bool Installed, Drawn, Dirty, Dragging;
            public ScVehiclePreview.State State = ScVehiclePreview.State.Missing;
            public float Yaw, Pitch = VehStartPitch, NextDraw;
        }

        private readonly List<VehPage> vehPages = new List<VehPage>();
        private readonly VehCard[] vehCards = new VehCard[VehSlots + 1];   // 1-based
        private bool vehOpen;
        private int vehPage, vehLayout = -1;
        private string vehPagesKey = "";
        private float vehSpin, vehWheelAt = -10f, vehLastFrame = -1f, vehBudget;
        private bool vehEscWas, vehEscHeld;
        private GUIWindow vehEscWindow;
        private int vehEscRestoreFrame = -1;
        private bool vehNavWant;                                       // lock the controller's navigation to the window once it shows
        private XUiView vehNavView;                                    // the window's view while the lock is SC's

        /// <summary>Init's part: Select Vehicle, the window's Close, arrows and cards (none a station control), the wheel and the texture views.</summary>
        private void HookVehicles()
        {
            Hook("btnMilVehSelect", OpenVehSel);
            Hook("btnMilVehClose", () => CloseVehSel(false));
            Hook("btnMilVehPrev", () => VehTurnPage(-1));
            Hook("btnMilVehNext", () => VehTurnPage(1));
            foreach (string id in new[] { "milVehWheel", "btnMilVehClose", "btnMilVehPrev", "btnMilVehNext" })
            {
                XUiController w = GetChildById(id);
                if (w != null) w.OnScroll += VehScrolled;
            }
            for (int i = 1; i <= VehSlots; i++)
            {
                int slot = i;
                vehCards[slot] = new VehCard();
                Hook("btnMilVeh" + slot, () => PickVehCard(slot));
                XUiController b = GetChildById("btnMilVeh" + slot);
                if (b != null)
                {
                    b.OnScroll += VehScrolled;
                    b.OnDrag += (s, type, delta) => VehDragged(slot, type, delta);
                }
                XUiController t = GetChildById("milVehTex" + slot);
                vehCards[slot].View = t != null ? t.ViewComponent as XUiV_Texture : null;
                if (vehCards[slot].View == null) ScLog.Err("radio window: no texture named 'milVehTex" + slot + "' in windows.xml");
            }
        }

        /// <summary>Per world (NewWorld): the client's lineup copy and the pick go.</summary>
        private static void VehNewWorld()
        {
            vehLineup = null;
            vehLineupRaw = null;
            vehChangeDay = 0;
            milVehicle = "";
        }

        // ---- the lineup the window shows ----

        /// <summary>The lineup: the host's own roll, a client's copy of the server's (null until its view brought one).</summary>
        private static List<ScMilLineup.Pick> VehLineup() { return Client ? vehLineup : ScRegistry.Loaded ? ScMilLineup.Current() : null; }

        private static int VehChangeDay() { return Client ? vehChangeDay : ScMilLineup.ChangeDay(); }

        /// <summary>A client's answer brought the lineup: kept, and the pick checked against it.</summary>
        private void VehFromView()
        {
            if (!Client || !view.VehHas) return;
            if (vehLineupRaw != view.VehLineup)
            {
                vehLineupRaw = view.VehLineup;
                vehLineup = ScMilLineup.Decode(view.VehLineup);
            }
            vehChangeDay = view.VehChangeDay;
            VehCheckPick();
            if (vehOpen) VehRebuild();
        }

        /// <summary>The pick is no longer in the lineup (it turned over): dropped, with the reason in the footer.</summary>
        private void VehCheckPick()
        {
            List<ScMilLineup.Pick> l = VehLineup();
            if (l == null || string.IsNullOrEmpty(milVehicle) || ScMilLineup.Find(l, milVehicle) != null) return;
            ScLog.Out("radio window: the vehicle picked, " + milVehicle + ", is not in GRANITE's lineup any more - the pick is dropped");
            milVehicle = "";
            if (IsShowing()) message = Localization.Get("scMilVehicleRotated");
            AskView(true);
        }

        /// <summary>The pick's lineup entry, or null.</summary>
        private static ScMilLineup.Pick VehPick() { return ScMilLineup.Find(VehLineup(), milVehicle); }

        /// <summary>The name a vehicle shows: this machine's when it has the item, else the lineup's (the server's).</summary>
        private static string VehName(ScMilLineup.Pick p)
        {
            if (p == null) return "";
            ItemClass ic = ItemClass.GetItemClass(p.Item, true);
            string n = ic != null ? ic.GetLocalizedItemName() : null;
            return !string.IsNullOrEmpty(n) ? n : p.Name.Length > 0 ? p.Name : p.Item;
        }

        private bool VehLocked(int tier) { return MilLevelNow() < ScMilVehicles.LevelFor(tier); }

        /// <summary>Select Vehicle can open: GRANITE on and in contact, and a lineup with something in it.</summary>
        private bool VehSelectReady()
        {
            if (!MilOn() || !MilContacted()) return false;
            List<ScMilLineup.Pick> l = VehLineup();
            return l != null && l.Count > 0;
        }

        /// <summary>The pick row's words: the pick and its tier; else why none - none flown, none open yet, none picked yet.</summary>
        private string VehPickText()
        {
            if (!MilOn() || !MilContacted()) return "";
            List<ScMilLineup.Pick> l = VehLineup();
            if (l == null) return "";
            ScMilLineup.Pick p = VehPick();
            if (p != null) return string.Format(Localization.Get("scMilPickVehicle"), VehName(p), p.Tier);
            if (l.Count == 0) return Localization.Get("scMilPickVehicleNone");
            int first = ScMilLineup.FirstLevel(l);
            if (MilLevelNow() < first) return string.Format(Localization.Get("scMilPickVehicleLocked"), ScMilitary.LevelLine(first));
            return Localization.Get("scMilPickVehicleEmpty");
        }

        // ---- the window ----

        private void OpenVehSel()
        {
            if (!VehSelectReady())
            {
                EntityPlayerLocal p = Player;
                if (p != null) p.PlayOneShot("ui_denied", true);
                return;
            }
            vehPagesKey = "";
            VehRebuild();
            if (vehPages.Count == 0) return;
            ScMilLineup.Pick pick = VehPick();
            int page = -1, open = -1;
            for (int i = 0; i < vehPages.Count; i++)
            {
                if (pick != null && vehPages[i].Tier == pick.Tier) page = i;
                if (open < 0 && !VehLocked(vehPages[i].Tier)) open = i;
            }
            vehPage = page >= 0 ? page : open >= 0 ? open : 0;
            vehOpen = true;
            vehSpin = 0f;
            vehLastFrame = Time.unscaledTime;
            // Esc closes this window, not the radio, while it shows (given back by CloseVehSel / VehFrame): the modal window's
            // flag, as XUiC_CamPositionAdd's
            GUIWindow g = xui != null && xui.playerUI != null && xui.playerUI.windowManager != null ? xui.playerUI.windowManager.GetModalWindow() : null;
            if (g != null && !vehEscHeld)
            {
                vehEscWas = g.isEscClosable;
                g.isEscClosable = false;
                vehEscWindow = g;
                vehEscHeld = true;
            }
            vehEscRestoreFrame = -1;
            vehNavWant = true;
            VehShowPage();
            RefreshBindings();
        }

        /// <summary>Closes the window: no pick changes here. now: the radio itself closes, so Esc is given back at once.</summary>
        private void CloseVehSel(bool now)
        {
            bool was = vehOpen;
            vehOpen = false;
            vehNavWant = false;
            VehNavUnlock(!now && was);
            for (int i = 1; i <= VehSlots; i++)
            {
                VehCard c = vehCards[i];
                if (c == null) continue;
                if (c.View != null) c.View.Texture = null;
                ScVehiclePreview.DropTexture(ref c.Rt);
                c.Item = c.Name = c.Vehicle = "";
                c.Drawn = c.Dragging = false;
                c.State = ScVehiclePreview.State.Missing;
            }
            vehLayout = -1;
            ScVehiclePreview.Clear();
            if (vehEscHeld)
            {
                if (now) VehGiveEscBack();
                else vehEscRestoreFrame = Time.frameCount + 1;        // the Esc that closed it must not close the radio this frame too
            }
            if (was && !now) RefreshBindings();
        }

        /// <summary>The controller's navigation, locked to the window, given back (again: Select Vehicle selected).</summary>
        private void VehNavUnlock(bool again)
        {
            XUiView v = vehNavView;
            vehNavView = null;
            if (v == null) return;
            try
            {
                CursorControllerAbs cc = xui != null && xui.playerUI != null ? xui.playerUI.CursorController : null;
                if (cc == null || !ReferenceEquals(cc.lockNavigationToView, v)) return;   // someone else's lock now: theirs
                cc.SetNavigationLockView(null);
                if (again)
                {
                    XUiController b = GetChildById("btnMilVehSelect");
                    if (b != null) b.SelectCursorElement(true);
                }
            }
            catch (Exception e) { ScLog.Once("radio-vehicles-nav-unlock", e); }
        }

        /// <summary>The window shows now (its binding came): the controller's navigation locked to it, the first card selected.</summary>
        private void VehNavLock()
        {
            vehNavWant = false;
            XUiController w = GetChildById("milVehSelect");
            XUiView v = w != null ? w.ViewComponent : null;
            CursorControllerAbs cc = xui != null && xui.playerUI != null ? xui.playerUI.CursorController : null;
            if (v == null || cc == null) return;
            XUiController first = vehLayout >= 0 ? GetChildById("btnMilVeh" + VehLayouts[vehLayout][0]) : null;
            cc.SetNavigationLockView(v, first != null ? first.ViewComponent : null);
            if (ReferenceEquals(cc.lockNavigationToView, v)) vehNavView = v;
        }

        private void VehGiveEscBack()
        {
            if (vehEscWindow != null) vehEscWindow.isEscClosable = vehEscWas;
            vehEscWindow = null;
            vehEscHeld = false;
            vehEscRestoreFrame = -1;
        }

        /// <summary>The pages again (the lineup came or turned over): kept on the same tier where it still has one.</summary>
        private void VehRebuild()
        {
            List<ScMilLineup.Pick> l = VehLineup();
            string key = l == null ? "" : ScMilLineup.Encode(l);
            if (key == vehPagesKey && vehPages.Count > 0) return;
            int tier = vehPage >= 0 && vehPage < vehPages.Count ? vehPages[vehPage].Tier : -1;
            vehPagesKey = key;
            vehPages.Clear();
            if (l != null)
            {
                foreach (ScMilLineup.Pick p in l)
                {
                    if (vehPages.Count == 0 || vehPages[vehPages.Count - 1].Tier != p.Tier) vehPages.Add(new VehPage { Tier = p.Tier });
                    VehPage pg = vehPages[vehPages.Count - 1];
                    if (pg.Picks.Count < VehLayouts[VehLayouts.Length - 1].Length) pg.Picks.Add(p);
                }
            }
            if (vehPages.Count == 0)
            {
                if (vehOpen) CloseVehSel(false);
                return;
            }
            vehPage = 0;
            for (int i = 0; i < vehPages.Count; i++) if (vehPages[i].Tier == tier) vehPage = i;
            if (vehOpen) VehShowPage();
        }

        private void VehTurnPage(int d)
        {
            if (!vehOpen || vehPages.Count == 0) return;
            int to = Mathf.Clamp(vehPage + d, 0, vehPages.Count - 1);
            if (to == vehPage) return;
            vehPage = to;
            VehShowPage();
            RefreshBindings();
        }

        /// <summary>The wheel anywhere over the window: down the next tier, up the one before (a notch at a time).</summary>
        private void VehScrolled(XUiController sender, float delta)
        {
            if (!vehOpen || Mathf.Abs(delta) < 0.0001f) return;
            float now = Time.unscaledTime;
            if (now - vehWheelAt < 0.15f) return;
            vehWheelAt = now;
            VehTurnPage(delta < 0f ? 1 : -1);
        }

        private void VehDragged(int slot, EDragType type, Vector2 delta)
        {
            VehCard c = vehCards[slot];
            if (!vehOpen || c == null || c.Item.Length == 0) return;
            c.Dragging = type != EDragType.DragEnd;
            if (type == EDragType.DragEnd) return;
            c.Yaw -= delta.x * VehDegPerPx;
            c.Pitch = Mathf.Clamp(c.Pitch - delta.y * VehDegPerPx, -10f, 60f);
            c.Dirty = true;
        }

        /// <summary>A card clicked: an open tier's vehicle is picked and the window closes; a locked one is refused.</summary>
        private void PickVehCard(int slot)
        {
            VehCard c = vehCards[slot];
            if (!vehOpen || c == null || c.Item.Length == 0 || vehPage >= vehPages.Count) return;
            if (VehLocked(vehPages[vehPage].Tier))
            {
                EntityPlayerLocal p = Player;
                if (p != null) p.PlayOneShot("ui_denied", true);
                return;
            }
            milVehicle = c.Item;
            message = "";
            CloseVehSel(false);
            AskView(true);                  // a client asks for the new pick's view
            RefreshBindings();
        }

        /// <summary>
        /// The shown page's vehicles into their layout's card slots (a new page starts each card at the start angles, their first
        /// renders spread over one interval); the page left behind gives its copies back (ScVehiclePreview.Drop).
        /// </summary>
        private void VehShowPage()
        {
            var left = new List<string>();
            for (int i = 1; i <= VehSlots; i++)
            {
                VehCard c = vehCards[i];
                if (c == null) continue;
                if (c.Vehicle.Length > 0) left.Add(c.Vehicle);
                if (c.View != null) c.View.Texture = null;
                c.Item = c.Name = c.Vehicle = "";
                c.Installed = c.Drawn = c.Dragging = false;
                c.State = ScVehiclePreview.State.Missing;
            }
            if (vehPage < 0 || vehPage >= vehPages.Count)
            {
                vehLayout = -1;
                ScVehiclePreview.Drop(left);
                return;
            }
            VehPage pg = vehPages[vehPage];
            int n = pg.Picks.Count;
            vehLayout = n <= 1 ? 0 : n == 2 ? 1 : 2;
            int[] slots = VehLayouts[vehLayout];
            int shown = Mathf.Min(n, slots.Length);
            float now = Time.unscaledTime, interval = Mathf.Max(VehMinInterval, shown / VehRendersPerSec);
            for (int i = 0; i < shown; i++)
            {
                VehCard c = vehCards[slots[i]];
                if (c == null) continue;
                ScMilLineup.Pick p = pg.Picks[i];
                c.Item = p.Item;
                c.Name = VehName(p);
                c.Vehicle = ScMilVehicles.VehicleOf(p.Item);
                c.Installed = ItemClass.GetItemClass(p.Item, true) != null;
                c.Yaw = 0f;
                c.Pitch = VehStartPitch;
                c.NextDraw = now + i * interval / shown;              // spread: the first now, the rest over one interval
                c.Dirty = false;
                left.Remove(c.Vehicle);
            }
            ScVehiclePreview.Drop(left);
        }

        /// <summary>
        /// Every frame the radio shows: Esc, the shown cards' loads and renders (the turntable), and Esc given back a frame after
        /// the window closed. Its own try: a preview's error can't skip the radio's refresh after it.
        /// </summary>
        private void VehFrame()
        {
            try { VehFrameNow(); }
            catch (Exception e) { ScLog.Once("radio-vehicles-frame", e); }
        }

        private void VehFrameNow()
        {
            if (!vehOpen)
            {
                if (vehEscHeld && vehEscRestoreFrame >= 0 && Time.frameCount >= vehEscRestoreFrame) VehGiveEscBack();
                return;
            }
            PlayerActionsLocal input = xui != null && xui.playerUI != null ? xui.playerUI.playerInput : null;
            if (input != null && (input.GUIActions.Cancel.WasPressed || input.PermanentActions.Cancel.WasPressed))
            {
                CloseVehSel(false);
                return;
            }
            if (vehNavWant)
            {
                XUiController w = GetChildById("milVehSelect");
                if (w != null && w.ViewComponent != null && w.ViewComponent.IsVisible) VehNavLock();
            }
            float now = Time.unscaledTime;
            float dt = Mathf.Clamp(now - vehLastFrame, 0f, 0.25f);
            vehLastFrame = now;
            vehSpin = (vehSpin + VehSpinDegPerSec * dt) % 360f;
            if (vehLayout < 0) return;
            int[] slots = VehLayouts[vehLayout];
            int ready = 0;
            bool changed = false;
            for (int i = 0; i < slots.Length; i++)
            {
                VehCard c = vehCards[slots[i]];
                if (c == null || c.Item.Length == 0) continue;
                ScVehiclePreview.State s = c.Installed ? ScVehiclePreview.Prepare(c.Vehicle) : ScVehiclePreview.State.Missing;
                if (s != c.State) { c.State = s; changed = true; }
                if (s == ScVehiclePreview.State.Ready) ready++;
            }
            float interval = Mathf.Max(VehMinInterval, ready / VehRendersPerSec);
            // This frame's renders: what 60 a second allows, carried over as a fraction (VS1 delta review LOW 1: a whole
            // number a frame fell short below 60 fps), at most one render's worth left over so nothing bursts. A dragged card
            // (Dirty) goes first; then the due cards, the longest-waiting first, so a short budget never starves the last one
            vehBudget = Mathf.Min(vehBudget + VehRendersPerSec * dt, 1f + VehRendersPerSec * dt);
            for (int i = 0; i < slots.Length; i++)
            {
                VehCard c = vehCards[slots[i]];
                if (c != null && c.Item.Length > 0 && c.Dragging && c.State == ScVehiclePreview.State.Ready)
                    c.Yaw -= VehSpinDegPerSec * dt;                         // held by the hand: the turntable does not carry it
            }
            for (int k = 0; k < 2 * slots.Length && vehBudget >= 1f; k++)
            {
                VehCard c = null;
                bool dirtyPass = k < slots.Length;
                if (dirtyPass)
                {
                    c = vehCards[slots[k]];
                    if (c == null || c.Item.Length == 0 || c.State != ScVehiclePreview.State.Ready || c.View == null || !c.Dirty) continue;
                }
                else
                {
                    for (int j = 0; j < slots.Length; j++)                  // the longest-waiting due card
                    {
                        VehCard d = vehCards[slots[j]];
                        if (d == null || d.Item.Length == 0 || d.State != ScVehiclePreview.State.Ready || d.View == null) continue;
                        if (now < d.NextDraw) continue;
                        if (c == null || d.NextDraw < c.NextDraw) c = d;
                    }
                    if (c == null) break;
                }
                vehBudget -= 1f;
                c.Dirty = false;
                c.NextDraw = now + interval;
                Vector2i size = c.View.Size;
                int w = Mathf.Clamp(Mathf.RoundToInt(size.x * VehTexScale), 64, VehTexMax);
                int h = Mathf.Clamp(Mathf.RoundToInt(size.y * VehTexScale), 64, VehTexMax);
                if (!ScVehiclePreview.Render(c.Vehicle, ref c.Rt, w, h, VehStartYaw + vehSpin + c.Yaw, c.Pitch, VehZoom)) continue;
                if (!ReferenceEquals(c.View.Texture, c.Rt))
                {
                    c.View.Texture = c.Rt;
                    Material m = ScVehiclePreview.OpaqueMaterial();
                    if (m != null && c.View.Material != m) c.View.Material = m;
                }
                if (!c.Drawn) { c.Drawn = true; changed = true; }
            }
            if (changed) RefreshBindings();
        }

        /// <summary>The radio's refresh (once a second): the lineup turned over (the host's), the pick still in it.</summary>
        private void VehTick()
        {
            if (Client) return;                                         // a client's comes with its view (VehFromView)
            VehCheckPick();
            if (vehOpen) VehRebuild();
        }

        public override void OnClose()
        {
            base.OnClose();
            try { CloseVehSel(true); }
            catch (Exception e) { ScLog.Once("radio-vehicles-close", e); }
        }

        // ---- the bindings ----

        /// <summary>milveh* (the pick row) and milvs* (the window).</summary>
        private bool VehBinding(string name, ref string value)
        {
            if (name.StartsWith("milveh", StringComparison.Ordinal))
            {
                switch (name)
                {
                    case "milvehrow": value = (milCat == ScMilDrops.CatVehicle).ToString(); return true;
                    case "milvehready": value = VehSelectReady().ToString(); return true;
                    case "milvehpick": value = VehPickText(); return true;
                }
                return false;
            }
            if (!name.StartsWith("milvs", StringComparison.Ordinal)) return false;
            VehPage pg = vehOpen && vehPage >= 0 && vehPage < vehPages.Count ? vehPages[vehPage] : null;
            bool locked = pg != null && VehLocked(pg.Tier);
            switch (name)
            {
                case "milvsopen": value = vehOpen.ToString(); return true;
                case "milvslayout1": value = (vehOpen && vehLayout == 0).ToString(); return true;
                case "milvslayout2": value = (vehOpen && vehLayout == 1).ToString(); return true;
                case "milvslayout3": value = (vehOpen && vehLayout == 2).ToString(); return true;
                case "milvstier": value = pg != null ? string.Format(Localization.Get("scMilTier"), pg.Tier) : ""; return true;
                case "milvscost":
                {
                    if (pg == null) { value = ""; return true; }
                    int cost = ScMilDrops.Cost(ScMilDrops.CatVehicle, pg.Tier, null);
                    value = cost > 0 ? string.Format(Localization.Get("scMilCost"), cost) : Localization.Get("scMilCostFree");
                    return true;
                }
                case "milvslock":
                    value = pg == null ? "" : locked ? string.Format(Localization.Get("scMilVehOpensAt"), ScMilitary.LevelLine(ScMilVehicles.LevelFor(pg.Tier)))
                          : Localization.Get("scMilVehOpen");
                    return true;
                case "milvslockcolor": value = locked ? Danger : Friend; return true;
                case "milvspage":
                    value = pg != null ? string.Format(Localization.Get("scMilVehPage"), pg.Tier, vehPage + 1, vehPages.Count) : "";
                    return true;
                case "milvsprevready": value = (pg != null && vehPage > 0).ToString(); return true;
                case "milvsnextready": value = (pg != null && vehPage < vehPages.Count - 1).ToString(); return true;
                case "milvsrotate":
                {
                    int day = VehChangeDay();
                    value = pg != null && day > 0 ? string.Format(Localization.Get("scMilVehRotate"), day, Math.Max(1, day - ScCommunity.Today)) : "";
                    return true;
                }
            }
            // milvs<slot><part>: a card
            if (name.Length < 7 || name[5] < '1' || name[5] > '0' + VehSlots) return false;
            VehCard c = vehCards[name[5] - '0'];
            bool on = vehOpen && c != null && c.Item.Length > 0;
            switch (name.Substring(6))
            {
                case "visible": value = on.ToString(); return true;
                case "name": value = on ? c.Name : ""; return true;
                case "sel": value = (on && string.Equals(c.Item, milVehicle, StringComparison.OrdinalIgnoreCase)).ToString(); return true;
                case "locked": value = (on && locked).ToString(); return true;
                case "tex": value = (on && c.Drawn && c.State == ScVehiclePreview.State.Ready).ToString(); return true;
                case "placeholder": value = (on && !(c.Drawn && c.State == ScVehiclePreview.State.Ready)).ToString(); return true;
                case "state":
                    value = !on ? "" : locked ? string.Format(Localization.Get("scMilTierLevel"), ScMilVehicles.LevelFor(pg.Tier))
                          : !c.Installed ? Localization.Get("scMilVehNotInstalled")
                          : string.Equals(c.Item, milVehicle, StringComparison.OrdinalIgnoreCase) ? Localization.Get("scMilVehSelected") : "";
                    return true;
                case "statecolor": value = !on ? Dim : locked ? Off : !c.Installed ? Dim : Gold; return true;
            }
            return false;
        }
    }
}
