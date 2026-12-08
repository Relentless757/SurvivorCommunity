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
    /// </summary>
    public partial class XUiC_ScCommunity
    {
        /// <summary>The generator's GUIDE_ROWS: the topic rows on one page.</summary>
        public const int GuideRows = 16;
        private const string GuideOrderKey = "scGuide_order", GuidePrefix = "scGuide_";
        /// <summary>
        /// Round UW1: NGUI draws a draw call only under this many vertices (UIDrawCall.UpdateGeometry; else it logs "Too many
        /// vertices on one panel" and draws nothing). The guide body is alone in its panel (guideScroll: a scroll view has a
        /// UIPanel of its own).
        /// </summary>
        public const int PanelVertexLimit = 65000;

        private bool showGuide;
        private readonly List<string> guideTopics = new List<string>();
        private int guidePage, guideSel;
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
            for (int i = 1; i <= GuideRows; i++) { int k = i - 1; HookOptional("btnGuideTopic" + i, () => OnGuideTopic(k)); }
            HookOptional("btnGuidePrev", () => TurnPage(ref guidePage, -1, guideTopics.Count, GuideRows));
            HookOptional("btnGuideNext", () => TurnPage(ref guidePage, 1, guideTopics.Count, GuideRows));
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
                        value = GuideFit(key ?? "none", value);            // round UW1: the vertex budget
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
