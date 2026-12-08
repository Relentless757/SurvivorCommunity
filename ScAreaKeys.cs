using System;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round AE1 (BASE_AREAS_PLAN section 3, the user's layout K2): the area editor's keys mode, free of what the box is for (a
    /// facility's area today; the roam and safe areas of rounds RA1 and SA1 later): the editor in charge feeds it a box, a title
    /// and its lines (Publish), polls it every frame (Poll) and applies what it answers; the keys panel (XUiC_ScAreaKeys) reads
    /// what was published. No facility lookups here.
    ///  - Keypad 8 / 2 / 4 / 6: the side of the box ahead of / behind / left of / right of the player moves OUT one block; Keypad
    ///    9 the top up, Keypad 3 the bottom down; Right Ctrl + the same key moves that side IN. "Ahead" is the compass side
    ///    nearest the camera's yaw (Compass): North +Z (yaw 0), East +X (90), South -Z (180), West -X (270); exactly 45, 135, 225
    ///    and 315 go clockwise (45 is East). Raw Input reads (Unity's legacy input), never Shift: with NumLock on, Windows turns
    ///    Shift+Keypad into the arrow keys and the keypad key never arrives.
    ///  - Holding a key repeats (KeyRepeat): the first repeat RepeatDelay (0.4 s) after the press, then every RepeatEvery
    ///    (0.125 s: 8 a second), at most one a frame. Right Ctrl and the mapping are read again at every repeat.
    ///  - Keypad 5 asks for the editor window (Menu); with the window open and on top, Keypad 5 asks to go back (Back). Esc closes
    ///    the window the game's way.
    ///  - The keys act only while the input is free (InputFree): the player alive, the editor's window closed, no modal window
    ///    (chat, the pause menu, any dialog), no cursor window, no text input focused (chat, the console, a uGUI field), the
    ///    window manager not locked, the game not paused.
    ///  - NumLock off: Windows reports the keypad as the arrows, Home, End, PageUp, PageDown and Clear (Keypad 5), so the keypad
    ///    keys never arrive. Clear has no other key on most keyboards: pressing it shows a "NumLock is off" hint for a while
    ///    (NumLockHint). The arrows are not read: they are the real arrow keys too.
    /// </summary>
    public static class ScAreaKeys
    {
        public const float RepeatDelay = 0.4f;
        public const float RepeatEvery = 0.125f;
        public const float NumLockHintSeconds = 8f;
        /// <summary>
        /// A draft in keys mode ends only when its player is more than this many meters (blocks) outside the zone's rectangle.
        /// </summary>
        public const int LeaveMeters = 16;

        public const int ActNone = 0, ActPush = 1, ActMenu = 2, ActBack = 3;
        public const int Ahead = 8, Behind = 2, Left = 4, Right = 6, Top = 9, Bottom = 3, Menu = 5;

        /// <summary>The keys that move a side, in the order a new press is looked for.</summary>
        internal static readonly int[] PushKeys = { Ahead, Behind, Left, Right, Top, Bottom };

        // compass points (Compass): 0 North, 1 East, 2 South, 3 West - clockwise, as the yaw turns
        public const int CompassNorth = 0, CompassEast = 1, CompassSouth = 2, CompassWest = 3;

        // ------------------------------------------------------------------ the mapping (pure) ----

        /// <summary>
        /// The compass point nearest yaw (degrees: 0 North +Z, 90 East +X, any value, wrapped): 0 North, 1 East, 2 South, 3 West.
        /// Each owns [-45, 45) around itself, so the boundaries go clockwise: 45 is East, 135 South, 225 West, 315 (-45) North.
        /// </summary>
        public static int Compass(float yaw)
        {
            if (float.IsNaN(yaw) || float.IsInfinity(yaw)) return CompassNorth;
            double y = yaw % 360.0;
            if (y < 0) y += 360.0;
            int c = (int)Math.Floor((y + 45.0) / 90.0);
            return c & 3;
        }

        /// <summary>A compass point's box side (ScFacilityArea's side numbers: North 0, South 1, East 2, West 3).</summary>
        public static int SideOfCompass(int c)
        {
            switch (c & 3)
            {
                case CompassNorth: return ScFacilityArea.North;
                case CompassEast: return ScFacilityArea.East;
                case CompassSouth: return ScFacilityArea.South;
                default: return ScFacilityArea.West;
            }
        }

        /// <summary>
        /// The side a key moves for a player looking along yaw: 8 the side ahead, 2 behind, 4 to the left, 6 to the right, 9 the
        /// top (Up), 3 the bottom (Down); -1 for any other key.
        /// </summary>
        public static int SideForKey(int digit, float yaw)
        {
            int c = Compass(yaw);
            switch (digit)
            {
                case Ahead: return SideOfCompass(c);
                case Behind: return SideOfCompass(c + 2);
                case Left: return SideOfCompass(c + 3);
                case Right: return SideOfCompass(c + 1);
                case Top: return ScFacilityArea.Up;
                case Bottom: return ScFacilityArea.Down;
            }
            return -1;
        }

        /// <summary>A key's push: out one block (+1), or in one block (-1) with Right Ctrl held.</summary>
        public static int Delta(bool rightCtrl)
        {
            return rightCtrl ? -1 : 1;
        }

        /// <summary>
        /// The keys mode's leave rule: the block position (x, z) is more than meters outside the inclusive rectangle xMin..xMax,
        /// zMin..zMax (straight-line distance to its nearest edge or corner, in blocks). Inside or on it: false. Either axis alone
        /// past meters answers before any square is taken (no overflow at any int).
        /// </summary>
        public static bool FarOutside(int x, int z, int xMin, int xMax, int zMin, int zMax, int meters)
        {
            long dx = x < xMin ? xMin - (long)x : x > xMax ? (long)x - xMax : 0;
            long dz = z < zMin ? zMin - (long)z : z > zMax ? (long)z - zMax : 0;
            if (dx > meters || dz > meters) return true;
            return dx * dx + dz * dz > (long)meters * meters;
        }

        /// <summary>
        /// The repeat of a held key (pure: time comes in). Step looks for a new press among keys (a new press takes over), then
        /// repeats the key held: the first repeat delay after the press, then one every 'every', never two in one call (a slow
        /// frame does not burst). Letting go stops it; Clear forgets it (a window opened, the draft ended).
        /// </summary>
        public sealed class KeyRepeat
        {
            private readonly float delay, every;
            private int key;
            private float next;

            public KeyRepeat(float delay, float every)
            {
                this.delay = delay;
                this.every = every;
            }

            /// <summary>The key held and repeating (0: none).</summary>
            public int Key { get { return key; } }

            public void Clear() { key = 0; }

            /// <summary>The key that fires now (0: none); fresh: it is a new press, not a repeat.</summary>
            public int Step(int[] keys, Func<int, bool> pressed, Func<int, bool> held, float now, out bool fresh)
            {
                fresh = false;
                for (int i = 0; i < keys.Length; i++)
                {
                    if (!pressed(keys[i])) continue;
                    key = keys[i];
                    next = now + delay;
                    fresh = true;
                    return key;
                }
                if (key == 0) return 0;
                if (!held(key)) { key = 0; return 0; }
                if (now < next) return 0;
                next += every;
                if (next <= now) next = now + every;
                return key;
            }
        }

        // ------------------------------------------------------------------ the game side ----

        private static readonly KeyRepeat repeat = new KeyRepeat(RepeatDelay, RepeatEvery);
        private static int toggledFrame = -1;
        private static float numLockHintUntil = -1f;
        private static readonly Func<int, bool> keyDown = d => Input.GetKeyDown(KeyOf(d));
        private static readonly Func<int, bool> keyHeld = d => Input.GetKey(KeyOf(d));

        /// <summary>Keypad 0-9's KeyCode.</summary>
        public static KeyCode KeyOf(int digit) { return KeyCode.Keypad0 + digit; }

        /// <summary>
        /// The last push came from a new press (not a repeat): a refused one is worth a sound, a refused repeat is not.
        /// </summary>
        internal static bool Fresh { get; private set; }

        /// <summary>Clear (Keypad 5 with NumLock off) was pressed a moment ago: the panel says NumLock is off.</summary>
        internal static bool NumLockHint { get { return numLockHintUntil > 0f && Time.unscaledTime < numLockHintUntil; } }

        /// <summary>Forgets the key held and the hint (the draft ended).</summary>
        internal static void Stop()
        {
            repeat.Clear();
            numLockHintUntil = -1f;
        }

        /// <summary>
        /// The keys are this player's now (the editor's window is not open): alive; no modal window (chat, the pause menu, every
        /// dialog), no cursor window, no text input with focus (chat, the console, an input field), the window manager not locked,
        /// the game not paused - vanilla 3.4's GUIWindowManager checks (IsModalWindowOpen, IsCursorWindowOpen, IsInputActive,
        /// IsInputLocked), PlayerMoveController's own movement gate plus the text and pause ones.
        /// </summary>
        internal static bool InputFree(EntityPlayerLocal p, GUIWindowManager wm, string windowGroup)
        {
            if (p == null || p.IsDead() || wm == null) return false;
            if (wm.IsWindowOpen(windowGroup)) return false;
            if (wm.IsModalWindowOpen() || wm.IsCursorWindowOpen() || wm.IsInputActive() || wm.IsInputLocked) return false;
            GameManager gm = GameManager.Instance;
            return gm == null || !gm.IsPaused();
        }

        /// <summary>
        /// The camera's yaw in degrees (0 North +Z, 90 East +X): its forward flattened; the body's yaw when the camera looks
        /// straight up or down, or there is none.
        /// </summary>
        internal static float ViewYaw(EntityPlayerLocal p)
        {
            if (p == null) return 0f;
            try
            {
                if (p.playerCamera != null)
                {
                    Vector3 f = p.GetLookVector();
                    if (f.x * f.x + f.z * f.z > 1e-4f) return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
                }
            }
            catch (Exception e)
            {
                ScLog.Once("area-keys-yaw", e);
            }
            return p.rotation.y;
        }

        /// <summary>
        /// One frame of keys mode for p, whose editor window group is windowGroup: ActPush with the side and delta (1 out, -1 in),
        /// ActMenu (Keypad 5: open the window), ActBack (Keypad 5 with the window open and on top: back to keys mode), or ActNone.
        /// </summary>
        internal static int Poll(EntityPlayerLocal p, string windowGroup, out int side, out int delta)
        {
            side = -1;
            delta = 0;
            GUIWindowManager wm = p != null && p.PlayerUI != null ? p.PlayerUI.windowManager : null;
            if (wm == null) { repeat.Clear(); return ActNone; }
            int frame = Time.frameCount;
            if (wm.IsWindowOpen(windowGroup))
            {
                repeat.Clear();
                if (frame == toggledFrame || !Input.GetKeyDown(KeyOf(Menu))) return ActNone;
                GUIWindow top = wm.GetModalWindow();
                if (top == null || top.Id != windowGroup || wm.IsInputActive() || wm.IsInputLocked) return ActNone;
                toggledFrame = frame;
                return ActBack;
            }
            if (!InputFree(p, wm, windowGroup)) { repeat.Clear(); return ActNone; }
            if (Input.GetKeyDown(KeyCode.Clear)) numLockHintUntil = Time.unscaledTime + NumLockHintSeconds;
            if (frame != toggledFrame && Input.GetKeyDown(KeyOf(Menu)))
            {
                repeat.Clear();
                toggledFrame = frame;
                return ActMenu;
            }
            bool fresh;
            int digit = repeat.Step(PushKeys, keyDown, keyHeld, Time.unscaledTime, out fresh);
            if (digit == 0) return ActNone;
            if (fresh) numLockHintUntil = -1f;          // the keypad works: NumLock is on now
            Fresh = fresh;
            side = SideForKey(digit, ViewYaw(p));
            delta = Delta(Input.GetKey(KeyCode.RightControl));
            return ActPush;
        }

        // ------------------------------------------------------------------ what the panel shows ----

        /// <summary>
        /// A draft is in keys mode (or its window is open): the panel's question, with the window's own check on top.
        /// </summary>
        internal static bool Active { get; private set; }
        internal static string Title { get; private set; } = "";
        internal static FacBox Box { get; private set; }
        internal static int LastSide { get; private set; } = -1;
        internal static string State { get; private set; } = "";
        internal static string Preview { get; private set; } = "";
        internal static string Warn { get; private set; } = "";
        /// <summary>The window group the keys belong to while Active (the panel hides while it is open).</summary>
        internal static string WindowGroup { get; private set; } = "";
        /// <summary>Moves whenever anything above changed.</summary>
        internal static int Version { get; private set; }

        /// <summary>
        /// The editor in charge says what the panel shows (any null is ""); Version moves when anything changed.
        /// </summary>
        internal static void Publish(string windowGroup, string title, FacBox box, int lastSide, string state, string preview, string warn)
        {
            windowGroup = windowGroup ?? "";
            title = title ?? "";
            state = state ?? "";
            preview = preview ?? "";
            warn = warn ?? "";
            if (Active && WindowGroup == windowGroup && Title == title && Box.Equals(box) && LastSide == lastSide && State == state
                && Preview == preview && Warn == warn) return;
            Active = true;
            WindowGroup = windowGroup;
            Title = title;
            Box = box;
            LastSide = lastSide;
            State = state;
            Preview = preview;
            Warn = warn;
            Version++;
        }

        /// <summary>No draft: the panel hides, the key held is forgotten.</summary>
        internal static void Unpublish()
        {
            Stop();
            if (!Active) return;
            Active = false;
            Version++;
        }
    }
}
