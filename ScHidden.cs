#if SC_V34
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round H1 (2026-12-01, ROADMAP.md section 6; the hidden-traits plan, whose numbered decisions the comments cite): hidden traits.
    /// About one new recruit in three (HiddenTraitChance) carries one trait the Traits table marks hidden=N. It is in her
    /// Member.Traits like any other and does what it does from her first day, but nothing shows it until it is revealed
    /// (ScTraits.Conceals, the one rule every display filter reads: the card, the community window, the quest giver's bio, the
    /// trait buffs, the profile cvars, small talk's trait tags, the defense label and the client snapshot). Then a toast to her
    /// community's players and a ledger line ("You've learned something about Mara: Kleptomaniac.") and it joins her card.
    ///
    ///  - The hidden pass (RollOnJoin): at the join only - ScCommunity.Admit (every recruit, E3's enclave recruit, sc recruit) and
    ///    ScEncJoin.OnTheWay (a whole enclave, a band's people). Never a stranger's profile (its % cvars reach clients) nor an
    ///    enclave person's record (it goes to clients in the snapshot); never a member from before (decision 6) nor a former member
    ///    re-joining (decision 9: her profile only ever held what the player knew, and those come back revealed).
    ///  - Reveals (Reveal): a trait's own event (an Alcoholic's first withdrawal; a Kleptomaniac's item found in her pack, or her
    ///    stealreveal-th theft), her Bond at HiddenRevealBond (checked every 5 s, Tick), HiddenRevealDays as a member, a Medicine
    ///    specialist of medicreveal= stars at home (the daily tick), or the console.
    ///  - The daily tick (Daily, from ScDaily.Run before the stockpile's consumption): expired mood terms go, a drinker drinks
    ///    (drinkevery=) or withdraws (withdrawal=, withdrawalaim=), a thief may steal (steal=), then the reveal paths.
    ///  - Mood: MoodTerm (ScMorale.Recompute) - her timed terms (Member.MoodMods) and the round of drinks' extra lift
    ///    (drinksmult=). Aim: AimMult (ScTraitEffects.AimMult) - a withdrawal day's aim error.
    /// The server owns all of it: every write needs ScRegistry.Loaded (a client's copy is never written). HiddenTraits false stops
    /// rolls, behaviors and reveals. Counters for sc traits (Report).
    /// </summary>
    public static class ScHidden
    {
        /// <summary>The withdrawal's MoodMod.Why (its window label is scMoodMod_withdrawal).</summary>
        public const string WhyWithdrawal = "withdrawal";
        /// <summary>The toast's and the ledger line's row: "You've learned something about {0}: {1}."</summary>
        public const string RevealKey = "scHiddenRevealed";
        /// <summary>How many taken item names Member.Stolen keeps (the newest).</summary>
        public const int StolenKeep = 8;
        private const float TickSeconds = 5f;

        /// <summary>What a thief takes first: an item of these, in this order; else a stockpile unit of these, in this order.</summary>
        private static readonly Resource[] StealOrder = { Resource.Luxury, Resource.Meds, Resource.Ammo };

        private static int rolled, revealedCount, theftsItem, theftsUnit, theftsNone, drinks, withdrawals;
        /// <summary>Community id -> the real time of its next Bond check (Tick).</summary>
        private static readonly Dictionary<int, float> nextTick = new Dictionary<int, float>();

        /// <summary>Per world (ScConfig.ResetTraits): the counters and the clocks.</summary>
        public static void Reset()
        {
            rolled = revealedCount = theftsItem = theftsUnit = theftsNone = drinks = withdrawals = 0;
            nextTick.Clear();
        }

        /// <summary>sc traits: the counters.</summary>
        public static string Report()
        {
            return "hidden traits rolled " + rolled + ", revealed " + revealedCount + ", thefts " + theftsItem + " item(s) + " + theftsUnit
                   + " unit(s) (" + theftsNone + " with nothing to take), drinks " + drinks + ", withdrawals " + withdrawals;
        }

        // ------------------------------------------------------------------ the hidden pass ----

        /// <summary>Does she have any hidden trait (concealed or not)?</summary>
        public static bool HasHidden(Member m)
        {
            if (m == null) return false;
            for (int i = 0; i < m.Traits.Count; i++) if (ScTraits.IsHidden(m.Traits[i])) return true;
            return false;
        }

        /// <summary>Does she have a concealed trait?</summary>
        public static bool HasConcealed(Member m)
        {
            if (m == null) return false;
            for (int i = 0; i < m.Traits.Count; i++) if (ScTraits.Conceals(m, m.Traits[i])) return true;
            return false;
        }

        /// <summary>
        /// The hidden pass's pick for her, without the chance: one hidden trait by its hidden= weight among those she does not
        /// have and none of her traits excludes (excludes=, two-way). Null when none fits. A read.
        /// </summary>
        internal static string Pick(Member m, GameRandom rnd)
        {
            var pool = new List<TraitDef>();
            int total = 0;
            foreach (TraitDef t in ScConfig.Traits)
            {
                if (t == null || t.Hidden <= 0) continue;
                bool clash = false;
                for (int i = 0; i < m.Traits.Count && !clash; i++)
                    if (string.Equals(m.Traits[i], t.Name, StringComparison.OrdinalIgnoreCase) || ScTraits.Conflict(m.Traits[i], t.Name)) clash = true;
                if (clash) continue;
                pool.Add(t);
                total += t.Hidden;
            }
            if (pool.Count == 0 || total <= 0) return null;
            int pick = rnd != null ? rnd.RandomRange(0, total) : UnityEngine.Random.Range(0, total);
            for (int i = 0; i < pool.Count; i++)
            {
                pick -= pool[i].Hidden;
                if (pick < 0) return pool[i].Name;
            }
            return pool[pool.Count - 1].Name;
        }

        /// <summary>The hidden pass as a recruit gets it: HiddenTraitChance, then Pick. Null = none. A read (sc traits sim uses it).</summary>
        internal static string Roll(Member m, GameRandom rnd)
        {
            if (m == null || !ScConfig.HiddenTraits || ScConfig.HiddenTraitChance <= 0f) return null;
            if (ScTraitEffects.Rand01(rnd) >= ScConfig.HiddenTraitChance) return null;
            return Pick(m, rnd);
        }

        /// <summary>
        /// ScCommunity.Admit and ScEncJoin.OnTheWay, right after her join day is set: a hidden trait she brought (from her profile -
        /// which only ever holds what the player knew) is known; her drink clock starts today; then, unless she is a former member
        /// re-joining or already has one, the hidden pass (decisions 6, 9, 10). The server only. Never throws.
        /// </summary>
        public static void OnJoin(Member m, bool formerMember)
        {
            try
            {
                if (m == null || !ScRegistry.Loaded) return;
                for (int i = 0; i < m.Traits.Count; i++)
                    if (ScTraits.Conceals(m, m.Traits[i])) m.Revealed.Add(m.Traits[i]);
                if (!formerMember && !HasHidden(m))
                {
                    World w = ScCommunity.World;
                    string t = Roll(m, w != null ? w.GetGameRandom() : null);
                    if (t != null)
                    {
                        m.Traits.Add(t);
                        rolled++;
                        // the H1 review: Verbose - the F1 console would otherwise give it away (sc traits hidden shows it to an admin)
                        ScLog.Verbose("hidden trait: " + m.Name + " (id " + m.Id + ") joins with " + t + " (hidden until it is revealed)");
                    }
                }
                // a drinker's clock starts on her join day (her first drink drinkevery= days later)
                if (m.DrankDay < 0)
                    for (int i = 0; i < m.Traits.Count; i++) { TraitDef d = ScTraits.Find(m.Traits[i]); if (d != null && d.DrinkEvery > 0) { m.DrankDay = m.JoinDay; break; } }
            }
            catch (Exception e)
            {
                ScLog.Once("hidden-join", e);
            }
        }

        // ------------------------------------------------------------------ the reveal ----

        /// <summary>
        /// Reveals one concealed trait of hers: Member.Revealed, a log line, the ledger line and the toast to every online player of
        /// her community (by key, each in their own language), then a save (save false: the caller saves - the daily tick).
        /// False when it was not concealed or this is not the server.
        /// </summary>
        public static bool Reveal(Member m, string trait, string how, bool save = true)
        {
            if (m == null || !ScRegistry.Loaded || !ScTraits.Conceals(m, trait)) return false;
            string name = trait;
            for (int i = 0; i < m.Traits.Count; i++)
                if (string.Equals(m.Traits[i], trait, StringComparison.OrdinalIgnoreCase)) { name = m.Traits[i]; break; }
            m.Revealed.Add(name);
            revealedCount++;
            ScLog.Out("hidden trait: " + m.Name + " (id " + m.Id + ")'s " + name + " is revealed - " + how);
            try
            {
                using (ScRegistry.Use(m))
                {
                    ScOutposts.NoteLedger(string.Format(Localization.Get(RevealKey), m.Name, ScTraits.Display(name)));
                    ScPlayers.TellCommunityKey(RevealKey, "", m.Name, ScCommunity.LocArg("scTrait" + name));
                }
            }
            catch (Exception e)
            {
                ScLog.Once("hidden-reveal-tell", e);
            }
            if (save) ScRegistry.SaveAtomic();
            return true;
        }

        /// <summary>Reveals every concealed trait of hers (Bond, days, the console). How many.</summary>
        public static int RevealAll(Member m, string how, bool save = true)
        {
            if (m == null) return 0;
            int n = 0;
            foreach (string t in new List<string>(m.Traits))
                if (ScTraits.Conceals(m, t) && Reveal(m, t, how, false)) n++;
            if (n > 0 && save) ScRegistry.SaveAtomic();
            return n;
        }

        /// <summary>The console's conceal: the trait is hidden again (its buff comes off a loaded body). False when not revealed.</summary>
        public static bool Conceal(Member m, string trait)
        {
            if (m == null || !ScRegistry.Loaded || !ScTraits.IsHidden(trait)) return false;
            int at = m.Revealed.FindIndex(x => string.Equals(x, trait, StringComparison.OrdinalIgnoreCase));
            if (at < 0) return false;
            m.Revealed.RemoveAt(at);
            EntityAlive npc = ScCommunity.FindNpc(m.Id);
            string buff = ScTraits.BuffName(trait);
            if (npc != null && npc.Buffs != null && npc.Buffs.HasBuff(buff)) npc.Buffs.RemoveBuff(buff);
            ScLog.Out("hidden trait: " + m.Name + " (id " + m.Id + ")'s " + trait + " is concealed again (console)");
            ScRegistry.SaveAtomic();
            return true;
        }

        /// <summary>
        /// The daily tick's reveal paths (and Tick's Bond): her days as a member, her Bond, a Medicine specialist at home for a trait
        /// with medicreveal=.
        /// </summary>
        private static void CheckReveals(Member m, int day, bool save)
        {
            if (!HasConcealed(m)) return;
            if (ScConfig.HiddenRevealDays > 0 && day - m.JoinDay >= ScConfig.HiddenRevealDays)
            {
                RevealAll(m, (day - m.JoinDay) + " days a member (HiddenRevealDays " + ScConfig.HiddenRevealDays + ")", save);
                return;
            }
            if (ScConfig.HiddenRevealBond > 0 && ScBond.MoodTerm(m) >= ScConfig.HiddenRevealBond)
            {
                RevealAll(m, "she confides: Bond " + ScBond.MoodTerm(m) + " (HiddenRevealBond " + ScConfig.HiddenRevealBond + ")", save);
                return;
            }
            foreach (string t in new List<string>(m.Traits))
            {
                if (!ScTraits.Conceals(m, t)) continue;
                TraitDef d = ScTraits.Find(t);
                if (d == null || d.MedicReveal <= 0) continue;
                Member medic = MedicAtHome(m, d.MedicReveal);
                if (medic != null) Reveal(m, t, medic.Name + " (Medicine " + medic.SpecLevel + ") knows the signs (medicreveal " + d.MedicReveal + ")", save);
            }
        }

        /// <summary>The best Medicine specialist at home other than her, of at least these stars (never a Squeamish one), or null.</summary>
        private static Member MedicAtHome(Member her, int stars)
        {
            Member best = null;
            foreach (Member o in ScRegistry.Members.Values)
            {
                if (ReferenceEquals(o, her) || o.Specialty != Specialty.Medicine || !o.IsHome || o.Status == MemberStatus.OnRun) continue;
                if (!ScTraitEffects.CanBeMedic(o) || o.SpecLevel < stars) continue;
                if (best == null || o.SpecLevel > best.SpecLevel) best = o;
            }
            return best;
        }

        /// <summary>
        /// ScTicker, every second in each community's pass: her Bond reaching HiddenRevealBond reveals at once ("as she confides"),
        /// checked every 5 s per community. The server only.
        /// </summary>
        public static void Tick(World w, EntityPlayer player)
        {
            try
            {
                if (!ScRegistry.Loaded || !ScConfig.HiddenTraits || ScConfig.HiddenRevealBond <= 0) return;
                int cid = ScRegistry.CurrentId;
                float now = Time.unscaledTime, next;
                if (nextTick.TryGetValue(cid, out next) && now < next) return;
                nextTick[cid] = now + TickSeconds;
                List<Member> due = null;
                foreach (Member m in ScRegistry.Members.Values)
                    if (ScBond.MoodTerm(m) >= ScConfig.HiddenRevealBond && HasConcealed(m)) (due ?? (due = new List<Member>())).Add(m);
                if (due == null) return;
                foreach (Member m in due)
                    RevealAll(m, "she confides: Bond " + ScBond.MoodTerm(m) + " (HiddenRevealBond " + ScConfig.HiddenRevealBond + ")", true);
            }
            catch (Exception e)
            {
                ScLog.Once("hidden-tick", e);
            }
        }

        /// <summary>
        /// A player opens her inventory (the host's own: Patches_MemberInv's OpenContainer prefix; a remote player's: ScAmmo's
        /// remote-open postfix, once SCore granted the session): a concealed thief (steal=) holding something she took - in her
        /// inventory window or her bag - is found out. The server only. Never throws.
        /// </summary>
        public static void OnInventoryOpened(int npcId)
        {
            try
            {
                if (!ScRegistry.Loaded || !ScConfig.HiddenTraits) return;
                Member m = ScRegistry.GetMember(npcId);
                if (m == null || m.Stolen.Count == 0) return;
                string trait = null;
                for (int i = 0; i < m.Traits.Count && trait == null; i++)
                {
                    TraitDef d = ScTraits.Find(m.Traits[i]);
                    if (d != null && d.StealChance > 0f && ScTraits.Conceals(m, m.Traits[i])) trait = m.Traits[i];
                }
                if (trait == null) return;
                World w = ScCommunity.World;
                EntityAlive e = w != null ? w.GetEntity(npcId) as EntityAlive : null;
                string found = e != null ? Holds(e, m) : null;
                if (found == null) return;
                Reveal(m, trait, "the player found " + found + " in " + ScMedic.Her(m) + " pack", true);
            }
            catch (Exception e)
            {
                ScLog.Once("hidden-inventory", e);
            }
        }

        /// <summary>The name of an item she took that her inventory window or her bag still holds, or null.</summary>
        private static string Holds(EntityAlive e, Member m)
        {
            string s = HoldsIn(ScNpc.Items(e), m);
            if (s == null && e.bag != null && e.bag.ItemGrid != null) s = HoldsIn(e.bag.ItemGrid.items, m);
            return s;
        }

        private static string HoldsIn(ItemStack[] items, Member m)
        {
            if (items == null) return null;
            foreach (ItemStack s in items)
            {
                if (s == null || s.IsEmpty() || s.itemValue == null || s.itemValue.ItemClass == null) continue;
                string n = s.itemValue.ItemClass.GetItemName();
                for (int i = 0; i < m.Stolen.Count; i++)
                    if (string.Equals(m.Stolen[i], n, StringComparison.OrdinalIgnoreCase)) return n;
            }
            return null;
        }

        // ------------------------------------------------------------------ the daily tick ----

        /// <summary>
        /// ScDaily.Run, once per rollover into this day, before the stockpile's consumption (in the community's scope): every
        /// member's expired mood terms go; then (HiddenTraits on) a drinker drinks or withdraws, a thief may steal, and the reveal
        /// paths run. The day's lines go into summary; ScDaily.Run saves after. The server only. Never throws.
        /// </summary>
        public static void Daily(int day, StringBuilder summary)
        {
            if (!ScRegistry.Loaded) return;
            World w = ScCommunity.World;
            GameRandom rnd = w != null ? w.GetGameRandom() : null;
            foreach (Member m in new List<Member>(ScRegistry.Members.Values))     // a copy: a theft or a tell never sees the roster change under it
            {
                // the H1 review (3): per member - one member's fault never skips the rest of the roster's day
                try
                {
                    PruneMoodMods(m, day);
                    if (!ScConfig.HiddenTraits) continue;
                    for (int i = 0; i < m.Traits.Count; i++)
                    {
                        TraitDef t = ScTraits.Find(m.Traits[i]);
                        if (t == null) continue;
                        if (t.DrinkEvery > 0) Drink(m, t, day, summary, false);
                        if (t.StealChance > 0f && CanSteal(m) && ScTraitEffects.Rand01(rnd) < t.StealChance) Steal(m, t, summary, false);
                    }
                    CheckReveals(m, day, false);
                }
                catch (Exception e)
                {
                    ScLog.Once("hidden-daily-" + e.GetType().Name, e);
                }
            }
        }

        /// <summary>A thief steals only as a resident at home who is not missing.</summary>
        private static bool CanSteal(Member m)
        {
            return m.Status == MemberStatus.Resident && !ScMissing.IsMissing(m);
        }

        /// <summary>
        /// The H1 review: a log line about her hidden trait - at Verbose while it is concealed (the F1 console of a single player or a
        /// listen host shows Out lines and would give her away; sc traits hidden still shows it to an admin), at Out once it is known.
        /// Reveals always log at Out.
        /// </summary>
        private static void Say(Member m, string trait, string line)
        {
            if (ScTraits.Conceals(m, trait)) ScLog.Verbose(line);
            else ScLog.Out(line);
        }

        private static void Line(StringBuilder summary, string key, params object[] args)
        {
            if (summary == null) return;
            if (summary.Length > 0) summary.Append(' ');
            summary.Append(string.Format(Localization.Get(key), args));
        }

        /// <summary>
        /// A drinker's day (drinkevery=): only as a resident at home who is not missing (decision 12: away, her clock waits). A round
        /// of drinks poured since her last drink counts as hers (decision 13). Due: 1 Luxury from the stockpile; none: a withdrawal
        /// day - her mood term (withdrawal=) and her aim (withdrawalaim=) until the next rollover, and her trait revealed (its own
        /// event). The H1 review (2, the coordinator's decision): a missed drink is one withdrawal day, then her clock restarts
        /// (DrankDay = today), so while the Luxury is out she withdraws every drinkevery days, not every day. forced (the console):
        /// due now, wherever she is. True when she drank or withdrew.
        /// </summary>
        internal static bool Drink(Member m, TraitDef t, int day, StringBuilder summary, bool forced)
        {
            if (!forced && (m.Status != MemberStatus.Resident || ScMissing.IsMissing(m))) return false;     // the H1 review: not while missing
            Community c = ScRegistry.Community;
            if (c.DrinksDay >= 0 && c.DrinksDay > m.DrankDay && c.DrinksDay <= day) m.DrankDay = c.DrinksDay;
            if (m.DrankDay < 0 && !forced) { m.DrankDay = day; return false; }
            if (!forced && day - m.DrankDay < t.DrinkEvery) return false;
            string lux = Localization.Get(ScNames.LocKey(Resource.Luxury));
            if (c.Get(Resource.Luxury) > 0)
            {
                c.Add(Resource.Luxury, -1);
                m.DrankDay = day;
                drinks++;
                Say(m, t.Name, "hidden trait: " + m.Name + " (" + t.Name + (ScTraits.Conceals(m, t.Name) ? ", hidden" : "") + ") drank 1 Luxury - "
                               + c.Get(Resource.Luxury) + " left");
                if (!ScTraits.Conceals(m, t.Name)) Line(summary, "scHiddenDrank", m.Name, lux);
                return true;
            }
            withdrawals++;
            m.DrankDay = day;                    // the H1 review (2): one withdrawal day, then her clock restarts
            AddMoodMod(m, WhyWithdrawal, t.Name, t.WithdrawalMood, day + 1);
            ScLog.Out("hidden trait: " + m.Name + " (" + t.Name + ") finds no Luxury to drink - withdrawal until day " + (day + 1) + ": mood "
                      + t.WithdrawalMood + ", aim error x" + t.WithdrawalAim.ToString("0.##", CultureInfo.InvariantCulture));
            Reveal(m, t.Name, "her first withdrawal (no Luxury to drink)", false);
            Line(summary, "scHiddenWithdrawal", m.Name, lux);
            return true;
        }

        /// <summary>
        /// A theft (steal=): with the home zone and her body loaded, one item of the first kind in StealOrder that a zone crate holds
        /// (no quality items) into her own pack - findable in her inventory (decision 3); otherwise one stockpile unit of the first
        /// kind in StealOrder in stock just goes. Her stealreveal-th theft reveals the trait. The day's line names her once she is
        /// known, else only what went missing (decision 14). True when something was taken.
        /// </summary>
        internal static bool Steal(Member m, TraitDef t, StringBuilder summary, bool forced)
        {
            EntityAlive npc = ScCommunity.FindNpc(m.Id);
            string what = null, itemName = null;
            // the H1 review (1): never into her pack while somebody has it open (or 0-XNPCCore's trade reads it): a remote copy is
            // written back over every slot and an open grid gets no notice. Every SC writer to a member's window holds off then
            // (ScAmmo.IsWindowOpen); the theft is a stockpile unit instead
            bool windowOpen = npc != null && ScNpc.UsesWindow(npc) && ScAmmo.IsWindowOpen(npc.entityId);
            if (npc != null && !npc.IsDead() && ScZone.HomeLoaded && !windowOpen)
            {
                foreach (Resource r in StealOrder)
                {
                    Resource want = r;
                    ItemStack one;
                    Vector3i box;
                    if (!ScStorage.TakeOneWhere(iv => iv.ItemClass != null && ScCategories.Is(iv.ItemClass, want), out one, out box) || one == null) continue;
                    ScNpc.AddItem(npc, one.Clone());
                    itemName = one.itemValue.ItemClass.GetItemName();
                    what = one.itemValue.ItemClass.GetLocalizedItemName();
                    m.Stolen.Add(itemName);
                    while (m.Stolen.Count > StolenKeep) m.Stolen.RemoveAt(0);
                    theftsItem++;
                    Say(m, t.Name, "hidden trait: " + m.Name + " (" + t.Name + (ScTraits.Conceals(m, t.Name) ? ", hidden" : "") + ") took 1 " + itemName
                                   + " from the crate at " + box + " into " + ScMedic.Her(m) + " pack" + (forced ? " (console)" : ""));
                    break;
                }
            }
            bool unit = false;
            if (what == null)
            {
                Community c = ScRegistry.Community;
                foreach (Resource r in StealOrder)
                {
                    if (c.Get(r) <= 0) continue;
                    c.Add(r, -1);
                    what = Localization.Get(ScNames.LocKey(r));
                    unit = true;
                    theftsUnit++;
                    Say(m, t.Name, "hidden trait: " + m.Name + " (" + t.Name + (ScTraits.Conceals(m, t.Name) ? ", hidden" : "") + ") took 1 " + r
                                   + " from the stockpile (" + (npc == null ? "her body not loaded" : windowOpen ? "her inventory is open" : "the home zone not loaded or no such item in a crate") + ")"
                                   + (forced ? " (console)" : ""));
                    break;
                }
            }
            if (what == null)
            {
                theftsNone++;
                Say(m, t.Name, "hidden trait: " + m.Name + " (" + t.Name + ") found nothing to take (no Luxury, Meds or Ammo in the crates or the stockpile)");
                return false;
            }
            m.Thefts++;
            if (t.StealReveal > 0 && m.Thefts >= t.StealReveal) Reveal(m, t.Name, "her theft number " + m.Thefts + " (stealreveal " + t.StealReveal + ")", false);
            bool known = !ScTraits.Conceals(m, t.Name);
            if (unit) { if (known) Line(summary, "scHiddenTookUnit", m.Name, what); else Line(summary, "scHiddenMissingUnit", what); }
            else { if (known) Line(summary, "scHiddenTookItem", m.Name, what); else Line(summary, "scHiddenMissingItem", what); }
            return true;
        }

        // ------------------------------------------------------------------ mood and aim ----

        /// <summary>Puts a timed term on her mood, replacing one with the same why and trait. Until: gone at the rollover into that day.</summary>
        public static void AddMoodMod(Member m, string why, string trait, int amount, int until)
        {
            if (m == null) return;
            for (int i = 0; i < m.MoodMods.Count; i++)
            {
                MoodMod x = m.MoodMods[i];
                if (string.Equals(x.Why, why, StringComparison.OrdinalIgnoreCase) && string.Equals(x.Trait, trait ?? "", StringComparison.OrdinalIgnoreCase))
                {
                    x.Amount = amount;
                    x.Until = Math.Max(x.Until, until);
                    return;
                }
            }
            m.MoodMods.Add(new MoodMod { Why = why ?? "", Trait = trait ?? "", Amount = amount, Until = until });
        }

        /// <summary>The rollover into this day: her terms that end today go.</summary>
        public static void PruneMoodMods(Member m, int day)
        {
            if (m != null && m.MoodMods.Count > 0) m.MoodMods.RemoveAll(x => x.Until <= day);
        }

        /// <summary>
        /// ScMorale.Recompute: her timed terms, plus a round of drinks' extra lift (drinksmult= of her traits: Alcoholic 2 = the round's
        /// morale once more) while it lasts. A read; any machine (a client's terms are the server's, less a concealed trait's).
        /// </summary>
        public static int MoodTerm(Member m)
        {
            if (m == null) return 0;
            int v = 0;
            for (int i = 0; i < m.MoodMods.Count; i++) v += m.MoodMods[i].Amount;
            if (!ScConfig.HiddenTraits) return v;
            float mult = 1f;
            for (int i = 0; i < m.Traits.Count; i++) { TraitDef t = ScTraits.Find(m.Traits[i]); if (t != null) mult *= t.DrinksMult; }
            if (mult != 1f)
            {
                int bonus = ScActivities.MoraleBonus();
                if (bonus != 0) v += Mathf.RoundToInt(bonus * (mult - 1f));
            }
            return v;
        }

        /// <summary>ScTraitEffects.AimMult: a withdrawal day's aim error (withdrawalaim= of the trait behind it); 1 otherwise.</summary>
        public static float AimMult(Member m)
        {
            float f = 1f;
            if (m == null || m.MoodMods.Count == 0 || !ScConfig.HiddenTraits) return f;
            for (int i = 0; i < m.MoodMods.Count; i++)
            {
                MoodMod x = m.MoodMods[i];
                if (!string.Equals(x.Why, WhyWithdrawal, StringComparison.OrdinalIgnoreCase)) continue;
                TraitDef t = ScTraits.Find(x.Trait);
                if (t != null) f *= t.WithdrawalAim;
            }
            return f;
        }

        /// <summary>The community window's mood line: " - Withdrawal -10" per term shown (never a concealed trait's), "" for none.</summary>
        public static string MoodSuffix(Member m)
        {
            if (m == null || m.MoodMods.Count == 0) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < m.MoodMods.Count; i++)
            {
                MoodMod x = m.MoodMods[i];
                if (x.Amount == 0 || (x.Trait.Length > 0 && ScTraits.Conceals(m, x.Trait))) continue;
                string key = "scMoodMod_" + x.Why;
                string label = Localization.Get(key);
                if (string.IsNullOrEmpty(label) || label == key) label = x.Why;
                sb.Append(" - ").Append(label).Append(' ').Append(x.Amount > 0 ? "+" : "").Append(x.Amount.ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ the save (ScRegistry) ----

        /// <summary>revealed=: the hidden traits the community knows, or null for none.</summary>
        public static string EncodeRevealed(Member m)
        {
            if (m == null || m.Revealed.Count == 0) return null;
            return string.Join(",", m.Revealed.ConvertAll(Token).ToArray());
        }

        public static void DecodeRevealed(Member m, string val)
        {
            m.Revealed.Clear();
            if (string.IsNullOrEmpty(val)) return;
            foreach (string s in val.Split(','))
            {
                string t = s.Trim();
                if (t.Length > 0 && !ScTraits.IsRevealed(m, t)) m.Revealed.Add(t);
            }
        }

        /// <summary>
        /// moodmods=why:trait:amount:until,... or null for none. forClients: a concealed trait's terms are left out (the client's
        /// mood is the server's number anyway; the terms only name what is shown).
        /// </summary>
        public static string EncodeMoodMods(Member m, bool forClients)
        {
            if (m == null || m.MoodMods.Count == 0) return null;
            var parts = new List<string>();
            foreach (MoodMod x in m.MoodMods)
            {
                if (forClients && x.Trait.Length > 0 && ScTraits.Conceals(m, x.Trait)) continue;
                parts.Add(Token(x.Why) + ":" + Token(x.Trait) + ":" + x.Amount.ToString(CultureInfo.InvariantCulture) + ":" + x.Until.ToString(CultureInfo.InvariantCulture));
            }
            return parts.Count > 0 ? string.Join(",", parts.ToArray()) : null;
        }

        public static void DecodeMoodMods(Member m, string val)
        {
            m.MoodMods.Clear();
            if (string.IsNullOrEmpty(val)) return;
            foreach (string part in val.Split(','))
            {
                string[] f = part.Split(':');
                int amount, until;
                if (f.Length != 4 || f[0].Trim().Length == 0
                    || !int.TryParse(f[2].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out amount)
                    || !int.TryParse(f[3].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out until)) continue;
                m.MoodMods.Add(new MoodMod { Why = f[0].Trim(), Trait = f[1].Trim(), Amount = Math.Max(-100, Math.Min(100, amount)), Until = until });
            }
        }

        /// <summary>hstate=drank:N,thefts:N,stolen:item|item - the server's bookkeeping, or null when there is none. Never to a client.</summary>
        public static string EncodeState(Member m)
        {
            if (m == null) return null;
            var parts = new List<string>();
            if (m.DrankDay >= 0) parts.Add("drank:" + m.DrankDay.ToString(CultureInfo.InvariantCulture));
            if (m.Thefts > 0) parts.Add("thefts:" + m.Thefts.ToString(CultureInfo.InvariantCulture));
            if (m.Stolen.Count > 0) parts.Add("stolen:" + string.Join("|", m.Stolen.ConvertAll(Token).ToArray()));
            return parts.Count > 0 ? string.Join(",", parts.ToArray()) : null;
        }

        public static void DecodeState(Member m, string val)
        {
            m.DrankDay = -1;
            m.Thefts = 0;
            m.Stolen.Clear();
            if (string.IsNullOrEmpty(val)) return;
            foreach (string part in val.Split(','))
            {
                int colon = part.IndexOf(':');
                if (colon <= 0) continue;
                string k = part.Substring(0, colon).Trim(), v = part.Substring(colon + 1).Trim();
                int n;
                switch (k)
                {
                    case "drank": if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) m.DrankDay = Math.Max(-1, n); break;
                    case "thefts": if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) m.Thefts = Math.Max(0, n); break;
                    case "stolen":
                        foreach (string s in v.Split('|')) if (s.Trim().Length > 0 && m.Stolen.Count < StolenKeep) m.Stolen.Add(s.Trim());
                        break;
                }
            }
        }

        /// <summary>A name as one token of these keys: none of , : | = ; or a line break.</summary>
        private static string Token(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s) if (ch != ',' && ch != ':' && ch != '|' && ch != '=' && ch != ';' && ch != '\r' && ch != '\n') sb.Append(ch);
            return sb.ToString().Trim();
        }

        // ------------------------------------------------------------------ the console ----

        /// <summary>sc traits &lt;member&gt;: her hidden-trait state in one line.</summary>
        public static string StateLine(Member m)
        {
            if (m == null) return "";
            var sb = new StringBuilder("hidden: ");
            bool any = false;
            foreach (string t in m.Traits)
            {
                TraitDef d = ScTraits.Find(t);
                if (d == null || d.Hidden <= 0) continue;
                if (any) sb.Append("; ");
                any = true;
                sb.Append(t).Append(ScTraits.Conceals(m, t) ? " [hidden]" : " [revealed]");
                if (d.StealChance > 0f)
                    sb.Append(", thefts ").Append(m.Thefts).Append(d.StealReveal > 0 ? " (reveals at " + d.StealReveal + ")" : "")
                      .Append(", took [").Append(string.Join(",", m.Stolen.ToArray())).Append(']');
                if (d.DrinkEvery > 0)
                    sb.Append(", last drink day ").Append(m.DrankDay).Append(" (every ").Append(d.DrinkEvery).Append(" days)");
                if (d.MedicReveal > 0) sb.Append(", a medic of ").Append(d.MedicReveal).Append("+ stars at home reveals it");
            }
            if (!any) sb.Append("none");
            int today = ScRegistry.Community != null && ScRegistry.Community.LastDay >= 0 ? ScRegistry.Community.LastDay : ScCommunity.Today;
            sb.Append("; joined day ").Append(m.JoinDay)
              .Append(ScConfig.HiddenRevealDays > 0 ? " (the days reveal at day " + (m.JoinDay + ScConfig.HiddenRevealDays) + ", today " + today + ")" : "")
              .Append(", Bond ").Append(ScBond.MoodTerm(m)).Append(ScConfig.HiddenRevealBond > 0 ? " (reveals at " + ScConfig.HiddenRevealBond + ")" : "");
            if (m.MoodMods.Count > 0)
            {
                sb.Append("; mood terms");
                foreach (MoodMod x in m.MoodMods) sb.Append(' ').Append(x.Why).Append('/').Append(x.Trait).Append(' ').Append(x.Amount).Append(" until day ").Append(x.Until);
            }
            sb.Append("; mood term now ").Append(MoodTerm(m)).Append(", aim error x").Append(AimMult(m).ToString("0.##", CultureInfo.InvariantCulture));
            return sb.ToString();
        }
    }
}
#endif
