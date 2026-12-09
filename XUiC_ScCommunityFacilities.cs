using System;
using System.Collections.Generic;

namespace SurvivorCommunity
{
    /// <summary>
    /// The community window's Facilities tab (round m1f, 2026-11-17), the part of XUiC_ScCommunity that serves it: the rows
    /// btnFac1..8 (a page; btnFacPrev / btnFacNext), the selected facility's detail and its action buttons btnFacDo1..3, and
    /// the member pick an action can start (Call to work, Assign guard: the Members tab shows the residents with the action's
    /// hint, and the one picked is handed to the action; any tab click cancels it). The entries themselves are ScFacilityTab's.
    /// Every binding answers with a string, before a world exists too (bindings run while the XML is parsed). Round MP2: the
    /// entries are built for this machine's player, and an action (or the pick's member) goes to the server as facility.do.
    /// </summary>
    public partial class XUiC_ScCommunity
    {
        private const int FacilitySlots = 8, FacilityFactSlots = 4, FacilityActionSlots = 3;
        private readonly List<FacilityEntry> facList = new List<FacilityEntry>();
        private string facSelected = "";
        /// <summary>Round fd2: the first row shown (the list scrolls a row per wheel notch; Prev / Next turn a page).</summary>
        private int facTop;
        private string facMessage = "";
        /// <summary>A facility action picking a resident on the Members tab (null: none).</summary>
        private FacilityAction facPick;
        /// <summary>Round MP2: the pick's entry key and button slot - what facility.do names it by (the list may be rebuilt meanwhile).</summary>
        private string facPickKey = "";
        private int facPickSlot = -1;
        /// <summary>
        /// Round AS1: a pick's second step (FacilityAction.Choices: the Gym's Assign - what she trains). After the member is picked
        /// the window comes back to the facility and shows the choices in the action buttons' places; the one pressed goes with
        /// facility.do. Null: none. Any tab click, another row or the window closing drops it.
        /// </summary>
        private FacilityAction facChoice;
        private string facChoiceKey = "";
        private int facChoiceSlot = -1, facChoiceMember = -1, facChoiceSeen = -1;
        private readonly List<FacilityChoice> facChoices = new List<FacilityChoice>();

        /// <summary>From Init: the tab button, the rows, the pager and the action buttons (all optional in the XML).</summary>
        private void InitFacilities()
        {
            HookOptional("btnTabFacilities", () => SetTab(Tab.Facilities));
            HookOptional("btnTabActivities", () => SetTab(Tab.Facilities));     // the tab it replaced, in an older windows.xml
            for (int i = 0; i < FacilitySlots; i++)
            {
                int slot = i;
                HookOptional("btnFac" + (i + 1), () => SelectFacility(slot));
                XUiController row = GetChildById("btnFac" + (i + 1));          // round fd2: the wheel over a row (on_scroll in the XML)
                if (row != null) row.OnScroll += (_s, _delta) => ScrollFacilities(_delta);
            }
            HookOptional("btnFacPrev", () => TurnFacilities(-1));
            HookOptional("btnFacNext", () => TurnFacilities(1));
            for (int k = 0; k < FacilityActionSlots; k++) { int slot = k; HookOptional("btnFacDo" + (k + 1), () => OnFacilityDo(slot)); }
            HookOptional("btnFacArea", OnFacilityArea);          // round BX1: the area editor (its own small button: no free action slot)
        }

        /// <summary>
        /// Round BX1: Edit area - the selected boxed facility's area editor (XUiC_ScFacilityArea.Begin, on this machine: no server
        /// call until the editor's preview or save). The community window closes first; a reason (no Owner access, not in the home
        /// zone) shows here.
        /// </summary>
        private void OnFacilityArea()
        {
            try
            {
                FacilityEntry sel = FacilitySelected;
                if (sel == null || !FacilityAreaShown(sel)) return;
                EntityPlayerLocal p = Player;
                if (p == null) return;
                if (FacilityAreaGated)
                {
                    // review fix 11: the op is Owner access, as the Owner-access facility actions (dim, and the server's reason)
                    p.PlayOneShot("ui_denied", true);
                    facMessage = Localization.Get("scActionDenied");
                    RefreshBindings();
                    return;
                }
                // round RA1/SA1: the Roam area and Safe area rows edit their box kind (ScBaseAreas.Roam / Safe) in the same editor
                string id = ScBaseAreas.KindOfRow(sel.Key) ?? sel.Key;
                // fix round 1 (review L2): the open draft's own facility skips the zone test (its draft lives up to 16 m outside)
                if (!XUiC_ScFacilityArea.DraftOpenFor(p, id) && !ScZone.Contains(p.GetBlockPosition()))
                {
                    facMessage = Localization.Get("scFacAreaNotHome");
                    RefreshBindings();
                    return;
                }
                Close();
                string why;
                if (!XUiC_ScFacilityArea.Begin(p, id, out why)) ScCommunity.Tell(p, why, "ui_denied");
            }
            catch (Exception e)
            {
                ScLog.Once("community-facility-area", e);
            }
        }

