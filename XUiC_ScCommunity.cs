using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Scripting;

namespace SurvivorCommunity
{
    /// <summary>
    /// The community window (Config/XUi_InGame/windows.xml, group "sccommunity"): the stockpile, the member list
    /// (search, filter, pages, portraits), the selected survivor (health, mood, skills, specialty, traits, orders)
    /// and community morale with what helps and hurts it. A page of the player menu since W1: the Community tab left of
    /// the tab bar opens it, and ScCommunity.OpenWindow does from the ESC menu entry, the land claim radial and a
    /// member's dialog (the group's XUiC_ScPageGroup keeps the bar over it).
    ///
    /// The bindings serve two layouts: the original window and the AshfallUI layout (spec
    /// sc_community_window_spec.md). Controls the XML may not have (searchInput, btnFilter, btnRun, the portrait
    /// textures) are optional. Rules: resolved as controller="SurvivorCommunity.ScCommunity, SurvivorCommunity"
    /// (XUiC_ inserted after the last '.'); rows are hand-authored rects with their own controller; EVERY binding
    /// returns a non-null string and true (bindings are evaluated while the XML is parsed, before Init and before
    /// a world exists; a null there hangs "loading UI"). Numbers go out as plain strings, fills as 0..1 with the
    /// invariant culture, colours as numeric RGBA, icons as vanilla sprite names.
    ///
    /// The Outposts tab (btnTabOutposts) swaps the member list and the survivor detail for the outposts
    /// (XUiC_ScOutpostRow), the selected outpost and the network summary. ScCommunity.OpenOutposts opens the
    /// window straight onto it (the outpost claim's radial). The Facilities tab (btnTabFacilities, round m1f; it replaced
    /// round wl's Activities tab) swaps them for the home's facilities (ScFacilityTab) and the selected one with its actions:
    /// XUiC_ScCommunityFacilities.cs, the other part of this class. Round en1: the Enclaves tab (btnTabEnclaves) for the enclaves
    /// the player's record knows (ScEnclaveList) and the selected one; a row clicked marks it on the map - XUiC_ScCommunityEnclaves.cs.
    /// </summary>
    // round MP7 (part U): the no-community page per mode for a personal record, the players list (name, role, online), Leave community
    // for non-owners and the owner's orders grayed by role - XUiC_ScCommunityPlayers.cs, the other part of this class
    [Preserve]
    public partial class XUiC_ScCommunity : XUiController
    {
        /// <summary>The window's size in windows.xml (windowScCommunity), for ScMothUI.FitPage.</summary>
        private const int PageWidth = 1500, PageHeight = 924;

        /// <summary>Rows per page when the XML has none yet (the page size is the number of row controllers).</summary>
        public const int RowsPerPage = 8;
        private const float RefreshSeconds = 2f;
        private const int MoralePartSlots = 4;
        private const int TraitSlots = 3;

        public enum Filter { All, AtBase, Following, OnRun, Injured, Posted }
        private static readonly string[] FilterKeys = { "scFilterAll", "scFilterAtBase", "scFilterFollowing", "scFilterOnRun", "scFilterInjured", "scFilterPosted" };

        private XUiC_ScMemberRow[] rows;
        private readonly List<Member> all = new List<Member>();      // every member, sorted
        private readonly List<Member> list = new List<Member>();     // after filter + search: what the rows page through
        private int page;
        private int selectedId = -1;
        private string message = "";
        private float nextRefresh;
        private float confirmLeaveUntil;
        private bool runPicking;
        private Filter filter = Filter.All;
        private string search = "";
        private bool filterDirty;
        private XUiC_TextInput searchInput;
        private XUiV_Texture selPortrait;
        private bool selHasPortrait;
        private int portraitVersion = -1;
        /// <summary>Round MP1: the client copy's version this window last refreshed from (ScMirror.Version; it never moves on the host).</summary>
        private int mirrorVersion = -1;
        private string communityName = "";

        // ---- the Outposts tab ----
        /// <summary>Set before the window opens: 0 = members tab, -1 = the Outposts tab, n = that outpost selected.</summary>
        public static int PendingOutpost;
        /// <summary>The left panel's tab (round wl added Activities, round m1f replaced it with Facilities, round en1 added Enclaves): the detail panel follows it.</summary>
        public enum Tab { Members, Outposts, Facilities, Enclaves }
        private Tab tab = Tab.Members;
        private XUiC_ScOutpostRow[] opRows;
        private readonly List<Outpost> opList = new List<Outpost>();
        private int opPage;
        private int opSelectedId = -1;
        private string opMessage = "";
        private float confirmDisbandUntil;
        private readonly int[] netYield = new int[ScNames.ResourceCount];      // round ie1: whole units (ScEconomy.NetworkYields)
        // round fd2: the next rollover's daily flow per resource (ScEconomy.DailyFlow), for the strip's +N / -N
        private readonly int[] dayGain = new int[ScNames.ResourceCount], dayUse = new int[ScNames.ResourceCount];
        private bool radioOnline;
        /// <summary>Assign mode: the Members tab is picking someone to post at this outpost (-1 = off).</summary>
        private int assignOutpostId = -1;
        /// <summary>Set before the window opens by a Watch post's "Assign guard" (base defence D3): pick a guard for that post.</summary>
        public static Vector3i PendingWatch;
        /// <summary>Watch assign mode: the Members tab is picking a guard for this Watch post (Vector3i.zero = off).</summary>
        private Vector3i assignWatch;

        private struct Part
        {
            public int Value;
            public string Label;
            public string Icon;
        }
        private readonly List<Part> helping = new List<Part>();
        private readonly List<Part> hurting = new List<Part>();

        public EntityPlayerLocal Player
        {
            get { return (xui != null && xui.playerUI != null) ? xui.playerUI.entityPlayer : null; }
        }

        private int PageSize { get { return rows != null && rows.Length > 0 ? rows.Length : RowsPerPage; } }

        public override void Init()
        {
            base.Init();
            try
            {
                rows = GetChildrenByType<XUiC_ScMemberRow>();
                if (rows == null || rows.Length == 0)
                    ScLog.Err("community window: no member rows (controller ScMemberRow) in windows.xml");
                if (rows != null) for (int i = 0; i < rows.Length; i++) rows[i].Bind(this);
                Hook("btnClose", () => Close());
                // round MP3: linked storage for every player - the server answers with the view (at once on the host)
                Hook("btnStorage", () => { EntityPlayerLocal p = Player; Close(); ScStorage.RequestOpen(p, ScStorage.KindHome, Vector3i.zero); });
                Hook("btnPrev", () => Turn(-1));
                Hook("btnNext", () => Turn(1));
                Hook("btnFollow", OnFollow);
                Hook("btnHome", OnHome);
                Hook("btnLeave", OnLeave);
                Hook("btnRunFood", () => OnRun(Resource.Food));
                Hook("btnRunWater", () => OnRun(Resource.Water));
                Hook("btnRunMeds", () => OnRun(Resource.Meds));
                Hook("btnRunAmmo", () => OnRun(Resource.Ammo));
                Hook("btnRunMaterials", () => OnRun(Resource.Materials));
                Hook("btnRunFuel", () => OnRun(Resource.Fuel));
#if SC_V34
                // round 33c (M33): Mine and Dig clay beside the resources (optional: an older windows.xml has neither)
                HookOptional("btnRunMine", () => OnRunJob(RunJob.Mine));
                HookOptional("btnRunClay", () => OnRunJob(RunJob.Clay));
#else
                // round 33 review L4: the shared windows.xml has the two buttons; the 3.2 build has no mining runs - they say so
                HookOptional("btnRunMine", OnRunJobOff);
                HookOptional("btnRunClay", OnRunJobOff);
#endif
                // the newer layout's controls: optional, the original window has none of them
                HookOptional("btnRun", OnRunToggle);
                HookOptional("btnFilter", OnFilterCycle);
                // C1: the work-and-roles row (3.4: the generated window has it; the 3.2 build never shows it)
                HookOptional("btnWorkMenu", OnWorkMenu);
                HookOptional("btnWork", OnWork);
                for (int i = 0; i < RoleButtons.Length; i++) { int role = i; HookOptional("btnRole" + RoleButtons[i], () => OnRole(role)); }
                // the Outposts tab (optional: an older windows.xml has none of it)
                opRows = GetChildrenByType<XUiC_ScOutpostRow>();
                if (opRows != null) for (int i = 0; i < opRows.Length; i++) opRows[i].Bind(this);
                HookOptional("btnTabMembers", () => SetTab(Tab.Members));
                HookOptional("btnTabOutposts", () => SetTab(Tab.Outposts));
                // the Facilities tab (round m1f; it replaced round wl's Activities): the rows select, the buttons act or pick
                InitFacilities();
                InitEnclaves();                     // round en1: the ENCLAVES tab (and the no-community page's enclave rows)
                HookOptional("btnOpPrev", () => TurnOutposts(-1));
                HookOptional("btnOpNext", () => TurnOutposts(1));
                HookOptional("btnOpTrack", OnOutpostTrack);
                HookOptional("btnOpDisband", OnOutpostDisband);
                HookOptional("btnOpAssign", OnOutpostAssign);
                HookOptional("btnOpUpgrade", OnOutpostUpgrade);
                HookOptional("btnOpMode", OnOutpostMode);      // round MP2: a method (it was a lambda that cycled it here)
                HookOptional("btnStaff1Recall", () => OnStaffRecall(0));
                HookOptional("btnStaff2Recall", () => OnStaffRecall(1));
                InitPlayers();                      // round MP7 (part U): the PLAYERS button and Leave community
                InitInfluence();                    // round IN4: the header's Influence group and its view
                InitGuide();                        // round gd1: the Community Guide's page
                InitHudMove();                      // round HM1: MOVE HUD PANELS (XUiC_ScCommunityHudMove.cs)
                InitSafe();                         // round SA1: the safe area order (XUiC_ScCommunitySafe.cs)
                InitDeposit();                      // round PK1: DEPOSIT BUNDLES (XUiC_ScCommunityDeposit.cs)
                InitWheel();                        // round UW1: the wheel turns the lists' pages (XUiC_ScCommunityWheel.cs)
                searchInput = GetChildById("searchInput") as XUiC_TextInput;
                if (searchInput != null) searchInput.OnChangeHandler += OnSearchChanged;
                XUiController sp = GetChildById("selPortrait");
                selPortrait = sp != null ? sp.ViewComponent as XUiV_Texture : null;
                bool anyPortrait = selPortrait != null;
                if (rows != null) for (int i = 0; i < rows.Length; i++) anyPortrait |= rows[i].HasPortraitView;
                if (anyPortrait) ScPortraits.Wanted = true;   // the original layout has none: no pictures are shot for it
            }
            catch (Exception e)
            {
                ScLog.Once("community-window-init", e);
            }
        }

        private void Hook(string id, Action action)
        {
            XUiController c = GetChildById(id);
            if (c == null) { ScLog.Err("community window: no control named '" + id + "' in windows.xml"); return; }
            c.OnPress += (s, m) => { if (m == -1) action(); };   // -1 = left mouse button (NGUI touch id)
        }

        private void HookOptional(string id, Action action)
        {
            XUiController c = GetChildById(id);
            if (c != null) c.OnPress += (s, m) => { if (m == -1) action(); };
        }

        public override void OnOpen()
        {
            base.OnOpen();
            try
            {
                ScMothUI.FitPage(this, PageWidth, PageHeight, true);   // round ui2: MothUI's frame (no-op without it); held in Update
                page = 0;
                message = "";
                confirmLeaveUntil = 0f;
                runPicking = false;
                workPickingId = -1;
                opPage = 0;
                opMessage = "";
                confirmDisbandUntil = 0f;
                assignOutpostId = -1;
                tab = PendingOutpost != 0 ? Tab.Outposts : Tab.Members;
                ResetFacilities();                  // round m1f
                ResetEnclaves();                    // round en1
                ResetPlayers();                     // round MP7 (part U)
                ResetInfluence();                   // round IN4
                ResetGuide();                       // round gd1
                if (PendingOutpost > 0) opSelectedId = PendingOutpost;
                PendingOutpost = 0;
                // opened by a Watch post's "Assign guard": the residents, picking one (Select -> TryAssignWatch)
                assignWatch = PendingWatch;
                PendingWatch = Vector3i.zero;
                if (assignWatch != Vector3i.zero)
                {
                    tab = Tab.Members;
                    filter = Filter.AtBase;
                    filterDirty = true;
                }
                search = "";
                if (searchInput != null && !string.IsNullOrEmpty(searchInput.Text)) searchInput.Text = "";
                if (xui != null && xui.playerUI != null && xui.playerUI.CursorController != null)
                {
                    xui.playerUI.CursorController.Locked = false;
                    xui.playerUI.CursorController.SetCursorHidden(false);
                }
                communityName = CommunityName();
                if (ScCommunity.IsHost) ScPortraits.Prune();
                Refresh();
            }
            catch (Exception e)
            {
                ScLog.Once("community-window-open", e);
            }
        }

