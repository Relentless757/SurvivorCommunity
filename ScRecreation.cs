using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round LG1: a recreation boost running - the morale it gives and how long it lasts. Round FT2 (the user's rule: a facility
    /// action's boost lasts in real time): Left, the real seconds still to go, counted down by ScRecreation.Tick on the clock
    /// drinks and the feast use (nothing while the game is paused or none of the community's players is online). OldUntil: a
    /// save from before FT2 held the world time it ended; the first tick turns that into seconds (ScRecreation.OldLeft) or drops
    /// it. Until then (a second at most) it counts as running.
    /// </summary>
    public struct RecBoost
    {
        public int Amount;
        public float Left;
        public ulong OldUntil;
        public RecBoost(int amount, float left) { Amount = amount; Left = left; OldUntil = 0UL; }
        /// <summary>Round FT2: an older save's boost (the world time it ended), not converted yet.</summary>
        public static RecBoost Old(int amount, ulong until) { var b = new RecBoost(amount, 0f); b.OldUntil = until; return b; }
        /// <summary>Running: real seconds left, or an older save's boost the first tick has not converted yet.</summary>
        public bool On { get { return Left > 0f || OldUntil > 0UL; } }
    }

    /// <summary>
    /// Round FT2: a community's real-time clock step - the clock ScActivities' countdowns (drinks, the feast, rationing) run on,
    /// for recreation's boosts and the pool winner's mood (ScRecreation) and the gym, bow and latrine sessions (ScTraining).
    /// Each 1 Hz tick of the community (ScTicker) counts the real seconds since its last tick (Time.unscaledTime): none on the
    /// first, none while the game is paused, at most MaxStep (a load, a hitch, a resume after its players were all offline: a
    /// community whose players are all offline is not ticked, so its clocks stand still). One per community (ScHomeState).
    /// </summary>
    public sealed class ScRealClock
    {
        /// <summary>One step counts at most this many real seconds (ScActivities.Tick's clamp).</summary>
        public const float MaxStep = 5f;
        /// <summary>The real time of the last step (-1: none yet).</summary>
        public float LastTick = -1f;

        /// <summary>Pure: the real seconds this step counts at real time now (paused: none, though the clock moves on).</summary>
        public float Step(float now, bool paused)
        {
            float dt = LastTick < 0f ? 0f : now - LastTick;
            LastTick = now;
            if (paused || dt <= 0f) return 0f;
            return Math.Min(dt, MaxStep);
        }

        /// <summary>Single player paused (the menu), or no game: no time counts (ScActivities.Tick's test).</summary>
        public static bool GamePaused() { return GameManager.Instance == null || GameManager.Instance.IsPaused(); }
    }

    /// <summary>
    /// Round LG1 (2026-12-02; FACILITIES_PLAN.md revision 8, decision 80): the Lounge's recreation. Three activities, each once
    /// a game day, none costing supplies, each a morale boost times the Lounge's entertainer multiplier
    /// (ScLifeSkills.LoungeMoraleMult, rounded half up as ScLounge.MoraleAt). Round FT2 (2026-12-04, the user's rule: a
    /// facility action's boost lasts in real time): each boost lasts GameNightMinutes, PoolMinutes or CardNightMinutes REAL
    /// minutes of play (60 each), counted down on the community's real clock (ScRealClock); the once-a-game-day gate stays.
    ///  - Game night (Game): a video game console (GameConsoleBlocks, SC's scGameConsole) within GameNightTvDistance blocks of a
    ///    lit TV - powered and switched on at the last scan, never a TV Lights out only holds lit - both in the Lounge's site.
    ///  - The pool tournament (Pool): a pool table (PoolTableBlocks) in the Lounge's site and PoolMinResidents residents at home
    ///    and not down (UpAtHome; asleep ones count); one of them, picked at random, wins and has PoolWinnerMood on her mood
    ///    for as long as the pool's boost (round FT2: a real-time mood term, ScHidden.AddMoodModReal).
    ///  - Card night (Cards): from CardNightFromHour to CardNightToHour, a Lounge of CardNightLoungeLevel, and a game box
    ///    (CardNightItems) in any of the base's containers (the boxes linked storage links, ScStorage.Linkable; read only).
    /// The boosts add up in their own morale part, Recreation, at most RecreationMoraleCap and outside FacilityMoraleCap. The
    /// console and the pool table are facility pieces of their own facility (Id: no site, no levels) so the scan records
    /// where they stand; they never count toward the Lounge's level. Both kinds and the facility register from
    /// ScFacilityKinds' static constructor (Register).
    /// Saved in [community] (keys an older build ignores, and a save from before reads as none): recboost=id:amount:Ns,...
    /// (round FT2: each boost and the real seconds it has left, an "s" after them; written with every save - each minute while
    /// one runs, and at quit - like drinks=) and recday=id:day,... (the day each last ran). An LG1 save's
    /// recboost=id:amount:until (a world time, no "s") is converted by the first tick: its remaining game time at the day
    /// length, capped at the new length, or dropped when it is past (OldLeft). Both keys go to clients too, and the derived
    /// block's recleft= carries the whole minutes left, rounded up (the tab's number: the block then changes once a minute,
    /// not at every 2 s send; ScMirror's Overlay writes them into the client's copy); the server-only facts (the pieces, the
    /// boxes) reach them in faclv= (Extras). The actions run on the server (facility.do), like the round of drinks.
    /// </summary>
    public static class ScRecreation
    {
        public const string Id = "recreation";
        public const string KindConsole = "console", KindPool = "pool";
        public const string Game = "game", Pool = "pool", Cards = "cards";
        public static readonly string[] Activities = { Game, Pool, Cards };
        /// <summary>The mood term's why (ScHidden.AddMoodModReal; its label is scMoodMod_pool).</summary>
        public const string WinnerWhy = "pool";
        /// <summary>
        /// Round FT2: the real seconds between saves while a boost or a real-time mood term counts down (drinks' 60).
        /// </summary>
        public const float SaveEverySeconds = 60f;
        /// <summary>Round FT2: the derived block's key for the whole minutes left (ScMirror; what a client's tab shows).</summary>
        public const string MirrorKey = "recleft";

        /// <summary>Round FT2: one community's real clock and the seconds since its last save (one per community).</summary>
        private sealed class TickState
        {
            public readonly ScRealClock Clock = new ScRealClock();
            public float SinceSave;
        }
        private static readonly ScHomeState<TickState> homes = new ScHomeState<TickState>();

        /// <summary>Round FT2: per world (ModApi) - every community's clock starts again.</summary>
        public static void Reset() { homes.Reset(); }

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

        /// <summary>
        /// Is the boost of this activity running now? (Round FT2: real seconds left; a client's copy has the server's whole
        /// minutes, recleft=, as seconds.)
        /// </summary>
        public static bool Running(string id, out RecBoost b)
        {
            b = default(RecBoost);
            return ScRegistry.Ready && ScRegistry.Community.RecBoosts.TryGetValue(id ?? "", out b) && b.On;
        }

        /// <summary>Did this activity run today?</summary>
        public static bool DoneToday(string id)
        {
            int d;
            return ScRegistry.Ready && ScRegistry.Community.RecDays.TryGetValue(id ?? "", out d) && d == ScCommunity.Today;
        }

        /// <summary>
        /// Round FT2, pure: the whole minutes a boost has left, rounded up (an older save's not converted yet: 0).
        /// </summary>
        public static int MinutesLeft(RecBoost b) { return b.Left > 0f ? (int)Math.Ceiling(b.Left / 60.0 - 1e-6) : 0; }

        /// <summary>Is the hour in card night's window [from, to)? Pure.</summary>
        public static bool InWindow(int hour, int from, int to) { return hour >= from && hour < to; }

        public static string NameKey(string id) { return id == Game ? "scRecGame" : id == Pool ? "scRecPool" : "scRecCards"; }

        public static int BaseMorale(string id) { return id == Game ? ScConfig.GameNightMorale : id == Pool ? ScConfig.PoolMorale : ScConfig.CardNightMorale; }

        /// <summary>
        /// Round FT2: the real minutes an activity's boost lasts (GameNightMinutes, PoolMinutes, CardNightMinutes).
        /// </summary>
        public static float Minutes(string id) { return id == Game ? ScConfig.GameNightMinutes : id == Pool ? ScConfig.PoolMinutes : ScConfig.CardNightMinutes; }

        /// <summary>
        /// Round FT2, pure: the real seconds an older save's boost (LG1: it ended at world time until) has left at world time now
        /// - the game time still to go at the day length (dayMinutes real minutes a game day: 24000 world ticks), at most cap; 0
        /// when it is already past (it is dropped).
        /// </summary>
        public static float OldLeft(ulong until, ulong now, int dayMinutes, float cap)
        {
            if (until <= now) return 0f;
            double s = (until - now) * (double)Math.Max(1, dayMinutes) * 60.0 / 24000.0;
            return (float)Math.Max(0.0, Math.Min(Math.Max(0f, cap), s));
        }

        /// <summary>
        /// Round FT2, pure: one step of the boosts' countdown - every running boost loses dt real seconds; the ones that run out
        /// go (and are returned), as does any left with no time (an older save's waits for its conversion). Never throws on an
        /// empty table.
        /// </summary>
        public static List<string> CountDown(IDictionary<string, RecBoost> boosts, float dt)
        {
            var ended = new List<string>();
            if (boosts == null || boosts.Count == 0) return ended;
            foreach (string id in new List<string>(boosts.Keys))
            {
                RecBoost b = boosts[id];
                if (b.OldUntil > 0UL) continue;
                if (b.Left <= 0f) { boosts.Remove(id); continue; }
                if (dt <= 0f) continue;
                b.Left -= dt;
                if (b.Left <= 0f) { boosts.Remove(id); ended.Add(id); }
                else boosts[id] = b;
            }
            return ended;
        }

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
            int sum = 0;
            foreach (KeyValuePair<string, RecBoost> kv in ScRegistry.Community.RecBoosts) if (kv.Value.On) sum += Math.Max(0, kv.Value.Amount);
            return sum;
        }

        /// <summary>The Recreation morale part (ScMorale.Compute on the server; a client reads the server's).</summary>
        public static int Morale() { return Cap(Uncapped(), ScConfig.RecreationMoraleCap); }

        /// <summary>
        /// The morale breakdown's detail: what runs, and (round FT2) the real minutes each has left ("Game night: 42 min left,
        /// ...").
        /// </summary>
        public static string ActiveText()
        {
            var parts = new List<string>();
            foreach (string id in Activities)
            {
                RecBoost b;
                if (Running(id, out b)) parts.Add(string.Format(Localization.Get("scRecUntil"), Localization.Get(NameKey(id)), MinutesLeft(b)));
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
            if (Running(id, out b)) return string.Format(Localization.Get("scRecRunning"), name, MinutesLeft(b));
            if (DoneToday(id)) return string.Format(Localization.Get("scRecDoneToday"), name);
            int home = AtHome().Count;
            int[] f = Facts();
            FacState lounge = ScFacilityKinds.State(ScLounge.Id);
            if (id == Game)
            {
                if (home < ScConfig.RecreationMinResidents) return string.Format(Localization.Get("scRecFewHome"), name, ScConfig.RecreationMinResidents, home);
                if (!lounge.Anchored) return string.Format(Localization.Get("scRecNeedLounge"), name);     // round BX1 (review fix 1)
                if (ScFacilityKinds.Stopped(ScLounge.Id)) return ScUpkeep.StoppedWhy(ScLounge.Id);    // FB1 fix F1 (review L1)
                if (Fact(f, XConsoles) <= 0) return Localization.Get("scRecGameNoConsole");
                if (Fact(f, XConsolesReady) <= 0) return string.Format(Localization.Get("scRecGameNoTv"), ScConfig.GameNightTvDistance);
                return null;
            }
            if (id == Pool)
            {
                int up = UpAtHome().Count;          // a downed resident does not play
                if (up < PoolNeed) return string.Format(Localization.Get("scRecFewHome"), name, PoolNeed, up);
                if (!lounge.Anchored) return string.Format(Localization.Get("scRecNeedLounge"), name);     // round BX1 (review fix 1)
                if (ScFacilityKinds.Stopped(ScLounge.Id)) return ScUpkeep.StoppedWhy(ScLounge.Id);    // FB1 fix F1 (review L1)
                if (Fact(f, XTables) <= 0) return Localization.Get("scRecPoolNoTable");
                return null;
            }
            if (id == Cards)
            {
                if (home < ScConfig.RecreationMinResidents) return string.Format(Localization.Get("scRecFewHome"), name, ScConfig.RecreationMinResidents, home);
                int need = ScConfig.CardNightLoungeLevel;
                // round FB1 fix F1 (review L1): a stopped lounge says so (its level reads 0 while stopped), as for the other two
                if (ScFacilityKinds.Stopped(ScLounge.Id)) return ScUpkeep.StoppedWhy(ScLounge.Id);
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
        /// Starts an activity: its boost (the morale fixed now, the entertainer's multiplier in it) for its real minutes (round
        /// FT2), and today's stamp; the pool tournament's winner gets her mood term for as long (a real-time term). Any player
        /// (facility.do, on the server); never on a client's copy.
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
                float seconds = Begin(id, amount);
                if (winner != null && ScConfig.PoolWinnerMood > 0)
                    // round FT2: as long as the pool's boost
                    ScHidden.AddMoodModReal(winner, WinnerWhy, "", ScConfig.PoolWinnerMood, seconds);
                ScRegistry.SaveAtomic();
                ScMorale.Recompute();
                string mins = ScActivities.FormatMinutes(seconds / 60f);
                if (id == Game) message = string.Format(Localization.Get("scRecGameStarted"), amount, mins);
                else if (id == Cards) message = string.Format(Localization.Get("scRecCardsStarted"), amount, mins);
                else message = string.Format(Localization.Get(ScConfig.PoolWinnerMood > 0 ? "scRecPoolStarted" : "scRecPoolStartedNoMood"),
                                             // the pool always has its winner here
                                             amount, mins, winner.Name, ScConfig.PoolWinnerMood);
                if (host != null && amount != BaseMorale(id))
                    message += " " + string.Format(Localization.Get("scRecHost"), host.Name, mult.ToString("0.#", CultureInfo.InvariantCulture));
                ScLog.Out("recreation: " + id + " started by " + (player != null ? player.EntityName : "?") + ", +" + amount + " morale (base " + BaseMorale(id)
                          + " x " + mult.ToString("0.##", CultureInfo.InvariantCulture) + (host != null ? ", " + host.Name + " entertains" : "") + ") for "
                          + mins + " real minute(s)" + (winner != null ? "; " + winner.Name + " won (+" + ScConfig.PoolWinnerMood + " mood for " + mins + " real minute(s))" : "")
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

        /// <summary>The boost and today's stamp (no checks, no save). Returns its real seconds (round FT2).</summary>
        private static float Begin(string id, int amount)
        {
            Community c = ScRegistry.Community;
            float seconds = Math.Max(0f, Minutes(id)) * 60f;
            c.RecBoosts[id] = new RecBoost(amount, seconds);
            c.RecDays[id] = ScCommunity.Today;
            homes.Current.SinceSave = 0f;           // the caller saves now
            return seconds;
        }

        // ------------------------------------------------------------------ the ticker (server, each community in scope) ----

        /// <summary>
        /// ScTicker, each community with a player online, in its scope (1 Hz). Round FT2: the real-time countdowns on the
        /// community's clock (ScRealClock: nothing while the game is paused; a community with nobody online is not ticked) - an
        /// older save's boosts are converted first (ConvertOld); each boost and each member's real-time mood term (the pool
        /// winner's) loses the step; one that runs out ends (the community is told, the morale is worked out again, saved); while
        /// one counts down the registry is saved every SaveEverySeconds (and at quit), so the seconds left survive a reload.
        /// Every 10 s the base's containers are looked through for a game box while the zone is loaded.
        /// </summary>
        public static void Tick(World w, EntityPlayer player)
        {
            try
            {
                if (!ScRegistry.Loaded || w == null) return;
                Community c = ScRegistry.Community;
                TickState st = homes.Current;
                float dt = st.Clock.Step(Time.unscaledTime, ScRealClock.GamePaused());
                if (c.RecBoosts.Count > 0) ConvertOld(c, w.worldTime);
                if (dt > 0f && (c.RecBoosts.Count > 0 || AnyRealMood()))
                {
                    st.SinceSave += dt;
                    bool ended = false;
                    foreach (string id in CountDown(c.RecBoosts, dt))
                    {
                        ended = true;
                        ScPlayers.TellCommunityKey("scRecOver_" + id, "");
                        ScLog.Out("recreation: " + id + " is over (its real time ran out)");
                    }
                    if (CountDownMoods(dt)) ended = true;
                    if (ended)
                    {
                        st.SinceSave = 0f;
                        ScRegistry.SaveAtomic();            // saved now, so a load does not tell "is over" again
                        ScMorale.Recompute();
                        ScLog.Out("recreation: morale now " + Morale() + " from recreation, community morale " + c.Morale);
                    }
                    else if (st.SinceSave >= SaveEverySeconds)
                    {
                        st.SinceSave = 0f;
                        // the seconds left, as drinks=: a quit or a crash costs at most a minute
                        ScRegistry.SaveAtomic();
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
        /// Round FT2: an older save's boosts (recboost= with a world time: OldUntil) become real seconds at the first tick, when
        /// the world's time is known (the registry loads before the world): what was left of them at the day length, capped at the
        /// new length (Minutes), or dropped when already past. One log line for all; saved.
        /// </summary>
        private static void ConvertOld(Community c, ulong now)
        {
            List<string> old = null;
            foreach (KeyValuePair<string, RecBoost> kv in c.RecBoosts) if (kv.Value.OldUntil > 0UL) (old ?? (old = new List<string>())).Add(kv.Key);
            if (old == null) return;
            int day = ScTraining.DayMinutes();
            var sb = new StringBuilder();
            foreach (string id in old)
            {
                RecBoost b = c.RecBoosts[id];
                float left = OldLeft(b.OldUntil, now, day, Math.Max(0f, Minutes(id)) * 60f);
                if (sb.Length > 0) sb.Append("; ");
                sb.Append(id).Append(" +").Append(b.Amount).Append(" (it ended at world time ").Append(b.OldUntil).Append(", now ").Append(now).Append(")");
                if (left > 0f)
                {
                    c.RecBoosts[id] = new RecBoost(b.Amount, left);
                    sb.Append(" -> ").Append(left.ToString("0.#", CultureInfo.InvariantCulture)).Append(" real second(s) left");
                }
                else
                {
                    c.RecBoosts.Remove(id);
                    sb.Append(" -> dropped (already over)");
                }
            }
            ScLog.Out("recreation: an older save's boost(s) turned into real time at a " + day + "-minute day (capped at the new lengths): " + sb);
            ScRegistry.SaveAtomic();
            ScMorale.Recompute();
        }

        /// <summary>
        /// Round FT2: does any member of the community in scope have a real-time mood term (the pool winner's) counting down?
        /// </summary>
        private static bool AnyRealMood()
        {
            foreach (Member m in ScRegistry.Members.Values)
                for (int i = 0; i < m.MoodMods.Count; i++) if (m.MoodMods[i].Real) return true;
            return false;
        }

        /// <summary>
        /// Round FT2: the members' real-time mood terms lose dt real seconds; true when one ran out (each logged).
        /// </summary>
        private static bool CountDownMoods(float dt)
        {
            bool any = false;
            var ended = new List<MoodMod>();
            foreach (Member m in ScRegistry.Members.Values)
            {
                ended.Clear();
                ScHidden.CountDownReal(m, dt, ended);
                foreach (MoodMod x in ended)
                {
                    any = true;
                    ScLog.Out("recreation: " + m.Name + "'s mood term " + x.Why + " (" + (x.Amount > 0 ? "+" : "") + x.Amount + ") has worn off (its real time ran out)");
                }
            }
            return any;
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

        /// <summary>
        /// ScRegistry.ParseCommunity: recboost= and recday= (unknown activities are left out). Round FT2: a boost's third field is
        /// its real seconds left with an "s" after them (an older build cannot read it and leaves the boost out); a bare number is
        /// an LG1 save's world time, kept as OldUntil for the first tick to convert (ConvertOld).
        /// </summary>
        public static void ParseKey(Community c, string key, string val)
        {
            if (key == "recboost")
            {
                c.RecBoosts.Clear();
                foreach (string part in (val ?? "").Split(','))
                {
                    string[] f = part.Split(':');
                    int amount;
                    if (f.Length != 3 || Array.IndexOf(Activities, f[0].Trim()) < 0) continue;
                    if (!int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out amount)) continue;
                    string t = f[2].Trim();
                    if (t.EndsWith("s", StringComparison.Ordinal))
                    {
                        float left;
                        if (!float.TryParse(t.Substring(0, t.Length - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out left) || !(left > 0f)) continue;
                        c.RecBoosts[f[0].Trim()] = new RecBoost(Math.Max(0, amount), Math.Min(left, 1e7f));
                        continue;
                    }
                    ulong until;
                    if (!ulong.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out until) || until == 0UL) continue;
                    c.RecBoosts[f[0].Trim()] = RecBoost.Old(Math.Max(0, amount), until);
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

        /// <summary>
        /// ScRegistry.BuildText: recboost= (the boosts running: round FT2, their real seconds left and an "s"; an older save's not
        /// converted yet as it came, its world time) and recday=, for the save and for clients alike.
        /// </summary>
        public static void WriteKeys(Community c, StringBuilder sb)
        {
            var b = new StringBuilder();
            foreach (string id in Activities)
            {
                RecBoost r;
                if (!c.RecBoosts.TryGetValue(id, out r) || !r.On) continue;
                if (b.Length > 0) b.Append(',');
                b.Append(id).Append(':').Append(r.Amount.ToString(CultureInfo.InvariantCulture)).Append(':');
                if (r.OldUntil > 0UL) b.Append(r.OldUntil.ToString(CultureInfo.InvariantCulture));
                else b.Append(SecondsText(r.Left)).Append('s');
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

        /// <summary>Round FT2, pure: real seconds as the save writes them (one decimal, invariant).</summary>
        public static string SecondsText(float s) { return Math.Max(0f, s).ToString("0.#", CultureInfo.InvariantCulture); }

        /// <summary>
        /// Round FT2, pure: the derived block's recleft= value - each running boost's whole minutes left, rounded up, the number
        /// the tab shows (MinutesLeft, at least 1 while it runs: "game:59,pool:2"); "" for none. FT2 review: minutes, not
        /// seconds, so the derived block (ScMirror, built every 2 s, sent when it changed) changes once a minute; a boost's end
        /// is a change.
        /// </summary>
        public static string EncodeLeft(IDictionary<string, RecBoost> boosts)
        {
            var sb = new StringBuilder();
            if (boosts == null) return "";
            foreach (string id in Activities)
            {
                RecBoost r;
                if (!boosts.TryGetValue(id, out r) || !(r.Left > 0f)) continue;
                if (sb.Length > 0) sb.Append(',');
                sb.Append(id).Append(':').Append(Math.Max(1, MinutesLeft(r)).ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        /// <summary>
        /// Round FT2, pure: a client's copy takes the server's whole minutes left (recleft=, EncodeLeft) as seconds (N x 60, so
        /// MinutesLeft shows N, the server's number) - every boost it holds gets its value, or none (over: not running) when the
        /// server listed none for it.
        /// </summary>
        public static void OverlayLeft(IDictionary<string, RecBoost> boosts, string val)
        {
            if (boosts == null || boosts.Count == 0) return;
            var left = new Dictionary<string, float>(StringComparer.Ordinal);
            foreach (string part in (val ?? "").Split(','))
            {
                string[] f = part.Split(':');
                int n;
                if (f.Length == 2 && int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out n) && n > 0) left[f[0].Trim()] = n * 60f;
            }
            foreach (string id in new List<string>(boosts.Keys))
            {
                RecBoost r = boosts[id];
                float s;
                r.Left = left.TryGetValue(id, out s) ? s : 0f;
                r.OldUntil = 0UL;
                boosts[id] = r;
            }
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
                if (Running(id, out b))
                {
                    sb.Append("+").Append(b.Amount);
                    if (b.OldUntil > 0UL) sb.Append(", an older save's (until world time ").Append(b.OldUntil).Append("), converted at the next tick");
                    else sb.Append(", ").Append(ScActivities.Clock(b.Left)).Append(" of ").Append(ScActivities.FormatMinutes(Minutes(id))).Append(" real minute(s) left");
                }
                else sb.Append(why == null ? "ready" : why);
            }
            sb.Append("; clock ").Append(ScRealClock.GamePaused() ? "paused" : "running");
            foreach (Member m in ScRegistry.Members.Values)
                foreach (MoodMod x in m.MoodMods)
                    if (x.Real) sb.Append("; ").Append(m.Name).Append("'s ").Append(x.Why).Append(" mood +").Append(x.Amount).Append(", ").Append(ScActivities.Clock(x.Left)).Append(" left");
            return sb.ToString();
        }

        /// <summary>
        /// sc recreation &lt;game|pool|cards&gt; on|off: start one free of every rule (the winner too), or end it now and allow
        /// another today (FT2 review: pool off takes its winner's real-time mood term off too, as it lasts as long as the boost).
        /// </summary>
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
                float seconds = Begin(id, amount);
                string won = "";
                if (id == Pool)
                {
                    List<Member> home = UpAtHome();
                    Member winner = home.Count > 0 ? home[UnityEngine.Random.Range(0, home.Count)] : null;
                    if (winner != null && ScConfig.PoolWinnerMood > 0) ScHidden.AddMoodModReal(winner, WinnerWhy, "", ScConfig.PoolWinnerMood, seconds);
                    won = winner != null ? ", " + winner.Name + " won" : ", nobody up to win it";
                }
                ScRegistry.SaveAtomic();
                ScMorale.Recompute();
                string mins = ScActivities.FormatMinutes(seconds / 60f);
                ScLog.Out("recreation: " + id + " started (console), +" + amount + " morale for " + mins + " real minute(s)" + won);
                return id + " started (console): +" + amount + " for " + mins + " real minute(s)" + won + "; recreation morale " + Morale();
            }
            c.RecBoosts.Remove(id);
            c.RecDays.Remove(id);
            int moods = 0;
            if (id == Pool) foreach (Member m in ScRegistry.Members.Values) moods += ScHidden.RemoveMoodModsReal(m, WinnerWhy);
            ScRegistry.SaveAtomic();
            ScMorale.Recompute();
            if (moods > 0) ScLog.Out("recreation: pool ended (console) - its winner's mood term went with it");
            return id + " ended (console), and it can be held again today" + (moods > 0 ? "; the winner's mood term is gone too" : "")
                   + "; recreation morale " + Morale();
        }
    }
}
