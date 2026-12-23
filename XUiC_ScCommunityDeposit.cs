using System;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round PK1 (part C): the community window's DEPOSIT BUNDLES, a cell at the right end of the stockpile strip (btnDepositAll; the
    /// button is shown with {storagevisible}: a player with a community). A press is ScDepositAll.Press: every bundle carried, and every
    /// bundle in the vehicles on the same land claim, into the stockpile. The line under it ({depallnote}, {depallcolor}) says what a
    /// press would find - "5 carried, 7 in vehicles", "Nothing to deposit", "Not on your land claim" - and for some seconds after a
    /// press what went in; the whole answer is a message on the screen (it shows over the window). A client's line counts only what it
    /// carries: its copy of a vehicle's storage may be old, the server looks when it is pressed.
    /// </summary>
    public partial class XUiC_ScCommunity
    {
        private const float DepLookSeconds = 0.5f, DepDoneSeconds = 6f;
        private float depNextLook, depDoneUntil;
        private int depCarried, depInVehicles, depMoved;
        private bool depHere;

        private void InitDeposit()
        {
            HookOptional("btnDepositAll", OnDepositAll);
        }

        private void OnDepositAll()
        {
            try
            {
                EntityPlayerLocal p = Player;
                if (p == null) return;
                ScDepositAll.Press(p, (text, sound, moved) =>
                {
                    if (moved > 0) { depMoved = moved; depDoneUntil = Time.unscaledTime + DepDoneSeconds; }
                    depNextLook = nextRefresh = 0f;            // the numbers over the button and its line, on the next frame
                    ScCommunity.Tell(p, text, sound ?? "");
                });
            }
            catch (Exception e)
            {
                ScLog.Once("community-deposit", e);
            }
        }

        private void LookForBundles()
        {
            if (Time.unscaledTime < depNextLook) return;
            depNextLook = Time.unscaledTime + DepLookSeconds;
            EntityPlayerLocal p = Player;
            Outpost o;
            depHere = p != null && ScDepositAll.OnGround(p.position, out o);
            depCarried = p != null ? ScDepositAll.Carried(p) : 0;
            depInVehicles = depHere ? ScDepositAll.InVehicles(p) : 0;
        }

        private bool DepositBinding(string name, ref string value)
        {
            if (name != "depallnote" && name != "depallcolor") return false;
            LookForBundles();
            bool done = Time.unscaledTime < depDoneUntil, any = depHere && depCarried + depInVehicles > 0;
            if (name == "depallcolor") { value = done ? "150,190,110,255" : any ? "206,178,120,255" : "140,134,124,255"; return true; }
            value = done ? string.Format(Localization.Get("scDepAllNoteDone"), depMoved)
                  : !depHere ? Localization.Get("scDepAllNoteAway")
                  : !any ? Localization.Get("scDepAllNoteNone")
                  : depInVehicles > 0 ? string.Format(Localization.Get("scDepAllNoteBoth"), depCarried, depInVehicles)
                  : string.Format(Localization.Get("scDepAllNoteCarried"), depCarried);
            return true;
        }
    }
}