        public override void OnClose()
        {
            base.OnClose();
            try
            {
                list.Clear();
                all.Clear();
                runPicking = false;
                // a watch pick closed unfinished: the next opening starts on the whole list again
                if (assignWatch != Vector3i.zero) { assignWatch = Vector3i.zero; message = ""; filter = Filter.All; }
                EndFacilityPick();                  // round m1f: and a facility's pick (Call to work, Assign guard)
                if (selPortrait != null) selPortrait.Texture = null;
                if (rows != null) for (int i = 0; i < rows.Length; i++) rows[i].ClearPortrait();
                selHasPortrait = false;
                portraitVersion = -1;
            }
            catch (Exception e)
            {
                ScLog.Once("community-window-close", e);
            }
        }

        public override void Update(float _dt)
        {
            // before base.Update: the views update in there, so textures set now are drawn this frame together with
            // the bindings (after it, a portrait or a filter change would show a frame late, blanking for a frame)
            try
            {
                if (IsOpen())
                {
                    // round MP1: a client's copy of the server's registry was replaced (or its derived block): refresh at once
                    if (mirrorVersion != ScMirror.Version) { mirrorVersion = ScMirror.Version; nextRefresh = 0f; }
                    if (Time.unscaledTime >= nextRefresh) Refresh();
                    else
                    {
                        InfluenceTick();            // round IN4: a reply's Influence shows at once (a client)
                        if (filterDirty) ApplyFilter();
                    }
                    if (ScPortraits.Version != portraitVersion)
                    {
                        portraitVersion = ScPortraits.Version;
                        ApplyPortraits();
                        RefreshBindingsSelfAndChildren();
                    }
                }
            }
            catch (Exception e)
            {
                ScLog.Once("community-window-update", e);
            }
            base.Update(_dt);
            GuideTick();                            // round gd1: a new topic's text from its top (after the views updated)
            ScMothUI.FitPage(this, PageWidth, PageHeight, ScMothUI.FrameOpen(xui));   // round ui2: after the view's updateData
        }

        private bool IsOpen()
        {
            return xui != null && xui.playerUI != null && xui.playerUI.windowManager != null
                   && xui.playerUI.windowManager.IsWindowOpen(ScCommunity.WindowGroup);
        }

        // ---- round MP2: every button that changes the community asks the server (ScActions.Request; ScActionsWindow and part M
        //      hold the handlers). On the host and in single player the answer comes at once, inline, so the window shows it
        //      exactly where and how the old inline code did; on a client it comes a moment later (or never: nothing waits on it).
        //      MP1's RefusedOnClient ("host only" on a client) is gone with it. ----

        /// <summary>
        /// Round MP2: an answer's line in the member panel (or the Outposts tab's), and its sound (the denied one on a refusal, as
        /// the old code played it). okFallback: the line when a handler answered done without one.
        /// </summary>
        private void ShowReply(ScActionReply r, bool outposts, string okFallback = null)
        {
            string text = r.Text;
            if (r.Ok && text.Length == 0 && okFallback != null) text = okFallback;
            if (outposts) opMessage = text; else message = text;
            PlaySound(r.Sound);
        }

        /// <summary>
        /// An answer's sound (ui_denied or none), in this player's head only (round AE1, fix round 2: without sound_in_head,
        /// Entity.PlayOneShot broadcast it to the players nearby).
        /// </summary>
        private void PlaySound(string sound)
        {
            EntityPlayerLocal p = Player;
            if (p != null && !string.IsNullOrEmpty(sound)) p.PlayOneShot(sound, true);
        }

        /// <summary>Round MP2: after an answer - the refresh the old code did, now while the window is still open (a client's answer can come after it closed).</summary>
        private void AfterReply()
        {
            if (IsOpen()) Refresh();
            else nextRefresh = 0f;
        }

        /// <summary>
        /// The window's own close (its X; Open storage): the page and the player menu's tab bar over it (W1). The group's
        /// XUiC_ScPageGroup closes the bar with the page already; closing it here too keeps the bar from staying up alone
        /// should a layout drop that controller.
        /// </summary>
        private void Close()
        {
            try
            {
                if (xui != null && xui.playerUI != null && xui.playerUI.windowManager != null)
                {
                    xui.playerUI.windowManager.Close(ScCommunity.WindowGroup);
                    xui.playerUI.windowManager.Close(XUiC_ScPageGroup.PagingGroup);
                }
            }
            catch (Exception e)
            {
                ScLog.Once("community-window-close", e);
            }
        }

        // ---- data ----

