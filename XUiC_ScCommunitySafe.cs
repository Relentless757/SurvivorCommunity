using System;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round SA1: the community window's safe area order (Tools/generate_community_ui.py). The Members tab's strip under the rows:
    /// btnSafeAll (Everyone to the safe area), btnSafeClear (All clear) and the count line {safecount} ("N in the safe area", or
    /// the last answer for a few seconds); the member panel's btnSafeMember on the ORDERS heading (To the safe area / All clear
    /// for her). Each press is the op base.safe (ScSafeArea.SafeOp, Community access: any player of the community, as every
    /// member order). A button the server would refuse is grayed and its tip says why: no safe area set (scUiSafeNoAreaTip),
    /// nobody under the order (All clear), or a member the order does not take (a guard on watch, anyone not at home).
    /// </summary>
    public partial class XUiC_ScCommunity
    {
        private const string SafeOn = "226,220,208,255";
        private const string SafeOff = "140,134,124,255";
        private const string SafeCountColor = "206,178,120,255";
        private const float SafeMessageSeconds = 6f;

        private string safeMessage = "";
        private float safeMessageUntil;

        private void InitSafe()
        {
            HookOptional("btnSafeAll", () => OnSafe(ScSafeArea.IntentEveryone));
            HookOptional("btnSafeClear", () => OnSafe(ScSafeArea.IntentAllClear));
            HookOptional("btnSafeMember", OnSafeMember);
        }

        private void OnSafe(int intent)
        {
            try
            {
                if (intent == ScSafeArea.IntentEveryone && !ScSafeArea.HasArea()) { SafeAnswer(Localization.Get("scSafeNoArea"), "ui_denied"); return; }
                ScActions.Request(ScSafeArea.OrderOp, r =>
                {
                    SafeAnswer(ScSafeArea.DoneText(r), r.Sound);
                    AfterReply();
                }, intent);
            }
            catch (Exception e)
            {
                ScLog.Once("community-safe", e);
            }
        }

        private void OnSafeMember()
        {
            try
            {
                Member m = Selected;
                if (m == null || runPicking) return;
                bool off = ScSafeArea.Holds(m);
                ScActions.Request(ScSafeArea.OrderOp, r =>
                {
                    ShowReply(r, false);
                    message = ScSafeArea.DoneText(r);
                    AfterReply();
                }, off ? ScSafeArea.IntentOneOff : ScSafeArea.IntentOne, m.Id);
            }
            catch (Exception e)
            {
                ScLog.Once("community-safe-member", e);
            }
        }

        /// <summary>
        /// An answer to the strip's buttons, in the count line for a few seconds (the member panel's line may be hidden).
        /// </summary>
        private void SafeAnswer(string text, string sound)
        {
            safeMessage = text ?? "";
            safeMessageUntil = Time.unscaledTime + SafeMessageSeconds;
            PlaySound(sound);
            RefreshBindingsSelfAndChildren();
        }

        /// <summary>
        /// The order's bindings. Always a string (bindings are read while the XML is parsed, before a world exists).
        /// </summary>
        private bool SafeBinding(string name, Member sel, ref string value)
        {
            switch (name)
            {
                case "safeallcolor":
                    value = ScSafeArea.HasArea() ? SafeOn : SafeOff;
                    return true;
                case "safealltip":
                    value = Localization.Get(ScSafeArea.HasArea() ? "scUiSafeEveryoneTip" : "scUiSafeNoAreaTip");
                    return true;
                case "safeclearcolor":
                    value = ScSafeArea.Count() > 0 ? SafeOn : SafeOff;
                    return true;
                case "safecleartip":
                    value = Localization.Get("scUiSafeAllClearTip");
                    return true;
                case "safecount":
                {
                    if (safeMessage.Length > 0 && Time.unscaledTime < safeMessageUntil) { value = safeMessage; return true; }
                    int n = ScSafeArea.Count();
                    value = n > 0 ? string.Format(Localization.Get("scUiSafeCount"), n) : "";
                    return true;
                }
                case "safecountcolor":
                    value = SafeCountColor;
                    return true;
                case "safemembervisible":
                    value = (sel != null && !runPicking) ? "True" : "False";
                    return true;
                case "safememberlabel":
                    value = Localization.Get(sel != null && ScSafeArea.Holds(sel) ? "scUiSafeOneOff" : "scUiSafeOne");
                    return true;
                case "safemembercolor":
                    value = sel != null && SafeMemberWhy(sel) == null ? SafeOn : SafeOff;
                    return true;
                case "safemembertip":
                {
                    if (sel == null) { value = ""; return true; }
                    string why = SafeMemberWhy(sel);
                    value = Localization.Get(why ?? (ScSafeArea.Holds(sel) ? "scUiSafeOneOffTip" : "scUiSafeOneTip"));
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Why the member button would be refused (a key), or null: All clear always goes; the order needs an area and a resident
        /// at home.
        /// </summary>
        private static string SafeMemberWhy(Member m)
        {
            if (ScSafeArea.Holds(m)) return null;
            if (!ScSafeArea.HasArea()) return "scUiSafeNoAreaTip";
            return ScSafeArea.TakesWhy(m);
        }
    }
}
