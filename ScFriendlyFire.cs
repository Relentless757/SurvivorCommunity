using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>Round FF1: how a body stands to a player who hits it (ScFriendlyRule.Stand).</summary>
    public enum ScStand
    {
        /// <summary>Not one of this rule's people: the next rule is asked.</summary>
        NotTheirs,
        /// <summary>Theirs, with no warning due: against this player already, or the player's own (friendly fire decides those).</summary>
        Unprotected,
        /// <summary>Theirs, and friendly to this player: warnings first, then Turn.</summary>
        Friendly,
        /// <summary>Theirs, and they never turn on anyone (a favor's partner, the stranded soldier): a "Watch it!" each time, the damage always cut.</summary>
        Spared
    }

    /// <summary>
    /// Round FF1: one kind of friendly people for ScFriendlyFire - who they are, which group of them would turn, and how it turns.
    /// A new kind (GRANITE's patrols) is one class of this and one ScFriendlyFire.Add at start-up: the warnings, the combat test,
    /// the damage cut, the refused buffs and knockdowns, the joined players' side and the console then cover it.
    /// Main thread only.
    /// </summary>
    public abstract class ScFriendlyRule
    {
        /// <summary>For the log and the console ("enclave").</summary>
        public abstract string Name { get; }

        /// <summary>
        /// This body, toward this player, and the id of the group that would turn (the warnings are counted per player and group). On
        /// the server from the records; on a client (ScRegistry.Loaded false) from the body's synced cvars, for what its player sees.
        /// </summary>
        public abstract ScStand Stand(EntityAlive npc, EntityPlayer player, out int group);

        /// <summary>Server: a landed hit after every warning, not a killing one (a death has its own rule): they turn on the player. Safe to call when they have already.</summary>
        public abstract void Turn(EntityAlive npc, EntityPlayer player);

        /// <summary>Server: a warning was just given - what it costs, if anything.</summary>
        public virtual void Warned(EntityAlive npc, EntityPlayer player, bool inCombat) { }

        /// <summary>
        /// Whether anyone turns on the player after the last warning. False: the last one doesn't say so (another player's companion:
        /// a hit then lands, and that is all).
        /// </summary>
        public virtual bool Turns(EntityAlive npc, EntityPlayer player) { return true; }

        /// <summary>The group for the log and the console.</summary>
        public virtual string GroupName(EntityAlive npc, int group) { return Name + " " + group.ToString(CultureInfo.InvariantCulture); }

        /// <summary>
        /// Server, for a body no warning is due from: whether the hitter's own machine can tell that too (by a synced cvar, or because
        /// they are their own). False: the server sends that player each hit's real outcome (ScFriendlyFire.Echo).
        /// </summary>
        public virtual bool ClientCanTell(EntityAlive npc, EntityPlayer player) { return true; }
    }

    /// <summary>
    /// Round FF1 (the user, 2026-12-22): friendly NPCs give warnings before they turn on a player - "at least 5" in combat - and the
    /// player's damage to them is cut by 99% until every warning is given. The user's case: a swing at a zombie in an enclave's siege
    /// clipped the resident beside it.
    ///
    /// WHAT TURNED THEM BEFORE. An enclave gave one warning, then a second hit within two minutes; bands, another community's people
    /// and lone survivors turned on the first hit. And under all of them the game itself: a landed hit makes the attacker the
    /// victim's revenge target (EntityAlive.ProcessDamageResponseLocal), and SCore's IsEnemy names a revenge target an enemy whatever
    /// the factions say - so even the one warned for the first time fought the player at once, for 25 seconds.
    ///
    /// THE COUNT belongs to a player and a group (ScFriendlyRule: the enclave, the band, the other community, the lone survivor).
    /// FriendlyWarningsCombat warnings in combat, FriendlyWarnings out of it; the next counted hit after the last one lands in full
    /// and turns them (Landed, from Patches_Trust: the four rules' own consequences, unchanged). A count with a warning from a fight
    /// in it keeps the higher number, so the hit after the last zombie falls is not the one that turns them. It empties after
    /// FriendlyWarnReset seconds without a hit, and when they turn. Session only.
    ///
    /// ONE ATTACK is one warning (Same): everything within FriendlyWarnGap seconds of the warning (a swing through several people,
    /// pellets, a blast), and hits that keep coming less than HeldGap apart (a held trigger, a chainsaw), however long.
    ///
    /// IN COMBAT (InCombat), judged at each new attack, in the player's favor: see there.
    ///
    /// UNTIL THEN a hit is soft (Soften): the game's own handling of it never runs. The body loses 1% of the damage - of its own
    /// whole health at most, so no blast's 40,000 matters - and never its last point; no knockdown, stagger, stun, lost limb or
    /// limp, no revenge target, no "damaged target" for the player's followers to pick up, no event for a weapon's bleeding to
    /// answer. A harmful buff the player's attack puts on them is refused by itself (RefuseBuff), with the bleeding it would have
    /// stacked (SpareFromCVar), as is a knockdown an item or a vehicle orders beside the damage, or without any (RefuseRagdoll).
    ///
    /// A PLAYER'S TURRETS AND TRAPS (the user, 2026-12-22): nobody aimed, so no warning and no count - and every hit of theirs is
    /// soft for as long as the group is friendly to the owner, the owner's own warnings used up or not. So they never kill one,
    /// knock one down or make the owner their enemy; a group against the owner already takes them whole. ByTrap tells them:
    /// auto turrets, SMG and shotgun turrets, the junk sledge, the robotic drone, blade and dart traps. The electric fence only
    /// gives a buff: ScTrapImmunity.Patch_FenceTouch spares them its touch, RefuseBuff its shock (and the drone's stun). Not
    /// told apart from anyone's, for they name no owner: mines, spikes and barbed wire, and every trap whose owner is offline.
    ///
    /// WHERE (Patches_FriendlyFire). The server decides, always, at the one of three places a hit comes through:
    ///  - EntityAlive.damageEntityLocal: the host's own player and every blast (GRANITE's drone strike) - after every refusal of the
    ///    game's and SCore's, before any of the damage is worked out;
    ///  - ProcessDamageResponse of SCore's two NPC classes: a joined player's hit, worked out on their machine and sent
    ///    (NetPackageDamageEntity) - before the server applies it or passes it on;
    ///  - ProcessDamageResponseLocal of the same two: anything that got here another way.
    /// A client can't skip it: it sends the whole hit as always. For its own screen it treats its player's hit on someone who looks
    /// friendly as soft too (OnOwnHit), so it never shows a death that isn't one; when the server lets a hit through that the client
    /// may have taken for soft, it sends that client the outcome (Echo), as it does the other players.
    ///
    /// SOMEBODY ELSE'S FOLLOWER (ScTrust.FollowsAnother) is whoever they were before: a resident escorted home warns for the
    /// enclave, a drifter for the band, a hired companion for themselves (after the last warning a hit lands, by SCore's PvP rule
    /// as ever, and nobody turns).
    ///
    /// Not covered, as before: one's own members and followers, traders.
    /// </summary>
    public static class ScFriendlyFire
    {
        // ------------------------------------------------------------------ the kinds ----

        private static readonly List<ScFriendlyRule> rules = new List<ScFriendlyRule>
        {
            new EnclaveRule(), new BandRule(), new CommunityRule(), new SoldierRule(), new SurvivorRule()
        };

        /// <summary>A new kind of friendly people (once, at start-up): asked before the ones above, so its Stand tests its own mark first.</summary>
        public static void Add(ScFriendlyRule rule)
        {
            if (rule != null && !rules.Contains(rule)) rules.Insert(0, rule);
        }

        private sealed class EnclaveRule : ScFriendlyRule
        {
            public override string Name { get { return "enclave"; } }
            public override ScStand Stand(EntityAlive npc, EntityPlayer player, out int group) { return ScEnclavePeople.StandTo(npc, player, out group); }
            public override void Turn(EntityAlive npc, EntityPlayer player) { ScEnclavePeople.OnHitBy(npc, player); }
            public override void Warned(EntityAlive npc, EntityPlayer player, bool inCombat) { ScEnclavePeople.OnWarned(npc, player, inCombat); }
            public override string GroupName(EntityAlive npc, int group)
            {
                Enclave e = ScRegistry.Loaded ? ScEnclaves.ById(group) : null;
                return "enclave " + group.ToString(CultureInfo.InvariantCulture) + (e != null ? " '" + e.Name + "'" : "");
            }
        }

        private sealed class BandRule : ScFriendlyRule
        {
            public override string Name { get { return "band"; } }
            public override ScStand Stand(EntityAlive npc, EntityPlayer player, out int group) { return ScBands.StandTo(npc, player, out group); }
            public override void Turn(EntityAlive npc, EntityPlayer player) { ScBands.OnHitBy(npc, player); }
        }

        private sealed class CommunityRule : ScFriendlyRule
        {
            public override string Name { get { return "community"; } }
            public override ScStand Stand(EntityAlive npc, EntityPlayer player, out int group) { return ScRelations.StandTo(npc, player, out group); }
            public override void Turn(EntityAlive npc, EntityPlayer player) { ScRelations.OnMemberHit(npc, player); }
            public override bool ClientCanTell(EntityAlive npc, EntityPlayer player) { return ScRelations.OwnPeople(npc, player); }   // a grudge is never sent (ScRelations.HoldsGrudge)
        }

        /// <summary>GRANITE's stranded soldier: turns on nobody, and is only ever downed. And the Overwatch soldier on loan to another player.</summary>
        private sealed class SoldierRule : ScFriendlyRule
        {
            public override string Name { get { return "soldier"; } }
            public override ScStand Stand(EntityAlive npc, EntityPlayer player, out int group)
            {
                group = npc.entityId;
                return ScMilitary.IsGraniteBody(npc) ? ScStand.Spared : ScStand.NotTheirs;
            }
            public override void Turn(EntityAlive npc, EntityPlayer player) { }
        }

        /// <summary>A lone survivor (ScTrust.Subject: anyone on the NPC framework who is none of the above), and another's hired companion.</summary>
        private sealed class SurvivorRule : ScFriendlyRule
        {
            public override string Name { get { return "survivor"; } }
            public override ScStand Stand(EntityAlive npc, EntityPlayer player, out int group)
            {
                group = npc.entityId;
                if (!ScTrust.Loner(npc) || (ScCommunity.HiredBy(npc) > 0 && !ScTrust.FollowsAnother(npc, player))) return ScStand.NotTheirs;
                if (ScTrust.IsHostileTo(npc, player)) return ScStand.Unprotected;
                return ScRegistry.Loaded && ScFavorPartner.SparedTrust(npc) ? ScStand.Spared : ScStand.Friendly;
            }
            public override void Turn(EntityAlive npc, EntityPlayer player) { ScTrust.OnHitBy(npc, player); }
            public override bool Turns(EntityAlive npc, EntityPlayer player) { return !ScTrust.FollowsAnother(npc, player); }
        }

        /// <summary>
        /// How this body stands to this player, and whose rule says so. Unprotected for everyone no warning is due from: raiders,
        /// the player's own people and traders (ScTrust.PlayerMayHurt), and whoever SCore's faction test names the player's enemy
        /// (0-XNPCCore's own bandits, a group turned hostile). Any machine.
        /// </summary>
        private static ScStand StandOf(EntityAlive npc, EntityPlayer p, out ScFriendlyRule rule, out int group)
        {
            rule = null;
            group = 0;
            if (npc == null || p == null || npc.Buffs == null || npc.IsDead() || !ScNpc.IsFramework(npc) || ScXnpc.IsRaider(npc)
                || !(ScTrust.PlayerMayHurt(npc, p) || ScTrust.FollowsAnother(npc, p)))
                return ScStand.Unprotected;
            for (int i = 0; i < rules.Count; i++)
            {
                ScStand s = rules[i].Stand(npc, p, out group);
                if (s == ScStand.NotTheirs) continue;
                rule = rules[i];
                if (s != ScStand.Unprotected && (EntityTargetingUtilities.IsEnemyByFaction(npc, p) || Learned(rule, group, p))) s = ScStand.Unprotected;
                return s;
            }
            return ScStand.Unprotected;
        }

        private static bool Friendly(ScStand s) { return s == ScStand.Friendly || s == ScStand.Spared; }

        // ------------------------------------------------------------------ what a client was told (Echo) ----

        /// <summary>
        /// A client: the groups the server has just shown to be against its player, by sending that player their own hit's outcome -
        /// until when that is believed (it is told again with each hit; a grudge has no other mark on this machine).
        /// </summary>
        private static readonly Dictionary<string, float> learned = new Dictionary<string, float>();
        private const float LearnedSeconds = 120f;

        private static bool Learned(ScFriendlyRule rule, int group, EntityPlayer p)
        {
            float until;
            return learned.Count > 0 && p is EntityPlayerLocal && learned.TryGetValue(rule.Name + group, out until) && Time.time < until;
        }

        // ------------------------------------------------------------------ the counts ----

        private sealed class Count
        {
            public int PlayerId, Group;
            public ScFriendlyRule Rule;
            /// <summary>The last one hit, for the console.</summary>
            public string Who = "", Whose = "";
            public int Given;
            /// <summary>A warning of this count was given in combat: the higher number stays.</summary>
            public bool Fight;
            public float LastHit, WarnedAt;
            /// <summary>Every warning was given and one more attack came: it and all after it land in full.</summary>
            public bool Spent;
            public float SpentAt = -1f;
            /// <summary>They were seen to be against the player since: the count is over (kept a moment for Echo).</summary>
            public bool Turned;
        }

        private static readonly List<Count> counts = new List<Count>();

        /// <summary>Hits less than this many seconds apart are one held trigger (150 rounds a minute, the slowest automatic fire).</summary>
        private const float HeldGap = 0.4f;
        /// <summary>So long after they turned a joined player's machine may still take them for friendly (the synced marks are on their way).</summary>
        private const float ClientLearnSeconds = 3f;

        private static int warned, turned, softHits, trapHits, buffsRefused, ragdollsRefused, echoes;

        private static Count Find(int playerId, ScFriendlyRule rule, int group)
        {
            for (int i = 0; i < counts.Count; i++)
                if (counts[i].PlayerId == playerId && counts[i].Group == group && ReferenceEquals(counts[i].Rule, rule)) return counts[i];
            return null;
        }

        private static Count Make(EntityPlayer p, ScFriendlyRule rule, int group)
        {
            // the ones that emptied go now and then: nothing else walks the list
            for (int i = counts.Count - 1; i >= 0; i--) if (Over(counts[i], Time.time)) counts.RemoveAt(i);
            var c = new Count { PlayerId = p.entityId, Rule = rule, Group = group };
            counts.Add(c);
            return c;
        }

        /// <summary>Emptied: FriendlyWarnReset without a hit, or they turned (kept while a client may still need telling).</summary>
        private static bool Over(Count c, float t)
        {
            return t - c.LastHit > ScConfig.FriendlyWarnReset || (c.Turned && t - c.SpentAt > ClientLearnSeconds);
        }

        /// <summary>This hit belongs to the attack the last warning was given for.</summary>
        private static bool Same(Count c, float t)
        {
            return t - c.WarnedAt < ScConfig.FriendlyWarnGap || t - c.LastHit < HeldGap;
        }

        private static int Limit(Count c, bool fight)
        {
            return fight || (c != null && c.Fight) ? Math.Max(ScConfig.FriendlyWarnings, ScConfig.FriendlyWarningsCombat) : ScConfig.FriendlyWarnings;
        }

        /// <summary>World start (ModApi): nothing carries into a new world.</summary>
        public static void Reset()
        {
            counts.Clear();
            fought.Clear();
            shields.Clear();
            learned.Clear();
            ownHit = processing = trapBody = null;
            bumping = null;
            cleared = null;
            warned = turned = softHits = trapHits = buffsRefused = ragdollsRefused = echoes = 0;
        }

        // ------------------------------------------------------------------ the verdict (the server) ----

        /// <summary>
        /// A turret's or a trap's hit, which names its owner as the attacker: by the game's own mark (the auto turret, the blade and
        /// the dart trap; the only one that reaches the server with a joined player's hit) or by its creator (the junk turrets, the
        /// junk sledge and the drone, which all fire on the server).
        /// </summary>
        internal static bool ByTrap(DamageSource src)
        {
            return src.bTrapKillXP || (src.CreatorEntityId != -1 && src.CreatorEntityId != src.getEntityId());
        }

        /// <summary>The player behind a hit, or null; trap: their turret's or trap's, not their own.</summary>
        private static EntityPlayer Hitter(EntityAlive npc, DamageSource src, out bool trap)
        {
            trap = false;
            if (src == null || npc == null || npc.world == null) return null;
            int id = src.getEntityId();
            if (id < 0) return null;
            trap = ByTrap(src);
            return npc.world.GetEntity(id) as EntityPlayer;
        }

        /// <summary>The last soft hit of a turret or trap: whatever its owner does to this body in the same frame came with it (its buffs, its knockdown).</summary>
        private static EntityAlive trapBody;
        private static int trapOwner, trapFrame;

        private static bool TrapJustHit(EntityAlive npc, EntityPlayer p)
        {
            return ReferenceEquals(trapBody, npc) && trapOwner == p.entityId && trapFrame == Time.frameCount;
        }

        /// <summary>SCore refuses this body's damage itself (away on a run, invulnerable): no hit, so nothing to count.</summary>
        private static bool Untouchable(EntityAlive npc)
        {
            return ScNpc.IsOnMission(npc) || EntityUtilities.GetBoolValue(npc.entityId, "Invulnerable") || npc.Buffs.HasBuff("buffInvulnerable");
        }

        /// <summary>
        /// Server, once for each hit that is about to land: true when it is soft. Counts it, warns, or finds every warning given and
        /// lets it (and the rest) through. tell: the hitter's own machine will have taken it for a soft one - Echo it. A turret's or a
        /// trap's (trap): soft on anyone friendly to its owner, nothing counted.
        /// </summary>
        private static bool Judge(EntityAlive npc, EntityPlayer p, DamageSource src, bool trap, out bool tell)
        {
            tell = false;
            ScFriendlyRule rule;
            int group;
            ScStand stand = StandOf(npc, p, out rule, out group);
            if (rule == null) return false;
            if (trap)
            {
                if (!Friendly(stand))
                {
                    tell = !rule.ClientCanTell(npc, p);
                    return false;
                }
                trapHits++;
                trapBody = npc;
                trapOwner = p.entityId;
                trapFrame = Time.frameCount;
                return true;
            }
            float t = Time.time;
            Count c = Find(p.entityId, rule, group);
            if (!Friendly(stand))
            {
                if (c != null && !c.Turned)
                {
                    c.Turned = true;
                    if (c.SpentAt < 0f) c.SpentAt = t;
                }
                tell = !rule.ClientCanTell(npc, p) || (c != null && t - c.SpentAt < ClientLearnSeconds);
                return false;
            }
            if (c != null && (c.Turned || Over(c, t)))       // turned and forgiven since, or a while without a hit: from the start
            {
                counts.Remove(c);
                c = null;
            }
            if (c != null && c.Spent)
            {
                c.LastHit = t;
                tell = true;
                return false;
            }
            if (src.BuffClass != null) return true;          // a bleed or a burn of the player's: cut, and no attack of its own
            string name = ScCommunity.DisplayName(npc);
            if (c != null && Same(c, t))
            {
                c.LastHit = t;
                c.Who = name;
                return true;
            }
            string why;
            bool fight = InCombat(npc, p, out why);
            string whose = rule.GroupName(npc, group);
            if (c == null) c = Make(p, rule, group);
            c.LastHit = t;
            c.Who = name;
            c.Whose = whose;
            if (stand == ScStand.Spared)
            {
                c.WarnedAt = t;
                warned++;
                ScCommunity.TellKey(p, "scEncWarn", "ui_denied", name);
                ScLog.Out("friendly fire: " + p.EntityName + " hit " + name + " (" + npc.entityId + ", " + whose + ") - they never turn; the damage is cut");
                return true;
            }
            int limit = Limit(c, fight);
            if (c.Given >= limit)
            {
                c.Spent = true;
                c.SpentAt = t;
                turned++;
                tell = true;
                ScLog.Out("friendly fire: " + p.EntityName + " hit " + name + " (" + npc.entityId + ", " + whose + ") after " + c.Given + " of " + limit + " warning(s)"
                          + (fight ? ", in combat: " + why : ", out of combat") + " - it lands in full" + (rule.Turns(npc, p) ? " and turns them" : ""));
                return false;
            }
            c.Given++;
            c.WarnedAt = t;
            if (fight) c.Fight = true;
            warned++;
            int left = limit - c.Given;
            if (left > 1) ScCommunity.TellKey(p, "scFfWarn", "ui_denied", name, left);
            else ScCommunity.TellKey(p, left == 1 ? "scFfWarnOne" : rule.Turns(npc, p) ? "scFfWarnLast" : "scEncWarn", "ui_denied", name);
            ScLog.Out("friendly fire: " + p.EntityName + " hit " + name + " (" + npc.entityId + ", " + whose + ") - warning " + c.Given + " of " + limit
                      + (fight ? ", in combat: " + why : c.Fight ? ", the fight is over" : ", out of combat"));
            rule.Warned(npc, p, fight);
            return true;
        }

        /// <summary>
        /// A soft hit: FriendlyWarnDamageCut off its damage (of at most their whole health), never their last point, nothing else -
        /// and whatever grudge the body itself still held against the player goes. Returns what the game would have: the response,
        /// which it sends on to the other players and hands to the attacker's items (RecordedDamage with no damage in it: a weapon's
        /// "damaged" events, which start the bleeding, don't fire).
        /// </summary>
        private static DamageResponse Soften(EntityAlive npc, EntityPlayer p, DamageSource src, int strength, EnumBodyPartHit part)
        {
            softHits++;
            Stat health = npc.Stats.Health;
            float now = health.Value;
            float hurt = Mathf.Min(Mathf.Max(0, strength), npc.GetMaxHealth()) * (1f - ScConfig.FriendlyWarnDamageCut);
            float left = Mathf.Max(now - hurt, Mathf.Min(now, 1f));
            if (left < now) health.Value = left;
            if (npc.GetRevengeTarget() == p) npc.SetRevengeTarget(null);
            if (npc.GetAttackTarget() == p) npc.SetAttackTarget(null, 0);
            Shield(npc);
            DamageResponse r = Quiet(src, part);
            npc.RecordedDamage = r;
            r.Strength = r.ModStrength = Mathf.FloorToInt(now) - Mathf.FloorToInt(left);
            return r;
        }

        /// <summary>A response with nothing in it: no damage, no flinch, no stun.</summary>
        private static DamageResponse Quiet(DamageSource src, EnumBodyPartHit part)
        {
            DamageResponse r = DamageResponse.New(src, false);
            r.PainHit = false;
            r.HitBodyPart = part;
            return r;
        }

        // ------------------------------------------------------------------ the three ways a hit comes (Patches_FriendlyFire) ----

        /// <summary>A client: the body its player's hit is being worked out on now, and whether this machine's handling of it is kept quiet (BeforeLocal).</summary>
        private static EntityAlive ownHit;
        private static bool ownQuiet;
        /// <summary>The body whose landed, whole hit the game is handling now: a knockdown inside it is that hit's.</summary>
        private static EntityAlive processing;
        /// <summary>The hit Judge just let through, on its way to ProcessDamageResponseLocal: not judged again there.</summary>
        private static DamageSource cleared;

        /// <summary>
        /// EntityAlive.damageEntityLocal, before it: a hit worked out on this machine. The server's own (its player's, a blast's):
        /// judged; true with the response when it is soft. A client's: the game works the whole hit out, for the server, and this
        /// machine shows nothing of it on someone who looks friendly (mark: EndOwnHit after).
        /// </summary>
        internal static bool OnOwnHit(EntityAlive npc, DamageSource src, int strength, ref DamageResponse result, out bool mark)
        {
            mark = false;
            bool trap;
            EntityPlayer p = Hitter(npc, src, out trap);
            if (p == null) return false;
            if (!ScCommunity.IsHost)
            {
                // (a trap's too: every machine works out a dart, and whoever mans an auto turret its shots)
                if (!npc.isEntityRemote || !(trap || p is EntityPlayerLocal) || src.BuffClass != null || !ScNet.ServerMatches) return false;
                ScFriendlyRule rule;
                int group;
                ownQuiet = Friendly(StandOf(npc, p, out rule, out group));
                ownHit = npc;
                mark = true;
                return false;
            }
            if (!ScRegistry.Loaded || npc.isEntityRemote) return false;
            bool tell;
            if (Judge(npc, p, src, trap, out tell))
            {
                result = Soften(npc, p, src, strength, src.GetEntityDamageBodyPart(npc));
                return true;
            }
            cleared = src;
            return false;
        }

        internal static void EndOwnHit() { ownHit = null; }

        /// <summary>
        /// On an Echo's MovementState (a byte in the game's message; the game uses 0 to 3): the server's word on this player's own hit,
        /// told apart from their turret's, which the game itself sends them. Taken off again before anything reads it.
        /// </summary>
        private const int EchoMark = 64;

        /// <summary>
        /// ProcessDamageResponse of SCore's NPC classes, before it: a joined player's hit reaches the server. True when it is soft: done
        /// here, not passed on (nothing of it shows; the health reaches everyone by itself). tell: Echo it once it is handled.
        /// </summary>
        internal static bool OnSentHit(EntityAlive npc, DamageResponse dr, out bool tell)
        {
            tell = false;
            if (!ScCommunity.IsHost || !ScRegistry.Loaded || npc == null || npc.isEntityRemote) return false;
            bool trap;
            EntityPlayer p = Hitter(npc, dr.Source, out trap);
            // (the game drops a hit in a body's first second, SCore one on a body it protects: nothing lands, nothing counts)
            if (p == null || (!trap && p is EntityPlayerLocal) || Time.time - npc.lastAliveTime < 1f || Untouchable(npc)) return false;
            if (Judge(npc, p, dr.Source, trap, out tell))
            {
                Soften(npc, p, dr.Source, dr.Strength, dr.HitBodyPart);
                return true;
            }
            cleared = dr.Source;
            return false;
        }

        /// <summary>
        /// The server let a joined player's hit through that their machine took for a soft one: they get the outcome, a death above
        /// all, by the game's own message - the one the other players just got, marked (EchoMark).
        /// </summary>
        internal static void Echo(EntityAlive npc, DamageResponse dr)
        {
            bool trap;
            EntityPlayer p = Hitter(npc, dr.Source, out trap);
            if (p == null || p is EntityPlayerLocal) return;
            dr.MovementState = (dr.MovementState & (EchoMark - 1)) | EchoMark;
            if (ScNet.ToPlayer(p, () => NetPackageManager.GetPackage<NetPackageDamageEntity>().Setup(npc.entityId, dr), null)) echoes++;
        }

        /// <summary>
        /// ProcessDamageResponseLocal of SCore's NPC classes, before it: the last place before a hit does anything. True: it does
        /// nothing here - a client's own hit on a friendly one (or its Echo, already shown), or on the server a soft hit that came by
        /// neither way above.
        /// </summary>
        internal static bool BeforeLocal(EntityAlive npc, ref DamageResponse dr)
        {
            if (npc == null || dr.Source == null) return false;
            if (!ScCommunity.IsHost)
            {
                if (!ReferenceEquals(ownHit, npc))
                {
                    if ((dr.MovementState & EchoMark) == 0) return false;
                    dr.MovementState &= EchoMark - 1;
                    return OnEcho(npc, dr);
                }
                if (!ownQuiet) return false;
                npc.RecordedDamage = Quiet(dr.Source, dr.HitBodyPart);
                Shield(npc);
                return true;
            }
            if (!ScRegistry.Loaded || npc.isEntityRemote) return false;
            if (ReferenceEquals(cleared, dr.Source))
            {
                cleared = null;
                return false;
            }
            bool trap, tell;
            EntityPlayer p = Hitter(npc, dr.Source, out trap);
            if (p == null || Untouchable(npc) || !Judge(npc, p, dr.Source, trap, out tell)) return false;
            Soften(npc, p, dr.Source, dr.Strength, dr.HitBodyPart);
            return true;
        }

        /// <summary>
        /// A client got an Echo: the group is against its player, whatever this machine can see. True when the hit was shown here when
        /// it was made, so only a death it missed is still news.
        /// </summary>
        private static bool OnEcho(EntityAlive npc, DamageResponse dr)
        {
            bool trap;
            EntityPlayer me = Hitter(npc, dr.Source, out trap);
            if (!(me is EntityPlayerLocal)) return false;
            ScFriendlyRule rule;
            int group;
            bool shown = !Friendly(StandOf(npc, me, out rule, out group));
            if (rule != null) learned[rule.Name + group] = Time.time + LearnedSeconds;
            return shown && !(dr.Fatal && !npc.IsDead());
        }

        /// <summary>A whole hit is being handled on this body, until Leave with what this returned.</summary>
        internal static EntityAlive Enter(EntityAlive npc)
        {
            EntityAlive was = processing;
            processing = npc;
            return was;
        }

        internal static void Leave(EntityAlive was) { processing = was; }

        /// <summary>
        /// Patches_Trust: a player's hit landed whole, not a killing one - the group's own rule (a no-op when they are against the
        /// player already). Never while a warning is still due: such a hit did nothing (SCore's invulnerable bodies) or was not judged.
        /// </summary>
        internal static void Landed(EntityAlive npc, EntityPlayer p)
        {
            if (WarningDue(npc, p)) return;
            for (int i = 0; i < rules.Count; i++)
            {
                int group;
                if (rules[i].Stand(npc, p, out group) == ScStand.NotTheirs) continue;
                rules[i].Turn(npc, p);
                return;
            }
        }

        // ------------------------------------------------------------------ what comes beside the damage ----

        /// <summary>
        /// Harmful buffs the game gives no damage type (the others are told by it: bleeding, burning, shock, stun, knockdown,
        /// knockout, the broken, sprained and crippled limbs).
        /// </summary>
        private static readonly HashSet<string> HarmfulNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "buffArmorShredding", "buffAutoWeaponsRagdoll", "buffPistolPeteSwissKnees", "buffLegSprainedFallTrigger", "buffPhysicianEuthanized"
        };

        /// <summary>
        /// EntityBuffs.AddBuff: a harmful buff from a player's attack on someone friendly is refused, on the attacker's machine and
        /// on the server, for as long as a warning is due (a hit's own buffs may come before the hit itself). A turret's or a trap's,
        /// for as long as they are friendly to its owner: those that came with its hit, and a shock (electrical: the game's own word
        /// for an electric fence's and the drone's).
        /// </summary>
        internal static bool RefuseBuff(EntityAlive npc, string buff, int instigator, bool electrical)
        {
            if (instigator < 0 || npc == null || npc.world == null || instigator == npc.entityId || !ScNpc.IsFramework(npc)) return false;
            EntityPlayer p = npc.world.GetEntity(instigator) as EntityPlayer;
            if (p == null) return false;
            BuffClass bc = BuffManager.GetBuff(buff);
            if (bc == null || (bc.DamageType == EnumDamageTypes.None && !HarmfulNames.Contains(bc.Name))) return false;
            if (!(electrical ? FriendlyTo(npc, p) : SoftNow(npc, p))) return false;
            buffsRefused++;
            return true;
        }

        /// <summary>SC decides here: the server with its records, or a client of a server that runs this SC.</summary>
        private static bool Live { get { return ScCommunity.IsHost ? ScRegistry.Loaded : ScNet.ServerMatches; } }

        /// <summary>This body is friendly to this player, whatever warnings were given.</summary>
        private static bool FriendlyTo(EntityAlive npc, EntityPlayer p)
        {
            ScFriendlyRule rule;
            int group;
            return Live && Friendly(StandOf(npc, p, out rule, out group));
        }

        /// <summary>ScTrapImmunity's electric fence: the touch of one owned by this player (an entity id) does nothing to this body.</summary>
        internal static bool SparedByTrapOf(EntityAlive npc, int ownerId)
        {
            EntityPlayer p = ownerId >= 0 && npc != null && npc.world != null ? npc.world.GetEntity(ownerId) as EntityPlayer : null;
            return p != null && FriendlyTo(npc, p);
        }

        /// <summary>What comes beside this player's hit on this body is refused now: the hit is soft, or it was their turret's.</summary>
        private static bool SoftNow(EntityAlive npc, EntityPlayer p) { return WarningDue(npc, p) || TrapJustHit(npc, p); }

        /// <summary>This player's hits on this body are soft now (on a client: by what its machine knows).</summary>
        internal static bool WarningDue(EntityAlive npc, EntityPlayer p)
        {
            if (!Live) return false;
            ScFriendlyRule rule;
            int group;
            if (!Friendly(StandOf(npc, p, out rule, out group))) return false;
            Count c = Find(p.entityId, rule, group);
            return c == null || c.Turned || !c.Spent || Over(c, Time.time);
        }

        /// <summary>Body id -> until when a knockdown that no landed hit causes is refused.</summary>
        private static readonly Dictionary<int, float> shields = new Dictionary<int, float>();
        private const float ShieldSeconds = 0.5f;

        private static void Shield(EntityAlive npc)
        {
            if (shields.Count > 64) shields.Clear();
            shields[npc.entityId] = Time.time + ShieldSeconds;
        }

        /// <summary>
        /// EModelBase.DoRagdoll: a knockdown ordered right after a soft hit, beside its damage (a vehicle's bump, a weapon's or a
        /// perk's own, another mod's) - refused on the attacker's machine and on the server. And one a player's vehicle orders with no
        /// hit at all: a fast one's touch too light to hurt (EntityVehicle.OnCollisionForward), while a warning is due. Never one that
        /// a landed hit causes (a zombie's), a death's or a down's, nor one the server sent.
        /// </summary>
        internal static bool RefuseRagdoll(EntityAlive npc, bool sent)
        {
            if (npc == null || (shields.Count == 0 && bumping == null)) return false;
            float until;
            bool shielded = shields.TryGetValue(npc.entityId, out until);
            if (shielded && Time.time >= until)
            {
                shields.Remove(npc.entityId);
                shielded = false;
            }
            if (!shielded && (bumping == null || !ScNpc.IsFramework(npc))) return false;
            if ((sent && !ScCommunity.IsHost) || ReferenceEquals(processing, npc) || npc.IsDead() || ScDowned.IsDown(npc)) return false;
            if (!shielded)
            {
                EntityPlayer driver = bumping.GetFirstAttached() as EntityPlayer;      // whom the game names for the vehicle's damage
                if (driver == null || !WarningDue(npc, driver)) return false;
            }
            ragdollsRefused++;
            return true;
        }

        /// <summary>The vehicle whose collision the game is working out now (on the machine that drives it).</summary>
        private static EntityVehicle bumping;

        /// <summary>A vehicle's collision begins (Patches_FriendlyFire.Patch_Bump), and ends with what this returned.</summary>
        internal static EntityVehicle Bump(EntityVehicle v)
        {
            EntityVehicle was = bumping;
            bumping = v;
            return was;
        }

        /// <summary>MinEventActionRagdoll (a stun baton's, a heavy swing's): fires before the hit itself, so the friendly ones leave its targets here.</summary>
        internal static void SpareFromRagdoll(EntityAlive by, List<EntityAlive> targets) { ragdollsRefused += Spare(by, targets); }

        /// <summary>
        /// MinEventActionModifyCVar: a weapon's or a perk's bleeding is a count on the body (bleedCounter, and the slowdown that goes
        /// with it) and then the buff that reads it. RefuseBuff refuses the buff; the count would stay, and the first bleeding that
        /// did take - a zombie's - would start with all of it.
        /// </summary>
        internal static void SpareFromCVar(EntityAlive by, string cvar, List<EntityAlive> targets)
        {
            if (cvar == "bleedCounter" || cvar == "$bleedSlowdown") Spare(by, targets);
        }

        private static int Spare(EntityAlive by, List<EntityAlive> targets)
        {
            EntityPlayer p = by as EntityPlayer;
            if (p == null || targets == null) return 0;
            int n = 0;
            for (int i = targets.Count - 1; i >= 0; i--)
            {
                EntityAlive npc = targets[i];
                if (npc == null || !ScNpc.IsFramework(npc) || !SoftNow(npc, p)) continue;
                targets.RemoveAt(i);
                n++;
            }
            return n;
        }

        /// <summary>
        /// Close Quarters (the melee mod): a shove, or a swing with no stamina left, staggers or knocks down everyone in front of the
        /// player without a hit. Its list of them, on the shover's machine: whoever a warning is due from is passed by.
        /// </summary>
        internal static void SpareFromShove(EntityPlayer p, List<(EntityAlive za, float dist, Vector3 dir)> targets)
        {
            if (p == null || targets == null) return;
            for (int i = targets.Count - 1; i >= 0; i--)
                if (ScNpc.IsFramework(targets[i].za) && WarningDue(targets[i].za, p)) targets.RemoveAt(i);
        }

        // ------------------------------------------------------------------ in combat ----

        /// <summary>An awake enemy this near either of them is a fight; a sleeping one only this near (the zombie the swing was meant for).</summary>
        private const float EnemyRange = 25f, SleeperRange = 8f;
        /// <summary>...or one that is after either of them, or that they are after, from this far (a raider with a rifle).</summary>
        private const float TargetRange = 80f;
        /// <summary>A fight lasts this long after its last blow.</summary>
        private const float FightSeconds = 10f;
        /// <summary>A siege or an attack counts this far round the place it is on, between its waves too.</summary>
        private const float EventRange = 50f;

        /// <summary>Entity id -> the last blow between it (a player, one of the framework's NPCs) and an enemy, either way (Time.time).</summary>
        private static readonly Dictionary<int, float> fought = new Dictionary<int, float>();

        /// <summary>
        /// EntityAlive.ProcessDamageResponseLocal, after it, on the server: every landed hit on anyone. One between an enemy and a
        /// player or an NPC of the framework is noted for that one (a killing one too: the last zombie's death is still a fight).
        /// </summary>
        internal static void NoteFight(EntityAlive victim, DamageSource src)
        {
            if (src == null || victim == null || victim.world == null || !ScCommunity.IsHost) return;
            int id = src.getEntityId();
            if (id < 0 || id == victim.entityId) return;
            EntityAlive by = victim.world.GetEntity(id) as EntityAlive;
            if (by == null) return;
            bool a = Fighter(victim), b = Fighter(by);
            if (!a && !b) return;
            if (a && b && !EntityTargetingUtilities.IsEnemyByFaction(victim, by)) return;
            if ((!a && !Beast(victim)) || (!b && !Beast(by))) return;
            if (fought.Count > 256) Prune();
            float t = Time.time;
            if (a) fought[victim.entityId] = t;
            if (b) fought[by.entityId] = t;
        }

        private static bool Fighter(EntityAlive e) { return e is EntityPlayer || (ScNpc.IsFramework(e) && !ScXnpc.IsRaider(e)); }

        /// <summary>A zombie, a hostile animal, a vanilla bandit or one of SC's raiders (ScRangePractice.Enemy).</summary>
        private static bool Beast(EntityAlive e) { return ScRangePractice.Enemy(e); }

        private static void Prune()
        {
            var old = new List<int>();
            foreach (KeyValuePair<int, float> kv in fought) if (Time.time - kv.Value > FightSeconds) old.Add(kv.Key);
            for (int i = 0; i < old.Count; i++) fought.Remove(old[i]);
        }

        private static bool Fought(int entityId, out float ago)
        {
            float at;
            ago = fought.TryGetValue(entityId, out at) ? Time.time - at : float.MaxValue;
            return ago <= FightSeconds;
        }

        /// <summary>
        /// Is there a fight here, for the player or the one they hit? Any of: the blood moon; a siege, a base attack or an outpost
        /// attack within EventRange of either (also between its waves); a blow between either and an enemy in the last
        /// FightSeconds; a living enemy of either within EnemyRange of either (a sleeping one: SleeperRange); one within
        /// TargetRange that is after either, or that the NPC is after. Asked once per attack, never per hit. The server only.
        /// </summary>
        internal static bool InCombat(EntityAlive npc, EntityPlayer p, out string why)
        {
            why = "";
            try
            {
                World w = p.world;
                if (ScSiege.BloodMoonActive(w)) { why = "the blood moon"; return true; }
                why = EventNear(npc.position, p.position);
                if (why != null) return true;
                float ago;
                if (Fought(p.entityId, out ago)) { why = p.EntityName + " fought " + Secs(ago) + " s ago"; return true; }
                if (Fought(npc.entityId, out ago)) { why = ScCommunity.DisplayName(npc) + " fought " + Secs(ago) + " s ago"; return true; }
                List<Entity> all = w.Entities.list;
                for (int i = 0; i < all.Count; i++)
                {
                    EntityAlive a = all[i] as EntityAlive;
                    if (a == null || a is EntityPlayer || ReferenceEquals(a, npc) || a.IsDead()) continue;
                    float d = Mathf.Sqrt(Mathf.Min((a.position - npc.position).sqrMagnitude, (a.position - p.position).sqrMagnitude));
                    if (d > TargetRange) continue;
                    if (d > (a.IsSleeping ? SleeperRange : EnemyRange))
                    {
                        EntityAlive after = a.GetAttackTarget();
                        bool about = (after != null && (ReferenceEquals(after, npc) || ReferenceEquals(after, p))) || ReferenceEquals(npc.GetAttackTarget(), a);
                        if (!about) continue;
                    }
                    if (!ScRangePractice.Enemy(npc, a) && !(ScNpc.IsFramework(a) && EntityTargetingUtilities.IsEnemyByFaction(a, p))) continue;
                    why = ScCommunity.DisplayName(a) + " " + d.ToString("0", CultureInfo.InvariantCulture) + " m away";
                    return true;
                }
            }
            catch (Exception e)
            {
                ScLog.Once("ff-combat", e);
                why = "it could not be told";
                return true;                       // in the player's favor
            }
            why = "";
            return false;
        }

        private static string Secs(float s) { return s.ToString("0", CultureInfo.InvariantCulture); }

        /// <summary>SC's own fight round either spot - any community's - or null.</summary>
        private static string EventNear(Vector3 a, Vector3 b)
        {
            EnclaveRequest siege = ScEncSiege.OpenAnywhere;
            if (siege != null && siege.Stage == ScEncSiege.StageLive)
            {
                Enclave e = ScEnclaves.ById(siege.EnclaveId);
                if (e != null && Mathf.Min(ScEnclaves.DistanceToBox(e, a), ScEnclaves.DistanceToBox(e, b)) <= EventRange) return "the siege of " + e.Name;
            }
            CommunityState[] all = ScCommunities.Array;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                using (ScRegistry.Use(all[i].Id))
                {
                    if (ScBaseAttack.Live && (ScBaseAttack.OutsideZone(a) <= EventRange || ScBaseAttack.OutsideZone(b) <= EventRange)) return "the attack on the base";
                    if (ScOutpostRisk.AnyLiveNear(a) || ScOutpostRisk.AnyLiveNear(b)) return "the attack on an outpost";
                }
            }
            return null;
        }

        // ------------------------------------------------------------------ the console ----

        /// <summary>
        /// sc trust warnings [clear]: whether I am in a fight now, the people near me who would warn me with where each group's
        /// count stands, every other count of mine, and this session's counters. clear: my counts are empty.
        /// </summary>
        internal static void ConsoleCmd(List<string> p, Action<string> output, EntityPlayer me)
        {
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) { output("[SC] sc trust warnings is the server's (the host's console, or an admin's on a server)"); return; }
            if (me == null) { output("[SC] sc trust warnings needs you in the world"); return; }
            string sub = p.Count > 2 ? p[2].ToLowerInvariant() : "";
            if (sub == "clear")
            {
                int n = counts.RemoveAll(c => c.PlayerId == me.entityId);
                output("[SC] " + n + " count(s) of yours cleared: every friendly NPC starts from the first warning");
                return;
            }
            if (sub.Length > 0) { output("[SC] usage: sc trust warnings [clear]"); return; }
            output("[SC] warnings: " + ScConfig.FriendlyLine());
            float t = Time.time;
            var shown = new HashSet<Count>();
            var groups = new HashSet<string>();
            string why;
            List<Entity> all = me.world.Entities.list;
            for (int i = 0; i < all.Count; i++)
            {
                EntityAlive npc = all[i] as EntityAlive;
                if (npc == null || !ScNpc.IsFramework(npc) || npc.IsDead() || (npc.position - me.position).sqrMagnitude > ListRange * ListRange) continue;
                ScFriendlyRule rule;
                int group;
                ScStand s = StandOf(npc, me, out rule, out group);
                if (rule == null || !groups.Add(rule.Name + group)) continue;
                string whose = rule.GroupName(npc, group);
                string head = "  " + (whose.StartsWith("survivor", StringComparison.Ordinal) || s == ScStand.Spared ? ScCommunity.DisplayName(npc) + " (" + whose + ")" : whose + " (" + ScCommunity.DisplayName(npc) + " and theirs)")
                              + ", " + Vector3.Distance(npc.position, me.position).ToString("0", CultureInfo.InvariantCulture) + " m: ";
                if (s == ScStand.Spared) { output(head + "never turns; your damage is always cut"); continue; }
                if (s != ScStand.Friendly) { output(head + "no warnings (against you already, or your own)"); continue; }
                Count c = Find(me.entityId, rule, group);
                if (c != null && (c.Turned || Over(c, t))) c = null;
                if (c != null) shown.Add(c);
                bool fight = InCombat(npc, me, out why);
                output(head + State(c, fight, t) + (fight ? "; in combat: " + why : "; out of combat"));
            }
            if (groups.Count == 0) output("  nobody within " + ListRange.ToString("0", CultureInfo.InvariantCulture) + " m has a say in it");
            for (int i = 0; i < counts.Count; i++)
            {
                Count c = counts[i];
                if (c.PlayerId != me.entityId || c.Turned || Over(c, t) || !shown.Add(c)) continue;
                output("  farther off, " + c.Whose + " (last " + c.Who + "): " + State(c, false, t));
            }
            output("  this session: " + warned + " warning(s), " + turned + " time(s) the last one was used up, " + softHits + " hit(s) cut (" + trapHits + " of them a turret's or a trap's), " + buffsRefused + " harmful buff(s) and "
                   + ragdollsRefused + " knockdown(s) refused, " + echoes + " outcome(s) sent to joined players");
        }

        private const float ListRange = 60f;

        private static string State(Count c, bool fight, float t)
        {
            if (c == null) return "0 of " + Limit(null, fight) + " warnings given";
            if (c.Spent) return "every warning is used up: your hits land in full";
            return c.Given + " of " + Limit(c, fight) + " warnings given" + (c.Fight && !fight ? " (the count began in a fight)" : "")
                   + ", empty in " + Secs(Mathf.Max(0f, ScConfig.FriendlyWarnReset - (t - c.LastHit))) + " s";
        }
    }
}
