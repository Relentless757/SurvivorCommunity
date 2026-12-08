using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FB1 part B (2026-12-08, FACILITY_BONUSES_PLAN.md section 6: plan 2.2 replaced): facility upkeep, and an unpaid
    /// facility stops until repaired.
    ///   Who pays  the five leveled rooms (Kitchen, Infirmary, Lounge, Gym, Range) by the level their pieces give powered or not
    ///             (Built since fix F2: a level bought ahead of the room pays nothing until its pieces allow it; switching off or
    ///             losing power does not lower it) - FacilityUpkeep "0,1,1" Materials a day for levels 1,
    ///             2, 3 - and every well and dew collector by its own level, WaterUpkeep "0,1,1,1,1" (level 2 and up). The latrine
    ///             and Recreation have no levels: they never pay and never stop.
    ///   When      the rollover (ScDaily.Run), right after the outposts' own upkeep (they keep first claim on Materials), for the
    ///             community in scope from its own stockpile. In a fixed order: the rooms in the tab's order (RoomOrder), then the
    ///             water sources by position (x, then z, then y: a well keeps its place when upgraded). Each is paid in full while
    ///             the stock lasts; one it cannot pay stops (nothing taken for it, no debt) and the next ones still try.
    ///   Stopped   a room: Community.FacStopped (facstop=), read by ScFacilityKinds.Stopped - Effective / WorkingLevel give 0, so
    ///             every reader of the level gets none of its effects (ScFacilityKinds.Working is the "is it working" helper). A
    ///             water source: Community.WaterStopped (facstopw=) - ScScan.Count leaves its water out, and its water leaves the
    ///             scan's totals at once (AdjustWater: its chunk may not be loaded). A stopped facility owes no upkeep while
    ///             stopped.
    ///   Repair    the stopped row's Repair (facility.do, the Upgrade's access): FacilityRepairCost Materials from the stockpile,
    ///             no Influence, at once. The water sources' Repair all fixes every stopped one, FacilityRepairCost each, or none
    ///             (WhyNot with the total).
    ///   Tells     scFacStopped per room and one scFacWaterStopped with the count, community news (the outposts' scOpRunDown
    ///             pattern); scFacRepairedTell / scFacRepairedWaterTell when repaired. The day's summary says what was paid.
    ///   Fix F1    (2026-12-08, the Opus review and the user's decisions): a stopped room's row still stops someone (a pick's
    ///             PickState 0: free, review M2 + L4) and the Kitchen's Enact rationing still works (decision D3; a feast waits
    ///             for the repair); game night and the pool tournament wait in a stopped lounge as card night does (L1).
    ///   Fix F2    (2026-12-08, the re-check and the user's decisions D4, D5): only Repair starts a stopped room again - never
    ///             power, a lane, a level or taking it down and rebuilding it - and it shows Repair whatever its level. A water
    ///             source's stop goes only where the scan lists a source at a level that pays none (it starts over: Prune). The
    ///             rooms pay by the level their pieces give powered or not (Built), so nothing switched off skips the upkeep.
    /// </summary>
    public static class ScUpkeep
    {
        public const string RepairId = "scUiFacRepair", RepairWaterId = "scUiFacRepairWater";
        public const string KeyRooms = "facstop", KeyWater = "facstopw";

        /// <summary>The rooms that pay, in the Facilities tab's order (the order they are paid in).</summary>
        public static readonly string[] RoomOrder = { ScKitchen.Id, ScInfirmary.Id, ScLounge.Id, ScGym.Id, ScRange.Id };

        public static bool IsRoom(string id) { return Array.IndexOf(RoomOrder, id) >= 0; }

        // ------------------------------------------------------------------ pure ----

        /// <summary>The upkeep at a level: table[level - 1], the last number for any level above; 0 below level 1. Pure.</summary>
        public static int DueAt(int level, int[] table)
        {
            if (level < 1 || table == null || table.Length == 0) return 0;
            return Math.Max(0, table[Math.Min(level, table.Length) - 1]);
        }

        /// <summary>
        /// Pays dues in their order as far as stock goes: each paid in full while it fits; one that does not fit is not paid at
        /// all (its key into unpaid) and the next ones still try. Returns what was paid. Pure.
        /// </summary>
        public static int PayInOrder(IList<KeyValuePair<string, int>> dues, int stock, List<string> unpaid)
        {
            int paid = 0, left = Math.Max(0, stock);
            if (dues == null) return 0;
            foreach (KeyValuePair<string, int> d in dues)
            {
                if (d.Value <= 0) continue;
                if (d.Value <= left) { left -= d.Value; paid += d.Value; }
                else if (unpaid != null) unpaid.Add(d.Key);
            }
            return paid;
        }

        /// <summary>Sorts positions in the water sources' stable order (x, then z, then y). Pure.</summary>
        public static int ComparePos(Vector3i a, Vector3i b)
        {
            int s = a.x.CompareTo(b.x);
            if (s != 0) return s;
            s = a.z.CompareTo(b.z);
            return s != 0 ? s : a.y.CompareTo(b.y);
        }

        // ------------------------------------------------------------------ reads (any machine: a client reads its copy) ----

        /// <summary>One well or dew collector the scan listed in the zone.</summary>
        public sealed class WaterSite
        {
            public Vector3i Pos;
            public int Type, Level, Water;
            public bool Stopped;
        }

        public static int RepairCost { get { return Math.Max(0, ScConfig.FacilityRepairCost); } }

        /// <summary>Round FB1: a water source is stopped (no water) until repaired. Any machine.</summary>
        public static bool WaterStoppedAt(Vector3i pos) { return ScRegistry.Ready && ScRegistry.Community.WaterStopped.Contains(pos); }

        /// <summary>Round FB1: the water sources' "is it working" (the rooms': ScFacilityKinds.Working).</summary>
        public static bool WaterWorking(Vector3i pos) { return !WaterStoppedAt(pos); }

        /// <summary>The wells and dew collectors the scan listed in the zone (Community.ScanSites), in the stable order.</summary>
        public static List<WaterSite> WaterSites(Community c)
        {
            var o = new List<WaterSite>();
            if (c == null) return o;
            foreach (List<KeyValuePair<Vector3i, string>> l in c.ScanSites.Values)
            {
                foreach (KeyValuePair<Vector3i, string> s in l)
                {
                    Block b = string.IsNullOrEmpty(s.Value) ? null : Block.GetBlockByName(s.Value, true);
                    if (b == null || b.blockID <= 0 || !ScFacilities.IsFacility(b.blockID)) continue;
                    BlockValue bv = b.ToBlockValue();
                    o.Add(new WaterSite
                    {
                        Pos = s.Key, Type = b.blockID, Level = ScFacilities.LevelAt(s.Key, bv), Water = ScFacilities.WaterAt(s.Key, bv),
                        Stopped = c.WaterStopped.Contains(s.Key),
                    });
                }
            }
            o.Sort((a, b) => ComparePos(a.Pos, b.Pos));
            return o;
        }

        /// <summary>A room's upkeep a day now (0 while stopped: it owes nothing then). Round FB1 fix F2 (user decision D5): by the
        /// level its pieces give powered or not, up to the level bought (Built), not the level that works now.</summary>
        public static int RoomDue(string id)
        {
            return ScFacilityKinds.Stopped(id) ? 0 : DueAt(ScFacilityKinds.Built(id), ScConfig.FacilityUpkeep);
        }

        /// <summary>The water sources' upkeep a day now (the working ones) and how many are stopped.</summary>
        public static int WaterDue(Community c, out int stopped)
        {
            int due = 0;
            stopped = 0;
            foreach (WaterSite s in WaterSites(c))
            {
                if (s.Stopped) stopped++;
                else due += DueAt(s.Level, ScConfig.WaterUpkeep);
            }
            return due;
        }

        // ------------------------------------------------------------------ the rollover (the server) ----

        /// <summary>
        /// ScDaily.Run, right after ScOutposts.Daily (the community in scope): the day's upkeep in RoomOrder then the water
        /// sources' order, as far as the stockpile's Materials go; whatever cannot be paid stops. A line in the summary; tells to
        /// the community.
        /// </summary>
        public static void Daily(int day, EntityPlayer player, StringBuilder summary)
        {
            try
            {
                Community c = ScRegistry.Community;
                int back;
                Prune(c, out back);                   // round FB1 fix F1 (review L3); fix F2 (user decision D4): water only
                var dues = new List<KeyValuePair<string, int>>();
                foreach (string id in RoomOrder)
                {
                    int d = RoomDue(id);
                    if (d > 0) dues.Add(new KeyValuePair<string, int>(id, d));
                }
                List<WaterSite> sites = WaterSites(c);
                for (int i = 0; i < sites.Count; i++)
                {
                    if (sites[i].Stopped) continue;
                    int d = DueAt(sites[i].Level, ScConfig.WaterUpkeep);
                    if (d > 0) dues.Add(new KeyValuePair<string, int>("w:" + i.ToString(CultureInfo.InvariantCulture), d));
                }
                if (dues.Count == 0) return;
                int have = c.Get(Resource.Materials), due = 0;
                foreach (KeyValuePair<string, int> d in dues) due += d.Value;
                var unpaid = new List<string>();
                int paid = PayInOrder(dues, have, unpaid);
                if (paid > 0) c.Add(Resource.Materials, -paid);

                var roomsStopped = new List<string>();
                int waterStopped = 0;
                foreach (string key in unpaid)
                {
                    if (key.StartsWith("w:", StringComparison.Ordinal))
                    {
                        int i;
                        if (!int.TryParse(key.Substring(2), NumberStyles.Integer, CultureInfo.InvariantCulture, out i) || i < 0 || i >= sites.Count) continue;
                        if (StopWater(c, sites[i])) waterStopped++;
                    }
                    else if (c.FacStopped.Add(key))
                    {
                        roomsStopped.Add(key);
                        ScKitchen.AfterLevelChange(key);          // the stoves cook at no Kitchen level now
                    }
                }
                ScLog.Out("upkeep day " + day + ": paid " + paid + " of " + due + " materials (" + have + " in stock) for " + dues.Count + " facility(ies)"
                          + (roomsStopped.Count > 0 ? "; stopped: " + string.Join(", ", roomsStopped.ToArray()) : "")
                          + (waterStopped > 0 ? "; " + waterStopped + " water source(s) stopped" : ""));
                if (player != null)
                {
                    // community news (every community player; single player: the player), as the outposts' run-down
                    foreach (string id in roomsStopped)
                        ScPlayers.TellCommunityKey("scFacStopped", "ui_denied", ScCommunity.LocArg(NameKey(id)), RepairCost);
                    if (waterStopped > 0) ScPlayers.TellCommunityKey("scFacWaterStopped", "ui_denied", waterStopped, RepairCost);
                }
                if (summary != null)
                {
                    var sb = new StringBuilder(string.Format(Localization.Get("scDailyUpkeep"), paid));
                    var names = new List<string>();
                    foreach (string id in roomsStopped) names.Add(ScFacilityKinds.Name(id));
                    if (waterStopped > 0) names.Add(string.Format(Localization.Get("scDailyUpkeepWater"), waterStopped));
                    if (names.Count > 0) sb.Append(' ').Append(string.Format(Localization.Get("scDailyUpkeepStopped"), string.Join(", ", names.ToArray())));
                    if (summary.Length > 0) summary.Append(' ');
                    summary.Append(sb);
                }
            }
            catch (Exception e) { ScLog.Once("fb1-upkeep-daily", e); }
        }

        /// <summary>
        /// A water source's stop that no longer applies is forgotten (round FB1 fix F1, review L3; fix F2, user decision D4):
        /// only at a spot the scan lists with a source at a level that owes no upkeep - one that starts over at level 1, its
        /// upgrades lost (a new well kit, or a dew collector whose level a scan forgot when it saw it gone). A stop is kept at a
        /// spot the scan does not list (the source taken down or out of the zone: put back with its paid level - a dew
        /// collector's is kept by position until a scan sees it gone, a well's is its block - it is still stopped) and at a
        /// spot it lists at a paying level. A stopped room is never forgotten (D4: only Repair starts it again, not power, a
        /// level or a rebuild). The server: the rollover (Daily), Repair all, every tab build (PruneOnServer), the well
        /// radial's Upgrade and every scan pass (ScScan.Run). waterBack: the water a listed source that works again adds
        /// (AdjustWater has added it to the scan's chunk and the day's total already). Returns how many stops were forgotten;
        /// the caller saves.
        /// </summary>
        public static int Prune(Community c, out int waterBack)
        {
            waterBack = 0;
            if (c == null || c.WaterStopped.Count == 0) return 0;
            var listed = new Dictionary<Vector3i, WaterSite>();
            foreach (WaterSite s in WaterSites(c)) listed[s.Pos] = s;
            var drop = new List<Vector3i>();
            foreach (Vector3i at in c.WaterStopped)
            {
                WaterSite s;
                if (listed.TryGetValue(at, out s) && DueAt(s.Level, ScConfig.WaterUpkeep) <= 0) drop.Add(at);
            }
            foreach (Vector3i at in drop)
            {
                c.WaterStopped.Remove(at);
                WaterSite s = listed[at];
                if (s.Water > 0)
                {
                    AdjustWater(c, at, s.Water, +1);           // listed: the scan left its water out while it was stopped
                    waterBack += s.Water;
                }
            }
            if (drop.Count > 0) ScLog.Out("upkeep: " + drop.Count + " stopped water source(s) back at a level that pays no upkeep (a new one, its upgrades lost) - "
                                          + "forgotten" + (waterBack > 0 ? " (+" + waterBack + " water a day)" : ""));
            return drop.Count;
        }

        /// <summary>
        /// Round FB1 fix F1 (review L3): Prune before the Facilities tab builds, on the server only (saved when a stop was
        /// forgotten, which brings the clients' copies along). Never throws. Fix F2 (D4): water stops only.
        /// </summary>
        public static void PruneOnServer()
        {
            try
            {
                if (!ScCommunity.IsHost || !ScRegistry.Loaded || ScMirror.Active) return;
                Community c = ScRegistry.Community;
                if (c == null || c.WaterStopped.Count == 0) return;
                int back;
                if (Prune(c, out back) > 0) ScRegistry.SaveAtomic();
            }
            catch (Exception e) { ScLog.Once("fb1-upkeep-prune", e); }
        }

        /// <summary>Round FB1 fix F1 (review L3): is any water source the scan lists stopped (a stale stop is not one)? Any
        /// machine.</summary>
        public static bool AnyWaterStopped(Community c)
        {
            if (c == null || c.WaterStopped.Count == 0) return false;
            foreach (WaterSite s in WaterSites(c)) if (s.Stopped) return true;
            return false;
        }

        /// <summary>A stopped room's refusal: "The Kitchen has stopped: repair it on the Facilities tab first (2 Materials)."
        /// (scFacStoppedWhy).</summary>
        public static string StoppedWhy(string id)
        {
            return string.Format(Localization.Get("scFacStoppedWhy"), ScFacilityKinds.Name(id), RepairCost);
        }

        /// <summary>Round FB1 fix F1 (user decision D3): the actions a stopped room still does - the Kitchen's Enact
        /// rationing.</summary>
        public static bool WorksWhileStopped(FacilityAction a)
        {
            return a != null && a.Id == RationId;
        }

        public const string RationId = "scUiActRationDo";

        /// <summary>A water source stops: marked, and its water leaves the scan's chunk count and the day's total now.</summary>
        private static bool StopWater(Community c, WaterSite s)
        {
            if (!c.WaterStopped.Add(s.Pos)) return false;
            AdjustWater(c, s.Pos, s.Water, -1);
            return true;
        }

        /// <summary>
        /// The scan's water for the source's chunk (ScanWater) and the total (HomeWater), down (sign -1: stopped) or up (+1:
        /// repaired) by its water. Never below 0. A loaded chunk's next count agrees (ScScan.Count leaves a stopped one out).
        /// </summary>
        internal static void AdjustWater(Community c, Vector3i pos, int water, int sign)
        {
            if (c == null || water <= 0) return;
            long key = WorldChunkCache.MakeChunkKey(World.toChunkXZ(pos.x), World.toChunkXZ(pos.z));
            int was;
            c.ScanWater.TryGetValue(key, out was);
            int now = Math.Max(0, was + sign * water);
            if (now > 0) c.ScanWater[key] = now; else c.ScanWater.Remove(key);
            c.HomeWater = Math.Max(0, c.HomeWater + sign * water);
        }

        private static string NameKey(string id)
        {
            FacDef d = ScFacilityKinds.Def(id);
            return d != null && !string.IsNullOrEmpty(d.NameKey) ? d.NameKey : id;
        }

        // ------------------------------------------------------------------ repair (the server, through facility.do) ----

        /// <summary>Why the room cannot be repaired now (a finished line; null: it can). A read (a client asks its
        /// copy).</summary>
        public static string WhyNotRepair(string id)
        {
            if (!ScRegistry.Ready) return Localization.Get("scInternal");
            if (!ScFacilityKinds.Stopped(id)) return Localization.Get("scFacNothingToRepair");
            int cost = RepairCost, have = ScRegistry.Community.Get(Resource.Materials);
            return have < cost ? string.Format(Localization.Get("scFacRepairNoMats"), cost, have) : null;
        }

        /// <summary>Repair a stopped room: RepairCost Materials, no Influence; it works again at once (the next rollover's upkeep
        /// is due).</summary>
        public static bool Repair(string id, EntityPlayer player, out string message)
        {
            message = null;
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) { message = Localization.Get("scHostOnly"); return false; }
            message = WhyNotRepair(id);
            if (message != null) return false;
            try
            {
                Community c = ScRegistry.Community;
                int cost = RepairCost;
                c.Add(Resource.Materials, -cost);
                c.FacStopped.Remove(id);
                ScRegistry.SaveAtomic();
                ScMorale.Recompute();
                ScKitchen.AfterLevelChange(id);
                message = string.Format(Localization.Get("scFacRepaired"), ScFacilityKinds.Name(id), cost);
                ScLog.Out("upkeep: " + id + " repaired for " + cost + " materials" + (player != null ? " by " + player.EntityName : "") + " (" + c.Get(Resource.Materials) + " left)");
                ScPlayers.TellCommunityKey("scFacRepairedTell", "", ScCommunity.LocArg(NameKey(id)));
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("fb1-repair", e);
                message = Localization.Get("scInternal");
                return false;
            }
        }

        /// <summary>Why the water sources cannot be repaired now (all or none): none stopped, or the total is more than the
        /// stock.</summary>
        public static string WhyNotRepairWater()
        {
            if (!ScRegistry.Ready) return Localization.Get("scInternal");
            int n = 0;
            foreach (WaterSite s in WaterSites(ScRegistry.Community)) if (s.Stopped) n++;
            if (n == 0) return Localization.Get("scFacNothingToRepair");
            int total = n * RepairCost, have = ScRegistry.Community.Get(Resource.Materials);
            return have < total ? string.Format(Localization.Get("scFacRepairWaterNoMats"), total, have, n) : null;
        }

        /// <summary>Repair every stopped water source: RepairCost Materials each, all or none; each makes its water again at
        /// once.</summary>
        public static bool RepairWater(EntityPlayer player, out string message)
        {
            message = null;
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) { message = Localization.Get("scHostOnly"); return false; }
            try
            {
                Community c = ScRegistry.Community;
                int back;
                Prune(c, out back);
                message = WhyNotRepairWater();
                if (message != null) return false;
                int n = 0;
                foreach (WaterSite s in WaterSites(c))
                {
                    if (!s.Stopped) continue;
                    c.WaterStopped.Remove(s.Pos);
                    AdjustWater(c, s.Pos, s.Water, +1);
                    n++;
                }
                int cost = n * RepairCost;
                c.Add(Resource.Materials, -cost);
                ScRegistry.SaveAtomic();
                message = string.Format(Localization.Get("scFacRepairedWater"), n, cost);
                ScLog.Out("upkeep: " + n + " water source(s) repaired for " + cost + " materials" + (player != null ? " by " + player.EntityName : "")
                          + " (" + c.Get(Resource.Materials) + " left; water " + c.HomeWater + " a day)");
                ScPlayers.TellCommunityKey("scFacRepairedWaterTell", "", n);
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("fb1-repair-water", e);
                message = Localization.Get("scInternal");
                return false;
            }
        }

        /// <summary>The Repair action of a stopped room (the Upgrade's slot and access).</summary>
        public static FacilityAction RepairAction(string id)
        {
            return new FacilityAction
            {
                Label = Localization.Get(RepairId),
                Id = RepairId,
                Ready = WhyNotRepair(id) == null,
                WhyNot = () => WhyNotRepair(id),
                Run = (EntityPlayer p, out string msg) => Repair(id, p, out msg),
            };
        }

        /// <summary>The water sources' Repair all (the water row, and a stopped source's row in its Upgrade's place).</summary>
        public static FacilityAction RepairWaterAction()
        {
            return new FacilityAction
            {
                Label = Localization.Get(RepairWaterId),
                Id = RepairWaterId,
                Ready = WhyNotRepairWater() == null,
                WhyNot = WhyNotRepairWater,
                Run = (EntityPlayer p, out string msg) => RepairWater(p, out msg),
            };
        }

        // ------------------------------------------------------------------ the tab (ScFacilityTab.Build's post-pass) ----

        /// <summary>
        /// The five rooms' rows: a paying room's Level fact says its upkeep; a stopped room reads Stopped (its status and the
        /// Level fact, in the Bad color), its Upgrade's place holds Repair, and its other actions are refused (why: it has
        /// stopped) - round FB1 fix F1: but Enact rationing (D3), and a pick that stops someone (M2 + L4). Never throws.
        /// </summary>
        public static void Apply(List<FacilityEntry> list, EntityPlayer viewer)
        {
            if (list == null || !ScRegistry.Ready) return;
            try
            {
                foreach (FacilityEntry e in list)
                    if (IsRoom(e.Key)) ApplyRoom(e, e.Key);
            }
            catch (Exception ex) { ScLog.Once("fb1-upkeep-apply", ex); }
        }

        private static void ApplyRoom(FacilityEntry e, string id)
        {
            int built = ScFacilityKinds.Built(id);
            string about = string.Format(Localization.Get("scUiFacUpkeepAbout"), Join(ScConfig.FacilityUpkeep), RepairCost);
            if (!ScFacilityKinds.Stopped(id))
            {
                int due = DueAt(built, ScConfig.FacilityUpkeep);
                if (due > 0 && e.Facts.Count > 0) e.Facts[0].Value = string.Format(Localization.Get("scUiFacLevelUpkeep"), e.Facts[0].Value, due);
                // round FB1 fix F2 (user decision D5): the level it pays for is not the level that works now (switched off, no
                // power, a lane blocked) - the About says which
                if (due > 0 && built != ScFacilityKinds.Effective(id))
                    e.About = (e.About ?? "") + "\n" + string.Format(Localization.Get("scUiFacUpkeepPiecesAbout"), built);
                if (ScConfig.FacilityUpkeep.Length > 0 && Max(ScConfig.FacilityUpkeep) > 0) e.About = (e.About ?? "") + "\n" + about;
                return;
            }
            string name = ScFacilityKinds.Name(id);
            // fix F2 (D4): stopped whatever its level now - taken down, it still shows Stopped and Repair
            e.Status = built > 0 ? string.Format(Localization.Get("scUiFacStoppedRow"), built) : Localization.Get("scUiFacStoppedRowNone");
            e.StatusColor = ScFacilityTab.Bad;
            if (e.Facts.Count > 0)
            {
                e.Facts[0].Value = Localization.Get("scUiFacStoppedFact");
                e.Facts[0].Color = ScFacilityTab.Bad;
            }
            // round FB1 fix F1 (user decision D3): the Kitchen says rationing still works
            e.About = string.Format(Localization.Get("scUiFacStoppedAbout"), name, RepairCost) + "\n"
                      + (id == ScKitchen.Id ? Localization.Get("scUiFacStoppedAboutRation") + "\n" : "") + (e.About ?? "") + "\n" + about;
            int at = e.Actions.FindIndex(a => (a.Id ?? "").StartsWith("scUiFacUpgrade@", StringComparison.Ordinal));
            string why = StoppedWhy(id);
            for (int i = 0; i < e.Actions.Count; i++)
            {
                FacilityAction a = e.Actions[i];
                if (WorksWhileStopped(a)) continue;           // fix F1 (D3): Enact rationing; Prepare a feast waits
                if (a.Pick != null && a.PickState != null)
                {
                    // fix F1 (review M2 + L4): nothing new starts here, but a pick still stops someone, free - its list opens
                    // while anyone is at it (stop only), and a start is refused with why (StartWhyNot). Fix F2 (re-check N3): read
                    // when asked, so a list left open over a Repair lets a start through again
                    a.StartWhyNot = () => ScFacilityKinds.Stopped(id) ? StoppedWhy(id) : null;
                    bool any = ScFacilityTab.AnyToStop(a);
                    a.Ready = any;
                    a.WhyNot = any ? null : (Func<string>)(() => why);
                    continue;
                }
                a.Ready = false;
                a.WhyNot = () => why;
            }
            if (at >= 0) e.Actions[at] = RepairAction(id);
            else
            {
                e.Actions.Insert(0, RepairAction(id));
                while (e.Actions.Count > 3) e.Actions.RemoveAt(e.Actions.Count - 1);
            }
        }

        /// <summary>The water row's Upkeep fact: "3 Materials a day", "None", or with stopped ones "2 stopped: repair them"
        /// (Bad).</summary>
        public static void WaterFact(FacilityEntry e, Community c)
        {
            int stopped;
            int due = WaterDue(c, out stopped);
            if (stopped > 0) e.Fact("scUiFacUpkeep", string.Format(Localization.Get("scUiFacWaterUpkeepStopped"), stopped, due), ScFacilityTab.Bad);
            else e.Fact("scUiFacUpkeep", due > 0 ? string.Format(Localization.Get("scUiFacUpkeepADay"), due) : Localization.Get("scUiFacUpkeepNone"));
        }

        /// <summary>The water row's About line on upkeep.</summary>
        public static string WaterAbout()
        {
            return string.Format(Localization.Get("scUiFacWaterUpkeepAbout"), Join(ScConfig.WaterUpkeep), RepairCost);
        }

        private static string Join(int[] a)
        {
            return a == null ? "" : string.Join(", ", Array.ConvertAll(a, v => v.ToString(CultureInfo.InvariantCulture)));
        }

        private static int Max(int[] a)
        {
            int m = 0;
            if (a != null) foreach (int v in a) m = Math.Max(m, v);
            return m;
        }

        // ------------------------------------------------------------------ save keys (clients too) ----

        /// <summary>ScRegistry.ParseCommunity: facstop= and facstopw= (an older build ignores both and drops them at its next
        /// save).</summary>
        public static void ParseKey(Community c, string key, string val)
        {
            if (key == KeyRooms)
            {
                c.FacStopped.Clear();
                foreach (string part in (val ?? "").Split(','))
                {
                    string id = part.Trim();
                    if (id.Length > 0) c.FacStopped.Add(id);
                }
            }
            else if (key == KeyWater)
            {
                c.WaterStopped.Clear();
                foreach (string part in (val ?? "").Split(';'))
                {
                    Vector3i v;
                    if (TryVec(part, out v)) c.WaterStopped.Add(v);
                }
            }
        }

        /// <summary>ScRegistry's writer: facstop=id,id and facstopw=x,y,z;x,y,z while any is stopped - to clients too (their tab,
        /// HUD and levels).</summary>
        public static void WriteKeys(Community c, StringBuilder sb)
        {
            if (c.FacStopped.Count > 0)
            {
                var ids = new List<string>(c.FacStopped);
                ids.Sort(StringComparer.Ordinal);
                sb.AppendLine(KeyRooms + "=" + string.Join(",", ids.ToArray()));
            }
            if (c.WaterStopped.Count > 0)
            {
                var ps = new List<Vector3i>(c.WaterStopped);
                ps.Sort(ComparePos);
                var w = new StringBuilder();
                foreach (Vector3i v in ps)
                {
                    if (w.Length > 0) w.Append(';');
                    w.Append(I(v.x)).Append(',').Append(I(v.y)).Append(',').Append(I(v.z));
                }
                sb.AppendLine(KeyWater + "=" + w);
            }
        }

        private static string I(int v) { return v.ToString(CultureInfo.InvariantCulture); }

        private static bool TryVec(string s, out Vector3i v)
        {
            v = Vector3i.zero;
            string[] p = (s ?? "").Trim().Split(',');
            int x, y, z;
            if (p.Length != 3 || !int.TryParse(p[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out x)
                || !int.TryParse(p[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out y)
                || !int.TryParse(p[2].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out z)) return false;
            v = new Vector3i(x, y, z);
            return true;
        }

        // ------------------------------------------------------------------ the console (CHEAT: sc facility upkeep ...) ----

        /// <summary>
        /// sc facility upkeep: every paying room and water source with its level, its upkeep and whether it is stopped, and the
        /// stock; upkeep stop|repair &lt;room|water|all&gt; stops or repairs (free) by hand; upkeep pay runs today's upkeep now,
        /// as the rollover.
        /// </summary>
        public static List<string> ConsoleCmd(List<string> args)
        {
            var o = new List<string>();
            Community c = ScRegistry.Community;
            string verb = args.Count > 0 ? args[0].ToLowerInvariant() : "list";
            string what = args.Count > 1 ? args[1].ToLowerInvariant() : "";
            if (verb == "stop" || verb == "repair")
            {
                bool stop = verb == "stop";
                var rooms = new List<string>();
                if (what == "all") rooms.AddRange(RoomOrder);
                else if (IsRoom(what)) rooms.Add(what);
                bool water = what == "all" || what == "water";
                if (rooms.Count == 0 && !water) { o.Add("usage: sc facility upkeep " + verb + " <kitchen|infirmary|lounge|gym|range|water|all>"); return o; }
                foreach (string id in rooms)
                {
                    // round FB1 fix F1 (review L2): only what pays is stopped (fix F2: by its pieces' level, powered or not)
                    if (stop && DueAt(ScFacilityKinds.Built(id), ScConfig.FacilityUpkeep) <= 0)
                    {
                        o.Add(id + " owes no upkeep at level " + ScFacilityKinds.Built(id) + " - not stopped");
                        continue;
                    }
                    bool changed = stop ? c.FacStopped.Add(id) : c.FacStopped.Remove(id);
                    if (changed) ScKitchen.AfterLevelChange(id);
                    o.Add(id + (changed ? (stop ? " stopped" : " repaired (free)") : stop ? " was already stopped" : " was not stopped"));
                }
                if (water)
                {
                    int n = 0;
                    foreach (WaterSite s in WaterSites(c))
                    {
                        if (stop && !s.Stopped && DueAt(s.Level, ScConfig.WaterUpkeep) > 0) { if (StopWater(c, s)) n++; }
                        else if (!stop && s.Stopped) { c.WaterStopped.Remove(s.Pos); AdjustWater(c, s.Pos, s.Water, +1); n++; }
                    }
                    o.Add(n + " water source(s) " + (stop ? "stopped (those that pay upkeep)" : "repaired (free)"));
                }
                ScRegistry.SaveAtomic();
                ScMorale.Recompute();
            }
            else if (verb == "pay")
            {
                var summary = new StringBuilder();
                Daily(ScCommunity.Today, ScPlayers.Anchor(), summary);
                o.Add("upkeep run now: " + (summary.Length > 0 ? summary.ToString() : "nothing due"));
                ScRegistry.SaveAtomic();
            }
            else if (verb != "list") { o.Add("usage: sc facility upkeep [list | pay | stop <room|water|all> | repair <room|water|all>]"); return o; }
            o.Add("upkeep (FacilityUpkeep " + Join(ScConfig.FacilityUpkeep) + ", WaterUpkeep " + Join(ScConfig.WaterUpkeep) + ", repair " + RepairCost
                  + " materials each); stock " + c.Get(Resource.Materials) + " materials; order: rooms " + string.Join(", ", RoomOrder) + ", then water sources by x, z, y");
            foreach (string id in RoomOrder)
            {
                bool st = ScFacilityKinds.Stopped(id);
                int built = ScFacilityKinds.Built(id);
                // round FB1 fix F2 (user decision D5): the upkeep's level is the pieces' (powered or not, up to the level bought)
                o.Add("  " + id + ": pieces level " + built + " (powered or not, up to the level bought), works at " + ScFacilityKinds.Effective(id)
                      + (st ? ", STOPPED (owes nothing; only Repair starts it)" : ", upkeep " + RoomDue(id) + " a day"));
            }
            foreach (WaterSite s in WaterSites(c))
                o.Add("  water " + s.Pos + " level " + s.Level + " (" + s.Water + " water): " + (s.Stopped ? "STOPPED (no water, owes nothing)" : "upkeep " + DueAt(s.Level, ScConfig.WaterUpkeep) + " a day"));
            int stopped;
            int wdue = WaterDue(c, out stopped);
            o.Add("  total a day: rooms " + RoomsDue() + ", water sources " + wdue + "; " + c.FacStopped.Count + " room(s) and " + stopped + " water source(s) stopped; water made "
                  + c.HomeWater + " a day");
            return o;
        }

        private static int RoomsDue()
        {
            int n = 0;
            foreach (string id in RoomOrder) n += RoomDue(id);
            return n;
        }
    }
}
