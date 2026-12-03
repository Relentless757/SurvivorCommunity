using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round BX1 (decisions 92-96): a facility's area - an inclusive box of block cells, min to max on each axis. A piece is in it
    /// when its parent cell is (FacPiece.Pos). Around(anchor, R, V) holds exactly the cells today's square test holds
    /// (max(|dx|, |dz|) &lt;= R and |dy| &lt;= V), so a facility with no saved box behaves as before. North is +Z, east is +X.
    /// </summary>
    public struct FacBox : IEquatable<FacBox>
    {
        public int X1, Y1, Z1, X2, Y2, Z2;

        /// <summary>Any two corners: min and max are sorted out per axis.</summary>
        public FacBox(int x1, int y1, int z1, int x2, int y2, int z2)
        {
            X1 = Math.Min(x1, x2); X2 = Math.Max(x1, x2);
            Y1 = Math.Min(y1, y2); Y2 = Math.Max(y1, y2);
            Z1 = Math.Min(z1, z2); Z2 = Math.Max(z1, z2);
        }

        /// <summary>Today's square: r sideways each way and v up or down of c (each at least 0).</summary>
        public static FacBox Around(Vector3i c, int r, int v)
        {
            r = Math.Max(0, r);
            v = Math.Max(0, v);
            return new FacBox(c.x - r, c.y - v, c.z - r, c.x + r, c.y + v, c.z + r);
        }

        public bool Contains(Vector3i p) { return Contains(p.x, p.y, p.z); }

        public bool Contains(int x, int y, int z) { return x >= X1 && x <= X2 && y >= Y1 && y <= Y2 && z >= Z1 && z <= Z2; }

        /// <summary>Grown by side cells sideways (X and Z, both ways) and vert up and down (each at least 0).</summary>
        public FacBox Expand(int side, int vert)
        {
            side = Math.Max(0, side);
            vert = Math.Max(0, vert);
            return new FacBox(X1 - side, Y1 - vert, Z1 - side, X2 + side, Y2 + vert, Z2 + side);
        }

        public bool Overlaps(FacBox o) { return X1 <= o.X2 && o.X1 <= X2 && Y1 <= o.Y2 && o.Y1 <= Y2 && Z1 <= o.Z2 && o.Z1 <= Z2; }

        public int SizeX { get { return X2 - X1 + 1; } }
        public int SizeY { get { return Y2 - Y1 + 1; } }
        public int SizeZ { get { return Z2 - Z1 + 1; } }
        public long Volume { get { return (long)SizeX * SizeY * SizeZ; } }
        public Vector3i Min { get { return new Vector3i(X1, Y1, Z1); } }
        public Vector3i Max { get { return new Vector3i(X2, Y2, Z2); } }

        /// <summary>x1,y1,z1,x2,y2,z2 (the save's and faclv='s form).</summary>
        public string Text()
        {
            var ci = CultureInfo.InvariantCulture;
            return X1.ToString(ci) + "," + Y1.ToString(ci) + "," + Z1.ToString(ci) + "," + X2.ToString(ci) + "," + Y2.ToString(ci) + "," + Z2.ToString(ci);
        }

        /// <summary>Six whole numbers split by ',' (Text's form; the corners in any order).</summary>
        public static bool TryParse(string s, out FacBox b)
        {
            b = default(FacBox);
            string[] p = (s ?? "").Split(',');
            if (p.Length != 6) return false;
            var v = new int[6];
            for (int i = 0; i < 6; i++)
                if (!int.TryParse(p[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v[i])) return false;
            b = new FacBox(v[0], v[1], v[2], v[3], v[4], v[5]);
            return true;
        }

        public bool Equals(FacBox o) { return X1 == o.X1 && Y1 == o.Y1 && Z1 == o.Z1 && X2 == o.X2 && Y2 == o.Y2 && Z2 == o.Z2; }
        public override bool Equals(object o) { return o is FacBox && Equals((FacBox)o); }
        public override int GetHashCode() { return ((X1 * 397) ^ (Z1 * 31) ^ Y1) * 7 + ((X2 * 13) ^ (Z2 * 17) ^ Y2); }
        public override string ToString() { return Text(); }
    }

    /// <summary>
    /// Round BX1: one facility's saved area (Community.FacBoxes, facbox=). Custom: a box the players set (else the default square
    /// around the best anchor applies, and Box means nothing). Edits counts every save and reset, and survives a reset, so an editor
    /// opened before someone else's change is refused even when the box came back to what it was.
    /// </summary>
    public sealed class FacArea
    {
        public FacBox Box;
        public bool Custom;
        public int Edits;
        /// <summary>
        /// Review fix 3, a client only: its own Reset just went through and Box holds the default square the server answered with,
        /// until the next facbox= replaces the entry (Parse makes new ones). Never written (Write: '-').
        /// </summary>
        public bool ResetHint;
    }

    /// <summary>
    /// Round BX1 (decisions 92-96; research/facilities BOUNDS_BOX research sections A, B, E): the facility areas. The scan is
    /// unchanged; only the working-out reads the box (ScFacilityKinds.Pick's box overload, Derive). One box per bounded facility
    /// (Infirmary, Kitchen, Lounge, Gym, Range) per community, world-fixed once saved; none saved = today's square around the best
    /// anchor. Saved by the op facility.area (Owner access, an edit counter against stale saves; preview works the draft out
    /// without saving), cleared with the home (ScFacilityKinds.ForgetHome), sent to clients both as facbox= (the saved boxes and
    /// their counters) and as the effective box in faclv='s field 7.
    /// </summary>
    public static class ScFacilityArea
    {
        public const string Op = "facility.area";
        public const string SaveKey = "facbox";
        public const int ModeSave = 0, ModeReset = 1, ModePreview = 2;
        /// <summary>The editor's sides: North (+Z), South (-Z), East (+X), West (-X), Up (+Y), Down (-Y).</summary>
        public const int North = 0, South = 1, East = 2, West = 3, Up = 4, Down = 5, Sides = 6;
        public const int WorldMinY = 0, WorldMaxY = 255;

        /// <summary>A facility the editor serves: a bounded one (the Latrine and Recreation are not; Recreation uses the Lounge's).</summary>
        public static bool Boxed(FacDef d) { return d != null && d.Bounded; }

        /// <summary>The box the players saved for d in c (Boxed only); false with none.</summary>
        public static bool TryCustom(Community c, FacDef d, out FacBox box)
        {
            box = default(FacBox);
            FacArea a;
            if (c == null || c.FacBoxes == null || !Boxed(d) || !c.FacBoxes.TryGetValue(d.Id, out a) || a == null || !a.Custom) return false;
            box = a.Box;
            return true;
        }

        /// <summary>The edit counter of a facility's area in c (0 when never edited).</summary>
        public static int Edits(Community c, string id)
        {
            FacArea a;
            return c != null && c.FacBoxes != null && id != null && c.FacBoxes.TryGetValue(id, out a) && a != null ? a.Edits : 0;
        }

        /// <summary>The first anchor kind of a facility (its seat, stove, cabinet, gear or target), 0 with none.</summary>
        public static byte AnchorKind(FacDef d)
        {
            if (d == null) return 0;
            foreach (byte k in d.KindIdx)
            {
                FacKind fk = ScFacilityKinds.Kind(k);
                if (fk != null && fk.Anchor) return k;
            }
            return 0;
        }

        // ------------------------------------------------------------------ limits (pure) ----

        private static int Clamp(int v, int lo, int hi) { return hi < lo ? lo : v < lo ? lo : v > hi ? hi : v; }

        /// <summary>
        /// A box inside the zone's bounding rectangle (inclusive) and the world's height, at most maxSide across each horizontal way
        /// and maxHeight tall (each at least 1). An oversized way is cut around the box's own center (review fix 4: the default
        /// square's anchor is its center, so it stays inside), then slid back inside the zone. Never less than 1 cell each way. Pure.
        /// </summary>
        public static FacBox Limit(FacBox b, int xMin, int xMax, int zMin, int zMax, int maxSide, int maxHeight)
        {
            maxSide = Math.Max(1, maxSide);
            maxHeight = Math.Max(1, maxHeight);
            if (xMax < xMin) xMax = xMin;
            if (zMax < zMin) zMax = zMin;
            int x1 = Clamp(b.X1, xMin, xMax), x2 = Clamp(b.X2, xMin, xMax);
            int z1 = Clamp(b.Z1, zMin, zMax), z2 = Clamp(b.Z2, zMin, zMax);
            int y1 = Clamp(b.Y1, WorldMinY, WorldMaxY), y2 = Clamp(b.Y2, WorldMinY, WorldMaxY);
            Cut(ref x1, ref x2, (b.X1 + b.X2) >> 1, maxSide);
            Cut(ref z1, ref z2, (b.Z1 + b.Z2) >> 1, maxSide);
            Cut(ref y1, ref y2, (b.Y1 + b.Y2) >> 1, maxHeight);
            return new FacBox(x1, y1, z1, x2, y2, z2);
        }

        /// <summary>
        /// One way of Limit: lo..hi (already inside the zone) cut to max cells around center (the box's center before the zone cut),
        /// slid back inside lo..hi when the cut pokes out. A center inside lo..hi stays inside the cut.
        /// </summary>
        private static void Cut(ref int lo, ref int hi, int center, int max)
        {
            if (hi - lo + 1 <= max) return;
            int a = center - max / 2, z = a + max - 1;
            if (z > hi) { z = hi; a = hi - max + 1; }
            if (a < lo) { a = lo; z = lo + max - 1; }
            lo = a;
            hi = z;
        }

        /// <summary>
        /// The editor's -/+: one side moved out (delta &gt; 0) or in (delta &lt; 0) by delta cells; the opposite side stays. It stops
        /// at 1 cell, at maxSide / maxHeight, at the zone's bounding rectangle and at the world's height. Pure.
        /// </summary>
        public static FacBox Push(FacBox b, int side, int delta, int xMin, int xMax, int zMin, int zMax, int maxSide, int maxHeight)
        {
            maxSide = Math.Max(1, maxSide);
            maxHeight = Math.Max(1, maxHeight);
            switch (side)
            {
                case North: b.Z2 = Clamp(b.Z2 + delta, b.Z1, Math.Min(zMax, b.Z1 + maxSide - 1)); break;
                case South: b.Z1 = Clamp(b.Z1 - delta, Math.Max(zMin, b.Z2 - maxSide + 1), b.Z2); break;
                case East: b.X2 = Clamp(b.X2 + delta, b.X1, Math.Min(xMax, b.X1 + maxSide - 1)); break;
                case West: b.X1 = Clamp(b.X1 - delta, Math.Max(xMin, b.X2 - maxSide + 1), b.X2); break;
                case Up: b.Y2 = Clamp(b.Y2 + delta, b.Y1, Math.Min(WorldMaxY, b.Y1 + maxHeight - 1)); break;
                case Down: b.Y1 = Clamp(b.Y1 - delta, Math.Max(WorldMinY, b.Y2 - maxHeight + 1), b.Y2); break;
            }
            return b;
        }

        /// <summary>Limit with the zone of the community in scope (ScZone.Bounds) and the settings' caps. Any machine.</summary>
        public static FacBox LimitToZone(FacBox b)
        {
            int xMin, xMax, zMin, zMax;
            ScZone.Bounds(out xMin, out xMax, out zMin, out zMax);
            return Limit(b, xMin, xMax, zMin, zMax, ScConfig.FacilityAreaMaxSide, ScConfig.FacilityAreaMaxHeight);
        }

        /// <summary>Push with the zone of the community in scope and the settings' caps. Any machine.</summary>
        public static FacBox PushInZone(FacBox b, int side, int delta)
        {
            int xMin, xMax, zMin, zMax;
            ScZone.Bounds(out xMin, out xMax, out zMin, out zMax);
            return Push(b, side, delta, xMin, xMax, zMin, zMax, ScConfig.FacilityAreaMaxSide, ScConfig.FacilityAreaMaxHeight);
        }

        // ------------------------------------------------------------------ changes (server) ----

        private static FacArea Entry(Community c, string id)
        {
            FacArea a;
            if (!c.FacBoxes.TryGetValue(id, out a) || a == null) c.FacBoxes[id] = a = new FacArea();
            return a;
        }

        /// <summary>
        /// Saves box as id's area in c (one more edit) and drops id's worked-out state, so the next Derive works it out afresh with
        /// no "rise, not fall" hold from the old area (decision 92); the other facilities keep theirs (review fix 7). Pure but for
        /// c; the caller saves.
        /// </summary>
        public static void Set(Community c, string id, FacBox box)
        {
            FacArea a = Entry(c, id);
            a.Box = box;
            a.Custom = true;
            a.Edits++;
            Invalidate(c, id);
        }

        /// <summary>Reset: id's area back to the default square (one more edit; the counter stays). The caller saves.</summary>
        public static void Clear(Community c, string id)
        {
            FacArea a = Entry(c, id);
            a.Custom = false;
            a.Box = default(FacBox);
            a.Edits++;
            Invalidate(c, id);
        }

        /// <summary>
        /// ScFacilityKinds.ForgetHome: the old home's areas go. moved (a home before this one, review fix 8): every bounded
        /// facility's counter moves on, the default squares' too, so any editor open over the move is refused (scFacAreaChanged);
        /// the first home ever only drops the areas set by hand (none on a new save), so facbox= stays empty.
        /// </summary>
        internal static void ForgetAll(Community c, bool moved)
        {
            if (c == null || c.FacBoxes == null) return;
            if (moved) foreach (FacDef d in ScFacilityKinds.Defs) if (Boxed(d)) Entry(c, d.Id);
            foreach (FacArea a in c.FacBoxes.Values)
            {
                if (a == null || (!moved && !a.Custom)) continue;
                a.Custom = false;
                a.Box = default(FacBox);
                a.Edits++;
            }
        }

        /// <summary>Review fix 7: only the edited facility's held state goes ("rise, not fall" skipped once for it); the others keep theirs.</summary>
        private static void Invalidate(Community c, string id)
        {
            if (c.FacStates != null) c.FacStates.Remove(id);
            c.FacDirty = true;
        }

        /// <summary>Server, after a save or reset in the community in scope: save, morale, the Kitchen's stoves now (ScKitchen.AfterLevelChange).</summary>
        private static void AfterChange(string id)
        {
            ScRegistry.SaveAtomic();
            ScMorale.Recompute();
            ScKitchen.AfterLevelChange(id);
        }

        // ------------------------------------------------------------------ the op ----

        /// <summary>
        /// facility.area (Owner: anyone unless SharedOwnerOnly). strs: the facility id. ints: mode (0 save, 1 reset, 2 preview), the
        /// draft x1, y1, z1, x2, y2, z2, and the edit counter the editor opened at. The draft is limited (Limit, the zone and the
        /// caps) on the server too. Save and reset refuse a counter that moved (scFacAreaChanged). Preview works the draft out over
        /// the pieces now (Pick's box overload) and changes nothing; its hints: lv (the level the area allows), eff (the level that
        /// would work), anchor (1: an anchor inside), in, out (per-kind counts in the facility's kind order), box, edits.
        /// </summary>
        [ScAction(Op, ScActionAccess.Owner)]
        private static void AreaOp(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            string id = args.Str(0);
            int mode = args.Int(0, -1);
            FacDef d = ScFacilityKinds.Def(id);
            if (!Boxed(d)) { reply.Fail("scFacAreaNoBox"); return; }
            Community c = ScRegistry.Community;
            if (!c.HasHome) { reply.Fail("scNeedHome"); return; }
            var draft = new FacBox(args.Int(1), args.Int(2), args.Int(3), args.Int(4), args.Int(5), args.Int(6));
            draft = LimitToZone(draft);
            int seen = args.Int(7, -1);
            if (mode == ModePreview)
            {
                Preview(reply, c, d, draft);
                reply.Done();
                return;
            }
            if (mode != ModeSave && mode != ModeReset) { reply.Fail("scActionChanged"); return; }
            if (seen != Edits(c, d.Id)) { reply.Fail("scFacAreaChanged"); return; }
            if (mode == ModeReset) Clear(c, d.Id); else Set(c, d.Id, draft);
            AfterChange(d.Id);
            FacState s = ScFacilityKinds.State(d.Id);
            reply.SetHint("edits", Edits(c, d.Id));
            reply.SetHint("box", s.HasSite ? s.Box.Text() : "");
            ScLog.Out("facility area: " + d.Id + (mode == ModeReset ? " back to its default square" : " set to " + Describe(draft)) + " (edit " + Edits(c, d.Id) + ") - the site now allows level " + s.Allowed);
            reply.Done(mode == ModeReset ? "scFacAreaResetDone" : "scFacAreaSaved");     // review fix 10: the key; the asker formats it (DoneText)
        }

        /// <summary>
        /// Review fix 10: a save's or reset's "Saved the Kitchen's area." on the machine that asked, in its own language (the op
        /// sends the key; the facility's name is the asker's too). A refusal: its reason.
        /// </summary>
        public static string DoneText(string id, ScActionReply r)
        {
            if (r == null) return "";
            if (!r.Ok) return r.Text;
            return string.Format(r.Text, ScFacilityKinds.Name(id));
        }

        /// <summary>
        /// Review fix 3, a client after its save or reset went through: the reply's counter and box into its facbox= copy at once,
        /// so an editor opened again before the server's next facbox= arrives starts from the new area and counter (a newer
        /// facbox= replaces it as usual). The host has the real entry already. Returns whether it changed the entry.
        /// </summary>
        public static bool ApplyReply(Community c, string id, int mode, ScActionReply r)
        {
            if (c == null || c.FacBoxes == null || r == null || !r.Ok || !CleanId(id)) return false;
            if (mode != ModeSave && mode != ModeReset) return false;
            int edits = r.HintInt("edits", -1);
            if (edits < 0) return false;
            FacArea a = Entry(c, id);
            if (a.Edits > edits) return false;                 // a newer facbox= came first
            a.Edits = edits;
            FacBox box;
            bool hasBox = FacBox.TryParse(r.HintStr("box"), out box);
            if (mode == ModeSave)
            {
                if (hasBox) { a.Box = box; a.Custom = true; a.ResetHint = false; }
                return true;
            }
            a.Custom = false;                                  // reset: the default square, as the server worked it out (none: no anchor)
            a.Box = hasBox ? box : default(FacBox);
            a.ResetHint = hasBox;
            return true;
        }

        /// <summary>A client right after its own Reset (ApplyReply): the default square the server answered with; false otherwise.</summary>
        public static bool TryResetHint(Community c, FacDef d, out FacBox box)
        {
            box = default(FacBox);
            FacArea a;
            if (c == null || c.FacBoxes == null || d == null || !c.FacBoxes.TryGetValue(d.Id, out a) || a == null || a.Custom || !a.ResetHint) return false;
            box = a.Box;
            return true;
        }

        /// <summary>The draft worked out over the pieces now, into the reply's hints (the op's preview). Changes nothing.</summary>
        internal static FacState Preview(ScActionReply reply, Community c, FacDef d, FacBox draft)
        {
            FacState s = ScFacilityKinds.Pick(d, ScFacilityKinds.PiecesForDerive(c), draft);
            reply.SetHint("lv", s.Allowed);
            reply.SetHint("eff", ScFacilityKinds.EffectiveLevel(ScFacilityKinds.Bought(d.Id), s.Allowed, ScFacilityKinds.Top(d.Id)));
            reply.SetHint("anchor", s.AnchorIn ? 1 : 0);
            reply.SetHint("in", Ints(s.In));
            reply.SetHint("out", Ints(s.Out));
            reply.SetHint("box", draft.Text());
            reply.SetHint("edits", Edits(c, d.Id));
            return s;
        }

        private static string Ints(int[] a)
        {
            var sb = new StringBuilder();
            if (a != null) for (int i = 0; i < a.Length; i++) { if (i > 0) sb.Append(','); sb.Append(a[i].ToString(CultureInfo.InvariantCulture)); }
            return sb.ToString();
        }

        /// <summary>A hint's comma list back to numbers (n of them; missing ones 0).</summary>
        public static int[] ParseInts(string s, int n)
        {
            var o = new int[Math.Max(0, n)];
            string[] p = (s ?? "").Split(',');
            for (int i = 0; i < o.Length && i < p.Length; i++)
            {
                int v;
                if (int.TryParse(p[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) o[i] = Math.Max(0, v);
            }
            return o;
        }

        /// <summary>
        /// The editor's preview line from a preview reply (any machine; localized here): "Would count: level 2. Inside: 3 beds.
        /// Outside: 1 bed." A refusal: its reason. (No anchor inside: the editor's warning line, NoAnchorWarning.)
        /// </summary>
        public static string PreviewText(FacDef d, ScActionReply r)
        {
            if (d == null || r == null) return "";
            if (!r.Ok) return r.Text;
            int nk = d.KindIdx.Length;
            string inText = ScFacilityKinds.CountsText(d.Id, ParseInts(r.HintStr("in"), nk));
            string outText = ScFacilityKinds.CountsText(d.Id, ParseInts(r.HintStr("out"), nk));
            var parts = new List<string>();
            parts.Add(string.Format(Localization.Get("scFacAreaPreview"), r.HintInt("eff", 0)));
            parts.Add(inText.Length > 0 ? string.Format(Localization.Get("scFacAreaPreviewIn"), inText) : Localization.Get("scFacAreaPreviewEmpty"));
            if (outText.Length > 0) parts.Add(string.Format(Localization.Get("scFacAreaPreviewOut"), outText));
            return string.Join(" ", parts.ToArray());
        }

        /// <summary>
        /// "1 seat": the words for one anchor of a facility - its own key scFacAnchorOne_&lt;id&gt; where it has several anchor kinds (the
        /// Gym since round GY2: weight stations, treadmills and bags each anchor it, so "1 piece of gym equipment"), else its anchor
        /// kind's own words (IC1's pill case reads itself). Merged build, review finding 1.
        /// </summary>
        public static string AnchorWords(FacDef d)
        {
            if (d != null)
            {
                string key = "scFacAnchorOne_" + d.Id;
                try { if (Localization.Exists(key)) return Localization.Get(key); } catch { }
            }
            byte k = AnchorKind(d);
            return k != 0 ? ScFacilityKinds.CountText(k, 1) : "?";
        }

        /// <summary>The editor's warning with no anchor inside the draft: "Needs 1 seat inside, or it stays at level 0."</summary>
        public static string NoAnchorWarning(FacDef d)
        {
            return string.Format(Localization.Get("scFacAreaNoAnchor"), AnchorWords(d));
        }

        /// <summary>"Needs 1 seat inside its area." (AnchorWords: the facility's own words, or its anchor kind's).</summary>
        public static string NeedsAnchorText(FacDef d)
        {
            return string.Format(Localization.Get("scFacHudNeedsInside"), AnchorWords(d));
        }

        /// <summary>
        /// The checklist HUD's first row for an area set by hand with no anchor inside (level 0 until one is put there); null
        /// otherwise (the default square always has its anchor).
        /// </summary>
        public static FacCheck? NeedsAnchorRow(FacDef d, FacState s)
        {
            if (d == null || s == null || !s.Custom || s.AnchorIn) return null;
            return new FacCheck(NeedsAnchorText(d), FacCheck.Todo);
        }

        /// <summary>"x1 y1 z1 to x2 y2 z2 (W x D blocks, H tall)" for logs and the console.</summary>
        public static string Describe(FacBox b)
        {
            return b.X1 + " " + b.Y1 + " " + b.Z1 + " to " + b.X2 + " " + b.Y2 + " " + b.Z2 + " (" + b.SizeX + " x " + b.SizeZ + " blocks, " + b.SizeY + " tall)";
        }

        /// <summary>The Facilities tab's About line for an area set by hand (its size; Reset in Edit area brings the square back).</summary>
        public static string AboutText(FacState s)
        {
            return s == null ? "" : string.Format(Localization.Get("scUiFacAreaAbout"), s.Box.SizeX, s.Box.SizeZ, s.Box.SizeY);
        }

        /// <summary>The size in words: "8 by 6 blocks, 4 tall" (east-west by north-south).</summary>
        public static string SizeText(FacBox b)
        {
            return string.Format(Localization.Get("scFacAreaSize"), b.SizeX, b.SizeZ, b.SizeY);
        }

        // ------------------------------------------------------------------ the save (facbox=) ----

        /// <summary>
        /// facbox=id:x1,y1,z1,x2,y2,z2:edits;id:-:edits - one entry per facility edited ('-': back to its default square, the counter
        /// kept). Any clean id is kept, so a later round's facility survives this build; an unreadable entry is skipped.
        /// </summary>
        public static void Parse(string val, Dictionary<string, FacArea> into)
        {
            into.Clear();
            foreach (string raw in (val ?? "").Split(';'))
            {
                string[] f = raw.Trim().Split(':');
                if (f.Length < 2 || f[0].Length == 0 || !CleanId(f[0])) continue;
                var a = new FacArea();
                if (f[1] != "-")
                {
                    if (!FacBox.TryParse(f[1], out a.Box)) continue;
                    a.Custom = true;
                }
                int e;
                if (f.Length > 2 && int.TryParse(f[2].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out e)) a.Edits = Math.Max(0, e);
                into[f[0]] = a;
            }
        }

        /// <summary>facbox='s text, sorted by id; "" with nothing edited.</summary>
        public static string Write(Dictionary<string, FacArea> from)
        {
            var ids = new List<string>();
            foreach (KeyValuePair<string, FacArea> kv in from) if (kv.Value != null && (kv.Value.Custom || kv.Value.Edits > 0) && CleanId(kv.Key)) ids.Add(kv.Key);
            ids.Sort(StringComparer.Ordinal);
            var sb = new StringBuilder();
            foreach (string id in ids)
            {
                FacArea a = from[id];
                if (sb.Length > 0) sb.Append(';');
                sb.Append(id).Append(':').Append(a.Custom ? a.Box.Text() : "-").Append(':').Append(a.Edits.ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        private static bool CleanId(string id)
        {
            return !string.IsNullOrEmpty(id) && id.IndexOfAny(new[] { ':', ',', ';', '=', '|', '/', ' ', '\n', '\r' }) < 0;
        }

        // ------------------------------------------------------------------ console ----

        /// <summary>sc facility area &lt;id&gt; [show|reset] (server). Returns the lines to print.</summary>
        public static List<string> ConsoleCmd(string id, string what)
        {
            var o = new List<string>();
            FacDef d = ScFacilityKinds.Def((id ?? "").ToLowerInvariant());
            if (!Boxed(d))
            {
                o.Add("usage: sc facility area <lounge|kitchen|infirmary|gym|range> [show|reset] (the latrine and recreation have no area)");
                return o;
            }
            Community c = ScRegistry.Community;
            what = (what ?? "show").ToLowerInvariant();
            if (what == "reset")
            {
                FacBox was;
                bool had = TryCustom(c, d, out was);
                Clear(c, d.Id);
                AfterChange(d.Id);
                o.Add(d.Id + ": " + (had ? "the area set by hand (" + Describe(was) + ") is gone" : "had no area set by hand") + " - back to the default square (edit " + Edits(c, d.Id) + ")");
            }
            else if (what != "show")
            {
                o.Add("usage: sc facility area " + d.Id + " [show|reset]");
                return o;
            }
            FacState s = ScFacilityKinds.State(d.Id);
            FacBox cb;
            bool custom = TryCustom(c, d, out cb);
            o.Add(d.Id + ": " + (custom ? "area set by hand: " + Describe(cb) : "default square (radius " + d.Radius() + ", " + d.Span() + " up or down of the best anchor)")
                  + "; edits " + Edits(c, d.Id) + "; caps " + ScConfig.FacilityAreaMaxSide + " across, " + ScConfig.FacilityAreaMaxHeight + " tall");
            if (!s.HasSite) o.Add("  no site now (no anchor piece)");
            else
            {
                string inText = ScFacilityKinds.CountsText(d.Id, s.In), outText = ScFacilityKinds.CountsText(d.Id, s.Out);
                o.Add("  effective area " + Describe(s.Box) + (s.Custom ? " (set by hand)" : " (default)") + ": allows level " + s.Allowed + (s.AnchorIn ? "" : " - no anchor inside, so level 0")
                      + (inText.Length > 0 ? "; inside: " + inText : "") + (outText.Length > 0 ? "; " + (s.Custom ? "outside its area" : "too far") + ": " + outText : ""));
            }
            return o;
        }
    }
}
