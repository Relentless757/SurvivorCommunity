using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FV4 (2026-12-12; research favors_v2 DESIGN.md 3E, D26, D29, D34): her debt to an enclave.
    ///   the roll   a known enclave that is not hostile (and on the map) within DebtEnclaveRange m of your home, one no
    ///              other open debt of the community is owed to; one of the five classic resources the group does not
    ///              live on (as their own resource request picks), and her tier's bundle of it
    ///              (ScEncRequests.AmountUnits: tier 1 small, 2 medium, 3 large - BundleUnits). None such here: the
    ///              kind is skipped.
    ///   the pay    while it is open (taken on, not paid), the enclave's leader has the row "I'm here to settle {0}'s
    ///              debt." (scDebtPay; its text made by PayRow): the bundles leave the talker's own bag as the
    ///              request's hand-over does (ScEncRequests.TakeForRequest), the server checks them (favor.debt, mode
    ///              1) and the leader says "So they sent you to pay up. Fine. Tell them we're square." (scDebtLeader,
    ///              the request's reply statement). No standing change (D34) and no escort (D29).
    ///   the end    her row "Your debt's settled." (favor.debt, mode 2): the favor done, the join of the same row
    ///              (ScJoin).
    ///   withdrawn  the enclave turned hostile to the community or gone (fallen, disbanded) before she was told it is
    ///              settled: the favor is withdrawn and she rolls another (Tick). The community is told when it had
    ///              been taken on (scFavorDebtGone), the quest leaves every journal; one nobody took on just changes
    ///              (her next talk's). A debt already paid stays paid (she can still be told).
    /// </summary>
    public static class ScFavorDebt
    {
        /// <summary>The leader's row (dialogs.xml): its words made here (PayRow, through
        /// ScEncRequests.FillRow).</summary>
        public const string PayRowId = "scDebtPay";
        public const int ModePay = 1, ModeSettle = 2;

        private static int payRowFor = -1;
        private static float payRowAt = -10f;
        private static string payRowText = "";
        private static int rolls, noEnclave, paid, settled, withdrawn;

        /// <summary>Game start: this session's state.</summary>
        public static void Reset()
        {
            payRowFor = -1;
            payRowAt = -10f;
            payRowText = "";
            rolls = noEnclave = paid = settled = withdrawn = 0;
            names.Clear();
        }

        internal static string Line()
        {
            return "debts rolled " + rolls + " (no enclave " + noEnclave + "), paid " + paid + ", settled " + settled + ", withdrawn " + withdrawn;
        }

        // ------------------------------------------------------------------ the roll (server) ----

        /// <summary>ScFavorRoll.Roll's debt: an enclave, a resource and her tier's units. False with no enclave here
        /// (skipped).</summary>
        internal static bool TryRoll(Prospect p, int tier, GameRandom rnd, StringBuilder how)
        {
            if (!ScZone.HasHome) { how.Append("debt: no home; "); noEnclave++; return false; }
            Vector3i home = ScZone.Home;
            var owed = new HashSet<int>();
            foreach (Prospect o in ScRegistry.Prospects.Values)
                if (o != p && o.Favour == FavourKind.Debt && !o.Done && o.DebtEnclave > 0) owed.Add(o.DebtEnclave);
            var pool = new List<Enclave>();
            float range = Math.Max(100, ScConfig.DebtEnclaveRange);
            foreach (Enclave e in ScEnclaves.All)
            {
                if (e == null || !e.Known || e.IsHostile || e.Lost || owed.Contains(e.Id)) continue;
                if (ScRunners.XZ(e.Centre, new Vector3(home.x, home.y, home.z)) > range) continue;
                pool.Add(e);
            }
            if (pool.Count == 0)
            {
                how.Append("debt: no known enclave that is not hostile within ").Append(Mathf.RoundToInt(range)).Append(" m of home; ");
                noEnclave++;
                return false;
            }
            Enclave pick = pool[rnd != null ? rnd.RandomRange(0, pool.Count) : 0];
            int own = ScEncRequests.OwnResource(pick.Kind);
            var res = new List<int>();
            for (int i = 0; i < ScNames.ClassicCount; i++) if (i != own) res.Add(i);
            Resource r = (Resource)res[rnd != null ? rnd.RandomRange(0, res.Count) : 0];
            p.Favour = FavourKind.Debt;
            p.DebtEnclave = pick.Id;
            p.DebtRes = r;
            p.DebtUnits = ScEncRequests.AmountUnits(r, Math.Max(1, Math.Min(3, tier)));
            p.DebtPaid = false;
            rolls++;
            how.Append("debt: ").Append(p.DebtUnits).Append(" ").Append(ScNames.Key(r)).Append(" unit(s) to ").Append(pick.Name)
               .Append(" (enclave ").Append(pick.Id).Append(", ").Append(Mathf.RoundToInt(ScRunners.XZ(pick.Centre, new Vector3(home.x, home.y, home.z))))
               .Append(" m from home; ").Append(pool.Count).Append(" candidate(s))");
            return true;
        }

        // ------------------------------------------------------------------ text ----

        /// <summary>What she owes, in this machine's language: "a medium bundle of food".</summary>
        public static string WhatText(Prospect p)
        {
            if (p == null) return "";
            return ScEncRequests.AmountText(p.DebtRes, p.DebtUnits, Localization.Get("scEncReqRes" + p.DebtRes));
        }

        /// <summary>The enclave's name (this machine's records: a client's copy has the enclaves too); "" when it is
        /// gone.</summary>
        public static string EnclaveName(Prospect p)
        {
            Enclave e = p != null ? ScEnclaves.ById(p.DebtEnclave) : null;
            return e != null ? e.Name ?? "" : "";
        }

        /// <summary>
        /// The leader's row text (ScEncRequests.FillRow, every frame while the row shows): "I'm here to settle
        /// &lt;name&gt;'s debt." for the open debt owed to the enclave of the leader being talked to - made at most
        /// once a second.
        /// </summary>
        public static string PayRow()
        {
            EntityPlayerLocal lp = ScCommunity.LocalPlayer;
            EntityAlive leader = lp != null ? ScFavours.CurrentNpc(lp) : null;
            int id = leader != null ? leader.entityId : -1;
            float now = Time.realtimeSinceStartup;
            if (id == payRowFor && now - payRowAt < 1f && now >= payRowAt) return payRowText;
            payRowFor = id;
            payRowAt = now;
            Prospect p = OpenAt(lp, leader);
            payRowText = string.Format(Localization.Get("scDebtPayRow"), p != null ? p.Name ?? "" : "");
            return payRowText;
        }

        /// <summary>
        /// The open debt (taken on, not done, not paid) this player's community owes the enclave of this leader - the
        /// host's records (LeaderAt: the leader alive at home, the enclave not hostile, on the map) or a client's facts
        /// and copy. Null for none.
        /// </summary>
        internal static Prospect OpenAt(EntityPlayer player, EntityAlive leader)
        {
            if (player == null || leader == null) return null;
            int encId;
            if (ScCommunity.IsHost)
            {
                Enclave e;
                EnclaveRequest r;
                if (!ScEncRequests.LeaderAt(leader, out e, out r)) return null;
                encId = e.Id;
                using (ScRegistry.Use(player)) return OpenFor(encId);
            }
            ScTalkFacts f = ScEncTalk.Of(leader);
            if (!ScEncTalk.Has(f, ScTalkFacts.EncLeaderTalking)) return null;
            return OpenFor(f.EncId);
        }

        /// <summary>The community in scope's open debt to this enclave (its registry, or a client's copy).</summary>
        private static Prospect OpenFor(int encId)
        {
            if (encId <= 0) return null;
            foreach (Prospect p in ScRegistry.Prospects.Values)
                if (p.Favour == FavourKind.Debt && p.Started && !p.Done && !p.DebtPaid && p.DebtEnclave == encId) return p;
            return null;
        }

        // ---------------------------------------------------------- the pay (every machine, then the server) ----

        /// <summary>
        /// "I'm here to settle {0}'s debt." (the leader's row): the bundles out of this machine's own bag, then the
        /// server's check - the host inline (its reply line set here), a client through the enclave talk's request (its
        /// "..." line until the answer, the bundles given back on any refusal). Nothing carried: the leader's "You
        /// don't seem to have it on you.".
        /// </summary>
        internal static void Pay(EntityPlayer player)
        {
            EntityPlayerLocal lp = player as EntityPlayerLocal;
            EntityAlive leader = ScFavours.CurrentNpc(player);
            if (lp == null || leader == null) return;
            Prospect p = OpenAt(player, leader);
            var taken = new List<ItemStack>();
            bool carried = p != null && ScEncRequests.TakeForRequest(lp, EnclaveRequest.KindResource, (int)p.DebtRes, p.DebtUnits, taken);
            if (ScCommunity.IsHost)
            {
                Enclave e;
                EnclaveRequest r;
                // the FV4 review: the leader died, left home or turned hostile since the row showed - PayCore refuses
                // ("Never mind that now. It's settled.", nothing kept); the line goes to the enclave the talk's
                // statement reads (ScEncDialog.Fill: the speaker's own, whatever its state), so it is never blank
                if (!ScEncRequests.LeaderAt(leader, out e, out r) && e == null) e = ScEnclavePeople.EnclaveOf(ScEnclavePeople.PersonOf(leader));
                string key;
                bool ok;
                using (ScRegistry.Use(lp))
                    ok = p != null && carried && PayCore(lp, leader, p.Id, taken, out key);
                if (p == null) key = "scEncReqGone";
                else if (!carried) key = "scEncReqNotCarried";
                else if (!ok) key = KeyOfLast;
                else key = "scDebtLeader";
                if (!ok && taken.Count > 0) ScItemTx.GiveToLocal(lp, taken);
                // no enclave behind the speaker at all (a body no longer one of its people): no reply line is set - the
                // statement is not an enclave's (ScEncDialog.Fill hands it to ScBands.Fill), so it reads none of it
                if (e != null) ScEncRequests.SetReplyFor(e, key, "");
                else ScLog.Out(lp.PlayerDisplayName + "'s debt payment: the leader is no enclave's person now - nothing taken (round FV4)");
                return;
            }
            string[] strs = carried ? ScItemTx.EncodeAll(taken) : null;
            if (carried && strs == null) { ScItemTx.GiveToLocal(lp, taken); taken.Clear(); }
            // nothing carried (or nothing sendable): the server's answer is the leader's refusal line all the same
            ScEncTalk.Ask(player, "favor.debt", leader.entityId, new[] { p != null ? p.Id : -1, ModePay }, strs, ScEncTalk.LineRequest, taken);
        }

        /// <summary>The refusal key of the last PayCore that said no.</summary>
        private static string KeyOfLast = "scEncReqGone";

        /// <summary>
        /// The server's check of a payment (the community in scope: the payer's): the leader alive at home, the enclave
        /// not hostile and on the map, her open debt to it, bundles of its resource that cover the units. Then paid -
        /// no standing change (D34). key: the leader's line ("scDebtLeader", else the refusal's).
        /// </summary>
        private static bool PayCore(EntityPlayer sender, EntityAlive leader, int pid, List<ItemStack> stacks, out string key)
        {
            key = KeyOfLast = "scEncReqGone";
            Enclave e;
            EnclaveRequest r;
            if (!ScEncRequests.LeaderAt(leader, out e, out r)) return false;
            Prospect p = ScRegistry.OwnProspect(pid);
            if (p == null || p.Favour != FavourKind.Debt || !p.Started || p.Done || p.DebtPaid || p.DebtEnclave != e.Id) return false;
            key = KeyOfLast = "scEncReqNotCarried";
            if (stacks == null || stacks.Count == 0) return false;
            int got = 0;
            foreach (ItemStack s in stacks)
            {
                Resource rr;
                int u;
                if (s == null || !ScStockpile.IsBundle(s, out rr, out u) || rr != p.DebtRes) return false;
                got += u * s.count;
            }
            if (got < Math.Max(1, p.DebtUnits)) return false;
            p.DebtPaid = true;
            paid++;
            ScRegistry.SaveAtomic();
            key = KeyOfLast = "scDebtLeader";
            ScLog.Out(sender.PlayerDisplayName + " paid " + p.Name + "'s debt to " + e.Name + ": " + got + " " + ScNames.Key(p.DebtRes) + " unit(s) for "
                      + p.DebtUnits + (got > p.DebtUnits ? " (the rest a gift)" : "") + " - no standing change (round FV4, D34)");
            return true;
        }

        /// <summary>
        /// favor.debt leader|npc, prospect, mode. ModePay (from the leader's talk): a remote player's payment - the
        /// stacks their machine took (strs), the answer a reply line (as the enclave request's hand-over); nothing kept
        /// on a refusal. ModeSettle (from her talk): "Your debt's settled." - the favor done (the join is the same
        /// row's ScJoin).
        /// </summary>
        [ScAction("favor.debt", ScActionAccess.Community)]
        private static void Op(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            int mode = args.Int(2, 0);
            if (mode == ModePay)
            {
                EntityAlive leader = NpcInReach(sender, args.Int(0, -1));
                string key = "scEncReqGone";
                bool ok = leader != null && PayCore(sender, leader, args.Int(1, -1), ScItemTx.DecodeAll(args.Strs), out key);
                if (ok) reply.Done();
                else reply.Fail("", "");
                reply.SetHint(ScEncTalk.HintKey, string.IsNullOrEmpty(key) ? "scEncReqGone" : key);
                if (leader != null) ScTalkContext.SendFactsAfter(sender, leader);
                return;
            }
            if (mode != ModeSettle) { reply.Fail(""); return; }
            int npcId = args.Int(0, -1);
            Prospect p = ScRegistry.OwnProspect(npcId);
            bool silent;
            string why = ScFavorFv4.HandOverRefusal(sender, p, FavourKind.Debt, out silent);
            if (why != null) { reply.Fail(silent ? "" : why); return; }
            if (!ScActionsMembers.FavourInReach(sender, npcId)) { reply.Fail(""); return; }
            if (!p.DebtPaid) { reply.Fail("scDebtNotPaid"); return; }
            ScFavours.MarkDone(ScCommunity.FindNpc(npcId), p, sender, false);
            if (!p.Done) { reply.Fail(""); return; }
            settled++;
            ScRegistry.SaveAtomic();
            ScFavorFv4.CloseFavourFor(sender, p.Id, true, reply);
            ScLog.Out(p.Name + "'s debt to " + EnclaveName(p) + " is settled (told by " + sender.PlayerDisplayName + ") - she may join (round FV4)");
            reply.Done();
        }

        /// <summary>The body by id, alive, within talk range of a remote sender (the enclave talk's own
        /// rule).</summary>
        private static EntityAlive NpcInReach(EntityPlayer sender, int id)
        {
            World w = ScCommunity.World;
            EntityAlive npc = w != null && id > 0 ? ScNpc.As(ScNpc.Loaded(w, id)) : null;
            if (npc == null || npc.IsDead() || sender == null) return null;
            if (sender is EntityPlayerLocal) return npc;
            return (npc.position - sender.position).sqrMagnitude <= ScTalkContext.TalkRange * ScTalkContext.TalkRange ? npc : null;
        }

        // ------------------------------------------------------------------ withdrawn (server) ----

        private static readonly List<Prospect> scratch = new List<Prospect>();
        /// <summary>The names of the enclaves open debts are owed to, as last seen (a fallen one is gone from the
        /// records at once).</summary>
        private static readonly Dictionary<int, string> names = new Dictionary<int, string>();

        /// <summary>
        /// ScFavorFv4.Tick (server, the community in scope): a debt not done whose enclave turned hostile to this
        /// community or is gone (fallen, disbanded) is withdrawn - she rolls another. A paid one stays (it was settled
        /// before the enclave changed). An enclave only off the map for this load (Lost) keeps it: it may come back.
        /// </summary>
        internal static void Tick(World w)
        {
            scratch.Clear();
            foreach (Prospect p in ScRegistry.Prospects.Values)
            {
                if (p.Favour != FavourKind.Debt || p.Done || p.DebtPaid) continue;
                Enclave e = ScEnclaves.ById(p.DebtEnclave);
                if (e != null && !string.IsNullOrEmpty(e.Name)) names[e.Id] = e.Name;
                if (e == null || e.IsHostile) scratch.Add(p);
            }
            for (int i = 0; i < scratch.Count; i++) Withdraw(w, scratch[i]);
            scratch.Clear();
        }

        /// <summary>The debt withdrawn: told (when taken on), its quest gone, another favor rolled, the mark and the
        /// save.</summary>
        private static void Withdraw(World w, Prospect p)
        {
            Enclave e = ScEnclaves.ById(p.DebtEnclave);
            string name = e != null ? e.Name ?? "" : "";
            if (string.IsNullOrEmpty(name)) names.TryGetValue(p.DebtEnclave, out name);
            string why = e == null ? "the enclave is gone" : "the enclave turned hostile";
            if (string.IsNullOrEmpty(name)) name = Localization.Get("scFavorDebtEnclaveGone");
            bool told = p.Started;
            if (p.Started)
            {
                ScFavorFv4.CloseQuests(p);
                p.Started = false;
            }
            EntityAlive npc = ScCommunity.FindNpc(p.Id);
            string how = ScFavorRoll.Roll(p, npc, npc != null ? npc.rand ?? (w != null ? w.GetGameRandom() : null) : (w != null ? w.GetGameRandom() : null));
            if (npc != null) ScCommunity.SetSynced(npc, "sc_favour", ScVisit.FavourMark(p));
            withdrawn++;
            ScRegistry.SaveAtomic();
            ScLog.Out(p.Name + "'s debt withdrawn (" + why + (told ? ", it was taken on: the community is told" : "") + "): " + how + " (round FV4)");
            if (told) ScPlayers.TellCommunityKey("scFavorDebtGone", "", p.Name ?? "", name);
        }

        // ------------------------------------------------------------------ the console ----

        /// <summary>sc favor debt &lt;id|name&gt; [check|paid|unpaid]: her debt's state, the enclave check now, paid or
        /// not.</summary>
        internal static void Command(Prospect p, string sub, Action<string> output)
        {
            // AWAITING APPROVAL (round FV4): this console command's replies (sc favor debt <id|name>
            // [check|paid|unpaid])
            if (p.Favour != FavourKind.Debt) { output("[SC] " + p.Name + "'s favor is no debt (" + p.Favour + ") - sc favor " + p.Id + " roll debt"); return; }
            if (sub == "paid" || sub == "unpaid")
            {
                p.DebtPaid = sub == "paid";
                ScRegistry.SaveAtomic();
                output("[SC] " + p.Name + "'s debt marked " + sub + " (her row \"" + Localization.Get("scDebtSettled") + "\" " + (p.DebtPaid ? "shows once it is taken on" : "is gone") + ")");
            }
            else if (sub == "check")
            {
                World w = ScCommunity.World;
                Tick(w);
                output("[SC] the enclave check ran: " + (p.Favour == FavourKind.Debt ? "the debt stands" : "the debt was withdrawn - she now has: " + ScFavours.Describe(p)));
                return;
            }
            else if (sub.Length > 0) { output("[SC] usage: sc favor debt <id|name> [check|paid|unpaid]"); return; }
            Enclave e = ScEnclaves.ById(p.DebtEnclave);
            output("[SC] " + p.Id + " " + p.Name + ": " + ScFavorFv4.ConsoleText(p) + (p.Started ? " - taken on" : " - not taken on") + (p.Done ? " - DONE" : "")
                   + (e != null ? " | its leader: " + (ScEnclavePeople.LeaderOf(e) != null ? ScEnclavePeople.LeaderOf(e).Name : "none") + " at " + e.Poi
                                  + (e.Known ? "" : " (not known: sc enclave reveal " + e.Id + ")") : ""));
        }
    }
}
