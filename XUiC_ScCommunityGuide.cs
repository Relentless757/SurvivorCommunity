using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round gd1 (2026-11-30, the user's request): the Community Guide - the other part of XUiC_ScCommunity (Tools/generate_community_ui.py
    /// draws it in both looks). The header's GUIDE button (right of the community name) opens the guide as a full page over the window's
    /// body: the resources strip, the three panels and the no-community page hide while it shows (resvisible, hascommunity, nocommunity). A
    /// topic list on the left (GuideRows to a page, a pager past that), the selected topic's title and text on the right in a scroll view
    /// (guideScroll; it goes back to the top when another topic is picked). Pressed again - or PLAYERS, or the Influence group - it closes.
    /// Every word is Localization's, so it is in the player's language and a client needs nothing from the server: the topics' order is
    /// scGuide_order (a comma list of keys, not for translation), each topic scGuide_&lt;key&gt;_title and scGuide_&lt;key&gt;_body
    /// (Tools/guide_import.py writes them from the guide's draft; a key whose title row is missing is left out).
    /// Every field is set here, not in Init: the bindings are read while the XML is parsed (xui-gotchas).
    /// </summary>
    public partial class XUiC_ScCommunity
    {
        /// <summary>The generator's GUIDE_ROWS: the topic rows on one page.</summary>
        public const int GuideRows = 16;
        private const string GuideOrderKey = "scGuide_order", GuidePrefix = "scGuide_";

        private bool showGuide;
        private readonly List<string> guideTopics = new List<string>();
        private int guidePage, guideSel;
        /// <summary>Frames left in which the text's scroll view is put back at its top (a new topic's text sizes itself a frame late).</summary>
        private int guideResetFrames;
        private XUiV_ScrollView guideScroll;

        /// <summary>Init: GUIDE, the topic rows and the pager (optional: an older windows.xml has none of them).</summary>
        private void InitGuide()
        {
            HookOptional("btnGuide", OnGuideToggle);
            for (int i = 1; i <= GuideRows; i++) { int k = i - 1; HookOptional("btnGuideTopic" + i, () => OnGuideTopic(k)); }
            HookOptional("btnGuidePrev", () => TurnPage(ref guidePage, -1, guideTopics.Count, GuideRows));
            HookOptional("btnGuideNext", () => TurnPage(ref guidePage, 1, guideTopics.Count, GuideRows));
            XUiController sc = GetChildById("guideScroll");
            guideScroll = sc != null ? sc.ViewComponent as XUiV_ScrollView : null;
        }

        /// <summary>OnOpen: the window's own page (the guide closed); the topic picked last stays picked.</summary>
        private void ResetGuide()
        {
            showGuide = false;
            LoadGuideTopics();
        }

        /// <summary>The topics in scGuide_order's order, each with its title row (a key without one is left out, logged once).</summary>
        private void LoadGuideTopics()
        {
            guideTopics.Clear();
            try
            {
                string order = Localization.Exists(GuideOrderKey) ? Localization.Get(GuideOrderKey) : "";
                foreach (string raw in (order ?? "").Split(','))
                {
                    string key = raw.Trim();
                    if (key.Length == 0 || guideTopics.Contains(key)) continue;
                    if (!Localization.Exists(GuidePrefix + key + "_title"))
                    {
                        ScLog.Once("guide-missing-" + key, "community guide: the topic '" + key + "' in " + GuideOrderKey + " has no " + GuidePrefix + key + "_title row - left out");
                        continue;
                    }
                    guideTopics.Add(key);
                }
            }
            catch (Exception e)
            {
                ScLog.Once("community-window-guide", e);
            }
            if (guideSel >= guideTopics.Count) guideSel = 0;
            guidePage = ClampPage(guideSel / GuideRows, guideTopics.Count, GuideRows);
        }

        private void OnGuideToggle()
        {
            showGuide = !showGuide;
            if (showGuide)
            {
                LoadGuideTopics();
                showPlayers = false;                // the body is the guide's now: no view of the morale panel is left open under it
                showInfluence = false;
                confirmLeaveCommunityUntil = 0f;    // round IN4 (review): no Leave or Disband press left pending under the page
                confirmDisbandCommunityUntil = 0f;
                leaveHint = disbandCommunityHint = false;
                playersMessage = "";
                guideResetFrames = 3;
            }
            RefreshBindingsSelfAndChildren();
        }

        private void OnGuideTopic(int k)
        {
            int at = guidePage * GuideRows + k;
            if (at < 0 || at >= guideTopics.Count) return;
            if (at != guideSel) guideResetFrames = 3;
            guideSel = at;
            RefreshBindingsSelfAndChildren();
        }

        /// <summary>Update, after base.Update: a new topic's text starts at its top (the label sizes itself as it updates).</summary>
        private void GuideTick()
        {
            if (guideResetFrames <= 0) return;
            guideResetFrames--;
            if (!showGuide || guideScroll == null) return;
            try { guideScroll.ResetPosition(); }
            catch (Exception e) { ScLog.Once("community-window-guide-scroll", e); guideResetFrames = 0; }
        }

        private string GuideKey { get { return guideSel >= 0 && guideSel < guideTopics.Count ? guideTopics[guideSel] : null; } }

        /// <summary>
        /// The bindings of this part (always a non-null string and true when the name is one of them): showguide, resvisible, guidebtnlabel,
        /// guidetopic&lt;1..16&gt; (its title) and its &lt;visible|selected&gt;, guidetopictitle, guidebody, guideshowing, guidepagevisible.
        /// </summary>
        private bool GuideBinding(string name, ref string value)
        {
            switch (name)
            {
                case "showguide": value = showGuide.ToString(); return true;
                case "resvisible": value = (!showGuide).ToString(); return true;
                case "guidebtnlabel": value = Localization.Get(showGuide ? "scUiGuideClose" : "scUiGuide"); return true;
                case "guidetopictitle":
                    {
                        string key = GuideKey;
                        value = key != null ? Localization.Get(GuidePrefix + key + "_title") : Localization.Get("scUiGuideTitle");
                        return true;
                    }
                case "guidebody":
                    {
                        string key = GuideKey;
                        value = key != null ? Localization.Get(GuidePrefix + key + "_body") : Localization.Get("scUiGuideEmpty");
                        return true;
                    }
                case "guideshowing": value = Showing(guidePage, guideTopics.Count, GuideRows); return true;
                case "guidepagevisible": value = (Pages(guideTopics.Count, GuideRows) > 1).ToString(); return true;
            }
            if (!name.StartsWith("guidetopic", StringComparison.Ordinal)) return false;
            int k;
            string field;
            int at;
            if (SlotBare(name, "guidetopic", GuideRows, out k))
            {
                at = guidePage * GuideRows + k;
                value = at < guideTopics.Count ? Localization.Get(GuidePrefix + guideTopics[at] + "_title") : "";
                return true;
            }
            if (!Slot(name, "guidetopic", GuideRows, out k, out field)) return false;
            at = guidePage * GuideRows + k;
            switch (field)
            {
                case "visible": value = (at < guideTopics.Count).ToString(); return true;
                case "selected": value = (at < guideTopics.Count && at == guideSel).ToString(); return true;
            }
            return false;
        }
    }
}
