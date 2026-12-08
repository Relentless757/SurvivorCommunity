using System;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round UW1 (2026-12-08, the user's request): the mouse wheel turns the pages of the community window's lists - the Members
    /// tab's member list, the ENCLAVES tab's list, the no-community page's enclave list and the guide's topic list. Wheel up
    /// (NGUI's delta above 0, the wheel rolled away from you) is the previous page, wheel down the next; nothing past the first
    /// or last. A turn is exactly the list's arrow button (Turn / TurnPage): what is selected stays selected, as with the arrows.
    /// Where the wheel lands: NGUI sends OnScroll to the hovered collider only (UICamera: Notify(mHover), no bubbling), and
    /// XUiView passes it on only with on_scroll set (XUiView.OnScroll: EventOnScroll). So every row and pager button of these
    /// lists has on_scroll="true" (Tools/generate_community_ui.py), and a catcher rect (memberWheel, encWheel, ncEncWheel,
    /// guideTopicWheel: on_scroll only, no press or hover) lies under them over the list's whole area for the gaps. It is one
    /// depth below the rows (NGUI's raycast takes the highest widget depth), so a row's click and hover are its own as before.
    /// One page a notch: one turn, then none for WheelGap real seconds (ScDialogPager's rule, so every SC list pages alike).
    /// A notch's delta size depends on the input settings (UICamera.GetAxis), a gap does not; a notch arrives in one or two
    /// frames, and a free-spinning wheel or a touchpad's stream of small deltas turns at most one page a gap, not one a frame.
    /// A wheel that would turn nothing (one page, or at an end) does nothing and starts no gap, so turning back is at once.
    /// Client-side only: no packet, no server call.
    /// Fix round 1 (the review's NIT 3): every other paged list of the window too - the Outposts tab's outposts, the PLAYERS
    /// list, and the no-community page's favors and enclave requests (catchers opWheel, plWheel, ncFavWheel, ncReqWheel), by
    /// the same rule. The Facilities tab keeps its own wheel (round fd2: a row a notch, ScrollFacilities).
    /// </summary>
    public partial class XUiC_ScCommunity
    {
        /// <summary>One page turn per this many real seconds (ScDialogPager.WheelGap's value).</summary>
        public const float WheelGap = 0.12f;
        /// <summary>The catchers under the lists (the generator's wheel_catcher).</summary>
        public const string MemberWheelId = "memberWheel", EnclaveWheelId = "encWheel", NcEnclaveWheelId = "ncEncWheel",
                            GuideWheelId = "guideTopicWheel";
        /// <summary>Fix round 1: the catchers of the outposts, players, favors and requests lists.</summary>
        public const string OutpostWheelId = "opWheel", PlayerWheelId = "plWheel", NcFavourWheelId = "ncFavWheel",
                            NcRequestWheelId = "ncReqWheel";

        /// <summary>When the wheel may turn a page again (Time.unscaledTime); one for the window: one list is hovered.</summary>
        private float wheelNext;

        /// <summary>
        /// The page the wheel turns to: page - 1 for delta above 0, page + 1 below, clamped to the list's pages (one at least);
        /// the same page for no delta, within the gap, or at an end. A turn starts the gap (next = now + WheelGap).
        /// </summary>
        internal static int WheelPage(int page, float delta, int count, int size, float now, ref float next)
        {
            if (delta == 0f || size <= 0 || now < next) return page;
            int pages = Math.Max(1, (count + size - 1) / size);
            int to = Math.Max(0, Math.Min(pages - 1, page + (delta > 0f ? -1 : 1)));
            if (to == page) return page;
            next = now + WheelGap;
            return to;
        }

        /// <summary>From Init: the wheel on every row, pager button and catcher of the paged lists (each optional).</summary>
        private void InitWheel()
        {
            if (rows != null) for (int i = 0; i < rows.Length; i++) HookWheel(rows[i], WheelMembers);
            foreach (string id in new[] { "btnSafeAll", "btnSafeClear", "btnPrev", "btnNext", MemberWheelId }) HookWheel(id, WheelMembers);
            for (int i = 1; i <= EnclaveSlots; i++)
            {
                HookWheel("btnEnc" + i, WheelEnclaves);
                HookWheel("btnNcEnc" + i, WheelNcEnclaves);
            }
            foreach (string id in new[] { "btnEncPrev", "btnEncNext", EnclaveWheelId }) HookWheel(id, WheelEnclaves);
            foreach (string id in new[] { "btnNcEncPrev", "btnNcEncNext", NcEnclaveWheelId }) HookWheel(id, WheelNcEnclaves);
            for (int i = 1; i <= GuideRows; i++)
            {
                HookWheel("btnGuideTopic" + i, WheelGuide);
                HookWheel("btnGuideSub" + i, WheelGuide);             // round FB1: a row drawn as a sub-tab
            }
            foreach (string id in new[] { "btnGuidePrev", "btnGuideNext", GuideWheelId }) HookWheel(id, WheelGuide);
            // fix round 1: the outpost rows (controllers, as the member rows), the players, favors and requests (their rows draw
            // no collider, so the catcher takes the wheel over them)
            if (opRows != null) for (int i = 0; i < opRows.Length; i++) HookWheel(opRows[i], WheelOutposts);
            foreach (string id in new[] { "btnOpPrev", "btnOpNext", OutpostWheelId }) HookWheel(id, WheelOutposts);
            foreach (string id in new[] { "btnPlPrev", "btnPlNext", PlayerWheelId }) HookWheel(id, WheelPlayers);
            foreach (string id in new[] { "btnNcFavPrev", "btnNcFavNext", NcFavourWheelId }) HookWheel(id, WheelNcFavours);
            foreach (string id in new[] { "btnNcReqPrev", "btnNcReqNext", NcRequestWheelId }) HookWheel(id, WheelNcRequests);
        }

        private void HookWheel(string id, Action<float> wheel) { HookWheel(GetChildById(id), wheel); }

        private static void HookWheel(XUiController c, Action<float> wheel)
        {
            if (c != null) c.OnScroll += (_s, _delta) => wheel(_delta);
        }

        /// <summary>The member list: as btnPrev / btnNext (Turn: the filtered list; the selected member stays selected).</summary>
        private void WheelMembers(float delta)
        {
            int to = WheelPage(page, delta, list.Count, PageSize, Time.unscaledTime, ref wheelNext);
            if (to != page) Turn(to - page);
        }

        /// <summary>The ENCLAVES tab: as btnEncPrev / btnEncNext (the selected enclave stays selected).</summary>
        private void WheelEnclaves(float delta)
        {
            int to = WheelPage(encPage, delta, encList.Count, EnclaveSlots, Time.unscaledTime, ref wheelNext);
            if (to != encPage) TurnPage(ref encPage, to - encPage, encList.Count, EnclaveSlots);
        }

        /// <summary>The no-community page's enclaves: as btnNcEncPrev / btnNcEncNext.</summary>
        private void WheelNcEnclaves(float delta)
        {
            int to = WheelPage(ncEncPage, delta, encList.Count, EnclaveSlots, Time.unscaledTime, ref wheelNext);
            if (to != ncEncPage) TurnPage(ref ncEncPage, to - ncEncPage, encList.Count, EnclaveSlots);
        }

        /// <summary>
        /// The guide's topics: as btnGuidePrev / btnGuideNext (the topic picked stays picked). Round FB1: by the list's own pages
        /// (ScGuideList.PageStarts: the sub-tabs shown count, a topic's block is never split), so a page here is a size-1 slot.
        /// </summary>
        private void WheelGuide(float delta)
        {
            int pages = guideStarts != null ? guideStarts.Count : 1;
            int to = WheelPage(guidePage, delta, pages, 1, Time.unscaledTime, ref wheelNext);
            if (to != guidePage) TurnGuide(to - guidePage);
        }

        /// <summary>Fix round 1: the Outposts tab - as btnOpPrev / btnOpNext (TurnOutposts; the selection stays).</summary>
        private void WheelOutposts(float delta)
        {
            int to = WheelPage(opPage, delta, opList.Count, OpPageSize, Time.unscaledTime, ref wheelNext);
            if (to != opPage) TurnOutposts(to - opPage);
        }

        /// <summary>Fix round 1: the PLAYERS list - as btnPlPrev / btnPlNext.</summary>
        private void WheelPlayers(float delta)
        {
            int to = WheelPage(plPage, delta, view.Players.Count, PlayerSlots, Time.unscaledTime, ref wheelNext);
            if (to != plPage) TurnPage(ref plPage, to - plPage, view.Players.Count, PlayerSlots);
        }

        /// <summary>Fix round 1: the no-community page's favors - as btnNcFavPrev / btnNcFavNext.</summary>
        private void WheelNcFavours(float delta)
        {
            int to = WheelPage(ncFavPage, delta, ncFavours.Count, NcFavourSlots, Time.unscaledTime, ref wheelNext);
            if (to != ncFavPage) TurnPage(ref ncFavPage, to - ncFavPage, ncFavours.Count, NcFavourSlots);
        }

        /// <summary>Fix round 1: the no-community page's enclave requests - as btnNcReqPrev / btnNcReqNext.</summary>
        private void WheelNcRequests(float delta)
        {
            int to = WheelPage(ncReqPage, delta, ncRequests.Count, NcRequestSlots, Time.unscaledTime, ref wheelNext);
            if (to != ncReqPage) TurnPage(ref ncReqPage, to - ncReqPage, ncRequests.Count, NcRequestSlots);
        }
    }
}
