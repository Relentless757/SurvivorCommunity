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
    /// Round UW1 (2026-12-08): the vertex budget. The Facilities page drew nothing ("Too many vertices on one panel: 90520"):
    /// NGUI draws a panel's draw call only under PanelVertexLimit vertices, and the body (4,526 glyphs) took 20 a glyph with
    /// AshfallUI's outlined label. The topic is three now and guide_import refuses a body over 2,599 glyphs; GuideFit is the
    /// guard here for what the import cannot see (a long translation, a UI mod's heavier effect): a body over the limit with
    /// the label's own effect is drawn without it, and cut at a line break only when it would not fit even so. The topic list
    /// and its pager turn with the wheel (XUiC_ScCommunityWheel.cs).
    /// Round FB1 (2026-12-08): sub-tabs. A topic may hold sub-tabs instead of a text: scGuide_&lt;key&gt;_tabs (a comma list of
    /// keys, not for translation) names them, each with its own _title and _body rows. Its row draws an arrow (right while closed,
    /// down while open); pressing it opens it - the topic open before closes, one is open at a time - and shows its first sub-tab;
    /// pressing it again closes it and the page shown stays. The open topic's sub-tabs are rows of the same list, indented, right
    /// under it; the row shown is lit, and its topic is marked while one of its sub-tabs is shown. ScGuideList is the list's model
    /// (pure, checked offline): GuideRows rows a page counting the sub-tabs shown, and a topic's block (the topic and its open
    /// sub-tabs) is never split - one that does not fit what is left of a page starts the next, so the sub-tabs are always on the
    /// page of their topic. "Showing N of M" counts topics: those on the page (a sub-tab is part of its topic) of all of them.
    /// </summary>
    public partial class XUiC_ScCommunity
    {
        /// <summary>The generator's GUIDE_ROWS: the topic rows on one page.</summary>
        public const int GuideRows = 16;
        private const string GuideOrderKey = "scGuide_order", GuidePrefix = "scGuide_";
        /// <summary>Round FB1: a topic's sub-tabs row, scGuide_&lt;key&gt;_tabs.</summary>
        private const string GuideTabsSuffix = "_tabs";
        /// <summary>
        /// Round UW1: NGUI draws a draw call only under this many vertices (UIDrawCall.UpdateGeometry; else it logs "Too many
        /// vertices on one panel" and draws nothing). The guide body is alone in its panel (guideScroll: a scroll view has a
        /// UIPanel of its own).
        /// </summary>
        public const int PanelVertexLimit = 65000;

        private bool showGuide;
        private readonly List<string> guideTopics = new List<string>();
        private int guidePage;
        /// <summary>
        /// Round FB1: the sub-tabs of each topic that has them (by its key); the topic open (null: none) and the key whose page
        /// shows - a topic without sub-tabs or a sub-tab (it was the index guideSel). The rows and the pages' first rows follow
        /// from them (GuideLayout).
        /// </summary>
        private readonly Dictionary<string, List<string>> guideTabs = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        private string guideOpen, guideShown;
        private List<ScGuideRow> guideRows = new List<ScGuideRow>();
        private List<int> guideStarts = new List<int> { 0 };
        /// <summary>Frames left in which the text's scroll view is put back at its top (a new topic's text sizes itself a frame late).</summary>
        private int guideResetFrames;
        private XUiV_ScrollView guideScroll;
        /// <summary>Round UW1: the body's label and the effect its style gave it (AshfallUI's label style: outline).</summary>
        private XUiV_Label guideBodyView;
        private UILabel.Effect guideBodyEffect = UILabel.Effect.None;

        /// <summary>Init: GUIDE, the topic rows and the pager (optional: an older windows.xml has none of them).</summary>
        private void InitGuide()
        {
            HookOptional("btnGuide", OnGuideToggle);
            for (int i = 1; i <= GuideRows; i++)
            {
                int k = i - 1;
                HookOptional("btnGuideTopic" + i, () => OnGuideTopic(k));
                HookOptional("btnGuideSub" + i, () => OnGuideTopic(k));      // round FB1: the row as a sub-tab (indented)
            }
            HookOptional("btnGuidePrev", () => TurnGuide(-1));
            HookOptional("btnGuideNext", () => TurnGuide(1));
            XUiController sc = GetChildById("guideScroll");
            guideScroll = sc != null ? sc.ViewComponent as XUiV_ScrollView : null;
            XUiController body = GetChildById("guideBody");                // round UW1: the vertex budget
            guideBodyView = body != null ? body.ViewComponent as XUiV_Label : null;
            if (guideBodyView != null) guideBodyEffect = guideBodyView.Effect;
        }

        /// <summary>
        /// Round UW1: the vertices a label draws a glyph with: 4 (NGUIText.Print: a quad), twice that with a shadow, 5 times
        /// with an outline, 9 with Outline8 (UILabel.Fill: ApplyShadow once, 4 or 8 times, each copying the label's vertices so
        /// far).
        /// </summary>
        internal static int VertsPerGlyph(UILabel.Effect effect)
        {
            switch (effect)
            {
                case UILabel.Effect.Shadow: return 8;
                case UILabel.Effect.Outline: return 20;
                case UILabel.Effect.Outline8: return 36;
                default: return 4;
            }
        }

        private static bool GuideHex(char ch)
        {
            return (ch >= '0' && ch <= '9') || (ch >= 'a' && ch <= 'f') || (ch >= 'A' && ch <= 'F');
        }

        private static bool GuideHex(string text, int from, int n)
        {
            for (int k = from; k < from + n; k++) if (!GuideHex(text[k])) return false;
            return true;
        }

        private static bool GuideIs(char ch, char lower) { return ch == lower || ch == char.ToUpperInvariant(lower); }

        /// <summary>
        /// Round UW1 (fix round 1): NGUIText.ParseSymbol (3.4), test for test, as an XUi label reads its text (supportBbCode):
        /// the index after the tag at index, or -1 when none starts there (the '[' is drawn). It sets bold, underline and
        /// strike as NGUI does. [-] [b] [i] [u] [s] [c] [t] in either case, closed by [/x]; [AA] alpha; [sub] [sup] and their
        /// closers; [/url]; an open url only as a lower case "url=" or an upper case "URL" and any character (NGUI's own rule: a
        /// bare [url] draws as text), up to the next ']' - or the text's end, which then draws nothing more; [RRGGBB] and
        /// [RRGGBBAA]. Each form only when the text is long enough for NGUI to look at it (the checks in its order).
        /// </summary>
        internal static int GuideSymbol(string text, int index, ref bool bold, ref bool underline, ref bool strike)
        {
            int length = text.Length;
            if (index + 3 > length || text[index] != '[') return -1;
            char c = text[index + 1], c2 = text[index + 2];
            if (c2 == ']')
            {
                switch (c)
                {
                    case '-': case 'I': case 'i': case 'C': case 'c': case 'T': case 't': return index + 3;
                    case 'B': case 'b': bold = true; return index + 3;
                    case 'U': case 'u': underline = true; return index + 3;
                    case 'S': case 's': strike = true; return index + 3;
                }
            }
            if (index + 4 > length) return -1;
            char c3 = text[index + 3];
            if (c3 == ']')
            {
                if (c == '/')
                {
                    switch (c2)
                    {
                        case 'I': case 'i': case 'C': case 'c': case 'T': case 't': return index + 4;
                        case 'B': case 'b': bold = false; return index + 4;
                        case 'U': case 'u': underline = false; return index + 4;
                        case 'S': case 's': strike = false; return index + 4;
                    }
                }
                if (GuideHex(c) && GuideHex(c2)) return index + 4;
            }
            if (index + 5 > length) return -1;
            char c4 = text[index + 4];
            if (c4 == ']' && GuideIs(c, 's') && GuideIs(c2, 'u') && (GuideIs(c3, 'b') || GuideIs(c3, 'p'))) return index + 5;
            if (index + 6 > length) return -1;
            if (text[index + 5] == ']' && c == '/')
            {
                if (GuideIs(c2, 's') && GuideIs(c3, 'u'))
                {
                    if (GuideIs(c4, 'b') || GuideIs(c4, 'p')) return index + 6;
                }
                else if (GuideIs(c2, 'u') && GuideIs(c3, 'r') && GuideIs(c4, 'l')) return index + 6;
            }
            if ((c4 == '=' && c == 'u' && c2 == 'r' && c3 == 'l') || (c == 'U' && c2 == 'R' && c3 == 'L'))
            {
                int close = text.IndexOf(']', index + 4);
                return close != -1 ? close + 1 : length;
            }
            if (index + 8 > length) return -1;
            if (text[index + 7] == ']') return GuideHex(text, index + 1, 6) ? index + 8 : -1;
            if (index + 10 > length) return -1;
            if (text[index + 9] == ']') return GuideHex(text, index + 1, 8) ? index + 10 : -1;
            return -1;
        }

        /// <summary>
        /// Round UW1: the quads a label draws for a text, up to max (NGUIText.Print): one a glyph; none for a line break or
        /// another control character, or a tag (GuideSymbol); none for a space (NGUIText.IsSpace) - but under [u] or [s] a
        /// space is drawn as '_' or '-', and every glyph there gets a line quad too (2 a glyph); bold is counted as a bitmap
        /// font draws it (4 a glyph, 8 with a line: Print's mBoldOffset loop). An upper bound, never under: a dynamic font
        /// draws bold once, a character the font lacks draws nothing, and the label's font is the UI's (a UI mod may swap it).
        /// The guide's own words have no [b] (guide_import writes bold as gold). at: where the count stopped (the text's length
        /// when it all counts); lastBreak: the last line break before it (-1 none).
        /// </summary>
        internal static int Glyphs(string text, int max, out int at, out int lastBreak)
        {
            int n = 0;
            at = 0;
            lastBreak = -1;
            if (string.IsNullOrEmpty(text)) return 0;
            bool bold = false, underline = false, strike = false;
            int i = 0;
            while (i < text.Length)
            {
                char ch = text[i];
                if (ch == '\n') { lastBreak = i; i++; continue; }
                if (ch < ' ') { i++; continue; }
                int next = GuideSymbol(text, i, ref bold, ref underline, ref strike);
                if (next >= 0) { i = next; continue; }
                bool line = underline || strike;
                bool space = ch == ' ' || ch == (char)0x2009 || ch == (char)0x200A || ch == (char)0x200B;     // NGUIText.IsSpace
                if (line || !space)
                {
                    int w = (bold ? 4 : 1) * (line ? 2 : 1);
                    if (n + w > max) break;
                    n += w;
                }
                i++;
            }
            at = i;
            return n;
        }

        internal static int Glyphs(string text) { int at, br; return Glyphs(text, int.MaxValue, out at, out br); }

        /// <summary>
        /// Round UW1: the effect a body is drawn with - the label's own when the body fits under PanelVertexLimit with it, else
        /// none (4 a quad: 16,249 quads fit); cut: it does not fit even with none (GuideCut). glyphs: Glyphs' count (quads).
        /// </summary>
        internal static UILabel.Effect GuideEffect(int glyphs, UILabel.Effect own, out bool cut)
        {
            cut = false;
            if ((long)glyphs * VertsPerGlyph(own) < PanelVertexLimit) return own;
            cut = (long)glyphs * VertsPerGlyph(UILabel.Effect.None) >= PanelVertexLimit;
            return UILabel.Effect.None;
        }

        /// <summary>
        /// Round UW1: a body cut to fit with no effect: at its last line break that fits (else mid-line), then "...".
        /// Fix round 2 (the re-check's NIT 1): the [b], [u] and [s] still open at the cut are closed before the dots (a tag
        /// draws no quad), so the dots are 3 quads, as reserved; left open they would cost 6 under [u] or [s], 12 under [b]
        /// with a bitmap font and 24 under all three, past the limit. The line break comes first; a "[URL" or "[url=" piece
        /// in the last 5 characters before the cut can still read the closers as a link tag (NGUI takes those whatever
        /// follows), which only changes how the dots look: the count still holds the limit. Should the result still not
        /// fit, no dots at all (a guard: the count above already holds the dots' 3).
        /// </summary>
        internal static string GuideCut(string text)
        {
            int at, lastBreak;
            int fit = (PanelVertexLimit - 1) / VertsPerGlyph(UILabel.Effect.None);
            Glyphs(text, fit - 3, out at, out lastBreak);
            if (text == null || at >= text.Length) return text;
            string head = text.Substring(0, lastBreak > 0 ? lastBreak : at);
            bool bold = false, underline = false, strike = false;
            for (int i = 0; i < head.Length; )
            {
                int next = GuideSymbol(head, i, ref bold, ref underline, ref strike);
                i = next >= 0 ? next : i + 1;
            }
            string cut = head + "\n" + (bold ? "[/b]" : "") + (underline ? "[/u]" : "") + (strike ? "[/s]" : "") + "...";
            return Glyphs(cut) <= fit ? cut : head + "\n";
        }

        /// <summary>
        /// Round UW1: the guard - the body as guideBody can draw it. Over the limit with the label's own effect it is drawn
        /// without one (set with the text: both reach NGUI in the label's next updateData), logged once a topic; the next topic
        /// that fits gets the effect back.
        /// </summary>
        private string GuideFit(string key, string body)
        {
            if (guideBodyView == null || body == null) return body;      // bindings run while the XML is parsed, before Init
            try
            {
                int n = Glyphs(body);
                bool cut;
                UILabel.Effect e = GuideEffect(n, guideBodyEffect, out cut);
                if (guideBodyView.Effect != e) guideBodyView.Effect = e;
                if (e == guideBodyEffect) return body;
                ScLog.Once("guide-vertices-" + key, "community guide: the topic '" + key + "' is " + n + " glyphs, "
                    + ((long)n * VertsPerGlyph(guideBodyEffect)) + " vertices with the label's " + guideBodyEffect + " (NGUI draws a panel under "
                    + PanelVertexLimit + "): shown without the " + guideBodyEffect + (cut ? ", and cut (too long even so)" : ""));
                return cut ? GuideCut(body) : body;
            }
            catch (Exception ex)
            {
                ScLog.Once("community-window-guide-fit", ex);
                return body;
            }
        }

        /// <summary>OnOpen: the window's own page (the guide closed); the topic picked last stays picked.</summary>
        private void ResetGuide()
        {
            showGuide = false;
            LoadGuideTopics();
        }

        /// <summary>
        /// The topics in scGuide_order's order, each with its title row (a key without one is left out, logged once). Round FB1:
        /// and each topic's sub-tabs (scGuide_&lt;key&gt;_tabs, in its order; a sub-tab needs its own title row, is not a topic
        /// with sub-tabs itself and belongs to the first topic naming it; GuideRows - 1 at most, so a topic and its sub-tabs fit
        /// one page). A topic named as another's sub-tab is not a topic of its own (an older order string listed the moved topics
        /// at the top: they show once, as sub-tabs). A tabs row with no sub-tab left: the topic shows its own text, or is left out
        /// when it has none. Then the page shown stays as it was when it still exists (ScGuideList.Settle).
        /// </summary>
        private void LoadGuideTopics()
        {
            guideTopics.Clear();
            guideTabs.Clear();
            try
            {
                var all = new List<string>();
                string order = Localization.Exists(GuideOrderKey) ? Localization.Get(GuideOrderKey) : "";
                foreach (string raw in (order ?? "").Split(','))
                {
                    string key = raw.Trim();
                    if (key.Length == 0 || all.Contains(key)) continue;
                    if (!Localization.Exists(GuidePrefix + key + "_title"))
                    {
                        ScLog.Once("guide-missing-" + key, "community guide: the topic '" + key + "' in " + GuideOrderKey + " has no " + GuidePrefix + key + "_title row - left out");
                        continue;
                    }
                    all.Add(key);
                }
                var claimed = new HashSet<string>(StringComparer.Ordinal);
                var dropped = new HashSet<string>(StringComparer.Ordinal);
                foreach (string topic in all)
                {
                    string tabsKey = GuidePrefix + topic + GuideTabsSuffix;
                    if (claimed.Contains(topic) || !Localization.Exists(tabsKey)) continue;
                    var subs = new List<string>();
                    foreach (string raw in (Localization.Get(tabsKey) ?? "").Split(','))
                    {
                        string key = raw.Trim();
                        if (key.Length == 0 || key == topic || subs.Contains(key)) continue;
                        if (claimed.Contains(key) || Localization.Exists(GuidePrefix + key + GuideTabsSuffix) || guideTabs.ContainsKey(key)
                            || !Localization.Exists(GuidePrefix + key + "_title"))
                        {
                            ScLog.Once("guide-sub-" + topic + "-" + key, "community guide: the sub-tab '" + key + "' in " + tabsKey
                                + " has no title row, has sub-tabs of its own or belongs to another topic - left out");
                            continue;
                        }
                        if (subs.Count >= GuideRows - 1)
                        {
                            ScLog.Once("guide-subs-" + topic, "community guide: " + tabsKey + " names more than " + (GuideRows - 1)
                                + " sub-tabs (a page's rows less the topic's own) - the rest left out");
                            break;
                        }
                        subs.Add(key);
                    }
                    if (subs.Count > 0)
                    {
                        guideTabs[topic] = subs;
                        foreach (string s in subs) claimed.Add(s);
                    }
                    else if (!Localization.Exists(GuidePrefix + topic + "_body"))
                    {
                        ScLog.Once("guide-nosubs-" + topic, "community guide: the topic '" + topic + "' has " + tabsKey
                            + " but no sub-tab and no text - left out");
                        dropped.Add(topic);
                    }
                }
                foreach (string topic in all) if (!claimed.Contains(topic) && !dropped.Contains(topic)) guideTopics.Add(topic);
            }
            catch (Exception e)
            {
                ScLog.Once("community-window-guide", e);
            }
            ScGuideList.Settle(guideTopics, guideTabs, GuideRows, ref guideOpen, ref guideShown, ref guidePage);
            GuideLayout();
        }

        /// <summary>Round FB1: the rows shown and the pages' first rows, after the topics or the open one changed.</summary>
        private void GuideLayout()
        {
            guideRows = ScGuideList.Rows(guideTopics, guideTabs, guideOpen);
            guideStarts = ScGuideList.PageStarts(guideRows, GuideRows);
            guidePage = Math.Max(0, Math.Min(guideStarts.Count - 1, guidePage));
        }

        /// <summary>Round FB1: the pager and the wheel - a page back or on (the rows stay; nothing else changes).</summary>
        private void TurnGuide(int delta)
        {
            guidePage = Math.Max(0, Math.Min(guideStarts.Count - 1, guidePage + delta));
            RefreshBindingsSelfAndChildren();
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

        /// <summary>
        /// A row of the page pressed (k: its slot). Round FB1: ScGuideList.Press - a topic with sub-tabs opens or closes, any
        /// other row is shown; the text goes back to its top when the page shown changes.
        /// </summary>
        private void OnGuideTopic(int k)
        {
            int at = GuideRowAt(k);
            if (at < 0) return;
            string before = guideShown;
            if (!ScGuideList.Press(guideTopics, guideTabs, GuideRows, at, ref guideOpen, ref guideShown, ref guidePage)) return;
            GuideLayout();
            if (guideShown != before) guideResetFrames = 3;
            RefreshBindingsSelfAndChildren();
        }

        /// <summary>Round FB1: the index in guideRows of a slot of the page shown, -1 past the page's end.</summary>
        private int GuideRowAt(int k)
        {
            if (guideStarts == null || guideRows == null || k < 0 || k >= GuideRows) return -1;
            int page = Math.Max(0, Math.Min(guideStarts.Count - 1, guidePage));
            int at = guideStarts[page] + k;
            return at < ScGuideList.PageEnd(guideStarts, page, guideRows.Count) ? at : -1;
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

        /// <summary>The key whose page shows (round FB1: a topic without sub-tabs or a sub-tab; null: none).</summary>
        private string GuideKey { get { return guideShown; } }

        /// <summary>
        /// The bindings of this part (always a non-null string and true when the name is one of them): showguide, resvisible, guidebtnlabel,
        /// guidetopic&lt;1..16&gt; (its title) and its &lt;visible|selected&gt;, guidetopictitle, guidebody, guideshowing, guidepagevisible.
        /// Round FB1: a row's &lt;top|sub&gt; (a topic, or a sub-tab drawn indented), &lt;plain|tabbed&gt; (a topic without or
        /// with sub-tabs: the second draws the arrow), arrowrot (the arrow's rotation, "0" pointing right while closed, "-90" down
        /// while open: always a number, the XML reads it as one) and marked (a topic one of whose sub-tabs shows).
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
                        value = GuideFit(key ?? "none", value);            // round UW1: the vertex budget
                        return true;
                    }
                case "guideshowing":                                        // round FB1: topics, the sub-tabs are parts of them
                    {
                        int shown = guideRows != null && guideStarts != null ? ScGuideList.TopicsOn(guideRows, guideStarts, guidePage) : 0;
                        value = guideTopics.Count > 0 ? string.Format(Localization.Get("scWinShowing"), shown, guideTopics.Count) : "";
                        return true;
                    }
                case "guidepagevisible": value = (guideStarts != null && guideStarts.Count > 1).ToString(); return true;
            }
            if (!name.StartsWith("guidetopic", StringComparison.Ordinal)) return false;
            int k;
            string field;
            if (SlotBare(name, "guidetopic", GuideRows, out k))
            {
                int at0 = GuideRowAt(k);
                value = at0 >= 0 ? Localization.Get(GuidePrefix + guideRows[at0].Key + "_title") : "";
                return true;
            }
            if (!Slot(name, "guidetopic", GuideRows, out k, out field)) return false;
            int at = GuideRowAt(k);
            ScGuideRow r = at >= 0 ? guideRows[at] : null;
            switch (field)
            {
                case "visible": value = (r != null).ToString(); return true;
                case "selected": value = (r != null && r.Key == guideShown).ToString(); return true;
                // round FB1: sub-tabs
                case "top": value = (r != null && r.Parent == null).ToString(); return true;
                case "sub": value = (r != null && r.Parent != null).ToString(); return true;
                case "plain": value = (r != null && r.Parent == null && !r.Tabbed).ToString(); return true;
                case "tabbed": value = (r != null && r.Tabbed).ToString(); return true;
                case "arrowrot": value = r != null && r.Tabbed && r.Key == guideOpen ? "-90" : "0"; return true;
                case "marked":
                    value = (r != null && r.Tabbed && guideShown != null && ScGuideList.ParentOf(guideTabs, guideShown) == r.Key).ToString();
                    return true;
            }
            return false;
        }
    }

    /// <summary>Round FB1: a row of the guide's topic list - a topic, or one of the open topic's sub-tabs.</summary>
    internal sealed class ScGuideRow
    {
        public string Key;
        /// <summary>The topic a sub-tab belongs to; null for a topic.</summary>
        public string Parent;
        /// <summary>A topic with sub-tabs (its row draws the arrow).</summary>
        public bool Tabbed;
    }

    /// <summary>
    /// Round FB1 (2026-12-08): the guide's topic list with sub-tabs, as rows and pages - pure (no Localization, no view), so the
    /// rules are checked offline on made-up topic sets. topics: the topics in order; tabs: the sub-tabs of each topic that has
    /// them (one at least, fewer than a page); open: the topic open (null none); shown: the key whose page shows (a topic without
    /// sub-tabs, or a sub-tab); size: the rows a page.
    /// </summary>
    internal static class ScGuideList
    {
        internal static bool IsTabbed(IDictionary<string, List<string>> tabs, string key)
        {
            List<string> subs;
            return key != null && tabs != null && tabs.TryGetValue(key, out subs) && subs != null && subs.Count > 0;
        }

        /// <summary>The topic that has key as a sub-tab (null: none).</summary>
        internal static string ParentOf(IDictionary<string, List<string>> tabs, string key)
        {
            if (key == null || tabs == null) return null;
            foreach (KeyValuePair<string, List<string>> kv in tabs) if (kv.Value != null && kv.Value.Contains(key)) return kv.Key;
            return null;
        }

        /// <summary>
        /// The rows shown: every topic, and right after the open one its sub-tabs (only a topic with sub-tabs opens).
        /// </summary>
        internal static List<ScGuideRow> Rows(IList<string> topics, IDictionary<string, List<string>> tabs, string open)
        {
            var rows = new List<ScGuideRow>();
            if (topics == null) return rows;
            foreach (string t in topics)
            {
                bool tabbed = IsTabbed(tabs, t);
                rows.Add(new ScGuideRow { Key = t, Tabbed = tabbed });
                if (tabbed && t == open) foreach (string s in tabs[t]) rows.Add(new ScGuideRow { Key = s, Parent = t });
            }
            return rows;
        }

        /// <summary>
        /// The first row of each page (one page at least, starting at 0): size rows a page at most, and a topic's block - the
        /// topic and its sub-tabs shown - is never split: one that does not fit what is left of a page starts the next. Only a
        /// block longer than a whole page (the window keeps sub-tabs under size) is split, filling pages in turn.
        /// </summary>
        internal static List<int> PageStarts(IList<ScGuideRow> rows, int size)
        {
            var starts = new List<int> { 0 };
            if (rows == null || size <= 0) return starts;
            int used = 0, i = 0;
            while (i < rows.Count)
            {
                int block = 1;
                while (i + block < rows.Count && rows[i + block].Parent != null) block++;
                if (used > 0 && used + block > size)
                {
                    starts.Add(i);
                    used = 0;
                }
                while (used + block > size)                     // longer than a page (used is 0 here)
                {
                    i += size;
                    block -= size;
                    starts.Add(i);
                }
                used += block;
                i += block;
            }
            return starts;
        }

        /// <summary>The page that holds row (0 for none).</summary>
        internal static int PageOf(IList<int> starts, int row)
        {
            int page = 0;
            if (starts == null || row < 0) return 0;
            for (int p = 1; p < starts.Count; p++) if (starts[p] <= row) page = p;
            return page;
        }

        /// <summary>The index after the last row of page (count: the rows').</summary>
        internal static int PageEnd(IList<int> starts, int page, int count)
        {
            return starts != null && page + 1 < starts.Count ? starts[page + 1] : count;
        }

        internal static int RowOf(IList<ScGuideRow> rows, string key)
        {
            if (rows == null || key == null) return -1;
            for (int i = 0; i < rows.Count; i++) if (rows[i].Key == key) return i;
            return -1;
        }

        /// <summary>The topics on page ("Showing N of M": a sub-tab is part of its topic, not one of its own).</summary>
        internal static int TopicsOn(IList<ScGuideRow> rows, IList<int> starts, int page)
        {
            if (rows == null || starts == null || page < 0 || page >= starts.Count) return 0;
            int n = 0;
            for (int i = starts[page]; i < PageEnd(starts, page, rows.Count); i++) if (rows[i].Parent == null) n++;
            return n;
        }

        /// <summary>
        /// After the topics load: the page shown stays when it is still a topic without sub-tabs or a sub-tab; a topic that has
        /// sub-tabs now opens and shows its first; anything else gives the first topic (opened the same way when it has sub-tabs;
        /// null when there is none). The open topic stays open while it has sub-tabs. The page: the one holding the row shown, or
        /// its topic's row while that is closed.
        /// </summary>
        internal static void Settle(IList<string> topics, IDictionary<string, List<string>> tabs, int size, ref string open,
                                    ref string shown, ref int page)
        {
            string parent = ParentOf(tabs, shown);
            bool ok = shown != null && ((parent != null && topics != null && topics.Contains(parent))
                                        || (topics != null && topics.Contains(shown) && !IsTabbed(tabs, shown)));
            if (!ok)
            {
                string first = topics != null && IsTabbed(tabs, shown) && topics.Contains(shown) ? shown
                               : topics != null && topics.Count > 0 ? topics[0] : null;
                if (IsTabbed(tabs, first))
                {
                    open = first;
                    shown = tabs[first][0];
                }
                else shown = first;
            }
            if (open != null && (!IsTabbed(tabs, open) || topics == null || !topics.Contains(open))) open = null;
            List<ScGuideRow> rows = Rows(topics, tabs, open);
            int at = RowOf(rows, shown);
            if (at < 0) at = RowOf(rows, ParentOf(tabs, shown));
            page = at >= 0 ? PageOf(PageStarts(rows, size), at) : 0;
        }

        /// <summary>
        /// Row at (an index into Rows(topics, tabs, open)) pressed; false when there is no such row. A topic with sub-tabs: open,
        /// it closes and the page shown stays; closed, it opens - the topic open before closes - and shows its first sub-tab. Then
        /// the page is the one holding the topic's row (its block is never split, so its sub-tabs are on it too; that is the page
        /// it was on unless the block no longer fit there). Any other row - a topic without sub-tabs, a sub-tab - is shown: the
        /// open topic stays open and the page stays.
        /// </summary>
        internal static bool Press(IList<string> topics, IDictionary<string, List<string>> tabs, int size, int at, ref string open,
                                   ref string shown, ref int page)
        {
            List<ScGuideRow> rows = Rows(topics, tabs, open);
            if (at < 0 || at >= rows.Count) return false;
            ScGuideRow r = rows[at];
            if (!r.Tabbed)
            {
                shown = r.Key;
                return true;
            }
            if (open == r.Key) open = null;
            else
            {
                open = r.Key;
                shown = tabs[r.Key][0];
            }
            List<ScGuideRow> now = Rows(topics, tabs, open);
            page = PageOf(PageStarts(now, size), RowOf(now, r.Key));
            return true;
        }
    }
}
