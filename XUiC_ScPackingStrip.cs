using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting;

namespace SurvivorCommunity
{
    /// <summary>
    /// The packing controls appended into vanilla's loot window (Config/XUi_InGame/windows.xml): a rect that
    /// only shows while the open container belongs to a packing station. Its buttons pack one category of
    /// the box's contents into bundles (Large first), deposit the bundles into the stockpile, or withdraw one Small.
    /// Bindings are evaluated during XML parsing, before Init and before any container is open, so every
    /// value below is non-null and "false" by default.
    /// Round MP3 (part T): every machine. The box is this machine's own open grid, so the items move here; the stockpile and
    /// the XP are the server's, asked through ScActionsStock (inline on the host: the same lines, in the same order, as before).
    /// A client's stock line is the server's copy (MP1), shown from a request's answer at once until the copy catches up.
    /// Round IN4 (Influence): the stock line ends with the player's own Influence (ScInfluenceView: the registry on the host, the server's
    /// receiver lines or a newer reply on a client); each Take button's tooltip names what it costs ({sctaketip...}); a Take's, a refund's
    /// and a deposit's line say the Influence paid, given back or earned (the reply's infpaid / infback / infearn, the server's numbers -
    /// the same as its tells). A refusal for too little Influence is the server's words with the shortfall (scIn3TakeShort).
    /// Round PK1 (the user, 2026-12-22: "make it more clear on how to deposit and take bundles"): the strip is a panel of two halves
    /// (Tools/generate_strips_ui.py draws it). ADD SUPPLIES, three numbered steps - put goods in, Pack all (new: every kind at once; one
    /// kind by its icon), Deposit - with the next one lit: {scstep2on} while the box holds goods that make a bundle, {scstep3on} while it
    /// holds bundles and nothing more to pack (not the ones a Take just put there). TAKE SUPPLIES, a line a resource: {scstock...} what the stockpile has, the Take button
    /// with its price ({sccost...}) dimmed while it can't be taken ({sctakeok...}: too few units, too little Influence, a full box -
    /// a press still says why). What the box holds is looked at when it changed (BoxSign), the figures twice a second.
    /// </summary>
    [Preserve]
    public class XUiC_ScPackingStrip : XUiController
    {
        private const float RefreshSeconds = 0.5f;
        /// <summary>Round MP3: a client shows an answer's stock line at most this long while its copy has not caught up.</summary>
        private const float PushedSeconds = 5f;
        private float nextRefresh;
        private bool visible;
        private string message = "";
        private float messageUntil;
        // round MP3: a client's stockpile figures from the server's last answer, kept until the copy changes (ScMirror.Version)
        private int[] pushed;
        private int pushedVersion;
        private float pushedUntil;
        // round PK1: what the panel shows - the stockpile, the player's Influence (-1: off or unknown), each Take's price, what each
        // kind of goods in the box would make (units), its bundles, a free slot in it
        private readonly int[] stock = new int[ScNames.ResourceCount], cost = new int[ScNames.ResourceCount], packs = new int[ScNames.ResourceCount];
        private int influence = -1, bundles, takes;      // takes: the bundles in the box that a Take put there (they don't light Deposit)
        private bool room;
        private long boxSign = -1, shownSign = -1;

        public override void Init()
        {
            base.Init();
            try
            {
                Hook("btnPackFood", () => DoPack(Resource.Food));
                Hook("btnPackMeds", () => DoPack(Resource.Meds));
                Hook("btnPackAmmo", () => DoPack(Resource.Ammo));
                Hook("btnPackMaterials", () => DoPack(Resource.Materials));
                Hook("btnPackFuel", () => DoPack(Resource.Fuel));
                Hook("btnPackWater", () => DoPack(Resource.Water));
                Hook("btnPackLuxury", () => DoPack(Resource.Luxury));
                Hook("btnTakeFood", () => DoWithdraw(Resource.Food));
                Hook("btnTakeMeds", () => DoWithdraw(Resource.Meds));
                Hook("btnTakeAmmo", () => DoWithdraw(Resource.Ammo));
                Hook("btnTakeMaterials", () => DoWithdraw(Resource.Materials));
                Hook("btnTakeFuel", () => DoWithdraw(Resource.Fuel));
                Hook("btnTakeWater", () => DoWithdraw(Resource.Water));
                Hook("btnTakeLuxury", () => DoWithdraw(Resource.Luxury));
                Hook("btnDeposit", DoDeposit);
                Hook("btnPackAll", DoPackAll);          // round PK1
            }
            catch (Exception e)
            {
                ScLog.Once("packing-strip-init", e);
            }
        }