        private void Refresh()
        {
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            RefreshView();                          // round MP7 (part U): the mode, the player's role, the players, the no-community page
            BuildInfluence();                       // round IN4: this player's Influence (the header, the Influence view)
            // beds / facilities / crops straight from the loaded chunks, so a bed just built counts now
            if (ScCommunity.IsHost) ScScan.RunIfDue(RefreshSeconds * 0.5f);
            ScMorale.Recompute();
            BuildMoraleParts();
            BuildOutposts();
            try { ScEconomy.DailyFlow(ScCommunity.Today + 1, dayGain, dayUse); }   // round fd2: the strip's daily net
            catch (Exception e) { ScLog.Once("community-daily-flow", e); }
            BuildFacilities();                      // round m1f: the Facilities tab (its count shows on the tab button)
            BuildEnclaves();                        // round en1: the ENCLAVES tab and the no-community page's enclave list
            all.Clear();
            all.AddRange(ScRegistry.Members.Values);
            all.Sort((a, b) =>
            {
                int s = ((int)a.Status).CompareTo((int)b.Status);
                return s != 0 ? s : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            ApplyFilter();
        }

        /// <summary>Filter + search over the sorted members, then the page. The selection survives a filter that hides it.</summary>
        private void ApplyFilter()
        {
            filterDirty = false;
            list.Clear();
            string q = (search ?? "").Trim();
            for (int i = 0; i < all.Count; i++)
            {
                Member m = all[i];
                if (!Matches(m, filter)) continue;
                if (q.Length > 0 && (m.Name ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                list.Add(m);
            }
            int pages = PageCount();
            if (page >= pages) page = Math.Max(0, pages - 1);
            if (selectedId >= 0 && Selected == null) { selectedId = -1; runPicking = false; }
            if (runPicking && !CanSendSelected(Selected)) runPicking = false;   // followed / sent / hurt since: no stale "Cancel"
            if (rows != null)
            {
                int size = PageSize;
                for (int i = 0; i < rows.Length; i++)
                {
                    int idx = page * size + i;
                    rows[i].SetData(idx < list.Count ? list[idx] : null);
                }
            }
            ApplyPortraits();
            RefreshBindingsSelfAndChildren();
        }

        private static bool Matches(Member m, Filter f)
        {
            switch (f)
            {
                case Filter.AtBase: return m.Status == MemberStatus.Resident;
                case Filter.Following: return m.Status == MemberStatus.Following || m.Status == MemberStatus.PendingStation;
                case Filter.OnRun: return m.Status == MemberStatus.OnRun;
                case Filter.Injured: return m.Injured;
                case Filter.Posted: return m.Status == MemberStatus.Garrison || m.Status == MemberStatus.Transit;   // round op1: and on the road
                default: return true;
            }
        }

        private int PageCount() { int size = PageSize; return Math.Max(1, (list.Count + size - 1) / size); }

        private int ShownOnPage() { return Math.Max(0, Math.Min(PageSize, list.Count - page * PageSize)); }

        private Member Selected { get { return selectedId >= 0 ? ScRegistry.GetMember(selectedId) : null; } }

        private void Turn(int delta)
        {
            page = Math.Max(0, Math.Min(PageCount() - 1, page + delta));
            ApplyFilter();
        }

        public void Select(Member m)
        {
            if (m == null) return;
            if (facPick != null && TryFacilityPick(m)) return;     // round m1f: a facility action picking a resident
            if (assignWatch != Vector3i.zero && TryAssignWatch(m)) return;
            if (assignOutpostId >= 0 && TryAssign(m)) return;
            selectedId = m.Id;
            message = "";
            confirmLeaveUntil = 0f;
            runPicking = false;
            ScPortraits.Request(m, true);
            ApplyPortraits();
            RefreshBindingsSelfAndChildren();
        }

        public bool IsSelected(Member m) { return m != null && m.Id == selectedId; }

        private void OnSearchChanged(XUiController _sender, string _text, bool _changeFromCode)
        {
            search = _text ?? "";
            page = 0;
            filterDirty = true;
        }

        private void OnFilterCycle()
        {
            filter = (Filter)(((int)filter + 1) % FilterKeys.Length);
            page = 0;
            filterDirty = true;
        }

        private void OnRunToggle()
        {
            Member m = Selected;
            if (m == null) return;
            if (!runPicking)
            {
                string why;
                if (!ScRuns.CanSend(m, ScCommunity.FindNpc(m.Id), out why))
                {
                    message = Localization.Get(why ?? "scInternal");
                    EntityPlayerLocal p = Player;
                    if (p != null) p.PlayOneShot("ui_denied", true);
                    RefreshBindingsSelfAndChildren();
                    return;
                }
            }
            runPicking = !runPicking;
            if (runPicking) workPickingId = -1;      // C1: one picker at a time
            RefreshBindingsSelfAndChildren();
        }

        // ---- C1: work shifts and crafting roles (3.4: ScWork, ScCraft; the 3.2 build answers the bindings, never shows the row) ----

        private static readonly string[] RoleButtons = { "Cook", "Smith", "Chemist", "Crafter" };
        /// <summary>The member whose work-and-roles row is open (-1: none); it closes when another one is selected.</summary>
        private int workPickingId = -1;
        // round MP2 (re-check M1): what the work row last SHOWED, by member - a client's press sends that as its intent (the cvars
        // reach a client before its label re-renders, so a press-time read could flip a shift another player just started)
        private int shownWorkId = -1, shownWorkIntent = -1, shownRoleId = -1, shownRoleMask = -1;

        private bool WorkOpen { get { return workPickingId >= 0 && workPickingId == selectedId; } }

        private void OnWorkMenu()
        {
            Member m = Selected;
            if (m == null) return;
            workPickingId = WorkOpen ? -1 : m.Id;
            if (WorkOpen) runPicking = false;
            RefreshBindingsSelfAndChildren();
        }

        /// <summary>Call to work (a resident at home walks over to you) or End work (back to her post). Round MP2: member.work.</summary>
        private void OnWork()
        {
#if SC_V34
            Member m = Selected;
            EntityPlayerLocal p = Player;
            if (m == null || p == null || !WorkOpen) return;
            int intent = ScWork.OnWorkShiftView(m) ? 0 : 1;     // round MP2 (review core/window M1): what the button says - 1 Call, 0 End
            if (ScMirror.Active && shownWorkId == m.Id && shownWorkIntent >= 0) intent = shownWorkIntent;   // re-check M1: as rendered
            ScActions.Request("member.work", r =>
            {
                ShowReply(r, false);
                workPickingId = -1;                  // the message shows where the row was
                AfterReply();
            }, m.Id, intent);
#endif
        }

        /// <summary>
        /// A role toggle: 0-XNPCCore's role cvar on the body, as the order wheel's Roles page writes it. Round MP2: member.role (the
        /// server writes the cvar; it is sent to the clients).
        /// </summary>
        private void OnRole(int role)
        {
#if SC_V34
            Member m = Selected;
            EntityPlayerLocal p = Player;
            if (m == null || p == null || !WorkOpen) return;
            // round MP2 (review core/window M1): the state wanted - the opposite of what the button shows (ScWork.UiValue's roleNcolor)
            int mask = RoleMaskNow(m);
            if (ScMirror.Active && shownRoleId == m.Id && shownRoleMask >= 0) mask = shownRoleMask;     // re-check M1: as rendered
            bool on = mask >= 0 && role >= 0 && role < ScCraft.RoleCvars.Length && (mask & (1 << role)) != 0;
            ScActions.Request("member.role", r =>
            {
                ShowReply(r, false);
                RefreshBindingsSelfAndChildren();
            }, m.Id, role, on ? 0 : 1);
#endif
        }

#if SC_V34
        /// <summary>Round MP2 (re-check M1): the member's role bits as the row reads them (the body's cvars, else the record).</summary>
        private static int RoleMaskNow(Member m)
        {
            EntityAlive npc = ScCommunity.FindNpc(m.Id);
            return npc != null ? ScCraft.ReadMask(npc) : m.CraftRoles;
        }
#endif

        /// <summary>The row's bindings. Always a string (bindings are read while the XML is parsed, before a world exists).</summary>
        private bool WorkBinding(string name, Member sel, ref string value)
        {
            switch (name)
            {
                case "workmenuvisible": case "workmenulabel": case "workpicking": case "msgvisible": case "worklabel": case "workcolor":
                case "role0color": case "role1color": case "role2color": case "role3color":
                    break;
                default:
                    return false;
            }
#if SC_V34
            value = ScWork.UiValue(name, sel, runPicking, WorkOpen) ?? "";
            // round MP2 (re-check M1): note what this row shows now - a client's press sends it as the intent
            if (sel != null && name == "worklabel") { shownWorkId = sel.Id; shownWorkIntent = ScWork.OnWorkShiftView(sel) ? 0 : 1; }
            else if (sel != null && name == "role0color") { shownRoleId = sel.Id; shownRoleMask = RoleMaskNow(sel); }
#else
            value = name == "msgvisible" ? (!runPicking).ToString()
                  : name == "workmenuvisible" || name == "workpicking" ? "False"
                  : name.EndsWith("color", StringComparison.Ordinal) ? "140,134,124,255" : "";
#endif
            return true;
        }

        // ---- the Outposts tab ----

        private void SetTab(Tab to)
        {
            if (assignOutpostId >= 0) { assignOutpostId = -1; message = ""; filter = Filter.All; filterDirty = true; }   // any tab click ends assign mode
            if (assignWatch != Vector3i.zero) { assignWatch = Vector3i.zero; message = ""; filter = Filter.All; filterDirty = true; }   // and the watch one
            EndFacilityPick();                      // round m1f: and a facility action's
            if (tab == to) { RefreshBindingsSelfAndChildren(); return; }
            tab = to;
            opMessage = "";
            facMessage = "";
            encMessage = "";                        // round en1
            confirmDisbandUntil = 0f;
            if (to == Tab.Outposts) BuildOutposts();
            if (to == Tab.Facilities) BuildFacilities();
            if (to == Tab.Enclaves) BuildEnclaves();
            RefreshBindingsSelfAndChildren();
        }

        // ---- the Facilities tab (round m1f): XUiC_ScCommunityFacilities.cs; the Activities tab it replaced is gone (its round
        //      of drinks is the campfire's action there) ----

        /// <summary>Held outposts in the order they were established, then the lost ones; the network's yield.</summary>
        private void BuildOutposts()
        {
            opList.Clear();
            for (int i = 0; i < ScNames.ResourceCount; i++) netYield[i] = 0;
            radioOnline = false;
            if (!ScRegistry.Ready) { ApplyOutpostRows(); return; }      // round MP1: Ready (a client's copy; the radio is the server's)
            foreach (Outpost o in ScRegistry.Outposts) if (o.Holding) opList.Add(o);
            opList.Sort((a, b) => a.Id.CompareTo(b.Id));
            foreach (Outpost o in ScRegistry.Outposts) if (!o.Holding) opList.Add(o);
            // the next rollover's network, read once: the same numbers the rollover delivers
            foreach (int[] y in ScEconomy.NetworkYields(ScCommunity.Today + 1).Values)
                for (int i = 0; i < ScNames.ResourceCount; i++) netYield[i] += y[i];
            radioOnline = ScOutposts.RadioOnlineAnywhere();
            if (opSelectedId >= 0 && OutpostSelected == null) opSelectedId = -1;
            ApplyOutpostRows();
        }

        private int OpPageSize { get { return opRows != null && opRows.Length > 0 ? opRows.Length : 6; } }

        private int OpPageCount() { int size = OpPageSize; return Math.Max(1, (opList.Count + size - 1) / size); }

        private void ApplyOutpostRows()
        {
            int pages = OpPageCount();
            if (opPage >= pages) opPage = Math.Max(0, pages - 1);
            if (opRows == null) return;
            int size = OpPageSize;
            for (int i = 0; i < opRows.Length; i++)
            {
                int idx = opPage * size + i;
                opRows[i].SetData(idx < opList.Count ? opList[idx] : null);
            }
        }

        private void TurnOutposts(int delta)
        {
            opPage = Math.Max(0, Math.Min(OpPageCount() - 1, opPage + delta));
            ApplyOutpostRows();
            RefreshBindingsSelfAndChildren();
        }

        private Outpost OutpostSelected
        {
            get
            {
                if (opSelectedId < 0) return null;
                foreach (Outpost o in ScRegistry.Outposts) if (o.Id == opSelectedId) return o;
                return null;
            }
        }

        public void SelectOutpost(Outpost o)
        {
            if (o == null) return;
            opSelectedId = o.Id;
            opMessage = "";
            confirmDisbandUntil = 0f;
            RefreshBindingsSelfAndChildren();
        }

        public bool IsOutpostSelected(Outpost o) { return o != null && o.Id == opSelectedId; }

        /// <summary>The spot "Track on map" marks: the POI's centre at the claim's height.</summary>
        private static Vector3i TrackPoint(Outpost o)
        {
            Vector3 c = o.Centre;
            return new Vector3i(Mathf.FloorToInt(c.x), o.Flag.y, Mathf.FloorToInt(c.z));
        }

        private void OnOutpostTrack()
        {
            Outpost o = OutpostSelected;
            EntityPlayerLocal p = Player;
            if (o == null || p == null) return;
            Vector3i at = TrackPoint(o);
            if (p.markerPosition == at)
            {
                p.markerPosition = Vector3i.zero;
                opMessage = Localization.Get("scUiOpUntracked");
            }
            else
            {
                p.navMarkerHidden = false;
                p.markerPosition = at;       // vanilla's own waypoint: compass + map, cleared from the map as usual
                opMessage = string.Format(Localization.Get("scUiOpTracked"), o.Name);
            }
            RefreshBindingsSelfAndChildren();
        }

        /// <summary>
        /// Disband (two presses), or Forget a lost outpost's record (one). Round MP2: the server does either (outpost.disband, an
        /// Owner action: with SharedOwnerOnly the owner's and the admins'); the confirm stays here.
        /// </summary>
        private void OnOutpostDisband()
        {
            Outpost o = OutpostSelected;
            EntityPlayerLocal p = Player;
            if (o == null || p == null) return;
            int id = o.Id;
            if (!o.Holding)
            {
                // a lost outpost's record: forget it now instead of waiting for it to drop off
                ScActions.Request("outpost.disband", r => OnDisbanded(r, id), id, 1);
                return;
            }
            float now = Time.unscaledTime;
            if (now > confirmDisbandUntil)
            {
                confirmDisbandUntil = now + 5f;
                opMessage = string.Format(Localization.Get("scOpDisbandConfirm"), o.Name);
                RefreshBindingsSelfAndChildren();
                return;
            }
            confirmDisbandUntil = 0f;
            ScActions.Request("outpost.disband", r => OnDisbanded(r, id), id, 0);
        }

        /// <summary>Round MP2: outpost.disband's answer - the selection goes with the outpost; a forgotten record says nothing, as before.</summary>
        private void OnDisbanded(ScActionReply r, int id)
        {
            if (r.Ok && opSelectedId == id) opSelectedId = -1;
            if (!r.Ok || r.Text.Length > 0) opMessage = r.Text;
            PlaySound(r.Sound);
            AfterReply();
        }

        /// <summary>Mode: normal -> quiet -> push (a held outpost). Round MP2: the server cycles it (outpost.mode).</summary>
        private void OnOutpostMode()
        {
            Outpost o = OutpostSelected;
            if (o == null || !o.Holding) return;
            ScActions.Request("outpost.mode", r =>
            {
                ShowReply(r, true);
                AfterReply();
            }, o.Id, ScActionsWindow.ModeIntent(o));     // round MP2 (review core/window M1): the mode shown
        }

        /// <summary>Assign: switch to the members with a "pick someone" hint; pressed again (or any tab) cancels.</summary>
        private void OnOutpostAssign()
        {
            Outpost o = OutpostSelected;
            if (o == null) return;
            if (assignOutpostId >= 0) { assignOutpostId = -1; message = ""; filter = Filter.All; filterDirty = true; RefreshBindingsSelfAndChildren(); return; }
            if (!o.Holding || ScGarrison.Assigned(o) >= ScGarrison.StaffCap(o))     // round op1: those on the way hold their post
            {
                opMessage = Localization.Get(!o.Holding ? "scOpPostLost" : "scOpPostFull");
                RefreshBindingsSelfAndChildren();
                return;
            }
            tab = Tab.Members;
            assignOutpostId = o.Id;
            filter = Filter.AtBase;
            page = 0;
            message = string.Format(Localization.Get("scUiOpPickStaff"), o.Name);
            ApplyFilter();
        }

        /// <summary>
        /// Assign mode: the member picked is posted (and the window returns to the outpost), or the reason shows. Round MP2: the
        /// server posts her (member.post); its hint outpost=&lt;id&gt; is the outpost the window goes to.
        /// </summary>
        private bool TryAssign(Member m)
        {
            Outpost o = ScOutposts.ById(assignOutpostId);
            if (o == null) { assignOutpostId = -1; return false; }
            int outpostId = o.Id;
            ScActions.Request("member.post", r =>
            {
                if (!r.Ok)
                {
                    ShowReply(r, false);             // the reason in the pick's line; the pick stays open
                    RefreshBindingsSelfAndChildren();
                    return;
                }
                // round MP2 (review core/window m6): a client's late answer after the pick was left (another tab, another pick,
                // the window closed) drives no tab switch - the line only, as TryAssignWatch and TryFacilityPick do. The host
                // answers inline, with the pick still open: unchanged there
                if (assignOutpostId != outpostId || (!ScCommunity.IsHost && !IsOpen()))
                {
                    if (assignOutpostId == outpostId) { assignOutpostId = -1; filter = Filter.All; filterDirty = true; message = ""; }
                    opMessage = r.Text;
                    AfterReply();
                    return;
                }
                assignOutpostId = -1;
                filter = Filter.All;
                message = "";
                tab = Tab.Outposts;
                opSelectedId = r.HintInt("outpost", outpostId);
                opMessage = r.Text;                  // round op1: "sets off on foot, about N h"
                AfterReply();
            }, m.Id, outpostId);
            return true;
        }

        /// <summary>
        /// Watch assign mode (base defence D3): the member picked takes the watch (ScWatch.Assign tells the player and the
        /// window closes), or the reason shows and the pick stays open. Round MP2: the server assigns her (member.watch).
        /// </summary>
        private bool TryAssignWatch(Member m)
        {
            Vector3i post = assignWatch;
            int id = m.Id;
            ScActions.Request("member.watch", r =>
            {
                if (!r.Ok)
                {
                    ShowReply(r, false);
                    RefreshBindingsSelfAndChildren();
                    return;
                }
                if (assignWatch != post) return;     // a client: the pick was left meanwhile (another tab, the window closed)
                assignWatch = Vector3i.zero;
                filter = Filter.All;
                filterDirty = true;
                message = "";
                selectedId = id;
                Close();
            }, id, post.x, post.y, post.z);
            return true;
        }

        /// <summary>Upgrade, or Repair for a damaged outpost (the same button). Round MP2: outpost.upgrade.</summary>
        private void OnOutpostUpgrade()
        {
            Outpost o = OutpostSelected;
            EntityPlayerLocal p = Player;
            if (o == null || p == null) return;
            ScActions.Request("outpost.upgrade", r =>
            {
                ShowReply(r, true);
                AfterReply();
            }, o.Id, ScActionsWindow.UpgradeIntent(o));  // round MP2 (review core/window M1): Repair (0) or Upgrade at the level shown
        }

        /// <summary>R2: a runner the window cannot turn round for want of a radio (grayed; the click says why).</summary>
        private bool RecallNeedsRadio(Member m)
        {
#if SC_V34
            return m != null && m.Status == MemberStatus.OnRun && ScRunners.IsPhysical(m) && !ScHandheld.WindowRecallAllowed(m, ScCommunity.LocalPlayer);
#else
            return false;
#endif
        }

        /// <summary>A staff row's Recall. Round MP2: by member id (member.recallposted) - a slot means another member on a stale copy.</summary>
        private void OnStaffRecall(int slot)
        {
            Outpost o = OutpostSelected;
            if (o == null) return;
            List<Member> staff = ScGarrison.Slots(o);                      // round op1: staff, then those on the way
            if (slot >= staff.Count) return;
            ScActions.Request("member.recallposted", r =>
            {
                ShowReply(r, true);
                AfterReply();
            }, staff[slot].Id);
        }

        /// <summary>st1/st2: a posted member, an empty post, or the post level 2 unlocks.</summary>
        private static bool StaffBinding(string name, Outpost o, ref string value)
        {
            if (name.Length < 4 || !name.StartsWith("st", StringComparison.Ordinal) || (name[2] != '1' && name[2] != '2')) return false;
            int slot = name[2] - '1';
            string field = name.Substring(3);
            if (field != "name" && field != "icon" && field != "bonus" && field != "namecolor" && field != "recallvisible") return false;
            // round op1: the staff, then those on the way (their post is held for them: "on the way to X, about N h")
            List<Member> staff = o != null ? ScGarrison.Slots(o) : new List<Member>();
            Member m = slot < staff.Count ? staff[slot] : null;
            bool open = o != null && slot < ScGarrison.StaffCap(o);
            bool onTheWay = ScGarrison.HeadingOut(m);
            switch (field)
            {
                case "name":
                    value = m != null ? m.Name : o == null ? "" : Localization.Get(open ? "scUiStaffEmpty" : "scUiStaffLocked");
                    return true;
                case "icon": value = m != null ? RoleIcon(m) : "ui_game_symbol_player"; return true;
                case "namecolor": value = onTheWay ? "206,178,120,255" : m != null ? "226,220,208,255" : "140,134,124,255"; return true;
                case "recallvisible": value = (m != null).ToString(); return true;
                case "bonus":
                {
                    if (m == null || o == null) { value = ""; return true; }
                    if (onTheWay) { value = ScGarrison.SlotText(m); return true; }
                    // round ie1: whole units a day - the staff step, and the match step for the one whose specialty counts
                    value = string.Format(Localization.Get("scUiStaffBonus"), ScEconomy.StaffShare(o, m));
                    return true;
                }
            }
            return false;
        }

        /// <summary>A resource's menu symbol (the same set as the resources strip).</summary>
        public static string ResourceIcon(Resource r)
        {
            switch (r)
            {
                case Resource.Meds: return "ui_game_symbol_medical";
                case Resource.Ammo: return "ui_game_symbol_shape_ammo";
                case Resource.Materials: return "ui_game_symbol_brick";
                case Resource.Fuel: return "ui_game_symbol_gas";
                case Resource.Water: return "ui_game_symbol_water";
                case Resource.Luxury: return "ui_game_symbol_beer";
                default: return "ui_game_symbol_fork";
            }
        }

        public static string OutpostIcon(Outpost o)
        {
            if (o == null) return "";
            return o.Scavenge ? "ui_game_symbol_backpack" : ResourceIcon(o.Primary);
        }

        /// <summary>
        /// A row's right-hand text: what it makes a day, biggest first ("+2 meds, +1 fuel/day"), or the state when it makes
        /// nothing. Round fx2 (2026-11-20, found in Claude's self-test): it showed only the biggest resource, so a fire station
        /// at "+1 medical, +1 fuel a day" read "+1 meds/day" in its row. The label shrinks a longer line to fit.
        /// </summary>
        public static string OutpostRowStatus(Outpost o)
        {
            if (o == null) return "";
            if (ScOutpostRisk.UnderAttack(o) && o.AttackHeard) return Localization.Get("scUiOpRowAttack");
            if (ScOutpostRisk.HasDemand(o)) return Localization.Get("scUiOpRowDemand");
            if (ScOutpostRisk.DamagedNow(o)) return Localization.Get("scUiOpRowDamaged");
            if (o.State != OutpostState.Active) return ScOutposts.StateLabel(o);
            int[] y = ScOutposts.ShownYield(o);
            var made = new List<int>();
            for (int i = 0; i < ScNames.ResourceCount; i++) if (y[i] > 0) made.Add(i);
            if (made.Count == 0) return ScOutposts.StateLabel(o);
            // biggest first; on a tie today's primary resource first, then the resource order (the review's N5)
            int own = (int)ScOutposts.PrimaryToday(o);
            made.Sort((a, b) => a == b ? 0 : y[a] != y[b] ? y[b].CompareTo(y[a]) : a == own ? -1 : b == own ? 1 : a.CompareTo(b));
            var parts = new List<string>(made.Count);
            foreach (int r in made)
                parts.Add(string.Format(Localization.Get("scUiOpRowPart"), y[r].ToString(CultureInfo.InvariantCulture), Localization.Get("scResShort" + (Resource)r)));
            return string.Format(Localization.Get("scUiOpRowList"), string.Join(", ", parts.ToArray()));
        }

        public static string OutpostStateColor(Outpost o)
        {
            if (o == null) return "226,220,208,255";
            if ((ScOutpostRisk.UnderAttack(o) && o.AttackHeard) || ScOutpostRisk.HasDemand(o) || ScOutpostRisk.DamagedNow(o)) return "226,108,86,255";
            switch (o.State)
            {
                case OutpostState.Active: return ScRegistry.Community.OutpostRunDown ? "220,170,70,255" : "142,208,108,255";
                case OutpostState.Idle: return "190,182,166,255";
                default: return "226,108,86,255";
            }
        }

        /// <summary>"640 m north-east of home".</summary>
        public static string OutpostDistance(Outpost o)
        {
            if (o == null || !ScZone.HasHome) return "";
            Vector3 c = o.Centre;
            Vector3i h = ScZone.Home;
            float dx = c.x - h.x, dz = c.z - h.z;
            int sector = Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(dx, dz) * Mathf.Rad2Deg, 360f) / 45f) % 8;   // 0 = north (+z), 2 = east (+x)
            string[] keys = { "scDirN", "scDirNE", "scDirE", "scDirSE", "scDirS", "scDirSW", "scDirW", "scDirNW" };
            return string.Format(Localization.Get("scUiOpDistFmt"), Mathf.RoundToInt(Mathf.Sqrt(dx * dx + dz * dz)), Localization.Get(keys[sector]));
        }

        /// <summary>
        /// Round fd2 (the user): the strip's daily net beside each count - what the next rollover adds less what it takes
        /// (ScEconomy.DailyFlow): "+N" green, "-N" red, "±0" dim when it adds and takes as much, "" when nothing moves.
        /// It replaces the outposts' "+N/day" there (ie1).
        /// </summary>
        private string NetResource(Resource r)
        {
            if (!ScRegistry.Ready) return "";          // round MP1: Ready (the server's daily flow on a client)
            int g = dayGain[(int)r], u = dayUse[(int)r], v = g - u;
            if (v > 0) return "+" + v.ToString(CultureInfo.InvariantCulture);
            if (v < 0) return v.ToString(CultureInfo.InvariantCulture);
            return g > 0 ? "\u00B10" : "";
        }

        private string NetResourceColor(Resource r)
        {
            int v = dayGain[(int)r] - dayUse[(int)r];
            return v > 0 ? ScFacilityTab.Good : v < 0 ? ScFacilityTab.Bad : ScFacilityTab.Dim;
        }

        private bool OutpostBinding(string name, ref string value)
        {
            if (!name.StartsWith("op", StringComparison.Ordinal) && !name.StartsWith("net", StringComparison.Ordinal)
                && name != "tabmembers" && name != "taboutposts" && name != "outpostcount") return false;
            Community c = ScRegistry.Community;
            Outpost o = OutpostSelected;
            bool loaded = ScRegistry.Ready;              // round MP1: Ready (a client's copy)
            switch (name)
            {
                case "tabmembers": value = (tab == Tab.Members).ToString(); return true;
                case "taboutposts": value = (tab == Tab.Outposts).ToString(); return true;
                case "outpostcount": value = loaded ? ScOutposts.HeldCount() + "/" + ScOutposts.Slots() : ""; return true;
                case "opfood": value = NetResource(Resource.Food); return true;
                case "opmeds": value = NetResource(Resource.Meds); return true;
                case "opmats": value = NetResource(Resource.Materials); return true;
                case "opammo": value = NetResource(Resource.Ammo); return true;
                case "opfuel": value = NetResource(Resource.Fuel); return true;
                case "opwater": value = NetResource(Resource.Water); return true;
                case "opluxury": value = NetResource(Resource.Luxury); return true;
                case "opfoodcolor": value = NetResourceColor(Resource.Food); return true;      // round fd2
                case "opmedscolor": value = NetResourceColor(Resource.Meds); return true;
                case "opmatscolor": value = NetResourceColor(Resource.Materials); return true;
                case "opammocolor": value = NetResourceColor(Resource.Ammo); return true;
                case "opfuelcolor": value = NetResourceColor(Resource.Fuel); return true;
                case "opwatercolor": value = NetResourceColor(Resource.Water); return true;
                case "opluxurycolor": value = NetResourceColor(Resource.Luxury); return true;
                case "opsummary":
                    value = loaded ? string.Format(Localization.Get("scUiOpSummary"), ScOutposts.HeldCount(), ScOutposts.Slots(),
                                                   Localization.Get(radioOnline ? "scUiNetRadioOn" : "scUiNetRadioOff")) : "";
                    return true;
                case "opempty": value = (loaded && opList.Count == 0).ToString(); return true;
                case "opshowingtext":
                    value = opList.Count == 0 ? "" : string.Format(Localization.Get("scWinShowing"),
                            Math.Max(0, Math.Min(OpPageSize, opList.Count - opPage * OpPageSize)), opList.Count);
                    return true;
                case "oppagevisible": value = (OpPageCount() > 1).ToString(); return true;
                case "opselvisible": value = (o != null).ToString(); return true;
                case "opname": value = o != null ? o.Name : ""; return true;
                case "opicon": value = OutpostIcon(o); return true;
                case "opsub":
                    value = o != null ? string.Format(Localization.Get("scUiOpSub"), ScOutposts.TypeLabel(o), o.Tier, o.Day) : "";
                    return true;
                case "opstate":
                {
                    if (o == null) { value = ""; return true; }
                    value = ScOutposts.StateLabel(o);
                    string alert = ScOutpostRisk.Alert(o);
                    if (alert.Length > 0) { value = alert; return true; }
                    if (ScConfig.OutpostAttacks && o.Holding) value += " - " + string.Format(Localization.Get("scUiOpSecurity"), ScOutpostRisk.Security(o));
                    if (o.State == OutpostState.Contested) value += " - " + Localization.Get("scUiOpContestedHint");
                    else if (o.State == OutpostState.Idle) value += " - " + Localization.Get("scUiOpIdleHint");
                    else if (o.State == OutpostState.Lost) value += " - " + Localization.Get("scUiOpLostHint");
                    return true;
                }
                case "opstatecolor":
                    value = o != null && ((ScOutpostRisk.UnderAttack(o) && o.AttackHeard) || ScOutpostRisk.HasDemand(o) || ScOutpostRisk.DamagedNow(o)) ? "226,108,86,255" : OutpostStateColor(o);
                    return true;
                case "opyield":
                {
                    if (o == null) { value = ""; return true; }
                    // round oc1 (the review's F2): a contested outpost makes nothing; its Produces line says what is left to
                    // retake it, short ("1 room not entered, 2 sleepers alive") - the State label is too narrow for it
                    string left = ScOutposts.ContestedLeftShort(o);
                    if (left.Length > 0) { value = string.Format(Localization.Get("scUiOpRetakeLeft"), left); return true; }
                    value = ScOutposts.YieldText(o.Holding ? ScOutposts.Estimate(o) : new int[ScNames.ResourceCount]);
                    int built = ScEconomy.BuiltUnits(o);                                // round ie1: +1 built up, not a percentage
                    if (built > 0) value += " " + string.Format(Localization.Get("scUiOpBuiltBonus"), built);
                    if (o.StashTotal > 0) value += " " + string.Format(Localization.Get("scUiOpStashed"), o.StashTotal);
                    return true;
                }
                case "opdist": value = OutpostDistance(o); return true;
                case "opwaiting":
                    value = o == null ? "" : o.PendingTotal > 0 ? string.Format(Localization.Get("scUiOpWaitingFmt"), o.PendingTotal) : Localization.Get("scUiOpWaitingNone");
                    return true;
                case "optracklabel":
                {
                    EntityPlayerLocal p = Player;
                    value = Localization.Get(o != null && p != null && p.markerPosition == TrackPoint(o) ? "scUiOpUntrack" : "scUiOpTrack");
                    return true;
                }
                case "opdisbandlabel":
                    value = Localization.Get(o != null && !o.Holding ? "scUiOpForget" : Time.unscaledTime <= confirmDisbandUntil ? "scUiOpDisbandConfirm" : "scUiOpDisband");
                    return true;
                case "opmessage": value = opMessage ?? ""; return true;
                case "opassignlabel": value = Localization.Get(assignOutpostId >= 0 ? "scUiOpAssignCancel" : "scUiOpAssign"); return true;
                case "opupgradelabel":
                    value = o != null && ScOutpostRisk.DamagedNow(o)
                        ? string.Format(Localization.Get("scUiOpRepair"), ScOutpostPerks.Salvaged(ScConfig.OutpostRepairMats))
                        : Localization.Get("scUiOpUpgrade");
                    return true;
                case "opmodelabel": value = o != null ? string.Format(Localization.Get("scUiOpMode"), ScOutpostPerks.ModeLabel(o)) : ""; return true;
                case "opupgradecolor":
                    value = o != null && (ScOutpostRisk.DamagedNow(o) || ScOutpostPerks.CanUpgrade(o) == null) ? "142,208,108,255" : "140,134,124,255";
                    return true;
                case "oplevel": value = o != null ? ScOutpostPerks.LevelText(o) : ""; return true;
                case "opnext": value = o != null ? ScOutpostPerks.NextText(o) : ""; return true;
                case "opperks":
                {
                    string perks = loaded ? ScOutpostPerks.PerkLines() : "";
                    value = perks.Length > 0 ? perks : Localization.Get("scUiPerksNone");
                    return true;
                }
                case "netslots":
                    value = loaded ? string.Format(Localization.Get("scUiNetSlotsFmt"), ScOutposts.HeldCount(), ScOutposts.Slots(), ScConfig.OutpostMax) : "";
                    return true;
                case "netradio": value = Localization.Get(radioOnline ? "scUiNetRadioOn" : "scUiNetRadioOff"); return true;
                case "netradiocolor": value = radioOnline ? "142,208,108,255" : "226,108,86,255"; return true;
                case "netyield": value = loaded ? ScOutposts.YieldText(netYield) : ""; return true;
                case "netcosts":
                {
                    // round ie1: the next rollover's own costs, whole (the Home Status panel reads the same two)
                    int day = ScCommunity.Today + 1;
                    value = loaded ? string.Format(Localization.Get("scUiNetCostsFmt"), ScEconomy.Upkeep(day),
                                                   ScEconomy.Haulage(ScOutposts.ProjectedDelivery(day))) : "";
                    return true;
                }
                case "netstate":
                    value = !loaded || opList.Count == 0 ? Localization.Get("scUiNetNone")
                          : c.OutpostRunDown ? Localization.Get("scUiNetRunDown")
                          : c.OutpostOnFoot ? Localization.Get("scUiNetOnFoot")
                          : Localization.Get("scUiNetOk");
                    return true;
                case "netstatecolor":
                    value = loaded && (c.OutpostRunDown || c.OutpostOnFoot) ? "220,170,70,255" : "142,208,108,255";
                    return true;
                // round RD1: the Lent cars row - the community's cars lent to its supply runs (ScVehicleLend: the host's own list, a
                // client's lent= copy) and, on hover, one line per car (loaded or not, roughly where)
                case "netlent": value = loaded ? ScVehicleLend.RowText() : ""; return true;
                case "netlenttip": value = loaded ? ScVehicleLend.TipText() : ""; return true;
            }
            return false;
        }

        // ---- portraits ----

        private void ApplyPortraits()
        {
            if (rows != null) for (int i = 0; i < rows.Length; i++) rows[i].ApplyPortrait();
            Member sel = Selected;
            Texture2D t = sel != null && selPortrait != null ? ScPortraits.Get(sel) : null;
            // by reference: Unity's == calls a destroyed texture null, and the view would keep drawing it
            if (selPortrait != null && !ReferenceEquals(selPortrait.Texture, t)) selPortrait.Texture = t;
            selHasPortrait = t != null;
        }

        // ---- orders ----
        // Round MP2: Follow / Recall / Call back, Home and Leave are part M's ops (member.follow, member.home, member.leave): the
        // branch on her state that OnFollow held (call back a missing member, turn a traveler round, recall a runner over the radio,
        // recall posted staff, follow) runs on the server, against her state there. What stays here: the labels' routing (a
        // follower's button reads "Home"), Leave's two-press confirm, and where the answer shows.

        private void OnFollow()
        {
            Member m = Selected;
            EntityPlayerLocal p = Player;
            if (m == null || p == null) return;
            // a follower's (or one heading home's) button reads "Home" (followlabel): it sends her home, as it always did
            if (m.Status == MemberStatus.Following || m.Status == MemberStatus.PendingStation) { OnHome(); return; }
            int before = m.Id;
            Member asked = m;
            ScActions.Request("member.follow", r =>
            {
                // a member called back (ScMissing.Restore) returns under a new entity id: the selection follows her - the hint
                // select=<id> (ScActionsMembers.HintSelect), or (the host: the same record, renumbered in place) the record's own id
                int moved = r.HintInt(ScActionsMembers.HintSelect, -1);
                if (moved < 0 && asked.Id != before) moved = asked.Id;
                if (moved >= 0 && selectedId == before) selectedId = moved;
                ShowReply(r, false);
                AfterReply();
            }, m.Id);
        }

        private void OnHome()
        {
            Member m = Selected;
            EntityPlayerLocal p = Player;
            if (m == null || p == null) return;
            string done = string.Format(Localization.Get("scStationed"), m.Name);
            ScActions.Request("member.home", r =>
            {
                ShowReply(r, false, done);
                AfterReply();
            }, m.Id);
        }

        private void OnLeave()
        {
            Member m = Selected;
            if (m == null) return;
            float now = Time.unscaledTime;
            if (now > confirmLeaveUntil)
            {
                confirmLeaveUntil = now + 5f;
                message = Localization.Get("scWinLeaveConfirmHint");
                RefreshBindingsSelfAndChildren();
                return;
            }
            confirmLeaveUntil = 0f;
            // round MP2: the server lets her go (member.leave, an Owner action), its downed check included (round U2: not while
            // she is down)
            int id = m.Id;
            string done = string.Format(Localization.Get("scLeft"), m.Name);
            ScActions.Request("member.leave", r =>
            {
                if (r.Ok)
                {
                    if (selectedId == id) selectedId = -1;
                    runPicking = false;
                }
                ShowReply(r, false, done);
                AfterReply();
            }, id);
        }

        /// <summary>A supply run from the run picker. Round MP2: member.run (the server sends her; a client's run is a hidden run).</summary>
        private void OnRun(Resource kind)
        {
            Member m = Selected;
            EntityPlayerLocal p = Player;
            if (m == null || p == null) return;
            runPicking = false;
            ScActions.Request("member.run", r =>
            {
                ShowReply(r, false);
                AfterReply();
            }, m.Id, (int)kind, -1);
        }

#if SC_V34
        /// <summary>
        /// Round 33c (M33): a mining run from the run picker (ScMining.Send: a tool for the job, a natural spot or a hidden run).
        /// Round MP2: member.run with the job.
        /// </summary>
        private void OnRunJob(RunJob job)
        {
            Member m = Selected;
            EntityPlayerLocal p = Player;
            if (m == null || p == null) return;
            runPicking = false;
            ScActions.Request("member.run", r =>
            {
                ShowReply(r, false);
                AfterReply();
            }, m.Id, -1, (int)job);
        }
#else
        /// <summary>Round 33 review L4: the 3.2 build has no mining runs (ScMining is 3.4 only).</summary>
        private void OnRunJobOff()
        {
            EntityPlayerLocal p = Player;
            runPicking = false;
            message = Localization.Get("scMineOff");
            if (p != null) p.PlayOneShot("ui_denied", true);
            Refresh();
        }
#endif

        // ---- morale parts ----

        /// <summary>The non-zero ScMorale.Compute() terms, split into what helps (largest first) and what hurts (worst first).</summary>
        private void BuildMoraleParts()
        {
            helping.Clear();
            hurting.Clear();
            if (!ScRegistry.Ready) return;             // round MP1: Ready (the server's terms on a client: ScMorale.Compute)
            ScMorale.Parts p = ScMorale.Compute();
            Community c = ScRegistry.Community;
            int members = ScRegistry.Members.Count;
            AddPart(p.Food, Localization.Get("scMoraleFood") + ScMorale.FoodDaysText(p), "ui_game_symbol_fork");   // round MF1: " (4 days left)"
            AddPart(p.Water, Localization.Get("scMoraleWater"), "ui_game_symbol_thirst");
            // round ME1: the Activity part is the round of drinks plus other mods' morale (ScMoraleExtra): two rows
            int extra = Math.Min(Math.Max(0, ScMoraleExtra.Shown()), Math.Max(0, p.Activity));
            AddPart(p.Activity - extra, string.Format(Localization.Get("scMoraleActivityLeft"), ScActivities.TimeLeft()), "ui_game_symbol_beer");
            AddPart(extra, Localization.Get("scMoraleAddons"), "ui_game_symbol_add");
            AddPart(p.Feast, string.Format(Localization.Get("scMoraleFeastLeft"), ScActivities.FeastTimeLeft()), "ui_game_symbol_fork");          // round fd1
            AddPart(p.Rationing, string.Format(Localization.Get("scMoraleRationingLeft"), ScActivities.RationTimeLeft()), "ui_game_symbol_hunger");
            AddPart(p.Meds, Localization.Get("scMoraleMeds"), "ui_game_symbol_medical");
            AddPart(p.Beds, string.Format(Localization.Get("scMoraleBedsCount"), ScEncAllies.TotalBeds(), members), "ui_game_symbol_map_bed");
            AddPart(p.Facilities, Localization.Get("scMoraleFacilities"), "ui_game_symbol_workbench");
            AddPart(p.Lounge, Localization.Get("scMoraleLounge"), "ui_game_symbol_beer");            // round FA1
            AddPart(p.Latrines, Localization.Get("scMoraleLatrines"), "ui_game_symbol_dysentery");
            AddPart(p.Recreation, Localization.Get("scMoraleRecreation"), "ui_game_symbol_trophy");   // round LG1
            AddPart(p.Supplies, Localization.Get("scMoraleSupplies"), "ui_game_symbol_loot_sack");
            AddPart(p.Traits, Localization.Get("scMoraleTraits"), "ui_game_symbol_players");
            AddPart(p.Deaths, Localization.Get("scMoraleDeaths"), "ui_game_symbol_skull");
            AddPart(p.Leadership, Localization.Get("scMoraleLeadership"), "ui_game_symbol_influence");
            AddPart(p.Territory, Localization.Get("scMoraleTerritory"), "ui_game_symbol_map_town");
            AddPart(p.Defence, Localization.Get("scMoraleDefence"), "ui_game_symbol_defense");
            // E6: the allies, an ally's Comfort in Numbers (the benefit by its name), the groups lost lately
            AddPart(p.Allies, string.Format(Localization.Get("scMoraleAlliesCount"), ScEncAllies.AlliedCount()), "ui_game_symbol_allies");
            AddPart(p.Comfort, Localization.Get("scEncBenefit_comfort"), "ui_game_symbol_party");
            AddPart(p.EnclaveLost, Localization.Get("scMoraleEnclaveLost"), "ui_game_symbol_map_fortress");
            // I3: the infestations near home, by how many there are
            AddPart(p.Nests, string.Format(Localization.Get("scMoraleNestsCount"), ScMirror.Active ? ScMirror.Int("nests") : ScInfestations.NearHome().Count), "ui_game_symbol_infection");   // round MP1
            helping.Sort((a, b) => b.Value.CompareTo(a.Value));
            hurting.Sort((a, b) => a.Value.CompareTo(b.Value));
        }

        private void AddPart(int value, string label, string icon)
        {
            if (value == 0) return;
            var part = new Part { Value = value, Label = label, Icon = icon };
            if (value > 0) helping.Add(part); else hurting.Add(part);
        }

        private static bool PartBinding(string name, string prefix, List<Part> parts, ref string value)
        {
            // <prefix><1..4><value|label|icon|visible>
            if (!name.StartsWith(prefix, StringComparison.Ordinal) || name.Length < prefix.Length + 2) return false;
            char d = name[prefix.Length];
            if (d < '1' || d > '0' + MoralePartSlots) return false;
            int i = d - '1';
            string field = name.Substring(prefix.Length + 1);
            bool has = i < parts.Count;
            switch (field)
            {
                case "value": value = has ? (parts[i].Value > 0 ? "+" : "") + parts[i].Value.ToString(CultureInfo.InvariantCulture) : ""; return true;
                case "label": value = has ? parts[i].Label ?? "" : ""; return true;
                case "icon": value = has ? parts[i].Icon : ""; return true;
                case "visible": value = has ? "True" : "False"; return true;
            }
            return false;
        }

        // ---- bindings ----

        public override bool GetBindingValueInternal(ref string _value, string _bindingName)
        {
            Community c = ScRegistry.Community;
            Member sel = Selected;
            if (PlayersBinding(_bindingName, ref _value)) return true;     // round MP7 (part U)
            if (InfluenceBinding(_bindingName, ref _value)) return true;   // round IN4
            if (GuideBinding(_bindingName, ref _value)) return true;       // round gd1
            if (HudMoveBinding(_bindingName, ref _value)) return true;     // round HM1
            if (DepositBinding(_bindingName, ref _value)) return true;     // round PK1
            if (PartBinding(_bindingName, "help", helping, ref _value)) return true;
            if (PartBinding(_bindingName, "hurt", hurting, ref _value)) return true;
            if (TraitBinding(_bindingName, sel, ref _value)) return true;
            if (OutpostBinding(_bindingName, ref _value)) return true;
            if (StaffBinding(_bindingName, OutpostSelected, ref _value)) return true;
            if (FacilityBinding(_bindingName, ref _value)) return true;      // round m1f
            if (EnclaveBinding(_bindingName, ref _value)) return true;       // round en1
            if (WorkBinding(_bindingName, sel, ref _value)) return true;     // C1
            if (SafeBinding(_bindingName, sel, ref _value)) return true;     // round SA1
            switch (_bindingName)
            {
                // ---- the original layout ----
                case "title":
                    _value = string.Format(Localization.Get("scWinTitle"), c.Morale, ScMorale.MoodWord(c.Morale));
                    return true;
                case "subtitle":
                    // round FP1: crops = the food crops grown from a seed; the medicinal ones beside them when there are any
                    _value = string.Format(Localization.Get(c.MedCrops > 0 ? "scWinSubtitleHerbs" : "scWinSubtitle"), ScRegistry.Members.Count, ScConfig.MaxMembers,
                                           ScEncAllies.TotalBeds(), c.Facilities, c.Crops, c.MedCrops)
                             + (c.Hungry ? " - " + Localization.Get("scWinHungry") : "")
                             + (c.Thirsty ? " - " + Localization.Get("scWinThirsty") : "");
                    return true;
                case "bedsline":
                    _value = ScScan.BedLine();
                    return true;
                case "bedscolor":
                    _value = ScScan.BedColor();
                    return true;
                case "stock":
                    _value = string.Format(Localization.Get("scWinStock"), c.Get(Resource.Food), c.Get(Resource.Meds), c.Get(Resource.Ammo), c.Get(Resource.Materials), c.Get(Resource.Fuel),
                                           c.Get(Resource.Water), c.Get(Resource.Luxury));
                    return true;
                case "breakdown":
                    _value = ScRegistry.Ready ? ScMorale.Breakdown() : "";      // round MP1: Ready
                    return true;
                case "listheader":
                    _value = string.Format(Localization.Get("scWinListHeader"), ScRegistry.Members.Count);
                    return true;
                case "pagetext":
                    _value = ScRegistry.Members.Count == 0 ? Localization.Get("scWinNoMembers")
                           : list.Count == 0 ? Localization.Get("scWinNoMatches")
                           : string.Format(Localization.Get("scWinPage"), page + 1, PageCount());
                    return true;
                case "pagevisible":
                    _value = (PageCount() > 1).ToString();
                    return true;
                case "prevlabel": _value = Localization.Get("scWinPrev"); return true;
                case "storagelabel": _value = Localization.Get("scWinStorage"); return true;
                case "nextlabel": _value = Localization.Get("scWinNext"); return true;
                case "message": _value = message ?? ""; return true;
                case "ledgerheader": _value = Localization.Get("scWinLedger"); return true;
                case "ledger":
                {
                    var sb = new StringBuilder();
                    for (int i = 0; i < c.Ledger.Count && i < 4; i++) { if (i > 0) sb.Append('\n'); sb.Append(c.Ledger[i]); }
                    _value = sb.ToString();
                    return true;
                }

                // ---- header and resources ----
                case "communityname": _value = communityName ?? ""; return true;
                case "resfood": _value = Num(c.Get(Resource.Food)); return true;
                case "resmeds": _value = Num(c.Get(Resource.Meds)); return true;
                case "resmats": _value = Num(c.Get(Resource.Materials)); return true;
                case "resammo": _value = Num(c.Get(Resource.Ammo)); return true;
                case "resfuel": _value = Num(c.Get(Resource.Fuel)); return true;
                case "reswater": _value = Num(c.Get(Resource.Water)); return true;
                case "resluxury": _value = Num(c.Get(Resource.Luxury)); return true;
                case "fooddays": _value = DaysLeft(c, Resource.Food, ScEconomy.FoodEaten()); return true;     // round fd2: with income
                case "waterdays": _value = DaysLeft(c, Resource.Water, ScEconomy.WaterDrunk()); return true;

                // ---- member list ----
                case "membercount": _value = Num(ScRegistry.Members.Count); return true;
                case "showingtext":
                    _value = (assignOutpostId >= 0 || assignWatch != Vector3i.zero || FacilityPicking) && !string.IsNullOrEmpty(message) ? message
                           : assignWatch != Vector3i.zero ? string.Format(Localization.Get("scUiWatchPick"), ScWatch.Label(assignWatch))
                           : string.Format(Localization.Get("scWinShowing"), ShownOnPage(), list.Count);
                    return true;
                case "filterlabel": _value = Localization.Get(FilterKeys[(int)filter]); return true;

                // ---- selected survivor ----
                case "selvisible": _value = (sel != null).ToString(); return true;
                case "selname":
                    _value = sel != null ? sel.Name : Localization.Get("scWinNoSelection");
                    return true;
                case "selrole": _value = sel != null ? RoleText(sel) : ""; return true;
                case "selroleicon": _value = sel != null ? RoleIcon(sel) : ""; return true;
                case "selstatus": _value = sel != null ? StatusText(sel, false) : ""; return true;
                case "selhealth":
                case "selhealthmax":
                case "selhealthfill":
                    _value = Health(sel, _bindingName);
                    return true;
                // NPCs have no stamina stat (only PlayerEntityStats creates one): the row stays hidden
                case "selstamina": _value = ""; return true;
                case "selstaminamax": _value = ""; return true;
                case "selstaminafill": _value = "0"; return true;
                case "selstaminavisible": _value = "False"; return true;
                case "selmoodvalue": _value = sel != null ? Num(sel.Mood) : ""; return true;
                case "selmoodfill": _value = sel != null ? Fill(sel.Mood / 100f) : "0"; return true;
#if SC_V34
                // round U4: her Bond beside the mood word ("Steady - Bond +4"), when she has one
                // round m1f (BD1): and a long watch's tiredness or a night person's night watch
                case "selmoodword": _value = sel != null ? BandWord(sel.Mood) + BondSuffix(sel) + ScWatchFatigue.Suffix(sel) : ""; return true;
#else
                case "selmoodword": _value = sel != null ? BandWord(sel.Mood) : ""; return true;
#endif
                // R32b (U32): the mood bar's fill by the band of the word under it (AshfallUI's art / vanilla's tint)
                case "selmoodfillsprite": _value = BandFillSprite(sel != null ? sel.Mood : 100); return true;
                case "selmoodcolor": _value = BandColor(sel != null ? sel.Mood : 100); return true;
                case "skcardio": _value = SkillText(sel, Skill.Cardio); return true;
                case "skwits": _value = SkillText(sel, Skill.Wits); return true;
                case "skfighting": _value = SkillText(sel, Skill.Fighting); return true;
                case "skshooting": _value = SkillText(sel, Skill.Shooting); return true;
                case "skcardiofill": _value = SkillFillText(sel, Skill.Cardio); return true;
                case "skwitsfill": _value = SkillFillText(sel, Skill.Wits); return true;
                case "skfightingfill": _value = SkillFillText(sel, Skill.Fighting); return true;
                case "skshootingfill": _value = SkillFillText(sel, Skill.Shooting); return true;
                case "skspecname": _value = sel != null ? Localization.Get(ScNames.LocKey(sel.Specialty)) : ""; return true;
                case "skspecicon": _value = sel != null ? SpecIcon(sel.Specialty) : ""; return true;
                case "skspec": _value = sel != null && sel.Specialty != Specialty.None ? StarsText(sel.SpecLevel) : ""; return true;
                case "skspecfill": _value = sel != null && sel.Specialty != Specialty.None ? Fill(SkillFill(sel.SpecLevel, sel.SpecXp)) : "0"; return true;
                case "skspecvisible": _value = (sel != null && sel.Specialty != Specialty.None).ToString(); return true;
                // round m1t (T2): what her life skill does, the specialty row's tooltip ("(coming later)" for a part that waits)
                case "skspecdesc": _value = sel != null ? ScLifeSkills.Describe(sel.Specialty) : ""; return true;
                case "selhasportrait": _value = selHasPortrait ? "True" : "False"; return true;
                case "selnoportrait": _value = selHasPortrait ? "False" : "True"; return true;

                // the original layout's detail panel
                case "selclass":
                    _value = sel != null ? sel.Class + " - " + ScMorale.StatusText(sel) : "";
                    return true;
                case "selmood":
                    _value = sel != null ? string.Format(Localization.Get("scWinMood"), sel.Mood, ScMorale.MoodWord(sel.Mood)) : "";
#if SC_V34
                    if (sel != null) _value += BondSuffix(sel);   // round U4
#endif
                    if (sel != null) _value += ScWatchFatigue.Suffix(sel);   // round m1f (BD1)
                    return true;
                case "selskills":
                    _value = sel != null ? SkillLines(sel) : Localization.Get("scWinSelectHint");
                    return true;
                case "selspec":
                    _value = sel != null ? string.Format(Localization.Get("scWinSpec"), Localization.Get(ScNames.LocKey(sel.Specialty)), sel.SpecLevel) : "";
                    return true;
                case "seltraits":
                    _value = sel != null ? string.Format(Localization.Get("scWinTraits"), TraitText(sel)) : "";
                    return true;
                case "selflags":
                    _value = sel != null ? DetailLine(sel, c) : "";
                    return true;
                case "selflagscolor":
                    // round fx2: gold for a journey or run line alone, the warning red once a flag is in it
                    _value = sel != null && DetailFlags(sel, c, RunLine(sel)).Length == 0 ? "206,178,120,255" : "255,140,120,255";
                    return true;
                case "selrun":
                    _value = sel == null ? "" : sel.Status == MemberStatus.Transit ? ScGarrison.TransitLine(sel) : ScRuns.StatusLine(sel);   // round op1
                    return true;

                // ---- orders ----
                case "runheader":
                    _value = string.Format(Localization.Get("scWinRunHeader"), ScRuns.Runners(), ScConfig.MaxRunners);
                    return true;
                case "runvisible":
                    _value = CanSendSelected(sel).ToString();
                    return true;
                case "runpicking":
                    _value = (runPicking && CanSendSelected(sel)).ToString();
                    return true;
                case "runlabel":
                    _value = Localization.Get(runPicking ? "scWinRunCancel" : "scWinRunSend");
                    return true;
                case "buttonsvisible":
                    _value = (sel != null).ToString();
                    return true;
                case "followlabel":
                    _value = ScMissing.IsMissing(sel) ? Localization.Get("scWinCallBack")
                           : ScRunners.IsPhysical(sel) ? Localization.Get("scWinRecall")
                           : sel != null && (sel.Status == MemberStatus.Garrison || sel.Status == MemberStatus.Transit) ? Localization.Get("scWinRecall")   // round op1
                           : sel != null && (sel.Status == MemberStatus.Following || sel.Status == MemberStatus.PendingStation)
                        ? Localization.Get("scWinHome") : Localization.Get("scWinFollow");
                    return true;
                case "followcolor":
                    // greyed: a runner that can't be called back, one still on the way (E12)
                    _value = sel != null && ((sel.Status == MemberStatus.OnRun
                             && !(ScRunners.IsPhysical(sel) && (sel.RunLeg == RunLeg.Outbound || (sel.RunLeg == RunLeg.AtSite && !ScRunners.Pinned(sel)))))
                             || sel.Status == MemberStatus.Arriving || RecallNeedsRadio(sel)
                             || (sel.Status == MemberStatus.Transit && !ScGarrison.HeadingOut(sel))       // round op1: walking home already
#if SC_V34
                             || (sel.Status == MemberStatus.Resident && ScTraining.Busy(sel))              // round AS1: training (Follow refuses)
#endif
                             )
                        ? "70,70,70,255" : "50,80,120,255";
                    return true;
                case "homevisible":
                    _value = (sel != null && (sel.Status == MemberStatus.Following || sel.Status == MemberStatus.PendingStation)).ToString();
                    return true;
                case "homelabel": _value = Localization.Get("scWinHome"); return true;
                case "leavelabel":
                    _value = Time.unscaledTime <= confirmLeaveUntil ? Localization.Get("scWinLeaveConfirm") : Localization.Get("scWinLeave");
                    return true;
                case "leavecolor":
                    _value = Time.unscaledTime <= confirmLeaveUntil ? "150,50,50,255" : "90,40,40,255";
                    return true;

                // ---- community morale ----
                case "morale": _value = Num(c.Morale); return true;
                case "moralefill": _value = Fill(c.Morale / 100f); return true;
                case "moraleword": _value = BandWord(c.Morale).ToUpper(CultureInfo.CurrentCulture); return true;
                case "moralewordcolor": _value = BandColor(c.Morale); return true;
                case "moralefillsprite": _value = BandFillSprite(c.Morale); return true;   // R32b: the bar's fill by band
                case "bedscallvisible":
                    _value = (BedsShort() > 0).ToString();
                    return true;
                case "bedscalltitle":
                {
                    int n = BedsShort();
                    _value = n <= 0 ? "" : n == 1 ? Localization.Get("scBedsCallOne") : string.Format(Localization.Get("scBedsCallMany"), n);
                    return true;
                }
                case "bedscallhint":
                    _value = BedsShort() > 0 ? Localization.Get("scBedsCallHint") : "";
                    return true;

                default:
                    return base.GetBindingValueInternal(ref _value, _bindingName);
            }
        }

        private static bool CanSendSelected(Member sel)
        {
            if (sel == null) return false;
            string why;
            return ScRuns.CanSend(sel, ScCommunity.FindNpc(sel.Id), out why);
        }

        private static bool TraitBinding(string name, Member sel, ref string value)
        {
            // trait<1..3><name|desc|icon|visible>
            if (!name.StartsWith("trait", StringComparison.Ordinal) || name.Length < 7) return false;
            char d = name[5];
            if (d < '1' || d > '0' + TraitSlots) return false;
            int i = d - '1';
            string field = name.Substring(6);
            string trait = sel != null ? ScTraits.ShownAt(sel, i) : null;     // round H1: a concealed hidden trait is never shown
            switch (field)
            {
                case "name": value = trait != null ? ScTraits.Display(trait) : ""; return true;
                case "desc": value = trait != null ? ScTraits.Describe(trait) : ""; return true;
                case "icon": value = trait != null ? TraitIcon(trait) : ""; return true;
                case "visible": value = trait != null ? "True" : "False"; return true;
            }
            return false;
        }

        private static int BedsShort()
        {
            if (!ScRegistry.Ready) return 0;           // round MP1: Ready
            int m = ScRegistry.Members.Count;
            return m == 0 ? 0 : Math.Max(0, m - ScEncAllies.TotalBeds());      // E6: an ally's Overflow Barracks counts
        }

        /// <summary>
        /// "4 days remaining" under the food and the water. Round fd2 (the user): what comes in counts - the outposts'
        /// deliveries, the allies' bundles, the garden (food), the wells and dew collectors (water): dayGain, from
        /// ScEconomy.DailyFlow - against an ordinary day's use (FoodEaten / WaterDrunk, never tonight's rationing, a one-day
        /// cut). Using no more than comes in: "+N a day spare" / "Covered by what comes in"; nobody to feed: "+N a day coming
        /// in" or nothing. Round MF1: the morale Food term counts the same days (ScEconomy.FoodDaysLeft), and the food's gain is
        /// an ordinary day's (ScEconomy.OrdinaryFoodGain: a Boost Yields night is left out; the strip's net stays tonight's).
        /// </summary>
        private string DaysLeft(Community c, Resource r, int use)
        {
            if (!ScRegistry.Ready) return "";          // round MP1: Ready
            int gain = r == Resource.Food ? ScEconomy.OrdinaryFoodGain(dayGain[(int)r]) : Math.Max(0, dayGain[(int)r]);
            use = Math.Max(0, use);
            if (use == 0) return gain > 0 ? string.Format(Localization.Get("scWinComingIn"), gain) : "";
            if (gain >= use)
                return gain > use ? string.Format(Localization.Get("scWinSpare"), gain - use) : Localization.Get("scWinCovered");
            int stock = c.Get(r);
            if (stock <= 0) return Localization.Get(r == Resource.Water ? "scWinWaterNone" : "scWinFoodNone");
            int days = ScEconomy.DaysOf(stock, use - gain);
            if (days <= 0) return Localization.Get("scWinFoodUnderDay");
            if (days == 1) return Localization.Get("scWinFoodOneDay");
            return string.Format(Localization.Get("scWinFoodDays"), days);
        }

        private static string Health(Member sel, string which)
        {
            if (sel != null && ScMirror.Active)
            {
                // round MP1: the server's body (a client has hers only within 80 m): "hp.<id>=health,max,fill", none while unloaded
                string[] f = ScMirror.Str("hp." + sel.Id.ToString(CultureInfo.InvariantCulture)).Split(',');
                bool known = f.Length == 3;
                switch (which)
                {
                    case "selhealth": return known ? f[0] : "-";
                    case "selhealthmax": return known ? f[1] : "-";
                    default:
                        float fill;
                        return known && float.TryParse(f[2], NumberStyles.Float, CultureInfo.InvariantCulture, out fill) ? Fill(fill) : "0";
                }
            }
            EntityAlive npc = sel != null ? ScCommunity.FindNpc(sel.Id) : null;
            bool live = npc != null && !npc.IsDead() && npc.Stats != null && npc.Stats.Health != null;
            switch (which)
            {
                case "selhealth": return live ? Num(npc.Health) : "-";
                case "selhealthmax": return live ? Num(npc.GetMaxHealth()) : "-";
                default: return live ? Fill(npc.Stats.Health.ValuePercentUI) : "0";
            }
        }

        private string CommunityName()
        {
            try
            {
                Community c = ScRegistry.Community;
                if (!c.HasHome) return "";
                PrefabInstance pi = ScSecurity.PoiAt(c.Home);
                return pi != null ? ScSecurity.DisplayName(pi) ?? "" : "";
            }
            catch (Exception e)
            {
                ScLog.Once("community-name", e);
                return "";
            }
        }

        // ---- shared text (rows use these too) ----

        public static string Num(int v) { return v.ToString(CultureInfo.InvariantCulture); }

        public static string Fill(float f) { return Mathf.Clamp01(f).ToString("0.###", CultureInfo.InvariantCulture); }

        private static string StarsText(int level) { return Math.Max(1, Math.Min(Member.MaxStars, level)) + " / " + Member.MaxStars; }

        private static string SkillText(Member m, Skill s) { return m != null ? StarsText(m.Stars(s)) : ""; }

        private static string SkillFillText(Member m, Skill s)
        {
            if (m == null) return "0";
            SkillState st = m.Skill(s);
            return Fill(SkillFill(st.Level, st.Xp, s));
        }

        /// <summary>(Level - 1 + progress to the next star) / (MaxStars - 1): XP is cumulative against ScSkills' thresholds.</summary>
        public static float SkillFill(int level, int xp)
        {
            return SkillFill(level, xp, null);
        }

        /// <summary>The same for a core skill (round fx1: Shooting's thresholds are ShootingXpMult times the table); null = a specialty.</summary>
        public static float SkillFill(int level, int xp, Skill? skill)
        {
            level = Math.Max(1, Math.Min(Member.MaxStars, level));
            if (level >= Member.MaxStars) return 1f;
            int lo = skill.HasValue ? ScSkills.NeededFor(skill.Value, level) : ScSkills.NeededFor(level);
            int hi = skill.HasValue ? ScSkills.NeededFor(skill.Value, level + 1) : ScSkills.NeededFor(level + 1);
            float frac = hi > lo ? Mathf.Clamp01((xp - lo) / (float)(hi - lo)) : 0f;
            return Mathf.Clamp01((level - 1 + frac) / (Member.MaxStars - 1));
        }

        /// <summary>A role noun from the specialty: Medic, Cook ... ("Survivor" without one).</summary>
        public static string RoleText(Member m) { return m != null ? Localization.Get("scRole" + m.Specialty) : ""; }

        public static string RoleIcon(Member m) { return m != null ? SpecIcon(m.Specialty) : ""; }

        public static string SpecIcon(Specialty s)
        {
            switch (s)
            {
                case Specialty.Medicine: return "ui_game_symbol_medical";
                case Specialty.Cooking: return "ui_game_symbol_cookware";
                case Specialty.Mechanics: return "ui_game_symbol_wrench";
                case Specialty.Gardening: return "ui_game_symbol_crops";
                case Specialty.Chemistry: return "ui_game_symbol_chemistry";
                case Specialty.Craftsmanship: return "ui_game_symbol_hammer";
                // round m1t (T2): the seven new life skills, each a vanilla 3.4 UIAtlas glyph none of the others uses
                case Specialty.Construction: return "ui_game_symbol_ibeam";
                case Specialty.Logistics: return "ui_game_symbol_bundle";
                case Specialty.Bartering: return "ui_game_symbol_barter";
                case Specialty.Recon: return "ui_game_symbol_map";
                case Specialty.Fitness: return "ui_game_symbol_muscle";
                case Specialty.FirearmsInstructor: return "ui_game_symbol_marksmanship";
                case Specialty.Entertainment: return "ui_game_symbol_mic";
                default: return "ui_game_symbol_player";
            }
        }

        private static readonly Dictionary<string, string> traitIcons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "EatsLikeABird", "ui_game_symbol_feather" }, { "BottomlessStomach", "ui_game_symbol_hunger" }, { "Optimist", "ui_game_symbol_star" },
            { "Pessimist", "ui_game_symbol_critical" }, { "Loner", "ui_game_symbol_player" }, { "PeoplePerson", "ui_game_symbol_players" },
            { "Veteran", "ui_game_symbol_hard_target" }, { "Sharpshooter", "ui_game_symbol_long_shot" }, { "MarathonRunner", "ui_game_symbol_cardio" },
            { "QuickStudy", "ui_game_symbol_bookworm" }, { "Cowardly", "ui_game_symbol_run" }, { "Hardy", "ui_game_symbol_fortitude_mastery" },
            { "MedicTraining", "ui_game_symbol_medical" }, { "Homesteader", "ui_game_symbol_map_cabin" }, { "Tinkerer", "ui_game_symbol_tool" },
            { "Hoarder", "ui_game_symbol_backpack" }, { "Cheerful", "ui_game_symbol_trophy" }, { "Insomniac", "ui_game_symbol_clock" },
            // round m1t (T1): the twelve new traits' own glyphs (style A, flat white; UIAtlases/UIAtlas/scui_trait_*.png)
            { "NightOwl", "scui_trait_nightowl" }, { "LightSleeper", "scui_trait_lightsleeper" }, { "Scavenger", "scui_trait_scavenger" },
            { "Haggler", "scui_trait_haggler" }, { "FastHealer", "scui_trait_fasthealer" }, { "IronStomach", "scui_trait_ironstomach" },
            { "Bookworm", "scui_trait_bookworm" }, { "GunNut", "scui_trait_gunnut" }, { "Brawler", "scui_trait_brawler" },
            { "Squeamish", "scui_trait_squeamish" }, { "Clumsy", "scui_trait_clumsy" }, { "SteadyHands", "scui_trait_steadyhands" },
            // round H1: the hidden traits, shown once revealed (vanilla glyphs, as round m1t's first pick)
            { "Kleptomaniac", "ui_game_symbol_loot_sack" }, { "Alcoholic", "ui_game_symbol_drunk" },
            // round H2
            { "AngerIssues", "ui_game_symbol_explosion" }, { "Stubborn", "ui_game_symbol_lock" }, { "FormerMedic", "ui_game_symbol_healing_factor" },
            { "CrackShot", "ui_game_symbol_head_shot" }, { "Survivalist", "ui_game_symbol_campfire" },
        };

