using System;
using UnityEngine.Scripting;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL5: the drone strike's aiming hint (Config/XUi_InGame/windows.xml windowScDroneAim, in the HUD's toolbelt group like
    /// the area editor's keys panel; no cursor, never modal) - three lines under the crosshair while this player aims (ScDroneAim.On):
    /// how far the spot is, why it is refused or what else to know about it (red, or amber for a question), and the two buttons with
    /// their bindings. It reads ScDroneAim only. Every binding is valid from the constructor (bindings are read while the XML is parsed).
    /// </summary>
    [Preserve]
    public class XUiC_ScDroneAim : XUiController
    {
        private const string WarningColor = "232,170,60,255", RefusedColor = "255,96,80,255";
        private int seen = -1;

        public override void OnOpen()
        {
            base.OnOpen();
            seen = -1;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (seen == ScDroneAim.Version) return;
            seen = ScDroneAim.Version;
            try { RefreshBindings(); }
            catch (Exception e) { ScLog.Once("drone-aim-hint", e); }
        }

        public override bool GetBindingValueInternal(ref string _value, string _bindingName)
        {
            switch (_bindingName)
            {
                case "scdavisible": _value = ScDroneAim.On ? "true" : "false"; return true;
                case "scdatitle": _value = ScDroneAim.Title; return true;
                case "scdanote": _value = ScDroneAim.Note; return true;
                case "scdanotecolor": _value = ScDroneAim.NoteIsWarning ? WarningColor : RefusedColor; return true;
                case "scdakeys": _value = ScDroneAim.Keys; return true;
            }
            return base.GetBindingValueInternal(ref _value, _bindingName);
        }
    }
}
