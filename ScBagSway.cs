using System;
using System.Collections;
using System.Globalization;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round PB1 part 2 (the user, 2026-12-03: "the punching bag should have some physics to it when hit, a subtle shake/bounce since
    /// it hangs off a chain"). The bag's hanging part - the bag, its straps and tape, the chains and the ring: the bundle's "Swing"
    /// child, its pivot at the hook under the boom arm's end (Tools/build_punchingbag_bundle.py) - sways on every hit: a damped
    /// pendulum, a few degrees away from whoever hit it, still again within about two seconds. The stand and the collider (the
    /// block's one box, on its own child) never move.
    ///
    /// Where a hit comes from. Block.DamageBlock runs on the machine that worked the hit out (ItemActionAttack.Hit: the attacking
    /// player's own game for a player's melee hit, bullet or arrow; the server for an NPC's or a zombie's), so
    /// BlockScPunchingBag.DamageBlock calls Hit there - a melee hit kicks MeleeDeg and more with its damage (up to MeleeMaxDeg), a
    /// bullet or an arrow RangedDeg. A trainee's swing deals the bag no damage and need not reach it at all (an NPC's swing looks
    /// for entities), so ScTraining.GymSwing sways it itself (TraineeSwing, on the server, SwingImpactSeconds after the swing starts)
    /// and DamageBlock leaves her hits alone.
    ///
    /// How every player sees it: one SC package, NetPackageScBagHit (protocol 18). A client that hits sways its own copy at once and
    /// tells the server; the server sways its own copy (never on a dedicated server: it has no models) and sends the hit to every
    /// other client with SC's protocol whose player is within RelayMeters of the bag. Nothing the game already sends carries it: a
    /// trainee's swing changes no block (it deals no damage), and a player's hit changes the block's damage but not where it came
    /// from or how hard. The review's fixes (minors 1 and 2): a package's numbers must be finite (Sane: no NaN, no infinity, a
    /// direction that has one) on both ends, the server takes hits only from a client that said hello with this protocol, and at
    /// most SenderPerSecond from each (Allow: a token bucket; the rest dropped, said once per sender).
    ///
    /// The cost: nothing at rest. The component goes onto a bag's Swing at its first hit and turns itself off (enabled = false: no
    /// Update) once it is still; a hit only looks up the block's model (Chunk.GetBlockEntity) and turns it on. A model is pooled and
    /// rebuilt with its chunk: OnDisable puts the Swing back at rest, and so does BlockScPunchingBag.OnBlockEntityTransformAfterActivated
    /// for a model taken out of the pool; a bag picked up, or not built on this machine yet, is simply not found.
    /// Main thread only (DamageBlock, the package, the training tick).
    /// </summary>
    public sealed class ScBagSway : MonoBehaviour
    {
        /// <summary>The bundle's hanging child, its origin at the hook (the pivot).</summary>
        public const string SwingChild = "Swing";
        /// <summary>The pendulum: natural frequency in rad/s (a period of about 1.2 s) and damping ratio (5% left after about 1.75 s).</summary>
        public const float Omega = 5.2f, Zeta = 0.33f;
        /// <summary>Kicks, as the peak angle each gives the bag from rest (degrees): a melee hit (plus a degree per 50 damage, up to MeleeMaxDeg), a trainee's swing, a bullet or an arrow.</summary>
        public const float MeleeDeg = 3f, MeleeMaxDeg = 5f, TraineeDeg = 3f, RangedDeg = 1f;
        /// <summary>Never beyond this angle, however many hits pile up.</summary>
        public const float MaxDeg = 8f;
        /// <summary>Still: under both the bag is put back at rest and the component turned off.</summary>
        public const float RestDeg = 0.1f, RestDegPerSecond = 0.6f;
        /// <summary>Longest a sway runs, whatever happens (a safety net).</summary>
        public const float MaxSeconds = 8f;
        /// <summary>A hit is sent to clients whose player is within this distance of the bag; a client's hit is taken from within it.</summary>
        public const float RelayMeters = 96f;
        /// <summary>A trainee's swing lands this long after it starts: the bag sways then.</summary>
        public const float SwingImpactSeconds = 0.35f;
        /// <summary>The server takes at most this many hits a second from one client (a token bucket SenderBurst deep); the rest are dropped.</summary>
        public const float SenderPerSecond = 20f, SenderBurst = 20f;

        /// <summary>The start speed (degrees a second) that peaks at one degree: the damped pendulum's peak from rest is speed x this.</summary>
        public static readonly float SpeedPerDeg = 1f / PeakPerSpeed(Omega, Zeta);

        /// <summary>The bottom's displacement in world X / Z: degrees, and degrees a second.</summary>
        private Vector2 angle, speed;
        private float since;

        private static int hitsHere, trainee, sent, relayed, taken, refused, flooded, shown, noModel, noSwing, inactive;

        /// <summary>The server's allowance per client (entity id): what is left of its bucket and when it was topped up. Reset per world.</summary>
        private sealed class Allowance { public float Tokens, At; }
        private static readonly System.Collections.Generic.Dictionary<int, Allowance> allowances = new System.Collections.Generic.Dictionary<int, Allowance>();

        /// <summary>Pure: a number (neither NaN nor an infinity).</summary>
        public static bool Finite(float f)
        {
            return !float.IsNaN(f) && !float.IsInfinity(f);
        }

        /// <summary>
        /// Pure (the review's minor 1): a hit's direction and kick as a package carries them, made safe to show - the direction
        /// unit length, the kick within 0 to MeleeMaxDeg. False (refused) for any value that is not finite, or a direction too
        /// short to have one (its length is checked too: finite parts can still overflow it).
        /// </summary>
        public static bool Sane(ref Vector2 dir, ref float kick)
        {
            if (!Finite(dir.x) || !Finite(dir.y) || !Finite(kick)) return false;
            float m = dir.magnitude;
            if (!Finite(m) || m < 0.01f) return false;
            dir /= m;
            kick = Mathf.Clamp(kick, 0f, MeleeMaxDeg);
            return true;
        }

        /// <summary>
        /// Pure (the review's minor 2): a token bucket - SenderBurst deep, refilled at SenderPerSecond. True when a package at now
        /// fits (it takes a token), false when it is over the rate (nothing taken). A clock that went back refills nothing.
        /// </summary>
        public static bool Allow(ref float tokens, ref float at, float now)
        {
            if (now > at) tokens = Mathf.Min(SenderBurst, tokens + (now - at) * SenderPerSecond);
            at = now;
            if (tokens < 1f) return false;
            tokens -= 1f;
            return true;
        }

        /// <summary>Pure: a damped pendulum's peak angle from rest per unit of start speed.</summary>
        public static float PeakPerSpeed(float omega, float zeta)
        {
            double wd = omega * Math.Sqrt(1.0 - zeta * zeta);
            double tp = Math.Atan2(wd, zeta * omega) / wd;
            return (float)(Math.Exp(-zeta * omega * tp) * Math.Sin(wd * tp) / wd);
        }

        /// <summary>Pure: a melee hit's kick for its damage, a bullet's or an arrow's.</summary>
        public static float Kick(bool ranged, int damage)
        {
            return ranged ? RangedDeg : Mathf.Clamp(MeleeDeg + Mathf.Max(0, damage) / 50f, MeleeDeg, MeleeMaxDeg);
        }

        /// <summary>Pure: the push's direction in world X / Z - from the hitter toward the bag (zero when they are on top of each other).</summary>
        public static Vector2 Away(Vector3 bag, Vector3 from)
        {
            var d = new Vector2(bag.x - from.x, bag.z - from.z);
            float m = d.magnitude;
            return m > 0.01f ? d / m : Vector2.zero;
        }

        /// <summary>Pure: one step of the pendulum (semi-implicit Euler), the angle kept within MaxDeg.</summary>
        public static void Step(ref Vector2 angle, ref Vector2 speed, float dt)
        {
            Vector2 acc = -Omega * Omega * angle - 2f * Zeta * Omega * speed;
            speed += acc * dt;
            angle += speed * dt;
            if (angle.sqrMagnitude > MaxDeg * MaxDeg) angle = angle.normalized * MaxDeg;
        }

        /// <summary>Pure: the Swing's local rotation for this displacement under a parent turned so (its rest is identity).</summary>
        public static Quaternion Pose(Vector2 angle, Quaternion parent)
        {
            float a = angle.magnitude;
            if (a < 1e-4f) return Quaternion.identity;
            var dir = new Vector3(angle.x / a, 0f, angle.y / a);
            // turning by +a about dir x up carries what hangs below the pivot toward dir
            Quaternion world = Quaternion.AngleAxis(a, Vector3.Cross(dir, Vector3.up));
            return Quaternion.Inverse(parent) * world * parent;
        }

        public void Push(Vector2 dir, float kickDeg)
        {
            if (!Finite(dir.x) || !Finite(dir.y) || !Finite(kickDeg)) return;     // the review's minor 1: never a NaN pose
            speed += dir * (kickDeg * SpeedPerDeg);
            since = 0f;
            if (!enabled) enabled = true;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            Step(ref angle, ref speed, dt);
            since += dt;
            if (!Finite(angle.x) || !Finite(angle.y) || !Finite(speed.x) || !Finite(speed.y)          // never a NaN pose (the review's minor 1)
                || (angle.sqrMagnitude < RestDeg * RestDeg && speed.sqrMagnitude < RestDegPerSecond * RestDegPerSecond) || since > MaxSeconds)
            {
                Still();
                enabled = false;
                return;
            }
            Transform p = transform.parent;
            transform.localRotation = Pose(angle, p != null ? p.rotation : Quaternion.identity);
        }

        private void OnDisable()
        {
            Still();
        }

        private void Still()
        {
            angle = speed = Vector2.zero;
            since = 0f;
            transform.localRotation = Quaternion.identity;
        }

        // ------------------------------------------------------------------ hits ----

        /// <summary>BlockScPunchingBag.DamageBlock, on the machine that worked the hit out: the bag at parent was hit by this entity.</summary>
        public static void Hit(WorldBase world, Vector3i parent, int attackerId, ItemActionAttack.AttackHitInfo info, int damage)
        {
            World w = world as World ?? (GameManager.Instance != null ? GameManager.Instance.World : null);
            Entity a = w != null ? w.GetEntity(attackerId) : null;
            if (a == null) return;
            Vector2 dir = Away(ScTraining.AimPointOf(w, parent), a.position);
            if (dir == Vector2.zero) return;
            hitsHere++;
            Spread(parent, dir, Kick(IsRanged(info, a as EntityAlive), damage), -1);
        }

        /// <summary>A bullet or an arrow: the hit says so, or it does not say melee and the hitter holds a gun, a bow or a launcher.</summary>
        private static bool IsRanged(ItemActionAttack.AttackHitInfo info, EntityAlive a)
        {
            if (info != null && info.WeaponTypeTag.Test_AnySet(ItemActionAttack.RangedTag)) return true;
            if (info != null && info.WeaponTypeTag.Test_AnySet(ItemActionAttack.MeleeTag)) return false;
            ItemClass held = a != null && a.inventory != null ? a.inventory.holdingItem : null;
            return held != null && held.Actions != null && held.Actions.Length > 0 && held.Actions[0] is ItemActionRanged;
        }

        /// <summary>ScTraining.GymSwing, on the server: her swing at the bag at parent lands SwingImpactSeconds from now.</summary>
        public static void TraineeSwing(EntityAlive self, Vector3i parent)
        {
            try
            {
                GameManager gm = GameManager.Instance;
                if (self == null || gm == null || gm.World == null) return;
                Vector2 dir = Away(ScTraining.AimPointOf(gm.World, parent), self.position);
                if (dir == Vector2.zero) return;
                trainee++;
                gm.StartCoroutine(Later(parent, dir, TraineeDeg, SwingImpactSeconds));
            }
            catch (Exception e)
            {
                ScLog.Once("bag-sway-trainee", e);
            }
        }

        private static IEnumerator Later(Vector3i parent, Vector2 dir, float kick, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            try
            {
                Spread(parent, dir, kick, -1);
            }
            catch (Exception e)
            {
                ScLog.Once("bag-sway-later", e);
            }
        }

        /// <summary>
        /// A hit on this machine: shown here (not on a dedicated server), then sent on - a client to the server, the server to every
        /// other client near the bag (never back to the client it came from: exceptEntityId).
        /// </summary>
        public static void Spread(Vector3i parent, Vector2 dir, float kick, int exceptEntityId)
        {
            if (!GameManager.IsDedicatedServer) Show(parent, dir, kick);
            ConnectionManager cm = ScNet.Cm;
            if (cm == null) return;
            if (cm.IsServer) Relay(cm, parent, dir, kick, exceptEntityId);
            else if (ScNet.ServerMatches && ScNet.ServerKnows<NetPackageScBagHit>())
            {
                cm.SendToServer(NetPackageManager.GetPackage<NetPackageScBagHit>().Setup(parent, dir, kick));
                sent++;
            }
        }

        private static void Relay(ConnectionManager cm, Vector3i parent, Vector2 dir, float kick, int exceptEntityId)
        {
            if (cm.Clients == null) return;
            World w = GameManager.Instance != null ? GameManager.Instance.World : null;
            if (w == null) return;
            var at = new Vector3(parent.x + 0.5f, parent.y + 1f, parent.z + 0.5f);
            foreach (ClientInfo ci in cm.Clients.List)
            {
                if (ci == null || ci.entityId == -1 || ci.entityId == exceptEntityId || !ScNet.ClientMatches(ci.entityId)) continue;
                EntityPlayer p = w.GetEntity(ci.entityId) as EntityPlayer;
                if (p == null || (p.position - at).sqrMagnitude > RelayMeters * RelayMeters) continue;
                ci.SendPackage(NetPackageManager.GetPackage<NetPackageScBagHit>().Setup(parent, dir, kick));
                relayed++;
            }
        }

        /// <summary>
        /// NetPackageScBagHit on the server: a client's hit - taken only from a remote client that said hello with SC's protocol
        /// (ScNet.ClientMatches, as ScLooks.OnLookRequest checks it), within its allowance (Allow: SenderPerSecond; the rest dropped,
        /// said once per sender), with finite numbers (Sane), at a real bag it stands near - then shown and sent on.
        /// </summary>
        public static void FromClient(ClientInfo sender, Vector3i parent, Vector2 dir, float kick)
        {
            World w = GameManager.Instance != null ? GameManager.Instance.World : null;
            EntityPlayer p = w != null && sender != null ? ScPlayers.ByEntity(sender.entityId) : null;
            if (p == null || p is EntityPlayerLocal || !ScNet.ClientMatches(p)) { refused++; return; }
            if (!Allowed(p.entityId))
            {
                flooded++;
                ScLog.Once("bag-sway-flood-" + p.entityId, "bag sway: " + p.PlayerDisplayName + " (entity " + p.entityId + ") sent more than "
                           + SenderPerSecond.ToString("0", CultureInfo.InvariantCulture) + " bag hits a second; the extra ones are dropped (said once per sender)");
                return;
            }
            if (!Sane(ref dir, ref kick) || !IsBag(w, parent)
                || (p.position - new Vector3(parent.x + 0.5f, parent.y + 1f, parent.z + 0.5f)).sqrMagnitude > RelayMeters * RelayMeters)
            {
                refused++;
                return;
            }
            taken++;
            Spread(parent, dir, kick, p.entityId);
        }

        /// <summary>The server's allowance for this client now (real time; a full bucket for one it has not seen).</summary>
        private static bool Allowed(int entityId)
        {
            float now = Time.realtimeSinceStartup;
            Allowance a;
            if (!allowances.TryGetValue(entityId, out a)) allowances[entityId] = a = new Allowance { Tokens = SenderBurst, At = now };
            return Allow(ref a.Tokens, ref a.At, now);
        }

        /// <summary>NetPackageScBagHit on a client: the server's word of a hit (finite numbers only: Sane).</summary>
        public static void FromServer(Vector3i parent, Vector2 dir, float kick)
        {
            if (!Sane(ref dir, ref kick)) return;
            Show(parent, dir, kick);
        }

        private static bool IsBag(World w, Vector3i parent)
        {
            BlockValue bv = w.GetBlock(parent);
            return !bv.ischild && bv.Block is BlockScPunchingBag;
        }

        /// <summary>
        /// This machine's model of the bag at parent sways (not found: not built here, or picked up - nothing to do). A model that is
        /// not active (in the pool) is left alone: its component would start with no OnDisable to come and play a stale sway later.
        /// </summary>
        private static void Show(Vector3i parent, Vector2 dir, float kick)
        {
            if (!Finite(dir.x) || !Finite(dir.y) || !Finite(kick)) return;       // the review's minor 1
            try
            {
                World w = GameManager.Instance != null ? GameManager.Instance.World : null;
                Chunk ch = w != null ? w.GetChunkFromWorldPos(parent) as Chunk : null;
                BlockEntityData bed = ch != null ? ch.GetBlockEntity(parent) : null;
                if (bed == null || !bed.bHasTransform || bed.transform == null) { noModel++; return; }
                Transform swing = bed.transform.Find(SwingChild);
                if (swing == null) { noSwing++; return; }        // a bundle from before the split
                if (!swing.gameObject.activeInHierarchy) { inactive++; return; }
                ScBagSway s = swing.GetComponent<ScBagSway>();
                if (s == null) s = swing.gameObject.AddComponent<ScBagSway>();
                s.Push(dir, kick);
                shown++;
            }
            catch (Exception e)
            {
                ScLog.Once("bag-sway-show", e);
            }
        }

        /// <summary>BlockScPunchingBag.OnBlockEntityTransformAfterActivated: a model out of the pool starts at rest.</summary>
        public static void AtRest(Transform model)
        {
            Transform swing = model != null ? model.Find(SwingChild) : null;
            if (swing == null) return;
            ScBagSway s = swing.GetComponent<ScBagSway>();
            if (s != null && s.enabled) s.enabled = false;      // OnDisable puts it at rest
            else swing.localRotation = Quaternion.identity;
        }

        public static void Reset()
        {
            hitsHere = trainee = sent = relayed = taken = refused = flooded = shown = noModel = noSwing = inactive = 0;
            allowances.Clear();
        }

        public static string Report()
        {
            return "bag sway (round PB1): " + hitsHere + " hit(s) worked out here, " + trainee + " trainee swing(s), " + sent + " sent to the server, "
                   + relayed + " sent to clients, " + taken + " taken from clients (" + refused + " refused, " + flooded + " over the rate), "
                   + shown + " shown here (" + noModel + " with no model here, " + noSwing + " with no Swing child, " + inactive + " with the model inactive); kick "
                   + MeleeDeg.ToString("0.#", CultureInfo.InvariantCulture)
                   + "-" + MeleeMaxDeg.ToString("0.#", CultureInfo.InvariantCulture) + " deg melee, " + TraineeDeg.ToString("0.#", CultureInfo.InvariantCulture)
                   + " a trainee, " + RangedDeg.ToString("0.#", CultureInfo.InvariantCulture) + " ranged";
        }
    }
}
