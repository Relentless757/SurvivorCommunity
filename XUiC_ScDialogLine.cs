using System;
using UnityEngine.Scripting;

namespace SurvivorCommunity
{
    /// <summary>
    /// The NPC's line, above the dialog's responses (Config/XUi_InGame/windows.xml windowScDialogLine, in the vanilla
    /// "dialog" group; the user's call, 2026-10-16: subtitles sit above the dialogue choices). Vanilla 3.2's dialog group
    /// has only the responses window, and SCore's subtitle shows a statement only for its older body type
    /// (EntityAliveSDX), so the player-body survivors' lines never reached the screen. This shows the current statement's
    /// text for any NPC but an EntityAliveSDX (SCore already shows those), and hands each new statement to ScVoice, which
    /// plays its clip when there is one. DialogLine=false hides the line (read at each new statement); the clips still
    /// play, a request line's too (vo2: its tokens are filled for its key, unseen; with VoiceLines=false as well nothing
    /// is read). Bindings are non-null from the start: they are evaluated while the XML is parsed.
    /// E2: an enclave respondent's line has its tokens filled here ({enc}, {leader}, {count}, {poi}, ... - ScEncDialog.Fill)
    /// once per new statement, so the statement's shared Text is never written and the voice key stays its id. vo2: a line
    /// an enclave request picks at runtime ({reqask} and the like) comes back with its own key, which ScVoice tries first;
    /// closing the talk stops SC's clip, but not a line said as it closes (ScVoice.SayAfterTalk).
    /// V1: each frame it tells ScVoice whom the talk is open on (TalkOn), and its close ends that (OnTalkClosed): while the
    /// talk is open on one of the community's survivors, Voice Control keeps quiet on them (ScVoice.HoldsVoice).
    /// Round ui2: under MothUI the box is hidden (its card shows the line); the filled text of the statement shown is kept
    /// for ScMothUI.Patch_MothStatement (TryFilled), whatever DialogLine is set to, and MothUI's row is woken after a fill.
    /// Round vo10: a member whose mood is low may open the talk with a low-morale line in place of 0-XNPCCore's greeting
    /// (ScMoraleVoice.TalkOpener): the line and the voice key are swapped here, the statement and its menu are left alone.
    /// Round vo11: ScOpeners.TalkOpener decides the opener (the morale line first, then a member's, a stranger's, a prospect's
    /// or a visitor's own); a quick re-talk shows the last one again unvoiced (OnLine's silent).
    /// Round GS1: each new statement also goes to ScGestures (OnTalkStatement): the first one is her opener (no gesture when it
    /// is shown again unvoiced), a progress report gets a talk gesture.
    /// </summary>
    [Preserve]
    public class XUiC_ScDialogLine : XUiController
    {
        private BaseStatement shown;
        /// <summary>The statement's text as it was last seen (tokens unfilled): the per-frame change test.</summary>
        private string raw = "";
        private string line = "";
        private bool visible;
        /// <summary>Round GS1: the talk's first statement (her opener) went by - ScGestures' opener gesture is for it
        /// alone.</summary>
        private bool openerSeen;
        /// <summary>Round TG1: whom the talk is with (the respondent seen last), for her goodbye at the close (ScGoodbyes).</summary>
        private EntityAlive talkNpc;

        /// <summary>Round ui2: the statement last filled and its filled text, for MothUI's statement row (ScMothUI).</summary>
        private static BaseStatement filledFor;
        private static string filledText = "";

        /// <summary>The filled text of this statement, when it is the one SC filled last and there is something to show.</summary>
        public static bool TryFilled(BaseStatement st, out string text)
        {
            text = null;
            if (st == null || !ReferenceEquals(st, filledFor) || string.IsNullOrEmpty(filledText)) return false;
            text = filledText;
            return true;
        }

        public override void OnOpen()
        {
            base.OnOpen();
            Clear();
            RefreshBindings();
        }

        public override void OnClose()
        {
            base.OnClose();
            // round TG1: her goodbye is checked a moment after the close (ScGoodbyes) - before OnTalkClosed, which stops her talk
            // line (one still playing is her answer: no goodbye after it)
            try { ScGoodbyes.OnTalkWindowClosed(talkNpc); }
            catch (Exception e) { ScLog.Once("dialogline-goodbye", e); }
            talkNpc = null;
            ScTalkContext.OnTalkWindowClosed();     // the TG1 review's S3: a client tells the server its talk is over (the base tour waits on it)
            ScVoice.OnTalkClosed();
            ScMilPatrol.Closed();           // round MIL6
            ScEventTalk.Closed();           // round EV1
            ScOpeners.TalkClosed();         // round vo10: the next talk rolls its opener again (round vo11: ScOpeners keeps the talk's state)
            Clear();
        }

