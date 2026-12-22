using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL4 (2026-12-20, the user's decisions): GRANITE's recon flyover - from level 3 (Trusted, MilitaryLevelRecon), for
    /// MilitaryCostRecon Influence, one per community every MilitaryClockRecon game days (the clock "rcn", milclock=). No sound,
    /// no target to pick: for MilitaryReconMinutes minutes of play after the call (Time.time: a paused single-player game stops
    /// it) every hostile within MilitaryReconRadius meters of the caller is marked - live: the circle moves with the caller, and
    /// whatever hostile comes into it meanwhile is marked too. A mark stays until the flyover ends or the body dies or unloads.
    ///  - Hostile (Hostile, the server): a zombie, a hostile animal (the "hostile" tag), the game's bandits, SC's raiders, an
    ///    enclave hostile to the community, a survivor holding a grudge against the caller, any other enemy type (EntityEnemy that
    ///    is no animal), and a framework NPC SCore counts as the caller's enemy (EntityTargetingUtilities.IsEnemy) - never a
    ///    community member, somebody's hired companion, one of a friendly enclave, a trader, GRANITE's own soldiers or SCore's inert
    ///    bodies. A sleeper that has not woken is left until it wakes (vanilla shows no marker on one: NavObject.IsValidEntity).
    ///  - The host marks a body with the synced cvar sc_recon (the community's id + 1; a body already marked for another
    ///    community keeps that mark). The flyover passes over first (FlyoverSeconds): the first scan comes then, with its line
    ///    (mil.reconresult.1 or .3 "marked what we saw" / "check your map" when it found any, .2 "nothing new out there" when it
    ///    did not) and its tell. Then a scan a second. The end clears every mark it made (an unloaded body's when it loads again:
    ///    the sweep, each second, clears any sc_recon no flyover holds - a mark saved with a body before a load included).
    ///  - Every machine with a player (LocalTick, as ScFightMarkers): a body marked for this player's community gets the recon
    ///    class on its map object - sc_recon_zombie (the red head), sc_recon_raider (the red enemy dot: an EntityNPC or a bandit)
    ///    or sc_recon_animal (the red animal track) - first in its list, and its icon on screen (the classes' onscreen_settings,
    ///    Config/nav_objects.xml: a body's own map object is set up for its own classes, so the icon is turned on here and off
    ///    again when no class of it shows one). The host shows only the marks a flyover of its community holds (a stale one is
    ///    never shown there; a client's goes at the host's next sweep, a second at most). A body with no map object of its own
    ///    (an enemy survivor) that this community's fight already marks (ScFightMarkers' sc_fight: a standalone object) gets no
    ///    recon class: one dot, never two (the review's L2, narrowed by the delta review's M1 - a zombie or a raider shares its
    ///    own object, so it keeps recon's on-screen marker). The icon counts as on only once it is really in the on-screen list
    ///    (none while the world's on-screen markers are off: tried again each second).
    /// The flyovers are this session's only (a load ends one; the clock is saved). Main thread.
    /// </summary>
    public static class ScMilRecon
    {
        /// <summary>The synced cvar on a marked body: its community's id + 1 (0 or none: not marked).</summary>
        public const string Cvar = "sc_recon";
        public const string ZombieClass = "sc_recon_zombie", RaiderClass = "sc_recon_raider", AnimalClass = "sc_recon_animal";
        /// <summary>The request clock's kind (ScMilState.Clocks, milclock=).</summary>
        public const string Kind = "rcn";
        /// <summary>The flyover passes over this long (seconds of play) before its first scan and line.</summary>
        public const float FlyoverSeconds = 15f;
        // the review's NIT 1: the sweep each second, so a mark saved with a body before a load is gone a second after it loads
        private const float ScanSeconds = 1f, SweepSeconds = 1f;

        private static readonly FastTags<TagGroup.Global> ZombieTag = FastTags<TagGroup.Global>.Parse("zombie");
        private static readonly FastTags<TagGroup.Global> HostileTag = FastTags<TagGroup.Global>.Parse("hostile");
        private static readonly FastTags<TagGroup.Global> AnimalTag = FastTags<TagGroup.Global>.Parse("animal");

        /// <summary>One community's flyover (this session only).</summary>
        private sealed class Window
        {
            public int CallerEid = -1;
            public string Pid = "", CallerName = "";
            public float Until, FirstScanAt, NextScan;
            public bool FirstDone, Forced;
            public int Found;
            public readonly HashSet<int> Marked = new HashSet<int>();
        }

        private static readonly Dictionary<int, Window> windows = new Dictionary<int, Window>();
        private static float nextSweep;
        private static int called, markedCount, swept;

        // ---- every machine: the markers shown here ----
        private sealed class Shown
        {
            public EntityAlive Z;
            public NavObject Host;
            public NavObjectClass Class;
            /// <summary>We turned the object's hasOnScreen on (Hide turns it off again).</summary>
            public bool IconOn;
            /// <summary>The icon is really in the on-screen list (the review's NIT 2: RegisterIcon does nothing while ShowIcons is off).</summary>
            public bool IconListed;
        }

        private static readonly Dictionary<int, Shown> shown = new Dictionary<int, Shown>();
        private static readonly HashSet<int> seen = new HashSet<int>();
        private static readonly List<int> gone = new List<int>();

        /// <summary>Per world (ModApi): no flyover, nothing shown, the counters start over.</summary>
        public static void Reset()
        {
            windows.Clear();
            shown.Clear();
            seen.Clear();
            gone.Clear();
            nextSweep = 0f;
            called = markedCount = swept = 0;
        }

        private static string L(string key) { return Localization.Get(key); }

        /// <summary>Seconds as "7:05".</summary>
        internal static string ClockText(float seconds)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return (s / 60).ToString(CultureInfo.InvariantCulture) + ":" + (s % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>A flyover of the scope's community is on, and its seconds left.</summary>
        public static bool Active(out float left)
        {
            left = 0f;
            Window win;
            if (!ScRegistry.Loaded || !windows.TryGetValue(ScRegistry.CurrentId, out win)) return false;
            left = win.Until - Time.time;
            return left > 0f;
        }

        // ------------------------------------------------------------------ the request (the server) ----

        /// <summary>The flyover's Influence now (0: free - Influence or InfluenceRadio off).</summary>
        public static int Cost()
        {
            if (!ScInfluence.On || !ScConfig.InfluenceRadio) return 0;
            return Math.Max(0, ScConfig.MilitaryCostRecon);
        }

        /// <summary>Why the scope's community cannot call a flyover now (null: it can; Influence not asked), and GRANITE's spoken refusal.</summary>
        public static string WhyNot(out string refusal)
        {
            refusal = null;
            if (!ScCommunity.IsHost) return L("scHostOnly");
            if (!ScRegistry.Loaded) return L("scActionNotReady");
            if (!ScConfig.Military) return L("scMilOff");
            if (!ScMilIntro.Contacted()) return L("scMiliNoContact");
            int need = Math.Max(1, ScConfig.MilitaryLevelRecon);
            if (ScMilitary.Level() < need)
            {
                refusal = ScMilVoice.RefuseBand;
                return string.Format(L("scMilNeedLevel"), ScMilitary.LevelLine(need), ScMilitary.LevelStart(need));
            }
            int fh = ScMilitary.FrozenHours();
            if (fh > 0) { refusal = ScMilVoice.RefuseClosed; return ScMilitary.FrozenText(fh); }
            float left;
            if (Active(out left)) return string.Format(L("scMilReconBusy"), ClockText(left));
            ulong t = ScMilitary.Clock(ScRegistry.Community, Kind);
            if (ScMilitary.Now() < t) { refusal = ScMilVoice.RefuseWait; return string.Format(L("scMilReconWait"), ScMilitary.HoursUntil(t)); }
            return null;
        }

        /// <summary>radio.mil.recon's act (ScActionsMilitary, after the radio's checks): WhyNot, the Influence, the charge, the clock, the flyover.</summary>
        public static void Request(EntityPlayer sender, ScActionReply reply)
        {
            string refusal;
            string no = WhyNot(out refusal);
            if (no != null)
            {
                reply.Fail(no);
                if (refusal != null) ScMilVoice.ToCaller(sender, refusal);
                return;
            }
            int cost = Cost(), have, shortfall, charged;
            string pid = ScPlayers.IdOf(sender);
            if (!ScInfluenceSpend.CanPay(sender, cost, out have, out shortfall))
            {
                ScLog.Out("influence: " + ScInfluence.Who(pid) + " cannot pay " + cost + " for GRANITE's recon flyover - holds " + have + ", " + shortfall + " short: refused");
                reply.Fail(ScInfluenceSpend.ShortText(ScInfluenceSpend.KeyRadioShort, cost, shortfall, L("scMilWhatRecon")));
                ScMilVoice.ToCaller(sender, ScMilVoice.RefuseInfluence);
                return;
            }
            if (!ScInfluenceSpend.Charge(sender, cost, "GRANITE's recon flyover", out charged, out shortfall))
            {
                ScLog.Warn("influence: GRANITE's recon flyover was called but " + ScInfluence.Who(pid) + " could not be charged " + cost + " (" + shortfall + " short) - free this time");
                charged = 0;
            }
            Community c = ScRegistry.Community;
            int days = Math.Max(1, ScConfig.MilitaryClockRecon);
            c.Mil.Clocks[Kind] = ScMilitary.Now() + (ulong)days * 24000UL;
            Start(sender, false);
            string who = sender.PlayerDisplayName ?? "";
            ScOutposts.NoteLedger(string.Format(L("scMilLedgerDrop"), L("scMilWhatRecon"), charged, who));
            int r = Math.Max(1, ScConfig.MilitaryReconRadius), min = Math.Max(1, ScConfig.MilitaryReconMinutes);
            string tell = charged > 0 ? "scMilReconCalled" : "scMilReconCalledFree";
            ScCommunity.TellKey(sender, tell, "", r, min, charged);
            ScMilVoice.ToCaller(sender, ScMilVoice.Recon);
            ScLog.Out("military: " + who + " called GRANITE's recon flyover (" + ScRegistry.Current.Label + ", level " + ScMilitary.Level() + ") for " + charged
                      + " Influence - " + r + " m round them for " + min + " min; the recon clock now " + days + " day(s)");
            ScRegistry.SaveAtomic();
            reply.Done(string.Format(L(tell), r, min, charged));
        }

        /// <summary>The scope's community's flyover starts now, round this player (forced: the console's - no clock, no line).</summary>
        private static void Start(EntityPlayer caller, bool forced)
        {
            float now = Time.time;
            windows[ScRegistry.CurrentId] = new Window
            {
                CallerEid = caller.entityId,
                Pid = ScPlayers.IdOf(caller),
                CallerName = caller.PlayerDisplayName ?? "",
                Until = now + Math.Max(1, ScConfig.MilitaryReconMinutes) * 60f,
                FirstScanAt = now + FlyoverSeconds,
                Forced = forced
            };
            called++;
        }

        // ------------------------------------------------------------------ the flyover (the server, each community's pass) ----

        /// <summary>Once a second (ScTicker), each community online in its scope: the flyover's scans, its first line, its end; the sweep.</summary>
        public static void Tick(World w, EntityPlayer player)
        {
            try
            {
                if (!ScCommunity.IsHost || w == null || !ScRegistry.Loaded) return;
                float now = Time.time;
                if (now >= nextSweep) { nextSweep = now + SweepSeconds; Sweep(w); }
                int cid = ScRegistry.CurrentId;
                Window win;
                if (!windows.TryGetValue(cid, out win)) return;
                if (!ScConfig.Military) { End(w, cid, win, "GRANITE is off (Military false)", false); return; }
                if (now >= win.Until) { End(w, cid, win, "its " + Math.Max(1, ScConfig.MilitaryReconMinutes) + " minutes are up", true); return; }
                if (now < win.FirstScanAt || now < win.NextScan) return;
                win.NextScan = now + ScanSeconds;
                EntityPlayer caller = ScMilDrops.CallerOf(win.CallerEid, win.Pid);
                if (caller == null || caller.IsDead()) return;           // the circle waits for its caller
                int found = Scan(w, cid, win, caller);
                if (win.FirstDone) return;
                win.FirstDone = true;
                win.Found = found;
                int r = Math.Max(1, ScConfig.MilitaryReconRadius);
                if (found > 0) ScCommunity.TellKey(caller, "scMilReconMarked", "", found, r);
                else ScCommunity.TellKey(caller, "scMilReconNone", "", r, Mathf.Max(1, Mathf.CeilToInt((win.Until - now) / 60f)));
                // mil.reconresult: .1 "marked what we saw" and .3 "check your map" when it found any, .2 "nothing new out there" when not
                if (!win.Forced) ScMilVoice.ToCaller(caller, ScMilVoice.ReconResult, found > 0 ? new[] { 1, 3 } : new[] { 2 });
                ScLog.Out("military: GRANITE's flyover over " + caller.PlayerDisplayName + " (" + ScRegistry.Current.Label + ") marked " + found + " hostile(s) within " + r + " m");
            }
            catch (Exception e)
            {
                ScLog.Once("mil-recon-tick", e);
            }
        }

        /// <summary>Every hostile within the radius of the caller marked for the community; how many there are (marked by any community).</summary>
        private static int Scan(World w, int cid, Window win, EntityPlayer caller)
        {
            float r = Math.Max(1, ScConfig.MilitaryReconRadius);
            float r2 = r * r;
            float want = cid + 1;
            int found = 0;
            Vector3 at = caller.position;
            List<Entity> all = w.Entities.list;
            for (int i = 0; i < all.Count; i++)
            {
                EntityAlive a = all[i] as EntityAlive;
                if (a == null || a.Buffs == null || a.IsDead() || (a.position - at).sqrMagnitude > r2) continue;
                // a sleeper that has not woken: no marker shows on it (NavObject.IsValidEntity) and the flyover can't see
                // into buildings - marked once it wakes (the next scan)
                if (a.IsSleeperPassive) continue;
                if (!Hostile(a, cid, caller)) continue;
                found++;
                float v = a.Buffs.GetCustomVar(Cvar);
                if (v == want) { win.Marked.Add(a.entityId); continue; }
                if (v > 0f && windows.ContainsKey(Mathf.RoundToInt(v) - 1)) continue;   // another community's flyover marked it first
                ScCommunity.SetSynced(a, Cvar, want);
                if (win.Marked.Add(a.entityId)) markedCount++;
            }
            return found;
        }

        /// <summary>
        /// Hostile to the caller's community, by SC's rules (the class summary). Never a player, a vehicle, a dead body, a community
        /// member, a hired companion, GRANITE's own soldiers or SCore's inert bodies.
        /// </summary>
        internal static bool Hostile(EntityAlive a, int cid, EntityPlayer caller)
        {
            if (a == null || a is EntityPlayer || a.IsDead()) return false;
            try
            {
                if (global::Harmony.ZombieFeatures.InertEntity.IsInert(a)) return false;
            }
            catch (Exception e) { ScLog.Once("mil-recon-inert", e); }
            if (ScNpc.IsFramework(a))
            {
                // round MIL6: a patrol the caller's community turned on it (their own doing) is hostile like any band is
                if (ScMilitary.IsPatrolBody(a)) return ScTrust.IsHostileTo(a, caller);
                if (ScMilitary.IsGraniteBody(a) || ScXnpc.IsCommunity(a) || ScCommunity.HiredBy(a) > 0) return false;
                if (ScXnpc.IsRaider(a)) return true;
                if (ScEnclavePeople.HostileNowFor(a, cid) || ScTrust.IsHostileTo(a, caller)) return true;
                if (ScEnclavePeople.IsEnclaveNpc(a) || ScBands.IsBandNpc(a) || ScTrust.IsTrader(a)) return false;
                return EntityTargetingUtilities.IsEnemy(a, caller);
            }
            return HostileCreature(a);
        }

        /// <summary>Hostile to anybody, for a body that is no framework NPC: the game's own bandits, zombies, hostile animals (round MIL6: the patrols ask it too).</summary>
        internal static bool HostileCreature(EntityAlive a)
        {
            if (a is EntityBandit) return true;                                  // the game's own bandits
            if (a is EntityZombie || a.HasAnyTags(ZombieTag) || a.HasAnyTags(HostileTag)) return true;
            return a is EntityEnemy && !a.HasAnyTags(AnimalTag);
        }

        /// <summary>A flyover over: every mark it made off (an unloaded body's at the sweep, when it loads); told to the community (told).</summary>
        private static void End(World w, int cid, Window win, string why, bool told)
        {
            windows.Remove(cid);
            float want = cid + 1;
            int cleared = 0;
            foreach (int id in win.Marked)
            {
                EntityAlive a = w != null ? w.GetEntity(id) as EntityAlive : null;
                if (a == null || a.Buffs == null || a.Buffs.GetCustomVar(Cvar) != want) continue;
                ScCommunity.ClearSynced(a, Cvar);
                cleared++;
            }
            if (told && !win.Forced) ScPlayers.TellCommunityKey("scMilReconOver", "");
            ScLog.Out("military: GRANITE's flyover for community " + cid + " is over - " + why + "; " + win.Marked.Count + " marked in all, " + cleared + " cleared now");
        }

        /// <summary>A mark no flyover holds (a load, a flyover ended while the body was unloaded) comes off.</summary>
        private static void Sweep(World w)
        {
            List<Entity> all = w.Entities.list;
            for (int i = 0; i < all.Count; i++)
            {
                EntityAlive a = all[i] as EntityAlive;
                if (a == null || a.Buffs == null) continue;
                float v = a.Buffs.GetCustomVar(Cvar);
                if (v <= 0f) continue;
                Window win;
                if (windows.TryGetValue(Mathf.RoundToInt(v) - 1, out win) && win.Marked.Contains(a.entityId)) continue;
                ScCommunity.ClearSynced(a, Cvar);
                swept++;
            }
        }

        // ------------------------------------------------------------------ the radio's line ----

        /// <summary>
        /// The Support section's recon line for this player (the server's words; a client gets it in the view): the flyover on (whose,
        /// the time left), else why it cannot be called (ready false), else what it does and costs. ready: Request can be pressed.
        /// </summary>
        public static string Line(EntityPlayer p, out bool ready)
        {
            ready = false;
            string label = L("scMilSupportRecon");
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) return "";
            Window win;
            if (windows.TryGetValue(ScRegistry.CurrentId, out win) && win.Until > Time.time)
            {
                string who = win.CallerName.Length > 0 ? win.CallerName : "?";
                return string.Format(L("scMilReconActive"), who, ClockText(win.Until - Time.time));
            }
            string refusal;
            string why = WhyNot(out refusal);
            if (why != null) return string.Format(L("scMilSupportWhy"), label, why);
            ready = true;
            int cost = Cost();
            return string.Format(L("scMilReconOffer"), cost > 0 ? string.Format(L("scMilCost"), cost) : L("scMilCostFree"),
                                 Math.Max(1, ScConfig.MilitaryReconRadius), Math.Max(1, ScConfig.MilitaryReconMinutes));
        }

        // ------------------------------------------------------------------ every machine with a player ----

        /// <summary>Once a second (ScTicker), on every machine: the recon markers squared with the marked bodies of this player's community.</summary>
        public static void LocalTick()
        {
            try
            {
                EntityPlayerLocal lp = ScCommunity.LocalPlayer;
                World w = ScCommunity.World;
                NavObjectManager nav = NavObjectManager.Instance;
                NavObjectClass zc = NavObjectClass.GetNavObjectClass(ZombieClass);
                NavObjectClass rc = NavObjectClass.GetNavObjectClass(RaiderClass);
                NavObjectClass ac = NavObjectClass.GetNavObjectClass(AnimalClass);
                if (zc == null && w != null) ScLog.Once("recon-no-class", "the nav class " + ZombieClass + " is missing - Config/nav_objects.xml did not apply (no recon markers; round MIL4)");
                int cid = lp != null && w != null && nav != null && zc != null ? ScFightMarkers.LocalCommunity(lp) : -1;
                seen.Clear();
                if (cid >= 0)
                {
                    float want = cid + 1;
                    // the review's NIT 1: the host knows its flyovers - a mark none holds (saved with a body before a load) is not shown
                    Window win = null;
                    bool host = ScCommunity.IsHost;
                    if (host) windows.TryGetValue(cid, out win);
                    List<Entity> list = w.Entities.list;
                    for (int i = 0; (!host || win != null) && i < list.Count; i++)
                    {
                        EntityAlive z = list[i] as EntityAlive;
                        if (z == null || z is EntityPlayer || z.Buffs == null || z.IsDead()) continue;
                        if (z.Buffs.GetCustomVar(Cvar) != want) continue;
                        if (host && !win.Marked.Contains(z.entityId)) continue;
                        // the review's L2, narrowed by the delta review's M1: only a body with no map object of its own (an enemy
                        // survivor: its fight marker is a standalone object, and a second would be a second dot); a zombie or a raider
                        // shares its own object with the fight's class, so recon's on-screen marker still adds to it
                        if (z.NavObject == null && z.Buffs.GetCustomVar(ScFightMarkers.Cvar) == want) continue;
                        seen.Add(z.entityId);
                        Shown s;
                        if (!shown.TryGetValue(z.entityId, out s)) shown[z.entityId] = s = new Shown();
                        Show(nav, ClassFor(z, zc, rc, ac), z, s, lp);
                    }
                }
                if (shown.Count == seen.Count) return;
                gone.Clear();
                foreach (var kv in shown) if (!seen.Contains(kv.Key)) gone.Add(kv.Key);
                for (int i = 0; i < gone.Count; i++)
                {
                    Hide(nav, shown[gone[i]]);
                    shown.Remove(gone[i]);
                }
                gone.Clear();
            }
            catch (Exception e)
            {
                ScLog.Once("recon-localtick", e);
            }
        }

        /// <summary>The body's recon class: a raider's dot (an EntityNPC or a bandit), a hostile animal's track, else the zombie head.</summary>
        private static NavObjectClass ClassFor(EntityAlive z, NavObjectClass zc, NavObjectClass rc, NavObjectClass ac)
        {
            if ((z is EntityNPC || z is EntityBandit) && rc != null) return rc;
            if (ac != null && !(z is EntityZombie) && !z.HasAnyTags(ZombieTag) && (z is EntityAnimal || z.HasAnyTags(AnimalTag))) return ac;
            return zc;
        }

        /// <summary>The class on the body's map object (its own, or a new one), first in the list, and its icon on screen.</summary>
        private static void Show(NavObjectManager nav, NavObjectClass nc, EntityAlive z, Shown s, EntityPlayerLocal lp)
        {
            NavObject host = s.Host;
            if (host != null && ReferenceEquals(s.Z, z) && ReferenceEquals(s.Class, nc) && ReferenceEquals(host.TrackedEntity, z)
                && nav.NavObjectList.Contains(host) && host.NavObjectClassList.Contains(nc))
            {
                if (Front(host, nc)) host.HandleActiveNavClass(lp);              // a fight marker added since went first: ours is first again
                if (!s.IconListed) IconOn(host, s);                                // the review's NIT 2: not on screen yet - tried again
                return;
            }
            if (host != null && !ReferenceEquals(s.Class, nc)) Hide(nav, s);       // the kind changed: the old class off first
            s.Host = null;
            s.Z = z;
            s.Class = nc;
            s.IconOn = s.IconListed = false;
            host = z.NavObject != null && nav.NavObjectList.Contains(z.NavObject) ? z.NavObject : nav.RegisterNavObject(nc.NavObjectClassName, z);
            if (host == null) return;
            host.AddNavObjectClass(nc);
            Front(host, nc);
            host.HandleActiveNavClass(lp);
            s.Host = host;
            IconOn(host, s);
        }

        /// <summary>Our class first in the object's list (true when it had to move).</summary>
        private static bool Front(NavObject host, NavObjectClass nc)
        {
            List<NavObjectClass> l = host.NavObjectClassList;
            if (l.Count == 0 || ReferenceEquals(l[0], nc)) return false;
            l.Remove(nc);
            l.Insert(0, nc);
            return true;
        }

        /// <summary>
        /// The object's icon on screen (its own classes may have none: the flag is set at its setup only). s.IconOn: we turned the
        /// flag on (Hide undoes it); s.IconListed: the icon is really in the list - not while there is no HUD yet or the world's
        /// on-screen markers are off (XUiC_OnScreenIcons.ShowIcons: RegisterIcon then does nothing), so Show tries again each second.
        /// </summary>
        private static void IconOn(NavObject host, Shown s)
        {
            XUiC_OnScreenIcons icons = Icons();
            if (icons == null || !XUiC_OnScreenIcons.ShowIcons) return;
            if (!host.hasOnScreen)
            {
                host.hasOnScreen = true;
                s.IconOn = true;
            }
            icons.RegisterIcon(host);                                              // nothing when it is registered already
            List<XUiC_OnScreenIcons.OnScreenIcon> l = icons.screenIconList;
            for (int i = 0; i < l.Count; i++)
                if (l[i] != null && ReferenceEquals(l[i].NavObject, host)) { s.IconListed = true; return; }
        }

        /// <summary>The class off the body's map object - only one that still follows that body; its icon off when nothing else shows one.</summary>
        private static void Hide(NavObjectManager nav, Shown s)
        {
            NavObject host = s.Host;
            EntityAlive z = s.Z;
            NavObjectClass nc = s.Class;
            bool iconOn = s.IconOn;
            s.Host = null;
            s.Z = null;
            s.Class = null;
            s.IconOn = s.IconListed = false;
            if (host == null || (object)z == null || nav == null || nc == null) return;
            if (!nav.NavObjectList.Contains(host) || !ReferenceEquals(host.TrackedEntity, z)) return;
            bool emptied = ReferenceEquals(z.NavObject, host) ? RemoveOwn(z, nc) : host.RemoveNavObjectClass(nc);
            if (emptied || !iconOn) return;                                        // unregistered: the game took the icon off with it
            foreach (NavObjectClass other in host.NavObjectClassList)
                if (other != null && (other.OnScreenSettings != null || other.InactiveOnScreenSettings != null)) return;
            XUiC_OnScreenIcons icons = Icons();
            if (icons != null) icons.UnRegisterIcon(host);
            host.hasOnScreen = false;
        }

        /// <summary>The class off a body's own object (as vanilla's Entity.RemoveNavObject); true when that emptied and unregistered it.</summary>
        private static bool RemoveOwn(EntityAlive z, NavObjectClass nc)
        {
            NavObject own = z.NavObject;
            z.RemoveNavObject(nc.NavObjectClassName);
            return own != null && z.NavObject == null;
        }

        private static XUiC_OnScreenIcons Icons()
        {
            LocalPlayerUI ui = LocalPlayerUI.GetUIForPrimaryPlayer();
            return ui != null && ui.xui != null ? ui.xui.OnScreenIconsWindow : null;
        }

        // ------------------------------------------------------------------ the console ----

        /// <summary>
        /// sc mil recon [start | stop | status]: start - a flyover round me now, free, no clock, no line (any level); stop - the
        /// console community's flyover ends now; status (default) - the flyover, its marks, the clock, the markers shown here.
        /// </summary>
        public static void ConsoleCmd(List<string> p, Action<string> output, EntityPlayer me)
        {
            string a = p.Count > 2 ? p[2].ToLowerInvariant() : "status";
            int cid = ScRegistry.CurrentId;
            Window win;
            windows.TryGetValue(cid, out win);
            switch (a)
            {
                case "start":
                    if (me == null) { output("[SC] sc mil recon start needs a player in the world (the circle is round you)"); return; }
                    if (win != null) End(ScCommunity.World, cid, win, "sc mil recon start", false);
                    Start(me, true);
                    output("[SC] a flyover round you for " + Math.Max(1, ScConfig.MilitaryReconMinutes) + " min (" + Math.Max(1, ScConfig.MilitaryReconRadius)
                           + " m), forced: free, no clock, no line; the first scan in " + Mathf.RoundToInt(FlyoverSeconds) + " s");
                    return;
                case "stop":
                    if (win == null) { output("[SC] no flyover for " + ScRegistry.Current.Label); return; }
                    End(ScCommunity.World, cid, win, "sc mil recon stop", false);
                    output("[SC] the flyover is over, its marks cleared");
                    return;
                case "status":
                    foreach (string line in StatusLines()) output("[SC] " + line);
                    return;
                default:
                    output("[SC] usage: sc mil recon [start | stop | status]");
                    return;
            }
        }

        /// <summary>sc mil recon status, sc mil: the scope's flyover, the clock, the counters.</summary>
        internal static List<string> StatusLines()
        {
            var o = new List<string>();
            Window win;
            if (ScRegistry.Loaded && windows.TryGetValue(ScRegistry.CurrentId, out win))
                o.Add("recon: a flyover round " + (win.CallerName.Length > 0 ? win.CallerName : "?") + (win.Forced ? " (forced)" : "") + ", " + ClockText(win.Until - Time.time)
                      + " left, " + (win.FirstDone ? win.Found + " found at the first scan" : "the first scan in " + Mathf.Max(0, Mathf.CeilToInt(win.FirstScanAt - Time.time)) + " s")
                      + ", " + win.Marked.Count + " marked");
            else o.Add("recon: no flyover");
            o.Add("recon counters: " + called + " called, " + markedCount + " marked, " + swept + " stale marks swept (host); " + shown.Count + " shown here; "
                  + windows.Count + " flyover(s) in the world");
            return o;
        }
    }
}
