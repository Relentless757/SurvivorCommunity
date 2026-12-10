using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round RC1 (2026-12-04, the user's decision 2): what a runner really looted at her site comes home as items. The ledger
    /// (Member.RunLedger) is her inventory window's item counts when her clear or loot starts (ScSiteClear); at LeaveSite the
    /// window's counts now minus the ledger (more only) is her loot. It is capped (RunLootCapPoints, packing value: what is over
    /// stays at the site - in a bag at her feet when her body is there, else gone), kept on Member.RunLoot (this visit's part
    /// on Member.RunLootRun: an injured roll halves only that, by count per entry - ScMining.Halve), and at the gate moved from
    /// her window into the home crates (ScStorage.TopUpInZone, then DepositInZone: round 29a's deposit) - or once the home's
    /// crates are loaded and her window is closed (Tick). What finds no room stays in her window, hers. Review M2: nothing is
    /// ever taken out of her window below her own pieces (Member.RunLootBase, by name: Removable). Review L4: what a player puts
    /// into her window while she has a ledger joins her own pieces (WatchWindow, Shift). Meds and ammo 0-XNPCCore's clear puts
    /// into her bag (not the window) stay hers: never haul. The window is SCore's, by entity id (Member.Id), and it outlives
    /// the body (ScJobs.CarryWindow on a re-create).
    /// </summary>
    public static class ScRunLoot
    {
        /// <summary>How many item kinds the gate line names before "and N more item(s)".</summary>
        public const int ListMost = 6;
        private const long MilliPerPoint = 1000;

        private static readonly Dictionary<int, float> nextTry = new Dictionary<int, float>();
        private static readonly List<Member> scratch = new List<Member>();
        /// <summary>Review L4: her window's counts when a player opened it while she had a ledger (WatchWindow).</summary>
        private static readonly Dictionary<int, List<KeyValuePair<string, int>>> openAt = new Dictionary<int, List<KeyValuePair<string, int>>>();
        // INT11 review: the ticker step's throttle, one per community (as ScMining's, round MP6): one shared float let only
        // the first online community's waiting loot be put away.
        private static readonly ScHomeState<ScHomeTimer> homeTicks = new ScHomeState<ScHomeTimer>();
        private static float nextTick { get { return homeTicks.Current.Next; } set { homeTicks.Current.Next = value; } }

        public static void Reset()
        {
            nextTry.Clear();
            scratch.Clear();
            openAt.Clear();
            homeTicks.Reset();                    // every community's throttle
        }

        // ------------------------------------------------------------------ pure (the harness calls these) ----

        /// <summary>
        /// Pure: after minus before, by item name, more only (what she took out or used never counts), in after's order.
        /// </summary>
        public static List<KeyValuePair<string, int>> Diff(List<KeyValuePair<string, int>> before, List<KeyValuePair<string, int>> after)
        {
            var had = new Dictionary<string, int>();
            if (before != null) foreach (var kv in before) { int n; had.TryGetValue(kv.Key, out n); had[kv.Key] = n + kv.Value; }
            var r = new List<KeyValuePair<string, int>>();
            if (after == null) return r;
            foreach (var kv in after)
            {
                int n;
                had.TryGetValue(kv.Key, out n);
                if (kv.Value > n) r.Add(new KeyValuePair<string, int>(kv.Key, kv.Value - n));
            }
            return r;
        }

        /// <summary>Pure: a + b by item name, a's order first.</summary>
        public static List<KeyValuePair<string, int>> Merge(List<KeyValuePair<string, int>> a, List<KeyValuePair<string, int>> b)
        {
            var r = new List<KeyValuePair<string, int>>();
            var at = new Dictionary<string, int>();
            foreach (var list in new[] { a, b })
            {
                if (list == null) continue;
                foreach (var kv in list)
                {
                    if (kv.Value <= 0 || string.IsNullOrEmpty(kv.Key)) continue;
                    int i;
                    if (at.TryGetValue(kv.Key, out i)) r[i] = new KeyValuePair<string, int>(kv.Key, r[i].Value + kv.Value);
                    else { at[kv.Key] = r.Count; r.Add(kv); }
                }
            }
            return r;
        }

        /// <summary>Pure: what the pieces are worth, in thousandths of a point (milliEach: one piece's, by item name).</summary>
        public static long Value(List<KeyValuePair<string, int>> items, Func<string, long> milliEach)
        {
            long v = 0;
            if (items == null) return 0;
            foreach (var kv in items) v += Math.Max(0L, milliEach(kv.Key)) * Math.Max(0, kv.Value);
            return v;
        }

        /// <summary>
        /// Pure: the pieces kept within budgetMilli (thousandths of a point; below 0 = no cap), the most valuable piece first and
        /// as many of each as still fit (a piece that alone is over what is left is skipped, cheaper ones may still fit);
        /// over: the rest. Equal values keep the list's order. The kept list is in the loot's own order.
        /// </summary>
        public static List<KeyValuePair<string, int>> Trim(List<KeyValuePair<string, int>> loot, Func<string, long> milliEach, long budgetMilli,
                                                           out List<KeyValuePair<string, int>> over)
        {
            over = new List<KeyValuePair<string, int>>();
            var kept = new List<KeyValuePair<string, int>>();
            if (loot == null) return kept;
            if (budgetMilli < 0) { kept.AddRange(loot); return kept; }
            var order = new List<int>();
            for (int i = 0; i < loot.Count; i++) order.Add(i);
            order.Sort((x, y) =>
            {
                int c = Math.Max(0L, milliEach(loot[y].Key)).CompareTo(Math.Max(0L, milliEach(loot[x].Key)));
                return c != 0 ? c : x.CompareTo(y);
            });
            var keep = new int[loot.Count];
            long left = budgetMilli;
            foreach (int i in order)
            {
                long each = Math.Max(0L, milliEach(loot[i].Key));
                int n = loot[i].Value;
                int k = each == 0 ? n : (int)Math.Min(n, left / each);
                keep[i] = Math.Max(0, k);
                left -= each * keep[i];
            }
            for (int i = 0; i < loot.Count; i++)
            {
                if (keep[i] > 0) kept.Add(new KeyValuePair<string, int>(loot[i].Key, keep[i]));
                if (loot[i].Value - keep[i] > 0) over.Add(new KeyValuePair<string, int>(loot[i].Key, loot[i].Value - keep[i]));
            }
            return kept;
        }

        /// <summary>Pure: a minus b by item name, never below 0 (what reaches 0 is dropped), in a's order.</summary>
        public static List<KeyValuePair<string, int>> Subtract(List<KeyValuePair<string, int>> a, List<KeyValuePair<string, int>> b)
        {
            var take = Counts(b);
            var r = new List<KeyValuePair<string, int>>();
            foreach (var kv in Merge(a, null))
            {
                int n;
                take.TryGetValue(kv.Key, out n);
                if (kv.Value - n > 0) r.Add(new KeyValuePair<string, int>(kv.Key, kv.Value - n));
            }
            return r;
        }

        /// <summary>
        /// Pure (review M2): an injured roll on the loot of this visit - each entry loses half its count rounded down, and an
        /// odd count one piece more when coin() says so (a 50% chance in the game: a single gun is lost or kept on a coin
        /// toss). Returns what is lost; kept: the rest. Both in the loot's order.
        /// </summary>
        public static List<KeyValuePair<string, int>> HalveCounts(List<KeyValuePair<string, int>> loot, Func<bool> coin,
                                                                 out List<KeyValuePair<string, int>> kept)
        {
            var lost = new List<KeyValuePair<string, int>>();
            kept = new List<KeyValuePair<string, int>>();
            foreach (var kv in Merge(loot, null))
            {
                int n = kv.Value / 2;
                if (kv.Value % 2 == 1 && coin != null && coin()) n++;
                if (n > 0) lost.Add(new KeyValuePair<string, int>(kv.Key, n));
                if (kv.Value - n > 0) kept.Add(new KeyValuePair<string, int>(kv.Key, kv.Value - n));
            }
            return lost;
        }

        /// <summary>
        /// Pure (review M2): of 'want' (by name), what may come out of her window without touching her own pieces - at most the
        /// window's count beyond baseCounts (hers) for each name. In want's order.
        /// </summary>
        public static List<KeyValuePair<string, int>> Removable(List<KeyValuePair<string, int>> window, List<KeyValuePair<string, int>> baseCounts,
                                                                List<KeyValuePair<string, int>> want)
        {
            var have = Counts(window);
            var own = Counts(baseCounts);
            var r = new List<KeyValuePair<string, int>>();
            foreach (var kv in Merge(want, null))
            {
                int h, o;
                have.TryGetValue(kv.Key, out h);
                own.TryGetValue(kv.Key, out o);
                int k = Math.Min(kv.Value, h - o);
                if (k > 0) r.Add(new KeyValuePair<string, int>(kv.Key, k));
            }
            return r;
        }

        /// <summary>
        /// Pure (review M2): her own pieces of the names in 'loot' at LeaveSite - the ledger's count less the loot still to put
        /// away from an earlier visit (that sat in her window when the ledger was taken), never less than an earlier base for
        /// that name (a player who took pending loot out before this visit made the ledger smaller, not her own pieces).
        /// </summary>
        public static List<KeyValuePair<string, int>> BaseOf(List<KeyValuePair<string, int>> ledger, List<KeyValuePair<string, int>> pendingBefore,
                                                             List<KeyValuePair<string, int>> oldBase, List<KeyValuePair<string, int>> loot)
        {
            var led = Counts(ledger);
            var pend = Counts(pendingBefore);
            var old = Counts(oldBase);
            var r = new List<KeyValuePair<string, int>>();
            foreach (var kv in Merge(loot, null))
            {
                int l, p, o;
                led.TryGetValue(kv.Key, out l);
                pend.TryGetValue(kv.Key, out p);
                old.TryGetValue(kv.Key, out o);
                int own = Math.Max(Math.Max(0, l - p), o);
                if (own > 0) r.Add(new KeyValuePair<string, int>(kv.Key, own));
            }
            return r;
        }

        /// <summary>
        /// Pure (review L4): the ledger after a player had her window open - what was added between the open and the close (by
        /// name) joins her own pieces, so a player's gift never comes home as loot (what she looted meanwhile stays hers too).
        /// What was taken out moves nothing: the diff at LeaveSite then simply sees less loot, and her own pieces are never
        /// counted as loot for what a player took.
        /// </summary>
        public static List<KeyValuePair<string, int>> Shift(List<KeyValuePair<string, int>> ledger, List<KeyValuePair<string, int>> open,
                                                            List<KeyValuePair<string, int>> close)
        {
            return Merge(ledger, Diff(open, close));
        }

        private static Dictionary<string, int> Counts(List<KeyValuePair<string, int>> items)
        {
            var d = new Dictionary<string, int>();
            if (items == null) return d;
            foreach (var kv in items)
            {
                if (kv.Value <= 0 || string.IsNullOrEmpty(kv.Key)) continue;
                int n;
                d.TryGetValue(kv.Key, out n);
                d[kv.Key] = n + kv.Value;
            }
            return d;
        }

        /// <summary>
        /// Pure: the first 'most' kinds as they are, the rest as one count of pieces (the gate line's "and N more").
        /// </summary>
        public static List<KeyValuePair<string, int>> Head(List<KeyValuePair<string, int>> items, int most, out int morePieces)
        {
            morePieces = 0;
            var r = new List<KeyValuePair<string, int>>();
            if (items == null) return r;
            for (int i = 0; i < items.Count; i++)
            {
                if (i < most) r.Add(items[i]);
                else morePieces += items[i].Value;
            }
            return r;
        }

        // ------------------------------------------------------------------ the game's side ----

        /// <summary>
        /// One piece's packing value (ScCategories.MilliEach); a piece with no price counts 1 point (the cap's rule).
        /// </summary>
        public static long PieceMilli(string name)
        {
            ItemClass ic = ItemClass.GetItemClass(name, true);
            if (ic == null) return MilliPerPoint;
            long v = ScCategories.MilliEach(ic);
            return v > 0 ? v : MilliPerPoint;
        }

        private static ItemStack[] Items(int id, out SCoreLootContainer window)
        {
            window = null;
            try
            {
                if (!HarvestManager.Has(id)) return null;
                window = HarvestManager.GetOrCreate(id);
                return window != null ? window.items : null;
            }
            catch (Exception e) { ScLog.Once("run-loot-window", e); return null; }
        }

        /// <summary>Her inventory window's items by name and count (empty when she has none).</summary>
        public static List<KeyValuePair<string, int>> WindowCounts(int id)
        {
            var r = new List<KeyValuePair<string, int>>();
            SCoreLootContainer window;
            ItemStack[] items = Items(id, out window);
            if (items == null) return r;
            var at = new Dictionary<string, int>();
            foreach (ItemStack st in items)
            {
                if (st == null || st.IsEmpty() || st.itemValue == null || st.itemValue.ItemClass == null) continue;
                string name = st.itemValue.ItemClass.Name;
                int i;
                if (at.TryGetValue(name, out i)) r[i] = new KeyValuePair<string, int>(name, r[i].Value + st.count);
                else { at[name] = r.Count; r.Add(new KeyValuePair<string, int>(name, st.count)); }
            }
            return r;
        }

        /// <summary>Her window's packing value (ScSiteClear's progress: it went up = she looted something).</summary>
        public static long WindowMilli(int id)
        {
            SCoreLootContainer window;
            ItemStack[] items = Items(id, out window);
            if (items == null) return 0;
            long v = 0;
            foreach (ItemStack st in items)
            {
                if (st == null || st.IsEmpty() || st.itemValue == null || st.itemValue.ItemClass == null) continue;
                long each = ScCategories.MilliEach(st.itemValue.ItemClass);
                v += (each > 0 ? each : MilliPerPoint) * st.count;
            }
            return v;
        }

        /// <summary>ScSiteClear's start: the ledger, once a run (a restart or a second route keeps the first one).</summary>
        public static void StartLedger(Member m)
        {
            if (m == null || m.RunLedger != null) return;
            m.RunLedger = ScMining.Encode(WindowCounts(m.Id));
            ScLog.Verbose(m.Name + "'s loot ledger: her inventory window holds [" + m.RunLedger + "] as she starts");
        }

        /// <summary>
        /// ScSiteClear.Tick (1 Hz at her site, her body there), review L4: while she has a ledger, her window's counts when a
        /// player opens it; once it is closed, what was added meanwhile joins the ledger (Shift). A window opened and closed
        /// within one tick is not seen.
        /// </summary>
        public static void WatchWindow(Member m)
        {
            if (m == null) return;
            if (m.RunLedger == null) { openAt.Remove(m.Id); return; }
            bool watching = openAt.ContainsKey(m.Id), open = ScMining.WindowOpen(m.Id);
            if (open && !watching) openAt[m.Id] = WindowCounts(m.Id);
            else if (!open && watching) EndWatch(m);
        }

        /// <summary>
        /// The window was closed (or the visit ends with it open): the ledger shifted by what was added since it opened.
        /// </summary>
        private static void EndWatch(Member m)
        {
            List<KeyValuePair<string, int>> was;
            if (m == null || !openAt.TryGetValue(m.Id, out was)) return;
            openAt.Remove(m.Id);
            if (m.RunLedger == null) return;
            string before = m.RunLedger;
            m.RunLedger = ScMining.Encode(Shift(ScMining.Decode(m.RunLedger), was, WindowCounts(m.Id)));
            if (m.RunLedger != before)
                ScLog.Out(m.Name + "'s loot ledger takes in what was added while a player had her inventory window open: [" + before + "] -> ["
                          + m.RunLedger + "] (never loot)");
        }

        /// <summary>
        /// Takes 'items' (by name and count) out of her window, the last slots first - review M2: never below baseCounts (her own
        /// pieces, by name: Removable). drop: into one bag at her feet (her body there), else gone. Returns the pieces taken.
        /// Never while a player has her window open (the caller checks).
        /// </summary>
        private static int Take(Member m, List<KeyValuePair<string, int>> items, List<KeyValuePair<string, int>> baseCounts, EntityAlive dropAt)
        {
            SCoreLootContainer window;
            ItemStack[] slots = Items(m.Id, out window);
            if (slots == null || items == null || items.Count == 0) return 0;
            var owed = Counts(Removable(WindowCounts(m.Id), baseCounts, items));
            var taken = new List<ItemStack>();
            int pieces = 0;
            for (int i = slots.Length - 1; i >= 0; i--)
            {
                ItemStack st = slots[i];
                if (st == null || st.IsEmpty() || st.itemValue == null || st.itemValue.ItemClass == null) continue;
                int n;
                string name = st.itemValue.ItemClass.Name;
                if (!owed.TryGetValue(name, out n) || n <= 0) continue;
                int k = Math.Min(n, st.count);
                taken.Add(new ItemStack(st.itemValue.Clone(), k));
                owed[name] = n - k;
                pieces += k;
                // 3.4: the window's slots are bound to its grid - emptied in place, never replaced (ScAmmo's rule)
                if (k >= st.count) HarvestManager.SetSlot(slots, i, null);
                else st.count -= k;
            }
            if (pieces > 0 && window != null) window.Parent?.NotifyListeners();
            if (dropAt != null && taken.Count > 0)
            {
                bool bagged = false;
                try { bagged = ScArms.DropBag(dropAt.position + Vector3.up, taken, dropAt); }
                catch (Exception e) { ScLog.Once("run-loot-bag", e); }
                if (!bagged)
                    foreach (ItemStack s in taken)
                    {
                        try { GameManager.Instance.ItemDropServer(s, dropAt.position + Vector3.up, Vector3.zero, -1, 60f); }
                        catch (Exception e) { ScLog.Once("run-loot-drop", e); }
                    }
            }
            return pieces;
        }

        /// <summary>
        /// ScRunners.LeaveSite (a supply run, online or off): the loot of this visit (the window now minus the ledger), capped,
        /// onto RunLoot; the ledger goes. npc: her body (the cap's rest dropped at her feet), null offline (the rest is gone).
        /// </summary>
        public static void AtLeaveSite(Member m, EntityAlive npc)
        {
            if (m == null) return;
            m.RunLootRun = "";
            if (m.RunLedger == null) { openAt.Remove(m.Id); return; }
            try
            {
                EndWatch(m);                                   // review L4: her window still open now - what was added is hers
                List<KeyValuePair<string, int>> ledger = ScMining.Decode(m.RunLedger);
                List<KeyValuePair<string, int>> loot = Diff(ledger, WindowCounts(m.Id));
                m.RunLedger = null;
                if (loot.Count == 0) { ScLog.Out(m.Name + " brings no loot from " + m.RunDestName + " (nothing new in her inventory window)"); return; }
                long value = Value(loot, PieceMilli);
                // round RD2: a runner with a car hauls RunCarHaulMult times the cap (ScRunCars.HaulMult; 1 on foot)
                long capPoints = ScConfig.RunLootCapPoints > 0 ? (long)Math.Round(ScConfig.RunLootCapPoints * (double)ScRunCars.HaulMult(m)) : 0L;
                long cap = capPoints > 0 ? capPoints * MilliPerPoint : -1;
                List<KeyValuePair<string, int>> over;
                List<KeyValuePair<string, int>> kept = Trim(loot, PieceMilli, cap, out over);
                string capped = "";
                if (over.Count > 0)
                {
                    if (ScMining.WindowOpen(m.Id))
                    {
                        // a player has her window open (beside her): left in it, hers - not haul (they can take it now anyway)
                        capped = "; over the cap (" + capPoints + " points): [" + ScMining.Encode(over) + "] left in her window, not haul (it was open)";
                    }
                    else
                    {
                        EntityAlive body = npc != null && !npc.IsDead() ? npc : null;
                        int n = Take(m, over, ledger, body);
                        capped = "; over the cap (" + capPoints + " points): " + n + " piece(s) [" + ScMining.Encode(over) + "] "
                                 + (body != null ? "dropped in a bag at her feet at the site" : "left at the site (she was offline: gone)");
                    }
                }
                // review M2: this visit's part apart (only it is halved), and her own pieces of these names (never taken)
                List<KeyValuePair<string, int>> pending = ScMining.Decode(m.RunLoot);
                List<KeyValuePair<string, int>> all = Merge(pending, kept);
                m.RunLootBase = ScMining.Encode(BaseOf(ledger, pending, ScMining.Decode(m.RunLootBase), all));
                m.RunLoot = ScMining.Encode(all);
                m.RunLootRun = ScMining.Encode(kept);
                ScLog.Out(m.Name + " leaves " + m.RunDestName + " with loot worth " + ScCategories.PointsText(Value(kept, PieceMilli)) + " points ["
                          + ScMining.Encode(kept) + "] (looted " + ScCategories.PointsText(value) + " points" + capped + ")"
                          + (pending.Count > 0 ? "; with the loot still to put away from before: [" + m.RunLoot + "]" : ""));
            }
            catch (Exception e)
            {
                m.RunLedger = null;
                ScLog.Once("run-loot-leave", e);
            }
        }

        /// <summary>
        /// ScMining.Halve (an injured roll, a distress call nobody answered), review M2: only the loot of THIS visit
        /// (Member.RunLootRun; loot still to put away from an earlier run is never halved), by count per entry (HalveCounts: half
        /// of each, an odd one's last piece on a coin toss). The lost pieces come out of her window (never below her own pieces)
        /// and are gone - she is out of sight.
        /// </summary>
        public static void Halve(Member m)
        {
            if (m == null) return;
            List<KeyValuePair<string, int>> run = ScMining.Decode(m.RunLootRun);
            if (run.Count == 0) return;
            try
            {
                World w = ScCommunity.World;
                GameRandom r = w != null ? w.GetGameRandom() : null;
                List<KeyValuePair<string, int>> kept;
                List<KeyValuePair<string, int>> lost = HalveCounts(run, () => (r != null ? r.RandomFloat : UnityEngine.Random.value) < 0.5f, out kept);
                int n = lost.Count == 0 || ScMining.WindowOpen(m.Id) ? 0 : Take(m, lost, ScMining.Decode(m.RunLootBase), null);
                m.RunLootRun = ScMining.Encode(kept);
                m.RunLoot = ScMining.Encode(Subtract(ScMining.Decode(m.RunLoot), lost));
                if (m.RunLoot.Length == 0) m.RunLootBase = "";
                ScLog.Out(m.Name + "'s loot of this visit halved (hurt): kept [" + m.RunLootRun + "], lost [" + ScMining.Encode(lost) + "] ("
                          + n + " piece(s) taken out of her inventory window)");
            }
            catch (Exception e) { ScLog.Once("run-loot-halve", e); }
        }

        /// <summary>
        /// The radio's good haul (LeaveSite): her bundles and the loot of this visit (RunLootRun, never an earlier run's still to
        /// put away) together worth at least RunYieldBase bundles of her kind.
        /// </summary>
        public static bool GoodHaul(Member m)
        {
            if (m == null) return false;
            int k = (int)m.RunKind;
            long per = k >= 0 && k < ScConfig.PointsPerBundle.Length ? ScConfig.PointsPerBundle[k] : 1000;
            long have = (long)m.RunCarry * per * MilliPerPoint + Value(ScMining.Decode(m.RunLootRun), PieceMilli);
            return have >= Math.Max(1, ScConfig.RunYieldBase) * per * MilliPerPoint;
        }

        // ------------------------------------------------------------------ delivery ----

        private enum Landed { Nothing, All, Some, NoRoom, Wait, WaitWindow }

        /// <summary>
        /// Moves RunLoot's items from her window into the home crates (onto their stacks first, then empty slots) - review M2:
        /// never below her own pieces (RunLootBase). What has no room stays in her window (kept), hers; what is no longer in the
        /// window (a player took it) is forgotten. RunLoot and RunLootBase are emptied unless it waits (the home's crates not
        /// loaded, her window open).
        /// </summary>
        private static Landed Deliver(Member m, out string put, out string kept)
        {
            put = kept = "";
            List<KeyValuePair<string, int>> loot = ScMining.Decode(m.RunLoot);
            if (loot.Count == 0) { m.RunLoot = m.RunLootBase = ""; return Landed.Nothing; }
            if (!ScMining.HomeLoaded()) return Landed.Wait;
            if (ScMining.WindowOpen(m.Id)) return Landed.WaitWindow;
            SCoreLootContainer window;
            ItemStack[] slots = Items(m.Id, out window);
            var owed = Counts(Removable(WindowCounts(m.Id), ScMining.Decode(m.RunLootBase), loot));
            var putN = new Dictionary<string, int>();
            bool full = false;
            if (slots != null)
            {
                for (int i = 0; i < slots.Length && !full; i++)
                {
                    ItemStack st = slots[i];
                    if (st == null || st.IsEmpty() || st.itemValue == null || st.itemValue.ItemClass == null) continue;
                    string name = st.itemValue.ItemClass.Name;
                    int n;
                    if (!owed.TryGetValue(name, out n) || n <= 0) continue;
                    int k = Math.Min(st.count, n), done = 0;
                    try
                    {
                        done = Math.Max(0, ScStorage.TopUpInZone(new ItemStack(st.itemValue.Clone(), k)));
                        if (done < k)
                        {
                            Vector3i box;
                            if (ScStorage.DepositInZone(new ItemStack(st.itemValue.Clone(), k - done), out box)) done = k;
                            else full = true;
                        }
                    }
                    catch (Exception e) { ScLog.Once("run-loot-deposit", e); full = true; }
                    if (done <= 0) continue;
                    owed[name] = n - done;
                    int p;
                    putN.TryGetValue(name, out p);
                    putN[name] = p + done;
                    if (done >= st.count) HarvestManager.SetSlot(slots, i, null);
                    else st.count -= done;
                }
                if (putN.Count > 0 && window != null) window.Parent?.NotifyListeners();
            }
            var putL = new List<KeyValuePair<string, int>>();
            var keptL = new List<KeyValuePair<string, int>>();
            var inWindow = new Dictionary<string, int>();
            foreach (var kv in WindowCounts(m.Id)) inWindow[kv.Key] = kv.Value;
            foreach (var kv in loot)
            {
                int p, o, w;
                putN.TryGetValue(kv.Key, out p);
                owed.TryGetValue(kv.Key, out o);
                inWindow.TryGetValue(kv.Key, out w);
                if (p > 0) putL.Add(new KeyValuePair<string, int>(kv.Key, p));
                if (Math.Min(o, w) > 0) keptL.Add(new KeyValuePair<string, int>(kv.Key, Math.Min(o, w)));
            }
            m.RunLoot = m.RunLootBase = "";
            nextTry.Remove(m.Id);
            put = ScMining.Describe(putL);
            kept = ScMining.Describe(keptL);
            ScRegistry.SaveAtomic();
            if (putL.Count == 0) return keptL.Count > 0 ? Landed.NoRoom : Landed.Nothing;
            return keptL.Count > 0 ? Landed.Some : Landed.All;
        }

        private static string Tail(Landed r, string kept)
        {
            switch (r)
            {
                case Landed.All: return Localization.Get("scMineTailCrates");
                case Landed.Some:
                case Landed.NoRoom: return kept.Length > 0 ? string.Format(Localization.Get("scMineTailSome"), kept) : "";
                case Landed.Wait: return Localization.Get("scMineTailWait");
                case Landed.WaitWindow: return Localization.Get("scMineTailWaitWindow");
                default: return "";
            }
        }

        /// <summary>
        /// ScRunners.EnterBack, a supply runner with loot at the gate: the loot into the home crates now (or once they are loaded,
        /// Tick) and ONE line for her bundles and her loot together. Review NIT: the line names only what is really in her window
        /// beyond her own pieces (a player may have taken loot out on the way), and RunLoot is cut to that. False: no loot - the
        /// caller says its usual line.
        /// </summary>
        public static bool AtGate(EntityPlayer player, Member m)
        {
            if (m == null || string.IsNullOrEmpty(m.RunLoot)) return false;
            List<KeyValuePair<string, int>> loot = ScMining.Decode(m.RunLoot);
            if (loot.Count == 0) { m.RunLoot = m.RunLootBase = ""; return false; }
            try
            {
                List<KeyValuePair<string, int>> present = Removable(WindowCounts(m.Id), ScMining.Decode(m.RunLootBase), loot);
                if (present.Count == 0)
                {
                    ScLog.Out(m.Name + " is back, but her loot [" + m.RunLoot + "] is no longer in her inventory window (taken out) - forgotten");
                    m.RunLoot = m.RunLootBase = "";
                    return false;
                }
                m.RunLoot = ScMining.Encode(present);
                string list = ListText(present);
                string head = m.RunCarry > 0
                    ? string.Format(Localization.Get(m.Injured ? "scRunHurt" : "scRunBack"), m.Name, m.RunCarry, Localization.Get(ScNames.LocKey(m.RunKind)))
                      + " " + string.Format(Localization.Get("scRunLootAlso"), m.Name, list)
                    : string.Format(Localization.Get(m.Injured ? "scMineHurtFrom" : "scMineBackFrom"), m.Name, m.RunDestName, list);
                string before = m.RunLoot, put, kept;
                Landed r = Deliver(m, out put, out kept);
                string tail = Tail(r, kept);
                if (player != null) ScPlayers.TellCommunity(tail.Length > 0 ? head + " " + tail : head, m.Injured ? "ui_denied" : "");
                ScLog.Out(m.Name + " is back with loot [" + before + "] - " + LogResult(r, put, kept));
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("run-loot-gate", e);
                return false;
            }
        }

        private static string ListText(List<KeyValuePair<string, int>> loot)
        {
            int more;
            List<KeyValuePair<string, int>> head = Head(loot, ListMost, out more);
            if (more <= 0) return ScMining.Describe(head);
            // "4 Can of Chili, 2 Painkillers, ... and 9 more item(s)": one "and", before the rest
            var parts = new List<string>();
            foreach (var kv in head)
            {
                ItemClass ic = ItemClass.GetItemClass(kv.Key, true);
                parts.Add(kv.Value + " " + (ic != null ? ic.GetLocalizedItemName() : kv.Key));
            }
            return string.Join(", ", parts.ToArray()) + " " + Localization.Get("scMineAnd") + " "
                   + string.Format(Localization.Get("scRunLootMore"), more);
        }

        private static string LogResult(Landed r, string put, string kept)
        {
            switch (r)
            {
                case Landed.Wait: return "the home crates are not loaded: it waits in her inventory window until they are";
                case Landed.WaitWindow: return "her inventory window is open: it waits until it is closed";
                case Landed.Nothing: return "none of it is in her inventory window any more (taken out)";
                default: return "into the home crates: " + (put.Length > 0 ? put : "nothing") + (kept.Length > 0 ? "; no room, stays in her inventory window: " + kept : "");
            }
        }

        /// <summary>A loot record can be put away: a resident's, or a runner at the gate (as ScMining's haul).</summary>
        private static bool Deliverable(Member m)
        {
            return m.Status == MemberStatus.Resident || (m.Status == MemberStatus.OnRun && m.RunLeg == RunLeg.Back);
        }

        /// <summary>
        /// ScTicker (every 2 s here): loot that waited for the home's crates or a closed window is put away and said.
        /// </summary>
        public static void Tick(World w, EntityPlayer player)
        {
            float t = Time.unscaledTime;
            if (t < nextTick) return;
            nextTick = t + 2f;
            try
            {
                if (w == null || !ScRegistry.Loaded || !ScCommunity.IsHost) return;
                scratch.Clear();
                foreach (Member m in ScRegistry.Members.Values) if (!string.IsNullOrEmpty(m.RunLoot) && Deliverable(m)) scratch.Add(m);
                foreach (Member m in scratch)
                {
                    float at;
                    if (nextTry.TryGetValue(m.Id, out at) && t < at) continue;
                    string before = m.RunLoot, put, kept;
                    Landed r = Deliver(m, out put, out kept);
                    if (r == Landed.Wait || r == Landed.WaitWindow) { nextTry[m.Id] = t + 10f; continue; }
                    if (r == Landed.Nothing) { ScLog.Out(m.Name + "'s loot that waited [" + before + "] is no longer in her inventory window - forgotten"); continue; }
                    string text = r == Landed.NoRoom ? string.Format(Localization.Get("scMineWindowOnly"), m.Name, kept)
                                                     : string.Format(Localization.Get("scMineDelivered"), m.Name, put)
                                                       + (r == Landed.Some ? " " + string.Format(Localization.Get("scMineTailSome"), kept) : "");
                    if (player != null) ScPlayers.TellCommunity(text, "");
                    ScLog.Out(m.Name + " puts away the loot that waited [" + before + "] - " + LogResult(r, put, kept));
                }
                scratch.Clear();
            }
            catch (Exception e) { ScLog.Once("run-loot-tick", e); }
        }
    }
}