        public static string TraitIcon(string trait)
        {
            string s;
            return !string.IsNullOrEmpty(trait) && traitIcons.TryGetValue(trait, out s) ? s : "ui_game_symbol_perk";   // the trait buffs' own icon
        }

        /// <summary>
        /// "At base", "Following", "Following (holding)", "Heading home", "Supply run - back day 14" (row: "Supply run - day 14"),
        /// "On the way from The Holdouts" (row: "On the way"; E12), "+ Injured".
        /// </summary>
        public static string StatusText(Member m, bool brief)
        {
            if (m == null) return "";
#if SC_V34
            string down = ScDowned.StatusText(m, brief);     // round U2 (D6): "Down - 42 s" while she is down (and who is coming)
            if (down != null) return down;
#endif
            string s;
            switch (m.Status)
            {
                case MemberStatus.Arriving: s = ScEncJoin.StatusText(m, brief); break;     // E12: a whole enclave's, still on the way
                case MemberStatus.Following: s = Localization.Get("scStFollowing"); break;
                case MemberStatus.PendingStation: s = Localization.Get("scStHeadingHome"); break;
                case MemberStatus.OnRun: s = ScRuns.ShortStatus(m, brief); break;
                case MemberStatus.Garrison: s = ScGarrison.StatusText(m, brief); break;
                case MemberStatus.Transit: s = ScGarrison.StatusText(m, brief); break;              // round op1: "On the way to X"
                case MemberStatus.Resident when ScMissing.IsMissing(m): s = Localization.Get("scStMissing"); break;
                case MemberStatus.Resident when ScWatch.OnWatch(m): s = ScWatch.StatusText(m, brief); break;   // base defence D3
#if SC_V34
                // round SA1: the order
                case MemberStatus.Resident when ScSafeArea.Holds(m): s = Localization.Get("scStSafeArea"); break;
                case MemberStatus.Resident when ScTraining.Busy(m): s = ScTraining.StatusText(m, brief); break;   // round AS1: a gym session or the range
#endif
                default: s = Localization.Get("scStAtBase"); break;
            }
            // a follower holding a voice / order-wheel order: "Following (holding)", "Heading home (guarding)" (ScOrders)
            string held = ScOrders.StateWord(m);
            if (held.Length > 0) s += " (" + held + ")";
            if (m.Injured) s += " + " + Localization.Get("scStInjured");
#if SC_V34
            // round FA2a: "+ Sick (2 days)", "+ Drying out (day 2 of 5)"
            string sickText = ScSickness.StatusText(m);
            if (sickText.Length > 0) s += " + " + sickText;
            if (ScInfirmary.DryingOut(m)) s += " + " + string.Format(Localization.Get("scStDryOut"), ScInfirmary.DayShown(m.DryOut, ScConfig.DryOutDays), ScConfig.DryOutDays);   // review fix 4: clamped
#endif
#if SC_V34
            // round nc1 (D3): after a revive, 0-XNPCCore's re-down window - going down again while it runs is a real death
            string fragile = ScDowned.FragileText(m, brief);
            if (fragile != null) s += " + " + fragile;
#endif
            return s;
        }

