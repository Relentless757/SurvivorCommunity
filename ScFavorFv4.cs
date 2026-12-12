using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FV4 (2026-12-12; research favors_v2 DESIGN.md 3D, 3E, D26, D28, D29, D33, D34): what the two new favor
    /// kinds share - the registry's keys, the talk facts' text, the journal quests and their markers, the brief, the
    /// console and the server's tick. The kinds themselves:
    ///   keepsake  ScFavorKeepsake - an item she left in a building of her tiers near where she was met, in a box SC
    ///             places there; found, carried back and handed over ("I found this in your old place.").
    ///   debt      ScFavorDebt - bundles of one resource she owes a known enclave that is not hostile near your home,
    ///             paid at its leader ("I'm here to settle {0}'s debt."), then told to her ("Your debt's settled.").
    /// Both are rolled by FV3's roll (ScFavorRoll.Roll: their FavorKindWeights, skipped where they have no target) and
    /// marked FavorRound 3: every FV3 rule holds (a favor completes only through the favor, after it was taken on).
    /// Registry ([prospect], forward-only - an older build skips these keys, and reads favour=keepsake/debt as none,
    /// which its own Refresh rolls again):
    ///   keepsake=&lt;item&gt; keepsakeSpot=x,y,z keepsakeTaken=1 keepsakeBy=&lt;platform id, never to a client&gt;
    ///   debt=&lt;enclave id&gt;:&lt;resource&gt;:&lt;units&gt; debtPaid=1
    /// </summary>
    public static class ScFavorFv4
    {
        public const string KeepsakeQuestId = "quest_scKeepsake", DebtQuestId = "quest_scDebt";
        /// <summary>The quest's one objective line, made in the starting player's language
        /// (ObjectiveScFavorTask).</summary>
        public const string TaskVar = "ScTask";
        /// <summary>A debt's quest: the enclave's id and name when it started (SweepStale: a debt withdrawn while
        /// away).</summary>
        public const string EnclaveVar = "ScEnclave", EnclaveNameVar = "ScEnclaveName";
        private const string FactsKeepsake = "k|", FactsDebt = "d|";

        // ------------------------------------------------------------------ kinds ----

        /// <summary>The registry's favour= word for FV4's kinds; None for any other.</summary>
        public static FavourKind KindOf(string word)
        {
            return word == ScFavorRoll.Keepsake ? FavourKind.Keepsake : word == ScFavorRoll.Debt ? FavourKind.Debt : FavourKind.None;
        }

        /// <summary>favour= for FV4's kinds; "none" for any other kind this does not write.</summary>
        public static string Word(FavourKind k)
        {
            return k == FavourKind.Keepsake ? ScFavorRoll.Keepsake : k == FavourKind.Debt ? ScFavorRoll.Debt : "none";
        }

        /// <summary>A keepsake or a debt.</summary>
        public static bool IsFv4(Prospect p)
        {
            return p != null && (p.Favour == FavourKind.Keepsake || p.Favour == FavourKind.Debt);
        }

        // ------------------------------------------------------------------ registry ----

        /// <summary>ScRegistry's [prospect] keys of FV4 (the key lowercased, as the parser gives it).</summary>
        public static void Parse(Prospect p, string key, string val)
        {
            if (p == null) return;
            val = val ?? "";
            switch (key)
            {
                case "keepsake": p.KeepsakeItem = val.Trim(); break;
                case "keepsakespot": { Vector3i v; if (TryVec(val, out v)) p.KeepsakeSpot = v; break; }
                case "keepsaketaken": p.KeepsakeTaken = val == "1"; break;
                case "keepsakeby": p.KeepsakeBy = val.Trim(); break;
                case "debt":
                {
                    string[] kv = val.Split(':');
                    Resource r;
                    if (kv.Length == 3 && ScNames.TryResource(kv[1], out r))
                    {
                        p.DebtEnclave = Math.Max(0, I(kv[0]));
                        p.DebtRes = r;
                        p.DebtUnits = Math.Max(0, I(kv[2]));
                    }
                    break;
                }
                case "debtpaid": p.DebtPaid = val == "1"; break;
            }
        }

        /// <summary>ScRegistry.WriteProspect's FV4 keys. forClients: never the keeper's platform id.</summary>
        public static void Write(StringBuilder sb, Prospect p, bool forClients)
        {
            if (sb == null || p == null) return;
            if (p.Favour == FavourKind.Keepsake)
            {
                if (!string.IsNullOrEmpty(p.KeepsakeItem)) sb.AppendLine("keepsake=" + Clean(p.KeepsakeItem));
                if (p.KeepsakeSpot != Vector3i.zero) sb.AppendLine("keepsakeSpot=" + Vec(p.KeepsakeSpot));
                if (p.KeepsakeTaken) sb.AppendLine("keepsakeTaken=1");
                if (!forClients && p.KeepsakeTaken && !string.IsNullOrEmpty(p.KeepsakeBy)) sb.AppendLine("keepsakeBy=" + Clean(p.KeepsakeBy));
            }
            if (p.Favour == FavourKind.Debt && p.DebtEnclave > 0)
            {
                sb.AppendLine("debt=" + p.DebtEnclave.ToString(CultureInfo.InvariantCulture) + ":" + ScNames.Key(p.DebtRes) + ":"
                              + p.DebtUnits.ToString(CultureInfo.InvariantCulture));
                if (p.DebtPaid) sb.AppendLine("debtPaid=1");
            }
        }

        /// <summary>ScFavorRoll.Wipe: FV4's fields cleared - a box left behind goes (ScFavorKeepsake.Forget).</summary>
        public static void Wipe(Prospect p)
        {
            if (p == null) return;
            if (p.KeepsakeSpot != Vector3i.zero) ScFavorKeepsake.Forget(p.KeepsakeSpot);
            p.KeepsakeItem = "";
            p.KeepsakeSpot = Vector3i.zero;
            p.KeepsakeTaken = false;
            p.KeepsakeBy = "";
            p.DebtEnclave = 0;
            p.DebtRes = Resource.Food;
            p.DebtUnits = 0;
            p.DebtPaid = false;
        }

        // ------------------------------------------------------------------ the talk facts (client) ----

        /// <summary>
        /// The talk facts' skill text for FV4's kinds (no package change: ScTalkFacts.SkillItems carries it) -
        /// "k|item|taken|x,y,z" or "d|enclave|resource|units|paid". Null for any other favor (the skill ask's items as
        /// before).
        /// </summary>
        public static string FactsText(Prospect p)
        {
            if (p == null) return null;
            if (p.Favour == FavourKind.Keepsake)
                return FactsKeepsake + Clean(p.KeepsakeItem).Replace("|", "") + "|" + (p.KeepsakeTaken ? "1" : "0") + "|" + Vec(p.KeepsakeSpot);
            if (p.Favour == FavourKind.Debt)
                return FactsDebt + p.DebtEnclave.ToString(CultureInfo.InvariantCulture) + "|" + ScNames.Key(p.DebtRes) + "|"
                       + p.DebtUnits.ToString(CultureInfo.InvariantCulture) + "|" + (p.DebtPaid ? "1" : "0");
            return null;
        }

        /// <summary>
        /// ScTalkContext.View: the view's FV4 fields - the copy's, then the facts' (sent for this talk, so newer) when
        /// they are of the same favor. The facts' encoded text never stays in the view's SkillItems.
        /// </summary>
        public static void ViewFill(Prospect v, Prospect mp, ScTalkFacts f)
        {
            if (v == null) return;
            if (mp != null && mp.Favour == v.Favour)
            {
                v.KeepsakeItem = mp.KeepsakeItem ?? "";
                v.KeepsakeSpot = mp.KeepsakeSpot;
                v.KeepsakeTaken = mp.KeepsakeTaken;
                v.DebtEnclave = mp.DebtEnclave;
                v.DebtRes = mp.DebtRes;
                v.DebtUnits = mp.DebtUnits;
                v.DebtPaid = mp.DebtPaid;
            }
            string s = f != null && f.Favour == (int)v.Favour ? f.SkillItems ?? "" : "";
            if (v.Favour == FavourKind.Keepsake && s.StartsWith(FactsKeepsake, StringComparison.Ordinal))
            {
                string[] a = s.Substring(FactsKeepsake.Length).Split('|');
                if (a.Length == 3)
                {
                    v.KeepsakeItem = a[0];
                    v.KeepsakeTaken = a[1] == "1";
                    Vector3i spot;
                    if (TryVec(a[2], out spot)) v.KeepsakeSpot = spot;
                }
            }
            else if (v.Favour == FavourKind.Debt && s.StartsWith(FactsDebt, StringComparison.Ordinal))
            {
                string[] a = s.Substring(FactsDebt.Length).Split('|');
                Resource r;
                if (a.Length == 4 && ScNames.TryResource(a[1], out r))
                {
                    v.DebtEnclave = Math.Max(0, I(a[0]));
                    v.DebtRes = r;
                    v.DebtUnits = Math.Max(0, I(a[2]));
                    v.DebtPaid = a[3] == "1";
                }
            }
            if (IsFv4(v)) v.SkillItems = "";
        }

        // ------------------------------------------------------------------ the brief, the console ----

        /// <summary>The favor's tooltip ("Favor: find the Faded Photograph in X." / "Favor: pay a medium bundle of food
        /// to Y.").</summary>
        public static string Describe(Prospect p)
        {
            if (p == null) return "";
            if (p.Favour == FavourKind.Keepsake)
                return string.Format(Localization.Get("scFavorKeepsakeText"), ScFavorKeepsake.ItemName(p.KeepsakeItem), p.PoiName ?? "");
            if (p.Favour == FavourKind.Debt) return string.Format(Localization.Get("scFavorDebtText"), ScFavorDebt.WhatText(p), ScFavorDebt.EnclaveName(p));
            return "";
        }

        /// <summary>The console's line for one prospect's FV4 favor.</summary>
        public static string ConsoleText(Prospect p)
        {
            // AWAITING APPROVAL (round FV4): this console line's words (in sc favor's list and sc favor keepsake|debt)
            if (p == null) return "";
            if (p.Favour == FavourKind.Keepsake)
                return "keepsake " + p.KeepsakeItem + " in " + p.PoiName + " at " + p.PoiPos + (p.PoiTier > 0 ? " (tier " + p.PoiTier + ")" : "")
                       + (p.KeepsakeSpot != Vector3i.zero ? ", box at " + p.KeepsakeSpot : ", no box yet")
                       + (p.KeepsakeTaken ? ", taken" + (string.IsNullOrEmpty(p.KeepsakeBy) ? "" : " (held by " + ScFavorKeepsake.KeeperName(p.KeepsakeBy) + ")") : "");
            if (p.Favour == FavourKind.Debt)
            {
                Enclave e = ScEnclaves.ById(p.DebtEnclave);
                return "debt " + p.DebtUnits + " " + ScNames.Key(p.DebtRes) + " unit(s) to enclave " + p.DebtEnclave
                       + (e != null ? " '" + e.Name + "'" + (e.IsHostile ? " (HOSTILE)" : "") + (e.Lost ? " (lost)" : "") : " (gone)")
                       + (p.DebtPaid ? ", paid" : ", not paid");
            }
            return "";
        }

        /// <summary>
        /// sc favor keepsake &lt;id|name&gt; [place|break|lose] and sc favor debt &lt;id|name&gt; [paid|unpaid|check]:
        /// one prospect's FV4 favor, and the steps the tests need (ScFavorKeepsake.Command, ScFavorDebt.Command).
        /// Server.
        /// </summary>
        public static void ConsoleCmd(List<string> p, Action<string> output)
        {
            // AWAITING APPROVAL (round FV4): this console command's replies (sc favor keepsake, sc favor debt; their
            // steps' replies in ScFavorKeepsake.Command and ScFavorDebt.Command)
            string verb = p[1].ToLowerInvariant();
            if (p.Count < 3)
            {
                int n = 0;
                foreach (Prospect pr in ScRegistry.Prospects.Values)
                {
                    if (verb == ScFavorRoll.Keepsake ? pr.Favour != FavourKind.Keepsake : pr.Favour != FavourKind.Debt) continue;
                    output("[SC] " + pr.Id + " " + pr.Name + ": " + ConsoleText(pr) + (pr.Started ? " - taken on" : " - not taken on") + (pr.Done ? " - DONE" : ""));
                    n++;
                }
                if (n == 0) output("[SC] no " + verb + " favor in this community - sc favor <id|name> roll " + verb + " gives one");
                output(verb == ScFavorRoll.Keepsake
                    ? "[SC] usage: sc favor keepsake <id|name> [place|break|lose]"
                    : "[SC] usage: sc favor debt <id|name> [check|paid|unpaid]");
                output("[SC] " + Line());
                return;
            }
            Prospect target = ScFavorRoll.Find(p[2]);
            if (target == null) { output("[SC] no prospect '" + p[2] + "' in this community - sc favor lists them"); return; }
            string sub = p.Count > 3 ? p[3].ToLowerInvariant() : "";
            if (verb == ScFavorRoll.Keepsake) ScFavorKeepsake.Command(target, sub, output);
            else ScFavorDebt.Command(target, sub, output);
        }

        /// <summary>This session's FV4 counts (sc favor).</summary>
        public static string Line()
        {
            // AWAITING APPROVAL (round FV4): this console line's words (sc favor, sc favor keepsake, sc favor debt; its
            // parts are ScFavorKeepsake.Line and ScFavorDebt.Line)
            return "round FV4: " + ScFavorKeepsake.Line() + "; " + ScFavorDebt.Line();
        }

        // ------------------------------------------------------------------ the journal ----

        /// <summary>A keepsake's or a debt's journal quest.</summary>
        public static bool IsQuest(Quest q)
        {
            return q != null && (string.Equals(q.ID, KeepsakeQuestId, StringComparison.OrdinalIgnoreCase)
                                 || string.Equals(q.ID, DebtQuestId, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// The favor's quest into this machine's own journal: "&lt;name&gt;'s keepsake" / "&lt;name&gt;'s debt", one
        /// objective line (the starting player's language), its marker on the building or the enclave
        /// (POIPosition/POISize: ScQuests' EnsureMapObject) until the item is found or the debt paid, then on her
        /// (MarkerPlace). error: a Localization key.
        /// </summary>
        public static bool StartQuest(EntityPlayerLocal player, Prospect p, out string error)
        {
            error = null;
            try
            {
                if (player == null || !IsFv4(p)) { error = "scInternal"; return false; }
                string id = p.Favour == FavourKind.Keepsake ? KeepsakeQuestId : DebtQuestId;
                if (QuestClass.s_Quests == null || !QuestClass.s_Quests.ContainsKey(id))
                {
                    error = "scQuestUnavailable";
                    ScLog.Err("quest class " + id + " is not loaded - Config/quests.xml did not apply");
                    return false;
                }
                if (ScQuests.FindFavour(player, p.Id) != null) { error = "scQuestAlready"; return false; }
                Quest q = QuestClass.CreateQuest(id);
                if (q == null) { error = "scQuestUnavailable"; return false; }
                string name = ScQuests.SafeName(p.Name ?? "");
                q.DataVariables[ObjectiveScTalkToSurvivor.NameVar] = name;
                Vector3 pos, size;
                if (p.Favour == FavourKind.Keepsake)
                {
                    q.DataVariables[ScQuests.TitleVar] = string.Format(Localization.Get("scQuestKeepsakeNameFmt"), name);
                    q.DataVariables[TaskVar] = ScQuests.SafeName(string.Format(Localization.Get("scObjectiveKeepsake"),
                                                                     ScFavorKeepsake.ItemName(p.KeepsakeItem), p.PoiName ?? "", name));
                    pos = new Vector3(p.PoiPos.x, p.PoiPos.y, p.PoiPos.z);
                    size = new Vector3(Math.Max(1, p.PoiWidth), 1f, Math.Max(1, p.PoiDepth));
                }
                else
                {
                    q.DataVariables[ScQuests.TitleVar] = string.Format(Localization.Get("scQuestDebtNameFmt"), name);
                    q.DataVariables[TaskVar] = ScQuests.SafeName(string.Format(Localization.Get("scObjectiveDebt"),
                                                                     ScFavorDebt.WhatText(p), ScFavorDebt.EnclaveName(p), name));
                    q.DataVariables[EnclaveVar] = p.DebtEnclave.ToString(CultureInfo.InvariantCulture);
                    q.DataVariables[EnclaveNameVar] = ScQuests.SafeName(ScFavorDebt.EnclaveName(p));
                    Enclave e = ScEnclaves.ById(p.DebtEnclave);
                    if (e != null)
                    {
                        pos = new Vector3(e.Poi.x, e.Poi.y, e.Poi.z);
                        size = new Vector3(Math.Max(1, e.Size.x), 1f, Math.Max(1, e.Size.z));
                    }
                    else
                    {
                        // this machine does not know the enclave (a client's copy without it): the marker on her
                        Vector3 g = ScQuests.GiverPosition(p);
                        pos = new Vector3(Mathf.Floor(g.x), Mathf.Floor(g.y), Mathf.Floor(g.z));
                        size = Vector3.one;
                    }
                }
                q.SetPositionData(Quest.PositionDataTypes.POIPosition, pos);
                q.SetPositionData(Quest.PositionDataTypes.POISize, size);
                q.QuestGiverID = p.Id;
                q.SetPositionData(Quest.PositionDataTypes.QuestGiver, ScQuests.GiverPosition(p));
                QuestJournal j = player.QuestJournal;
                GameManager gm = GameManager.Instance;
                if (j == null || gm == null || gm.persistentPlayers == null || gm.persistentPlayers.GetPlayerDataFromEntityID(player.entityId) == null)
                {
                    error = "scQuestFailed";
                    return false;
                }
#if SC_V34
                j.AddQuest(q, Quest.QuestSource.QuestSystem);
#else
                j.AddQuest(q);
#endif
                ScLog.Out(Word(p.Favour) + " favor quest started for " + p.Name + ": " + ConsoleText(p) + " (round FV4)");
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("fv4-startquest", e);
                error = "scQuestFailed";
                return false;
            }
        }

        /// <summary>
        /// ScQuests.TickMarkers: where an FV4 quest's marker stays - the building until the keepsake is found, the
        /// enclave until the debt is paid (the quest's own POIPosition, at the ground; a debt's: the enclave's building
        /// as this machine's records have it, else the quest's); null: on her, as the supplies quest's.
        /// </summary>
        public static Vector3? MarkerPlace(Quest q, Prospect p)
        {
            if (!IsQuest(q) || p == null) return null;
            if (p.Favour == FavourKind.Keepsake ? p.KeepsakeTaken : p.Favour != FavourKind.Debt || p.DebtPaid) return null;
            Vector3 pos, size;
            Enclave e = p.Favour == FavourKind.Debt ? ScEnclaves.ById(p.DebtEnclave) : null;
            if (e != null)
            {
                // the enclave's building now (this machine's records): a group that moved (E11) takes the marker with
                // it
                pos = new Vector3(e.Poi.x, e.Poi.y, e.Poi.z);
                size = new Vector3(Math.Max(1, e.Size.x), 1f, Math.Max(1, e.Size.z));
            }
            else if (!q.GetPositionData(out pos, Quest.PositionDataTypes.POIPosition) || !q.GetPositionData(out size, Quest.PositionDataTypes.POISize))
                return null;
            World w = ScCommunity.World;
            float cx = pos.x + size.x / 2f, cz = pos.z + size.z / 2f;
            float y = w != null ? (int)w.GetHeightAt(cx, cz) + 0.25f : pos.y;
            return new Vector3(cx + 0.5f, y, cz + 0.5f);
        }

        /// <summary>A favor ended or changed without a hand-over (the debt withdrawn): its quest leaves every journal
        /// (removed).</summary>
        internal static void CloseQuests(Prospect p)
        {
            if (p == null) return;
            EntityPlayer local = ScCommunity.LocalPlayer;
            if (local != null) ScQuests.CloseFavour(local, p.Id, false);
            ScTalkContext.CloseFavourForOthers(p.Id, false, local);
        }

        /// <summary>A quest reads stale this long (seconds) before SweepStale removes it: a client's copy can lag a
        /// fresh take-on.</summary>
        private const float StaleSeconds = 60f;
        private static readonly Dictionary<int, float> staleSince = new Dictionary<int, float>();
        private static readonly List<int> staleIds = new List<int>();

        /// <summary>
        /// Every machine (ScFavorKeepsake.LocalTick; on the server in this player's community scope): this machine's
        /// own journal - a keepsake's or a debt's quest whose survivor has another kind of favor now, or a debt to
        /// another enclave (withdrawn while this player was away, so CloseQuests never reached them), is removed once
        /// it has read so for StaleSeconds, and the player is told (a debt: scFavorDebtGone with the enclave the quest
        /// named; else scFavourGone). A survivor gone from the records is not this: ScQuestNet.StaleFavours closes
        /// those (a client's report).
        /// </summary>
        internal static void SweepStale(EntityPlayerLocal lp, float now)
        {
            QuestJournal j = lp != null ? lp.QuestJournal : null;
            if (j == null || j.quests == null) { staleSince.Clear(); return; }
            staleIds.Clear();
            for (int i = 0; i < j.quests.Count; i++)
            {
                Quest q = j.quests[i];
                if (q == null || q.CurrentState != Quest.QuestState.InProgress || !IsQuest(q)) continue;
                Prospect p = ScRegistry.GetProspect(q.QuestGiverID);
                if (p == null) continue;
                bool debt = string.Equals(q.ID, DebtQuestId, StringComparison.OrdinalIgnoreCase);
                if (p.Favour == (debt ? FavourKind.Debt : FavourKind.Keepsake) && (!debt || QuestEnclave(q) == p.DebtEnclave)) continue;
                staleIds.Add(q.QuestGiverID);
            }
            if (staleIds.Count == 0) { staleSince.Clear(); return; }
            var drop = new List<int>();
            foreach (int id in staleSince.Keys) if (!staleIds.Contains(id)) drop.Add(id);
            foreach (int id in drop) staleSince.Remove(id);
            foreach (int id in staleIds)
            {
                float since;
                if (!staleSince.TryGetValue(id, out since) || now < since) { staleSince[id] = now; continue; }
                if (now - since < StaleSeconds) continue;
                staleSince.Remove(id);
                Quest q = ScQuests.FindFavour(lp, id);
                if (q == null || !IsQuest(q)) continue;
                bool debt = string.Equals(q.ID, DebtQuestId, StringComparison.OrdinalIgnoreCase);
                string name = "", enclave = "";
                if (q.DataVariables != null)
                {
                    q.DataVariables.TryGetValue(ObjectiveScTalkToSurvivor.NameVar, out name);
                    q.DataVariables.TryGetValue(EnclaveNameVar, out enclave);
                }
                ScQuests.CloseFavour(lp, id, false);
                ScLog.Out(lp.PlayerDisplayName + "'s " + (debt ? "debt" : "keepsake") + " quest for " + (name ?? "") + " removed - her favor is another now"
                          + " (it changed while this player was away; round FV4)");
                if (debt)
                    ScCommunity.TellKey(lp, "scFavorDebtGone", "", name ?? "",
                                        string.IsNullOrEmpty(enclave) ? Localization.Get("scFavorDebtEnclaveGone") : enclave);
                else ScCommunity.TellKey(lp, "scFavourGone", "");
            }
        }

        /// <summary>The enclave id a debt's quest named when it started (EnclaveVar); 0 for none.</summary>
        private static int QuestEnclave(Quest q)
        {
            string v;
            return q != null && q.DataVariables != null && q.DataVariables.TryGetValue(EnclaveVar, out v) ? Math.Max(0, I(v)) : 0;
        }

        // ------------------------------------------------------------------ the tick (server) ----

        /// <summary>The server's tick, per community in scope (ScTicker, after ScVisit.Tick): the keepsakes' boxes, the
        /// debts' enclaves.</summary>
        public static void Tick(World w)
        {
            try
            {
                if (w == null || !ScRegistry.Loaded || !ScCommunity.IsHost) return;
                ScFavorKeepsake.Tick(w);
                ScFavorDebt.Tick(w);
            }
            catch (Exception e)
            {
                ScLog.Once("fv4-tick", e);
            }
        }

        /// <summary>The server's answer to a hand-over: the favor's quest closes on the sender's own journal
        /// (ScActionsMembers' rule).</summary>
        internal static void CloseFavourFor(EntityPlayer sender, int prospectId, bool completed, ScActionReply reply)
        {
            if (sender is EntityPlayerLocal) ScQuests.CloseFavour(sender, prospectId, completed);
            else reply.SetHint(ScActionsMembers.HintCloseFavour, prospectId).SetHint(ScActionsMembers.HintCloseDone, completed ? 1 : 0);
        }

        /// <summary>
        /// The hand-over's gates (ScActionsMembers.HandOverRefusal's, for FV4's kinds): null when it may go ahead - the
        /// favor open, after her yes, a home and room for her (never the item or the goods when the join that follows
        /// would be refused). Not "taken on" (Started): the find and the payment it follows were only possible while it
        /// was, and a player who left or lost the community since can un-take it (ScMembership) with the item or the
        /// paid debt still to hand over. silent: no tooltip (a favor no longer open).
        /// </summary>
        internal static string HandOverRefusal(EntityPlayer sender, Prospect p, FavourKind kind, out bool silent)
        {
            silent = false;
            if (p == null || p.Favour != kind || p.Done) { silent = true; return "scFavourGone"; }
            if (!ScEnclaveDeals.FavourMayCount(p)) { silent = true; return "scFavourGone"; }
            if (ScRegistry.Current.Personal) return null;
            if (ScVisit.BeforeYes(p)) { silent = true; return "scFavourGone"; }
            if (!ScZone.EnsureHomeFor(sender)) return ScZone.NeedHomeKey();
            if (ScRegistry.Members.Count >= ScConfig.MaxMembers) return "scRosterFull";
            return null;
        }

        // ------------------------------------------------------------------ text helpers ----

        internal static string Clean(string s)
        {
            if (s == null) return "";
            return s.Replace("\r", "").Replace("\n", " ").Replace("=", "-").Replace(";", ",").Trim();
        }

        internal static string Vec(Vector3i v)
        {
            return v.x.ToString(CultureInfo.InvariantCulture) + "," + v.y.ToString(CultureInfo.InvariantCulture) + "," + v.z.ToString(CultureInfo.InvariantCulture);
        }

        internal static bool TryVec(string s, out Vector3i v)
        {
            v = Vector3i.zero;
            string[] p = (s ?? "").Split(',');
            int x, y, z;
            if (p.Length != 3) return false;
            if (!int.TryParse(p[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out x)) return false;
            if (!int.TryParse(p[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out y)) return false;
            if (!int.TryParse(p[2].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out z)) return false;
            v = new Vector3i(x, y, z);
            return true;
        }

        private static int I(string s)
        {
            int v;
            return int.TryParse((s ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : 0;
        }
    }
}
