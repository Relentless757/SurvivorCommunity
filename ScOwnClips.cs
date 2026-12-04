using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round LT1: SC's own clips on a survivor's body - the clips in SC's own bundle (Resources/SCDailyLife.unity3d: the latrine
    /// cleaner's mopping and wiping; not in the repo, but in the release download, see DEVELOPER.md), played through
    /// 0-XNPCCore's clip playback (AvatarSdcsNpcController's SdcsAnimPlayback.StartProbe, bound by name and shape once; no
    /// compile-time reference).
    /// 0-XNPCCore's listed clips cannot carry them: its clip list is read from its own folder, the bundle must sit in its own
    /// Resources folder, and its clip message names a listed clip. So:
    ///  - the authority (the server, or the single player) plays the clip itself: the Work profile (a fight, an order or a walk
    ///    ends it; no busy mark, so her task runs on), her held item stowed for it (PendingClipEmptyHand), no clip id (0-XNPCCore
    ///    sends no message of its own);
    ///  - and tells the clients with SC's protocol whose player is within RelayMeters of her: NetPackageScOwnClip (protocol 19),
    ///    the clip's name, its seconds and whether her hand was stowed. Each client plays its own copy (the show side:
    ///    StartProbe(show: true), then 0-XNPCCore's held-item stow) - the same steps as 0-XNPCCore's SdcsShowClip. An empty name
    ///    stops the client's copy (SdcsStopClipShow, 0.3 s later). A client out of range, or joining later, sees the next clip.
    /// The body's rig picks the clip: the generic one (baked to the survivors' rig) on a generic rig, "_Humanoid" on a humanoid
    /// one. The cut from one clip to the next is softened by 0-XNPCCore's own start blend (it blends from the pose she is in).
    /// </summary>
    public static class ScOwnClips
    {
        public const string Bundle = "#@modfolder(SurvivorCommunity):Resources/SCDailyLife.unity3d";
        /// <summary>The bundle's file under the mod folder's Resources (looked for before any load: BundlePresent).</summary>
        public const string BundleFile = "SCDailyLife.unity3d";
        public const string HumanoidSuffix = "_Humanoid";
        /// <summary>Clients whose player is within this many meters of her see her clip (as ScBagSway.RelayMeters).</summary>
        public const float RelayMeters = 96f;
        /// <summary>A clip told to a client plays at most this long (a sane bound on the packet's seconds).</summary>
        public const float MaxSeconds = 60f;

        private static bool bound, bindOk;
        private static Type avatarType, playbackType;
        private static FieldInfo playbackField, pendingEmptyHand, showStopAt;
        private static ConstructorInfo playbackCtor;
        private static MethodInfo startProbe, stopPlayback, stopShow, heldStow, markShowStowed;
        private static PropertyInfo probing, clipId, holdsHand;
        private static object workProfile;
        private static readonly Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
        private static readonly HashSet<string> missing = new HashSet<string>();
        private static int played, refused, noBody, noClip, relayed, stopsSent, shown, showRefused, showStopped, showUnknown;
        /// <summary>Round FX10 (review): stops left alone - 0-XNPCCore's own clip played on her (Stop).</summary>
        private static int stopsKept;
        /// <summary>Review fix: the bundle's file - 0 not looked for yet (this world), 1 there, 2 absent.</summary>
        private static int bundleState;

        public static void Reset()
        {
            played = refused = noBody = noClip = relayed = stopsSent = shown = showRefused = showStopped = showUnknown = 0;
            stopsKept = 0;
            bundleState = 0;
            missing.Clear();
            clips.Clear();
        }

        /// <summary>
        /// Binds 0-XNPCCore's members once: AvatarSdcsNpcController's private field sdcsAnimPlayback; SdcsAnimPlayback's
        /// constructor (the controller), StartProbe(AnimationClip, float, SdcsAnimProfile, string, bool), Stop(string),
        /// MarkShowStowed(), its IsProbing, ClipId and HoldsHand and its field PendingClipEmptyHand; the controller's
        /// SdcsStopClipShow() and SdcsHeldSyncStowWithClip(string, bool); the profile Work. Logged once either way.
        /// </summary>
        public static bool Bind()
        {
            if (bound) return bindOk;
            bound = true;
            try
            {
                const BindingFlags inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                avatarType = ScTypes.Find("AvatarSdcsNpcController");
                playbackType = ScTypes.Find("SdcsAnimPlayback");
                if (avatarType != null && playbackType != null)
                {
                    playbackField = avatarType.GetField("sdcsAnimPlayback", inst);
                    if (playbackField != null && playbackField.FieldType != playbackType) playbackField = null;
                    playbackCtor = playbackType.GetConstructor(new[] { avatarType });
                    foreach (MethodInfo mi in playbackType.GetMethods(BindingFlags.Instance | BindingFlags.Public))
                    {
                        if (mi.Name != "StartProbe" || mi.ReturnType != typeof(string)) continue;
                        ParameterInfo[] ps = mi.GetParameters();
                        if (ps.Length == 5 && ps[0].ParameterType == typeof(AnimationClip) && ps[1].ParameterType == typeof(float) && ps[2].ParameterType.IsEnum
                            && ps[3].ParameterType == typeof(string) && ps[4].ParameterType == typeof(bool))
                        {
                            startProbe = mi;
                            if (Enum.IsDefined(ps[2].ParameterType, "Work")) workProfile = Enum.Parse(ps[2].ParameterType, "Work");
                            break;
                        }
                    }
                    stopPlayback = playbackType.GetMethod("Stop", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(string) }, null);
                    markShowStowed = playbackType.GetMethod("MarkShowStowed", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
                    probing = playbackType.GetProperty("IsProbing", BindingFlags.Instance | BindingFlags.Public);
                    clipId = playbackType.GetProperty("ClipId", BindingFlags.Instance | BindingFlags.Public);
                    holdsHand = playbackType.GetProperty("HoldsHand", BindingFlags.Instance | BindingFlags.Public);
                    pendingEmptyHand = playbackType.GetField("PendingClipEmptyHand", BindingFlags.Instance | BindingFlags.Public);
                    stopShow = avatarType.GetMethod("SdcsStopClipShow", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
                    heldStow = avatarType.GetMethod("SdcsHeldSyncStowWithClip", inst, null, new[] { typeof(string), typeof(bool) }, null);
                    showStopAt = avatarType.GetField("sdcsShowStopAt", inst);
                    if (showStopAt != null && showStopAt.FieldType != typeof(float)) showStopAt = null;
                }
                bindOk = playbackField != null && playbackCtor != null && startProbe != null && workProfile != null && stopPlayback != null
                         && probing != null && probing.PropertyType == typeof(bool) && clipId != null && pendingEmptyHand != null
                         && pendingEmptyHand.FieldType == typeof(bool);
            }
            catch (Exception e)
            {
                ScLog.Once("own-clip-bind", e);
                bindOk = false;
            }
            if (bindOk)
                ScLog.Out("own clips: 0-XNPCCore's clip playback bound (SdcsAnimPlayback.StartProbe, Work profile) - the latrine cleaner's clips play"
                          + (heldStow == null || markShowStowed == null ? "; no held-item stow on the clients" : "")
                          + (stopShow == null ? "; no early stop on the clients" : ""));
            else
                ScLog.Warn("own clips: 0-XNPCCore's AvatarSdcsNpcController.sdcsAnimPlayback / SdcsAnimPlayback.StartProbe(AnimationClip, float, "
                           + "SdcsAnimProfile, string, bool) were not found - the latrine cleaner stands at her latrine with no clip");
            return bindOk;
        }

        /// <summary>Her body's 0-XNPCCore controller (null: not an SDCS body, or not bound).</summary>
        private static AvatarController Controller(EntityAlive npc)
        {
            if (npc == null || !Bind()) return null;
            AvatarController ac = npc.emodel != null ? npc.emodel.avatarController : null;
            return ac != null && avatarType.IsInstanceOfType(ac) ? ac : null;
        }

        private static object Playback(AvatarController ac, bool create)
        {
            object pb = playbackField.GetValue(ac);
            if (pb == null && create)
            {
                pb = playbackCtor.Invoke(new object[] { ac });
                playbackField.SetValue(ac, pb);
            }
            return pb;
        }

        private static bool IsProbing(object pb) { return pb != null && (bool)probing.GetValue(pb, null); }

        /// <summary>
        /// Review fix: Resources/SCDailyLife.unity3d is in this mod's folder - looked for once per world (Reset), on the host and
        /// on a client alike. Absent (it is not in the repo: a fresh clone, or a mod folder it was moved out of), every clip is
        /// missing: one warning, and DataLoader is never asked (a load from a missing bundle logs red errors and opens the
        /// console).
        /// </summary>
        public static bool BundlePresent()
        {
            if (bundleState != 0) return bundleState == 1;
            bundleState = 2;
            try
            {
                Mod mod = ModManager.GetMod("SurvivorCommunity");
                string file = mod != null ? Path.Combine(Path.Combine(mod.Path, "Resources"), BundleFile) : null;
                if (file != null && File.Exists(file)) bundleState = 1;
            }
            catch (Exception e)
            {
                ScLog.Once("own-clip-bundle", e);
            }
            if (bundleState != 1)
                ScLog.Warn("own clips: Resources/" + BundleFile + " is not in the mod folder - the latrine cleaner stands at her "
                           + "latrine with no clips (the bundle is not in the repo: DEVELOPER.md says how to build it)");
            return bundleState == 1;
        }

        /// <summary>
        /// The clip for this body (cached; null with why): the generic clip on a generic rig (the survivors'), the _Humanoid twin
        /// on a humanoid one. A clip the bundle does not have is looked for once.
        /// </summary>
        public static AnimationClip ClipFor(AvatarController ac, string name, out string why)
        {
            why = null;
            Animator anim = ac != null ? ac.anim : null;
            bool human = anim != null && anim.avatar != null && anim.avatar.isHuman;
            string key = human ? name + HumanoidSuffix : name;
            AnimationClip clip;
            if (clips.TryGetValue(key, out clip) && clip != null) return clip;
            if (!BundlePresent()) { why = "no Resources/" + BundleFile; return null; }
            if (missing.Contains(key)) { why = "no clip '" + key + "' in Resources/SCDailyLife.unity3d"; return null; }
            try
            {
                clip = DataLoader.LoadAsset<AnimationClip>(Bundle + "?" + key);
            }
            catch (Exception e)
            {
                ScLog.Once("own-clip-load", "own clips: the load of " + key + " threw: " + e.Message);
                clip = null;
            }
            if (clip == null)
            {
                missing.Add(key);
                ScLog.Warn("own clips: no clip '" + key + "' in Resources/SCDailyLife.unity3d (the bundle is not in the repo: DEVELOPER.md says how to build it)");
                why = "no clip '" + key + "'";
                return null;
            }
            clips[key] = clip;
            return clip;
        }

        /// <summary>
        /// The authority: name plays on her body once, its own length (seconds), her held item stowed for it, and the clients near
        /// her are told. False (why): not bound, not an SDCS body, no such clip, 0-XNPCCore's refusal (a clip already on, a fight,
        /// seated, downed).
        /// </summary>
        public static bool Play(EntityAlive npc, string name, out float seconds, out string why)
        {
            seconds = 0f;
            why = null;
            try
            {
                if (npc == null || npc.isEntityRemote) { why = "not the authority"; return false; }
                AvatarController ac = Controller(npc);
                if (ac == null) { noBody++; why = bindOk ? "not an SDCS body" : "0-XNPCCore's playback not bound"; return false; }
                AnimationClip clip = ClipFor(ac, name, out why);
                if (clip == null) { noClip++; return false; }
                object pb = Playback(ac, true);
                pendingEmptyHand.SetValue(pb, true);
                why = (string)startProbe.Invoke(pb, new object[] { clip, clip.length, workProfile, null, false });
                if (why != null) { refused++; return false; }
                played++;
                seconds = clip.length;
                bool stowed = holdsHand != null && (bool)holdsHand.GetValue(pb, null);
                Relay(npc, name, seconds, stowed);
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("own-clip-play", e);
                why = "threw: " + e.Message;
                return false;
            }
        }

        /// <summary>The authority: our clip on her (no clip id: not one of 0-XNPCCore's listed clips) ends now, on the clients
        /// near her too. Round FX10 (review): with one of 0-XNPCCore's own clips on her (a gesture: a clip id) nothing is
        /// stopped and the clients get no stop either - their empty-name stop ends whatever plays on the copy, so it would cut
        /// that gesture there only. Nothing on her: the stop still goes out (our clip may have ended early here while the
        /// clients' copies play on).</summary>
        public static void Stop(EntityAlive npc, string why)
        {
            try
            {
                if (npc == null || npc.isEntityRemote) return;
                AvatarController ac = Controller(npc);
                if (ac == null) return;
                object pb = Playback(ac, false);
                bool probing = IsProbing(pb);
                if (probing && clipId.GetValue(pb, null) != null) { stopsKept++; return; }
                if (probing) stopPlayback.Invoke(pb, new object[] { "sc: " + (why ?? "stop") });
                Relay(npc, "", 0f, false);
                stopsSent++;
            }
            catch (Exception e)
            {
                ScLog.Once("own-clip-stop", e);
            }
        }

        /// <summary>Any clip on her now (ours or 0-XNPCCore's own): the rotation waits for it.</summary>
        public static bool Probing(EntityAlive npc)
        {
            try
            {
                AvatarController ac = Controller(npc);
                return ac != null && IsProbing(Playback(ac, false));
            }
            catch (Exception e)
            {
                ScLog.Once("own-clip-probing", e);
                return false;
            }
        }

        /// <summary>The server: the clip (empty: stop) to every other client with SC's protocol whose player is within RelayMeters
        /// of her.</summary>
        private static void Relay(EntityAlive npc, string name, float seconds, bool stowed)
        {
            ConnectionManager cm = ScNet.Cm;
            if (cm == null || !cm.IsServer || cm.Clients == null) return;
            World w = npc.world;
            if (w == null) return;
            Vector3 at = npc.position;
            foreach (ClientInfo ci in cm.Clients.List)
            {
                if (ci == null || ci.entityId == -1 || !ScNet.ClientMatches(ci.entityId)) continue;
                EntityPlayer p = w.GetEntity(ci.entityId) as EntityPlayer;
                if (p == null || (p.position - at).sqrMagnitude > RelayMeters * RelayMeters) continue;
                ci.SendPackage(NetPackageManager.GetPackage<NetPackageScOwnClip>().Setup(npc.entityId, name, seconds, stowed));
                relayed++;
            }
        }

        /// <summary>
        /// NetPackageScOwnClip on a client: the server's clip on one of its bodies, played on this machine's copy (0-XNPCCore's
        /// show side, as its SdcsShowClip does: a clip on the copy is replaced, then the held item is stowed with it when it was
        /// on the server). An empty name ends the copy's clip.
        /// </summary>
        public static void FromServer(int entityId, string name, float seconds, bool stowed)
        {
            try
            {
                World w = GameManager.Instance != null ? GameManager.Instance.World : null;
                EntityAlive npc = w != null ? w.GetEntity(entityId) as EntityAlive : null;
                if (npc == null || !npc.isEntityRemote || npc.IsDead()) return;
                AvatarController ac = Controller(npc);
                if (ac == null) return;
                object pb = Playback(ac, true);
                if (string.IsNullOrEmpty(name))
                {
                    if (stopShow != null && IsProbing(pb)) { stopShow.Invoke(ac, null); showStopped++; }
                    return;
                }
                if (float.IsNaN(seconds) || seconds <= 0f) return;
                // review fix: only the clips SC plays (ScLatrine.CleanClips) - any other name is dropped
                if (!Known(name)) { showUnknown++; return; }
                AnimationClip clip = ClipFor(ac, name, out string why);
                if (clip == null) { showRefused++; return; }
                // a stop still pending on the copy does not cut this clip
                if (showStopAt != null) showStopAt.SetValue(ac, -1f);
                if (IsProbing(pb)) stopPlayback.Invoke(pb, new object[] { "clip-replaced" });
                why = (string)startProbe.Invoke(pb, new object[] { clip, Mathf.Min(seconds, MaxSeconds), workProfile, null, true });
                if (why != null) { showRefused++; ScLog.Verbose("own clips: " + npc.EntityName + "'s " + name + " not shown here: " + why); return; }
                shown++;
                if (stowed && heldStow != null && markShowStowed != null && (bool)heldStow.Invoke(ac, new object[] { name, true }))
                    markShowStowed.Invoke(pb, null);
            }
            catch (Exception e)
            {
                ScLog.Once("own-clip-show", e);
            }
        }

        /// <summary>Review fix: a name SC sends (ScLatrine.CleanClips); the client takes no other.</summary>
        public static bool Known(string name)
        {
            return !string.IsNullOrEmpty(name) && Array.IndexOf(ScLatrine.CleanClips, name) >= 0;
        }

        /// <summary>The console: this session's counts.</summary>
        public static string Report()
        {
            return "own clips: " + (bound ? (bindOk ? "bound" : "NOT bound") : "not bound yet") + "; " + played + " played, " + refused + " refused, " + noBody
                   + " no SDCS body, " + noClip + " no clip, " + relayed + " sent to clients, " + stopsSent + " stops, "
                   + stopsKept + " left to 0-XNPCCore's own clip; shown here " + shown + ", "
                   + showRefused + " not shown, " + showStopped + " stopped, " + showUnknown + " unknown name(s)"
                   + (bundleState == 2 ? "; NO BUNDLE (Resources/" + BundleFile + ")" : "")
                   + (missing.Count > 0 ? "; missing: " + string.Join(", ", missing) : "");
        }
    }
}
