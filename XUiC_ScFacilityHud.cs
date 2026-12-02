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

        public override void Update(float _dt)
        {
            base.Update(_dt);
            float now = Time.unscaledTime;
            if (now < nextRefresh) return;
            nextRefresh = now + RefreshSeconds;
            try
            {
                if (Recompute()) RefreshBindings();
            }
            catch (Exception e)
            {
                ScLog.Once("facility-hud", e);
            }
        }

        /// <summary>
        /// The facility whose site holds pos (of those with a checklist); null with none. Round KS1: where two sites overlap (an open
        /// kitchen beside the lounge) the one whose anchor is nearest sideways wins, the first in ScFacilityKinds.Defs on a tie.
        /// </summary>
        public static FacDef SiteAt(Vector3i pos, out FacState state)
        {
            state = null;
            FacDef best = null;
            int bestDist = int.MaxValue;
            foreach (FacDef d in ScFacilityKinds.Defs)
            {
                if (!d.Bounded || d.Checklist == null) continue;
                FacState s = ScFacilityKinds.State(d.Id);
                if (!s.HasSite || !InSite(pos, s.Anchor, d.Radius(), d.Span())) continue;
                int dist = Math.Max(Math.Abs(pos.x - s.Anchor.x), Math.Abs(pos.z - s.Anchor.z));
                if (dist >= bestDist) continue;
                best = d;
                bestDist = dist;
                state = s;
            }
            return best;
        }

        /// <summary>The picker's bounds: max(|dx|, |dz|) &lt;= radius and |dy| &lt;= span.</summary>
        public static bool InSite(Vector3i pos, Vector3i anchor, int radius, int span)
        {
            return Math.Abs(pos.x - anchor.x) <= Math.Max(0, radius) && Math.Abs(pos.z - anchor.z) <= Math.Max(0, radius) && Math.Abs(pos.y - anchor.y) <= Math.Max(0, span);
        }

        /// <summary>"Level 1 of 3", "Level 1 of 3 (2 bought)", "No level yet", "No level yet (2 bought)"; "" for a facility with no levels.</summary>
        public static string LevelLine(FacDef d)
        {
            if (d == null || !d.Levels) return "";
            int bought = ScFacilityKinds.Bought(d.Id), top = ScFacilityKinds.Top(d.Id);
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
            if (Wanted(player)) d = SiteAt(player.GetBlockPosition(), out s);
            bool show = d != null;
            bool changed = show != visible;
            visible = show;
            if (!show) return changed;

            changed |= Set(ref title, ScFacilityKinds.Name(d.Id));
            changed |= Set(ref icon, d.Icon ?? "ui_game_symbol_workbench");
            changed |= Set(ref level, LevelLine(d));
            List<FacCheck> rows;
            try { rows = d.Checklist(s) ?? new List<FacCheck>(); }
            catch (FormatException) { rows = new List<FacCheck>(); }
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

        private bool Wanted(EntityPlayerLocal player)
        {
            if (!ScConfig.FacilityHud || !ScRegistry.Ready || !ScRegistry.Community.HasHome) return false;
            if (player == null || player.IsDead()) return false;
            if (xui.playerUI.windowManager != null && xui.playerUI.windowManager.IsModalWindowOpen()) return false;
            return true;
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
