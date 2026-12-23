using System;
using System.Collections.Generic;
using System.Globalization;
using InControl;
using Platform;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL5: the drone strike is aimed by sight. The radio's Drone strike button asks the server whether one can be called
    /// (radio.mil.drone.aim); if so the window closes and this mode starts on that player's own machine. Nothing is charged and no
    /// strike is asked for until they confirm. This machine only looks and draws: every refusal and the charge are the server's.
    ///
    /// Each frame (FrameTick) while it is on:
    ///  - The look (LookAt): a ray along the player's view. The player's own body is not in it, grass is passed, water stops it; a
    ///    creature gives the ground under it. The missile comes from above, so the impact is the top of that column (ScMilDrone.TopOf):
    ///    the ring (ScDroneRing) shows there, with the radii of the full damage and of the reach, and the hint says so when that is RoofMeters or more above the
    ///    spot looked at. The sky, or ground this machine has not loaded: no ring, and a click does nothing.
    ///  - The ring's color. Out of reach is known here. The rest is the server's answer to radio.mil.drone.look, the full check a
    ///    strike gets, with nothing sent, charged or said: on the host and in single player it is asked in place as the spot changes,
    ///    and again every HostAgainSeconds; a client asks when the column changes, at most once every ClientAskSeconds, and
    ///    again every ClientAgainSeconds on the same one; it shows the normal color until the first answer near the spot.
    ///  - The primary action (left mouse) confirms: radio.mil.drone with the column. Accepted ends the mode. A refused spot, a danger
    ///    close question and a radio station out of reach keep it on (the answer's hint aim=1 or 2); any other refusal ends it.
    ///
    /// It ends (End) on: an accepted strike; a refusal that is not about the spot; the secondary action (right mouse); Esc; any
    /// window that opens (the pause menu, chat, the console, the backpack, a radial menu); death; being knocked down; entering a
    /// vehicle; AimSeconds; the world going (Reset); an exception. The ring and the hint go with it on every one of them.
    ///
    /// The clicks and the held item (Mute). The game, and a mod that reads the game's own input actions, ask PlayerAction.IsPressed,
    /// WasPressed and WasReleased. InControl answers all three with false for an action that is not Enabled, so Primary and Secondary are
    /// switched off as the mode starts, with every other action bound to the same button in the player's action set and in the sets that
    /// other mods registered with the game; the clicks are read here from the bindings themselves (Held), so a rebound button and a
    /// controller work. They come back (Unmute) once the buttons have been up for two frames after the mode ended, with their state
    /// cleared: neither the click that ended it nor its release reaches the held item. No Harmony patch. Not covered: a mod that
    /// reads the mouse from Unity itself (Input.GetMouseButton), or an action set the game does not know.
    /// </summary>
    public static class ScDroneAim
    {
        /// <summary>The mode ends by itself after this long (real seconds); a danger-close question keeps it on for its own time.</summary>
        public const float AimSeconds = 30f;
        /// <summary>
        /// No click confirms this soon after the player gets the view back, or after a danger-close question: the second press of
        /// a double-click on the radio's button, or on the spot, is no order (the review's M1). A cancel always counts.
        /// </summary>
        private const float ReadySeconds = 0.5f;
        /// <summary>An impact this far above the spot looked at is told as a roof.</summary>
        private const float RoofMeters = 3f;
        private const float ClientAskSeconds = 0.5f, ClientAgainSeconds = 2f, HostAgainSeconds = 0.25f, AnswerSeconds = 5f, NoteSeconds = 4f, OpenSeconds = 1f, FocusSeconds = 0.3f;
        /// <summary>
        /// The look's layers and hits: vanilla's own look at the world without grass (PlayerMoveController's first ray: neither items nor
        /// the local player's own layer), and water; it stops at see-through blocks, water and whatever stops a body.
        /// </summary>
        private const int LookMask = -555528205, LookHits = 1 | 2 | 64;
        /// <summary>The answer's hint aim=: the mode stays on; AimDanger: a danger-close question.</summary>
        internal const string Hint = "aim";
        internal const int AimOn = 1, AimDanger = 2;

        /// <summary>This player is aiming.</summary>
        internal static bool On { get; private set; }

        private static EntityPlayerLocal player;
        /// <summary>The radio it was started from, as the window's requests name it (mode, x, y, z).</summary>
        private static int[] radio;
        private static float until, openBy, quietUntil, readyAt;
        /// <summary>The input was the player's at least once since the start (the radio's own window is gone).</summary>
        private static bool opened;
        /// <summary>The button was seen up since its last press (a button held from before the start is no click).</summary>
        private static bool primaryUp, secondaryUp;
        /// <summary>One aiming each: an answer to an earlier one is dropped.</summary>
        private static int session;

        // the server's word on a column (radio.mil.drone.look)
        private static bool lookAsking, lookHas, lookOk;
        private static int lookX, lookZ;
        private static float lookAt;
        private static string lookText = "";

        // the confirm
        private static bool asking;
        private static float askedAt, noteUntil;
        private static string note = "";
        private static bool noteDanger;
        /// <summary>The column the note is about.</summary>
        private static int noteX, noteZ;

        // ---- what the hint shows (XUiC_ScDroneAim) ----
        internal static string Title { get; private set; } = "";
        internal static string Note { get; private set; } = "";
        internal static string Keys { get; private set; } = "";
        /// <summary>The note is a question (amber), not a refusal (red).</summary>
        internal static bool NoteIsWarning { get; private set; }
        /// <summary>Moves whenever anything above, or On, changed.</summary>
        internal static int Version { get; private set; }

        private static string L(string key) { return Localization.Get(key); }

        /// <summary>Every world start and end (ModApi): no aiming, no ring, and the buttons back at once.</summary>
        public static void Reset()
        {
            try { End("the world ended", null); }
            catch (Exception e) { ScLog.Once("drone-aim-reset", e); }
            Unmute(true);
            player = null;
            radio = null;
            ScDroneRing.Reset();
        }

        /// <summary>The radio's button, answered yes: this player aims now. radioInts: the radio it was called from (mode, x, y, z).</summary>
        internal static void Start(EntityPlayerLocal p, int[] radioInts)
        {
            if (GameManager.IsDedicatedServer || p == null || p.IsDead() || p.playerInput == null || radioInts == null || radioInts.Length < 4) return;
            if (On) End("started again", null);
            float now = Time.unscaledTime;
            session++;
            player = p;
            radio = radioInts;
            until = now + AimSeconds;
            openBy = now + OpenSeconds;
            quietUntil = readyAt = now;
            opened = primaryUp = secondaryUp = false;
            lookAsking = lookHas = asking = noteDanger = false;
            lookAt = -100f;
            note = "";
            noteUntil = 0f;
            if (p.AimingGun) p.AimingGun = false;             // as vanilla's blocks do when one is used: the aim button is about to go (the review's L1)
            Mute(p.playerInput);
            On = true;
            Publish(L("scMilAimNone"), "", false);
            ScLog.Out("drone aim: started (" + (radio[0] == ScActionsRadio.ModeHandheld ? "handheld radio" : "the land claim's radio at " + radio[1] + ", " + radio[2] + ", " + radio[3]) + "; "
                      + muted.Count + " input actions held back)");
        }

        /// <summary>Every frame (ModApi's GameUpdate); two tests while nobody aims.</summary>
        internal static void FrameTick()
        {
            if (!On)
            {
                if (muted.Count == 0) return;
                try { Unmute(false); }
                catch (Exception e)
                {
                    ScLog.Once("drone-aim-buttons", e);
                    Unmute(true);
                }
                return;
            }
            try { Step(); }
            catch (Exception e)
            {
                ScLog.Once("drone-aim", e);
                End("an error", "scMilAimCanceled");
            }
        }

        private static void Step()
        {
            EntityPlayerLocal p = ScCommunity.LocalPlayer;
            if (p == null || !ReferenceEquals(p, player)) { End("no player", null); return; }
            if (p.IsDead()) { End("the player died", null); return; }
            if (p.emodel != null && p.emodel.IsRagdollActive) { End("knocked down", "scMilAimCanceled"); return; }
            if (p.AttachedToEntity != null) { End("in a vehicle", "scMilAimCanceled"); return; }
            float now = Time.unscaledTime;
            GUIWindowManager wm = p.PlayerUI != null ? p.PlayerUI.windowManager : null;
            if (!ScAreaKeys.InputFree(p, wm, ScRadio.WindowGroup))
            {
                if (opened || now > openBy) End("a window opened", "scMilAimCanceled");      // (the radio's own may need a frame to go)
                return;
            }
            if (!opened)
            {
                opened = true;
                readyAt = now + ReadySeconds;
            }
            if (UnityEngine.Input.GetKeyDown(KeyCode.Escape)) { End("Esc", "scMilAimCanceled"); return; }
            if (now >= until) { End("the time ran out", "scMilAimCanceled"); return; }

            bool confirm = Pressed(p.playerInput.Primary, ref primaryUp), cancel = Pressed(p.playerInput.Secondary, ref secondaryUp);
            if (!Application.isFocused) quietUntil = now + FocusSeconds;                    // the click that brings the game to the front is no order
            if (now < quietUntil) confirm = cancel = false;
            if (now < readyAt) confirm = false;
            if (cancel) { End("canceled", "scMilAimCanceled"); return; }

            World w = ScCommunity.World;
            Vector3 spot;
            int x = 0, z = 0, top = 0;
            bool has = LookAt(p, out spot);
            if (has)
            {
                x = Mathf.FloorToInt(spot.x);
                z = Mathf.FloorToInt(spot.z);
                has = ScMilDrone.BoxLoaded(w, x, z) && ScMilDrone.TopOf(w, x, z, out top);
            }
            if (!has)
            {
                ScDroneRing.Hide();
                Publish(L("scMilAimNone"), now < noteUntil ? note : "", noteDanger);
                return;
            }
            if (confirm) Confirm(p, x, z, now);
            if (!On) return;                                                               // accepted, or refused for good, in place

            string why;
            string no = ScMilDrone.ReachWhyNot(p, x, z, out why);
            if (no == null) no = Known(x, z, now);
            float dx = x + 0.5f - p.position.x, dz = z + 0.5f - p.position.z, away = Mathf.Sqrt(dx * dx + dz * dz), above = top + 1f - spot.y;
            ScDroneRing.Show(w, x, z, top, ScConfig.MilitaryDroneRadiusFull, Math.Max(1, ScConfig.MilitaryDroneRadiusEntities), away, no == null);
            string line = "";
            bool warning = false;
            // the view moved on from a refused spot to one that is allowed: its refusal goes at once
            if (no == null && !noteDanger && (Math.Abs(noteX - x) > 2 || Math.Abs(noteZ - z) > 2)) noteUntil = 0f;
            if (now < noteUntil) { line = note; warning = noteDanger; }
            else if (no != null) line = no;
            else if (above >= RoofMeters && !w.IsWater(x, top, z))
            {
                line = string.Format(L("scMilAimRoof"), Mathf.RoundToInt(above));
                warning = true;
            }
            Publish(string.Format(L("scMilAimTitle"), away.ToString("0", CultureInfo.InvariantCulture)), line, warning);
        }

        // ------------------------------------------------------------------ the look ----

        /// <summary>
        /// Where this player looks (world position; false: the sky): the point of the block, terrain or water the view meets, or the
        /// feet of the creature it meets. Also sc mil drone's (check and strike with no column). It looks a little past the
        /// strike's range, so a spot just out of it is told as such.
        /// </summary>
        internal static bool LookAt(EntityPlayerLocal p, out Vector3 spot)
        {
            spot = Vector3.zero;
            World w = ScCommunity.World;
            if (w == null || p == null || p.playerCamera == null) return false;
            Ray ray = p.GetLookRay();
            Vector3 dir = ray.direction.normalized;
            Vector3 from = ray.origin + dir * 0.1f;
            float far = Mathf.Min(Math.Max(1, ScConfig.MilitaryDroneRange) * 1.25f + 50f, 1000f);
            for (int i = 0; i < 4 && far > 0f; i++)
            {
                if (!Voxel.Raycast(w, new Ray(from, dir), far, LookMask, LookHits, 0f)) return false;
                WorldRayHitInfo hit = Voxel.voxelRayHitInfo;
                Vector3 at = hit.hit.pos;
                if (hit.tag == null || !hit.tag.StartsWith("E_", StringComparison.Ordinal))
                {
                    spot = at + dir * 0.05f;                       // into the block, not on the face between two columns
                    return true;
                }
                Transform t = GameUtils.GetHitRootTransform(hit.tag, hit.transform);
                Entity e = t != null ? t.GetComponentInParent<Entity>() : null;
                if (e == null || !ReferenceEquals(e, p))
                {
                    spot = e != null ? e.position : at;
                    return true;
                }
                far -= Vector3.Distance(from, at) + 0.3f;          // the player's own body: on from behind it
                from = at + dir * 0.3f;
            }
            return false;
        }

        /// <summary>The server's word on this column as far as this machine has it: the refusal, or null (allowed, or not known yet). Asks when due.</summary>
        private static string Known(int x, int z, float now)
        {
            bool host = ScCommunity.IsHost, same = lookHas && lookX == x && lookZ == z;
            if (lookAsking && now - lookAt > AnswerSeconds) lookAsking = false;            // no answer came: ask again
            if (!lookAsking && now - lookAt >= (host ? (same ? HostAgainSeconds : 0f) : same ? ClientAgainSeconds : ClientAskSeconds))
            {
                int mine = session;
                lookAsking = true;
                lookAt = now;
                ScActions.Request(ScActionsMilitary.OpDroneLook, r =>
                {
                    if (!On || mine != session) return;
                    lookAsking = false;
                    lookHas = true;
                    lookX = x;
                    lookZ = z;
                    lookOk = r.Ok;
                    lookText = r.Ok ? "" : r.Text;
                }, radio[0], radio[1], radio[2], radio[3], x, z);
            }
            return lookHas && !lookOk && Math.Abs(lookX - x) <= 2 && Math.Abs(lookZ - z) <= 2 ? lookText : null;
        }

        // ------------------------------------------------------------------ the confirm ----

        /// <summary>The click on a column: the strike's request. The answer ends the mode or keeps it on (the class summary).</summary>
        private static void Confirm(EntityPlayerLocal p, int x, int z, float now)
        {
            if (asking && now - askedAt < AnswerSeconds) return;                           // one at a time
            if (radio[0] == ScActionsRadio.ModeHandheld && !ScHandheld.Carries(p))         // the bag is this machine's own: the server cannot look into it
            {
                End("no handheld radio", "scMilAimNoHandheld");
                return;
            }
            int mine = session;
            asking = true;
            askedAt = now;
            ScActions.Request(ScActionsMilitary.OpDrone, r =>
            {
                if (!On || mine != session) return;
                asking = false;
                if (r.Ok) { End("the strike is called", null); return; }                    // the server tells the rest
                int stay = r.HintInt(Hint);
                if (!string.IsNullOrEmpty(r.Sound)) player.PlayOneShot(r.Sound, true);
                if (stay == 0)
                {
                    ScCommunity.Tell(player, r.Text, "");
                    End("refused: " + r.Text, null);
                    return;
                }
                float t = Time.unscaledTime;
                note = r.Text;
                noteDanger = stay == AimDanger;
                noteX = x;
                noteZ = z;
                noteUntil = t + (noteDanger ? ScMilDrone.DangerSeconds : NoteSeconds);
                if (noteDanger)
                {
                    until = Mathf.Max(until, t + ScMilDrone.DangerSeconds + 1f);           // time for the second click
                    readyAt = t + ReadySeconds;                                            // and time to see the question
                }
            }, radio[0], radio[1], radio[2], radio[3], x, z);
        }

        /// <summary>
        /// The mode is over: the ring and the hint go, the buttons come back once they are up (FrameTick). why: for the log.
        /// tellKey: what the player is told (null: nothing) - not while a confirm still waits for its answer, which may be a yes.
        /// </summary>
        private static void End(string why, string tellKey)
        {
            if (!On) return;
            On = false;
            session++;
            upFrames = 0;
            ScDroneRing.Hide();
            Publish("", "", false);
            ScLog.Out("drone aim: over - " + why + (asking ? " (a confirm still waits for the server's answer)" : ""));
            if (tellKey != null && !asking && player != null) ScCommunity.TellKey(player, tellKey, "");
            asking = false;
        }

        private static void Publish(string title, string line, bool warning)
        {
            string keys = "";
            if (On && player != null && player.playerInput != null)
                keys = string.Format(L("scMilAimKeys"), player.playerInput.Primary.GetBindingXuiMarkupString(), player.playerInput.Secondary.GetBindingXuiMarkupString());
            line = line ?? "";
            if (Title == title && Note == line && Keys == keys && NoteIsWarning == warning) return;
            Title = title;
            Note = line;
            Keys = keys;
            NoteIsWarning = warning;
            Version++;
        }

        // ------------------------------------------------------------------ the buttons ----

        /// <summary>The input actions switched off, and whether each was on before.</summary>
        private static readonly List<KeyValuePair<PlayerAction, bool>> muted = new List<KeyValuePair<PlayerAction, bool>>();
        private static int upFrames;

        /// <summary>One of this action's bindings is down now, as InControl judges it, whether the action is on or off.</summary>
        private static bool Held(PlayerAction a)
        {
            if (a == null) return false;
            InputDevice device = InputManager.ActiveDevice;
            float least = Mathf.Max(a.StateThreshold, 0.01f);
            var all = a.UnfilteredBindings;
            for (int i = 0; i < all.Count; i++) if (Mathf.Abs(all[i].GetValue(device)) > least) return true;
            return false;
        }

        /// <summary>A new press this frame; up: the button was seen up since the last one.</summary>
        private static bool Pressed(PlayerAction a, ref bool up)
        {
            bool held = Held(a), press = held && up;
            up = !held;
            return press;
        }

        /// <summary>Primary and Secondary off, and every action that shares a button with them (the class summary).</summary>
        private static void Mute(PlayerActionsLocal input)
        {
            if (muted.Count > 0) return;                      // aiming again before the last one's buttons came back
            Off(input.Primary);
            Off(input.Secondary);
            foreach (PlayerAction a in input.Actions) if (Shares(a, input.Primary) || Shares(a, input.Secondary)) Off(a);
            PlayerInputManager pim = PlatformManager.NativePlatform != null ? PlatformManager.NativePlatform.Input : null;
            if (pim == null || pim.ActionSets == null) return;
            foreach (PlayerActionsBase set in pim.ActionSets)
            {
                // the game's other sets stay as they are: the windows need their clicks, a vehicle its own
                if (set == null || ReferenceEquals(set, input) || set.GetType().Assembly == typeof(PlayerActionsBase).Assembly) continue;
                foreach (PlayerAction a in set.Actions) if (Shares(a, input.Primary) || Shares(a, input.Secondary)) Off(a);
            }
        }

        private static bool Shares(PlayerAction a, PlayerAction with)
        {
            if (a == null || with == null) return false;
            var mine = a.UnfilteredBindings;
            var theirs = with.UnfilteredBindings;
            for (int i = 0; i < mine.Count; i++)
                for (int k = 0; k < theirs.Count; k++)
                    if (mine[i].Equals(theirs[k])) return true;
            return false;
        }

        private static void Off(PlayerAction a)
        {
            for (int i = 0; i < muted.Count; i++) if (ReferenceEquals(muted[i].Key, a)) return;
            muted.Add(new KeyValuePair<PlayerAction, bool>(a, a.Enabled));
            a.Enabled = false;
        }

        /// <summary>
        /// The actions back as they were, their state cleared: at once (now), or when all of them have been up for two frames in a row -
        /// a press or a release under way when the mode ended is never theirs.
        /// </summary>
        private static void Unmute(bool now)
        {
            if (muted.Count == 0) return;
            if (!now)
            {
                for (int i = 0; i < muted.Count; i++) if (Held(muted[i].Key)) { upFrames = 0; return; }
                if (++upFrames < 2) return;
            }
            for (int i = 0; i < muted.Count; i++)
            {
                try
                {
                    muted[i].Key.ClearInputState();
                    muted[i].Key.Enabled = muted[i].Value;
                }
                catch (Exception e)
                {
                    ScLog.Once("drone-aim-unmute", e);
                }
            }
            muted.Clear();
            upFrames = 0;
        }
    }
}
