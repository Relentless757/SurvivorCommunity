using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round IN4 (2026-11-30): the community window's Influence - the other part of XUiC_ScCommunity (Tools/generate_community_ui.py draws
    /// it in both looks):
    /// - the header's group left of the PLAYERS button (btnInfluence): SC's Influence icon, the player's own balance and its word, shown while
    ///   Influence is on and a balance is known; on the no-community page too, where the word says it is held;
    /// - pressed, the Influence view in the morale panel's place (the players view's swap; on the no-community page in the favors' place):
    ///   the balance and what it is (theirs, the community's shared pool, or held until they start or join a community), their last
    ///   ScInfluenceView.HistoryShown changes newest first with the reasons, the prices, how to earn one line each, and what tomorrow's
    ///   stipend pays at today's morale. Pressed again (or PLAYERS, or the guide), the view goes.
    /// What it reads is ScInfluenceView.Take: the registry on the host and in single player, the receiver lines (inf=, infh=) and the block's
    /// infp= on a client, a newer reply's balance over them. Prices and amounts are ScConfig's - the server's config on every machine.
    /// Every field is set here, not in Init: the bindings are read while the XML is parsed (xui-gotchas).
    /// </summary>
    public partial class XUiC_ScCommunity
    {
        /// <summary>The generator's INF_ROWS (ScInfluenceView.HistoryShown), INF_PRICES and INF_EARNS.</summary>
        public const int InfluenceRows = 8, InfluencePrices = 3, InfluenceEarns = 8;      // round IN5: an eighth earn line, special kills
        private const string InfGood = "142,208,108,255", InfBad = "226,108,86,255";

        private ScInfluenceView.Mine influence = new ScInfluenceView.Mine();
        /// <summary>The morale panel (or the no-community page's right panel) shows the Influence view.</summary>
        private bool showInfluence;
        private int influenceVersion = -1;
        private string[] infPrices = { "", "", "" };
        private string[] infEarns = { "", "", "", "", "", "", "", "" };

        /// <summary>Init: the header's Influence button (optional: an older windows.xml has none).</summary>
        private void InitInfluence()
        {
            HookOptional("btnInfluence", OnInfluenceToggle);
        }

        /// <summary>OnOpen: the morale panel again.</summary>
        private void ResetInfluence()
        {
            showInfluence = false;
        }

        /// <summary>Refresh: this player's Influence (ScInfluenceView.Take) and the view's prices and earn lines from the config.</summary>
        private void BuildInfluence()
        {
            try
            {
                influence = ScInfluenceView.Take(Player);
                influenceVersion = ScInfluenceView.Version;
                if (!influence.Known) showInfluence = false;
                if (!showInfluence) return;
                infPrices = ScInfluenceView.PriceLines();
                infEarns = ScInfluenceView.EarnLines();
            }
            catch (Exception e)
            {
                ScLog.Once("community-window-influence", e);
            }
        }

        /// <summary>Update: a reply's balance arrived (a client) - the header and the view show it now.</summary>
        private void InfluenceTick()
        {
            if (influenceVersion == ScInfluenceView.Version) return;
            BuildInfluence();
            RefreshBindingsSelfAndChildren();
        }

        /// <summary>The Influence view shows (the morale panel's, or the no-community page's right panel's).</summary>
        private bool InfluenceShown { get { return showInfluence && influence.Known; } }

        private void OnInfluenceToggle()
        {
            if (!influence.Known) return;
            // over the guide's page: the guide goes and the view shows (a press never just closes a view that cannot be seen)
            if (showGuide) showInfluence = true;
            else showInfluence = !showInfluence;
            if (showInfluence)
            {
                showPlayers = false;                // the one panel shows one view
                showGuide = false;                  // round gd1: the guide's page gives the body back
                confirmLeaveCommunityUntil = 0f;
                confirmDisbandCommunityUntil = 0f;
                leaveHint = disbandCommunityHint = false;
                playersMessage = "";
            }
            BuildInfluence();
            RefreshBindingsSelfAndChildren();
        }

        /// <summary>The Influence view's note under the balance: theirs, the shared pool, or held until a community (a player's own relations).</summary>
        private string InfluenceNote()
        {
            if (view.Personal) return Localization.Get("scIn4NoteHeld");
            if (influence.Pooled) return Localization.Get("scIn4NotePool");
            return Localization.Get("scIn4NoteYours");
        }

        /// <summary>
        /// The bindings of this part (always a non-null string and true when the name is one of them): the header's infvisible, infbalance,
        /// infword, inftip and showinfluence; the view's infnote, infnorows, infrow&lt;1..8&gt;&lt;visible|delta|color|text&gt; (newest first),
        /// infprice&lt;1..3&gt;, infearn&lt;1..8&gt; (round IN5: was 7) and their colors, infstipend; and ncfavview (the no-community page's favors while the view is off).
        /// </summary>
        private bool InfluenceBinding(string name, ref string value)
        {
            switch (name)
            {
                case "infvisible": value = influence.Known.ToString(); return true;
                case "infbalance": value = influence.Known ? ScInfluenceView.Num(influence.Balance) : ""; return true;
                case "infword":
                    value = Localization.Get(view.Personal ? "scIn4WordHeld" : influence.Pooled ? "scIn4WordShared" : "scIn4Word");
                    return true;
                case "inftip": value = view.Personal ? Localization.Get("scIn4NoteHeld") : Localization.Get("scIn4Tip"); return true;
                case "showinfluence": value = (showInfluence && influence.Known && !showGuide).ToString(); return true;
                case "ncfavview": value = (!(showInfluence && influence.Known)).ToString(); return true;
                case "infnote": value = influence.Known ? InfluenceNote() : ""; return true;
                case "infnorows": value = influence.Rows.Count == 0 ? Localization.Get("scIn4NoRows") : ""; return true;
                case "infstipend":
                    // round IN4 (review): the viewer's own Leadership level - the line says when its bonus would come on top
                    value = ScInfluenceView.StipendLine(view.Personal, ScRegistry.Ready ? ScRegistry.Community.Morale : 0, ScRegistry.Ready ? ScRegistry.Members.Count : 0,
                                                        ScLeadership.LevelOf(Player));
                    return true;
            }
            int k;
            string field;
            if (Slot(name, "infrow", InfluenceRows, out k, out field))
            {
                // newest first: row 1 is the last change
                List<ScInfluenceView.Row> rows = influence.Rows;
                int at = rows.Count - 1 - k;
                ScInfluenceView.Row r = at >= 0 && at < rows.Count ? rows[at] : null;
                switch (field)
                {
                    case "visible": value = (r != null).ToString(); return true;
                    case "delta": value = r != null ? ScInfluenceView.DeltaText(r.Delta) : ""; return true;
                    case "color": value = r != null && r.Delta < 0 ? InfBad : InfGood; return true;
                    case "text": value = r != null ? ScInfluenceView.RowText(r) : ""; return true;
                }
                return false;
            }
            if (SlotBare(name, "infprice", InfluencePrices, out k))
            {
                value = k < infPrices.Length ? infPrices[k] ?? "" : "";
                return true;
            }
            if (SlotBare(name, "infearn", InfluenceEarns, out k))
            {
                value = k < infEarns.Length ? infEarns[k] ?? "" : "";
                return true;
            }
            if (Slot(name, "infearn", InfluenceEarns, out k, out field) && field == "color")
            {
                // the last line is the penalty (threatening an enclave): red
                value = k == InfluenceEarns - 1 ? TextDanger : TextBody;
                return true;
            }
            return false;
        }

        /// <summary>name = prefix + a slot number 1..slots and nothing after it: the slot's index. False for anything else.</summary>
        private static bool SlotBare(string name, string prefix, int slots, out int index)
        {
            index = -1;
            if (name == null || !name.StartsWith(prefix, StringComparison.Ordinal) || name.Length <= prefix.Length || name.Length > prefix.Length + 3) return false;
            int n;
            if (!int.TryParse(name.Substring(prefix.Length), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out n)
                || n < 1 || n > slots) return false;
            index = n - 1;
            return true;
        }
    }
}