        private void Hook(string id, Action action)
        {
            XUiController c = GetChildById(id);
            if (c == null) { ScLog.Err("packing strip: no control named '" + id + "' in windows.xml"); return; }
            c.OnPress += (s, m) => { if (m == -1) action(); };   // -1 = left mouse button (NGUI touch id)
        }

        /// <summary>The open station's storage feature, or null.</summary>
        private TEFeatureStorage Station()
        {
            try
            {
                XUiC_LootWindowGroup lg = (windowGroup != null) ? windowGroup.Controller as XUiC_LootWindowGroup : null;
                if (lg == null) return null;
                return ScStockpile.StationOf(lg.te);
            }
            catch (Exception) { return null; }
        }

        private XUiC_LootWindow LootWindow()
        {
            XUiC_LootWindowGroup lg = (windowGroup != null) ? windowGroup.Controller as XUiC_LootWindowGroup : null;
            return lg != null ? lg.lootWindow : null;
        }

        public override void OnOpen()
        {
            base.OnOpen();
            nextRefresh = 0f;        // evaluate the station on the first frame, no stale strip from the last box
            takes = 0;
            message = "";
        }

        public override void OnClose()
        {
            base.OnClose();
            visible = false;
            boxSign = shownSign = -1;
            message = "";
            pushed = null;           // round MP3
            RefreshBindings();
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            try
            {
                float now = Time.unscaledTime;
                if (now < nextRefresh) return;
                nextRefresh = now + RefreshSeconds;
                TEFeatureStorage st = Station();
                bool v = st != null;
                long was = shownSign;
                if (message.Length > 0 && now > messageUntil) { message = ""; was = -1; }
                if (v) Look(st, now);
                if (v != visible || (v && shownSign != was))
                {
                    visible = v;
                    RefreshBindings();
                }
            }
            catch (Exception e)
            {
                ScLog.Once("packing-strip-update", e);
            }
        }

        private void Say(string text)
        {
            message = text ?? "";
            messageUntil = Time.unscaledTime + 6f;
            RefreshBindings();
        }

        private void RefreshGrid(TEFeatureStorage st)
        {
            XUiC_LootWindow lw = LootWindow();
#if SC_V34
            if (lw != null && lw.lootContainer != null && st != null) lw.lootContainer.SetSlots(st);      // 3.4: the grid comes with the feature
#else
            if (lw != null && lw.lootContainer != null && st != null) lw.lootContainer.SetSlots(st, st.items);
#endif
        }

        private EntityPlayerLocal Player
        {
            get { return (xui != null && xui.playerUI != null) ? xui.playerUI.entityPlayer : null; }
        }

        // ---- round MP3: requests, and what an answer finds ----

        /// <summary>
        /// Round PK1: everything the panel shows, read again - the box only when its contents changed (BoxSign), the figures every time.
        /// shownSign is a sum of all of it: the caller refreshes the bindings when it moved.
        /// </summary>
        private void Look(TEFeatureStorage st, float now)
        {
            long sign = BoxSign(st);
            if (sign != boxSign)
            {
                boxSign = sign;
                for (int i = 0; i < packs.Length; i++) packs[i] = ScStockpile.PackUnits(st, (Resource)i);
                bundles = ScStockpile.BundlesIn(st);
                if (takes > bundles) takes = bundles;
                room = ScStockpile.HasRoom(st);
            }
            int[] n = Figures(now);
            influence = ScInfluenceView.MyBalance(Player);
            long sum = sign * 31 + influence;
            for (int i = 0; i < stock.Length; i++)
            {
                stock[i] = n[i];
                cost[i] = ScInfluenceView.TakeCost((Resource)i);
                sum = sum * 1000003 + stock[i] * 131L + cost[i];
            }
            shownSign = sum & long.MaxValue;
        }

        /// <summary>A number that changes when the box's items, counts or craftsmen's stars do (what PackUnits reads).</summary>
        private static long BoxSign(TEFeatureStorage st)
        {
            ItemStack[] items = st != null && st.ItemGrid != null ? st.ItemGrid.items : null;
            long h = 17 + ScSkills.SpecialistStars(Specialty.Craftsmanship);
            for (int i = 0; items != null && i < items.Length; i++)
            {
                ItemStack x = items[i];
                h = h * 1000003 + (x == null || x.IsEmpty() || x.itemValue == null ? 0 : x.itemValue.type * 100003L + x.count);
            }
            return h & long.MaxValue;
        }