        /// <summary>Community morale / a survivor's mood as a word: Thriving, Steady, Uneasy, Breaking.</summary>
#if SC_V34
        /// <summary>Round U4: " - Bond +4" after her mood word, "" at 0 (ScBond.Term).</summary>
        private static string BondSuffix(Member m)
        {
            string t = ScBond.Term(m);
            return (t.Length > 0 ? " - " + t : "") + ScHidden.MoodSuffix(m);     // round H1: her timed terms (" - Withdrawal -10")
        }
#endif

        public static string BandWord(int v)
        {
            if (v >= ScConfig.HighMoraleThreshold) return Localization.Get("scBandThriving");
            // round vo10: the bands are ScMorale.Band's, shared with the low-morale voice lines (the same thresholds as before)
            int band = ScMorale.Band(v);
            if (band == ScMorale.BandSteady) return Localization.Get("scBandSteady");
            if (band == ScMorale.BandUneasy) return Localization.Get("scBandUneasy");
            return Localization.Get("scBandBreaking");
        }

        public static string BandColor(int v)
        {
            int band = ScMorale.Band(v);       // round vo10: ScMorale.Band
            if (band == ScMorale.BandSteady) return "120,180,90,255";
            if (band == ScMorale.BandUneasy) return "220,170,70,255";
            return "210,80,70,255";
        }