        /// <summary>
        /// Round BX1: Edit area shows for the five boxed facilities, with a home (not for a personal record). Round RA1/SA1: and
        /// for the Roam area and Safe area rows.
        /// </summary>
        private static bool FacilityAreaShown(FacilityEntry e)
        {
            return e != null && ScRegistry.Ready && ScRegistry.Community.HasHome
                   && (ScFacilityArea.Boxed(ScFacilityKinds.Def(e.Key)) || ScBaseAreas.KindOfRow(e.Key) != null);
        }

        /// <summary>
        /// Review fix 11: this player may not save an area (the op facility.area is Owner access: the community's owner or an admin
        /// on a server where the owner decides) - Edit area shows dim, as the Owner-access facility actions do, and says why.
        /// </summary>
        private bool FacilityAreaGated { get { return view.Gated; } }

        /// <summary>OnOpen: no message, no pick, the first page (the selection is kept).</summary>
        private void ResetFacilities()
        {
            facMessage = "";
            facPick = null;
            EndFacilityChoice();
            facTop = 0;
        }

        /// <summary>Round AS1: the second step's choices are dropped (no message change).</summary>
        private void EndFacilityChoice()
        {
            facChoice = null;
            facChoices.Clear();
            facChoiceMember = -1;
        }

        /// <summary>A facility pick still open is dropped (a tab click, the window closing). True when there was one.</summary>
        private bool EndFacilityPick()
        {
            EndFacilityChoice();                    // round AS1: a second step open is dropped too
            if (facPick == null) return false;
            facPick = null;
            message = "";
            filter = Filter.All;
            filterDirty = true;
            return true;
        }

        /// <summary>
        /// Refresh: the entries again from saved state; the page and the selection kept where they still exist. Round MP2: built
        /// for this machine's own player (a client: from its copy, its position) - Build(viewer), no longer the host's.
        /// </summary>
        private void BuildFacilities()
        {
            facList.Clear();
            try { facList.AddRange(ScFacilityTab.Build(Player)); }
            catch (Exception e) { ScLog.Once("community-facilities", e); }
            facTop = Math.Max(0, Math.Min(facTop, FacMaxTop()));
            if (FacilitySelected == null && facList.Count > 0) facSelected = facList[0].Key;
        }

        private int FacPageCount() { return Math.Max(1, (facList.Count + FacilitySlots - 1) / FacilitySlots); }

        /// <summary>The last first row: the list's end fills the last row slot.</summary>
        private int FacMaxTop() { return Math.Max(0, facList.Count - FacilitySlots); }

        private FacilityEntry FacilitySelected
        {
            get
            {
                for (int i = 0; i < facList.Count; i++) if (facList[i].Key == facSelected) return facList[i];
                return null;
            }
        }

        private FacilityEntry FacilityAt(int slot)
        {
            int i = facTop + slot;
            return slot >= 0 && slot < FacilitySlots && i < facList.Count ? facList[i] : null;
        }

        private void SelectFacility(int slot)
        {
            FacilityEntry e = FacilityAt(slot);
            if (e == null) return;
            facSelected = e.Key;
            facMessage = "";
            EndFacilityChoice();                    // round AS1: another row (or the same one again) drops a second step
            RefreshBindingsSelfAndChildren();
        }

        private void TurnFacilities(int delta)
        {
            facTop = Math.Max(0, Math.Min(FacMaxTop(), facTop + delta * FacilitySlots));
            RefreshBindingsSelfAndChildren();
        }

        /// <summary>Round fd2: the wheel - rolled away from you (a positive delta) goes up the list, a row per notch.</summary>
        private void ScrollFacilities(float delta)
        {
            if (delta == 0f) return;
            int to = Math.Max(0, Math.Min(FacMaxTop(), facTop + (delta > 0f ? -1 : 1)));
            if (to == facTop) return;
            facTop = to;
            RefreshBindingsSelfAndChildren();
        }

