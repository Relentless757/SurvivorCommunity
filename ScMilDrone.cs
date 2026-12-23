using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL5: one drone strike on its way (ScMilDrone). The first five fields are what a refund needs: they are saved with
    /// the community as mildrone= while the strike is paid for and the blast has not gone off (the server's only), so a game closed
    /// in those seconds gives them back at the next load. The rest is this session's.
    /// </summary>
    public sealed class ScMilStrike
    {
        /// <summary>Who called and paid (the platform id; "" for a player with none, single player).</summary>
        public string Payer = "";
        /// <summary>The Influence charged and the community it was charged in.</summary>
        public int Charge, ChargeCid = -1;
        /// <summary>The drone clock before the call, and the value the call set (a refund puts it back only if unchanged).</summary>
        public ulong ClockBefore, ClockSet;

        // ---- this session's ----
        public int Cid = -1, CallerEid = -1;
        public string CallerName = "";
        /// <summary>The target's column.</summary>
        public int X, Z;
        /// <summary>sc mil drone strike: free, no clock, never saved.</summary>
        public bool Forced;
        /// <summary>Time.time: the weapon away; the blast (-1: not away yet); GRANITE's impact line (-1: no blast yet).</summary>
        public float AwayAt, BlastAt = -1f, ImpactAt = -1f;
        /// <summary>Where the blast goes off (set as the weapon is away).</summary>
        public Vector3 At;
    }

    /// <summary>
    /// Round MIL5 (2026-12-21, the user's decisions; the request flow of the military design's section 3.7, whose mortar waits for a
    /// later round): GRANITE's drone strike - from level 4 (Honored, MilitaryLevelDrone), for MilitaryCostDrone Influence, one per
    /// community every MilitaryClockDrone game days (the clock "drone", milclock=). One missile with one heavy blast on the
    /// column the caller aims at by sight: the radio's button starts the aiming mode on their own machine (ScDroneAim) once the server
    /// said one can be called (Ready), and a click there makes the request.
    ///
    /// The request (Request, the server). The caller's machine sends a column (x, z) and nothing more: everything below is worked out
    /// here from the server's own world, whatever the client sent. In this order, before any charge:
    ///  1. WhyNot: the level, a closed channel, a strike in the air, the clock (GRANITE's usual refusals);
    ///  2. the target within MilitaryDroneRange m of the caller;
    ///  3. the ground under the blast box loaded (the box: MilitaryDroneRadiusEntities, or the block radius when larger, and
    ///     BoxMargin more, each way from the target);
    ///  4. the box off every community's home zone;
    ///  5. the box off every held outpost, any community's;
    ///  6. the box EnclavePad m clear of any enclave's grounds;
    ///  7. no living player within MilitaryDronePlayerGap m of the target (the caller too);
    ///  8. the box off every trader area and every other player's land claim.
    /// 4 to 8 are GRANITE's no-fire targets: mil.drone.refuse, and the reason as the answer. Then the caller's Influence; then danger
    /// close: members, stand-ins, followers or the Overwatch soldier of the caller's community in the box - the first click
    /// answers mil.drone.danger and its text, a second one within DangerSeconds and DangerMeters of the first target sends it (on the
    /// second's column). That memory is the server's (danger, by the caller's entity id), and every refusal is checked again at the
    /// second click. A refusal of the spot and the danger question carry ScDroneAim's hint: the caller goes on aiming. The ring's
    /// color is Look: 1 to 8 with nothing said, logged or charged.
    ///
    /// The strike (Step, every frame, the server, on Time.time: a paused single-player game holds it). Called: the charge, the
    /// clock, mil.drone.inbound and the text. MilitaryDroneFlightSeconds later the weapon is away: mil.drone.away, and the
    /// missile's sound (ScWorldSound: a 3D sound at the target, on every machine near it - the caller may be too far to hear it).
    /// MissilePeakSeconds into the sound, its loudest moment, the blast: GameManager.ExplosionServer with the caller's entity id, so
    /// the kills' XP and Influence are theirs, and so is the blame (no exemption: SCore's and SC's own friendly-fire rules decide who
    /// takes it). ImpactSeconds after it, mil.drone.impact.
    ///
    /// Round MIL5a (the user after a first test: full damage at about 15 m, and a bigger look). A body within MilitaryDroneRadiusFull
    /// takes at least MilitaryDroneEntityDamage (CenterDamage), from there it falls to nothing at MilitaryDroneRadiusEntities, the
    /// reach, which is what every refusal, danger close and the call's text go by. On top of the game's explosion every machine
    /// near shows a look of the blast's own size (ScDroneBlast), made ready during the flight.
    ///
    /// Called off before the blast (WhyOff), with the Influence and the clock back as ScMilOverwatch.Fail gives them: GRANITE off
    /// (Military false), the community gone (Retire: a disband, a merge) or the caller no longer in it, the caller out of the
    /// world (with nobody behind the blast SCore's friendly-fire rules would shield nobody), or the ground no longer loaded. A game
    /// closed in between: refunded at the next load (Tick). Host only; main thread.
    /// </summary>
    public static class ScMilDrone
    {
        /// <summary>The request clock's kind (ScMilState.Clocks, milclock=).</summary>
        public const string Kind = "drone";
        /// <summary>The missile sound's loudest moment, this far into it (Resources/Sounds/scDroneMissile.ogg): the blast.</summary>
        public const float MissilePeakSeconds = 1.95f;
        /// <summary>GRANITE's impact line, this long after the blast.</summary>
        private const float ImpactSeconds = 2.2f;
        /// <summary>The second click of a danger-close strike counts for this long (the message says it), and a little for the way it travels, this near the first target.</summary>
        public const int DangerSeconds = 5;
        private const float DangerSlack = 0.5f, DangerMeters = 3f;
        /// <summary>The blast box reaches this far past the larger radius; an enclave's grounds must be this far from the box.</summary>
        public const int BoxMargin = 1, EnclavePad = 30;
        /// <summary>The blast goes off this high over the top block it comes down on: half a block over its upper face, so the ground hides nobody near it.</summary>
        private const float BlastHeight = 1.5f;
        /// <summary>
        /// Round MIL5a: what hits bodies goes off this much higher still, 2.5 m over the ground: the game shields a body part whose line
        /// from the blast's point meets terrain or a block, and from half a block up a curb or a bump near the middle would hide a
        /// zombie 15 m out. What hits blocks stays at BlastHeight, so their damage is what it was (Blast). Less for a small reach.
        /// </summary>
        private const float BodyRise = 2f;
        /// <summary>The rocket whose explosion the strike's starts from, and its particle: the fallback for MilitaryDroneParticle.</summary>
        private const string RocketItem = "ammoRocketHE";
        private const int RocketParticle = 5;

        /// <summary>The strikes in the air, and those whose impact line is still to come (this session only).</summary>
        private static readonly List<ScMilStrike> live = new List<ScMilStrike>();

        /// <summary>A danger-close answer waiting for its second click: the first target's column and until when (Time.unscaledTime).</summary>
        private struct Danger
        {
            public int X, Z;
            public float Until;
        }

        /// <summary>By the caller's entity id. The server's own: no request can say it was confirmed.</summary>
        private static readonly Dictionary<int, Danger> danger = new Dictionary<int, Danger>();
        private static readonly List<int[]> rects = new List<int[]>();
        private static int called, blasts, refusedTargets, dangers, calledOff;

        /// <summary>Round MIL5a: sc mil drone show - a blast for the eye and the ear alone: where, how large, and when it goes off (Time.time; -1: its missile has not come yet).</summary>
        private sealed class Preview
        {
            public Vector3 At;
            public float Scale, BlastAt = -1f, Until;
            /// <summary>Whose console was open: the missile waits until they see the world again (Until at the latest). Null: it waits for nobody.</summary>
            public EntityPlayerLocal Watcher;
        }

        private static readonly List<Preview> previews = new List<Preview>();

        /// <summary>Per world (ModApi).</summary>
        public static void Reset()
        {
            live.Clear();
            previews.Clear();
            danger.Clear();
            rects.Clear();
            called = blasts = refusedTargets = dangers = calledOff = 0;
        }

        private static string L(string key) { return Localization.Get(key); }

        // ------------------------------------------------------------------ the request (the server) ----

        /// <summary>The strike's Influence now (0: free - Influence or InfluenceRadio off).</summary>
        public static int Cost()
        {
            if (!ScInfluence.On || !ScConfig.InfluenceRadio) return 0;
            return Math.Max(0, ScConfig.MilitaryCostDrone);
        }

        /// <summary>The scope's community's strike in the air (before its blast), or null.</summary>
        private static ScMilStrike InAir()
        {
            int cid = ScRegistry.CurrentId;
            for (int i = 0; i < live.Count; i++) if (live[i].Cid == cid && live[i].ImpactAt < 0f) return live[i];
            return null;
        }

        /// <summary>Why the scope's community cannot call a strike now, whatever its target (null: it can; Influence not asked), and GRANITE's spoken refusal.</summary>
        public static string WhyNot(out string refusal)
        {
            refusal = null;
            if (!ScCommunity.IsHost) return L("scHostOnly");
            if (!ScRegistry.Loaded) return L("scActionNotReady");
            if (!ScConfig.Military) return L("scMilOff");
            if (!ScMilIntro.Contacted()) return L("scMiliNoContact");
            int need = Math.Max(1, ScConfig.MilitaryLevelDrone);
            if (ScMilitary.Level() < need)
            {
                refusal = ScMilVoice.RefuseBand;
                return string.Format(L("scMilNeedLevel"), ScMilitary.LevelLine(need), ScMilitary.LevelStart(need));
            }
            int fh = ScMilitary.FrozenHours();
            if (fh > 0) { refusal = ScMilVoice.RefuseClosed; return ScMilitary.FrozenText(fh); }
            if (InAir() != null) return L("scMilDroneBusy");
            ulong t = ScMilitary.Clock(ScRegistry.Community, Kind);
            if (ScMilitary.Now() < t) { refusal = ScMilVoice.RefuseWait; return string.Format(L("scMilDroneWait"), ScMilitary.HoursUntil(t)); }
            return null;
        }

        /// <summary>
        /// radio.mil.drone.aim's act: the radio's button. A strike that cannot be called now, or that the sender cannot pay, is
        /// refused as the request would refuse it; Done: they may start aiming. Nothing is charged, held or remembered.
        /// </summary>
        public static void Ready(EntityPlayer sender, ScActionReply reply)
        {
            if (Callable(sender, reply) && Payable(sender, reply)) reply.Done();
        }

        /// <summary>
        /// radio.mil.drone.look's act: whether a strike on this column would be refused now - the ring's color. No voice, no log, no
        /// danger-close question, no Influence asked.
        /// </summary>
        public static void Look(EntityPlayer sender, int x, int z, ScActionReply reply)
        {
            string refusal, why;
            bool noFire;
            string no = WhyNot(out refusal) ?? TargetWhyNot(ScCommunity.World, sender, x, z, out why, out noFire);
            if (no != null) reply.Fail(no, "");
            else reply.Done();
        }

        /// <summary>WhyNot as an answer: the refusal and GRANITE's line for it.</summary>
        private static bool Callable(EntityPlayer sender, ScActionReply reply)
        {
            string refusal;
            string no = WhyNot(out refusal);
            if (no == null) return true;
            reply.Fail(no);
            if (refusal != null) ScMilVoice.ToCaller(sender, refusal);
            return false;
        }

        /// <summary>The sender's Influence as an answer: what is short and GRANITE's line for it.</summary>
        private static bool Payable(EntityPlayer sender, ScActionReply reply)
        {
            int cost = Cost(), have, shortfall;
            if (ScInfluenceSpend.CanPay(sender, cost, out have, out shortfall)) return true;
            ScLog.Out("influence: " + ScInfluence.Who(ScPlayers.IdOf(sender)) + " cannot pay " + cost + " for GRANITE's drone strike - holds " + have + ", " + shortfall + " short: refused");
            reply.Fail(ScInfluenceSpend.ShortText(ScInfluenceSpend.KeyRadioShort, cost, shortfall, L("scMilWhatDrone")));
            ScMilVoice.ToCaller(sender, ScMilVoice.RefuseInfluence);
            return false;
        }

        /// <summary>
        /// radio.mil.drone's act (ScActionsMilitary, after the radio's checks), in the sender's community: the refusals in the order
        /// of the class summary, the Influence, danger close, then the charge, the clock and the strike. x, z: the column the
        /// sender aimed at, as their game sent it - only ever a target to judge.
        /// </summary>
        public static void Request(EntityPlayer sender, int x, int z, ScActionReply reply)
        {
            if (!Callable(sender, reply)) return;
            string no;
            World w = ScCommunity.World;
            string why;
            bool noFire;
            no = TargetWhyNot(w, sender, x, z, out why, out noFire);
            string who = sender.PlayerDisplayName ?? "";
            if (no != null)
            {
                refusedTargets++;
                reply.Fail(no).SetHint(ScDroneAim.Hint, ScDroneAim.AimOn);
                if (noFire) ScMilVoice.ToCaller(sender, ScMilVoice.DroneRefuse);
                ScLog.Out("military: " + who + "'s drone strike on " + x + ", " + z + " refused - " + why);
                return;
            }
            if (!Payable(sender, reply)) return;
            int cost = Cost(), shortfall, charged;
            string pid = ScPlayers.IdOf(sender);
            string names;
            int own = OwnInBox(w, x, z, out names);
            if (own > 0 && !Confirmed(sender, x, z))
            {
                dangers++;
                danger[sender.entityId] = new Danger { X = x, Z = z, Until = Time.unscaledTime + DangerSeconds + DangerSlack };
                reply.Fail(string.Format(L("scMilDroneDanger"), own, DangerSeconds)).SetHint(ScDroneAim.Hint, ScDroneAim.AimDanger);
                ScMilVoice.ToCaller(sender, ScMilVoice.DroneDanger);
                ScLog.Out("military: " + who + "'s drone strike on " + x + ", " + z + " is danger close - " + own + " of their own in the blast box (" + names
                          + "); a second click within " + DangerSeconds + " s sends it");
                return;
            }
            danger.Remove(sender.entityId);
            if (!ScInfluenceSpend.Charge(sender, cost, "GRANITE's drone strike", out charged, out shortfall))
            {
                ScLog.Warn("influence: GRANITE's drone strike was called but " + ScInfluence.Who(pid) + " could not be charged " + cost + " (" + shortfall + " short) - free this time");
                charged = 0;
            }
            Community c = ScRegistry.Community;
            int days = Math.Max(1, ScConfig.MilitaryClockDrone);
            CommunityState payer = charged > 0 ? ScInfluence.Locate(pid, false) : null;
            var k = new ScMilStrike
            {
                Payer = pid ?? "",
                Charge = charged,
                ChargeCid = payer != null ? payer.Id : ScRegistry.CurrentId,
                ClockBefore = ScMilitary.Clock(c, Kind),
                ClockSet = ScMilitary.Now() + (ulong)days * 24000UL
            };
            c.Mil.Clocks[Kind] = k.ClockSet;
            c.Mil.Strike = k;
            Send(k, sender, x, z);
            ScOutposts.NoteLedger(string.Format(L("scMilLedgerDrop"), L("scMilWhatDrone"), charged, who));
            string where = ScEnclaves.Where(sender.position, Column(x, z));
            int seconds = Mathf.RoundToInt(ScConfig.MilitaryDroneFlightSeconds + MissilePeakSeconds), clear = Math.Max(1, ScConfig.MilitaryDroneRadiusEntities);
            string tell = charged > 0 ? "scMilDroneCalled" : "scMilDroneCalledFree";
            ScCommunity.TellKey(sender, tell, "", where, seconds, clear, charged);
            ScMilVoice.ToCaller(sender, ScMilVoice.DroneInbound);
            ScLog.Out("military: " + who + " called GRANITE's drone strike on " + x + ", " + z + " (" + where + "; " + ScRegistry.Current.Label + ", level " + ScMilitary.Level() + ") for "
                      + charged + " Influence" + (own > 0 ? ", danger close confirmed (" + own + ": " + names + ")" : "") + " - the blast in about " + seconds + " s; the drone clock now " + days + " day(s)");
            ScRegistry.SaveAtomic();
            reply.Done(string.Format(L(tell), where, seconds, clear, charged));
        }

        /// <summary>This click is the second one: the same player's, near the first target (a view never holds still on a column), in time.</summary>
        private static bool Confirmed(EntityPlayer sender, int x, int z)
        {
            Danger d;
            if (!danger.TryGetValue(sender.entityId, out d) || Time.unscaledTime > d.Until) return false;
            double dx = (double)x - d.X, dz = (double)z - d.Z;
            return dx * dx + dz * dz <= DangerMeters * DangerMeters;
        }

        /// <summary>The strike into the air, called by this player, in the scope's community.</summary>
        private static void Send(ScMilStrike k, EntityPlayer caller, int x, int z)
        {
            k.Cid = ScRegistry.CurrentId;
            k.CallerEid = caller.entityId;
            k.CallerName = caller.PlayerDisplayName ?? "";
            k.X = x;
            k.Z = z;
            k.AwayAt = Time.time + Math.Max(0f, ScConfig.MilitaryDroneFlightSeconds);
            live.Add(k);
            called++;
            ScWorldSound.Preload(ScWorldSound.DroneMissile);
            ScDroneBlast.Prepare(ScConfig.MilitaryDroneBlastScale);                    // round MIL5a: the look built now, not at the blast
        }

        // ------------------------------------------------------------------ the target ----

        private static Vector3 Column(int x, int z) { return new Vector3(x + 0.5f, 0f, z + 0.5f); }

        /// <summary>Half the blast box's side: the larger blast radius and BoxMargin.</summary>
        public static int BoxHalf()
        {
            return Math.Max(Math.Max(1, ScConfig.MilitaryDroneRadiusEntities), Mathf.CeilToInt(ScConfig.MilitaryDroneRadiusBlocks)) + BoxMargin;
        }

        /// <summary>Refusal 2, the range (null: in reach); a client can answer it too (ScDroneAim). In doubles, so a column no map has never reaches the block math.</summary>
        internal static string ReachWhyNot(EntityPlayer sender, int x, int z, out string why)
        {
            why = null;
            double dx = x + 0.5 - sender.position.x, dz = z + 0.5 - sender.position.z, dist = Math.Sqrt(dx * dx + dz * dz);
            int range = Math.Max(1, ScConfig.MilitaryDroneRange);
            if (dist <= range) return null;
            why = "out of range (" + dist.ToString("0", CultureInfo.InvariantCulture) + " of " + range + " m)";
            return string.Format(L("scMilDroneRange"), dist.ToString("0", CultureInfo.InvariantCulture), range);
        }

        /// <summary>
        /// Why GRANITE cannot put the blast on this column for this player (null: it can): the refusals 2 to 8 of the class summary,
        /// in their order. why: for the log. noFire: 4 to 8, the targets GRANITE refuses aloud.
        /// </summary>
        private static string TargetWhyNot(World w, EntityPlayer sender, int x, int z, out string why, out bool noFire)
        {
            why = null;
            noFire = false;
            if (w == null) { why = "no world"; return L("scActionNotReady"); }
            // 2: the range
            string far = ReachWhyNot(sender, x, z, out why);
            if (far != null) return far;
            // 3: the ground
            int half = BoxHalf(), x1 = x - half, x2 = x + half, z1 = z - half, z2 = z + half;
            if (!BoxLoaded(w, x, z)) { why = "the ground there is not loaded"; return L("scMilDroneNotLoaded"); }
            noFire = true;
            // 4: any community's home zone (its own rectangles, an upgraded claim's pieces too)
            IReadOnlyList<CommunityState> all = ScCommunities.All;
            for (int i = 0; i < all.Count; i++)
            {
                Community c = all[i].Community;
                if (c == null || !c.HasHome || !ClaimTouches(c.Home, x1, x2, z1, z2)) continue;
                why = "the home zone of " + all[i].Label;
                return L("scMilDroneHome");
            }
            // 5: any held outpost, any community's
            for (int i = 0; i < all.Count; i++)
                foreach (Outpost o in all[i].Outposts)
                {
                    if (!o.Holding) continue;
                    int[] b = o.Box;
                    if (!Touches(b[0], b[1], b[2], b[3], x1, x2, z1, z2)) continue;
                    why = "outpost " + o.Id + " of " + all[i].Label;
                    return L("scMilDroneOutpost");
                }
            // 6: an enclave's grounds within EnclavePad
            Enclave e = ScEnclaves.FirstIn(new Vector3i(x1 - EnclavePad, 0, z1 - EnclavePad), new Vector3i(x2 + EnclavePad, 0, z2 + EnclavePad));
            if (e != null) { why = "within " + EnclavePad + " m of enclave " + e.Id + "'s grounds"; return string.Format(L("scMilDroneEnclave"), EnclavePad); }
            // 7: any player alive near it, the caller too
            int gap = Math.Max(0, ScConfig.MilitaryDronePlayerGap);
            List<EntityPlayer> players = ScPlayers.All;
            for (int i = 0; i < players.Count; i++)
            {
                EntityPlayer p = players[i];
                if (p == null || p.IsDead()) continue;
                float px = p.position.x - (x + 0.5f), pz = p.position.z - (z + 0.5f);
                if (px * px + pz * pz >= (float)gap * gap) continue;
                why = p.PlayerDisplayName + " is " + Mathf.RoundToInt(Mathf.Sqrt(px * px + pz * pz)) + " m from it";
                return string.Format(L("scMilDronePlayers"), gap);
            }
            // 8: a trader's area, another player's land claim (one whose protection has run out counts as none)
            if (w.IsWithinTraderArea(new Vector3i(x1, 0, z1), new Vector3i(x2, 255, z2))) { why = "a trader area"; return L("scMilDroneTrader"); }
            PersistentPlayerList pp = GameManager.Instance != null ? GameManager.Instance.persistentPlayers : null;
            if (pp != null && pp.m_lpBlockMap != null)
            {
                PersistentPlayerData mine = pp.GetPlayerDataFromEntityID(sender.entityId);
                foreach (KeyValuePair<Vector3i, PersistentPlayerData> kv in pp.m_lpBlockMap)
                {
                    if (kv.Value == null || ReferenceEquals(kv.Value, mine) || !w.IsLandProtectionValidForPlayer(kv.Value)) continue;
                    if (!ClaimTouches(kv.Key, x1, x2, z1, z2)) continue;
                    why = "another player's land claim (" + kv.Key + ")";
                    return L("scMilDroneClaim");
                }
            }
            noFire = false;
            return null;
        }

        /// <summary>Two inclusive XZ boxes touch.</summary>
        private static bool Touches(int ax1, int ax2, int az1, int az2, int bx1, int bx2, int bz1, int bz2)
        {
            return ax1 <= bx2 && ax2 >= bx1 && az1 <= bz2 && az2 >= bz1;
        }

        /// <summary>A land claim's zone (ScZone.ClaimRects: the vanilla square, or LandClaimUpgrade's pieces) touches the box.</summary>
        private static bool ClaimTouches(Vector3i claim, int x1, int x2, int z1, int z2)
        {
            rects.Clear();
            ScZone.ClaimRects(claim, rects);
            for (int i = 0; i < rects.Count; i++) if (Touches(rects[i][0], rects[i][1], rects[i][2], rects[i][3], x1, x2, z1, z2)) return true;
            return false;
        }

        /// <summary>Every chunk under the blast box is loaded, and 8 blocks round it (as World.IsChunkAreaLoaded looks round one column).</summary>
        internal static bool BoxLoaded(World w, int x, int z)
        {
            int half = BoxHalf() + 8;
            int cx2 = World.toChunkXZ(x + half), cz2 = World.toChunkXZ(z + half);
            for (int cx = World.toChunkXZ(x - half); cx <= cx2; cx++)
                for (int cz = World.toChunkXZ(z - half); cz <= cz2; cz++)
                    if (w.GetChunkSync(cx, cz) == null) return false;
            return true;
        }

        /// <summary>Where the missile goes off on a loaded column: BlastHeight over its top (TopOf). False: nothing there.</summary>
        private static bool BlastPoint(World w, int x, int z, out Vector3 at)
        {
            at = Vector3.zero;
            int y;
            if (!TopOf(w, x, z, out y)) return false;
            at = new Vector3(x + 0.5f, y + BlastHeight, z + 0.5f);
            return true;
        }

        /// <summary>
        /// The first block from the sky that stops the missile on this column (its y) - a roof, the ground, the top of the water; a
        /// tree, a plant and whatever stops no rocket (a block's Collide) is passed. False: nothing there, or the column is not
        /// loaded. A client asks it of its own world, for the ring.
        /// </summary>
        internal static bool TopOf(World w, int x, int z, out int y)
        {
            y = w != null ? w.GetHeight(x, z) : 0;
            while (y > 0 && !w.IsWater(x, y, z))
            {
                BlockValue bv = w.GetBlock(x, y, z);
                if (!bv.isair && !(bv.Block is BlockPlant) && bv.Block.IsCollideRockets) break;
                y--;
            }
            return y > 0;
        }

        /// <summary>
        /// The caller's own people in the blast box (the scope's community): its members and stand-ins, the followers of its players
        /// and its Overwatch soldier. names: for the log.
        /// </summary>
        private static int OwnInBox(World w, int x, int z, out string names)
        {
            var sb = new StringBuilder();
            int cid = ScRegistry.CurrentId, half = BoxHalf(), n = 0;
            List<Entity> all = w.Entities.list;
            for (int i = 0; i < all.Count; i++)
            {
                EntityAlive e = all[i] as EntityAlive;
                if (e == null || e is EntityPlayer || e.Buffs == null || e.IsDead()) continue;
                if (Mathf.Abs(e.position.x - (x + 0.5f)) > half + 0.5f || Mathf.Abs(e.position.z - (z + 0.5f)) > half + 0.5f) continue;
                if (!Ours(w, e, cid)) continue;
                n++;
                if (n <= 6) sb.Append(sb.Length > 0 ? ", " : "").Append(ScCommunity.DisplayName(e));
            }
            if (n > 6) sb.Append(", ...");
            names = sb.ToString();
            return n;
        }

        private static bool Ours(World w, EntityAlive e, int cid)
        {
            Member m = ScRegistry.GetMember(e.entityId);
            if (m == null && e.Buffs.HasCustomVar(ScRadio.StandInCvar)) m = ScRegistry.GetMember((int)e.Buffs.GetCustomVar(ScRadio.StandInCvar));
            if (m != null) return m.CommunityId == cid;
            if (ScMilOverwatch.IsSoldierBody(e)) return Mathf.RoundToInt(e.Buffs.GetCustomVar(ScMilOverwatch.Cvar)) - 1 == cid;
            if (ScMilPilot.IsPilotBody(e)) return ScMilPilot.CommunityOf(e) == cid;           // round MIL6b
            if (ScMilitary.IsPatrolBody(e)) using (ScRegistry.Use(cid)) { BandPerson bp = ScBands.PersonOf(e); Band b = bp != null ? ScBands.ById(bp.BandId) : null; return b != null && b.Trust >= 0; }     // round MIL6: GRANITE's own patrol, at peace with the caller's community
            int lead = ScCommunity.HiredBy(e);
            EntityPlayer p = lead > 0 ? w.GetEntity(lead) as EntityPlayer : null;
            return p != null && ScPlayers.InCommunity(p, cid);
        }

        // ------------------------------------------------------------------ the strike (the server, every frame) ----

        /// <summary>Every frame (ScTicker.OnGameUpdate): each strike's weapon away, its blast and its impact line. Nothing while none is in the air.</summary>
        public static void Step()
        {
            if (live.Count == 0 && previews.Count == 0) return;
            World w = ScCommunity.World;
            if (w == null || !ScCommunity.IsHost || !ScRegistry.Loaded) return;
            float t = Time.time;
            for (int i = previews.Count - 1; i >= 0; i--)                              // round MIL5a: sc mil drone show
            {
                Preview v = previews[i];
                if (v.BlastAt < 0f)
                {
                    EntityPlayerLocal p = v.Watcher;
                    if (p != null && t < v.Until && !ScAreaKeys.InputFree(p, p.PlayerUI != null ? p.PlayerUI.windowManager : null, ScRadio.WindowGroup)) continue;
                    v.BlastAt = t + MissilePeakSeconds;
                    ScWorldSound.At(ScWorldSound.DroneMissile, v.At, v.Scale);
                    continue;
                }
                if (t < v.BlastAt) continue;
                previews.RemoveAt(i);
                ScWorldSound.At(ScWorldSound.DroneShow, v.At, v.Scale);
            }
            for (int i = live.Count - 1; i >= 0; i--)
            {
                if (i >= live.Count) continue;
                ScMilStrike k = live[i];
                try { StepOne(w, k, t); }
                catch (Exception e)
                {
                    live.Remove(k);                        // never a second blast, never a loop of the same fault
                    ScLog.Once("mil-drone-step", e);
                }
            }
        }

        private static void StepOne(World w, ScMilStrike k, float t)
        {
            EntityPlayer caller = ScMilDrops.CallerOf(k.CallerEid, k.Payer);
            if (k.ImpactAt >= 0f)                                                      // the blast is done: GRANITE's last word
            {
                if (t < k.ImpactAt) return;
                live.Remove(k);
                Say(k, caller, ScMilVoice.DroneImpact);
                return;
            }
            string why = WhyOff(w, k, caller);
            if (why != null) { Fail(k, caller, why, false); return; }
            if (k.BlastAt < 0f)
            {
                if (t < k.AwayAt) return;
                if (!BlastPoint(w, k.X, k.Z, out k.At)) { Fail(k, caller, "no ground at the target", false); return; }
                k.BlastAt = t + MissilePeakSeconds;                                    // from the sound's real start, whatever the frame before it took
                ScWorldSound.At(ScWorldSound.DroneMissile, k.At, ScConfig.MilitaryDroneBlastScale);
                Say(k, caller, ScMilVoice.DroneAway);
                return;
            }
            if (t < k.BlastAt) return;
            k.ImpactAt = t + ImpactSeconds;                                            // first: one blast, whatever follows
            CommunityState cs = ScCommunities.ById(k.Cid);
            if (!k.Forced) cs.Community.Mil.Strike = null;                             // nothing to give back any more
            Blast(w, k, caller);
            if (!k.Forced) using (ScRegistry.Use(k.Cid)) { ScMilitary.Count(cs.Community, "strikes"); ScRegistry.SaveAtomic(); }
        }

        /// <summary>Why a strike whose blast is still to come is called off now (null: it goes on) - the class summary's last paragraph.</summary>
        private static string WhyOff(World w, ScMilStrike k, EntityPlayer caller)
        {
            if (!ScConfig.Military) return "GRANITE is off (Military false)";
            if (ScCommunities.ById(k.Cid) == null) return "the community is gone";
            if (caller == null) return "the caller left the game";
            if (!k.Forced && !ScPlayers.InCommunity(caller, k.Cid)) return "the caller is no longer in the community";    // (forced: the console community's)
            return BoxLoaded(w, k.X, k.Z) ? null : "the ground at the target is no longer loaded";
        }

        private static void Say(ScMilStrike k, EntityPlayer caller, string stem)
        {
            if (caller == null || ScCommunities.ById(k.Cid) == null) return;
            using (ScRegistry.Use(k.Cid)) ScMilVoice.ToCaller(caller, stem);
        }

        /// <summary>
        /// The blast, the caller's (every machine shows it: the game's own explosion package, and round MIL5a's look). Two of the game's
        /// explosions in one frame: the first hits bodies only, from Rise higher, with the sound, light and push; the second hits blocks
        /// only, from the blast's own point, and shows nothing. The log says how many bodies it reached and killed.
        /// </summary>
        private static void Blast(World w, ScMilStrike k, EntityPlayer caller)
        {
            ExplosionData d = Data(), blocks = d;
            d.BlockRadius = 0f;                    // no block is this near: the point's own column is open sky
            d.BlockDamage = d.EntityRadius;        // the game's package to the clients swaps the two: this is the reach of their push (GameManager.explode, 3.5)
            blocks.EntityDamage = 0f;
            blocks.EntityRadius = 1;
            blocks.ParticleIndex = Unseen();
            Vector3 body = k.At + Vector3.up * Rise();
            var near = new List<EntityAlive>();
            float r2 = (float)d.EntityRadius * d.EntityRadius;
            List<Entity> all = w.Entities.list;
            for (int i = 0; i < all.Count; i++)
            {
                EntityAlive e = all[i] as EntityAlive;
                if (e != null && !e.IsDead() && (e.position - body).sqrMagnitude <= r2) near.Add(e);
            }
            blasts++;
            GameManager.Instance.ExplosionServer(body, World.worldToBlockPos(body), Quaternion.identity, d, caller.entityId, 0f, false, null);
            if (blocks.BlockDamage > 0f && blocks.BlockRadius > 0f)
                GameManager.Instance.ExplosionServer(k.At, World.worldToBlockPos(k.At), Quaternion.identity, blocks, caller.entityId, 0f, false, null);
            if (ScDroneBlast.Bigger(ScConfig.MilitaryDroneBlastScale)) ScWorldSound.At(ScWorldSound.DroneBlast, k.At, ScConfig.MilitaryDroneBlastScale);
            int dead = 0;
            foreach (EntityAlive e in near) if (e == null || e.IsDead()) dead++;
            ScLog.Out("military: GRANITE's drone strike went off at " + World.worldToBlockPos(k.At) + " for " + k.CallerName + (k.Forced ? " (forced)" : "") + " - entity damage "
                      + ScConfig.MilitaryDroneEntityDamage + " or more within " + ScConfig.MilitaryDroneRadiusFull + " m (" + Num(d.EntityDamage) + " at the center), nothing from " + d.EntityRadius + " m; block damage " + Num(blocks.BlockDamage) + " within " + Num(blocks.BlockRadius) + " m, particle " + d.ParticleIndex
                      + "; " + near.Count + " bodies in reach, " + dead + " dead now");
        }

        /// <summary>
        /// An explosion number the game has no prefab for: nothing shows, and it is still not 0, which SCore's fire (where it is on)
        /// takes for no blast at all. 0 when every number is taken.
        /// </summary>
        private static int Unseen()
        {
            Transform[] have = WorldStaticData.prefabExplosions;
            for (int i = have != null ? have.Length - 1 : 0; i > 0; i--) if (have[i] == null) return i;
            return 0;
        }

        private static string Num(float f) { return f.ToString("0.##", CultureInfo.InvariantCulture); }

        /// <summary>How far over a blast's own point the part that hits bodies goes off (BodyRise), as the settings make the reach.</summary>
        internal static float Rise() { return Mathf.Min(BodyRise, Math.Max(1, ScConfig.MilitaryDroneRadiusEntities) * 0.1f); }

        /// <summary>
        /// Round MIL5a: the damage the game is handed for the blast's center. The game takes a body part's damage as that x its class's
        /// explosion multiplier x (1 - its distance / the reach) (Explosion.AttackEntites, 3.5), so only the center would get the
        /// setting's number. This one makes it the setting's number at MilitaryDroneRadiusFull along the ground, down to a crawler's
        /// height: x reach / (reach - full), full being the slant from the blast's point (Rise) - 41,700 for 10,000 at 15 of 20 m;
        /// nearer it is more, 0 at the reach.
        /// Large numbers: the settings' limits keep it to 80 million, and a class's multiplier (2 at most in the game's own) far
        /// from an int's end. On the wire it is a ushort (NetPackageDamageEntity.Setup), which the game cuts to 65,535 and does not
        /// let run over: a client reads a smaller number than the server used, for a zombie the server owns and has killed already
        /// (the Fatal flag travels beside it). A joined player's own body takes that number on their machine: many times their health.
        /// </summary>
        internal static float CenterDamage()
        {
            int reach = Math.Max(1, ScConfig.MilitaryDroneRadiusEntities), full = Math.Max(0, Math.Min(ScConfig.MilitaryDroneRadiusFull, reach - 1));
            float up = Rise() + BlastHeight - 1f, slant = Mathf.Min(Mathf.Sqrt((float)full * full + up * up), reach - 0.5f);
            return Mathf.Round(Math.Max(0, ScConfig.MilitaryDroneEntityDamage) * (float)reach / (reach - slant));
        }

        /// <summary>
        /// The blast's data: the high-explosive rocket's as the game read it (a struct: the copy's own numbers are set, its block
        /// bonuses, blast power, damage type and buffs stay the rocket's) with the settings' damage, radii and particle. The block damage is
        /// MilitaryDroneBlockDamagePercent of the setting, not of CenterDamage. No rocket in this game: the same numbers with nothing
        /// else set.
        /// </summary>
        internal static ExplosionData Data()
        {
            ExplosionData d = new ExplosionData(new DynamicProperties());
            ItemClass rocket = ItemClass.GetItemClass(RocketItem, true);
            if (rocket != null && rocket.Actions != null)
                foreach (ItemAction a in rocket.Actions)
                {
                    ItemActionProjectile p = a as ItemActionProjectile;
                    if (p == null) continue;
                    d = p.Explosion;
                    break;
                }
            d.EntityDamage = CenterDamage();
            d.BlockDamage = Math.Max(0, ScConfig.MilitaryDroneEntityDamage) * Mathf.Max(0f, ScConfig.MilitaryDroneBlockDamagePercent) / 100f;
            d.EntityRadius = Math.Max(1, ScConfig.MilitaryDroneRadiusEntities);
            d.BlockRadius = Mathf.Max(0f, ScConfig.MilitaryDroneRadiusBlocks);
            d.ParticleIndex = Particle();
            d.Duration = 0f;
            return d;
        }

        /// <summary>MilitaryDroneParticle when the game has that explosion (WorldStaticData.prefabExplosions), else the rocket's own.</summary>
        internal static int Particle()
        {
            int n = ScConfig.MilitaryDroneParticle;
            Transform[] have = WorldStaticData.prefabExplosions;
            if (have != null && n > 0 && n < have.Length && have[n] != null) return n;
            ScLog.Once("mil-drone-particle-" + n, "military: the game has no explosion " + n + " (MilitaryDroneParticle) - the drone strike shows the rocket's (" + RocketParticle + ")");
            return RocketParticle;
        }

        // ------------------------------------------------------------------ called off ----

        /// <summary>
        /// Called off before the blast: the Influence back to the caller in the community it was charged in, the clock back when
        /// unchanged, the caller told when they are in the world (noRefundTell: "called off" only - a disband that zeroes the
        /// Influence next), a ledger line, saved. No line of GRANITE's: its called-off lines are about a crate.
        /// </summary>
        private static void Fail(ScMilStrike k, EntityPlayer caller, string why, bool noRefundTell)
        {
            live.Remove(k);
            if (k.Forced)
            {
                ScLog.Out("military: the forced drone strike on " + k.X + ", " + k.Z + " is called off - " + why);
                return;
            }
            calledOff++;
            CommunityState cs = ScCommunities.ById(k.Cid);
            Community c = cs != null ? cs.Community : null;
            if (c != null)
            {
                c.Mil.Strike = null;
                if (ScMilitary.Clock(c, Kind) == k.ClockSet)
                {
                    if (k.ClockBefore == 0UL) c.Mil.Clocks.Remove(Kind);
                    else c.Mil.Clocks[Kind] = k.ClockBefore;
                }
            }
            int back = 0;
            if (k.Charge > 0)
            {
                if (ScInfluence.Refund(k.ChargeCid, k.Payer ?? "", k.Charge, "GRANITE's drone strike was called off (" + why + ")")) back = k.Charge;
                else ScLog.Warn("influence: GRANITE's drone strike was called off (" + why + ") - the " + k.Charge + " could not go back to " + ScInfluence.Who(k.Payer ?? ""));
            }
            if (caller != null) ScCommunity.TellKey(caller, back > 0 && !noRefundTell ? "scMilDropRefund" : "scMilDropFailed", "ui_denied", ScCommunity.LocArg("scMilWhatDrone"), back);
            if (cs != null) using (ScRegistry.Use(cs.Id)) ScOutposts.NoteLedger(string.Format(L("scMilLedgerRefund"), L("scMilWhatDrone"), back));
            ScLog.Out("military: GRANITE's drone strike for community " + k.Cid + " is called off - " + why + "; " + back + " Influence back, the clock back");
            ScRegistry.SaveAtomic();
        }

        /// <summary>
        /// Once a second (ScTicker), each community online in its scope: a paid strike saved with the community that nothing in the
        /// air holds - the game was closed before its blast - is called off (the Influence and the clock back).
        /// </summary>
        public static void Tick(World w, EntityPlayer player)
        {
            try
            {
                if (!ScCommunity.IsHost || w == null || !ScRegistry.Loaded) return;
                Community c = ScRegistry.Community;
                ScMilStrike k = c != null ? c.Mil.Strike : null;
                if (k == null || live.Contains(k)) return;
                k.Cid = ScRegistry.CurrentId;
                ScMilStrike air = InAir();
                if (air != null && !air.Forced && air.ClockSet == k.ClockSet) { c.Mil.Strike = air; return; }    // the registry read again under a strike in the air
                Fail(k, ScMilDrops.CallerOf(k.CallerEid, k.Payer), "the game was closed before the blast", false);
            }
            catch (Exception e)
            {
                ScLog.Once("mil-drone-tick", e);
            }
        }

        /// <summary>
        /// The community's strike ends with the community (ScMembership: a disband, a record joining another; beside
        /// ScMilOverwatch.Retire): called off and refunded while there is a community to refund in. influenceLost: the disband then
        /// zeroes its Influence, so the caller is not told of a refund. Never throws.
        /// </summary>
        internal static void Retire(CommunityState cs, string why, bool influenceLost)
        {
            if (cs == null || cs.Community == null) return;
            try
            {
                for (int i = live.Count - 1; i >= 0; i--)
                {
                    ScMilStrike k = live[i];
                    if (k.Cid != cs.Id) continue;
                    if (k.ImpactAt >= 0f) live.RemoveAt(i);                            // the blast is done: only its line was left
                    else Fail(k, ScMilDrops.CallerOf(k.CallerEid, k.Payer), why, influenceLost);
                }
                ScMilStrike saved = cs.Community.Mil.Strike;
                if (saved == null) return;
                saved.Cid = cs.Id;
                Fail(saved, ScMilDrops.CallerOf(saved.CallerEid, saved.Payer), why, influenceLost);
            }
            catch (Exception e)
            {
                ScLog.Once("mil-drone-retire", e);
            }
        }

        // ------------------------------------------------------------------ the save ----

        /// <summary>mildrone=chargecid:charge:clockbefore:clockset:payer (the payer %-escaped) - a paid strike whose blast has not gone off. Server only.</summary>
        internal static void Write(Community c, StringBuilder sb)
        {
            ScMilStrike k = c != null ? c.Mil.Strike : null;
            if (k == null || sb == null) return;
            sb.AppendLine("mildrone=" + k.ChargeCid.ToString(CultureInfo.InvariantCulture) + ":" + k.Charge.ToString(CultureInfo.InvariantCulture) + ":"
                          + k.ClockBefore.ToString(CultureInfo.InvariantCulture) + ":" + k.ClockSet.ToString(CultureInfo.InvariantCulture) + ":" + ScInfluence.Esc(k.Payer ?? ""));
        }

        /// <summary>mildrone= into the community. A value that does not read is skipped (logged).</summary>
        internal static void Parse(Community c, string val)
        {
            if (c == null) return;
            c.Mil.Strike = null;
            string[] f = (val ?? "").Split(new[] { ':' }, 5);
            int cid, charge;
            ulong before, set;
            if (f.Length < 5 || !int.TryParse(f[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out cid)
                || !int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out charge)
                || !ulong.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out before)
                || !ulong.TryParse(f[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out set))
            {
                ScLog.Warn("registry: mildrone '" + val + "' does not read - skipped (round MIL5)");
                return;
            }
            c.Mil.Strike = new ScMilStrike { ChargeCid = cid, Charge = Math.Max(0, Math.Min(charge, ScInfluence.MaxBalance)), ClockBefore = before, ClockSet = set, Payer = ScInfluence.Unesc(f[4]) };
        }

        // ------------------------------------------------------------------ the radio's line ----

        /// <summary>
        /// The Support section's drone line (the server's words; a client gets it in the view): the strike in the air and its seconds
        /// left, else why none can be called (ready false), else what it does and costs. ready: the button can be pressed - whether
        /// a spot can be struck is the aiming's answer.
        /// </summary>
        public static string Line(EntityPlayer p, out bool ready)
        {
            ready = false;
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) return "";
            ScMilStrike k = InAir();
            if (k != null)
            {
                float left = (k.BlastAt >= 0f ? k.BlastAt : k.AwayAt + MissilePeakSeconds) - Time.time;
                return string.Format(L("scMilDroneActive"), k.CallerName.Length > 0 ? k.CallerName : "?", Math.Max(0, Mathf.CeilToInt(left)));
            }
            string refusal;
            string why = p != null && !ScActions.Allowed(p, ScActionAccess.Owner) ? L("scActionDenied") : WhyNot(out refusal);     // the act's own access
            if (why != null) return string.Format(L("scMilSupportWhy"), L("scMilSupportDrone"), why);
            ready = true;
            int cost = Cost();
            return string.Format(L("scMilDroneOffer"), cost > 0 ? string.Format(L("scMilCost"), cost) : L("scMilCostFree"), Math.Max(1, ScConfig.MilitaryDroneRange));
        }

        // ------------------------------------------------------------------ the console ----

        /// <summary>
        /// sc mil drone [status | check [x z] | strike [x z] [force] | show [scale] [x z]]: status (default) - the strike in the air, the
        /// blast's numbers, the counters; check - what GRANITE would answer for the spot I look at (or this column) now, nothing sent;
        /// strike - a strike on it now: free, no clock, any level, the target's refusals as in play (force: only the ground's), no
        /// danger-close question; show (round MIL5a) - only what a strike there looks and sounds like (ShowCmd).
        /// </summary>
        public static void ConsoleCmd(List<string> p, Action<string> output, EntityPlayer me)
        {
            string a = p.Count > 2 ? p[2].ToLowerInvariant() : "status";
            if (a == "status")
            {
                foreach (string line in StatusLines()) output("[SC] " + line);
                return;
            }
            if (a == "show") { ShowCmd(p, output, me); return; }
            bool force = p.Count > 3 && p[p.Count - 1].ToLowerInvariant() == "force";
            int n = p.Count - 3 - (force ? 1 : 0), x = 0, z = 0;
            if ((a != "check" && a != "strike") || (force && a == "check") || (n != 0 && n != 2)
                || (n == 2 && (!int.TryParse(p[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out x) || !int.TryParse(p[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out z))))
            {
                output("[SC] usage: sc mil drone [status | check [x z] | strike [x z] [force] | show [scale] [x z]]");
                return;
            }
            if (me == null) { output("[SC] sc mil drone " + a + " needs a player in the world (the strike is theirs)"); return; }
            if (n == 0)
            {
                EntityPlayerLocal lp = me as EntityPlayerLocal;
                Vector3 spot;
                if (lp == null) { output("[SC] the server does not know where a joined player looks: sc mil drone " + a + " <x> <z>"); return; }
                if (!ScDroneAim.LookAt(lp, out spot)) { output("[SC] nothing there: look at the ground, or give the column (sc mil drone " + a + " <x> <z>)"); return; }
                x = Mathf.FloorToInt(spot.x);
                z = Mathf.FloorToInt(spot.z);
            }
            if (Math.Abs((long)x) > 100000L || Math.Abs((long)z) > 100000L) { output("[SC] " + x + ", " + z + " is no place on a map"); return; }
            World w = ScCommunity.World;
            string why;
            bool noFire;
            string no = TargetWhyNot(w, me, x, z, out why, out noFire);
            if (a == "check")
            {
                string refusal, names;
                string first = WhyNot(out refusal);
                output("[SC] the call: " + (first ?? "open"));
                output("[SC] the target " + x + ", " + z + ": " + (no != null ? no + " (" + why + ")" : "clear"));
                int own = w != null ? OwnInBox(w, x, z, out names) : 0;
                if (own > 0) output("[SC] danger close: " + own + " of " + ScRegistry.Current.Label + "'s own in the blast box");
                return;
            }
            if (!ScConfig.Military) { output("[SC] GRANITE is off (Military false)"); return; }
            if (InAir() != null) { output("[SC] a strike is in the air already"); return; }
            if (no != null && !(force && w != null && BoxLoaded(w, x, z)))
            {
                output("[SC] refused: " + no + " (" + why + ")" + (force ? "" : " - add force to skip all but the ground's check"));
                return;
            }
            Send(new ScMilStrike { Payer = ScPlayers.IdOf(me) ?? "", Forced = true }, me, x, z);
            ScMilVoice.ToCaller(me, ScMilVoice.DroneInbound);
            output("[SC] a drone strike on " + x + ", " + z + " (forced: free, no clock) - the blast in about "
                   + Mathf.RoundToInt(ScConfig.MilitaryDroneFlightSeconds + MissilePeakSeconds) + " s");
        }

        /// <summary>
        /// Round MIL5a: sc mil drone show [scale] [x z] - the missile and the whole blast where I look (or on this column), as a strike's
        /// is seen and heard by everyone near, the shake too, at this scale (default MilitaryDroneBlastScale): the tool to tune it. No
        /// damage to anything, no push, no noise for zombies, nothing charged, no clock, no refusal but ground that is not loaded. Typed
        /// in this machine's own console, which hides the view, it waits until that is closed.
        /// </summary>
        private static void ShowCmd(List<string> p, Action<string> output, EntityPlayer me)
        {
            int n = p.Count - 3, x = 0, z = 0;
            float scale = ScConfig.MilitaryDroneBlastScale;
            bool sized = n == 1 || n == 3, placed = n >= 2;
            if (n > 3 || (sized && (!float.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out scale) || float.IsNaN(scale) || scale < 0f || scale > ScDroneBlast.MaxScale))
                || (placed && (!int.TryParse(p[p.Count - 2], NumberStyles.Integer, CultureInfo.InvariantCulture, out x) || !int.TryParse(p[p.Count - 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out z))))
            {
                output("[SC] usage: sc mil drone show [scale] [x z] - the scale is 0 to " + Num(ScDroneBlast.MaxScale) + " (MilitaryDroneBlastScale is " + Num(ScConfig.MilitaryDroneBlastScale) + "; 1 or less: the game's own explosion alone)");
                return;
            }
            if (!placed)
            {
                EntityPlayerLocal lp = me as EntityPlayerLocal;
                Vector3 spot;
                if (lp == null) { output("[SC] the server does not know where a joined player looks: sc mil drone show [scale] <x> <z>"); return; }
                if (!ScDroneAim.LookAt(lp, out spot)) { output("[SC] nothing there: look at the ground, or give the column (sc mil drone show [scale] <x> <z>)"); return; }
                x = Mathf.FloorToInt(spot.x);
                z = Mathf.FloorToInt(spot.z);
            }
            World w = ScCommunity.World;
            Vector3 at;
            if (w == null || Math.Abs((long)x) > 100000L || Math.Abs((long)z) > 100000L || !BlastPoint(w, x, z, out at)) { output("[SC] the ground at " + x + ", " + z + " is not loaded"); return; }
            var watcher = me as EntityPlayerLocal;
            previews.RemoveAll(v => v.BlastAt < 0f && ReferenceEquals(v.Watcher, watcher));       // one waits at a time: the last one typed
            previews.Add(new Preview { At = at, Scale = scale, Watcher = watcher, Until = Time.time + 120f });
            ScDroneBlast.Prepare(scale);
            output("[SC] the blast at " + x + ", " + z + " about 2 s " + (watcher != null ? "after you close the console" : "from now") + ", scale " + Num(scale) + (ScDroneBlast.Bigger(scale) ? " (about " + Num(Mathf.Round(ScDroneBlast.Meters(scale))) + " m in radius)" : " (the game's own explosion alone)")
                   + " - to look at only: no damage, nothing charged");
        }

        /// <summary>sc mil drone status, sc mil: the scope's strike, the blast's numbers, the counters.</summary>
        internal static List<string> StatusLines()
        {
            var o = new List<string>();
            ScMilStrike k = ScRegistry.Loaded ? InAir() : null;
            if (k == null) o.Add("drone strike: none in the air");
            else
                o.Add("drone strike: on " + k.X + ", " + k.Z + " for " + (k.CallerName.Length > 0 ? k.CallerName : "?") + (k.Forced ? " (forced)" : ", " + k.Charge + " Influence") + " - "
                      + (k.BlastAt >= 0f ? "the missile is away, the blast in " + Num(Mathf.Max(0f, k.BlastAt - Time.time)) + " s" : "away in " + Num(Mathf.Max(0f, k.AwayAt - Time.time)) + " s"));
            ExplosionData d = Data();
            o.Add("drone blast: entity damage " + ScConfig.MilitaryDroneEntityDamage + " or more within " + ScConfig.MilitaryDroneRadiusFull + " m (" + Num(d.EntityDamage) + " at the center), nothing from " + d.EntityRadius + " m; block damage " + Num(d.BlockDamage) + " within " + Num(d.BlockRadius)
                  + " m, particle " + d.ParticleIndex + ", look x" + Num(ScConfig.MilitaryDroneBlastScale) + " (about " + Num(Mathf.Round(Mathf.Max(ScDroneBlast.GameMeters, ScDroneBlast.Meters(ScConfig.MilitaryDroneBlastScale)))) + " m in radius); the box " + BoxHalf() + " m each way, " + EnclavePad + " m clear of an enclave, no player within " + ScConfig.MilitaryDronePlayerGap + " m");
            o.Add("drone counters: " + called + " sent, " + blasts + " blast(s), " + refusedTargets + " target(s) refused, " + dangers + " danger close, " + calledOff + " called off; "
                  + ScWorldSound.Report() + "; the blast's look: " + ScDroneBlast.Report());
            return o;
        }
    }
}
