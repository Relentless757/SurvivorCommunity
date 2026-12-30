using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using AssetManagement;
using HarmonyLib;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round NB1 (2026-12-22; the user: "it's time to change how SC NPCs are built to eliminate the hitch that occurs"): the body
    /// first, its face, clothes and weapons once their files are loaded.
    ///
    /// What a survivor used to cost, measured in a copy of 3.5 with the user's mods (one body, one frame): 126 ms in the middle
    /// case and 259 at most for the first of a look, 30 ms with every file of it already loaded. About half was the disk: the
    /// outfit's prefabs, the head, the hair's and the hat's morphs, all loaded synchronously by SDCSUtils while the game stood
    /// still, and the gun's model 0.3 s later the same way (16-90 ms; AssetManagers.Items drops a model 5 s after its last user, so
    /// the next survivor with that gun loaded it again). The meshes were built twice: EModelSdcsNpc.createModel builds them, then
    /// EntityAlive.Init switches the view to third person and 0-XNPCCore's prefix on EModelSDCS.SwitchModelAndView builds them
    /// again (9-11 ms).
    ///
    /// Now: 0-XNPCCore's two builds during Init make the skeleton only (BareRig: vanilla's own setupRig - the bones with their
    /// colliders and tags, the Animator, the rig builder), so the body is in the world, walks and can be hit at once, with nothing
    /// to draw and nothing in its hands (Patch_Equip). Its files load in the background meanwhile (LoadManager, _loadSync false; the held models through
    /// AssetManagers.Items.AcquireAssetAsync), and once they are in, Dress calls the same SwitchModelAndView: the one full build,
    /// by the same code and through every other mod's patches on it (Vanity Vault, Visible Clothing, Never Enough Colors, Torch,
    /// KFLib, ...), with the view switch's own pass after it, as the second build of old had. Every way a body comes to be ends in
    /// that Init - SC's spawns, a chunk's load, the biome and sleeper spawners, a client's copy - so nothing that makes one has to
    /// know.
    ///
    /// One body is dressed at a time, GapFrames apart, and the chunk loads' queue builds one of ours a frame (PaceQueue): a home
    /// with twelve members used to build them all in one. The files stay held for XnpcFilesKeep seconds after their last use, so a
    /// patrol in the same uniform, or the next body with that gun, loads nothing. A weapon drawn later in life waits for its model the
    /// same way (Patch_Equip, Arm).
    ///
    /// A body asked to rebuild while it is still bare (a look or a gear change) stays bare: Dress asks for the files of what it wears
    /// then. XnpcDressMaxWait seconds at most: whatever is not in by then is loaded on the spot, as before. Off with XnpcDressLater
    /// false, and on a dedicated server, which draws nothing and builds as it always did. Main thread only.
    /// </summary>
    public static class ScDress
    {
        /// <summary>Frames between two bodies' dressing.</summary>
        private const int GapFrames = 3;
        /// <summary>A body whose needs keep growing (its look changed again and again) is dressed after this many rounds of asking.</summary>
        private const int MaxRounds = 4;
        private const float SweepSeconds = 5f;
        /// <summary>The longest wait for a weapon's model with somebody to fight, in seconds.</summary>
        private const float FightWait = 1f;

        private sealed class Job
        {
            public EModelSdcsNpc Model;
            public Entity Npc;
            public int Id;
            public float Since;
            public int Rounds;
            public readonly List<Held> Needs = new List<Held>();
            /// <summary>What hung on the bare skeleton (the weapon in hand, one on the back) and was kept from being drawn.</summary>
            public readonly List<Renderer> Hidden = new List<Renderer>();
        }

        /// <summary>A hand that holds nothing yet while it is said to hold a weapon (Patch_Equip).</summary>
        private sealed class Fists
        {
            public EntityAlive Npc;
            /// <summary>The weapon's model on its way; null when it waits for its owner's body alone.</summary>
            public Held Model;
            public float Since;
        }

        /// <summary>One file loaded ahead and kept: shared by every body that wants it.</summary>
        private abstract class Held
        {
            public string Path;
            public float Until;
            public abstract bool Done { get; }
            public abstract void Release();
        }

        private sealed class Part<T> : Held where T : UnityEngine.Object
        {
            public LoadManager.AssetRequestTask<T> Task;
            public override bool Done { get { return Task == null || Task.IsDone; } }
            public override void Release() { if (Task != null) Task.Release(); Task = null; }
        }

        private sealed class HeldModel : Held
        {
            public AssetHandle<GameObject> Handle;
            public override bool Done { get { return Handle == null || !Handle.IsValid() || Handle.IsComplete(); } }
            public override void Release() { if (Handle != null && Handle.IsValid()) Handle.Release(); Handle = null; }
        }

        /// <summary>An asset of a mod's own bundle, by its name (Vanity Vault's hair).</summary>
        private sealed class BundlePart : Held
        {
            public AssetBundleRequest Task;
            public override bool Done { get { return Task == null || Task.isDone; } }
            public override void Release() { Task = null; }      // the bundle keeps it until the game clears what nobody uses
        }

        private static readonly Dictionary<EModelSdcsNpc, Job> bare = new Dictionary<EModelSdcsNpc, Job>();
        private static readonly List<Job> waiting = new List<Job>();
        private static readonly Dictionary<string, Held> files = new Dictionary<string, Held>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<string> stale = new List<string>();
        /// <summary>The open bundle that has an asset of this name.</summary>
        private static readonly Dictionary<string, AssetBundle> bundleOf = new Dictionary<string, AssetBundle>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<Renderer> loose = new List<Renderer>();
        private static readonly Dictionary<Hand, Fists> fists = new Dictionary<Hand, Fists>();
        private static readonly List<Hand> hands = new List<Hand>();
        /// <summary>Arm's own Hand.Reconcile: the weapon goes in the hand whatever is still loading.</summary>
        private static bool arming;
        /// <summary>EModelBase.PostInit, never an override's: an empty method of the game's that other mods hang their pass over a new body on.</summary>
        private static Action<EModelBase> afterInit;
        private static int nextFrame;
        private static float nextSweep;
        private static bool commonAsked;
        // the session's numbers (Line)
        private static int begun, dressed, late, dropped, loads, refused;
        private static float waitSum, waitMax;

        private static bool On
        {
            get { return ScConfig.XnpcDressLater && !GameManager.IsDedicatedServer && !LoadManager.forceLoadSync; }
        }

        /// <summary>
        /// Per world (GameStarting) and at its shutdown. A file still on its way is only marked: released before it is in, its
        /// handle is dead when LoadManager comes to complete it - Sweep lets it go once it is done.
        /// </summary>
        public static void Reset()
        {
            bare.Clear();
            waiting.Clear();
            fists.Clear();
            arming = false;
            bundleOf.Clear();
            foreach (Held f in files.Values) f.Until = -1f;
            Sweep(0f);
            nextFrame = 0;
            nextSweep = 0f;
            commonAsked = false;
            begun = dressed = late = dropped = loads = refused = 0;
            waitSum = waitMax = 0f;
        }

        /// <summary>sc spawnprobe report's line.</summary>
        internal static string Line()
        {
            if (!On) return "bodies: built with their clothes on at once (XnpcDressLater false, or a dedicated server)";
            return "bodies: " + begun + " began bare, " + dressed + " dressed after " + (dressed > 0 ? (waitSum / dressed).ToString("0.00", CultureInfo.InvariantCulture) : "0")
                   + " s on average (" + waitMax.ToString("0.00", CultureInfo.InvariantCulture) + " s at most), " + late + " with files still missing, " + dropped + " gone before; "
                   + waiting.Count + " waiting now; " + loads + " file(s) loaded ahead, " + files.Count + " held; " + refused + " attack(s) held back until the weapon was in hand";
        }

        // ------------------------------------------------------------------ the bare body ----

        /// <summary>
        /// Patches_Xnpc's createModel prefix (X1), once the look and the gear are set: this body starts bare, its files on their way.
        /// Not for a model built again on a body that has one.
        /// </summary>
        internal static void Begin(EModelSDCS model, Entity e)
        {
            if (!On) return;
            EModelSdcsNpc m = model as EModelSdcsNpc;
            if (m == null || e == null || m.archetype == null || m.playerModelTransform != null || m.baseRig != null || bare.ContainsKey(m)) return;
            Job j = new Job { Model = m, Npc = e, Id = e.entityId, Since = Time.realtimeSinceStartup };
            bare[m] = j;
            waiting.Add(j);
            begun++;
            Ask(j);
        }

        /// <summary>This model has its skeleton only: its clothes are still to come.</summary>
        internal static bool IsBare(EModelSdcsNpc m) { return bare.Count > 0 && m != null && bare.ContainsKey(m); }

        /// <summary>
        /// The skeleton in place of 0-XNPCCore's mesh build: vanilla's setupRig, the first step of SDCSUtils.CreateVizTP. Null when it
        /// could not be made: the body is then built the old way.
        /// </summary>
        internal static Transform BareRig(EModelSdcsNpc m)
        {
            if (m.baseRig == null)
            {
                Archetype was = SDCSUtils.tmpArchetype;
                try
                {
                    SDCSUtils.tmpArchetype = m.archetype;
                    SDCSUtils.setupRig(ref m.baseRig, ref m.boneCatalog, SDCSUtils.baseRigPrefab, null, SDCSUtils.TPAnimController);
                }
                catch (Exception e)
                {
                    ScLog.Once("nb1-rig", e);
                }
                finally
                {
                    SDCSUtils.tmpArchetype = was;
                }
                if (m.baseRig == null) { Drop(m); return null; }
                // an empty "body" part: it is what the controller turns off and on as the body fades in or goes out of view
                // (AvatarSDCSController.assignParts, LegacyAvatarController.SetVisible) - without one it turns off the whole
                // skeleton, its Animator and colliders with it. The build clears it away with the parts of any older build
                new GameObject(BodyPart).transform.SetParent(m.baseRig.transform, false);
            }
            return m.baseRig.transform;
        }

        private static void Drop(EModelSdcsNpc m)
        {
            Job j;
            if (!bare.TryGetValue(m, out j)) return;
            bare.Remove(m);
            waiting.Remove(j);
            Unhide(j);
            dropped++;
        }

        /// <summary>A weapon in the hand of a body nobody can see yet: not drawn either, until the body is.</summary>
        private static void HideLoose(Job j)
        {
            Transform t = j.Model.playerModelTransform;
            if (t == null) return;
            t.GetComponentsInChildren(true, loose);
            for (int i = 0; i < loose.Count; i++)
            {
                if (loose[i].forceRenderingOff) continue;
                loose[i].forceRenderingOff = true;
                j.Hidden.Add(loose[i]);
            }
            loose.Clear();
        }

        private static void Unhide(Job j)
        {
            for (int i = 0; i < j.Hidden.Count; i++) if (j.Hidden[i] != null) j.Hidden[i].forceRenderingOff = false;
            j.Hidden.Clear();
        }

        private const string BodyPart = "body";

        /// <summary>
        /// Patches_Xnpc's GenerateMeshes postfix (X2), after every build of one of our bodies, on a body that is in the world already
        /// (Dress, a change of clothes): what the game only looks at as a body enters it.
        /// </summary>
        internal static void AfterBuild(EModelSDCS m)
        {
            if (m == null || bare.Count > 0 && IsBare(m as EModelSdcsNpc)) return;
            PointAtBody(m);
            Occlude(m.entity as EntityAlive);
        }

        /// <summary>
        /// The controller's "body" part is the new one. A build destroys the part it held, and from then on the game turned the whole
        /// skeleton off when that body went out of view - it stood where it was, and came back with its animator's settings gone.
        /// The last one of that name: an outfit that covers the whole body has the base part destroyed at the end of the frame, and
        /// that one stands first until then (AvatarSDCSController.assignParts takes it).
        /// </summary>
        private static void PointAtBody(EModelSDCS m)
        {
            AvatarSDCSController c = m.baseRig != null ? m.avatarController as AvatarSDCSController : null;
            if (c == null) return;
            Transform rig = m.baseRig.transform;
            for (int i = rig.childCount - 1; i >= 0; i--)
            {
                Transform part = rig.GetChild(i);
                if (part.name != BodyPart) continue;
                c.meshTransform = part;
                return;
            }
        }

        /// <summary>
        /// The renderers the game may leave undrawn behind a wall: it notes them once, as the body enters the world
        /// (EntityAlive.OnAddedToWorld), when a bare one has none - so they are noted again, as they are now.
        /// </summary>
        private static void Occlude(EntityAlive npc)
        {
            if (npc == null || !npc.m_addedToWorld || npc.isUnloaded || GameManager.IsDedicatedServer) return;      // unloaded this frame: nobody would take it out again
            OcclusionManager.RemoveEntity(npc);
            OcclusionManager.AddEntity(npc, 7f);
        }

        // ------------------------------------------------------------------ the frame ----

        /// <summary>Every frame (ModEvents.GameUpdate); two count tests while nothing waits.</summary>
        public static void Update()
        {
            if (waiting.Count == 0 && files.Count == 0 && commonAsked && fists.Count == 0) return;
            try
            {
                float now = Time.realtimeSinceStartup;
                if (!commonAsked) AskCommon();
                if (waiting.Count > 0) KeepHidden();
                // round CC1: garments are fitted only as long as somebody asks, so ask for the first ones in every frame (that mod keeps 24)
                for (int i = 0; i < waiting.Count && i < 16; i++) ScClassic.Ready(waiting[i].Npc as EntityAlive);
                bool armed = fists.Count > 0 && Arm(now);      // a frame of its own: the model's copy and its actions' set-up
                if (!armed && waiting.Count > 0) Step(now);
                if (now >= nextSweep)
                {
                    nextSweep = now + SweepSeconds;
                    Sweep(now);
                }
            }
            catch (Exception e)
            {
                ScLog.Once("nb1-update", e);
            }
        }

        /// <summary>
        /// The next hand whose weapon is in takes it, as after any change of weapon (Hand.Reconcile): one a frame, its body dressed.
        /// XnpcDressMaxWait seconds at most - FightWait with somebody to fight, who can do nothing until then - and the model is loaded
        /// on the spot. True when one did.
        /// </summary>
        private static bool Arm(float now)
        {
            Hand due = null;
            EntityAlive npc = null;
            hands.Clear();
            foreach (KeyValuePair<Hand, Fists> kv in fists)
            {
                Fists f = kv.Value;
                if (f.Npc == null || f.Npc.isUnloaded || f.Npc.IsDead() || !Waiting(kv.Key)) { hands.Add(kv.Key); continue; }     // gone, or holding what it should
                if (due != null || IsBare(f.Npc.emodel as EModelSdcsNpc)) continue;
                if (f.Model != null && !f.Model.Done && now - f.Since < (Fighting(f.Npc) ? Mathf.Min(FightWait, ScConfig.XnpcDressMaxWait) : ScConfig.XnpcDressMaxWait)) continue;
                due = kv.Key;
                npc = f.Npc;
            }
            for (int i = 0; i < hands.Count; i++) fists.Remove(hands[i]);
            hands.Clear();
            if (due == null) return false;
            fists.Remove(due);
            arming = true;
            try { due.Reconcile(); }
            catch (Exception e)
            {
                ScLog.Once("nb1-arm", e);                    // round CC1: one unreadable gun must not keep everybody else undressed
                return false;
            }
            finally { arming = false; }
            Occlude(npc);
            return true;
        }

        private static bool Fighting(EntityAlive npc)
        {
            EntityAlive at = npc.GetAttackTarget();
            return at != null && !at.IsDead();
        }

        /// <summary>
        /// Between a weapon asked for and one in the hand. The game's own updates and actions stand still for such a hand (InHand:
        /// Patch_OnUpdate, Patch_Execute) and no attack begins (Patch_NotInHand): they would run on a weapon StartHolding has not seen.
        /// </summary>
        private static bool Waiting(Hand h)
        {
            return !h.isSwitching && h.equipped != null && ReferenceEquals(h.equipped, h.bareHandData) && !h.UsingBareHand();
        }

        /// <summary>Every bare body, each frame: gone ones out, what hangs on the others not drawn.</summary>
        private static void KeepHidden()
        {
            for (int i = 0; i < waiting.Count; i++)
            {
                Job j = waiting[i];
                if (j.Model != null && j.Npc != null && !j.Npc.isUnloaded) { HideLoose(j); continue; }
                waiting.RemoveAt(i--);                           // unloaded or removed before its files were in
                bare.Remove(j.Model);                            // a destroyed Unity object is still the key it was
                dropped++;
            }
        }

        private static void Step(float now)
        {
            for (int i = 0; i < waiting.Count; i++)
            {
                Job j = waiting[i];
                bool over = now - j.Since > ScConfig.XnpcDressMaxWait;
                if (now - j.Since < ScClassic.FitWait && !ScClassic.Ready(j.Npc as EntityAlive)) continue;      // round CC1: garments are fitted meanwhile
                if (!over)
                {
                    if (!AllIn(j)) continue;
                    if (++j.Rounds <= MaxRounds && Ask(j) && !AllIn(j)) continue;      // its look or gear changed since: those files too
                }
                if (Time.frameCount < nextFrame) return;
                nextFrame = Time.frameCount + GapFrames;
                waiting.RemoveAt(i);
                Dress(j, now, over);
                return;
            }
        }

        private static bool AllIn(Job j)
        {
            for (int i = 0; i < j.Needs.Count; i++) if (!j.Needs[i].Done) return false;
            return true;
        }

        /// <summary>
        /// The full build: the rest of what EntityAlive.Init's switchModelView did to a body of old - 0-XNPCCore's prefix builds the
        /// meshes (once now), then runs the game's own EModelBase.SwitchModelAndView over them (skin quality, root bones, collider
        /// layers). A body down, dead or riding by now gets the meshes alone, as a change of clothes does (ScLooks.Rebuild): the pass
        /// would turn its colliders on again. Then EModelBase.PostInit once more: empty in the game, it is where a lighting mod
        /// (Torch) goes over a finished body, and that call came while this one was bare.
        /// </summary>
        private static void Dress(Job j, float now, bool over)
        {
            bare.Remove(j.Model);
            EntityAlive npc = j.Npc as EntityAlive;
            try
            {
                Unhide(j);
                if (npc != null && !npc.IsDead() && !j.Model.IsRagdollActive && npc.AttachedToEntity == null) j.Model.SwitchModelAndView(j.Model.IsFPV, npc.IsMale);
                else
                {
                    j.Model.GenerateMeshes();
                    j.Model.EnsureTestAnimatorController("SurvivorCommunity");
                }
                PointAtBody(j.Model);           // the view switch looked it up again, and may have found the part on its way out
                if (npc != null) npc.ReassignEquipmentTransforms();
                AfterInit(j.Model);
                if (j.Model.updateLightScript != null) j.Model.updateLightScript.Reset();       // the new parts take the light of where they stand
            }
            catch (Exception e)
            {
                ScLog.Once("nb1-dress", e);
            }
            float waited = now - j.Since;
            dressed++;
            waitSum += waited;
            if (waited > waitMax) waitMax = waited;
            if (over)
            {
                late++;
                ScLog.Verbose("body " + j.Id + ": dressed after " + waited.ToString("0.0", CultureInfo.InvariantCulture) + " s with files still loading (round NB1)");
            }
            float until = now + ScConfig.XnpcFilesKeep;
            for (int i = 0; i < j.Needs.Count; i++) j.Needs[i].Until = until;
        }

        private static void AfterInit(EModelBase m)
        {
            if (afterInit == null) afterInit = AccessTools.MethodDelegate<Action<EModelBase>>(AccessTools.DeclaredMethod(typeof(EModelBase), "PostInit"), null, false);
            afterInit(m);
        }

        // ------------------------------------------------------------------ the files ----

        /// <summary>What every body needs, asked for once as the world starts: the skeleton, both animator controllers, the tone and fit tables, the two base bodies.</summary>
        private static void AskCommon()
        {
            if (!On || GameManager.Instance == null || GameManager.Instance.World == null) return;
            commonAsked = true;
            const string player = "@:Entities/Player/";
            float keep = float.MaxValue;
            Want<GameObject>(null, SDCSUtils.baseRigPrefab, keep);
            Want<RuntimeAnimatorController>(null, player + "Common/AnimControllers/3PPlayerMaleController.controller", keep);
            Want<RuntimeAnimatorController>(null, player + "Common/AnimControllers/3PPlayerFemaleController.overrideController", keep);
            Want<SDCS.SkinToneTable>(null, SDCSUtils.skinToneTableLoc, keep);
            Want<GearVariants.GearFitMatrixSO>(null, GearVariants.GearFitMatrixSO.AssetAddress, keep);      // the first dressed body of a session waited 46 ms for it
            Want<GameObject>(null, player + "Male/Common/Meshes/playerMale.fbx", keep);
            Want<GameObject>(null, player + "Female/Common/Meshes/playerFemale.fbx", keep);
        }

        /// <summary>
        /// Asks for every file this body's build will read, as SDCSUtils names them (its own path getters, so another mod's patches on
        /// them count: Vanity Vault's faces). True when it asked for one it had not yet.
        /// </summary>
        private static bool Ask(Job j)
        {
            Archetype a = j.Model.archetype;
            EntityAlive npc = j.Npc as EntityAlive;
            if (a == null || npc == null) return false;
            int before = j.Needs.Count;
            AskAs(j, a, npc);
            // Vanity Vault's tones ("Warm Ivory" 14) are a real head's race and face only while the hair and the hat are put on: their
            // files are named by those
            string race;
            int variant;
            if (RealHead(a, out race, out variant) && (race != a.Race || variant != a.Variant))
            {
                string r = a.Race;
                int v = a.Variant;
                a.Race = race;
                a.Variant = variant;
                try { AskAs(j, a, npc); }
                finally { a.Race = r; a.Variant = v; }
            }
            return j.Needs.Count > before;
        }

        private static void AskAs(Job j, Archetype a, EntityAlive npc)
        {
            Archetype was = SDCSUtils.tmpArchetype;
            try
            {
                SDCSUtils.tmpArchetype = a;
                Want<GameObject>(j, SDCSUtils.baseHeadLoc);
                Want<GameObject>(j, SDCSUtils.baseBodyLoc);
                Want<Material>(j, SDCSUtils.baseHeadMatLoc);
                Want<Material>(j, SDCSUtils.baseBodyMatLoc);
                Want<Material>(j, SDCSUtils.baseHandsMatLoc);
                Want<Material>(j, SDCSUtils.baseEyeColorMatLoc);
                SDCSUtils.SlotData.HairMaskTypes hair = SDCSUtils.SlotData.HairMaskTypes.Full, beard = SDCSUtils.SlotData.HairMaskTypes.Full;
                int slots = npc.equipment != null ? npc.equipment.GetSlotCount() : 0;
                for (int s = 0; s < slots; s++)
                {
                    ItemValue iv = npc.equipment.GetSlotItem(s);
                    ItemClass ic = iv != null && !iv.IsEmpty() ? iv.ItemClass : null;
                    SDCSUtils.SlotData sd = ic != null ? ic.SDCSData : null;
                    if (sd == null) continue;
                    ItemClassArmor armor = ic as ItemClassArmor;
                    if (armor != null && (armor.EquipSlot == EquipmentSlots.Head || (int)armor.EquipSlot == ScClassic.FirstSlot))      // round CC1: headgear
                    {
                        hair = sd.HairMaskType;
                        beard = sd.FacialHairMaskType;
                    }
                    string path = SDCSUtils.GetPathForSlotData(sd, true);
                    bool head = "head".Equals(sd.PartName, StringComparison.OrdinalIgnoreCase);
                    if (head && !Exists(path)) path = SDCSUtils.GetPathForSlotData(sd, false);      // vanilla's own fallback: no bald version
                    if (head && sd.PrefabName != null && sd.PrefabName.IndexOf("HeadGearMorphMatrix", StringComparison.OrdinalIgnoreCase) >= 0) Want<MeshMorph>(j, path);
                    else
                    {
                        // a hat is fitted to the face from a file its prefab names (Morphable.MorphHeadgear): asked for once the prefab is in
                        Part<GameObject> hat = Want<GameObject>(j, path);
                        Morphable fit = head && hat != null && hat.Done && hat.Task != null && hat.Task.Asset != null ? hat.Task.Asset.GetComponentInChildren<Morphable>(true) : null;
                        if (fit != null) Want<MeshMorph>(j, fit.MorphSetPath + "/" + a.Race + a.Variant.ToString("00") + "/" + fit.MorphName + ".asset");
                    }
                }
                const SDCSUtils.SlotData.HairMaskTypes none = SDCSUtils.SlotData.HairMaskTypes.None;
                if (!string.IsNullOrEmpty(a.HairColor)) Want<ScriptableObject>(j, SDCSUtils.baseHairColorLoc + "/" + a.HairColor + ".asset");
                if (!string.IsNullOrEmpty(a.Hair) && hair != none)
                {
                    string mask = hair == SDCSUtils.SlotData.HairMaskTypes.Full ? "" : "_" + hair.ToString().ToLowerInvariant();
                    if (Want<MeshMorph>(j, SDCSUtils.baseHairLoc + "/hair_" + a.Hair + mask + ".asset") == null && !IsTone(a)) WantHair(j, a.Hair, mask);
                }
                if (beard != none)
                {
                    if (!string.IsNullOrEmpty(a.MustacheName)) Want<MeshMorph>(j, SDCSUtils.baseMustacheLoc + "/hair_facial_mustache" + a.MustacheName + ".asset");
                    if (!string.IsNullOrEmpty(a.ChopsName)) Want<MeshMorph>(j, SDCSUtils.baseChopsLoc + "/hair_facial_sideburns" + a.ChopsName + ".asset");
                    if (!string.IsNullOrEmpty(a.BeardName)) Want<MeshMorph>(j, SDCSUtils.baseBeardLoc + "/hair_facial_beard" + a.BeardName + ".asset");
                }
            }
            catch (Exception e)
            {
                ScLog.Once("nb1-ask", e);        // the build loads what is missing on the spot, as before
            }
            finally
            {
                SDCSUtils.tmpArchetype = was;
            }
        }

        private static Part<T> Want<T>(Job j, string path, float until = 0f) where T : UnityEngine.Object
        {
            if (string.IsNullOrEmpty(path) || !Exists(path)) return null;
            float now = Time.realtimeSinceStartup;
            if (until <= 0f) until = now + ScConfig.XnpcDressMaxWait + ScConfig.XnpcFilesKeep;
            string key = typeof(T).Name + "|" + path;           // the same address as another type is another load
            Held f;
            if (!files.TryGetValue(key, out f))
            {
                Part<T> p = new Part<T> { Path = path };
                // each file on its own: a mod's bundle that is not there throws in LoadManager, and the others are still wanted. It
                // stays in the list as done, so it is asked for once
                try { p.Task = LoadManager.LoadAsset<T>(path, null, null, false, false, true); }
                catch (Exception e) { ScLog.Once("nb1-want", e); }
                files[key] = f = p;
                loads++;
            }
            if (until > f.Until) f.Until = until;
            if (j != null && !j.Needs.Contains(f)) j.Needs.Add(f);
            return f as Part<T>;
        }

        /// <summary>The look's race is a skin tone, not one of the game's own heads: its hair is asked for in Ask's second pass, by the real head's name.</summary>
        private static bool IsTone(Archetype a)
        {
            string race;
            int variant;
            return RealHead(a, out race, out variant) && (race != a.Race || variant != a.Variant);
        }

        /// <summary>
        /// A hairstyle the game has no file for: a mod's prefab of that name in a bundle of its own (Vanity Vault's hair saloon: "the
        /// prefab's name is the hair's", and with a hat on "_hat" after it, where there is one). 17-19 ms each when the build loads it.
        /// </summary>
        private static void WantHair(Job j, string hair, string mask)
        {
            AssetBundle b = mask.Length > 0 ? BundleWith(hair + mask) : null;
            string name = hair + mask;
            if (b == null) { name = hair; b = BundleWith(hair); }
            if (b == null) return;
            string key = "bundle|" + name;
            float now = Time.realtimeSinceStartup;
            Held f;
            if (!files.TryGetValue(key, out f))
            {
                files[key] = f = new BundlePart { Path = name, Task = b.LoadAssetAsync<GameObject>(name) };
                loads++;
            }
            f.Until = Math.Max(f.Until, now + ScConfig.XnpcDressMaxWait + ScConfig.XnpcFilesKeep);
            if (!j.Needs.Contains(f)) j.Needs.Add(f);
        }

        private static AssetBundle BundleWith(string name)
        {
            AssetBundle b;
            if (bundleOf.TryGetValue(name, out b) && b != null) return b;
            foreach (AssetBundle o in AssetBundle.GetAllLoadedAssetBundles())
                if (o != null && !o.isStreamedSceneAssetBundle && o.Contains(name)) { bundleOf[name] = o; return o; }
            return null;          // not remembered: its bundle may be opened later
        }

        /// <summary>
        /// ScLoadout.AfterPostInit: the models of the weapons this body will hold, on their way before the first one is drawn (about
        /// 0.3 s after the body is in the world).
        /// </summary>
        internal static void WantWeapon(ItemValue iv)
        {
            string path;
            if (On) Weapon(iv, out path);
        }

        /// <summary>
        /// The held model of this item: its load, asked for if nobody has it. path null: it has none. Null with a path: it is in (some
        /// other body holds one) and there is nothing to wait for. One ScWeaponWarm keeps is in memory too, but not in the list asked
        /// here: it comes a frame or two after it is asked for.
        /// </summary>
        private static Held Weapon(ItemValue iv, out string path)
        {
            path = null;
            if (iv == null || iv.IsEmpty()) return null;
            ItemClass ic = iv.ItemClass;
            if (ic == null || !ic.CanHold()) return null;
            path = ic.GetMeshfilePath(BlockShape.MeshPurpose.Hold, iv);
            if (string.IsNullOrEmpty(path) || !Exists(path)) { path = null; return null; }
            string key = "held|" + path;
            Held f;
            if (!files.TryGetValue(key, out f))
            {
                AssetManagerLifetimed items = AssetManagers.Items as AssetManagerLifetimed;
                if (items != null && items.uriToEntryMap.ContainsKey(path)) return null;
                HeldModel h = new HeldModel { Path = path };
                try { h.Handle = AssetManagers.Items.AcquireAssetAsync<GameObject>(path); }
                catch (Exception e) { ScLog.Once("nb1-weapon", e); }
                files[key] = f = h;
                loads++;
            }
            f.Until = Time.realtimeSinceStartup + ScConfig.XnpcFilesKeep;
            return f;
        }

        /// <summary>
        /// Hand.Equip, one of our bodies: a weapon whose model is not in is not drawn yet - the game loads it there and then, 6 to 90 ms
        /// for one nobody had held lately. Nor is any while the body is still bare: SCore puts the first one in its hand as it is made
        /// (PostInitBody). Until then the hand holds nothing (the bare hand, an item of its own), and Arm reconciles it. What it is
        /// said to hold - Inventory.holdingItem, the slot, what clients are told - is the weapon all along.
        /// </summary>
        [HarmonyPatch(typeof(Hand), "Equip")]
        public static class Patch_Equip
        {
            [HarmonyPrefix]
            public static void Prefix(Hand __instance, ref ItemInventoryData _held)
            {
                if (arming || _held == null || __instance.entity == null || __instance.entity is EntityPlayer || !On) return;
                try
                {
                    ItemInventoryData none = __instance.bareHandData;
                    if (none == null || none.item == null || ReferenceEquals(_held, none)) return;
                    EModelSdcsNpc m = __instance.entity.emodel as EModelSdcsNpc;
                    if (m == null || !ScXnpc.IsBody(__instance.entity)) return;
                    string path;
                    Held f = Weapon(_held.itemValue, out path);
                    if (path == null || (f == null || f.Done) && !IsBare(m)) return;
                    Fists w;
                    if (!fists.TryGetValue(__instance, out w)) fists[__instance] = w = new Fists { Npc = __instance.entity, Since = Time.realtimeSinceStartup };
                    w.Model = f;
                    none.Rebuild();
                    _held = none;
                }
                catch (Exception e)
                {
                    ScLog.Once("nb1-hand", e);
                }
            }
        }

        /// <summary>
        /// Is what this hand is said to hold in it, and set up (StartHolding)? Not while its weapon is on its way (Arm), nor during a
        /// switch: the slot has the new weapon by then, and its data may still be the last one's. The game ends an NPC's switch in the
        /// call that began it, but with the user's mods one lasts 0.25 to 0.4 s. A hand merely out of step - the switch is over, or its
        /// item was changed and nobody told it - is put right here.
        /// </summary>
        private static bool InHand(Hand h)
        {
            ItemInventoryData held = h.Held;
            if (ReferenceEquals(h.equipped, held) && !held.NeedsRebuild) return true;
            if (h.isSwitching || fists.ContainsKey(h) && Waiting(h)) return false;
            try { h.Reconcile(); }
            catch (Exception e) { ScLog.Once("nb1-reconcile", e); }      // a weapon mod's StartHolding: the hand has the item all the same
            return ReferenceEquals(h.equipped, h.Held);      // built anew if it had to be: one that never compares equal is no reason to stand there
        }

        /// <summary>The held item's data was made for an item of its kind, not for the weapon that was in the slot before it.</summary>
        internal static bool BuiltForIt(ItemInventoryData held)
        {
            return held.PhysicalItemValue == null || held.PhysicalItemValue.type == held.itemValue.type;
        }

        private static bool InStep(Hand h)
        {
            ItemInventoryData held = h.Held;
            return ReferenceEquals(h.equipped, held) && BuiltForIt(held);
        }

        [HarmonyPatch(typeof(Hand), "OnUpdate")]
        public static class Patch_OnUpdate
        {
            [HarmonyPrefix]
            public static bool Prefix(Hand __instance)
            {
                // the game's own update does nothing during a switch, nor for the dead
                return __instance.isSwitching || InStep(__instance) || !ScXnpc.IsBody(__instance.entity) || __instance.entity.IsDead() || InHand(__instance);
            }
        }

        [HarmonyPatch(typeof(Hand), "Execute")]
        public static class Patch_Execute
        {
            [HarmonyPrefix]
            public static bool Prefix(Hand __instance) { return InStep(__instance) || !ScXnpc.IsBody(__instance.entity) || InHand(__instance); }
        }

        /// <summary>
        /// 0-XNPCCore puts the arrow or the rocket on a launcher as its magazine is filled, also while it is not in the hand yet: with
        /// no model to sit on, it hung on the hand itself. StartHolding makes them from the rounds loaded.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_NoLooseRound
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                if (TargetMethod() != null) return true;
                ScLog.Warn("AvatarSdcsNpcController.SdcsLauncherBuildProjectiles not found (0-XNPCCore update?) - an arrow may show in a survivor's hand for a moment before the bow does (round NB1)");
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return AccessTools.DeclaredMethod(typeof(AvatarSdcsNpcController), "SdcsLauncherBuildProjectiles", new[] { typeof(EntityAlive) }); }

            [HarmonyPrefix]
            public static bool Prefix(EntityAlive __0)
            {
                Hand h = __0 != null ? __0.Hand : null;
                return h == null || InStep(h) || !ScXnpc.IsBody(__0);
            }
        }

        /// <summary>
        /// No attack with what is not in the hand. EntityAlive.UseHoldingItem (every attack of an NPC, the pull and the letting go) and
        /// SCore's ExecuteAction run the held item's action past the hand, and an action StartHolding has not set up throws (EFTX's fire
        /// modes) or reads another weapon's data. That happened before round NB1 too: SCore's attack task tries its next swing during a
        /// switch (15 errors in three fights of 16 people, and none with this) - so it holds with XnpcDressLater false, and on a
        /// dedicated server.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_NotInHand
        {
            [HarmonyTargetMethods]
            public static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(EntityAlive), "UseHoldingItem", new[] { typeof(int), typeof(bool) });
                MethodBase own = OwnAttack();
                if (own != null) yield return own;
                else ScLog.Warn("EntityAliveSDXV4.ExecuteAction not found (SCore update?) - round NB1's guard covers UseHoldingItem alone");
            }

            public static MethodBase OwnAttack() { return AccessTools.DeclaredMethod(typeof(EntityAliveSDXV4), "ExecuteAction", new[] { typeof(bool), typeof(int) }); }

            [HarmonyPrefix]
            public static bool Prefix(EntityAlive __instance, ref bool __result)
            {
                Hand h = __instance.Hand;
                if (h == null) return true;
                ItemInventoryData held = h.Held;
                if (ReferenceEquals(h.equipped, held) && !held.NeedsRebuild || !ScXnpc.IsBody(__instance) || InHand(h)) return true;
                refused++;
                __result = false;
                return false;
            }
        }

        /// <summary>
        /// Is there such a file? An addressable's name is in the game's own list; a mod's bundle is taken at its word (a missing one
        /// is the build's to report, as before).
        /// </summary>
        private static bool Exists(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            if (!path.StartsWith("@:", StringComparison.Ordinal)) return true;
            return LoadManager.addressablesCaseMap == null || LoadManager.addressablesCaseMap.ContainsKey(path.Substring(2));
        }

        /// <summary>
        /// Vanilla's SDCSUtils.BasePartsExist answered from the game's list of files instead of by loading them (9 ms a new face).
        /// Null when one of the three is not an addressable (a mod's own bundle): only a load can tell.
        /// </summary>
        internal static bool? BasePartsListed(Archetype a)
        {
            if (a == null || LoadManager.addressablesCaseMap == null) return null;
            Archetype was = SDCSUtils.tmpArchetype;
            try
            {
                SDCSUtils.tmpArchetype = a;
                string body = SDCSUtils.baseBodyLoc, head = SDCSUtils.baseHeadLoc, mat = SDCSUtils.baseHeadMatLoc;
                if (!Listed(body) || !Listed(head) || !Listed(mat)) return null;
                return Exists(body) && Exists(head) && Exists(mat);
            }
            catch (Exception e)
            {
                ScLog.Once("nb1-parts", e);
                return null;
            }
            finally
            {
                SDCSUtils.tmpArchetype = was;
            }
        }

        private static bool Listed(string path) { return path != null && path.StartsWith("@:", StringComparison.Ordinal); }

        /// <summary>
        /// The head a look is really built with, by its own race and face: the folders in the game's path to it (".../Heads/White/04/..."),
        /// every mod's patches on that path included. False when no such file is there, or the head is a mod's own.
        /// </summary>
        internal static bool RealHead(Archetype a, out string race, out int variant)
        {
            race = null;
            variant = 0;
            if (a == null) return false;
            string path;
            Archetype was = SDCSUtils.tmpArchetype;
            try
            {
                SDCSUtils.tmpArchetype = a;
                path = SDCSUtils.baseHeadLoc;
            }
            finally
            {
                SDCSUtils.tmpArchetype = was;
            }
            if (!Listed(path) || !Exists(path)) return false;
            const string heads = "/Heads/";
            int i = path.IndexOf(heads, StringComparison.Ordinal);
            string[] f = i >= 0 ? path.Substring(i + heads.Length).Split('/') : null;
            if (f == null || f.Length < 3 || f[0].Length == 0 || !int.TryParse(f[1], NumberStyles.None, CultureInfo.InvariantCulture, out variant)) return false;
            race = f[0];
            return true;
        }

        private static void Sweep(float now)
        {
            stale.Clear();
            foreach (KeyValuePair<string, Held> kv in files) if (now > kv.Value.Until && kv.Value.Done && !Needed(kv.Value)) stale.Add(kv.Key);
            for (int i = 0; i < stale.Count; i++)
            {
                try { files[stale[i]].Release(); }
                catch (Exception e) { ScLog.Once("nb1-release", e); }
                files.Remove(stale[i]);
            }
            stale.Clear();
        }

        private static bool Needed(Held f)
        {
            for (int i = 0; i < waiting.Count; i++) if (waiting[i].Needs.Contains(f)) return true;
            foreach (Fists w in fists.Values) if (ReferenceEquals(w.Model, f)) return true;
            return false;
        }

        // ------------------------------------------------------------------ the queue ----

        /// <summary>
        /// EntityAsyncManager.Update, with one of our bodies a frame: vanilla completes every body whose prefab is in at once - a home's
        /// members, a building's survivors - in the one frame their chunk came in. The order stays vanilla's (the next one of ours
        /// waits for the next frame, and whoever is behind it with it). A forced one (EnsureEntity) is not this loop's.
        /// Priority.Low and __runOriginal: a mod that already spreads this queue with a prefix of its own (ZombieAIOverhaul's
        /// spawnspread) goes first, and this one then leaves the frame to it - one body of ours is over its budget, so it is one a
        /// frame there too. (The game's Harmony calls every prefix, whatever an earlier one answered.)
        /// </summary>
        [HarmonyPatch(typeof(EntityAsyncManager), "Update")]
        public static class Patch_PaceQueue
        {
            [HarmonyPrefix, HarmonyPriority(Priority.Low)]
            public static bool Prefix(EntityAsyncManager __instance, bool __runOriginal)
            {
                if (!__runOriginal || !On || __instance.requestQueue.Count < 2) return true;
                bool one = false;
                EntityAsyncManager.EntityCreateHandle h;
                while (__instance.requestQueue.TryPeek(out h))
                {
                    if (!h.IsCompleted)
                    {
                        bool ours = h.op != null && h.op.ecd != null && ScXnpc.IsManagedClass(h.op.ecd.entityClass);
                        if (ours && one) return false;
                        if (!h.TryComplete()) return false;
                        one |= ours;
                    }
                    __instance.requestQueue.Dequeue();
                }
                return false;
            }
        }

        /// <summary>
        /// 0-XNPCCore's medics forget who is gone every 5 seconds, and ask World.GetEntity about everybody they remember: the game then
        /// builds whoever is still in the queue on the spot - eight of a home's twelve in one frame. It is housekeeping: it waits until
        /// the queue is empty.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_LetThemQueue
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                if (TargetMethod() != null) return true;
                ScLog.Warn("SdcsMedic.PruneClocks not found (0-XNPCCore update?) - a home full of people may come in all at once (round NB1)");
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod()
            {
                Type medic = typeof(AvatarSdcsNpcController).Assembly.GetType("SdcsMedic");
                return medic != null ? AccessTools.DeclaredMethod(medic, "PruneClocks", new[] { typeof(World) }) : null;
            }

            [HarmonyPrefix]
            public static bool Prefix(World __0)
            {
                return !On || __0 == null || __0.entityAsyncManager == null || __0.entityAsyncManager.requestQueue.Count == 0;
            }
        }
    }
}