        /// <summary>
        /// An action button: it acts (the outcome under the buttons), or it starts a pick on the Members tab. Round MP2: the server
        /// acts (facility.do: the entry's key, the slot and the action's id; ScActionsWindow.FacilityDo rebuilds the entry for this
        /// player there and checks it again). The WhyNot asked here is this machine's look - a client's is a hint from its copy.
        /// </summary>
        private void OnFacilityDo(int slot)
        {
            FacilityEntry e = FacilitySelected;
            EntityPlayerLocal p = Player;
            if (facChoice != null && e != null && e.Key == facChoiceKey) { OnFacilityChoice(slot); return; }     // round AS1
            if (e == null || p == null || slot >= e.Actions.Count) return;
            FacilityAction a = e.Actions[slot];
            string why = null;
            try { why = a.WhyNot != null ? a.WhyNot() : null; }
            catch (Exception ex) { ScLog.Once("community-facility-whynot", ex); why = Localization.Get("scInternal"); }
            if (why != null)
            {
                // a dim action says why, and a pick does not open (the Fable review's finding 6)
                p.PlayOneShot("ui_denied", true);
                facMessage = why;
                Refresh();
                return;
            }
            if (a.Pick != null)
            {
                // the residents, picking one (Select -> TryFacilityPick). Round FB1 fix F1 (review M2 + L4): a pick that cannot
                // start anything now (its price, a stopped room) still opens to stop someone - free - and says so
                string startWhy = StartWhy(a);
                facPick = a;
                facPickKey = e.Key;
                facPickSlot = slot;
                facMessage = "";
                tab = Tab.Members;
                filter = Filter.AtBase;
                page = 0;
                message = startWhy != null ? startWhy + " " + Localization.Get("scUiFacPickStopOnly") : a.PickHint ?? "";
                ApplyFilter();
                return;
            }
            if (a.Press != null)
            {
                // round FB3: an action this machine presses itself (Boost Yields: the bags out of this player's own bag, then
                // its own op); the outcome shows as facility.do's does
                try
                {
                    a.Press(p, r =>
                    {
                        facMessage = r.Text;
                        PlaySound(r.Sound);
                        AfterReply();
                    });
                }
                catch (Exception ex) { ScLog.Once("community-facility-press", ex); facMessage = Localization.Get("scInternal"); Refresh(); }
                return;
            }
            if (a.Run == null) return;
            ScActions.Request("facility.do", new[] { slot, -1 }, new[] { e.Key, a.MatchKey }, r =>
            {
                facMessage = r.Text;
                // round FA1 (user decision 2026-12-01): what the action hands this player (a facility level's kit) - into the bag,
                // the rest at the feet (the host's own press comes this way too)
                string give = r.Ok ? r.HintStr(ScFacilityTab.HintGive, null) : null;
                if (!string.IsNullOrEmpty(give))
                {
                    try
                    {
                        int dropped = ScItemTx.GiveToLocal(p, ScItemTx.HintToStacks(give));
                        if (dropped > 0) facMessage += " " + string.Format(Localization.Get("scFacKitDropped"), dropped);
                    }
                    catch (Exception ex) { ScLog.Once("community-facility-give", ex); }
                }
                PlaySound(r.Sound);
                AfterReply();
            });
        }

        /// <summary>Round FB1 fix F1: a pick's StartWhyNot on this machine (null: a start may go to the server). Never
        /// throws.</summary>
        private static string StartWhy(FacilityAction a)
        {
            if (a == null || a.StartWhyNot == null) return null;
            try { return a.StartWhyNot(); }
            catch (Exception ex) { ScLog.Once("community-facility-startwhynot", ex); return null; }
        }

