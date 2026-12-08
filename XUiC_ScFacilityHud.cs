using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Scripting;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FA1 (user decision 2026-12-01): the facility checklist panel (Config/XUi_InGame/windows.xml windowScFacilityHud, in the
    /// HUD's toolbelt group like the Home Status panel), at the screen's right side while the player stands in a facility's site -
    /// within its radius sideways (a square) and FacilitySpan up or down of the site's anchor, the picker's own bounds
    /// (ScFacilityKinds.Pick). It names the facility and the level that works (and the one bought), then the facility's checklist
    /// (FacDef.Checklist: the Lounge's ScLounge.Checklist, the Kitchen's ScKitchen.Checklist) - what the bought level still needs first, else what the next one needs,
    /// each row ticked, still to do, or a note. It hides when the player leaves, while a modal window is open, and with
    /// FacilityHud=false. A client reads its copy: the anchor comes in faclv= (ScFacilityKinds.Encode), the rest from the
    /// mirrored registry. Every binding is non-null from the constructor (bindings are read while the XML is parsed).
    /// AshfallUI dresses SC's HUD panels by element name: this one's are plate, strip, stripIcon, title, level, row1..row5 and
    /// row1Icon..row5Icon (with AshfallUI loaded SC applies no look of its own).
    /// Round HM1: movable in the Move HUD panels mode (XUiC_ScHudMove, ScHudPanel; its drag frame scMove, {scmovevisible}). While the
    /// mode is open it shows whatever the setting or the open window: the facility's checklist when the player stands in a site,
    /// else a sample (Facility checklist, a sample level line, one done, one to do and one note row).
    /// </summary>
    [Preserve]
    public class XUiC_ScFacilityHud : XUiController
    {
        public const int Rows = 5;
        private const float RefreshSeconds = 0.5f;
        public const string DoneColor = "122,204,104,255", TodoColor = "232,170,60,255", NoteColor = "190,190,190,255", White = "255,255,255,255";
        public const string DoneIcon = "ui_game_symbol_check", TodoIcon = "ui_game_symbol_x", NoteIcon = "ui_game_filled_circle";

        private float nextRefresh;
        private bool visible;
        private string title = "", level = "", icon = "ui_game_symbol_workbench";
        private readonly string[] rowText = { "", "", "", "", "" };
        private readonly string[] rowColor = { White, White, White, White, White };
        private readonly string[] rowIcon = { NoteIcon, NoteIcon, NoteIcon, NoteIcon, NoteIcon };
        private readonly bool[] rowVisible = new bool[Rows];
        private ScHudPanel move;                 // round HM1: its part in the Move HUD panels mode (null until Init)
        private bool moveVisible;

        public override void Init()
        {
            base.Init();
            try { move = new ScHudPanel(this, ScUiLayout.FacilityHud, "facility checklist panel"); }
            catch (Exception e) { ScLog.Once("facility-hud-init", e); }
        }

        public override void OnOpen()
        {
            base.OnOpen();
            if (move != null) move.OnOpen();
        }

        /// <summary>sc ui reset: back to the default place (and forgotten).</summary>
        internal void ResetPosition()
        {
            if (move != null) move.Reset();
            else ScUiLayout.Clear(ScUiLayout.FacilityHud);
        }

        /// <summary>For sc ui: where the panel sits.</summary>
        internal string Where() { return move != null ? move.Where() : "-"; }

        /// <summary>The panel on the local player's HUD (in vanilla's "toolbelt" group), or null (a dedicated server).</summary>
        internal static XUiC_ScFacilityHud OnHud()
        {
            if (GameManager.IsDedicatedServer) return null;
            LocalPlayerUI ui = LocalPlayerUI.GetUIForPrimaryPlayer();
            XUiController g = ui != null && ui.xui != null ? ui.xui.FindWindowGroupByName("toolbelt") : null;
            return g != null ? g.GetChildByType<XUiC_ScFacilityHud>() : null;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (move != null && move.ModeChanged()) nextRefresh = 0f;     // round HM1: the mode opened or closed - now
            float now = Time.unscaledTime;
            if (now < nextRefresh) return;
            nextRefresh = now + RefreshSeconds;
            try
            {
                bool changed = false;
                if (move != null)
                {
                    move.Refresh();
                    changed = move.Moving != moveVisible;
                    moveVisible = move.Moving;
                }
                if (Recompute() || changed) RefreshBindings();
            }
            catch (Exception e)
            {
                ScLog.Once("facility-hud", e);
            }
        }

        /// <summary>
        /// The facility whose site holds pos (of those with a checklist); null with none. Round BX1 (decision 92): the site is its
        /// area (FacState.Box: set by hand, else the square around the anchor). Where two overlap (an open kitchen beside the
        /// lounge): with an area set by hand among them the smallest area wins (the research's rule); with only squares, as in round
        /// KS1, the one whose anchor is nearest sideways - so nothing changes until a player sets an area. A tie: the first in
        /// ScFacilityKinds.Defs.
        /// </summary>
        public static FacDef SiteAt(Vector3i pos, out FacState state)
        {
            state = null;
            var hits = new List<KeyValuePair<FacDef, FacState>>(2);
            bool custom = false;
            foreach (FacDef d in ScFacilityKinds.Defs)
            {
                if (!d.Bounded || d.Checklist == null) continue;
                FacState s = ScFacilityKinds.State(d.Id);
                if (!s.HasSite || !s.Box.Contains(pos)) continue;
                hits.Add(new KeyValuePair<FacDef, FacState>(d, s));
                custom |= s.Custom;
            }
            FacDef best = null;
            long bestKey = long.MaxValue;
            foreach (KeyValuePair<FacDef, FacState> h in hits)
            {
                long key = custom ? h.Value.Box.Volume : Math.Max(Math.Abs(pos.x - h.Value.Anchor.x), Math.Abs(pos.z - h.Value.Anchor.z));
                if (key >= bestKey) continue;
                best = h.Key;
                bestKey = key;
                state = h.Value;
            }
            return best;
        }

        /// <summary>The square rule: max(|dx|, |dz|) &lt;= radius and |dy| &lt;= span (FacBox.Around holds the same cells; round BX1 tests FacState.Box).</summary>
        public static bool InSite(Vector3i pos, Vector3i anchor, int radius, int span)
        {
            return Math.Abs(pos.x - anchor.x) <= Math.Max(0, radius) && Math.Abs(pos.z - anchor.z) <= Math.Max(0, radius) && Math.Abs(pos.y - anchor.y) <= Math.Max(0, span);
        }

        /// <summary>"Level 1 of 3", "Level 1 of 3 (2 bought)", "No level yet", "No level yet (2 bought)"; "" for a facility with no levels.</summary>
        public static string LevelLine(FacDef d)
        {
            if (d == null || !d.Levels) return "";
            int bought = ScFacilityKinds.Bought(d.Id), top = ScFacilityKinds.Top(d.Id);
            if (ScFacilityKinds.Stopped(d.Id)) return Localization.Get("scFacHudStopped");     // round FB1: unpaid upkeep, until repaired
            int lv = ScFacilityKinds.Effective(d.Id);
            if (lv <= 0) return bought > 1 ? string.Format(Localization.Get("scFacHudNoLevelBought"), bought) : Localization.Get("scFacHudNoLevel");
            return lv < bought ? string.Format(Localization.Get("scFacHudLevelBought"), lv, top, bought) : string.Format(Localization.Get("scFacHudLevel"), lv, top);
        }

        /// <summary>Fresh values; true when anything shown changed.</summary>
        private bool Recompute()
        {
            FacDef d = null;
            FacState s = null;
            EntityPlayerLocal player = (xui != null && xui.playerUI != null) ? xui.playerUI.entityPlayer : null;
            bool moving = move != null && move.Moving;                    // round HM1: shown while the mode is open
            if (Wanted(player, moving)) d = SiteAt(player.GetBlockPosition(), out s);
            bool show = d != null || moving;
            bool changed = show != visible;
            visible = show;
            if (!show) return changed;
            if (d == null) return Sample() | changed;

            changed |= Set(ref title, ScFacilityKinds.Name(d.Id));
            changed |= Set(ref icon, d.Icon ?? "ui_game_symbol_workbench");
            changed |= Set(ref level, LevelLine(d));
            List<FacCheck> rows;
            try { rows = d.Checklist(s) ?? new List<FacCheck>(); }
            catch (FormatException) { rows = new List<FacCheck>(); }
            FacCheck? needs = ScFacilityArea.NeedsAnchorRow(d, s);      // round BX1: an area set by hand with no anchor inside
            if (needs.HasValue) rows.Insert(0, needs.Value);
            for (int i = 0; i < Rows; i++)
            {
                bool on = i < rows.Count;
                changed |= on != rowVisible[i];
                rowVisible[i] = on;
                if (!on) continue;
                FacCheck r = rows[i];
                changed |= Set(ref rowText[i], r.Text);
                changed |= Set(ref rowColor[i], r.State == FacCheck.Done ? DoneColor : r.State == FacCheck.Todo ? TodoColor : NoteColor);
                changed |= Set(ref rowIcon[i], r.State == FacCheck.Done ? DoneIcon : r.State == FacCheck.Todo ? TodoIcon : NoteIcon);
            }
            return changed;
        }

        /// <summary>moving (round HM1): the Move HUD panels mode is open - its own modal window and the setting do not hide the checklist.</summary>
        private bool Wanted(EntityPlayerLocal player, bool moving)
        {
            if ((!ScConfig.FacilityHud && !moving) || !ScRegistry.Ready || !ScRegistry.Community.HasHome) return false;
            if (player == null || player.IsDead()) return false;
            if (!moving && xui.playerUI.windowManager != null && xui.playerUI.windowManager.IsModalWindowOpen()) return false;
            return true;
        }

        /// <summary>Round HM1: the mode open outside every facility's site - a sample checklist (done, to do, a note); true when anything changed.</summary>
        private bool Sample()
        {
            bool changed = Set(ref title, Localization.Get("scFacHudTitle")) | Set(ref icon, "ui_game_symbol_workbench")
                           | Set(ref level, Localization.Get("scHudMoveSampleLevel"));
            string[] text = { Localization.Get("scHudMoveSampleDone"), Localization.Get("scHudMoveSampleTodo"), Localization.Get("scHudMoveSampleNote") };
            string[] color = { DoneColor, TodoColor, NoteColor };
            string[] sign = { DoneIcon, TodoIcon, NoteIcon };
            for (int i = 0; i < Rows; i++)
            {
                bool on = i < text.Length;
                changed |= on != rowVisible[i];
                rowVisible[i] = on;
                if (!on) continue;
                changed |= Set(ref rowText[i], text[i]) | Set(ref rowColor[i], color[i]) | Set(ref rowIcon[i], sign[i]);
            }
            return changed;
        }

        private static bool Set(ref string field, string value)
        {
            value = value ?? "";
            if (field == value) return false;
            field = value;
            return true;
        }

        public override bool GetBindingValueInternal(ref string _value, string _bindingName)
        {
            switch (_bindingName)
            {
                case "scfvisible": _value = visible ? "true" : "false"; return true;
                case "scftitle": _value = title; return true;
                case "scflevel": _value = level; return true;
                case "scficon": _value = icon; return true;
                case "scmovevisible": _value = moveVisible ? "true" : "false"; return true;     // round HM1: the drag frame
            }
            // scfrow<1..5>, scfrow<n>color, scfrow<n>icon, scfrow<n>visible
            if (_bindingName != null && _bindingName.StartsWith("scfrow", StringComparison.Ordinal) && _bindingName.Length > 6)
            {
                int n = _bindingName[6] - '1';
                if (n >= 0 && n < Rows)
                {
                    string rest = _bindingName.Substring(7);
                    switch (rest)
                    {
                        case "": _value = rowText[n]; return true;
                        case "color": _value = rowColor[n]; return true;
                        case "icon": _value = rowIcon[n]; return true;
                        case "visible": _value = rowVisible[n] ? "true" : "false"; return true;
                    }
                }
            }
            return base.GetBindingValueInternal(ref _value, _bindingName);
        }
    }
}
