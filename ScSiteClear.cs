using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Pathfinding;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>Round RC1: where a runner at her site stands with the building (sc runners, sc run &lt;name&gt; why).</summary>
    public enum SiteState
    {
        /// <summary>Not clearing: the start is checked again every RecheckSeconds (Why says what stops it).</summary>
        None,
        /// <summary>Walking to a spot inside the POI's box (0-XNPCCore plans the clear round her own position).</summary>
        Entering,
        /// <summary>Route A: 0-XNPCCore's own building clear, with her as her own anchor (Patches_SiteClear).</summary>
        Clearing,
        /// <summary>Route B: 0-XNPCCore's loot-here mode pinned inside the POI (no doors, no kills).</summary>
        Looting,
        /// <summary>The clear or the loot is done: she leaves (early, full share).</summary>
        Done,
        /// <summary>
        /// Over for this visit (no progress, the restarts used up): she looks around outside until her site hours end.
        /// </summary>
        Off
    }

    /// <summary>
    /// Round RC1 (2026-12-04): a loaded runner clears and loots her site POI (the user's decisions 1-4). Server only; driven
    /// from ScRunners.OnlineTick (1 Hz) while she is AtSite with her body in the world - offline nothing here runs (her search
    /// is the old abstract one, and her bundles pay for it).
    ///
    /// Route A (a normal runner, Patches_SiteClear.Active): SdcsPoiClearOrder.Write(npc, poi) and she is her own anchor
    /// (Anchors: the swapped HiredByCvar / LeaderEntity calls read it). 0-XNPCCore re-plans every 2 s round the anchor's
    /// position (GetPOIAtPosition), so she is walked inside the POI's box first (Entering), and a run that ends while she
    /// stood outside the box is a lost plan, not a finished one: started again (RunClearRestarts). Route B (a Timid runner,
    /// and every runner while Route A is off): SdcsLootMode 2 with GuardPosition at the POI's center - 0-XNPCCore's
    /// loot-here mode; a pin inside a POI loots the whole POI box (LootJobRules.UsesRangeFilter); its "nothing left" end is
    /// taken by Patches_Craft's LootSdcsHere.Finish prefix (OnLootFinish) instead of 0-XNPCCore's Follow order.
    ///
    /// Supervision: progress is a room done (UAITaskPoiClearSdcs's run, read by reflection), a kill of hers (NoteKill), or
    /// her inventory window's value going up; none for RunClearStallSeconds ends it (Off). Done = she leaves at once with
    /// the full share. Her site hours running out while she still makes progress: ExtendEnd moves the leg's end on in
    /// StepTicks steps, at most RunClearExtendHours past the site's hours. Going offline (GoOffline, an unload): BeforeCapture
    /// ends 0-XNPCCore's run before the snapshot; a re-created body (OnRecreated) has the clear's cvars zeroed before its
    /// first tick, and the next tick starts again if the conditions still hold. While Route A runs she keeps
    /// SdcsSleeperDetected (0-XNPCCore's 20 s "already detected" buff): an unhired body a woken sleeper targets would
    /// otherwise be sent out of the building (LeaveAreaSdcs) and avoid its volumes for 300 s, which also blocks the loot.
    /// </summary>
    public static class ScSiteClear
    {
        private const int TicksPerHour = 1000;
        /// <summary>How far a clear still making progress is let run past the site hours at a time (6 game minutes).</summary>
        public const ulong StepTicks = 100;
        /// <summary>
        /// Real seconds between start checks while she is not clearing (and the log line only when the reason changes).
        /// </summary>
        private const float RecheckSeconds = 30f;
        /// <summary>Real seconds to get inside the POI's box before the start gives up for a while.</summary>
        private const float EnterSeconds = 60f;
        /// <summary>
        /// A run that ended within this many real seconds of her standing outside the box lost its plan (it did not finish).
        /// </summary>
        private const float OutsideGraceSeconds = 3f;
        /// <summary>How far inside the POI's box her walk in aims (blocks from its edge, at most).</summary>
        private const int InsetBlocks = 4;
        /// <summary>0-XNPCCore's "already detected" buff (20 s, no effects).</summary>
        private const string DetectedBuff = "SdcsSleeperDetected";
        private const string LeaderPackage = "SdcsNpcHired", LootPackage = "SdcsNpcLoot";

        private sealed class Site
        {
            public SiteState State;
            public char Route;
            public string Why = "";
            public string LoggedWhy;
            public float NextTry, Since, LastProgress, EnterSince, OutsideAt = -100f, NextProgressLog;
            public ulong LastNow, StartWorld;
            public int Restarts, Rooms, RoomCount, Kills, LoggedRooms = -1, LoggedKills = -1;
            public long WindowMilli, StartMilli, LoggedMilli = -1;
            public Vector3 Entry;
            public int PoiId;
            public char Want;          // the console's route pick ('A', 'B' or 0: the rule's)
        }

        private static readonly Dictionary<int, Site> sites = new Dictionary<int, Site>();
        /// <summary>Route A runners clearing now, by entity id: Patches_SiteClear's swapped calls read it (main thread).</summary>
        private static readonly Dictionary<int, EntityAlive> anchors = new Dictionary<int, EntityAlive>();
        private static readonly Dictionary<int, float> wanderLogAt = new Dictionary<int, float>();
        private static readonly Dictionary<int, int> wanderDropped = new Dictionary<int, int>();
        private static readonly Dictionary<string, int> counters = new Dictionary<string, int>();

        public static void Reset()
        {
            sites.Clear();
            anchors.Clear();
            wanderLogAt.Clear();
            wanderDropped.Clear();
            counters.Clear();
        }

        private static void Count(string what)
        {
            int n;
            counters.TryGetValue(what, out n);
            counters[what] = n + 1;
        }

        public static string Counters()
        {
            if (counters.Count == 0) return "none";
            var parts = new List<string>();
            foreach (var kv in counters) parts.Add(kv.Key + " " + kv.Value);
            return string.Join(", ", parts.ToArray());
        }

        private static Site Get(int id)
        {
            Site s;
            if (!sites.TryGetValue(id, out s)) sites[id] = s = new Site();
            return s;
        }

        // ------------------------------------------------------------------ Patches_SiteClear's reads ----

        /// <summary>Is this entity a runner clearing her site on Route A (her own anchor)?</summary>
        public static bool IsAnchor(int id) { return anchors.ContainsKey(id); }

        /// <summary>The clearing runner's own body (her anchor), or null.</summary>
        public static EntityAlive Anchor(int id)
        {
            EntityAlive e;
            return anchors.TryGetValue(id, out e) && e != null && !e.IsDead() ? e : null;
        }

        /// <summary>
        /// ScNotSiteClearing: 0 while she is clearing (Route A) or looting (Route B) - routeAOnly: Route A only.
        /// </summary>
        public static bool Busy(int id, bool routeAOnly)
        {
            Site s;
            if (!sites.TryGetValue(id, out s)) return false;
            return routeAOnly ? s.State == SiteState.Clearing : s.State == SiteState.Clearing || s.State == SiteState.Looting;
        }

        /// <summary>TravelSC: walking inside the POI's box before the start - the spot to walk to.</summary>
        public static bool EntryGoal(Member m, out Vector3 goal)
        {
            goal = Vector3.zero;
            Site s;
            if (m == null || !sites.TryGetValue(m.Id, out s) || s.State != SiteState.Entering) return false;
            goal = s.Entry;
            return true;
        }

        // ------------------------------------------------------------------ the rules (pure where they can be) ----

        /// <summary>
        /// The bundles of a site visit (the user's decision 2): her usual floor(Yield x share), less the part of her site time she
        /// spent clearing or looting - the looted items pay for that. share is LeaveSite's (1 a full visit or an early finish, the
        /// part done for a recall); the clear's part is clearTicks of the site's own siteTicks, so a recall after clearing the
        /// whole time she was there brings no bundles, and an extended clear (past the site's hours) none either. clearTicks 0 =
        /// exactly the old rule.
        /// </summary>
        public static int Bundles(float yield, float share, ulong clearTicks, ulong siteTicks)
        {
            float part = Mathf.Clamp01(share);
            if (clearTicks > 0UL) part = siteTicks == 0UL ? 0f : Mathf.Max(0f, part - clearTicks / (float)siteTicks);
            return (int)Math.Floor(Math.Max(0f, yield) * part + 1e-4f);   // the epsilon: float noise
        }

        /// <summary>
        /// The user's decision 3: her site hours ran out while the clear still makes progress - the leg's new end (true), at most
        /// extendHours past the site's own hours, StepTicks at a time so a clear that stops making progress ends within a step.
        /// False: she leaves now.
        /// </summary>
        public static bool ExtendEnd(ulong legStart, ulong now, float siteHours, float extendHours, bool progressing, out ulong newEnd)
        {
            newEnd = now;
            if (!progressing || !(extendHours > 0f)) return false;
            ulong cap = legStart + (ulong)Mathf.RoundToInt(Mathf.Max(0f, siteHours + extendHours) * TicksPerHour);
            if (now >= cap) return false;
            newEnd = Math.Min(cap, now + StepTicks);
            return true;
        }

        /// <summary>0-XNPCCore's whole budget for one run in world ticks (run + sweep + final pass grace) - its time-up.</summary>
        private static ulong BudgetTicks()
        {
            float secs = ReadFloat("PoiClearRunGiveUpSeconds", 600f) + ReadFloat("PoiClearSweepGiveUpSeconds", 180f) + ReadFloat("PoiClearFinalPassGraceSeconds", 30f);
            int inc = GameStats.GetInt(EnumGameStats.TimeOfDayIncPerSec);
            return (ulong)Math.Max(0f, secs * Math.Max(1, inc));
        }

        /// <summary>Is she inside this POI's box (0-XNPCCore's own test: GetPOIAtPosition of her position)?</summary>
        public static bool Inside(World w, PrefabInstance pi, Vector3 pos)
        {
            if (w == null || pi == null) return false;
            PrefabInstance at = w.GetPOIAtPosition(pos);
            return at != null && at.id == pi.id;
        }

        /// <summary>Why this POI is never cleared by a runner (the lead's defaults), or null.</summary>
        public static string PoiRefusal(World w, PrefabInstance pi)
        {
            if (pi == null) return "her site has no POI";
            if (pi.lockInstance != null && pi.lockInstance.IsLocked) return "a player has an active quest for this POI";
            if ((pi.prefab != null && pi.prefab.bTraderArea)
                || (w != null && w.IsWithinTraderArea(pi.boundingBoxPosition, pi.boundingBoxPosition + pi.boundingBoxSize))) return "a trader area";
            if (ScEnclaves.IsEnclavePoi(pi) || ScEnclaves.Holding(pi) != null) return "an enclave's POI";
            if (ScOutposts.IsOutpostPoiKey(pi.boundingBoxPosition)) return "one of your outposts";
            Vector3i key = pi.boundingBoxPosition;
            foreach (Band b in ScRegistry.Bands)
            {
                if (b == null) continue;
                if (b.To == key || b.From == key) return "a band's POI (" + (b.Name.Length > 0 ? b.Name : "band " + b.Id) + ")";
                if (b.Camped && ScRunners.InsideXZ(pi, b.CampAt, 8)) return "a band camps there";
            }
            return null;
        }

        /// <summary>
        /// 0-XNPCCore's start check's room test (SdcsPoiClearOrder.StartCheck): a sleeper volume the clear counts - not a trigger
        /// volume, and not cleared (or cleared and kept for its loot, 0-XNPCCore's PoiClearLootRooms).
        /// </summary>
        public static bool HasCountedRoom(PrefabInstance pi)
        {
            if (pi == null || pi.sleeperVolumes == null) return false;
            bool lootRooms = ReadBool("PoiClearLootRooms", true);
            foreach (SleeperVolume v in pi.sleeperVolumes)
            {
                if (v == null) continue;
                var f = new NPCSdcsCharacters.Pure.PoiClearRules.VolumeFacts
                {
                    IsTrigger = v.IsTrigger, IsTriggerAndNoRespawn = v.IsTriggerAndNoRespawn, WasCleared = v.wasCleared,
                    IsSpawned = v.isSpawned, AliveCount = v.GetAliveCount()
                };
                var why = NPCSdcsCharacters.Pure.PoiClearRules.Skip(f);
                if (why == NPCSdcsCharacters.Pure.PoiClearRules.SkipReason.None
                    || NPCSdcsCharacters.Pure.PoiClearRules.KeepClearedForLoot(why, lootRooms)) return true;
            }
            return false;
        }

        /// <summary>
        /// Why she does not clear or loot now (null: she may), and the route she would take: A a full clear, B loot only
        /// (a Timid runner, Route A off, a POI with no room to clear, the console's pick).
        /// </summary>
        public static string WhyNot(Member m, EntityAlive npc, out char route)
        {
            route = 'A';
            if (!ScConfig.RunSiteClear) return "RunSiteClear is off";
            if (!ScCommunity.IsHost) return "not the server";
            if (m == null || m.Status != MemberStatus.OnRun) return "not on a supply run";
            if (m.RunLeg != RunLeg.AtSite) return "not at her site (" + m.RunLeg + ")";
            if (m.Offline || npc == null || npc.IsDead()) return "her body is not in the world";
            if (ScRunners.Pinned(m)) return "she radios for help (pinned)";
            if (m.RunHurt) return "she gave the job up hurt";
            if (ScMining.IsDig(m)) return "a mining run (no building)";
            World w = npc.world ?? ScCommunity.World;
            PrefabInstance pi = ScRunners.Dest(m);
            string poi = PoiRefusal(w, pi);
            if (poi != null) return poi;
            Site s = Get(m.Id);
            bool timid = ScTraits.IsTimid(m) || (npc.Buffs != null && npc.Buffs.GetCustomVar("$Timid") >= 1f);
            route = s.Want != 0 ? s.Want : timid || !Patches_SiteClear.Active ? 'B' : 'A';
            if (route == 'A' && !HasCountedRoom(pi)) route = 'B';                     // nothing to clear: loot what is there
            if (route == 'A' && (npc.AIPackages == null || !npc.AIPackages.Contains(LeaderPackage))) route = 'B';
            if (route == 'B' && (npc.AIPackages == null || !npc.AIPackages.Contains(LootPackage)))
                return "her AI has no 0-XNPCCore clear or loot actions (" + LeaderPackage + ", " + LootPackage + ")";
            if (s.Restarts > ScConfig.RunClearRestarts) return "the restarts are used up (" + ScConfig.RunClearRestarts + ")";
            return null;
        }

        /// <summary>
        /// The radio's arrival line (EnterSite): will she go in? The POI-level rules only (she may be offline now).
        /// </summary>
        public static bool GoesIn(Member m)
        {
            if (!ScConfig.RunSiteClear || m == null || ScMining.IsDig(m) || m.RunDistress) return false;
            PrefabInstance pi = ScRunners.Dest(m);
            return pi != null && PoiRefusal(ScCommunity.World, pi) == null;
        }

        // ------------------------------------------------------------------ the tick ----

        /// <summary>
        /// ScRunners.OnlineTick, AtSite, her body in the world (1 Hz). True: the clear or the loot is done - she leaves now with
        /// the full share (the caller's LeaveSite).
        /// </summary>
        public static bool Tick(World w, EntityPlayer player, Member m, EntityAlive npc, ulong now, float t)
        {
            Site s = Get(m.Id);
            try
            {
                // a pause or a frozen world never counts more than an hour at once
                if (s.LastNow > 0UL && now > s.LastNow && (s.State == SiteState.Clearing || s.State == SiteState.Looting))
                    m.RunClearTicks += Math.Min(now - s.LastNow, (ulong)TicksPerHour);
                s.LastNow = now;
                PrefabInstance pi = ScRunners.Dest(m);
                if (s.State == SiteState.Clearing || s.State == SiteState.Looting)
                {
                    if (ScRunners.Pinned(m) || m.RunHurt || !ScConfig.RunSiteClear)
                    {
                        // pinned (sc distress): stopped, and started again once she is safe; hurt: she is on her way home
                        bool pinned = ScRunners.Pinned(m);
                        End(m, npc, s, pinned ? "she radios for help" : m.RunHurt ? "she gave the job up hurt" : "RunSiteClear is off", pinned ? SiteState.None : SiteState.Off);
                        return false;
                    }
                    if (pi != null && !Inside(w, pi, npc.position)) s.OutsideAt = t;
                    Progress(m, npc, s, t);
                    return s.State == SiteState.Clearing ? TickClearing(w, m, npc, pi, s, now, t) : TickLooting(m, npc, pi, s, t);
                }
                if (s.State == SiteState.Done || s.State == SiteState.Off) return s.State == SiteState.Done;
                if (s.State == SiteState.Entering)
                {
                    if (Inside(w, pi, npc.position)) { TryStart(w, m, npc, s, now, t, "inside the building"); return false; }
                    if (t - s.EnterSince > EnterSeconds)
                    {
                        s.State = SiteState.None;
                        s.NextTry = t + RecheckSeconds;
                        Note(m, s, "she could not get inside the POI's box in " + EnterSeconds.ToString("0") + " s");
                        Count("enter-timeout");
                    }
                    return false;
                }
                if (t < s.NextTry) return false;
                s.NextTry = t + RecheckSeconds;
                TryStart(w, m, npc, s, now, t, s.Restarts > 0 ? "again (" + s.Restarts + " of " + ScConfig.RunClearRestarts + ")" : "loaded at her site");
            }
            catch (Exception e)
            {
                ScLog.Once("site-clear-tick", e);
            }
            return false;
        }

        /// <summary>Checks and starts (or walks her inside first). The console's start too (why: the console).</summary>
        private static void TryStart(World w, Member m, EntityAlive npc, Site s, ulong now, float t, string why)
        {
            char route;
            string no = WhyNot(m, npc, out route);
            if (no != null) { s.State = SiteState.None; Note(m, s, no); return; }
            PrefabInstance pi = ScRunners.Dest(m);
            if (!Inside(w, pi, npc.position))
            {
                if (s.State != SiteState.Entering)
                {
                    s.State = SiteState.Entering;
                    s.EnterSince = t;
                    s.Entry = EntrySpot(w, pi, npc.position);
                    ScRunners.S(m.Id).HasWaypoint = false;
                    ScLog.Out(m.Name + " walks into " + m.RunDestName + " to " + (route == 'A' ? "clear" : "loot") + " it (route " + route + ") - first to "
                              + World.worldToBlockPos(s.Entry) + ", inside the POI's box");
                }
                return;
            }
            if (route == 'A') StartA(m, npc, pi, s, now, t, why);
            else StartB(m, npc, pi, s, now, t, why);
        }

        private static void StartA(Member m, EntityAlive npc, PrefabInstance pi, Site s, ulong now, float t, string why)
        {
            ScRunLoot.StartLedger(m);
            if (SdcsLootMode.Mode(npc) != 0) SdcsLootMode.Clear(npc);
            ClearAvoidBoxes(npc);
            if (npc.Buffs != null && !npc.Buffs.HasBuff(DetectedBuff)) npc.Buffs.AddBuff(DetectedBuff);
            anchors[npc.entityId] = npc;
            SdcsPoiClearOrder.Write(npc, pi.id);
            Begin(m, npc, s, SiteState.Clearing, 'A', pi, now, t);
            if (npc.getNavigator() != null) npc.getNavigator().clearPath();
            int free = ScJobs.WindowFreeSlots(npc);
            ScLog.Out(m.Name + " starts clearing " + m.RunDestName + " (route A: 0-XNPCCore's building clear, her own anchor; " + why + ")"
                      + (free == 0 ? " - her inventory window is full: she clears but loots nothing" : ""));
            Count("start-a");
        }

        private static void StartB(Member m, EntityAlive npc, PrefabInstance pi, Site s, ulong now, float t, string why)
        {
            ScRunLoot.StartLedger(m);
            Vector3i a = pi.boundingBoxPosition, sz = pi.boundingBoxSize;
            // one pin inside the POI: 0-XNPCCore's loot-here scan then takes the whole POI's box (no range filter)
            float y = Mathf.Clamp(npc.position.y, a.y, a.y + sz.y - 1);
            Vector3 pin = new Vector3(a.x + sz.x * 0.5f, y, a.z + sz.z * 0.5f);
            if (!Inside(npc.world, pi, pin)) pin = npc.position;
            ScNpc.SetGuard(npc, pin, pin);
            npc.Buffs.SetCustomVar(SdcsLootMode.CvarName, 2f);
            Begin(m, npc, s, SiteState.Looting, 'B', pi, now, t);
            string reason = s.Want == 'B' ? "the console's pick" : ScTraits.IsTimid(m) ? "Timid: loot only" : !Patches_SiteClear.Active ? "Route A is off" : "no room to clear";
            ScLog.Out(m.Name + " starts looting " + m.RunDestName + " (route B: 0-XNPCCore's loot-here mode, no doors, no kills; " + reason + "; " + why + ")");
            Count("start-b");
        }

        private static void Begin(Member m, EntityAlive npc, Site s, SiteState st, char route, PrefabInstance pi, ulong now, float t)
        {
            s.State = st;
            s.Route = route;
            s.Since = t;
            s.LastProgress = t;
            s.StartWorld = now;
            s.PoiId = pi.id;
            s.Rooms = s.RoomCount = 0;
            s.LoggedRooms = s.LoggedKills = -1;
            s.LoggedMilli = -1;
            s.StartMilli = s.WindowMilli = ScRunLoot.WindowMilli(m.Id);
            s.OutsideAt = -100f;
            s.Why = "";
            s.LoggedWhy = null;
            ScRunners.S(m.Id).HasWaypoint = false;
        }

        private static bool TickClearing(World w, Member m, EntityAlive npc, PrefabInstance pi, Site s, ulong now, float t)
        {
            anchors[npc.entityId] = npc;
            if (npc.Buffs != null && !npc.Buffs.HasBuff(DetectedBuff)) npc.Buffs.AddBuff(DetectedBuff);
            if (SdcsPoiClearOrder.PoiId(npc) > 0)
            {
                if (t - s.LastProgress > ScConfig.RunClearStallSeconds)
                {
                    End(m, npc, s, "no progress in " + ScConfig.RunClearStallSeconds.ToString("0") + " s", SiteState.Off);
                    Count("stalled");
                }
                return false;
            }
            // 0-XNPCCore ended the run: done, its time-up, or a plan that lost the POI (she stood outside the box)
            anchors.Remove(npc.entityId);
            bool timeUp = now >= s.StartWorld && now - s.StartWorld + 2UL * (ulong)Math.Max(1, GameStats.GetInt(EnumGameStats.TimeOfDayIncPerSec)) >= BudgetTicks();
            bool lost = t - s.OutsideAt <= OutsideGraceSeconds;
            if (!timeUp && !lost)
            {
                s.State = SiteState.Done;
                ScLog.Out(m.Name + " finished clearing " + m.RunDestName + " (" + Summary(s, t) + ") - she leaves now, early, with the full share");
                Count("done-a");
                return true;
            }
            string why = timeUp ? "0-XNPCCore's own time limit ran out" : "she stepped out of the POI's box (0-XNPCCore's plan lost it)";
            Restart(m, npc, s, t, why);
            return false;
        }

        private static bool TickLooting(Member m, EntityAlive npc, PrefabInstance pi, Site s, float t)
        {
            if (SdcsLootMode.Mode(npc) != 2)
            {
                // the loot-here mode went (0-XNPCCore or another order cleared it, not "nothing left": that is OnLootFinish)
                End(m, npc, s, "the loot-here mode was cleared", SiteState.Off);
                return false;
            }
            if (t - s.LastProgress > ScConfig.RunClearStallSeconds)
            {
                End(m, npc, s, "no progress in " + ScConfig.RunClearStallSeconds.ToString("0") + " s", SiteState.Off);
                Count("stalled");
            }
            return false;
        }

        private static void Restart(Member m, EntityAlive npc, Site s, float t, string why)
        {
            s.Restarts++;
            if (s.Restarts > ScConfig.RunClearRestarts)
            {
                End(m, npc, s, why + " - the restarts are used up (" + ScConfig.RunClearRestarts + ")", SiteState.Off);
                Count("restarts-used-up");
                return;
            }
            ScLog.Out(m.Name + "'s clear of " + m.RunDestName + " ended early (" + why + "; " + Summary(s, t) + ") - she starts again ("
                      + s.Restarts + " of " + ScConfig.RunClearRestarts + ")");
            Clean(npc);
            s.State = SiteState.None;
            s.NextTry = t + 2f;
            Count("restart");
        }

        /// <summary>Ends her clear or loot for this visit (state Off, or None to be started again) and says why once.</summary>
        private static void End(Member m, EntityAlive npc, Site s, string why, SiteState next)
        {
            float t = Time.unscaledTime;
            string what = s.State == SiteState.Looting ? "looting" : "clearing";
            bool was = s.State == SiteState.Clearing || s.State == SiteState.Looting || s.State == SiteState.Entering;
            Clean(npc);
            if (npc != null) anchors.Remove(npc.entityId);
            anchors.Remove(m.Id);
            if (was) ScLog.Out(m.Name + " stops " + what + " " + m.RunDestName + " (" + why + "; " + Summary(s, t) + ")");
            s.State = next;
            s.Why = why;
            s.LoggedWhy = why;
            s.NextTry = t + RecheckSeconds;
        }

        /// <summary>0-XNPCCore's run (A) or loot-here mode (B) off her body, and the leftovers of both.</summary>
        private static void Clean(EntityAlive npc)
        {
            if (npc == null || npc.Buffs == null) return;
            try
            {
                // the two-argument Clear: a null say key - no say line, no tooltip
                if (SdcsPoiClearOrder.PoiId(npc) > 0) SdcsPoiClearOrder.Clear(npc, "SurvivorCommunity: a runner's site clear ended");
                if (npc.Buffs.GetCustomVar(SdcsPoiClearOrder.LootCvar) > 0f) npc.Buffs.SetCustomVar(SdcsPoiClearOrder.LootCvar, 0f);
                if (SdcsLootMode.Mode(npc) == 2)
                {
                    SdcsLootMode.Clear(npc);
                    ScNpc.SetGuard(npc, Vector3.zero, Vector3.zero);
                }
            }
            catch (Exception e) { ScLog.Once("site-clear-clean", e); }
        }

        /// <summary>A note of why she is not clearing: kept for sc runners, logged when it changes.</summary>
        private static void Note(Member m, Site s, string why)
        {
            s.Why = why;
            if (s.LoggedWhy == why) return;
            s.LoggedWhy = why;
            ScLog.Out(m.Name + " does not clear " + m.RunDestName + ": " + why);
        }

        // ------------------------------------------------------------------ progress ----

        private static void Progress(Member m, EntityAlive npc, Site s, float t)
        {
            int rooms, count;
            if (s.State == SiteState.Clearing && RunRooms(npc.entityId, out rooms, out count))
            {
                if (rooms > s.Rooms) s.LastProgress = t;
                s.Rooms = rooms;
                s.RoomCount = count;
            }
            long milli = ScRunLoot.WindowMilli(m.Id);
            if (milli > s.WindowMilli) s.LastProgress = t;
            s.WindowMilli = milli;
            if (t < s.NextProgressLog) return;
            if (s.Rooms == s.LoggedRooms && s.Kills == s.LoggedKills && s.WindowMilli == s.LoggedMilli) return;
            s.NextProgressLog = t + 30f;
            s.LoggedRooms = s.Rooms;
            s.LoggedKills = s.Kills;
            s.LoggedMilli = s.WindowMilli;
            ScLog.Out(m.Name + " " + (s.State == SiteState.Clearing ? "clearing" : "looting") + " " + m.RunDestName + ": " + Summary(s, t));
        }

        /// <summary>A kill of hers (ScSkills.OnEntityKilled): progress while she clears or loots.</summary>
        public static void NoteKill(Member m, Entity killed)
        {
            Site s;
            if (m == null || killed == null || !sites.TryGetValue(m.Id, out s)) return;
            if (s.State != SiteState.Clearing && s.State != SiteState.Looting) return;
            s.Kills++;
            s.LastProgress = Time.unscaledTime;
        }

        private static string Summary(Site s, float t)
        {
            long gain = Math.Max(0L, s.WindowMilli - s.StartMilli);
            return (s.Route == 'A' ? "rooms " + s.Rooms + "/" + s.RoomCount + ", " : "") + "kills " + s.Kills + ", looted "
                   + ScCategories.PointsText(gain) + " points into her inventory, " + (t - s.Since).ToString("0") + " s";
        }

        // ------------------------------------------------------------------ 0-XNPCCore reads (reflection, bound once) ----

        private static bool readBound;
        private static FieldInfo runsField, doneRoomsField, roomCountField, avoidField;

        private static void BindReads()
        {
            if (readBound) return;
            readBound = true;
            try
            {
                const BindingFlags A = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                Type task = typeof(SdcsPoiClearOrder).Assembly.GetType("UAI.UAITaskPoiClearSdcs", false);
                Type run = task != null ? task.GetNestedType("Run", BindingFlags.NonPublic | BindingFlags.Public) : null;
                runsField = task != null ? task.GetField("s_runs", A) : null;
                doneRoomsField = run != null ? run.GetField("DoneRooms", A) : null;
                roomCountField = run != null ? run.GetField("RoomCount", A) : null;
                avoidField = typeof(AvatarSdcsNpcController).GetField("sdcsSleeperAvoidBoxes", A);
                if (runsField == null || doneRoomsField == null || roomCountField == null)
                    ScLog.Warn("site clear: 0-XNPCCore's clear run is not readable (UAITaskPoiClearSdcs.s_runs / Run.DoneRooms / Run.RoomCount) - progress counts kills and loot only");
                if (avoidField == null)
                    ScLog.Warn("site clear: 0-XNPCCore's sleeper avoid boxes are not readable - a volume she was chased from before the clear stays avoided for 300 s");
            }
            catch (Exception e) { ScLog.Once("site-clear-bind", e); }
        }

        /// <summary>Rooms done and in the plan of her 0-XNPCCore run (false: no run yet, or not readable).</summary>
        private static bool RunRooms(int id, out int rooms, out int count)
        {
            rooms = count = 0;
            BindReads();
            if (runsField == null || doneRoomsField == null || roomCountField == null) return false;
            try
            {
                var runs = runsField.GetValue(null) as IDictionary;
                object run = runs != null && runs.Contains(id) ? runs[id] : null;
                if (run == null) return false;
                var done = doneRoomsField.GetValue(run) as ICollection;
                rooms = done != null ? done.Count : 0;
                count = (int)roomCountField.GetValue(run);
                return true;
            }
            catch (Exception e) { ScLog.Once("site-clear-rooms", e); return false; }
        }

        /// <summary>
        /// The volumes 0-XNPCCore's sleeper detection told her to avoid (300 s, it blocks the loot there): forgotten.
        /// </summary>
        private static void ClearAvoidBoxes(EntityAlive npc)
        {
            BindReads();
            if (avoidField == null || npc == null || npc.emodel == null) return;
            try
            {
                var c = npc.emodel.avatarController as AvatarSdcsNpcController;
                var list = c != null ? avoidField.GetValue(c) as IList : null;
                if (list != null && list.Count > 0) { list.Clear(); Count("avoid-boxes-cleared"); }
            }
            catch (Exception e) { ScLog.Once("site-clear-avoid", e); }
        }

        private static float ReadFloat(string prop, float fallback)
        {
            try
            {
                PropertyInfo p = typeof(AvatarSdcsNpcController).GetProperty(prop, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                object v = p != null ? p.GetValue(null, null) : null;
                return v is float ? (float)v : fallback;
            }
            catch (Exception) { return fallback; }
        }

        private static bool ReadBool(string prop, bool fallback)
        {
            try
            {
                PropertyInfo p = typeof(AvatarSdcsNpcController).GetProperty(prop, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                object v = p != null ? p.GetValue(null, null) : null;
                return v is bool ? (bool)v : fallback;
            }
            catch (Exception) { return fallback; }
        }

        // ------------------------------------------------------------------ the run's other moments ----

        /// <summary>
        /// ScRunners.OnlineTick, AtSite, her site hours ran out: a clear still making progress goes on (the leg's end moved,
        /// true); else false - she leaves.
        /// </summary>
        public static bool Extend(Member m, ulong now)
        {
            Site s;
            if (m == null || !sites.TryGetValue(m.Id, out s)) return false;
            bool active = s.State == SiteState.Clearing || s.State == SiteState.Looting;
            bool progressing = active && Time.unscaledTime - s.LastProgress <= ScConfig.RunClearStallSeconds;
            ulong end;
            if (!ExtendEnd(m.LegStart, now, ScRunners.SiteHours(m), ScConfig.RunClearExtendHours, progressing, out end)) return false;
            bool first = m.LegEnd <= m.LegStart + (ulong)Mathf.RoundToInt(ScRunners.SiteHours(m) * TicksPerHour);
            m.LegEnd = end;
            if (first) { ScLog.Out(m.Name + "'s site hours ran out mid-clear while she still makes progress - she stays on, up to "
                                   + ScConfig.RunClearExtendHours.ToString("0.##", CultureInfo.InvariantCulture) + " game hour(s) more"); Count("extended"); }
            return true;
        }

        /// <summary>ScRunners.ClearRun: the run is over - her site state forgotten (LeaveSite already ended any clear).</summary>
        public static void Forget(int id)
        {
            sites.Remove(id);
            anchors.Remove(id);
            wanderLogAt.Remove(id);
            wanderDropped.Remove(id);
        }

        /// <summary>
        /// ScRunners.LeaveSite: the visit is over - 0-XNPCCore's run or mode off her body (online), the state forgotten.
        /// </summary>
        public static void OnLeaveSite(Member m)
        {
            if (m == null) return;
            Site s;
            if (sites.TryGetValue(m.Id, out s))
            {
                EntityAlive npc = m.Offline ? null : ScCommunity.FindNpc(m.Id);
                if (s.State == SiteState.Clearing || s.State == SiteState.Looting || s.State == SiteState.Entering) End(m, npc, s, "she leaves the site", SiteState.Done);
                sites.Remove(m.Id);
            }
            anchors.Remove(m.Id);
        }

        /// <summary>
        /// ScRunners.GoOffline and the unload capture, BEFORE the snapshot: 0-XNPCCore's run (or loot-here mode) off her body,
        /// so the snapshot never holds a clear; the next re-create starts again if the conditions still hold.
        /// </summary>
        public static void BeforeCapture(Member m, EntityAlive npc)
        {
            if (m == null || npc == null) return;
            Site s;
            if (sites.TryGetValue(m.Id, out s) && (s.State == SiteState.Clearing || s.State == SiteState.Looting || s.State == SiteState.Entering))
            {
                End(m, npc, s, "she went offline", SiteState.None);
                s.NextTry = 0f;
            }
            else Clean(npc);
            anchors.Remove(npc.entityId);
        }

        /// <summary>
        /// ScRunners.Materialize: a body re-created from a snapshot (a periodic one may hold a clear: a crash) - the clear's
        /// cvars zeroed before its first tick, so 0-XNPCCore never ends it with "saved before a load" (and its line).
        /// </summary>
        public static void OnRecreated(Member m, EntityAlive e, int oldId)
        {
            if (m == null || e == null || e.Buffs == null) return;
            try
            {
                bool had = SdcsPoiClearOrder.PoiId(e) > 0 || SdcsLootMode.Mode(e) == 2;
                if (SdcsPoiClearOrder.PoiId(e) > 0)
                {
                    e.Buffs.SetCustomVar(SdcsPoiClearOrder.IdCvar, 0f);
                    if (e.Buffs.HasCustomVar(SdcsPoiClearOrder.AtCvar)) e.Buffs.RemoveCustomVar(SdcsPoiClearOrder.AtCvar);
                }
                if (e.Buffs.GetCustomVar(SdcsPoiClearOrder.LootCvar) > 0f) e.Buffs.SetCustomVar(SdcsPoiClearOrder.LootCvar, 0f);
                if (SdcsLootMode.Mode(e) == 2) { SdcsLootMode.Clear(e); ScNpc.SetGuard(e, Vector3.zero, Vector3.zero); }
                if (had) ScLog.Out(m.Name + "'s body came back holding a site clear (a snapshot taken mid-clear) - its cvars zeroed; it starts again if it still may");
            }
            catch (Exception ex) { ScLog.Once("site-clear-recreated", ex); }
            Site s;
            if (sites.TryGetValue(oldId, out s)) { sites.Remove(oldId); s.State = SiteState.None; s.NextTry = 0f; sites[m.Id] = s; }
            anchors.Remove(oldId);
        }

        /// <summary>
        /// Patches_Craft's SdcsLootHere.Finish prefix: Route B's "nothing left" (or a full pack) - done, she leaves; 0-XNPCCore's
        /// Follow order, its line and its teleport to a leader are skipped. False: not hers (0-XNPCCore's own Finish runs).
        /// </summary>
        public static bool OnLootFinish(Member m, EntityAlive npc, string lineId, string reason)
        {
            Site s;
            if (m == null || npc == null || !sites.TryGetValue(m.Id, out s) || s.State != SiteState.Looting) return false;
            float t = Time.unscaledTime;
            Clean(npc);
            s.State = SiteState.Done;
            ScLog.Out(m.Name + " finished looting " + m.RunDestName + " (" + (reason ?? lineId ?? "done") + "; " + Summary(s, t) + ") - she leaves now, early, with the full share");
            Count("done-b");
            return true;
        }

        // ------------------------------------------------------------------ console ----

        /// <summary>
        /// sc run &lt;name&gt; clear [a|b|stop]: start now (the route the rules pick, or the one given), or stop.
        /// </summary>
        public static string ConsoleStart(Member m, string arg)
        {
            World w = ScCommunity.World;
            EntityAlive npc = m == null || m.Offline ? null : ScCommunity.FindNpc(m.Id);
            if (m == null) return "nobody";
            Site s = Get(m.Id);
            string a = (arg ?? "").Trim().ToLowerInvariant();
            if (a == "stop")
            {
                if (s.State != SiteState.Clearing && s.State != SiteState.Looting && s.State != SiteState.Entering) return m.Name + " is not clearing (" + s.State + ")";
                End(m, npc, s, "the console", SiteState.Off);
                return m.Name + " stops (sc run " + m.Name + " clear starts again)";
            }
            s.Want = a == "a" ? 'A' : a == "b" ? 'B' : (char)0;
            if (s.State == SiteState.Clearing || s.State == SiteState.Looting) return m.Name + " is already " + (s.State == SiteState.Clearing ? "clearing" : "looting") + " (" + Summary(s, Time.unscaledTime) + ")";
            if (npc == null) return m.Name + " is offline - come near her site so her body is in the world";
            s.Restarts = Math.Min(s.Restarts, ScConfig.RunClearRestarts);
            s.State = SiteState.None;
            s.LoggedWhy = null;
            TryStart(w, m, npc, s, w != null ? w.worldTime : 0UL, Time.unscaledTime, "the console");
            return m.Name + ": " + State(m);
        }

        /// <summary>sc runners and sc run &lt;name&gt; why: her site state in a few words.</summary>
        public static string State(Member m)
        {
            if (m == null) return "";
            Site s;
            sites.TryGetValue(m.Id, out s);
            float t = Time.unscaledTime;
            string st = s == null ? "not checked yet" : s.State == SiteState.Clearing ? "CLEARING (route A, " + Summary(s, t) + ")"
                      : s.State == SiteState.Looting ? "LOOTING (route B, " + Summary(s, t) + ")"
                      : s.State == SiteState.Entering ? "walking inside to start (" + (t - s.EnterSince).ToString("0") + " s)"
                      : s.State == SiteState.Done ? "done"
                      : s.State == SiteState.Off ? "over for this visit (" + s.Why + ")"
                      : "not clearing" + (s.Why.Length > 0 ? " (" + s.Why + ")" : "");
            return st + (s != null && s.Restarts > 0 ? ", restarts " + s.Restarts : "") + ", cleared " + (m.RunClearTicks / (float)TicksPerHour).ToString("0.00") + " h";
        }

        /// <summary>sc run &lt;name&gt; why: every rule, now.</summary>
        public static string Why(Member m)
        {
            EntityAlive npc = m == null || m.Offline ? null : ScCommunity.FindNpc(m.Id);
            char route;
            string no = WhyNot(m, npc, out route);
            return (no != null ? "would not start: " + no : "may start, route " + route) + "; state: " + State(m) + "; Route A " + Patches_SiteClear.State
                   + "; ledger " + (m.RunLedger == null ? "none" : "[" + m.RunLedger + "]") + "; counters: " + Counters();
        }

        // ------------------------------------------------------------------ the idle wander (the user's decision 4) ----

        /// <summary>
        /// Her idle spot at a POI when she is not clearing: outside the building only - a standable spot 3 to 6 m outside the
        /// POI's box, on the side she came in by (within about 15 m of it along the edge), that the path graph says she can
        /// reach (Reachable; no graph there: tried, the watchdog drops it after 40 s). None of eight: the one spot by the
        /// entrance (EntranceSpot), else where she stands.
        /// </summary>
        public static Vector3 WanderOutside(World w, EntityAlive self, Member m, PrefabInstance pi)
        {
            Vector3i a = pi.boundingBoxPosition, sz = pi.boundingBoxSize;
            Vector3 entrance = ScRunners.C(m.RunSite != Vector3i.zero ? m.RunSite : m.LegTo);
            GameRandom r = self.rand ?? w.GetGameRandom();
            float u0 = PerimeterParam(a, sz, entrance), per = Perimeter(a, sz, 4.5f);
            float span = per > 0f ? Mathf.Min(1f, 30f / per) : 1f;
            int dropped = 0;
            for (int i = 0; i < 8; i++)
            {
                float u = u0 + (r.RandomFloat - 0.5f) * span;
                Vector3 p = RingPoint(a, sz, u - Mathf.Floor(u), 3f + r.RandomFloat * 3f);
                int y;
                if (!ScRunners.GroundSpot(w, Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z), out y)) continue;
                Vector3 spot = new Vector3(Mathf.Floor(p.x) + 0.5f, y, Mathf.Floor(p.z) + 0.5f);
                if (!OutsideBox(a, sz, spot, 1)) continue;
                if (Reachable(self.position, spot) == 0) { dropped++; continue; }
                NoteDropped(m, dropped);
                return spot;
            }
            NoteDropped(m, dropped);
            Vector3 e;
            if (EntranceSpot(w, a, sz, entrance, out e) && Reachable(self.position, e) != 0) return e;
            return self.position;
        }

        /// <summary>
        /// Where she walks to before the clear starts: the footprint cell nearest her, moved up to InsetBlocks toward the
        /// footprint's middle (a walk "arrives" within RunArriveRadius 2.5 m, which on the edge cell itself can stop her just
        /// outside the box), on standable ground; else the edge cell (ScRunners.EdgeNearest).
        /// </summary>
        public static Vector3 EntrySpot(World w, PrefabInstance pi, Vector3 from)
        {
            Vector3 edge = ScRunners.EdgeNearest(w, pi, from);
            Vector3i a = pi.boundingBoxPosition, sz = pi.boundingBoxSize;
            Vector3 mid = new Vector3(a.x + sz.x * 0.5f, edge.y, a.z + sz.z * 0.5f);
            for (int inset = InsetBlocks; inset >= 1; inset--)
            {
                Vector3 p = Vector3.MoveTowards(edge, mid, inset);
                int y;
                if (w != null && ScRunners.GroundSpot(w, Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z), out y))
                {
                    Vector3 spot = new Vector3(Mathf.Floor(p.x) + 0.5f, y, Mathf.Floor(p.z) + 0.5f);
                    if (Inside(w, pi, spot + Vector3.up * 0.1f)) return spot;
                }
            }
            return edge;
        }

        /// <summary>
        /// The one spot by the entrance: 3 m outside the box, straight out from the edge point nearest where she came in.
        /// </summary>
        public static bool EntranceSpot(World w, Vector3i a, Vector3i sz, Vector3 entrance, out Vector3 spot)
        {
            spot = Vector3.zero;
            Vector3 p = RingPoint(a, sz, PerimeterParam(a, sz, entrance), 3f);
            int y;
            if (!ScRunners.GroundSpot(w, Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z), out y)) return false;
            spot = new Vector3(Mathf.Floor(p.x) + 0.5f, y, Mathf.Floor(p.z) + 0.5f);
            return OutsideBox(a, sz, spot, 1);
        }

        /// <summary>Unreachable picks, logged at most once a minute per runner (with how many since the last line).</summary>
        private static void NoteDropped(Member m, int dropped)
        {
            if (dropped <= 0) return;
            int n;
            wanderDropped.TryGetValue(m.Id, out n);
            n += dropped;
            float t = Time.unscaledTime, at;
            if (wanderLogAt.TryGetValue(m.Id, out at) && t - at < 60f) { wanderDropped[m.Id] = n; return; }
            wanderLogAt[m.Id] = t;
            wanderDropped[m.Id] = 0;
            Count("wander-unreachable");
            ScLog.Out(m.Name + ": " + n + " idle spot(s) outside " + m.RunDestName + " dropped as unreachable (the path graph) since the last line");
        }

        /// <summary>Pure: the point p lies outside the footprint (min corner a, size sz) grown by pad on every side.</summary>
        public static bool OutsideBox(Vector3i a, Vector3i sz, Vector3 p, int pad)
        {
            return p.x < a.x - pad || p.x > a.x + sz.x + pad || p.z < a.z - pad || p.z > a.z + sz.z + pad;
        }

        /// <summary>Pure: the length of the footprint's edge grown by out on every side.</summary>
        public static float Perimeter(Vector3i a, Vector3i sz, float out_)
        {
            return 2f * (sz.x + 2f * out_) + 2f * (sz.z + 2f * out_);
        }

        /// <summary>
        /// Pure: the point at u (0..1, round the edge from the min corner: +x, +z, -x, -z) on the footprint's edge grown by out
        /// on every side (y 0).
        /// </summary>
        public static Vector3 RingPoint(Vector3i a, Vector3i sz, float u, float out_)
        {
            float x0 = a.x - out_, z0 = a.z - out_, w = sz.x + 2f * out_, d = sz.z + 2f * out_;
            float s = Mathf.Repeat(u, 1f) * (2f * w + 2f * d);
            if (s < w) return new Vector3(x0 + s, 0f, z0);
            s -= w;
            if (s < d) return new Vector3(x0 + w, 0f, z0 + s);
            s -= d;
            if (s < w) return new Vector3(x0 + w - s, 0f, z0 + d);
            s -= w;
            return new Vector3(x0, 0f, z0 + d - s);
        }

        /// <summary>
        /// Pure: the u (0..1) of the footprint edge's point nearest p, on the side p lies off (by its direction from the
        /// footprint's middle, scaled by the half sizes: a long building's far side is still the side p faces) - RingPoint's
        /// inverse for that side.
        /// </summary>
        public static float PerimeterParam(Vector3i a, Vector3i sz, Vector3 p)
        {
            float w = Mathf.Max(1f, sz.x), d = Mathf.Max(1f, sz.z), total = 2f * w + 2f * d;
            float x = Mathf.Clamp(p.x - a.x, 0f, w), z = Mathf.Clamp(p.z - a.z, 0f, d);
            float nx = (p.x - (a.x + w * 0.5f)) / (w * 0.5f), nz = (p.z - (a.z + d * 0.5f)) / (d * 0.5f);
            float s;
            if (Mathf.Abs(nz) >= Mathf.Abs(nx)) s = nz < 0f ? x : w + d + (w - x);      // south (min z) or north (max z)
            else s = nx > 0f ? w + z : 2f * w + d + (d - z);                               // east (max x) or west (min x)
            return Mathf.Repeat(s / total, 1f);
        }

        /// <summary>
        /// The path graph's word on a walk from a to b: 1 the same walkable area, 0 not (a closed building, a fenced yard), -1 it
        /// cannot tell (no graph holds both, an empty column: LayerGridGraph.GetNearest throws there). Main thread.
        /// </summary>
        public static int Reachable(Vector3 a, Vector3 b)
        {
            try
            {
                AstarPath astar = AstarPath.active;
                NavGraph[] graphs = astar != null && astar.data != null ? astar.graphs : null;
                if (graphs == null) return -1;
                for (int i = 0; i < graphs.Length; i++)
                {
                    if (!ScRoute.OnGraph(i, a, b)) continue;
                    NavGraph g = graphs[i];
                    GraphNode na, nb;
                    try
                    {
                        na = g.GetNearest(a - Origin.position, null, null).node;
                        nb = g.GetNearest(b - Origin.position, null, null).node;
                    }
                    catch (Exception) { return -1; }
                    if (na == null || nb == null) return -1;
                    // another floor than her spot
                    if (Mathf.Abs(((Vector3)nb.position).y - (b.y - Origin.position.y)) > 2.5f) return -1;
                    return PathUtilities.IsPathPossible(na, nb) ? 1 : 0;
                }
            }
            catch (Exception e) { ScLog.Once("site-wander-reach", e); }
            return -1;
        }
    }
}