        /// <summary>Round MP3: the stockpile (the host) or the copy, or a client's last answer until the copy changes.</summary>
        private int[] Figures(float now)
        {
            if (pushed != null && (ScMirror.Version != pushedVersion || now > pushedUntil || !ScMirror.Active)) pushed = null;
            if (pushed != null) return pushed;
            var n = new int[ScNames.ResourceCount];
            Community c = ScRegistry.Community;
            for (int i = 0; i < n.Length; i++) n[i] = c != null ? c.Get((Resource)i) : 0;
            return n;
        }

        /// <summary>Round IN4: a line and the Influence an answer says moved (key: scIn4StripPaid / Back / Earned, {0} the amount), when any did.</summary>
        private static string AndInfluence(string text, ScActionReply reply, string hint, string key)
        {
            int n = reply != null ? reply.HintInt(hint, 0) : 0;
            if (n <= 0) return text;
            string more = string.Format(Localization.Get(key), ScInfluenceView.Num(n));
            return string.IsNullOrEmpty(text) ? more : text + " " + more;
        }

        /// <summary>Round MP3: after a stock op - the host reads the stockpile itself; a client shows the answer's figures. The line and the lit step follow at once.</summary>
        private void TakeStock(ScActionReply reply)
        {
            int[] n = ScMirror.Active ? ScActionsStock.StockFromHint(reply) : null;
            if (n != null)
            {
                pushed = n;
                pushedVersion = ScMirror.Version;
                pushedUntil = Time.unscaledTime + PushedSeconds;
            }
            LookNow();
        }

        /// <summary>Round PK1: after a press, before its line is said (Say refreshes the bindings).</summary>
        private void LookNow()
        {
            TEFeatureStorage st = Station();
            if (st != null) Look(st, Time.unscaledTime);
        }

        /// <summary>
        /// Round MP3: whether this machine still has that box open - the strip shows it, it is the world's live one, the player
        /// is accessing it and holds its lock. An answer that finds it closed (a client's, after a round trip) never writes it:
        /// another player may have it open by then. The host's answer is inline, inside the press: the box is the one the old
        /// code wrote, with no new test.
        /// </summary>
        private bool StillOpen(TEFeatureStorage st)
        {
            try
            {
                if (ScCommunity.IsHost) return st != null;
                if (st == null || st.Parent == null || !visible || !ReferenceEquals(Station(), st)) return false;
                World w = ScCommunity.World;
                TileEntity live = w != null ? w.GetTileEntity(st.ToWorldPos()) : null;
                if (live == null || !ReferenceEquals(live.GetSelfOrFeature<TEFeatureStorage>(), st)) return false;
                return st.Parent.IsUserAccessing() && LockManager.Instance.IsLockedByLocalPlayer(st, 0);
            }
            catch (Exception e)
            {
                ScLog.Once("packing-strip-open", e);
                return false;
            }
        }

        /// <summary>Round MP3: an answer's line - in the strip while it still shows that station, else as a tooltip.</summary>
        private void SayFor(TEFeatureStorage st, string text)
        {
            if (ScCommunity.IsHost || (visible && ReferenceEquals(Station(), st))) { Say(text); return; }
            if (!string.IsNullOrEmpty(text)) ScCommunity.Tell(Player, text, "");
        }

        private static string ResName(Resource r)
        {
            return Localization.Get(ScNames.LocKey(r));
        }

        /// <summary>Round MP3: this machine can ask the server (the host always): else the reason, said in the strip.</summary>
        private bool CanAsk()
        {
            string why = ScActionsWindow.RequestRefusal();
            if (why == null) return true;
            Say(ScActions.Localize(why));
            return false;
        }

        private void DoPack(Resource r)
        {
            TEFeatureStorage st = Station();
            if (st == null) return;
            // round MP3: a client packs in its own open grid with its copy's stars, so it needs the copy and the server (XP)
            if (!CanAsk()) return;
            string msg;
            ScStockpile.Pack(st, r, Player, out msg);
            RefreshGrid(st);
            LookNow();
            Say(msg);
        }

