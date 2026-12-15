using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round ME1 (2026-12-15, the user's decisions 1-5): morale from other mods, a stable interface with no code on either side.
    /// An add-on sets a cvar on the player; SC counts it like the round of drinks. The names are a documented, supported contract
    /// (README section 4, "For mod authors"): never rename them.
    /// - Read: sc_morale_extra, and every cvar whose name starts with sc_morale_extra_ (sc_morale_extra_guitar), on each online
    ///   player, every PollSeconds on the server. Values are morale points; 0, negative and NaN count as nothing.
    /// - Per community, over its online players: for each distinct cvar name the highest value among them (one add-on used by
    ///   two players counts once), the names' values summed, the sum clamped to [0, MoraleExtraMax] and rounded to a whole point.
    ///   A player in no community, or in one with no home, counts toward nothing. MoraleExtraMax 0: nothing is counted.
    /// - Where it goes: ScMorale's Activity part (the round of drinks' part) adds Value(), so the parts= layout and the protocol
    ///   stay as they were; morale is clamped to 100 there (ScMorale.Compute). A change recomputes morale at once and makes the
    ///   HUD sync due; an unchanged value recomputes nothing. Not saved: the value comes back from the players' cvars at the first
    ///   poll after a load. A client shows the split from the derived block's MirrorKey (only while above 0).
    /// - Written: sc_in_home on every online player, every HomeSeconds, only when it changes (ScCommunity.SetSynced: a server-side
    ///   set on a remote player's entity reaches that player's game through NetPackageModifyCVar, and a client's stale copy that
    ///   the periodic stats sync carries back is set again at the next pass). 1 inside the player's own community's home zone
    ///   (ScZone, the claim area SC calls home), else 0: no community, no home, or outside it.
    /// - Multiplayer (vanilla 3.5, EntityBuffs.SetCustomVar / Write, PlayerEntityStats.TickWait, NetPackageEntityStatsBuff): a cvar
    ///   set in the player's own game is sent to the server by the owner's periodic buff sync (about every 5.5 s; only names not
    ///   starting with '.'), so a remote player's add-on morale shows within a few seconds more than the host's own.
    /// Server only (the ticker: ScTicker.OnGameUpdate, main thread). Allocation-free while nothing changes, but for the home
    /// check: with LandClaimUpgrade installed ScZone.ContainsFor calls it by reflection (an argument array per player a second).
    /// </summary>
    public static class ScMoraleExtra
    {
        /// <summary>The cvar an add-on sets (stable name, never changed).</summary>
        public const string Cvar = "sc_morale_extra";
        /// <summary>Its per-mod form: sc_morale_extra_&lt;name&gt; (stable).</summary>
        public const string Prefix = "sc_morale_extra_";
        /// <summary>The read-only helper SC keeps on every online player (stable).</summary>
        public const string InHomeCvar = "sc_in_home";
        /// <summary>The derived block's key: the community's add-on morale, sent only while above 0 (ScMirror.BuildDerived).</summary>
        public const string MirrorKey = "mextra";

        /// <summary>Real seconds between two reads of the players' add-on cvars.</summary>
        private const float PollSeconds = 2f;
        /// <summary>Real seconds between two passes over sc_in_home.</summary>
        private const float HomeSeconds = 1f;

        /// <summary>A community's add-on morale as last settled (one per community: ScHomeState).</summary>
        private sealed class State { public int Value; public float LoggedAt = -1000f; }

        /// <summary>Review NIT: a change that neither starts nor ends the bonus goes to the log at most once this often (else Verbose).</summary>
        private const float LogQuietSeconds = 60f;
        private static readonly ScHomeState<State> homes = new ScHomeState<State>();

        /// <summary>One community's last poll: each cvar name's highest value and who has it (reused: cleared each poll).</summary>
        private sealed class Agg
        {
            public readonly Dictionary<string, float> Max = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            public readonly Dictionary<string, string> Who = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
        private static readonly Dictionary<int, Agg> aggs = new Dictionary<int, Agg>();
        private static float nextPoll, nextHome;
        private static int polls, changes, homeSets;

        public static void Reset()
        {
            homes.Reset();
            aggs.Clear();
            nextPoll = 0f;
            nextHome = 0f;
            polls = 0;
            changes = 0;
            homeSets = 0;
        }

        /// <summary>Server: the add-on morale of the community in scope (its last poll), 0 to MoraleExtraMax. 0 on a client.</summary>
        public static int Value()
        {
            return ScRegistry.Loaded ? homes.Current.Value : 0;
        }

        /// <summary>
        /// Any machine: how much of the Activity part is add-on morale - the server's own value, a client's from the derived
        /// block (0 when the key is absent, as from a server without round ME1).
        /// </summary>
        public static int Shown()
        {
            return ScMirror.Active ? Math.Max(0, ScMirror.Int(MirrorKey)) : Value();
        }

        /// <summary>sc_morale_extra itself, or sc_morale_extra_ followed by anything (any case: the game's cvars are case-blind).</summary>
        public static bool IsExtraName(string name)
        {
            if (name == null || name.Length < Cvar.Length) return false;
            if (string.Compare(name, 0, Cvar, 0, Cvar.Length, StringComparison.OrdinalIgnoreCase) != 0) return false;
            return name.Length == Cvar.Length || name[Cvar.Length] == '_';
        }

        /// <summary>The summed per-name values as whole morale points: nothing for 0 or less (or NaN), at most max, half up.</summary>
        public static int Whole(float sum, int max)
        {
            if (max <= 0 || !(sum > 0f)) return 0;
            if (sum >= max) return max;
            return Math.Min(max, (int)Math.Floor(sum + 0.5f));
        }

        /// <summary>
        /// Ticker, once a second (before the online check, so a community whose players all left drops its value): sc_in_home on
        /// every online player each HomeSeconds, the add-on cvars each PollSeconds. Server only; never inside a community scope.
        /// </summary>
        public static void Tick()
        {
            if (!ScRegistry.Loaded) return;
            float now = Time.unscaledTime;
            bool home = now >= nextHome, poll = now >= nextPoll;
            if (!home && !poll) return;
            if (home) nextHome = now + HomeSeconds;
            if (poll) nextPoll = now + PollSeconds;
            ScConfig.EnsureParsed();
            bool counting = poll && ScConfig.MoraleExtraMax > 0;
            if (poll)
            {
                polls++;
                foreach (Agg a in aggs.Values) { a.Max.Clear(); a.Who.Clear(); }
            }
            List<EntityPlayer> all = ScPlayers.All;
            for (int i = 0; i < all.Count; i++)
            {
                EntityPlayer p = all[i];
                if (p == null || p.Buffs == null) continue;
                try                                          // review NIT: one player's error never skips the rest
                {
                    int cid;
                    bool homed = HomeOf(p, out cid);
                    if (home)
                    {
                        float want = homed && ScZone.ContainsFor(cid, p.GetBlockPosition()) ? 1f : 0f;
                        if (!p.Buffs.HasCustomVar(InHomeCvar) || p.Buffs.GetCustomVar(InHomeCvar) != want)
                        {
                            ScCommunity.SetSynced(p, InHomeCvar, want);
                            homeSets++;
                        }
                    }
                    if (counting && homed) Gather(p, cid);
                }
                catch (Exception e)
                {
                    ScLog.Once("me1-player", e);
                }
            }
            if (poll) Settle();
        }

        /// <summary>The player's community when it has a home (cid), false for none: no community, unknown, or homeless.</summary>
        private static bool HomeOf(EntityPlayer p, out int cid)
        {
            if (!ScPlayers.TryCommunityOf(p, out cid) || cid == ScPlayers.NoCommunity) return false;
            CommunityState cs = ScCommunities.ById(cid);
            return cs != null && cs.Community != null && cs.Community.HasHome;
        }

        /// <summary>One player's add-on cvars into their community's poll (the highest value per name wins).</summary>
        private static void Gather(EntityPlayer p, int cid)
        {
            Dictionary<string, float> cvars = p.Buffs.CVars;
            if (cvars == null || cvars.Count == 0) return;
            Agg a = null;
            foreach (KeyValuePair<string, float> kv in cvars)
            {
                if (!IsExtraName(kv.Key)) continue;
                float v = kv.Value;
                if (!(v > 0f)) continue;                     // 0, negative and NaN count as nothing
                if (a == null && !aggs.TryGetValue(cid, out a)) { a = new Agg(); aggs[cid] = a; }
                float had;
                if (a.Max.TryGetValue(kv.Key, out had) && had >= v) continue;
                a.Max[kv.Key] = v;
                a.Who[kv.Key] = p.PlayerDisplayName ?? "";
            }
        }

        /// <summary>Each community's sum against its stored value; a change recomputes its morale at once (in its scope).</summary>
        private static void Settle()
        {
            int max = Math.Max(0, ScConfig.MoraleExtraMax);
            CommunityState[] all = ScCommunities.Array;
            for (int i = 0; i < all.Length; i++)
            {
                int cid = all[i].Id;
                Agg a;
                float sum = 0f;
                if (max > 0 && aggs.TryGetValue(cid, out a))
                    foreach (KeyValuePair<string, float> kv in a.Max) sum += kv.Value;
                int value = Whole(sum, max);
                State s;
                if (!homes.TryGet(cid, out s))
                {
                    if (value == 0) continue;
                    s = homes.For(cid);
                }
                if (s.Value == value) continue;
                int was = s.Value;
                s.Value = value;
                changes++;
                try
                {
                    using (ScRegistry.Use(cid))
                    {
                        int morale = ScMorale.Recompute();
                        ScMorale.HudDue();                   // the HUD's sc_morale follows in this second's pass
                        string line = "morale from other mods (round ME1): " + all[i].Label + " +" + value + " (was +" + was + "; "
                                      + Names(cid, max) + "), morale now " + morale;
                        // review NIT: an add-on whose value ramps or flips would write a line every poll; a start, an end and
                        // at most one other change a minute go to the log, the rest only with Verbose
                        float now = Time.unscaledTime;
                        if (was == 0 || value == 0 || now - s.LoggedAt >= LogQuietSeconds) { s.LoggedAt = now; ScLog.Out(line); }
                        else ScLog.Verbose(line);
                    }
                }
                catch (Exception e)
                {
                    ScLog.Once("me1-settle", e);
                }
            }
        }

        private static string F(float v)
        {
            return v.ToString("0.##", CultureInfo.InvariantCulture);
        }

        /// <summary>The last poll's names for community cid: "sc_morale_extra_guitar 10 (Alice), sum 10, cap 25" (log and console).</summary>
        private static string Names(int cid, int max)
        {
            Agg a;
            if (!aggs.TryGetValue(cid, out a) || a.Max.Count == 0) return "no add-on cvar above 0";
            var sb = new StringBuilder();
            float sum = 0f;
            foreach (KeyValuePair<string, float> kv in a.Max)
            {
                string who;
                a.Who.TryGetValue(kv.Key, out who);
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(kv.Key).Append(' ').Append(F(kv.Value)).Append(" (").Append(who ?? "?").Append(')');
                sum += kv.Value;
            }
            sb.Append("; sum ").Append(F(sum)).Append(", cap ").Append(max);
            return sb.ToString();
        }

        /// <summary>
        /// sc morale extra: the setting, the community in scope's value and the last poll's names, then every online player - their
        /// community, sc_in_home (and what it should be) and their add-on cvars now. Server; lines split on '\n'.
        /// </summary>
        public static string Report()
        {
            ScConfig.EnsureParsed();
            var sb = new StringBuilder();
            int max = ScConfig.MoraleExtraMax;
            sb.Append("morale from other mods (round ME1): MoraleExtraMax ").Append(max).Append(max <= 0 ? " - off, nothing is counted" : "")
              .Append("; the server reads ").Append(Cvar).Append(" and ").Append(Prefix).Append("<name> on every online player every ")
              .Append(F(PollSeconds)).Append(" s (a client's own cvars reach it with the game's buff sync, about every 5.5 s) and keeps ")
              .Append(InHomeCvar).Append(" every ").Append(F(HomeSeconds)).Append(" s; ").Append(polls).Append(" poll(s), ").Append(changes)
              .Append(" change(s), ").Append(homeSets).Append(' ').Append(InHomeCvar).Append(" write(s) this session");
            if (!ScRegistry.Loaded) { sb.Append("\nno registry here (a client's copy): the server keeps these"); return sb.ToString(); }
            CommunityState cur = ScRegistry.Current;
            int value = Value();
            ScMorale.Parts parts = ScMorale.Compute();
            sb.Append('\n').Append(cur.Label).Append(cur.Community.HasHome ? "" : " (no home: its players count for nothing)").Append(": +")
              .Append(value).Append(" from other mods (the Activity part +").Append(parts.Activity).Append(": a round of drinks +")
              .Append(parts.Activity - value).Append("); morale ").Append(parts.Total);
            sb.Append("\n  last poll: ").Append(Names(cur.Id, max));
            sb.Append("\nonline players:");
            List<EntityPlayer> all = ScPlayers.All;
            if (all.Count == 0) sb.Append(" none");
            for (int i = 0; i < all.Count; i++)
            {
                EntityPlayer p = all[i];
                if (p == null) continue;
                sb.Append("\n  ").Append(p.PlayerDisplayName ?? "?").Append(" (entity ").Append(p.entityId).Append(p is EntityPlayerLocal ? ", this machine's" : ", remote").Append("): ");
                int cid;
                bool known = ScPlayers.TryCommunityOf(p, out cid) && cid != ScPlayers.NoCommunity;
                CommunityState cs = known ? ScCommunities.ById(cid) : null;
                bool homed = cs != null && cs.Community != null && cs.Community.HasHome;
                if (cs == null) sb.Append("no community");
                else sb.Append(cs.Label).Append(homed ? "" : ", no home");
                bool inside = homed && ScZone.ContainsFor(cid, p.GetBlockPosition());
                if (p.Buffs == null) { sb.Append(", no buffs"); continue; }
                sb.Append(", ").Append(InHomeCvar).Append(' ').Append(F(p.Buffs.GetCustomVar(InHomeCvar))).Append(" (inside the home zone: ")
                  .Append(inside ? "yes" : "no").Append(')');
                int n = 0;
                if (p.Buffs.CVars != null)
                    foreach (KeyValuePair<string, float> kv in p.Buffs.CVars)
                    {
                        if (!IsExtraName(kv.Key)) continue;
                        sb.Append(n++ == 0 ? "; " : ", ").Append(kv.Key).Append(' ').Append(F(kv.Value));
                    }
                if (n == 0) sb.Append("; no ").Append(Cvar).Append(" cvars");
                else if (!homed) sb.Append(" (counted for nothing)");
            }
            return sb.ToString();
        }
    }
}
