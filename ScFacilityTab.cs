using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>One fact on the right-hand panel: a caption and a value (its color numeric RGBA).</summary>
    public sealed class FacilityFact
    {
        public string Label = "", Value = "", Color = ScFacilityTab.Body;
    }

    /// <summary>
    /// One action button of a facility. Either it acts at once (Run), or it first picks a resident: the window shows the
    /// residents with PickHint and runs Pick on the one picked (Call to work, Assign guard). message: the outcome line.
    /// </summary>
    public sealed class FacilityAction
    {
        // round MP2: the acting player is any player - Run and Pick run on the server with the one who pressed (facility.do)
        public delegate bool RunFn(EntityPlayer player, out string message);
        public delegate bool PickFn(Member m, EntityPlayer player, out string message);

        public string Label = "";
        /// <summary>
        /// Round MP2: the action's stable id - its label's localization key. facility.do matches the button a client pressed by
        /// its slot and this, the same in every language (a client's Label is in its own). Empty: the Label is matched (MatchKey).
        /// </summary>
        public string Id = "";
        /// <summary>Lit (it can act now); a dim button still says why not when pressed. On a client only a hint: the server judges.</summary>
        public bool Ready;
        public bool Danger;
        public RunFn Run;
        public PickFn Pick;
        public string PickHint = "";
        /// <summary>Why it can't act now, as a finished line (null: it can) - asked before a pick opens (the Fable review's finding 6).</summary>
        public Func<string> WhyNot;
        /// <summary>Round MP2: who may use it in Shared mode (rationing: Owner) - facility.do checks it on the server.</summary>
        public ScActionAccess Access = ScActionAccess.Community;
        /// <summary>
        /// Round MP2 (review core/window M1): for a pick whose Pick does one of two things by the member's state (Call to work:
        /// 1 call, 0 end her shift), that state on this machine. The client sends it with the pick and facility.do refuses one
        /// that changed since (scActionChanged) instead of doing the opposite. Null: no check.
        /// </summary>
        public Func<Member, int> PickState;
        /// <summary>
        /// Round AS1: a pick with a second step - after the member, what she does (the Gym's Assign: Fighting, Cardio or Both). The
        /// choices for her on this machine (one or none: no second step); the window shows them in the action buttons' places and
        /// facility.do sends the one picked to PickWith (instead of Pick). Null: no second step.
        /// </summary>
        public Func<Member, List<FacilityChoice>> Choices;
        public delegate bool PickWithFn(Member m, string choice, EntityPlayer player, out string message);
        /// <summary>Round AS1: Pick with the choice picked ("" when none was shown); used in place of Pick when set.</summary>
        public PickWithFn PickWith;

        /// <summary>
        /// Round FB1: what it costs the presser in Influence (ScFacilityCosts.Apply: 0 free - Repair, Influence off) and the price
        /// id it pays (FacilityActionInfluence; null: free). facility.do charges it once the action succeeded.
        /// </summary>
        public int Price;
        public string PriceId;
        /// <summary>
        /// Round FB1 fix F1 (review M2 + L4): for a pick with a PickState, why it cannot START anything now (a finished line;
        /// null: it can) - its price the presser cannot pay (ScFacilityCosts.Apply), its room stopped (ScUpkeep.ApplyRoom). A
        /// pick that stops someone (PickState 0) is free and never asks it: the list still opens, and facility.do asks it for a
        /// start only.
        /// </summary>
        public Func<string> StartWhyNot;
        /// <summary>
        /// Round FB3: an action this machine presses itself, in place of facility.do (the Farm's Boost Yields: the fertilizer
        /// out of this player's own bag and toolbelt, then its own op, farm.boost - facility.do carries no items). Called
        /// with this machine's player once WhyNot passed; done gets the outcome (a refusal here, or the server's reply). Its
        /// Run and Pick stay null, so a facility.do for it is refused (scActionChanged). Null: facility.do, as before.
        /// </summary>
        public Action<EntityPlayerLocal, Action<ScActionReply>> Press;

        /// <summary>Round MP2: what facility.do matches the action by (Id, else the Label).</summary>
        public string MatchKey { get { return !string.IsNullOrEmpty(Id) ? Id : Label ?? ""; } }
    }

    /// <summary>Round AS1: one choice of a pick's second step - its stable id (sent with facility.do) and its label (this machine's language).</summary>
    public sealed class FacilityChoice
    {
        public string Id = "", Label = "";
    }

    /// <summary>One row of the Facilities tab and what its right-hand panel shows.</summary>
    public sealed class FacilityEntry
    {
        /// <summary>Stable id for the selection: the facility's id, or "site@x,y,z" for one well or dew collector.</summary>
        public string Key = "";
        public string Name = "", Icon = "ui_game_symbol_workbench", Status = "", StatusColor = ScFacilityTab.Body, Sub = "", About = "";
        /// <summary>Round FB1 fix F1 (review N1): Name's localization key when the row's id does not give it (a well's block
        /// name), for the Influence history ("Facility: Upgrade (Water Well)"); "" the id's own
        /// (ScFacilityCosts.FacKeyOf).</summary>
        public string NameKey = "";
        public readonly List<FacilityFact> Facts = new List<FacilityFact>();
        public readonly List<FacilityAction> Actions = new List<FacilityAction>();

        public FacilityEntry Fact(string labelKey, string value, string color = null)
        {
            Facts.Add(new FacilityFact { Label = Localization.Get(labelKey), Value = value ?? "", Color = color ?? ScFacilityTab.Body });
            return this;
        }
    }

    /// <summary>
    /// Adds a facility's entries (none, one, or one per block) to the tab's list. Round MP2: viewer is the player the list is
    /// built for - this machine's own for the window, the player who pressed for the server's check (facility.do); may be null.
    /// </summary>
    public delegate void FacilityProvider(List<FacilityEntry> into, EntityPlayer viewer);

    /// <summary>
    /// The community window's Facilities tab (round m1f, 2026-11-17; ROADMAP.md section 3 item 4, the user's decisions of the
    /// day): it replaces the Activities tab. The list on the left, the selected facility's detail and actions on the right, the
    /// pattern of Members and Outposts. Activities are actions of the facility that hosts them (ScActivities.All's fifth
    /// column): the feast and rationing are the campfire's; round FA1: the round of drinks is the Lounge's.
    ///
    /// All is the registry, in list order - like ScActivities.All, a table: each row a facility id and the provider that adds
    /// its entries. Later features add theirs here, or with Register from their own file (Kitchen, Infirmary, Latrine, Lounge,
    /// Gym, Range, Wall). The entries are built from saved state only (the scan's per-chunk sites, the registry), so the tab
    /// reads the same from anywhere; an action that needs the block (a well's upgrade) says so when its part of the base is not
    /// loaded.
    ///
    /// Defense (FT2, the D5 window section): the defense rating, the noise and the attention, the last attack, and Lights out
    /// (ScLightsOut). Round MP2: every player acts - a client builds its tab from its copy of the registry with its own player
    /// (Build(viewer)), and its buttons ask the server (facility.do, ScActionsWindow), which rebuilds the entry for that player,
    /// re-checks it and runs it there. A client's Ready colors are a hint.
    /// </summary>
    public static partial class ScFacilityTab
    {
        public const string Defense = "defense", Beds = "beds", Water = "water", Workshop = "workshop", Campfire = "campfire",
                            Radio = "radio", Watch = "watch", Tower = "tower", Sites = "sites", Farm = "farm",
                            Latrine = ScFacilityKinds.Latrine, Lounge = ScFacilityKinds.Lounge,      // round FA1 (ScFacilityTabRows.cs)
                            Kitchen = ScKitchen.Id,            // round KS1: the Campfire row became the Kitchen (ScFacilityTabKitchen.cs)
                            Recreation = ScRecreation.Id;      // round LG1: game night, the pool tournament, card night (ScFacilityTabRecreation.cs)
        public const string Body = "226,220,208,255", Dim = "190,182,166,255", Off = "140,134,124,255", Good = "142,208,108,255",
                            Warn = "220,170,70,255", Bad = "226,108,86,255";

        /// <summary>The registry: the tab's rows in order (the water sources one by one at the end, as there can be many).</summary>
        public static readonly List<KeyValuePair<string, FacilityProvider>> All = new List<KeyValuePair<string, FacilityProvider>>
        {
            new KeyValuePair<string, FacilityProvider>(Defense, AddDefense),
            // round RA1 (ScBaseAreas.cs)
            new KeyValuePair<string, FacilityProvider>(ScBaseAreas.RowRoam, ScBaseAreas.AddRoamRow),
            new KeyValuePair<string, FacilityProvider>(ScBaseAreas.RowSafe, ScBaseAreas.AddSafeRow),   // round SA1
            new KeyValuePair<string, FacilityProvider>(Beds, AddBeds),
            new KeyValuePair<string, FacilityProvider>(Water, AddWater),
            new KeyValuePair<string, FacilityProvider>(Farm, AddFarm),            // round fd2
            new KeyValuePair<string, FacilityProvider>(Workshop, AddWorkshop),
            new KeyValuePair<string, FacilityProvider>(Kitchen, AddKitchen),      // round KS1: was the Campfire row (ScFacilityTabKitchen.cs)
            new KeyValuePair<string, FacilityProvider>(Infirmary, AddInfirmary),  // round FA2a (ScFacilityTabInfirmary.cs)
            new KeyValuePair<string, FacilityProvider>(Latrine, AddLatrine),      // round FA1 (ScFacilityTabRows.cs)
            new KeyValuePair<string, FacilityProvider>(Lounge, AddLounge),
            new KeyValuePair<string, FacilityProvider>(Recreation, AddRecreation),   // round LG1 (ScFacilityTabRecreation.cs)
            new KeyValuePair<string, FacilityProvider>(Gym, AddGym),              // round FA3a (ScFacilityTabTraining.cs)
            new KeyValuePair<string, FacilityProvider>(Range, AddRange),
            new KeyValuePair<string, FacilityProvider>(Radio, AddRadio),
            new KeyValuePair<string, FacilityProvider>(Watch, AddWatch),
            new KeyValuePair<string, FacilityProvider>(Tower, AddTower),
            new KeyValuePair<string, FacilityProvider>(Sites, AddWaterSites),
        };

        /// <summary>A later feature's facility, before the given id (null or unknown: before the water sources). Replaces one with the same id.</summary>
        public static void Register(string id, FacilityProvider provider, string before = null)
        {
            if (string.IsNullOrEmpty(id) || provider == null) return;
            All.RemoveAll(kv => kv.Key == id);
            int at = All.FindIndex(kv => kv.Key == (before ?? Sites));
            if (at < 0) at = All.FindIndex(kv => kv.Key == Sites);
            if (at < 0) at = All.Count;
            All.Insert(at, new KeyValuePair<string, FacilityProvider>(id, provider));
        }

        public static void Reset() { }

        /// <summary>Every entry for the server's anchor player (the host's own player whenever there is one): sc facility tab.</summary>
        public static List<FacilityEntry> Build()
        {
            return Build(ScPlayers.Anchor());      // round MP2: was LocalPlayer - the same player on a host and in single player
        }

        /// <summary>
        /// Every entry, in the registry's order, as viewer sees it (round MP2: the window's own player, or the player whose
        /// facility.do the server checks). Never throws (a provider that does is logged once and skipped).
        /// </summary>
        public static List<FacilityEntry> Build(EntityPlayer viewer)
        {
            var list = new List<FacilityEntry>();
            if (!ScRegistry.Ready) return list;        // round MP1: a client builds its tab from the server's copy (ScMirror)
            ScUpkeep.PruneOnServer();                  // round FB1 fix F1 (L3) and F2: no stale water stop shows
            for (int i = 0; i < All.Count; i++)
            {
                try { All[i].Value(list, viewer); }
                catch (Exception e) { ScLog.Once("facility-tab-" + All[i].Key, e); }
            }
            ScUpkeep.Apply(list, viewer);              // round FB1: upkeep on the rooms' rows; a stopped room's Repair
            ScFacilityCosts.Apply(list, viewer);       // round FB1: every action's Influence price (Repair: none)
            return list;
        }

        /// <summary>
        /// Round FB1 fix F1 (review M2 + L4): is there someone this pick would stop (her PickState 0: her shift, her course, her
        /// cleaning, her training)? Such a pick is free and opens even when starting is refused (StartWhyNot). Any machine (a
        /// client asks its copy).
        /// </summary>
        public static bool AnyToStop(FacilityAction a)
        {
            if (a == null || a.Pick == null || a.PickState == null || !ScRegistry.Ready) return false;
            try
            {
                foreach (Member m in ScRegistry.Members.Values) if (m != null && a.PickState(m) == 0) return true;
            }
            catch (Exception e) { ScLog.Once("fb1-any-to-stop", e); }
            return false;
        }

        // ------------------------------------------------------------------ helpers ----

        private static string L(string key) { return Localization.Get(key); }

        private static string Fmt(string key, params object[] args)
        {
            try { return string.Format(Localization.Get(key), args); }
            catch (FormatException) { return Localization.Get(key); }
        }

        private static string N(int v) { return v.ToString(CultureInfo.InvariantCulture); }

        private static string Signed(int v) { return (v > 0 ? "+" : "") + v.ToString(CultureInfo.InvariantCulture); }

        private static string F1(float v) { return v.ToString("0.#", CultureInfo.InvariantCulture); }

        /// <summary>
        /// The refusal an action gives anywhere but on the server. Round MP2: a client's press goes to the server (facility.do), so
        /// this is only the defense in depth (E10): a Run or Pick never acts on a client's copy.
        /// </summary>
        private static bool HostOnly(out string message)
        {
            message = ScCommunity.IsHost && ScRegistry.Loaded ? null : L("scHostOnly");
            return message != null;
        }

        /// <summary>"12 m northeast of home" (the outposts' words).</summary>
        public static string Where(Vector3i p)
        {
            if (!ScZone.HasHome) return "";
            Vector3i h = ScZone.Home;
            float dx = p.x - h.x, dz = p.z - h.z;
            int dist = Mathf.RoundToInt(Mathf.Sqrt(dx * dx + dz * dz));
            if (dist < 2) return L("scUiFacAtHome");
            int sector = Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(dx, dz) * Mathf.Rad2Deg, 360f) / 45f) % 8;
            string[] keys = { "scDirN", "scDirNE", "scDirE", "scDirSE", "scDirS", "scDirSW", "scDirW", "scDirNW" };
            return Fmt("scUiOpDistFmt", dist, L(keys[sector]));
        }

        /// <summary>"04:00" for a world time.</summary>
        public static string TimeOfDay(ulong t)
        {
            return GameUtils.WorldTimeToHours(t).ToString("00", CultureInfo.InvariantCulture) + ":" + GameUtils.WorldTimeToMinutes(t).ToString("00", CultureInfo.InvariantCulture);
        }

        private static string BlockLabel(string name)
        {
            try
            {
                Block b = Block.GetBlockByName(name, true);
                return b != null ? b.GetLocalizedBlockName() : name;
            }
            catch (Exception) { return name; }
        }

        /// <summary>A CampfireBlocks name: exact, or a prefix ending in * (ScSocial's rule).</summary>
        public static bool IsCampfireName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            foreach (string raw in (ScConfig.CampfireBlocks ?? "").Split(','))
            {
                string e = raw.Trim();
                if (e.Length == 0) continue;
                if (e.EndsWith("*", StringComparison.Ordinal))
                {
                    if (name.StartsWith(e.Substring(0, e.Length - 1), StringComparison.OrdinalIgnoreCase)) return true;
                }
                else if (string.Equals(name, e, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>The scan's sites inside the zone (the zone's chunks, loaded or remembered), sorted by name then position.</summary>
        private static List<KeyValuePair<Vector3i, string>> AllSites()
        {
            var all = new List<KeyValuePair<Vector3i, string>>();
            foreach (List<KeyValuePair<Vector3i, string>> l in ScRegistry.Community.ScanSites.Values) all.AddRange(l);
            all.Sort((a, b) =>
            {
                int s = string.Compare(a.Value, b.Value, StringComparison.OrdinalIgnoreCase);
                if (s != 0) return s;
                s = a.Key.x.CompareTo(b.Key.x);
                return s != 0 ? s : (a.Key.z != b.Key.z ? a.Key.z.CompareTo(b.Key.z) : a.Key.y.CompareTo(b.Key.y));
            });
            return all;
        }

        /// <summary>Round fd1: the campfires (CampfireBlocks) in the base, from the scan's sites - a feast needs one.</summary>
        public static int CampfireCount() { return CountSites(IsCampfireName); }

        private static int CountSites(Func<string, bool> match)
        {
            int n = 0;
            foreach (List<KeyValuePair<Vector3i, string>> l in ScRegistry.Community.ScanSites.Values)
                foreach (KeyValuePair<Vector3i, string> s in l) if (match(s.Value)) n++;
            return n;
        }

        private static int TypeOf(string name)
        {
            Block b = string.IsNullOrEmpty(name) ? null : Block.GetBlockByName(name, true);
            return b != null ? b.blockID : 0;
        }

        /// <summary>
        /// Zone chunks the home scan has a count for but no site list yet (last counted by a build before the sites, and not loaded
        /// since; the Fable review's finding 8): their stations / wells and dew collectors are in the totals, not in the lists.
        /// </summary>
        private static void MissingSites(out bool stations, out bool water)
        {
            Community c = ScRegistry.Community;
            stations = water = false;
            foreach (KeyValuePair<long, int[]> kv in c.ScanChunks)
                if (kv.Value != null && kv.Value.Length > 3 && kv.Value[3] > 0 && !c.ScanSites.ContainsKey(kv.Key)) { stations = true; break; }
            foreach (KeyValuePair<long, int> kv in c.ScanWater)
                if (kv.Value > 0 && !c.ScanSites.ContainsKey(kv.Key)) { water = true; break; }
        }

        /// <summary>A member is on a work shift (not a talk hold). Round MP2: on a client, as its copies of the bodies say (ScWork.OnWorkShiftView).</summary>
        private static bool AnyOnWorkShift()
        {
            foreach (Member m in ScRegistry.Members.Values) if (ScWork.OnWorkShiftView(m)) return true;
            return false;
        }

        /// <summary>The player stands inside the home zone. Round MP2: the viewer (it was the host's own player).</summary>
        private static bool PlayerAtHome(EntityPlayer p)
        {
            return p != null && ScZone.HasHome && ScZone.Contains(p.GetBlockPosition());
        }

        // ------------------------------------------------------------------ Defense (FT2) ----

        /// <summary>
        /// The horde the defense rating is measured against: what is left of an open attack, else the next one's size for this
        /// player's gamestage. Round MP1: shared with the clients' derived block (ScMirror, with the server's anchor player).
        /// </summary>
        public static int DefenseHorde(EntityPlayer player)
        {
            Community c = ScRegistry.Community;
            return ScBaseAttack.Open ? Math.Max(1, c.AttackSize - c.AttackKilled) : (player != null ? ScBaseAttack.Size(player) : ScConfig.BaseAttackMin);
        }

        private static void AddDefense(List<FacilityEntry> into, EntityPlayer viewer)
        {
            Community c = ScRegistry.Community;
            EntityPlayer player = viewer;          // round MP2: the viewer's horde (it was the host's own player's)
            World w = ScCommunity.World;
            // round MP1: a client shows the server's rating (the scan's defenses, the guards and the horde are measured there)
            int horde = ScMirror.Active ? ScMirror.Int("defhorde", ScConfig.BaseAttackMin) : DefenseHorde(player);
            int rating = ScMirror.Active ? ScMirror.Int("defrating") : ScDefence.Rating(horde, null);
            string ratingColor = rating >= 60 ? Good : rating >= 35 ? Warn : Bad;
            float noise = ScNoise.Current();
            ScNoise.Level lv = ScNoise.LevelOf(noise);
            string noiseColor = lv == ScNoise.Level.VeryLoud ? Bad : lv == ScNoise.Level.Loud ? Warn : lv == ScNoise.Level.Quiet ? Good : Body;
            var e = new FacilityEntry
            {
                Key = Defense,
                Name = L("scUiFacDefense"),
                Icon = "ui_game_symbol_defense",
                Status = ScBaseAttack.Open ? L(ScBaseAttack.Live ? "scUiFacDefLive" : ScBaseAttack.Away ? "scUiFacDefAway" : "scUiFacDefCalled")
                                           : Fmt("scUiFacDefRow", rating, Mathf.RoundToInt(c.Attention)),
                StatusColor = ScBaseAttack.Open ? Bad : ratingColor,
                Sub = !ScConfig.BaseNoise ? L("scUiFacNoiseOff")
                    : ScLightsOut.Active ? Fmt("scUiFacLightsOutSub", TimeOfDay(c.LightsOutUntil))
                    : Fmt("scUiFacDefSub", ScNoise.Word(lv)),
            };
            e.Fact("scUiFacDefRating", Fmt("scUiFacDefRatingVal", rating, horde), ratingColor);
            e.Fact("scUiFacDefNoise", ScConfig.BaseNoise ? Fmt("scUiFacDefNoiseVal", F1(noise), ScNoise.Word(lv)) : L("scUiFacOff"), ScConfig.BaseNoise ? noiseColor : Off);
            e.Fact("scUiFacDefAttention", AttentionText(c), c.Attention >= 75f ? Bad : c.Attention >= 40f ? Warn : Body);
            e.Fact("scUiFacDefLast", ScSalvage.LastText(), ScSalvage.LastColor());

            var about = new StringBuilder();
            if (ScBaseAttack.Open)
            {
                int left = Math.Max(0, c.AttackSize - c.AttackKilled);
                string side = ScBaseAttack.Side(c.AttackBearing);
                about.Append(Fmt(ScBaseAttack.Live ? "scUiFacDefStateLive" : ScBaseAttack.Away ? "scUiFacDefStateAway" : "scUiFacDefStateCalled", left, side)).Append('\n');
            }
            about.Append(ScLightsOut.AboutText(w)).Append('\n');
            about.Append(L("scUiFacDefAbout"));
            if (ScConfig.SalvageKillsPerMaterial > 0) about.Append('\n').Append(Fmt("scUiFacSalvageAbout", ScConfig.SalvageKillsPerMaterial));
            e.About = about.ToString();

            // round MP2: "Lights on" is lit for every player (it was Ready = IsHost: always on the host, never on a client); the ids
            // are what facility.do matches the buttons by
            if (ScLightsOut.Active)
                e.Actions.Add(new FacilityAction { Label = L("scUiFacLightsOn"), Id = "scUiFacLightsOn", Ready = true, Run = ScLightsOut.CancelByOrder });
            else
                e.Actions.Add(new FacilityAction { Label = L("scUiFacLightsOut"), Id = "scUiFacLightsOut", Ready = ScLightsOut.WhyNot(w) == null, Run = ScLightsOut.Order });
            into.Add(e);
        }

        /// <summary>"42% (+1.3 an hour)", or why it is not moving.</summary>
        private static string AttentionText(Community c)
        {
            int pct = Mathf.RoundToInt(c.Attention);
            if (!ScConfig.BaseNoise) return Fmt("scUiFacPct", pct);
            if (ScNoise.BloodMoonPause) return Fmt("scUiFacAttBloodMoon", pct);
            if (ScBaseAttack.Open) return Fmt("scUiFacAttAttack", pct);
            float rate = ScNoise.RatePerHour(ScNoise.Current()) + (ScConfig.Infestations ? ScInfestations.NestsAttention() : 0f);
            if (rate > 0f) rate *= ScWatch.AttentionFactor();
            if (c.Attention >= 100f && ScBaseAttack.HoldsFullAttention && rate <= 0f) return Fmt("scUiFacAttFull", pct);
            return Fmt("scUiFacAttRate", pct, (rate >= 0f ? "+" : "") + rate.ToString("0.#", CultureInfo.InvariantCulture));
        }

        // ------------------------------------------------------------------ Beds ----

        private static void AddBeds(List<FacilityEntry> into, EntityPlayer viewer)
        {
            int members = ScRegistry.Members.Count, beds = ScEncAllies.TotalBeds(), allies = ScEncAllies.ExtraBeds();
            int term = ScMorale.Compute().Beds;
            bool shortOf = members > beds;
            var e = new FacilityEntry
            {
                Key = Beds,
                Name = L("scUiFacBeds"),
                Icon = "ui_game_symbol_map_bed",
                Status = Fmt("scUiFacBedsRow", beds, members),
                StatusColor = members == 0 ? Body : shortOf ? Bad : Good,
                Sub = members == 0 ? L("scUiFacBedsNobody") : shortOf ? Fmt("scUiFacBedsShort", members - beds) : Fmt("scUiFacBedsSpare", beds - members),
            };
            e.Fact("scUiFacBedsCount", allies > 0 ? Fmt("scUiFacBedsWithAllies", beds, allies) : N(beds));
            e.Fact("scUiFacBedsNeeded", N(members));
            e.Fact("scUiFacMorale", Signed(term), term > 0 ? Good : term < 0 ? Bad : Body);
            e.Fact("scUiFacCounted", L(ScScan.Missing() > 0 ? "scUiFacCountedPart" : "scUiFacCountedAll"), ScScan.Missing() > 0 ? Warn : Body);   // round MP1: the server's on a client
            e.About = L(ScConfig.BedsBySleepingBag ? "scUiFacBedsRule" : "scUiFacBedsRuleNames") + "\n" + Fmt("scUiFacBedsNight", ScConfig.SleepZoneHeight);
            into.Add(e);
        }

        // ------------------------------------------------------------------ Water (the summary; the sources come at the end) ----

        private static void AddWater(List<FacilityEntry> into, EntityPlayer viewer)
        {
            Community c = ScRegistry.Community;
            int wells = CountSites(n => ScFacilities.WellLevel(TypeOf(n)) > 0), dews = CountSites(n => ScFacilities.IsDew(TypeOf(n)));
            bool partStations, partWater;
            MissingSites(out partStations, out partWater);
            int drunk = ScEconomy.WaterDrunk();          // round ie1: the rollover's figure, whole (members still on the way drink nothing)
            bool covered = c.HomeWater >= drunk;
            var e = new FacilityEntry
            {
                Key = Water,
                Name = L("scUiFacWater"),
                Icon = "ui_game_symbol_water",
                Status = Fmt("scUiFacWaterRow", c.HomeWater, N(drunk)),
                StatusColor = ScRegistry.Members.Count == 0 ? Body : covered ? Good : Warn,
                Sub = covered ? L("scUiFacWaterCovered") : Fmt("scUiFacWaterShort", N(ScEconomy.WaterShortfall())),
            };
            e.Fact("scUiFacWaterMade", N(c.HomeWater));
            e.Fact("scUiFacWaterDrunk", N(drunk));
            // round FB1: the wells and the dew collectors share one fact (scUiFacSources; "Listed so far" while part of the base
            // is not counted with its sites yet: the water made is the scan's total), so the fourth is the water sources' upkeep
            if (partWater) e.Fact("scUiFacSourcesListed", Fmt("scUiFacWellsDews", wells, dews), Warn);
            else e.Fact("scUiFacSources", Fmt("scUiFacWellsDews", wells, dews));
            ScUpkeep.WaterFact(e, c);
            e.About = Fmt("scUiFacWaterAbout", ScConfig.WellWaterPerLevel, ScConfig.DewWaterPerLevel,
                          string.Join(", ", Array.ConvertAll(ScConfig.FacilityUpgradeCost, v => v.ToString(CultureInfo.InvariantCulture))))
                      + (partWater ? "\n" + L("scUiFacSitesPartAbout") : "") + "\n" + ScUpkeep.WaterAbout();
            // round FB1: all stopped ones or none; fix F1 (review L3): only a listed one counts (a stale stop is not one)
            if (ScUpkeep.AnyWaterStopped(c)) e.Actions.Add(ScUpkeep.RepairWaterAction());
            into.Add(e);
        }

        /// <summary>Each well and dew collector the scan saw in the zone, with its level, its water and Upgrade.</summary>
        private static void AddWaterSites(List<FacilityEntry> into, EntityPlayer viewer)
        {
            Community c = ScRegistry.Community;
            foreach (KeyValuePair<Vector3i, string> s in AllSites())
            {
                int type = TypeOf(s.Value);
                if (type <= 0 || !ScFacilities.IsFacility(type)) continue;
                Vector3i pos = s.Key;
                BlockValue bv = Block.list[type].ToBlockValue();
                int level = ScFacilities.LevelAt(pos, bv), top = ScFacilities.MaxLevel(type), water = ScFacilities.WaterAt(pos, bv);
                bool maxed = level >= top;
                bool stopped = c.WaterStopped.Contains(pos);                  // round FB1: unpaid upkeep, until repaired
                int upkeep = ScUpkeep.DueAt(level, ScConfig.WaterUpkeep);
                if (stopped) water = 0;
                int cost = ScFacilities.NextCost(level);
                bool well = ScFacilities.WellLevel(type) > 0;
                var e = new FacilityEntry
                {
                    Key = "site@" + pos.x + "," + pos.y + "," + pos.z,
                    Name = BlockLabel(s.Value),
                    NameKey = s.Value ?? "",               // round FB1 fix F1 (review N1): the history names it
                    Icon = "ui_game_symbol_water",
                    Status = stopped ? Fmt("scUiFacStoppedRow", level) : Fmt("scUiFacSiteRow", level, water),
                    StatusColor = stopped ? Bad : Body,
                    Sub = Where(pos),
                };
                e.Fact("scUiFacLevel", Fmt("scUiFacLevelOf", level, top));
                e.Fact("scUiFacWaterADay", N(water));
                e.Fact("scUiFacNextLevel", maxed ? L("scUiFacTopLevel") : Fmt("scUiFacNextCost", cost, c.Get(Resource.Materials)),
                       maxed || c.Get(Resource.Materials) >= cost ? Body : Bad);
                // round FB1: its upkeep in the Kind's place (the name and the About say the kind)
                if (stopped) e.Fact("scUiFacUpkeep", L("scUiFacStoppedFact"), Bad);
                else e.Fact("scUiFacUpkeep", upkeep > 0 ? Fmt("scUiFacUpkeepADay", upkeep) : L("scUiFacUpkeepNone"));
                e.About = (stopped ? Fmt("scUiFacStoppedAboutWater", ScUpkeep.RepairCost) + "\n" : "") + L(well ? "scUiFacWellAbout" : "scUiFacDewAbout")
                          + "\n" + ScUpkeep.WaterAbout();
                Vector3i at = pos;
                if (stopped)
                {
                    e.Actions.Add(ScUpkeep.RepairWaterAction());               // round FB1: in the Upgrade's place
                    into.Add(e);
                    continue;
                }
                e.Actions.Add(new FacilityAction
                {
                    Label = L("scUiFacUpgrade"),
                    // round MP2 (review core/window M1): the level shown is part of the id, so facility.do's match refuses a
                    // second press after the first one's level (two presses never buy two levels)
                    Id = "scUiFacUpgrade@" + level.ToString(CultureInfo.InvariantCulture),
                    Ready = !maxed && c.Get(Resource.Materials) >= cost,     // round MP2: lit on a client too (it was IsHost && ...)
                    Run = (EntityPlayer p, out string msg) => UpgradeSite(at, p, out msg),
                });
                into.Add(e);
            }
        }

        /// <summary>
        /// ScFacilities' own upgrade for the block at pos - only while its part of the base is loaded (it swaps the block). Round
        /// MP2: on the server (facility.do), for the player who pressed; "loaded" is the server's loaded chunks.
        /// </summary>
        private static bool UpgradeSite(Vector3i pos, EntityPlayer player, out string message)
        {
            if (HostOnly(out message)) return false;
            World w = ScCommunity.World;
            if (w == null || !ScZone.IsLoaded(pos)) { message = L("scUiFacUpgradeFar"); return false; }
            BlockValue bv = w.GetBlock(pos);
            if (bv.ischild || !ScFacilities.IsFacility(bv.type)) { message = L("scUiFacSiteGone"); ScScan.RunIfDue(0f); return false; }
            return ScFacilities.TryUpgrade(w, pos, bv, player, out message);
        }

        // ------------------------------------------------------------------ the workshop ----

        private static void AddWorkshop(List<FacilityEntry> into, EntityPlayer viewer)
        {
            Community c = ScRegistry.Community;
            var kinds = new List<string>();
            foreach (string n in ScConfig.FacilityBlocks)
            {
                bool seen = false;
                foreach (string k in kinds) if (string.Equals(k, n, StringComparison.OrdinalIgnoreCase)) seen = true;
                if (!seen && !IsCampfireName(n)) kinds.Add(n);
            }
            int total = 0;
            var counts = new int[kinds.Count];
            foreach (List<KeyValuePair<Vector3i, string>> l in c.ScanSites.Values)
                foreach (KeyValuePair<Vector3i, string> s in l)
                    for (int i = 0; i < kinds.Count; i++)
                        if (string.Equals(s.Value, kinds[i], StringComparison.OrdinalIgnoreCase)) { counts[i]++; total++; break; }
            int morale = ScMorale.Compute().Facilities;
            bool partStations, partWater;
            MissingSites(out partStations, out partWater);
            var e = new FacilityEntry
            {
                Key = Workshop,
                Name = L("scUiFacWorkshop"),
                Icon = "ui_game_symbol_workbench",
                // part of the base not listed yet: the scan's total (campfires too) instead of a list that reads short
                Status = partStations ? Fmt("scUiFacFacilitiesCounted", c.Facilities) : total == 1 ? L("scUiFacStationsOne") : Fmt("scUiFacStations", total),
                StatusColor = partStations ? Warn : total > 0 ? Body : Off,
                Sub = Fmt("scUiFacWorkshopSub", Signed(morale), c.Facilities),
            };
            if (partStations) e.Fact("scUiFacCounted", L("scUiFacCountedPart"), Warn);
            int slots = partStations ? 3 : 4;
            var more = new StringBuilder();
            for (int i = 0; i < kinds.Count; i++)
            {
                if (i < slots) e.Facts.Add(new FacilityFact { Label = BlockLabel(kinds[i]), Value = N(counts[i]), Color = counts[i] > 0 ? Body : Off });
                else more.Append(more.Length > 0 ? ", " : "").Append(BlockLabel(kinds[i])).Append(' ').Append(counts[i]);
            }
            e.About = L("scUiFacWorkshopAbout") + (more.Length > 0 ? "\n" + more : "") + (partStations ? "\n" + L("scUiFacSitesPartAbout") : "");
            e.Actions.Add(new FacilityAction
            {
                Label = L("scUiWorkCall"),
                Id = "scUiWorkCall",
                Ready = WorkWhyNot(viewer) == null,
                WhyNot = () => WorkWhyNot(viewer),
                PickHint = L("scUiFacPickWork"),
                Pick = CallToWork,
                // round MP2 (review core/window M1): Call to work ends the shift of one already on it (CallOrEnd) - the state
                // seen goes with the pick, so two players picking the same resident never start and end her shift
                PickState = m => ScWork.OnWorkShiftView(m) ? 0 : 1,
            });
            into.Add(e);
        }

        /// <summary>
        /// Call to work can't start now: shifts off, or the viewer outside the base (every pick would say so) - unless someone
        /// is on a work shift: picking her ends it from anywhere, as the Members tab does (ScWork.CallOrEnd; the re-check's N2),
        /// and ScWork.CanStart still refuses a new shift away from the base, member by member. Round MP2: no "host only" any
        /// more (a client's pick goes to the server), and the viewer is the player asking.
        /// </summary>
        private static string WorkWhyNot(EntityPlayer viewer)
        {
            if (!ScConfig.WorkShiftsEnabled) return L("scWorkOff");
            if (!PlayerAtHome(viewer) && !AnyOnWorkShift()) return L("scWorkNotHome");
            return null;
        }

        /// <summary>The Members tab's Call to work for the resident picked (it ends her shift when she is already on one, as there).</summary>
        private static bool CallToWork(Member m, EntityPlayer player, out string message)
        {
            if (HostOnly(out message)) return false;
            bool ok;
            ScWork.CallOrEnd(m, player, out message, out ok);
            if (string.IsNullOrEmpty(message)) message = L("scInternal");
            return ok;
        }

        // ------------------------------------------------------------------ the farm plots (round fd2) ----

        /// <summary>
        /// Round fd2 (the user): the farm plots - the living crops in the base (the scan's planted* blocks, one per plot; the
        /// last count where chunks are not loaded) and the food they give a day (ScEconomy.Harvest), with the gardener who
        /// lowers the crops a food takes (ScEconomy.CropsPerFood). No action.
        /// Round FP1 (the user 2026-12-01): only crops grown from a seed, by kind - the four fact rows (FacilityFactSlots) are the
        /// food crops and their food a day, the medicinal crops and their medical a day (ScEconomy.HerbalMeds: only with a medic
        /// at home), the other crops, and the crops a unit takes; the gardener, the medic and the next unit are in the About text.
        /// Round FB3: one action, Boost Yields (ScFarmBoost: its own op, farm.boost), and the boost's line first in the About text
        /// (the four fact rows are full).
        /// </summary>
        private static void AddFarm(List<FacilityEntry> into, EntityPlayer viewer)
        {
            Community c = ScRegistry.Community;
            Member gardener;
            int per = ScEconomy.CropsPerFood(out gardener);
            int crops = Math.Max(0, c.Crops), med = Math.Max(0, c.MedCrops), other = Math.Max(0, c.OtherCrops);
            int food = ScEconomy.Harvest();
            Member medic;
            int medPer;
            int meds = ScEconomy.HerbalMeds(out medic, out medPer);
            bool nobody = ScRegistry.Members.Count == 0;
            bool off = per <= 0 && medPer <= 0;
            bool needMedic = med > 0 && medPer > 0 && medic == null && !nobody;
            var e = new FacilityEntry
            {
                Key = Farm,
                Name = L("scUiFacFarm"),
                Icon = "ui_game_symbol_crops",
                Status = off ? L("scUiFacFarmOff") : crops + med + other == 0 ? L("scUiFacFarmNone")
                         : nobody ? L("scUiFacFarmNobody")
                         : meds > 0 ? Fmt("scUiFacFarmRowMeds", food, meds) : Fmt("scUiFacFarmRow", food),
                StatusColor = off || crops + med + other == 0 || nobody ? Off : needMedic ? Warn : food + meds > 0 ? Good : Warn,
                Sub = off ? L("scUiFacFarmOffSub") : Fmt("scUiFacFarmSubKinds", crops, med, other),
            };
            // food crops: "12, +2 food a day"
            e.Fact("scUiFacFarmCrops", per > 0 ? Fmt("scUiFacFarmCropsVal", N(crops), food) : Fmt("scUiFacFarmCropsOff", N(crops)),
                   crops == 0 ? Off : food > 0 ? Good : Body);
            // medicinal crops: "6, +1 medical a day", "6, needs a medic at home"
            string medVal = medPer <= 0 ? Fmt("scUiFacFarmMedOff", N(med)) : med == 0 ? N(0)
                            : needMedic ? Fmt("scUiFacFarmMedNoMedic", N(med)) : Fmt("scUiFacFarmMedVal", N(med), meds);
            e.Fact("scUiFacFarmMed", medVal, med == 0 ? Off : needMedic ? Warn : meds > 0 ? Good : Body);
            e.Fact("scUiFacFarmOther", other > 0 ? Fmt("scUiFacFarmOtherVal", N(other)) : N(0), other > 0 ? Body : Off);
            // crops a unit takes: "5 food, 4 medical" (green when a gardener or the medic lowers one)
            bool lowered = (per > 0 && gardener != null) || (medPer > 0 && medic != null && medPer < ScConfig.CropsPerMeds);
            e.Fact("scUiFacFarmPerKinds", Fmt("scUiFacFarmPerKindsVal", per > 0 ? N(per) : "-", medPer > 0 ? N(medPer) : "-"), lowered ? Good : Body);
            // the About text: who lowers what, what the next unit takes, then the rules with this game's numbers
            var about = new StringBuilder();
            string boosted = ScFarmBoost.AboutTop();     // round FB3: "Boosted today: tomorrow's harvest x2" first, in the facts' green
            if (boosted.Length > 0) about.Append(boosted).Append('\n');
            if (per > 0)
            {
                about.Append(gardener != null ? Fmt("scUiFacFarmAboutGardener", gardener.Name, ScSkills.BestSpecialist(Specialty.Gardening, out _), per)
                                              : Fmt("scUiFacFarmAboutNoGardener", per));
                if (crops > 0 || food > 0) about.Append(' ').Append(Fmt("scUiFacFarmAboutNextFood", per - crops % per));
                about.Append('\n');
            }
            if (medPer > 0 && (medic != null || med > 0))
            {
                about.Append(medic != null ? Fmt("scUiFacFarmAboutMedic", medic.Name, medic.SpecLevel, medPer) : L("scUiFacFarmAboutNoMedic"));
                if (medic != null && med > 0) about.Append(' ').Append(Fmt("scUiFacFarmAboutNextMeds", medPer - med % medPer));
                about.Append('\n');
            }
            about.Append(Fmt("scUiFacFarmAbout", ScConfig.CropsPerFood, GardenerSteps()));
            about.Append('\n').Append(Fmt("scUiFacFarmAboutKinds", ScConfig.CropsPerMeds, Steps(ScConfig.MedicCropLevels, ScConfig.MedicCrops, ScConfig.CropsPerMeds, "scUiFacFarmNoMedicStep"),
                                          FamilyList(ScConfig.MedicinalCrops), FamilyList(ScConfig.OtherCrops)));
            string rule = ScFarmBoost.AboutRule();       // round FB3: Boost Yields' rule with this game's numbers
            if (rule.Length > 0) about.Append('\n').Append(rule);
            e.About = about.ToString();
            ScFarmBoost.AddAction(e, viewer);            // round FB3: Boost Yields (no button while BoostYieldsMult is 1 or less)
            into.Add(e);
        }

        /// <summary>"1 per 4 from level 4, 1 per 3 from level 7" from GardenerCropsPerFood.</summary>
        private static string GardenerSteps()
        {
            return Steps(ScConfig.GardenerCropLevels, ScConfig.GardenerCrops, ScConfig.CropsPerFood, "scUiFacFarmNoGardener");
        }

        /// <summary>Round FP1: a level:crops table as "1 per 4 from level 4, 1 per 3 from level 7" (GardenerSteps' text), or the none key.</summary>
        private static string Steps(int[] lv, int[] cr, int basePer, string noneKey)
        {
            var parts = new List<string>();
            for (int i = 0; lv != null && cr != null && i < lv.Length && i < cr.Length; i++)
                if (cr[i] > 0 && cr[i] < basePer) parts.Add(Fmt("scUiFacFarmGardenerStep", cr[i], lv[i]));
            return parts.Count > 0 ? string.Join(", ", parts.ToArray()) : L(noneKey);
        }

        /// <summary>Round FP1: a crop family list for the About text ("Aloe, Goldenrod, Chrysanthemum"; none: "-").</summary>
        private static string FamilyList(List<string> families)
        {
            return families.Count > 0 ? string.Join(", ", families.ToArray()) : "-";
        }

        // ------------------------------------------------------------------ the feast and rationing ----
        // (round FA1: the round of drinks moved to the Lounge; round KS1: the Campfire row became the Kitchen, whose row and About text
        // are in ScFacilityTabKitchen.cs - the actions stay here)

        // round MP2: any player (the one who pressed, on the server); the tell reaches a remote one as a tooltip (ShowTooltipMP)
        private static bool PourDrinks(EntityPlayer player, out string message)
        {
            bool ok = ScActivities.PourDrinks(player, out message);
            if (ok && player != null) ScCommunity.Tell(player, message, "");
            return ok;
        }

        private static bool HoldFeast(EntityPlayer player, out string message)
        {
            bool ok = ScActivities.PrepareFeast(player, out message);
            if (ok && player != null) ScCommunity.Tell(player, message, "");
            return ok;
        }

        private static bool Ration(EntityPlayer player, out string message)
        {
            bool ok = ScActivities.EnactRationing(player, out message);
            if (ok && player != null) ScCommunity.Tell(player, message, "");
            return ok;
        }

        /// <summary>Round fd1: the feast's line - running, held today, ready, or the first thing it lacks.</summary>
        private static string FeastStatus()
        {
            if (ScActivities.FeastActive) return Fmt("scUiActRunning", ScActivities.FeastTimeLeft());
            if (ScRegistry.Community.FeastDay == ScCommunity.Today) return L("scUiActFeastDoneToday");
            if (ScActivities.WhyNotFeast() == null) return L("scUiActReady");
            if (ScActivities.RationInForce) return L("scUiActFeastRationing");      // round fd2
            // name what is missing only when the rest is in place (a home, members): else it would blame the cook. Round MP2:
            // on a client too (it was the host only), from its copy
            if (ScRegistry.Ready && ScRegistry.Community.HasHome && ScRegistry.Members.Count > 0)
            {
                Member cook;
                if (ScSkills.BestSpecialist(Specialty.Cooking, out cook) <= 0) return L("scUiActFeastNeedsCook");
                if (!ScActivities.HasFeastStation()) return L("scUiActFeastNeedsStation");      // round KS1: a working stove or a campfire
                if (ScRegistry.Community.Get(Resource.Food) < ScConfig.FeastFood) return L("scUiActFeastNeedsFood");
            }
            return L("scUiActNotReadyPlain");
        }

        private static string FeastStatusColor()
        {
            if (ScActivities.FeastActive) return Good;
            if (ScRegistry.Community.FeastDay == ScCommunity.Today) return Dim;
            if (ScActivities.WhyNotFeast() == null) return Good;
            return ScActivities.RationInForce ? Dim : Bad;
        }

        /// <summary>Round fd1: rationing's line - its penalty running, enacted today, or ready.</summary>
        private static string RationStatus()
        {
            if (ScRegistry.Community.RationDay == ScCommunity.Today)
                return ScActivities.RationActive ? Fmt("scUiActRationRunning", ScActivities.RationTimeLeft()) : L("scUiActRationDoneToday");
            if (ScActivities.WhyNotRation() == null) return L("scUiActReady");
            if (ScActivities.FeastActive) return L("scUiActRationFeast");            // round fd2
            if (ScRegistry.Ready && ScRegistry.Community.HasHome && ScRegistry.Members.Count > 0 && ScActivities.RationSavesNothing())   // round MP2: a client too
                return L("scUiActRationNothing");
            return L("scUiActNotReadyPlain");
        }

        private static string RationStatusColor()
        {
            if (ScRegistry.Community.RationDay == ScCommunity.Today) return ScActivities.RationActive ? Warn : Dim;
            if (ScActivities.WhyNotRation() == null) return Good;
            return ScActivities.FeastActive ? Dim : Bad;
        }

        /// <summary>"Running - 12:34 left" / "Poured today - again tomorrow" / "Ready" / "Not enough luxuries or food".</summary>
        private static string DrinksStatus()
        {
            if (ScActivities.DrinksActive) return Fmt("scUiActRunning", ScActivities.TimeLeft());
            if (ScRegistry.Community.DrinksDay == ScCommunity.Today) return L("scUiActDoneToday");
            return L(ScActivities.WhyNotDrinks() == null ? "scUiActReady" : "scUiActNotReady");
        }

        private static string DrinksStatusColor()
        {
            if (ScActivities.DrinksActive) return Good;
            if (ScRegistry.Community.DrinksDay == ScCommunity.Today) return Dim;
            return ScActivities.WhyNotDrinks() == null ? Good : Bad;
        }

        // ------------------------------------------------------------------ the radio ----

        /// <summary>Round LC3: the land claim's radio - always there, on while the claim has power; the outposts whose own claims have power.</summary>
        private static void AddRadio(List<FacilityEntry> into, EntityPlayer viewer)
        {
            if (!ScZone.HasHome) return;
            Community c = ScRegistry.Community;
            bool on = ScOutposts.RadioOnlineAnywhere();
            World w = ScCommunity.World;
            var e = new FacilityEntry
            {
                Key = Radio,
                Name = L("scUiFacRadio"),
                Icon = "ui_game_symbol_talk",
                Status = L(on ? "scUiFacRadioOn" : "scUiFacRadioOff"),
                StatusColor = on ? Good : Bad,
                Sub = L(on ? "scUiFacRadioSubOn" : "scUiFacRadioSubOff"),
            };
            e.Fact("scUiFacRadioPower", L(on ? "scUiFacYes" : "scUiFacNo"), on ? Good : Bad);
            if (!ScMirror.Active)          // a client's copy doesn't know the power of claims out of its view
            {
                int held = 0, own = 0;
                foreach (Outpost o in ScRegistry.Outposts) if (o.Holding) { held++; if (ScOutposts.RelayOnline(o)) own++; }
                if (held > 0) e.Fact("scUiFacRadioRelays", Fmt("scUiFacRadioRelaysOf", own, held));
            }
            if (w != null)
                e.Fact("scUiFacRadioDrop", c.RadioNextDrop <= w.worldTime ? L("scUiActReady")
                       : Fmt("scUiFacHours", Mathf.CeilToInt((c.RadioNextDrop - w.worldTime) / 1000f)), c.RadioNextDrop <= w.worldTime ? Good : Body);
            e.About = L("scUiFacRadioAbout");
            into.Add(e);
        }

        // ------------------------------------------------------------------ watch posts ----

        private static void AddWatch(List<FacilityEntry> into, EntityPlayer viewer)
        {
            Community c = ScRegistry.Community;
            int posts = c.WatchPosts.Count, manned = 0;
            Vector3i firstEmpty = Vector3i.zero;
            var lines = new StringBuilder();
            foreach (Vector3i p in c.WatchPosts)
            {
                Member g = ScWatch.GuardOf(p);
                if (g != null) manned++;
                else if (firstEmpty == Vector3i.zero) firstEmpty = p;
                if (lines.Length > 0) lines.Append('\n');
                lines.Append(g == null ? Fmt("scUiFacPostEmpty", ScWatch.Label(p))
                                       : Fmt("scUiFacPostManned", ScWatch.Label(p), g.Name, ScWatch.HoursLeft(g)) + ScWatchFatigue.Suffix(g));
            }
            var resting = new List<string>();
            World w = ScCommunity.World;
            foreach (Member m in ScRegistry.Members.Values)
                if (w != null && m.WatchRestUntil > w.worldTime)
                    resting.Add(m.Name + " " + Fmt("scUiFacHours", Mathf.CeilToInt((m.WatchRestUntil - w.worldTime) / 1000f)));
            float cut = 1f - ScWatch.AttentionFactor();
            var e = new FacilityEntry
            {
                Key = Watch,
                Name = L("scUiFacWatch"),
                Icon = "ui_game_symbol_perception_mastery",
                Status = posts == 0 ? L("scUiFacWatchNone") : Fmt("scUiFacWatchRow", manned, posts),
                StatusColor = posts == 0 ? Off : manned > 0 ? Good : Warn,
                Sub = ScConfig.WatchPosts ? Fmt("scUiFacWatchSub", ScConfig.WatchShiftHours, ScConfig.WatchShiftAmmo) : L("scUiFacOff"),
            };
            e.Fact("scUiFacWatchPosts", Fmt("scUiFacOfCap", posts, ScConfig.WatchMaxPosts));
            e.Fact("scUiFacWatchManned", N(manned), manned > 0 ? Good : Body);
            e.Fact("scUiFacWatchCut", cut > 0.005f ? "-" + Mathf.RoundToInt(cut * 100f) + "%" : "0%");
            e.Fact("scUiFacWatchResting", resting.Count > 0 ? string.Join(", ", resting.ToArray()) : L("scUiFacNobody"));
            var about = new StringBuilder();
            if (lines.Length > 0) about.Append(lines).Append('\n');
            about.Append(L("scUiFacWatchAbout"));
            if (ScConfig.WatchFatigue) about.Append('\n').Append(ScWatchFatigue.AboutText());
            e.About = about.ToString();
            Vector3i post = firstEmpty;
            // why the pick can't open (the Fable review's finding 6): every resident picked would be refused the same way. Round
            // MP2: no "host only" any more - a client's pick goes to the server (facility.do), which asks this again there
            Func<string> whyNot = () =>
            {
                if (!ScConfig.WatchPosts) return L("scWatchOff");
                if (post == Vector3i.zero) return L(posts == 0 ? "scUiFacWatchNoPost" : "scUiFacWatchAllManned");
                if (ScRegistry.Community.Get(Resource.Ammo) < Math.Max(0, ScConfig.WatchShiftAmmo)) return ScWatch.ErrorText("scWatchNoAmmo", null, post);
                return null;
            };
            var assign = new FacilityAction
            {
                Label = L("scUiFacAssignGuard"),
                // round MP2 (review core/window m1): the post the pick names is part of the id - the server's first empty post
                // being another one (this one manned or gone meanwhile) answers scActionChanged, never a guard at another post
                Id = AssignGuardIdPrefix + post.x.ToString(CultureInfo.InvariantCulture) + "," + post.y.ToString(CultureInfo.InvariantCulture)
                     + "," + post.z.ToString(CultureInfo.InvariantCulture),
                Ready = whyNot() == null,
                WhyNot = whyNot,
                PickHint = post != Vector3i.zero ? Fmt("scUiWatchPick", ScWatch.Label(post)) : "",
                Pick = (Member m, EntityPlayer p, out string msg) => AssignGuard(post, m, p, out msg),
            };
            e.Actions.Add(assign);
            into.Add(e);
        }

        /// <summary>
        /// The post's own Assign guard for the resident picked (ScWatch tells the player too). Round MP2: the post is the first
        /// empty one of the server's rebuild at the pick (facility.do), the player the one who picked.
        /// </summary>
        /// <summary>Round MP2 (re-check m1): the Assign guard pick's id prefix; the post follows as x,y,z.</summary>
        public const string AssignGuardIdPrefix = "scUiFacAssignGuard@";

        /// <summary>Round MP2 (re-check m1): the post an Assign guard pick's id names, if it is one.</summary>
        public static bool TryGuardPost(string id, out Vector3i post)
        {
            post = Vector3i.zero;
            if (string.IsNullOrEmpty(id) || !id.StartsWith(AssignGuardIdPrefix, StringComparison.Ordinal)) return false;
            string[] f = id.Substring(AssignGuardIdPrefix.Length).Split(',');
            int x, y, z;
            if (f.Length != 3 || !int.TryParse(f[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out x)
                || !int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out y)
                || !int.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out z)) return false;
            post = new Vector3i(x, y, z);
            return post != Vector3i.zero;
        }

        /// <summary>Round MP2 (re-check m1): the Assign guard pick at the post it named (ScWatch.Assign checks that post).</summary>
        public static bool AssignGuardAt(Vector3i post, Member m, EntityPlayer player, out string message)
        {
            return AssignGuard(post, m, player, out message);
        }

        private static bool AssignGuard(Vector3i post, Member m, EntityPlayer player, out string message)
        {
            if (HostOnly(out message)) return false;
            string err;
            if (!ScWatch.Assign(post, m, player, out err)) { message = ScWatch.ErrorText(err, m, post); return false; }
            message = Fmt("scWatchAssigned", m.Name, ScConfig.WatchShiftHours, ScConfig.WatchShiftAmmo, ScWatch.Label(post));
            return true;
        }

        // ------------------------------------------------------------------ the Guard Tower ----

        /// <summary>ScTower.ExpandNow: a tower went up with its Watch post at post (host).</summary>
        public static void NoteTower(Vector3i post)
        {
            try
            {
                if (!ScCommunity.IsHost || !ScRegistry.Loaded) return;
                List<Vector3i> towers = ScRegistry.Community.Towers;
                if (towers.Contains(post)) return;
                if (towers.Count >= 32) towers.RemoveAt(0);
                towers.Add(post);
                ScRegistry.SaveAtomic();
            }
            catch (Exception e) { ScLog.Once("facility-tower-note", e); }
        }

        private static void AddTower(List<FacilityEntry> into, EntityPlayer viewer)
        {
            Community c = ScRegistry.Community;
            World w = ScCommunity.World;
            // a tower whose post is loaded and is no Watch post any more was taken down (host: the list is saved with the registry)
            if (ScCommunity.IsHost && w != null && c.Towers.Count > 0)
            {
                int before = c.Towers.Count;
                c.Towers.RemoveAll(p => ScZone.IsLoaded(p) && !(w.GetBlock(p).Block is BlockScWatchPost));
                if (c.Towers.Count != before) ScRegistry.SaveAtomic();
            }
            int built = 0, manned = 0;
            foreach (Vector3i p in c.Towers)
            {
                if (!ScZone.Contains(p)) continue;
                built++;
                if (ScWatch.GuardOf(p) != null) manned++;
            }
            bool room = c.WatchPosts.Count < Math.Max(0, ScConfig.WatchMaxPosts);
            var e = new FacilityEntry
            {
                Key = Tower,
                Name = L("scUiFacTower"),
                Icon = "ui_game_symbol_map_fortress",
                Status = built == 0 ? L("scUiFacTowerNone") : built == 1 ? L("scUiFacTowerOne") : Fmt("scUiFacTowers", built),
                StatusColor = built > 0 ? Body : Off,
                Sub = L(room ? "scUiFacTowerRoom" : "scUiFacTowerNoRoom"),
            };
            e.Fact("scUiFacTowerBuilt", N(built), built > 0 ? Body : Off);
            e.Fact("scUiFacWatchManned", N(manned), manned > 0 ? Good : Body);
            e.Fact("scUiFacTowerAnother", Fmt(room ? "scUiFacYesOfCap" : "scUiFacNoOfCap", c.WatchPosts.Count, ScConfig.WatchMaxPosts), room ? Good : Warn);
            e.About = L("scUiFacTowerAbout");
            into.Add(e);
        }

        // ------------------------------------------------------------------ save keys (ScRegistry delegates them here) ----

        /// <summary>ScRegistry.ParseCommunity: scansites=, lightsout=, lastattack=, towers= (an older build ignores all four).</summary>
        public static void ParseKey(Community c, string key, string val)
        {
            switch (key)
            {
                case "scansites":
                    // name@x,y,z;... grouped again by chunk
                    c.ScanSites.Clear();
                    foreach (string part in (val ?? "").Split(';'))
                    {
                        int at = part.LastIndexOf('@');
                        Vector3i v;
                        if (at <= 0 || !TryVec(part.Substring(at + 1), out v)) continue;
                        long k = WorldChunkCache.MakeChunkKey(World.toChunkXZ(v.x), World.toChunkXZ(v.z));
                        List<KeyValuePair<Vector3i, string>> l;
                        if (!c.ScanSites.TryGetValue(k, out l)) c.ScanSites[k] = l = new List<KeyValuePair<Vector3i, string>>();
                        l.Add(new KeyValuePair<Vector3i, string>(v, part.Substring(0, at)));
                    }
                    break;
                case "lightsout":
                {
                    // until:x,y,z@id|x,y,z@id:hx,hy,hz - the generators it switched off with their block ids, and the home it was
                    // ordered for; the first form (until:x,y,z|x,y,z, no ids, no home) still reads: id 0 skips the id test, and
                    // the ticker adopts the home it finds
                    string[] f = (val ?? "").Split(':');
                    ulong u;
                    if (!ulong.TryParse(f[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out u)) break;
                    c.LightsOutUntil = u;
                    c.LightsOutGens.Clear();
                    if (f.Length > 1)
                    {
                        foreach (string part in f[1].Split('|'))
                        {
                            string[] g = part.Split('@');
                            Vector3i v;
                            if (!TryVec(g[0], out v) || c.LightsOutGens.FindIndex(kv => kv.Key == v) >= 0) continue;
                            c.LightsOutGens.Add(new KeyValuePair<Vector3i, int>(v, g.Length > 1 ? Math.Max(0, Int(g[1])) : 0));
                        }
                    }
                    Vector3i home;
                    c.LightsOutHome = f.Length > 2 && TryVec(f[2], out home) ? home : Vector3i.zero;
                    break;
                }
                case "lastattack":
                {
                    // day:kind:count:salvage
                    string[] f = (val ?? "").Split(':');
                    if (f.Length < 4) break;
                    c.LastAttackDay = Int(f[0]);
                    c.LastAttackKind = Math.Max(0, Int(f[1]));
                    c.LastAttackCount = Math.Max(0, Int(f[2]));
                    c.LastAttackSalvage = Math.Max(0, Int(f[3]));
                    break;
                }
                case "towers":
                    c.Towers.Clear();
                    foreach (string part in (val ?? "").Split(';')) { Vector3i v; if (TryVec(part, out v) && !c.Towers.Contains(v)) c.Towers.Add(v); }
                    break;
            }
        }

        private static readonly char[] SiteNameBreakers = { '@', ';', '=', '\n', '\r' };

        /// <summary>ScRegistry's writer: the four keys, each only when it has something.</summary>
        public static void WriteKeys(Community c, StringBuilder sb)
        {
            if (c.ScanSites.Count > 0)
            {
                var ss = new StringBuilder();
                foreach (List<KeyValuePair<Vector3i, string>> l in c.ScanSites.Values)
                    foreach (KeyValuePair<Vector3i, string> s in l)
                    {
                        string n = s.Value ?? "";
                        if (n.Length == 0 || n.IndexOfAny(SiteNameBreakers) >= 0) continue;
                        if (ss.Length > 0) ss.Append(';');
                        ss.Append(n).Append('@').Append(Vec(s.Key));
                    }
                if (ss.Length > 0) sb.AppendLine("scansites=" + ss);
            }
            if (c.LightsOutUntil > 0UL)
            {
                var lo = new StringBuilder(c.LightsOutUntil.ToString(CultureInfo.InvariantCulture)).Append(':');
                for (int i = 0; i < c.LightsOutGens.Count; i++)
                {
                    if (i > 0) lo.Append('|');
                    lo.Append(Vec(c.LightsOutGens[i].Key)).Append('@').Append(c.LightsOutGens[i].Value.ToString(CultureInfo.InvariantCulture));
                }
                lo.Append(':').Append(Vec(c.LightsOutHome));
                sb.AppendLine("lightsout=" + lo);
            }
            if (c.LastAttackKind > 0)
                sb.AppendLine("lastattack=" + c.LastAttackDay.ToString(CultureInfo.InvariantCulture) + ":" + c.LastAttackKind + ":" + c.LastAttackCount + ":" + c.LastAttackSalvage);
            if (c.Towers.Count > 0)
            {
                var tw = new StringBuilder();
                foreach (Vector3i v in c.Towers) { if (tw.Length > 0) tw.Append(';'); tw.Append(Vec(v)); }
                sb.AppendLine("towers=" + tw);
            }
        }

        private static string Vec(Vector3i v)
        {
            return v.x.ToString(CultureInfo.InvariantCulture) + "," + v.y.ToString(CultureInfo.InvariantCulture) + "," + v.z.ToString(CultureInfo.InvariantCulture);
        }

        private static bool TryVec(string s, out Vector3i v)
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

        private static int Int(string s)
        {
            int v;
            return int.TryParse((s ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : 0;
        }

        // ------------------------------------------------------------------ console ----

        /// <summary>sc facility tab: every entry as the tab would show it, with its facts and actions.</summary>
        public static string ConsoleText()
        {
            var sb = new StringBuilder();
            List<FacilityEntry> list = Build();
            sb.Append("Facilities tab: ").Append(list.Count).Append(list.Count == 1 ? " entry" : " entries");
            foreach (FacilityEntry e in list)
            {
                sb.Append('\n').Append(e.Key).Append(": ").Append(e.Name).Append(" - ").Append(e.Status).Append(e.Sub.Length > 0 ? " (" + e.Sub + ")" : "");
                foreach (FacilityFact f in e.Facts) sb.Append("\n    ").Append(f.Label).Append(": ").Append(f.Value);
                foreach (FacilityAction a in e.Actions)
                    sb.Append("\n    [").Append(a.Label).Append(a.Ready ? "" : " (dim)").Append(a.Pick != null ? ", picks a resident" : "")
                      .Append(a.Press != null ? ", pressed on the player's machine" : "").Append(']');      // round FB3: Boost Yields
            }
            return sb.ToString();
        }
    }
}