        /// <summary>Round PK1: Pack all - every kind in the box, one after the other, each as its own icon packs it; one line for all.</summary>
        private void DoPackAll()
        {
            TEFeatureStorage st = Station();
            if (st == null) return;
            if (!CanAsk()) return;
            var made = new int[ScNames.ResourceCount];
            int total = 0;
            string msg, last = null;
            for (int i = 0; i < made.Length; i++)
            {
                if (ScStockpile.PackUnits(st, (Resource)i) <= 0) continue;
                made[i] = ScStockpile.Pack(st, (Resource)i, Player, out msg);
                total += made[i];
                if (made[i] <= 0) last = msg;
            }
            RefreshGrid(st);
            LookNow();
            Say(total > 0 ? string.Format(Localization.Get("scPkPackedAll"), ScOutposts.Amounts(made).Replace("+", ""))
                          : last ?? Localization.Get(bundles > takes ? "scPkPackNoneLeft" : "scPkPackNone"));      // not "deposit the bundles" about one just taken
        }

        private void DoWithdraw(Resource r)
        {
            TEFeatureStorage st = Station();
            if (st == null) return;
            if (!CanAsk()) return;
            // round MP3: the server debits first (stock.withdraw), then the bundle goes into this machine's grid; if the box
            // filled up or was closed in the meantime, the unit goes back (stock.refund) - or, refused, into the bag
            ScActionsStock.RequestWithdraw(st, r, ScStockpile.HasRoom(st), reply =>
            {
                if (!reply.Ok)
                {
                    if (StillOpen(st)) RefreshGrid(st);
                    TakeStock(null);
                    // round BS1 (fix round 1): scStockBelowSmall - some units, but fewer than a Small bundle holds
                    SayFor(st, reply.Message == "scStockEmpty" ? string.Format(Localization.Get("scStockEmpty"), ResName(r))
                               : reply.Message == ScStockpile.BelowSmallKey
                                 ? string.Format(Localization.Get(ScStockpile.BelowSmallKey),
                                                 reply.HintInt(ScActionsStock.HintHave, 0), ResName(r),
                                                 reply.HintInt(ScActionsStock.HintSmall, ScStockpile.TakeUnits(r)))
                               : reply.Text);
                    return;
                }
                TakeStock(reply);
                if (StillOpen(st) && ScStockpile.AddSmall(st, r))
                {
                    takes++;
                    RefreshGrid(st);
                    LookNow();
                    SayFor(st, AndInfluence(string.Format(Localization.Get("scWithdrawn"), ResName(r)), reply, ScInfluenceView.HintPaid, "scIn4StripPaid"));
                    return;
                }
                int ticket = reply.HintInt(ScActionsStock.HintTicket, 0);
                ScActionsStock.RequestRefund(ticket, back =>
                {
                    if (back.Ok)
                    {
                        TakeStock(back);
                        SayFor(st, AndInfluence(Localization.Get("scBoxFull"), back, ScInfluenceView.HintBack, "scIn4StripBack"));
                        return;
                    }
                    ItemStack one = ScStockpile.SmallStack(r);
                    if (one != null) ScItemTx.GiveToLocal(Player, new List<ItemStack> { one });
                    SayFor(st, AndInfluence(string.Format(Localization.Get("scWithdrawnBag"), ResName(r)), reply, ScInfluenceView.HintPaid, "scIn4StripPaid"));
                });
            });
        }

        private void DoDeposit()
        {
            TEFeatureStorage st = Station();
            if (st == null) return;
            if (!CanAsk()) return;
            // round MP3: the bundles leave this machine's grid first (recorded), then the server credits them (stock.deposit);
            // a refusal puts them back - into the box while it is still open here, else into the bag
            var taken = new List<KeyValuePair<int, ItemStack>>();
            var counts = new int[ScNames.ResourceCount];
            string msg;
            int moved = ScStockpile.TakeBundles(st, taken, counts, out msg);
            RefreshGrid(st);
            if (moved <= 0)
            {
                LookNow();
                Say(msg);
                return;
            }
            ScActionsStock.RequestDeposit(st, moved, counts, reply =>
            {
                if (reply.Ok)
                {
                    TakeStock(reply);
                    SayFor(st, AndInfluence(string.Format(Localization.Get("scDepositedUnits"), moved, ScOutposts.Amounts(counts)), reply,
                                            ScInfluenceView.HintEarned, "scIn4StripEarned"));
                    return;
                }
                bool open = StillOpen(st);
                int toBag = ScStockpile.PutBack(st, taken, Player, open);
                if (open) RefreshGrid(st);
                TakeStock(null);
                string why = reply.Text;
                if (toBag > 0) why = (string.IsNullOrEmpty(why) ? "" : why + " ") + string.Format(Localization.Get("scDepositBack"), toBag);
                SayFor(st, why);
            });
        }

