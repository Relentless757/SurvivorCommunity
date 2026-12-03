using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>Round LG1: a recreation boost running - the morale it gives and the world time it ends.</summary>
    public struct RecBoost
    {
        public int Amount;
        public ulong Until;
        public RecBoost(int amount, ulong until) { Amount = amount; Until = until; }
    }

    /// <summary>
    /// Round LG1 (2026-12-02; FACILITIES_PLAN.md revision 8, decision 80): the Lounge's recreation. Three activities, each once
    /// a game day, none costing supplies, each a morale boost for a few game hours times the Lounge's entertainer multiplier
    /// (ScLifeSkills.LoungeMoraleMult, rounded half up as ScLounge.MoraleAt):
    ///  - Game night (Game): a video game console (GameConsoleBlocks, SC's scGameConsole) within GameNightTvDistance blocks of a
    ///    lit TV - powered and switched on at the last scan, never a TV Lights out only holds lit - both in the Lounge's site.
    ///  - The pool tournament (Pool): a pool table (PoolTableBlocks) in the Lounge's site and PoolMinResidents residents at home
    ///    and not down (UpAtHome; asleep ones count); one of them, picked at random, wins and has PoolWinnerMood on her mood
    ///    for the rest of the day (ScHidden's mood terms).
    ///  - Card night (Cards): from CardNightFromHour to CardNightToHour, a Lounge of CardNightLoungeLevel, and a game box
    ///    (CardNightItems) in any of the base's containers (the boxes linked storage links, ScStorage.Linkable; read only).
    /// The boosts add up in their own morale part, Recreation, at most RecreationMoraleCap and outside FacilityMoraleCap. The
    /// console and the pool table are facility pieces of their own facility (Id: no site, no levels) so the scan records
    /// where they stand; they never count toward the Lounge's level. Both kinds and the facility register from
    /// ScFacilityKinds' static constructor (Register).
    /// Saved in [community] (keys an older build ignores, and a save from before reads as none): recboost=id:amount:until,...
    /// (each boost and the world time it ends: it survives a save and a load and ends by world time) and recday=id:day,...
    /// (the day each last ran). Both go to clients too; the server-only facts (the pieces, the boxes) reach them in faclv=
    /// (Extras). The actions run on the server (facility.do), like the round of drinks.
    /// </summary>
    public static class ScRecreation
    {
        public const string Id = "recreation";
        public const string KindConsole = "console", KindPool = "pool";
        public const string Game = "game", Pool = "pool", Cards = "cards";
        public static readonly string[] Activities = { Game, Pool, Cards };
        /// <summary>World time per game hour.</summary>
        public const ulong TicksPerHour = 1000UL;
        /// <summary>A boost ending further ahead than this is from a clock set back: dropped.</summary>
        private const ulong MaxAhead = 25UL * TicksPerHour;
        /// <summary>The mood term's why (ScHidden.AddMoodMod; its label is scMoodMod_pool).</summary>
        public const string WinnerWhy = "pool";

        /// <summary>The facility's extras (faclv=, Extras): consoles in the Lounge's site, those beside a lit TV, pool tables there, game boxes in the base's containers (-1: not looked yet).</summary>
        public const int XConsoles = 0, XConsolesReady = 1, XTables = 2, XCardBoxes = 3;

        private static byte kConsole, kPool;

        /// <summary>ScFacilityKinds' static constructor: the two piece kinds and the facility (after the Kitchen's).</summary>
        internal static void Register()
        {
            kConsole = ScFacilityKinds.RegisterKind(new FacKind
            {
                Id = KindConsole, Facility = Id, Names = () => ScConfig.GameConsoleBlocks, Excludes = () => null,
                OneKey = "scFacKindConsole1", ManyKey = "scFacKindConsoleN",
            });
            kPool = ScFacilityKinds.RegisterKind(new FacKind
            {
                Id = KindPool, Facility = Id, Names = () => ScConfig.PoolTableBlocks, Excludes = () => null,
                OneKey = "scFacKindPool1", ManyKey = "scFacKindPoolN",
            });
            ScFacilityKinds.RegisterFacility(new FacDef
            {
                Id = Id, NameKey = "scUiFacRecreation", Icon = "ui_game_symbol_trophy", Bounded = false, Levels = false,
                Allowed = c => { int n = 0; if (c != null) foreach (int v in c) n += v; return n; },
                KindIdx = new[] { kConsole, kPool },
                Extras = s => Extras(),
            });
        }

        // ------------------------------------------------------------------ the pieces (server) ----

        /// <summary>
        /// Server: the consoles and pool tables in the Lounge's site (its area, round BX1: set by hand, else its anchor, its Radius sideways and Span up or down), the
        /// consoles of those within GameNightTvDistance (sideways and up or down) of a TV in the site that the last scan saw lit,
        /// and the game boxes in the base's containers. All zero with no Lounge site (or an area set by hand with no seat inside).
        /// </summary>
        internal static int[] Extras()
        {
            Community c = ScRegistry.Community;
            int[] n = { 0, 0, 0 };
            FacState lounge = ScFacilityKinds.State(ScLounge.Id);
            FacDef ld = ScFacilityKinds.Def(ScLounge.Id);
            FacKind tv = ScFacilityKinds.Kind(ScFacilityKinds.KindTv);
            if (lounge.Anchored && ld != null && tv != null)      // round BX1 (review fix 1): an area set by hand with no seat is no room
                n = CountPieces(ScFacilityKinds.AllPieces(c),     // the scan's own lit bits: never Lights out's hold
                                lounge.Box, ScConfig.GameNightTvDistance, tv.Index, kConsole, kPool);    // round BX1: the Lounge's area
            return new[] { n[0], n[1], n[2], c.RecCardBoxes };
        }

        /// <summary>
        /// The consoles in the site, those of them within d (sideways, and up or down) of a lit TV in the site, and the pool tables in
        /// the site: { consoles, ready, tables }. Pure (the harness checks it).
        /// </summary>
        public static int[] CountPieces(IList<FacPiece> all, Vector3i anchor, int r, int v, int d, byte tvKind, byte consoleKind, byte poolKind)
        {
            r = Math.Max(0, r); v = Math.Max(0, v);
            return CountPieces(all, FacBox.Around(anchor, r, v), d, tvKind, consoleKind, poolKind);
        }

        /// <summary>
        /// Round BX1: CountPieces in an area - the Lounge's (set by hand, else its square: FacBox.Around holds exactly the cells
        /// InSite does). A piece counts by its parent cell. Pure.
        /// </summary>
        public static int[] CountPieces(IList<FacPiece> all, FacBox area, int d, byte tvKind, byte consoleKind, byte poolKind)
        {
            int consoles = 0, ready = 0, tables = 0;
            d = Math.Max(0, d);
            var lit = new List<FacPiece>();
            foreach (FacPiece f in all)
                if (f.Kind == tvKind && (f.Aux & ScFacilityKinds.AuxLit) != 0 && area.Contains(f.X, f.Y, f.Z)) lit.Add(f);
            foreach (FacPiece f in all)
            {
                if (!area.Contains(f.X, f.Y, f.Z)) continue;
                if (f.Kind == poolKind) tables++;
                if (f.Kind != consoleKind) continue;
                consoles++;
                foreach (FacPiece t in lit)
                    if (Math.Abs(t.X - f.X) <= d && Math.Abs(t.Z - f.Z) <= d && Math.Abs(t.Y - f.Y) <= d) { ready++; break; }
            }
            return new[] { consoles, ready, tables };
        }

        /// <summary>Is a piece in a bounded site (max(|dx|, |dz|) &lt;= r, |dy| &lt;= v of the anchor)? Pure.</summary>
        public static bool InSite(FacPiece f, Vector3i anchor, int r, int v)
        {
            return Math.Abs(f.X - anchor.x) <= r && Math.Abs(f.Z - anchor.z) <= r && Math.Abs(f.Y - anchor.y) <= v;
        }

        /// <summary>The extras now: the server works them out, a client reads its copy (faclv=). Never null.</summary>
        public static int[] Facts()
        {
            try
            {
                if (ScMirror.Active) return ScFacilityKinds.State(Id).Extra ?? new int[0];
                return ScRegistry.Loaded ? Extras() : new int[0];
            }
            catch (Exception e)
            {
                ScLog.Once("recreation-facts", e);
                return new int[0];
            }
        }

        public static int Fact(int[] a, int i, int missing = 0) { return a != null && i >= 0 && i < a.Length ? a[i] : missing; }

        // ------------------------------------------------------------------ time, people, the day ----

        private static ulong Now { get { World w = ScCommunity.World; return w != null ? w.worldTime : 0UL; } }

        /// <summary>The residents at home now (resident, not missing).</summary>
        public static List<Member> AtHome()
        {
            var o = new List<Member>();
            foreach (Member m in ScRegistry.Members.Values)
                if (m.Status == MemberStatus.Resident && !ScMissing.IsMissing(m)) o.Add(m);
            return o;
        }

        /// <summary>
        /// The residents at home and not down - the pool tournament's players: its gate and its winner. Down: her loaded body
        /// is (ScDowned.MemberDown), or the host holds her down record (ScDowned.HasDownRecord: a body unloaded while down stays
        /// down). Asleep ones count. A client reads its own entities only (its hint; the host checks again in Start).
        /// </summary>
        public static List<Member> UpAtHome()
        {
            List<Member> o = AtHome();
            o.RemoveAll(m => ScDowned.MemberDown(m) || ScDowned.HasDownRecord(m.Id));
            return o;
        }

        /// <summary>The players the pool tournament needs: PoolMinResidents, and never fewer than 1 (no tournament with nobody up).</summary>
        public static int PoolNeed { get { return Math.Max(1, ScConfig.PoolMinResidents); } }

        /// <summary>Is the boost of this activity running now?</summary>
        public static bool Running(string id, out RecBoost b)
        {
            b = default(RecBoost);
            return ScRegistry.Ready && ScRegistry.Community.RecBoosts.TryGetValue(id ?? "", out b) && b.Until > Now;
        }

        /// <summary>Did this activity run today?</summary>
        public static bool DoneToday(string id)
        {
            int d;
            return ScRegistry.Ready && ScRegistry.Community.RecDays.TryGetValue(id ?? "", out d) && d == ScCommunity.Today;
        }

        /// <summary>The day's clock of a world time ("21:30").</summary>
        public static string Clock(ulong t)
        {
            return GameUtils.WorldTimeToHours(t).ToString("00", CultureInfo.InvariantCulture) + ":" + GameUtils.WorldTimeToMinutes(t).ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>Is the hour in card night's window [from, to)? Pure.</summary>
        public static bool InWindow(int hour, int from, int to) { return hour >= from && hour < to; }

        public static string NameKey(string id) { return id == Game ? "scRecGame" : id == Pool ? "scRecPool" : "scRecCards"; }

        public static int BaseMorale(string id) { return id == Game ? ScConfig.GameNightMorale : id == Pool ? ScConfig.PoolMorale : ScConfig.CardNightMorale; }

        public static float Hours(string id) { return id == Game ? ScConfig.GameNightHours : id == Pool ? ScConfig.PoolHours : ScConfig.CardNightHours; }

        /// <summary>A boost's morale: the base times the entertainer's multiplier, rounded half up (ScLounge.MoraleAt's rule). Pure.</summary>
        public static int Amount(int baseMorale, float mult)
        {
            return Math.Max(0, (int)Math.Floor(baseMorale * Math.Max(0f, mult) + 0.5 + 1e-4));
        }

        /// <summary>Boosts added up, at most cap (0: no cap). Pure.</summary>
        public static int Cap(int sum, int cap) { return cap > 0 ? Math.Min(sum, cap) : sum; }

        // ------------------------------------------------------------------ the morale part ----

        /// <summary>The boosts running now, added up (no cap).</summary>
        public static int Uncapped()
        {
            if (!ScRegistry.Ready) return 0;
            ulong now = Now;
            int sum = 0;
            foreach (KeyValuePair<string, RecBoost> kv in ScRegistry.Community.RecBoosts) if (kv.Value.Until > now) sum += Math.Max(0, kv.Value.Amount);
            return sum;
        }

        /// <summary>The Recreation morale part (ScMorale.Compute on the server; a client reads the server's).</summary>
        public static int Morale() { return Cap(Uncapped(), ScConfig.RecreationMoraleCap); }

        /// <summary>The morale breakdown's detail: what runs, until when ("game night until 21:00, ...").</summary>
        public static string ActiveText()
        {
            var parts = new List<string>();
            foreach (string id in Activities)
            {
                RecBoost b;
                if (Running(id, out b)) parts.Add(string.Format(Localization.Get("scRecUntil"), Localization.Get(NameKey(id)), Clock(b.Until)));
            }
            string s = string.Join(", ", parts.ToArray());
            int raw = Uncapped(), cap = ScConfig.RecreationMoraleCap;
            if (cap > 0 && raw > cap) s += "; " + string.Format(Localization.Get("scRecCapped"), cap);
            return s;
        }

        // ------------------------------------------------------------------ the gates ----

        /// <summary>Why this activity cannot start now (null: it can). Any machine: a client reads its copy and faclv=.</summary>
        public static string WhyNot(string id)
        {
            if (!ScRegistry.Ready || !ScRegistry.Community.HasHome) return Localization.Get("scNeedHome");
            if (ScRegistry.Members.Count == 0) return Localization.Get("scRecNoMembers");
            string name = Localization.Get(NameKey(id));
            RecBoost b;
            if (Running(id, out b)) return string.Format(Localization.Get("scRecRunning"), name, Clock(b.Until));
            if (DoneToday(id)) return string.Format(Localization.Get("scRecDoneToday"), name);
            int home = AtHome().Count;
            int[] f = Facts();
            FacState lounge = ScFacilityKinds.State(ScLounge.Id);
            if (id == Game)
            {
                if (home < ScConfig.RecreationMinResidents) return string.Format(Localization.Get("scRecFewHome"), name, ScConfig.RecreationMinResidents, home);
                if (!lounge.Anchored) return string.Format(Localization.Get("scRecNeedLounge"), name);     // round BX1 (review fix 1)
                if (Fact(f, XConsoles) <= 0) return Localization.Get("scRecGameNoConsole");
                if (Fact(f, XConsolesReady) <= 0) return string.Format(Localization.Get("scRecGameNoTv"), ScConfig.GameNightTvDistance);
                return null;
            }
            if (id == Pool)
            {
                int up = UpAtHome().Count;          // a downed resident does not play
                if (up < PoolNeed) return string.Format(Localization.Get("scRecFewHome"), name, PoolNeed, up);
                if (!lounge.Anchored) return string.Format(Localization.Get("scRecNeedLounge"), name);     // round BX1 (review fix 1)
                if (Fact(f, XTables) <= 0) return Localization.Get("scRecPoolNoTable");
                return null;
            }
            if (id == Cards)
            {
                if (home < ScConfig.RecreationMinResidents) return string.Format(Localization.Get("scRecFewHome"), name, ScConfig.RecreationMinResidents, home);
                int need = ScConfig.CardNightLoungeLevel;
                if (need > 0 && ScLounge.Level() < need) return string.Format(Localization.Get("scRecCardsLounge"), need);
                World w = ScCommunity.World;
                int hour = w != null ? GameUtils.WorldTimeToHours(w.worldTime) : 0;
                if (!InWindow(hour, ScConfig.CardNightFromHour, ScConfig.CardNightToHour))
                    return string.Format(Localization.Get("scRecCardsHour"), ScConfig.CardNightFromHour, ScConfig.CardNightToHour);
                int boxes = Fact(f, XCardBoxes, -1);
                if (boxes < 0) return Localization.Get("scRecCardsUnknown");
                if (boxes == 0) return Localization.Get("scRecCardsNoBox");
                return null;
            }
            return Localization.Get("scInternal");
        }

        // ------------------------------------------------------------------ the actions (server) ----

        /// <summary>
        /// Starts an activity: its boost (the morale fixed now, the entertainer's multiplier in it) until its hours have passed,
        /// and today's stamp; the pool tournament's winner gets her mood term. Any player (facility.do, on the server); never on
        /// a client's copy.
        /// </summary>
        public static bool Start(string id, EntityPlayer player, out string message)
        {
            message = WhyNot(id);
            if (message != null) return false;
            if (!ScRegistry.Loaded) { message = Localization.Get("scHostOnly"); return false; }
            try
            {
                Member host, winner = null;
                if (id == Pool)
                {
                    // the players before anything is given: with nobody up there is no tournament, no boost and no winner
                    List<Member> players = UpAtHome();
                    if (players.Count == 0)
                    {
                        message = string.Format(Localization.Get("scRecFewHome"), Localization.Get(NameKey(id)), PoolNeed, 0);
                        return false;
                    }
                    winner = players[UnityEngine.Random.Range(0, players.Count)];
                }
                float mult = ScLifeSkills.LoungeMoraleMult(out host);
                int amount = Amount(BaseMorale(id), mult);
                ulong until = Begin(id, amount);
                if (winner != null && ScConfig.PoolWinnerMood > 0)
                    ScHidden.AddMoodMod(winner, WinnerWhy, "", ScConfig.PoolWinnerMood, ScCommunity.Today + 1);   // gone at the next rollover
                ScRegistry.SaveAtomic();
                ScMorale.Recompute();
                string clock = Clock(until);
                if (id == Game) message = string.Format(Localization.Get("scRecGameStarted"), amount, clock);
                else if (id == Cards) message = string.Format(Localization.Get("scRecCardsStarted"), amount, clock);
                else message = string.Format(Localization.Get(ScConfig.PoolWinnerMood > 0 ? "scRecPoolStarted" : "scRecPoolStartedNoMood"),
                                             amount, clock, winner.Name, ScConfig.PoolWinnerMood);   // the pool always has its winner here
                if (host != null && amount != BaseMorale(id))
                    message += " " + string.Format(Localization.Get("scRecHost"), host.Name, mult.ToString("0.#", CultureInfo.InvariantCulture));
                ScLog.Out("recreation: " + id + " started by " + (player != null ? player.EntityName : "?") + ", +" + amount + " morale (base " + BaseMorale(id)
                          + " x " + mult.ToString("0.##", CultureInfo.InvariantCulture) + (host != null ? ", " + host.Name + " entertains" : "") + ") until world time "
                          + until + " (" + clock + ")" + (winner != null ? "; " + winner.Name + " won (+" + ScConfig.PoolWinnerMood + " mood today)" : "")
                          + "; recreation morale now " + Morale() + ", morale " + ScRegistry.Community.Morale);
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("recreation-" + id, e);
                message = Localization.Get("scInternal");
                return false;
            }
        }

        /// <summary>The boost and today's stamp (no checks, no save). Returns the world time it ends.</summary>
        private static ulong Begin(string id, int amount)
        {
            Community c = ScRegistry.Community;
            ulong until = Now + (ulong)Math.Round(Math.Max(0f, Hours(id)) * TicksPerHour);
            c.RecBoosts[id] = new RecBoost(amount, until);
            c.RecDays[id] = ScCommunity.Today;
            return until;
        }

        // ------------------------------------------------------------------ the ticker (server, each community in scope) ----

        /// <summary>
        /// ScTicker, each community in scope: a boost whose time is up ends (the morale is worked out again, the community is
        /// told); one ending more than a day ahead (a clock set back) is dropped; every 10 s the base's containers are looked
        /// through for a game box while the zone is loaded.
        /// </summary>
        public static void Tick(World w, EntityPlayer player)
        {
            try
            {
                if (!ScRegistry.Loaded || w == null) return;
                Community c = ScRegistry.Community;
                if (c.RecBoosts.Count > 0)
                {
                    ulong now = w.worldTime;
                    List<string> ended = null;
                    foreach (KeyValuePair<string, RecBoost> kv in c.RecBoosts)
                        if (kv.Value.Until <= now || kv.Value.Until > now + MaxAhead) (ended ?? (ended = new List<string>())).Add(kv.Key);
                    if (ended != null)
                    {
                        foreach (string id in ended)
                        {
                            bool timeUp = c.RecBoosts[id].Until <= now;
                            c.RecBoosts.Remove(id);
                            if (timeUp) ScPlayers.TellCommunityKey("scRecOver_" + id, "");
                            ScLog.Out("recreation: " + id + (timeUp ? " is over" : " dropped (it ended more than a day ahead: the clock was set back)"));
                        }
                        ScRegistry.SaveAtomic();            // saved now, so a load does not tell "is over" again
                        ScMorale.Recompute();
                    }
                }
                if (Time.unscaledTime >= c.RecCardsAt && c.HasHome)
                {
                    c.RecCardsAt = Time.unscaledTime + 10f;
                    int n = CountCardBoxes(w);
                    if (n >= 0) c.RecCardBoxes = n;
                }
            }
            catch (Exception e) { ScLog.Once("recreation-tick", e); }
        }

        /// <summary>
        /// Server: the base's containers (the boxes linked storage links, ScStorage.Linkable, inside the zone; open or locked ones
        /// too - this only reads) holding any CardNightItems item. -1 when none was found and part of the zone is not loaded.
        /// </summary>
        internal static int CountCardBoxes(World w)
        {
            if (!ScZone.HasHome) return -1;
            var types = new HashSet<int>();
            foreach (string name in ScConfig.CardNightItems)
            {
                ItemValue iv = ItemClass.GetItem(name, false);
                if (iv != null && iv.type > 0) types.Add(iv.type);
            }
            if (types.Count == 0) return 0;
            int xMin, xMax, zMin, zMax;
            ScZone.Bounds(out xMin, out xMax, out zMin, out zMax);
            int found = 0;
            bool partial = false;
            for (int cx = World.toChunkXZ(xMin); cx <= World.toChunkXZ(xMax); cx++)
            {
                for (int cz = World.toChunkXZ(zMin); cz <= World.toChunkXZ(zMax); cz++)
                {
                    Chunk chunk = w.GetChunkSync(cx, cz) as Chunk;
                    if (chunk == null) { partial = true; continue; }
                    var tes = chunk.tileEntities;
                    if (tes == null || tes.list == null) continue;
                    for (int i = 0; i < tes.list.Count; i++)
                    {
                        TileEntityComposite tc = tes.list[i] as TileEntityComposite;
                        TEFeatureStorage st = tc != null ? tc.GetFeature<TEFeatureStorage>() : null;
                        if (!ScStorage.Linkable(tc, st) || !ScZone.Contains(tc.ToWorldPos())) continue;
                        ItemStack[] items = st.ItemGrid.items;
                        if (items == null) continue;
                        for (int k = 0; k < items.Length; k++)
                        {
                            ItemStack s = items[k];
                            if (s != null && !s.IsEmpty() && s.itemValue != null && types.Contains(s.itemValue.type)) { found++; break; }
                        }
                    }
                }
            }
            return found == 0 && partial ? -1 : found;
        }

        // ------------------------------------------------------------------ save keys ----

        /// <summary>ScRegistry.ParseCommunity: recboost= and recday= (unknown activities are left out).</summary>
        public static void ParseKey(Community c, string key, string val)
        {
            if (key == "recboost")
            {
                c.RecBoosts.Clear();
                foreach (string part in (val ?? "").Split(','))
                {
                    string[] f = part.Split(':');
                    int amount;
                    ulong until;
                    if (f.Length != 3 || Array.IndexOf(Activities, f[0].Trim()) < 0) continue;
                    if (!int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out amount)) continue;
                    if (!ulong.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out until)) continue;
                    c.RecBoosts[f[0].Trim()] = new RecBoost(Math.Max(0, amount), until);
                }
            }
            else if (key == "recday")
            {
                c.RecDays.Clear();
                foreach (string part in (val ?? "").Split(','))
                {
                    string[] f = part.Split(':');
                    int day;
                    if (f.Length != 2 || Array.IndexOf(Activities, f[0].Trim()) < 0) continue;
                    if (!int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out day)) continue;
                    c.RecDays[f[0].Trim()] = day;
                }
            }
        }

        /// <summary>ScRegistry.BuildText: recboost= (the boosts not over yet) and recday=, for the save and for clients alike.</summary>
        public static void WriteKeys(Community c, StringBuilder sb)
        {
            ulong now = Now;
            var b = new StringBuilder();
            foreach (string id in Activities)
            {
                RecBoost r;
                if (!c.RecBoosts.TryGetValue(id, out r) || (now > 0UL && r.Until <= now)) continue;
                if (b.Length > 0) b.Append(',');
                b.Append(id).Append(':').Append(r.Amount.ToString(CultureInfo.InvariantCulture)).Append(':').Append(r.Until.ToString(CultureInfo.InvariantCulture));
            }
            if (b.Length > 0) sb.AppendLine("recboost=" + b);
            b.Length = 0;
            foreach (string id in Activities)
            {
                int d;
                if (!c.RecDays.TryGetValue(id, out d)) continue;
                if (b.Length > 0) b.Append(',');
                b.Append(id).Append(':').Append(d.ToString(CultureInfo.InvariantCulture));
            }
            if (b.Length > 0) sb.AppendLine("recday=" + b);
        }

        // ------------------------------------------------------------------ console ----

        /// <summary>sc facility's line under the recreation facility, and sc recreation's report.</summary>
        public static string ConsoleLine()
        {
            int[] f = Facts();
            var sb = new StringBuilder();
            sb.Append("in the Lounge's site: ").Append(Fact(f, XConsoles)).Append(" console(s), ").Append(Fact(f, XConsolesReady)).Append(" beside a lit TV, ")
              .Append(Fact(f, XTables)).Append(" pool table(s); game boxes in the base's containers: ");
            int boxes = Fact(f, XCardBoxes, -1);
            sb.Append(boxes < 0 ? "not looked yet" : boxes.ToString(CultureInfo.InvariantCulture));
            sb.Append("; recreation morale ").Append(Morale()).Append(" (uncapped ").Append(Uncapped()).Append(", cap ").Append(ScConfig.RecreationMoraleCap).Append(')');
            foreach (string id in Activities)
            {
                RecBoost b;
                string why = WhyNot(id);
                sb.Append("; ").Append(id).Append(": ");
                if (Running(id, out b)) sb.Append("+").Append(b.Amount).Append(" until ").Append(b.Until).Append(" (").Append(Clock(b.Until)).Append(')');
                else sb.Append(why == null ? "ready" : why);
            }
            return sb.ToString();
        }

        /// <summary>sc recreation &lt;game|pool|cards&gt; on|off: start one free of every rule (the winner too), or end it now and allow another today.</summary>
        public static string ConsoleSet(string id, bool on)
        {
            if (Array.IndexOf(Activities, id) < 0) return "no activity " + id + " (game, pool, cards)";
            if (!ScRegistry.Loaded || !ScRegistry.Community.HasHome) return "no community with a home here";
            Community c = ScRegistry.Community;
            if (on)
            {
                Member host;
                float mult = ScLifeSkills.LoungeMoraleMult(out host);
                int amount = Amount(BaseMorale(id), mult);
                ulong until = Begin(id, amount);
                string won = "";
                if (id == Pool)
                {
                    List<Member> home = UpAtHome();
                    Member winner = home.Count > 0 ? home[UnityEngine.Random.Range(0, home.Count)] : null;
                    if (winner != null && ScConfig.PoolWinnerMood > 0) ScHidden.AddMoodMod(winner, WinnerWhy, "", ScConfig.PoolWinnerMood, ScCommunity.Today + 1);
                    won = winner != null ? ", " + winner.Name + " won" : ", nobody up to win it";
                }
                ScRegistry.SaveAtomic();
                ScMorale.Recompute();
                return id + " started (console): +" + amount + " until " + Clock(until) + won + "; recreation morale " + Morale();
            }
            c.RecBoosts.Remove(id);
            c.RecDays.Remove(id);
            ScRegistry.SaveAtomic();
            ScMorale.Recompute();
            return id + " ended (console), and it can be held again today; recreation morale " + Morale();
        }
    }
}