        /// <summary>
        /// Select's first look: a pick is open - the action runs on her; done, the window goes back to the facility. Round MP2: on
        /// the server (facility.do with the member); a refusal shows in the pick's line and the pick stays open.
        /// </summary>
        private bool TryFacilityPick(Member m)
        {
            FacilityAction a = facPick;
            if (a == null || a.Pick == null) { facPick = null; return false; }
            // round MP2 (review core/window M1): the pick's state as this machine sees it (Call to work: 1 call, 0 end; -1 none)
            int seen = a.PickState != null ? a.PickState(m) : -1;
            // round FB1 fix F1 (review M2 + L4): a start this machine already knows is refused (its price, a stopped room) says
            // why in the pick's line and the pick stays open; a stop is free and always goes to the server
            if (seen != 0)
            {
                string startWhy = StartWhy(a);
                if (startWhy != null)
                {
                    EntityPlayerLocal pl = Player;
                    if (pl != null) pl.PlayOneShot("ui_denied", true);
                    message = startWhy;
                    RefreshBindingsSelfAndChildren();
                    return true;
                }
            }
            // round AS1: a second step (what she does) when there is more than one choice for her - not for a pick that stops her
            // (state 0); one choice goes with the pick as it is, none leaves it to the server (which says why)
            string choice = "";
            if (a.Choices != null && seen != 0)
            {
                List<FacilityChoice> ch = null;
                try { ch = a.Choices(m); }
                catch (Exception ex) { ScLog.Once("community-facility-choices", ex); }
                if (ch != null && ch.Count > 1)
                {
                    string key = facPickKey;
                    int aslot = facPickSlot;
                    EndFacilityPick();
                    tab = Tab.Facilities;
                    facChoice = a;
                    facChoiceKey = key;
                    facChoiceSlot = aslot;
                    facChoiceMember = m.Id;
                    facChoiceSeen = seen;
                    for (int i = 0; i < ch.Count && i < FacilityActionSlots; i++) facChoices.Add(ch[i]);
                    facMessage = string.Format(Localization.Get("scUiFacTrainWhat"), m.Name);
                    Refresh();
                    return true;
                }
                if (ch != null && ch.Count == 1) choice = ch[0].Id;
            }
            ScActions.Request("facility.do", new[] { facPickSlot, m.Id, seen }, new[] { facPickKey, a.MatchKey, choice }, r =>
            {
                if (!r.Ok)
                {
                    message = r.Text;                 // the reason in the pick's own line; the pick stays open
                    PlaySound(r.Sound);
                    RefreshBindingsSelfAndChildren();
                    return;
                }
                if (facPick == a)                     // a client: the pick may have been left meanwhile (another tab, the window closed)
                {
                    EndFacilityPick();
                    tab = Tab.Facilities;
                }
                facMessage = r.Text;
                AfterReply();
            });
            return true;
        }

        /// <summary>
        /// Round AS1: a choice of the second step pressed - the pick goes to the server with it (facility.do: the action's slot, the
        /// member, the state seen; the entry key, the action id, the choice); the outcome under the buttons, the step closed.
        /// </summary>
        private void OnFacilityChoice(int slot)
        {
            FacilityAction a = facChoice;
            if (a == null || slot < 0 || slot >= facChoices.Count) return;
            string choice = facChoices[slot].Id;
            ScActions.Request("facility.do", new[] { facChoiceSlot, facChoiceMember, facChoiceSeen }, new[] { facChoiceKey, a.MatchKey, choice }, r =>
            {
                if (facChoice == a) EndFacilityChoice();
                facMessage = r.Text;
                PlaySound(r.Sound);
                AfterReply();
            });
        }