        /// <summary>
        /// R32b (U32, the user: "the morale bar should change from green to yellow/red"): a morale bar's fill in AshfallUI's
        /// look, on BandColor's bands so it agrees with the word beside it - green from 50 (Steady, Thriving), amber from
        /// LowMoraleThreshold (Uneasy), red below it (Breaking). The three are SC's own scui_fill_* names, which AshfallUI
        /// ships its art under; the vanilla look tints a flat fill with BandColor instead ({moralewordcolor} / {selmoodcolor}).
        /// </summary>
        public static string BandFillSprite(int v)
        {
            int band = ScMorale.Band(v);       // round vo10: ScMorale.Band
            if (band == ScMorale.BandSteady) return "scui_fill_good";
            if (band == ScMorale.BandUneasy) return "scui_fill_skill";
            return "scui_fill_health";
        }

        private static string SkillLines(Member m)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < Member.SkillCount; i++)
            {
                if (i > 0) sb.Append('\n');
                Skill s = (Skill)i;
                sb.Append(Localization.Get(ScNames.LocKey(s))).Append(' ').Append(m.Stars(s)).Append(" / ").Append(Member.MaxStars);
            }
            return sb.ToString();
        }

        private static string TraitText(Member m)
        {
            // round H1: the traits shown (a concealed hidden trait is never named)
            List<string> shown = ScTraits.Shown(m);
            if (shown.Count == 0) return "-";
            var sb = new StringBuilder();
            for (int i = 0; i < shown.Count; i++) { if (i > 0) sb.Append(", "); sb.Append(ScTraits.Display(shown[i])); }
            return sb.ToString();
        }

        /// <summary>
        /// The member detail's line under the mood word. Round fx2 (2026-11-20, found in Claude's self-test): the journey or run
        /// line ("On the way to X - about 1 h, 312 m from home", "Walking home from X - ...", a supply run's) was built for the
        /// selrun binding, which no label in either layout ever used, so the detail only said "On the way to X". It leads this
        /// line now, followed by the warning flags; the label shrinks the text to its two lines.
        /// </summary>
        private static string DetailLine(Member m, Community c)
        {
            string run = RunLine(m);
            string flags = DetailFlags(m, c, run);
            if (run.Length == 0) return flags;
            return flags.Length > 0 ? run + " - " + flags : run;
        }

        /// <summary>A traveler's or runner's line, "" for anyone else.</summary>
        private static string RunLine(Member m)
        {
            return (m.Status == MemberStatus.Transit ? ScGarrison.TransitLine(m) : ScRuns.StatusLine(m)) ?? "";
        }

        /// <summary>
        /// The warning flags after the run line (the review's N6): without "Injured" when a run line leads - the header already
        /// says "+ Injured" and a hurt walker's line says hurt, so it read "Walking home hurt from X - ... - Injured".
        /// </summary>
        private static string DetailFlags(Member m, Community c, string run)
        {
            return Flags(m, c, run.Length == 0);
        }

        private static string Flags(Member m, Community c, bool withInjured)
        {
            var sb = new StringBuilder();
            if (withInjured && m.Injured) sb.Append(Localization.Get("scWinInjured"));
#if SC_V34
            if (ScSickness.IsSick(m)) { if (sb.Length > 0) sb.Append(", "); sb.Append(ScSickness.StatusText(m)); }   // round FA2a
#endif
            if (c.Hungry) { if (sb.Length > 0) sb.Append(", "); sb.Append(Localization.Get("scWinHungry")); }
            if (c.Thirsty) { if (sb.Length > 0) sb.Append(", "); sb.Append(Localization.Get("scWinThirsty")); }
            if (c.ThreatMemberId == m.Id) { if (sb.Length > 0) sb.Append(", "); sb.Append(Localization.Get("scWinThreat")); }
            return sb.ToString();
        }

        /// <summary>One row's short text and background (the original layout).</summary>
        public static string RowLine(Member m)
        {
            if (m == null) return "";
            return ScMorale.StatusText(m) + " - " + string.Format(Localization.Get("scWinMood"), m.Mood, ScMorale.MoodWord(m.Mood))
                   + (m.Injured ? " - " + Localization.Get("scWinInjured") : "")
#if SC_V34
                   + (ScSickness.IsSick(m) ? " - " + ScSickness.StatusText(m) : "")     // round FA2a: "Sick (2 days)"
#endif
                   + (m.Status == MemberStatus.OnRun ? " - " + ScRuns.StatusLine(m) : "")
                   + (m.Status == MemberStatus.Transit ? " - " + ScGarrison.TransitLine(m) : "");   // round op1
        }

        public static string RowSkills(Member m)
        {
            if (m == null) return "";
            return "C" + m.Stars(Skill.Cardio) + " W" + m.Stars(Skill.Wits) + " F" + m.Stars(Skill.Fighting) + " S" + m.Stars(Skill.Shooting)
                   + " - " + Localization.Get(ScNames.LocKey(m.Specialty)) + " " + m.SpecLevel;
        }

        public static string RowColor(Member m, bool selected)
        {
            if (m == null) return "0,0,0,0";
            if (m.Injured) return selected ? "190,110,110,255" : "140,80,80,255";
#if SC_V34
            if (ScSickness.IsSick(m)) return selected ? "190,110,110,255" : "140,80,80,255";   // round FA2a: the sick like the injured
#endif
            switch (m.Status)
            {
                case MemberStatus.Following:
                case MemberStatus.PendingStation: return selected ? "110,150,200,255" : "80,110,150,255";
                case MemberStatus.OnRun: return selected ? "150,150,150,255" : "100,100,100,255";
                case MemberStatus.Garrison:
                case MemberStatus.Transit: return selected ? "180,150,100,255" : "130,105,70,255";     // round op1: on the road, as posted
                case MemberStatus.Arriving: return selected ? "160,150,120,255" : "115,105,80,255";     // E12: on the way
                default: return selected ? "120,180,120,255" : "85,130,85,255";
            }
        }
    }

    /// <summary>
    /// One survivor row. Click selects; the detail panel and its buttons do the work. Every row binding is
    /// answered here even with no member (so it binds to the row, not the window), and hover is tracked for the
    /// newer layout's highlight. An optional texture named rowPortrait shows the member's portrait.
    /// </summary>
    [Preserve]
    public class XUiC_ScMemberRow : XUiController
    {
        private XUiC_ScCommunity owner;
        private Member data;
        private bool hovered;
        private XUiV_Texture portrait;
        private bool hasPortrait;

        public void Bind(XUiC_ScCommunity _owner) { owner = _owner; }

        public override void Init()
        {
            base.Init();
            if (owner == null) owner = GetParentByType<XUiC_ScCommunity>();
            XUiController pc = GetChildById("rowPortrait");
            portrait = pc != null ? pc.ViewComponent as XUiV_Texture : null;
        }

        public void SetData(Member m)
        {
            data = m;
            ApplyPortrait();
            IsDirty = true;
            RefreshBindings();
        }

        public bool HasPortraitView { get { return portrait != null; } }

        public void ApplyPortrait()
        {
            Texture2D t = data != null && portrait != null ? ScPortraits.Get(data) : null;
            // by reference: Unity's == calls a destroyed texture null, and the view would keep drawing it
            if (portrait != null && !ReferenceEquals(portrait.Texture, t)) portrait.Texture = t;
            hasPortrait = t != null;
        }

        public void ClearPortrait()
        {
            if (portrait != null) portrait.Texture = null;
            hasPortrait = false;
        }

        public override void Pressed(int _mouseButton)
        {
            base.Pressed(_mouseButton);
            if (_mouseButton != -1 || data == null) return;   // NGUI: -1 = left button
            if (owner == null) owner = GetParentByType<XUiC_ScCommunity>();
            if (owner != null) owner.Select(data);
        }

        public override void OnHovered(bool _isOver)
        {
            base.OnHovered(_isOver);
            if (hovered == _isOver) return;
            hovered = _isOver;
            RefreshBindings();
        }

        public override bool GetBindingValueInternal(ref string _value, string _bindingName)
        {
            switch (_bindingName)
            {
                case "rowvisible": _value = (data != null).ToString(); return true;
                case "rowname": _value = data != null ? data.Name : ""; return true;
                case "rowline": _value = XUiC_ScCommunity.RowLine(data); return true;
                case "rowskills": _value = XUiC_ScCommunity.RowSkills(data); return true;
                case "rowcolor": _value = XUiC_ScCommunity.RowColor(data, owner != null && owner.IsSelected(data)); return true;
                case "rowrole": _value = XUiC_ScCommunity.RoleText(data); return true;
                case "rowroleicon": _value = XUiC_ScCommunity.RoleIcon(data); return true;
                case "rowstatus": _value = XUiC_ScCommunity.StatusText(data, true); return true;
                case "rowinjured": _value = (data != null && data.Injured).ToString(); return true;
                case "rowselected": _value = (data != null && owner != null && owner.IsSelected(data)).ToString(); return true;
                case "rowhovered": _value = (data != null && hovered).ToString(); return true;
                case "rowhasportrait": _value = hasPortrait ? "True" : "False"; return true;
                case "rownoportrait": _value = hasPortrait ? "False" : "True"; return true;
                default: return base.GetBindingValueInternal(ref _value, _bindingName);
            }
        }
    }

    /// <summary>
    /// One outpost row on the Outposts tab: click selects it for the detail panel. Every binding is answered
    /// here even without an outpost, so it binds to the row and not the window.
    /// </summary>
    [Preserve]
    public class XUiC_ScOutpostRow : XUiController
    {
        private XUiC_ScCommunity owner;
        private Outpost data;
        private bool hovered;

        public void Bind(XUiC_ScCommunity _owner) { owner = _owner; }

        public override void Init()
        {
            base.Init();
            if (owner == null) owner = GetParentByType<XUiC_ScCommunity>();
        }

        public void SetData(Outpost o)
        {
            data = o;
            IsDirty = true;
            RefreshBindings();
        }

        public override void Pressed(int _mouseButton)
        {
            base.Pressed(_mouseButton);
            if (_mouseButton != -1 || data == null) return;   // NGUI: -1 = left button
            if (owner == null) owner = GetParentByType<XUiC_ScCommunity>();
            if (owner != null) owner.SelectOutpost(data);
        }

        public override void OnHovered(bool _isOver)
        {
            base.OnHovered(_isOver);
            if (hovered == _isOver) return;
            hovered = _isOver;
            RefreshBindings();
        }

        public override bool GetBindingValueInternal(ref string _value, string _bindingName)
        {
            switch (_bindingName)
            {
                case "oprowvisible": _value = (data != null).ToString(); return true;
                case "oprowname": _value = data != null ? data.Name : ""; return true;
                case "oprowicon": _value = XUiC_ScCommunity.OutpostIcon(data); return true;
                case "oprowtype":
                    _value = data != null ? string.Format(Localization.Get("scUiOpRowType"), ScOutposts.TypeLabel(data), data.Tier) : "";
                    return true;
                case "oprowstatus": _value = XUiC_ScCommunity.OutpostRowStatus(data); return true;
                case "oprowstatuscolor": _value = XUiC_ScCommunity.OutpostStateColor(data); return true;
                case "oprowselected": _value = (data != null && owner != null && owner.IsOutpostSelected(data)).ToString(); return true;
                case "oprowhovered": _value = (data != null && hovered).ToString(); return true;
                default: return base.GetBindingValueInternal(ref _value, _bindingName);
            }
        }
    }
}
