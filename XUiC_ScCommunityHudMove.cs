using System;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round HM1: the community window's MOVE HUD PANELS (btnMoveHud, in the footer - Tools/generate_community_ui.py): it closes
    /// the window and opens the Move HUD panels mode (XUiC_ScHudMove). {hudmovevisible} hides it with MothUI's layout, where
    /// MothUI's Edit HUD moves the two panels instead.
    /// </summary>
    public partial class XUiC_ScCommunity
    {
        private void InitHudMove()
        {
            HookOptional("btnMoveHud", OnMoveHud);
        }

        private void OnMoveHud()
        {
            try
            {
                EntityPlayerLocal p = Player;
                Close();
                string why;
                if (!XUiC_ScHudMove.Open(p, out why)) ScCommunity.Tell(p, why, "ui_denied");
            }
            catch (Exception e)
            {
                ScLog.Once("community-hud-move", e);
            }
        }

        private bool HudMoveBinding(string name, ref string value)
        {
            if (name != "hudmovevisible") return false;
            value = XUiC_ScHudMove.Available ? "True" : "False";
            return true;
        }
    }
}