        /// <summary>
        /// tabfacilities, facilitycount, facsummary, the rows fac&lt;1..8&gt;&lt;visible|selected|name|icon|status|statuscolor&gt;,
        /// the pager, and the detail: facname, facicon, facsub, facabout, facfact&lt;1..4&gt;[label|color|visible],
        /// facdo&lt;1..3&gt;&lt;label|color|visible&gt;, facactionsvisible, facmessage; round BX1: facareavisible, facareacolor.
        /// </summary>
        private bool FacilityBinding(string name, ref string value)
        {
            if (!name.StartsWith("fac", StringComparison.Ordinal) && name != "tabfacilities") return false;
            FacilityEntry sel = FacilitySelected;
            switch (name)
            {
                case "tabfacilities": value = (tab == Tab.Facilities).ToString(); return true;
                case "facilitycount": value = ScRegistry.Ready ? Num(facList.Count) : ""; return true;     // round MP1: Ready (a client's copy)
                case "facsummary":
                {
                    if (!ScRegistry.Ready) { value = ""; return true; }       // round MP1: Ready (a client's copy)
                    Community c = ScRegistry.Community;
                    int morale = ScMorale.Compute().Facilities;
                    value = string.Format(Localization.Get("scUiFacSummary"), c.Facilities, (morale > 0 ? "+" : "") + Num(morale), c.HomeWater);
                    return true;
                }
                case "facshowingtext":
                    value = facList.Count == 0 ? "" : string.Format(Localization.Get("scWinShowing"),
                            Math.Max(0, Math.Min(FacilitySlots, facList.Count - facTop)), facList.Count);
                    return true;
                case "facpagevisible": value = (FacPageCount() > 1).ToString(); return true;
                case "facselvisible": value = (sel != null).ToString(); return true;
                case "facname": value = sel != null ? sel.Name : Localization.Get("scUiFacilities"); return true;
                case "facicon": value = sel != null ? sel.Icon : "ui_game_symbol_workbench"; return true;
                case "facsub": value = sel != null ? sel.Sub : ""; return true;
                case "facabout": value = sel != null ? sel.About : Localization.Get("scUiFacSelectHint"); return true;
                case "facactionsvisible": value = (sel != null && sel.Actions.Count > 0).ToString(); return true;
                case "facmessage": value = facMessage ?? ""; return true;
                case "facareavisible": value = FacilityAreaShown(sel).ToString(); return true;        // round BX1: Edit area
                case "facareacolor": value = FacilityAreaGated ? ScFacilityTab.Off : ScFacilityTab.Body; return true;     // review fix 11: dim without Owner access
                case "facareatip":           // round RA1/SA1: the area rows' own tip
                    value = Localization.Get(sel != null && ScBaseAreas.KindOfRow(sel.Key) != null ? "scUiAreaEditTip" : "scUiFacEditAreaTip");
                    return true;
            }
            // the rows: fac<1..8><field>
            if (name.Length > 4 && name[3] >= '1' && name[3] <= '0' + FacilitySlots)
            {
                FacilityEntry e = FacilityAt(name[3] - '1');
                switch (name.Substring(4))
                {
                    case "visible": value = (e != null).ToString(); return true;
                    case "selected": value = (e != null && e.Key == facSelected).ToString(); return true;
                    case "name": value = e != null ? e.Name : ""; return true;
                    case "icon": value = e != null ? e.Icon : ""; return true;
                    case "status": value = e != null ? e.Status : ""; return true;
                    case "statuscolor": value = e != null ? e.StatusColor : ScFacilityTab.Body; return true;
                }
                return false;
            }
            // the facts: facfact<1..4>[label|color|visible]
            if (name.Length >= 8 && name.StartsWith("facfact", StringComparison.Ordinal) && name[7] >= '1' && name[7] <= '0' + FacilityFactSlots)
            {
                int k = name[7] - '1';
                FacilityFact f = sel != null && k < sel.Facts.Count ? sel.Facts[k] : null;
                switch (name.Substring(8))
                {
                    case "": value = f != null ? f.Value : ""; return true;
                    case "label": value = f != null ? f.Label : ""; return true;
                    case "color": value = f != null ? f.Color : ScFacilityTab.Body; return true;
                    case "visible": value = (f != null).ToString(); return true;
                }
                return false;
            }
            // the actions: facdo<1..3><label|color|visible>
            if (name.Length >= 6 && name.StartsWith("facdo", StringComparison.Ordinal) && name[5] >= '1' && name[5] <= '0' + FacilityActionSlots)
            {
                int k = name[5] - '1';
                if (facChoice != null && sel != null && sel.Key == facChoiceKey)
                {
                    // round AS1: the second step's choices in the buttons' places (same buttons, same bindings)
                    FacilityChoice ch = k < facChoices.Count ? facChoices[k] : null;
                    switch (name.Substring(6))
                    {
                        case "label": value = ch != null ? ch.Label : ""; return true;
                        case "color": value = ch != null ? ScFacilityTab.Good : ScFacilityTab.Off; return true;
                        case "visible": value = (ch != null).ToString(); return true;
                    }
                    return false;
                }
                FacilityAction a = sel != null && k < sel.Actions.Count ? sel.Actions[k] : null;
                switch (name.Substring(6))
                {
                    case "label": value = a != null ? a.Label : ""; return true;
                    case "color":
                        // round MP7 (part U): an Owner action (rationing) is grayed for a player it is not for (PerPlayer/PerParty); it still asks
                        value = a == null ? ScFacilityTab.Off : a == facPick ? ScFacilityTab.Body
                              : a.Access == ScActionAccess.Owner && view.Gated ? ScFacilityTab.Off
                              : a.Danger ? "240,150,130,255" : a.Ready ? ScFacilityTab.Good : ScFacilityTab.Off;
                        return true;
                    case "visible": value = (a != null).ToString(); return true;
                }
                return false;
            }
            return false;
        }

        /// <summary>The pick's hint (or the last refusal) in the member list's "Showing" line while a facility action picks.</summary>
        private bool FacilityPicking { get { return facPick != null; } }
    }
}
