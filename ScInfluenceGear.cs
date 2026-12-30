using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SurvivorCommunity
{
    // round IN3, 2026-11-29: a member's own gear costs Influence - the user's decision 14, the Influence plan's section 3c (the per-slot
    // entitlement record; weapons and armor, tools out):
    // - Her ENTITLEMENT per slot (ScHanded's order: ranged, melee, head, chest, hands, feet) is the score of what she joined with,
    //   recorded where round wq1 records her weapons' qualities (ScCommunity.Admit, ScEncJoin.JoinArriving, the band join: RecordOnJoin,
    //   from the body). A member from before IN3 (or one who joined with no body) gets hers the first time it is needed (Ensure), from her
    //   current gear that no player handed her - a slot holding a handed item (ScHanded) or a Wardrobe pick counts 0 (it is the player's).
    // - Her SHORTFALL on a slot is max(0, entitlement - the score of what she has there now). A change costs InfluenceGearFactor (2) x
    //   (shortfall after - shortfall before) when that is positive; otherwise it is free - a swap for something as good or better, or
    //   any change on a slot she joined bare. Paying settles it: her entitlement drops to the new score (she agreed to the trade).
    // - Scores (section 1e): a weapon tier x 10 + quality (tier: ScEncRequests.TierOf - a WotA or EFTX roll-list
    //   weapon's own tier, its T tags, its name, ScLoadout.LevelOf, value bands); armor 3 x quality + 4 x class (light
    //   0, medium 1, heavy 2: vanilla's lightArmor / mediumArmor / heavyArmor tags), 3-26 a piece. An empty slot is 0.
    //   A quality of 1-6 (an item with no quality counts 1).
    // - Charged paths: the member panel's RANGED, MELEE and armor slots (ScMemberEquip.Drop / Take, the check phase after Gate and the
    //   slot's own refusals; charged after the change is made, in the same op) and ScArms.Keep (Voice Control's "use X", 0-XNPCCore's
    //   AnyWeapon, the weapon dialog). Not charged: tools, her pack and bag, the console, the Wardrobe, her death.
    // - The panel's two presses (member.gearquote, db1's Disband pattern): the first press asks the server what the change costs
    //   (Answer: free - the panel makes it at once; charged - the quote's words, "do it again within 5 seconds"; short - refused with the
    //   shortfall); the second press, within 5 s, sends the change with the quoted cost as its ceiling, and the server refuses when the
    //   cost rose (Check: the new cost travels back so the next press can pay it). A change sent with no quote (ceiling 0) that costs
    //   something answers the quote's words the same way.
    // - Keep runs off the swap event after the NPC already holds the item: it cannot ask twice. It charges the player who gave the
    //   order when they can pay (told how much); otherwise it refuses before anything changes - the weapon stays held, not kept, her own
    //   stays in the pair - and tells them why (KeepRefusal). Nobody to charge, or a player of another community: refused the same way.
    // - The record: [member] own=slot:score:item:quality,... (own=none: recorded, nothing), never to a client (ScRegistry, beside wq=).
    // Server (the host), main thread.

    /// <summary>Round IN3: a member's gear entitlement, the gear score and what a change of her own gear costs (see the file's top).</summary>
    public static class ScInfluenceGear
    {
        /// <summary>Round IN3: what she has (or joined with) on one slot - the score, the item's name ("" none) and its quality (0 none).</summary>
        public sealed class Own
        {
            public int Score;
            public string Item = "";
            public int Quality;

            public Own Clone() { return new Own { Score = Score, Item = Item, Quality = Quality }; }
        }

        /// <summary>Round IN3: one change of one slot, priced - her entitlement, the scores before and after, what she would have, the cost.</summary>
        public sealed class Quote
        {
            public int Slot;
            public int Ent;
            public int Before;
            public int After;
            public int Cost;
            /// <summary>What she has on the slot after the change (her entitlement becomes it when the change is paid).</summary>
            public Own Next = new Own();
            /// <summary>Her name (the words).</summary>
            public string Name = "";
        }

        public const int Slots = ScHanded.Count;
        internal static readonly string[] SlotKeys = ScHanded.Keys;

        // ---- the words (Config/Localization.csv): {0} is always the cost ----
        public const string KeyQuote = "scIn3GearQuote", KeyRose = "scIn3GearRose", KeyShort = "scIn3GearShort", TellPaid = "scIn3GearPaid",
                            TellKeepShort = "scIn3KeepShort", TellKeepPaid = "scIn3KeepPaid", TellKeepNotYours = "scIn3KeepNotYours";
        /// <summary>
        /// Round IN3 (review m2): a charged change asked for by an older (IN2) client, which can never send the quoted cost - formatted on
        /// the server (that client has no such row) with the cost {0} and her name {1}.
        /// </summary>
        public const string KeyUpdate = "scIn3GearUpdate";
        /// <summary>Round IN3 (review m3): a charged keep from an automatic swap (0-XNPCCore's AnyWeapon) - the leader is told to use her panel.</summary>
        public const string TellKeepAuto = "scIn3KeepAuto";

        /// <summary>
        /// Round IN3 (review m2): the maxCost ScActionsGear passes for a remote request from an older client (fewer ints than an IN3 client
        /// sends): Check refuses a charged change with the update words (KeyUpdate) and no cost hint; a free change goes through as before.
        /// </summary>
        public const int OldClient = -1;

        private static readonly FastTags<TagGroup.Global> HeavyTag = FastTags<TagGroup.Global>.Parse("heavyArmor");
        private static readonly FastTags<TagGroup.Global> MediumTag = FastTags<TagGroup.Global>.Parse("mediumArmor");

        // ------------------------------------------------------------------ the scores ----

        private static int Q(int q) { return Math.Max(1, Math.Min(6, q)); }

        /// <summary>A weapon's score: tier x 10 + quality (1-6).</summary>
        internal static int WeaponScore(int tier, int quality) { return Math.Max(0, tier) * 10 + Q(quality); }

        /// <summary>An armor piece's score: 3 x quality (1-6) + 4 x class (light 0, medium 1, heavy 2): 3 to 26.</summary>
        internal static int ArmorScore(int quality, int armorClass) { return 3 * Q(quality) + 4 * Math.Max(0, Math.Min(2, armorClass)); }

        /// <summary>A piece's armor class: 2 heavyArmor, 1 mediumArmor, else 0 (light, or a cosmetic piece).</summary>
        internal static int ArmorClass(ItemClass ic)
        {
            if (ic == null) return 0;
            if (ic.HasAnyTags(HeavyTag)) return 2;
            if (ic.HasAnyTags(MediumTag)) return 1;
            return 0;
        }

        /// <summary>The score of this item on slot (a weapon slot or an armor slot); 0 for nothing.</summary>
        internal static int ScoreOf(int slot, ItemClass ic, int quality)
        {
            if (ic == null) return 0;
            int q = ic.HasQuality ? Q(quality) : 1;
            return slot <= ScHanded.Melee ? WeaponScore(ScEncRequests.TierOf(ic), q) : ArmorScore(q, ArmorClass(ic));
        }

        /// <summary>
        /// What a change costs: InfluenceGearFactor x (her shortfall after - her shortfall before) when positive, else 0 - the shortfall being
        /// max(0, entitlement - score). Long math (no overflow).
        /// </summary>
        internal static int Cost(int ent, int before, int after)
        {
            long d = (long)Math.Max(0, ent - after) - Math.Max(0, ent - before);
            if (d <= 0) return 0;
            long c = d * Math.Max(0, ScConfig.InfluenceGearFactor);
            return c >= int.MaxValue ? int.MaxValue : (int)c;
        }

        // ------------------------------------------------------------------ what she has ----

        /// <summary>
        /// What she has on slot now - the pair weapon of that half (her pair: the body's, else her record's; its quality: the exact item a
        /// player handed her, else the copy she carries, else her recorded one, else 1) or the armor piece her look wears there. npc may be
        /// null (her record alone). Never null.
        /// </summary>
        internal static Own Now(EntityAlive npc, Member m, int slot)
        {
            var o = new Own();
            if (m == null || slot < 0 || slot >= Slots) return o;
            if (slot <= ScHanded.Melee)
            {
                bool ranged = slot == ScHanded.Ranged;
                Loadout cur = (npc != null && ScXnpc.IsBody(npc) ? ScLoadout.Current(npc) : null) ?? m.Loadout;
                string item = cur != null ? cur.Of(ranged) : null;
                if (string.IsNullOrEmpty(item) || Loadout.IsNoRanged(item)) return o;
                ItemClass ic = ItemClass.GetItemClass(item, true);
                if (ic == null) { o.Item = item; return o; }        // not an item in this game now (a mod missing): scores 0
                int q = 0;
                ItemValue kept = ScHanded.Weapon(m, cur, ranged);
                if (kept != null) q = kept.Quality;
                if (q <= 0 && npc != null)
                {
                    ItemValue copy = ScLoadout.CopyOf(npc, item, npc.inventory != null ? npc.inventory.holdingItemItemValue : null);
                    if (copy != null && !copy.IsEmpty()) q = copy.Quality;
                }
                if (q <= 0) q = ScLoadout.RecordedQuality(m, ic.GetItemName());
                o.Item = ic.GetItemName();
                o.Quality = ic.HasQuality ? Q(q) : 1;
                o.Score = ScoreOf(slot, ic, o.Quality);
                return o;
            }
            int es = slot - ScHanded.Head;
            Look look = (npc != null && ScXnpc.IsBody(npc) ? ScLooks.Get(npc) : null) ?? m.Look;
            string worn = look != null ? look.Gear[es] ?? "" : "";
            if (worn.Length == 0 || (es >= ScClassic.First) != ScClassic.Wears(look)) return o;     // round CC1: only what is worn counts
            ItemClass aic = ItemClass.GetItemClass(worn, true);
            o.Item = worn;
            o.Quality = Q(look.Quality[es]);
            o.Score = ScoreOf(slot, aic, o.Quality);
            return o;
        }

        /// <summary>What she would have on slot with this item (a player's, from the cursor or her window); nothing for null.</summary>
        internal static Own OfItem(int slot, ItemValue iv)
        {
            var o = new Own();
            ItemClass ic = iv != null && !iv.IsEmpty() ? iv.ItemClass : null;
            if (ic == null) return o;
            o.Item = ic.GetItemName();
            o.Quality = ic.HasQuality ? Q(iv.Quality) : 1;
            o.Score = ScoreOf(slot, ic, o.Quality);
            return o;
        }

        // ------------------------------------------------------------------ the record ----

        /// <summary>
        /// A body becoming a member (ScCommunity.Admit; ScEncJoin.JoinArriving and the band join, before the body walks off): her entitlement
        /// is what she has on every slot now (Now, from the body) - all of it hers. Replaces any record. Logged.
        /// </summary>
        internal static void RecordOnJoin(Member m, EntityAlive body)
        {
            try
            {
                if (m == null || body == null || !ScRegistry.Loaded) return;
                var own = new Own[Slots];
                for (int s = 0; s < Slots; s++) own[s] = Now(body, m, s);
                m.Own = own;
                ScLog.Out("influence: " + m.Name + " (id " + m.Id + ") joined with " + Describe(own) + " - her gear entitlement (taking her below it costs Influence)");
            }
            catch (Exception e) { ScLog.Once("in3-gear-record", e); }
        }

        /// <summary>
        /// Her entitlement, recorded now when it never was (a member from before IN3, or one who joined with no body): every slot's current
        /// gear (Now) except what a player gave her - a handed item that slot still holds (ScHanded.Weapon / ScHanded.Armor) or a Wardrobe
        /// pick (the player's piece out of her pack) counts 0. Logged. Never null for a member.
        /// </summary>
        internal static Own[] Ensure(Member m, EntityAlive npc)
        {
            if (m == null) return null;
            if (m.Own != null && m.Own.Length == Slots)
            {
                for (int s = 0; s < Slots; s++) if (m.Own[s] == null) m.Own[s] = new Own();
                return m.Own;
            }
            var given = new List<string>();
            Own[] own = FromGear(m, npc, given);         // round IN4: the computation alone (HersMask reads it without recording)
            m.Own = own;
            ScLog.Out("influence: " + m.Name + " (id " + m.Id + ") had no gear entitlement on record (a member from before round IN3): "
                      + Describe(own) + (given.Count > 0 ? " - " + string.Join(", ", given.ToArray()) + " held what a player gave her (0)" : ""));
            return own;
        }

        /// <summary>Round CC1: an outfit of garments was just given to a member with a record: every piece of it is their own.</summary>
        internal static void OwnGarments(Member m, Look look)
        {
            if (m == null || look == null || m.Own == null || m.Own.Length != Slots) return;
            for (int p = ScClassic.First; p < Look.Places; p++)
            {
                var o = new Own();
                ItemClass ic = look.Gear[p].Length > 0 ? ItemClass.GetItemClass(look.Gear[p], true) : null;
                if (ic != null)
                {
                    o.Item = look.Gear[p];
                    o.Quality = Q(look.Quality[p]);
                    o.Score = ScoreOf(ScHanded.ArmorSlot(p), ic, o.Quality);
                }
                m.Own[ScHanded.ArmorSlot(p)] = o;
            }
        }

        /// <summary>
        /// Ensure's record, computed and not stored: every slot's current gear (Now) except what a player gave her (a handed item that slot
        /// still holds, a Wardrobe pick: 0, its slot key added to given when given is not null). Round IN4: split out of Ensure so HersMask
        /// can read a member from before IN3 without recording her (the record, and its log line, still come with her first charged change).
        /// </summary>
        private static Own[] FromGear(Member m, EntityAlive npc, List<string> given)
        {
            var own = new Own[Slots];
            Loadout cur = (npc != null && ScXnpc.IsBody(npc) ? ScLoadout.Current(npc) : null) ?? m.Loadout;
            Look look = (npc != null && ScXnpc.IsBody(npc) ? ScLooks.Get(npc) : null) ?? m.Look;
            for (int s = 0; s < Slots; s++)
            {
                bool players;
                if (s <= ScHanded.Melee) players = ScHanded.Weapon(m, cur, s == ScHanded.Ranged) != null;
                else players = look != null && (ScHanded.Armor(m, look, s - ScHanded.Head) != null
                                                || (npc != null && ScWardrobe.WardrobePick(npc, m, look, s - ScHanded.Head) != null));
                if (players && given != null) given.Add(SlotKeys[s]);
                own[s] = players ? new Own() : Now(npc, m, s);
            }
            return own;
        }

        // round IN4: the member panel's marks
        /// <summary>
        /// Round IN4: the slots whose change costs Influence - bit s (ScHanded's order) set when taking off what slot s holds, or swapping it
        /// for something worse, would cost (IsHers: exactly Cost's rule, whatever item stands there - her own, or a better one handed over it).
        /// The member panel marks those. Her record when she has one; a member from before IN3 is read as Ensure would record her (FromGear),
        /// without recording her. 0 with Influence off, with member gear free (InfluenceGearFactor 0), or for no member. Server (the host),
        /// main thread; never throws.
        /// Round IN4 (review m1): it was the same item name as her entitlement only, so a better gun handed over hers showed no mark although
        /// taking it off cost her whole entitlement.
        /// </summary>
        internal static int HersMask(Member m, EntityAlive npc)
        {
            try
            {
                if (m == null || !ScInfluence.On || ScConfig.InfluenceGearFactor <= 0 || !ScRegistry.Loaded) return 0;
                Own[] own = m.Own != null && m.Own.Length == Slots ? m.Own : FromGear(m, npc, null);
                int mask = 0;
                for (int s = 0; s < Slots; s++)
                {
                    Own e = own[s];
                    if (e == null || e.Score <= 0) continue;
                    if (IsHers(e, Now(npc, m, s))) mask |= 1 << s;
                }
                return mask;
            }
            catch (Exception ex)
            {
                ScLog.Once("in4-hers-mask", ex);
                return 0;
            }
        }

        /// <summary>
        /// Round IN4 (review m1): emptying the slot would cost - Cost(entitlement, what it holds now, nothing) above 0, which is exactly when
        /// any worse change costs too (both scores above 0 with member gear charged). The item's name plays no part, as in Cost.
        /// </summary>
        internal static bool IsHers(Own ent, Own now)
        {
            return ent != null && now != null && Cost(ent.Score, now.Score, 0) > 0;
        }

        /// <summary>The record in words for the log: "ranged gunX Q4 (24), head armorY Q3 (9)" ("nothing" when every slot is 0).</summary>
        internal static string Describe(Own[] own)
        {
            var sb = new StringBuilder();
            for (int s = 0; own != null && s < own.Length && s < Slots; s++)
            {
                Own o = own[s];
                if (o == null || (o.Score <= 0 && string.IsNullOrEmpty(o.Item))) continue;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(SlotKeys[s]).Append(' ').Append(o.Item).Append(" Q").Append(o.Quality).Append(" (").Append(o.Score).Append(')');
            }
            return sb.Length > 0 ? sb.ToString() : "nothing";
        }

        /// <summary>own= as the save writes it: slot:score:item:quality for each slot with something, by slot; "none" when recorded with nothing; null when not recorded.</summary>
        internal static string Encode(Member m)
        {
            if (m == null || m.Own == null) return null;
            var sb = new StringBuilder();
            for (int s = 0; s < Slots && s < m.Own.Length; s++)
            {
                Own o = m.Own[s];
                if (o == null || (o.Score <= 0 && string.IsNullOrEmpty(o.Item))) continue;
                string item = (o.Item ?? "").Replace(",", "").Replace(":", "");
                if (sb.Length > 0) sb.Append(',');
                sb.Append(SlotKeys[s]).Append(':').Append(Math.Max(0, o.Score).ToString(CultureInfo.InvariantCulture)).Append(':').Append(item)
                  .Append(':').Append(Math.Max(0, o.Quality).ToString(CultureInfo.InvariantCulture));
            }
            return sb.Length > 0 ? sb.ToString() : "none";
        }

        /// <summary>An own= line into her record (a part that does not read is skipped; "none": recorded, nothing).</summary>
        internal static void Read(Member m, string val)
        {
            if (m == null) return;
            var own = new Own[Slots];
            for (int s = 0; s < Slots; s++) own[s] = new Own();
            m.Own = own;
            val = (val ?? "").Trim();
            if (val.Length == 0 || val.Equals("none", StringComparison.OrdinalIgnoreCase)) return;
            foreach (string part in val.Split(','))
            {
                string[] f = part.Split(':');
                if (f.Length < 2) continue;
                int slot = Array.IndexOf(SlotKeys, f[0].Trim().ToLowerInvariant());
                int score, q = 0;
                if (slot < 0 || !int.TryParse(f[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out score) || score < 0) continue;
                if (f.Length > 3) int.TryParse(f[3].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out q);
                own[slot] = new Own { Score = score, Item = f.Length > 2 ? f[2].Trim() : "", Quality = Math.Max(0, q) };
            }
        }

        // ------------------------------------------------------------------ pricing a change ----

        /// <summary>
        /// One change of one slot priced: her entitlement there (Ensure: recorded now when it never was), what she has now (Now) and what she
        /// would have with 'after' (null: the slot left bare). Before anything changes.
        /// </summary>
        internal static Quote For(Member m, EntityAlive npc, int slot, ItemValue after)
        {
            Own[] own = Ensure(m, npc);
            int ent = own != null && slot >= 0 && slot < Slots ? own[slot].Score : 0;
            return Make(m, slot, ent, Now(npc, m, slot).Score, OfItem(slot, after));
        }

        /// <summary>A change priced from its numbers (the harness; For's core).</summary>
        internal static Quote Make(Member m, int slot, int ent, int before, Own next)
        {
            next = next ?? new Own();
            return new Quote { Slot = slot, Ent = ent, Before = before, After = next.Score, Next = next, Name = m != null ? m.Name ?? "" : "",
                               Cost = Cost(ent, before, next.Score) };
        }

        /// <summary>
        /// The check phase of a charged change (ScMemberEquip.Drop / Take): null when it may go ahead - free (no cost, Influence off), or
        /// the payer can cover the cost and it is within maxCost (the ceiling the panel's second press carries). Else the refusal's words:
        /// the shortfall when the payer cannot cover it (scIn3GearShort); the quote's words when it was sent with no quote (maxCost 0:
        /// scIn3GearQuote), or "the cost rose" when it costs more than quoted (scIn3GearRose) - with askCost the cost now, for the reply's
        /// hint (the panel's next press within 5 s pays it). Nothing is charged here.
        /// Round IN3 (review m2): maxCost OldClient (an older client, which can never send a quote) - a charged change is refused with the
        /// update words (scIn3GearUpdate, formatted here) and no askCost, whether or not the player could pay.
        /// </summary>
        internal static string Check(EntityPlayer payer, Quote q, int maxCost, out int askCost)
        {
            askCost = 0;
            if (q == null || q.Cost <= 0 || !ScInfluence.On) return null;
            if (maxCost < 0)
            {
                ScLog.Out("influence: " + ScInfluence.Who(ScPlayers.IdOf(payer)) + " asked for " + q.Name + "'s " + SlotKeys[q.Slot] + " change (" + q.Before + " -> " + q.After
                          + ", joined with " + q.Ent + ", costs " + q.Cost + ") from an older SurvivorCommunity that cannot pay: refused, told to update");
                return Text(KeyUpdate, q.Cost, q.Name);
            }
            int have, shortfall;
            if (!ScInfluenceSpend.CanPay(payer, q.Cost, out have, out shortfall))
            {
                ScLog.Out("influence: " + ScInfluence.Who(ScPlayers.IdOf(payer)) + " cannot pay " + q.Cost + " for " + q.Name + "'s " + SlotKeys[q.Slot] + " (" + q.Before + " -> " + q.After
                          + ", joined with " + q.Ent + ") - holds " + have + ", " + shortfall + " short: refused");
                return ScInfluenceSpend.ShortText(KeyShort, q.Cost, shortfall, q.Name);
            }
            if (q.Cost <= maxCost) return null;
            askCost = q.Cost;
            if (maxCost > 0) ScLog.Out("influence: " + q.Name + "'s " + SlotKeys[q.Slot] + " change costs " + q.Cost + " now, " + maxCost + " was quoted - refused (cost rose)");
            return maxCost <= 0 ? Text(KeyQuote, q.Cost, q.Name) : Text(KeyRose, q.Cost, maxCost);
        }

        /// <summary>
        /// member.gearquote's answer: Done with the cost hint (hintKey; 0 = free: the panel makes the change at once) - for a charged change
        /// with the quote's words (scIn3GearQuote); refused with the shortfall (scIn3GearShort) when the player cannot pay it.
        /// </summary>
        internal static void Answer(EntityPlayer payer, Quote q, ScActionReply reply, string hintKey)
        {
            int cost = q != null && ScInfluence.On ? q.Cost : 0;
            if (cost > 0)
            {
                int have, shortfall;
                if (!ScInfluenceSpend.CanPay(payer, cost, out have, out shortfall))
                {
                    reply.Fail(ScInfluenceSpend.ShortText(KeyShort, cost, shortfall, q.Name));
                    return;
                }
                reply.Done(Text(KeyQuote, cost, q.Name), "");
            }
            else reply.Done("", "");
            reply.SetHint(hintKey, cost);
        }

        /// <summary>
        /// The change was made (in the same op as its Check): the payer pays the cost and her entitlement on that slot drops to what she has
        /// now (paying settles it); the payer is told (tellKey: scIn3GearPaid, or Keep's scIn3KeepPaid). Free changes change nothing here.
        /// Returns what was charged. Should the charge fail after all (it cannot: nothing changes in between), the change stays made, her
        /// entitlement stays, and a warning is logged.
        /// </summary>
        internal static int Settle(EntityPlayer payer, Member m, Quote q, string route, string tellKey, params object[] tellArgs)
        {
            try
            {
                if (q == null || m == null || q.Cost <= 0 || !ScInfluence.On) return 0;
                int charged, shortfall;
                string why = m.Name + "'s " + SlotKeys[q.Slot] + " " + q.Before + " -> " + q.After + " of the " + q.Ent + " she joined with (" + route + ")";
                if (!ScInfluenceSpend.Charge(payer, q.Cost, why, out charged, out shortfall))
                {
                    ScLog.Warn("influence: " + why + " was made but " + ScInfluence.Who(ScPlayers.IdOf(payer)) + " could not be charged " + q.Cost + " (" + shortfall + " short) - free this time");
                    return 0;
                }
                Own[] own = Ensure(m, null);
                Own was = own[q.Slot].Clone();
                own[q.Slot] = q.Next.Clone();
                ScLog.Out("influence: " + m.Name + "'s " + SlotKeys[q.Slot] + " entitlement " + was.Score + " (" + was.Item + ") -> " + q.Next.Score + " ("
                          + (string.IsNullOrEmpty(q.Next.Item) ? "nothing" : q.Next.Item) + "): paid " + charged);
                if (charged > 0 && payer != null && tellKey != null)
                {
                    var a = new object[1 + (tellArgs != null ? tellArgs.Length : 0)];
                    a[0] = charged;
                    for (int i = 1; i < a.Length; i++) a[i] = tellArgs[i - 1];
                    ScCommunity.TellKey(payer, tellKey, "", a);
                }
                ScRegistry.SaveAtomic();
                return charged;
            }
            catch (Exception e)
            {
                ScLog.Once("in3-gear-settle", e);
                return 0;
            }
        }

        /// <summary>
        /// ScArms.Keep, before anything changes: null when the keep may go ahead (free, or the payer can cover the cost); else the reason for
        /// the log, and the payer (when there is one) was told why - the weapon stays held, not kept, and her own stays in her pair. Refused:
        /// a charged keep with nobody to charge, by a player of another community, or one the payer cannot cover (scIn3KeepShort: the cost,
        /// what they hold, the shortfall, her name, her own weapon's and the handed weapon's names).
        /// Round IN3 (review m3): automatic (0-XNPCCore's AnyWeapon equip: the route names no player who made the change - Keep runs only
        /// once nobody has her window open, and the payer passed is just her leader) - a charged keep is refused, the leader (payer) told to
        /// swap it through her inventory panel, which can ask the player who makes the change and charge them (scIn3KeepAuto). Free keeps go on.
        /// </summary>
        internal static string KeepRefusal(EntityPlayer payer, Member m, Quote q, string ownLabel, string newLabel, bool automatic = false)
        {
            if (q == null || q.Cost <= 0 || !ScInfluence.On) return null;
            string name = m != null ? m.Name ?? "" : "";
            if (automatic)
            {
                if (payer != null) ScCommunity.TellKey(payer, TellKeepAuto, "ui_denied", q.Cost, name, ownLabel ?? "", newLabel ?? "");
                return "it would cost " + q.Cost + " Influence (her " + SlotKeys[q.Slot] + " " + q.Before + " -> " + q.After + ", joined with " + q.Ent
                       + ") and an automatic swap cannot tell who made it - swap it through her inventory panel to pay";
            }
            if (payer == null) return "it would cost " + q.Cost + " Influence and there is no player to charge (no leader)";
            if (m != null && ScPlayers.CommunityOf(payer) != m.CommunityId)
            {
                ScCommunity.TellKey(payer, TellKeepNotYours, "ui_denied", q.Cost, name);
                return "it would cost " + q.Cost + " Influence and " + ScInfluence.Who(ScPlayers.IdOf(payer)) + " is not of her community";
            }
            int have, shortfall;
            if (ScInfluenceSpend.CanPay(payer, q.Cost, out have, out shortfall)) return null;
            ScCommunity.TellKey(payer, TellKeepShort, "ui_denied", q.Cost, have, shortfall, name, ownLabel ?? "", newLabel ?? "");
            return "it would cost " + q.Cost + " Influence (her " + SlotKeys[q.Slot] + " " + q.Before + " -> " + q.After + ", joined with " + q.Ent + ") and "
                   + ScInfluence.Who(ScPlayers.IdOf(payer)) + " holds " + have + " (" + shortfall + " short)";
        }

        /// <summary>A localized row formatted with its arguments (the row as it is should a format fail).</summary>
        internal static string Text(string key, params object[] args)
        {
            string s = Localization.Get(key) ?? key;
            if (args == null || args.Length == 0) return s;
            try { return string.Format(s, args); }
            catch (FormatException) { return s; }
        }
    }
}
