using System;
using UnityEngine;
using UnityEngine.Scripting;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round AE1: the area editor's keys panel (Config/XUi_InGame/windows.xml windowScAreaKeys, in the HUD's toolbelt group like
    /// the facility checklist; no cursor, never modal). While a draft is in keys mode (ScAreaKeys.Active) it shows what the editor
    /// in charge published - the title ("Edit area: Lounge"), the size ("8 x 6 x 4 blocks", then what each number is: east-west,
    /// north-south, tall), the saved state, the server's preview and the warning line - and the key legend with the live mapping:
    /// which side Keypad 8 / 2 / 4 / 6 moves for the way the camera faces now (it follows as the player turns), 9 Top, 3 Bottom,
    /// 5 Menu, the side changed last in amber, and a help line (Right Ctrl + key: in; NumLock on). Clear (Keypad 5 with NumLock
    /// off) turns the warning line into a NumLock hint for a while.
    /// It hides while the editor's window is open, while any modal window is open, with no draft and with the player dead. It
    /// reads ScAreaKeys only (no facility lookups), and costs a compass test a frame while it shows.
    /// Movable in the Move HUD panels mode (ScHudPanel, ScUiLayout.AreaKeys, its drag frame scMove): while the mode is open it
    /// shows a sample when no draft is open. Element names for a UI skin: plate, strip, stripIcon, title, size, sizeCaption,
    /// state, preview, warn, key<N>Box, key<N>Digit, key<N>Label (N = 8, 2, 4, 6, 9, 3, 5) and help.
    /// Every binding is valid from the constructor (bindings are read while the XML is parsed, before Init).
    /// </summary>
    [Preserve]
    public class XUiC_ScAreaKeys : XUiController
    {
        public const string KeyColor = "230,230,230,255", HotColor = "232,170,60,255";
        private const float MoveRefreshSeconds = 0.25f;
        private static readonly int[] SideKeys = { ScAreaKeys.Ahead, ScAreaKeys.Behind, ScAreaKeys.Left, ScAreaKeys.Right };

        private ScHudPanel move;
        private bool visible, moveVisible;
        private int seenVersion = -1, seenCompass = -1;
        private bool seenHint, seenSample;
        private float nextMove;
        private string title = "", size = "", state = "", preview = "", warn = "";
        private readonly string[] sideName = { "", "", "", "" };          // Keypad 8, 2, 4, 6
        private readonly string[] keyColor = { KeyColor, KeyColor, KeyColor, KeyColor, KeyColor, KeyColor };   // 8, 2, 4, 6, 9, 3

        public override void Init()
        {
            base.Init();
            try { move = new ScHudPanel(this, ScUiLayout.AreaKeys, "area editor keys panel"); }
            catch (Exception e) { ScLog.Once("area-keys-init", e); }
        }

        public override void OnOpen()
        {
            base.OnOpen();
            if (move != null) move.OnOpen();
            seenVersion = -1;
        }

        /// <summary>sc ui reset: back to the default place (and forgotten).</summary>
        internal void ResetPosition()
        {
            if (move != null) move.Reset();
            else ScUiLayout.Clear(ScUiLayout.AreaKeys);
        }

        /// <summary>For sc ui: where the panel sits.</summary>
        internal string Where() { return move != null ? move.Where() : "-"; }

        /// <summary>The panel on the local player's HUD (in vanilla's "toolbelt" group), or null (a dedicated server).</summary>
        internal static XUiC_ScAreaKeys OnHud()
        {
            if (GameManager.IsDedicatedServer) return null;
            LocalPlayerUI ui = LocalPlayerUI.GetUIForPrimaryPlayer();
            XUiController g = ui != null && ui.xui != null ? ui.xui.FindWindowGroupByName("toolbelt") : null;
            return g != null ? g.GetChildByType<XUiC_ScAreaKeys>() : null;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            try
            {
                bool changed = false;
                if (move != null && (move.ModeChanged() || Time.unscaledTime >= nextMove))
                {
                    nextMove = Time.unscaledTime + MoveRefreshSeconds;
                    move.Refresh();
                    changed |= move.Moving != moveVisible;
                    moveVisible = move.Moving;
                }
                EntityPlayerLocal player = xui != null && xui.playerUI != null ? xui.playerUI.entityPlayer : null;
                bool live = Live(player);
                bool show = live || moveVisible;
                changed |= show != visible;
                visible = show;
                if (show)
                {
                    bool sample = !live;
                    int compass = sample ? ScAreaKeys.CompassNorth : ScAreaKeys.Compass(ScAreaKeys.ViewYaw(player));
                    bool hint = !sample && ScAreaKeys.NumLockHint;
                    if (changed || sample != seenSample || compass != seenCompass || hint != seenHint || (!sample && seenVersion != ScAreaKeys.Version))
                    {
                        seenSample = sample;
                        seenCompass = compass;
                        seenHint = hint;
                        seenVersion = ScAreaKeys.Version;
                        Fill(sample, compass, hint);
                        changed = true;
                    }
                }
                if (changed) RefreshBindings();
            }
            catch (Exception e)
            {
                ScLog.Once("area-keys-panel", e);
            }
        }

        /// <summary>A draft in keys mode for this player: alive, the editor's window closed, no modal window open.</summary>
        private bool Live(EntityPlayerLocal player)
        {
            if (!ScAreaKeys.Active || player == null || player.IsDead()) return false;
            GUIWindowManager wm = xui.playerUI.windowManager;
            if (wm == null) return false;
            return !wm.IsWindowOpen(ScAreaKeys.WindowGroup) && !wm.IsModalWindowOpen();
        }

        /// <summary>
        /// The panel's lines: the published ones (or a sample for the Move HUD panels mode) and the legend for compass.
        /// </summary>
        private void Fill(bool sample, int compass, bool hint)
        {
            FacBox box = sample ? new FacBox(0, 0, 0, 7, 3, 5) : ScAreaKeys.Box;
            int last = sample ? -1 : ScAreaKeys.LastSide;
            title = sample ? Localization.Get("scAreaKeysHudName") : ScAreaKeys.Title;
            size = string.Format(Localization.Get("scAreaKeysSize"), box.SizeX, box.SizeZ, box.SizeY);
            state = sample ? "" : ScAreaKeys.State;
            preview = sample ? "" : ScAreaKeys.Preview;
            warn = hint ? Localization.Get("scAreaKeysNumLock") : sample ? "" : ScAreaKeys.Warn;
            float yaw = compass * 90f;
            for (int i = 0; i < SideKeys.Length; i++)
            {
                int side = ScAreaKeys.SideForKey(SideKeys[i], yaw);
                sideName[i] = SideWord(side);
                keyColor[i] = side == last ? HotColor : KeyColor;
            }
            keyColor[4] = last == ScFacilityArea.Up ? HotColor : KeyColor;
            keyColor[5] = last == ScFacilityArea.Down ? HotColor : KeyColor;
        }

        /// <summary>A side's word: North, South, East, West (the editor window's own labels).</summary>
        internal static string SideWord(int side)
        {
            switch (side)
            {
                case ScFacilityArea.North: return Localization.Get("scFacAreaNorth");
                case ScFacilityArea.South: return Localization.Get("scFacAreaSouth");
                case ScFacilityArea.East: return Localization.Get("scFacAreaEast");
                case ScFacilityArea.West: return Localization.Get("scFacAreaWest");
                case ScFacilityArea.Up: return Localization.Get("scFacAreaUp");
                case ScFacilityArea.Down: return Localization.Get("scFacAreaDown");
            }
            return "";
        }

        public override bool GetBindingValueInternal(ref string _value, string _bindingName)
        {
            switch (_bindingName)
            {
                case "scakvisible": _value = visible ? "true" : "false"; return true;
                case "scakmovevisible": _value = moveVisible ? "true" : "false"; return true;
                case "scaktitle": _value = title; return true;
                case "scaksize": _value = size; return true;
                case "scakstate": _value = state; return true;
                case "scakpreview": _value = preview; return true;
                case "scakwarn": _value = warn; return true;
                case "scakwarnvisible": _value = warn.Length > 0 ? "true" : "false"; return true;
                case "scakside8": _value = sideName[0]; return true;
                case "scakside2": _value = sideName[1]; return true;
                case "scakside4": _value = sideName[2]; return true;
                case "scakside6": _value = sideName[3]; return true;
                case "scakkey8color": _value = keyColor[0]; return true;
                case "scakkey2color": _value = keyColor[1]; return true;
                case "scakkey4color": _value = keyColor[2]; return true;
                case "scakkey6color": _value = keyColor[3]; return true;
                case "scakkey9color": _value = keyColor[4]; return true;
                case "scakkey3color": _value = keyColor[5]; return true;
            }
            return base.GetBindingValueInternal(ref _value, _bindingName);
        }
    }
}