        private void Clear()
        {
            shown = null;
            raw = "";
            line = "";
            visible = false;
            openerSeen = false;
            filledFor = null;
            filledText = "";
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            try
            {
                XUiC_DialogWindowGroup group = windowGroup != null ? windowGroup.Controller as XUiC_DialogWindowGroup : null;
                Dialog dialog = group != null ? group.CurrentDialog : null;
                DialogStatement st = dialog != null ? dialog.CurrentStatement : null;
                EntityAlive npc = xui != null && xui.Dialog != null ? xui.Dialog.Respondent : null;
                // V1: the voice gate holds Voice Control on this NPC while the talk is open (ScVoice.HoldsVoice; OnClose lets go)
                ScVoice.TalkOn(npc);
                if (npc != null && !ScNpc.IsSdx(npc)) talkNpc = npc;        // round TG1: her goodbye at the close (ScGoodbyes)
                // vo2: read and filled with the panel off too (DialogLine=false) while the voices are on - a request line's voice
                // key comes from the fill; with both off nothing is read, so a fill's side effects (a thanks spent, an
                // infestation made known) wait for a line that is shown or heard (the vo2 review's L2)
                string text = st != null && npc != null && (ScConfig.DialogLine || ScConfig.VoiceLines) && !ScNpc.IsSdx(npc) ? (st.Text ?? "") : "";
                // round MIL6: a GRANITE patrol's answer or next offer under the same statement counts as a new one
                bool again = ScMilPatrol.TakeFresh(npc, text) || ScEventTalk.TakeFresh(npc, text);      // round EV1: an event's answer too
                bool newStatement = !ReferenceEquals(st, shown) || again;
                if (!newStatement && text == raw) return;
                shown = st;
                raw = text;
                string voiceKey = null;
                line = text.IndexOf('{') >= 0 ? ScEncDialog.Fill(text, npc, ScCommunity.LocalPlayer, out voiceKey) : text;
                // round EV1: a survivor whose story was told says some of SC's own lines in their words
                string story = voiceKey == null && st != null && text.Length > 0 ? ScEventTalk.LineFor(npc, st.ID) : null;
                if (story != null) { line = Localization.Get(story); voiceKey = story; }
                // round vo10: one of your members whose mood is low may open the talk with a low-morale line instead of
                // 0-XNPCCore's "Hello friend, how can I help you?" - one pick per talk; its key goes to the voice first, as a
                // request line's does, and its words to the panel and MothUI's card (the menu is unchanged)
                // round vo11: ScOpeners decides - the morale line first, then the member's, stranger's, prospect's or visitor's own
                // opener; silent: shown, not voiced (a quick re-talk's same line, a debug pick with no recording)
                string openKey, openWords;
                bool openSilent = false;
                if (text.Length > 0 && voiceKey == null && ScOpeners.TalkOpener(npc, dialog, st, out openKey, out openWords, out openSilent))
                {
                    // round vo11 (review): no words - the stock line's own text, unvoiced (a quick re-talk after a stock opener)
                    if (!string.IsNullOrEmpty(openWords))
                    {
                        line = openWords;
                        voiceKey = openKey;
                    }
                }
                else openSilent = false;
                // round ui2: before the DialogLine clear, so MothUI's statement row gets the filled line either way
                filledFor = st;
                filledText = line;
                if (!ScConfig.DialogLine) line = "";
                visible = line.Length > 0;
                RefreshBindings();
                if (ScMothUI.Active) WakeMothStatement();
                if (newStatement && st != null && npc != null)
                {
                    // round EV1 (review): a story's words without a recording are shown, never spoken over by the statement's own clip
                    ScVoice.OnLine(npc, dialog, st, voiceKey, openSilent || (story != null && !ScVoice.Records(npc, story)));   // round vo11: openSilent
#if SC_V34
                    // round GS1: her gesture with the line - the opener by her mood, her progress report a talk gesture
                    ScGestures.OnTalkStatement(npc, st, !openerSeen, openSilent);
#endif
                    openerSeen = true;
                }
            }
            catch (Exception e)
            {
                ScLog.Once("dialogline", e);
            }
        }

        /// <summary>Round ui2: MothUI's statement row re-binds only when dirty (it saw the statement change before we filled it).</summary>
        private void WakeMothStatement()
        {
            XUiController group = windowGroup != null ? windowGroup.Controller : null;
            XUiController row = group != null ? group.GetChildById("mui_statement") : null;
            if (row != null) row.IsDirty = true;
        }

        public override bool GetBindingValueInternal(ref string _value, string _bindingName)
        {
            switch (_bindingName)
            {
                case "sclinevisible": _value = visible ? "true" : "false"; return true;
                case "scline": _value = line; return true;
            }
            return base.GetBindingValueInternal(ref _value, _bindingName);
        }
    }
}
