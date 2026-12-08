using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SurvivorCommunity
{
    // round IN4, 2026-11-30: Influence reaches the players - what each machine shows of its own player's Influence (the community window's
    // header and its Influence view, the Home Status HUD, the packing strip, the member panel's marks) and what the server sends a client
    // for it. The Influence plan's section 4 and the user's IN4 decisions (section 7) are the spec:
    // - Own balance only (decision 16): a client gets its OWN balance and its own recent changes, never another player's. They ride the
    //   receiver's own lines after its community's derived block (ScCommunityView.ReceiverLines -> ReceiverLines here): inf= the balance it
    //   spends from now (its entry, or the community's shared pool while that is on), infh= its last HistoryShown changes in the community it
    //   is in (kind, delta, day, flags, an argument; never a platform id). ScMirror resends a client whose own lines changed (SendChangedRoles),
    //   at most every 2 s or at once after a save - every change saves (SaveAtomic).
    // - The shared pool (InfluenceShared, decision 22): infp= in the community's derived block while its pool is on - every player of it
    //   earns into it and spends from it, so it is the same number for all of them.
    // - Reply hints: every op that changed the sender's balance answers inf=<the balance after> (ScActions.Dispatch), so a client's window,
    //   strip and HUD show it before the next block; the stockpile's ops also say what was earned (infearn), paid (infpaid) or given back
    //   (infback), for the strip's line.
    // - Prices, the earn amounts and the stipend are not sent: a client reads SC's config from the server's own blocks.xml (round mt1, part
    //   C), so ScConfig holds the server's numbers on every machine.
    // - Influence off (the Influence key): nothing is sent (the bytes are as before) and nothing is shown.
    // - Protocol 13 (ScNet): the derived block's new keys and the gear view's hers mask (ScMemberGear's vh). A client on the IN3 build
    //   (protocol 12) is told the versions differ and gets no copy, as with every protocol change.
    // The host's own player (single player, a listen host) reads the same lines built from the registry (Take), so every machine shows the
    // same words from the same parser.

    /// <summary>Round IN4: Influence for the players - the receiver lines, the reply hints and this machine's own view of it (see the file's top).</summary>
    public static class ScInfluenceView
    {
        // ---- the derived block's keys ----
        /// <summary>The receiver's own lines: the balance it spends from now.</summary>
        public const string BalanceKey = "inf";
        /// <summary>The receiver's own lines: its last changes in the community it is in (EncodeHistory).</summary>
        public const string HistoryKey = "infh";
        /// <summary>The community's block: its shared pool while InfluenceShared has it on.</summary>
        public const string PoolKey = "infp";

        // ---- reply hints ----
        /// <summary>Any op that changed the sender's balance: the balance after it (ScActions.Dispatch).</summary>
        public const string HintBalance = "inf";
        /// <summary>stock.deposit: what the deposit earned; stock.withdraw: what the Take cost; stock.refund: what came back.</summary>
        public const string HintEarned = "infearn", HintPaid = "infpaid", HintBack = "infback";

        /// <summary>The changes a client gets (the window shows them all, newest first).</summary>
        public const int HistoryShown = 8;
        /// <summary>A change's argument (a name) is cut to this many characters on the wire.</summary>
        private const int ArgMax = 40;

        // ---- the kinds of change (infh=); each one's words are scIn4H_&lt;kind&gt; ----
        public const string KGrant = "grant", KMerge = "merge", KAdmin = "admin", KPoolIn = "poolin", KPoolOut = "poolout", KLost = "lost",
                            KDeposit = "dep", KRequest = "req", KSiege = "siege", KFavor = "favor", KRescue = "rescue", KOutpostHeld = "ophold",
                            KHomeHeld = "home", KRetaken = "retake", KStipend = "stip", KThreat = "threat", KTake = "take", KTakeBack = "takeback",
                            KRadio = "radio", KRadioBack = "radioback", KGear = "gear", KOther = "other";
        /// <summary>Round FB1: a Facilities tab action paid for (ScFacilityCosts.Charged; the argument is the action's name
        /// key).</summary>
        public const string KFac = "fac";
        /// <summary>Round IN5: a special zombie the player killed, or one their follower killed (ScInfluenceKills.Reason); the argument is its name ("a Screamer").</summary>
        public const string KKill = "kill", KKillFollower = "killf";

        // ------------------------------------------------------------------ the server ----

        /// <summary>
        /// Server, ScCommunityView.ReceiverLines: the receiver's own Influence lines (inf=, infh=), from its platform id on the server - never
        /// a number it sent, never another player's. "" with Influence off, for a client whose id did not resolve (never the host's empty
        /// id), or for one in no community the server can tell.
        /// </summary>
        internal static string ReceiverLines(ClientInfo ci)
        {
            try
            {
                if (ci == null || !ScInfluence.On) return "";
                PlatformUserIdentifierAbs id = ci.InternalId;
                string pid = id != null ? id.CombinedString ?? "" : "";
                return pid.Length == 0 ? "" : LinesFor(pid);
            }
            catch (Exception e)
            {
                ScLog.Once("in4-receiver-lines", e);
                return "";
            }
        }

        /// <summary>
        /// The player's own lines - inf= (what they spend from now, read only: nothing is settled or saved here) and infh= (their last
        /// HistoryShown changes in the community they are in, when they have any). "" when Influence is off or they are in no community.
        /// The empty id is the caller's to allow (only this machine's own player with no platform id).
        /// </summary>
        internal static string LinesFor(string pid)
        {
            if (pid == null || !ScInfluence.On) return "";
            CommunityState cs = ScInfluence.Locate(pid, false);
            if (cs == null) return "";
            var sb = new StringBuilder();
            sb.Append(BalanceKey).Append('=').Append(ScInfluence.BalanceOf(cs, pid).ToString(CultureInfo.InvariantCulture)).Append('\n');
            string h = EncodeHistory(ScInfluence.History(pid), cs.Id);
            if (h.Length > 0) sb.Append(HistoryKey).Append('=').Append(h).Append('\n');
            return sb.ToString();
        }

        /// <summary>Server, ScMirror.BuildDerivedIn: infp= (the community's shared pool) while its pool is on; "" otherwise (the block as before).</summary>
        internal static string CommunityLines(int cid)
        {
            try
            {
                if (!ScInfluence.On) return "";
                CommunityState cs = ScCommunities.ById(cid);
                if (cs == null || !cs.InfluencePoolOn) return "";
                return PoolKey + "=" + cs.InfluencePool.ToString(CultureInfo.InvariantCulture) + "\n";
            }
            catch (Exception e)
            {
                ScLog.Once("in4-community-lines", e);
                return "";
            }
        }

        /// <summary>
        /// Server, ScActions.Dispatch: the balance player p spends from now, read only (-1: Influence off, an id that did not resolve, no
        /// community). Compared before and after an op: a change answers HintBalance.
        /// </summary>
        internal static int Peek(EntityPlayer p)
        {
            try
            {
                if (p == null || !ScInfluence.On || !ScRegistry.Loaded) return -1;
                string pid = ScPlayers.IdOf(p);
                if (pid.Length == 0 && !(p is EntityPlayerLocal)) return -1;
                CommunityState cs = ScInfluence.Locate(pid, false);
                return cs != null ? ScInfluence.BalanceOf(cs, pid) : -1;
            }
            catch (Exception e)
            {
                ScLog.Once("in4-peek", e);
                return -1;
            }
        }

        /// <summary>
        /// infh='s text: the last HistoryShown changes of the list that were in community cid, oldest first, as kind:delta:day:flags:arg
        /// entries joined by ',' (flags: p = the shared pool; arg escaped as cpl='s names are, at most ArgMax characters). "" for none.
        /// </summary>
        internal static string EncodeHistory(IReadOnlyList<ScInfluence.Change> history, int cid)
        {
            if (history == null || history.Count == 0) return "";
            var mine = new List<ScInfluence.Change>();
            for (int i = 0; i < history.Count; i++)
                if (history[i] != null && history[i].Cid == cid && history[i].Delta != 0) mine.Add(history[i]);
            int from = Math.Max(0, mine.Count - HistoryShown);
            var sb = new StringBuilder();
            for (int i = from; i < mine.Count; i++)
            {
                ScInfluence.Change c = mine[i];
                string arg;
                string kind = Classify(c.Reason, out arg);
                if (arg.Length > ArgMax) arg = arg.Substring(0, ArgMax);
                if (sb.Length > 0) sb.Append(',');
                sb.Append(kind).Append(':').Append(c.Delta.ToString(CultureInfo.InvariantCulture)).Append(':')
                  .Append(c.Day.ToString(CultureInfo.InvariantCulture)).Append(':').Append(c.Pool ? "p" : "").Append(':')
                  .Append(ScCommunityView.Escape(arg));
            }
            return sb.ToString();
        }

        /// <summary>The notes the earns and the penalty add after a reason (the Leadership bonus, a player offline, the cap, a penalty cut).</summary>
        private static readonly Regex Notes = new Regex(@"( \((Leadership \d+: [^)]*|offline: no Leadership bonus read|\d+ more past today's cap of \d+ dropped|\d+ due, \d+ there)\))+$",
                                                         RegexOptions.CultureInvariant);

        /// <summary>
        /// A change's reason (the log's English words, as ScInfluence, ScInfluenceEarn, ScInfluenceSpend and ScInfluenceGear write them) as a
        /// kind and its argument (a name, a resource key, a radio act, a morale) - the words a player reads are the kind's own (scIn4H_kind),
        /// in their language. A reason no kind matches is KOther with the reason itself.
        /// </summary>
        internal static string Classify(string reason, out string arg)
        {
            arg = "";
            string r = Notes.Replace((reason ?? "").Trim(), "");
            if (r == ScInfluence.ReasonGrant) return KGrant;
            if (r.StartsWith(ScInfluence.ReasonMerge, StringComparison.Ordinal) || r.StartsWith("to ", StringComparison.Ordinal)) return KMerge;
            if (r.StartsWith(ScInfluence.ReasonAdmin, StringComparison.Ordinal)) return KAdmin;
            if (r == ScInfluence.ReasonPoolOn) return KPoolIn;
            if (r == ScInfluence.ReasonPoolOff) return KPoolOut;
            if (r.StartsWith("lost:", StringComparison.Ordinal)) return KLost;
            if (r.StartsWith("deposited ", StringComparison.Ordinal)) return KDeposit;
            if (r.StartsWith("enclave request #", StringComparison.Ordinal))
            {
                int f = r.IndexOf(" for ", StringComparison.Ordinal);
                if (f > 0) arg = Between(r, f + 5, " done");
                return KRequest;
            }
            if (Prefix(r, "helped hold the siege at ", null, out arg)) return KSiege;
            if (Prefix(r, "favor for ", " done", out arg)) return KFavor;
            if (Prefix(r, "rescued ", null, out arg)) return KRescue;
            if (Prefix(r, "held outpost ", " against an attack", out arg)) return KOutpostHeld;
            if (r == "held the home against an attack") return KHomeHeld;
            if (Prefix(r, "cleared outpost ", " again", out arg)) return KRetaken;
            if (r.StartsWith("stipend for day ", StringComparison.Ordinal))
            {
                int m = r.IndexOf("(morale ", StringComparison.Ordinal);
                if (m > 0) arg = Between(r, m + 8, ")");
                return KStipend;
            }
            if (Prefix(r, "threatened ", null, out arg)) return KThreat;
            // round IN5: a special kill (ScInfluenceKills.Reason) - the argument is its name, without the class in brackets
            if (Prefix(r, "killed ", " (", out arg)) return KKill;
            if (r.StartsWith("their follower ", StringComparison.Ordinal))
            {
                int k = r.LastIndexOf(" killed ", StringComparison.Ordinal);
                if (k > 0)
                {
                    arg = Between(r, k + 8, " (");
                    return KKillFollower;
                }
            }
            if (Prefix(r, "took a small ", " bundle from the stockpile", out arg)) return KTake;
            if (Prefix(r, "a small ", " bundle went back to the stockpile", out arg)) return KTakeBack;
            if (r.StartsWith("the withdrawal failed", StringComparison.Ordinal)) return KTakeBack;
            if (Prefix(r, "the radio call to ", " fell through", out arg))
            {
                int p = arg.IndexOf(" fell through", StringComparison.Ordinal);
                if (p >= 0) arg = arg.Substring(0, p);
                return KRadioBack;
            }
            // round FB1: "facility: <name key>[@<facility's name key>][ (member)]" (ScFacilityCosts.Reason; fix F1 added the
            // facility)
            if (r.StartsWith(ScFacilityCosts.ReasonPrefix, StringComparison.Ordinal))
            {
                string rest = r.Substring(ScFacilityCosts.ReasonPrefix.Length);
                int sp = rest.IndexOf(' ');
                arg = sp > 0 ? rest.Substring(0, sp) : rest;
                return KFac;
            }
            if (r.StartsWith("the radio's ", StringComparison.Ordinal))
            {
                string rest = r.Substring(12);
                int sp = rest.IndexOf(' ');
                arg = sp > 0 ? rest.Substring(0, sp) : rest;
                return KRadio;
            }
#if SC_V34
            if (r.IndexOf(" she joined with (", StringComparison.Ordinal) > 0)
            {
                foreach (string slot in ScInfluenceGear.SlotKeys)
                {
                    int at = r.IndexOf("'s " + slot + " ", StringComparison.Ordinal);
                    if (at > 0) { arg = r.Substring(0, at); return KGear; }
                }
            }
#endif
            arg = r;
            return KOther;
        }

        /// <summary>r starts with prefix: arg is what follows, up to end when given (and found).</summary>
        private static bool Prefix(string r, string prefix, string end, out string arg)
        {
            arg = "";
            if (!r.StartsWith(prefix, StringComparison.Ordinal)) return false;
            arg = end != null ? Between(r, prefix.Length, end) : r.Substring(prefix.Length);
            return true;
        }

        /// <summary>r from index from, up to the last end (or to its end when end is not found).</summary>
        private static string Between(string r, int from, string end)
        {
            if (from >= r.Length) return "";
            int e = r.LastIndexOf(end, StringComparison.Ordinal);
            return e >= from ? r.Substring(from, e - from) : r.Substring(from);
        }

        // ------------------------------------------------------------------ a client: the reply hint ----

        private static int hintBalance = -1, hintVersion = -1;

        /// <summary>
        /// Bumped when this machine's view of its player's Influence may have changed (a reply's hint on a client; any change on the host,
        /// Touch): the UI reads it again.
        /// </summary>
        public static int Version { get; private set; }

        /// <summary>
        /// Round IN4 (review m2): the host (single player, a listen host; a dedicated server too, harmlessly) - a balance changed in the
        /// registry its own view reads, so the header, the view and the HUD read it again now rather than at their next refresh. A client
        /// waits for the server's lines (NoteReply, ScMirror.Version) instead. Main thread (ScInfluence.Note, ScActions.Dispatch).
        /// </summary>
        internal static void Touch()
        {
            if (ScMirror.Active) return;
            Version++;
        }

        /// <summary>
        /// A client (ScActions.OnResult, main thread): a reply's inf= hint is this player's balance after the op - shown until the next copy
        /// of the derived block (ScMirror.Version) brings the server's own lines.
        /// </summary>
        internal static void NoteReply(ScActionReply r)
        {
            try
            {
                if (r == null || ScCommunity.IsHost || !ScMirror.Active) return;
                int n = r.HintInt(HintBalance, -1);
                if (n < 0) return;
                hintBalance = n;
                hintVersion = ScMirror.Version;
                Version++;
            }
            catch (Exception e) { ScLog.Once("in4-note-reply", e); }
        }

        /// <summary>World start and end (ScMirror.Reset): no hint carries over.</summary>
        internal static void Reset()
        {
            hintBalance = -1;
            hintVersion = -1;
            Version++;
        }

        // ------------------------------------------------------------------ every machine: this machine's player ----

        /// <summary>Round IN4: one recent change as the Influence view shows it.</summary>
        public sealed class Row
        {
            public string Kind = KOther;
            public int Delta;
            public int Day;
            public bool Pool;
            public string Arg = "";
        }

        /// <summary>Round IN4: this machine's player's Influence - what the window, the HUD and the strip show.</summary>
        public sealed class Mine
        {
            /// <summary>A balance is known (Influence on, and the server sent one: a client before its first block knows none).</summary>
            public bool Known;
            public int Balance;
            /// <summary>The community's shared pool is on (InfluenceShared): the balance is the pool everyone of it spends from.</summary>
            public bool Pooled;
            /// <summary>Their last changes in the community they are in, oldest first (at most HistoryShown).</summary>
            public List<Row> Rows = new List<Row>();
        }

        /// <summary>
        /// This machine's player's Influence: on the host (single player, a listen host) their lines built from the registry; on a client its
        /// copy's (the receiver lines, the block's infp=), with a newer reply's balance over it. Not Known with Influence off or before a
        /// client's first block. Main thread.
        /// </summary>
        public static Mine Take(EntityPlayer local)
        {
            var m = new Mine();
            try
            {
                if (!ScInfluence.On) return m;
                if (local == null) local = ScCommunity.LocalPlayer;
                if (ScCommunity.IsHost && ScRegistry.Loaded)
                {
                    if (local == null) return m;
                    string pid = ScPlayers.IdOf(local);
                    CommunityState cs = ScInfluence.Locate(pid, false);
                    if (cs == null) return m;
                    Parse(LinesFor(pid) + CommunityLines(cs.Id), m);
                    return m;
                }
                if (!ScMirror.Active || !ScMirror.Has(BalanceKey)) return m;
                m.Known = true;
                m.Balance = Math.Max(0, ScMirror.Int(BalanceKey, 0));
                if (hintBalance >= 0 && hintVersion == ScMirror.Version) m.Balance = hintBalance;
                m.Pooled = ScMirror.Has(PoolKey);
                m.Rows = DecodeHistory(ScMirror.Str(HistoryKey));
            }
            catch (Exception e)
            {
                ScLog.Once("in4-take", e);
            }
            return m;
        }

        /// <summary>The balance alone (the HUD, the strip): -1 when none is known. Cheaper than Take on the host (no history).</summary>
        public static int MyBalance(EntityPlayer local)
        {
            try
            {
                if (!ScInfluence.On) return -1;
                if (local == null) local = ScCommunity.LocalPlayer;
                if (ScCommunity.IsHost && ScRegistry.Loaded) return local != null ? Peek(local) : -1;
                if (!ScMirror.Active || !ScMirror.Has(BalanceKey)) return -1;
                if (hintBalance >= 0 && hintVersion == ScMirror.Version) return hintBalance;
                return Math.Max(0, ScMirror.Int(BalanceKey, 0));
            }
            catch (Exception e)
            {
                ScLog.Once("in4-my-balance", e);
                return -1;
            }
        }

        /// <summary>The host's lines into m (the same keys a client's copy holds).</summary>
        private static void Parse(string text, Mine m)
        {
            string hist = "";
            foreach (string raw in (text ?? "").Split('\n'))
            {
                int eq = raw.IndexOf('=');
                if (eq <= 0) continue;
                string k = raw.Substring(0, eq), v = raw.Substring(eq + 1);
                int n;
                if (k == BalanceKey && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) { m.Known = true; m.Balance = Math.Max(0, n); }
                else if (k == PoolKey) m.Pooled = true;
                else if (k == HistoryKey) hist = v;
            }
            m.Rows = DecodeHistory(hist);
        }

        /// <summary>infh='s text back into rows (a bad entry is skipped). Never null.</summary>
        internal static List<Row> DecodeHistory(string text)
        {
            var rows = new List<Row>();
            if (string.IsNullOrEmpty(text)) return rows;
            foreach (string part in text.Split(','))
            {
                string[] f = part.Split(new[] { ':' }, 5);
                int delta, day;
                if (f.Length != 5 || f[0].Length == 0 || !int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out delta)
                    || !int.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out day)) continue;
                rows.Add(new Row { Kind = f[0], Delta = delta, Day = day, Pool = f[3].IndexOf('p') >= 0, Arg = ScCommunityView.Unescape(f[4]) });
            }
            if (rows.Count > HistoryShown) rows.RemoveRange(0, rows.Count - HistoryShown);
            return rows;
        }

        // ------------------------------------------------------------------ the words (this machine's language) ----

        /// <summary>A change's words: its kind's row (scIn4H_kind, {0} the argument in this machine's language), "(shared)" for the pool.</summary>
        public static string RowText(Row r)
        {
            if (r == null) return "";
            string arg = r.Arg ?? "";
            switch (r.Kind)
            {
                case KTake:
                case KTakeBack:
                    Resource res;
                    if (ScNames.TryResource(arg, out res)) arg = Localization.Get(ScNames.LocKey(res));
                    break;
                case KRadio:
                    arg = Localization.Get(ScInfluenceSpend.RadioWhatKey(arg));
                    break;
                case KFac:
                {
                    // round FB1: the action's name; fix F1 (review N1): and the facility's when the reason names it
                    string fac;
                    arg = FacArg(arg, out fac);
                    if (fac.Length > 0 && Localization.Exists("scIn4H_facAt"))
                    {
                        string t = Fmt("scIn4H_facAt", arg, fac);
                        return r.Pool ? t + " " + Localization.Get("scIn4Shared") : t;
                    }
                    break;
                }
            }
            string key = "scIn4H_" + r.Kind;
            if (r.Kind == KTakeBack && arg.Length == 0) key = "scIn4H_refund";        // the withdrawal that failed after its charge
            // a reason no kind matched shows as it was logged (English), else "Other change"
            string text = r.Kind == KOther || !Localization.Exists(key) ? arg : Fmt(key, arg);
            if (text.Length == 0) text = Localization.Get("scIn4H_other");
            return r.Pool ? text + " " + Localization.Get("scIn4Shared") : text;
        }

        /// <summary>
        /// Round FB1 fix F1 (review N1): a facility row's argument "name key[@facility's name key]" in this machine's language -
        /// the action's name, and fac the facility's ("" none, or a key this machine cannot name: a block's own name is asked
        /// too).
        /// </summary>
        public static string FacArg(string arg, out string fac)
        {
            fac = "";
            string a = arg ?? "";
            int at = a.IndexOf('@');
            string act = at >= 0 ? a.Substring(0, at) : a, key = at >= 0 ? a.Substring(at + 1) : "";
            if (Localization.Exists(act)) act = Localization.Get(act);
            if (key.Length > 0)
            {
                if (Localization.Exists(key)) fac = Localization.Get(key);
                else
                {
                    try
                    {
                        Block b = Block.GetBlockByName(key, true);
                        if (b != null) fac = b.GetLocalizedBlockName();
                    }
                    catch (Exception) { fac = ""; }
                }
            }
            return act;
        }

        /// <summary>"+15" / "-10": a change's amount with its sign.</summary>
        public static string DeltaText(int d)
        {
            return (d > 0 ? "+" : "") + d.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>A whole number for the UI (grouped: 1,250).</summary>
        public static string Num(int n)
        {
            return n.ToString("#,0", CultureInfo.CurrentCulture);
        }

        private static string Fmt(string key, params object[] args)
        {
            string s = Localization.Get(key) ?? key;
            if (args == null || args.Length == 0) return s;
            try { return string.Format(s, args); }
            catch (FormatException) { return s; }
        }

        /// <summary>
        /// The Take of r (one Small bundle) costs this (ScInfluenceSpend.TakeBundleCost - round BS1: the Small bundle's units x
        /// the unit's price, the unit's price at a Small of 1; the server's config on every machine); 0 with Influence off.
        /// </summary>
        public static int TakeCost(Resource r)
        {
            return ScInfluence.On ? ScInfluenceSpend.TakeBundleCost(r) : 0;
        }

        /// <summary>The Influence view's price lines: the Take per resource, the radio, a member's gear.</summary>
        public static string[] PriceLines()
        {
            int t = ScConfig.InfluenceTake, v = ScConfig.InfluenceTakeValuable, l = ScConfig.InfluenceTakeLuxury;
            int fighter = Math.Max(0, ScConfig.InfluenceRadioFighter), allyDrop = Math.Max(0, ScConfig.InfluenceRadioAllyDrop);
            string radio = !ScConfig.InfluenceRadio
                ? Localization.Get("scIn4PriceRadioFree")
                : Fmt(fighter == allyDrop ? "scIn4PriceRadio" : "scIn4PriceRadioAllies", Math.Max(0, ScConfig.InfluenceRadioDrop),
                      Math.Max(0, ScConfig.InfluenceRadioScout), fighter, allyDrop);
            string gear = ScConfig.InfluenceGearFactor > 0 ? Fmt("scIn4PriceGear", ScConfig.InfluenceGearFactor) : Localization.Get("scIn4PriceGearFree");
            return new[] { Fmt("scIn4PriceTake", Math.Max(0, t), Math.Max(0, v), Math.Max(0, l)), radio, gear };
        }

        /// <summary>The Influence view's earn lines, one each (the server's config on every machine). Round IN5: eight, the kills' line fifth, after the fights' (the threat stays last).</summary>
        public static string[] EarnLines()
        {
            int dep = ScInfluenceEarn.PerUnit(Resource.Food), depV = ScInfluenceEarn.PerUnit(Resource.Meds);
            return new[]
            {
                Fmt("scIn4EarnDeposit", dep, depV),
                ScConfig.InfluenceRequestPercent == 100 ? Localization.Get("scIn4EarnRequest") : Fmt("scIn4EarnRequestPct", Math.Max(0, ScConfig.InfluenceRequestPercent)),
                Fmt("scIn4EarnFavor", Math.Max(0, ScConfig.InfluenceFavor)),
                Fmt("scIn4EarnFights", Math.Max(0, ScConfig.InfluenceRescue), Math.Max(0, ScConfig.InfluenceOutpostHeld), Math.Max(0, ScConfig.InfluenceBaseHeld)),
                ScInfluenceKills.EarnLine(),            // round IN5: special zombie kills, the range here ("see the guide")
                Fmt("scIn4EarnRetaken", Math.Max(0, ScConfig.InfluenceOutpostRetaken)),
                Fmt("scIn4EarnStipend", Math.Max(0, ScConfig.InfluenceStipend), ScConfig.InfluenceStipendMorale, Math.Max(0, ScConfig.InfluenceStipendHigh),
                    ScConfig.HighMoraleThreshold),
                Fmt("scIn4EarnThreat", Math.Max(0, ScConfig.InfluenceThreat))
            };
        }

        /// <summary>
        /// The view's last line: what the next rollover's stipend pays each player seen online today at today's morale (ScInfluenceEarn's
        /// StipendFor: none with no members; none on a player's own relations).
        /// </summary>
        public static string StipendLine(bool personal, int morale, int members)
        {
            return StipendLine(personal, morale, members, 0);
        }

        /// <summary>
        /// Round IN4 (review): with the viewer's Leadership level (ScLeadership.LevelOf: 0 without a skills mod that publishes one) - a level
        /// that would raise the stipend (InfluenceLeadership above 0) says the amount is before that bonus (scIn4StipendPaysBonus): the bonus
        /// is the payee's own and needs them online at the rollover, so the line never promises it.
        /// </summary>
        public static string StipendLine(bool personal, int morale, int members, int leadershipLevel)
        {
            if (personal) return Localization.Get("scIn4StipendNone");
            int n = ScInfluenceEarn.StipendFor(morale, members);
            if (members <= 0) return Localization.Get("scIn4StipendNoMembers");
            if (n <= 0) return Fmt("scIn4StipendLow", morale, ScConfig.InfluenceStipendMorale);
            bool bonus = leadershipLevel > 0 && ScInfluenceEarn.Scaled(n, leadershipLevel) > n;
            return Fmt(bonus ? "scIn4StipendPaysBonus" : "scIn4StipendPays", n, morale);
        }
    }
}