        /// <summary>Round IN4: a Take button's tooltip - its words and what a Take costs (TakeBundleCost: the price of a unit
        /// times the Small bundle's units; the server's config on every machine).</summary>
        private static string TakeTip(Resource r, string key)
        {
            int cost = ScInfluenceView.TakeCost(r);
            string words = Localization.Get(key);
            return cost > 0 ? string.Format(Localization.Get("scIn4TakeTip"), words, ScInfluenceView.Num(cost)) : words;
        }

        public override bool GetBindingValueInternal(ref string _value, string _bindingName)
        {
            switch (_bindingName)
            {
                case "scvisible": _value = visible ? "true" : "false"; return true;
                // round PK1: the steps - what a press would do now, the next one lit
                case "scstep2on": _value = (visible && Packable).ToString(); return true;
                case "scstep3on": _value = (visible && bundles > takes && !Packable).ToString(); return true;
                case "scpackallok": _value = Packable.ToString(); return true;
                case "scdepositok": _value = (bundles > 0).ToString(); return true;
                case "scdepositlabel": _value = bundles <= 0 ? Localization.Get("scDeposit") : bundles == 1 ? Localization.Get("scPkDepositOne") : string.Format(Localization.Get("scPkDeposit"), bundles); return true;
                case "scinfluence": _value = influence < 0 ? "" : string.Format(Localization.Get("scPkHave"), ScInfluenceView.Num(influence)); return true;
                case "sctakenote": _value = Localization.Get(influence < 0 ? "scPkTakeNoteFree" : "scPkTakeNote"); return true;
                case "scpriced": _value = (influence >= 0).ToString(); return true;
                case "scunpriced": _value = (influence < 0).ToString(); return true;
                case "scmessage": _value = message ?? ""; return true;
                // round IN4: each Take's tooltip with its Influence cost (the plain words with Influence off or a free Take)
                case "sctaketipfood": _value = TakeTip(Resource.Food, "scTakeFood"); return true;
                case "sctaketipwater": _value = TakeTip(Resource.Water, "scTakeWater"); return true;
                case "sctaketipmeds": _value = TakeTip(Resource.Meds, "scTakeMeds"); return true;
                case "sctaketipammo": _value = TakeTip(Resource.Ammo, "scTakeAmmo"); return true;
                case "sctaketipmaterials": _value = TakeTip(Resource.Materials, "scTakeMaterials"); return true;
                case "sctaketipfuel": _value = TakeTip(Resource.Fuel, "scTakeFuel"); return true;
                case "sctaketipluxury": _value = TakeTip(Resource.Luxury, "scTakeLuxury"); return true;
            }
            int res;
            if (Of(_bindingName, "scstockok", out res)) { _value = (stock[res] >= ScStockpile.TakeUnits((Resource)res)).ToString(); return true; }
            if (Of(_bindingName, "scstock", out res)) { _value = ScInfluenceView.Num(stock[res]); return true; }
            if (Of(_bindingName, "sccost", out res)) { _value = ScInfluenceView.Num(cost[res]); return true; }
            if (Of(_bindingName, "sctakeok", out res)) { _value = CanTake(res).ToString(); return true; }
            if (Of(_bindingName, "scpackok", out res)) { _value = (packs[res] > 0).ToString(); return true; }
            return base.GetBindingValueInternal(ref _value, _bindingName);
        }

        // ---- round PK1: the panel's bindings (each look's layout brings the colors) ----

        private static readonly string[] ResWords = { "food", "meds", "ammo", "materials", "fuel", "water", "luxury" };      // Resource's order

        /// <summary>A binding of a resource: its prefix and ResWords' word ("sccostfood"); res: the Resource's number.</summary>
        private static bool Of(string name, string prefix, out int res)
        {
            res = -1;
            if (!name.StartsWith(prefix, StringComparison.Ordinal)) return false;
            string word = name.Substring(prefix.Length);
            for (int i = 0; i < ResWords.Length; i++) if (ResWords[i] == word) { res = i; return true; }
            return false;
        }

        private bool Packable
        {
            get
            {
                for (int i = 0; i < packs.Length; i++) if (packs[i] > 0) return true;
                return false;
            }
        }

        private bool CanTake(int res)
        {
            return room && stock[res] >= ScStockpile.TakeUnits((Resource)res) && (influence < 0 || influence >= cost[res]);
        }
    }
}