namespace UAI
{
    /// <summary>
    /// Round RC1: 0 while a runner clears or loots her site (ScSiteClear), else 1. On ScTravel (4.5 would outscore 0-XNPCCore's
    /// PoiClear 3.2, PoiClearLoot 3.25 and LootSdcsHere 4 and walk her out to an idle spot) and, with route="A", on
    /// 0-XNPCCore's LeaveAreaSdcs (9: an unhired body a woken sleeper targets runs 30 m out; a Route B looter, Timid, still
    /// leaves). A throw is logged once and means 1.
    /// </summary>
    public class UAIConsiderationScNotSiteClearing : UAIConsiderationBase
    {
        private bool routeAOnly;

        public override void Init(Dictionary<string, string> parameters)
        {
            base.Init(parameters);
            string v;
            if (parameters != null && parameters.TryGetValue("route", out v) && v != null) routeAOnly = v.Trim().ToUpperInvariant() == "A";
        }

        public override float GetScore(Context _context, object target)
        {
            try
            {
                return SurvivorCommunity.ScSiteClear.Busy(_context.Self.entityId, routeAOnly) ? 0f : 1f;
            }
            catch (System.Exception e)
            {
                SurvivorCommunity.ScLog.Once("uai-not-site-clearing", e);
                return 1f;
            }
        }
    }
}
