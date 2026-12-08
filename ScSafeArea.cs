using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round SA1 (research/areas BASE_AREAS_PLAN section 5; the user's decisions Z4 to Z6): the safe area's two uses.
    ///  - By themselves (Z4): today's shelter cases (hurt with no usable gun; Cowardly with an enemy after her; ScRetreat's
    ///    Shelter mode at home) go to a spot of the safe area first (TryPick, from UAITaskRetreatSC's pick) when one is set and
    ///    free; a walk to it that fails (no path, a partial route, stuck, out of time) gives it up for GiveUpSeconds and
    ///    takes today's pick (ScShelter). Today's exits are unchanged.
    ///  - The order (Z5): "Everyone to the safe area" and "All clear" on the Members tab, and per member in her panel (the op
    ///    base.safe, Community access - every member action's access - with ScGates.OwnMember for one member). Everyone: the
    ///    residents at home (TakesWhy): working (her shift ends), training (her session ends: ScTraining.CommonEnd) or asleep
    ///    (her lease closes and she wakes: ScSleep's refusal). Guards on watch stay on watch; followers, runners and outpost
    ///    members are left out. Member.SafeOrder (safe=1, clients too) holds it until All clear, over a reload. ScRetreat's
    ///    ordered mode keeps her in Shelter with no exit but All clear (or the order no longer reaching her: Tick clears the
    ///    flag once she is no longer a resident at home, or is posted on watch); she fights back only at an enemy after her
    ///    with a clear line (today's shelter rule); no roaming, no facility work, no gym or range session, no new shift.
    ///    At night (Z6) she stays up in the safe area: no sleep lease (ScSleep), and ScRetreat (8.5) outranks the night post
    ///    return (ScNightIdle, ScReturn and Guard are gated off while the retreat owns her).
    ///  - The spot (ChooseSpot): her own standable cell of the box (Standable over SolidFloor, the cells the editor's tiles
    ///    show for the safe kind), never another member's spot's cell, as far from the others' spots as it can be up to
    ///    SpreadMeters, then the nearest to her; then GoodPost (relaxed) and the zone. Over capacity (no free cell): today's
    ///    pick (a roofed, walled spot away from the others), and the shelter task tries the safe area again every 10 s.
    ///  - Round SA1 fix (review M2): today's shelter rule, away from the threat (ScShelter.BestCand's): a cell within
    ///    ShelterMinThreatDist of the threat, one whose straight walk passes it closer than ScShelter.PassClear, or one with an
    ///    enemy within ScShelter.SpotEnemyClear (CellWhy) is never picked by a member sheltering by herself - none left:
    ///    today's pick. Under the order such a cell is taken only when no clear one is free (the order holds her there).
    ///    Holding a safe spot she chose by herself, an enemy within SpotEnemyClear that sees her drops it and the safe area is
    ///    given up for GiveUpSeconds (ScRetreat.SpotHolds and SpotFailed), as a held room is dropped today.
    /// </summary>
    public static class ScSafeArea
    {
        public const string OrderOp = "base.safe";
        /// <summary>
        /// base.safe's intents (ints[0]): everyone, All clear (everyone), one member (ints[1]: her id), her All clear.
        /// </summary>
        public const int IntentEveryone = 0, IntentAllClear = 1, IntentOne = 2, IntentOneOff = 3;
        /// <summary>
        /// The spread: a spot this far from every other member's counts as far as any (then the nearest to her wins).
        /// </summary>
        public const float SpreadMeters = 3f;
        /// <summary>The safe box's standable cells are worked out again after this long (or at once for a changed box).</summary>
        public const float CellsSeconds = 10f;
        /// <summary>A failed walk to a safe spot: today's pick for this long, then the safe area again.</summary>
        public const float GiveUpSeconds = 60f;
        /// <summary>
        /// The best spots tried with GoodPost (and the zone) before the pick gives up (over capacity, or none good).
        /// </summary>
        public const int MaxChecks = 6;

        // ------------------------------------------------------------------ who (pure reads) ----

        /// <summary>The order holds for her: the flag, and a resident (Tick clears the flag of anyone else).</summary>
        public static bool Holds(Member m)
        {
            return m != null && m.SafeOrder && m.Status == MemberStatus.Resident;
        }

        /// <summary>Her body is under the order (ScRetreat.Update's question).</summary>
        public static bool OrderedBody(EntityAlive e)
        {
            return e != null && Holds(ScRegistry.GetMember(e.entityId));
        }

        /// <summary>
        /// Who the order takes (pure): a resident at home - not missing, not on watch. Null when it takes her, else the refusal's
        /// key: scSafeOnWatch (a guard stays on watch), scSafeNotHome (a follower, one heading home, a runner, an outpost member,
        /// one on the way to join, one missing).
        /// </summary>
        public static string TakesWhy(MemberStatus status, bool missing, bool onWatch)
        {
            if (status != MemberStatus.Resident || missing) return "scSafeNotHome";
            if (onWatch) return "scSafeOnWatch";
            return null;
        }

        public static string TakesWhy(Member m)
        {
            if (m == null) return "scMemberGone";
            return TakesWhy(m.Status, ScMissing.IsMissing(m), ScWatch.OnWatch(m));
        }

        /// <summary>How many of the community in scope are under the order (the Members tab's count; any machine).</summary>
        public static int Count()
        {
            if (!ScRegistry.Ready) return 0;
            int n = 0;
            foreach (Member m in ScRegistry.Members.Values) if (Holds(m)) n++;
            return n;
        }

        /// <summary>The community in scope has a safe area (any machine).</summary>
        public static bool HasArea()
        {
            FacBox b;
            return ScRegistry.Ready && ScBaseAreas.TryBox(ScRegistry.Community, ScBaseAreas.Safe, out b);
        }

        /// <summary>Her own community has a safe area (the server; ScHomeScope, as ScShelter.Pick).</summary>
        internal static bool HasAreaFor(EntityAlive self)
        {
            using (ScHomeScope.Of(self)) return HasArea();
        }

        // ------------------------------------------------------------------ changes (server) ----

        /// <summary>
        /// She is under the order: the flag, and a work shift ends at once (a talk hold goes on). The caller saves.
        /// </summary>
        private static void Order(Member m, EntityPlayer by)
        {
            m.SafeOrder = true;
            bool shift = ScWork.OnWorkShift(m.Id);                 // a work shift (a talk with a player goes on)
            if (shift) ScWork.EndFor(m, "the safe area order");
            ScLog.Out("safe area: " + m.Name + " is sent to the safe area" + (by != null ? " by " + by.EntityName : "") + (shift ? " (her work shift ends)" : ""));
        }

        /// <summary>
        /// All clear for every member of c under the order; how many. The caller saves (the op and ForgetAll do).
        /// </summary>
        internal static int ClearOrders(Community c, string why)
        {
            if (c == null || !ScRegistry.Ready) return 0;
            int n = 0;
            foreach (Member m in ScRegistry.Members.Values)
            {
                if (!m.SafeOrder || m.CommunityId != c.Id) continue;
                m.SafeOrder = false;
                n++;
            }
            if (n > 0) ScLog.Out("safe area: All clear for " + n + " member(s) (" + why + ")");
            return n;
        }

        /// <summary>
        /// base.safe (Community access: any player of the community - every member action's access, ScActionsMembers'
        /// member.home and the rest; one member through ScGates.OwnMember, the sender's community's only). ints: the intent, and
        /// for one member her id. Everyone and one member need a safe area (scSafeNoArea). Hints: n (how many the order now
        /// holds, or All clear freed), name (one member's).
        /// </summary>
        [ScAction(OrderOp, ScActionAccess.Community)]
        private static void SafeOp(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            int intent = args.Int(0, -1);
            Community c = ScRegistry.Community;
            if (!c.HasHome) { reply.Fail("scNeedHome"); return; }
            FacBox box;
            if ((intent == IntentEveryone || intent == IntentOne) && !ScBaseAreas.TryBox(c, ScBaseAreas.Safe, out box)) { reply.Fail("scSafeNoArea"); return; }
            switch (intent)
            {
                case IntentEveryone:
                {
                    int sent = 0, already = 0;
                    foreach (Member m in ScRegistry.Members.Values)
                    {
                        if (m.CommunityId != c.Id) continue;
                        if (Holds(m)) { already++; continue; }
                        if (TakesWhy(m) != null) continue;
                        Order(m, sender);
                        sent++;
                    }
                    if (sent + already == 0) { reply.Fail("scSafeNobody"); return; }
                    ScLog.Out("safe area: Everyone to the safe area - " + sent + " sent, " + already + " there already" + (sender != null ? " (" + sender.EntityName + ")" : ""));
                    reply.SetHint("n", sent + already);
                    reply.Done("scSafeOrdered");
                    break;
                }
                case IntentAllClear:
                {
                    int n = ClearOrders(c, "All clear" + (sender != null ? " from " + sender.EntityName : ""));
                    reply.SetHint("n", n);
                    reply.Done("scSafeAllClear");
                    break;
                }
                case IntentOne:
                case IntentOneOff:
                {
                    Member m = ScGates.OwnMember(args.Int(1, -1));
                    if (m == null) { reply.Fail("scMemberGone"); return; }
                    if (intent == IntentOne)
                    {
                        string why = TakesWhy(m);
                        if (why != null) { reply.Fail(why); return; }
                        if (!m.SafeOrder) Order(m, sender);
                        reply.SetHint("name", m.Name);
                        reply.Done("scSafeOrderedOne");
                    }
                    else
                    {
                        if (m.SafeOrder)
                        {
                            m.SafeOrder = false;
                            ScLog.Out("safe area: All clear for " + m.Name + (sender != null ? " from " + sender.EntityName : ""));
                        }
                        reply.SetHint("name", m.Name);
                        reply.Done("scSafeAllClearOne");
                    }
                    break;
                }
                default:
                    reply.Fail("scActionChanged");
                    return;
            }
            ScRegistry.SaveAtomic();
        }

        /// <summary>The op's answer on the machine that asked, in its own language; a refusal: its reason.</summary>
        public static string DoneText(ScActionReply r)
        {
            if (r == null) return "";
            if (!r.Ok) return r.Text;
            return r.HasHint("name") ? string.Format(r.Text, r.HintStr("name")) : string.Format(r.Text, r.HintInt("n", 0));
        }

        /// <summary>
        /// ScTicker, 1 Hz, each community in scope (the server; before ScSleep.Tick): the flag of a member the order no longer
        /// takes (no longer a resident - a follow order, a run, an outpost posting - or now on watch, or missing) is cleared; a
        /// work shift that began under the order (the talk) ends. The retreat itself is ScRetreat's (X5).
        /// </summary>
        public static void Tick(World w)
        {
            if (w == null || !ScCommunity.IsHost || !ScRegistry.Loaded) return;
            try
            {
                bool dirty = false;
                foreach (Member m in ScRegistry.Members.Values)
                {
                    if (!m.SafeOrder) continue;
                    string why = TakesWhy(m);
                    if (why != null)
                    {
                        m.SafeOrder = false;
                        dirty = true;
                        ScLog.Out("safe area: " + m.Name + "'s order ends - " + (why == "scSafeOnWatch" ? "posted on watch" : "no longer a resident at home (" + m.Status + ")"));
                        continue;
                    }
                    if (ScWork.OnWorkShift(m.Id)) ScWork.EndFor(m, "the safe area order");
                }
                if (dirty) ScRegistry.SaveAtomic();
            }
            catch (Exception e)
            {
                ScLog.Once("safe-tick", e);
            }
        }

        // ------------------------------------------------------------------ the spot ----

        /// <summary>
        /// Her spot (pure): of cells, not in exclude (spots she could not reach, spots that failed GoodPost) and not the cell of
        /// any taken spot (another member's live shelter spot: never two on one cell), the one whose nearest taken spot is
        /// farthest, up to SpreadMeters (past it every cell counts the same), then the nearest to from, then the first in the
        /// list. -1 when no cell is free: over capacity.
        /// </summary>
        public static int ChooseSpot(List<Vector3i> cells, List<Vector3> taken, ICollection<Vector3i> exclude, Vector3 from)
        {
            int best = -1;
            float bestSpread = -1f, bestNear = float.MaxValue;
            for (int i = 0; i < cells.Count; i++)
            {
                Vector3i c = cells[i];
                if (exclude != null && exclude.Contains(c)) continue;
                var p = new Vector3(c.x + 0.5f, c.y, c.z + 0.5f);
                float spread = SpreadMeters;
                bool free = true;
                for (int t = 0; t < taken.Count; t++)
                {
                    Vector3 s = taken[t];
                    if ((int)Math.Floor(s.x) == c.x && (int)Math.Floor(s.y) == c.y && (int)Math.Floor(s.z) == c.z) { free = false; break; }
                    float d = (s - p).magnitude;
                    if (d < spread) spread = d;
                }
                if (!free) continue;
                float near = (from - p).sqrMagnitude;
                if (spread > bestSpread + 0.01f || (Math.Abs(spread - bestSpread) <= 0.01f && near < bestNear))
                {
                    best = i;
                    bestSpread = spread;
                    bestNear = near;
                }
            }
            return best;
        }

        private sealed class Cached
        {
            public FacBox Box;
            public float At = -1000f;
            public readonly List<Vector3i> Cells = new List<Vector3i>();
        }

        /// <summary>Each community's safe cells (by community id), worked out at most every CellsSeconds.</summary>
        private static readonly Dictionary<int, Cached> cells = new Dictionary<int, Cached>();
        private static readonly List<Vector3> taken = new List<Vector3>();
        private static readonly HashSet<Vector3i> exclude = new HashSet<Vector3i>();
        // round SA1 fix (review M2a): this pick's cells that fail CellWhy
        private static readonly HashSet<Vector3i> threatened = new HashSet<Vector3i>();

        public static void Reset()
        {
            cells.Clear();
            taken.Clear();
            exclude.Clear();
            threatened.Clear();
        }

        /// <summary>
        /// Round SA1 fix (review M2a): today's shelter rule for one cell of the safe area (pure; ScShelter.BestCand's): null when
        /// p is clear, else why not - within minThreat of the threat (hasThreat: its last known place), a straight walk from me
        /// that passes it closer than ScShelter.PassClear, or an enemy (foes) within ScShelter.SpotEnemyClear of it.
        /// </summary>
        public static string CellWhy(Vector3 me, Vector3 p, bool hasThreat, Vector3 threat, List<Vector3> foes, float minThreat)
        {
            if (hasThreat && ScRunners.XZ(threat, p) < minThreat) return "within " + minThreat.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " m of the threat";
            if (hasThreat && ScRunners.PassDistance(me, p, threat) < ScShelter.PassClear) return "the walk there passes the threat";
            if (foes != null)
                for (int i = 0; i < foes.Count; i++)
                    if ((foes[i] - p).sqrMagnitude < ScShelter.SpotEnemyClear * ScShelter.SpotEnemyClear) return "an enemy near it";
            return null;
        }

        /// <summary>
        /// The safe box's standable cells (ScAreaFloor with the safe rule: two air cells over a SolidFloor, as the editor's tiles
        /// for the safe kind), kept CellsSeconds per community; a changed box works them out now. The server, in her scope.
        /// </summary>
        private static List<Vector3i> CellsOf(Community c, FacBox box)
        {
            Cached k;
            if (!cells.TryGetValue(c.Id, out k)) cells[c.Id] = k = new Cached();
            float now = Time.time;
            if (k.Box.Equals(box) && now - k.At < CellsSeconds) return k.Cells;
            k.Box = box;
            k.At = now;
            List<float> heights;
            bool capped;
            k.Cells.Clear();
            k.Cells.AddRange(ScAreaFloor.Find(box, ScAreaFloor.GameWorld.Loaded, ScAreaFloor.GameWorld.StandCell, null, ScAreaFloor.GameWorld.StandRange,
                                              out heights, out capped));
            ScAreaFloor.GameWorld.Forget();
            return k.Cells;
        }

        /// <summary>
        /// UAITaskRetreatSC's first pick (and its upgrade every 10 s): a spot of the safe area for this sheltering member, when
        /// her community has one, she has not given it up lately (ScRetreat.SafeAllowed) and a free cell passes GoodPost (relaxed)
        /// and the zone. False: today's pick. Round SA1 fix (review M2a, c): never a cell CellWhy refuses for one sheltering by
        /// herself - so neither the re-pick after a dropped spot nor the 10 s upgrade pulls her back toward the threat; under
        /// the order a clear cell first, else one near the threat.
        /// </summary>
        internal static bool TryPick(EntityAlive self, out ScShelter.PickResult r)
        {
            r = default(ScShelter.PickResult);
            if (self == null || self.world == null || !ScRegistry.Loaded || !ScRetreat.SafeAllowed(self)) return false;
            if (ScRegistry.GetMember(self.entityId) == null) return false;
            using (ScHomeScope.Of(self)) return TryPickIn(self, ref r);     // her own community's box and zone (as ScShelter.Pick)
        }

        private static bool TryPickIn(EntityAlive self, ref ScShelter.PickResult r)
        {
            Community c = ScRegistry.Community;
            FacBox box;
            if (!ScBaseAreas.TryBox(c, ScBaseAreas.Safe, out box)) return false;
            List<Vector3i> list = CellsOf(c, box);
            if (list.Count == 0) return false;
            taken.Clear();
            ScRetreat.OtherSpots(self.entityId, taken);
            exclude.Clear();
            int fails;
            List<Vector3i> bad = ScRetreat.BadSpots(self, out fails);
            if (bad != null) foreach (Vector3i b in bad) exclude.Add(b);
            // round SA1 fix (review M2a): today's shelter rule - the cells near the threat, past it or by an enemy are left out
            Threatened(self, box, list);
            foreach (Vector3i c2 in threatened) exclude.Add(c2);
            if (Check(self, list, ref r)) return true;
            // under the order she goes to the safe area all the same: a cell near the threat when no clear one is free
            if (threatened.Count > 0 && ScRetreat.OrderedNow(self))
            {
                foreach (Vector3i c2 in threatened) if (bad == null || !bad.Contains(c2)) exclude.Remove(c2);
                if (Check(self, list, ref r))
                {
                    r.Note += "; every clear spot is taken or near the threat - the order holds " + ScRetreat.HerObj(self) + " there";
                    return true;
                }
            }
            ScLog.Verbose(ScRetreat.Name(self) + ": no free spot in the safe area (" + list.Count + " standable cells, " + taken.Count
                          + " other spot(s) taken, " + threatened.Count + " near the threat or an enemy) - today's pick (round SA1)");
            return false;
        }

        /// <summary>The MaxChecks best free cells (ChooseSpot, not in exclude), tried with the zone, her lists and GoodPost.
        /// </summary>
        private static bool Check(EntityAlive self, List<Vector3i> list, ref ScShelter.PickResult r)
        {
            for (int t = 0; t < MaxChecks; t++)
            {
                int i = ChooseSpot(list, taken, exclude, self.position);
                if (i < 0) break;
                Vector3i cell = list[i];
                string why;
                if (ScZone.Contains(cell) && !ScStuck.ShelterUnreachable(self.entityId, cell) && ScCommunity.GoodPost(self.world, cell, false, out why))
                {
                    r.Kind = ScShelter.PickKind.Safe;
                    r.Spot = new Vector3(cell.x + 0.5f, cell.y, cell.z + 0.5f);
                    r.Source = "the safe area";
                    r.Note = "a spot of the safe area (" + list.Count + " standable cells, " + taken.Count + " other spot(s) taken, "
                             + threatened.Count + " near the threat or an enemy)";
                    return true;
                }
                exclude.Add(cell);
            }
            return false;
        }

        /// <summary>
        /// Round SA1 fix (review M2a): fills threatened with the cells of list CellWhy refuses - her retreat's threat
        /// (ScRetreat.ThreatPlace) and the enemies round the box (ScShelter.FoesAround: its middle, half its diagonal and
        /// SpotEnemyClear).
        /// </summary>
        private static void Threatened(EntityAlive self, FacBox box, List<Vector3i> list)
        {
            threatened.Clear();
            Vector3 threat;
            EntityAlive t;
            bool hasThreat = ScRetreat.ThreatPlace(self, out threat, out t);
            var mid = new Vector3(0.5f * (box.X1 + box.X2 + 1), 0.5f * (box.Y1 + box.Y2 + 1), 0.5f * (box.Z1 + box.Z2 + 1));
            float radius = 0.5f * Mathf.Sqrt(box.SizeX * box.SizeX + box.SizeY * box.SizeY + box.SizeZ * box.SizeZ) + ScShelter.SpotEnemyClear;
            List<Vector3> foes = ScShelter.FoesAround(self, mid, radius);
            Vector3 me = self.position;
            float minThreat = ScConfig.ShelterMinThreatDist;
            for (int i = 0; i < list.Count; i++)
            {
                Vector3i c = list[i];
                if (CellWhy(me, new Vector3(c.x + 0.5f, c.y, c.z + 0.5f), hasThreat, threat, foes, minThreat) != null) threatened.Add(c);
            }
        }

        /// <summary>Her held safe spot is still inside the safe area (it may have been moved or removed).</summary>
        internal static bool StillIn(EntityAlive self, Vector3 spot)
        {
            FacBox box;
            using (ScHomeScope.Of(self))
                return ScRegistry.Ready && ScBaseAreas.TryBox(ScRegistry.Community, ScBaseAreas.Safe, out box) && box.Contains(World.worldToBlockPos(spot));
        }

        // ------------------------------------------------------------------ console ----

        /// <summary>
        /// sc safe [all|clear|&lt;name&gt; [off]] (server): the order without the window. Returns the lines to print.
        /// </summary>
        public static List<string> ConsoleCmd(List<string> p)
        {
            var o = new List<string>();
            Community c = ScRegistry.Community;
            string what = p.Count > 0 ? p[0].ToLowerInvariant() : "";
            if (what == "all" || what == "clear")
            {
                var reply = new ScActionReply();
                SafeOp(null, new ScActionArgs(new[] { what == "all" ? IntentEveryone : IntentAllClear }, null), reply);
                o.Add((reply.Ok ? "" : "refused: ") + DoneText(reply));
            }
            else if (what.Length > 0)
            {
                Member m = null;
                foreach (Member x in ScRegistry.Members.Values)
                    if (x.CommunityId == c.Id && (x.Name.Equals(p[0], StringComparison.OrdinalIgnoreCase) || x.Id.ToString() == p[0])) { m = x; break; }
                if (m == null) { o.Add("no member '" + p[0] + "' in this community"); return o; }
                bool off = p.Count > 1 && p[1].ToLowerInvariant() == "off";
                var reply = new ScActionReply();
                SafeOp(null, new ScActionArgs(new[] { off ? IntentOneOff : IntentOne, m.Id }, null), reply);
                o.Add((reply.Ok ? "" : "refused: ") + DoneText(reply));
            }
            FacBox box;
            bool set = ScBaseAreas.TryBox(c, ScBaseAreas.Safe, out box);
            o.Add("safe area: " + (set ? ScFacilityArea.Describe(box) : "none set") + "; " + Count() + " member(s) under the order");
            foreach (Member m in ScRegistry.Members.Values)
            {
                if (m.CommunityId != c.Id) continue;   // this community's members only, as the order
                EntityAlive npc = ScCommunity.FindNpc(m.Id);
                string why = TakesWhy(m);
                o.Add("  " + m.Name + ": " + (Holds(m) ? "ORDERED" : why != null ? "not taken (" + why + ")" : "not ordered")
                      + (npc != null ? " - " + ScRetreat.Line(npc) : " - not loaded"));
            }
            if (!set) o.Add("usage: sc safe [all | clear | <name> [off]] - set a safe area first (Facilities tab, Safe area, Edit area)");
            return o;
        }
    }
}
