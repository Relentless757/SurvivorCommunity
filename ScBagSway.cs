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
    /// from or how hard.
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

        /// <summary>The start speed (degrees a second) that peaks at one degree: the damped pendulum's peak from rest is speed x this.</summary>
        public static readonly float SpeedPerDeg = 1f / PeakPerSpeed(Omega, Zeta);

        /// <summary>The bottom's displacement in world X / Z: degrees, and degrees a second.</summary>
        private Vector2 angle, speed;
        private float since;

        private static int hitsHere, trainee, sent, relayed, taken, refused, shown, noModel, noSwing;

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
            if ((angle.sqrMagnitude < RestDeg * RestDeg && speed.sqrMagnitude < RestDegPerSecond * RestDegPerSecond) || since > MaxSeconds)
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

        /// <summary>NetPackageScBagHit on the server: a client's hit - taken from a client near a real bag, with a sane kick - shown and sent on.</summary>
        public static void FromClient(ClientInfo sender, Vector3i parent, Vector2 dir, float kick)
        {
            World w = GameManager.Instance != null ? GameManager.Instance.World : null;
            EntityPlayer p = w != null && sender != null ? w.GetEntity(sender.entityId) as EntityPlayer : null;
            if (p == null || !IsBag(w, parent) || float.IsNaN(kick) || float.IsNaN(dir.x) || float.IsNaN(dir.y)
                || (p.position - new Vector3(parent.x + 0.5f, parent.y + 1f, parent.z + 0.5f)).sqrMagnitude > RelayMeters * RelayMeters)
            {
                refused++;
                return;
            }
            float m = dir.magnitude;
            if (m < 0.01f) { refused++; return; }
            taken++;
            Spread(parent, dir / m, Mathf.Clamp(kick, 0f, MeleeMaxDeg), sender.entityId);
        }

        /// <summary>NetPackageScBagHit on a client: the server's word of a hit.</summary>
        public static void FromServer(Vector3i parent, Vector2 dir, float kick)
        {
            if (float.IsNaN(kick) || float.IsNaN(dir.x) || float.IsNaN(dir.y)) return;
            float m = dir.magnitude;
            if (m < 0.01f) return;
            Show(parent, dir / m, Mathf.Clamp(kick, 0f, MeleeMaxDeg));
        }

        private static bool IsBag(World w, Vector3i parent)
        {
            BlockValue bv = w.GetBlock(parent);
            return !bv.ischild && bv.Block is BlockScPunchingBag;
        }

        /// <summary>This machine's model of the bag at parent sways (not found: not built here, or picked up - nothing to do).</summary>
        private static void Show(Vector3i parent, Vector2 dir, float kick)
        {
            try
            {
                World w = GameManager.Instance != null ? GameManager.Instance.World : null;
                Chunk ch = w != null ? w.GetChunkFromWorldPos(parent) as Chunk : null;
                BlockEntityData bed = ch != null ? ch.GetBlockEntity(parent) : null;
                if (bed == null || !bed.bHasTransform || bed.transform == null) { noModel++; return; }
                Transform swing = bed.transform.Find(SwingChild);
                if (swing == null) { noSwing++; return; }        // a bundle from before the split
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
            hitsHere = trainee = sent = relayed = taken = refused = shown = noModel = noSwing = 0;
        }

        public static string Report()
        {
            return "bag sway (round PB1): " + hitsHere + " hit(s) worked out here, " + trainee + " trainee swing(s), " + sent + " sent to the server, "
                   + relayed + " sent to clients, " + taken + " taken from clients (" + refused + " refused), " + shown + " shown here ("
                   + noModel + " with no model here, " + noSwing + " with no Swing child); kick " + MeleeDeg.ToString("0.#", CultureInfo.InvariantCulture)
                   + "-" + MeleeMaxDeg.ToString("0.#", CultureInfo.InvariantCulture) + " deg melee, " + TraineeDeg.ToString("0.#", CultureInfo.InvariantCulture)
                   + " a trainee, " + RangedDeg.ToString("0.#", CultureInfo.InvariantCulture) + " ranged";
        }
    }
}
